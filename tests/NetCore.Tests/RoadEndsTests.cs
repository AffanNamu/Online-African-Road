using System;
using System.IO;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>The ends of the roads of a map and the way back onto a road (RoadEnds.cs). Owner report of 27 December 2026: the drive in Lagos began on the cut end of the bridge, and the car fell into the lagoon.</summary>
public class RoadEndsTests
{
    static RouteModel Of(string id) => RouteModel.Build(System.Text.Json.JsonSerializer.Deserialize<RouteSpec>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, id + ".route.json")), Fx.Opt));

    [Theory] [InlineData("ng-lagos-island", 1000f)] [InlineData("ng-lagos-apapa", 430f)]
    public void ADriveOverABridgeStartsWellInsideWithRoadOnBothSides(string id, float on)
    {
        var m = Of(id); float s = RoadEnds.DriveStart(m.Spec, m.Length); Assert.Equal(on + 120f, s); Assert.True(s > 500f);
        Assert.True(m.Main.OnDeck(s - 500f) && m.Main.OnDeck(s) && m.Main.OnDeck(s + 200f)); Assert.True(m.Main.StartsOnDeck);
        // no ground climbs out of the water to the cut end of the deck
        var p = m.PositionAt(0f); m.Main.Spline.FrameAt(0f, out _, out var f, out var r);
        for (float back = 0f; back < 60f; back += 5f) for (float side = -30f; side <= 30f; side += 10f) { var q = p + f * -back + r * side; Assert.True(m.Terrain.HeightAt(q.X, q.Z) < p.Y - 4f, "ground at " + m.Terrain.HeightAt(q.X, q.Z) + " beside a deck at " + p.Y); }
    }

    [Theory] [InlineData("ng-lagos-island")] [InlineData("ng-lagos-apapa")]
    public void ThePlaceWhereAPlayerLeavesIsLongBeforeTheCutAndTheCutIsClosed(string id)
    {
        var m = Of(id); var net = new RoadNetwork(System.Text.Json.JsonSerializer.Deserialize<RoadNetworkData>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "road_network.json")), Fx.Opt)); Assert.Equal(m.Spec.runOn.Length, RoadEnds.Walls(m).Count);
        foreach (var r in m.Spec.runOn)
        {
            var g = GatePlace.Of(m, net.GatesOf(id).Single(q => q.Here.corridor == r.corridor && q.Here.end == r.end)); var c = r.corridor == "" ? m.Main : m.CorridorById(r.corridor);
            Assert.True(c.Spline.Nearest(g.At.X, g.At.Z, 5f, out float s, out _, out _)); Assert.Equal(r.metres, s, 0); Assert.True(c.Spline.Nearest(g.ArriveAt.X, g.ArriveAt.Z, 30f, out float into, out _, out _)); Assert.Equal(r.metres + GatePlace.ArriveMetres, into, 0);
            Assert.True(m.Spec.props.Count(q => q.id.StartsWith("closed_") && q.corridor == r.corridor) >= 4);
        }
    }

    [Theory] [InlineData("ng-lagos-island")] [InlineData("ng-lagos-apapa")]
    public void ACarInTheWaterComesBackToARoadInItsLane(string id)
    {
        var m = Of(id); int wet = 0; float level = m.Water.Spec.level; var main = m.Main.Spline;
        for (float s = 0f; s < main.Length; s += 170f) for (int side = -1; side <= 1; side += 2)
        {
            main.FrameAt(s, out var p, out var f, out var r); var at = p + r * (side * 90f); at = new V3(at.X, level - 1f, at.Z); if (!RoadEnds.InWater(m, at)) continue; wet++;
            Assert.True(RoadEnds.BackOnRoad(m, at, f.X * side, f.Z * side, 2500f, out var place, out var way)); Assert.False(RoadEnds.InWater(m, place)); Assert.True(place.Y > level);
            var near = m.AllCorridors.Where(c => !c.IsRing).Select(c => (c, ok: c.Spline.Nearest(place.X, place.Z, 12f, out float a, out float lat, out _), a, lat)).Where(q => q.ok).OrderBy(q => Math.Abs(q.lat)).First();
            Assert.True(Math.Abs(near.lat) < near.c.HalfPavedAt(near.a), id + ": off the road by " + near.lat); Assert.InRange(way.X * way.X + way.Z * way.Z, 0.98f, 1.02f);
            float on = RoadEnds.RunOn(m.Spec, near.c.IsMain ? "" : near.c.Id, true); Assert.True(near.a >= on + RoadEnds.Inside - 1f || near.c.Length < 2f * RoadEnds.Inside + 20f, "put back at the end of a road");
        }
        Assert.True(wet > 3, id + ": no water beside the drive"); var dry = m.PositionAt(m.Length * 0.5f); Assert.False(RoadEnds.InWater(m, dry));
    }

    [Fact]
    public void ARouteWithoutRunOnsStartsWhereItAlwaysDid() { var s = Fx.LoadRoute(); Assert.Null(s.runOn); Assert.Equal(0f, RoadEnds.DriveStart(s, 25000f)); }

    [Fact]
    public void WrongRunOnsAreNamed()
    {
        var e = new System.Collections.Generic.List<string>(); var s = new RouteSpec { runOn = new[] { new RunOnSpec { corridor = "nowhere", metres = 300f }, new RunOnSpec { end = "middle", metres = 300f }, new RunOnSpec { metres = 20f } } };
        RoadEnds.Validate(s, 2000f, e); Assert.Equal(3, e.Count);
    }
}
