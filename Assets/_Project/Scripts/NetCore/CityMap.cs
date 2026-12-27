using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    // What the map on the car's screen is drawn from (docs/CAR_SCREEN.md): every road of a route as a strip, every building as a plain block, and the places a driver may want to go to. All of it comes from the route file, so a new
    // city has its map the day it has its roads. Pure: the drawing is Game/MapPainter.

    /// <summary>One road as the map draws it: its centre line with the direction across it and half its paved width. Rank 3 = expressways and arterials, 2 = collectors and ramps, 1 = streets.</summary>
    public sealed class MapStrip { public int Rank; public string Road; public bool Loop; public float[] X, Z, Nx, Nz, Half; public int Count => X.Length; }

    public enum PlaceKind { Fuel, Food, Worship, Market, Hospital, Hotel, Park, School, Service, Landmark, Warehouse }

    /// <summary>A building on the map: centre, size along and across its own axes, turn (degrees, 0 = +z) and height.</summary>
    public struct MapBlock { public float X, Z, W, D, Yaw, H; public bool Marked; }

    public sealed class MapPlace { public PlaceKind Kind; public string Name, Road; public float X, Z; }

    public sealed class CityMap
    {
        public readonly List<MapStrip> Strips = new List<MapStrip>(); public readonly List<MapBlock> Blocks = new List<MapBlock>(); public readonly List<MapPlace> Places = new List<MapPlace>();
        public float MinX = float.MaxValue, MinZ = float.MaxValue, MaxX = float.MinValue, MaxZ = float.MinValue;
        /// <summary>The land of a city by the water, as triangles (x, z of three corners after one another); null where there is no open water.</summary>
        public readonly List<float> Land;
        readonly RouteModel _m; readonly NavNames _names; int _rule; public bool Done { get; private set; }

        public CityMap(RouteModel m, NavNames names = null)
        {
            _m = m; _names = names ?? new NavNames(m); foreach (var c in m.AllCorridors) Strips.Add(StripOf(c)); Strips.Sort((a, b) => a.Rank.CompareTo(b.Rank));
            foreach (var s in Strips) for (int i = 0; i < s.Count; i++) { MinX = Math.Min(MinX, s.X[i]); MaxX = Math.Max(MaxX, s.X[i]); MinZ = Math.Min(MinZ, s.Z[i]); MaxZ = Math.Max(MaxZ, s.Z[i]); }
            if (m.Spec.water != null && m.Spec.water.Exists) { Land = new List<float>(); foreach (var ring in RunOn(m.Spec.water.land)) Triangulate(ring, Land); }
            foreach (var w in m.Spec.waypoints ?? new WaypointSpec[0]) { var p = m.Main.Spline.PositionAt(Mathx.Clamp(w.s, 0f, m.Length)); Places.Add(new MapPlace { Kind = KindOfWaypoint(w.kind), Name = NavNames.Clean(w.name), Road = "", X = p.X, Z = p.Z }); }
            foreach (var s in m.Sites) Places.Add(new MapPlace { Kind = PlaceKind.Park, Name = NavNames.Clean(s.Spec.name), Road = "", X = s.Cx, Z = s.Cz });
        }

        static PlaceKind KindOfWaypoint(string k) => k == "market" ? PlaceKind.Market : k == "service" ? PlaceKind.Fuel : PlaceKind.Landmark;

        public static int RankOf(RoadCorridor c)
        {
            var sp = c.SectionAt(c.Length * 0.5f).Spec; string k = sp.roadClass ?? ""; float half = c.HalfPavedAt(c.Length * 0.5f);
            int r = k == "expressway" || k == "arterial" ? 3 : k == "collector" ? 2 : k == "" ? half > 8f ? 3 : half > 5f ? 2 : 1 : 1; return c.IsMain ? Math.Max(2, r) : r;
        }

        static MapStrip StripOf(RoadCorridor c)
        {
            var x = new List<float>(); var z = new List<float>(); var at = new List<float>(); int n = Math.Max(2, (int)Math.Ceiling(c.Length / (c.IsRing ? 3f : 5f))); float lx = 0f, lz = 0f, lt = 0f, ls = 0f;
            for (int i = 0; i <= n; i++)
            {   // a point where the road bends or changes width, and at least every 80 m
                float s = c.Length * i / n; var p = c.Spline.PositionAt(s); c.Spline.TangentAt(Math.Min(s, c.Length), out float tx, out float tz); float turn = (float)Math.Atan2(tz, tx), d = turn - lt; while (d > Math.PI) d -= 2f * (float)Math.PI; while (d < -Math.PI) d += 2f * (float)Math.PI;
                if (i > 0 && i < n && Math.Abs(d) < 0.045f && s - ls < 80f && Math.Abs(c.HalfPavedAt(s) - c.HalfPavedAt(ls)) < 0.4f) continue;
                if (i > 0 && Math.Abs(p.X - lx) + Math.Abs(p.Z - lz) < 0.05f) continue; x.Add(p.X); z.Add(p.Z); at.Add(s); lx = p.X; lz = p.Z; lt = turn; ls = s;
            }
            int k = x.Count; var st = new MapStrip { Rank = RankOf(c), Road = c.Id, Loop = c.IsRing, X = x.ToArray(), Z = z.ToArray(), Nx = new float[k], Nz = new float[k], Half = new float[k] };
            for (int i = 0; i < k; i++) { c.Spline.TangentAt(at[i], out float tx, out float tz); st.Nx[i] = tz; st.Nz[i] = -tx; st.Half[i] = c.HalfPavedAt(at[i]); }
            return st;
        }

        /// <summary>Works out the buildings of the next `rules` frontage rules (a whole city is a few hundred; a few each frame keep the drive smooth). True when all are done.</summary>
        public bool Step(Func<string, PropDef> def, int rules)
        {
            var f = _m.Spec.frontage; if (f == null) { Done = true; return true; }
            for (; rules > 0 && _rule < f.Length; rules--, _rule++)
            {
                var c = FrontagePlacer.CorridorOf(_m, f[_rule]);
                foreach (var p in FrontagePlacer.AllLots(_m, _rule))
                {
                    var d = def != null ? def(p.Prop) : null; float h = d != null && d.heightM > 1f ? d.heightM : 6f; bool place = KindOfTag(p.Tag, out var kind);
                    Blocks.Add(new MapBlock { X = p.X, Z = p.Z, W = p.Width, D = p.Depth, Yaw = p.YawDeg, H = h, Marked = place && (kind == PlaceKind.Worship && h > 14f) });
                    if (place) Places.Add(new MapPlace { Kind = kind, Name = NameOfTag(p.Tag), Road = _names.Of(c, p.S), X = p.X, Z = p.Z });
                }
            }
            return Done = _rule >= f.Length;
        }

        /// <summary>The outlines end where the city's data ends, in a straight line. There the land goes on for some kilometres more, so that the map does not show open sea behind that line.</summary>
        static IEnumerable<float[]> RunOn(LandRing[] land)
        {
            const float far = 12000f; float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue; foreach (var r in land) for (int i = 0; i + 1 < r.xz.Length; i += 2) { x0 = Math.Min(x0, r.xz[i]); x1 = Math.Max(x1, r.xz[i]); z0 = Math.Min(z0, r.xz[i + 1]); z1 = Math.Max(z1, r.xz[i + 1]); }
            foreach (var r in land)
            {
                var o = (float[])r.xz.Clone(); int n = o.Length / 2;
                for (int i = 0; i < n; i++) { int a = (i + n - 1) % n, b = (i + 1) % n; bool Side(int axis, float at) => Math.Abs(r.xz[i * 2 + axis] - at) < 8f && (Math.Abs(r.xz[a * 2 + axis] - at) < 8f || Math.Abs(r.xz[b * 2 + axis] - at) < 8f); if (Side(0, x0)) o[i * 2] -= far; else if (Side(0, x1)) o[i * 2] += far; if (Side(1, z0)) o[i * 2 + 1] -= far; else if (Side(1, z1)) o[i * 2 + 1] += far; }
                yield return o;
            }
        }

        /// <summary>Cuts a closed outline (x, z, x, z ...) into triangles by taking off one ear after another. Good for any outline that does not cross itself; where it gets stuck it closes the rest as a fan.</summary>
        public static void Triangulate(float[] xz, List<float> into)
        {
            int n = xz.Length / 2; if (n < 3) return; double area = 0; for (int i = 0, j = n - 1; i < n; j = i++) area += (double)xz[j * 2] * xz[i * 2 + 1] - (double)xz[i * 2] * xz[j * 2 + 1];
            var v = new List<int>(n); for (int i = 0; i < n; i++) v.Add(area > 0 ? i : n - 1 - i);          // counter-clockwise
            double Cross(int a, int b, int c) => ((double)xz[b * 2] - xz[a * 2]) * ((double)xz[c * 2 + 1] - xz[a * 2 + 1]) - ((double)xz[b * 2 + 1] - xz[a * 2 + 1]) * ((double)xz[c * 2] - xz[a * 2]);
            void Take(int a, int b, int c) { foreach (int k in new[] { a, b, c }) { into.Add(xz[k * 2]); into.Add(xz[k * 2 + 1]); } }
            while (v.Count > 3)
            {
                bool cut = false; int m = v.Count;
                for (int i = 0; i < m && !cut; i++)
                {
                    int a = v[(i + m - 1) % m], b = v[i], c = v[(i + 1) % m]; if (Cross(a, b, c) <= 0) continue; bool ear = true;
                    for (int k = 0; k < m && ear; k++) { int p = v[k]; if (p == a || p == b || p == c) continue; if (Cross(a, b, p) >= 0 && Cross(b, c, p) >= 0 && Cross(c, a, p) >= 0) ear = false; }
                    if (ear) { Take(a, b, c); v.RemoveAt(i); cut = true; }
                }
                if (!cut) { for (int i = 1; i + 1 < v.Count; i++) Take(v[0], v[i], v[i + 1]); return; }
            }
            Take(v[0], v[1], v[2]);
        }

        /// <summary>What kind of place a building is, by the word the route file has for it. False for homes, offices and shops nobody would ask the way to.</summary>
        public static bool KindOfTag(string tag, out PlaceKind kind)
        {
            kind = PlaceKind.Landmark; if (string.IsNullOrEmpty(tag)) return false; var parts = tag.Split('_'); bool Has(params string[] w) { foreach (var k in w) if (tag == k || Array.IndexOf(parts, k) >= 0) return true; return false; }
            if (Has("fuel")) kind = PlaceKind.Fuel; else if (Has("restaurant", "fast_food")) kind = PlaceKind.Food; else if (Has("cathedral", "church", "chapel", "christian_centre") || Has("mosque") && !Has("small")) kind = PlaceKind.Worship; else if (Has("market", "supermarket", "plaza", "mall")) kind = PlaceKind.Market;
            else if (Has("hospital", "clinic")) kind = PlaceKind.Hospital; else if (Has("hotel")) kind = PlaceKind.Hotel; else if (Has("motor_park", "terminal")) kind = PlaceKind.Park; else if (Has("university", "polytechnic")) kind = PlaceKind.School; else if (Has("workshop")) kind = PlaceKind.Service; else if (Has("warehouse", "wholesale", "depot", "factory", "port_shed", "silos")) kind = PlaceKind.Warehouse; else if (Has("palace", "millennium_tower", "quad_towers", "lugard_house", "parade")) kind = PlaceKind.Landmark; else return false;
            return true;
        }

        public static string NameOfTag(string tag)
        {
            switch (tag)
            {
                case "fuel_station": return "Fuel station"; case "fast_food": return "Fast food"; case "mosque_grand": return "Friday mosque"; case "mosque_medium": case "mosque_traditional": return "Mosque"; case "central_mosque": return "Central mosque"; case "church_parish": return "Parish church"; case "church_hall": return "Church";
                case "market_shed": case "market_house": return "Market"; case "shopping_plaza": return "Shopping plaza"; case "motor_park": return "Motor park"; case "workshop": return "Car workshop";
                case "wholesale": return "Wholesale depot";
                case "national_mosque": return "National Mosque"; case "christian_centre": return "National Christian Centre"; case "sultan_bello_mosque": return "Sultan Bello Mosque"; case "lamido_palace": return "Lamido's Palace"; case "lugard_house": return "Lugard House"; case "millennium_tower": return "Millennium Tower"; case "jimeta_market": case "jimeta_market_b": return "Jimeta Market"; case "jimeta_mosque": return "Jimeta Mosque"; case "hotel_square": case "hotel_river": return "Hotel"; case "parade": return "Parade ground"; case "emir_palace": return "Emir's Palace"; case "main_market": case "main_market_b": return "Main Market"; case "silos": return "Grain silos";
            }
            string n = tag.Replace('_', ' '); return char.ToUpperInvariant(n[0]) + n.Substring(1);
        }

        /// <summary>The nearest places of a kind, nearest first.</summary>
        public List<MapPlace> Near(PlaceKind kind, float x, float z, int most)
        {
            var l = new List<(float d, MapPlace p)>(); foreach (var p in Places) if (p.Kind == kind) l.Add(((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z), p));
            l.Sort((a, b) => a.d.CompareTo(b.d)); var r = new List<MapPlace>(); for (int i = 0; i < l.Count && i < most; i++) r.Add(l[i].p); return r;
        }
    }

    /// <summary>Where the map's camera stands: heading up and leaning forward while driving, flat and north up when the player looks round. Pure numbers; the painter turns them into matrices.</summary>
    public struct MapEye
    {
        public float X, Z, HeadingDeg, TiltDeg, Height;           // the point of the ground in the middle of the view, the direction that is up, the lean from straight down, the height over the ground
        /// <summary>The driving view: closer in town and at crossings, further out at speed. `nextMetres`: how far the next turn is. `ahead`: how much of the height the view looks ahead of the car; 0.29 puts the car a third of the way up, 0.21 a little higher.</summary>
        public static MapEye Drive(float x, float z, float headingDeg, float kmh, float nextMetres, float ahead = 0.29f)
        {
            float k = Mathx.Clamp01(kmh / 110f), h = Mathx.Lerp(150f, 420f, Mathx.SmoothStep(k)); if (nextMetres < 220f) h = Mathx.Lerp(Math.Min(h, 140f), h, Mathx.SmoothStep(Mathx.Clamp01((nextMetres - 60f) / 160f)));
            float r = headingDeg * (float)Math.PI / 180f, far = h * ahead; return new MapEye { X = x + (float)Math.Sin(r) * far, Z = z + (float)Math.Cos(r) * far, HeadingDeg = headingDeg, TiltDeg = 50f, Height = h };
        }
        /// <summary>The whole of a box, flat and north up, for a picture `aspect` times as wide as high. fovDeg is the painter's vertical field of view.</summary>
        public static MapEye Whole(float x0, float z0, float x1, float z1, float aspect, float fovDeg)
        {
            float need = Math.Max((z1 - z0) * 0.5f, (x1 - x0) * 0.5f / Math.Max(0.1f, aspect)) * 1.18f + 40f; return new MapEye { X = (x0 + x1) * 0.5f, Z = (z0 + z1) * 0.5f, HeadingDeg = 0f, TiltDeg = 0f, Height = need / (float)Math.Tan(fovDeg * Math.PI / 360.0) };
        }
    }
}
