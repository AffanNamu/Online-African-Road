using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    // Open water of a route (Lagos, 2026-12-23): the route's land is a set of closed outlines, everything outside them is water at one level. Optional: a route without `water` is built exactly as before.

    /// <summary>One closed outline of land: x, z, x, z ... clockwise seen from above (the land lies to the right of travel).</summary>
    [Serializable] public class LandRing { public float[] xz; }

    /// <summary>The water of a route: its surface level, how deep the bed lies, how wide the bank is that the ground falls over at the shore, and the land.</summary>
    [Serializable]
    public class WaterSpec
    {
        public float level, bed, bank = 7f;
        /// <summary>"" = a built sea wall with a quay (Lagos); "river" = an earth bank that slopes into brown water (Kaduna, Lokoja).</summary>
        public string shore = ""; public bool River => shore == "river";
        /// <summary>Where two rivers of different colour run side by side (Niger and Benue at Lokoja): x of the seam as a cubic of t = z / 1000, x = a + b t + c t2 + d t3, then the lowest and highest t it holds for. West of it the water has the river's
        /// own colour, east of it the second, greener colour. Empty = one colour.</summary>
        public float[] seam = new float[0]; public bool TwoColours => seam != null && seam.Length == 6;
        public LandRing[] land = new LandRing[0];
        /// <summary>JsonUtility makes an empty object for a field the file does not have: a route has water only when it has land outlines.</summary>
        public bool Exists => land != null && land.Length > 0;
    }

    /// <summary>The tall buildings of one kind that are drawn from far away: x, y, z, yaw of each. `beyond`: they stand where no road leads (the far shore), so they are always drawn this way.</summary>
    [Serializable] public class SkylineSet { public string prop; public bool beyond; public float[] at; }

    /// <summary>Signed distance to the shore and the shape of the bank. Edges are kept in 50 m cells; far from any shore only land or water is known, which is all the ground needs.</summary>
    public sealed class WaterModel
    {
        const float Cell = 50f;
        public const float Reach = 40f;                  // distances are exact up to here, clamped beyond
        public readonly WaterSpec Spec;
        public struct Edge { public float X0, Z0, X1, Z1; }
        public readonly List<Edge> Edges = new List<Edge>();
        readonly Dictionary<(int, int), List<int>> _cells = new Dictionary<(int, int), List<int>>();
        readonly Dictionary<(int, int), bool> _landCell = new Dictionary<(int, int), bool>();     // cells with no shore within reach: land or water as a whole

        public WaterModel(WaterSpec spec)
        {
            Spec = spec;
            foreach (var r in spec.land)
                for (int i = 0, n = r.xz.Length / 2; i < n; i++)
                {
                    int j = (i + 1) % n; var e = new Edge { X0 = r.xz[i * 2], Z0 = r.xz[i * 2 + 1], X1 = r.xz[j * 2], Z1 = r.xz[j * 2 + 1] }; int k = Edges.Count; Edges.Add(e);
                    int ax = C(Math.Min(e.X0, e.X1) - Reach), bx = C(Math.Max(e.X0, e.X1) + Reach), az = C(Math.Min(e.Z0, e.Z1) - Reach), bz = C(Math.Max(e.Z0, e.Z1) + Reach);
                    for (int x = ax; x <= bx; x++) for (int z = az; z <= bz; z++)
                    {   // only cells the edge really comes near: a long straight shore must not fill its whole bounding box
                        float cx = (x + 0.5f) * Cell, cz = (z + 0.5f) * Cell; if (Dist(e, cx, cz) > Reach + Cell * 0.7072f) continue;
                        if (!_cells.TryGetValue((x, z), out var l)) _cells[(x, z)] = l = new List<int>(); l.Add(k);
                    }
                }
        }

        static int C(float v) => (int)Math.Floor(v / Cell);
        static float Dist(Edge e, float x, float z)
        {
            float dx = e.X1 - e.X0, dz = e.Z1 - e.Z0, l2 = dx * dx + dz * dz, t = l2 < 1e-6f ? 0f : Mathx.Clamp01(((x - e.X0) * dx + (z - e.Z0) * dz) / l2), px = e.X0 + dx * t - x, pz = e.Z0 + dz * t - z;
            return (float)Math.Sqrt(px * px + pz * pz);
        }

        /// <summary>Is the point on land (inside any outline)?</summary>
        public bool OnLand(float x, float z)
        {
            foreach (var r in Spec.land)
            {
                bool inside = false; var p = r.xz;
                for (int n = p.Length / 2, i = 0, j = n - 1; i < n; j = i++)
                    if ((p[i * 2 + 1] > z) != (p[j * 2 + 1] > z) && x < (p[j * 2] - p[i * 2]) * (z - p[i * 2 + 1]) / (p[j * 2 + 1] - p[i * 2 + 1]) + p[i * 2]) inside = !inside;
                if (inside) return true;
            }
            return false;
        }

        /// <summary>Metres to the shore, positive on land, negative on water, clamped to +/- Reach.</summary>
        public float Shore(float x, float z)
        {
            var c = (C(x), C(z));
            if (!_cells.TryGetValue(c, out var l))
            {
                if (!_landCell.TryGetValue(c, out bool land)) _landCell[c] = land = OnLand((c.Item1 + 0.5f) * Cell, (c.Item2 + 0.5f) * Cell);
                return land ? Reach : -Reach;
            }
            float d = Reach; foreach (int i in l) d = Math.Min(d, Dist(Edges[i], x, z));
            return OnLand(x, z) ? d : -d;
        }

        /// <summary>The ground with its shore: the land's own height, falling to the bed over the bank. The fall lies under the quay (ShoreGeometry), so coarse terrain cells never stick out of the water beside the wall.</summary>
        public float Ground(float land, float x, float z)
        {
            float d = Shore(x, z); if (d >= Spec.bank) return land; if (d <= -1f) return Spec.bed;
            if (Spec.River) return Mathx.Lerp(Spec.bed, land, Mathx.SmoothStep(Mathx.Clamp01((d - 3f) / (Spec.bank - 3f))));      // the seen bank is ShoreGeometry's; the coarse ground keeps under it
            return Mathx.Lerp(Spec.bed, land, Mathx.SmoothStep((d + 1f) / (Spec.bank + 1f)));
        }

        public static void Validate(RouteSpec spec, List<string> e)
        {
            var w = spec.water; if (w == null || !w.Exists) return;
            if (!(w.bed < w.level - 0.5f)) e.Add("water: the bed must lie at least 0.5 m below the level");
            if (!string.IsNullOrEmpty(w.shore) && w.shore != "river") e.Add("water: shore must be empty or \"river\""); if (w.River && !(w.bank >= 10f && w.bank <= ShoreGeometry.QuayWidth)) e.Add("water: a river's bank must be 10..15 m");
            if (w.seam != null && w.seam.Length != 0 && (w.seam.Length != 6 || !(w.seam[4] < w.seam[5]))) e.Add("water: seam needs a, b, c, d and the lowest and highest t");
            if (!(w.bank >= 2f && w.bank <= 30f)) e.Add("water: bank must be 2..30 m");
            for (int i = 0; i < w.land.Length; i++)
            {
                var p = w.land[i] == null ? null : w.land[i].xz;
                if (p == null || p.Length < 6 || p.Length % 2 != 0) { e.Add("water: land outline " + i + " needs at least three x, z pairs"); continue; }
                double a = 0; bool finite = true;
                for (int n = p.Length / 2, k = 0; k < n; k++) { int j = (k + 1) % n; a += (double)p[k * 2] * p[j * 2 + 1] - (double)p[j * 2] * p[k * 2 + 1]; if (float.IsNaN(p[k * 2]) || float.IsNaN(p[k * 2 + 1]) || float.IsInfinity(p[k * 2]) || float.IsInfinity(p[k * 2 + 1])) finite = false; }
                if (!finite) e.Add("water: land outline " + i + " has a point that is not finite"); else if (a >= 0) e.Add("water: land outline " + i + " must run clockwise (land on the right)");
            }
        }

        public static void ValidateSkyline(RouteSpec spec, ISet<string> knownProps, List<string> e)
        {
            foreach (var s in spec.skyline ?? new SkylineSet[0])
            {
                if (s == null || string.IsNullOrEmpty(s.prop)) { e.Add("skyline: a set has no prop"); continue; }
                if (knownProps != null && !knownProps.Contains(s.prop)) e.Add("skyline: unknown prop '" + s.prop + "'");
                if (s.at == null || s.at.Length == 0 || s.at.Length % 4 != 0) e.Add("skyline '" + s.prop + "': `at` holds x, y, z, yaw of each building");
            }
        }
    }

    /// <summary>The built shore: a sea wall with a parapet along every outline and a paved quay behind it, and the flat far land that closes the view beyond the loaded ground.</summary>
    public static class ShoreGeometry
    {
        public const float QuayWidth = 15f, Parapet = 0.9f, WallTop = 0.4f, Step = 10f, FarLandDrop = 1.0f;

        /// <summary>The wall and quay of every shore piece whose middle lies in the chunk. Submeshes are RoadSub's: concrete wall, paved quay.</summary>
        public static MeshBuffers BuildChunk(RouteModel m, float x0, float z0, float x1, float z1, V3 origin)
        {
            var mb = new MeshBuffers(RoadSub.CountE1); var w = m.Water; if (w == null) return mb;
            foreach (var r in w.Spec.land)
            {
                int n = r.xz.Length / 2;
                for (int i = 0; i < n; i++)
                {
                    int h = (i + n - 1) % n, j = (i + 1) % n, k = (i + 2) % n; float ax = r.xz[i * 2], az = r.xz[i * 2 + 1], bx = r.xz[j * 2], bz = r.xz[j * 2 + 1];
                    if (Math.Max(ax, bx) < x0 - 1f || Math.Min(ax, bx) > x1 + 1f || Math.Max(az, bz) < z0 - 1f || Math.Min(az, bz) > z1 + 1f) continue;
                    var na = Mitre(r.xz[h * 2], r.xz[h * 2 + 1], ax, az, bx, bz); var nb = Mitre(ax, az, bx, bz, r.xz[k * 2], r.xz[k * 2 + 1]);
                    float len = (float)Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)); int parts = Math.Max(1, (int)Math.Ceiling(len / Step));
                    for (int q = 0; q < parts; q++)
                    {
                        float t0 = q / (float)parts, t1 = (q + 1) / (float)parts, mx = ax + (bx - ax) * (t0 + t1) * 0.5f, mz = az + (bz - az) * (t0 + t1) * 0.5f;
                        if (mx < x0 || mx >= x1 || mz < z0 || mz >= z1) continue;
                        Piece(m, mb, origin, ax + (bx - ax) * t0, az + (bz - az) * t0, Mix(na, nb, t0), ax + (bx - ax) * t1, az + (bz - az) * t1, Mix(na, nb, t1), t0 * len, t1 * len);
                    }
                }
            }
            return mb;
        }

        static V2 Mix(V2 a, V2 b, float t) => new V2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

        /// <summary>The inward direction at a corner, lengthened so the wall keeps its thickness on both sides of it (at most twice).</summary>
        static V2 Mitre(float px, float pz, float x, float z, float nx, float nz)
        {
            var a = Right(px, pz, x, z); var b = Right(x, z, nx, nz); float sx = a.X + b.X, sz = a.Y + b.Y, l2 = sx * sx + sz * sz; if (l2 < 0.05f) return b;
            float k = Math.Min(2f, 2f / l2 * (float)Math.Sqrt(l2)) / (float)Math.Sqrt(l2); return new V2(sx * k, sz * k);
        }
        static V2 Right(float ax, float az, float bx, float bz) { float dx = bx - ax, dz = bz - az, l = Math.Max(1e-4f, (float)Math.Sqrt(dx * dx + dz * dz)); return new V2(dz / l, -dx / l); }

        static void Piece(RouteModel m, MeshBuffers mb, V3 o, float ax, float az, V2 na, float bx, float bz, V2 nb, float ua, float ub)
        {
            if (m.Water.Spec.River) { Bank(m, mb, o, ax, az, na, bx, bz, nb); return; }
            float level = m.Water.Spec.level, ya = m.Terrain.HillsAt(ax, az) + 0.12f, yb = m.Terrain.HillsAt(bx, bz) + 0.12f, wa = Quay(m, ax, az, na), wb = Quay(m, bx, bz, nb);
            // inside a sharp bend the inner edge would run backwards: the quay narrows there until it does not
            for (int i = 0; i < 6 && (bx + nb.X * wb - ax - na.X * wa) * (bx - ax) + (bz + nb.Y * wb - az - na.Y * wa) * (bz - az) <= 0f; i++) { wa = Math.Max(WallTop, wa * 0.5f); wb = Math.Max(WallTop, wb * 0.5f); }
            V3 P(float x, float z, V2 n, float d, float y) => new V3(x + n.X * d - o.X, y - o.Y, z + n.Y * d - o.Z);
            void Q(int sub, V3 a0, V3 b0, V3 a1, V3 b1, V3 outward, float v0, float v1) => mb.QuadFacing(sub, a0, b0, a1, b1, outward, new V2(ua / 4f, v0 / 4f), new V2(ub / 4f, v0 / 4f), new V2(ua / 4f, v1 / 4f), new V2(ub / 4f, v1 / 4f));
            var sea = new V3(-(na.X + nb.X), 0f, -(na.Y + nb.Y)); var land = new V3(na.X + nb.X, 0f, na.Y + nb.Y); var up = new V3(0f, 1f, 0f); float bottom = level - 2.5f;
            Q(RoadSub.Concrete, P(ax, az, na, 0f, ya + Parapet), P(bx, bz, nb, 0f, yb + Parapet), P(ax, az, na, 0f, bottom), P(bx, bz, nb, 0f, bottom), sea, 0f, ya + Parapet - bottom);
            Q(RoadSub.Concrete, P(ax, az, na, 0f, ya + Parapet), P(bx, bz, nb, 0f, yb + Parapet), P(ax, az, na, WallTop, ya + Parapet), P(bx, bz, nb, WallTop, yb + Parapet), up, 0f, WallTop);
            Q(RoadSub.Concrete, P(ax, az, na, WallTop, ya + Parapet), P(bx, bz, nb, WallTop, yb + Parapet), P(ax, az, na, WallTop, ya - 0.02f), P(bx, bz, nb, WallTop, yb - 0.02f), land, 0f, Parapet);
            if (wa <= WallTop + 0.5f && wb <= WallTop + 0.5f) return;
            V2 Uv(V3 v) => new V2((v.X + o.X) / 4f, (v.Z + o.Z) / 4f);
            void Up(V3 p, V3 q, V3 r)            // paving, always facing up, whatever the corner does to the piece's shape
            {
                float t = MeshBuffers.Cross(q - p, r - p).Y; if (Math.Abs(t) < 1e-3f) return; if (t < 0f) { var x = q; q = r; r = x; }
                mb.Tri(RoadSub.Sidewalk, mb.Add(p, Uv(p)), mb.Add(q, Uv(q)), mb.Add(r, Uv(r)));
            }
            V3 a0 = P(ax, az, na, WallTop, ya), b0 = P(bx, bz, nb, WallTop, yb), a1 = P(ax, az, na, wa, ya), b1 = P(bx, bz, nb, wb, yb); Up(a0, b0, b1); Up(a0, b1, a1);
            Q(RoadSub.Concrete, P(ax, az, na, wa, ya), P(bx, bz, nb, wb, yb), P(ax, az, na, wa, ya - 0.8f), P(bx, bz, nb, wb, yb - 0.8f), land, 0f, 0.8f);
        }

        static readonly float[] BankAt = { -2.5f, 1f, 3f, 5f, 7.5f, 10f, 13f, QuayWidth, QuayWidth + 2.5f };
        /// <summary>Height of a river's bank `d` metres in from the outline: from under the water in a round shoulder up to the land, always above the terrain that falls away below it (WaterModel.Ground).</summary>
        public static float BankHeight(WaterSpec w, float land, float d)
        {
            if (d > QuayWidth) return land - 0.35f; float t = Mathx.Clamp01((d + 2.5f) / (QuayWidth + 2.5f)), low = w.level - 1.1f; return low + (land + 0.10f - low) * (1f - (float)Math.Pow(1f - t, 1.8f));
        }

        static void Bank(RouteModel m, MeshBuffers mb, V3 o, float ax, float az, V2 na, float bx, float bz, V2 nb)
        {
            var w = m.Water.Spec; float ka = Quay(m, ax, az, na) / QuayWidth, kb = Quay(m, bx, bz, nb) / QuayWidth, ya = m.Terrain.HillsAt(ax, az), yb = m.Terrain.HillsAt(bx, bz); if (ka < 0.2f && kb < 0.2f) return;
            for (int i = 0; i < 6 && (bx + nb.X * QuayWidth * kb - ax - na.X * QuayWidth * ka) * (bx - ax) + (bz + nb.Y * QuayWidth * kb - az - na.Y * QuayWidth * ka) * (bz - az) <= 0f; i++) { ka *= 0.7f; kb *= 0.7f; }
            V3 P(float x, float z, V2 n, float k, float y, float d) => new V3(x + n.X * d * (d > 0f ? k : 1f) - o.X, BankHeight(w, y, d) - o.Y, z + n.Y * d * (d > 0f ? k : 1f) - o.Z);
            V2 Uv(V3 v) => new V2((v.X + o.X) / 4f, (v.Z + o.Z) / 4f);
            void Up(V3 p, V3 q, V3 r) { float t = MeshBuffers.Cross(q - p, r - p).Y; if (Math.Abs(t) < 1e-3f) return; if (t < 0f) { var x = q; q = r; r = x; } mb.Tri(RoadSub.Verge, mb.Add(p, Uv(p)), mb.Add(q, Uv(q)), mb.Add(r, Uv(r))); }
            for (int i = 0; i + 1 < BankAt.Length; i++) { V3 a0 = P(ax, az, na, ka, ya, BankAt[i]), b0 = P(bx, bz, nb, kb, yb, BankAt[i]), a1 = P(ax, az, na, ka, ya, BankAt[i + 1]), b1 = P(bx, bz, nb, kb, yb, BankAt[i + 1]); Up(a0, b0, b1); Up(a0, b1, a1); }
        }

        /// <summary>A river has no parapet, so an unseen fence stands at the water's edge: nobody drives into the river. Collision only.</summary>
        public static MeshBuffers Fence(RouteModel m, float x0, float z0, float x1, float z1, V3 origin)
        {
            var mb = new MeshBuffers(RoadSub.CountE1); if (m.Water == null || !m.Water.Spec.River) return mb; float lo = m.Water.Spec.level - 1f - origin.Y, hi = m.Water.Spec.level + 3f - origin.Y;
            foreach (var e in m.Water.Edges)
            {
                float len = (float)Math.Sqrt((e.X1 - e.X0) * (e.X1 - e.X0) + (e.Z1 - e.Z0) * (e.Z1 - e.Z0)); if (Math.Max(e.X0, e.X1) < x0 || Math.Min(e.X0, e.X1) > x1 || Math.Max(e.Z0, e.Z1) < z0 || Math.Min(e.Z0, e.Z1) > z1) continue; int parts = Math.Max(1, (int)Math.Ceiling(len / Step)); var n = Right(e.X0, e.Z0, e.X1, e.Z1);
                for (int q = 0; q < parts; q++)
                {
                    float t0 = q / (float)parts, t1 = (q + 1) / (float)parts, ax = e.X0 + (e.X1 - e.X0) * t0 + n.X, az = e.Z0 + (e.Z1 - e.Z0) * t0 + n.Y, bx = e.X0 + (e.X1 - e.X0) * t1 + n.X, bz = e.Z0 + (e.Z1 - e.Z0) * t1 + n.Y, mx = (ax + bx) * 0.5f, mz = (az + bz) * 0.5f; if (mx < x0 || mx >= x1 || mz < z0 || mz >= z1) continue;
                    var a = new V3(ax - origin.X, lo, az - origin.Z); var b = new V3(bx - origin.X, lo, bz - origin.Z); var c = new V3(bx - origin.X, hi, bz - origin.Z); var d = new V3(ax - origin.X, hi, az - origin.Z); var land = new V3(n.X, 0f, n.Y); var uv = new V2(0f, 0f);
                    mb.QuadFacing(RoadSub.Concrete, d, c, a, b, land, uv, uv, uv, uv); mb.QuadFacing(RoadSub.Concrete, d, c, a, b, new V3(-n.X, 0f, -n.Y), uv, uv, uv, uv);
                }
            }
            return mb;
        }

        /// <summary>How deep the quay is here: its full width, or up to the edge of the first road.</summary>
        static float Quay(RouteModel m, float x, float z, V2 n)
        {
            for (float d = 1f; d <= QuayWidth; d += 1f) if (m.Terrain.InsideFormation(x + n.X * d, z + n.Y * d, 0.4f)) return Math.Max(WallTop, d - 1f);
            return QuayWidth;
        }

        /// <summary>Does any outline pass through the box?</summary>
        public static bool Touches(RouteModel m, float x0, float z0, float x1, float z1)
        {
            if (m.Water == null) return false; float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, half = Math.Max(x1 - x0, z1 - z0) * 0.7072f;
            foreach (var e in m.Water.Edges)
            {
                float dx = e.X1 - e.X0, dz = e.Z1 - e.Z0, l2 = Math.Max(1e-6f, dx * dx + dz * dz), t = Mathx.Clamp01(((cx - e.X0) * dx + (cz - e.Z0) * dz) / l2), px = e.X0 + dx * t - cx, pz = e.Z0 + dz * t - cz;
                if (px * px + pz * pz <= half * half) return true;
            }
            return false;
        }

        /// <summary>All the land of the route as one flat sheet a little below the real ground: what is seen of the land beyond the loaded chunks. It is laid in square cells no wider than `maxEdge` near the roads (so per-vertex haze stays right)
        /// and ever wider ones away from them; a cell the shore runs through is cut along the shore. (Triangles from the outline alone would be needles across the whole map: a finely drawn river bank gave millions of pieces.)</summary>
        public static MeshBuffers FarLand(RouteModel m, float maxEdge = 350f)
        {
            var mb = new MeshBuffers(TerrainSub.Count); if (m.Water == null) return mb;
            float y = m.Spec.terrain.baseElevation - Math.Abs(m.Spec.terrain.hillAmplitude) - FarLandDrop, bx0 = float.MaxValue, bz0 = float.MaxValue, bx1 = float.MinValue, bz1 = float.MinValue;
            void Grow(ControlPoint[] cps) { foreach (var c in cps ?? new ControlPoint[0]) { bx0 = Math.Min(bx0, c.x); bx1 = Math.Max(bx1, c.x); bz0 = Math.Min(bz0, c.z); bz1 = Math.Max(bz1, c.z); } }
            Grow(m.Spec.controlPoints); foreach (var r in m.Spec.roads ?? new RoadSpec[0]) Grow(r.controlPoints);
            foreach (var r in m.Water.Spec.land)      // a river's bank slopes down below the sheet, so the sheet ends behind its shoulder
            {
                var xz = m.Water.Spec.River ? Inset(r.xz, 11f) : r.xz; float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue; var all = new List<int>();
                for (int i = 0; i < xz.Length / 2; i++) { all.Add(i); x0 = Math.Min(x0, xz[i * 2]); x1 = Math.Max(x1, xz[i * 2]); z0 = Math.Min(z0, xz[i * 2 + 1]); z1 = Math.Max(z1, xz[i * 2 + 1]); }
                Cell(mb, xz, all, y, x0, z0, Math.Max(x1 - x0, z1 - z0) + 1f, maxEdge * 0.75f, bx0, bz0, bx1, bz1);
            }
            return mb;
        }

        /// <summary>One square of the sheet. `edges` are the outline's edges that share a z with it (enough to tell inside from outside along a line of constant z).</summary>
        static void Cell(MeshBuffers mb, float[] xz, List<int> edges, float y, float x0, float z0, float size, float max, float bx0, float bz0, float bx1, float bz1)
        {
            float x1 = x0 + size, z1 = z0 + size, dx = Math.Max(0f, Math.Max(bx0 - x1, x0 - bx1)), dz = Math.Max(0f, Math.Max(bz0 - z1, z0 - bz1)), d = (float)Math.Sqrt(dx * dx + dz * dz); int n = xz.Length / 2;
            var near = new List<int>(); foreach (int i in edges) { int j = (i + 1) % n; float a = xz[i * 2 + 1], b = xz[j * 2 + 1]; if (Math.Max(a, b) > z0 && Math.Min(a, b) < z1) near.Add(i); }
            if (near.Count == 0) return;
            if (size > Math.Max(max, d * 0.3f)) { float h = size * 0.5f; for (int k = 0; k < 4; k++) Cell(mb, xz, near, y, x0 + h * (k & 1), z0 + h * (k >> 1), h, max, bx0, bz0, bx1, bz1); return; }
            // the cell in level strips, a strip ending where an edge begins, ends or leaves the cell's sides: inside one strip every edge is a straight side of what is filled
            var zs = new List<float> { z0, z1 };
            foreach (int i in near)
            {
                int j = (i + 1) % n; float ax = xz[i * 2], az = xz[i * 2 + 1], bx = xz[j * 2], bz = xz[j * 2 + 1]; if (Math.Max(ax, bx) < x0 || Math.Min(ax, bx) > x1) continue;
                void At(float z) { if (z > z0 && z < z1) zs.Add(z); } At(az); At(bz);
                foreach (float s in new[] { x0, x1 }) if ((ax - s) * (bx - s) < 0f) At(az + (bz - az) * (s - ax) / (bx - ax));
            }
            zs.Sort(); var cut = new List<(float mid, float lo, float hi)>();
            int V(float x, float z) => mb.Add(new V3(x, y, z), new V2(x / TerrainGeometry.TileMetres, z / TerrainGeometry.TileMetres));
            for (int k = 0; k + 1 < zs.Count; k++)
            {
                float lo = zs[k], hi = zs[k + 1], mid = (lo + hi) * 0.5f; if (hi - lo < 0.01f) continue; cut.Clear();
                foreach (int i in near) { int j = (i + 1) % n; float ax = xz[i * 2], az = xz[i * 2 + 1], bx = xz[j * 2], bz = xz[j * 2 + 1]; if ((az > mid) == (bz > mid)) continue; float X(float z) => ax + (bx - ax) * Mathx.Clamp01((z - az) / (bz - az)); cut.Add((X(mid), X(lo), X(hi))); }
                cut.Sort((p, q) => p.mid.CompareTo(q.mid)); float Side(float x) => Math.Min(x1, Math.Max(x0, x));
                for (int c = 0; c + 1 < cut.Count; c += 2)
                {
                    if (cut[c + 1].mid <= x0 || cut[c].mid >= x1) continue; float a0 = Side(cut[c].lo), a1 = Side(cut[c].hi), b0 = Side(cut[c + 1].lo), b1 = Side(cut[c + 1].hi); int p = V(a0, lo), q = V(a1, hi), r = V(b1, hi), s = V(b0, lo);
                    if (b1 - a1 > 0.001f) mb.Tri(TerrainSub.Ground, p, q, r); if (b0 - a0 > 0.001f) mb.Tri(TerrainSub.Ground, p, r, s);
                }
            }
        }

        static float[] Inset(float[] xz, float d)
        {
            int n = xz.Length / 2; var res = new float[xz.Length];
            for (int i = 0; i < n; i++) { int h = (i + n - 1) % n, j = (i + 1) % n; var k = Mitre(xz[h * 2], xz[h * 2 + 1], xz[i * 2], xz[i * 2 + 1], xz[j * 2], xz[j * 2 + 1]); res[i * 2] = xz[i * 2] + k.X * d; res[i * 2 + 1] = xz[i * 2 + 1] + k.Y * d; }
            return res;
        }

        /// <summary>One clockwise outline as a flat sheet at height y.</summary>
        public static void Flat(MeshBuffers mb, float[] xz, float y, float maxEdge)
        {
            foreach (var (a, b, c) in Triangulate(xz)) Split(mb, new V3(xz[a * 2], y, xz[a * 2 + 1]), new V3(xz[b * 2], y, xz[b * 2 + 1]), new V3(xz[c * 2], y, xz[c * 2 + 1]), maxEdge, 0);
        }

        static void Split(MeshBuffers mb, V3 a, V3 b, V3 c, float max, int depth)
        {
            float ab = (b - a).Length, bc = (c - b).Length, ca = (a - c).Length, l = Math.Max(ab, Math.Max(bc, ca));
            if (l > max && depth < 14)
            {
                if (l == ab) { var q = V3.Lerp(a, b, 0.5f); Split(mb, a, q, c, max, depth + 1); Split(mb, q, b, c, max, depth + 1); }
                else if (l == bc) { var q = V3.Lerp(b, c, 0.5f); Split(mb, a, b, q, max, depth + 1); Split(mb, a, q, c, max, depth + 1); }
                else { var q = V3.Lerp(c, a, 0.5f); Split(mb, a, b, q, max, depth + 1); Split(mb, q, b, c, max, depth + 1); }
                return;
            }
            int V(V3 p) => mb.Add(p, new V2(p.X / TerrainGeometry.TileMetres, p.Z / TerrainGeometry.TileMetres)); mb.Tri(TerrainSub.Ground, V(a), V(b), V(c));
        }

        /// <summary>Ear clipping of a simple clockwise outline (clockwise from above is Unity's upward-facing winding).</summary>
        public static List<(int, int, int)> Triangulate(float[] p)
        {
            var res = new List<(int, int, int)>(); int n = p.Length / 2; var idx = new List<int>(); for (int i = 0; i < n; i++) idx.Add(i);
            float Cross(int a, int b, int c) => (p[b * 2] - p[a * 2]) * (p[c * 2 + 1] - p[a * 2 + 1]) - (p[b * 2 + 1] - p[a * 2 + 1]) * (p[c * 2] - p[a * 2]);
            int guard = 0;
            while (idx.Count > 3 && guard < n * 4)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count && !cut; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count]; if (Cross(a, b, c) >= 0f) continue;      // reflex or flat for a clockwise outline
                    bool ear = true;
                    foreach (int q in idx) { if (q == a || q == b || q == c) continue; if (Cross(a, b, q) <= 0f && Cross(b, c, q) <= 0f && Cross(c, a, q) <= 0f) { ear = false; break; } }
                    if (!ear) continue;
                    res.Add((a, b, c)); idx.RemoveAt(i); cut = true;
                }
                if (!cut) idx.RemoveAt(0);          // a degenerate spike: drop the point and go on
                guard++;
            }
            if (idx.Count == 3) res.Add((idx[0], idx[1], idx[2]));
            return res;
        }
    }

    /// <summary>Where a building too far for the camera's far plane is drawn: moved along the line of sight into a shell in front of the far plane and shrunk by the same factor, so it covers exactly the same pixels.
    /// Farther buildings stay behind nearer ones.</summary>
    public static class FarShell
    {
        public const float Start = 0.70f, End = 0.94f, Fade = 1.2f;
        /// <summary>The factor to scale position (from the camera) and size by, for a building at distance d with a far plane at `far`: 1 when it is near enough to be drawn where it stands.</summary>
        public static float Scale(float d, float far)
        {
            float s = far * Start; if (d <= s) return 1f;
            float x = (d - s) / (far * Fade); return (s + far * (End - Start) * (x / (1f + x))) / d;
        }
    }
}
