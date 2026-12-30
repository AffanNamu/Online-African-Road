using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ARO.NetCore;
using Xunit;
using Xunit.Abstractions;

/// <summary>
/// Driving styles (docs/DRIVING_STYLES.md): on the Kano city's roads with each style in turn. Whatever the style, two vehicles never share a place on the road, nobody jumps, nobody stands for ever; the
/// hurried style really cuts in, squeezes past, stops for passengers and blows its horn; the calm one does none of the first three; what drivers call out is friendly.
/// </summary>
public class DrivingStyleTests
{
    readonly ITestOutputHelper _out; public DrivingStyleTests(ITestOutputHelper o) { _out = o; }
    static readonly Lazy<TrafficNet> _net = new Lazy<TrafficNet>(() => TrafficNet.Build(RouteModel.Build(TrafficNetworkTests.Load("ng-kano-city")))); static TrafficNet Net => _net.Value;

    static (float x, float z) Spot(string name)
    {
        var m = Net.Model; if (name == "a2") { var p = m.Main.Spline.PositionAt(2200f); return (p.X, p.Z); }
        if (name == "street") { var p = m.CorridorById("fi02_street_1").Spline.PositionAt(400f); return (p.X, p.Z); }
        var rb = m.Rings.First(r => r.Id == "rr_a2"); return (rb.Cx + rb.OuterPavedRadius + 30f, rb.Cz);
    }

    sealed class Tally { public int Overlaps, Jumps, Beside, Hands, Shouts, Calls; public float Still, Mean, Off; public double Ms; public NetTrafficSim Sim; public List<string> Notes = new List<string>(); }

