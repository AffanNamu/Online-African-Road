using System;
using System.Collections.Generic;
using System.Linq;

namespace ARO.NetCore
{
    /// <summary>The classes of vehicles, by the power of the engine they have now. A stronger engine can lift a vehicle into the next class.</summary>
    public sealed class VehicleClassInfo { public string Name; public int FromHp; public bool Heavy; }

    public static class VehicleClasses
    {
        static readonly VehicleClassInfo[] _all =
        {
            new VehicleClassInfo { Name = "Town", FromHp = 0 }, new VehicleClassInfo { Name = "Street", FromHp = 150 }, new VehicleClassInfo { Name = "Sport", FromHp = 250 }, new VehicleClassInfo { Name = "Super", FromHp = 450 },
            new VehicleClassInfo { Name = "Light", FromHp = 0, Heavy = true }, new VehicleClassInfo { Name = "Heavy", FromHp = 250, Heavy = true }, new VehicleClassInfo { Name = "Giant", FromHp = 450, Heavy = true },
        };
        public static IEnumerable<VehicleClassInfo> Of(bool heavy) => _all.Where(c => c.Heavy == heavy);
        public static VehicleClassInfo For(int hp, bool heavy) => Of(heavy).Last(c => hp >= c.FromHp);
        public static VehicleClassInfo For(VehicleSpec s, int stage) => For(EngineUpgrades.PowerHp(s, stage), RaceTune.Heavy(s));
    }

    public sealed class StyleChoice { public string Id, Name, Hex; public float Times = 1f; }

    /// <summary>How a player's vehicle looks. An empty part is as it left the factory.</summary>
    public sealed class VehicleStyle
    {
        public string Paint = "", Windows = "", Wheels = "", WheelPaint = "";
        public bool Factory => Paint == "" && Windows == "" && Wheels == "" && WheelPaint == "";
        public VehicleStyle Copy() => (VehicleStyle)MemberwiseClone();
        public bool Same(VehicleStyle o) => o != null && Paint == o.Paint && Windows == o.Windows && Wheels == o.Wheels && WheelPaint == o.WheelPaint;
        public string Save() => Paint + "/" + Windows + "/" + Wheels + "/" + WheelPaint;
        public static VehicleStyle Load(string s)
        {
            var f = (s ?? "").Split('/'); string Known(int i, IReadOnlyList<StyleChoice> from) => f.Length == 4 && from.Any(c => c.Id == f[i]) ? f[i] : "";
            return new VehicleStyle { Paint = Known(0, VehicleStyles.Paints), Windows = Known(1, VehicleStyles.Windows), Wheels = Known(2, VehicleStyles.Wheels), WheelPaint = Known(3, VehicleStyles.WheelPaints) };
        }
    }

    /// <summary>What a player can change on a vehicle's looks, and what it costs in the test shop (a proposal, docs/RACES.md). Looks never change how a vehicle drives.</summary>
    public static class VehicleStyles
    {
        static StyleChoice C(string id, string name, string hex, float times = 1f) => new StyleChoice { Id = id, Name = name, Hex = hex, Times = times };
        public static readonly IReadOnlyList<StyleChoice> Paints = new[]
        {
            C("white", "Harmattan white", "E9E9E4"), C("silver", "Silver", "9DA2A8"), C("graphite", "Graphite", "33363B"), C("black", "Night black", "08080A"), C("red", "Pepper red", "9C0B0B"), C("orange", "Sunset orange", "D24A06"),
            C("yellow", "Danfo yellow", "EFA90A"), C("green", "Naija green", "03592F"), C("teal", "Lagoon teal", "05616B"), C("blue", "River blue", "0A2F8C"), C("purple", "Royal purple", "3C1263"), C("gold", "Kano gold", "B07A1C", 2f),
        };
        public static readonly IReadOnlyList<StyleChoice> Windows = new[] { C("dark", "Dark", "050607"), C("black", "Very dark", "020202") };
        public static readonly IReadOnlyList<StyleChoice> Wheels = new[] { C("star5", "Five star", ""), C("ten", "Ten spoke", ""), C("mesh", "Mesh", "", 1.25f), C("turbine", "Turbine", "", 1.25f), C("dish", "Deep dish", "", 1.5f) };
        public static readonly IReadOnlyList<StyleChoice> WheelPaints = new[] { C("silver", "Silver", "BFC2C6"), C("graphite", "Graphite", "3A3D42"), C("black", "Black", "0B0B0D"), C("white", "White", "EDEDEA"), C("gold", "Gold", "C98F22", 1.5f), C("bronze", "Bronze", "7A4A22"), C("red", "Red", "9C0B0B") };

