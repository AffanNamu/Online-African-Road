using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace ARO.NetCore
{
    /// <summary>
    /// One person of a crowd. Either standing at a spot (idle: chatting at a shop front, waiting at a stop, a pump attendant) or walking a path back and forth (a walkway, a forecourt), or walking
    /// a path once from a start time (passengers boarding or leaving a bus). Where they are at a time t is a pure function of t, so every client sees the same person at the same place.
    /// </summary>
    public sealed class CrowdAgent
    {
        public int Design, Colourway, Skin;
        /// <summary>0..1: the person is out when the hour's density is above it (fewer people at night, the same ones every night).</summary>
        public float Rank;
        public string Source;
        // standing
        public V3 Spot; public float Yaw;
        // walking
        public V3[] Path; public float[] Along; public float Speed;
        /// <summary>Phase offset in metres (walkers) or seconds (idle sway).</summary>
        public float Offset;
        /// <summary>Walks the path once, from T0 (boarding and alighting); invisible before T0 - Lead and after arriving.</summary>
        public bool Once; public double T0; public float Lead;
        /// <summary>Runs from a car also while on a way of its own (a street seller among the vehicles); the passengers of a bus do not.</summary>
        public bool Wary;
        /// <summary>Seconds a walker stands at each end of the path before going back (a look round, a word with somebody), turning round at the end of it.</summary>
        public float Pause;
        /// <summary>The tyre mender's stand this person works at (RoadsideStands); null for everybody else.</summary>
        public RoadsideStand Stand;
        public bool Walks => Path != null && Path.Length >= 2;
        public float Length => Along == null || Along.Length == 0 ? 0f : Along[Along.Length - 1];
        public V3 Anchor => Walks ? Path[0] : Spot;
        public bool Child => PeopleKit.Designs[((Design % PeopleKit.Designs.Length) + PeopleKit.Designs.Length) % PeopleKit.Designs.Length].Child;

        /// <summary>Where the person is at time t (seconds), facing (degrees, 0 = +z), the animation frame (0..7 walk, 8..11 idle). False when the person is not there (a one-way walk not started or done).</summary>
        public bool At(double t, out V3 pos, out float yawDeg, out int frame)
        {
            if (!Walks)
            {
                pos = Spot; yawDeg = Yaw; double u = (t * 0.22 + Offset) % 1.0; if (u < 0) u += 1.0;
                frame = PeopleKit.WalkFrames + Math.Min(PeopleKit.IdleFrames - 1, (int)(u * PeopleKit.IdleFrames)); return true;
            }
            float L = Length; double d;
            if (Once)
            {
                d = (t - T0) * Speed;
                if (t < T0 - Lead || d > L) { pos = Path[Path.Length - 1]; yawDeg = 0f; frame = 0; return false; }
                if (d < 0) { pos = Path[0]; yawDeg = Heading(0, true); double w = (t * 0.22 + Offset) % 1.0; if (w < 0) w += 1.0; frame = PeopleKit.WalkFrames + Math.Min(PeopleKit.IdleFrames - 1, (int)(w * PeopleKit.IdleFrames)); return true; }      // waiting to go
            }
            else if (!Going(t, out d, out float stood))
            {   // at an end of the path: standing, and in the last second turning round
                bool far = d >= L; int e = far ? Path.Length - 1 : 0; pos = Path[e]; float turn = Math.Max(0f, Math.Min(1f, (stood - Pause + 1.1f) / 1.0f)); turn = turn * turn * (3f - 2f * turn);
                yawDeg = Heading(far ? Path.Length - 2 : 0, far) + 180f * turn; double u = (t * 0.22 + Offset) % 1.0; if (u < 0) u += 1.0; frame = PeopleKit.WalkFrames + Math.Min(PeopleKit.IdleFrames - 1, (int)(u * PeopleKit.IdleFrames)); return true;
            }
            bool fwd = d <= L; float x = (float)(fwd ? d : 2.0 * L - d);
            int i = Seg(x); float a = Along[i], b = Along[i + 1], k = b - a > 1e-5f ? (x - a) / (b - a) : 0f;
            var p0 = Path[i]; var p1 = Path[i + 1];
            pos = new V3(p0.X + (p1.X - p0.X) * k, p0.Y + (p1.Y - p0.Y) * k, p0.Z + (p1.Z - p0.Z) * k);
            yawDeg = Heading(i, fwd);
            double stride = Child ? 0.95 : 1.4;                                                   // metres per walk cycle
            double ph = (d / stride) % 1.0; frame = Math.Min(PeopleKit.WalkFrames - 1, (int)(ph * PeopleKit.WalkFrames));
            return true;
        }

        /// <summary>Where a walker who goes back and forth is at time t: metres gone on the way there and back (0 to twice the length). False while they stand at an end, `stood` seconds into the pause.</summary>
        internal bool Going(double t, out double d, out float stood)
        {
            double L = Length, all = 2.0 * L + 2.0 * Pause * Speed; d = (t * Speed + Offset) % all; if (d < 0) d += all; stood = 0f; double p = Pause * Speed;
            if (d <= L) return true; if (d < L + p) { stood = (float)((d - L) / Speed); d = L; return false; }
            d -= p; if (d <= 2.0 * L) return true; stood = (float)((d - 2.0 * L) / Speed); d = 0; return false;
        }

        int Seg(float x) { int lo = 0, hi = Along.Length - 2; while (lo < hi) { int mid = (lo + hi + 1) / 2; if (Along[mid] <= x) lo = mid; else hi = mid - 1; } return lo; }
        float Heading(int i, bool fwd) { var p0 = Path[i]; var p1 = Path[Math.Min(i + 1, Path.Length - 1)]; float y = (float)(Math.Atan2(p1.X - p0.X, p1.Z - p0.Z) * 180.0 / Math.PI); return fwd ? y : y + 180f; }

        public static CrowdAgent Walker(V3[] path, float speed, float offset)
        {
            var a = new CrowdAgent { Path = path, Along = new float[path.Length], Speed = speed, Offset = offset };
            for (int i = 1; i < path.Length; i++) { float dx = path[i].X - path[i - 1].X, dz = path[i].Z - path[i - 1].Z; a.Along[i] = a.Along[i - 1] + (float)Math.Sqrt(dx * dx + dz * dz); }
            return a;
        }
    }

    /// <summary>
    /// P2 of docs/FUNCTIONAL_PLACES_PROPOSAL.md (approved 2026-11-14): who stands and walks where. Pure and deterministic: seeded by the route and the placement, chunk by chunk (every agent belongs to
    /// the one chunk that holds its anchor, so loading order never changes the crowd). People stand at shop and market fronts, mosque fronts, bus stops, kiosks and stalls; a station has an attendant
    /// at a pump and a customer walking between the mart and the forecourt; walkers go back and forth on the walkways of city streets. Nobody is placed or walks on a carriageway or a shoulder (tested),
    /// and in P2 nobody collides with anything: people are visual.
    /// </summary>
    public static class CrowdPlanner
    {
        /// <summary>How many people are out at an hour (0..24): fewer early, late and at night.</summary>
        public static float Density(float hour)
        {
            hour = ((hour % 24f) + 24f) % 24f;
            if (hour >= 7f && hour < 19f) return 1f;
            if (hour >= 19f && hour < 22f) return 0.6f;
            if (hour >= 5f && hour < 7f) return 0.35f;
            return 0.12f;
        }

        static readonly string[] Busy = { "commercial", "shop", "shop_row", "shop_house", "public", "health", "hospital", "fast_food", "restaurant", "bank", "hotel", "government", "motor_park", "police", "market", "civic", "transport" };

        /// <summary>Every person anchored in the chunk [minX, maxX) x [minZ, maxZ), from the chunk's placed props and the route's walkways.</summary>
        public static List<CrowdAgent> PlaceChunk(RouteModel m, IList<PropInstance> instances, Func<string, PropDef> lookup, float minX, float minZ, float maxX, float maxZ)
        {
            var res = new List<CrowdAgent>(); int seed = m.Spec.seed; List<Lot> lots = null; var stands = RoadsideStands.PlaceChunk(m, instances, lookup, minX, minZ, maxX, maxZ); bool Strolls(V3 p, V3 to, PropInstance own, bool past) { float e = past ? 20f : 16f; if (to.X < minX + e || to.X > maxX - e || to.Z < minZ + e || to.Z > maxZ - e) return false; if (lots == null) { lots = Lots(instances, lookup); foreach (var q in stands) { double r = q.YawDeg * Math.PI / 180.0; lots.Add(new Lot { X = q.At.X, Z = q.At.Z, S = (float)Math.Sin(r), C = (float)Math.Cos(r), W = RoadsideStand.Width * 0.5f, D = RoadsideStand.Depth * 0.5f }); } } foreach (var l in lots) if ((l.X != own.Pos.X || l.Z != own.Pos.Z) && (l.Holds(to.X, to.Z, 0f) || l.Holds(to.X, to.Z, 0.35f) && !l.Holds(p.X, p.Z, 0.35f))) return false; return true; }
            foreach (var inst in instances)
            {
                var d = lookup(inst.Prop); if (d == null) continue;
                int h = Hash(seed, inst.Prop, inst.Pos.X, inst.Pos.Z);
                FromProp(m, d, inst, h, res, Strolls);
            }
            var solid = PropBatcher.BoxColliders(instances, lookup); foreach (var q in stands) solid.Add(new BoxCollider3 { Centre = new V3(q.At.X, q.At.Y + 1f, q.At.Z), Size = new V3(RoadsideStand.Width, 2f, RoadsideStand.Depth), YawDeg = q.YawDeg, Prop = RoadsideStand.Model });
            KeepOut(res, solid);
            foreach (var q in stands)
            {   // the tyre mender behind his bench: a man in working clothes, never a child; he goes home later than most
                int h = HI(seed, (int)Math.Round(q.At.X * 10f), (int)Math.Round(q.At.Z * 10f)); var at = q.Man; var man = new CrowdAgent { Spot = new V3(at.X, m.GroundHeight(at.X, at.Z, at.Y), at.Z), Yaw = q.YawDeg + U(h, 21) * 50f - 25f, Offset = U(h, 22) * 4f, Stand = q }; Dress(man, h, "stand:tyres"); man.Design = U(h, 23) < 0.6f ? 2 : 0; man.Rank *= 0.55f; res.Add(man);
            }
            foreach (var ws in Starts(m))
            {   // where every walker of the route starts is worked out once: measuring every path of the city again for every chunk took three quarters of a chunk's planning time (2026-12-23)
                if (ws.X < minX || ws.X >= maxX || ws.Z < minZ || ws.Z >= maxZ) continue;
                {
                    var st = ws.Stretch; int k = ws.K;
                    int h = HI(seed ^ st.Key, k, 41);
                    float sub = Math.Min(st.Length, 40f + U(h, 1) * 70f), a0 = U(h, 2) * (st.Length - sub);
                    var path = st.Slice(a0, a0 + sub, 4f, Aside(m, h));
                    if (path.Length < 2 || path[0].X < minX || path[0].X >= maxX || path[0].Z < minZ || path[0].Z >= maxZ) continue;
                    var w = CrowdAgent.Walker(path, 1.05f + U(h, 3) * 0.45f, U(h, 4) * 2f * sub);
                    Dress(w, h, "walkway:" + st.Corridor + ":" + st.Side); res.Add(w);
                }
            }
            return res;
        }

        sealed class WalkerStart { public Stretch Stretch; public int K; public float X, Z; }
        static readonly ConditionalWeakTable<RouteModel, List<WalkerStart>> _starts = new ConditionalWeakTable<RouteModel, List<WalkerStart>>();
        static List<WalkerStart> Starts(RouteModel m) => _starts.GetValue(m, model =>
        {
            var l = new List<WalkerStart>(); int seed = model.Spec.seed;
            foreach (var st in Stretches(model))
                for (int k = 0; k < st.Walkers; k++)
                {   // the same draw as PlaceChunk's, which slices the whole path for the walkers of its own chunk
                    int h = HI(seed ^ st.Key, k, 41); float sub = Math.Min(st.Length, 40f + U(h, 1) * 70f), a0 = U(h, 2) * (st.Length - sub); var path = st.Slice(a0, Math.Min(a0 + 4f, a0 + sub), 4f, Aside(model, h));
                    if (path.Length > 0) l.Add(new WalkerStart { Stretch = st, K = k, X = path[0].X, Z = path[0].Z });
                }
            return l;
        });

        /// <summary>A person of a shop front, a stop or a mosque whose place is taken by another prop (the kiosk next door, a hedge, a parked row) stays at home: nobody stands inside a solid thing.</summary>
        static void KeepOut(List<CrowdAgent> people, List<BoxCollider3> boxes)
        {
            if (people.Count == 0 || boxes.Count == 0) return;
            people.RemoveAll(a =>
            {
                if (a.Source.StartsWith("station", StringComparison.Ordinal)) return false;      // the passengers stand on the platforms of the station itself
                foreach (var b in boxes)
                {
                    float hx = b.Size.X * 0.5f - 0.05f, hz = b.Size.Z * 0.5f - 0.05f, reach = hx + hz, r = -b.YawDeg * (float)Math.PI / 180f, c = (float)Math.Cos(r), sn = (float)Math.Sin(r);
                    int n = a.Walks ? a.Path.Length * 4 - 3 : 1;      // the way between two points of a path too: a corner of a shop can stand between them
                    for (int i = 0; i < n; i++)
                    {
                        var p = a.Walks ? a.Path[i / 4] : a.Spot; if (i % 4 != 0) { var q = a.Path[i / 4 + 1]; float k = i % 4 * 0.25f; p = new V3(p.X + (q.X - p.X) * k, p.Y + (q.Y - p.Y) * k, p.Z + (q.Z - p.Z) * k); } float dx = p.X - b.Centre.X, dz = p.Z - b.Centre.Z; if (Math.Abs(dx) > reach || Math.Abs(dz) > reach) continue;
                        if (p.Y > b.Centre.Y + b.Size.Y * 0.5f - 0.05f) continue;      // on top of it: a platform over a station's columns
                        if (Math.Abs(dx * c + dz * sn) < hx && Math.Abs(-dx * sn + dz * c) < hz) return true;
                    }
                }
                return false;
            });
        }

        /// <summary>Where a walker keeps on the walkway, -1 at the kerb to 1 at the houses: the middle in a quiet town, anywhere across it in a crowded one, so that a crowd does not walk in single file.</summary>
        static float Aside(RouteModel m, int h) => m.Spec.walkwayPeople > 2f ? U(h, 6) * 2f - 1f : 0f;

        /// <summary>The ground a building or a stall takes up.</summary>
        sealed class Lot { public float X, Z, S, C, W, D; public bool Holds(float x, float z, float room) { float dx = x - X, dz = z - Z; return Math.Abs(dx * C - dz * S) < W + room && Math.Abs(dx * S + dz * C) < D + room; } }
        static List<Lot> Lots(IList<PropInstance> instances, Func<string, PropDef> lookup)
        {
            var l = new List<Lot>(); foreach (var i in instances) { var d = lookup(i.Prop); if (d == null || d.widthM < 0.8f || d.depthM < 0.8f) continue; double r = i.YawDeg * Math.PI / 180.0; l.Add(new Lot { X = i.Pos.X, Z = i.Pos.Z, S = (float)Math.Sin(r), C = (float)Math.Cos(r), W = d.widthM * i.Scale * 0.5f, D = d.depthM * i.Scale * 0.5f }); }
            return l;
        }

        static void FromProp(RouteModel m, PropDef d, PropInstance inst, int h, List<CrowdAgent> res, Func<V3, V3, PropInstance, bool, bool> strolls)
        {   // strolls(from, to, own building, whether `to` is past that building): it keeps clear of what stands there; what stands in the next piece of the map (a supermarket reaches 20 m over) is not known, so past its own building a stroller keeps further from the edge
            float w = d.widthM * inst.Scale, dep = d.depthM * inst.Scale;
            V3 L(float x, float z) { var q = PropBatcher.Place(new V3(x, 0f, z), inst.Pos, inst.YawDeg, 1f); return new V3(q.X, m.GroundHeight(q.X, q.Z, inst.Pos.Y), q.Z); }      // on the ground where the person stands (a walkway, a plate, the terrain), not at the prop's own height
            bool onPlate = OnPlate(m, inst);                                                                    // a terminal's shelters, kiosks and stalls stand on its plate: people may stand there too
            bool clear(V3 p) => OffRoad(m, p.X, p.Z, 0.6f, plates: !onPlate);
            void Idle(V3 p, float yawLocal, int k, string src) { if (!clear(p)) return; var a = new CrowdAgent { Spot = p, Yaw = inst.YawDeg + yawLocal, Offset = U(h, 50 + k) * 4f }; Dress(a, HI(h, k, 7), src); res.Add(a); }
            bool Stroll(float x, float z, int k, string src)
            {   // most people do not stand like posts in front of a building (owner, 2026-12-27): they go along the street a little, stop, and come back. As far as the ground is free, not more than a stone's throw
                float to = U(h, 100 + k) < 0.5f ? -1f : 1f, far = 9f + U(h, 110 + k) * 17f; for (int turn = 0; turn < 2; turn++, to = -to)
                {
                    var path = new List<V3> { L(x, z) }; if (!clear(path[0])) return false; for (float e = 3f; e <= far; e += 3f) { var q = L(x + to * e, z); if (!clear(q) || !strolls(path[0], q, inst, Math.Abs(x + to * e) > w * 0.5f + 0.3f) || Math.Abs(q.Y - path[path.Count - 1].Y) > 0.7f) break; path.Add(q); }
                    if (path.Count < 3) continue; float speed = 0.85f + U(h, 120 + k) * 0.45f; var a = CrowdAgent.Walker(path.ToArray(), speed, U(h, 130 + k) * 60f); a.Pause = 3f + U(h, 140 + k) * 9f; Dress(a, HI(h, k, 7), src + ":stroll"); res.Add(a); return true;
                }
                return false;
            }
            if (d.HasSockets && d.sockets.Any(s => s != null && ServicePoints.IsFuel(s.kind)))
            {   // a fuel station: an attendant by the first pump, a customer between the mart and the forecourt
                var s = d.sockets.First(q => q != null && ServicePoints.IsFuel(q.kind)); float r = s.yawDeg * (float)Math.PI / 180f, ax = (float)Math.Sin(r), az = (float)Math.Cos(r);
                float lx = s.x + ax * 0.15f - az * 3.0f, lz = s.z + az * 0.15f + ax * 3.0f;                       // beside the island, 3 m along it from the pump: not where a vehicle stands
                Idle(L(lx, lz), s.yawDeg + 180f, 0, "station:attendant");
                var mart = d.HasBoxes ? d.boxes.OrderByDescending(b => (b.x1 - b.x0) * (b.z1 - b.z0)).First() : null;
                if (mart != null)
                {
                    float mx = (mart.x0 + mart.x1) * 0.5f; var p0 = L(mx, mart.z1 + 0.8f); var p1 = L(mx + (U(h, 9) - 0.5f) * 4f, mart.z1 + 6.5f);
                    if (clear(p0) && clear(p1)) { var a = CrowdAgent.Walker(new[] { p0, p1 }, 1.1f, U(h, 10) * 12f); Dress(a, HI(h, 1, 7), "station:customer"); res.Add(a); }
                }
                return;
            }
            bool mosque = Has(d, "mosque"), busy = Busy.Any(t => Has(d, t)) || d.id == "shop_row" || d.id.Contains("market"), home = Has(d, "residential");
            if (d.id == "bus_stop" || Has(d, "bus_stop"))
            {   // people waiting under the shelter, facing the road (or the bays), and someone walking behind it (the placeholder stop, or a real shelter model tagged bus_stop)
                int n = 2 + (int)(U(h, 3) * 5f);
                for (int k = 0; k < n; k++) Idle(L((k + 0.5f) / n * (w - 0.8f) - (w - 0.8f) * 0.5f, -dep * 0.25f + U(h, 20 + k) * 0.4f), U(h, 30 + k) * 50f - 25f, k, "stop");
                var b0 = L(-w * 0.5f - 1.5f, -dep * 0.5f - 0.9f); var b1 = L(w * 0.5f + 1.5f, -dep * 0.5f - 0.9f);
                if (clear(b0) && clear(b1) && clear(L(0f, -dep * 0.5f - 0.9f))) { var a = CrowdAgent.Walker(new[] { b0, b1 }, 1.0f + U(h, 6) * 0.3f, U(h, 7) * 2f * (w + 3f)); Dress(a, HI(h, 9, 7), "stop:walk"); res.Add(a); }
                return;
            }
            if (Has(d, "rail_station")) { Station(d, inst, h, res); return; }
            if (d.id == "aro_depot_yard_a")
            {   // the depot at work: the guard by his hut, a driver by his truck, two loaders by the goods
                Idle(L(-2.2f, 24.3f), 60f, 0, "depot:guard"); Idle(L(16.9f, 8.2f), -100f, 1, "depot:driver"); Idle(L(20.3f, -3.4f), 80f, 2, "depot:loader"); Idle(L(-12.7f, -6.4f), 60f, 3, "depot:loader"); return;
            }
            if (d.id == "port_trucks_parked_a") { for (int k = 0; k < 3; k++) if (U(h, 3 + k) < 0.7f) Idle(L(-w * 0.5f - 1.2f - U(h, 60 + k), (k - 1) * 4.2f + U(h, 70 + k)), k == 1 ? 180f : 0f, k, "port:driver"); return; }     // drivers waiting in front of their cabs
            if (d.id == "port_shed_a" || d.id == "port_gate_a")
            {   // the port's own people: loaders at the doors of a shed, a guard and a clerk at the gate
                int n = d.id == "port_gate_a" ? 2 : 3 + (int)(U(h, 3) * 4f);
                for (int k = 0; k < n; k++) Idle(L((U(h, 60 + k) - 0.5f) * (w - 6f), dep * 0.5f + 0.8f + U(h, 70 + k) * 2f), k % 2 == 0 ? 90f + U(h, 80 + k) * 40f : -90f - U(h, 80 + k) * 40f, k, "port");
                return;
            }
            if (d.id == "kiosk" || d.id == "market_stall")
            {   // a customer or two at the counter, the seller behind
                int n = 1 + (int)(U(h, 3) * 2f);
                for (int k = 0; k < n; k++) Idle(L((k - (n - 1) * 0.5f) * 0.8f, dep * 0.5f + 0.9f), 180f, k, "stall:customer");
                Idle(L(0f, -dep * 0.5f - 0.6f), 0f, 5, "stall:seller");
                return;
            }
            if (!(mosque || busy || home)) return;
            if (home && U(h, 3) > 0.25f) return;                                                             // one home in four has someone at the gate
            int count = mosque ? 2 + (int)(U(h, 4) * 4f) : busy ? 1 + (int)(U(h, 4) * 3f) : 1;
            for (int k = 0; k < count; k++)
            {   // in front of the lot, between its edge and the road: chatting in pairs, facing each other or the street
                float x = (U(h, 60 + k) - 0.5f) * Math.Max(1f, w - 2f), z = dep * 0.5f + 1.0f + U(h, 70 + k) * 1.2f;
                float yaw = k % 2 == 0 ? 90f + U(h, 80 + k) * 40f : -90f - U(h, 80 + k) * 40f;
                string src = mosque ? "mosque" : busy ? "front" : "gate"; if (U(h, 90 + k) < 0.97f && Stroll(x, z, k, src)) continue; Idle(L(x, z), yaw, k, src);
            }
            if (busy && w >= 10f && U(h, 5) < 0.6f)
            {   // someone walking along the frontage
                var p0 = L(-w * 0.5f + 1f, dep * 0.5f + 1.6f); var p1 = L(w * 0.5f - 1f, dep * 0.5f + 1.6f);
                if (clear(p0) && clear(p1) && clear(L(0f, dep * 0.5f + 1.6f))) { var a = CrowdAgent.Walker(new[] { p0, p1 }, 1.0f + U(h, 6) * 0.4f, U(h, 7) * 2f * (w - 2f)); Dress(a, HI(h, 9, 7), "front:walk"); res.Add(a); }
            }
        }

        /// <summary>
        /// A station of the city railway (tools/blender/lagos_kit/rail.py `_station`; 2026-12-26, "people are walking through the terminal"): passengers waiting on both platforms, people going up and down its two stairs from
        /// the street and walking along the platform. All of it lies on the station's own ground: nobody sets foot on a road.
        /// </summary>
        static void Station(PropDef d, PropInstance inst, int h, List<CrowdAgent> res)
        {
            const float street = 3.12f, landing = 8.2f, platform = 13.65f; float half = d.widthM * 0.5f - 1.2f, stair = half * 0.55f + 6f;
            V3 At(float x, float z, float y) => PropBatcher.Place(new V3(x, y, z), inst.Pos, inst.YawDeg, 1f);
            void Add(CrowdAgent a, int k, string src) { Dress(a, HI(h, k, 7), src); res.Add(a); }
            for (int k = 0; k < 14; k++)
            {   // waiting, on the side of the platform away from the edge, more of them near the stairs
                int side = k % 2 == 0 ? 1 : -1; float x = (U(h, 100 + k) * 2f - 1f) * (half - 6f);
                Add(new CrowdAgent { Spot = At(x, side * (6.2f + U(h, 120 + k) * 2.2f), platform), Yaw = inst.YawDeg + (side > 0 ? 180f : 0f) + U(h, 140 + k) * 60f - 30f, Offset = U(h, 160 + k) * 4f }, 200 + k, "station:platform");
            }
            for (int k = 0; k < 8; k++)
            {   // up the stairs from the footpath and along the platform, and back the same way
                float x = (k % 2 == 0 ? 1f : -1f) * stair + U(h, 220 + k) * 1.6f - 0.8f, on = -Math.Sign(x) * (4f + U(h, 240 + k) * (stair - 6f)), z = 6.4f + U(h, 260 + k) * 0.8f;
                var path = new[] { At(x + (U(h, 280 + k) - 0.5f) * 14f, 21.5f, 3f), At(x, 18.2f, street), At(x, 17.5f, street), At(x, 11f, landing), At(x, 8.8f, landing), At(x, 7.0f, platform), At(x, z, platform), At(on, z, platform) };
                Add(CrowdAgent.Walker(path, 0.9f + U(h, 300 + k) * 0.4f, U(h, 320 + k) * 160f), 340 + k, "station:walk");
            }
        }

        static bool Has(PropDef d, string tag) => d.tags != null && Array.IndexOf(d.tags, tag) >= 0;

        static void Dress(CrowdAgent a, int h, string src)
        {
            a.Design = (int)(U(h, 11) * PeopleKit.Designs.Length) % PeopleKit.Designs.Length; a.Colourway = (int)(U(h, 12) * 3f) % 3; a.Skin = (int)(U(h, 13) * PeopleKit.SkinCount) % PeopleKit.SkinCount;
            a.Rank = U(h, 14); a.Source = src; if (a.Walks && !a.Once && a.Pause <= 0f) a.Pause = 1.6f + U(h, 15) * 3.4f;
        }

        static float U(int h, int k) => Mathx.Hash01(h, k, 97);
        static int HI(int a, int b, int c) => (int)(Mathx.Hash01(a, b, c) * 16777216f) ^ (a * 31);
        static int Hash(int seed, string id, float x, float z) { unchecked { int h = seed * 486187739; foreach (char c in id) h = h * 31 + c; return HI(h, (int)Math.Round(x * 10f), (int)Math.Round(z * 10f)); } }

        /// <summary>The paved half width (carriageway and shoulders) at s as built: near a change of road class the cross-section is scaled to meet its neighbour edge to edge.</summary>
        static float PavedHalf(RoadCorridor c, float s) { int i = c.RunIndexAt(s); return c.Runs[i].Section.PavedHalfWidth * c.ScaleAt(i, s); }

        /// <summary>The prop is one of a site plate's own props (a terminal's shelter, a yard's kiosk).</summary>
        public static bool OnPlate(RouteModel m, PropInstance inst) { if (inst.Origin == null) return false; foreach (var p in m.Sites) if (inst.Origin.StartsWith(p.Spec.id + "/", StringComparison.Ordinal)) return true; return false; }

        /// <summary>Whether a place beside a road (at `s`, `lat` of its centre) is on the rounded, paved corner of a junction.</summary>
        static bool OnCorner(RoadCorridor c, float s, float lat, float margin)
        {
            foreach (var f in c.Fillets)
            {
                if (f.Side * lat <= 0f) continue; float r = f.Radius, u = Math.Abs(s - f.S) - f.HalfMouth, w = Math.Abs(lat) - c.HalfPavedAt(f.S); if (u < -0.5f || u > r || w < -0.5f || w > r) continue; float a = r - u, b = r - w; if (a * a + b * b >= (r - margin) * (r - margin)) return true;
            }
            return false;
        }

        /// <summary>True when (x, z) is clear of every carriageway and shoulder (plus `margin`), every roundabout island and (unless `plates` is false) every site plate.</summary>
        public static bool OffRoad(RouteModel m, float x, float z, float margin, bool plates = true)
        {
            foreach (var c in m.CorridorsNear(x, z))
            {
                if (!c.Spline.Nearest(x, z, c.MaxFormationHalf + 2f, out float s, out float lat, out _)) continue;
                if (Math.Abs(lat) <= PavedHalf(c, s) + margin || OnCorner(c, s, lat, margin)) return false;
            }
            foreach (var isl in m.Islands) if (isl.Contains(x, z, margin)) return false;
            if (plates) foreach (var p in m.Sites) if (p.Contains(x, z, margin)) return false;
            return true;
        }

        // ------------------------------------------------------------------------------------------------ walkways
        public sealed class Stretch
        {
            public string Corridor; public int Side, Key, Walkers; public float S0, S1;
            internal RoadCorridor C; internal float[] Lat;     // lateral of the walkway centre at each 2 m sample from S0
            public float Length => S1 - S0;
            /// <summary>Points every `step` metres along the walkway centre between a0 and a1 (metres from S0), at the walkway's surface.</summary>
            public V3[] Slice(float a0, float a1, float step, float aside = 0f)
            {
                var pts = new List<V3>();
                for (float a = a0; ; a += step)
                {
                    float s = S0 + Math.Min(a, a1); C.Spline.FrameAt(s, out var p, out _, out var right);
                    float lat = WalkwayLat(C, s, Side); if (aside != 0f) lat += Side * aside * Math.Max(0f, C.SectionAt(s).Spec.sidewalkWidth * 0.5f - 0.45f);
                    pts.Add(new V3(p.X + right.X * lat, C.SurfaceY(s, lat), p.Z + right.Z * lat));
                    if (a >= a1) break;
                }
                return pts.ToArray();
            }
        }

        static readonly ConditionalWeakTable<RouteModel, List<Stretch>> _stretches = new ConditionalWeakTable<RouteModel, List<Stretch>>();

        /// <summary>The walkable stretches of every walkway of the route: the centre of the paved walkway beyond the kerb, broken wherever it would cross another road, a plate or an island.</summary>
        public static List<Stretch> Stretches(RouteModel m) => _stretches.GetValue(m, Build);

        static List<Stretch> Build(RouteModel m)
        {
            var res = new List<Stretch>();
            foreach (var c in m.AllCorridors)
                foreach (int side in new[] { -1, 1 })
                {
                    var ring = m.Rings.FirstOrDefault(q => q.Id == c.Id);      // nobody walks round the island in the middle of a roundabout
                    float L = c.Spline.Length; var lats = new List<float>(); float start = -1f;
                    void Close(float s1)
                    {
                        if (start >= 0f && s1 - start >= 20f)
                        {
                            int key = 0; unchecked { foreach (char ch in (c.Id ?? "main")) key = key * 31 + ch; key = key * 7 + side; }     // stable across runs (string.GetHashCode is not)
                            var st = new Stretch { Corridor = c.Id ?? "main", Side = side, S0 = start, S1 = s1, C = c, Lat = lats.ToArray(), Key = key };
                            st.Walkers = Math.Max(1, (int)Math.Round(st.Length / 100f * m.Spec.walkwayPeople)); res.Add(st);
                        }
                        start = -1f; lats = new List<float>();
                    }
                    for (float s = 1f; s <= L - 1f; s += 2f)
                    {
                        var sec = c.SectionAt(s); var sp = sec.Spec; bool ok = sp.sidewalkWidth >= 0.8f && sp.kerbHeight > 0.001f && !c.InBridge(s, out _);
                        float lat = 0f;
                        if (ok)
                        {
                            lat = WalkwayLat(c, s, side);
                            c.Spline.FrameAt(s, out var p, out _, out var right); float x = p.X + right.X * lat, z = p.Z + right.Z * lat;
                            ok = (ring == null || Math.Sqrt((x - ring.Cx) * (x - ring.Cx) + (z - ring.Cz) * (z - ring.Cz)) > ring.CentreRadius) && OffOtherRoads(m, c, x, z, m.Spec.walkwayPeople > 2f ? Math.Max(1f, sp.sidewalkWidth * 0.5f - 0.1f) : 1f);      // where walkers use the whole width (Aside), the edge of the walkway keeps clear too, not only its middle
                        }
                        if (ok) { if (start < 0f) start = s; lats.Add(lat); } else Close(s - 2f);
                    }
                    Close(1f + 2f * (float)Math.Floor((L - 2f) / 2f));      // the last place that was looked at: the metre or two after it may already be the next road
                }
            return res;
        }

        /// <summary>The lateral of the walkway centre at s on a side (the cross-section's own scale applied, as the road is built).</summary>
        internal static float WalkwayLat(RoadCorridor c, float s, int side)
        {
            int i = c.RunIndexAt(s); var sec = c.Runs[i].Section; var sp = sec.Spec;
            return side * c.ScaleAt(i, s) * (sec.PavedHalfWidth + sp.drainWidth + RoadCrossSection.KerbFace + RoadCrossSection.KerbTopWidth + sp.sidewalkWidth * 0.5f);
        }

        static bool OffOtherRoads(RouteModel m, RoadCorridor own, float x, float z, float clear)
        {
            foreach (var c in m.CorridorsNear(x, z))
            {
                if (!c.Spline.Nearest(x, z, c.MaxFormationHalf + 2f, out float s, out float lat, out _)) continue; if (OnCorner(c, s, lat, 0.4f)) return false;      // the corner of a junction, its own road's too
                if (!ReferenceEquals(c, own) && Math.Abs(lat) <= PavedHalf(c, s) + clear) return false;
            }
            foreach (var isl in m.Islands) if (isl.Contains(x, z, clear)) return false;
            foreach (var p in m.Sites) if (p.Contains(x, z, clear)) return false;
            return true;
        }

        // ------------------------------------------------------------------------------------------------ selection and the bus
        /// <summary>The people to draw: those out at this density, at most `cap`, nearest to `eye` within `maxDist`, nearest first. Where a crowd is larger than the budget, `lookX`, `lookZ` (which way the eye
        /// looks; none = all round) keeps it for the people in front: those behind are left out first, but for the ones within 12 m.</summary>
        public static List<(CrowdAgent agent, V3 pos, float yaw, int frame, float dist)> Visible(IEnumerable<CrowdAgent> agents, double t, V3 eye, float maxDist, int cap, float density, float lookX = 0f, float lookZ = 0f)
        {
            var all = new List<(CrowdAgent, V3, float, int, float)>();
            foreach (var a in agents)
            {
                if (a.Rank >= density && !a.Once) continue;
                var an = a.Anchor; float ax = an.X - eye.X, az = an.Z - eye.Z, far = maxDist + a.Length; if (ax * ax + az * az > far * far) continue;      // a whole district's people are asked every frame: most are out of reach
                if (!a.At(t, out var p, out float yaw, out int frame)) continue;
                float dx = p.X - eye.X, dz = p.Z - eye.Z, dd = (float)Math.Sqrt(dx * dx + dz * dz); if (dd > maxDist) continue;
                all.Add((a, p, yaw, frame, dd));
            }
            if (all.Count > cap && (lookX != 0f || lookZ != 0f))
            {
                float Out((CrowdAgent, V3, float, int, float) v) => v.Item5 > 12f && (v.Item2.X - eye.X) * lookX + (v.Item2.Z - eye.Z) * lookZ < 0f ? v.Item5 + maxDist : v.Item5;
                all.Sort((x, y) => Out(x).CompareTo(Out(y))); all.RemoveRange(cap, all.Count - cap);
            }
            all.Sort((x, y) => x.Item5.CompareTo(y.Item5));
            if (all.Count > cap) all.RemoveRange(cap, all.Count - cap);
            return all;
        }

        /// <summary>
        /// The bus fills up (and empties) before your eyes: `boarded` people walk from where they waited beside the stop to the door, one after the other, and disappear into the bus; `alighted` people
        /// step out of the door and walk away. The numbers are the server's (serve_stop); at most 12 of each are drawn. `kerb` is the direction from the bus towards the kerb (unit, horizontal).
        /// </summary>
        public static List<CrowdAgent> BusStop(V3 door, V3 kerb, V3 along, int boarded, int alighted, double t0, int seed, Func<float, float, float> groundY = null)
        {
            var res = new List<CrowdAgent>();
            V3 G(V3 p) => groundY == null ? p : new V3(p.X, groundY(p.X, p.Z), p.Z);                 // the kerb and the walkway are higher than the carriageway the bus stands on
            int nb = Math.Min(12, Math.Max(0, boarded)), na = Math.Min(12, Math.Max(0, alighted));
            for (int k = 0; k < na; k++)
            {   // first off, then on
                int h = HI(seed, k, 3); float side = (U(h, 1) - 0.5f) * 6f;
                var p0 = door; var p1 = G(door + kerb * 1.6f + along * (side * 0.2f)); var p2 = G(door + kerb * (3.5f + U(h, 2) * 2f) + along * side);
                var a = CrowdAgent.Walker(new[] { p0, p1, p2 }, 1.2f, 0f); a.Once = true; a.T0 = t0 + 0.7 * k; a.Lead = 0f; Dress(a, h, "bus:alight"); res.Add(a);
            }
            double t1 = t0 + 0.7 * na + 0.5;
            for (int k = 0; k < nb; k++)
            {
                int h = HI(seed, k, 5); float off = (k % 6 - 2.5f) * 0.9f, row = 2.6f + (k / 6) * 0.9f;
                var q = G(door + kerb * row + along * (off - 2.0f)); var near = G(door + kerb * 1.2f);
                var a = CrowdAgent.Walker(new[] { q, near, door }, 1.25f, 0f); a.Once = true; a.T0 = t1 + 0.65 * k; a.Lead = 30f; Dress(a, h, "bus:board"); res.Add(a);
            }
            return res;
        }

        /// <summary>
        /// A danfo's passengers. Those who wait stand beside the road from the moment the driver has seen them until it stands there (DanfoStands).
        /// `toKerb`: metres from the door to where they wait.
        /// </summary>
        public static List<CrowdAgent> DanfoWaiting(V3 door, V3 along, float toKerb, int on, int seed, Func<float, float, float> groundY = null)
        {
            var res = new List<CrowdAgent>(); var kerb = new V3(along.Z, 0f, -along.X); V3 G(V3 p) => groundY == null ? p : new V3(p.X, groundY(p.X, p.Z), p.Z);
            for (int k = 0; k < on; k++)
            {
                int h = HI(seed, k, 5); float off = (k - (on - 1) * 0.5f) * 0.95f + (U(h, 6) - 0.5f) * 0.3f, row = toKerb + 0.5f + U(h, 7) * 0.6f; var a = CrowdAgent.Walker(new[] { G(door + kerb * row + along * off), G(door + kerb * 0.9f + along * (off * 0.2f)), door }, 1.35f, 0f);
                a.Once = true; a.T0 = 1e15; a.Lead = 1e16f; Dress(a, h, "danfo:board"); res.Add(a);
            }
            return res;
        }
        /// <summary>The danfo stands: first off, then on. The waiting people of `waiting` get their moment, and those who get out are added to it.</summary>
        public static void DanfoStands(List<CrowdAgent> waiting, V3 door, V3 along, float toKerb, int off, double t0, int seed, Func<float, float, float> groundY = null)
        {
            var kerb = new V3(along.Z, 0f, -along.X); V3 G(V3 p) => groundY == null ? p : new V3(p.X, groundY(p.X, p.Z), p.Z); double t = t0 + 0.7 * off + (off > 0 ? 0.3 : 0.0);
            for (int k = 0; k < waiting.Count; k++) { var a = waiting[k]; var from = a.Path[0]; var b = CrowdAgent.Walker(new[] { from, G(door + kerb * 0.9f), door }, 1.35f, 0f); a.Path = b.Path; a.Along = b.Along; a.T0 = t + 0.65 * k; a.Lead = 1e9f; }
            for (int k = 0; k < off; k++)
            {
                int h = HI(seed, k, 3); float side = (U(h, 1) < 0.5f ? -1f : 1f) * (4f + U(h, 2) * 6f); var a = CrowdAgent.Walker(new[] { door, G(door + kerb * 1.0f), G(door + kerb * (toKerb + 0.7f) + along * (side * 0.25f)), G(door + kerb * (toKerb + 1.0f) + along * side) }, 1.25f, 0f);
                a.Once = true; a.T0 = t0 + 0.7 * k; a.Lead = 0f; Dress(a, h, "danfo:alight"); waiting.Add(a);
            }
        }

        /// <summary>
        /// The danfo's conductor: out before anybody else, beside the door while they get out and in, and back in after the last one. `people` are the stop's passengers with their times (DanfoStands). The same man at every stop of one
        /// danfo (`danfo` is its number). Two walks of one person: the second one shows him standing until it is his turn.
        /// </summary>
        public static CrowdAgent[] Conductor(IEnumerable<CrowdAgent> people, V3 door, V3 along, double t0, int danfo, Func<float, float, float> groundY = null)
        {
            var kerb = new V3(along.Z, 0f, -along.X); var spot = door + kerb * 0.85f + along * -1.05f; if (groundY != null) spot = new V3(spot.X, groundY(spot.X, spot.Z), spot.Z);
            CrowdAgent Man(V3 a, V3 b) { var m = CrowdAgent.Walker(new[] { a, b }, 1.7f, 0f); m.Once = true; Dress(m, HI(danfo, 9, 5), "danfo:conductor"); m.Design = 2; m.Rank = 0f; return m; }
            var outside = Man(door, spot); outside.T0 = t0 - 0.2; outside.Lead = 0f; double there = outside.T0 + outside.Length / outside.Speed; var back = Man(spot, door); double last = there; foreach (var p in people) last = Math.Max(last, p.Source == "danfo:board" ? p.T0 + p.Length / p.Speed - 0.35 : p.T0 + 0.9); back.T0 = Math.Max(there + 0.8, last);      // those who got out only have to be clear of the door
            back.Lead = (float)(back.T0 - there); return new[] { outside, back };
        }

        /// <summary>When the last of a bus stop's walkers is done (the animation's end).</summary>
        public static double EndOf(IEnumerable<CrowdAgent> agents) => agents.Where(a => a.Once).Select(a => a.T0 + a.Length / a.Speed).DefaultIfEmpty(0.0).Max();
    }
}
