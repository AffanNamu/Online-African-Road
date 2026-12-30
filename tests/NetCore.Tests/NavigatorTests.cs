using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using ARO.NetCore;
using Xunit;

/// <summary>The way on the car's screen (docs/CAR_SCREEN.md): every city's roads lead everywhere, the line lies on the road, the guidance follows the car.</summary>
public class NavigatorTests
{
    static RouteModel Load(string id)
    {
        string p = Fx.Path(id + ".route.bytes"); if (!File.Exists(p)) p = Fx.Path(id + ".route.json");
        return RouteModel.Build(JsonSerializer.Deserialize<RouteSpec>(PackedText.Read(File.ReadAllBytes(p)), Fx.Opt));
    }
    static readonly Dictionary<string, RouteModel> Made = new Dictionary<string, RouteModel>(); static RouteModel Of(string id) { lock (Made) { if (!Made.TryGetValue(id, out var m)) Made[id] = m = Load(id); return m; } }
    static (float x, float z, float y, float hx, float hz) Somewhere(RouteModel m, Random r)
    {
        var cs = m.AllCorridors.ToArray(); var c = cs[r.Next(cs.Length)]; float s = (float)r.NextDouble() * c.Length; var p = c.Spline.PositionAt(s); c.Spline.TangentAt(s, out float tx, out float tz); return (p.X, p.Z, p.Y, tx, tz);
    }

