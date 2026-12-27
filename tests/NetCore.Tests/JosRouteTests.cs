using System;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>Jos (tools/cities/jos.py, docs/JOS_CITY.md): the plateau city between its granite hills, the middle of the road from Yola to Kaduna and Abuja.</summary>
public class JosRouteTests : CityDistrict<JosRouteTests>
{
    protected override string Id => "ng-jos-city"; protected override string SkylineFile => "jos_skyline.json"; protected override float LongestMain => 24000f;

    [Fact]
    public void TheCityHasItsMarketMosqueCathedralStadiumAndUniversity()
    {
        Assert.Equal(1, Placed(k => k == "kano_mosque_grand_a")); Assert.Equal(1, Placed(k => k == "lmk_lagos_cathedral_marina_a")); Assert.InRange(Placed(k => k == "kano_market_neighbourhood_a"), 2, 3); Assert.InRange(Placed(k => k == "kano_university_faculty_a"), 3, 4);
        Assert.Equal(9, M.Spec.props.Count(p => p.prop == "abuja_stadium_bay_a")); int church = Placed(k => k.Contains("church") || k.Contains("chapel")), mosque = Placed(k => k.Contains("mosque")); Assert.True(church >= 60 && mosque >= 40, church + " churches, " + mosque + " mosques");       // both faiths build all over the real city
    }

    [Fact]
    public void NoRoadRunsThroughTheStadium()
    {
        var bays = M.Spec.props.Where(p => p.prop == "abuja_stadium_bay_a").ToList(); var d = Defs["abuja_stadium_bay_a"]; float reach = 0.5f * (float)Math.Sqrt(d.widthM * d.widthM + d.depthM * d.depthM);
        foreach (var p in bays)
        {
            M.CorridorById(p.corridor).Spline.FrameAt(p.s, out var pos, out _, out var right); float x = pos.X + right.X * p.lateral, z = pos.Z + right.Z * p.lateral;
            foreach (var c in M.AllCorridors) for (float s = 0f; s <= c.Length; s += 5f) { var q = c.Spline.PositionAt(s); Assert.True(Math.Sqrt((q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z)) > c.HalfFormationAt(s) + reach, p.id + " stands on " + c.Id); }
        }
    }

    [Fact]
    public void NoHillStandsOnARoad()
    {   // the granite comes right up to the houses here: every hill has to leave the streets free
        foreach (var h in M.Spec.hills) foreach (var c in M.AllCorridors) for (float s = 0f; s <= c.Length; s += 10f)
            {
                var q = c.Spline.PositionAt(s); double a = h.yawDeg * Math.PI / 180, dx = q.X - h.x, dz = q.Z - h.z, u = dx * Math.Cos(a) - dz * Math.Sin(a), v = dx * Math.Sin(a) + dz * Math.Cos(a);
                Assert.True(u * u / (h.radiusX * h.radiusX) + v * v / (h.radiusZ * h.radiusZ) > 0.9, h.id + " stands on " + c.Id + " at " + s);
            }
    }

    [Fact]
    public void ThreeRoadsLeadOutToKadunaAbujaAndYola()
    {
        var n = new RoadNetwork(System.Text.Json.JsonSerializer.Deserialize<RoadNetworkData>(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "road_network.json")), Fx.Opt)); var gates = n.GatesOf(Id);
        Assert.Equal(new[] { "abuja-jos", "jos-yola", "kaduna-jos" }, gates.Select(g => g.Link.id).OrderBy(i => i, StringComparer.Ordinal)); Assert.All(gates, g => Assert.NotNull(GatePlace.Of(M, g)));
        Assert.Equal(new[] { "jos-yola", "kaduna-jos", "kaduna-kano" }, n.Way("ng-yola-city", "ng-kano-city").Select(l => l.Link.id).ToArray()); Assert.Equal("jalingo-yola", n.Way("ng-yola-city", "ng-lagos-island")[0].Link.id);          // the owner's example: two roads out of Yola, by Jos or by Jalingo
    }
}
