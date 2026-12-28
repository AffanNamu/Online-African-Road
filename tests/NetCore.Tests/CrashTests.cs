using System;
using System.Collections.Generic;
using ARO.NetCore;
using Xunit;

public class CrashTests
{
    static Slab Car(float x, float z, float yaw, float kmh, float kg = 1500f, float l = 4.6f, float w = 1.9f) { double t = yaw * Math.PI / 180; return new Slab { X = x, Z = z, Yaw = yaw, HalfL = l / 2, HalfW = w / 2, Kg = kg, Vx = (float)Math.Sin(t) * kmh / 3.6f, Vz = (float)Math.Cos(t) * kmh / 3.6f }; }

    [Fact] public void AMeetingIsFoundBeforeItHappensHoweverFastTheyAre()
    {
        var a = Car(0, 0, 0, 200); var b = Car(0, 5f, 0, 0); Assert.True(CarCrash.Meet(a, b, 0.02f, out var m)); Assert.Equal(1f, m.Nz, 3); Assert.Equal(0.4f, m.Gap, 2); Assert.Equal(0f, m.Px, 3); Assert.Equal(2.5f, m.Pz, 1);
        Assert.False(CarCrash.Meet(a, Car(0, 7f, 0, 0), 0.02f, out _)); Assert.False(CarCrash.Meet(a, Car(2.2f, 5f, 0, 0), 0.02f, out _)); Assert.False(CarCrash.Meet(Car(0, 0, 0, 0), Car(0, 4.7f, 0, 50), 0.02f, out _));
        Assert.False(CarCrash.Meet(a, Car(2f, 4.5f, 0, 0), 0.02f, out _));                                                 // side by side with a hand's breadth between them
    }

    [Fact] public void TheWeightsDecideWhoIsPushedHowMuch()
    {
        var a = Car(0, 0, 0, 72); var b = Car(0, 4.7f, 0, 0); Assert.True(CarCrash.Meet(a, b, 0.02f, out var m)); Assert.True(CarCrash.Solve(ref a, ref b, m, 0.02f) > 0f); Assert.InRange(a.Vz, 7f, 10f); Assert.InRange(b.Vz, 10f, 13f); Assert.Equal(20f * 1500f, (a.Vz + b.Vz) * 1500f, 0); Assert.Equal(0f, a.Turn, 3);
        a = Car(0, 0, 0, 72); b = Car(0, 10.5f, 0, 0, 38000f, 16f, 2.5f); Assert.True(CarCrash.Meet(a, b, 0.02f, out m)); CarCrash.Solve(ref a, ref b, m, 0.02f); Assert.True(a.Vz < 0f && a.Vz > -4f); Assert.InRange(b.Vz, 0.5f, 1.2f);
        a = Car(1f, 0, 0, 72); b = Car(0, 4.7f, 0, 0); Assert.True(CarCrash.Meet(a, b, 0.02f, out m)); CarCrash.Solve(ref a, ref b, m, 0.02f); Assert.True(b.Turn < -0.2f); Assert.True(a.Turn < 0f || a.Turn > 0f);      // hit on its right corner from behind, it turns to the left
    }

