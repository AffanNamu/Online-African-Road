using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>Mubi (tools/cities/mubi.py, docs/MUBI_CITY.md): the market town under the Mandara mountains, its bridge over the Yedzaram and its cattle market.</summary>
public class MubiRouteTests : CityDistrict<MubiRouteTests>
{
    protected override string Id => "ng-mubi-city"; protected override string SkylineFile => "mubi_skyline.json"; protected override float LongestMain => 17500f;

    [Fact]
    public void TheTownHasItsMarketsPalaceMosqueAndSchools()
    {
        Assert.Equal(1, Placed(k => k == "kano_mosque_grand_a")); Assert.Equal(1, Placed(k => k == "yola_palace_gate_a")); Assert.Equal(2, Placed(k => k == "kano_market_neighbourhood_a")); Assert.Equal(2, Placed(k => k == "kano_university_faculty_a")); Assert.True(Placed(k => k.Contains("hausa_compound")) >= 300, "compounds");
        Assert.True(Placed(k => k.Contains("mosque")) >= 25, "mosques"); Assert.True(Placed(k => k.Contains("church") || k.Contains("chapel")) >= 8, "churches");
    }

    [Fact]
    public void TheCattleStandOnTheirMarketGroundAndNeverOnARoad()
    {
        var pens = M.Spec.props.Where(p => p.prop == "mubi_cattle_pen_a").ToList(); Assert.InRange(pens.Count, 30, 60); Assert.Single(M.Spec.sites, s => s.id == "cattle_market"); var d = Defs["mubi_cattle_pen_a"]; float reach = 0.5f * (float)Math.Sqrt(d.widthM * d.widthM + d.depthM * d.depthM);
        foreach (var p in pens)
        {
            M.CorridorById(p.corridor).Spline.FrameAt(p.s, out var pos, out _, out var right); float x = pos.X + right.X * p.lateral, z = pos.Z + right.Z * p.lateral;
            foreach (var c in M.AllCorridors) for (float s = 0f; s <= c.Length; s += 5f) { var q = c.Spline.PositionAt(s); Assert.True(Math.Sqrt((q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z)) > c.HalfFormationAt(s) + reach, p.id + " stands on " + c.Id); }
        }
    }

    [Fact]
    public void EveryRoadIsDryAndTheBridgeCrossesTheRiver()
    {
        var b = Assert.Single(M.Spec.bridges); Assert.InRange(b.endS - b.startS, 120f, 320f); var w = M.Water; Assert.True(w.Spec.River); int wet = 0;
        foreach (var c in M.AllCorridors) for (float s = 3f; s < c.Length; s += 4f) { var q = c.Spline.PositionAt(s); if (w.Shore(q.X, q.Z) < 0f) { wet++; Assert.True(c.InBridge(s, out _) && q.Y > w.Spec.level + 3f, c.Id + " at " + s + " is in the water"); } }
        Assert.InRange(wet, 8, 30);
    }

    [Fact]
    public void TheRoadFromYolaLeadsHere()
    {
        var n = new RoadNetwork(System.Text.Json.JsonSerializer.Deserialize<RoadNetworkData>(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "road_network.json")), Fx.Opt)); var g = Assert.Single(n.GatesOf(Id)); Assert.NotNull(GatePlace.Of(M, g));
        Assert.Equal("yola-mubi", n.Way("ng-yola-city", Id)[0].Link.id); Assert.Equal(new[] { "yola-mubi", "jos-yola", "kaduna-jos", "kaduna-kano" }, n.Way(Id, "ng-kano-city").Select(l => l.Link.id).ToArray());
    }
}
