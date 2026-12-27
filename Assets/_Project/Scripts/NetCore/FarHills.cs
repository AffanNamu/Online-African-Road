using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    // Great rocks and hills seen from a route (Abuja's Aso Rock, 2026-12-23): they stand kilometres beyond the loaded ground, so they are drawn whole, all the time, as one light mesh. Optional: a route without `hills` is built exactly as before.

    /// <summary>One rock or hill: where its middle is, how high it stands above the ground, how wide it is (half widths before turning), and how bald: 1 = a bare granite dome with steep shoulders, 0 = a green hill.</summary>
    [Serializable] public class HillSpec { public string id; public float x, z, height, radiusX, radiusZ, yawDeg, bald = 1f; public int seed;
        /// <summary>Share of the hill that is a level top with a steep edge (Mount Patti, Lokoja); 0 = a peak.</summary>
        public float flat;
        /// <summary>Trees per hectare on its slopes, drawn as round crowns; 0 = none.</summary>
        public float trees;
        /// <summary>1 = one great rounded rock with nearly upright, streaked sides (Aso Rock); 0 = an ordinary hill. Values between mix the two.</summary>
        public float dome;
        /// <summary>Radio masts on the top (Mount Patti).</summary>
        public int masts; }

    /// <summary>Woods on land no road reaches (river islands, the far bank): a closed outline x, z, x, z ... filled with round crowns.</summary>
    [Serializable] public class WoodSpec { public string id; public float[] xz; public float trees = 8f, size = 6f; public int seed; }

    public static class HillSub { public const int Rock = 0, Scrub = 1, Count = 2; }

    public static class HillGeometry
    {
        public const float GreatTile = 420f, FarGroundReach = 9000f;
        public static bool Any(RouteSpec spec) => spec != null && ((spec.hills != null && spec.hills.Length > 0) || (spec.woods != null && spec.woods.Length > 0));

        public static void Validate(RouteSpec spec, List<string> e)
        {
            foreach (var h in spec.hills ?? new HillSpec[0])
            {
                if (h == null || string.IsNullOrEmpty(h.id)) { e.Add("hills: a hill has no id"); continue; }
                if (!(h.height >= 10f && h.height <= 900f)) e.Add("hill '" + h.id + "': height must be 10..900 m");
                if (!(h.radiusX >= 30f && h.radiusX <= 6000f && h.radiusZ >= 30f && h.radiusZ <= 6000f)) e.Add("hill '" + h.id + "': half widths must be 30..6000 m");
                if (!(h.bald >= 0f && h.bald <= 1f)) e.Add("hill '" + h.id + "': bald must be 0..1");
                if (!(h.flat >= 0f && h.flat <= 0.8f)) e.Add("hill '" + h.id + "': flat must be 0..0.8"); if (!(h.trees >= 0f && h.trees <= 40f)) e.Add("hill '" + h.id + "': trees must be 0..40 per hectare");
                if (!(h.dome >= 0f && h.dome <= 1f)) e.Add("hill '" + h.id + "': dome must be 0..1"); if (h.masts < 0 || h.masts > 8) e.Add("hill '" + h.id + "': masts must be 0..8");
                // a hill is only a picture: nobody can drive on it, so no road may come near its foot (its outline swings out to 1.17 of the half widths)
                float hc = (float)Math.Cos(h.yawDeg * Math.PI / 180.0), hs = (float)Math.Sin(h.yawDeg * Math.PI / 180.0), room = float.MaxValue, thin = Math.Min(h.radiusX, h.radiusZ);
                void See(ControlPoint[] cps) { foreach (var c in cps ?? new ControlPoint[0]) { float dx = c.x - h.x, dz = c.z - h.z, lx = (dx * hc - dz * hs) / h.radiusX, lz = (dx * hs + dz * hc) / h.radiusZ; room = Math.Min(room, ((float)Math.Sqrt(lx * lx + lz * lz) - 1.17f) * thin); } }
                See(spec.controlPoints); foreach (var r in spec.roads ?? new RoadSpec[0]) See(r?.controlPoints);
                if (room < 50f) e.Add("hill '" + h.id + "' comes to within " + (int)room + " m of a road: its foot must stay clear");
            }
            foreach (var w in spec.woods ?? new WoodSpec[0])
            {
                if (w == null || string.IsNullOrEmpty(w.id) || w.xz == null || w.xz.Length < 6 || w.xz.Length % 2 != 0) { e.Add("woods: each needs an id and an outline of at least three x, z pairs"); continue; }
                if (!(w.trees > 0f && w.trees <= 40f) || !(w.size >= 2f && w.size <= 20f)) e.Add("woods '" + w.id + "': trees must be up to 40 per hectare, size 2..20 m");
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
        static float Fall(float u, float bald, float flat)
        {
            if (flat > 0f) { float t = (Math.Min(1f, u) - flat) / (1f - flat); if (t <= 0f) return 1f - 0.03f * u / flat; u = t; float edge = 0.5f * (1f + (float)Math.Cos(Math.PI * u)); return 0.97f * Mathx.Lerp(edge, (float)Math.Pow(1f - u, 1.35), 0.55f); }
            // broken rock and scrub lie against the foot of the bald face, so it never ends in an upright step
            const float foot = 0.86f, talus = 0.13f; float k = u / foot, dome = u >= 1f ? 0f : u > foot ? talus * (1f - (u - foot) / (1f - foot)) : talus + (1f - talus) * (0.55f * (float)Math.Pow(1f - Math.Pow(k, 2.4), 0.7) + 0.45f * (float)Math.Pow(1f - k, 0.85)), hill = 0.5f * (1f + (float)Math.Cos(Math.PI * Math.Min(1f, u))); return Mathx.Lerp(hill, dome, bald);
        }

        /// <summary>Height share of one great rounded rock: almost level on top, then ever steeper, and a short skirt of broken rock at the foot.</summary>
        static float Monolith(float u) { const float foot = 0.88f, talus = 0.10f; if (u >= 1f) return 0f; if (u > foot) return talus * (1f - (u - foot) / (1f - foot)); return talus + (1f - talus) * (float)Math.Pow(1f - Math.Pow(u / foot, 2.3), 0.62); }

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
                    float y = h.height * Fall(u, h.bald, h.flat) * (1f - (h.flat > 0f ? 0.30f * Mathx.Clamp01((u - h.flat) * 5f) : 0.16f * u) * (1f - gully)) * (h.flat > 0f ? 0.95f + 0.10f * lump : 0.80f + 0.40f * Mathx.Lerp(0.5f, lump, Math.Min(1f, u * 3f)));
                    // spurs run down from the top with hollows between them: strongest half way down, none on the top or at the foot
                    if (h.flat > 0f || h.bald < 0.9f) { float spur = Math.Abs(2f * Noise(h.seed + 17, a * 11f + u * 0.8f, u * 1.3f, 11) - 1f), mid = Mathx.Clamp01(4f * u * (1f - u)); y *= 1f - 0.34f * mid * (1f - spur) * (1f - h.bald * 0.5f); }
                    if (h.dome > 0f)
                    {   // the rock leans: its middle stands to one side, so one face is steep and the other runs out; shallow flutes where rain runs down
                        float lean = (float)Math.Cos(w - h.seed * 0.7f), v = Math.Min(1f, (float)Math.Pow(u, 1f + 0.55f * lean)), deep = Noise(h.seed + 29, a * 9f, 0.2f + u, 9), flute = Mathx.Lerp(1f, Noise(h.seed + 23, a * 24f + 0.6f * deep, 0.4f + u * 0.5f, 24), Math.Min(1f, deep * 1.6f)), bulge = Noise(h.seed + 37, a * 4f, u * 1.6f, 4);
                        y = Mathx.Lerp(y, h.height * Monolith(v) * (1f - 0.10f * Mathx.Clamp01((u - 0.30f) * 2.2f) * (1f - flute)) * (1f - 0.34f * Math.Min(1f, u * 1.6f) * (1f - bulge)) * (1f - 0.10f * Noise(h.seed + 43, a * 13f, u * 4f, 13) * Mathx.Clamp01((u - 0.12f) * 3f)), h.dome);
                    }
                    float q = 0.16f * h.bald * (1f - h.dome); y *= 1f + q * (float)Math.Cos(w - h.seed) * Math.Min(1f, u * 1.6f); if (i == rings) y = -6f;                                     // one shoulder is higher; the foot goes under the ground
                    float lx = (float)Math.Cos(w) * r * h.radiusX, lz = (float)Math.Sin(w) * r * h.radiusZ; p[i, k] = new V3(lx * c + lz * s, y, -lx * s + lz * c);
                }
            var seen = new Dictionary<(int, int, int), int>();
            int At(int sub, int i, int k)
            {   // shared corners, so the rock is shaded smooth; a corner used by rock and by scrub exists twice, with its own texture place
                if (seen.TryGetValue((sub, i, k), out int v)) return v; var q = p[i, k];
                if (sub == HillSub.Rock)
                {   // bare rock: the texture lies on it as seen from above, its streaks running towards the city (the middle of the map). The steep face draws it out downwards, as rain does, and no streak repeats round the rock or meets the others at the top
                    float far = Math.Max(1f, (float)Math.Sqrt(h.x * h.x + h.z * h.z)), tx = -h.x / far, tz = -h.z / far, tile = h.dome > 0.5f ? GreatTile : GreatTile * 0.6f;
                    return seen[(sub, i, k)] = mb.Add(q, new V2((q.X * tz - q.Z * tx + 0.12f * q.Y) / tile, (q.X * tx + q.Z * tz - 0.35f * q.Y) / tile));
                }
                return seen[(sub, i, k)] = mb.Add(q, new V2((q.X + h.x) / TerrainGeometry.TileMetres, (q.Z + h.z) / TerrainGeometry.TileMetres));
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
                    float wild = Hash(h.seed + 21, i / 2, k / 2) * 0.22f; int sub = h.dome > 0.5f ? (hm > 0.06f + wild * 0.35f ? HillSub.Rock : HillSub.Scrub) : h.bald > 0.3f && (up < 0.80f + wild * 0.4f || hm > 0.42f + wild) && hm > 0.10f + wild ? HillSub.Rock : up < 0.55f ? HillSub.Rock : HillSub.Scrub;
                    Up(sub, (i, k), (i, k + 1), (i + 1, k + 1)); Up(sub, (i, k), (i + 1, k + 1), (i + 1, k));
                }
            for (int n = 0; n < h.masts; n++)
            {   // a lattice mast seen from kilometres away is a thin dark needle
                var top = p[2 + n % 3, (n * 29 + 5) % sides]; float tall = 38f + 26f * Hash(h.seed + 61, n, 1), r = 1.5f; int b0 = mb.Vertices.Count;
                for (int k = 0; k < 3; k++) { double a = k * 2.0944; mb.Add(top + new V3((float)Math.Cos(a) * r, -4f, (float)Math.Sin(a) * r), new V2(0.02f * k, 0f)); } mb.Add(top + new V3(0f, tall, 0f), new V2(0f, 0.1f));
                for (int k = 0; k < 3; k++) mb.Tri(HillSub.Rock, b0 + (k + 1) % 3, b0 + k, b0 + 3);
            }
            return mb;
        }

        const int Sides = 5;
        /// <summary>One round crown of leaves standing on the ground: a dome over a short skirt, 15 triangles.</summary>
        static void Crown(MeshBuffers mb, V3 foot, float r, float h, int seed)
        {
            float turn = Hash(seed, 1, 7) * 6.283f; V2 uv = new V2(foot.X * 0.05f, foot.Z * 0.05f); int top = mb.Add(foot + new V3(0f, h, 0f), uv); int first = top + 1;
            for (int ring = 0; ring < 2; ring++) for (int k = 0; k < Sides; k++) { float a = turn + k * 6.2832f / Sides, q = r * (ring == 0 ? 0.72f : 1f) * (0.82f + 0.36f * Hash(seed, k, ring)); mb.Add(foot + new V3((float)Math.Cos(a) * q, ring == 0 ? h * 0.74f : h * 0.12f, (float)Math.Sin(a) * q), uv); }
            for (int k = 0; k < Sides; k++) { int n = (k + 1) % Sides, a = first + k, b = first + n, c = first + Sides + k, d = first + Sides + n; mb.Tri(0, top, b, a); mb.Tri(0, a, b, d); mb.Tri(0, a, d, c); }
        }

        /// <summary>The trees of a hill as one mesh round the hill's middle, on the same surface as Build makes. `share` thins them for weak devices. At most `most` trees.</summary>
        public static MeshBuffers Trees(HillSpec h, MeshBuffers hill, float share = 1f, int most = 1150)
        {
            var mb = new MeshBuffers(1); if (h.trees <= 0f) return mb; double acc = Hash(h.seed, 3, 3), each = 10000.0 / (h.trees * share), area = 0; var v = hill.Vertices;
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) each = Math.Max(each, area / (most * share));
                for (int s = 0; s < HillSub.Count; s++) for (int i = 0; i + 2 < hill.Triangles[s].Count; i += 3)
                    {
                        V3 a = v[hill.Triangles[s][i]], b = v[hill.Triangles[s][i + 1]], c = v[hill.Triangles[s][i + 2]]; var n = MeshBuffers.Cross(b - a, c - a); double flat = Math.Abs(n.Y) * 0.5; float mid = (a.Y + b.Y + c.Y) / 3f / h.height, wild = Hash(h.seed + 31, i, s);
                        double here = flat * (h.flat > 0f && mid > 0.88f ? 0.25 : 1.0) * (0.35 + 1.3 * wild); if (pass == 0) { area += here; continue; }             // the level top is open grass
                        acc += here; int k = 0; while (acc >= each && k < 60)
                        {
                            acc -= each; k++; float p = Hash(h.seed + 41, i, k), q = Hash(h.seed + 43, i, k); if (p + q > 1f) { p = 1f - p; q = 1f - q; } var at = a + (b - a) * p + (c - a) * q; if (at.Y < 1.5f) continue;
                            float r = 5.5f + 5.5f * Hash(h.seed + 47, i, k); Crown(mb, at - new V3(0f, 2f, 0f), r, r * (1.15f + 0.4f * Hash(h.seed + 53, i, k)) + 2f, h.seed + i * 7 + k * 131);
                        }
                    }
            }
            return mb;
        }

        /// <summary>The trees of a wood, in world metres over ground at y.</summary>
        public static MeshBuffers Wood(WoodSpec w, float y, float share = 1f, int most = 850, Func<float, float, bool> skip = null)
        {
            var mb = new MeshBuffers(1); float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue; for (int i = 0; i < w.xz.Length; i += 2) { x0 = Math.Min(x0, w.xz[i]); x1 = Math.Max(x1, w.xz[i]); z0 = Math.Min(z0, w.xz[i + 1]); z1 = Math.Max(z1, w.xz[i + 1]); }
            double area = 0; for (int n = w.xz.Length / 2, i = 0; i < n; i++) { int j = (i + 1) % n; area += (double)w.xz[i * 2] * w.xz[j * 2 + 1] - (double)w.xz[j * 2] * w.xz[i * 2 + 1]; }
            area = Math.Abs(area) * 0.5; float cell = (float)Math.Sqrt(Math.Max(10000.0 / (w.trees * share), area * 0.62 / (most * share))); bool In(float x, float z) { bool inside = false; var p = w.xz; for (int n = p.Length / 2, i = 0, j = n - 1; i < n; j = i++) if ((p[i * 2 + 1] > z) != (p[j * 2 + 1] > z) && x < (p[j * 2] - p[i * 2]) * (z - p[i * 2 + 1]) / (p[j * 2 + 1] - p[i * 2 + 1]) + p[i * 2]) inside = !inside; return inside; }
            for (int i = 0; i * cell < x1 - x0; i++) for (int j = 0; j * cell < z1 - z0; j++)
                {
                    if (Hash(w.seed + 3, i / 3, j / 3) < 0.38f) continue; float x = x0 + (i + Hash(w.seed, i, j)) * cell, z = z0 + (j + Hash(w.seed + 1, i, j)) * cell; if (!In(x, z) || (skip != null && skip(x, z))) continue;       // clearings between the clumps
                    float r = w.size * (0.65f + 0.7f * Hash(w.seed + 5, i, j)); Crown(mb, new V3(x, y - 0.5f, z), r, r * (1.2f + 0.5f * Hash(w.seed + 7, i, j)) + 1.5f, w.seed + i * 577 + j);
                }
            return mb;
        }

        /// <summary>True for a point within about 300 m of any road: the crowns of a far wood are simple shapes, so near the roads only real trees stand (seen beside the Benue bridge, 2026-12-26).</summary>
        public static Func<float, float, bool> NearRoads(RouteModel m)
        {
            const float C = 100f; var cells = new HashSet<(int, int)>(); foreach (var c in m.AllCorridors) for (float s = 0f; s <= c.Length; s += 60f) { var p = c.Spline.PositionAt(s); int i = (int)Math.Floor(p.X / C), j = (int)Math.Floor(p.Z / C); for (int a = -3; a <= 3; a++) for (int b = -3; b <= 3; b++) if (a * a + b * b <= 10) cells.Add((i + a, j + b)); }
            return (x, z) => cells.Contains(((int)Math.Floor(x / C), (int)Math.Floor(z / C)));
        }

        /// <summary>Flat land round the whole route, a little under the real ground, out to the hills: what is seen beyond the loaded chunks.</summary>
        public static MeshBuffers FarGround(RouteModel m, float maxEdge = 1100f)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue; void See(float x, float z, float r) { x0 = Math.Min(x0, x - r); x1 = Math.Max(x1, x + r); z0 = Math.Min(z0, z - r); z1 = Math.Max(z1, z + r); }
            foreach (var c in m.AllCorridors) for (float s = 0f; s < c.Length; s += 200f) { var p = c.Spline.PositionAt(s); See(p.X, p.Z, FarGroundReach); }
            foreach (var h in m.Spec.hills ?? new HillSpec[0]) See(h.x, h.z, Math.Max(h.radiusX, h.radiusZ) + 1500f);
            var mb = new MeshBuffers(TerrainSub.Count); ShoreGeometry.Flat(mb, new[] { x0, z0, x0, z1, x1, z1, x1, z0 }, m.Spec.terrain.baseElevation - Math.Abs(m.Spec.terrain.hillAmplitude) - ShoreGeometry.FarLandDrop, maxEdge); return mb;
        }
    }
}
