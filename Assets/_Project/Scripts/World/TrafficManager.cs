using System.Collections.Generic;
using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.World
{
    /// <summary>
    /// Drives ambient traffic along a RouteDefinition using the unit-tested TrafficSim (IDM car following, two-way lanes,
    /// spawn/despawn windows around the player). Vehicles are pooled kinematic bodies: the player can collide with them
    /// (and takes damage via VehicleController), and traffic brakes for the player in the same lane.
    /// A route whose data asks for network traffic (traffic.network, the Kano city) runs NetTrafficSim instead: every road and roundabout carries traffic, vehicles turn at junctions, give way
    /// when joining a road or entering a roundabout (docs/TRAFFIC_NETWORK_PROPOSAL.md, approved by the owner on 2026-11-22). Every other route keeps the single-corridor model, unchanged.
    /// Traffic lights are NOT implemented.
    /// </summary>
    public class TrafficManager : MonoBehaviour
    {
        public RouteDefinition route;
        public Transform player;
        public Material bodyTemplate;
        public float laneOffset = 3.2f;             // legacy fixed offset, used only when the route has no cross-section data
        public QualityTier tier;                    // when set, density and agent cap come from the tier (scaled by the route's traffic spec)
        [Range(0, 2)] public int quality = 1;          // 0 low, 1 medium, 2 high (set from QualitySettings by ApplyQuality)

        public int ActiveCount => _views.Count;
        public int PooledCount => _pooled;

        /// <summary>A computer driver did something the player may hear or see (TrafficVoices): the reaction, the vehicle and its body.</summary>
        /// <summary>The lanes the traffic drives on, and its style; null on a road without side roads (the street sellers stand where it waits).</summary>
        public void StopOften(float times) { if (_net != null) _net.StopOften = times; }
        public TrafficNet Lanes => _net?.Net; public bool Busy => _net != null && _net.Style.Weaves;
        /// <summary>A danfo is going to stop for passengers, and then stands there (the crowd shows the people).</summary>
        public event System.Action<NetTrafficSim.PassengerCall> PassengerStop;
        public event System.Action<Reaction, Transform, TrafficModelFactory.Body> Reacted;
        public event System.Action<Transform> Gone;      // the vehicle went back to the pool
        MotorcycleRule Rule => ARO.Core.RuntimeSettings.TestSmallMotorcycles ? new MotorcycleRule(new[] { -1e6f, -1e6f, 1e6f, -1e6f, 1e6f, 1e6f, -1e6f, 1e6f }) : MotorcycleRule.For(route != null ? route.Spec : null);
        DrivingStyle Style => DrivingStyle.For(ARO.Core.RuntimeSettings.TestDrivingStyle ?? route.Spec?.traffic?.style);

        TrafficSim _sim;
        NetTrafficSim _net;        // network traffic (traffic.network routes only)
        readonly Dictionary<int, View> _views = new Dictionary<int, View>();
        readonly Dictionary<string, Stack<View>> _pool = new Dictionary<string, Stack<View>>(); int _pooled;   // by model, so a returned saloon is a saloon again
        public bool ModelsReady => _modelsReady;
        /// <summary>Review pictures only: new vehicles of the fitting kind take this model. Null in the game.</summary>
        public string Prefer { get; set; }
        /// <summary>Whether the ground under a moving vehicle is built yet (further out the traffic drives over ground that is still to come).</summary>
        public static bool Grounded(Transform t)
        {
            int n = Physics.RaycastNonAlloc(t.position + Vector3.up * 1.5f, Vector3.down, Under, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!Under[i].collider.transform.IsChildOf(t)) return true; return false;
        }
        static readonly RaycastHit[] Under = new RaycastHit[8];
        /// <summary>The nearest moving vehicle of a model (any when null), for the review pictures.</summary>
        public Transform Nearest(Vector3 to, string model, float within, out string found)
        {
            Transform best = null; float d = within * within; found = null;
            foreach (var v in _views.Values) { if (v.body == null || model != null && v.body.Model.Id != model) continue; float q = (v.go.transform.position - to).sqrMagnitude; if (q < d && Grounded(v.go.transform)) { d = q; best = v.go.transform; found = v.body.Model.Id; } }
            return best;
        }
        /// <summary>The vehicles near a place, as the people of the street see them (CrowdMotion).</summary>
        public void Seen(Vector3 eye, float within, List<CrowdThreat> into)
        {
            foreach (var v in _views.Values)
            {
                if (v.body == null) continue; var t = v.go.transform; var p = t.position; if ((p - eye).sqrMagnitude > within * within) continue; var f = t.forward; float n = Mathf.Sqrt(f.x * f.x + f.z * f.z); if (n < 0.3f) continue; var m = v.body.Model;
                into.Add(new CrowdThreat { X = p.x, Y = p.y - v.lift, Z = p.z, Fx = f.x / n, Fz = f.z / n, Speed = v.speed, Turn = v.spin, Half = m.Size.x * 0.5f, Front = m.Centre.z + m.Size.z * 0.5f, Rear = m.Size.z * 0.5f - m.Centre.z });
            }
        }
        bool _modelsReady;                          // the traffic models are read one a frame when the drive starts; until then nothing is spawned from them
        float[] _limits;           // per segment speed limit (m/s)
        float[] _cum;
        MaterialPropertyBlock _mpb;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");

        class View { public GameObject go; public Rigidbody rb; public Renderer[] renders; public string key; public float lift; public int lamps; public TrafficModelFactory.Body body; public TrafficLampState state; public int signal; public Vector3 last; public float front, rear, half; public int turn; public float speed, spin, yaw; public int gap; }

        static readonly Color[] CarColours = { new Color(.75f,.75f,.78f), new Color(.1f,.1f,.12f), new Color(.7f,.12f,.1f), new Color(.15f,.3f,.6f), new Color(.9f,.9f,.9f), new Color(.25f,.45f,.3f) };

        /// <summary>The detail of the vehicles follows the quality the game picked for the device, not only the engine's own setting.</summary>
        void TierQuality() { if (tier != null) quality = tier.Name == "low" ? 0 : tier.Name == "high" ? 2 : 1; }

        public void ApplyQuality()
        {
            int q = QualitySettings.GetQualityLevel(), n = QualitySettings.names.Length;
            quality = n <= 1 ? 1 : Mathf.Clamp(Mathf.RoundToInt(2f * q / (n - 1)), 0, 2);
            TierQuality(); var cfg = _sim != null ? _sim.Cfg : _net != null ? _net.Cfg : null;
            if (cfg == null) return;
            if (tier != null) { cfg.DensityPerKmPerDir = tier.TrafficDensity * (route.Spec?.traffic?.densityScale ?? 1f) * (_net != null ? 2.4f : 1f); cfg.MaxAgents = tier.MaxTrafficAgents; return; }
            cfg.DensityPerKmPerDir = quality == 0 ? 3f : quality == 1 ? 5f : 8f;
            cfg.MaxAgents = quality == 0 ? 20 : quality == 1 ? 40 : 80;
        }

        System.Collections.IEnumerator Start()
        {
            TierQuality(); TrafficModelFactory.Quality = quality; foreach (var id in TrafficFleet.Models) { if (id == MotorcycleRule.Small && Rule == null) continue; TrafficModelFactory.Load(id); yield return null; }      // one a frame: reading a model takes some tens of milliseconds on a phone
            _modelsReady = true; Begin();
        }

        void Begin()
        {
            if (route == null || route.nodes.Length < 2) { enabled = false; return; }
            route.Rebuild(); _mpb = new MaterialPropertyBlock();
            if (route.Model != null && route.Spec?.traffic != null && route.Spec.traffic.network)
            {
                var t0 = Time.realtimeSinceStartup; var net = TrafficNet.Build(route.Model, route.Spec.traffic.speedLimitScale);
                _net = new NetTrafficSim(net, new TrafficConfig { Seed = route.seed, Style = Style, Motorcycles = Rule }.Town()); ApplyQuality(); var r0 = route; _net.Kerbside = p => Mathf.Abs(r0.GroundY(p.X, p.Z, p.Y) - p.Y) < 0.6f;      // people wait beside the road, never on the rail of a bridge or in a ditch
                Debug.Log($"[TrafficNet] {route.Spec.routeId}: drivers {_net.Style.Name}; {net.Lanes.Count} lanes and junction connectors, built in {(Time.realtimeSinceStartup - t0) * 1000f:0} ms; cap {_net.Cfg.MaxAgents} vehicles");
                return;
            }
            _cum = new float[route.nodes.Length];
            for (int i = 1; i < route.nodes.Length; i++) _cum[i] = _cum[i - 1] + Vector3.Distance(route.nodes[i - 1].position, route.nodes[i].position);
            _limits = new float[route.nodes.Length - 1];
            for (int i = 0; i < _limits.Length; i++) _limits[i] = LimitFor(route.nodes[i]);
            _sim = new TrafficSim(route.TotalLength, new TrafficConfig { Seed = route.seed, Style = Style });
            _sim.SpeedLimit = s => _limits[Mathf.Clamp(SegIndex(s), 0, _limits.Length - 1)];
            ApplyQuality();
        }

        /// <summary>
        /// Smoke pages only (?smoke=drive&start=... or &site=...): traffic starts with the player at the beginning of the route, so cars are spawned 350 to 800 m ahead of s = 0, and a test truck placed part way along
        /// the route lands on one of them (CI runs 319 and 321 froze it 0.9 m above the road, perched on a car, at 398 m). Clearing the agents lets the sim spawn around the new position instead
        /// (never closer than 350 m ahead or 120 m behind). The next Sync returns their bodies to the pool.
        /// </summary>
        public void ClearAgents() { if (_sim != null) _sim.Agents.Clear(); if (_net != null) _net.Agents.Clear(); }

        int SegIndex(float s) { int i = 0; while (i < _cum.Length - 2 && s > _cum[i + 1]) i++; return i; }

        /// <summary>Speed limit in m/s: zone sets the base, surface condition scales it (damaged roads are slower).</summary>
        public static float LimitFor(RouteNode n)
        {
            float v;
            switch (n.zone)
            {
                case ZoneType.Urban: v = 11f; break;          // ~40 km/h
                case ZoneType.Commercial: v = 9f; break;      // ~32 km/h, markets and stalls
                case ZoneType.Industrial: v = 14f; break;
                case ZoneType.Rural: v = 20f; break;
                default: v = 25f; break;                      // highway ~90 km/h
            }
            return v * (n.surface == RoadSurface.Damaged ? 0.55f : n.surface == RoadSurface.Worn ? 0.85f : 1f);
        }

        float _nextTrafficLog; readonly HashSet<int> _alive = new HashSet<int>(); long _spent, _drawn; int _shown, _steps;
        /// <summary>Metres the player's vehicle is longer than a single vehicle (a long truck with its body on): the drivers behind keep clear of its end.</summary>
        [System.NonSerialized] public float PlayerTail;
        /// <summary>What the traffic costs the processor since the last time this was asked, in thousandths of a second (the test log): for each picture, and for each of the fifty steps of a second.</summary>
        string Cost() { float k = 1000f / System.Diagnostics.Stopwatch.Frequency; string s = $"ms={_drawn * k / Mathf.Max(1, Time.frameCount - _shown):0.00} step={_spent * k / Mathf.Max(1, _steps):0.00}"; _spent = _drawn = 0; _steps = 0; _shown = Time.frameCount; return s; }
        void FixedUpdate() { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Tick(); _steps++; _spent += System.Diagnostics.Stopwatch.GetTimestamp() - t; }
        void Tick()
        {
            if (!_modelsReady) return;
            if (_net != null) { NetStep(); return; }
            if (_sim == null) return;
            if (Time.unscaledTime >= _nextTrafficLog && !string.IsNullOrEmpty(Application.absoluteURL) && Application.absoluteURL.Contains("smoke="))
            {   // smoke pages only: how many traffic bodies are alive and whether they carry the shared lit lamp materials (CI reads this)
                _nextTrafficLog = Time.unscaledTime + 5f; int lamps = 0; foreach (var v in _views.Values) lamps += v.lamps;
                Debug.Log($"[Traffic] active={_views.Count} pooled={_pooled} lampBoxes={lamps} lampMaterials={(StreetLightSystem.TrafficHead != null ? "ok" : "none")} glow={TrafficGlow.Burning} {Cost()}");
            }
            float ps = player != null ? route.Project(player.position, out _) : 0f;
            if (player != null)
            {
                var tan = route.TangentAt(ps);
                int dir = Vector3.Dot(player.forward, tan) >= 0f ? 1 : -1;
                float speed = player.TryGetComponent(out Rigidbody prb) ? prb.linearVelocity.magnitude : 0f;
                _sim.SetPlayer(ps, speed, dir, 8f + PlayerTail);
            }
            _sim.Step(Time.fixedDeltaTime, ps);
            Sync();
        }

        float _nextNetLog;
        void NetStep()
        {
            if (player != null)
            {
                var f = player.forward; float speed = player.TryGetComponent(out Rigidbody prb) ? prb.linearVelocity.magnitude : 0f;
                _net.SetPlayer(player.position.x - f.x * PlayerTail * 0.5f, player.position.z - f.z * PlayerTail * 0.5f, f.x, f.z, speed, 8f + PlayerTail);
            }
            else { var p0 = route.PositionAt(0f); _net.ClearPlayer(); _net.SetPlayerPosition(p0.x, p0.z); }
            _net.Step(Time.fixedDeltaTime);
            if (Time.unscaledTime >= _nextNetLog && !string.IsNullOrEmpty(Application.absoluteURL) && Application.absoluteURL.Contains("smoke="))
            {   // smoke pages only: where the traffic is (the CI city drives read this)
                _nextNetLog = Time.unscaledTime + 5f; var st = _net.Stats(); int lamps = 0; foreach (var v in _views.Values) lamps += v.lamps;
                Debug.Log($"[Traffic] active={_views.Count} pooled={_pooled} lampBoxes={lamps} lampMaterials={(StreetLightSystem.TrafficHead != null ? "ok" : "none")} glow={TrafficGlow.Burning} {Cost()}");
                Debug.Log($"[TrafficNet] agents={st.Agents} main={st.OnMain} roads={st.OnRoads} rings={st.OnRings} junctions={st.InJunctions} waiting={st.Waiting} target={_net.Target} cutins={_net.CutIns} squeezes={_net.Squeezes} stops={_net.PassengerStops} horns={_net.Horns}");
            }
            var alive = _alive; alive.Clear();
            foreach (var a in _net.Agents)
            {
                alive.Add(a.Id); _net.Pose(a, out var p, out var fw);
                var pos = new Vector3(p.X, p.Y, p.Z); var rot = Quaternion.LookRotation(new Vector3(fw.X, 0f, fw.Z), Vector3.up);
                if (!_views.TryGetValue(a.Id, out var v)) { v = Rent(a.Kind, a.Id, pos, rot, a.Small); _views[a.Id] = v; }
                pos.y += v.lift; v.signal = SignalOf(a);
                Place(v, pos, rot); a.NoRoad = v.gap >= 2;
            }
            while (_net.Calls.Count > 0) PassengerStop?.Invoke(_net.Calls.Dequeue());
            while (_net.Reactions.Count > 0) { var r = _net.Reactions.Dequeue(); if (_views.TryGetValue(r.Agent, out var w)) Reacted?.Invoke(r, w.go.transform, w.body); }
            List<int> gone = null;
            foreach (var id in _views.Keys) if (!alive.Contains(id)) (gone ?? (gone = new List<int>())).Add(id);
            if (gone != null) foreach (var id in gone) { Return(_views[id]); _views.Remove(id); }
        }

        /// <summary>The indicator of a vehicle that turns at the junction it is in or comes to: it starts about thirty metres before.</summary>
        int SignalOf(NetAgent a)
        {
            var lanes = _net.Net.Lanes; var l = a.Lane >= 0 && a.Lane < lanes.Count ? lanes[a.Lane] : null; if (l == null) return 0; if (l.Kind != NetLaneKind.Connector) { if (a.Next < 0 || a.Next >= lanes.Count || a.ToGo > 30f) return 0; l = lanes[a.Next]; }
            switch (l.Move) { case NetMove.Left: case NetMove.UTurn: return -1; case NetMove.Right: case NetMove.RingExit: return 1; default: return 0; }
        }

        void Sync()
        {
            var alive = _alive; alive.Clear();
            foreach (var a in _sim.Agents)
            {
                alive.Add(a.Id);
                if (!_views.TryGetValue(a.Id, out var v)) { v = Rent(a); _views[a.Id] = v; }
                float centre = a.S - a.Dir * a.P.Length * 0.5f;                  // agent S is the front bumper
                Vector3 tan = route.TangentAt(centre) * a.Dir;
                Vector3 right = Vector3.Cross(Vector3.up, tan);
                float off = route.Model != null ? route.LaneOffset(centre, a.Id) : laneOffset;   // centre of a real lane (multi-lane roads spread by agent id)
                Vector3 pos = route.PositionAt(centre) + right * off;            // drive on the right of own direction of travel
                pos.y += v.lift;
                Place(v, pos, Quaternion.LookRotation(tan, Vector3.up));
            }
            List<int> gone = null;
            foreach (var id in _views.Keys) if (!alive.Contains(id)) (gone ?? (gone = new List<int>())).Add(id);
            if (gone != null) foreach (var id in gone) { Return(_views[id]); _views.Remove(id); }
        }

        View Rent(TrafficAgent a)
        {
            var centre = a.S - a.Dir * a.P.Length * 0.5f; var tan = route.TangentAt(centre) * a.Dir;
            return Rent(a.Kind, a.Id, route.PositionAt(centre), Quaternion.LookRotation(tan, Vector3.up));
        }

        View Rent(TrafficKind kind, int id, Vector3 pos, Quaternion rot, bool small = false)
        {
            var look = TrafficFleet.For(kind, id, _net != null, small); if (Prefer != null && kind == (Prefer.StartsWith("truck") ? TrafficKind.Truck : Prefer.StartsWith("bus") || Prefer.StartsWith("van_danfo") ? TrafficKind.Minibus : Prefer.StartsWith("okada") ? TrafficKind.Motorcycle : TrafficKind.Car)) look = new TrafficFleet.Look(Prefer); var model = TrafficModelFactory.Load(look.Model); string key = model != null ? look.Model : "box_" + kind; View v = null;
            if (_pool.TryGetValue(key, out var free)) while (free.Count > 0 && v == null) { _pooled--; var c = free.Pop(); if (c.go != null) v = c; }
            Color? paint = look.OwnPaint ? (Color?)null : new Color(look.R, look.G, look.B);
            if (v == null) v = model != null ? Build(model, paint) : Build(kind); else if (model != null) TrafficModelFactory.Repaint(v.body, paint);
            v.key = key; v.go.SetActive(true);
            if (model == null) Tint(v, kind == TrafficKind.Taxi || kind == TrafficKind.Minibus ? new Color(0.95f, 0.75f, 0.1f) : CarColours[id % CarColours.Length]);
            // teleport so the kinematic body does not sweep across the world from its old position
            pos.y += v.lift; v.go.transform.SetPositionAndRotation(pos, rot); v.last = pos; v.front = v.rear = 0f; v.turn = id; v.speed = v.spin = 0f; v.gap = 0; v.yaw = rot.eulerAngles.y;
            return v;
        }

        void Return(View v) { Gone?.Invoke(v.go.transform); v.go.SetActive(false); if (!_pool.TryGetValue(v.key, out var s)) _pool[v.key] = s = new Stack<View>(); s.Push(v); _pooled++; }

        /// <summary>
        /// Puts a vehicle where the sim says. The sim follows the road's centre line, but a real road falls away to its sides and dips where it is worn, and a wheel that hangs in the air shows: near the player
        /// the ground under the front and the rear axle is felt for (one ray per vehicle every fifth step), and the body settles on it.
        /// </summary>
        void Place(View v, Vector3 pos, Quaternion rot)
        {
            if (v.body != null)
            {
                if (++v.turn % 5 == 0 && (player == null || (player.position - pos).sqrMagnitude < 150f * 150f))
                {
                    bool front = v.turn % 10 == 0; var at = pos + rot * new Vector3(0f, 0f, front ? v.half : -v.half); float y = front ? v.front : v.rear;
                    int n = Physics.RaycastNonAlloc(new Ray(at + Vector3.up * 0.9f, Vector3.down), Under, 1.8f, ~0, QueryTriggerInteraction.Ignore); float best = float.MinValue;
                    for (int i = 0; i < n; i++) if (Under[i].rigidbody == null) best = Mathf.Max(best, Under[i].point.y);      // the ground only, not another vehicle
                    if (best > float.MinValue) { float d = best - pos.y; y = Mathf.Abs(d - y) > 0.4f ? d : Mathf.Lerp(y, d, 0.5f); if (front) v.front = y; else v.rear = y; }
                }
                if (_net != null && v.turn % 10 == 3 && v.speed > 1f && player != null && (player.position - pos).sqrMagnitude < 130f * 130f)
                {   // a road that is cut off (a bridge without its end): nothing under the place it comes to next, twice running, while there is ground under itself
                    var to = pos + rot * new Vector3(0f, 1.5f, v.half * 1.7f + 3f + v.speed * 0.55f); bool road = false; int n = Physics.RaycastNonAlloc(new Ray(to, Vector3.down), Under, 7f, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) road |= Under[i].rigidbody == null;
                    v.gap = road || !Grounded(v.go.transform) ? 0 : v.gap + 1;
                }
                pos.y += (v.front + v.rear) * 0.5f; rot *= Quaternion.Euler(-Mathf.Atan2(v.front - v.rear, 2f * v.half) * Mathf.Rad2Deg, 0f, 0f);
            }
            v.rb.MovePosition(pos); v.rb.MoveRotation(rot);
            if (v.body != null) { float gone = Vector3.Dot(pos - v.last, rot * Vector3.forward); v.body.Roll(gone); v.state.Step(gone, Time.fixedDeltaTime, v.signal); float y = rot.eulerAngles.y, k = 1f / Time.fixedDeltaTime; v.speed = Mathf.Lerp(v.speed, gone * k, 0.3f); v.spin = Mathf.Lerp(v.spin, Mathf.DeltaAngle(v.yaw, y) * Mathf.Deg2Rad * k, 0.2f); v.yaw = y; } v.last = pos;
        }

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        void Update() { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Lamps(); _drawn += System.Diagnostics.Stopwatch.GetTimestamp() - t; }
        void Lamps()
        {   // the lamps of the traffic follow the street lights' level, as the lamp boxes did
            if (StreetLightSystem.TrafficHead != null && StreetLightSystem.TrafficTail != null) TrafficModelFactory.SetLamps(StreetLightSystem.TrafficHead.GetColor(EmissionId), StreetLightSystem.TrafficTail.GetColor(EmissionId));
            float head = StreetLightSystem.TrafficHead != null ? Mathf.Clamp01(StreetLightSystem.TrafficHead.GetColor(EmissionId).maxColorComponent / 2f) : 0f; var eye = Camera.main != null ? Camera.main.transform.position : player != null ? player.position : Vector3.zero;
            foreach (var v in _views.Values) if (v.body != null) { bool near = (v.go.transform.position - eye).sqrMagnitude < 220f * 220f; v.body.Lights(near && v.state.Brake, near ? v.state.Turn : 0, VehicleLights.Blink, near ? head : 0f, near ? head : 0f); }
        }

        /// <summary>A vehicle of the traffic from a vehicle file. Heavier kinds weigh what the boxes weighed.</summary>
        View Build(TrafficModelFactory.Model model, Color? paint)
        {
            var b = TrafficModelFactory.Create(model, paint, quality, transform); var rb = b.Go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.mass = model.Size.z > 6f ? 9000f : model.Id == "van_danfo_01" ? 3500f : model.Size.x < 1f ? 200f : 1400f;
            return new View { go = b.Go, rb = rb, renders = b.Bodies, body = b, lamps = b.Lamps, half = Mathf.Max(0.4f, model.Size.z * 0.3f) };
        }

        void Tint(View v, Color c)
        {
            _mpb.SetColor(BaseColor, c); _mpb.SetColor(ColorId, c);
            foreach (var r in v.renders) r.SetPropertyBlock(_mpb);
        }

        /// <summary>
        /// Head and tail lamps on a traffic body: small lit boxes using the shared lamp materials (they glow with the lamp factor, so oncoming traffic is visible from afar at night). The body is a cube scaled to the
        /// vehicle's size, so each lamp's position and size are divided by it. No colliders, no real lights (the street-light system owns the few real lights there are).
        /// </summary>
        static void AddLamps(GameObject body, Vector3 size, TrafficKind kind)
        {
            if (StreetLightSystem.TrafficHead == null || StreetLightSystem.TrafficTail == null) return;
            float track = kind == TrafficKind.Motorcycle ? 0f : size.x * 0.34f; int n = kind == TrafficKind.Motorcycle ? 1 : 2;
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0f : (i == 0 ? -track : track);
                Lamp(body, size, StreetLightSystem.TrafficHead, new Vector3(x, size.y * 0.22f - size.y * 0.5f + 0.35f, size.z * 0.5f), new Vector3(0.32f, 0.2f, 0.06f));
                Lamp(body, size, StreetLightSystem.TrafficTail, new Vector3(x, size.y * 0.30f - size.y * 0.5f + 0.35f, -size.z * 0.5f), new Vector3(0.34f, 0.18f, 0.06f));
            }
        }

        static void Lamp(GameObject body, Vector3 size, Material m, Vector3 pos, Vector3 box)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>()); g.name = "Lamp";
            g.transform.SetParent(body.transform, false);
            g.transform.localPosition = new Vector3(pos.x / size.x, pos.y / size.y, pos.z / size.z); g.transform.localScale = new Vector3(box.x / size.x, box.y / size.y, box.z / size.z);
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        /// <summary>The plain box that stands in when a vehicle file is missing (a build without the generated content).</summary>
        View Build(TrafficKind kind)
        {
            Vector3 size = kind == TrafficKind.Truck ? new Vector3(2.5f, 3.0f, 12f) : kind == TrafficKind.Minibus ? new Vector3(2.0f, 2.4f, 7f)
                         : kind == TrafficKind.Motorcycle ? new Vector3(0.7f, 1.3f, 2f) : new Vector3(1.8f, 1.45f, 4.5f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "Traffic_" + kind; go.transform.SetParent(transform, false);
            go.transform.localScale = size;
            var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.mass = kind == TrafficKind.Truck ? 9000f : kind == TrafficKind.Minibus ? 3500f : kind == TrafficKind.Motorcycle ? 200f : 1400f;
            var r = go.GetComponent<Renderer>(); if (bodyTemplate != null) r.sharedMaterial = bodyTemplate;
            AddLamps(go, size, kind);
            return new View { go = go, rb = rb, renders = new[] { r }, lift = size.y * 0.5f + 0.35f, lamps = go.transform.childCount };
        }
    }
}
