using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ARO.NetCore
{
    // The car's own navigation (docs/CAR_SCREEN.md): the way from where the vehicle stands to any place of a route, over the lanes of the traffic network (TrafficNet), with the turns to announce. Pure and deterministic; it works on
    // every route file, a single road, a race ground or a whole city, because it reads nothing but the RouteModel.

    public enum NavTurn { Straight, SlightRight, Right, SharpRight, SlightLeft, Left, SharpLeft, UTurn, Roundabout, Arrive }

    /// <summary>A point of the way: S metres and T seconds from its start.</summary>
    public struct NavPoint { public float X, Y, Z, S, T; }

    /// <summary>Something to do on the way: S is where, Exit counts the exits of a roundabout (1 = the first), Road is the road one is on afterwards.</summary>
    public struct NavStep { public NavTurn Turn; public float S; public int Exit; public string Road; }

    /// <summary>A way. The first point lies on the road nearest to the vehicle, the last on the road nearest to the destination.</summary>
    public sealed class NavPlan
    {
        public NavPoint[] Points; public NavStep[] Steps; public float DestX, DestZ;
        /// <summary>The way starts against the direction the vehicle faces: the first thing to do is to turn round.</summary>
        public bool TurnRound;
        public float Length => Points.Length == 0 ? 0f : Points[Points.Length - 1].S;
        public float Seconds => Points.Length == 0 ? 0f : Points[Points.Length - 1].T;

        /// <summary>The point S metres along the way.</summary>
        public NavPoint At(float s)
        {
            int n = Points.Length; if (n == 0) return default; if (s <= 0f) return Points[0]; if (s >= Points[n - 1].S) return Points[n - 1];
            int lo = 0, hi = n - 1; while (hi - lo > 1) { int m = (lo + hi) / 2; if (Points[m].S <= s) lo = m; else hi = m; }
            var a = Points[lo]; var b = Points[hi]; float k = (s - a.S) / Math.Max(1e-4f, b.S - a.S);
            return new NavPoint { X = Mathx.Lerp(a.X, b.X, k), Y = Mathx.Lerp(a.Y, b.Y, k), Z = Mathx.Lerp(a.Z, b.Z, k), S = s, T = Mathx.Lerp(a.T, b.T, k) };
        }
    }

    public sealed class Navigator
    {
        const float SameLevel = 4f;                      // a deck and the road under it are told apart by height
        readonly TrafficNet _net; readonly RouteModel _m; readonly NavNames _names;
        public TrafficNet Net => _net; public NavNames Names => _names;

        public Navigator(RouteModel m, TrafficNet net = null) { _m = m; _net = net ?? TrafficNet.Build(m); _names = new NavNames(m); }

        struct Seat { public NetLane Lane; public float U, Cost; public bool Against; }

        /// <summary>The road nearest to a point, and where on it. `y` (when it is a number) prefers the level the vehicle is on. False only for a route without roads.</summary>
        public bool Snap(float x, float z, float y, out RoadCorridor road, out float s, out float dist)
        {
            road = null; s = 0f; dist = 0f; float best = float.MaxValue;
            void Try(RoadCorridor c, float reach, ref RoadCorridor r0, ref float s0, ref float d0)
            {
                if (!c.Spline.Nearest(x, z, reach, out float cs, out float lat, out float d)) return; float v = Math.Max(0f, d - c.HalfPavedAt(cs) * 0.5f);
                if (!float.IsNaN(y) && _m.HasLevels) { float dy = Math.Abs(c.SurfaceY(cs, 0f) - y); if (dy > SameLevel) v += dy * 6f; }
                if (v < best) { best = v; r0 = c; s0 = cs; d0 = d; }
            }
            foreach (var c in _m.CorridorsNear(x, z)) Try(c, 120f, ref road, ref s, ref dist);
            if (road == null || best > 60f) foreach (var c in _m.AllCorridors) Try(c, 100000f, ref road, ref s, ref dist);       // far from every road: the nearest of all
            return road != null;
        }

        List<Seat> Seats(float x, float z, float y, float hx, float hz, bool facing)
        {
            var l = new List<Seat>(); if (!Snap(x, z, y, out var c, out float s, out _)) return l; c.Spline.TangentAt(s, out float tx, out float tz); float along = tx * hx + tz * hz;
            foreach (int dir in c.IsRing ? new[] { 1 } : new[] { 1, -1 })
            {
                var lane = _net.Lane(c.Id, dir); if (lane == null) continue; bool against = facing && along * dir < -0.25f;
                l.Add(new Seat { Lane = lane, U = lane.UOf(s), Against = against, Cost = against ? 14f : 0f });       // turning round costs about as much as a short block
            }
            return l;
        }

        /// <summary>Driving time over `metres` of a lane from position u, stretch by stretch: a long road is slow in town and fast outside it.</summary>
        float Seconds(NetLane l, float u, float metres)
        {
            if (metres <= 0f) return 0f; if (l.Kind != NetLaneKind.Road || l.Corridor.Runs.Length == 1) return metres / Math.Max(3f, _net.LimitAt(l, u));
            float a = l.S(u), b = l.S(Math.Min(l.Length, u + metres)), t = 0f; if (a > b) { float k = a; a = b; b = k; }
            foreach (var r in l.Corridor.Runs) { float d = Math.Min(b, r.S1) - Math.Max(a, r.S0); if (d > 0f) t += d / Math.Max(3f, _net.LimitAt(l, l.UOf(Mathx.Clamp((r.S0 + r.S1) * 0.5f, 0f, l.Length)))); } return t;
        }
        static float TurnCost(NetMove m) => m == NetMove.UTurn ? 16f : m == NetMove.Left ? 4f : m == NetMove.Right ? 2f : m == NetMove.RingEntry ? 2f : m == NetMove.Straight ? 2f : 0.5f;

        /// <summary>
        /// The quickest way from (x, z) to (dx, dz). (hx, hz) is the direction the vehicle faces, `y` its height (NaN when unknown). Null when the two places are not joined by road.
        /// (ex, ez) is the direction the vehicle has to drive in at the end, zero when either side of the road will do: a road out of the city is left on the side that leads out.
        /// </summary>
        public NavPlan Plan(float x, float z, float y, float hx, float hz, float dx, float dz, float ex = 0f, float ez = 0f)
        {
            var from = Seats(x, z, y, hx, hz, hx * hx + hz * hz > 1e-4f); var to = Seats(dx, dz, float.NaN, ex, ez, ex * ex + ez * ez > 1e-4f); if (to.Exists(q => !q.Against)) to.RemoveAll(q => q.Against); if (from.Count == 0 || to.Count == 0) return null;
            int n = _net.Lanes.Count; var cost = new float[n]; var prev = new int[n]; var seat = new int[n]; for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; prev[i] = -1; seat[i] = -1; }
            float best = float.MaxValue; int bestConn = -1, bestSeat = -1, bestEnd = -1; var open = new Heap();
            void Leave(NetLane lane, float u, float at, int via, int st)
            {   // from position u of a lane reached at cost `at`: straight to the destination when it lies on this lane, or by every connector further on
                for (int e = 0; e < to.Count; e++)
                {
                    if (to[e].Lane != lane) continue; float d = lane.IsLoop ? TrafficNet.Ahead(lane, u, to[e].U) : to[e].U - u; if (d < -0.5f) continue; float c = at + Seconds(lane, u, d);
                    if (c < best) { best = c; bestConn = via; bestSeat = st; bestEnd = e; }
                }
                foreach (int o in lane.Out)
                {
                    var cn = _net.Lanes[o]; float d = lane.IsLoop ? TrafficNet.Ahead(lane, u, cn.FromU) : cn.FromU - u; if (d < -0.5f) continue;
                    float c = at + Seconds(lane, u, d) + cn.Length / Math.Max(3f, cn.Speed) + TurnCost(cn.Move);
                    if (c < cost[o] - 1e-4f) { cost[o] = c; prev[o] = via; seat[o] = st; open.Push(c, o); }
                }
            }
            for (int i = 0; i < from.Count; i++) Leave(from[i].Lane, from[i].U, from[i].Cost, -1, i);
            while (open.Pop(out float key, out int k)) { if (key > cost[k] + 1e-4f) continue; if (key >= best) break; var cn = _net.Lanes[k]; Leave(_net.Lanes[cn.To], cn.ToU, key, k, seat[k]); }
            if (bestEnd < 0) return null;

            var chain = new List<int>(); for (int c = bestConn; c >= 0; c = prev[c]) chain.Add(c); chain.Reverse();
            return Trace(from[bestSeat], chain, to[bestEnd], dx, dz);
        }

        // ------------------------------------------------------------------ the way as points and turns
        NavPlan Trace(Seat from, List<int> chain, Seat to, float dx, float dz)
        {
            var pts = new List<NavPoint>(); var steps = new List<NavStep>(); var lane = from.Lane; float u = from.U, ring = -1f; int ringLane = -1; float ringU = 0f;
            void Add(V3 p, float speed)
            {
                if (pts.Count > 0) { var a = pts[pts.Count - 1]; float d = Dist(a.X, a.Z, p.X, p.Z); if (d < 0.05f) return; pts.Add(new NavPoint { X = p.X, Y = p.Y, Z = p.Z, S = a.S + d, T = a.T + d / Math.Max(3f, speed) }); }
                else pts.Add(new NavPoint { X = p.X, Y = p.Y, Z = p.Z });
            }
            void Along(NetLane l, float u0, float u1)
            {
                float d = l.IsLoop ? TrafficNet.Ahead(l, u0, u1) : Math.Max(0f, u1 - u0), step = l.Kind == NetLaneKind.Road ? 6f : 1.5f; int k = Math.Max(1, (int)Math.Ceiling(d / step));
                for (int i = 0; i <= k; i++) { float at = u0 + d * i / k; _net.PoseOn(l, at, 0, out var p, out _); Add(p, _net.LimitAt(l, l.IsLoop ? TrafficNet.Wrap(at, l.Length) : at)); }
            }
            foreach (int ci in chain)
            {
                var cn = _net.Lanes[ci]; Along(lane, u, cn.FromU); float s = pts[pts.Count - 1].S; Along(cn, 0f, cn.Length); var next = _net.Lanes[cn.To];
                if (cn.Move == NetMove.RingEntry) { ring = s; ringLane = cn.To; ringU = cn.ToU; }
                else if (cn.Move == NetMove.RingExit)
                {
                    int exit = 1; float went = TrafficNet.Ahead(lane, ringU, cn.FromU); if (ring >= 0f && ringLane == lane.Index) foreach (int o in lane.Out) if (o != ci && TrafficNet.Ahead(lane, ringU, _net.Lanes[o].FromU) < went - 0.5f) exit++;
                    steps.Add(new NavStep { Turn = NavTurn.Roundabout, S = ring >= 0f ? ring : s, Exit = exit, Road = _names.Of(next.Corridor, next.S(cn.ToU)) }); ring = -1f;
                }
                else
                {
                    var t = cn.Move == NetMove.UTurn ? NavTurn.UTurn : Classify(lane, cn, next); if (t != NavTurn.Straight) steps.Add(new NavStep { Turn = t, S = s, Road = _names.Of(next.Corridor, next.S(cn.ToU)) });
                }
                lane = next; u = cn.ToU;
            }
            Along(lane, u, to.U); var thin = Thin(pts); steps.Add(new NavStep { Turn = NavTurn.Arrive, S = thin.Count == 0 ? 0f : thin[thin.Count - 1].S, Road = "" });
            return new NavPlan { Points = thin.ToArray(), Steps = steps.ToArray(), DestX = dx, DestZ = dz, TurnRound = from.Against };
        }

        /// <summary>How sharp a turn feels: from the direction 20 m before it to the direction 20 m after it. A slip road that runs on almost straight is not announced.</summary>
        NavTurn Classify(NetLane a, NetLane cn, NetLane b)
        {
            _net.PoseOn(a, Math.Max(0f, cn.FromU - 20f), 0, out _, out var f); _net.PoseOn(b, Math.Min(b.Length, cn.ToU + 20f), 0, out _, out var g);
            float right = (float)(Math.Atan2(f.Z * g.X - f.X * g.Z, f.X * g.X + f.Z * g.Z) * 180.0 / Math.PI), k = Math.Abs(right); if (k < 18f) return NavTurn.Straight;
            return right > 0f ? k < 50f ? NavTurn.SlightRight : k < 130f ? NavTurn.Right : NavTurn.SharpRight : k < 50f ? NavTurn.SlightLeft : k < 130f ? NavTurn.Left : NavTurn.SharpLeft;
        }

        static float Dist(float x0, float z0, float x1, float z1) { float a = x1 - x0, b = z1 - z0; return (float)Math.Sqrt(a * a + b * b); }

        /// <summary>Drops the points a straight stretch does not need (none is moved, distances stay as they were).</summary>
        static List<NavPoint> Thin(List<NavPoint> p)
        {
            if (p.Count < 3) return p; var r = new List<NavPoint> { p[0] }; int a = 0;
            for (int i = 1; i < p.Count - 1; i++)
            {
                bool keep = p[i + 1].S - p[a].S > 60f; float ex = p[i + 1].X - p[a].X, ez = p[i + 1].Z - p[a].Z, l = (float)Math.Sqrt(ex * ex + ez * ez);
                for (int k = a + 1; k <= i && !keep; k++) keep = l < 1e-3f || Math.Abs((p[k].X - p[a].X) * ez - (p[k].Z - p[a].Z) * ex) / l > 0.12f;
                if (keep) { r.Add(p[i]); a = i; }
            }
            r.Add(p[p.Count - 1]); return r;
        }

        /// <summary>A plain binary heap (Unity's class library has none).</summary>
        sealed class Heap
        {
            readonly List<(float k, int v)> _h = new List<(float, int)>();
            public void Push(float k, int v) { _h.Add((k, v)); int i = _h.Count - 1; while (i > 0) { int p = (i - 1) / 2; if (_h[p].k <= _h[i].k) break; var t = _h[p]; _h[p] = _h[i]; _h[i] = t; i = p; } }
            public bool Pop(out float k, out int v)
            {
                k = 0f; v = -1; if (_h.Count == 0) return false; (k, v) = _h[0]; int n = _h.Count - 1; _h[0] = _h[n]; _h.RemoveAt(n);
                for (int i = 0; ;) { int l = i * 2 + 1, m = i; if (l < n && _h[l].k < _h[m].k) m = l; if (l + 1 < n && _h[l + 1].k < _h[m].k) m = l + 1; if (m == i) break; var t = _h[m]; _h[m] = _h[i]; _h[i] = t; i = m; }
                return true;
            }
        }
    }

    /// <summary>Road names as a driver would say them. Route files name roads for planners ("Ring Road (0 to 90 degrees)", "Commercial belt (D05), cross street"): brackets, bearings and the word arterial are dropped.</summary>
    public sealed class NavNames
    {
        readonly Dictionary<string, string> _by = new Dictionary<string, string>(); readonly RouteModel _m;
        public NavNames(RouteModel m)
        {
            _m = m; foreach (var r in m.Spec.roads ?? new RoadSpec[0]) _by[r.id] = Clean(r.name); foreach (var r in m.Spec.rings ?? new RingSpec[0]) _by[r.id] = Clean(r.name);
            foreach (var j in m.Spec.junctions ?? new JunctionSpec[0]) { _by[j.id] = Clean(j.name); _by[j.id + "_left"] = Clean(j.name); }
        }

        /// <summary>The road's name; the main road is called after the last named place passed on it. Empty when nobody named it.</summary>
        public string Of(RoadCorridor c, float s)
        {
            if (c == null) return ""; if (!c.IsMain) return _by.TryGetValue(c.Id, out var n) ? n : "";
            string at = ""; float best = float.MinValue; foreach (var w in _m.Spec.waypoints ?? new WaypointSpec[0]) if (w.s <= s + 1f && w.s > best) { best = w.s; at = w.name; }
            return Clean(at);
        }

        public static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name)) return ""; string n = Regex.Replace(name, "\\s*\\([^)]*\\)", ""); n = Regex.Replace(n, "\\s*\\b[0-9]+(\\.[0-9]+)? degrees\\b", ""); n = Regex.Replace(n, "\\s*,\\s*(cross )?street( [0-9]+)?$", "");
            n = n.Replace("Mixed urban quarter", "Quarter").Replace("Sub-radial", "Radial Street").Replace("Radial arterial", "Radial Road").Replace("Estate cross street", "Estate street").Trim(' ', ',');
            return n.Length == 0 ? "" : char.ToUpperInvariant(n[0]) + n.Substring(1);
        }
    }

    /// <summary>
    /// Follows a plan while the vehicle drives: how far along it is, what comes next, how long it still takes, and when the driver has left the way for good (so that a new one is worked out).
    /// </summary>
    public sealed class NavGuide
    {
        public const float OffMetres = 40f, OffSeconds = 2.5f, ArriveMetres = 25f;
        public NavPlan Plan { get; private set; }
        public float S { get; private set; } public float Off { get; private set; } public bool Lost { get; private set; } public bool Arrived { get; private set; }
        int _seg; float _offFor, _pace = 1f;

        public void Follow(NavPlan p) { Plan = p; S = 0f; Off = 0f; Lost = false; Arrived = false; _seg = 0; _offFor = 0f; }

        public float Left => Plan == null ? 0f : Math.Max(0f, Plan.Length - S);
        /// <summary>Seconds still to go: the way's own speeds, stretched by how this driver has been doing on it.</summary>
        public float Seconds => Plan == null ? 0f : Math.Max(0f, Plan.Seconds - Plan.At(S).T) * _pace;

        public void Update(float x, float z, float dt, float kmh)
        {
            if (Plan == null || Plan.Points.Length < 2) return; var p = Plan.Points; float best = float.MaxValue; int bi = _seg; float bs = S;
            void Look(int from, int to)
            {
                for (int i = Math.Max(0, from); i < Math.Min(p.Length - 1, to); i++)
                {
                    float ex = p[i + 1].X - p[i].X, ez = p[i + 1].Z - p[i].Z, l2 = Math.Max(1e-4f, ex * ex + ez * ez), t = Mathx.Clamp01(((x - p[i].X) * ex + (z - p[i].Z) * ez) / l2), qx = p[i].X + ex * t - x, qz = p[i].Z + ez * t - z, d = (float)Math.Sqrt(qx * qx + qz * qz);
                    if (d < best - 0.01f) { best = d; bi = i; bs = p[i].S + (p[i + 1].S - p[i].S) * t; }
                }
            }
            Look(_seg - 2, _seg + 14); if (best > OffMetres) Look(0, p.Length);                          // the near stretch first, so that a way that crosses itself does not jump
            Off = best; if (best <= OffMetres) { _seg = bi; S = bs; _offFor = 0f; Lost = false; } else { _offFor += dt; Lost = _offFor > OffSeconds; }
            float limit = Limit(_seg) * 3.6f; if (kmh > 8f && limit > 1f) _pace = Mathx.Clamp(Mathx.Lerp(_pace, Mathx.Clamp(limit / kmh, 0.55f, 2.2f), 1f - (float)Math.Exp(-dt / 25f)), 0.55f, 2.2f);
            if (!Arrived && Left < ArriveMetres && Off < OffMetres) Arrived = true;
        }

        float Limit(int i) { var a = Plan.Points[i]; var b = Plan.Points[Math.Min(Plan.Points.Length - 1, i + 1)]; return (b.S - a.S) / Math.Max(0.01f, b.T - a.T); }

        /// <summary>The next thing to do and how far it still is. When the first thing is to turn round, that comes first.</summary>
        public NavStep Next(out float metres)
        {
            metres = 0f; if (Plan == null) return new NavStep { Turn = NavTurn.Straight, Road = "" }; if (Plan.TurnRound && S < 15f) return new NavStep { Turn = NavTurn.UTurn, S = S, Road = "" };
            foreach (var st in Plan.Steps) if (st.S > S + 2f || st.Turn == NavTurn.Arrive) { metres = Math.Max(0f, st.S - S); return st; }
            return new NavStep { Turn = NavTurn.Arrive, Road = "" };
        }

        /// <summary>What comes after the next thing, when it follows so closely that the driver should know now.</summary>
        public bool Then(NavStep next, out NavStep then) { then = default; if (Plan == null) return false; foreach (var st in Plan.Steps) if (st.S > next.S + 1f) { then = st; return st.S - next.S < 130f && st.Turn != NavTurn.Arrive; } return false; }
    }

    /// <summary>The words of the guidance.</summary>
    public static class NavWords
    {
        public static string Of(NavStep s)
        {
            switch (s.Turn)
            {
                case NavTurn.SlightRight: return "Keep right"; case NavTurn.Right: return "Turn right"; case NavTurn.SharpRight: return "Sharp right"; case NavTurn.SlightLeft: return "Keep left"; case NavTurn.Left: return "Turn left"; case NavTurn.SharpLeft: return "Sharp left";
                case NavTurn.UTurn: return "Turn round"; case NavTurn.Arrive: return "Your destination"; case NavTurn.Roundabout: return "Roundabout: " + Ordinal(s.Exit) + " exit"; default: return "Straight on";
            }
        }
        public static string Ordinal(int n) => n + (n % 100 >= 11 && n % 100 <= 13 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th");
        /// <summary>"250 m", rounded the way a driver wants it: to 10 m close by, to 50 m further off, then kilometres.</summary>
        public static string Metres(float m) { if (m < 300f) return Math.Max(0, (int)Math.Round(m / 10f) * 10) + " m"; if (m < 975f) return (int)Math.Round(m / 50f) * 50 + " m"; return TripFormat.Distance(Math.Max(m, 1000f)); }
    }
}
