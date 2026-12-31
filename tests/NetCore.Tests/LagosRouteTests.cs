using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ARO.NetCore;
using Xunit;

/// <summary>What every city district must be (docs/LAGOS_CITY.md, docs/ABUJA_CITY.md): a route the player can choose, with its far skyline, its water if it has any, and its buildings on dry ground. One class per district below; T only keeps their caches apart.</summary>
public abstract class CityDistrict<T>
{
    protected abstract string Id { get; } protected abstract string SkylineFile { get; } protected virtual float LongestMain => 13000f;
    protected RouteSpec Load() => JsonSerializer.Deserialize<RouteSpec>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, Id + ".route.json")), Fx.Opt);
    static RouteModel _m; protected RouteModel M => _m ??= RouteModel.Build(Load());
    static Dictionary<string, PropDef> _defs; protected static Dictionary<string, PropDef> Defs => _defs ??= Fx.LoadCatalog().props.ToDictionary(p => p.id);

    static List<FrontagePlacement> _lots; protected List<FrontagePlacement> Lots()
    {
        if (_lots == null) { _lots = new List<FrontagePlacement>(); for (int i = 0; i < M.Spec.frontage.Length; i++) _lots.AddRange(FrontagePlacer.Lots(M, i, 0f, FrontagePlacer.CorridorOf(M, M.Spec.frontage[i]).Length, 1f)); }
        return _lots;
    }

    [Fact] public void ABlockOfBuildingsIsTheSameWhicheverChunkAsksFirst()
    {   // the blocks are worked out once and kept with the model (FrontagePlacer.BlockOf): the order in which the chunks are asked must not show
        var spec = Load(); var one = RouteModel.Build(spec); var two = RouteModel.Build(spec); var p = one.Main.Spline.PositionAt(one.Main.Length * 0.6f); float x0 = (float)System.Math.Floor(p.X / 200f) * 200f, z0 = (float)System.Math.Floor(p.Z / 200f) * 200f;
        string Of(RouteModel m, int i, int j) => string.Join(";", PropScatter.PlaceChunk(m, x0 + i * 200f, z0 + j * 200f, x0 + (i + 1) * 200f, z0 + (j + 1) * 200f).Select(q => $"{q.Prop} {q.Pos.X:R} {q.Pos.Y:R} {q.Pos.Z:R} {q.YawDeg:R}"));
        var a = new Dictionary<(int, int), string>(); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) a[(i, j)] = Of(one, i, j);
        for (int i = 1; i >= -1; i--) for (int j = 1; j >= -1; j--) Assert.Equal(a[(i, j)], Of(two, i, j));
        Assert.Contains(a.Values, v => v.Contains("lagos_") || v.Contains("abuja_") || v.Contains("kaduna_") || v.Contains("lokoja_") || v.Contains("yola_") || v.Contains("port_"));
    }

    [Fact]
    public void TheRouteIsValidAndItsNetworkIsSound()
    {
        Assert.Empty(RouteSpecValidator.Validate(Load(), Defs.Keys.ToHashSet())); Assert.Empty(PropCatalogValidator.Validate(Fx.LoadCatalog())); Assert.Empty(M.CheckNetwork());
        Assert.InRange(M.Main.Length, 9000f, LongestMain); Assert.True(M.AllCorridors.Count() >= 60);
    }

    [Fact]
    public void NoBuildingStandsInTheWaterOrInAnother()
    {
        var all = Lots();
        Assert.True(all.Count > 1200, all.Count + " buildings");
        if (M.Water != null) foreach (var p in all) { var c = new float[8]; p.Corners(c); for (int i = 0; i < 4; i++) Assert.True(M.Water.Shore(c[i * 2], c[i * 2 + 1]) > 0f, p.Prop + " of " + p.Rule + " stands in the water"); }
        var cells = all.GroupBy(p => ((int)Math.Floor(p.X / 80f), (int)Math.Floor(p.Z / 80f))).ToDictionary(g => g.Key, g => g.ToList()); int hits = 0; string first = "";
        foreach (var kv in cells) for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (cells.TryGetValue((kv.Key.Item1 + i, kv.Key.Item2 + j), out var near))
                        foreach (var p in kv.Value) foreach (var q in near) if ((p.X, p.Z).CompareTo((q.X, q.Z)) < 0 && FrontagePlacement.Overlap(p, q, -0.3f)) { hits++; if (first == "") first = p.Prop + " (" + p.Rule + ") and " + q.Prop + " (" + q.Rule + ") at " + p.X.ToString("0") + ", " + p.Z.ToString("0"); }
        Assert.True(hits == 0, hits + " pairs of buildings overlap, first: " + first);
    }

    [Fact]
    public void NoBuildingOfTheBackdropStandsNearARoad()
    {   // they are drawn all the time in their simplest shape; in the real game of 2026-12-27 Lagos Island's stood in the middle of the port's roads
        foreach (var q in M.Spec.skyline.Where(q => q.beyond)) for (int i = 0; i + 3 < q.at.Length; i += 4) foreach (var c in M.AllCorridors) for (float s = 0f; s <= c.Length; s += 30f) { var p = c.Spline.PositionAt(s); float dx = p.X - q.at[i], dz = p.Z - q.at[i + 2]; Assert.True(dx * dx + dz * dz > 120f * 120f, q.prop + " beside " + c.Id + " at " + s); }
    }

    /// <summary>The flat sheet of far land covers exactly the land and stays light (a finely drawn river bank once made two million triangles of it).</summary>
    [Fact]
    public void TheFarLandIsWholeAndLight()
    {
        if (M.Water == null) return; var far = ShoreGeometry.FarLand(M); Assert.True(far.Validate(out var err), err); Assert.InRange(far.TriangleCount, 500, 45000); var t = far.Triangles[TerrainSub.Ground]; double area = 0;
        for (int i = 0; i < t.Count; i += 3) { V3 a = far.Vertices[t[i]], b = far.Vertices[t[i + 1]], c = far.Vertices[t[i + 2]]; double y = MeshBuffers.Cross(b - a, c - a).Y * 0.5; Assert.True(y > 0, "a piece faces down"); area += y; }
        double land = 0; foreach (var r in M.Water.Spec.land) for (int n = r.xz.Length / 2, k = 0; k < n; k++) { int j = (k + 1) % n; land -= 0.5 * ((double)r.xz[k * 2] * r.xz[j * 2 + 1] - (double)r.xz[j * 2] * r.xz[k * 2 + 1]); }
        Assert.InRange(area / land, 0.985, 1.0005);
    }

    protected int Placed(Func<string, bool> f) => Lots().Count(p => f(p.Prop));

    /// <summary>The far skyline in the route file is exactly what the game places, so a building never jumps when its chunk loads. After a layout change: ARO_WRITE_SKYLINE=1 dotnet test, then run the city's plan (tools/cities/*.py) again.</summary>
    [Fact]
    public void TheFarSkylineIsWhatTheGamePlaces()
    {
        var want = Skyline(M, Defs); if (Environment.GetEnvironmentVariable("ARO_WRITE_SKYLINE") == "1") { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, SkylineFile), JsonSerializer.Serialize(want.Select(k => new { prop = k.Key, at = k.Value }))); return; }
        var have = Load().skyline.Where(s => !s.beyond).ToDictionary(s => s.prop, s => s.at); Assert.Equal(want.Keys.OrderBy(k => k, StringComparer.Ordinal), have.Keys.OrderBy(k => k, StringComparer.Ordinal));
        foreach (var k in want) { Assert.Equal(k.Value.Count, have[k.Key].Length); for (int i = 0; i < k.Value.Count; i++) Assert.True(Math.Abs(k.Value[i] - have[k.Key][i]) < 0.6f, k.Key + " value " + i); }
        if (M.Water != null) foreach (var s in Load().skyline.Where(s => s.beyond)) for (int i = 0; i < s.at.Length; i += 4) Assert.True(M.Water.Shore(s.at[i], s.at[i + 2]) > 20f, s.prop + " of the far shore stands in the water");
    }

    public static SortedDictionary<string, List<float>> Skyline(RouteModel m, Dictionary<string, PropDef> defs)
    {
        var res = new SortedDictionary<string, List<float>>(StringComparer.Ordinal);
        foreach (var (x, z) in Chunks(Bounds(m))) foreach (var q in PropScatter.PlaceChunk(m, x, z, x + 200f, z + 200f, 1f))
            {
                var d = defs[q.Prop]; if (d.category != "buildings" || (d.heightM < 24f && !q.Prop.StartsWith("lmk_"))) continue; if (!res.TryGetValue(q.Prop, out var l)) res[q.Prop] = l = new List<float>();
                l.Add((float)Math.Round(q.Pos.X, 1)); l.Add((float)Math.Round(q.Pos.Y, 2)); l.Add((float)Math.Round(q.Pos.Z, 1)); l.Add((float)Math.Round(q.YawDeg, 0));
            }
        return res;
    }
    static (float x0, float z0, float x1, float z1) Bounds(RouteModel m)
    {
        float x0 = 1e9f, z0 = 1e9f, x1 = -1e9f, z1 = -1e9f; foreach (var c in m.AllCorridors) for (float s = 0f; s < c.Length; s += 50f) { var p = c.Spline.PositionAt(s); x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); }
        return (x0, z0, x1, z1);
    }
    static IEnumerable<(float, float)> Chunks((float x0, float z0, float x1, float z1) b) { for (int i = (int)Math.Floor(b.x0 / 200f) - 1; i <= b.x1 / 200f + 1; i++) for (int j = (int)Math.Floor(b.z0 / 200f) - 1; j <= b.z1 / 200f + 1; j++) yield return (i * 200f, j * 200f); }
}

