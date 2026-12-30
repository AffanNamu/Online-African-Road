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
        var planned = new Dictionary<int, (float t, NetTrafficSim.PassengerCall c)>(); var standing = new Dictionary<int, (float until, V3 at)>(); int stood = 0, people = 0, unseen = 0; var ahead = new List<float>(); const float dt = 0.05f;
        for (int k = 0; k < 400 / dt; k++)
        {
            sim.Step(dt); float t = k * dt;
            while (sim.Calls.Count > 0)
            {
                var c = sim.Calls.Dequeue(); var a = sim.Agents.First(x => x.Id == c.Agent); sim.Pose(a, out var pos, out _); Assert.InRange(c.On + c.Off, 1, 5); Assert.InRange(c.ToKerb, 1f, 4f);
                if (!c.Standing) { planned[c.Agent] = (t, c); float dx = c.Door.X - pos.X, dz = c.Door.Z - pos.Z; ahead.Add((float)Math.Sqrt(dx * dx + dz * dz)); continue; }
                if (!planned.ContainsKey(c.Agent)) { unseen++; continue; } var (t0, was) = planned[c.Agent]; float d = Dist(was.Door, c.Door); Assert.True(d < 4f, $"it stands {d:0.0} m from where they wait"); stood++; people += c.On + c.Off;
                standing[c.Agent] = (t + NetTrafficSim.StopSeconds(c.On, c.Off, 3f) - 0.2f, pos);
            }
            foreach (var id in standing.Keys.ToList())
            {
                var (until, at) = standing[id]; if (t > until) { standing.Remove(id); continue; } var a = sim.Agents.FirstOrDefault(x => x.Id == id); if (a == null) { standing.Remove(id); continue; } sim.Pose(a, out var now, out _); Assert.True(Dist(at, now) < 1.2f, "it drives off with somebody in the door");
            }
        }
        _out.WriteLine($"{stood} stops near the player, {people} people, seen {ahead.Average():0} m ahead (least {ahead.Min():0})"); Assert.True(stood >= 4, $"only {stood} stops"); Assert.True(ahead.Average() > 20f); Assert.True(unseen <= stood / 2, $"{unseen} stops came without a word");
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
}