    [Theory]
    [InlineData("ng-kano-city")]
    [InlineData("ng-lagos-island")]
    [InlineData("ng-lagos-victoria")]
    [InlineData("ng-lagos-ibadan")]
    [InlineData("ng-kano-raceway")]
    public void EveryPlaceCanBeReachedAndTheLineHasNoGaps(string id)
    {
        var m = Of(id); var nav = new Navigator(m); var r = new Random(5);
        for (int i = 0; i < 60; i++)
        {
            var a = Somewhere(m, r); var b = Somewhere(m, r); var plan = nav.Plan(a.x, a.z, a.y, a.hx, a.hz, b.x, b.z); Assert.True(plan != null, $"{id}: no way from {a.x:0},{a.z:0} to {b.x:0},{b.z:0}"); Assert.True(plan.Points.Length >= 2);
            for (int k = 1; k < plan.Points.Length; k++) { float dx = plan.Points[k].X - plan.Points[k - 1].X, dz = plan.Points[k].Z - plan.Points[k - 1].Z; Assert.True(plan.Points[k].S >= plan.Points[k - 1].S && plan.Points[k].T >= plan.Points[k - 1].T, "the way runs backwards"); Assert.True(dx * dx + dz * dz < 120f * 120f, $"{id}: a gap of {Math.Sqrt(dx * dx + dz * dz):0} m in the line"); }
            float straight = (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z)); Assert.True(plan.Length > straight * 0.8f - 60f, "shorter than the straight line"); Assert.Equal(NavTurn.Arrive, plan.Steps[plan.Steps.Length - 1].Turn);
        }
    }

    [Fact]
    public void TheWayToAnotherCityLeavesByItsRoadOnTheSideThatLeadsOut()
    {   // the car has to face the way out at the end of the road, or the next map would never come (GateKeeper)
        var net = new RoadNetwork(JsonSerializer.Deserialize<RoadNetworkData>(File.ReadAllText(Fx.Path("road_network.json")), Fx.Opt)); var r = new Random(3); int gates = 0;
        foreach (var route in net.Data.links.SelectMany(l => new[] { l.a.route, l.b.route }).Distinct())
        {
            var m = Of(route); var nav = new Navigator(m);
            foreach (var g in net.GatesOf(route))
            {
                var p = GatePlace.Of(m, g); Assert.True(p != null, g.Link.id); gates++; var to = p.At - p.Out * 6f;
                for (int i = 0; i < 12; i++)
                {
                    var a = Somewhere(m, r); var plan = nav.Plan(a.x, a.z, a.y, a.hx, a.hz, to.X, to.Z, p.Out.X, p.Out.Z); string at = $"{route} by {g.Link.id} from {a.x:0},{a.z:0}"; Assert.True(plan != null, at + ": no way"); if (plan.Length < 120f) continue;
                    var e = plan.At(plan.Length - 2f); var b = plan.At(plan.Length - 42f); float left = p.MetresLeft(new V3(e.X, p.At.Y, e.Z), e.X - b.X, e.Z - b.Z); Assert.True(left >= 0f || (e.X - b.X) * p.Out.X + (e.Z - b.Z) * p.Out.Z > 20f, at + ": the car does not drive out"); Assert.True(left < GatePlace.LeaveMetres, at + $": the way ends {left:0} m before the gate");
                }
            }
        }
        Assert.Equal(net.Data.links.Length * 2, gates);
    }

    [Fact]
    public void TheGuideFollowsTheCarAndNoticesWhenItLeavesTheWay()
    {
        var m = Of("ng-kano-city"); var nav = new Navigator(m); var r = new Random(9); NavPlan plan; do { var a = Somewhere(m, r); var b = Somewhere(m, r); plan = nav.Plan(a.x, a.z, a.y, a.hx, a.hz, b.x, b.z); } while (plan == null || plan.Length < 2500f || plan.TurnRound);
        var g = new NavGuide(); g.Follow(plan); float before = g.Left; var turns = new HashSet<float>(); for (float s = 0f; s < plan.Length - 1f; s += 8f) { var p = plan.At(s); g.Update(p.X, p.Z, 0.5f, 57f); Assert.False(g.Lost); Assert.True(Math.Abs(g.S - s) < 45f, $"the guide thinks {g.S:0} m, the car is at {s:0} m"); Assert.True(g.Left <= before + 45f); before = g.Left; var n = g.Next(out float d); Assert.True(d >= 0f); turns.Add(n.S); }
        var end = plan.At(plan.Length); g.Update(end.X, end.Z, 0.5f, 5f); Assert.True(g.Arrived); Assert.True(turns.Count >= Math.Min(3, plan.Steps.Length));
        g.Follow(plan); var q = plan.At(plan.Length * 0.4f); for (int i = 0; i < 10; i++) g.Update(q.X + 900f, q.Z + 900f, 0.5f, 40f); Assert.True(g.Lost);
    }

    [Fact]
    public void TheWordsAreTheOnesADriverExpects()
    {
        Assert.Equal("0 m", NavWords.Metres(3f)); Assert.Equal("120 m", NavWords.Metres(118f)); Assert.Equal("450 m", NavWords.Metres(462f)); Assert.Equal("1st", NavWords.Ordinal(1)); Assert.Equal("2nd", NavWords.Ordinal(2)); Assert.Equal("3rd", NavWords.Ordinal(3)); Assert.Equal("11th", NavWords.Ordinal(11)); Assert.Equal("22nd", NavWords.Ordinal(22));
        foreach (NavTurn t in Enum.GetValues(typeof(NavTurn))) Assert.False(string.IsNullOrWhiteSpace(NavWords.Of(new NavStep { Turn = t, Exit = 2, Road = "" })));
    }

    [Fact]
    public void TheMapHasEveryRoadTheLandAndThePlaces()
    {
        foreach (var id in new[] { "ng-kano-city", "ng-lagos-island", "ng-lagos-victoria" })
        {
            var m = Of(id); var map = new CityMap(m); Assert.Equal(m.AllCorridors.Count(), map.Strips.Count); foreach (var s in map.Strips) { Assert.InRange(s.Rank, 1, 3); Assert.True(s.Count >= 2); }
            if (m.Spec.water == null || !m.Spec.water.Exists) { Assert.Null(map.Land); continue; }
            double Triangles(List<float> l) { double t = 0; for (int i = 0; i + 5 < l.Count; i += 6) t += Math.Abs(((double)l[i + 2] - l[i]) * ((double)l[i + 5] - l[i + 1]) - ((double)l[i + 4] - l[i]) * ((double)l[i + 3] - l[i + 1])) / 2; return t; }
            double outline = 0; var cut = new List<float>(); foreach (var ring in m.Spec.water.land) { double a = 0; int n = ring.xz.Length / 2; for (int i = 0, j = n - 1; i < n; j = i++) a += (double)ring.xz[j * 2] * ring.xz[i * 2 + 1] - (double)ring.xz[i * 2] * ring.xz[j * 2 + 1]; outline += Math.Abs(a / 2); CityMap.Triangulate(ring.xz, cut); }
            Assert.InRange(Triangles(cut) / outline, 0.999, 1.001); Assert.True(Triangles(map.Land) > outline, "the land goes on beyond the data");
        }
        var specs = Fx.LoadCatalog().props.ToDictionary(p => p.id); PropDef Def(string id) => specs.TryGetValue(id, out var d) ? d : null; var kano = new CityMap(Of("ng-kano-city")); int guard = 0; while (!kano.Step(Def, 8) && guard++ < 100000) { } Assert.True(kano.Done);
        foreach (var kind in new[] { PlaceKind.Fuel, PlaceKind.Worship, PlaceKind.Market, PlaceKind.Hospital, PlaceKind.Warehouse }) { var l = kano.Near(kind, 0f, 0f, 5); Assert.True(l.Count > 0, "Kano has no " + kind); for (int i = 1; i < l.Count; i++) Assert.True(l[i].X * l[i].X + l[i].Z * l[i].Z >= l[i - 1].X * l[i - 1].X + l[i - 1].Z * l[i - 1].Z); }
    }

    [Theory]
    [InlineData("fuel_station", true, PlaceKind.Fuel)]
    [InlineData("mosque_grand", true, PlaceKind.Worship)]
    [InlineData("wholesale", true, PlaceKind.Warehouse)]
    [InlineData("port_shed", true, PlaceKind.Warehouse)]
    [InlineData("lamido_palace", true, PlaceKind.Landmark)]
    [InlineData("christian_centre", true, PlaceKind.Worship)]
    [InlineData("mosque_small", false, PlaceKind.Landmark)]
    [InlineData("house_small", false, PlaceKind.Landmark)]
    public void ABuildingIsWhatItsWordSays(string tag, bool place, PlaceKind kind) { Assert.Equal(place, CityMap.KindOfTag(tag, out var k)); if (place) Assert.Equal(kind, k); }

    [Theory]
    [InlineData("03 - Ade_Ola - Sweet Road (Official Audio).mp3", "Sweet Road", "Ade Ola")]
    [InlineData("Night Drive.m4a", "Night Drive", "")]
    [InlineData("50 Ways [Lyrics].mp3", "50 Ways", "")]
    [InlineData("01 Morning.mp3", "Morning", "")]
    [InlineData("<size=90>big</size>.mp3", "size", "")]
    public void ASongIsCalledWhatItsFileSays(string file, string title, string artist) { SongNames.Split(file, out var t, out var a); if (title == "size") { Assert.DoesNotContain("<", t); Assert.DoesNotContain(">", t); return; } Assert.Equal(title, t); Assert.Equal(artist, a); }

    [Fact]
    public void OnlyPlainFileNamesAreTakenFromTheSongList() { Assert.True(SongNames.SafeFile("lagos-hustle.mp3")); foreach (var bad in new[] { "../x.mp3", "a/b.mp3", "x.exe", "http://x.mp3", "", null, "x.y.mp3" }) Assert.False(SongNames.SafeFile(bad)); Assert.Equal("3:07", SongNames.Time(187.4f)); }
}