/// <summary>The districts of Lagos stand round the lagoon and are reached over it.</summary>
public abstract class LagosDistrict<T> : CityDistrict<T>
{
    protected abstract float OnTheBridge { get; }

    [Fact]
    public void TheBridgeStandsOverWaterAndEveryOtherRoadIsDry()
    {
        Assert.True(M.HasLevels); var p = M.Main.Spline.PositionAt(OnTheBridge); Assert.True(M.Water.Shore(p.X, p.Z) < 0f); Assert.True(p.Y > M.Water.Spec.level + 6f); Assert.Equal(M.Water.Spec.bed, M.Terrain.NaturalAt(p.X, p.Z), 1);
        foreach (var r in M.Rings) Assert.True(M.Water.Shore(r.Cx, r.Cz) > 0f, r.Id);
        int ground = 0; foreach (var c in M.AllCorridors) for (float s = 5f; s < c.Length; s += 25f) { if (c.InBridge(s, out _)) continue; var q = c.Spline.PositionAt(s); ground++; Assert.True(q.Y > M.Water.Spec.level + 1f && M.Water.OnLand(q.X, q.Z), c.Id + " at " + s + " runs on the ground in the water"); }
        Assert.True(ground > 1000);
    }
}

/// <summary>Lagos Island and the Third Mainland Bridge (tools/cities/lagos.py).</summary>
public class LagosRouteTests : LagosDistrict<LagosRouteTests>
{
    protected override string Id => "ng-lagos-island"; protected override string SkylineFile => "lagos_skyline.json"; protected override float OnTheBridge => 2200f;

