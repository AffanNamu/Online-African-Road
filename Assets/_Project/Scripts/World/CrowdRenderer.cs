using System;
using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.World
{
    /// <summary>
    /// P2 of docs/FUNCTIONAL_PLACES_PROPOSAL.md (approved by the owner on 2026-11-14): the people you can see. The crowd of the loaded chunks (CrowdPlanner, deterministic: every client sees the
    /// same people at the same places) plus the passengers of a bus stop are drawn as ONE mesh with ONE material (a small palette texture), rebuilt from pre-posed frames each frame: the nearest
    /// people first, at most 60 (20 on the low tier), within 140 m, two levels of detail. People are visual only: no collider, nothing networked.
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
        readonly List<Vector3> _v = new List<Vector3>(); readonly List<Vector3> _n = new List<Vector3>(); readonly List<Vector2> _uv = new List<Vector2>(); readonly List<int> _t = new List<int>(); readonly List<Color32> _c = new List<Color32>(); float _nextPose; bool _own;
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
            _real = asset; _realOf = of; _normals.Clear();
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
                    for (int i = 0; i < L.Pos[fr].Length; i++) { var n = L.Nrm[fr][i]; Vert(L.Pos[fr][i], new Vector3(n.X, n.Y, n.Z), uv[i]); } foreach (int t in L.Tris) ts.Add(b + t); continue;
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

        void LateUpdate()
        {
            if (_mesh == null || streamer == null) return;
            if (_real != null && Time.unscaledTime < _nextPose) return; _nextPose = Time.unscaledTime + 1f / PoseRate - 0.004f;
            var cam = eye != null ? eye : (Camera.main != null ? Camera.main.transform : null); if (cam == null) return;
            double t = Clock; if (_transient.Count > 0 && t > _transientUntil) _transient.Clear();
            _agents.Clear(); streamer.CollectCrowd(_agents); _agents.AddRange(_transient);
            float hour = timeOfDay != null ? timeOfDay.hour : 12f, density = DensityOverride >= 0f ? DensityOverride : CrowdPlanner.Density(hour);
            var p = cam.position; var vis = CrowdPlanner.Visible(_agents, t, new V3(p.x, p.y, p.z), MaxDistance, Cap, density, cam.forward.x, cam.forward.z);
            // The mesh is written relative to the chunk under the eye (the object sits there): the road is over 100 km long and a float is 8 mm coarse out there, which would make people shimmer.
            var org = new Vector3(Mathf.Floor(p.x / 200f) * 200f, 0f, Mathf.Floor(p.z / 200f) * 200f); transform.position = org;
            _v.Clear(); _n.Clear(); _uv.Clear(); _t.Clear(); _c.Clear(); int tris = 0;
            int near = 0; Shown.Clear();
            foreach (var (a, pos, yaw, frame, dist) in vis)
            {
                Shown.Add((new Vector3(pos.X, pos.Y, pos.Z), yaw, frame >= PeopleKit.WalkFrames));
                if (_real != null)
                {   // the realistic figure: posed frame, its own normals, the atlas tiles of this person's skin tone and colourway
                    var D = _realOf[((a.Design % _realOf.Length) + _realOf.Length) % _realOf.Length]; int rl = near < Detailed && dist < RealLod0Within ? 0 : (dist < RealFarBeyond ? 1 : 2); if (rl == 0) near++;
                    var L = D.Level(rl); int fr = ((frame % _real.FrameCount) + _real.FrameCount) % _real.FrameCount; var P = L.Pos[fr]; var N = L.Nrm[fr]; var U = D.AtlasUv(rl, a.Skin, a.Colourway);
                    int who = CrowdLook.Of(a); CrowdLook.Cloth(who, out float cr, out float cg, out float cb); var cloth = new Color32((byte)(cr * 255f), (byte)(cg * 255f), (byte)(cb * 255f), 255); var skin = new Color32(255, 255, 255, 0); var G = L.Group;
                    float tall = CrowdLook.Height(who, D.Child), mix = rl == 0 ? CrowdLook.Between(a, t, fr, out int nf) : NoMix(out nf); var P2 = L.Pos[nf]; var N2 = L.Nrm[nf];
                    float rr = yaw * Mathf.Deg2Rad, rc = Mathf.Cos(rr), rs = Mathf.Sin(rr), rx = pos.X - org.x, ry = pos.Y, rz = pos.Z - org.z; int rb = _v.Count;
                    for (int i = 0; i < P.Length; i++)
                    {
                        var q = P[i]; var k = N[i]; float qx = q.X, qy = q.Y, qz = q.Z, kx = k.X, ky = k.Y, kz = k.Z;
                        if (mix > 0f) { var q2 = P2[i]; var k2 = N2[i]; qx += (q2.X - qx) * mix; qy += (q2.Y - qy) * mix; qz += (q2.Z - qz) * mix; kx += (k2.X - kx) * mix; ky += (k2.Y - ky) * mix; kz += (k2.Z - kz) * mix; }
                        qx *= tall; qy *= tall; qz *= tall;
                        _v.Add(new Vector3(rx + qx * rc + qz * rs, ry + qy, rz - qx * rs + qz * rc)); _n.Add(new Vector3(kx * rc + kz * rs, ky, -kx * rs + kz * rc)); _uv.Add(new Vector2(U[i].X, U[i].Y)); _c.Add(G[i] == 0 ? skin : cloth);
                    }
                    for (int i = 0; i < L.Tris.Length; i++) _t.Add(rb + L.Tris[i]);
                    tris += L.TriangleCount; continue;
                }
                int lod = dist < Lod1Beyond ? 0 : 1;
                var m = PeopleKit.Mesh(a.Design, a.Colourway, a.Skin, lod); var f = PeopleKit.Frame(a.Design, a.Colourway, a.Skin, lod, frame); var nrm = Normals(a.Design, lod, frame, f, m);
                float r = yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), sn = Mathf.Sin(r), ox = pos.X - org.x, oy = pos.Y, oz = pos.Z - org.z; int b = _v.Count;      // a turn about the vertical axis only
                for (int i = 0; i < f.Length; i++)
                {
                    var q = f[i]; var k = nrm[i];
                    _v.Add(new Vector3(ox + q.X * c + q.Z * sn, oy + q.Y, oz - q.X * sn + q.Z * c)); _n.Add(new Vector3(k.x * c + k.z * sn, k.y, -k.x * sn + k.z * c)); _uv.Add(new Vector2(m.Uv[i].X, m.Uv[i].Y));
                }
                for (int i = 0; i < m.Tris.Length; i++) _t.Add(b + m.Tris[i]);
                tris += m.TriangleCount;
            }
            _mesh.Clear(); _mesh.SetVertices(_v); _mesh.SetNormals(_n); _mesh.SetUVs(0, _uv); if (_c.Count == _v.Count) _mesh.SetColors(_c); _mesh.SetTriangles(_t, 0, false); _mesh.RecalculateBounds();
            Visible = vis.Count; Triangles = tris;
            if (Time.unscaledTime >= _nextLog) { _nextLog = Time.unscaledTime + 5f; Debug.Log($"[Crowd] agents={_agents.Count} visible={vis.Count} tris={tris} density={density:0.00} hour={hour:0.0} transient={_transient.Count} people={(_real != null ? "real" : "code-built")}"); }
        }

        static float NoMix(out int next) { next = 0; return 0f; }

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
