using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>Yola (tools/cities/yola.py, docs/YOLA_CITY.md): the long bridge over the Benue, Jimeta, the airport and the old town of the Lamido.</summary>
public class YolaRouteTests : CityDistrict<YolaRouteTests>
{
    protected override string Id => "ng-yola-city"; protected override string SkylineFile => "yola_skyline.json"; protected override float LongestMain => 28000f;

    [Fact]
    public void TheTownHasItsGateMosquePalaceCompoundsAndItsMarket()
    {
        Assert.Equal(1, Placed(k => k == "lmk_yola_central_mosque_a")); Assert.Equal(1, Placed(k => k == "yola_palace_gate_a")); Assert.Equal(2, Placed(k => k == "kano_market_neighbourhood_a")); Assert.True(Placed(k => k.Contains("hausa_compound")) >= 800, "compounds"); Assert.True(Placed(k => k.Contains("mosque")) >= 40, "mosques"); Assert.True(Placed(k => k.Contains("church") || k.Contains("chapel")) >= 12, "churches");
        Assert.Single(M.Spec.props, p => p.prop == "lmk_yola_gate_a"); Assert.True(M.Spec.sites.Count(s => s.id.StartsWith("runway")) >= 8);
    }

    [Fact]
    public void OnlySmallElectricMotorcyclesDriveInTownAndEveryKindPastTheBridge()
    {   // owner, 27 December 2026; everything south of the river is the town, the bridge and the road to Mubi are open
        var b = M.Spec.bridges.Single(q => q.id == "benue_bridge"); bool At(RoadCorridor c, float s) { var p = c.Spline.PositionAt(s); return MotorcycleRules.ElectricOnly(M.Spec, p.X, p.Z); }
        for (float s = 0f; s < b.startS - 60f; s += 100f) Assert.False(At(M.Main, s), $"north of the river at {s:0}"); Assert.False(At(M.Main, 0.5f * (b.startS + b.endS)), "on the bridge");
        for (float s = b.endS + 60f; s < M.Main.Length; s += 100f) Assert.True(At(M.Main, s), $"in town at {s:0}");
        var kano = KanoE5RouteTests.Load("ng-kano-city"); Assert.False(MotorcycleRules.ElectricOnly(kano, 0f, 0f));
    }

    [Fact]
    public void TheGateStandsAcrossItsRoadWithTheCarriagewaysFree()
    {
        var g = M.Spec.props.Single(p => p.prop == "lmk_yola_gate_a"); var road = M.CorridorById(g.corridor); Assert.InRange(g.lateral, -0.5f, 0.5f); Assert.True(Math.Abs(g.yawDeg) < 3f || Math.Abs(Math.Abs(g.yawDeg) - 180f) < 3f); var sec = road.SectionAt(g.s);
        // the columns (tools/blender/lagos_kit/specs.py): 1.3 m each side of the middle, and from 11.0 m to 13.6 m; every lane, with half a truck's width to each side, runs between them
        foreach (var x in sec.LaneCentres) Assert.True(Math.Abs(x) - 1.45f > 1.3f && Math.Abs(x) + 1.45f < 11.0f, "a lane at " + x + " runs into a column");
    }

    [Fact]
    public void EveryRoadIsDryAndTheBridgeCrossesTheRiver()
    {
        var b = Assert.Single(M.Spec.bridges); Assert.InRange(b.endS - b.startS, 1100f, 1700f); var w = M.Water; Assert.True(w.Spec.River); int wet = 0; foreach (var c in M.AllCorridors) for (float s = 3f; s < c.Length; s += 6f) { var q = c.Spline.PositionAt(s); if (w.Shore(q.X, q.Z) < 0f) { wet++; Assert.True(c.InBridge(s, out _) && q.Y > w.Spec.level + 4.5f, c.Id + " at " + s + " is in the water"); } }
        Assert.InRange(wet, 30, 80); Assert.False(w.OnLand(-2800f, 6400f), "Lake Njuwa is there"); Assert.True(w.OnLand(-1200f, 5200f), "the gardens between the lake and Jimeta");
    }

    [Fact]
    public void TwoRoadsLeadOutOfTheTownToTheRestOfTheCountry()
    {
        var n = new RoadNetwork(System.Text.Json.JsonSerializer.Deserialize<RoadNetworkData>(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "road_network.json")), Fx.Opt)); var gates = n.GatesOf(Id); Assert.True(gates.Count >= 2);
        var places = gates.Select(g => GatePlace.Of(M, g)).ToList(); Assert.DoesNotContain(null, places); Assert.True((places[0].At - places[1].At).Length > 2000f);
        Assert.Equal("jos-yola", n.Way(Id, "ng-kano-city")[0].Link.id); Assert.Equal("jalingo-yola", n.Way(Id, "ng-lagos-island")[0].Link.id);         // the owner's example: to Kano by Jos, to Lagos by Jalingo
    }

    [Fact]
    public void NoCrownOfAFarWoodStandsBesideARoad()
    {   // their shapes are too simple to be seen from near (2026-12-26): only the game's real trees stand within 150 m of a road
        var near = HillGeometry.NearRoads(M); int crowns = 0; foreach (var w in M.Spec.woods) { var t = HillGeometry.Wood(w, 9f, skip: near); for (int i = 0; i < t.Vertices.Count; i += 11) { crowns++; foreach (var c in M.AllCorridors) Assert.False(c.Spline.Nearest(t.Vertices[i].X, t.Vertices[i].Z, 150f, out _, out _, out _), w.id + " beside " + c.Id); } }
        Assert.True(crowns > 40);
    }
}