    [Fact]
    public void TheIslandHasItsTowersChurchesAndMosques()
    {
        Assert.Equal(1, Placed(k => k == "lmk_lagos_cathedral_marina_a")); Assert.Equal(1, Placed(k => k == "lmk_lagos_central_mosque_a")); Assert.True(Placed(k => k.Contains("_tower_")) >= 200, "towers");
        Assert.True(Placed(k => k.Contains("church") || k.Contains("chapel")) >= 25, "churches"); Assert.True(Placed(k => k.Contains("mosque")) >= 12, "mosques"); Assert.True(Placed(k => Defs[k].heightM > 25f) > 400, "tall buildings");
    }
}

/// <summary>Lekki, the Link Bridge, Ikoyi and Victoria Island (tools/cities/lagos_vi.py).</summary>
public class LagosVictoriaTests : LagosDistrict<LagosVictoriaTests>
{
    protected override string Id => "ng-lagos-victoria"; protected override string SkylineFile => "lagos_vi_skyline.json"; protected override float OnTheBridge => 1900f;

    [Fact]
    public void TheDistrictHasItsBridgesTowersChurchesAndMosques()
    {
        Assert.Equal(2, M.Spec.bridges.Length); Assert.True(Placed(k => k.Contains("_tower_")) >= 300, "towers"); Assert.True(Placed(k => k.Contains("church") || k.Contains("chapel")) >= 25, "churches"); Assert.True(Placed(k => k.Contains("mosque")) >= 12, "mosques");
        Assert.True(Placed(k => k.Contains("villa") || k.Contains("duplex")) >= 300, "homes");
    }
}

