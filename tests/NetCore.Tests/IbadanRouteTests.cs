using System;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>Ibadan (tools/cities/ibadan.py, docs/IBADAN_CITY.md): the great city of rust roofs between Lagos and Lokoja.</summary>
public class IbadanRouteTests : CityDistrict<IbadanRouteTests>
{
    protected override string Id => "ng-ibadan-city"; protected override string SkylineFile => "ibadan_skyline.json"; protected override float LongestMain => 27000f;

    [Fact]
    public void TheCityHasItsTowerMarketsMosqueCathedralStadiumAndUniversity()
    {
        Assert.Equal(1, Placed(k => k == "lmk_ibadan_cream_tower_a")); Assert.Equal(1, Placed(k => k == "lmk_ibadan_hill_hall_a")); Assert.Equal(1, Placed(k => k == "lmk_lagos_central_mosque_a")); Assert.Equal(1, Placed(k => k == "lmk_lagos_cathedral_marina_a")); Assert.InRange(Placed(k => k == "kano_market_neighbourhood_a"), 5, 6); Assert.InRange(Placed(k => k == "kano_university_faculty_a"), 6, 7);
        Assert.Equal(9, M.Spec.props.Count(p => p.prop == "abuja_stadium_bay_a")); int church = Placed(k => k.Contains("church") || k.Contains("chapel")), mosque = Placed(k => k.Contains("mosque")); Assert.True(church >= 80 && mosque >= 80, church + " churches, " + mosque + " mosques");       // both faiths build all over the real city
    }

    [Fact]
    public void MostRoofsAreTheOldCitysRust()
    {
        int rust = Placed(k => k.Contains("_rust_")), all = Placed(k => true); Assert.True(rust > 0.35 * all && all > 9000, rust + " rust roofs of " + all + " buildings");
    }

    [Fact]
    public void TheCityStandsBetweenLagosAndLokoja()
    {
        var n = new RoadNetwork(System.Text.Json.JsonSerializer.Deserialize<RoadNetworkData>(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "road_network.json")), Fx.Opt)); var gates = n.GatesOf(Id);
        Assert.Equal(new[] { "ibadan-lokoja", "ibadan-road-city" }, gates.Select(g => g.Link.id).OrderBy(i => i, StringComparer.Ordinal)); Assert.All(gates, g => Assert.NotNull(GatePlace.Of(M, g)));
        Assert.Contains(n.Way("ng-lagos-island", "ng-kano-city"), g => g.There.route == Id);
    }
}
