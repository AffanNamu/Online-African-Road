using System;

namespace ARO.NetCore
{
    /// <summary>A car, or the body behind it, as a crash sees it: a box on the road, from above, with its weight, its speed and its turning. Metres, seconds, degrees for Yaw, radians a second for Turn (both clockwise, as Unity's yaw).</summary>
    public struct Slab
    {
        public float X, Z, Yaw, HalfW, HalfL, Vx, Vz, Turn, Kg;
        /// <summary>The centre of mass lies in the middle of the box. How hard it is to turn, kg m².</summary>
        public float Inertia => Kg * (4f * HalfW * HalfW + 4f * HalfL * HalfL) / 12f;
        public Footprint Ground => new Footprint(X, Z, Yaw, HalfW, HalfL);
        /// <summary>A push at a place: it moves the box and turns it.</summary>
        public void Push(float px, float pz, float jx, float jz) { Vx += jx / Kg; Vz += jz / Kg; Turn += ((pz - Z) * jx - (px - X) * jz) / Inertia; }
        public void At(float px, float pz, out float vx, out float vz) { vx = Vx + Turn * (pz - Z); vz = Vz - Turn * (px - X); }
    }

    /// <summary>Where and how two boxes meet within the next step: the line from the first to the second, the place, the free way left (below zero: how deep they stand in each other).</summary>
    public struct Meeting { public float Nx, Nz, Px, Pz, Gap; }

    /// <summary>
    /// The crash of two cars that belong to two players, worked out by the game itself. The physics engine was tried first (browser tests of 2026-12-27): its cars are made of a low box and a roof box, a fast car was deep in the
    /// other one before the engine answered, and was then pushed down, up or through instead of back. Here a car is one box on the road, the meeting is found BEFORE it happens (the way of the next step is looked at, however fast
    /// they are), and the push is what two bodies of these weights do to each other. Nobody can climb, dive under a trailer or be thrown. Pure, so the tests can play a whole crash between two games with slow internet.
    /// </summary>
    public static class CarCrash
    {
        /// <summary>How much metal bounces, how much it rubs, and how fast two cars that stand in each other slide apart (m/s).</summary>
        public const float Bounce = 0.12f, Rub = 0.3f, ApartMs = 2f, MostTurn = 2.6f;
        const float Slop = 0.02f;

        static void Axes(in Slab s, out float fx, out float fz) { double t = s.Yaw * Math.PI / 180.0; fx = (float)Math.Sin(t); fz = (float)Math.Cos(t); }
        static float Reach(in Slab s, float nx, float nz) { Axes(s, out float fx, out float fz); return Math.Abs(nx * fx + nz * fz) * s.HalfL + Math.Abs(nx * fz - nz * fx) * s.HalfW; }

