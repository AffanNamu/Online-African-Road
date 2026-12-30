using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;
using Xunit.Abstractions;

/// <summary>
/// The traffic of a town near the player (owner, 2026-12-27: more computer cars, none driving off a missing piece of road, okadas in Lagos and Kano, only small electric ones inside Yola).
/// </summary>
public class TownTrafficTests
{
    readonly ITestOutputHelper _out; public TownTrafficTests(ITestOutputHelper o) { _out = o; }
    static RouteModel City => TrafficNetworkTests.City; static TrafficNet Net => TrafficNetworkTests.Net;
    static float Near(NetTrafficSim s, float x, float z, float within) => s.Agents.Count(a => { s.Pose(a, out var p, out _); return (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z) < within * within; });
    static (float x, float z) Mid() { var p = City.Main.Spline.PositionAt(City.Main.Length * 0.45f); return (p.X, p.Z); }

    [Fact]
    public void TheSameNumberOfVehiclesFillsTheStreetsNearThePlayer()
    {
        var (x, z) = Mid(); float Count(TrafficConfig c) { c.MaxAgents = 20; var s = new NetTrafficSim(Net, c); double sum = 0; int n = 0; for (int k = 0; k < 6000; k++) { s.SetPlayerPosition(x, z); s.Step(0.05f); if (k > 1500 && k % 20 == 0) { sum += Near(s, x, z, 250f); n++; } } return (float)(sum / n); }
        float before = Count(new TrafficConfig { DensityPerKmPerDir = 3f }), now = Count(new TrafficConfig { DensityPerKmPerDir = 3f * 2.4f }.Town()); _out.WriteLine($"within 250 m on a phone: {before:0.0} before, {now:0.0} now"); Assert.True(now > before * 2f && now >= 6f, $"{before} -> {now}");
    }

    [Fact]
    public void NobodyAppearsBeforeThePlayersEyesAndTheStreetsAreFullAtTheStart()
    {
        var c = new TrafficConfig { DensityPerKmPerDir = 7.2f, MaxAgents = 20 }.Town(); var s = new NetTrafficSim(Net, c); var sp = City.Main.Spline; float at = City.Main.Length * 0.2f; var seen = new HashSet<int>(); int early = 0;
        for (int k = 0; k < 4000; k++)
        {
            at += 0.05f * (k < 200 ? 0f : 13f); sp.FrameAt(at, out var p, out var t, out _); s.SetPlayer(p.X, p.Z, t.X, t.Z, 13f, 4.6f); s.Step(0.05f); if (k == 60) early = s.Agents.Count;
            foreach (var a in s.Agents) if (seen.Add(a.Id) && k > 70) { var q = Net.CentrePoint(Net.Lanes[a.Lane], a.U); float dx = q.X - p.X, dz = q.Z - p.Z, d = (float)Math.Sqrt(dx * dx + dz * dz); Assert.True(d > c.SpawnMin - 8f, $"{d:0} m away"); if (dx * t.X + dz * t.Z > 0.4f * d) Assert.True(d > c.SpawnFront - 8f, $"{d:0} m in front"); }
        }
        Assert.True(early >= 8, $"{early} vehicles after three seconds");
    }

    [Fact]
    public void NobodyDrivesOutOverTheEndOfARoad()
    {
        var ends = Net.Lanes.Where(l => l.DeadEnd).ToList(); Assert.NotEmpty(ends); int turned = 0;
        foreach (var cn in Net.Connectors.Where(q => q.Move == NetMove.UTurn).Take(40))
        {
            var lane = Net.Lanes[cn.From]; var c = lane.Corridor; for (float u = 0; u <= cn.Length; u += 0.5f) { Net.PoseOn(cn, u, 1, out var p, out _); Assert.True(c.Spline.Nearest(p.X, p.Z, 60f, out float s, out _, out _)); Assert.InRange(s, 1.5f, c.Length - 1.5f); } turned++;
        }
        Assert.True(turned > 0);
        // where the ground is missing the vehicle stops and is taken away out of sight
        var (x, z) = Mid(); var sim = new NetTrafficSim(Net, new TrafficConfig { DensityPerKmPerDir = 7f, MaxAgents = 20 }.Town()); sim.SetPlayerPosition(x, z); for (int k = 0; k < 400; k++) sim.Step(0.05f); var a = sim.Agents.First(q => q.Speed > 4f); a.NoRoad = true; float u0 = a.U; int lane0 = a.Lane; for (int k = 0; k < 60; k++) sim.Step(0.05f); Assert.True(a.Speed < 0.5f, "stops"); for (int k = 0; k < 200; k++) sim.Step(0.05f); sim.Pose(a, out var at, out _); bool near = (at.X - x) * (at.X - x) + (at.Z - z) * (at.Z - z) < 110f * 110f; Assert.Equal(near, sim.Agents.Contains(a));
    }

