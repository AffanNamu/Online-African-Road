using System.Collections.Generic;
using ARO.NetCore;
using ARO.World;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// What makes a road a race ground (docs/RACES.md): painted kerbs, concrete walls that nobody can leave the strip through, fences and grandstands with people, the start and finish gates, the chequered
    /// lines, flags and the boards. Built once from code when the race ground is entered; the ground, the light poles, the trees and the buildings come from the route file like everywhere else.
    /// </summary>
    public static class RaceScenery
    {
        /// <summary>The start lights: five lamps, red one after the other, then all green.</summary>
        public sealed class Gate
        {
            readonly Renderer[] _lamps; readonly Material _off, _red, _green; int _shown = -1;
            public Gate(Renderer[] lamps, Material off, Material red, Material green) { _lamps = lamps; _off = off; _red = red; _green = green; Lamps(0, false); }
            public void Lamps(int count, bool green) { int k = green ? 100 + count : count; if (k == _shown) return; _shown = k; for (int i = 0; i < _lamps.Length; i++) _lamps[i].sharedMaterial = i < count ? (green ? _green : _red) : _off; }
        }

        const float WallLat = 12.2f, GateHalf = 13.6f;
        const int Conc = 0, White = 1, Red = 2, Green = 3, Steel = 4, Roof = 5, Stripe = 6, Tyre = 7, Check = 8, Dark = 9, Seat = 10, Gold = 11, Count = 12;

        /// <summary>A mesh under construction with one part per material and flat normals.</summary>
        sealed class Maker
        {
            readonly List<Vector3> _v = new List<Vector3>(); readonly List<Vector2> _uv = new List<Vector2>(); readonly List<int>[] _t = new List<int>[Count]; readonly Vector3 _origin;
            public Maker(Vector3 origin) { _origin = origin; }

            /// <summary>Four corners as seen from the front: bottom left, top left, top right, bottom right.</summary>
            public void Quad(int mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvSize, Vector2 uv0 = default)
            {
                int k = _v.Count; _v.Add(a - _origin); _v.Add(b - _origin); _v.Add(c - _origin); _v.Add(d - _origin);
                _uv.Add(uv0); _uv.Add(uv0 + new Vector2(0f, uvSize.y)); _uv.Add(uv0 + uvSize); _uv.Add(uv0 + new Vector2(uvSize.x, 0f));
                var t = _t[mat] ?? (_t[mat] = new List<int>()); t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 3);
            }

            void Face(int mat, Matrix4x4 m, Vector3 centre, Vector3 n, Vector3 up, float hu, float hr, float tile)
            {
                var r = Vector3.Cross(up, -n) * hr; var u = up * hu;
                Quad(mat, m.MultiplyPoint3x4(centre - r - u), m.MultiplyPoint3x4(centre - r + u), m.MultiplyPoint3x4(centre + r + u), m.MultiplyPoint3x4(centre + r - u), new Vector2(hr * 2f / tile, hu * 2f / tile));
            }

            public void Box(int mat, Matrix4x4 m, Vector3 centre, Vector3 size, float tile = 2f)
            {
                var h = size * 0.5f;
                Face(mat, m, centre + Vector3.forward * h.z, Vector3.forward, Vector3.up, h.y, h.x, tile); Face(mat, m, centre - Vector3.forward * h.z, Vector3.back, Vector3.up, h.y, h.x, tile);
                Face(mat, m, centre + Vector3.right * h.x, Vector3.right, Vector3.up, h.y, h.z, tile); Face(mat, m, centre - Vector3.right * h.x, Vector3.left, Vector3.up, h.y, h.z, tile);
                Face(mat, m, centre + Vector3.up * h.y, Vector3.up, Vector3.forward, h.z, h.x, tile); Face(mat, m, centre - Vector3.up * h.y, Vector3.down, Vector3.forward, h.z, h.x, tile);
            }

            /// <summary>A round post or pipe from a to b.</summary>
            public void Pipe(int mat, Vector3 a, Vector3 b, float radius, int sides = 6)
            {
                var ax = (b - a).normalized; var x = Vector3.Cross(ax, Mathf.Abs(ax.y) > 0.9f ? Vector3.forward : Vector3.up).normalized; var y = Vector3.Cross(ax, x);
                for (int i = 0; i < sides; i++)
                {
                    float p = i * Mathf.PI * 2f / sides, q = (i + 1) * Mathf.PI * 2f / sides; var u = (x * Mathf.Cos(p) + y * Mathf.Sin(p)) * radius; var w = (x * Mathf.Cos(q) + y * Mathf.Sin(q)) * radius;
                    var n = (u + w) * 0.5f; if (Vector3.Dot(Vector3.Cross(b - a, w - u), n) > 0f) Quad(mat, a + u, b + u, b + w, a + w, Vector2.one); else Quad(mat, a + w, b + w, b + u, a + u, Vector2.one);
                }
            }

            /// <summary>A tyre standing flat: outside, top and the hole.</summary>
            public void Tyre(Vector3 at, float r, float h)
            {
                const int n = 10;
                for (int i = 0; i < n; i++)
                {
                    float p = i * Mathf.PI * 2f / n, q = (i + 1) * Mathf.PI * 2f / n; var u = new Vector3(Mathf.Cos(p), 0f, Mathf.Sin(p)); var w = new Vector3(Mathf.Cos(q), 0f, Mathf.Sin(q)); var up = Vector3.up * h;
                    Quad(RaceScenery.Tyre, at + w * r, at + w * r * 0.96f + up, at + u * r * 0.96f + up, at + u * r, Vector2.one);
                    Quad(RaceScenery.Tyre, at + w * r * 0.96f + up, at + w * r * 0.55f + up, at + u * r * 0.55f + up, at + u * r * 0.96f + up, Vector2.one);
                }
            }

            public GameObject Done(Transform parent, string name, Material[] mats, bool shadows)
            {
                if (_v.Count == 0) return null; var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.SetVertices(_v); mesh.SetUVs(0, _uv);
                var used = new List<Material>(); for (int i = 0; i < Count; i++) if (_t[i] != null) used.Add(mats[i]); mesh.subMeshCount = used.Count; int s = 0; for (int i = 0; i < Count; i++) if (_t[i] != null) mesh.SetTriangles(_t[i], s++, false);
                mesh.RecalculateBounds(); mesh.RecalculateNormals(); mesh.UploadMeshData(true);
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(FreeMesh)); go.transform.SetParent(parent, false); go.transform.position = _origin; go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterials = used.ToArray(); mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; return go;
            }
        }

        static Material Mat(Material lit, string name, Color c, float smooth, Texture2D tex = null, float metal = 0f)
        {
            var m = new Material(lit) { name = "Race_" + name }; foreach (var k in new[] { "_EMISSION", "_NORMALMAP" }) m.DisableKeyword(k); m.SetColor("_BaseColor", c); m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureOffset("_BaseMap", Vector2.zero);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal); return m;
        }

        /// <summary>A lamp face: unlit, so it glows by day too (the shader ships in Resources/Lighting); the plain lit colour where it is missing.</summary>
        static Material Lamp(Material lit, Color c, float glow)
        {
            var e = Resources.Load<Material>("Lighting/ARO_LampEmit"); if (e == null || e.shader == null || !e.shader.isSupported) return Mat(lit, "Lamp", c, 0.5f);
            var m = new Material(e); m.SetColor("_BaseColor", c * 0.4f); m.SetColor("_EmissionColor", c * glow); return m;
        }

        static Texture2D Chequer()
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Chequer" }; var w = new Color32(238, 238, 234, 255); var b = new Color32(14, 14, 15, 255); t.SetPixels32(new[] { w, b, b, w }); t.Apply(false, true); return t;
        }

        public static GameObject Build(RouteModel model, RaceTrack track, Material lit, bool light, CrowdRenderer crowd, out Gate start)
        {
            var root = new GameObject("RaceGround"); var road = model.Main; var mats = new Material[Count];
            mats[Conc] = Mat(lit, "Concrete", Color.white, 0.1f, ProcTex.Grain(128, new Color(0.56f, 0.56f, 0.54f), new Color(0.72f, 0.71f, 0.69f), 3, 41, 0.05f));
            mats[White] = Mat(lit, "White", new Color(0.90f, 0.90f, 0.87f), 0.3f); mats[Red] = Mat(lit, "Red", new Color(0.62f, 0.05f, 0.04f), 0.3f); mats[Green] = Mat(lit, "Green", new Color(0.01f, 0.27f, 0.13f), 0.25f);
            mats[Steel] = Mat(lit, "Steel", new Color(0.42f, 0.44f, 0.47f), 0.5f, null, 0.6f); mats[Roof] = Mat(lit, "RoofSheet", Color.white, 0.45f, ProcTex.Stripes(32, new Color(0.60f, 0.63f, 0.66f), new Color(0.49f, 0.52f, 0.55f), 8), 0.3f);
            mats[Stripe] = Mat(lit, "Stripe", Color.white, 0.25f, ProcTex.Stripes(16, new Color(0.88f, 0.88f, 0.85f), new Color(0.62f, 0.05f, 0.04f), 2)); mats[Tyre] = Mat(lit, "Tyre", new Color(0.035f, 0.035f, 0.038f), 0.2f);
            mats[Check] = Mat(lit, "Chequer", Color.white, 0.25f, Chequer()); mats[Dark] = Mat(lit, "Dark", new Color(0.045f, 0.05f, 0.06f), 0.35f); mats[Seat] = Mat(lit, "Seat", new Color(0.02f, 0.30f, 0.16f), 0.35f); mats[Gold] = Mat(lit, "Gold", new Color(0.85f, 0.55f, 0.06f), 0.3f);

            Vector3 At(float s, float lat, float up = 0f) { road.Spline.FrameAt(s, out var p, out _, out var r); return new Vector3(p.X + r.X * lat, road.SurfaceY(s, lat) + up, p.Z + r.Z * lat); }
            Matrix4x4 Frame(float s, float lat = 0f, float up = 0f, float yaw = 0f) { road.Spline.FrameAt(s, out _, out var f, out _); return Matrix4x4.TRS(At(s, lat, up), Quaternion.LookRotation(new Vector3(f.X, 0f, f.Z)) * Quaternion.Euler(0f, yaw, 0f), Vector3.one); }

            // ---- along the whole strip: kerbs, walls
            const float step = 10f; float from = 20f, to = road.Length - 20f; var solid = new GameObject("Walls"); solid.transform.SetParent(root.transform, false);
            for (float c0 = from; c0 < to - 1f; c0 += 120f)
            {
                var mk = new Maker(At(c0, 0f)); float c1 = Mathf.Min(c0 + 120f, to);
                for (float s = c0; s < c1 - 0.5f; s += step)
                {
                    float e = Mathf.Min(s + step, c1);
                    foreach (int k in new[] { -1, 1 })
                    {
                        // seen from the road the wall runs left to right with s on the right-hand side and against it on the left-hand side
                        void Band(int mat, float d0, float h0, float d1, float h1, float v) { float sa = k > 0 ? s : e, sb = k > 0 ? e : s; Quad4(mk, mat, At(sb, k * (WallLat + d0), h0), At(sb, k * (WallLat + d1), h1), At(sa, k * (WallLat + d1), h1), At(sa, k * (WallLat + d0), h0), k, new Vector2((e - s) / 2f, v), (s - c0) / 2f); }
                        Band(Conc, 0f, -0.35f, 0f, 0.10f, 0.25f); Band(Conc, 0f, 0.10f, 0.17f, 0.36f, 0.2f); Band(Conc, 0.17f, 0.36f, 0.21f, 0.62f, 0.15f); Along(mk, Stripe, At(s, k * (WallLat + 0.21f), 0.62f), At(s, k * (WallLat + 0.26f), 0.92f), At(e, k * (WallLat + 0.26f), 0.92f), At(e, k * (WallLat + 0.21f), 0.62f), k, (e - s) / 4f, (s - c0) / 4f);
                        Along(mk, Conc, At(s, k * (WallLat + 0.26f), 0.92f), At(s, k * (WallLat + 0.44f), 0.92f), At(e, k * (WallLat + 0.44f), 0.92f), At(e, k * (WallLat + 0.26f), 0.92f), k, (e - s) / 2f, 0f);
                        Along(mk, Conc, At(s, k * (WallLat + 0.44f), 0.92f), At(s, k * (WallLat + 0.70f), -0.4f), At(e, k * (WallLat + 0.70f), -0.4f), At(e, k * (WallLat + 0.44f), 0.92f), k, (e - s) / 2f, 0f);
                        Along(mk, Stripe, At(s, k * 9.15f, 0.012f), At(s, k * 9.85f, 0.075f), At(e, k * 9.85f, 0.075f), At(e, k * 9.15f, 0.012f), k, (e - s) / 4f, (s - c0) / 4f);      // the painted kerb at the edge of the outer lanes
                        Along(mk, Conc, At(s, k * 9.85f, 0.075f), At(s, k * 9.9f, -0.03f), At(e, k * 9.9f, -0.03f), At(e, k * 9.85f, 0.075f), k, 1f, 0f);
                    }
                }
                mk.Done(root.transform, "Strip", mats, true);
            }
            for (float s = from; s < to; s += 20f) foreach (int k in new[] { -1, 1 })
            {
                float l = Mathf.Min(20f, to - s); var b = new GameObject("Wall"); b.transform.SetParent(solid.transform, false); var m = Frame(s + l * 0.5f, k * (WallLat + 0.55f)); b.transform.SetPositionAndRotation(m.GetColumn(3), m.rotation); var bc = b.AddComponent<BoxCollider>(); bc.size = new Vector3(0.8f, 6f, l + 0.6f); bc.center = new Vector3(0f, 1.5f, 0f);
            }
            foreach (float s in new[] { from, to }) { var b = new GameObject("End"); b.transform.SetParent(solid.transform, false); var m = Frame(s); b.transform.SetPositionAndRotation(m.GetColumn(3), m.rotation); var bc = b.AddComponent<BoxCollider>(); bc.size = new Vector3(28f, 6f, 1.6f); bc.center = new Vector3(0f, 1.5f, 0f); }
            { var mk = new Maker(At(to, 0f)); foreach (float s in new[] { from, to }) for (int i = -17; i <= 17; i++) for (int h = 0; h < 4; h++) mk.Tyre(At(s, i * 0.69f, h * 0.24f), 0.33f, 0.235f); mk.Done(root.transform, "Tyres", mats, !light); }

            // ---- the lines on the road, the places on the grid
            {
                var mk = new Maker(At(track.StartS, 0f));
                foreach (float s in new[] { track.StartS, track.FinishS }) for (int i = 0; i < 6; i++) { float a = -9f + i * 3f; mk.Quad(Check, At(s - 0.75f, a, 0.034f), At(s + 0.75f, a, 0.034f), At(s + 0.75f, a + 3f, 0.034f), At(s - 0.75f, a + 3f, 0.034f), new Vector2(2f, 1f)); }
                foreach (float lat in road.SectionAt(track.StartS).LaneCentres)
                {   // a white box open at the back for each car, its front 0.55 m before the line
                    float f = track.StartS - 0.85f; void Bar(float s0, float s1, float l0, float l1) => mk.Quad(White, At(s0, lat + l0, 0.034f), At(s1, lat + l0, 0.034f), At(s1, lat + l1, 0.034f), At(s0, lat + l1, 0.034f), Vector2.one);
                    Bar(f - 0.12f, f, -1.25f, 1.25f); Bar(f - 2.2f, f - 0.12f, -1.25f, -1.13f); Bar(f - 2.2f, f - 0.12f, 1.13f, 1.25f);
                }
                mk.Done(root.transform, "Lines", mats, false);
            }

            // ---- the gates
            start = null;
            foreach (bool isStart in new[] { true, false })
            {
                float s = isStart ? track.StartS + 6f : track.FinishS; var m = Frame(s); var mk = new Maker(m.GetColumn(3)); float y0 = Mathf.Min(At(s, GateHalf).y, At(s, -GateHalf).y) - m.GetColumn(3).y - 0.3f;
                foreach (int k in new[] { -1, 1 })
                {
                    mk.Box(Conc, m, new Vector3(k * GateHalf, y0 + 0.55f, 0f), new Vector3(1.0f, 1.1f, 1.0f));
                    foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) mk.Pipe(Steel, m.MultiplyPoint3x4(new Vector3(k * GateHalf + a * 0.32f, y0 + 1f, b * 0.32f)), m.MultiplyPoint3x4(new Vector3(k * GateHalf + a * 0.32f, 8.1f, b * 0.32f)), 0.055f);
                    for (float y = 1f; y < 7.4f; y += 0.8f) foreach (int b in new[] { -1, 1 }) { mk.Pipe(Steel, m.MultiplyPoint3x4(new Vector3(k * GateHalf - 0.32f, y, b * 0.32f)), m.MultiplyPoint3x4(new Vector3(k * GateHalf + 0.32f, y + 0.8f, b * 0.32f)), 0.028f, 4); mk.Pipe(Steel, m.MultiplyPoint3x4(new Vector3(k * GateHalf + b * 0.32f, y, -0.32f)), m.MultiplyPoint3x4(new Vector3(k * GateHalf + b * 0.32f, y + 0.8f, 0.32f)), 0.028f, 4); }
                }
                foreach (float y in new[] { 6.5f, 8.1f }) foreach (int b in new[] { -1, 1 }) mk.Pipe(Steel, m.MultiplyPoint3x4(new Vector3(-GateHalf - 0.3f, y, b * 0.32f)), m.MultiplyPoint3x4(new Vector3(GateHalf + 0.3f, y, b * 0.32f)), 0.055f);
                for (float x = -GateHalf + 0.6f; x < GateHalf - 0.6f; x += 1.6f) foreach (int b in new[] { -1, 1 }) mk.Pipe(Steel, m.MultiplyPoint3x4(new Vector3(x, 6.5f, b * 0.32f)), m.MultiplyPoint3x4(new Vector3(x + 0.8f, 8.1f, b * 0.32f)), 0.028f, 4);
                mk.Box(isStart ? Green : Dark, m, new Vector3(0f, 7.3f, 0f), new Vector3(15f, 1.9f, 0.9f)); if (!isStart) foreach (int k in new[] { -1, 1 }) mk.Box(Check, m, new Vector3(k * 10.1f, 7.3f, 0f), new Vector3(5.2f, 1.9f, 0.9f), 1.27f);
                mk.Box(Gold, m, new Vector3(0f, 6.30f, 0f), new Vector3(15f, 0.10f, 0.96f)); mk.Box(Gold, m, new Vector3(0f, 8.30f, 0f), new Vector3(15f, 0.10f, 0.96f));
                if (isStart) mk.Box(Dark, m, new Vector3(0f, 5.55f, -0.25f), new Vector3(5.6f, 1.15f, 0.35f));
                mk.Done(root.transform, isStart ? "StartGate" : "FinishGate", mats, true);
                foreach (int k in new[] { -1, 1 }) Sign(root.transform, m.MultiplyPoint3x4(new Vector3(0f, 7.3f, k * 0.47f)), m.rotation * (k > 0 ? Vector3.forward : Vector3.back), 14.4f, 1.6f, k > 0 ? "KANO RACEWAY" : isStart ? "START" : "FINISH", Color.white);
                if (isStart)
                {
                    var lamps = new Renderer[5]; var lm = Lens();
                    for (int i = 0; i < 5; i++) { var l = new GameObject("Lamp" + i, typeof(MeshFilter), typeof(MeshRenderer)); l.transform.SetParent(root.transform, false); l.transform.SetPositionAndRotation(m.MultiplyPoint3x4(new Vector3((i - 2) * 1.05f, 5.55f, -0.45f)), m.rotation); l.GetComponent<MeshFilter>().sharedMesh = lm; lamps[i] = l.GetComponent<MeshRenderer>(); lamps[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                    start = new Gate(lamps, Lamp(lit, new Color(0.10f, 0.03f, 0.03f), 0f), Lamp(lit, new Color(1f, 0.05f, 0.03f), 1.6f), Lamp(lit, new Color(0.05f, 1f, 0.25f), 1.4f));
                }
            }

            // ---- where people are: fences, flags, boards, stands
            foreach (float mid in new[] { track.StartS - 15f, track.FinishS - 10f })
            {
                var mk = new Maker(At(mid, 0f));
                foreach (int k in new[] { -1, 1 })
                {
                    for (float s = mid - 80f; s < mid + 79f; s += 4f)
                    {
                        var a = At(s, k * (WallLat + 0.95f), -0.2f); var b = At(s, k * (WallLat + 0.95f), 3.3f); var top = At(s, k * (WallLat + 0.55f), 3.8f); mk.Pipe(Steel, a, b, 0.035f, 5); mk.Pipe(Steel, b, top, 0.03f, 4);
                        for (int w = 0; w < 7; w++) mk.Pipe(Steel, At(s, k * (WallLat + 0.95f), 1.05f + w * 0.36f), At(s + 4f, k * (WallLat + 0.95f), 1.05f + w * 0.36f), 0.008f, 3);
                    }
                    for (float s = mid - 70f; s <= mid + 71f; s += 20f)
                    {   // the green-white-green, waving a little
                        var p0 = At(s, k * 15.5f, -0.2f); var p1 = At(s, k * 15.5f, 7.6f); mk.Pipe(White, p0, p1, 0.045f, 6); road.Spline.FrameAt(s, out _, out var f, out var r); var along = new Vector3(f.X, 0f, f.Z); var side = new Vector3(r.X, 0f, r.Z);
                        Vector3 F(float x, float y) => p1 + along * (x * 1.9f) + side * (Mathf.Sin(x * 6.5f + s) * 0.13f * x) + Vector3.up * (y * 1.2f - 1.25f - x * x * 0.14f);
                        for (int i = 0; i < 9; i++) { float x0 = i / 9f, x1 = (i + 1) / 9f; int mat = i / 3 == 1 ? White : Green; mk.Quad(mat, F(x0, 0f), F(x0, 1f), F(x1, 1f), F(x1, 0f), Vector2.one); mk.Quad(mat, F(x1, 0f), F(x1, 1f), F(x0, 1f), F(x0, 0f), Vector2.one); }
                    }
                    string[] words = { "AFRICAN ROADS ONLINE", "THE STRONGEST ENGINE WINS", "KANO RACEWAY", "YOUR ADVERT HERE" };
                    for (int i = 0; i < 4; i++)
                    {   // the boards over the wall: the game's own name today, a place to sell later (docs/RACES.md)
                        float s = mid - 60f + i * 40f; var m = Frame(s, k * (WallLat + 1.15f), 1.95f, k > 0 ? -90f : 90f); mk.Box(i % 2 == 0 ? Green : i == 1 ? Dark : Gold, m, Vector3.zero, new Vector3(11f, 1.5f, 0.08f));
                        Sign(root.transform, m.MultiplyPoint3x4(new Vector3(0f, 0f, 0.06f)), m.rotation * Vector3.forward, 10.4f, 1.1f, words[(i + (k > 0 ? 0 : 2)) % 4], Color.white);
                    }
                }
                mk.Done(root.transform, "Fence", mats, !light);
            }
            foreach (var plate in model.Sites) if (plate.Id.StartsWith("stand_")) Stand(root.transform, road, plate, mats, light, crowd);

            // ---- floodlights: masts behind the fences that light the cars and the stands at night
            foreach (float mid in new[] { track.StartS - 4f, track.FinishS - 4f })
            {
                var mk = new Maker(At(mid, 0f)); foreach (int k in new[] { -1, 1 }) foreach (float d in new[] { -26f, 26f })
                {
                    var m = Frame(mid + d, k * 17f, 0f, k > 0 ? -90f : 90f); mk.Pipe(Steel, m.MultiplyPoint3x4(new Vector3(0f, -0.4f, 0f)), m.MultiplyPoint3x4(new Vector3(0f, 14.5f, 0f)), 0.13f, 8); mk.Box(Dark, m, new Vector3(0f, 14.6f, 0.1f), new Vector3(3.2f, 1.5f, 0.3f));
                    var face = new Maker(m.GetColumn(3)); for (int i = 0; i < 8; i++) { var c = new Vector3((i % 4 - 1.5f) * 0.74f, 14.25f + i / 4 * 0.66f, 0.27f); face.Quad(White, m.MultiplyPoint3x4(c + new Vector3(0.3f, -0.26f, 0f)), m.MultiplyPoint3x4(c + new Vector3(0.3f, 0.26f, 0f)), m.MultiplyPoint3x4(c + new Vector3(-0.3f, 0.26f, 0f)), m.MultiplyPoint3x4(c + new Vector3(-0.3f, -0.26f, 0f)), Vector2.one); }
                    var fo = face.Done(root.transform, "FloodFace", mats, false); fo.AddComponent<Flood>().Lit = Lamp(lit, new Color(1f, 0.97f, 0.90f), 1.8f);
                    if (light) continue; var lo = new GameObject("Flood", typeof(Light)); lo.transform.SetParent(root.transform, false); lo.transform.position = m.MultiplyPoint3x4(new Vector3(0f, 14.4f, 0.6f)); lo.transform.rotation = Quaternion.LookRotation(At(mid + d * 0.55f, -k * 7f, 0f) - lo.transform.position);
                    var li = lo.GetComponent<Light>(); li.type = LightType.Spot; li.range = 62f; li.spotAngle = 118f; li.innerSpotAngle = 70f; li.intensity = 420f; li.color = new Color(1f, 0.96f, 0.88f); li.shadows = LightShadows.None; li.enabled = false;
                }
                mk.Done(root.transform, "Masts", mats, false);
            }

            // ---- how far still
            for (float left = 500f; left < track.LengthM; left += 500f)
            {
                float s = track.FinishS - left; var mk = new Maker(At(s, 0f)); foreach (int k in new[] { -1, 1 }) { var m = Frame(s, k * 14.6f); mk.Pipe(Steel, m.MultiplyPoint3x4(new Vector3(0f, -0.3f, 0f)), m.MultiplyPoint3x4(new Vector3(0f, 4.4f, 0f)), 0.07f); mk.Box(Green, m, new Vector3(0f, 3.9f, -0.1f), new Vector3(3.2f, 1.5f, 0.08f)); Sign(root.transform, m.MultiplyPoint3x4(new Vector3(0f, 3.9f, -0.16f)), m.rotation * Vector3.back, 3f, 1.2f, left.ToString("0") + " m", Color.white); }
                mk.Done(root.transform, "Distance", mats, false);
            }
            return root;
        }

        /// <summary>A quad between two places along the road, given as inner and outer edge at the first place, then outer and inner edge at the second; it faces the road or the sky on either side of it.</summary>
        static void Along(Maker mk, int mat, Vector3 in0, Vector3 out0, Vector3 out1, Vector3 in1, int side, float len, float v0)
        {   // the texture runs along the road (its bands are across V)
            if (side > 0) mk.Quad(mat, in0, in1, out1, out0, new Vector2(0.25f, len), new Vector2(0f, v0)); else mk.Quad(mat, out0, out1, in1, in0, new Vector2(0.25f, len), new Vector2(0f, v0));
        }

        static void Quad4(Maker mk, int mat, Vector3 lowB, Vector3 highB, Vector3 highA, Vector3 lowA, int side, Vector2 uv, float u0) => mk.Quad(mat, lowB, highB, highA, lowA, uv, new Vector2(u0, 0f));

        public static void Floodlights(GameObject ground, bool on) { foreach (var l in ground.GetComponentsInChildren<Light>(true)) l.enabled = on; foreach (var f in ground.GetComponentsInChildren<Flood>(true)) f.Show(on); Debug.Log("[Race] floodlights " + (on ? "on" : "off")); }

        /// <summary>The round face of a lamp, looking back along the road.</summary>
        static Mesh Lens()
        {
            const int n = 20; var v = new Vector3[n + 1]; var t = new int[n * 3]; for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; v[i + 1] = new Vector3(Mathf.Cos(a) * 0.36f, Mathf.Sin(a) * 0.36f, 0f); t[i * 3] = 0; t[i * 3 + 1] = (i + 1) % n + 1; t[i * 3 + 2] = i + 1; }
            var m = new Mesh { name = "Lens", vertices = v, triangles = t }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        static void Sign(Transform parent, Vector3 at, Vector3 faces, float w, float h, string text, Color col)
        {
            var go = new GameObject("Sign", typeof(RectTransform), typeof(Canvas)); go.transform.SetParent(parent, false); go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace; var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(w * 100f, h * 100f); rt.localScale = Vector3.one * 0.01f;
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-faces));      // a world canvas reads from its -z side
            var t = UIKit.Label(go.transform, text, 100, col, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); t.fontStyle = FontStyle.Bold; t.resizeTextForBestFit = true; t.resizeTextMinSize = 10; t.resizeTextMaxSize = Mathf.Max(20, (int)(h * 86f)); t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        // ------------------------------------------------------------------------------------------------------------------ a stand
        const int Rows = 9; const float RowDeep = 0.95f, RowUp = 0.44f, Front = 1.25f;
        static void Stand(Transform parent, RoadCorridor road, SitePlate plate, Material[] mats, bool light, CrowdRenderer crowd)
        {
            var c = plate.ToWorld(0f, 0f); var right = new Vector3(plate.RightX, 0f, plate.RightZ); road.Spline.Nearest(c.X, c.Z, 200f, out _, out float lat, out _); var toRoad = lat > 0f ? -right : right;
            float half = plate.HalfD - 12f; var pos = new Vector3(c.X, plate.BaseY, c.Z) + toRoad * (plate.HalfW - 4f); var m = Matrix4x4.TRS(pos, Quaternion.LookRotation(toRoad), Vector3.one); var mk = new Maker(pos);      // local: x along the road, z towards it, the steps go up behind
            float deep = Rows * RowDeep, high = Front + Rows * RowUp;
            for (int i = 0; i < Rows; i++)
            {
                float y = Front + i * RowUp; mk.Box(Conc, m, new Vector3(0f, y * 0.5f, -(i + 0.5f) * RowDeep), new Vector3(half * 2f, y, RowDeep), 3f);
                for (float x = -half + 1f; x < half - 5f; x += 7.6f) mk.Box(Seat, m, new Vector3(x + 3.1f, y + 0.36f, -(i + 0.78f) * RowDeep), new Vector3(6.2f, 0.07f, 0.34f));      // benches with a passage between them
                for (float x = -half + 1f; x < half - 5f; x += 7.6f) foreach (float d in new[] { 0.5f, 3.1f, 5.7f }) mk.Box(Dark, m, new Vector3(x + d, y + 0.17f, -(i + 0.78f) * RowDeep), new Vector3(0.06f, 0.34f, 0.3f));
            }
            mk.Box(Conc, m, new Vector3(0f, high * 0.5f + 1.2f, -deep - 0.15f), new Vector3(half * 2f, high + 2.4f, 0.3f), 3f); foreach (int k in new[] { -1, 1 }) mk.Box(Conc, m, new Vector3(k * (half + 0.12f), high * 0.5f, -deep * 0.5f), new Vector3(0.24f, high + 0.9f, deep), 3f);
            mk.Box(Green, m, new Vector3(0f, Front * 0.5f, 0.05f), new Vector3(half * 2f, Front, 0.1f)); foreach (float y in new[] { 0.45f, 0.95f }) mk.Pipe(Steel, m.MultiplyPoint3x4(new Vector3(-half, Front + y, 0f)), m.MultiplyPoint3x4(new Vector3(half, Front + y, 0f)), 0.03f, 6);
            float roofB = high + 4.6f, roofF = roofB - 0.9f + 1.4f;
            for (float x = -half; x <= half + 0.1f; x += half * 2f / 12f)
            {
                mk.Pipe(Steel, m.MultiplyPoint3x4(new Vector3(x, Front - 0.4f, 0f)), m.MultiplyPoint3x4(new Vector3(x, Front + 0.95f, 0f)), 0.03f, 5); mk.Box(Steel, m, new Vector3(x, roofB * 0.5f, -deep - 0.5f), new Vector3(0.28f, roofB, 0.28f));
                mk.Pipe(Steel, m.MultiplyPoint3x4(new Vector3(x, roofB, -deep - 0.5f)), m.MultiplyPoint3x4(new Vector3(x, roofF, 1.4f)), 0.10f, 6); mk.Pipe(Steel, m.MultiplyPoint3x4(new Vector3(x, roofB - 2.3f, -deep - 0.5f)), m.MultiplyPoint3x4(new Vector3(x, (roofB + roofF) * 0.5f, -deep * 0.45f)), 0.07f, 5);
            }
            var tl = new Vector3(-half - 0.8f, roofF + 0.14f, 1.8f); var bl = new Vector3(-half - 0.8f, roofB + 0.14f, -deep - 1.1f); var w = Vector3.right * (half * 2f + 1.6f);
            Vector3 W(Vector3 v) => m.MultiplyPoint3x4(v); var roofUv = new Vector2((deep + 2.9f) / 4f, (half * 2f + 1.6f) / 4f);
            mk.Quad(Roof, W(bl), W(bl + w), W(tl + w), W(tl), roofUv); mk.Quad(Roof, W(tl), W(tl + w), W(bl + w), W(bl), roofUv);      // top and underside (their winding is opposite, so each side has a face whichever way the stand looks)
            mk.Box(Green, m, new Vector3(0f, roofF - 0.05f, 1.85f), new Vector3(half * 2f + 1.6f, 1.0f, 0.12f)); mk.Done(parent, "Stand", mats, true);
            foreach (float x in new[] { -half * 0.5f, half * 0.5f }) Sign(parent, W(new Vector3(x, roofF - 0.05f, 1.93f)), toRoad, 26f, 0.82f, x < 0f ? "KANO RACEWAY" : "AFRICAN ROADS ONLINE", Color.white);

            if (crowd == null) return; var people = new List<(Vector3, float)>(); int n = light ? 50 : 200, seed = Mathf.RoundToInt(c.X * 3f + c.Z); float yaw = Quaternion.LookRotation(toRoad).eulerAngles.y;
            var taken = new HashSet<int>();
            for (int i = 0; i < n * 3 && people.Count < n; i++)
            {
                int row = Mathf.Min(Rows - 1, (int)(Mathx.Hash01(seed, i) * Rows)), seat = (int)(Mathx.Hash01(seed + 1, i) * (half * 2f - 2f) / 0.7f); if (!taken.Add(row * 1000 + seat)) continue;
                people.Add((new Vector3(-half + 1f + seat * 0.7f, Front + row * RowUp, -(row + 0.34f) * RowDeep), yaw + (Mathx.Hash01(seed + 2, i) - 0.5f) * 50f));
            }
            for (int i = 0; i < people.Count; i++) people[i] = (W(people[i].Item1), people[i].Item2);
            var mesh = crowd.StandingPeople(people, pos, seed, out var mat); if (mesh == null) return;
            var go = new GameObject("Spectators", typeof(MeshFilter), typeof(MeshRenderer), typeof(FreeMesh)); go.transform.SetParent(parent, false); go.transform.position = pos; go.GetComponent<MeshFilter>().sharedMesh = mesh; var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Debug.Log($"[Race] {plate.Id}: {people.Count} spectators, {mesh.GetIndexCount(0) / 3} triangles");
        }
    }

    /// <summary>The lamp faces of a floodlight mast: white glass by day, glowing at night.</summary>
    public sealed class Flood : MonoBehaviour { public Material Lit; Material _day; public void Show(bool on) { var r = GetComponent<MeshRenderer>(); if (_day == null) _day = r.sharedMaterial; r.sharedMaterial = on ? Lit : _day; } }

    /// <summary>Gives the mesh built for this object back when the object goes.</summary>
    public sealed class FreeMesh : MonoBehaviour { void OnDestroy() { var f = GetComponent<MeshFilter>(); if (f != null && f.sharedMesh != null) Destroy(f.sharedMesh); } }
}
