using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.Game
{
    /// <summary>
    /// Draws the car's map (NetCore.CityMap) into a picture of its own: dark ground, streets, plain buildings, the way in gold. It draws a few prepared meshes with one command buffer and needs no camera, so it costs far less than the
    /// old round map, which drew the whole world a second time from above. Colours are the game's own (Brand): near-black, slate, gold.
    /// </summary>
    public sealed class MapPainter
    {
        public const float Fov = 40f; const float BlockCell = 1000f;
        static readonly Color Back = new Color(0.039f, 0.051f, 0.071f), Casing = new Color(0.018f, 0.025f, 0.036f), WayEdge = new Color(0.46f, 0.31f, 0.04f), Water = new Color(0.055f, 0.125f, 0.178f);
        static readonly Color32[] Streets = { new Color32(70, 82, 104, 255), new Color32(96, 112, 140, 255), new Color32(128, 146, 176, 255) };
        static readonly int VP = Shader.PropertyToID("_MapVP"), Eye = Shader.PropertyToID("_MapEye"), Fog = Shader.PropertyToID("_MapFog"), BackId = Shader.PropertyToID("_MapBack");
        static readonly int Flat = Shader.PropertyToID("_Flat"), MinPx = Shader.PropertyToID("_MinPx"), Grow = Shader.PropertyToID("_Grow"), Cut = Shader.PropertyToID("_Cut"), Soft = Shader.PropertyToID("_Soft");

        readonly CommandBuffer _cb = new CommandBuffer { name = "CarMap" }; readonly Material _casing, _road, _glow, _wayEdge, _way, _block; Mesh _roads, _wayMesh, _land; readonly List<(Mesh mesh, float x, float z)> _blocks = new List<(Mesh, float, float)>();
        RenderTexture _rt; int _samples; Matrix4x4 _vp; MapEye _eye; Vector3 _at; float _w = 1f, _h = 1f;
        public RenderTexture Picture => _rt; public bool Ready => _road != null; public MapEye View => _eye;

        public MapPainter()
        {
            var m = Resources.Load<Material>("CarScreen/ARO_CarMap"); if (m == null || m.shader == null || !m.shader.isSupported) { Debug.LogError("[CarScreen] the map's material is missing or its shader does not run here: the screen shows no map"); return; }
            Material Look(Color flat, float grow, float soft, Vector4 least) { var c = new Material(m); c.SetColor(Flat, flat); c.SetFloat(Grow, grow); c.SetFloat(Soft, soft); c.SetFloat(Cut, -1f); c.SetVector(MinPx, least); return c; }
            var street = new Vector4(1.5f, 2.4f, 3.6f, 0f); var way = new Vector4(3.6f, 3.6f, 3.6f, 0f);
            _casing = Look(Casing, 1.3f, 0f, street); _road = Look(Color.clear, 0f, 0f, street); _glow = Look(Brand.Gold, 13f, 0.42f, way); _wayEdge = Look(WayEdge, 1.4f, 0f, way); _way = Look(Brand.Gold, 0f, 0f, way); _block = Look(Color.clear, 0f, 0f, street);
        }

        // ------------------------------------------------------------------ the meshes
        sealed class Strip
        {
            public readonly List<Vector3> P = new List<Vector3>(); public readonly List<Vector4> Side = new List<Vector4>(); public readonly List<Vector2> Way = new List<Vector2>(); public readonly List<Color32> C = new List<Color32>(); public readonly List<int> T = new List<int>();
            public void Begin() { _from = P.Count; } int _from;
            public void Add(float x, float z, float nx, float nz, float half, int rank, float along, Color32 c)
            {
                int k = P.Count; for (int s = -1; s <= 1; s += 2) { P.Add(new Vector3(x, 0f, z)); Side.Add(new Vector4(nx, nz, half, s)); Way.Add(new Vector2(rank, along)); C.Add(c); }
                if (k > _from) { T.Add(k - 2); T.Add(k); T.Add(k - 1); T.Add(k - 1); T.Add(k); T.Add(k + 1); }
            }
            public Mesh Make(string name)
            {
                var m = new Mesh { name = name, indexFormat = P.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(P); m.SetUVs(0, Side); m.SetUVs(1, Way); m.SetColors(C); m.SetTriangles(T, 0, false);
                m.bounds = new Bounds(Vector3.zero, Vector3.one * 200000f); m.UploadMeshData(true); return m;
            }
        }

        public void SetRoads(CityMap map)
        {
            var g = new Strip(); foreach (var s in map.Strips) { g.Begin(); for (int i = 0; i < s.Count; i++) g.Add(s.X[i], s.Z[i], s.Nx[i], s.Nz[i], s.Half[i], s.Rank, 0f, Streets[Mathf.Clamp(s.Rank, 1, 3) - 1]); }
            if (_roads != null) Object.Destroy(_roads); _roads = g.Make("CarMapRoads");
            if (_land != null) Object.Destroy(_land); _land = null; if (map.Land == null || map.Land.Count == 0) return;
            var l = new Strip(); var ground = (Color32)Back; for (int i = 0; i + 1 < map.Land.Count; i += 2) { l.T.Add(l.P.Count); l.P.Add(new Vector3(map.Land[i], 0f, map.Land[i + 1])); l.Side.Add(Vector4.zero); l.Way.Add(Vector2.zero); l.C.Add(ground); }
            _land = l.Make("CarMapLand");
        }

        /// <summary>The way to the destination; null takes it off the map.</summary>
        public void SetWay(NavPlan plan)
        {
            if (_wayMesh != null) Object.Destroy(_wayMesh); _wayMesh = null; if (plan == null || plan.Points.Length < 2) return; var g = new Strip(); g.Begin(); var p = plan.Points; var gold = (Color32)Brand.Gold;
            for (int i = 0; i < p.Length; i++)
            {
                var a = p[Mathf.Max(0, i - 1)]; var b = p[Mathf.Min(p.Length - 1, i + 1)]; float dx = b.X - a.X, dz = b.Z - a.Z, l = Mathf.Max(1e-3f, Mathf.Sqrt(dx * dx + dz * dz)); g.Add(p[i].X, p[i].Z, dz / l, -dx / l, 3.4f, 3, p[i].S, gold);
            }
            _wayMesh = g.Make("CarMapWay");
        }

        static readonly Vector3[] Corner = { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) };
        readonly Queue<KeyValuePair<(int, int), List<MapBlock>>> _waiting = new Queue<KeyValuePair<(int, int), List<MapBlock>>>();
        /// <summary>Takes the buildings. They are made square by square (<see cref="Step"/>), so that the drive does not stutter.</summary>
        public void SetBlocks(CityMap map)
        {
            foreach (var b in _blocks) Object.Destroy(b.mesh); _blocks.Clear(); _waiting.Clear(); var cells = new Dictionary<(int, int), List<MapBlock>>();
            foreach (var b in map.Blocks) { var k = (Mathf.FloorToInt(b.X / BlockCell), Mathf.FloorToInt(b.Z / BlockCell)); if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<MapBlock>(); l.Add(b); }
            foreach (var kv in cells) _waiting.Enqueue(kv);
        }

        /// <summary>Makes the next square of buildings. True when something new came onto the map.</summary>
        public bool Step()
        {
            if (_waiting.Count == 0) return false; var kv = _waiting.Dequeue();
            {
                var p = new List<Vector3>(); var c = new List<Color32>(); var t = new List<int>();
                foreach (var b in kv.Value)
                {   // four walls, each with its own shade, and a roof
                    float r = b.Yaw * Mathf.Deg2Rad, sx = Mathf.Cos(r), sz = -Mathf.Sin(r), fx = Mathf.Sin(r), fz = Mathf.Cos(r), h = Mathf.Min(b.H * 0.75f, 90f); var roof = b.Marked ? new Color(0.44f, 0.34f, 0.14f) : Color.Lerp(new Color(0.128f, 0.155f, 0.203f), new Color(0.20f, 0.24f, 0.31f), Mathf.Clamp01((b.H - 10f) / 60f));
                    var q = new Vector3[4]; for (int i = 0; i < 4; i++) { float u = Corner[i].x * b.W * 0.92f, v = Corner[i].z * b.D * 0.92f; q[i] = new Vector3(b.X + sx * u + fx * v, 0f, b.Z + sz * u + fz * v); }
                    for (int i = 0; i < 4; i++)
                    {
                        var a = q[i]; var e = q[(i + 1) % 4]; var n = Vector3.Cross(Vector3.up, e - a).normalized; float shade = 0.50f + 0.24f * Mathf.Abs(n.x); Quad(p, c, t, a, e, e + Vector3.up * h, a + Vector3.up * h, roof * shade);
                    }
                    Quad(p, c, t, q[0] + Vector3.up * h, q[1] + Vector3.up * h, q[2] + Vector3.up * h, q[3] + Vector3.up * h, roof);
                }
                var m = new Mesh { name = "CarMapBlocks", indexFormat = p.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(p); m.SetColors(c); m.SetTriangles(t, 0, false); m.bounds = new Bounds(Vector3.zero, Vector3.one * 200000f); m.UploadMeshData(true);
                _blocks.Add((m, (kv.Key.Item1 + 0.5f) * BlockCell, (kv.Key.Item2 + 0.5f) * BlockCell));
            }
            return true;
        }
        static void Quad(List<Vector3> p, List<Color32> c, List<int> t, Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col) { int k = p.Count; p.Add(a); p.Add(b); p.Add(d); p.Add(e); col.a = 1f; Color32 q = col; for (int i = 0; i < 4; i++) c.Add(q); t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 3); }

        // ------------------------------------------------------------------ the picture
        /// <summary>Makes sure the picture has this size (in pixels) and smoothness.</summary>
        public void Size(int w, int h, int samples)
        {
            if (_rt != null && _rt.width == w && _rt.height == h && _samples == samples && _rt.IsCreated()) return; if (_rt != null) { _rt.Release(); Object.Destroy(_rt); }
            _samples = samples; _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "CarMapPicture", antiAliasing = samples, useMipMap = false, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; _rt.Create();
        }

        /// <summary>Draws the map as seen from `e`. `driven`: metres of the way that lie behind.</summary>
        public void Draw(MapEye e, float driven)
        {
            if (_road == null || _rt == null || _roads == null) return; _eye = e; _w = _rt.width; _h = _rt.height; float tilt = Mathf.Clamp(e.TiltDeg, 0f, 75f);
            var look = Quaternion.Euler(90f - tilt, e.HeadingDeg, 0f); float dist = e.Height / Mathf.Cos(tilt * Mathf.Deg2Rad); _at = new Vector3(e.X, 0f, e.Z) - look * Vector3.forward * dist; float far = tilt < 1f ? dist * 1.5f : dist * 5f, near = Mathf.Max(1f, dist * 0.02f);
            var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.Rotate(Quaternion.Inverse(look)); var proj = Matrix4x4.Perspective(Fov, _w / _h, near, far); _vp = proj * view;      // the eye itself is the origin: positions stay exact far from the map's middle
            _cb.Clear(); _cb.SetRenderTarget(_rt); _cb.ClearRenderTarget(true, true, _land != null ? Water : Back); _cb.SetGlobalMatrix(VP, GL.GetGPUProjectionMatrix(proj, true) * view); _cb.SetGlobalVector(Eye, new Vector4(_at.x, _at.y, _at.z, 2f * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) / _h));
            float f0 = tilt < 1f ? 1e7f : dist * 1.7f, f1 = tilt < 1f ? 2e7f : dist * 3.6f; _cb.SetGlobalVector(Fog, new Vector4(f0, 1f / (f1 - f0), 0f, 0f)); _cb.SetGlobalVector(BackId, new Vector4(Back.r, Back.g, Back.b, 1f)); var id = Matrix4x4.identity;
            if (_land != null) _cb.DrawMesh(_land, id, _road, 0, 0); _cb.DrawMesh(_roads, id, _casing, 0, 0); _cb.DrawMesh(_roads, id, _road, 0, 0); if (_wayMesh != null) { foreach (var m in new[] { _glow, _wayEdge, _way }) m.SetFloat(Cut, driven); _cb.DrawMesh(_wayMesh, id, _glow, 0, 0); }
            float reach = (tilt < 1f ? dist : f1) + BlockCell; if (dist < 6000f) foreach (var b in _blocks) if (Mathf.Abs(b.x - e.X) < reach && Mathf.Abs(b.z - e.Z) < reach) _cb.DrawMesh(b.mesh, id, _block, 0, 1);      // from very high up a house is less than a pixel
            if (_wayMesh != null) { _cb.DrawMesh(_wayMesh, id, _wayEdge, 0, 0); _cb.DrawMesh(_wayMesh, id, _way, 0, 0); }
            Graphics.ExecuteCommandBuffer(_cb);
        }

        /// <summary>Where a point of the ground stands in the picture: 0..1 from the bottom left. False when it lies behind the eye.</summary>
        public bool Project(float x, float z, out Vector2 at)
        {
            var c = _vp * new Vector4(x - _at.x, -_at.y, z - _at.z, 1f); at = default; if (c.w < 0.5f) return false; at = new Vector2(c.x / c.w * 0.5f + 0.5f, c.y / c.w * 0.5f + 0.5f); return true;
        }

        /// <summary>The point of the ground under a place of the picture (0..1 from the bottom left). False above the horizon.</summary>
        public bool Ground(Vector2 at, out float x, out float z)
        {
            x = z = 0f; var look = Quaternion.Euler(90f - Mathf.Clamp(_eye.TiltDeg, 0f, 75f), _eye.HeadingDeg, 0f); float t = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad); var ray = look * new Vector3((at.x * 2f - 1f) * t * _w / _h, (at.y * 2f - 1f) * t, 1f);
            if (ray.y > -1e-3f) return false; float k = -_at.y / ray.y; x = _at.x + ray.x * k; z = _at.z + ray.z * k; return true;
        }

        public void Release() { if (_rt != null) { _rt.Release(); Object.Destroy(_rt); _rt = null; } _cb.Release(); if (_roads != null) Object.Destroy(_roads); if (_wayMesh != null) Object.Destroy(_wayMesh); if (_land != null) Object.Destroy(_land); foreach (var b in _blocks) Object.Destroy(b.mesh); _blocks.Clear(); foreach (var m in new[] { _casing, _road, _glow, _wayEdge, _way, _block }) if (m != null) Object.Destroy(m); }
    }
}