        static int Round(double coins, int least) => Math.Max(least, (int)(Math.Round(coins / 100.0, MidpointRounding.AwayFromZero) * 100));
        static float Times(IReadOnlyList<StyleChoice> from, string id) { var c = from.FirstOrDefault(x => x.Id == id); return c == null ? 0f : c.Times; }
        public static int PaintPrice(string car, string id) => id == "" ? 0 : Round(RacePrices.Car(car) * 0.02 * Times(Paints, id), 300);
        public static int WindowsPrice(string car, string id) => id == "" ? 0 : Round(RacePrices.Car(car) * 0.01, 200);
        public static int WheelsPrice(string car, string id) => id == "" ? 0 : Round(RacePrices.Car(car) * 0.04 * Times(Wheels, id), 500);
        public static int WheelPaintPrice(string car, string id) => id == "" ? 0 : Round(RacePrices.Car(car) * 0.01 * Times(WheelPaints, id), 200);
        /// <summary>What it costs to change from one look to another: only the parts that change, and going back to the factory look is free.</summary>
        public static int Price(string car, VehicleStyle from, VehicleStyle to) =>
            (to.Paint != from.Paint ? PaintPrice(car, to.Paint) : 0) + (to.Windows != from.Windows ? WindowsPrice(car, to.Windows) : 0) + (to.Wheels != from.Wheels ? WheelsPrice(car, to.Wheels) : 0) + (to.WheelPaint != from.WheelPaint ? WheelPaintPrice(car, to.WheelPaint) : 0);
        /// <summary>Lorries and buses keep their own wheels (they carry the weight); their colour can be changed.</summary>
        public static bool TakesWheels(VehicleSpec s) => !RaceTune.Heavy(s);

