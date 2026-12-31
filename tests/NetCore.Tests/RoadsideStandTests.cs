using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;
using Xunit.Abstractions;

/// <summary>The tyre menders beside the streets: on free, level ground behind the walkway, looking to the road, the same ones for every player, and nobody walks through them.</summary>
public class RoadsideStandTests
{
    readonly ITestOutputHelper _out; public RoadsideStandTests(ITestOutputHelper o) { _out = o; }
    static readonly Dictionary<string, PropDef> Defs = Fx.LoadCatalog().props.ToDictionary(p => p.id);
    static PropDef Def(string id) => Defs.TryGetValue(id, out var d) ? d : null;

    [Theory] [InlineData("ng-kano-city", 30, 400)] [InlineData("ng-lagos-island", 10, 120)] [InlineData("ng-yola-city", 30, 400)]
    public void TheyStandOnFreeGroundBesideTheRoad(string route, int least, int most)
    {
        var m = RouteModel.Build(TrafficNetworkTests.Load(route)); var stands = new List<RoadsideStand>(); var people = new List<CrowdAgent>(); var props = new List<PropInstance>(); int men = 0;
        foreach (var (x, z) in PeopleTests.Chunks(m))
        {
            var inst = PropScatter.PlaceChunk(m, x, z, x + 200f, z + 200f); var crowd = CrowdPlanner.PlaceChunk(m, inst, Def, x, z, x + 200f, z + 200f); var here = RoadsideStands.PlaceChunk(m, inst, Def, x, z, x + 200f, z + 200f);
            Assert.Equal(here.Select(s => s.At.X), crowd.Where(a => a.Stand != null).Select(a => a.Stand.At.X)); stands.AddRange(here); people.AddRange(crowd); props.AddRange(inst); men += here.Count;
        }
        _out.WriteLine($"{route}: {stands.Count} stands, {people.Count} people"); Assert.InRange(stands.Count, least, most);
        int over = 0; foreach (var s in stands)
        {
            foreach (var i in props) { float dx = i.Pos.X - s.At.X, dz = i.Pos.Z - s.At.Z; if (dx * dx + dz * dz < 900f && s.Holds(i.Pos.X, i.Pos.Z, 0f)) { over++; _out.WriteLine($"{i.Prop} on the stand at ({s.At.X:0},{s.At.Z:0})"); } }
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { var q = s.Place(i * RoadsideStand.Width * 0.5f, j * RoadsideStand.Depth * 0.5f); Assert.True(CrowdPlanner.OffRoad(m, q.X, q.Z, 0.3f)); }
            var f = s.Place(0f, 6f); Assert.False(CrowdPlanner.OffRoad(m, f.X, f.Z, 4f), "looks to the road"); Assert.True(s.Holds(s.Man.X, s.Man.Z, -0.3f));
        }
        Assert.Equal(0, over);
        var far = stands.SelectMany((a, i) => stands.Skip(i + 1).Select(b => Math.Sqrt((a.At.X - b.At.X) * (a.At.X - b.At.X) + (a.At.Z - b.At.Z) * (a.At.Z - b.At.Z)))); if (stands.Count > 1) Assert.True(far.Min() > 8.0);
        int through = 0; foreach (var a in people)
        {
            if (a.Stand != null) { Assert.False(a.Child); continue; } if (!stands.Any(s => Math.Abs(a.Anchor.X - s.At.X) < 90f && Math.Abs(a.Anchor.Z - s.At.Z) < 90f)) continue;
            foreach (var q in a.Walks ? a.Path : new[] { a.Spot }) if (stands.Any(s => s.Holds(q.X, q.Z, -0.05f))) { through++; _out.WriteLine($"{a.Source} walks through a stand at ({q.X:0.0},{q.Z:0.0})"); break; }
        }
        Assert.Equal(0, through);
    }

    [Fact]
    public void AStoppedCarIsOfferedNewTyresOnlyWhenTheyAreWorn()
    {
        var s = new RoadsideStand { At = new V3(10f, 0f, 20f), YawDeg = 90f }; var kerb = s.Place(0f, 6.5f); Assert.True(TyreMender.Beside(s, kerb.X, kerb.Z)); Assert.Equal(16.5f, kerb.X, 3); var past = s.Place(14f, 6.5f); Assert.False(TyreMender.Beside(s, past.X, past.Z));
        Assert.Equal("Tyre repair  \u00b7  72% worn  \u00b7  F  New tyres \u20a6416", TyreMender.Prompt(72.3, 416, "F")); Assert.DoesNotContain("New tyres", TyreMender.Prompt(3, 416, "F"));
    }
}
