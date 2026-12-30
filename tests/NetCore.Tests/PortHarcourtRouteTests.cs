using System;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>Port Harcourt (tools/cities/portharcourt.py, docs/PORT_HARCOURT_CITY.md): Aba Road down to the port on the Bonny River, with the old township and the creeks.</summary>
public class PortHarcourtRouteTests : CityDistrict<PortHarcourtRouteTests>
{
    protected override string Id => "ng-portharcourt-city"; protected override string SkylineFile => "portharcourt_skyline.json"; protected override float LongestMain => 25000f;

    [Fact]
    public void ThePortHasItsStacksShedsCranesShipsAndBoats()
    {
        Assert.True(Placed(k => k.StartsWith("port_stack_")) >= 100, "stacks " + Placed(k => k.StartsWith("port_stack_"))); Assert.Equal(8, M.Spec.props.Count(p => p.prop == "port_crane_harbour_a")); Assert.Equal(3, M.Spec.fleets.Count(f => f.kind == "ship"));
        Assert.True(M.Spec.fleets.Count(f => f.kind == "boat" && f.speed > 0f) >= 7, "moving boats"); Assert.True(M.Spec.fleets.Count(f => f.kind == "boat" && f.speed == 0f) >= 4, "tied boats"); Assert.Equal(2, M.Spec.sites.Count(s => s.id.StartsWith("park_")));
    }

    [Fact]
    public void TheCityHasItsChurchesMarketsAndStadium()
    {
        Assert.True(Placed(k => k.Contains("church") || k.Contains("chapel")) >= 40, "churches " + Placed(k => k.Contains("church") || k.Contains("chapel"))); Assert.Equal(2, M.Spec.props.Count(p => p.prop == "kaduna_grandstand_a")); Assert.True(Placed(k => k == "kano_market_neighbourhood_a") >= 2, "markets");
    }

    [Fact]
    public void EveryRoadIsDry()
    {
        var w = M.Water; foreach (var c in M.AllCorridors) for (float s = 3f; s < c.Length; s += 4f) { var q = c.Spline.PositionAt(s); Assert.True(w.Shore(q.X, q.Z) > 4f, c.Id + " at " + s + " is in the water"); }
        foreach (var (e, n) in new[] { (278400f, 525900f), (278600f, 526850f), (280377f, 525812f), (281200f, 528700f) }) Assert.False(w.OnLand(e - 280000f, n - 530000f), "water at " + e + ", " + n);
        foreach (var (e, n) in new[] { (280600f, 526800f), (279300f, 532000f), (277700f, 530200f), (278100f, 525800f) }) Assert.True(w.OnLand(e - 280000f, n - 530000f), "dry land at " + e + ", " + n);
    }

    [Fact]
    public void TheHarbourRoadIsBrokenAndAbaRoadHasRoadWorks()
    {
        Assert.Equal(new[] { "aba_works", "harbour_holes" }, M.Spec.troubles.Select(t => t.id).OrderBy(i => i, StringComparer.Ordinal)); var holes = M.Spec.troubles.First(t => t.id == "harbour_holes"); Assert.Equal(3, RoadTroubles.At(M.Spec, "", (holes.from + holes.to) / 2f, 1.5f));
    }

    [Fact]
    public void TwoRoadsLeadAwayByEnuguAndByBeninCity()
    {
        var n = new RoadNetwork(System.Text.Json.JsonSerializer.Deserialize<RoadNetworkData>(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "road_network.json")), Fx.Opt)); var gates = n.GatesOf(Id);
        Assert.Equal(new[] { "lagos-portharcourt", "lokoja-portharcourt" }, gates.Select(g => g.Link.id).OrderBy(i => i, StringComparer.Ordinal)); Assert.All(gates, g => Assert.NotNull(GatePlace.Of(M, g)));
        Assert.Equal(new[] { "lokoja-portharcourt", "lokoja-abuja" }, n.Way(Id, "ng-abuja-central").Select(g => g.Link.id)); Assert.Equal("lagos-portharcourt", n.Way(Id, "ng-lagos-apapa")[0].Link.id);
    }
}
