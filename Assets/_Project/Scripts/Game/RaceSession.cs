using System.Collections.Generic;
using System.Linq;
using ARO.Backend;
using ARO.Input;
using ARO.Multiplayer;
using ARO.NetCore;
using ARO.Vehicles;
using ARO.World;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// A race on the race ground (docs/RACES.md): the player's car, driven with the ordinary physics on race figures (RaceTune), against computer drivers whose cars move exactly as their engines allow
    /// (RaceSim). It sets the grid, the start and finish gates, counts down, keeps the order and shows the result. The prize is never decided here: RaceBank asks the server (or, without a race garage there, the test purse),
    /// because prizes may only come from server rules (docs/DECISIONS.md).
    /// </summary>
    public sealed class RaceSession : MonoBehaviour
    {
        public enum Phase { None, Loading, Racing, Over }

        const string RaceId = "race";
        GameServices _svc; DrivingSession _drive; Hud _hudMain; BusSession _bus; Dictionary<string, VehicleDefinition> _defs; Material _body, _wheel; CrowdRenderer _crowd; bool _light;
        RaceHud _hud; RaceMenu _menu; RaceShop _shop; RaceBoard _board; System.Threading.Tasks.Task<ARO.Core.Result<RaceStartDto>> _begun; GameObject _ground; RaceScenery.Gate _start; readonly List<Rival> _rivals = new List<Rival>();
        OwnedVehicleDto _backVehicle; Vector3 _backPos; Quaternion _backRot; bool _entering; float _since, _overAt, _nextLook; bool _waiting, _shownResult, _offered; VehicleController _car; Rigidbody _carRb;
        Racer _model; float _nextLog; RacePace _pace; IList<Racer> _friends; RaceDriver _driver; TimeOfDay _tod; bool _floodOn; float _nextFlood;      // test pages: the same car as pure figures, to compare with the physics

        public Phase State { get; private set; }
        public RaceSim Sim { get; private set; }
        public RaceEvent Event { get; private set; }
        public RoadCorridor Corridor { get; private set; }
        public string CarId { get; private set; } = "car_saloon_01";
        public int Stage { get; private set; }
        public List<Racer> Result { get; private set; }
        /// <summary>What the last race paid (RaceBank): into the player's account, or as test coins on this device.</summary>
        public RacePay Pay { get; private set; }
        /// <summary>The course, the start, the finish and everybody's place, for a map to draw. Null when there is no race. The session that is running now is RaceSession.Now.</summary>
        public RaceMap Map { get; private set; }
        public static RaceSession Now { get; private set; }
        /// <summary>The recovery truck stays away from the race ground.</summary>
        public RoadsideHelp Help;
        public bool Active => State != Phase.None;
        /// <summary>The road ahead is still being built: everybody stands still until it is there.</summary>
        public bool Waiting => _waiting;
        /// <summary>Races between the players of a room (null in none).</summary>
        public RoomRace Room; bool InRoom => Room != null && Room.On; bool _roomRace;
        /// <summary>The player's car stands on the grid and the others are still coming.</summary>
        public bool WaitingForPlayers => _roomRace && State == Phase.Loading && _onGrid; bool _onGrid; int _finishedSeen; float _autoAt;
        /// <summary>Set by the game flow: takes the player to another region (the world reloads there).</summary>
        public System.Action<string> GoToRegion;
        /// <summary>Set by the game flow: looks for real players for this race (the convoy page).</summary>
        public System.Action<string> FindPlayers;
        public void RacePlayers(RaceEvent e) { _menu.Close(); if (State == Phase.Over) Leave(); FindPlayers?.Invoke(e.Id); }

        sealed class Rival { public Racer R; public VehicleController V; public Rigidbody Rb; public float Roll, Lift, Lean; public int Turn; }

        public void Init(GameServices svc, DrivingSession drive, Hud hud, BusSession bus, Dictionary<string, VehicleDefinition> defs, Material body, Material wheel, CrowdRenderer crowd, bool lightQuality)
        {
            _svc = svc; _drive = drive; _hudMain = hud; _bus = bus; _defs = defs; _body = body; _wheel = wheel; _crowd = crowd; _light = lightQuality;
            _hud = new GameObject("RaceHud").AddComponent<RaceHud>(); _hud.Init(this, drive); _menu = new GameObject("RaceMenu").AddComponent<RaceMenu>(); _menu.Init(this); _shop = new GameObject("RaceShop").AddComponent<RaceShop>(); _shop.Init(this); _board = new GameObject("RaceBoard").AddComponent<RaceBoard>(); _board.Init(this);
            drive.VehicleSpawned += v => { if (Active && !_entering && v != _car) Clear(); };       // a job, a bus route or another vehicle ends the race
            drive.VehicleSpawned += Fitted; RaceBank.Changed += Refit; if (SmokeMode.RaceEvent == null) _ = RaceBank.Load(svc);
            var track = TrackHere; if (track != null) { var t0 = Time.realtimeSinceStartup; _ground = RaceScenery.Build(_drive.Route.Model, track, _body, _light, _crowd, out _start); Debug.Log($"[Race] {track.Name} built in {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms"); }
        }

        void OnDestroy() { RaceBank.Changed -= Refit; }

        /// <summary>A vehicle of the player's account keeps its bought engine and its look on every road, not only on the race ground. Vehicles without a bought engine drive exactly as before.</summary>
        void Fitted(VehicleController v)
        {
            if (Active || _entering || SmokeMode.RaceEvent != null) return; if (!RaceBank.Real) { _ = RaceBank.Load(_svc); return; } if (v == null || v.definition == null || v == _fitted) return; var h = RaceShop.Purse.ByServerId(_drive.VehicleId); if (h == null || h.Id != v.definition.id) return; _fitted = v;
            if (h.Stage > 0) { float times = EngineUpgrades.Get(h.Stage).Power; v.definition = Instantiate(v.definition); v.definition.stats.torqueNm *= times; } if (h.Look != null && !h.Look.Factory) VehicleDresser.Apply(v.GetComponentInChildren<VehicleRig>(), h.Id, h.Look); Debug.Log($"[RaceBank] {h.Id} drives with engine step {h.Stage}");
        }
        VehicleController _fitted; void Refit() { if (this != null && _drive != null && _drive.Vehicle != null) Fitted(_drive.Vehicle); }
        /// <summary>Is this vehicle of the account the one the player sits in, or the one waiting for them after the race?</summary>
        public bool Drives(string serverId) => !string.IsNullOrEmpty(serverId) && (_drive.VehicleId == serverId || _backVehicle != null && _backVehicle.id == serverId);

        public RaceTrack TrackHere => _drive != null && _drive.Route != null && _drive.Route.Model != null ? RaceTracks.ForRoute(_drive.Route.Model.Spec.routeId) : null;
        /// <summary>The race button shows while driving freely.</summary>
        public bool CanOffer => _drive != null && _drive.Active && _drive.Vehicle != null && !Active && _drive.Job == null && (_shop == null || !_shop.IsOpen) && (_board == null || !_board.IsOpen) && (_bus == null || !_bus.Active) && !SmokeMode.Drive;

        const string BackKey = "aro.race.back";
        /// <summary>Where the player came from, while they are on the race ground.</summary>
        public string BackName { get { if (TrackHere == null || GoToRegion == null) return null; var id = PlayerPrefs.GetString(BackKey, ""); return DriveRegions.Get(DriveRegions.Known(id) ? id : null).Name; } }
        public void GoBack() { var id = PlayerPrefs.GetString(BackKey, ""); _menu.Close(); Clear(); GoToRegion?.Invoke(DriveRegions.Get(DriveRegions.Known(id) ? id : null).RouteId); }
        public void CloseMenu() { _menu.Close(); if (State == Phase.Over) Leave(); }

        // the garage and coin shop (test coins only)
        public void OpenShop(string car, bool coins = false) { _menu.Close(); _hud.ShowResult(null); _shop.Open(car, coins); }
        public void CloseShop() { _shop.Close(); if (InRoom && Room.Event != null) _menu.Open(Room.Event, CarId, Stage, true); else _menu.Open(Event ?? RaceEvents.All[0], CarId, Stage); }
        /// <summary>The ranking of the time trials, opened at the class of the player's car.</summary>
        public void OpenBoard(string engineClass) { _menu.Close(); _hud.ShowResult(null); _board.Open(engineClass); }
        public void CloseBoard() { _board.Close(); _menu.Open(Event ?? RaceEvents.All[0], CarId, Stage); }
        public void OpenTrial() { _board.Close(); _shop.Close(); _menu.Open(RaceEvents.Trial, CarId, Stage); }
        const string GarageId = "garage";
        /// <summary>A drive on the race ground in a vehicle of the test garage, with its engine and looks. Its figures are a copy: the vehicle players drive elsewhere stays as it is.</summary>
        public string TestDrive(string id)
        {
            var track = TrackHere; var spec = VehicleCatalog.Find(id); if (track == null || spec == null || !_defs.ContainsKey(id)) return "It cannot be driven here."; _shop.Close(); Clear(); Corridor = _drive.Route.Model.Main; Pose(track.StartS - 60f, 0f, out var at, out var rot);
            var d = _defs[GarageId] = spec.Existing ? Instantiate(_defs[id]) : VehicleDefinition.FromSpec(spec); d.stats.torqueNm *= EngineUpgrades.Get(RaceShop.Purse.Stage(id)).Power;
            _drive.Enter(new OwnedVehicleDto { id = GarageId, definition_id = GarageId, fuel_l = spec.FuelL, damage_pct = 0 }, at + Vector3.up * 0.3f, rot); if (!_drive.Active) _drive.Pause(false);
            if (_drive.Vehicle != null) VehicleDresser.Apply(_drive.Vehicle.GetComponentInChildren<VehicleRig>(), id, RaceShop.Purse.Look(id)); Corridor = null; Debug.Log($"[Shop] test drive {id} stage {RaceShop.Purse.Stage(id)}"); return null;
        }
        public void RaceFromShop(RaceEvent e, string car) { _shop.Close(); if (InRoom && Room.Event != null) { _menu.Open(Room.Event, car, 0, true); return; } var err = Begin(e, car, RaceShop.Purse.Stage(car)); if (err != null) { _menu.Open(e, car, 0); _drive.Say(err, 6f, Severity.Error); } }

        /// <summary>The race button: on the race ground it opens the race menu, anywhere else it takes the player there first (the world is loaded anew).</summary>
        public void OpenMenu()
        {
            _ = RaceBank.Load(_svc);
            if (TrackHere != null && InRoom && Room.Event != null) { _menu.Open(Room.Event, CarId, Stage, true); return; }
            if (TrackHere != null) { _menu.Open(Event ?? RaceEvents.All[0], CarId, Stage); return; }
            var t = RaceTracks.All[0]; if (GoToRegion == null) return; PlayerPrefs.SetString(BackKey, _drive.Route.Model.Spec.routeId); PlayerPrefs.Save(); _drive.Say("Going to " + t.Name + "...", 6f); GoToRegion(t.RouteId);
        }

        /// <summary>The player's convoy is on the road for a race while the player stands on the race ground already: whatever was open here ends, and the page of the convoy's race opens as on arriving.</summary>
        public void RoomCame() { if (Active) Leave(); _shop.Close(); _board.Close(); _menu.Close(); _offered = false; Debug.Log("[Race] the convoy's race opens"); }

        /// <summary>"Races" in the main menu: to the race ground, where the race menu opens by itself. The place the player leaves is kept for the way back.</summary>
        public void Visit()
        {
            if (GoToRegion == null) return; if (TrackHere == null && _drive.Route != null && _drive.Route.Model != null) { PlayerPrefs.SetString(BackKey, _drive.Route.Model.Spec.routeId); PlayerPrefs.Save(); } _offered = false; GoToRegion(RaceTracks.All[0].RouteId);
        }

        // ------------------------------------------------------------------------------------------------------------------ setting up
        /// <summary>Sets a race up. Returns what is wrong, or null.</summary>
        /// <param name="friends">Players of the same room (RaceSim.Make with their id, car and engine): each takes the place of a computer driver, the weakest first. Their cars then move as MoveOnline says.</param>
        public string Begin(RaceEvent e, string carId, int stage, IList<Racer> friends = null)
        {
            var track = TrackHere; var spec = VehicleCatalog.Find(carId); if (track == null) return "There is no race ground here."; if (e == null || spec == null || !_defs.ContainsKey(carId)) return "That car cannot race.";
            var road = _drive.Route.Model.Main;
            if (!Active) Remember();
            ClearScene(); Event = e; CarId = carId; Stage = stage; Corridor = road; Result = null; _shownResult = false; _waiting = false;
            var lanes = road.SectionAt(track.StartS).LaneCentres;       // all of them: a race ground is one-way
            var field = new List<Racer> { RaceSim.Make(PlayerName(), carId, stage, 0.34f, true) };
            _roomRace = InRoom; _onGrid = false; _finishedSeen = 0; if (_roomRace) Room.Reset();
            if (!_roomRace) foreach (var r in e.Rivals) { var x = RaceSim.Make(r.Name, r.VehicleId, r.Stage, 0.34f, false); x.R = r.R; x.G = r.G; x.B = r.B; field.Add(x); }
            if (friends != null && !_roomRace) foreach (var f in friends) { var out_ = field.Where(x => x.Driver == RaceDriverKind.Computer).OrderBy(x => x.Tuned.PowerKw).FirstOrDefault(); if (out_ == null) break; f.Driver = RaceDriverKind.Online; field[field.IndexOf(out_)] = f; }
            _friends = friends;
            Sim = new RaceSim(track, lanes, field, track.Id.Length * 31 + e.Id.Length);

            var me = Sim.Player; if (_roomRace) Sim.Join(me, Room.Slot); Pose(me.S, me.Lat, out var at, out var rot);
            _defs[RaceId] = spec.Existing ? Instantiate(_defs[carId]) : VehicleDefinition.FromSpec(spec);                           // its own copy: the race figures never reach the car the player drives elsewhere
            _entering = true; _drive.Enter(new OwnedVehicleDto { id = RaceId, definition_id = RaceId, fuel_l = spec.FuelL, damage_pct = 0 }, at, rot); _entering = false;
            _car = _drive.Vehicle; if (_car == null || _car.definition == null || _car.definition.id != carId) { Clear(); return "The car did not load."; }
            _carRb = _car.GetComponent<Rigidbody>(); Fit(me, _car);
            var normal = _car.GetComponent<KeyboardVehicleInput>(); var driver = _driver = _car.gameObject.AddComponent<RaceDriver>(); driver.Init(this, normal, _car); driver.Auto = SmokeMode.RaceEvent != null || SmokeMode.RoomRaceAuto; _car.SetInput(driver);
            var d = _car.definition; d.maxSpeedKmh = me.Tuned.TopSpeedKmh; d.stats.torqueNm = me.Tuned.TorqueNm; d.stats.gears = (float[])me.Tuned.Gears.Clone(); d.stats.finalDrive = me.Tuned.FinalDrive; d.stats.reverseRatio = me.Tuned.ReverseRatio;
            d.tractionControl = false; d.idleRpm = me.Tuned.IdleRpm; d.maxRpm = me.Tuned.MaxRpm; d.upshiftRpm = me.Tuned.UpshiftRpm; d.downshiftRpm = me.Tuned.DownshiftRpm;
            foreach (var a in _car.axles) foreach (var w in new[] { a.left, a.right }) { var f = w.forwardFriction; f.stiffness = RaceTune.Tyres; w.forwardFriction = f; } _car.Initialize();      // everyone on the same race tyres
            VehicleDresser.Apply(_car.GetComponentInChildren<VehicleRig>(), carId, RaceShop.Purse.Look(carId));

            _pace = new RacePace(me); foreach (var r in Sim.Racers) if (!r.IsPlayer) AddRival(r);
            if (_start != null) _start.Lamps(0, false);
            _model = SmokeMode.RaceEvent != null ? me.Copy() : null;
            _begun = _roomRace ? null : RaceBank.Start(e, carId); Pay = default; Map = new RaceMap(road, Sim); Now = this; State = Phase.Loading; _since = Time.unscaledTime; _hud.Show(true); _hudMain.SetVisible(true); _menu.Close(); if (!_drive.Active) _drive.Pause(false);
            Debug.Log($"[Race] {e.Id} on {track.Id}: " + string.Join(", ", Sim.Racers.Select(r => $"{r.Slot + 1}:{(r.IsPlayer ? "YOU" : r.Name)} {r.VehicleId} stage {r.Stage} {r.Hp} hp top {r.Tuned.TopSpeedKmh:0}")));
            return null;
        }

        /// <summary>Where another player of the room is, from their own game: metres along the race road (their Sim.Player.S), speed in m/s and side position in metres.</summary>
        public void MoveOnline(string id, float s, float v, float lat) { if (Sim == null) return; foreach (var r in Sim.Racers) if (r.Driver == RaceDriverKind.Online && r.Id == id) { Sim.Place(r, s, v, lat); return; } }

        string PlayerName() => _svc != null && _svc.Profile != null && !string.IsNullOrEmpty(_svc.Profile.display_name) ? _svc.Profile.display_name : "You";

        /// <summary>The wheel size is only known once the model stands there; the race figures are worked out again with it.</summary>
        static void Fit(Racer r, VehicleController v)
        {
            if (v.axles != null && v.axles.Length > 0 && v.axles[0].left != null) r.WheelRadius = v.axles[0].left.radius;
            r.Tuned = RaceTune.For(VehicleCatalog.Find(r.VehicleId), r.Stage, r.WheelRadius);
            foreach (var b in v.GetComponents<BoxCollider>()) r.Length = Mathf.Max(b.size.z, r.IsPlayer ? 3.5f : 3.5f);
        }

        void AddRival(Racer r)
        {
            Pose(r.S, r.Lat, out var at, out var rot); var v = TruckFactory.Create(_defs[r.VehicleId], at, rot, _body, _wheel, localPlayer: false); if (v == null) return;
            v.name = "Rival " + r.Name; v.MakeRemote(); foreach (var b in v.GetComponents<BoxCollider>()) b.enabled = true;       // it moves by the race rules, but it is solid
            Fit(r, v); var c = new Color(r.R, r.G, r.B); foreach (var mr in v.GetComponentsInChildren<Renderer>(true)) { var m = mr.sharedMaterial; if (m != null && (m.name.EndsWith("_paint") || m.name.EndsWith("_lamp"))) m.SetColor("_BaseColor", c); }      // each copy of a vehicle has its own paint material
            _rivals.Add(new Rival { R = r, V = v, Rb = v.GetComponent<Rigidbody>() });
        }

        /// <summary>A place on the race road, on its surface, facing along it.</summary>
        void Pose(float s, float lat, out Vector3 at, out Quaternion rot)
        {
            Corridor.Spline.FrameAt(s, out var p, out var f, out var r); at = new Vector3(p.X + r.X * lat, Corridor.SurfaceY(s, lat), p.Z + r.Z * lat);
            float slope = Corridor.Spline.SlopeAt(s); rot = Quaternion.LookRotation(new Vector3(f.X, slope, f.Z).normalized, Vector3.up);
        }

        /// <summary>How far a direction points right of the road at the player's place, in radians.</summary>
        float _slowFor;
        /// <summary>In a race between players: is this car in nobody's way (home, creeping, or going the wrong way round)? Then the others pass through it (BumpPair).</summary>
        bool IsOffTheRace() => _roomRace && Active && Sim != null && _car != null && Sim.Player != null && Corridor != null && BumpPair.OffTheRace(Sim.Started, Sim.Player.Finished, Sim.Clock, _slowFor, Mathf.Abs(HeadingError(_car.transform.forward)) > 2f);

        public float HeadingError(Vector3 forward)
        {
            var me = Sim.Player; Corridor.Spline.TangentAt(me.S, out float tx, out float tz);
            return Vector3.SignedAngle(new Vector3(tx, 0f, tz), new Vector3(forward.x, 0f, forward.z), Vector3.up) * Mathf.Deg2Rad;
        }

        void Remember()
        {
            _backVehicle = null; var v = _drive.Vehicle; if (v == null || v.definition == null) return;
            _backVehicle = new OwnedVehicleDto { id = _drive.VehicleId, definition_id = v.definition.id, fuel_l = v.fuelL, damage_pct = v.damagePct, wear = v.Wear }; _backPos = v.transform.position; _backRot = Quaternion.Euler(0f, v.transform.eulerAngles.y, 0f);
        }

        // ------------------------------------------------------------------------------------------------------------------ the race
        void FixedUpdate()
        {
            if (!Active || Sim == null || _car == null || State == Phase.Loading) return;
            float dt = Time.fixedDeltaTime; _car.damagePct = 0f;      // knocks cost speed, never engine power: the strongest engine wins
            Track(); Pace(dt); Sim.Grip = _car.GripMultiplier; bool was = Sim.Started; if (_roomRace) { Room.Follow(Sim, Corridor, true); var clock = Room.Clock; if (clock.HasValue) Sim.SetClock(clock.Value - dt); } Sim.Step(dt); Map?.Refresh();
            if (!was && Sim.Started) { if (_start != null) _start.Lamps(5, true); Debug.Log(System.FormattableString.Invariant($"[Race] go t={Time.time:F2} shared={NetClock.Now:F2}")); }
            foreach (var r in _rivals) Move(r, dt);
            if (_model != null) Compare(dt);
            var me = Sim.Player; _slowFor = me.V * 3.6f < 12f ? _slowFor + dt : 0f; if (_roomRace) NetVisualContext.OffTheRace = IsOffTheRace;
            if (State == Phase.Racing && me.Finished)
            {
                if (_roomRace) Room.Home(me.FinishTime); State = Phase.Over; _overAt = Time.time; Result = Sim.Result(); int place = Result.FindIndex(x => x.IsPlayer) + 1; Pay = default; if (!_roomRace) PayOut(me.FinishTime, place);       // no coins between friends: two of them could win from each other all day
                Debug.Log($"[Race] finish place={place} of {Result.Count} " + string.Join(" ", Result.Select((x, i) => $"{i + 1}:{(x.IsPlayer ? "YOU" : x.Name)}:{x.Hp}hp:{x.FinishTime.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}")));
            }
        }

        async void PayOut(float seconds, int place)
        {
            var sim = Sim; Pay = new RacePay { Pending = true, Why = "Counting your race..." }; RacePay pay; try { pay = await RaceBank.Finish(_begun, Event, CarId, Stage, seconds, place); } catch (System.Exception e) { Debug.LogException(e); pay = new RacePay { Why = "This race was not counted." }; }
            if (this == null || Sim != sim) return; Pay = pay; if (_shownResult && _hud.ShowsResult) _hud.ShowResult(Result); Debug.Log($"[Race] pay {pay.Total} record={pay.Record} rank={pay.Rank}: {pay.Why}");
        }

        /// <summary>The engine decides, not the wheels: see RacePace.</summary>
        void Pace(float dt)
        {
            if (!Sim.Started || Sim.Player.Finished) return; bool ground = false; foreach (var a in _car.axles) ground |= a.left.isGrounded || a.right.isGrounded; var f = _car.transform.forward;
            float push = _pace.Push(Vector3.Dot(_carRb.linearVelocity, f), _driver.Throttle, ground && _driver.Brake < 0.05f && _car.CurrentGear > 0 && !_car.OutOfFuel, _car.GripMultiplier, dt); if (push != 0f) _carRb.AddForce(f * push, ForceMode.Acceleration);
        }

        void Track()
        {
            var me = Sim.Player; var p = _car.transform.position; if (!Corridor.Spline.Nearest(p.x, p.z, 80f, out float s, out float lat, out _)) return;
            Sim.Place(me, s, Mathf.Max(0f, Vector3.Dot(_carRb.linearVelocity, _car.transform.forward)), lat);
        }

        static readonly RaycastHit[] Under = new RaycastHit[8];
        void Move(Rival k, float dt)
        {
            var r = k.R; Pose(r.S, r.Lat, out var at, out var rot);
            if (++k.Turn % 4 == 0)
            {   // the drawn road is made of flat pieces: settle on what is really there
                float best = float.MinValue; int n = Physics.RaycastNonAlloc(new Ray(at + Vector3.up * 0.9f, Vector3.down), Under, 1.8f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) if (Under[i].rigidbody == null) best = Mathf.Max(best, Under[i].point.y); if (best > float.MinValue) k.Lift = Mathf.Lerp(k.Lift, best - at.y, 0.5f);
            }
            at.y += k.Lift; k.Lean = Mathf.Lerp(k.Lean, Mathf.Clamp(r.Accel * 0.14f, -1.1f, 0.9f), 1f - Mathf.Exp(-5f * dt));
            float yaw = r.V > 2f ? Mathf.Atan2(r.LatV, r.V) * Mathf.Rad2Deg : 0f; k.Rb.MovePosition(at); k.Rb.MoveRotation(rot * Quaternion.Euler(-k.Lean, yaw, 0f));
            k.Roll = Mathf.Repeat(k.Roll + r.V / Mathf.Max(0.15f, r.WheelRadius) * dt * Mathf.Rad2Deg, 360f);
            k.V.ApplyRemoteState(_car.LightsOn, 0, r.Braking, false, false, r.V * 3.6f, 0f);
        }

        void LateUpdate()
        {
            foreach (var k in _rivals) if (k.V != null && k.V.axles != null) foreach (var a in k.V.axles) { var q = Quaternion.Euler(k.Roll, 0f, 0f); if (a.leftVisual != null) a.leftVisual.localRotation = q; if (a.rightVisual != null) a.rightVisual.localRotation = q; }
        }

        void Update()
        {
            if (Help != null) Help.Off = Active || TrackHere != null;
            if (_ground != null && Time.unscaledTime >= _nextFlood)
            {   // the floodlights follow the street lamps
                _nextFlood = Time.unscaledTime + 1f; if (_tod == null) _tod = FindFirstObjectByType<TimeOfDay>(); bool on = _tod != null && (_tod.IsNight || _tod.LampsAreOn); if (on != _floodOn) { _floodOn = on; RaceScenery.Floodlights(_ground, on); }
            }
            if (!Active && !_offered && TrackHere != null && CanOffer && _drive.Vehicle.SpeedKmh < 5f) { _offered = true; OpenMenu(); }      // arriving on the race ground: straight to the race menu
            if (SmokeMode.RoomRaceAuto && InRoom && !Active && _menu.IsOpen && (_autoAt += Time.unscaledDeltaTime) > 6f) { _autoAt = 0f; var err = Begin(Room.Event, Room.Slot == 0 ? "car_sport_01" : "car_saloon_01", Room.Slot == 0 ? 0 : 2); Debug.Log("[RoomRace] test player goes to the grid " + (err ?? "ok")); }
            if (!Active || _car == null) return;
            if (State == Phase.Loading)
            {   // the car has settled on the ground and the street round it stands (at most 20 seconds)
                foreach (var k in _rivals) Move(k, 0f);
                float t = Time.unscaledTime - _since; bool down = true; foreach (var a in _car.axles) down &= a.left.isGrounded && a.right.isGrounded; bool still = _carRb.constraints == RigidbodyConstraints.None && down && _car.SpeedKmh < 2f && _carRb.linearVelocity.sqrMagnitude < 0.05f && t > 3f;
                if (_roomRace)
                {   // on the grid: tell the others, and wait for the signal that is the same for all
                    if ((still || t > 45f) && !_onGrid && (_drive.Streamer.PendingWork == 0 || t > 20f)) { _onGrid = true; Room.Ready(Stage); }
                    if (!_onGrid) return; Room.Follow(Sim, Corridor, false); var clock = Room.Clock; if (clock.HasValue && clock.Value > -RoomRaceRules.LeadS + 1f) { Sim.SetClock(clock.Value); State = Phase.Racing; Debug.Log($"[Race] grid ready, {Sim.Racers.Count} players"); }
                    return;
                }
                if ((still || t > 45f) && (_drive.Streamer.PendingWork == 0 || t > 20f)) { State = Phase.Racing; Debug.Log($"[Race] grid ready after {t:F1} s"); }
                return;
            }
            if (!Sim.Started && _start != null) _start.Lamps(Mathf.Clamp(Mathf.FloorToInt((RaceSim.CountdownS + Sim.Clock) / RaceSim.CountdownS * 5f) + 1, 0, 5), false);
            if (State == Phase.Over && _roomRace && _shownResult)
            {   // the others come home one after the other: the list follows
                int home = Sim.Racers.Count(r => r.Finished); if (home != _finishedSeen) { _finishedSeen = home; Result = Sim.Result(); _hud.ShowResult(Result); }
            }
            if (!_roomRace && Time.unscaledTime >= _nextLook) { _nextLook = Time.unscaledTime + 0.15f; LookAhead(); }
            if (State == Phase.Over && !_shownResult && Time.time > _overAt + 3.5f) { _shownResult = true; if (_roomRace) { _finishedSeen = Sim.Racers.Count(r => r.Finished); Result = Sim.Result(); } if (SmokeMode.RaceEvent == null || !RaceReview.Busy) _hud.ShowResult(Result); }
        }

        /// <summary>At race speed a slow phone may not have built the road ahead yet. Then the race stands still for everyone, the clock too, until it is there.</summary>
        void LookAhead()
        {
            if (!_drive.Active) return; var me = Sim.Player; float ahead = Mathf.Min(Corridor.Length - 5f, me.S + 25f + me.V * 0.9f); Pose(ahead, me.Lat, out var at, out _);
            bool there = me.V < 8f || Physics.Raycast(at + Vector3.up * 3f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore);
            if (!there && !_waiting) { _waiting = true; _since = Time.unscaledTime; Time.timeScale = 0f; Debug.Log($"[Race] waiting for the road at {ahead:F0} m"); }
            else if (_waiting && (there || Time.unscaledTime - _since > 12f)) { _waiting = false; if (!RaceReview.Busy) Time.timeScale = 1f; Debug.Log($"[Race] road ready after {Time.unscaledTime - _since:F1} s"); }
        }

        void Compare(float dt)
        {
            if (!Sim.Started) return; _model.V += RaceSim.Pull(_model, Sim.Grip) * dt; _model.S += _model.V * dt; if (!_model.Finished && _model.S >= Sim.Track.FinishS) { _model.FinishTime = Sim.Clock; Debug.Log($"[Race] model finish {Sim.Clock:F2}"); }
            if (Time.time < _nextLog) return; _nextLog = Time.time + 1f; var me = Sim.Player; var c = System.Globalization.CultureInfo.InvariantCulture;
            Debug.Log(string.Format(c, "[Race] t={0:F1} you={1:F0}m {2:F0}kmh gear={3} rpm={4:F0} lat={5:F2} lane={6} | model={7:F0}m {8:F0}kmh | place={9} pending={10}", Sim.Clock, me.S - Sim.Track.StartS, me.V * 3.6f, _car.CurrentGear, _car.Rpm, me.Lat, me.Lane, _model.S - Sim.Track.StartS, _model.V * 3.6f, Sim.PlaceOf(me), _drive.Streamer.PendingWork));
        }

        // ------------------------------------------------------------------------------------------------------------------ ending
        public void Again() { var err = Begin(Event, CarId, Stage, _friends); if (err != null) _drive.Say(err, 6f, Severity.Error); }
        public void ChangeCar() { _hud.ShowResult(null); _menu.Open(Event, CarId, Stage, InRoom); }

        /// <summary>Back to where the player was, in the vehicle they were driving.</summary>
        public void Leave()
        {
            var back = _backVehicle; Clear(); if (!_drive.Active) _drive.Pause(false);
            if (back != null) _drive.Enter(back, _backPos + Vector3.up * 0.3f, _backRot);
        }

        void Clear() { if (_roomRace) { _roomRace = false; Room.Reset(); } ClearScene(); State = Phase.None; Map = null; if (Now == this) Now = null; Sim = null; Result = null; Corridor = null; _car = null; _backVehicle = null; _hud.Show(false); _menu.Close(); _shop.Close(); _board.Close(); if (_waiting) { _waiting = false; Time.timeScale = 1f; } }
        void ClearScene() { foreach (var r in _rivals) if (r.V != null) Destroy(r.V.gameObject); _rivals.Clear(); if (_start != null) _start.Lamps(0, false); }

        /// <summary>Test pages (?smoke=drive&amp;race=street&amp;vehicle=car_saloon_01&amp;stage=0): sets the race up at once and drives it by itself.</summary>
        public void BeginSmoke()
        {
            string own = SmokeMode.VehicleId ?? "car_saloon_01"; RaceShop.Purse = TestPurse.Load($"2|5000|{own}:{SmokeMode.RaceStage}|0,0,0||{own}:{SmokeMode.RaceLook}"); Time.maximumDeltaTime = 0.06f;      // a page without a graphics card draws a frame a second: short steps keep the steering honest
            var err = Begin(RaceEvents.Find(SmokeMode.RaceEvent), SmokeMode.VehicleId ?? "car_saloon_01", SmokeMode.RaceStage); if (err != null) { Debug.LogError("[Race] " + err); return; }
            gameObject.AddComponent<RaceReview>().Init(this, _drive, _hud, _hudMain);
        }
    }
}
