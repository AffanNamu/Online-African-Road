using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    // Great rocks and hills seen from a route (Abuja's Aso Rock, 2026-12-23): they stand kilometres beyond the loaded ground, so they are drawn whole, all the time, as one light mesh. Optional: a route without `hills` is built exactly as before.

    /// <summary>One rock or hill: where its middle is, how high it stands above the ground, how wide it is (half widths before turning), and how bald: 1 = a bare granite dome with steep shoulders, 0 = a green hill.</summary>
    [Serializable] public class HillSpec { public string id; public float x, z, height, radiusX, radiusZ, yawDeg, bald = 1f; public int seed; }

    public static class HillSub { public const int Rock = 0, Scrub = 1, Count = 2; }

    public static class HillGeometry
    {
        public const float Tile = 160f, FarGroundReach = 9000f;
        public static bool Any(RouteSpec spec) => spec != null && spec.hills != null && spec.hills.Length > 0;

        public static void Validate(RouteSpec spec, List<string> e)
        {
            foreach (var h in spec.hills ?? new HillSpec[0])
            {
                if (h == null || string.IsNullOrEmpty(h.id)) { e.Add("hills: a hill has no id"); continue; }
                if (!(h.height >= 10f && h.height <= 900f)) e.Add("hill '" + h.id + "': height must be 10..900 m");
                if (!(h.radiusX >= 30f && h.radiusX <= 6000f && h.radiusZ >= 30f && h.radiusZ <= 6000f)) e.Add("hill '" + h.id + "': half widths must be 30..6000 m");
                if (!(h.bald >= 0f && h.bald <= 1f)) e.Add("hill '" + h.id + "': bald must be 0..1");
                // a hill is only a picture: nobody can drive on it, so no road may come near its foot
                float near = float.MaxValue; void See(ControlPoint[] cps) { foreach (var c in cps ?? new ControlPoint[0]) near = Math.Min(near, (float)Math.Sqrt((c.x - h.x) * (c.x - h.x) + (c.z - h.z) * (c.z - h.z))); }
                See(spec.controlPoints); foreach (var r in spec.roads ?? new RoadSpec[0]) See(r?.controlPoints);
                if (near < Math.Max(h.radiusX, h.radiusZ) * 1.12f + 60f) e.Add("hill '" + h.id + "' comes to within " + (int)near + " m of a road: its foot must stay clear");
            }
        }

        static float Hash(int s, int x, int y) { unchecked { uint h = (uint)(s * 374761393 + x * 668265263 + y * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xFFFF) / 65535f; } }
        /// <summary>Value noise on a cylinder: `a` wraps after `cells` cells, so the hill closes on itself.</summary>
        static float Noise(int s, float a, float b, int cells)
        {
            int x = (int)Math.Floor(a), y = (int)Math.Floor(b); float fx = a - x, fy = b - y; fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy); int X(int i) => ((i % cells) + cells) % cells;
            return Mathx.Lerp(Mathx.Lerp(Hash(s, X(x), y), Hash(s, X(x + 1), y), fx), Mathx.Lerp(Hash(s, X(x), y + 1), Hash(s, X(x + 1), y + 1), fx), fy);
        }

        /// <summary>Height share at a share u of the way from the middle to the foot: a bald rock is a blunt peak on broad shoulders that fall steeply at the foot; a hill falls evenly.</summary>
        static float Fall(float u, float bald)
        {
            float dome = u >= 1f ? 0f : 0.55f * (float)Math.Pow(1f - Math.Pow(u, 2.4), 0.7) + 0.45f * (float)Math.Pow(1f - u, 0.85), hill = 0.5f * (1f + (float)Math.Cos(Math.PI * Math.Min(1f, u))); return Mathx.Lerp(hill, dome, bald);
        }

        /// <summary>The hill as a mesh round its own middle at ground level: `rings` by `sides`, about 2 x rings x sides triangles. Rock where it is steep or high on a bald hill, scrub elsewhere.</summary>
        public static MeshBuffers Build(HillSpec h, int rings = 22, int sides = 72)
        {
            var mb = new MeshBuffers(HillSub.Count); float c = (float)Math.Cos(h.yawDeg * Math.PI / 180.0), s = (float)Math.Sin(h.yawDeg * Math.PI / 180.0); var p = new V3[rings + 1, sides + 1]; float mean = (h.radiusX + h.radiusZ) * 0.5f;
            for (int i = 0; i <= rings; i++)
                for (int k = 0; k <= sides; k++)
                {
                    float t = i / (float)rings, u = (float)Math.Pow(t, 0.8), a = (k % sides) / (float)sides; double w = a * 2.0 * Math.PI;
                    // the outline is uneven, the shoulders are cut by gullies, the top is uneven too
                    float edge = 1f + 0.24f * (Noise(h.seed, a * 7f, 0f, 7) - 0.5f) + 0.10f * (Noise(h.seed + 5, a * 19f, u * 2f, 19) - 0.5f), r = u * edge; float gully = Noise(h.seed + 9, a * 26f, 0.3f + u * 1.2f, 26), lump = Noise(h.seed + 13, a * 6f, u * 3f, 6);
                    float y = h.height * Fall(u, h.bald) * (1f - 0.16f * (1f - gully) * u) * (0.80f + 0.40f * Mathx.Lerp(0.5f, lump, Math.Min(1f, u * 3f)));
                    float q = 0.16f * h.bald; y *= 1f + q * (float)Math.Cos(w - h.seed) * Math.Min(1f, u * 1.6f); if (i == rings) y = -6f;                                     // one shoulder is higher; the foot goes under the ground
                    float lx = (float)Math.Cos(w) * r * h.radiusX, lz = (float)Math.Sin(w) * r * h.radiusZ; p[i, k] = new V3(lx * c + lz * s, y, -lx * s + lz * c);
                }
            var seen = new Dictionary<(int, int, int), int>(); float per = (float)(2.0 * Math.PI) * mean * 0.7f / Tile;
            int At(int sub, int i, int k)
            {   // shared corners, so the rock is shaded smooth; a corner used by rock and by scrub exists twice, with its own texture place
                if (seen.TryGetValue((sub, i, k), out int v)) return v; var q = p[i, k];
                return seen[(sub, i, k)] = mb.Add(q, sub == HillSub.Scrub ? new V2((q.X + h.x) / TerrainGeometry.TileMetres, (q.Z + h.z) / TerrainGeometry.TileMetres) : new V2(k / (float)sides * per, i / (float)rings * mean / Tile));
            }
            void Up(int sub, (int i, int k) a, (int i, int k) b, (int i, int k) d)
            {
                V3 x = p[a.i, a.k], y = p[b.i, b.k], z = p[d.i, d.k]; float t = MeshBuffers.Cross(y - x, z - x).Y; if (Math.Abs(t) < 1e-3f) return; if (t < 0f) { var m = b; b = d; d = m; }
                mb.Tri(sub, At(sub, a.i, a.k), At(sub, b.i, b.k), At(sub, d.i, d.k));
            }
            for (int i = 0; i < rings; i++)
                for (int k = 0; k < sides; k++)
                {
                    V3 a = p[i, k], b = p[i, k + 1], d = p[i + 1, k], e = p[i + 1, k + 1]; var n = MeshBuffers.Cross(e - a, b - d); float len = Math.Max(1e-4f, n.Length), up = Math.Abs(n.Y) / len, hm = (a.Y + e.Y) * 0.5f / h.height;
                    float wild = Hash(h.seed + 21, i / 2, k / 2) * 0.22f; int sub = h.bald > 0.3f && (up < 0.80f + wild * 0.4f || hm > 0.42f + wild) && hm > 0.10f + wild ? HillSub.Rock : up < 0.55f ? HillSub.Rock : HillSub.Scrub;
                    Up(sub, (i, k), (i, k + 1), (i + 1, k + 1)); Up(sub, (i, k), (i + 1, k + 1), (i + 1, k));
                }
            return mb;
        }

        /// <summary>Flat land round the whole route, a little under the real ground, out to the hills: what is seen beyond the loaded chunks.</summary>
        public static MeshBuffers FarGround(RouteModel m, float maxEdge = 1100f)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue; void See(float x, float z, float r) { x0 = Math.Min(x0, x - r); x1 = Math.Max(x1, x + r); z0 = Math.Min(z0, z - r); z1 = Math.Max(z1, z + r); }
            foreach (var c in m.AllCorridors) for (float s = 0f; s < c.Length; s += 200f) { var p = c.Spline.PositionAt(s); See(p.X, p.Z, FarGroundReach); }
            foreach (var h in m.Spec.hills) See(h.x, h.z, Math.Max(h.radiusX, h.radiusZ) + 1500f);
            var mb = new MeshBuffers(TerrainSub.Count); ShoreGeometry.Flat(mb, new[] { x0, z0, x0, z1, x1, z1, x1, z0 }, m.Spec.terrain.baseElevation - Math.Abs(m.Spec.terrain.hillAmplitude) - ShoreGeometry.FarLandDrop, maxEdge); return mb;
        }
    }
}