    [Fact]
    public void AStepOfTheTrafficIsCheap()
    {   // it runs fifty times a second on a phone, where it takes four to six times as long as here
        var (x, z) = Mid(); foreach (int cap in new[] { 20, 40 }) { var s = new NetTrafficSim(Net, new TrafficConfig { DensityPerKmPerDir = 7.2f, MaxAgents = cap }.Town()); for (int k = 0; k < 1500; k++) { s.SetPlayerPosition(x, z); s.Step(0.02f); } long mem = GC.GetAllocatedBytesForCurrentThread(); var w = System.Diagnostics.Stopwatch.StartNew(); for (int k = 0; k < 2000; k++) { s.SetPlayerPosition(x, z); s.Step(0.02f); foreach (var a in s.Agents) s.Pose(a, out _, out _); } double ms = w.Elapsed.TotalMilliseconds / 2000; long per = (GC.GetAllocatedBytesForCurrentThread() - mem) / 2000; _out.WriteLine($"{cap} vehicles: {ms:0.000} ms a step, {per} bytes"); Assert.True(ms < 1.5, $"{ms} ms"); }
    }

    [Fact]
    public void OkadasAreCommonInBothCities()
    {
        foreach (var st in new[] { DrivingStyle.Calm, DrivingStyle.Hurried }) { Assert.Equal(100, st.Cars + st.Taxis + st.Minibuses + st.Trucks + st.Motorcycles); var mix = Enumerable.Range(0, 100).GroupBy(st.PickTown).ToDictionary(g => g.Key, g => g.Count()); Assert.True(mix[TrafficKind.Motorcycle] >= 20, st.Name); Assert.True(mix[TrafficKind.Car] >= 25 && mix[TrafficKind.Truck] >= 5 && mix[TrafficKind.Minibus] >= 10 && mix[TrafficKind.Taxi] >= 10); }
    }

    [Fact]
    public void InsideYolaOnlySmallElectricMotorcyclesPastTheBridgeTheNormalOnes()
    {
        var y = MotorcycleRule.For(new RouteSpec { routeId = "ng-yola-city" }); Assert.NotNull(y); Assert.Null(MotorcycleRule.For(new RouteSpec { routeId = "ng-kano-city-e1" }));
        foreach (var (x, z) in new[] { (1270f, 4560f), (-74f, 4648f), (-4850f, 4760f), (8600f, -6750f), (-7000f, 3250f), (-3000f, -7900f) }) Assert.True(y.SmallOnly(x, z), $"({x}, {z}) is in the city");
        foreach (var (x, z) in new[] { (2372f, 5706f), (3480f, 8300f), (2585f, 6495f), (2000f, 6640f), (4500f, 6560f) }) Assert.False(y.SmallOnly(x, z), $"({x}, {z}) is across the bridge");
        // the rule at work, on the streets of the city we have here: a line through the player's place
        var (px, pz) = Mid(); var c = new TrafficConfig { DensityPerKmPerDir = 12f, MaxAgents = 60, Motorcycles = new MotorcycleRule(new[] { px, -1e5f, px, 1e5f, 1e5f, 1e5f, 1e5f, -1e5f }) }.Town(); var s = new NetTrafficSim(Net, c); int small = 0, big = 0, wrong = 0;
        for (int k = 0; k < 16000; k++) { s.SetPlayerPosition(px, pz); s.Step(0.05f); if (k % 40 == 0) foreach (var a in s.Agents.Where(q => q.Kind == TrafficKind.Motorcycle)) { s.Pose(a, out var p, out _); bool inside = c.Motorcycles.SmallOnly(p.X - 12f, p.Z); if (a.Small) small++; else { big++; if (inside) wrong++; } Assert.Equal(a.Small ? 1.62f : 1.9f, a.P.Length, 2); } }
        _out.WriteLine($"small {small}, big {big}, big inside {wrong}"); Assert.True(small > 50 && big > 20); Assert.True(wrong <= big * 0.03f, $"{wrong} of {big} big ones inside the area");
    }
}