    /// <summary>One player's game: their own car on its tyres, and the other one led by its news, as RemoteBody and PlayerBumper do it.</summary>
    sealed class Game
    {
        public Slab Me, Other; public float Hit = -9f, Touch = -9f, Felt = -9f, T, MostSpeed, MostTurn, Deepest, Jump; public List<string> Log = new List<string>(); (float at, float closing, float x, float z)? _told;
        public (float closing, float nx, float nz)? Step(in CarMotion news, float at, Func<float, bool, float?> drive)
        {
            const float dt = 0.02f; var to = news.After(T - at); bool touching = T - Touch < 0.12f; float x0 = Other.X, z0 = Other.Z; CarFollow.Step(ref Other, to, BumpPair.Follow(T - Hit, touching), dt);
            double y = Me.Yaw * Math.PI / 180; float fx = (float)Math.Sin(y), fz = (float)Math.Cos(y), mu = 0.85f * 9.8f * dt, va = Me.Vx * fx + Me.Vz * fz, vl = Me.Vx * fz - Me.Vz * fx; var g = drive(T, Hit > -9f); float lat = -Math.Clamp(vl, -mu, mu), lon = Math.Clamp(g.HasValue ? g.Value * dt : -va, -mu, mu);
            Me.Vx += fz * lat + fx * lon; Me.Vz += -fx * lat + fz * lon; float turn = mu / (Me.HalfL * 0.7f); Me.Turn -= Math.Clamp(Me.Turn, -turn, turn);
            (float, float, float)? tell = null; float sx = Me.Vx, sz = Me.Vz;
            if (CarCrash.Meet(Me, Other, dt, out var m))
            {
                CarFollow.Honest(ref Other, to, m.Nx, m.Nz); float f = BumpPair.Follow(T - Hit, touching); float mine = Me.Vx * m.Nx + Me.Vz * m.Nz, theirs = -(Other.Vx * m.Nx + Other.Vz * m.Nz), closing = Math.Max(0f, mine + theirs); if (CarCrash.Solve(ref Me, ref Other, m, dt, (Other.Vx - to.Vx) * f, (Other.Vz - to.Vz) * f) > 0f)
                {
                    bool enter = T - Touch > 0.15f; Touch = T; if (enter && closing > 0.4f) Hit = T; if (enter && closing >= 1f && T - Felt > 0.3f) { Felt = T; _told = null; tell = (closing, m.Nx, m.Nz); Log.Add($"{T:F2} seen {closing * 3.6f:F0}"); }
                }
                Deepest = Math.Min(Deepest, m.Gap); if (Environment.GetEnvironmentVariable("DBG") != null) Console.WriteLine($"{GetHashCode()%100} {T:F2} n={m.Nx:F2},{m.Nz:F2} gap={m.Gap:F3} me v={sx:F2},{sz:F2}->{Me.Vx:F2},{Me.Vz:F2} yaw={Me.Yaw:F1} w={Me.Turn:F2} o v={Other.Vx:F2},{Other.Vz:F2} yaw={Other.Yaw:F1} d={Other.X-Me.X:F2},{Other.Z-Me.Z:F2}");
            }
            if (_told.HasValue && T >= _told.Value.at)
            {
                var (_, c, dx, dz) = _told.Value; _told = null; if (T - Felt > 0.6f) { float dv = BumpRules.Told(c, Math.Max(0f, -(Me.Vx * dx + Me.Vz * dz) + Other.Vx * dx + Other.Vz * dz), Math.Max(0f, Footprint.Gap(Me.Ground, Other.Ground)), 0f, Me.Kg, Other.Kg); Me.Vx += dx * dv; Me.Vz += dz * dv; Felt = Hit = T; Log.Add($"{T:F2} told {dv * 3.6f:F0}"); }
            }
            foreach (int i in new[] { 0, 1 }) { ref Slab s = ref (i == 0 ? ref Me : ref Other); s.X += s.Vx * dt; s.Z += s.Vz * dt; s.Yaw += s.Turn * dt * 57.29578f; }
            MostSpeed = Math.Max(MostSpeed, (float)Math.Sqrt(Me.Vx * Me.Vx + Me.Vz * Me.Vz)); MostTurn = Math.Max(MostTurn, Math.Abs(Me.Turn) * 57.3f); Jump = Math.Max(Jump, (float)Math.Sqrt((Other.X - x0) * (Other.X - x0) + (Other.Z - z0) * (Other.Z - z0))); T += dt; return tell;
        }
        public void Told((float closing, float nx, float nz) h) { if (_told == null && T - Felt >= 0.6f) _told = (T + 0.2f, h.closing, h.nx, h.nz); }
        public CarMotion News => new CarMotion { X = Me.X, Z = Me.Z, Yaw = Me.Yaw, Vx = Me.Vx, Vz = Me.Vz, YawRate = Me.Turn * 57.29578f };
    }

