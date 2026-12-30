using System;
using System.Collections.Generic;
using ARO.NetCore;
using Xunit;

public class CrowdLookTests
{
    static CrowdAgent Walker(float x) { var a = new CrowdAgent { Design = 2, Speed = 1.3f, Offset = 4.2f, Path = new[] { new V3(x, 0, 0), new V3(x, 0, 30) } }; a.Along = new[] { 0f, 30f }; return a; }

    [Fact] public void People_in_the_same_dress_differ_and_stay_themselves()
    {
        var shades = new HashSet<string>(); float lo = 9, hi = 0;
        for (int i = 0; i < 200; i++)
        {
            int who = CrowdLook.Of(Walker(i * 1.7f)); Assert.Equal(who, CrowdLook.Of(Walker(i * 1.7f))); CrowdLook.Cloth(who, out var r, out var g, out var b); shades.Add($"{r / g:0.00} {b / g:0.00}");
            Assert.InRange(r, 0.6f, 1f); Assert.InRange(g, 0.6f, 1f); Assert.InRange(b, 0.6f, 1f); float h = CrowdLook.Height(who, false); lo = Math.Min(lo, h); hi = Math.Max(hi, h);
        }
        Assert.Equal(CrowdLook.Shades.Length, shades.Count); Assert.InRange(lo, 0.96f, 0.975f); Assert.InRange(hi, 1.025f, 1.04f);
    }

    [Fact] public void The_walk_runs_on_smoothly_between_the_stored_poses()
    {
        var a = Walker(3f); double last = -1;
        for (double t = 100; t < 112; t += 0.01)
        {
            Assert.True(a.At(t, out _, out _, out int frame)); float k = CrowdLook.Between(a, t, frame, out int next); Assert.InRange(k, 0f, 1f); Assert.Equal((frame + 1) % PeopleKit.WalkFrames, next);
            double now = frame + k; if (last >= 0) { double step = now - last; if (step < -4) step += PeopleKit.WalkFrames; Assert.InRange(step, -0.001, 0.12); } last = now;
        }
    }

    [Fact] public void Standing_people_sway_and_those_who_wait_for_a_bus_too()
    {
        var a = new CrowdAgent { Design = 1, Spot = new V3(1, 0, 1), Offset = 0.3f }; Assert.True(a.At(7, out _, out _, out int f)); float k = CrowdLook.Between(a, 7, f, out int next); Assert.InRange(k, 0f, 1f); Assert.InRange(next, PeopleKit.WalkFrames, PeopleKit.WalkFrames + PeopleKit.IdleFrames - 1);
        var w = Walker(0); w.Once = true; w.T0 = 50; w.Lead = 10; Assert.True(w.At(45, out _, out _, out f)); Assert.InRange(f, PeopleKit.WalkFrames, PeopleKit.WalkFrames + PeopleKit.IdleFrames - 1); Assert.InRange(CrowdLook.Between(w, 45, f, out next), 0f, 1f); Assert.InRange(next, PeopleKit.WalkFrames, PeopleKit.WalkFrames + PeopleKit.IdleFrames - 1); Assert.True(w.At(45, out var p0, out _, out _)); Assert.True(w.At(49.9, out var p1, out _, out _)); Assert.Equal(p0.X, p1.X); Assert.Equal(p0.Z, p1.Z);      // on the spot
    }
}
