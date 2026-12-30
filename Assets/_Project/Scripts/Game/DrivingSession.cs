using System.Collections.Generic;
using ARO.Backend;
using ARO.Vehicles;
using ARO.World;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    public enum JobPhase { None, ToPickup, Loading, ToDestination }

    /// <summary>
    /// Owns the in-world driving experience: spawns the player's vehicle, runs the job phases
    /// (pickup -> load -> deliver) and reports to the server. Money/XP only ever change by server reply.
    /// </summary>
    public class DrivingSession : MonoBehaviour
    {
        public const float PickupRadius = 40f, DeliverRadius = 100f, StopSpeedKmh = 6f;

        GameServices _svc; RouteDefinition _route; Material _body, _wheel, _marker;
        Dictionary<string, VehicleDefinition> _defs;
        public RouteDefinition Route => _route;
        public VehicleController Vehicle { get; private set; }
        public FollowCamera Cam { get; private set; }
        public ChunkStreamer Streamer { get; private set; }
        public bool Active { get; private set; }

        // job state
        public JobDto Job { get; private set; }
        public string AssignmentId { get; private set; }
        public JobPhase Phase { get; private set; }
        public readonly ARO.NetCore.NotificationQueue Notifications = new ARO.NetCore.NotificationQueue(3);
        public float RouteDistance { get; private set; }   // straight-line pickup->destination, for the progress bar
        GameObject _markerGo; bool _busy; bool _sampling; float _nextSample, _retryAt; const float SampleInterval = 2f;
        string _vehicleId;
        Rigidbody _holdRb; bool _holding; float _holdSince, _nextSafe, _nextLog; Vector3 _lastSafe, _spawnPos; Quaternion _lastSafeRot;
        const float KillY = -25f, HoldTimeout = 10f;
        public System.Action<CompleteJobResult> JobCompleted;
        public System.Action<VehicleController> VehicleSpawned;
        /// <summary>Asked before a job's cargo is loaded or handed over: the head of a long truck needs the right body behind it first (TrailerYard answers). Null: every vehicle carries its cargo itself.</summary>
        public System.Func<JobPhase, bool> CargoReady;
        /// <summary>The vehicle still waits for the ground under it.</summary>
        public bool Holding => _holding;

        public void Init(GameServices svc, RouteDefinition route, Dictionary<string, VehicleDefinition> defs,
                         Material body, Material wheel, Material marker, ChunkStreamer streamer)
        {
            _svc = svc; _route = route; _defs = defs; _body = body; _wheel = wheel; _marker = marker; Streamer = streamer;
            if (!Camera.main.TryGetComponent(out FollowCamera cam)) cam = Camera.main.gameObject.AddComponent<FollowCamera>();
            Cam = cam; Cam.Notice += m => Say(m, 4f, ARO.NetCore.Severity.Warning);
        }

        /// <summary>The place in the row at the start of the road (0 = the first), so that players who come in together do not stand in each other.</summary>
        public int StartSlot;
        /// <summary>The next start is a convoy's: its members stand in a row on the road, in the order of <see cref="StartSlot"/>, and set off together.</summary>
        public bool InRow;
        /// <summary>The place this drive began at: StartPlaces.Depot, StartPlaces.Home, or null for a start on the road.</summary>
        public string StartedAt { get; private set; }

        /// <summary>Where this vehicle stands when a drive begins: the hall of the depot or the drive of the home, on a spot where nothing else stands. False: the world has no such place (a race ground), or this start belongs on the road.</summary>
        bool Place(VehicleDefinition def, out Vector3 at, out Quaternion facing)
        {
            at = Vector3.zero; facing = Quaternion.identity; StartedAt = null; if (_route.Model == null || InRow || SmokeMode.Drive && SmokeMode.Place == null) return false;
            var spec = ARO.NetCore.VehicleCatalog.Find(def.id); string kind = SmokeMode.Place ?? ARO.NetCore.StartPlaces.KindFor(def.category == VehicleCategory.Truck ? "truck" : def.category == VehicleCategory.Bus ? "bus" : "car", spec != null ? spec.MassKg : 0f);
            foreach (var spot in ARO.NetCore.StartPlaces.Spots(_route.Model, kind))
            {
                var p = new Vector3(spot.X, spot.Y, spot.Z); bool free = true;
                foreach (var other in ARO.Multiplayer.NetworkVehicle.Active) if (other != null && !other.IsMine) { var d = other.transform.position - p; d.y = 0f; if (d.magnitude < 6f) { free = false; break; } }
                if (!free) continue; at = p; facing = Quaternion.Euler(0f, spot.YawDeg, 0f); StartedAt = kind; Debug.Log(System.FormattableString.Invariant($"[Start] {def.id} stands at the {kind} ({p.x:F1}, {p.y:F2}, {p.z:F1}) facing {spot.YawDeg:F0}")); return true;
            }
            return false;
        }

        /// <summary>Spawn the player's vehicle. Default: its start place (see Place), else the start of the corridor; pass a position to start elsewhere (e.g. a bus stop).</summary>
        public void Enter(OwnedVehicleDto owned, Vector3? at = null, Quaternion? facing = null)
        {
            if (Vehicle != null) Destroy(Vehicle.gameObject);
            if (!_defs.TryGetValue(owned.definition_id, out var def)) { Say("Unknown vehicle model: " + owned.definition_id, 8f, ARO.NetCore.Severity.Error); return; }
            if (at == null && GateKeeper.TakeArrival(_route.Model, out var gateAt, out var gateFacing)) { at = gateAt; facing = gateFacing; }      // the car came here by road from another map
            else if (at == null && _route.Model != null && LastPlace.Take(_route.Model.Spec.routeId, def.id, out var lastAt, out var lastFacing)) { at = lastAt; facing = lastFacing; Say("You are back where you were.", 6f); }      // test pages: the phone loaded the page again
            else if (at == null && Place(def, out var placeAt, out var placeFacing)) { at = placeAt; facing = placeFacing; }      // a truck in its warehouse, a car at its home
            InRow = false;
            var n0 = _route.nodes[0].position;
            var dir = (_route.nodes[1].position - n0).normalized;
            float sStart = at == null ? SmokeMode.StartMetres : -1f;      // test pages only: start part way along the route (?smoke=drive&start=metres)
            if (at == null && sStart <= 0f && _route.Model != null) { var race = ARO.NetCore.RaceTracks.ForRoute(_route.Model.Spec.routeId); if (race != null) sStart = race.StartS - 60f; }      // the race ground: on the strip before the start line, not on the road's bare edge
            if (at == null && sStart <= 0f && _route.Model != null) sStart = ARO.NetCore.RoadEnds.DriveStart(_route.Model.Spec, _route.Model.Length);          // a map cut out of a longer road starts well inside, never on the cut end
            if (at == null && SmokeMode.StartMetres <= 0f && StartSlot > 0) sStart = Mathf.Max(0f, sStart) + StartSlot * ARO.NetCore.RoomPlan.SlotGapM;      // a convoy starts in a row
            float lateralOffset = -1f;
            if (sStart > 0f && _route.Model != null)
            {
                var corridor = at == null && SmokeMode.StartCorridor != null ? _route.Model.CorridorById(SmokeMode.StartCorridor) : null;       // test pages only: measure `start` along a junction stub, road or ring (?corridor=id)
                if (corridor != null) { corridor.Spline.FrameAt(Mathf.Min(sStart, corridor.Length - 20f), out var cp, out var cf, out _); n0 = new Vector3(cp.X, cp.Y, cp.Z); dir = new Vector3(cf.X, 0f, cf.Z).normalized; lateralOffset = 2.0f; }
                else { _route.Model.Main.Spline.FrameAt(Mathf.Min(sStart, _route.Model.Length - 60f), out var sp, out var sf, out _); n0 = new Vector3(sp.X, sp.Y, sp.Z); dir = new Vector3(sf.X, 0f, sf.Z).normalized; }
                if (at == null && SmokeMode.StartBack) dir = -dir;                                                                             // test pages only: face the other way (?facing=back); the lane is then the right-hand lane of that direction
            }
            var start = n0 + Vector3.Cross(Vector3.up, new Vector3(dir.x, 0f, dir.z).normalized) * (lateralOffset >= 0f ? lateralOffset : _route.LaneOffset(Mathf.Max(0f, sStart), 0));   // in the right-hand lane, not on the centre line
            var siteId = at == null ? SmokeMode.StartSite : null;           // test pages only: start on a site plate of the route (?smoke=drive&site=id)
            if (siteId != null && _route.Model != null)
                foreach (var plate in _route.Model.Sites)
                    if (plate.Id == siteId)
                    {
                        var w = plate.ToWorld(0f, -plate.HalfD + 14f); start = new Vector3(w.X, plate.BaseY, w.Z); dir = new Vector3(plate.FwdX, 0f, plate.FwdZ).normalized;
                        Debug.Log("[Smoke] starting on site plate " + siteId);
                        break;
                    }
            if (at == null && SmokeMode.PumpStart && _route.Model != null && ARO.NetCore.ServicePoints.FirstPump(_route.Model, PropLibrary.Def, Streamer.chunkSize, 25000f, out var pump))
            {   // test pages only (?pump=1): beside the first pump along the route, heading along its island
                ARO.NetCore.ServicePoints.StandingPlace(pump, out var sp, out float heading);
                start = new Vector3(sp.X, _route.GroundY(sp.X, sp.Z), sp.Z); dir = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
                Debug.Log($"[Smoke] starting beside {pump.Prop} {pump.Name} at ({sp.X:F1}, {sp.Z:F1}) heading {heading:F0}");
            }
            ARO.NetCore.AutoPath autoPath = null; ARO.NetCore.DesignVehicle autoVehicle = null;
            if (at == null && SmokeMode.Autopilot != null && _route.Model != null)       // test pages only: start at the beginning of an E5 autopilot path
            {
                autoVehicle = def.id == "bus_city_01" ? ARO.NetCore.DesignVehicle.Bus : def.id == "truck_medium_01" ? ARO.NetCore.DesignVehicle.TruckMedium : ARO.NetCore.DesignVehicle.TruckLight;
                autoPath = ARO.NetCore.AutoPaths.Build(_route.Model, SmokeMode.Autopilot, autoVehicle);
                if (autoPath != null)
                {
                    var p0 = autoPath.Points[0]; var p1 = autoPath.Points[1];
                    start = new Vector3(p0.X, autoPath.StartY, p0.Y); dir = new Vector3(p1.X - p0.X, 0f, p1.Y - p0.Y).normalized;
                    Debug.Log("[Smoke] autopilot path " + SmokeMode.Autopilot + " starts at (" + p0.X.ToString("F1") + ", " + autoPath.StartY.ToString("F2") + ", " + p0.Y.ToString("F1") + ")");
                }
                else Debug.LogWarning("[Smoke] no autopilot path named " + SmokeMode.Autopilot + " on this route");
            }
            _spawnRot = facing ?? Quaternion.LookRotation(dir);
            Vehicle = TruckFactory.Create(def, (at ?? start) + Vector3.up * 1.5f, _spawnRot, _body, _wheel);
            if (Vehicle == null) { Say("Vehicle model failed to load.", 8f, ARO.NetCore.Severity.Error); return; }
            if (autoPath != null) { var ap = Vehicle.gameObject.AddComponent<SmokeAutopilot>(); ap.Init(Vehicle, autoPath, autoVehicle, _route); Vehicle.SetInput(ap); }
            Vehicle.fuelL = (float)owned.fuel_l; Vehicle.damagePct = (float)owned.damage_pct; Vehicle.Wear = SmokeMode.Wear ?? owned.wear; _wearTold = null;
            // Freeze the vehicle until the streamer has built the ground under it; otherwise it drops through the world.
            _holdRb = Vehicle.GetComponent<Rigidbody>(); _holdRb.constraints = RigidbodyConstraints.FreezeAll; _holdSince = Time.unscaledTime; _holding = true;
            _lastSafe = Vehicle.transform.position; _lastSafeRot = Vehicle.transform.rotation; _nextSafe = 0f;
            _vehicleId = owned.id; _defId = def.id;
            Cam.target = Vehicle.transform; Streamer.target = Vehicle.transform; Streamer.route = _route;
            Vehicle.CameraRequested += OnCameraRequested;   // C / Shift+C / 1-8 / gamepad Y reach the camera through the vehicle's input, not a second key reader
            Active = true; Time.timeScale = 1f;
            VehicleSpawned?.Invoke(Vehicle);
        }

        /// <summary>The driver asked for another camera view. Ignored while the menu has the game paused, so typing in a menu field never switches the camera.</summary>
        void OnCameraRequested(ARO.Input.CameraRequest r) { if (Active && !_holding && Cam != null) Cam.Request(r, "input"); }

        public void Pause(bool paused) { Active = !paused; Time.timeScale = paused ? 0f : 1f; }
        public string VehicleId => _vehicleId; string _defId;

        /// <summary>Who starts, follows and pays the job: the job board's server functions, or the contracts between cities while one is on its way (ContractDesk).</summary>
        public ARO.Jobs.IJobDesk Desk { get; set; } ARO.Jobs.IJobDesk JobServer => Desk ?? _svc.Jobs;
        /// <summary>What the job pays as things stand, when that is more than a fixed sum (a contract with a time or a load that can suffer); null otherwise.</summary>
        public System.Func<string> JobPay;

        /// <summary>Called after the server accepted the job.</summary>
        public void BeginJob(JobDto job, string assignmentId, bool loaded = false)
        {
            Job = job; AssignmentId = assignmentId; Phase = loaded ? JobPhase.ToDestination : JobPhase.ToPickup; _nextSample = Time.time + SampleInterval;
            RouteDistance = Vector2.Distance(new Vector2((float)job.origin.world_x, (float)job.origin.world_z), new Vector2((float)job.destination.world_x, (float)job.destination.world_z));
            PlaceMarker(TargetPos);
            if (!loaded) Say($"Job {job.code}: drive to {job.origin.name} to load.");
        }

        Vector3 TargetPos => Phase == JobPhase.ToDestination
            ? new Vector3((float)Job.destination.world_x, 0, (float)Job.destination.world_z)
            : new Vector3((float)Job.origin.world_x, 0, (float)Job.origin.world_z);

        public float DistanceToTarget => Job == null || Vehicle == null ? 0f
            : Vector2.Distance(new Vector2(Vehicle.transform.position.x, Vehicle.transform.position.z), new Vector2(TargetPos.x, TargetPos.z));

        /// <summary>Signed bearing (degrees, -180..180) to the target relative to the vehicle heading, for the HUD arrow.</summary>
        public float BearingToTarget()
        {
            if (Job == null || Vehicle == null) return 0f;
            var to = TargetPos - Vehicle.transform.position; to.y = 0f;
            return Vector3.SignedAngle(Vehicle.transform.forward, to, Vector3.up);
        }

        void Update()
        {
            if (!Active || Vehicle == null) return;
            if (_holding) { TryRelease(); return; }
            if (_freezeAt > 0f && Time.unscaledTime >= _freezeAt) FreezeForScreenshots();
            WatchVehicle(); WatchWear();
            if (Job == null || _busy || Time.time < _retryAt) return;

            bool stopped = Vehicle.SpeedKmh < StopSpeedKmh;
            float d = DistanceToTarget;
            if (Phase == JobPhase.ToPickup && d < PickupRadius && stopped && (CargoReady == null || CargoReady(Phase))) _ = LoadCargo();
            else if (Phase == JobPhase.ToDestination && JobServer.AtGoal && d < DeliverRadius && stopped && (CargoReady == null || CargoReady(Phase))) _ = Deliver();
            if (_markerGo != null) _markerGo.transform.Rotate(0, 60f * Time.deltaTime, 0);
            if (Phase == JobPhase.ToDestination && !_sampling && Time.time >= _nextSample) _ = SendSample();
        }

        /// <summary>Set by the loading map: while it is true the spawned vehicle stays held (its area is still being made ready).</summary>
        public System.Func<bool> HoldFor;

        void TryRelease()
        {
            if (HoldFor != null && HoldFor()) { _holdSince = Time.unscaledTime; return; }
            var pos = Vehicle.transform.position;
            bool found = Streamer.GroundBelow(pos, Vehicle.transform, out float gy, _route != null && _route.Model != null && _route.Model.HasLevels ? pos.y : float.MaxValue);
            // Smoke pages on a two-level route (a flyover deck): when the chunk's deck is not built yet only the ground under it exists, 10 m or more below the spawn point, and releasing there would drop the truck under the deck.
            // Keep holding until the deck's collider is there (or the hold times out). In the live game it applies to a city driven in areas (2026-12-23: the Lagos drive starts on a bridge deck); elsewhere to smoke pages only.
            bool belowTheIntendedLevel = found && (SmokeMode.Drive || HoldFor != null) && _route != null && _route.Model != null && _route.Model.HasLevels && (gy < pos.y - 4f || !LevelUnderWholeLength(pos));
            if (found && !belowTheIntendedLevel)
            {
                Vehicle.transform.position = new Vector3(pos.x, gy + 1.4f, pos.z);
                _holdRb.constraints = RigidbodyConstraints.None; _holding = false; _spawnPos = Vehicle.transform.position; _lastSafe = _spawnPos;
                Debug.Log($"[Drive] ground ready after {Time.unscaledTime - _holdSince:F1}s at y={gy:F2}; vehicle released");
                if (ARO.Core.RuntimeSettings.TestHourRate > 0f && ARO.Core.RuntimeSettings.TestHourRateT0 < 0f) ARO.Core.RuntimeSettings.TestHourRateT0 = Time.unscaledTime;      // a free-driving test page: the clock runs from here
                if (SmokeMode.Hold) _freezeAt = Time.unscaledTime + 3f;   // let the suspension settle first
            }
            else if (Time.unscaledTime - _holdSince > (SmokeMode.Drive && _route != null && _route.Model != null && _route.Model.HasLevels ? 4f * HoldTimeout : HoldTimeout))      // smoke pages on a two-level route: a slow software-GL page needs longer to build the deck's collider (run 42644510827: the hold timed out at 10 s and the truck was released into the void, y 15.9 m)
            {
                _holdRb.constraints = RigidbodyConstraints.None; _holding = false; _spawnPos = pos;
                Debug.LogError("[Drive] no ground after " + HoldTimeout + "s; releasing the vehicle anyway");
            }
        }

        /// <summary>
        /// Smoke pages on a two-level route only: the deck must be built under the WHOLE vehicle, its front and rear ends as well as its centre. A chunk boundary can run under the truck and the next chunk's deck
        /// collider may come seconds later (review run 43523565815: released 2 m from the chunk edge at z = -200, the rear dropped through the deck that was not built yet and the truck ended on its side, half under
        /// the deck surface, at every retry). Uses the vehicle's own colliders for its length.
        /// </summary>
        bool LevelUnderWholeLength(Vector3 pos)
        {
            var f = Vehicle.transform.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) return true; f.Normalize();
            float half = 0f;
            foreach (var c in Vehicle.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue; var b = c.bounds; var d = b.center - pos; d.y = 0f;
                half = Mathf.Max(half, Mathf.Abs(Vector3.Dot(d, f)) + Mathf.Abs(f.x) * b.extents.x + Mathf.Abs(f.z) * b.extents.z);
            }
            if (half < 0.5f) return true;
            foreach (var k in new[] { -1f, 1f })
                if (!Streamer.GroundBelow(pos + f * (k * (half - 0.3f)), Vehicle.transform, out float g, pos.y) || g < pos.y - 4f) return false;
            return true;
        }

        float _freezeAt = -1f; int _freezeTries, _freezeWaits; Quaternion _spawnRot = Quaternion.identity;
        /// <summary>
        /// Test hook (?smoke=drive&hold=1 only): stop the truck where it settled so the lighting screenshots are reproducible. The truck is dropped onto the road
        /// and on a slow software-GL frame rate it can roll onto its side (seen in a Medium-quality run), so it is only frozen when it is upright and nearly still;
        /// otherwise it is stood up and dropped again (a few tries). The log line says how many tries it took and how upright it is.
        /// </summary>
        void FreezeForScreenshots()
        {
            var rb = Vehicle.GetComponent<Rigidbody>(); if (rb == null) { _freezeAt = -1f; return; }
            var t = Vehicle.transform; float upright = Vector3.Dot(t.up, Vector3.up);
            // Not before it has LANDED. The timer runs on real time and the software renderer runs the game clock slowly, so 3 real seconds can be well under a second of falling: CI run 319 froze the truck
            // 0.9 m above the road, rolled, at the crossing (a settled truck rests 0.13 m above the surface). Wait, a second at a time, until it is low and not falling (at most 12 more seconds).
            if (_route != null && _route.Model != null && _freezeWaits < 12)
            {
                float above = t.position.y - _route.GroundY(t.position.x, t.position.z, t.position.y);
                if (above > 0.6f || Mathf.Abs(rb.linearVelocity.y) > 0.3f)
                {
                    _freezeWaits++; _freezeAt = Time.unscaledTime + 1f;
                    Debug.Log($"[Drive] smoke hold: still landing ({above:F2} m above the road, vertical speed {rb.linearVelocity.y:F2} m/s); waiting, {_freezeWaits}");
                    return;
                }
            }
            if ((upright < 0.95f || Vehicle.SpeedKmh > 2f) && _freezeTries < 6)
            {
                _freezeTries++;
                Vector3 fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up); if (fwd.sqrMagnitude < 0.01f) fwd = Quaternion.Euler(0f, t.eulerAngles.y, 0f) * Vector3.forward;
                rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                t.SetPositionAndRotation(t.position + Vector3.up * 1.0f, Quaternion.LookRotation(fwd.normalized, Vector3.up));
                _freezeAt = Time.unscaledTime + 3f;
                Debug.Log($"[Drive] smoke hold: truck not settled upright (up={upright:F2}, {Vehicle.SpeedKmh:F1} km/h); stood up and dropped again, try {_freezeTries}");
                return;
            }
            _freezeAt = -1f;
            rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
            // Reproducible pose (CI runs 306, 309, 315 and 317 on identical lighting code: the strict noon check read 77.2 and 74.4 in two runs and 91 in two others, with the same road surface mean and the
            // frozen truck 0.2 to 1.4 m apart): the held truck is put back on its spawn point and heading, whatever the suspension did meanwhile. Smoke hold only; the height follows the ground change.
            if (_route != null && _route.Model != null && (new Vector2(t.position.x - _spawnPos.x, t.position.z - _spawnPos.z).magnitude > 0.02f || Quaternion.Angle(t.rotation, _spawnRot) > 0.5f))
            {
                float dy = _route.GroundY(_spawnPos.x, _spawnPos.z, _spawnPos.y) - _route.GroundY(t.position.x, t.position.z, t.position.y);
                var before = t.position; var yawBefore = t.eulerAngles.y;
                t.SetPositionAndRotation(new Vector3(_spawnPos.x, t.position.y + dy, _spawnPos.z), Quaternion.Euler(0f, _spawnRot.eulerAngles.y, 0f));
                Debug.Log($"[Drive] smoke hold: pose snapped to the spawn point (moved {Vector2.Distance(new Vector2(before.x, before.z), new Vector2(_spawnPos.x, _spawnPos.z)):F2} m, turned {Mathf.DeltaAngle(yawBefore, _spawnRot.eulerAngles.y):F1} deg)");
            }
            rb.constraints = RigidbodyConstraints.FreezeAll;
            var p = t.position; if (SmokeMode.Slow > 0f) Time.timeScale = SmokeMode.Slow;
            if (ARO.Core.RuntimeSettings.TestHourRate > 0f) ARO.Core.RuntimeSettings.TestHourRateT0 = Time.unscaledTime;      // the filmed dusk or dawn starts now
            Debug.Log($"[Drive] smoke hold: vehicle frozen at ({p.x:F1},{p.y:F2},{p.z:F1}) yaw={t.eulerAngles.y:F0} upright={upright:F2} tries={_freezeTries} for reproducible screenshots");
            if (SmokeMode.Probe) ProbeSurroundings();
        }

        /// <summary>
        /// Test-only diagnostic (?smoke=drive&hold=1&probe=1): what is within 45 m of the frozen truck, nearest first (name chain, material, bounds, shadow mode, triangles), and the
        /// ground height under a 7 x 7 grid (6 m apart) by downward raycast. Used to tell a missing ground block (no hit, no renderer) from a shadow or a wrongly placed mesh.
        /// </summary>
        void ProbeSurroundings()
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture; var c = Cam != null ? Cam.GetComponentInChildren<Camera>() : Camera.main; var origin = Vehicle.transform.position;
            if (c != null) Debug.Log($"[Probe] camera pos=({c.transform.position.x.ToString("F1", ci)},{c.transform.position.y.ToString("F1", ci)},{c.transform.position.z.ToString("F1", ci)}) euler=({c.transform.eulerAngles.x.ToString("F0", ci)},{c.transform.eulerAngles.y.ToString("F0", ci)}) fov={c.fieldOfView.ToString("F0", ci)} near={c.nearClipPlane.ToString("F2", ci)} far={c.farClipPlane.ToString("F0", ci)}");
            var found = new System.Collections.Generic.List<(float d, string line)>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                float d = Mathf.Sqrt(r.bounds.SqrDistance(origin)); if (d > 45f) continue;
                string path = r.name; var tr = r.transform.parent; for (int i = 0; i < 3 && tr != null; i++, tr = tr.parent) path = tr.name + "/" + path;
                var mf = r.GetComponent<MeshFilter>(); int tris = mf != null && mf.sharedMesh != null ? mf.sharedMesh.triangles.Length / 3 : -1;
                var b = r.bounds; string mats = ""; foreach (var m in r.sharedMaterials) mats += (m != null ? m.name : "null") + ",";
                found.Add((d, $"[Probe] r d={d.ToString("F1", ci)} {path} enabled={r.enabled} active={r.gameObject.activeInHierarchy} mats={mats} centre=({b.center.x.ToString("F0", ci)},{b.center.y.ToString("F1", ci)},{b.center.z.ToString("F0", ci)}) size=({b.size.x.ToString("F0", ci)},{b.size.y.ToString("F1", ci)},{b.size.z.ToString("F0", ci)}) shadow={r.shadowCastingMode} tris={tris}"));
            }
            found.Sort((x, y) => x.d.CompareTo(y.d));
            for (int i = 0; i < found.Count && i < 45; i++) Debug.Log(found[i].line);
            Debug.Log($"[Probe] {found.Count} renderers within 45 m");
            for (int zi = 3; zi >= -3; zi--)
            {
                string row = "";
                for (int xi = -3; xi <= 3; xi++)
                {
                    var from = origin + new Vector3(xi * 6f, 60f, zi * 6f);
                    row += Physics.Raycast(from, Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore) ? $"{(from.y - hit.distance).ToString("F1", ci)}:{hit.collider.name}  " : "NONE  ";
                }
                Debug.Log($"[Probe] ground z={zi * 6:+0;-0;0} (x -18..+18): {row}");
            }
        }

        float _wetSince = -1f;
        /// <summary>Stand the vehicle on the nearest road, in its lane; it is held until the ground there is built.</summary>
        void PutBackOnRoad(Vector3 pos)
        {
            var f = Vehicle.transform.forward; Vector3 at = _lastSafe; var rot = _lastSafeRot;
            if (ARO.NetCore.RoadEnds.BackOnRoad(_route.Model, new ARO.NetCore.V3(pos.x, pos.y, pos.z), f.x, f.z, 2500f, out var p, out var way)) { at = new Vector3(p.X, p.Y, p.Z); rot = Quaternion.LookRotation(new Vector3(way.X, 0f, way.Z)); }
            _holdRb.linearVelocity = Vector3.zero; _holdRb.angularVelocity = Vector3.zero; Vehicle.transform.SetPositionAndRotation(at + Vector3.up * 1.4f, rot); _holdRb.position = at + Vector3.up * 1.4f; _holdRb.rotation = rot;
            _holdRb.constraints = RigidbodyConstraints.FreezeAll; _holdSince = Time.unscaledTime; _holding = true; _lastSafe = at; _lastSafeRot = rot; Debug.Log($"[Drive] out of the water at {pos}, back on the road at {at}");
        }

        ARO.NetCore.WearPart? _wearTold;
        /// <summary>Says once a drive which part is due for a service, when the vehicle is moving or has just been taken out.</summary>
        void WatchWear()
        {
            var due = Vehicle.Wear.DuePart; if (due == null || due == _wearTold || Vehicle.SpeedKmh < 15f) return; _wearTold = due; Say(ARO.NetCore.VehicleWear.Tell(due.Value), 9f, ARO.NetCore.Severity.Warning);
            Debug.Log(System.FormattableString.Invariant($"[Wear] due={due} oil={Vehicle.Wear.Oil:0} brakes={Vehicle.Wear.Brakes:0} tyres={Vehicle.Wear.Tyres:0} grip={Vehicle.Wear.Grip(Vehicle.GripMultiplier):0.00} braking={Vehicle.Wear.Braking:0.00} power={Vehicle.Wear.Power:0.00}"));
        }

        /// <summary>Remember the last good spot; if the vehicle ever leaves the world, put it back instead of letting it fall forever.</summary>
        void WatchVehicle()
        {
            var t = Vehicle.transform; var pos = t.position;
            float floor = (_route != null ? _route.GroundY(pos.x, pos.z) : 0f);
            if (pos.y < floor + KillY || float.IsNaN(pos.y))
            {
                var rb = Vehicle.GetComponent<Rigidbody>();
                rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                t.SetPositionAndRotation(_lastSafe + Vector3.up * 1.2f, _lastSafeRot); rb.position = t.position; rb.rotation = t.rotation;      // the body too: an interpolated body puts its old place back over the transform, and the vehicle went on falling (browser test of 2026-12-27)
                Debug.LogError($"[Drive] vehicle left the world at y={pos.y:F1}; recovered to {_lastSafe}");
                Say("Vehicle recovered to the road.", 4f, ARO.NetCore.Severity.Error);
                return;
            }
            if (_route != null && _route.Model != null && ARO.NetCore.RoadEnds.InWater(_route.Model, new ARO.NetCore.V3(pos.x, pos.y, pos.z)))
            {
                if (_wetSince < 0f) { _wetSince = Time.time; Say("In the water: back to the road.", 3f, ARO.NetCore.Severity.Warning); }
                else if (Time.time - _wetSince > 1.6f) { _wetSince = -1f; PutBackOnRoad(pos); }
                return;
            }
            _wetSince = -1f;
            if (Time.time >= _nextSafe && Vehicle.SpeedKmh < 250f && pos.y > floor - 2f) { _nextSafe = Time.time + 1f; _lastSafe = pos; _lastSafeRot = Quaternion.Euler(0f, t.eulerAngles.y, 0f); if (t.up.y > 0.8f && _route != null && _route.Model != null) LastPlace.Keep(_route.Model.Spec.routeId, _defId, pos, t.eulerAngles.y); }
            if (SmokeMode.Drive && Time.unscaledTime >= _nextLog)
            {
                _nextLog = Time.unscaledTime + 1f;
                Debug.Log($"[Drive] t={Time.time:F1} pos=({pos.x:F1},{pos.y:F2},{pos.z:F1}) kmh={Vehicle.SpeedKmh:F1} dist={Vector3.Distance(pos, _spawnPos):F1} ground={floor:F2} fuel={Vehicle.fuelL:F1} chunks={Streamer.LoadedChunkCount} yaw={t.eulerAngles.y:F0} cam={Cam.View}");
            }
        }

        /// <summary>Stream position to the server. It validates speed against its own clock; we only log rejections.</summary>
        async System.Threading.Tasks.Task SendSample()
        {
            _sampling = true; _nextSample = Time.time + SampleInterval;
            var r = await JobServer.SubmitTelemetry(AssignmentId, Vehicle.transform.position);
            _sampling = false;
            if (r.Ok && !r.Value.accepted && r.Value.reason == "flagged") Say("Your movement data was rejected. This job cannot be completed.", 8f);
            else if (r.Ok && !r.Value.accepted && r.Value.reason == "too_fast") Debug.LogWarning("[Telemetry] sample rejected by server (too fast)");
        }

        async System.Threading.Tasks.Task LoadCargo()
        {
            _busy = true; Say("Loading cargo...");
            var r = await JobServer.Start(AssignmentId, Vehicle.transform.position);   // server stamps started_at: the clock for delivery validation
            _busy = false;
            if (!r.Ok) { Say(r.UserMessage, 6f, ARO.NetCore.Severity.Error); _retryAt = Time.time + 5f; if (r.ErrorCode == "invalid_state") Phase = JobPhase.ToDestination; return; }
            Phase = JobPhase.ToDestination; _nextSample = Time.time + SampleInterval;
            PlaceMarker(TargetPos);
            Say($"Cargo loaded ({Job.cargo_type}). Deliver to {Job.destination.name}.");
        }

        async System.Threading.Tasks.Task Deliver()
        {
            _busy = true; Say("Delivering... waiting for server validation.");
            while (_sampling) await System.Threading.Tasks.Task.Yield();
            await JobServer.SubmitTelemetry(AssignmentId, Vehicle.transform.position);   // final fresh sample at the destination
            var r = await JobServer.Complete(AssignmentId, Vehicle.damagePct);
            _busy = false;
            if (!r.Ok)
            {
                Say(r.UserMessage, 8f, ARO.NetCore.Severity.Error); _retryAt = Time.time + 6f;
                if (r.ErrorCode == "already_completed") Clear();
                return;   // other rejections: player can keep driving and retry (e.g. not_at_destination)
            }
            Say(JobServer.Done(r.Value) ?? $"Delivered! +{r.Value.reward + r.Value.bonus} coins, +{r.Value.xp} XP", 8f, ARO.NetCore.Severity.Success);
            Clear();
            JobCompleted?.Invoke(r.Value);
        }

        public async void AbandonJob()
        {
            if (AssignmentId == null) return;
            await JobServer.Abandon(AssignmentId); Clear(); Say("Job abandoned.");
        }

        void Clear() { Job = null; AssignmentId = null; Phase = JobPhase.None; Desk = null; JobPay = null; if (_markerGo) Destroy(_markerGo); }

        void PlaceMarker(Vector3 p)
        {
            if (_markerGo) Destroy(_markerGo);
            _markerGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(_markerGo.GetComponent<Collider>());
            float gy = _route != null ? _route.GroundY(p.x, p.z) : 0f;   // the world has elevation now; the beam stands on the ground
            _markerGo.transform.position = new Vector3(p.x, gy + 40f, p.z); _markerGo.transform.localScale = new Vector3(8f, 40f, 8f);
            if (_marker != null) _markerGo.GetComponent<Renderer>().sharedMaterial = _marker;
        }

        /// <summary>Beacon over a target (job point or bus stop). Rotates in Update while a job is active; static otherwise.</summary>
        public void SetMarker(Vector3 p) => PlaceMarker(p);
        public void ClearMarker() { if (_markerGo) Destroy(_markerGo); }

        public void Say(string m, float seconds = 4f, ARO.NetCore.Severity level = ARO.NetCore.Severity.Info) => Notifications.Push(m, level, seconds);
    }
}