/// <summary>Eko Bridge, Apapa and the port (tools/cities/apapa.py).</summary>
public class LagosApapaTests : LagosDistrict<LagosApapaTests>
{
    protected override string Id => "ng-lagos-apapa"; protected override string SkylineFile => "lagos_apapa_skyline.json"; protected override float OnTheBridge => 1500f;

    [Fact]
    public void ThePortHasItsStacksShedsCranesAndShips()
    {
        Assert.True(Placed(k => k.StartsWith("port_stack_")) >= 400, "stacks " + Placed(k => k.StartsWith("port_stack_"))); Assert.True(Placed(k => k == "port_shed_a") >= 20, "sheds"); Assert.True(Placed(k => k.Contains("warehouse") || k.Contains("factory")) >= 100, "warehouses");
        Assert.True(M.Spec.props.Count(p => p.prop == "port_crane_harbour_a") >= 8); Assert.True(M.Spec.fleets.Count(f => f.kind == "ship") >= 4); Assert.True(M.Spec.fleets.Count(f => f.kind == "boat") >= 6); Assert.Contains(M.Spec.sites, s => s.id == "loading_yard");
    }
}

/// <summary>What moves beside the roads, and the bad stretches on them (Fleet.cs, docs/LAGOS_PORT_AND_RAIL.md).</summary>
public class FleetTests
{
    static readonly Dictionary<string, RouteModel> Models = new Dictionary<string, RouteModel>();
    static RouteModel Of(string id) { lock (Models) return Models.TryGetValue(id, out var m) ? m : Models[id] = RouteModel.Build(JsonSerializer.Deserialize<RouteSpec>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, id + ".route.json")), Fx.Opt)); }

    [Theory] [InlineData("ng-lagos-apapa")] [InlineData("ng-lagos-island")]
    public void NoTrainOrTrackIsEverInAPlayersWay(string id)
    {   // the owner's rule: "no railway should block user". Every pier and station stands clear of every road, and every road under the line has at least RailSpec.Clearance of headroom
        var m = Of(id); Assert.NotEmpty(m.Spec.rails); Assert.Empty(Railway.Conflicts(m)); var pieces = new List<Fleet.Piece>();
        foreach (var f in m.Spec.fleets.Where(f => f.kind == "train"))
        {
            var fleet = new Fleet(f); var line = new Course(m.Spec.rails[0].path, false); Assert.True(f.y > m.Spec.rails[0].y + m.Spec.rails[0].under);
            for (double t = 0; t < fleet.Cycle; t += 7.0) { pieces.Clear(); fleet.At(t, pieces); foreach (var q in pieces) { line.Nearest(q.Pos.X, q.Pos.Z, out float d); Assert.InRange(d, 0f, 3.2f); Assert.Equal(f.y, q.Pos.Y, 3); } }      // always on its track
        }
    }

    [Theory] [InlineData("ng-lagos-apapa")] [InlineData("ng-lagos-island")] [InlineData("ng-portharcourt-city")]
    public void ShipsAndBoatsStayOnTheWater(string id)
    {
        var m = Of(id); var pieces = new List<Fleet.Piece>();
        foreach (var f in m.Spec.fleets.Where(f => f.kind != "train"))
        {
            var fleet = new Fleet(f); float room = f.kind == "ship" ? 15.6f : 12f;
            for (double t = 0; t < Math.Min(3600.0, fleet.Cycle + 1); t += 3.0) { pieces.Clear(); fleet.At(t, pieces); foreach (var q in pieces) Assert.True(m.Water.Shore(q.Pos.X, q.Pos.Z) < -room, f.id + " touches the shore at " + q.Pos.X.ToString("0") + ", " + q.Pos.Z.ToString("0")); }
        }
    }

    [Fact]
    public void ATrainHaltsAtItsStationsAndKeepsItsLength()
    {
        var m = Of("ng-lagos-apapa"); var spec = m.Spec.fleets.First(f => f.id == "train_out"); var fleet = new Fleet(spec); var pieces = new List<Fleet.Piece>(); var halts = new HashSet<int>(); float last = fleet.FrontAt(0);
        for (double t = 0; t < fleet.Cycle; t += 0.5)
        {
            float s = fleet.FrontAt(t); Assert.True(Math.Abs(s - last) <= spec.speed * 0.5f + 0.1f, "it jumps at " + t); last = s; if (fleet.Standing(t)) halts.Add((int)Math.Round(s));
            pieces.Clear(); fleet.At(t, pieces); for (int i = 1; i < pieces.Count; i++) { float dx = pieces[i].Pos.X - pieces[i - 1].Pos.X, dz = pieces[i].Pos.Z - pieces[i - 1].Pos.Z; Assert.InRange((float)Math.Sqrt(dx * dx + dz * dz), 19.0f, 19.8f); }
        }
        foreach (var stop in spec.stops) Assert.Contains(halts, h => Math.Abs(h - stop) <= 1); Assert.Equal(fleet.FrontAt(123.4), new Fleet(spec).FrontAt(123.4 + fleet.Cycle), 1);      // the same for every player, and again every round
    }

    [Fact]
    public void PassengersWalkAtTheStationAndOffTheRoads()
    {
        var m = Of("ng-lagos-apapa"); var defs = Fx.LoadCatalog().props.ToDictionary(p => p.id); var st = Railway.Pieces(m.Spec).First(p => p.Origin == "st_theatre"); float x0 = (float)Math.Floor(st.Pos.X / 200f) * 200f, z0 = (float)Math.Floor(st.Pos.Z / 200f) * 200f;
        var crowd = CrowdPlanner.PlaceChunk(m, PropScatter.PlaceChunk(m, x0, z0, x0 + 200f, z0 + 200f), id => defs.TryGetValue(id, out var d) ? d : null, x0, z0, x0 + 200f, z0 + 200f).Where(a => a.Source.StartsWith("station:")).ToList();
        Assert.True(crowd.Count(a => a.Walks) >= 6); Assert.True(crowd.Count(a => !a.Walks) >= 10);
        foreach (var a in crowd) for (double t = 0; t < 200; t += 5) { a.At(t, out var p, out _, out _); Assert.True(CrowdPlanner.OffRoad(m, p.X, p.Z, 0.5f), "a passenger on the road"); Assert.InRange(p.Y, m.Terrain.HeightAt(p.X, p.Z) - 0.4f, st.Pos.Y + 13.8f); }
    }

    [Fact]
    public void TheBadStretchesAreThereForTheVehicleToFeel()
    {
        var m = Of("ng-lagos-apapa"); Assert.True(m.Spec.troubles.Length >= 3); Assert.Contains(m.Spec.troubles, t => t.kind == "works"); var t0 = m.Spec.troubles.First(t => t.kind == "broken" && t.severity == 3);
        Assert.Equal(3, RoadTroubles.At(m.Spec, "", (t0.from + t0.to) / 2)); Assert.Equal(0, RoadTroubles.At(m.Spec, "", t0.from - 30f)); Assert.Equal(0, RoadTroubles.At(m.Spec, "burma_0", (t0.from + t0.to) / 2));
        int laid = 0; for (float s = t0.from; s < t0.to; s += 60f) { var p = m.Main.Spline.PositionAt(s); foreach (var q in PropScatter.PlaceChunk(m, p.X - 100f, p.Z - 100f, p.X + 100f, p.Z + 100f)) if (q.Prop.StartsWith("works_broken_road")) { laid++; Assert.True(m.Main.Spline.Nearest(q.Pos.X, q.Pos.Z, 40f, out float at, out float lat, out _)); Assert.InRange(at, t0.from - 6f, m.Spec.troubles.Max(t => t.to) + 6f); Assert.True(Math.Abs(lat) < m.Main.SectionAt(at).PavedHalfWidth); } }
        Assert.True(laid > 40);
    }

    [Fact]
    public void ARouteWithoutThemIsUntouched() { var m = Of("ng-abuja-central"); Assert.Empty(m.RailPieces); Assert.Same(m.Spec.skyline, Railway.WithRails(m.Spec)); Assert.Equal(0, RoadTroubles.At(m.Spec, "", 100f)); }
}

