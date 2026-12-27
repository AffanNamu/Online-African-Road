using System;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>Jalingo (tools/cities/jalingo.py, docs/JALINGO_CITY.md): the capital of Taraba where two rivers meet, on the southern road from Abuja to Yola.</summary>
public class JalingoRouteTests : CityDistrict<JalingoRouteTests>
{
    protected override string Id => "ng-jalingo-city"; protected override string SkylineFile => "jalingo_skyline.json"; protected override float LongestMain => 25000f;

    [Fact]
    public void TheTownHasItsPalaceMosqueMarketsAndStadium()
    {
        Assert.Equal(1, Placed(k => k == "kano_mosque_grand_a")); Assert.Equal(1, Placed(k => k == "yola_palace_gate_a")); Assert.Equal(2, Placed(k => k == "kano_market_neighbourhood_a")); Assert.Equal(2, Placed(k => k == "kano_university_faculty_a")); Assert.Equal(2, M.Spec.props.Count(p => p.prop == "kaduna_grandstand_a"));
        Assert.True(Placed(k => k.Contains("mosque")) >= 40, "mosques"); Assert.True(Placed(k => k.Contains("church") || k.Contains("chapel")) >= 15, "churches");
    }

    [Fact]
    public void EveryRoadIsDryAndFiveBridgesCrossTheTwoRivers()
    {
        var w = M.Water; Assert.True(w.Spec.River); var wet = new System.Collections.Generic.HashSet<string>(); int points = 0;
        foreach (var c in M.AllCorridors) for (float s = 3f; s < c.Length; s += 4f) { var q = c.Spline.PositionAt(s); if (w.Shore(q.X, q.Z) < 0f) { points++; wet.Add(c.Id); Assert.True(c.InBridge(s, out _) && q.Y > w.Spec.level + 3f, c.Id + " at " + s + " is in the water"); } }
        Assert.Equal(5, wet.Count); Assert.InRange(points, 60, 160);
    }

    [Fact]
    public void TheLandBetweenTheRiversIsDryAndTheRiversMeet()
    {
        var w = M.Water; foreach (var (e, n) in new[] { (8900f, 4300f), (10150f, 5820f), (7300f, 8000f), (4400f, 5000f), (12500f, 3000f), (12900f, 9000f) }) Assert.True(w.OnLand(e - 8500f, n - 6500f), "dry land at " + e + ", " + n);
        foreach (var (e, n) in new[] { (5735f, 6640f), (6900f, 4600f), (9048f, 6500f), (4907f, 6870f), (13333f, 6286f) }) Assert.False(w.OnLand(e - 8500f, n - 6500f), "water at " + e + ", " + n);
    }

    [Fact]
    public void TheSouthernRoadFromAbujaToYolaLeadsThroughHere()
    {
        var n = new RoadNetwork(System.Text.Json.JsonSerializer.Deserialize<RoadNetworkData>(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "road_network.json")), Fx.Opt)); var gates = n.GatesOf(Id);
        Assert.Equal(new[] { "abuja-jalingo", "jalingo-yola" }, gates.Select(g => g.Link.id).OrderBy(i => i, StringComparer.Ordinal)); Assert.All(gates, g => Assert.NotNull(GatePlace.Of(M, g)));
        Assert.Equal(new[] { "ng-jalingo-city", "ng-abuja-central" }, n.Way("ng-yola-city", "ng-lagos-island").Take(2).Select(g => g.There.route)); Assert.Equal("ng-jos-city", n.Way("ng-yola-city", "ng-kano-city")[0].There.route);          // the owner's example of 23 December 2026: two roads out of Yola
    }
}