    static Tally Drive(DrivingStyle style, string spot, float seconds, int agents = 40, int seed = 7, float near = 60f)
    {
        var (x, z) = Spot(spot); var sim = new NetTrafficSim(Net, new TrafficConfig { Style = style, MaxAgents = agents, Seed = seed, DensityPerKmPerDir = 9f, SpawnMin = near, SpawnAhead = 500f, DespawnRadius = 650f }); sim.SetPlayerPosition(x, z);
        var t = new Tally { Sim = sim }; var last = new Dictionary<int, V3>(); const float dt = 0.05f; double sum = 0; long n = 0; var sw = new System.Diagnostics.Stopwatch();
        for (int k = 0; k < seconds / dt; k++)
        {
            sw.Start(); sim.Step(dt); sw.Stop();
            while (sim.Reactions.Count > 0) { var r = sim.Reactions.Dequeue(); if (r.Kind == ReactionKind.Hand) t.Hands++; else if (r.Kind == ReactionKind.Shout) t.Shouts++; else if (r.Kind == ReactionKind.Passengers) t.Calls++; }
            foreach (var a in sim.Agents)
            {
                sim.Pose(a, out var p, out _); sum += a.Speed; n++; t.Still = Math.Max(t.Still, a.Still); t.Off = Math.Max(t.Off, Math.Abs(a.Aside - a.Wanted));
                if (last.TryGetValue(a.Id, out var q)) { double j = Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Z - q.Z) * (p.Z - q.Z)); if (j > a.Speed * dt * 1.6 + 1.2) { t.Jumps++; if (t.Notes.Count < 12) t.Notes.Add($"{k * dt:0.0}s jump {j:0.00} {a.Kind} on {Net.Lanes[a.Lane]} u {a.U:0.0}"); } }
                last[a.Id] = p;
            }
            foreach (var g in sim.Agents.GroupBy(a => a.Lane))
            {
                var l = Net.Lanes[g.Key]; if (l.Kind != NetLaneKind.Road) continue; var v = g.OrderBy(a => a.U).ToList();
                for (int i = 0; i < v.Count; i++) for (int m = i + 1; m < v.Count; m++)
                {
                    var a = v[i]; var b = v[m]; if (b.U - b.LenOnLane - a.U > -0.05f) continue; float w = (a.Width + b.Width) * 0.5f, d = style.Weaves ? Math.Abs(a.Y - b.Y) : 0f;
                    if (d < w - 0.02f) { t.Overlaps++; if (t.Notes.Count < 12) t.Notes.Add($"{k * dt:0.0}s {a.Kind} {a.Id} and {b.Kind} {b.Id} on {l}: along {b.U - b.LenOnLane - a.U:0.0}, across {d:0.00} of {w:0.00}, u {a.U:0.0} of {l.Length:0}, toGo {a.ToGo:0.0}/{b.ToGo:0.0}"); } else t.Beside++;
                }
            }
        }
        t.Ms = sw.Elapsed.TotalMilliseconds / (seconds / dt); t.Mean = (float)(sum / Math.Max(1, n)); return t;
    }

    [Theory]
    [InlineData("hurried", "a2"), InlineData("hurried", "street"), InlineData("hurried", "ring"), InlineData("brisk", "a2"), InlineData("brisk", "street"), InlineData("calm", "a2"), InlineData("calm", "street")]
    public void NobodyDrivesThroughAnybody(string style, string spot)
    {
        var t = Drive(DrivingStyle.For(style), spot, 300f); var s = t.Sim;
        _out.WriteLine($"{style} {spot}: {s.Agents.Count} vehicles, mean {t.Mean:0.0} m/s, cut in {s.CutIns}, squeezed past {s.Squeezes}, stops for passengers {s.PassengerStops}, horns {s.Horns}, hands {t.Hands}, shouts {t.Shouts}, calls {t.Calls}, side by side {t.Beside}, longest stand {t.Still:0} s, {t.Ms:0.000} ms a step");
        foreach (var n in t.Notes) _out.WriteLine("  " + n);
        Assert.True(s.Agents.Count > 10); Assert.Equal(0, t.Overlaps); Assert.Equal(0, t.Jumps); Assert.True(t.Still < 75f, $"a vehicle stood for {t.Still:0} s");
        if (style == "calm") Assert.Equal(0, s.CutIns + s.Squeezes + s.PassengerStops);
    }

    [Fact] public void AHurriedCityIsLivelierThanACalmOne()
    {
        var h = new[] { "a2", "street", "ring" }.Select(p => Drive(DrivingStyle.Hurried, p, 240f, 60)).ToList(); var c = Drive(DrivingStyle.Calm, "a2", 240f, 60);
        Assert.True(h.Sum(t => t.Sim.CutIns) > 5, "cars cut in"); Assert.True(h.Sum(t => t.Sim.Squeezes) > 5, "okadas squeeze past"); Assert.True(h.Sum(t => t.Sim.PassengerStops) > 5, "danfos stop");
        Assert.True(h.Sum(t => t.Sim.Horns) > 5, "horns"); Assert.True(h.Sum(t => t.Shouts + t.Hands) > 2, "hands and words"); Assert.True(h[0].Sim.Horns > c.Sim.Horns);
    }

    [Theory, InlineData(3), InlineData(7), InlineData(11), InlineData(19), InlineData(23), InlineData(42)]
    public void ABusyRoundaboutNeverLocksUp(int seed)
    {
        var t = Drive(DrivingStyle.Hurried, "ring", 420f, 60, seed); _out.WriteLine($"seed {seed}: mean {t.Mean:0.0} m/s, longest stand {t.Still:0} s"); foreach (var n in t.Notes) _out.WriteLine("  " + n);
        Assert.True(t.Still < 75f, $"a vehicle stood for {t.Still:0} s"); Assert.Equal(0, t.Overlaps); Assert.Equal(0, t.Jumps);
    }

    [Fact] public void ACityPicksItsStyleByName()
    {
        foreach (var n in DrivingStyle.Names) Assert.Equal(n, DrivingStyle.For(n).Name);
        Assert.Same(DrivingStyle.Calm, DrivingStyle.For("")); Assert.Same(DrivingStyle.Calm, DrivingStyle.For(null)); Assert.Same(DrivingStyle.Calm, DrivingStyle.For("no such style")); Assert.Same(DrivingStyle.Hurried, DrivingStyle.For(" Hurried "));
        foreach (var s in DrivingStyle.Names.Select(DrivingStyle.For)) Assert.Equal(100, s.Cars + s.Taxis + s.Minibuses + s.Trucks + s.Motorcycles);
        var p = IdmParams.For(TrafficKind.Car); var q = DrivingStyle.Calm.Tune(p); Assert.Equal((p.DesiredSpeed, p.MaxAccel, p.ComfortDecel, p.TimeHeadway, p.MinGap, p.Length), (q.DesiredSpeed, q.MaxAccel, q.ComfortDecel, q.TimeHeadway, q.MinGap, q.Length));
    }

    [Fact] public void WhatDriversCallOutIsShortAndFriendly()
    {
        var bad = new Regex(@"\b(mad|fool|foolish|stupid|idiot|mumu|goat|crazy|craze|useless|thunder|yeye|ode|olodo|god|allah|jesus|church|mosque|hausa|yoruba|igbo|fulani|tribe|shut)\b", RegexOptions.IgnoreCase);
        foreach (var s in DrivingStyle.Names.Select(DrivingStyle.For)) foreach (var line in s.Blocked.Concat(s.Calls)) { Assert.InRange(line.Length, 3, 40); Assert.DoesNotMatch(bad, line); }
    }

    [Fact] public void HurriedTrafficBlowsItsHornAtAPlayerWhoDoesNotMoveOff()
    {
        var m = Net.Model; var p = m.Main.Spline.PositionAt(2200f); m.Main.Spline.TangentAt(2200f, out float tx, out float tz); float off = Net.Lane(m.Main.Id, 1) is NetLane l ? TrafficNet.LateralOf(m.Main, 1, 2200f, 0) : 0f;
        int Horns(DrivingStyle s) { var sim = new NetTrafficSim(Net, new TrafficConfig { MaxAgents = 40, Seed = 3, Style = s, SpawnMin = 100f }); for (int k = 0; k < 2400; k++) { sim.SetPlayer(p.X + tz * off, p.Z - tx * off, tx, tz, 0f, 8f); sim.Step(0.05f); } return sim.Horns; }
        int hurried = Horns(DrivingStyle.Hurried), calm = Horns(DrivingStyle.Calm); _out.WriteLine($"horns in two minutes: hurried {hurried}, calm {calm}"); Assert.True(hurried > calm && calm > 0);
    }

    [Fact] public void EveryHornIsAShortCleanSound()
    {
        foreach (var kind in new[] { "car", "bike", "keke", "truck", "danfo" }) for (int turn = 0; turn < 3; turn++)
        {
            HornTones.Horn(kind, turn, out var d); Assert.InRange(d.Length / (float)HornTones.Rate, 0.15f, 1.2f); Assert.All(d, v => Assert.InRange(v, -0.91f, 0.91f)); Assert.True(d.Max() > 0.5f);
            Assert.InRange(Math.Abs(d[^1]), 0f, 0.05f); Assert.InRange(Math.Abs(d[0]), 0f, 0.05f);       // no click at either end
        }
    }
}