/// <summary>The packed route files the game ships (PackedText.cs) against the readable ones.</summary>
public class PackedTextTests
{
    [Theory] [InlineData("ng-lagos-island")] [InlineData("ng-lagos-victoria")] [InlineData("ng-lagos-apapa")] [InlineData("ng-kano-city-e1")] [InlineData("ng-kano-city-f1")] [InlineData("ng-kano-city-p1")] [InlineData("ng-kano-e5-roundabouts")] [InlineData("ng-abuja-central")] [InlineData("ng-kaduna-city")] [InlineData("ng-lokoja-city")] [InlineData("ng-portharcourt-city")]
    public void TheShippedFileIsTheReadableOne(string id)
    {
        string F(string ext) => Path.Combine(AppContext.BaseDirectory, id + ".route" + ext); var packed = File.ReadAllBytes(F(".bytes")); Assert.True(PackedText.IsPacked(packed)); Assert.Equal(File.ReadAllText(F(".json")), PackedText.Read(packed));
        Assert.True(packed.Length < 110_000, id + " is " + packed.Length + " bytes packed");
        packed[packed.Length / 2] ^= 0x55; Assert.ThrowsAny<Exception>(() => PackedText.Read(packed));
    }

    [Fact]
    public void EveryKindOfBlockUnpacksAndPlainTextPassesThrough()
    {
        var rnd = new Random(5); var noise = new byte[70000]; rnd.NextBytes(noise);
        foreach (var data in new[] { new byte[0], System.Text.Encoding.UTF8.GetBytes("Lagos"), System.Text.Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("Third Mainland Bridge ", 4000))), noise })
            foreach (var level in new[] { System.IO.Compression.CompressionLevel.NoCompression, System.IO.Compression.CompressionLevel.Fastest, System.IO.Compression.CompressionLevel.Optimal })
            { var ms = new MemoryStream(); using (var z = new System.IO.Compression.GZipStream(ms, level, true)) z.Write(data, 0, data.Length); if (ms.Length > 18) Assert.Equal(data, PackedText.Unzip(ms.ToArray())); }
        Assert.Equal("{\"a\":1}", PackedText.Read(System.Text.Encoding.UTF8.GetBytes("{\"a\":1}"))); Assert.Equal("é", PackedText.Read(new byte[] { 0xEF, 0xBB, 0xBF, 0xC3, 0xA9 }));
    }
}

