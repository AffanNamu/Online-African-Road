using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.World
{
    /// <summary>
    /// P2 of docs/FUNCTIONAL_PLACES_PROPOSAL.md (approved by the owner on 2026-11-14): the people you can see. The crowd of the loaded chunks (CrowdPlanner, deterministic: every client sees the
    /// same people at the same places) plus the passengers of a bus stop are drawn as ONE mesh with ONE material (a small palette texture), rebuilt from pre-posed frames each frame: the nearest
    /// people first, at most 60 (20 on the low tier), within 140 m, two levels of detail. No collider, nothing networked; but they see the vehicles (CrowdMotion): they run out of the way, and whom a car touches is pushed aside.
    /// REAL PEOPLE (owner direction of 2026-11-15): when the realistic figures are staged (Resources/People/people.bytes and people_atlas.png, built from the CC0 MakeHuman base by
    /// tools/blender/people_kit; see docs/PEOPLE_AND_CROWDS.md), UseReal swaps every design for its real body, face and dress (one atlas texture, the same single mesh and material); the nearest
    /// people get the detailed level. Without the files, or if they do not hold every design, the code-built figures are drawn.
    /// </summary>
    public class CrowdRenderer : MonoBehaviour
    {
        public ChunkStreamer streamer; public TimeOfDay timeOfDay; public Transform eye; public QualityTier tier = QualityTiers.Medium;
        public const float MaxDistance = 140f, Lod1Beyond = 35f;
        /// <summary>Real people: the detailed level (about 3,500 triangles) for at most this many of the nearest, within RealLod0Within metres, moving smoothly between the stored poses; then the light level
        /// (about 1,150) and beyond RealFarBeyond the lightest (about 380). A weak phone draws fewer detailed ones.</summary>
        public const int RealLod0Max = 14; public const float RealLod0Within = 22f, RealFarBeyond = 45f;
        int Detailed => tier != null && tier.Name == "low" ? 5 : RealLod0Max;
        /// <summary>The people are posed again this many times a second (the road is drawn as often as the device can).</summary>
        float PoseRate => tier != null && tier.Name == "low" ? 20f : 30f;
        public bool Real => _real != null;
        public int Cap => tier != null && tier.Name == "low" ? 20 : 60;
        public int Visible { get; private set; }
        /// <summary>The people drawn this frame, nearest first: world position, facing (degrees, 0 = +z) and whether they stand (idle frames). Test pages read it to frame them (PeopleCam).</summary>
        public readonly List<(Vector3 pos, float yaw, bool standing)> Shown = new List<(Vector3, float, bool)>();
        public int Triangles { get; private set; }
        /// <summary>Test pages: the hour's density can be forced (?people=1 shows the day's crowd at any hour).</summary>
        public float DensityOverride = -1f;

        Mesh _mesh; MeshRenderer _mr; Material _mat; Texture2D _palette;
        PeopleAsset _real; PeopleAsset.RealDesign[] _realOf;
        readonly List<CrowdAgent> _agents = new List<CrowdAgent>();
        readonly List<CrowdAgent> _transient = new List<CrowdAgent>(); double _transientUntil;
        /// <summary>One point of the drawn crowd, 24 bytes: place, normal (4 x snorm8), cloth shade (4 x unorm8), place in the atlas (2 x unorm16).</summary>
        [StructLayout(LayoutKind.Sequential)] struct Point { public float X, Y, Z; public uint N, C, U; }
        static readonly VertexAttributeDescriptor[] Layout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm16, 2) };
        const MeshUpdateFlags Plain = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        Point[] _pts = new Point[4096]; int[] _idx = new int[12288]; int _np, _ni, _capV, _capI; float _nextPose, _lastPose = -1f; bool _own;
        readonly Dictionary<int, uint[]> _uvs = new Dictionary<int, uint[]>();

        /// <summary>What the people make of the vehicles near them.</summary>
        public readonly CrowdMotion Motion = new CrowdMotion(); readonly List<CrowdThreat> _cars = new List<CrowdThreat>(); TrafficManager _traffic; VehicleController[] _drivers = new VehicleController[0]; float _nextLook; readonly Dictionary<VehicleController, Vector4> _boxes = new Dictionary<VehicleController, Vector4>();
        /// <summary>Test pages: people put somewhere on purpose (ReactCam).</summary>
        public readonly List<CrowdAgent> Extra = new List<CrowdAgent>();
        readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch(); double _ms; int _poses;      // what posing and writing the crowd costs, for the log
        static readonly RaycastHit[] Hits = new RaycastHit[6];
        readonly Dictionary<long, Vector3[]> _normals = new Dictionary<long, Vector3[]>();
        float _nextLog;

        /// <summary>Seconds on a clock every client shares (UTC), so walkers are at the same place for everyone.</summary>
        public static double Clock => (DateTime.UtcNow - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;

        public void Init(Material template)
        {
            _palette = new Texture2D(PeopleKit.PaletteSize, PeopleKit.PaletteSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "PeoplePalette" };
            var px = new Color32[PeopleKit.PaletteSize * PeopleKit.PaletteSize];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(128, 128, 128, 255);
            for (int i = 0; i < PeopleKit.Palette.Length; i++) { var c = PeopleKit.Palette[i]; px[i] = new Color32(c[0], c[1], c[2], 255); }
            _palette.SetPixels32(px); _palette.Apply(false, true);
            _mat = template != null ? new Material(template) : null; if (_mat == null) { Debug.LogWarning("[Crowd] no material template; people are not drawn"); enabled = false; return; }
            _mat.name = "People"; _mat.mainTexture = _palette; _mat.mainTextureScale = Vector2.one; _mat.mainTextureOffset = Vector2.zero;
            if (_mat.HasProperty("_BaseMap")) { _mat.SetTexture("_BaseMap", _palette); _mat.SetTextureScale("_BaseMap", Vector2.one); _mat.SetTextureOffset("_BaseMap", Vector2.zero); }
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", Color.white);
            if (_mat.HasProperty("_Smoothness")) _mat.SetFloat("_Smoothness", 0.15f);
            foreach (var k in new[] { "_EMISSION", "_NORMALMAP" }) _mat.DisableKeyword(k);
            _mesh = new Mesh { name = "Crowd", indexFormat = IndexFormat.UInt32 }; _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh; _mr = gameObject.AddComponent<MeshRenderer>(); _mr.sharedMaterial = _mat;
            _mr.shadowCastingMode = tier != null && tier.Name == "low" ? ShadowCastingMode.Off : ShadowCastingMode.On; _mr.receiveShadows = true;
            Debug.Log($"[Crowd] ready: {PeopleKit.Designs.Length} designs, budget {Cap} people within {MaxDistance:0} m");
        }

        /// <summary>Draws the realistic people instead of the code-built figures. False (nothing changes) when the asset lacks a design of the crowd or the atlas is missing.</summary>
        public bool UseReal(PeopleAsset asset, Texture2D atlas)
        {
            if (asset == null || atlas == null || _mat == null) return false;
            var of = new PeopleAsset.RealDesign[PeopleKit.Designs.Length];
            for (int i = 0; i < of.Length; i++)
            {
                of[i] = asset.Find(PeopleKit.Designs[i].Id);
                if (of[i] == null) { Debug.LogWarning($"[Crowd] the real people lack '{PeopleKit.Designs[i].Id}': the code-built figures are drawn"); return false; }
            }
            _real = asset; _realOf = of; _normals.Clear(); _uvs.Clear();
            _mat.mainTexture = atlas; if (_mat.HasProperty("_BaseMap")) _mat.SetTexture("_BaseMap", atlas);
            // Their own material (ARO/People): light for a phone, and a head lamp close by does not burn them yellow. Without it they keep the general one.
            var look = Resources.Load<Material>("VehicleLook/ARO_People");
            if (look != null && look.shader != null && look.shader.isSupported) { Destroy(_mat); _mat = new Material(look) { name = "People" }; _mat.SetTexture("_BaseMap", atlas); _mr.sharedMaterial = _mat; _own = true; }
            else if (_mat.HasProperty("_Smoothness")) _mat.SetFloat("_Smoothness", 0.12f);
            Debug.Log($"[Crowd] real people: {asset.Designs.Count} designs, atlas {atlas.width} px, LOD0 {of[0].Lods[0].TriangleCount} / LOD1 {of[0].Lods[of[0].Lods.Length - 1].TriangleCount} / far {(of[0].Far != null ? of[0].Far.TriangleCount : 0)} triangles, own material={_own}");
            return true;
        }

        /// <summary>One still mesh of standing people (the spectators of a race ground), in the light level of detail and with this crowd's own material. Positions are in the world, the mesh is relative to `origin`.</summary>
        public Mesh StandingPeople(List<(Vector3 pos, float yaw)> people, Vector3 origin, int seed, out Material mat)
        {
            mat = _mat; if (_mat == null || people.Count == 0) return null; var vs = new List<Vector3>(); var ns = new List<Vector3>(); var us = new List<Vector2>(); var ts = new List<int>();
            for (int k = 0; k < people.Count; k++)
            {
                int U(int salt, int n) => Mathf.Min(n - 1, (int)(Mathx.Hash01(seed + salt, k) * n)); int design = U(1, PeopleKit.Designs.Length), way = U(2, 3), skin = U(3, PeopleKit.SkinCount), frame = PeopleKit.WalkFrames + U(4, PeopleKit.IdleFrames), b = vs.Count;
                float r = people[k].yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), sn = Mathf.Sin(r); var o = people[k].pos - origin;
                void Vert(V3 q, Vector3 m, V2 uv) { vs.Add(new Vector3(o.x + q.X * c + q.Z * sn, o.y + q.Y, o.z - q.X * sn + q.Z * c)); ns.Add(new Vector3(m.x * c + m.z * sn, m.y, -m.x * sn + m.z * c)); us.Add(new Vector2(uv.X, uv.Y)); }
                if (_real != null)
                {
                    var D = _realOf[design]; int l = D.Lods.Length - 1; var L = D.Lods[l]; int fr = frame % _real.FrameCount; var uv = D.AtlasUv(l, skin, way);
                    for (int i = 0; i < L.VertexCount; i++) { var n = L.Normal(fr, i); Vert(L.Point(fr, i), new Vector3(n.X, n.Y, n.Z), uv[i]); } foreach (int t in L.Tris) ts.Add(b + t); continue;
                }
                var pm = PeopleKit.Mesh(design, way, skin, 1); var f = PeopleKit.Frame(design, way, skin, 1, frame); var nn = Normals(design, 1, frame, f, pm); for (int i = 0; i < f.Length; i++) Vert(f[i], nn[i], pm.Uv[i]); foreach (int t in pm.Tris) ts.Add(b + t);
            }
            var mesh = new Mesh { name = "Spectators", indexFormat = IndexFormat.UInt32 }; mesh.SetVertices(vs); mesh.SetNormals(ns); mesh.SetUVs(0, us); mesh.SetTriangles(ts, 0, false); mesh.RecalculateBounds(); return mesh;
        }

        /// <summary>A bus stop: the server's boarded and alighted numbers walk between the kerb and the door (first off, then on).</summary>
        public void BusStop(Transform bus, float halfLength, int boarded, int alighted, float groundY)
        {
            if (bus == null) return;
            var right = bus.right; right.y = 0f; right.Normalize(); var fwd = bus.forward; fwd.y = 0f; fwd.Normalize();
            var door = bus.position + right * 1.35f + fwd * (halfLength - 1.6f); door.y = groundY;
            var route = streamer != null ? streamer.route : null; System.Func<float, float, float> ground = null;
            if (route != null && route.Model != null) ground = (x, z) => route.GroundY(x, z, groundY);
            double t0 = Clock + 0.4; var list = CrowdPlanner.BusStop(new V3(door.x, door.y, door.z), new V3(right.x, 0f, right.z), new V3(fwd.x, 0f, fwd.z), boarded, alighted, t0, Mathf.RoundToInt(door.x * 7f + door.z * 13f), ground);
            _transient.Clear(); _transient.AddRange(list); _transientUntil = CrowdPlanner.EndOf(list) + 1.0;
            Debug.Log($"[Crowd] bus stop: {alighted} alight, {boarded} board ({list.Count} people drawn) at ({door.x:F1}, {door.z:F1})");
        }

        Hawkers _sellers; bool _sellersAsked; public Hawkers Sellers => _sellers;
        /// <summary>A street seller calls out what she has: where, and the words.</summary>
        public event System.Action<Vector3, string> Spoke;
        void Sell(double t, Vector3 eyeAt, float density)
        {
            if (!_sellersAsked)
            {
                if (_traffic == null || _traffic.Lanes == null) return; _sellersAsked = true; if (!_traffic.Busy) return; var route = streamer.route; if (route == null || route.Model == null) return;
                _sellers = new Hawkers(_traffic.Lanes, route.seed, (x, z, y) => route.GroundY(x, z, y), q => Mathf.Abs(route.GroundY(q.X, q.Z, q.Y) - q.Y) < 0.6f && CrowdPlanner.OffRoad(route.Model, q.X, q.Z, 0.15f, plates: false)); Debug.Log($"[Crowd] street sellers: {_sellers.Places.Count} places where the traffic waits");
            }
            if (_sellers == null) return; _sellers.Step(t, new V3(eyeAt.x, eyeAt.y, eyeAt.z), _cars, density); foreach (var s in _sellers.Sellers) _agents.Add(s.Agent);
            while (_sellers.Words.Count > 0) { var w = _sellers.Words.Dequeue(); var p = w.Who.Agent.Spot; Spoke?.Invoke(new Vector3(p.X, p.Y, p.Z), w.Line); Debug.Log($"[Crowd] seller at ({p.X:F1}, {p.Z:F1}): {w.Line}"); }
        }

        sealed class Stop { public List<CrowdAgent> People; public double Until; public Vector3 At; public bool Stands; }
        readonly Dictionary<int, Stop> _stops = new Dictionary<int, Stop>(); readonly List<int> _done = new List<int>(); public int DanfoStops { get; private set; }
        double _lastClock; float _lastTime;
        const float Unseen = 38f;      // nobody appears nearer than this before the driver's eyes

        /// <summary>A danfo of the traffic stops (NetTrafficSim.Calls): people wait beside the road ahead of it, and when it stands they get out and in.</summary>
        public void Danfo(NetTrafficSim.PassengerCall c)
        {
            var cam = eye != null ? eye : (Camera.main != null ? Camera.main.transform : null); if (cam == null || _mat == null) return; var at = new Vector3(c.Door.X, c.Door.Y, c.Door.Z); var d = at - cam.position; if (d.sqrMagnitude > MaxDistance * MaxDistance) return;
            var route = streamer != null ? streamer.route : null; System.Func<float, float, float> ground = route != null && route.Model != null ? (x, z) => route.GroundY(x, z, c.Door.Y) : (System.Func<float, float, float>)null; int seed = c.Agent * 31 + Mathf.RoundToInt(at.x + at.z); _stops.TryGetValue(c.Agent, out var s);
            if (!c.Standing)
            {
                bool seen = d.magnitude < Unseen && Vector3.Dot(d, cam.forward) > -2f; s = new Stop { People = seen ? new List<CrowdAgent>() : CrowdPlanner.DanfoWaiting(c.Door, c.Forward, c.ToKerb, c.On, seed, ground), Until = Clock + 40.0, At = at }; _stops[c.Agent] = s; return;
            }
            if (s == null || s.Stands) _stops[c.Agent] = s = new Stop { People = new List<CrowdAgent>() }; s.Stands = true; s.At = at; DanfoStops++; float y = ground != null ? ground(c.Door.X, c.Door.Z) : c.Door.Y;
            CrowdPlanner.DanfoStands(s.People, new V3(c.Door.X, y, c.Door.Z), c.Forward, c.ToKerb, c.Off, Clock + 0.3, seed, ground); int into = s.People.Count - c.Off; if (!c.Small) s.People.AddRange(CrowdPlanner.Conductor(s.People.ToList(), new V3(c.Door.X, y, c.Door.Z), c.Forward, Clock + 0.3, c.Agent, ground)); if (into > 0 && !c.Small) Spoke?.Invoke(at, "Enter with your change o!"); s.Until = CrowdPlanner.EndOf(s.People) + 0.5; Debug.Log($"[Crowd] {(c.Small ? "keke" : "danfo")} stop: {c.Off} out, {into} in at ({at.x:F1}, {at.z:F1}), {d.magnitude:F0} m away");
        }

        void Stops(double t, Vector3 eyeAt)
        {
            double lag = (t - _lastClock) - (Time.time - _lastTime); _lastClock = t; _lastTime = Time.time; if (_stops.Count == 0) return; _done.Clear();
            if (lag > 0.002) foreach (var s in _stops.Values) if (s.Stands) { s.Until += lag; foreach (var a in s.People) a.T0 += lag; }      // the game stood still or ran behind the clock: the danfo waits, so its people do too
            foreach (var kv in _stops) { var s = kv.Value; if (t > s.Until && (s.Stands || (s.At - eyeAt).sqrMagnitude > 60f * 60f)) _done.Add(kv.Key); else _agents.AddRange(s.People); }
            foreach (int k in _done) _stops.Remove(k);
        }

        void LateUpdate()
        {
            if (_mesh == null || streamer == null) return;
            if (_real != null && Time.unscaledTime < _nextPose) return; _nextPose = Time.unscaledTime + 1f / PoseRate - 0.004f;
            var cam = eye != null ? eye : (Camera.main != null ? Camera.main.transform : null); if (cam == null) return;
            _watch.Restart(); double t = Clock; if (_transient.Count > 0 && t > _transientUntil) _transient.Clear();
            _agents.Clear(); streamer.CollectCrowd(_agents); _agents.AddRange(_transient); _agents.AddRange(Extra); Stops(t, cam.position);
            float hour = timeOfDay != null ? timeOfDay.hour : 12f, density = DensityOverride >= 0f ? DensityOverride : CrowdPlanner.Density(hour); Sell(t, cam.position, density);
            var p = cam.position; var vis = CrowdPlanner.Visible(_agents, t, new V3(p.x, p.y, p.z), MaxDistance, Cap, density, cam.forward.x, cam.forward.z); React(vis, p);
            // The mesh is written relative to the chunk under the eye (the object sits there): the road is over 100 km long and a float is 8 mm coarse out there, which would make people shimmer.
            var org = new Vector3(Mathf.Floor(p.x / 200f) * 200f, 0f, Mathf.Floor(p.z / 200f) * 200f); transform.position = org;
            _np = _ni = 0; int near = 0; Shown.Clear();
            foreach (var (a, pos, yaw, frame, dist) in vis)
            {
                var who = Motion.Of(a); CrowdPose q; bool still = frame >= PeopleKit.WalkFrames;
                if (who != null) { q = CrowdMotion.Pose(who, _real != null && _real.RunFrames > 0 ? _real.RunFrom : -1, _real != null ? _real.RunFrames : 0, _real != null && _real.FallFrames > 1 ? _real.FallFrom : -1, t); still = !q.Moving; }
                else q = new CrowdPose { X = pos.X, Y = pos.Y, Z = pos.Z, Yaw = yaw, Frame = frame, Next = frame };
                Shown.Add((new Vector3(q.X, q.Y, q.Z), q.Yaw, still));
                if (_real != null) { int rl = near < Detailed && dist < RealLod0Within ? 0 : (dist < RealFarBeyond || who != null ? 1 : 2); if (rl == 0) near++; Figure(a, q, rl, who != null, t, org); }
                else Simple(a, q, dist, org);
            }
            Upload(p - org); _ms += _watch.Elapsed.TotalMilliseconds; _poses++;
            Visible = vis.Count; Triangles = _ni / 3;
            if (Time.unscaledTime >= _nextLog) { _nextLog = Time.unscaledTime + 5f; Debug.Log($"[Crowd] agents={_agents.Count} visible={vis.Count} tris={Triangles} density={density:0.00} hour={hour:0.0} transient={_transient.Count} people={(_real != null ? "real" : "code-built")} react={Motion.Reacting} ran={Motion.Ran} pushed={Motion.Pushes} ms={_ms / Mathf.Max(1, _poses):0.00}"); _ms = 0; _poses = 0; }
        }

        /// <summary>The people near vehicles look at them; the player's vehicle feels whom it touched a little.</summary>
        void React(List<(CrowdAgent agent, V3 pos, float yaw, int frame, float dist)> vis, Vector3 eyeAt)
        {
            float now = Time.time, dt = _lastPose < 0f ? 0f : now - _lastPose; _lastPose = now; if (dt <= 0f) return;
            if (Time.unscaledTime >= _nextLook) { _nextLook = Time.unscaledTime + 1f; if (_traffic == null) _traffic = FindAnyObjectByType<TrafficManager>(); _drivers = FindObjectsByType<VehicleController>(FindObjectsSortMode.None); if (_boxes.Count > 40) _boxes.Clear(); }
            if (Motion.Free == null) { Motion.Free = Free; Motion.Ground = (x, z, y) => streamer.route != null ? streamer.route.GroundY(x, z, y) : y; Motion.OffRoad = (x, z) => streamer.route == null || streamer.route.Model == null || CrowdPlanner.OffRoad(streamer.route.Model, x, z, 0.3f, plates: false); }
            _cars.Clear(); if (_traffic != null) _traffic.Seen(eyeAt, 95f, _cars);
            foreach (var v in _drivers)
            {
                if (v == null) continue; var tr = v.transform; var at = tr.position; if ((at - eyeAt).sqrMagnitude > 95f * 95f || tr.up.y < 0.4f) continue;
                if (!_boxes.TryGetValue(v, out var box)) { float x = 0.8f, f = 1.8f, r = 1.8f; foreach (var c in v.GetComponents<BoxCollider>()) { x = Mathf.Max(x, Mathf.Abs(c.center.x) + c.size.x * 0.5f); f = Mathf.Max(f, c.center.z + c.size.z * 0.5f); r = Mathf.Max(r, c.size.z * 0.5f - c.center.z); } _boxes[v] = box = new Vector4(x, f, r, 0f); }
                var d = tr.forward; float n = Mathf.Sqrt(d.x * d.x + d.z * d.z); if (n < 0.2f) continue; var rb = v.GetComponent<Rigidbody>(); bool own = !v.IsRemote; float speed = own && rb != null ? (rb.linearVelocity.x * d.x + rb.linearVelocity.z * d.z) / n : v.SpeedKmh / 3.6f * (v.CurrentGear < 0 ? -1f : 1f);
                _cars.Add(new CrowdThreat { X = at.x, Y = streamer.route != null ? streamer.route.GroundY(at.x, at.z, at.y) : at.y, Z = at.z, Fx = d.x / n, Fz = d.z / n, Speed = speed, Turn = own && rb != null ? rb.angularVelocity.y : 0f, Half = box.x, Front = box.y, Rear = box.z, Player = own });
            }
            Motion.Step(dt, vis, _cars);
            foreach (var h in Motion.Touches)
            {   // a push costs the car a little of its speed, and is heard: a dull thud, never a crash
                if (!h.Player) continue; foreach (var v in _drivers) if (v != null && !v.IsRemote) { var rb = v.GetComponent<Rigidbody>(); if (rb != null && !rb.isKinematic) rb.linearVelocity *= 1f - Mathf.Clamp(70f / Mathf.Max(400f, rb.mass), 0.005f, 0.09f); var s = v.GetComponent<EngineAudio>(); if (s != null) s.Thud(Mathf.Clamp01(h.Speed / 14f)); break; }
                Debug.Log($"[Crowd] pushed aside at {h.Speed * 3.6f:0} km/h ({h.X:0.0}, {h.Z:0.0})");
            }
        }

        /// <summary>How far a person can go that way before a wall, a fence, a tree or a vehicle.</summary>
        static float Free(float x, float y, float z, float dx, float dz, float far)
        {
            int n = Physics.RaycastNonAlloc(new Vector3(x, y + 0.7f, z), new Vector3(dx, 0f, dz), Hits, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore); float best = far; for (int i = 0; i < n; i++) if (Hits[i].normal.y < 0.6f && Hits[i].distance < best) best = Hits[i].distance; return best;
        }

        static uint Pack(float x, float y, float z) { int a = (int)(x * 127f), b = (int)(y * 127f), c = (int)(z * 127f); return (uint)((byte)(sbyte)a | (byte)(sbyte)b << 8 | (byte)(sbyte)c << 16); }
        static uint Shade(float r, float g, float b, uint a) => (uint)(r * 255f) | (uint)(g * 255f) << 8 | (uint)(b * 255f) << 16 | a << 24;
        void Room(int v, int i) { if (_np + v > _pts.Length) Array.Resize(ref _pts, Mathf.Max(_np + v, _pts.Length * 2)); if (_ni + i > _idx.Length) Array.Resize(ref _idx, Mathf.Max(_ni + i, _idx.Length * 2)); }

        uint[] Uv(int design, PeopleAsset.RealDesign D, int lod, int skin, int cw)
        {
            int key = ((design * 4 + lod) * 64 + (skin & 63)) * 64 + (cw & 63); if (_uvs.TryGetValue(key, out var r)) return r; var u = D.AtlasUv(lod, skin, cw); r = new uint[u.Length];
            for (int i = 0; i < r.Length; i++) r[i] = (uint)Mathf.Clamp(Mathf.RoundToInt(u[i].X * 65535f), 0, 65535) | (uint)Mathf.Clamp(Mathf.RoundToInt(u[i].Y * 65535f), 0, 65535) << 16; _uvs[key] = r; return r;
        }

        /// <summary>A realistic figure: one or two posed frames, turned, leaned over where somebody goes down, in this person's shade and height.</summary>
        void Figure(CrowdAgent a, in CrowdPose q, int lod, bool reacts, double t, Vector3 org)
        {
            int di = ((a.Design % _realOf.Length) + _realOf.Length) % _realOf.Length; var D = _realOf[di]; var L = D.Level(lod); int nv = L.VertexCount, f0 = q.Frame, f1 = q.Next; float mix = q.Mix;
            if (!reacts) { f0 = ((f0 % _real.FrameCount) + _real.FrameCount) % _real.FrameCount; if (lod == 0) mix = CrowdLook.Between(a, t, f0, out f1); else mix = 0f; } if (f0 >= L.Frames || f1 >= L.Frames) { f0 = f1 = 0; mix = 0f; }
            var P = L.Pos[f0]; var N = L.Nrm[f0]; var U = Uv(di, D, lod, a.Skin, a.Colourway); int who = CrowdLook.Of(a); CrowdLook.Cloth(who, out float cr, out float cg, out float cb); uint cloth = Shade(cr, cg, cb, 255), skin = 0x00FFFFFF; var G = L.Group;
            float s = CrowdLook.Height(who, D.Child) * PeopleAsset.PosScale, yr = q.Yaw * Mathf.Deg2Rad, c = Mathf.Cos(yr), n = Mathf.Sin(yr), ox = q.X - org.x, oy = q.Y, oz = q.Z - org.z, n1 = (1f - mix) * PeopleAsset.NrmScale, n2 = mix * PeopleAsset.NrmScale, s1 = (1f - mix) * s, s2 = mix * s; Room(nv, L.Tris.Length); int b = _np; var o = _pts;
            var P2 = mix > 0f ? L.Pos[f1] : null; var N2 = mix > 0f ? L.Nrm[f1] : null; float tip = q.Tip * Mathf.Deg2Rad, tc = Mathf.Cos(tip), ts = Mathf.Sin(tip); bool tips = q.Tip > 0.5f;
            if (tips)
            {   // leaned over, the figure rests on its hands (the lowest skin) or, half way, on its feet
                float low = 0f; for (int i = 0, k = 0; i < nv; i++, k += 3) { if (G[i] != 0) continue; float y = P[k + 1] * s1, z = P[k + 2] * s1; if (P2 != null) { y += P2[k + 1] * s2; z += P2[k + 2] * s2; } float h = y * tc - z * ts; if (h < low) low = h; } oy -= low;
            }
            for (int i = 0, k = 0; i < nv; i++, k += 3)
            {
                float x, y, z, u, v, w; if (P2 == null) { x = P[k] * s; y = P[k + 1] * s; z = P[k + 2] * s; u = N[k] * n1; v = N[k + 1] * n1; w = N[k + 2] * n1; }
                else { x = P[k] * s1 + P2[k] * s2; y = P[k + 1] * s1 + P2[k + 1] * s2; z = P[k + 2] * s1 + P2[k + 2] * s2; u = N[k] * n1 + N2[k] * n2; v = N[k + 1] * n1 + N2[k + 1] * n2; w = N[k + 2] * n1 + N2[k + 2] * n2; }
                if (tips) { float y0 = y, v0 = v; y = y0 * tc - z * ts; z = z * tc + y0 * ts; v = v0 * tc - w * ts; w = w * tc + v0 * ts; }
                ref var d = ref o[b + i]; d.X = ox + x * c + z * n; d.Y = oy + y; d.Z = oz - x * n + z * c; d.N = Pack(u * c + w * n, v, w * c - u * n); d.C = G[i] == 0 ? skin : cloth; d.U = U[i];
            }
            var T = L.Tris; var I = _idx; int e = _ni; for (int i = 0; i < T.Length; i++) I[e + i] = b + T[i]; _np += nv; _ni += T.Length;
        }

        /// <summary>The code-built figure, where the realistic ones are not in the build.</summary>
        void Simple(CrowdAgent a, in CrowdPose q, float dist, Vector3 org)
        {
            int lod = dist < Lod1Beyond ? 0 : 1; var m = PeopleKit.Mesh(a.Design, a.Colourway, a.Skin, lod); var f = PeopleKit.Frame(a.Design, a.Colourway, a.Skin, lod, q.Frame); var nrm = Normals(a.Design, lod, q.Frame, f, m);
            float r = q.Yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), sn = Mathf.Sin(r), ox = q.X - org.x, oy = q.Y, oz = q.Z - org.z; Room(f.Length, m.Tris.Length); int b = _np;
            for (int i = 0; i < f.Length; i++) { var g = f[i]; var k = nrm[i]; _pts[b + i] = new Point { X = ox + g.X * c + g.Z * sn, Y = oy + g.Y, Z = oz - g.X * sn + g.Z * c, N = Pack(k.x * c + k.z * sn, k.y, k.z * c - k.x * sn), C = 0xFFFFFFFF, U = (uint)Mathf.Clamp(Mathf.RoundToInt(m.Uv[i].X * 65535f), 0, 65535) | (uint)Mathf.Clamp(Mathf.RoundToInt(m.Uv[i].Y * 65535f), 0, 65535) << 16 }; }
            for (int i = 0; i < m.Tris.Length; i++) _idx[_ni + i] = b + m.Tris[i]; _np += f.Length; _ni += m.Tris.Length;
        }

        void Upload(Vector3 mid)
        {
            if (_np > _capV) { _capV = _pts.Length; _mesh.SetVertexBufferParams(_capV, Layout); } if (_ni > _capI) { _capI = _idx.Length; _mesh.SetIndexBufferParams(_capI, IndexFormat.UInt32); }
            var all = new Bounds(mid, new Vector3(2f * MaxDistance + 20f, 60f, 2f * MaxDistance + 20f)); if (_np > 0) { _mesh.SetVertexBufferData(_pts, 0, 0, _np, 0, Plain); _mesh.SetIndexBufferData(_idx, 0, 0, _ni, Plain); }
            _mesh.subMeshCount = 1; _mesh.SetSubMesh(0, new SubMeshDescriptor(0, _ni) { firstVertex = 0, vertexCount = _np, bounds = all }, Plain); _mesh.bounds = all; _mr.enabled = _ni > 0;
        }

        /// <summary>Smooth normals of a posed frame (computed once per design, level and frame: the colourway and the skin tone do not change the shape).</summary>
        Vector3[] Normals(int design, int lod, int frame, V3[] f, PersonMesh m)
        {
            long key = PeopleKit.PoseKey(design, lod, frame);
            if (_normals.TryGetValue(key, out var n)) return n;
            var tmp = new Mesh(); var vs = new Vector3[f.Length]; for (int i = 0; i < f.Length; i++) vs[i] = new Vector3(f[i].X, f[i].Y, f[i].Z);
            tmp.vertices = vs; tmp.triangles = m.Tris; tmp.RecalculateNormals(); n = tmp.normals; Destroy(tmp);
            _normals[key] = n; return n;
        }

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); if (_mat != null) Destroy(_mat); if (_palette != null) Destroy(_palette); }
    }
}