        /// <summary>Do the two meet within `dt`, moving as they move? The line of the meeting is the side that is reached last on the way in; for two that already stand in each other, the shortest way out.</summary>
        public static bool Meet(in Slab a, in Slab b, float dt, out Meeting m)
        {
            m = default; float dx = b.X - a.X, dz = b.Z - a.Z, vx = b.Vx - a.Vx, vz = b.Vz - a.Vz, enter = float.MinValue, leave = float.MaxValue, best = float.MinValue; bool apart = false; Axes(a, out float ax, out float az); Axes(b, out float bx, out float bz); float ex = 0f, ez = 0f, eg = 0f, ox = 0f, oz = 0f;
            for (int i = 0; i < 4; i++)
            {
                float nx = i == 0 ? ax : i == 1 ? az : i == 2 ? bx : bz, nz = i == 0 ? az : i == 1 ? -ax : i == 2 ? bz : -bx, d = dx * nx + dz * nz; if (d < 0f) { nx = -nx; nz = -nz; d = -d; }
                float r = Reach(a, nx, nz) + Reach(b, nx, nz), gap = d - r, v = vx * nx + vz * nz;                       // v below zero: they come together along this line
                if (gap > best) { best = gap; ox = nx; oz = nz; }
                if (gap > 0f)
                {
                    apart = true; if (v >= -1e-5f) return false; float t = gap / -v; if (t > dt) return false; if (t > enter) { enter = t; ex = nx; ez = nz; eg = gap; }
                    leave = Math.Min(leave, (d + r) / -v);
                }
                else if (Math.Abs(v) > 1e-5f) leave = Math.Min(leave, v < 0f ? (d + r) / -v : -gap / v);                 // when they are past each other again
            }
            if (apart) { if (enter > leave) return false; m.Nx = ex; m.Nz = ez; m.Gap = eg; } else { m.Nx = ox; m.Nz = oz; m.Gap = best; }
            // the place: the middle of the stretch over which their two edges face each other
            float ux = m.Nz, uz = -m.Nx; Edge(a, m.Nx, m.Nz, ux, uz, out float a0, out float a1); Edge(b, -m.Nx, -m.Nz, ux, uz, out float b0, out float b1); float lo = Math.Max(a0, b0), hi = Math.Min(a1, b1), u = lo <= hi ? (lo + hi) * 0.5f : (a1 < b0 ? (a1 + b0) * 0.5f : (b1 + a0) * 0.5f);
            float along = a.X * m.Nx + a.Z * m.Nz + Reach(a, m.Nx, m.Nz) + m.Gap * 0.5f; m.Px = m.Nx * along + ux * u; m.Pz = m.Nz * along + uz * u; return true;
        }

        /// <summary>From where to where (along u) the edge of a box that looks towards n reaches: a whole side when it faces n, one corner when it stands askew, and in between something in between, so that the push does not jump from one corner to the other.</summary>
        static void Edge(in Slab s, float nx, float nz, float ux, float uz, out float from, out float to)
        {
            Axes(s, out float fx, out float fz); float top = Reach(s, nx, nz), sum0 = float.MaxValue, sum1 = float.MinValue, c = s.X * ux + s.Z * uz, cx = 0f, w = 0f;
            for (int i = 0; i < 4; i++)
            {
                float l = (i & 1) == 0 ? s.HalfL : -s.HalfL, k = i < 2 ? s.HalfW : -s.HalfW, x = fx * l + fz * k, z = fz * l - fx * k, below = top - (x * nx + z * nz); if (below > 0.25f) continue;
                float at = x * ux + z * uz, weight = 1f - below / 0.25f; cx += at * weight; w += weight; if (at < sum0) sum0 = at; if (at > sum1) sum1 = at;
            }
            float mid = cx / Math.Max(1e-6f, w), side = w > 1f ? w - 1f : 0f; from = c + mid + (sum0 - mid) * side; to = c + mid + (sum1 - mid) * side;
        }

        /// <summary>Pushes both so that they do not come closer than touching in the next `dt`. `pull` is the part of b's speed that only leads it back to its place: it does not rub. Returns the push along the line in N s (0: none was needed).</summary>
        public static float Solve(ref Slab a, ref Slab b, in Meeting m, float dt, float pullX = 0f, float pullZ = 0f)
        {
            a.At(m.Px, m.Pz, out float avx, out float avz); b.At(m.Px, m.Pz, out float bvx, out float bvz); float rx = avx - bvx, rz = avz - bvz, closing = rx * m.Nx + rz * m.Nz;
            float free = m.Gap > 0f ? m.Gap / dt : -Math.Min(ApartMs, Math.Max(0f, -m.Gap - Slop) * 0.2f / dt); if (closing <= free) return 0f;
            float ra = (m.Pz - a.Z) * m.Nx - (m.Px - a.X) * m.Nz, rb = (m.Pz - b.Z) * m.Nx - (m.Px - b.X) * m.Nz, k = 1f / a.Kg + 1f / b.Kg + ra * ra / a.Inertia + rb * rb / b.Inertia, back = closing > 1.5f ? closing * Bounce : 0f;
            float j = (closing - Math.Min(free, closing) + back) / k; if (m.Gap <= 0f || back > 0f) j = (closing + back - Math.Min(0f, free)) / k;
            a.Push(m.Px, m.Pz, -j * m.Nx, -j * m.Nz); b.Push(m.Px, m.Pz, j * m.Nx, j * m.Nz);
            // the sides rub
            float ux = m.Nz, uz = -m.Nx; a.At(m.Px, m.Pz, out avx, out avz); b.At(m.Px, m.Pz, out bvx, out bvz); float slip = (avx - bvx + pullX) * ux + (avz - bvz + pullZ) * uz, ta = (m.Pz - a.Z) * ux - (m.Px - a.X) * uz, tb = (m.Pz - b.Z) * ux - (m.Px - b.X) * uz, kt = 1f / a.Kg + 1f / b.Kg + ta * ta / a.Inertia + tb * tb / b.Inertia;
            float jt = Math.Max(-Rub * j, Math.Min(Rub * j, slip / kt)); a.Push(m.Px, m.Pz, -jt * ux, -jt * uz); b.Push(m.Px, m.Pz, jt * ux, jt * uz); a.Turn = Cap(a.Turn); b.Turn = Cap(b.Turn); return j;
        }
        static float Cap(float w) => Math.Max(-MostTurn, Math.Min(MostTurn, w));

