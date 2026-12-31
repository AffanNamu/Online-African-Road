using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;
using Xunit.Abstractions;

/// <summary>Danfos stop for people you can see: they are chosen some way ahead, wait beside the road and not on it, get out first and in after, and the danfo waits until the last one is done.</summary>
public class DanfoStopTests
{
    readonly ITestOutputHelper _out; public DanfoStopTests(ITestOutputHelper o) { _out = o; }
    static readonly Lazy<TrafficNet> _net = new Lazy<TrafficNet>(() => TrafficNet.Build(RouteModel.Build(TrafficNetworkTests.Load("ng-kano-city")))); static TrafficNet Net => _net.Value;

    [Fact]
    public void TheDriverSeesThemAheadAndWaitsForTheLast()
    {
        var p = Net.Model.Main.Spline.PositionAt(2200f); var sim = new NetTrafficSim(Net, new TrafficConfig { Style = DrivingStyle.Hurried, MaxAgents = 60, Seed = 5, DensityPerKmPerDir = 9f, SpawnMin = 40f, SpawnAhead = 400f, DespawnRadius = 500f }); sim.SetPlayerPosition(p.X, p.Z);
        var planned = new Dictionary<int, (float t, NetTrafficSim.PassengerCall c)>(); var standing = new Dictionary<int, (float until, V3 at)>(); int stood = 0, small = 0, people = 0, unseen = 0; var ahead = new List<float>(); const float dt = 0.05f;
        for (int k = 0; k < 400 / dt; k++)
        {
            sim.Step(dt); float t = k * dt;
            while (sim.Calls.Count > 0)
            {
                var c = sim.Calls.Dequeue(); var a = sim.Agents.First(x => x.Id == c.Agent); sim.Pose(a, out var pos, out _); Assert.InRange(c.On + c.Off, 1, c.Small ? 3 : 5); Assert.Equal(a.Kind == TrafficKind.Taxi, c.Small); Assert.True(c.Small || a.Kind == TrafficKind.Minibus); if (c.Small && c.Standing) small++; Assert.InRange(c.ToKerb, 1f, 4f);
                if (!c.Standing) { planned[c.Agent] = (t, c); float dx = c.Door.X - pos.X, dz = c.Door.Z - pos.Z; ahead.Add((float)Math.Sqrt(dx * dx + dz * dz)); continue; }
                if (!planned.ContainsKey(c.Agent)) { unseen++; continue; } var (t0, was) = planned[c.Agent]; float d = Dist(was.Door, c.Door); Assert.True(d < 4f, $"it stands {d:0.0} m from where they wait"); stood++; people += c.On + c.Off;
                standing[c.Agent] = (t + NetTrafficSim.StopSeconds(c.On, c.Off, 3f) - 0.2f, pos);
            }
            foreach (var id in standing.Keys.ToList())
            {
                var (until, at) = standing[id]; if (t > until) { standing.Remove(id); continue; } var a = sim.Agents.FirstOrDefault(x => x.Id == id); if (a == null) { standing.Remove(id); continue; } sim.Pose(a, out var now, out _); Assert.True(Dist(at, now) < 1.2f, "it drives off with somebody in the door");
            }
        }
        _out.WriteLine($"{stood} stops near the player, {people} people, seen {ahead.Average():0} m ahead (least {ahead.Min():0})"); _out.WriteLine($"{small} of them kekes and taxis"); Assert.InRange(small, 1, stood - 2); Assert.True(stood >= 4, $"only {stood} stops"); Assert.True(ahead.Average() > 20f); Assert.True(unseen <= stood / 2, $"{unseen} stops came without a word");
    }
    static float Dist(V3 a, V3 b) { float x = a.X - b.X, z = a.Z - b.Z; return (float)Math.Sqrt(x * x + z * z); }

    [Fact]
    public void FirstOutThenIn()
    {
        var door = new V3(100f, 0f, 50f); var along = new V3(0f, 0f, 1f); var w = CrowdPlanner.DanfoWaiting(door, along, 2.5f, 3, 77); Assert.Equal(3, w.Count);
        foreach (var a in w) { Assert.True(a.At(1234.0, out var p, out _, out int f)); Assert.True(p.X > 102.4f, "they wait beside the road, not on it"); Assert.True(f >= PeopleKit.WalkFrames, "standing"); }
        var before = w.Select(a => { a.At(1000.0, out var p, out _, out _); return p; }).ToList(); CrowdPlanner.DanfoStands(w, door, along, 2.5f, 2, 1000.0, 77); Assert.Equal(5, w.Count);
        for (int i = 0; i < 3; i++) { Assert.True(w[i].At(1000.0, out var p, out _, out _)); Assert.InRange(Dist(p, before[i]), 0f, 0.01f); }      // nobody jumps when the danfo stands
        double end = CrowdPlanner.EndOf(w); float need = NetTrafficSim.StopSeconds(3, 2, 3f); double lastIn = w.Take(3).Max(a => a.T0 + a.Length / a.Speed) - 1000.0; Assert.True(lastIn <= need + 0.3, $"the last is in after {lastIn:0.0} s, the danfo waits {need:0.0}");
        double lastOut = w.Skip(3).Max(a => a.T0), firstIn = w.Take(3).Min(a => a.T0); Assert.True(firstIn > lastOut); foreach (var a in w.Take(3)) { a.At(a.T0 + a.Length / a.Speed - 0.01, out var p, out _, out _); Assert.True(Dist(p, door) < 0.1f); Assert.False(a.At(end + 1, out _, out _, out _)); }
        Assert.True(w.Skip(3).All(a => { a.At(a.T0 + a.Length / a.Speed - 0.01, out var p, out _, out _); return p.X > 103f; }), "those who got out end on the walkway");
    }

    [Theory] [InlineData(3, 2)] [InlineData(0, 1)] [InlineData(1, 0)]
    public void TheConductorIsOutFirstAndInLastAndTheDanfoWaitsForHim(int on, int off)
    {
        var door = new V3(100f, 0f, 50f); var along = new V3(0f, 0f, 1f); var w = CrowdPlanner.DanfoWaiting(door, along, 2.5f, on, 77); CrowdPlanner.DanfoStands(w, door, along, 2.5f, off, 1000.0, 77); var two = CrowdPlanner.Conductor(w, door, along, 1000.0, 12); Assert.Equal(2, two.Length);
        Assert.Equal((two[0].Design, two[0].Skin, two[0].Colourway), (two[1].Design, two[1].Skin, two[1].Colourway)); Assert.False(two[0].Child); double done = two[1].T0 + two[1].Length / two[1].Speed; V3? last = null;
        for (double t = 999.9; t < done; t += 0.02)
        {   // one man, always there, never two, and he does not jump
            bool a = two[0].At(t, out var p, out _, out _), b = two[1].At(t, out var q, out _, out _); Assert.True(a != b, $"at {t - 1000:0.00}: {a} {b}"); var now = a ? p : q; if (last != null) Assert.True(Dist(now, last.Value) < 0.08f); last = now;
        }
        foreach (var a in w.Take(on)) Assert.True(done > a.T0 + a.Length / a.Speed, "he is the last one in"); float need = NetTrafficSim.StopSeconds(on, off, 3f); Assert.True(done - 1000.0 <= need + 0.35, $"in after {done - 1000.0:0.0} s, the danfo waits {need:0.0}");
    }
}
