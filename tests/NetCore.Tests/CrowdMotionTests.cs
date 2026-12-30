using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>
/// People and cars (owner, 2026-12-27): who sees a car coming runs out of its way; whom it touches all the same is pushed aside, never driven through; afterwards everybody goes back to what they were doing.
/// </summary>
public class CrowdMotionTests
{
    const float Dt = 1f / 30f;
    static CrowdAgent Stands(float x, float z, float rank = 0.3f) => new CrowdAgent { Design = 2, Spot = new V3(x, 0, z), Yaw = 90f, Rank = rank, Offset = 0.2f };
    static CrowdThreat Car(float x, float z, float speed, float yawDeg = 0f, float half = 0.95f) { double a = yawDeg * Math.PI / 180; return new CrowdThreat { X = x, Z = z, Fx = (float)Math.Sin(a), Fz = (float)Math.Cos(a), Speed = speed, Half = half, Front = 2.3f, Rear = 2.3f, Player = true }; }
    static List<(CrowdAgent, V3, float, int, float)> See(double t, params CrowdAgent[] who) => who.Select(a => { a.At(t, out var p, out float y, out int f); return (a, p, y, f, 10f); }).ToList();
    static bool In(CrowdThreat c, float x, float z, float slack = 0.02f) { c.Local(x, z, out float al, out float ac); return al < c.Front + CrowdMotion.Radius - slack && al > -c.Rear - CrowdMotion.Radius + slack && Math.Abs(ac) < c.Half + CrowdMotion.Radius - slack; }

    sealed class Run { public bool Ran, Pushed, Down, Inside; public float Far, FastestStep, FastestTurn; public CrowdMotion M; public double T; }
    static Run Drive(CrowdAgent a, Func<double, CrowdThreat> car, double seconds, float dt = Dt)
    {
        var m = new CrowdMotion(); var r = new Run { M = m }; var cars = new List<CrowdThreat>(); float lx = float.NaN, lz = 0, ly = 0;
        for (double t = 0; t < seconds; t += dt)
        {
            cars.Clear(); var c = car(t); cars.Add(c); var see = See(t, a); m.Step(dt, see, cars); var p = m.Of(a); float x = p?.X ?? see[0].Item2.X, z = p?.Z ?? see[0].Item2.Z, y = p?.Yaw ?? see[0].Item3; r.T = t;
            if (p != null) { r.Ran |= p.Doing == CrowdMotion.Doing.Running; r.Pushed |= p.Doing == CrowdMotion.Doing.Pushed; r.Down |= p.Doing == CrowdMotion.Doing.Down; r.Far = Math.Max(r.Far, (float)Math.Sqrt(Math.Pow(p.X - see[0].Item2.X, 2) + Math.Pow(p.Z - see[0].Item2.Z, 2))); }
            r.Inside |= In(c, x, z); if (!float.IsNaN(lx) && !r.Pushed) r.FastestStep = Math.Max(r.FastestStep, (float)Math.Sqrt((x - lx) * (x - lx) + (z - lz) * (z - lz)) / dt); float d = Math.Abs(((y - ly) % 360 + 540) % 360 - 180); if (!float.IsNaN(lx)) r.FastestTurn = Math.Max(r.FastestTurn, d / dt); lx = x; lz = z; ly = y;
        }
        return r;
    }

    [Theory]
    [InlineData(30, 0f)] [InlineData(30, 0.7f)] [InlineData(50, -0.6f)] [InlineData(50, 0.2f)] [InlineData(70, 0.9f)] [InlineData(20, 0f)]
    public void WhoStandsInTheWayRunsAsideInTime(float kmh, float x)
    {
        float v = kmh / 3.6f; var a = Stands(x, 0f); var r = Drive(a, t => Car(0f, -60f + (float)t * v, v), 60 / v + 14); Assert.True(r.Ran); Assert.False(r.Pushed, "touched although the car was seen from far"); Assert.False(r.Inside); Assert.InRange(r.Far, 0.6f, 9f);
        Assert.True(r.FastestStep < 6.2f, $"{r.FastestStep} m/s"); Assert.True(r.FastestTurn <= 640f); Assert.Equal(0, r.M.Reacting);      // back at the old place, the plan has them again
    }

    [Fact]
    public void ACarThatStaysInItsLaneFrightensNobodyOnTheWalkway()
    {
        foreach (float x in new[] { 1.75f, 2.2f, -1.8f, 4f }) { var r = Drive(Stands(x, 0f), t => Car(0f, -60f + (float)t * 14f, 14f), 9); Assert.False(r.Ran, $"ran at {x}"); Assert.Equal(0f, r.Far); }
    }

    [Theory]
    [InlineData(12f)] [InlineData(30f)] [InlineData(60f)] [InlineData(110f)] [InlineData(-14f)]
    public void WhoIsTouchedIsPushedAsideAndNeverDrivenThrough(float kmh)
    {
        // the car appears two metres in front of them: no time to run
        float v = kmh / 3.6f, s = Math.Sign(v); foreach (float x in new[] { 0f, 0.5f, -0.8f, 1.1f })
        {
            var a = Stands(x, 0f); var r = Drive(a, t => Car(0f, -s * 3.2f + (float)t * v, v), 16); Assert.True(r.Pushed || r.Ran && Math.Abs(kmh) < 20f || Math.Abs(x) > 1f, $"{kmh} km/h at {x}: nothing happened"); Assert.False(r.Inside, $"{kmh} km/h at {x}: the car went through"); Assert.Equal(r.Pushed && Math.Abs(kmh) > 20f, r.Down); Assert.InRange(r.Far, 0.3f, 14f); Assert.Equal(0, r.M.Reacting);
        }
    }

