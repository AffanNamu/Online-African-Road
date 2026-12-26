using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>What a body behind the head of a long truck is for. The order is what goes over the network (TrailerNet): only ever add at the end.</summary>
    public enum TrailerKind { None = 0, Container = 1, Tank = 2, LongBoard = 3, OpenBody = 4 }

    /// <summary>One body: its file (tools/blender/vehicle_kit/trailer.py), its weights and what can lie on it.</summary>
    public sealed class TrailerSpec
    {
        public string Id, Name; public TrailerKind Kind; public float TareKg, MaxLoadKg;
        /// <summary>The loads the file knows (nodes "load_&lt;name&gt;"), and what a full one weighs. A tank has one that nobody sees.</summary>
        public string[] Loads; public float[] FullKg;
        public float SuspensionHz = 1.55f, SuspensionTravelM = 0.22f, Grip = 1.5f, SideGrip = 1.9f;
        public float FullOf(string load) { for (int i = 0; i < Loads.Length; i++) if (Loads[i] == load) return FullKg[i]; return 0f; }
    }

    /// <summary>The four bodies, and which one a cargo asks for.</summary>
    public static class TrailerCatalog
    {
        static readonly TrailerSpec[] _all =
        {
            new TrailerSpec { Id = "trailer_box_01", Name = "Container", Kind = TrailerKind.Container, TareKg = 6200, MaxLoadKg = 30000, Loads = new[] { "box" }, FullKg = new[] { 21000f } },
            new TrailerSpec { Id = "trailer_tank_01", Name = "Fuel tank", Kind = TrailerKind.Tank, TareKg = 7800, MaxLoadKg = 36000, Loads = new[] { "fuel" }, FullKg = new[] { 33000f }, SuspensionHz = 1.65f },
            new TrailerSpec { Id = "trailer_flat_01", Name = "Long board", Kind = TrailerKind.LongBoard, TareKg = 6800, MaxLoadKg = 32000, Loads = new[] { "cement", "pipes", "container" }, FullKg = new[] { 27000f, 18000f, 24000f } },
            new TrailerSpec { Id = "trailer_open_01", Name = "Open body", Kind = TrailerKind.OpenBody, TareKg = 8200, MaxLoadKg = 30000, Loads = new[] { "sacks" }, FullKg = new[] { 24000f } },
        };
        public static IReadOnlyList<TrailerSpec> All => _all;
        public static TrailerSpec Find(string id) { foreach (var t in _all) if (t.Id == id) return t; return null; }
        public static TrailerSpec Of(TrailerKind k) { foreach (var t in _all) if (t.Kind == k) return t; return null; }

        /// <summary>
        /// The body a job needs and the load that shows on it, from the cargo's name on the job board (supabase cargo_types.name) and its picture key. A cargo nobody has heard of travels in a container.
        /// </summary>
        public static TrailerSpec ForCargo(string cargo, string imageKey, out string load)
        {
            string c = (cargo ?? "").ToLowerInvariant(), k = (imageKey ?? "").ToLowerInvariant(); bool Is(params string[] words) { foreach (var w in words) if (c.Contains(w)) return true; return false; }
            TrailerKind kind; load = null;
            if (Is("drum")) kind = TrailerKind.OpenBody;                                              // drums on pallets are not a tank's business
            else if (Is("diesel", "petrol", "fuel", "gas")) kind = TrailerKind.Tank;
            else if (Is("pipe", "steel", "timber")) { kind = TrailerKind.LongBoard; load = "pipes"; }
            else if (Is("cement", "block", "building")) { kind = TrailerKind.LongBoard; load = "cement"; }
            else if (Is("produce", "agricultur", "grain", "yam", "onion", "food", "cattle", "farm")) kind = TrailerKind.OpenBody;
            else if (k == "tanker") kind = TrailerKind.Tank; else if (k == "food") kind = TrailerKind.OpenBody; else if (k == "pipes") { kind = TrailerKind.LongBoard; load = "pipes"; } else if (k == "cement") { kind = TrailerKind.LongBoard; load = "cement"; }
            else kind = TrailerKind.Container;                                                        // electronics, containers, furniture, textiles
            var t = Of(kind); if (load == null) load = t.Loads[0]; return t;
        }

        /// <summary>How much the load weighs in the driving: the job's own figure once jobs are written for long trucks (5 tonnes and more), a full load of its kind until then.</summary>
        public static float LoadKg(TrailerSpec t, string load, float jobKg) => string.IsNullOrEmpty(load) ? 0f : jobKg >= 5000f ? Math.Min(jobKg, t.MaxLoadKg) : t.FullOf(load);
    }

    /// <summary>Where the head stands to a parked body, seen from the head: what the driver is told while reversing, and whether the pin is in the jaw.</summary>
    public struct CouplingState
    {
        /// <summary>Metres the head still has to go back (negative: too far), metres the pin lies to the driver's right, degrees the body is turned against the head.</summary>
        public float Back, Side, AngleDeg; public bool Ready, Near;
        public string Hint;
    }

    public static class Coupling
    {
        public const float NearM = 16f, MaxSideM = 0.45f, MaxBackM = 0.75f, MaxAngleDeg = 40f, MaxKmh = 6f;

        /// <summary>Plate and pin on the ground plane, headings in degrees (0 = +z, 90 = +x), as the engine has them.</summary>
        public static CouplingState Measure(float plateX, float plateZ, float headYaw, float pinX, float pinZ, float bodyYaw)
        {
            double a = headYaw * Math.PI / 180.0; float fx = (float)Math.Sin(a), fz = (float)Math.Cos(a), dx = pinX - plateX, dz = pinZ - plateZ;
            var s = new CouplingState { Back = -(dx * fx + dz * fz), Side = dx * fz - dz * fx, AngleDeg = Angles.Delta(headYaw, bodyYaw) };
            s.Near = s.Back > -2.5f && s.Back < NearM && Math.Abs(s.Side) < 6f && Math.Abs(s.AngleDeg) < 75f;
            s.Ready = Math.Abs(s.Back) <= MaxBackM && Math.Abs(s.Side) <= MaxSideM && Math.Abs(s.AngleDeg) <= MaxAngleDeg;
            s.Hint = Say(s); return s;
        }

        static string Say(CouplingState s)
        {
            if (!s.Near) return "";
            if (s.Ready) return "Stop and connect";
            if (Math.Abs(s.AngleDeg) > MaxAngleDeg) return "Drive forward and straighten up";
            if (s.Back < -MaxBackM) return "Too far back, go forward a little";
            string side = Math.Abs(s.Side) <= MaxSideM * 0.6f ? "straight" : s.Side > 0f ? "more to the right" : "more to the left";
            return (s.Back > 0f ? "Reverse " + Math.Max(0f, s.Back).ToString(s.Back < 3f ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + " m, " : "Reverse slowly, ") + side;
        }
    }

    /// <summary>Where a body can stand waiting beside a road: along the right-hand edge, on a straight and fairly level piece, its nose the way the traffic goes so that a head can pull in front and reverse up to it.</summary>
    public static class TrailerSpots
    {
        public struct Spot { public float X, Y, Z, YawDeg; public bool Found; }
        /// <summary>The room a body and a head in front of it take along the road (from the pin): behind it, and ahead of it.</summary>
        public const float Behind = 13f, Ahead = 14f;

        /// <summary>The place for the pin nearest to (x, z) on the road that passes there. `yawHint` (degrees, NaN for none) picks the side whose traffic goes that way.</summary>
        public static Spot Beside(RouteModel m, float x, float z, float yawHint = float.NaN, float shift = 0f)
        {
            var none = default(Spot); if (m == null) return none; RoadCorridor best = null; float bestD = 200f, at = 0f;
            foreach (var c in m.AllCorridors) { if (c.IsRing || c.Length < Behind + Ahead + 6f) continue; if (c.Spline.Nearest(x, z, 200f, out float s, out float lat, out float d) && d < bestD) { bestD = d; best = c; at = s; } }
            if (best == null) return none; best.Spline.FrameAt(Clamp(at, 1f, best.Length - 1f), out _, out var fwd, out _); float roadYaw = (float)(Math.Atan2(fwd.X, fwd.Z) * 180.0 / Math.PI); int dir = !float.IsNaN(yawHint) && Math.Abs(Angles.Delta(roadYaw, yawHint)) > 90f ? -1 : 1; at += shift * dir;
            foreach (float off in new[] { 0f, 8f, -8f, 16f, -16f, 24f, -24f, 32f, -32f, 45f, -45f, 60f, -60f })
            {
                float s = at + off * dir, s0 = s - Behind * dir, s1 = s + Ahead * dir; if (Math.Min(s0, s1) < 2f || Math.Max(s0, s1) > best.Length - 2f) continue;
                best.Spline.FrameAt(s0, out var p0, out var f0, out _); best.Spline.FrameAt(s1, out var p1, out var f1, out _); if (f0.X * f1.X + f0.Z * f1.Z < 0.9945f || Math.Abs(p1.Y - p0.Y) > 1.6f || best.InBridge(s, out _)) continue;      // straight within 6 degrees, no steeper than 6 in 100
                best.Spline.FrameAt(s, out var p, out var f, out _); float n = (float)Math.Sqrt(f.X * f.X + f.Z * f.Z), dx = f.X / n * dir, dz = f.Z / n * dir, lat = Math.Max(1.6f, best.HalfPavedAt(s) - 1.5f);
                return new Spot { X = p.X + dz * lat, Y = best.SurfaceY(s, lat * dir), Z = p.Z - dx * lat, YawDeg = (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI), Found = true };
            }
            return none;
        }
        static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
    }

    /// <summary>How far a long truck may turn its front wheels: at a walk to the stops, at speed only as far as the load stays upright and the body follows.</summary>
    public static class LongSteer
    {
        /// <summary>Sideways pull the driver allows, m/s2: alone, with an empty body, with a full one.</summary>
        public const float Alone = 4.2f, Empty = 3.2f, Full = 2.4f;
        public static float LimitDeg(float kmh, float wheelbase, float pull) { float v = Math.Abs(kmh) / 3.6f; if (!(v > 1.2f)) return 90f; return Math.Max(2.5f, (float)(Math.Atan(wheelbase * pull / (v * v)) * 180.0 / Math.PI)); }
        public static float Pull(bool body, float loadShare) => !body ? Alone : Empty + (Full - Empty) * Math.Max(0f, Math.Min(1f, loadShare));
    }

    public static class Angles
    {
        /// <summary>From a to b the short way, -180 to 180.</summary>
        public static float Delta(float a, float b) { float d = (b - a) % 360f; if (d > 180f) d -= 360f; if (d < -180f) d += 360f; return d; }
    }

    /// <summary>
    /// How a body follows a head when only the head is known (other players' trucks, and the first moment after a jump): the axles of the body roll and do not slip, so the body turns towards the pin at a rate given by
    /// the pin's own movement across it. `Length` is the distance from the pin to the middle axle.
    /// </summary>
    public static class FollowBody
    {
        public const float Length = 8.2f;
        /// <summary>The body's heading after the pin moved by (dx, dz) metres.</summary>
        public static float Yaw(float bodyYaw, float dx, float dz, float length = Length)
        {
            double a = bodyYaw * Math.PI / 180.0; double fx = Math.Sin(a), fz = Math.Cos(a), across = dx * fz - dz * fx; double along = dx * fx + dz * fz;
            // exact for a straight step of the pin: the axle stays on its line and the body points from it to the pin
            return (float)(bodyYaw + Math.Atan2(across, length + along) * 180.0 / Math.PI);
        }
    }

    /// <summary>What other players need to draw the body behind a head: which one, its load, whether the legs are down, and how far it is turned (3 bytes beside the vehicle's own state).</summary>
    public static class TrailerNet
    {
        /// <summary>Bits 0 to 2 the kind, 3 and 4 the load (0 none, 1 the first, 2 the second), bit 5 the legs are down.</summary>
        public static byte Pack(TrailerKind kind, int load, bool legsDown) => (byte)(((int)kind & 7) | (Math.Max(0, Math.Min(3, load)) << 3) | (legsDown ? 32 : 0));
        public static TrailerKind KindOf(byte b) { int k = b & 7; return k <= (int)TrailerKind.OpenBody ? (TrailerKind)k : TrailerKind.None; }
        public static string LoadOf(byte b) { var t = TrailerCatalog.Of(KindOf(b)); int l = (b >> 3) & 3; return t == null || l == 0 || l > t.Loads.Length ? null : t.Loads[l - 1]; }
        public static bool LegsDown(byte b) => (b & 32) != 0;
        /// <summary>The bend at the pin, -110 to 110 degrees, in steps of about 0.9 degrees; garbage reads as straight.</summary>
        public static sbyte PackAngle(float deg) => float.IsNaN(deg) ? (sbyte)0 : (sbyte)Math.Round(Math.Max(-110f, Math.Min(110f, deg)) / 110f * 127f);
        public static float AngleOf(sbyte b) => Math.Max(-110f, b / 127f * 110f);
        public static int LoadIndex(TrailerSpec t, string load) { if (t == null || string.IsNullOrEmpty(load)) return 0; for (int i = 0; i < t.Loads.Length; i++) if (t.Loads[i] == load) return i + 1; return 0; }
    }

    /// <summary>How much further out each camera view stands with a body behind the head (metres, added to the profile; the look point moves back too). Views inside the cab stay.</summary>
    public static class TowedView
    {
        public struct Extra { public float X, Y, Z, LookY, LookZ, Floor; }
        public static Extra For(CameraView v)
        {
            switch (v)
            {
                case CameraView.RearChase: return new Extra { Y = 2.6f, Z = -10.5f, LookY = 0.9f, LookZ = -3.5f, Floor = 9f };
                case CameraView.FarChase: return new Extra { Y = 3.0f, Z = -12f, LookZ = -5f, Floor = 12f };
                case CameraView.Left: return new Extra { X = -7.5f, Y = 1.4f, Z = -4.6f, LookZ = -5.0f, Floor = 4f };
                case CameraView.Right: return new Extra { X = 7.5f, Y = 1.4f, Z = -4.6f, LookZ = -5.0f, Floor = 4f };
                case CameraView.Overhead: return new Extra { Y = 9f, Z = -4f, LookZ = -9f };
                default: return default;
            }
        }
        /// <summary>While the driver reverses up to a body the chase camera stands beside the cab and looks back over the coupling plate: the eyes a driver gets from the mirrors and the boy at the back.</summary>
        public const float CoupleX = -3.4f, CoupleY = 4.3f, CoupleZ = 2.2f, CoupleLookY = 1.1f;
    }
}