        public static bool TryHex(string hex, out float r, out float g, out float b)
        {
            r = g = b = 0f; if (hex == null || hex.Length != 6 || !int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int v)) return false;
            r = (v >> 16 & 255) / 255f; g = (v >> 8 & 255) / 255f; b = (v & 255) / 255f; return true;
        }
    }

    /// <summary>
    /// The wheels of the test shop, built from figures: a tyre, a rim and five designs of spokes, as the same kind of mesh a vehicle file holds (x across the car, +x outwards; docs/VEHICLE_KIT.md says what the corners
    /// carry). The rim takes the wheel colour (first paint of its material), tyre, brake disc and nuts keep their own.
    /// </summary>
    public static class WheelBuilder
    {
        struct Surf { public float R, G, B, Metal, Smooth, Mask, Kind; }
        static readonly Surf Rim = new Surf { R = 1f, G = 1f, B = 1f, Metal = 0.92f, Smooth = 0.80f, Mask = 1f }, Lip = new Surf { R = 0.86f, G = 0.87f, B = 0.89f, Metal = 1f, Smooth = 0.90f }, Rubber = new Surf { R = 0.08f, G = 0.078f, B = 0.077f, Smooth = 0.18f, Kind = 3f },
            Disc = new Surf { R = 0.42f, G = 0.42f, B = 0.43f, Metal = 0.9f, Smooth = 0.5f }, Steel = new Surf { R = 0.6f, G = 0.61f, B = 0.63f, Metal = 0.9f, Smooth = 0.62f }, Dark = new Surf { R = 0.05f, G = 0.05f, B = 0.055f, Metal = 0.4f, Smooth = 0.4f };

        sealed class M
        {
            public readonly List<float> P = new List<float>(); public readonly List<sbyte> N = new List<sbyte>(); public readonly List<byte> C = new List<byte>(), Q = new List<byte>(); public readonly List<int> T = new List<int>();
            static byte B(float v) => (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v * 255f)));
            public int V(float x, float y, float z, float nx, float ny, float nz, Surf s, float ao)
            {
                float l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz); if (l < 1e-9f) l = 1f; P.Add(x); P.Add(y); P.Add(z); N.Add((sbyte)(nx / l * 127f)); N.Add((sbyte)(ny / l * 127f)); N.Add((sbyte)(nz / l * 127f));
                C.Add(B(s.R)); C.Add(B(s.G)); C.Add(B(s.B)); C.Add(B(ao)); Q.Add(B(s.Metal)); Q.Add(B(s.Smooth)); Q.Add(B(s.Mask / 3f)); Q.Add(B(s.Kind / 4f)); return P.Count / 3 - 1;
            }
            /// <summary>A triangle, turned so that its winding agrees with its corners' normals (the vehicle files' way round).</summary>
            public void F(int a, int b, int c)
            {
                float ux = P[b * 3] - P[a * 3], uy = P[b * 3 + 1] - P[a * 3 + 1], uz = P[b * 3 + 2] - P[a * 3 + 2], vx = P[c * 3] - P[a * 3], vy = P[c * 3 + 1] - P[a * 3 + 1], vz = P[c * 3 + 2] - P[a * 3 + 2];
                float x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx; if (x * x + y * y + z * z < 1e-16f) return;
                float d = x * (N[a * 3] + N[b * 3] + N[c * 3]) + y * (N[a * 3 + 1] + N[b * 3 + 1] + N[c * 3 + 1]) + z * (N[a * 3 + 2] + N[b * 3 + 2] + N[c * 3 + 2]); T.Add(a); if (d < 0f) { T.Add(b); T.Add(c); } else { T.Add(c); T.Add(b); }
            }
        }

        /// <summary>A profile of (x, radius) turned round the axle; edges sharper than 35 degrees stay sharp. `outward` tells which side of the line is air: left of its direction or right.</summary>
        static void Lathe(M m, float side, (float x, float r)[] p, Surf s, int n, bool left, Func<int, float> ao = null)
        {
            int k = p.Length - 1; var nx = new float[k]; var nr = new float[k];
            for (int i = 0; i < k; i++) { float dx = p[i + 1].x - p[i].x, dr = p[i + 1].r - p[i].r, l = (float)Math.Sqrt(dx * dx + dr * dr); nx[i] = (left ? -dr : dr) / l; nr[i] = (left ? dx : -dx) / l; }
            for (int i = 0; i < k; i++)
            {
                (float x, float r) Nrm(int at, int other) { if (other < 0 || other >= k || nx[at] * nx[other] + nr[at] * nr[other] < 0.82f) return (nx[at], nr[at]); return (nx[at] + nx[other], nr[at] + nr[other]); }
                var a = Nrm(i, i - 1); var b = Nrm(i, i + 1); int first = m.P.Count / 3; float oa = ao == null ? 1f : ao(i), ob = ao == null ? 1f : ao(i + 1);
                for (int j = 0; j <= n; j++) { double t = 2 * Math.PI * j / n; float c = (float)Math.Cos(t), q = (float)Math.Sin(t); m.V(p[i].x * side, p[i].r * c, p[i].r * q, a.x * side, a.r * c, a.r * q, s, oa); m.V(p[i + 1].x * side, p[i + 1].r * c, p[i + 1].r * q, b.x * side, b.r * c, b.r * q, s, ob); }
                for (int j = 0; j < n; j++) { int o = first + j * 2; m.F(o, o + 1, o + 3); m.F(o, o + 3, o + 2); }
            }
        }

        /// <summary>A spoke: a bar with bevelled edges along a line of points (x, radius, angle, half width). Its face looks outwards.</summary>
        static void Spoke(M m, float side, (float x, float r, float a, float w)[] line, Surf s, float thick, float bevel)
        {
            var ring = new (float x, float y, float z)[line.Length][];
            for (int i = 0; i < line.Length; i++)
            {
                var q = line[i]; var o = line[Math.Max(0, i - 1)]; var e = line[Math.Min(line.Length - 1, i + 1)]; float oy = o.r * (float)Math.Cos(o.a), oz = o.r * (float)Math.Sin(o.a), ey = e.r * (float)Math.Cos(e.a), ez = e.r * (float)Math.Sin(e.a); float dl = (float)Math.Sqrt((ey - oy) * (ey - oy) + (ez - oz) * (ez - oz)); if (dl < 1e-6f) dl = 1f;
                float ty = -(ez - oz) / dl, tz = (ey - oy) / dl, y = q.r * (float)Math.Cos(q.a), z = q.r * (float)Math.Sin(q.a); (float, float, float) At(float w, float d) => (q.x + d, y + ty * w, z + tz * w);
                ring[i] = new[] { At(q.w, -bevel), At(q.w - bevel * 1.2f, 0f), At(-q.w + bevel * 1.2f, 0f), At(-q.w, -bevel), At(-q.w * 0.75f, -thick), At(q.w * 0.75f, -thick) };
            }
            // each long side is smooth along the spoke and sharp at its edges; its direction is away from the bar's own middle
            int parts = ring.Length - 1; var nr = new (float x, float y, float z)[parts, 6];
            for (int i = 0; i < parts; i++)
            {
                float mx = 0, my = 0, mz = 0; for (int k = 0; k < 6; k++) { mx += (ring[i][k].x + ring[i + 1][k].x) / 12f; my += (ring[i][k].y + ring[i + 1][k].y) / 12f; mz += (ring[i][k].z + ring[i + 1][k].z) / 12f; }
                for (int j = 0; j < 6; j++)
                {
                    var a = ring[i][j]; var b = ring[i][(j + 1) % 6]; var c = ring[i + 1][(j + 1) % 6]; var d = ring[i + 1][j]; float ux = c.x - a.x, uy = c.y - a.y, uz = c.z - a.z, vx = d.x - b.x, vy = d.y - b.y, vz = d.z - b.z, nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                    float l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz); if (l < 1e-12f) l = 1f; if (nx * ((a.x + c.x) / 2 - mx) + ny * ((a.y + c.y) / 2 - my) + nz * ((a.z + c.z) / 2 - mz) < 0f) l = -l; nr[i, j] = (nx / l, ny / l, nz / l);
                }
            }
            for (int j = 0; j < 6; j++)
            {
                float ao = j == 4 ? 0.35f : j == 3 || j == 5 ? 0.7f : 1f; int first = m.P.Count / 3;
                for (int i = 0; i <= parts; i++) { var p = nr[Math.Max(0, i - 1), j]; var q = nr[Math.Min(parts - 1, i), j]; foreach (var v in new[] { ring[i][j], ring[i][(j + 1) % 6] }) m.V(v.x * side, v.y, v.z, (p.x + q.x) * side, p.y + q.y, p.z + q.z, s, ao); }
                for (int i = 0; i < parts; i++) { int f = first + i * 2; m.F(f, f + 1, f + 3); m.F(f, f + 3, f + 2); }
            }
        }

        /// <param name="design">An id of VehicleStyles.Wheels.</param>
        /// <param name="outward">+1 when the car's outside lies towards +x, -1 for a wheel on the left.</param>
        public static VehicleAsset.MeshData Build(string design, float radius, float width, float outward, bool near)
        {
            var m = new M(); int n = near ? 56 : 24; float h = width / 2f, side = outward < 0f ? -1f : 1f, R = radius, rim = radius * (design == "turbine" || design == "ten" ? 0.74f : 0.71f), wall = R - rim;
            // the tyre: tread with two grooves, shoulders, bulging walls
            var ty = new List<(float, float)> { (-h * 0.80f, rim + 0.002f), (-h * 0.94f, rim + wall * 0.18f), (-h * 1.00f, rim + wall * 0.50f), (-h * 0.96f, rim + wall * 0.80f), (-h * 0.84f, R - wall * 0.05f), (-h * 0.70f, R) };
            if (near) foreach (float g in new[] { -0.30f, 0.30f }) { ty.Add((h * (g - 0.05f), R)); ty.Add((h * (g - 0.035f), R - 0.007f)); ty.Add((h * (g + 0.035f), R - 0.007f)); ty.Add((h * (g + 0.05f), R)); }
            ty.AddRange(new[] { (h * 0.70f, R), (h * 0.84f, R - wall * 0.05f), (h * 0.96f, rim + wall * 0.80f), (h * 1.00f, rim + wall * 0.50f), (h * 0.94f, rim + wall * 0.18f), (h * 0.80f, rim + 0.002f) }); Lathe(m, side, ty.ToArray(), Rubber, n, true);
            // the rim: lip outside, barrel inside (seen between the spokes, darker the deeper), closed at the back
            bool dish = design == "dish"; float face = dish ? h * 0.18f : h * 0.62f, lipIn = dish ? rim - 0.030f : rim - 0.020f; var lip = dish ? Lip : Rim;
            Lathe(m, side, new[] { (h * 0.80f, rim + 0.004f), (h * 0.87f, rim + 0.010f), (h * 0.90f, rim + 0.004f), (h * 0.86f, rim - 0.010f), (h * 0.76f, lipIn) }, lip, n, true); Lathe(m, side, new[] { (h * 0.76f, lipIn), (face - 0.01f, lipIn - 0.004f) }, dish ? Lip : Rim, n, true, i => i == 0 ? 0.95f : 0.75f);
            Lathe(m, side, new[] { (face - 0.01f, lipIn - 0.004f), (-h * 0.5f, lipIn - 0.006f) }, Dark, n, true, i => i == 0 ? 0.55f : 0.25f); Lathe(m, side, new[] { (-h * 0.5f, lipIn - 0.006f), (-h * 0.5f, 0.001f) }, Dark, n, true, i => 0.3f);
            // the brake disc behind the spokes
            float db = face - (dish ? 0.045f : 0.075f); Lathe(m, side, new[] { (db, rim * 0.76f), (db, 0.05f) }, Disc, near ? 40 : 16, true, i => 0.9f);

            const float hub = 0.064f; float end = lipIn + 0.004f; float Len(float t) => hub * 0.7f + (end - hub * 0.7f) * t; float Dip(float t) => face - 0.020f * (float)Math.Sin(Math.PI * Math.Min(1f, t * 1.05f)); int steps = near ? 6 : 3; float thick = 0.030f, bev = near ? 0.0045f : 0.003f;
            void Row(int count, float w0, float w1, float a0, float turn, float lean, float t0 = 0f) { for (int i = 0; i < count; i++) { var q = new (float, float, float, float)[steps + 1]; for (int k = 0; k <= steps; k++) { float t = t0 + (1f - t0) * k / steps; q[k] = (Dip(t), Len(t), (float)(2 * Math.PI * i / count) + a0 + turn * t + lean * t * t, w0 + (w1 - w0) * t); } Spoke(m, side, q, Rim, thick, bev); } }
            switch (design)
            {
                case "star5": Row(5, 0.026f, 0.044f, 0f, 0f, 0f); break;
                case "ten": Row(10, 0.0105f, 0.0125f, 0f, 0f, 0f); break;
                case "mesh": Row(9, 0.0085f, 0.0080f, 0f, 0.34f, 0f); Row(9, 0.0085f, 0.0080f, 0f, -0.34f, 0f); break;
                case "turbine": Row(16, 0.0080f, 0.0165f, 0f, 0.10f, 0.42f); break;
                default: Row(6, 0.017f, 0.021f, 0f, 0f, 0f); break;
            }
            Lathe(m, side, new[] { (face - 0.05f, hub), (face - 0.004f, hub - 0.002f), (face + 0.004f, hub - 0.010f), (face + 0.004f, 0.030f), (face + 0.010f, 0.027f), (face + 0.011f, 0.0005f) }, Rim, near ? 28 : 12, true);
            if (near) for (int i = 0; i < 5; i++)
            {   // the nuts
                double t = 2 * Math.PI * (i + 0.5) / 5; float cy = 0.043f * (float)Math.Cos(t), cz = 0.043f * (float)Math.Sin(t), x1 = face + 0.012f, r = 0.0070f; int c = m.V(x1 * side, cy, cz, side, 0, 0, Steel, 1f);
                for (int k = 0; k < 6; k++) { double p = Math.PI * k / 3, q = Math.PI * (k + 1) / 3, h2 = (p + q) / 2; float y0 = cy + r * (float)Math.Cos(p), z0 = cz + r * (float)Math.Sin(p), y1 = cy + r * (float)Math.Cos(q), z1 = cz + r * (float)Math.Sin(q); m.F(c, m.V(x1 * side, y0, z0, side, 0, 0, Steel, 1f), m.V(x1 * side, y1, z1, side, 0, 0, Steel, 1f));
                    int f = m.P.Count / 3; float ny = (float)Math.Cos(h2), nz = (float)Math.Sin(h2); m.V(x1 * side, y0, z0, 0, ny, nz, Steel, 0.9f); m.V(x1 * side, y1, z1, 0, ny, nz, Steel, 0.9f); m.V((x1 - 0.012f) * side, y1, z1, 0, ny, nz, Steel, 0.6f); m.V((x1 - 0.012f) * side, y0, z0, 0, ny, nz, Steel, 0.6f); m.F(f, f + 1, f + 2); m.F(f, f + 2, f + 3); }
            }
            return new VehicleAsset.MeshData { Node = "wheel_" + design, Role = VehicleMeshRole.Wheel, Lod = near ? 0 : 2, Pos = m.P.ToArray(), Nrm = m.N.ToArray(), Col = m.C.ToArray(), Par = m.Q.ToArray(), Tris = m.T.ToArray() };
        }

        /// <summary>The wheel a vehicle came with, its rim ready to take a colour: everything bright on it that is not rubber. A wheel that is dark from the factory gives its outer side instead.</summary>
        public static VehicleAsset.MeshData Colourable(VehicleAsset.MeshData d, float outward)
        {
            var c = new VehicleAsset.MeshData { Node = d.Node + "_colour", Role = d.Role, Lod = d.Lod, Px = d.Px, Py = d.Py, Pz = d.Pz, Ax = d.Ax, Ay = d.Ay, Az = d.Az, Pos = d.Pos, Nrm = d.Nrm, Uv = d.Uv, Tris = d.Tris, Col = (byte[])d.Col.Clone(), Par = (byte[])d.Par.Clone() }; int n = d.Col.Length / 4;
            float Light(int i) => (d.Col[i * 4] + d.Col[i * 4 + 1] + d.Col[i * 4 + 2]) / 765f; bool Plain(int i) => d.Par[i * 4 + 3] < 32; int bright = 0; for (int i = 0; i < n; i++) if (Plain(i) && Light(i) > 0.5f) bright++; bool dark = bright < n / 20;
            float far = 0f; for (int i = 0; i < n; i++) far = Math.Max(far, d.Pos[i * 3] * outward);
            for (int i = 0; i < n; i++) if (Plain(i) && (dark ? d.Par[i * 4] > 100 && d.Pos[i * 3] * outward > -far * 0.2f && Light(i) < 0.3f : Light(i) > 0.5f)) { c.Col[i * 4] = c.Col[i * 4 + 1] = c.Col[i * 4 + 2] = 255; c.Par[i * 4 + 2] = 85; if (dark) c.Par[i * 4] = 230; }
            return c;
        }
    }
}
