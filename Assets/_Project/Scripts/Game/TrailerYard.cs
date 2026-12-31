using System.Collections.Generic;
using ARO.NetCore;
using ARO.Vehicles;
using ARO.World;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// The bodies of the long trucks in the player's world: which stand where, what the driver is told while reversing up to one, G (or the gold button) to connect and to drop, and which body a job needs. Only the head of a long truck
    /// (VehicleSpec.Head) wakes it; for every other vehicle nothing here runs. A job for such a head: its body waits beside the road near the pickup, the cargo is loaded once the right body is on, and the load is gone after the delivery.
    /// Nothing is asked of the server that a job does not ask already. docs/LONG_TRUCKS.md.
    /// </summary>
    public sealed class TrailerYard : MonoBehaviour
    {
        DrivingSession _s; TrafficManager _traffic; Rigidbody _rb; VehicleController _v; bool _head; readonly List<Trailer> _bodies = new List<Trailer>(); Trailer _on, _near, _left; CouplingState _state; string _load = ""; float _wheelbase = 3.9f, _craneAt; WarehouseStop _atWarehouse; float _next, _placeAt; bool _loggedNear;
        string _jobId; TrailerSpec _need; string _needLoad; TrailerSpots.Spot _spot; TrailerSpec _spotFor; readonly Queue<(TrailerSpec spec, TrailerSpots.Spot spot)> _waiting = new Queue<(TrailerSpec, TrailerSpots.Spot)>();
        /// <summary>The body behind the player's head, or null.</summary>
        public Trailer On => _on;
        /// <summary>The head stands close to a body that it could connect.</summary>
        public bool Beside => _near != null && _state.Near;
        /// <summary>The yard of this world (the review camera and the test pages ask it).</summary>
        public static TrailerYard Current { get; private set; }
        /// <summary>What to tell the other players about it (TrailerNet): nothing without a body.</summary>
        public byte NetBody => _on == null || _on.Now == Trailer.State.Coupling ? (byte)0 : TrailerNet.Pack(_on.Spec.Kind, TrailerNet.LoadIndex(_on.Spec, _on.Load), _on.LegsUp < 0.5f);
        public sbyte NetBend => _on == null ? (sbyte)0 : TrailerNet.PackAngle(_on.Bend);

        /// <summary>Where the body stands that the player's job needs and the head does not pull yet: the first place the car's map leads to (CarNav).</summary>
        public bool Wanted(out Vector2 at, out string name)
        {
            at = default; name = ""; if (!_head || _need == null || _on != null && _on.Spec == _need) return false; name = _need.Name;
            foreach (var b in _bodies) if (b != null && b != _on && b.Spec == _need) { at = new Vector2(b.transform.position.x, b.transform.position.z); return true; }
            if (_spotFor != _need || !_spot.Found) return false; at = new Vector2(_spot.X, _spot.Z); return true;
        }

        public void Init(DrivingSession s, TrafficManager traffic)
        {
            _s = s; _traffic = traffic; Current = this; s.VehicleSpawned += Spawned; s.CargoReady = Ready; BuildPanel();
        }

        static (TrailerSpec spec, string load, float kg) _along;
        /// <summary>The head leaves this map by road (GateKeeper): the body behind it, and what is on it, stand behind it in the next one too.</summary>
        public static void TakeAlong() { var on = Current != null ? Current._on : null; _along = on != null && on.Now == Trailer.State.Coupled ? (on.Spec, on.Load, on.LoadKg) : default; }

        // ---------------------------------------------------------------- the player's vehicle
        void Spawned(VehicleController v)
        {
            if (_v != null) _v.HitchRequested -= ByKey; foreach (var b in _bodies) if (b != null) Destroy(b.gameObject); _bodies.Clear(); _waiting.Clear(); _on = _near = _left = null; _jobId = null; _need = null; _spotFor = null; if (_s.Cam != null) { _s.Cam.towed = null; _s.Cam.CoupleAt = null; } if (_traffic != null) _traffic.PlayerTail = 0f;
            _v = v; var spec = v != null && v.definition != null ? VehicleCatalog.Find(v.definition.id) : null; _head = spec != null && spec.Head && Trailer.PlateOf(v) != null; if (!_head) { Show(false); return; }
            _rb = v.GetComponent<Rigidbody>(); v.HitchRequested += ByKey; _craneAt = 0f; if (_atWarehouse == null) _atWarehouse = FindFirstObjectByType<WarehouseStop>();
            float front = 0f, rear = 0f; int n = 0; foreach (var a in v.axles) { float z = a.left.transform.localPosition.z; if (z > 0f) front = z; else { rear += z; n++; } } _wheelbase = Mathf.Clamp(front - (n > 0 ? rear / n : -3f), 3f, 8f); _placeAt = -1f; Debug.Log($"[Trailer] {v.definition.id} can pull a body");
        }

        /// <summary>Once the head stands on the ground: the body a test page asks for, or the four bodies beside the road for a drive without a job.</summary>
        void Arrive()
        {
            var t = _v.transform; if (_along.spec != null)
            {   // the body came with the head by road from another map
                var a = _along; _along = default; var b = Trailer.Create(a.spec, Trailer.PlateOf(_v).position, Quaternion.Euler(0f, t.eulerAngles.y, 0f)); if (b != null) { _bodies.Add(b); if (!string.IsNullOrEmpty(a.load)) b.SetLoad(a.load, a.kg); b.Couple(_v, true); TakeOn(b); Debug.Log($"[Trailer] {a.spec.Id} came along, load '{a.load}' {a.kg:0} kg"); return; }
            }
            if (SmokeMode.Trailer(out var spec, out var load, out float gap, out float bend))
            {
                var plate = Trailer.PlateOf(_v); var rot = Quaternion.Euler(0f, t.eulerAngles.y + bend, 0f); var back = Quaternion.Euler(0f, t.eulerAngles.y, 0f) * Vector3.back; var p = plate.position + back * Mathf.Max(0f, gap); p.y = _s.Route != null ? _s.Route.GroundY(p.x, p.z, t.position.y) : 0f;
                var b = Trailer.Create(spec, p, rot); if (b == null) return; _bodies.Add(b); if (load != null) b.SetLoad(load, spec.FullOf(load)); if (gap < 0f) { b.Couple(_v, true); TakeOn(b); } return;
            }
            if (SmokeMode.Cargo != null && _s.Route != null)
            {   // test pages only: a job that exists on this page alone (nothing is asked of a server until its cargo is loaded)
                var at = _v.transform.position + _v.transform.forward * 120f; var far = at + _v.transform.forward * 3000f; _s.BeginJob(new ARO.Backend.JobDto { id = "test-job", code = "TEST", cargo_type = SmokeMode.Cargo, cargo_weight_kg = 2000, reward = 900, difficulty = 2, origin = new ARO.Backend.LocationDto { name = "the depot", world_x = at.x, world_z = at.z }, destination = new ARO.Backend.LocationDto { name = "the market", world_x = far.x, world_z = far.z } }, "test-job"); return;
            }
            if (_s.Job != null || SmokeMode.Drive && !SmokeMode.Bodies || _s.Route == null || _s.Route.Model == null) return;
            for (int i = 0; i < TrailerCatalog.All.Count; i++) { var spot = _s.StartedAt == StartPlaces.Depot ? StartPlaces.Bay(_s.Route.Model, i) : default(TrailerSpots.Spot); if (!spot.Found) spot = TrailerSpots.Beside(_s.Route.Model, t.position.x, t.position.z, t.eulerAngles.y, 55f + i * 34f); if (spot.Found && (_s.StartedAt == StartPlaces.Depot && i < StartPlaces.Bays || !Taken(spot))) _waiting.Enqueue((TrailerCatalog.All[i], spot)); }
        }

        bool Taken(TrailerSpots.Spot s) { foreach (var b in _bodies) if (b != null && Flat(b.transform.position, s) < 22f) return true; foreach (var w in _waiting) if (Mathf.Sqrt((w.spot.X - s.X) * (w.spot.X - s.X) + (w.spot.Z - s.Z) * (w.spot.Z - s.Z)) < 22f) return true; return false; }
        static float Flat(Vector3 p, TrailerSpots.Spot s) => Mathf.Sqrt((p.x - s.X) * (p.x - s.X) + (p.z - s.Z) * (p.z - s.Z));

        /// <summary>Puts a body on its place once the ground there is built and the player is not standing on it; false: try again later.</summary>
        bool Place(TrailerSpec spec, TrailerSpots.Spot s, out Trailer made)
        {
            made = null; var at = new Vector3(s.X, s.Y, s.Z); float d = Flat(_v.transform.position, s); if (d > 260f) return false; var yaw = Quaternion.Euler(0f, s.YawDeg, 0f); var end = at + yaw * Vector3.back * 8.2f; if (Vector3.Distance(_v.transform.position, at + yaw * Vector3.back * 5f) < 13f) return false;
            if (_s.Streamer == null || !_s.Streamer.GroundBelow(at, _v.transform, out float y0, s.Y + 1.5f) || !_s.Streamer.GroundBelow(end, _v.transform, out float y1, s.Y + 2.5f) || Mathf.Abs(y0 - s.Y) > 0.8f) return false;
            var nose = new Vector3(at.x, y0, at.z); end.y = y1; made = Trailer.Create(spec, nose, Quaternion.LookRotation(nose - end, Vector3.up)); if (made == null) return true; _bodies.Add(made); Debug.Log(System.FormattableString.Invariant($"[Trailer] {spec.Id} waits at ({nose.x:F1},{nose.y:F2},{nose.z:F1}) yaw={s.YawDeg:F0} away={d:F0}")); return true;
        }

        // ---------------------------------------------------------------- each frame
        void Update()
        {
            if (!_head || _v == null) return; bool live = _s.Active && !_s.Holding; if (!live) { Show(false); return; }
            if (_placeAt < 0f) { _placeAt = Time.time; Arrive(); }
            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.1f; FollowJob(); if (_waiting.Count > 0) { var w = _waiting.Dequeue(); if (!Place(w.spec, w.spot, out _) && Flat(_v.transform.position, w.spot) < 1500f) _waiting.Enqueue(w); }
                _near = null; _state = default; float best = 1e9f; if (_on == null) foreach (var b in _bodies) { if (b == null || b == _left && !_v.Reversing) continue; var m = b.Measure(_v); if (m.Near && Mathf.Abs(m.Back) < best) { best = Mathf.Abs(m.Back); _near = b; _state = m; } }
                if (_near != null && !_loggedNear) { _loggedNear = true; Debug.Log(System.FormattableString.Invariant($"[Trailer] near {_near.Spec.Id} back={_state.Back:F1} side={_state.Side:F2} angle={_state.AngleDeg:F0}")); } if (_near == null) _loggedNear = false;
            }
            else if (_near != null && _on == null) _state = _near.Measure(_v);
            if (_s.Cam != null)
            {   // reversing towards a body: the chase view stands beside the cab and looks back over the plate; forward again: the usual place
                bool look = _near != null && _on == null && _state.Near && (_v.Reversing || _s.Cam.CoupleAt.HasValue && _v.SpeedKmh < 4f); if (look) _s.Cam.CoupleAt = Vector3.Lerp(Trailer.PlateOf(_v).position, _near.Pin.position, 0.5f); else if (_s.Cam.CoupleAt.HasValue && (_on == null || _on.Now == Trailer.State.Coupled && _on.LegsUp > 0.9f || _v.SpeedKmh > 4f)) _s.Cam.CoupleAt = null;
            }
            if (SmokeMode.AutoHitch && _near != null && _on == null && _state.Ready && _v.SpeedKmh < 1f) Press();
            _v.SteerLimitDeg = LongSteer.LimitDeg(_v.SpeedKmh, _wheelbase, LongSteer.Pull(_on != null, _on != null ? _on.LoadKg / _on.Spec.MaxLoadKg : 0f));
            if (_left != null && (Trailer.PlateOf(_v).position - _left.Pin.position).sqrMagnitude > 64f) { if (_s.Cam != null && _on == null) _s.Cam.towed = null; _left = null; }      // only now does the camera come in again: until here it stood behind the body
            if (SmokeMode.Crane && _on != null && _on.Now == Trailer.State.Coupled) { if (_craneAt <= 0f) _craneAt = Time.time + 6f; else if (Time.time > _craneAt && _on.Load == "" && !_on.Hanging) _on.Receive("container", 24000f, 7f, 14f); }
            Panel(); if (SmokeMode.Drive) Report();
        }

        /// <summary>
        /// The last metres: the head rolls back at a walking pace that falls with the distance, and once the pin is in the jaw the head stands, as the jaw of a real one stops it. The driver only steers. Forward, and anywhere but straight in
        /// front of a waiting body, nothing is held back.
        /// </summary>
        void FixedUpdate()
        {
            if (!_head || _rb == null || _near == null || _on != null || _rb.isKinematic || !_v.Reversing) return; var m = _near.Measure(_v); if (!m.Near || m.Back > 9f || Mathf.Abs(m.Side) > 1.5f) return;
            float back = -Vector3.Dot(_rb.linearVelocity, _v.transform.forward), most = m.Back > 0.03f ? Mathf.Clamp(0.32f + m.Back * 0.28f, 0.32f, 2.4f) : 0f; if (back > most) _rb.AddForce(_v.transform.forward * Mathf.Min((back - most) / Time.fixedDeltaTime, 26f), ForceMode.Acceleration);
        }

        float _nextLog;
        /// <summary>Test pages only: where the two stand, once a second (the browser test reads it).</summary>
        void Report()
        {
            if (Time.unscaledTime < _nextLog) return; _nextLog = Time.unscaledTime + 1f;
            if (_on != null) { var a = _on.transform.eulerAngles; float Signed(float d) => d > 180f ? d - 360f : d; Debug.Log(System.FormattableString.Invariant($"[Trailer] t={Time.time:F1} {_on.Now} {_on.Spec.Id} kg={_on.TotalKg:F0} legs={_on.LegsUp:F2} bend={_on.Bend:F1} nod={Signed(a.x):F1} lean={Signed(a.z):F1} gap={Vector3.Distance(_on.Pin.position, Trailer.PlateOf(_v).position):F3} kmh={_v.SpeedKmh:F1} gear={_v.CurrentGear}")); }
            else if (_near != null) Debug.Log(System.FormattableString.Invariant($"[Trailer] t={Time.time:F1} reversing back={_state.Back:F2} side={_state.Side:F2} angle={_state.AngleDeg:F1} ready={_state.Ready} kmh={_v.SpeedKmh:F1}"));
        }

        /// <summary>The job in hand: which body it needs, a place for it near the pickup, and the load once the server has started the job.</summary>
        void FollowJob()
        {
            var job = _s.Job; string id = job != null ? _s.AssignmentId ?? job.id : null;
            if (id != _jobId)
            {
                _jobId = id; _need = null; _spotFor = null; if (job != null)
                {
                    _need = TrailerCatalog.ForCargo(job.cargo_type, job.cargo_image, out _needLoad); Debug.Log($"[Trailer] the job's cargo '{job.cargo_type}' needs {_need.Id} ({_needLoad})");
                    if (_on == null || _on.Spec != _need) _s.Say($"This job needs a {_need.Name.ToLowerInvariant()}. One waits near {job.origin.name}.", 7f);
                }
                else if (_on != null && _on.Load != "") _on.SetLoad("", 0f);                       // delivered or given up: the body is empty again
            }
            if (_need == null) return;
            if (_s.Phase == JobPhase.ToDestination) { if (_on != null && _on.Spec == _need && _on.Load != _needLoad) _on.SetLoad(_needLoad, TrailerCatalog.LoadKg(_need, _needLoad, job.cargo_weight_kg)); return; }
            if (_s.Phase == JobPhase.ToPickup && (_on == null || _on.Spec != _need) && _spotFor != _need && _s.DistanceToTarget < 240f && _s.Route != null && _s.Route.Model != null)
            {
                foreach (var b in _bodies) if (b != null && b.Spec == _need && b.Now == Trailer.State.Parked && Vector2.Distance(new Vector2(b.transform.position.x, b.transform.position.z), new Vector2((float)job.origin.world_x, (float)job.origin.world_z)) < 60f) { _spotFor = _need; return; }
                if (_s.Desk is ContractDesk)
                {   // a contract starts in the depot: the body stands in its bay there
                    for (int i = 0; i < StartPlaces.Bays; i++) if (TrailerCatalog.All[i] == _need) { var bay = StartPlaces.Bay(_s.Route.Model, i); if (bay.Found) { if (Place(_need, bay, out _)) _spotFor = _need; return; } }
                }
                var spot = TrailerSpots.Beside(_s.Route.Model, (float)job.origin.world_x, (float)job.origin.world_z, _v.transform.eulerAngles.y); if (spot.Found && Place(_need, spot, out _)) _spotFor = _need;
            }
        }

        /// <summary>DrivingSession asks before it loads or hands over the cargo of a job.</summary>
        bool Ready(JobPhase phase)
        {
            if (!_head || _need == null) return true; if (_on != null && _on.Spec == _need && _on.Now == Trailer.State.Coupled) return true;
            if (_need != null && !VehicleModelFactory.HasTrailer(_need.Id)) return true; return false;             // a build without the bodies must not lock the job
        }

        // ---------------------------------------------------------------- G and the gold button
        /// <summary>G also answers the offer of help on the road (RoadsideHelp): while that is asked, the key is not the body's. The gold button always is.</summary>
        public static bool HelpAsks { get { if (_help == null) _help = FindFirstObjectByType<RoadsideHelp>(); return _help != null && _help.Stage != HelpStage.None; } }
        static RoadsideHelp _help;
        void ByKey() { if (!HelpAsks) Press(); }

        public void Press()
        {
            if (!_head || _v == null || !_s.Active) return;
            if (_on != null)
            {
                if (_on.Now != Trailer.State.Coupled) return; if (_on.Hanging) { _s.Say("Wait until the crane is done.", 3f, Severity.Warning); return; } if (_v.SpeedKmh > 2f) { _s.Say("Stop first, then drop the body.", 3f, Severity.Warning); return; }
                if (_s.Phase == JobPhase.ToDestination) { _s.Say("Deliver the cargo first.", 3f, Severity.Warning); return; }
                _on.Drop(); _s.Say("Legs coming down. Wait, then drive out slowly.", 4f); return;
            }
            if (_near == null) { if (_atWarehouse != null && _atWarehouse.At != null) return; _s.Say("Reverse up to a body to connect it.", 3f); return; }
            if (!_state.Ready) { _s.Say(_state.Hint, 3f); return; }
            if (_v.SpeedKmh > Coupling.MaxKmh) { _s.Say("Slower, then connect.", 3f, Severity.Warning); return; }
            if (_near.Couple(_v)) TakeOn(_near);
        }

        void TakeOn(Trailer t)
        {
            _on = t; _near = _left = null; _stoodAt = Time.unscaledTime; if (_s.Cam != null) _s.Cam.towed = t.transform; if (_traffic != null) _traffic.PlayerTail = 11.5f;
            t.Coupled += OnCoupled; t.Dropped += OnDropped; if (t.Now == Trailer.State.Coupled) OnCoupled(t);
        }
        void OnCoupled(Trailer t) { bool right = _need == null || t.Spec == _need; _s.Say(right ? t.Spec.Name + " connected." : $"{t.Spec.Name} connected, but this job needs a {_need.Name.ToLowerInvariant()}.", 4f, right ? Severity.Success : Severity.Warning); }
        void OnDropped(Trailer t)
        {
            t.Coupled -= OnCoupled; t.Dropped -= OnDropped; if (_on == t) _on = null; _left = t; if (_s.Cam != null) _s.Cam.CoupleAt = null; if (_traffic != null) _traffic.PlayerTail = 0f; if (_v != null) _s.Say("Body dropped. Drive out slowly.", 4f);
        }

        // ---------------------------------------------------------------- the small panel: what stands behind, how far, how straight
        Canvas _canvas; CanvasGroup _group, _info; float _stoodAt; Text _title, _hint, _metres, _key; RectTransform _dot; Image _dotImage, _button; float _shown; bool _loggedButton; RectTransform _body; TouchLayout _around;
        void BuildPanel()
        {
            _canvas = UIKit.CreateCanvas("TrailerHud", 11); _canvas.transform.SetParent(transform, false); _group = _canvas.gameObject.AddComponent<CanvasGroup>(); _group.alpha = 0f; _group.blocksRaycasts = false; var c = _canvas.transform;
            var p = UIGfx.Panel(c, "Body", new Color(0.035f, 0.035f, 0.04f, 0.90f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-330f, 150f), new Vector2(330f, 262f)).transform;
            _body = (RectTransform)p; _info = p.gameObject.AddComponent<CanvasGroup>(); _info.blocksRaycasts = false; UIGfx.Panel(p, "Edge", Brand.Gold, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(14f, 18f), new Vector2(18f, -18f), true);
            _title = UIKit.Label(p, "", 17, Brand.Gold, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(34f, -40f), new Vector2(-210f, -14f)); _hint = UIKit.Label(p, "", 24, Color.white, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(34f, -74f), new Vector2(-205f, -38f)); _hint.horizontalOverflow = HorizontalWrapMode.Overflow;
            var track = UIGfx.Panel(p, "Track", new Color(1f, 1f, 1f, 0.16f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(34f, 20f), new Vector2(434f, 26f), true).transform; UIGfx.Panel(track, "Middle", new Color(1f, 1f, 1f, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-28f, -5f), new Vector2(28f, 5f), true);
            _dotImage = UIGfx.Shape(track, "Dot", UIGfx.Disc, Brand.Gold, Vector2.zero, 24f, new Vector2(0.5f, 0.5f)); _dot = _dotImage.rectTransform;
            var b = new GameObject("Btn_Hitch", typeof(RectTransform), typeof(Image), typeof(Button)); b.transform.SetParent(c, false); var rt = (RectTransform)b.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(1f, 0.5f); rt.anchoredPosition = new Vector2(314f, 206f); rt.sizeDelta = new Vector2(176f, 80f);
            _button = b.GetComponent<Image>(); _button.sprite = UIGfx.Glass; _button.type = Image.Type.Sliced; var bt = b.GetComponent<Button>(); bt.targetGraphic = _button; bt.onClick.AddListener(Press);
            _metres = UIKit.Label(b.transform, "", 26, Brand.Ink, TextAnchor.MiddleCenter, new Vector2(0f, 0.28f), Vector2.one, Vector2.zero, Vector2.zero); _metres.fontStyle = FontStyle.Bold; _key = UIKit.Label(b.transform, "", 15, Brand.Ink, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1f, 0.36f), new Vector2(0f, 6f), Vector2.zero);
        }

        void Show(bool on) { if (_group == null) return; if (on) TouchControls.Quiet(); _shown = Mathf.MoveTowards(_shown, on ? 1f : 0f, Time.unscaledDeltaTime * 5f); _group.alpha = _shown; _group.blocksRaycasts = _group.interactable = on; if (_canvas.enabled != _shown > 0f) _canvas.enabled = _shown > 0f; }

        /// <summary>With the controls of a phone on the screen the words and the button stand between them, as large as a finger needs (NetCore/HitchPanel.cs); with keys they stand at the bottom.</summary>
        void Fit()
        {
            var l = TouchControls.Around; if (l == _around) return; _around = l; var b = (RectTransform)_button.transform; float right;
            if (l == null) { At(_body, 0.5f, -330f, 150f, 660f, 112f, 1f); At(b, 0.5f, 138f, 166f, 176f, 80f, 1f); right = -210f; }
            else
            {
                float u = TouchControls.PixelsPerPoint / Hud.PixelsPerUnit; var (w, k) = HitchPanel.Place(l); float s = w.H * u / 112f, z = k.H * u / 80f; At(_body, 0f, w.Left * u, w.Bottom * u, w.W * u / s, 112f, s); At(b, 0f, k.Left * u, k.Bottom * u, k.W * u / z, 80f, z); right = -16f;
                Debug.Log(System.FormattableString.Invariant($"[Touch] hitch words={w.X:0},{w.Y:0},{w.W:0},{w.H:0} button={k.X:0},{k.Y:0},{k.W:0},{k.H:0}"));
            }
            _title.rectTransform.offsetMax = new Vector2(right, -14f); _hint.rectTransform.offsetMax = new Vector2(right, -38f); _metres.rectTransform.anchorMin = new Vector2(0f, l == null ? 0.28f : 0f);
        }
        static void At(RectTransform t, float anchor, float x, float y, float w, float h, float scale) { t.anchorMin = t.anchorMax = new Vector2(anchor, 0f); t.pivot = Vector2.zero; t.anchoredPosition = new Vector2(x, y); t.sizeDelta = new Vector2(w, h); t.localScale = new Vector3(scale, scale, 1f); }

        void Panel()
        {
            Fit(); if (SmokeMode.Orbit != null) { Show(false); return; }
            if (_on != null)
            {   // connected: a word while the legs move, and the way to drop it once the truck stands
                bool busy = _on.Now != Trailer.State.Coupled || _on.LegsUp < 1f, still = _v.SpeedKmh < 1.5f && _s.Phase != JobPhase.ToDestination; if (busy || !still) _stoodAt = Time.unscaledTime; Show(busy || still); if (!busy && !still) return;
                _info.alpha = Mathf.MoveTowards(_info.alpha, busy || Time.unscaledTime - _stoodAt < 4f ? 1f : 0f, Time.unscaledDeltaTime * 3f);      // after a moment only the button stays, so that the road and the wheel are free
                _title.text = _on.Spec.Name.ToUpperInvariant() + (_on.LoadKg > 0f ? $"   {_on.LoadKg / 1000f:0} T" : "   EMPTY"); _hint.text = _on.Now == Trailer.State.Coupling ? "Connecting" : _on.Now == Trailer.State.Dropping ? "Legs going down" : _on.LegsUp < 1f ? "Legs going up" : "Connected";
                float g = _on.Now == Trailer.State.Coupling ? 0f : _on.LegsUp; _dot.anchoredPosition = new Vector2(Mathf.Lerp(-188f, 188f, g), 0f); _dotImage.color = Brand.Good; Key(!busy, "DROP"); return;
            }
            if (_near == null || !_state.Near) { Show(false); return; }
            _info.alpha = 1f; Show(true); _title.text = _near.Spec.Name.ToUpperInvariant() + (_need != null && _near.Spec != _need ? "   NOT FOR THIS JOB" : ""); _hint.text = _state.Hint; _dot.anchoredPosition = new Vector2(Mathf.Clamp(_state.Side / 3f, -1f, 1f) * 188f, 0f); _dotImage.color = Mathf.Abs(_state.Side) <= Coupling.MaxSideM ? Brand.Good : Brand.Gold; Key(_state.Ready, "CONNECT");
        }

        void Key(bool on, string word)
        {
            _button.color = on ? Brand.Gold : new Color(1f, 1f, 1f, 0.08f); _metres.color = _key.color = on ? Brand.Ink : new Color(1f, 1f, 1f, 0.35f); _metres.text = word; _key.text = _around != null || Application.isMobilePlatform ? "" : "G";
            if (on && !_loggedButton) { _loggedButton = true; var k = new Vector3[4]; ((RectTransform)_button.transform).GetWorldCorners(k); Debug.Log(System.FormattableString.Invariant($"[Trailer] button {word} x={(k[0].x + k[2].x) * 0.5f / Screen.width:0.000} y={1f - (k[0].y + k[2].y) * 0.5f / Screen.height:0.000}")); }
        }

        void OnDestroy() { if (Current == this) Current = null; if (_v != null) _v.HitchRequested -= ByKey; if (_s != null) { _s.VehicleSpawned -= Spawned; if (_s.CargoReady == Ready) _s.CargoReady = null; } }
    }
}