/// <summary>Open water (Water.cs), the far shell and the loading-map areas (AreaPlan.cs), on small made-up cases.</summary>
public class WaterAndAreaTests
{
    static RouteSpec Square(float bank = 7f) { var s = Fx.Clone(Fx.LoadRoute()); s.water = new WaterSpec { level = -20f, bed = -25f, bank = bank, land = new[] { new LandRing { xz = new[] { -500f, -500f, -500f, 500f, 500f, 500f, 500f, -500f } } } }; return s; }

    [Fact]
    public void TheShoreIsMeasuredFromTheOutline()
    {
        var w = new WaterModel(Square().water); Assert.True(w.OnLand(0f, 0f)); Assert.False(w.OnLand(600f, 0f)); Assert.Equal(10f, w.Shore(490f, 0f), 2); Assert.Equal(-10f, w.Shore(510f, 0f), 2); Assert.Equal(WaterModel.Reach, w.Shore(0f, 0f), 2); Assert.Equal(-WaterModel.Reach, w.Shore(2000f, 2000f), 2);
        Assert.Equal(5f, w.Ground(5f, 400f, 0f), 3); Assert.Equal(-25f, w.Ground(5f, 505f, 0f), 3); Assert.InRange(w.Ground(5f, 497f, 0f), -24f, 4f);
    }

