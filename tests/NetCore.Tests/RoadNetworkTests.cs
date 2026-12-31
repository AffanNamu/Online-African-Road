using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>The maps joined into one road network (Resources/WorldMap/road_network.json, docs/NATIONAL_ROADS.md).</summary>
public class RoadNetworkTests
{
    static RoadNetworkData Data() => System.Text.Json.JsonSerializer.Deserialize<RoadNetworkData>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "road_network.json")), Fx.Opt);
    static readonly Dictionary<string, RouteModel> Models = new Dictionary<string, RouteModel>();
    static RouteModel Map(string id) { lock (Models) { if (!Models.TryGetValue(id, out var m)) Models[id] = m = RouteModel.Build(System.Text.Json.JsonSerializer.Deserialize<RouteSpec>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, id + ".route.json")), Fx.Opt)); return m; } }

    [Fact]
    public void TheShippedNetworkIsValidAndNamesOnlyMapsThePlayerCanDriveIn()
    {
        var d = Data(); var e = RoadNetwork.Validate(d, DriveRegions.All.Select(r => r.RouteId).ToHashSet()); Assert.True(e.Count == 0, string.Join("\n", e));
        d.links[0].b.route = "ng-nowhere"; d.links[1].id = d.links[2].id; d.links[3].a.end = "middle"; e = RoadNetwork.Validate(d, DriveRegions.All.Select(r => r.RouteId).ToHashSet()); Assert.Contains(e, x => x.Contains("unknown map")); Assert.Contains(e, x => x.Contains("there twice")); Assert.Contains(e, x => x.Contains("start or end"));
    }

    [Fact]
    public void LagosAndKanoAreJoinedThroughLokojaAbujaAndKaduna()
    {
        var n = new RoadNetwork(Data()); var way = n.Way("ng-lagos-victoria", "ng-kano-city");
        Assert.Equal(new[] { "ng-lagos-island", "ng-lagos-ibadan", "ng-ibadan-city", "ng-lokoja-city", "ng-abuja-central", "ng-kaduna-city", "ng-kano-city" }, way.Select(g => g.There.route)); Assert.InRange(way.Sum(g => g.Link.km), 900f, 1150f);
        var back = n.Way("ng-kano-city", "ng-lagos-victoria"); Assert.Equal(way.Select(g => g.Link.id).Reverse(), back.Select(g => g.Link.id)); Assert.Empty(n.Way("ng-abuja-central", "ng-abuja-central")); Assert.Null(n.Way("ng-abuja-central", "ng-kano-city-e1"));
    }

    [Fact]
    public void TheShorterOfTwoRoadsIsChosenAndTheOtherStaysOpen()
    {   // the choice of the owner's example: out of Yola by Jos or by Jalingo
        LinkEnd E(string r, string end) => new LinkEnd { route = r, end = end, name = r }; RoadLink L(string a, string b, float km, string ea, string eb) => new RoadLink { id = a + "-" + b, road = "x", km = km, a = E(a, ea), b = E(b, eb) };
        var d = new RoadNetworkData { links = new[] { L("yola", "jos", 480, "start", "end"), L("jos", "abuja", 290, "start", "end"), L("yola", "jalingo", 165, "end", "start"), L("jalingo", "abuja", 560, "end", "start") } }; Assert.Empty(RoadNetwork.Validate(d, null)); var n = new RoadNetwork(d);
        Assert.Equal(2, n.GatesOf("yola").Count); Assert.Equal(new[] { "jalingo", "abuja" }, n.Way("yola", "abuja").Select(g => g.There.route)); Assert.Equal(new[] { "jos", "abuja" }, n.Way("jos", "abuja").Select(g => g.There.route).Prepend("jos"));
    }

    [Fact]
    public void EveryGateIsAtTheEndOfItsRoadAndACarComesInOnTheRoadDrivingAwayFromIt()
    {
        foreach (var l in Data().links) foreach (var g in new[] { new Gate { Link = l, Here = l.a, There = l.b }, new Gate { Link = l, Here = l.b, There = l.a } })
            {
                var m = Map(g.Here.route); var p = GatePlace.Of(m, g); Assert.True(p != null, l.id + ": no road " + g.Here.corridor + " in " + g.Here.route); string at = l.id + " in " + g.Here.route;
                Assert.InRange(Dist(p.At, p.ArriveAt), GatePlace.ArriveMetres * 0.8f, GatePlace.ArriveMetres * 1.1f); Assert.True(m.Terrain.InsideFormation(p.ArriveAt.X, p.ArriveAt.Z, 0f), at + ": the car does not come in on the road");
                Assert.True(p.ArriveFacing.X * p.Out.X + p.ArriveFacing.Z * p.Out.Z < -0.7f, at + ": the car faces the way out"); Assert.Equal(-1f, p.MetresLeft(p.ArriveAt, p.ArriveFacing.X, p.ArriveFacing.Z));
                float left = p.MetresLeft(p.ArriveAt, p.Out.X, p.Out.Z); Assert.InRange(left, GatePlace.LeaveMetres + 20f, GatePlace.SignMetres);                   // turned round, the sign shows and the end is still ahead
                Assert.InRange(p.MetresLeft(p.At - p.Out * 20f, p.Out.X, p.Out.Z), 19f, 21f); Assert.Equal(-1f, p.MetresLeft(new V3(p.At.X, p.At.Y + 20f, p.At.Z), p.Out.X, p.Out.Z)); var side = new V3(p.Out.Z, 0f, -p.Out.X); Assert.Equal(-1f, p.MetresLeft(p.At + side * 90f - p.Out * 20f, p.Out.X, p.Out.Z));
                foreach (var c in m.AllCorridors) if (c.Id != (g.Here.corridor == "" ? m.Main.Id : g.Here.corridor)) for (float s = 0f; s < c.Length; s += 10f) { var q = c.Spline.PositionAt(s); Assert.True(Dist(q, p.At) > 25f, at + ": " + c.Id + " runs past the end of the road, so it does not lead out of the map"); }
            }
    }
    static float Dist(V3 a, V3 b) => (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
}