    [Theory, InlineData(0.12f), InlineData(0.33f)]
    public void OnASlowPhoneTheCarStillGoesThroughNobody(float dt)
    {   // three pictures a second: the car goes five metres between two of them
        foreach (float kmh in new[] { 25f, 60f, 110f }) foreach (float x in new[] { 0f, 0.6f }) { float v = kmh / 3.6f; var r = Drive(Stands(x, 0f), t => Car(0f, -9f + (float)t * v, v), 22, dt); Assert.True(r.Ran || r.Pushed, $"{kmh} at {x}"); Assert.False(r.Inside, $"{kmh} at {x}"); Assert.Equal(0, r.M.Reacting); }
    }

    [Fact]
    public void AStandingCarIsWalkedRound()
    {
        var a = CrowdAgent.Walker(new[] { new V3(0.2f, 0, -20), new V3(0.2f, 0, 20) }, 1.3f, 0f); var r = Drive(a, t => Car(0f, 0f, 0f), 34); Assert.False(r.Inside); Assert.False(r.Pushed); Assert.InRange(r.Far, 0.9f, 9f); Assert.Equal(0, r.M.Reacting); Assert.True(r.FastestStep < 3f);
        var b = Stands(0.3f, 0.5f); r = Drive(b, t => Car(0f, 0f, 0f), 12); Assert.False(r.Inside); Assert.Equal(1, r.M.Reacting); var p = r.M.Of(b); Assert.True(p.VX * p.VX + p.VZ * p.VZ < 0.02f, "waits beside the car, not shuffling");      // a car parked on their very place
    }

    [Fact]
    public void TheTouchIsToldOnceWithItsSpeed()
    {
        var m = new CrowdMotion(); var a = Stands(0f, 0f); int told = 0; for (double t = 0; t < 4; t += Dt) { m.Step(Dt, See(t, a), new List<CrowdThreat> { Car(0f, -3f + (float)t * 10f, 10f) }); foreach (var q in m.Touches) { told++; Assert.Equal(10f, q.Speed, 2); Assert.True(q.Player); } } Assert.Equal(1, told); Assert.Equal(1, m.Pushes);
    }

    [Fact]
    public void AWallOnOneSideMakesThemRunTheOtherWay()
    {
        var m = new CrowdMotion { Free = (x, y, z, dx, dz, far) => dx > 0 ? Math.Max(0f, Math.Min(far, 0.8f - x)) : far }; var a = Stands(0.15f, 0f); float least = 0f; for (double t = 0; t < 4; t += Dt) { m.Step(Dt, See(t, a), new List<CrowdThreat> { Car(0f, -30f + (float)t * 12f, 12f) }); var p = m.Of(a); if (p != null) { least = Math.Min(least, p.X); Assert.True(p.X < 0.9f || p.Doing == CrowdMotion.Doing.Pushed); } } Assert.True(least < -1.2f);
    }

    [Fact]
    public void TheyLookBothWaysBeforeTheyRun()
    {   // a woman ran from the player's car straight in front of a danfo in the other lane (the game's own pictures, 2026-12-28)
        foreach (float x in new[] { 0.3f, 0.6f, 0.8f }) foreach (float from in new[] { 14f, 20f, 26f })
        {
            var m = new CrowdMotion(); var a = Stands(x, 0f); float left = 0f; bool ran = false;
            for (double t = 0; t < 9; t += Dt)
            {
                var danfo = Car(3.4f, from - (float)t * 11f, 11f); danfo.Fz = -1f; danfo.Fx = 0f; m.Step(Dt, See(t, a), new List<CrowdThreat> { Car(0f, -27f + (float)t * 12f, 12f), danfo }); var p = m.Of(a); if (p != null) { ran = true; left = Math.Min(left, p.X); }
            }
            Assert.True(ran); Assert.True(m.Pushes == 0, $"touched at {x}, danfo from {from}"); if (from is > 15f and < 25f) Assert.True(left < -1f, $"ran {left} at {x}");
        }
    }

    [Fact]
    public void PassengersAndFarPeopleAreLeftAlone()
    {
        var m = new CrowdMotion(); var a = CrowdAgent.Walker(new[] { new V3(0, 0, 0), new V3(0, 0, 3) }, 1.2f, 0f); a.Once = true; a.Lead = 30; m.Step(Dt, See(0.5, a), new List<CrowdThreat> { Car(0f, -8f, 12f) }); Assert.Equal(0, m.Reacting);
        var b = Stands(0, 0); m.Step(Dt, new List<(CrowdAgent, V3, float, int, float)> { (b, b.Spot, 0f, 8, 90f) }, new List<CrowdThreat> { Car(0f, -8f, 12f) }); Assert.Equal(0, m.Reacting);
    }

    [Fact]
    public void EveryPoseHasFramesTheFigureKnows()
    {
        var m = new CrowdMotion(); var a = Stands(0.2f, 0f); var seen = new HashSet<int>(); for (double t = 0; t < 14; t += Dt) { m.Step(Dt, See(t, a), new List<CrowdThreat> { Car(0f, -4f + (float)t * 12f, 12f) }); var p = m.Of(a); if (p == null) continue; foreach (int run in new[] { 12, -1 }) { var q = CrowdMotion.Pose(p, run, 6, run < 0 ? -1 : 18, t); Assert.InRange(q.Frame, 0, run < 0 ? 11 : 19); Assert.InRange(q.Next, 0, run < 0 ? 11 : 19); Assert.InRange(q.Mix, 0f, 1f); Assert.InRange(q.Tip, 0f, CrowdMotion.TipDown); if (run > 0) seen.Add(q.Frame); } }
        Assert.Contains(18, seen); Assert.Contains(19, seen); Assert.Contains(8, seen);
    }
}