    [Fact]
    public void OutlinesMustRunClockwiseAndTheBedLieBelowTheLevel()
    {
        var s = Square(); var e = new List<string>(); WaterModel.Validate(s, e); Assert.Empty(e); s.water.land[0].xz = new[] { -500f, -500f, 500f, -500f, 500f, 500f, -500f, 500f }; WaterModel.Validate(s, e); Assert.Single(e); s.water.bed = -20f; e.Clear(); WaterModel.Validate(s, e); Assert.Equal(2, e.Count);
        e.Clear(); WaterModel.Validate(new RouteSpec { water = new WaterSpec() }, e); Assert.Empty(e);
    }

    [Fact]
    public void AnOutlineIsFilledExactlyOnceAndFacesUp()
    {
        var p = new[] { 0f, 0f, 0f, 100f, 40f, 100f, 40f, 40f, 100f, 40f, 100f, 0f }; double area = 0; foreach (var (a, b, c) in ShoreGeometry.Triangulate(p)) { double t = 0.5 * ((p[b * 2] - p[a * 2]) * (p[c * 2 + 1] - p[a * 2 + 1]) - (p[b * 2 + 1] - p[a * 2 + 1]) * (p[c * 2] - p[a * 2])); Assert.True(t < 0); area -= t; }
        Assert.Equal(100 * 40 + 40 * 60 + 0.0, area, 1);
    }

    [Fact]
    public void TheWallAndQuayOfLagosAreWholeMeshesFacingOutward()
    {
        var m = RouteModel.Build(JsonSerializer.Deserialize<RouteSpec>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ng-lagos-island.route.json")), Fx.Opt)); int tris = 0;
        for (float x = -1600f; x < 1200f; x += 200f) for (float z = -2200f; z < 1000f; z += 200f)
            {
                var mb = ShoreGeometry.BuildChunk(m, x, z, x + 200f, z + 200f, new V3(x, 0f, z)); if (mb.IsEmpty) continue; Assert.True(ShoreGeometry.Touches(m, x, z, x + 200f, z + 200f)); Assert.True(mb.Validate(out var err), err); tris += mb.TriangleCount;
                var t = mb.Triangles[RoadSub.Sidewalk]; for (int i = 0; i < t.Count; i += 3) Assert.True(mb.TriangleNormal(t[i], t[i + 1], t[i + 2]).Y >= 0f);
            }
        Assert.True(tris > 2000); var far = ShoreGeometry.FarLand(m); Assert.True(far.Validate(out var fe), fe); var ft = far.Triangles[TerrainSub.Ground]; for (int i = 0; i < ft.Count; i += 3) Assert.True(far.TriangleNormal(ft[i], ft[i + 1], ft[i + 2]).Y > 0f);
    }

    [Fact]
    public void AFarBuildingKeepsItsSizeOnTheScreenAndItsPlaceInTheOrder()
    {
        Assert.Equal(1f, FarShell.Scale(500f, 1500f)); float last = 0f;
        for (float d = 100f; d < 9000f; d += 50f) { float at = d * FarShell.Scale(d, 1500f); Assert.True(at > last && at < 1500f * FarShell.End + 0.1f, d + " m is drawn at " + at); last = at; }
    }

    [Fact]
    public void TheLoadingMapComesUpInCitiesAndNotOnASingleRoad()
    {
        Assert.Equal(0f, AreaPlan.MetresOf(Fx.LoadRoute())); Assert.Equal(AreaPlan.DefaultMetres, AreaPlan.MetresOf(new RouteSpec { roads = new RoadSpec[80] })); Assert.Equal(900f, AreaPlan.MetresOf(new RouteSpec { areaMetres = 900f })); Assert.Equal(AreaPlan.MinMetres, AreaPlan.MetresOf(new RouteSpec { areaMetres = 10f }));
        var at = new V3(100f, 0f, 100f); var c = AreaPlan.Centre(at, 0f, 2f, 1500f); Assert.Equal(100f, c.X, 2); Assert.Equal(595f, c.Z, 1); Assert.False(AreaPlan.Leaves(at, c, 1500f)); Assert.True(AreaPlan.Leaves(new V3(100f, 0f, 2100f), c, 1500f)); Assert.Equal(at.X, AreaPlan.Centre(at, 0f, 0f, 1500f).X);
        Assert.True(AreaPlan.Radius(1500f, 3, 200f) >= 1500f + 600f);
    }
}