    static Game[] Play(Slab a, Slab b, float lag, Func<float, bool, float?> driveA, Func<float, bool, float?> driveB, float secs = 7f)
    {
        var g = new[] { new Game { Me = a, Other = b }, new Game { Me = b, Other = a } }; var post = new List<(float t, int to, CarMotion m, float at)>(); var words = new List<(float t, int to, (float, float, float) h)>(); var last = new[] { (g[1].News, 0f), (g[0].News, 0f) }; float next = 0f;
        for (int i = 0; i < secs / 0.02f; i++)
        {
            float t = i * 0.02f; if (t >= next - 1e-4f) { next += 1f / 15f; post.Add((t + lag, 1, g[0].News, t)); post.Add((t + lag, 0, g[1].News, t)); }
            foreach (var p in post) if (p.t <= t) last[p.to] = (p.m, p.at); post.RemoveAll(p => p.t <= t); foreach (var w in words) if (w.t <= t) g[w.to].Told(w.h); words.RemoveAll(w => w.t <= t);
            for (int k = 0; k < 2; k++) { var h = g[k].Step(last[k].Item1, last[k].Item2, k == 0 ? driveA : driveB); if (h.HasValue) words.Add((t + lag, 1 - k, h.Value)); }
        }
        return g;
    }
    static float Off(in Slab a, in Slab b) => (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <summary>A whole crash, seen by both games, with the internet of Lagos: nobody is thrown, spun or passed through, and in the end both games have both cars in the same place.</summary>
    [Fact] public void TwoGamesPlayTheSameCrash()
    {
        Func<float, bool, float?> roll = (t, h) => h ? null : 0f, stand = (t, h) => null, coast = (t, h) => 0f;
        var plays = new (string name, Slab a, Slab b, Func<float, bool, float?> da, Func<float, bool, float?> db, bool hit)[]
        {
            ("behind a standing car", Car(0, -30, 0, 72), Car(0, 0, 0, 0, 2100), roll, stand, true), ("half beside it", Car(1.1f, -30, 0, 60), Car(0, 0, 0, 0), roll, stand, true), ("crossing", Car(-20, 0, 90, 50), Car(0, -20, 0, 50), roll, roll, true), ("head on", Car(0, -30, 0, 60), Car(0.4f, 30, 180, 60), roll, roll, true),
            ("passing", Car(0, -30, 0, 70), Car(-2.4f, 30, 180, 70), roll, roll, false), ("turning into the one beside", Car(0, 0, 0, 54), Car(2.6f, 0, -6, 54), coast, coast, true), ("a car into a long truck", Car(0, -40, 0, 80), Car(0, 0, 0, 0, 37000, 16, 2.5f), roll, stand, true), ("a long truck into a car", Car(0, -40, 0, 50, 37000, 16, 2.5f), Car(0, 0, 0, 0), roll, stand, true),
            ("a car into the side of a truck", Car(-25, 0, 90, 60), Car(0, 0, 0, 0, 37000, 16, 2.5f), roll, stand, true), ("very fast", Car(0, -80, 0, 200), Car(0, 0, 0, 0), roll, stand, true),
        };
        foreach (var p in plays) foreach (float lag in new[] { 0.05f, 0.18f, 0.3f })
        {
            var g = Play(p.a, p.b, lag, p.da, p.db); string who = $"{p.name}, {lag * 1000:F0} ms: {string.Join(" ", g[0].Log)} | {string.Join(" ", g[1].Log)}; speed {g[0].MostSpeed * 3.6f:F0}/{g[1].MostSpeed * 3.6f:F0} turn {g[0].MostTurn:F0}/{g[1].MostTurn:F0} deep {g[0].Deepest:F2}/{g[1].Deepest:F2} step {g[0].Jump:F2}/{g[1].Jump:F2} apart {Off(g[0].Me, g[1].Other):F2}/{Off(g[1].Me, g[0].Other):F2}";
            Assert.True((g[0].Log.Count > 0) == p.hit && (g[1].Log.Count > 0) == p.hit, who); float fastest = Math.Max(Speed(p.a), Speed(p.b)); foreach (var x in g) { Assert.True(x.MostSpeed <= fastest * 1.08f + 0.5f, who); Assert.True(x.MostTurn <= 150f, who); Assert.True(x.Deepest > -0.9f, who); Assert.True(x.Jump <= (fastest + 9f) * 0.02f + 0.01f, who); }
            Assert.True(Off(g[0].Me, g[1].Other) < 0.6f && Off(g[1].Me, g[0].Other) < 0.6f, who); if (Environment.GetEnvironmentVariable("SAY") != null) Console.WriteLine(who);
        }
    }
    static float Speed(in Slab s) => (float)Math.Sqrt(s.Vx * s.Vx + s.Vz * s.Vz);

    [Fact] public void ACarThatPushesAnotherOneMovesItSlowlyAndNeverThroughIt()
    {
        var g = Play(Car(0, -5f, 0, 0), Car(0, 0, 0, 0), 0.18f, (t, h) => 3f, (t, h) => null, 5f); foreach (var x in g) { Assert.True(x.Deepest > -0.5f, x.Deepest.ToString()); Assert.True(x.MostSpeed < 4f, x.MostSpeed.ToString()); } Assert.True(Footprint.Gap(g[0].Me.Ground, g[0].Other.Ground) > -0.3f);
    }

    [Fact] public void DamageIsThatOfAWall() { Assert.Equal(0f, CarCrash.Damage(2.9f)); Assert.Equal(25f, CarCrash.Damage(8f), 3); }
}