        /// <summary>The damage of a hit in percent, from how much it changed the car's speed (m/s): the same figures as for a hit against a wall (VehicleController).</summary>
        public static float Damage(float dv) => Math.Max(0f, (dv - 3f) / 20f * 100f);
    }

    /// <summary>How another player's car is led to where its driver's game says it is: softly, and for a moment after a hit not at all (BumpPair.Follow). One step.</summary>
    public static class CarFollow
    {
        public const float Grip = 8f, Nudge = 1.5f, Pull = 7f, MostPullMs = 9f, JumpM = 12f, TurnPull = 9f, MostTurn = 6f;
        /// <summary>The way back to where a car should be is no speed of that car: along the line of a meeting (from mine to the other) it comes hardly faster than its driver's game says (a nudge, so that the two games agree again), or it would push with a strength that nobody drove.</summary>
        public static void Honest(ref Slab s, in CarMotion to, float nx, float nz) { float shown = -(s.Vx * nx + s.Vz * nz), real = Math.Max(0f, -(to.Vx * nx + to.Vz * nz)), more = shown - real - Nudge; if (more > 0f) { s.Vx += nx * more; s.Vz += nz * more; } }
        /// <summary>`s` is the car as it is shown, `to` where it should be now. `follow` 0 to 1.</summary>
        public static void Step(ref Slab s, in CarMotion to, float follow, float dt)
        {
            float ex = (to.X - s.X) * Pull, ez = (to.Z - s.Z) * Pull, e = (float)Math.Sqrt(ex * ex + ez * ez); if (e > MostPullMs) { ex *= MostPullMs / e; ez *= MostPullMs / e; }
            float share = follow * (1f - (float)Math.Exp(-25f * dt)); s.Vx += (to.Vx + ex - s.Vx) * share; s.Vz += (to.Vz + ez - s.Vz) * share; 
            if (follow < 1f)
            {
                double y = s.Yaw * Math.PI / 180.0; float fx = (float)Math.Sin(y), fz = (float)Math.Cos(y), ahead = s.Vx * fx + s.Vz * fz, aside = s.Vx * fz - s.Vz * fx, most = Grip * (1f - follow) * dt; ahead *= (float)Math.Exp(-(1f - follow) * 0.6f * dt); aside -= Math.Max(-most, Math.Min(most, aside));
                s.Vx = fx * ahead + fz * aside; s.Vz = fz * ahead - fx * aside;     // tyres hold a car that slides sideways, and let it roll on
            }
            float yaw = (float)Math.IEEERemainder(to.Yaw - s.Yaw, 360.0) * (float)(Math.PI / 180.0), want = Math.Max(-MostTurn, Math.Min(MostTurn, yaw * TurnPull + to.YawRate * (float)(Math.PI / 180.0))); s.Turn += (want - s.Turn) * share;
        }
    }
}
