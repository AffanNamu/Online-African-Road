using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    // Life beside the road that is not traffic (owner request of 2026-12-26, docs/LAGOS_PORT_AND_RAIL.md): ships at the quay, boats on the lagoon, trains on their high track. Route data, all optional; a route without it is
    // exactly what it was. Nothing here ever stands on or crosses a road at its level, so nothing here can stop a player: a railway is a viaduct with at least `RailSpec.Clearance` over every road below it (tested).

    /// <summary>A line of things that move together: a ship in sections, a train of cars, one boat, or a fleet of the same boat spread over one course. Where each of them is at a time t is a pure function of t, so all players see the same.</summary>
    [Serializable]
    public class FleetSpec
    {
        public string id, kind = "boat";        // boat | ship | train: a boat rolls on the swell, a train runs on rails
        public string[] props;                  // the pieces from the front to the back; a piece looks along its own -x axis (the kit builds it looking along Blender's +X)
        public float[] at;                      // where the middle of each piece is, metres behind the front reference point (0 = the reference itself); one per piece
        public float[] turn;                    // degrees each piece is turned against the direction of travel; empty = none (the rear car of a train: 180)
        public float[] path;                    // x, z pairs of the course; one pair = it lies still, looking `yaw` degrees (0 = +z, 90 = +x)
        public float y;                         // height of the pieces' origin
        public float yaw;
        public float speed = 4f;                // metres per second
        public bool loop;                       // the course is a closed ring; otherwise it goes to the end and back (a train; its pieces keep their order)
        public int count = 1;                   // how many follow each other over the course at equal distances (a ring only)
        public float phase;                     // 0..1: where on the course it is at time zero
        public float[] stops;                   // metres along the course where it halts (a train at its platforms)
        public float dwell = 25f;               // seconds at every stop and at both ends of a course that is not a ring
        public float cull = 900f;               // metres from the camera beyond which it is not drawn
    }

    /// <summary>A railway on a viaduct: spans of one length laid along a course at one height, stations in it. Drawn from the pieces of the kit; the trains are a FleetSpec.</summary>
    [Serializable]
    public class RailSpec
    {
        public const float Clearance = 5.2f;    // metres between a road under the viaduct and its underside, at least
        public string id;
        public string span, spanClear;          // the piece with a pier in its middle, the piece without one (over a road)
        public float pitch = 20f;               // length of a piece
        public float y;                         // height of the pieces' origin
        public float under = 10.2f;             // the underside of the girder above the origin
        public float[] path;                    // x, z pairs
        public int[] clear;                     // numbers of the pieces that have no pier
        public RailStationSpec[] stations;
    }
    [Serializable] public class RailStationSpec { public string id, name, prop; public float s, half = 38f; public bool flip; }

    /// <summary>A course in the plane with its lengths: position and heading at a distance along it.</summary>
    public sealed class Course
    {
        public readonly float[] X, Z, S; public readonly bool Loop; public float Length => S[S.Length - 1];
        public Course(float[] xz, bool loop)
        {
            int n = xz.Length / 2; Loop = loop && n > 2; int m = Loop ? n + 1 : n; X = new float[m]; Z = new float[m]; S = new float[m];
            for (int i = 0; i < m; i++) { X[i] = xz[(i % n) * 2]; Z[i] = xz[(i % n) * 2 + 1]; if (i > 0) S[i] = S[i - 1] + (float)Math.Sqrt((X[i] - X[i - 1]) * (X[i] - X[i - 1]) + (Z[i] - Z[i - 1]) * (Z[i] - Z[i - 1])); }
        }
        public void At(float s, out float x, out float z)
        {
            float L = Length; if (Loop) { s %= L; if (s < 0) s += L; }
            int lo = 0, hi = S.Length - 2; while (lo < hi) { int mid = (lo + hi + 1) / 2; if (S[mid] <= s) lo = mid; else hi = mid - 1; }
            float d = S[lo + 1] - S[lo], k = d > 1e-5f ? (s - S[lo]) / d : 0f;                              // before the start and past the end the course goes straight on
            x = X[lo] + (X[lo + 1] - X[lo]) * k; z = Z[lo] + (Z[lo + 1] - Z[lo]) * k;
        }
        /// <summary>The middle and the heading of a rigid piece that rides on two points `half` metres before and behind s (a car on its bogies, a hull).</summary>
        public void Pose(float s, float half, out float x, out float z, out float yaw)
        {
            At(s + half, out float ax, out float az); At(s - half, out float bx, out float bz); x = (ax + bx) * 0.5f; z = (az + bz) * 0.5f; yaw = (float)(Math.Atan2(ax - bx, az - bz) * 180.0 / Math.PI);
        }
        public float Nearest(float px, float pz, out float dist)
        {
            float best = float.MaxValue, at = 0f;
            for (int i = 0; i + 1 < X.Length; i++)
            {
                float dx = X[i + 1] - X[i], dz = Z[i + 1] - Z[i], l = dx * dx + dz * dz, t = l < 1e-6f ? 0f : Mathx.Clamp01(((px - X[i]) * dx + (pz - Z[i]) * dz) / l), ex = X[i] + dx * t - px, ez = Z[i] + dz * t - pz, d = (float)Math.Sqrt(ex * ex + ez * ez);
                if (d < best) { best = d; at = S[i] + (S[i + 1] - S[i]) * t; }
            }
            dist = best; return at;
        }
    }

    /// <summary>A fleet ready to be asked where it is.</summary>
    public sealed class Fleet
    {
        public struct Piece { public string Prop; public V3 Pos; public float Yaw, Pitch, Roll; }
        public const float Brake = 0.7f;                                                                     // metres per second squared, a train leaving and reaching a platform
        public readonly FleetSpec Spec; public readonly Course Course; readonly float[] _legS, _legT; readonly double _cycle; public double Cycle => _cycle;

        public Fleet(FleetSpec f)
        {
            Spec = f; if (f.path == null || f.path.Length < 4) { _cycle = 1; return; }
            Course = new Course(f.path, f.loop); if (Course.Loop && !HasStops) { _cycle = Course.Length / Math.Max(0.01f, f.speed); return; }
            var s = new List<float>(); float L = Course.Length;
            if (Course.Loop) { foreach (var q in f.stops) s.Add(q); s.Sort(); s.Add(s[0] + L); }
            else { s.Add(f.kind == "train" && f.at != null && f.at.Length > 0 ? Math.Min(L * 0.5f, f.at[f.at.Length - 1] + 10f) : 0f); if (HasStops) foreach (var q in f.stops) if (q > s[0] + 5f && q < L - 5f) s.Add(q); s.Add(L); s.Sort(); }
            _legS = s.ToArray(); _legT = new float[_legS.Length]; for (int i = 1; i < _legS.Length; i++) _legT[i] = _legT[i - 1] + f.dwell + LegTime(_legS[i] - _legS[i - 1]);      // time of arrival at each stop: it waits, then goes
            _cycle = Course.Loop ? _legT[_legT.Length - 1] : 2.0 * _legT[_legT.Length - 1];
        }

        bool HasStops => Spec.stops != null && Spec.stops.Length > 0;
        float LegTime(float d) { float v = Math.Max(0.1f, Spec.speed), ramp = v * v / Brake; return d >= ramp ? d / v + v / Brake : 2f * (float)Math.Sqrt(d / Brake); }
        float LegAt(float d, float t)
        {
            float T = LegTime(d), v = Math.Max(0.1f, Spec.speed); if (t <= 0f) return 0f; if (t >= T) return d; if (t > T * 0.5f) return d - LegAt(d, T - t);
            float ramp = v / Brake; return t < ramp ? 0.5f * Brake * t * t : 0.5f * v * ramp + v * (t - ramp);
        }

        /// <summary>Metres along the course of the front reference point of follower `i` at time t (seconds on the clock every client shares).</summary>
        public float FrontAt(double t, int i = 0)
        {
            if (Course == null) return 0f; float L = Course.Length;
            if (_legS == null) { double s = (t * Spec.speed + (Spec.phase + i / (double)Math.Max(1, Spec.count)) * L) % L; return (float)(s < 0 ? s + L : s); }
            double u = (t + (Spec.phase + i / (double)Math.Max(1, Spec.count)) * _cycle) % _cycle; if (u < 0) u += _cycle; double half = _legT[_legT.Length - 1]; bool back = !Course.Loop && u > half; float w = (float)(back ? _cycle - u : u);
            int k = 1; while (k < _legT.Length - 1 && _legT[k] < w) k++;
            float leg = _legS[k] - _legS[k - 1], into = w - _legT[k - 1]; return _legS[k - 1] + LegAt(leg, back ? into : into - Spec.dwell);       // on the way back the same timetable runs in reverse
        }

        /// <summary>True while a train stands at a platform or at an end of its line.</summary>
        public bool Standing(double t, int i = 0) => Course == null || Math.Abs(FrontAt(t + 0.5, i) - FrontAt(t, i)) < 0.02f;

        /// <summary>Every piece at time t.</summary>
        public void At(double t, List<Piece> into)
        {
            for (int i = 0; i < Math.Max(1, Course == null ? 1 : Spec.count); i++)
            {
                float front = FrontAt(t, i); bool swell = Spec.kind != "train"; float big = Spec.kind == "ship" ? 0.12f : 1f; double p = t + Spec.phase * 97.0 + i * 3.7;
                for (int k = 0; k < Spec.props.Length; k++)
                {
                    float back = k < Spec.at.Length ? Spec.at[k] : 0f, x, z, yaw;
                    if (Course == null) { double a = Spec.yaw * Math.PI / 180.0; x = Spec.path[0] - (float)Math.Sin(a) * back; z = Spec.path[1] - (float)Math.Cos(a) * back; yaw = Spec.yaw; }
                    else if (Spec.kind == "ship") { Course.Pose(front, 60f, out x, out z, out yaw); double a = yaw * Math.PI / 180.0; x -= (float)Math.Sin(a) * back; z -= (float)Math.Cos(a) * back; }      // a ship is one rigid thing
                    else Course.Pose(front - back, Spec.kind == "train" ? 6.3f : 5f, out x, out z, out yaw);
                    var q = new Piece { Prop = Spec.props[k], Pos = new V3(x, Spec.y, z), Yaw = yaw + 90f + (Spec.turn != null && k < Spec.turn.Length ? Spec.turn[k] : 0f) };
                    if (swell) { q.Pos.Y += big * (0.07f * (float)Math.Sin(p * 1.1) + 0.04f * (float)Math.Sin(p * 2.3 + 1.0)); if (big == 1f) { q.Roll = 1.8f * (float)Math.Sin(p * 1.3 + 0.7); q.Pitch = 1.2f * (float)Math.Sin(p * 0.9); } }
                    into.Add(q);
                }
            }
        }

        public static void Validate(RouteSpec spec, ISet<string> knownProps, List<string> e)
        {
            var seen = new HashSet<string>();
            foreach (var f in spec.fleets ?? new FleetSpec[0])
            {
                if (f == null || string.IsNullOrEmpty(f.id) || !seen.Add(f.id)) { e.Add("a fleet id is missing or duplicate"); continue; }
                string tag = "fleet '" + f.id + "'"; if (f.kind != "boat" && f.kind != "ship" && f.kind != "train") e.Add(tag + ": kind must be boat, ship or train");
                if (f.props == null || f.props.Length == 0 || f.at == null || f.at.Length != f.props.Length) e.Add(tag + ": props and at need one entry per piece"); else if (knownProps != null) foreach (var p in f.props) if (!knownProps.Contains(p)) e.Add(tag + ": unknown prop '" + p + "'");
                if (f.path == null || f.path.Length < 2 || f.path.Length % 2 != 0) { e.Add(tag + ": path holds x, z pairs"); continue; }
                foreach (var v in f.path) if (float.IsNaN(v) || float.IsInfinity(v)) { e.Add(tag + ": path is not finite"); break; }
                if (f.path.Length >= 4 && !(f.speed > 0f && f.speed <= 40f)) e.Add(tag + ": speed must be 0..40 m/s"); if (f.count < 1 || f.count > 12 || (f.count > 1 && !f.loop)) e.Add(tag + ": count is 1..12, more than one only on a ring"); if (f.dwell < 0f) e.Add(tag + ": dwell is negative");
                if (!(f.cull >= 100f && f.cull <= 9000f)) e.Add(tag + ": cull must be 100..9000 m");
            }
        }
    }

    /// <summary>Where the pieces of the viaducts stand.</summary>
    public static class Railway
    {
        public struct Placed { public string Prop, Origin; public V3 Pos; public float Yaw; }

        public static List<Placed> Pieces(RouteSpec spec)
        {
            var res = new List<Placed>();
            foreach (var r in spec.rails ?? new RailSpec[0])
            {
                var c = new Course(r.path, false); var clear = new HashSet<int>(r.clear ?? new int[0]); int n = Count(r, c); var st = r.stations ?? new RailStationSpec[0];
                for (int i = 0; i < n; i++)
                {
                    float s = (i + 0.5f) * r.pitch; bool inside = false; foreach (var q in st) if (Math.Abs(q.s - s) < q.half) inside = true; if (inside) continue;
                    c.Pose(s, r.pitch * 0.5f, out float x, out float z, out float yaw); res.Add(new Placed { Prop = clear.Contains(i) ? r.spanClear : r.span, Origin = r.id + "/" + i, Pos = new V3(x, r.y, z), Yaw = yaw - 90f });      // the pieces lie along their own x axis
                }
                foreach (var q in st) { c.Pose(q.s, q.half, out float x, out float z, out float yaw); res.Add(new Placed { Prop = q.prop, Origin = q.id, Pos = new V3(x, r.y, z), Yaw = yaw - 90f + (q.flip ? 180f : 0f) }); }
            }
            return res;
        }

        public static int Count(RailSpec r, Course c) => (int)Math.Floor(c.Length / r.pitch + 0.02f);

        public static void AddToChunk(RouteModel m, float minX, float minZ, float maxX, float maxZ, List<PropInstance> res)
        {
            if (m.Spec.rails == null || m.Spec.rails.Length == 0) return;
            foreach (var p in m.RailPieces) if (p.Pos.X >= minX && p.Pos.X < maxX && p.Pos.Z >= minZ && p.Pos.Z < maxZ) res.Add(new PropInstance { Prop = p.Prop, Origin = p.Origin, Pos = p.Pos, YawDeg = p.Yaw, Scale = 1f });
        }

        /// <summary>The route's far skyline with its viaducts: they are long and low, but a line of piers across the water is what the eye looks for.</summary>
        public static SkylineSet[] WithRails(RouteSpec spec)
        {
            if (spec.rails == null || spec.rails.Length == 0) return spec.skyline; var by = new SortedDictionary<string, List<float>>(StringComparer.Ordinal); var there = new HashSet<string>(); foreach (var s in spec.skyline ?? new SkylineSet[0]) if (s.prop == spec.rails[0].span || !s.beyond) there.Add(s.prop);      // a station tall enough to be in the list already is not added twice
            foreach (var p in Pieces(spec)) { if (there.Contains(p.Prop)) continue; if (!by.TryGetValue(p.Prop, out var l)) by[p.Prop] = l = new List<float>(); l.Add(p.Pos.X); l.Add(p.Pos.Y); l.Add(p.Pos.Z); l.Add(p.Yaw); }
            var all = new List<SkylineSet>(spec.skyline ?? new SkylineSet[0]); foreach (var k in by) all.Add(new SkylineSet { prop = k.Key, at = k.Value.ToArray() }); return all.ToArray();
        }

        public static void Validate(RouteSpec spec, ISet<string> knownProps, List<string> e)
        {
            var seen = new HashSet<string>();
            foreach (var r in spec.rails ?? new RailSpec[0])
            {
                if (r == null || string.IsNullOrEmpty(r.id) || !seen.Add(r.id)) { e.Add("a railway id is missing or duplicate"); continue; }
                string tag = "railway '" + r.id + "'"; if (r.path == null || r.path.Length < 4 || r.path.Length % 2 != 0) { e.Add(tag + ": path holds at least two x, z pairs"); continue; }
                if (!(r.pitch >= 5f && r.pitch <= 60f)) e.Add(tag + ": pitch must be 5..60 m");
                foreach (var p in new[] { r.span, r.spanClear }) if (string.IsNullOrEmpty(p) || (knownProps != null && !knownProps.Contains(p))) e.Add(tag + ": unknown piece '" + p + "'");
                float L = new Course(r.path, false).Length; foreach (var s in r.stations ?? new RailStationSpec[0]) { if (s.s - s.half < -1f || s.s + s.half > L + 1f) e.Add(tag + ": station '" + s.id + "' is off the line"); if (knownProps != null && !knownProps.Contains(s.prop ?? "")) e.Add(tag + ": unknown station '" + s.prop + "'"); }
            }
        }

        /// <summary>What a player could meet: a pier on a road, or a road too close under the girder. Empty when the line is safe.</summary>
        public static List<string> Conflicts(RouteModel m)
        {
            var bad = new List<string>();
            foreach (var r in m.Spec.rails ?? new RailSpec[0])
                foreach (var p in m.RailPieces)
                {
                    bool station = p.Prop != r.span && p.Prop != r.spanClear; double a = (p.Yaw + 90f) * Math.PI / 180.0; float dx = (float)Math.Sin(a), dz = (float)Math.Cos(a), half = station ? 38f : r.pitch * 0.5f;
                    for (float q = -half; q <= half + 0.1f; q += 2.5f) for (float w = station ? -11f : -4.7f; w <= 11.1f; w += station ? 5.5f : 4.7f)
                        {
                            if (!station && w > 4.8f) break; float x = p.Pos.X + dx * q + dz * w, z = p.Pos.Z + dz * q - dx * w;
                            foreach (var c in m.CorridorsNear(x, z))
                            {
                                if (!c.Spline.Nearest(x, z, c.MaxFormationHalf + 2f, out float s, out float lat, out _) || Math.Abs(lat) > c.HalfFormationAt(s) + 0.4f) continue; float road = c.SurfaceY(s, lat);
                                if (station) { bad.Add(p.Origin + " stands on " + c.Id); break; }
                                if (road > r.y + r.under - RailSpec.Clearance) bad.Add(p.Origin + ": " + c.Id + " at " + s.ToString("0") + " passes only " + (r.y + r.under - road).ToString("0.0") + " m under the track");
                                if (p.Prop == r.span && Math.Abs(q) < 2.4f && Math.Abs(w) < 4.8f && Math.Abs(lat) < c.HalfFormationAt(s) + 0.4f && Math.Abs(w) < 0.1f) bad.Add(p.Origin + ": its pier stands on " + c.Id + " at " + s.ToString("0"));
                            }
                        }
                }
            return bad;
        }
    }

    /// <summary>
    /// A bad stretch of a road (owner request of 2026-12-26: "some road that they have spoiled already", some under construction, "hardly to pass"). `kind`: broken = the surface is gone, holes with water, big enough to shake a car badly;
    /// works = the edge of the road is dug up behind barrels and heaps. The pieces are laid by RoadTroubles; the vehicle code can ask At() how bad the road is under a wheel.
    /// </summary>
    [Serializable] public class RoadTroubleSpec { public string id, corridor = "", kind = "broken"; public float from, to; public int severity = 2; public string side = "both"; }

    public static class RoadTroubles
    {
        /// <summary>0 = a sound road; 1..3 how bad it is at station s of a corridor ("" or the route's id = the main road). For the wear of the vehicle and the call for help.</summary>
        public static int At(RouteSpec spec, string corridor, float s, float lateral = 0f)
        {
            int worst = 0; foreach (var t in spec.troubles ?? new RoadTroubleSpec[0]) if (Same(spec, t.corridor, corridor) && s >= t.from && s <= t.to && (t.side == "both" || (t.side == "right") == (lateral >= 0f))) worst = Math.Max(worst, t.severity);
            return worst;
        }
        static bool Same(RouteSpec spec, string a, string b) { if (string.IsNullOrEmpty(a)) a = spec.routeId; if (string.IsNullOrEmpty(b)) b = spec.routeId; return a == b; }

        public static void AddToChunk(RouteModel m, float minX, float minZ, float maxX, float maxZ, List<PropInstance> res)
        {
            foreach (var t in m.Spec.troubles ?? new RoadTroubleSpec[0])
            {
                var c = string.IsNullOrEmpty(t.corridor) || t.corridor == m.Spec.routeId ? m.Main : m.CorridorById(t.corridor); if (c == null) continue;
                void Put(string prop, float s, float lat, float yaw, int k)
                {
                    if (s < 1f || s > c.Length - 1f) return; c.Spline.FrameAt(s, out var p, out var f, out var r); float x = p.X + r.X * lat, z = p.Z + r.Z * lat; if (x < minX || x >= maxX || z < minZ || z >= maxZ) return;
                    res.Add(new PropInstance { Prop = prop, Origin = t.id + "/" + k, Pos = new V3(x, c.SurfaceY(s, lat) + 0.01f, z), YawDeg = (float)(Math.Atan2(f.X, f.Z) * 180.0 / Math.PI) - 90f + yaw, Scale = 1f });
                }
                float U(int k, int q) => Mathx.Hash01(m.Spec.seed + 9173, k, q + t.id.Length * 31); int n = 0; float len = t.to - t.from;
                if (t.kind == "broken")
                {   // holes from edge to edge, a little apart: the driver has to pick a way through, and at severity 3 there is none that is whole
                    float step = t.severity >= 3 ? 7.5f : t.severity == 2 ? 12f : 20f;
                    for (float s = t.from + step * 0.5f; s < t.to; s += step, n++)
                    {
                        var sec = c.SectionAt(s); float paved = sec.PavedHalfWidth * c.ScaleAt(c.RunIndexAt(s), s), inner = sec.HasMedian ? sec.Spec.medianWidth * 0.5f + 0.5f : 0f; bool wide = t.severity >= 2 && U(n, 1) > 0.35f; float half = wide ? 3.5f : 1.9f;
                        foreach (int side in new[] { -1, 1 })
                        {
                            if (t.side == "left" && side > 0 || t.side == "right" && side < 0) continue; float a = inner + half, b = paved - half - 0.2f; if (b < a) { if (wide) { wide = false; half = 1.9f; a = inner + half; b = paved - half - 0.2f; } if (b < a) continue; }
                            if (t.severity < 3 && U(n, 5 + side) < 0.25f) continue; Put(wide ? "works_broken_road_a" : "works_broken_road_b", s + (U(n, 9 + side) - 0.5f) * step * 0.5f, side * (a + (b - a) * U(n, 13 + side)), (U(n, 17 + side) - 0.5f) * 14f + (U(n, 21 + side) > 0.5f ? 180f : 0f), n * 2 + (side > 0 ? 1 : 0));
                        }
                    }
                }
                else
                {   // a closed edge: barrels at both ends and along it, heaps and a machine behind them
                    foreach (int side in new[] { -1, 1 })
                    {
                        if (t.side == "left" && side > 0 || t.side == "right" && side < 0) continue; int k = 100 * (side + 2);
                        for (float s = t.from + 6f; s < t.to - 5f; s += 14f, k++) { float e = c.SectionAt(s).PavedHalfWidth * c.ScaleAt(c.RunIndexAt(s), s); Put("works_barriers_a", s, side * (e - 1.1f), side > 0 ? 180f : 0f, k); }
                        for (float s = t.from + 14f; s < t.to - 10f; s += 34f, k++) { float e = c.HalfFormationAt(s); Put(U(k, 3) > 0.45f || len < 50f ? "works_heaps_a" : "works_excavator_a", s, side * (e + 2.2f), side > 0 ? 180f : 0f, k); }
                    }
                }
            }
        }

        public static void Validate(RouteSpec spec, List<string> e)
        {
            var seen = new HashSet<string>();
            foreach (var t in spec.troubles ?? new RoadTroubleSpec[0])
            {
                if (t == null || string.IsNullOrEmpty(t.id) || !seen.Add(t.id)) { e.Add("a road trouble id is missing or duplicate"); continue; }
                string tag = "road trouble '" + t.id + "'"; if (t.kind != "broken" && t.kind != "works") e.Add(tag + ": kind must be broken or works"); if (!(t.to > t.from + 10f)) e.Add(tag + ": it must be longer than 10 m");
                if (t.severity < 1 || t.severity > 3) e.Add(tag + ": severity is 1..3"); if (t.side != "both" && t.side != "left" && t.side != "right") e.Add(tag + ": side must be both, left or right");
            }
        }
    }
}
