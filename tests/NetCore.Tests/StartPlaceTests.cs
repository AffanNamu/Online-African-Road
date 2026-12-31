using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ARO.NetCore;
using Xunit;
using Xunit.Abstractions;

/// <summary>
/// Looks for the best plot of a world once; its answer is kept in Resources/Routes/start_places.json. To choose again (a new city, a changed road):
///   ARO_WRITE_START_PLACES=1 dotnet test --filter Find_the_places     (add ARO_ROUTE_DIR=folder to read routes from another folder)
/// A line written by hand stays: the finder only fills in worlds that have none, unless ARO_WRITE_START_PLACES=all.
/// </summary>
static class StartPlaceFinder
{
    static readonly string[] Houses = { "house", "villa", "bungalow", "duplex", "mansion", "semidetached", "apartments", "tenement", "compound", "lowcost" }, Work = { "warehouse", "factory", "depot", "workshop", "container", "port_", "market" };

    public static StartPlaceSpec Find(Func<RouteSpec> load, string kind, List<StartPlaceSpec> already, out string why)
    {
        var bare = RouteModel.Build(load()); var defs = Fx.LoadCatalog().props.ToDictionary(p => p.id); var start = bare.Main.Spline.PositionAt(0f); var ranked = new List<(float score, StartPlaceSpec p)>();
        float gateU = kind == StartPlaces.Depot ? StartPlaces.DepotGateU : StartPlaces.HomeGateU, w = kind == StartPlaces.Depot ? StartPlaces.DepotW : StartPlaces.HomeW;
        foreach (var c in bare.AllCorridors)
        {
            if (c.IsRing || c.Length < 260f) continue;
            float edge = c.IsMain ? Math.Min(320f, c.Length * 0.2f) : 120f;          // not where a player comes into the map or leaves it
            for (float s = edge; s < c.Length - edge; s += 15f)
                foreach (int side in new[] { 1, -1 })
                {
                    var sec = c.SectionAt(s); if (side < 0 && (sec.HasMedian || sec.Spec.lanesPerDirection > 1)) continue;       // a divided or wide road is joined on its right
                    float half = float.MaxValue, most = 0f; for (float d = -w * 0.6f; d <= w * 0.6f; d += 6f) { float h = c.HalfFormationAt(s + d); half = Math.Min(half, h); most = Math.Max(most, h); }
                    if (most - half > 0.3f || c.Runs[c.RunIndexAt(s)].Section != c.Runs[c.RunIndexAt(s - 45f)].Section || c.Runs[c.RunIndexAt(s)].Section != c.Runs[c.RunIndexAt(s + 45f)].Section) continue;
                    c.Spline.FrameAt(s - 45f, out var p0, out var f0, out _); c.Spline.FrameAt(s + 45f, out var p1, out var f1, out _); if (f0.X * f1.X + f0.Z * f1.Z < 0.9992f || Math.Abs(p1.Y - p0.Y) > 1.1f) continue;      // straight and level
                    if (c.InBridge(s - 60f, out _) || c.InBridge(s, out _) || c.InBridge(s + 60f, out _)) continue;
                    var p = new StartPlaceSpec { route = bare.Spec.routeId, kind = kind, corridor = c.IsMain ? "" : c.Id, s = (float)Math.Round(s), side = side, half = (float)Math.Round(most, 2) };
                    var plate = SitePlate.Place(bare, StartPlaces.Plate(p)); if (Trouble(bare, plate, c) != null) continue;
                    if (already.Any(a => Gap(bare, a, plate) < 130f)) continue;
                    var at = bare.Main.Spline.PositionAt(0f); float far = (float)Math.Sqrt((plate.Cx - at.X) * (plate.Cx - at.X) + (plate.Cz - at.Z) * (plate.Cz - at.Z));
                    ranked.Add((-far / 900f - (sec.Spec.lanesPerDirection > 2 ? 0.6f : 0f), p));
                }
        }
        // the neighbourhood decides among the plots that fit: a home among homes, a depot among halls. Looking at it costs time, so only at plots spread over the map
        var look = new List<(float score, StartPlaceSpec p)>(); var seen = new HashSet<(int, int, string)>();
        foreach (var r in ranked.OrderByDescending(r => r.score))
        {
            var plate = SitePlate.Place(bare, StartPlaces.Plate(r.p)); if (!seen.Add(((int)(plate.Cx / 220f), (int)(plate.Cz / 220f), ""))) continue; if (look.Count >= 90) break;
            int homes = 0, work = 0, all = 0;
            foreach (var i in PropScatter.PlaceChunk(bare, plate.Cx - 130f, plate.Cz - 130f, plate.Cx + 130f, plate.Cz + 130f)) { if (!defs.TryGetValue(i.Prop, out var d) || d.category != "buildings") continue; all++; if (Houses.Any(i.Prop.Contains)) homes++; if (Work.Any(i.Prop.Contains)) work++; }
            look.Add((r.score + (kind == StartPlaces.Home ? Math.Min(homes, 14) * 0.45f - work * 0.3f : Math.Min(work, 5) * 0.9f) + Math.Min(all, 20) * 0.06f, r.p));
        }
        foreach (var r in look.OrderByDescending(r => r.score))
            if ((why = Check(load, already.Concat(new[] { r.p }).ToArray(), defs)) == null) { why = $"score {r.score:F1} of {look.Count} looked at, {ranked.Count} that fit"; return r.p; }
        why = ranked.Count + " plots fit the road, none passed the last look"; return null;
    }

    static float Gap(RouteModel m, StartPlaceSpec a, SitePlate b) { var p = SitePlate.Place(m, StartPlaces.Plate(a)); return (float)Math.Sqrt((p.Cx - b.Cx) * (p.Cx - b.Cx) + (p.Cz - b.Cz) * (p.Cz - b.Cz)); }

    /// <summary>What is wrong with a plate on this ground: another road, a site, an island, a slope.</summary>
    public static string Trouble(RouteModel m, SitePlate a, RoadCorridor own)
    {
        for (float u = -a.HalfW; u <= a.HalfW + 0.01f; u += a.HalfW / 5f)
            for (float v = -a.HalfD; v <= a.HalfD + 0.01f; v += a.HalfD / 5f)
            {
                var w = a.ToWorld(u, v);
                foreach (var c in m.CorridorsNear(w.X, w.Z))
                {
                    if (!c.Spline.Nearest(w.X, w.Z, c.MaxFormationHalf + 14f, out float s, out float lat, out _)) continue; float free = Math.Abs(lat) - c.HalfFormationAt(s);
                    if (c == own ? free < -0.7f : free < 10f) return "road " + c.Id;
                }
                if (m.Terrain.Water != null && m.Terrain.Water.Shore(w.X, w.Z) < 25f) return "water";
                foreach (var i in m.Islands) if (i.Contains(w.X, w.Z, 12f)) return "island";
                foreach (var p in m.Sites) if (p.Id != a.Id && p.Contains(w.X, w.Z, 8f)) return "site " + p.Id;
                if (Math.Abs(m.Terrain.HeightAt(w.X, w.Z) - a.BaseY) > 2.2f && v < a.HalfD - 8f) return "slope";
            }
        return null;
    }

    /// <summary>The whole check, on the world as the game builds it. Null when the places are good.</summary>
    public static string Check(Func<RouteSpec> load, StartPlaceSpec[] places, Dictionary<string, PropDef> defs)
    {
        var spec = load(); if (StartPlaces.AddTo(spec, new StartPlacesFile { places = places }) == 0) return "no place added"; var errors = RouteSpecValidator.Validate(spec, new HashSet<string>(defs.Keys)); if (errors.Count > 0) return string.Join("; ", errors);
        RouteModel m; try { m = RouteModel.Build(spec); } catch (ArgumentException e) { return e.Message; }
        foreach (var pl in places.Where(p => p.route == spec.routeId))
        {
            var plate = StartPlaces.PlateOf(m, pl.kind); var own = pl.corridor == "" ? m.Main : m.CorridorById(pl.corridor); if (plate == null) return "no plate"; var t = Trouble(m, plate, own); if (t != null) return pl.kind + ": " + t;
            float r = plate.HalfW + plate.HalfD + 40f; var near = PropScatter.PlaceChunk(m, plate.Cx - r, plate.Cz - r, plate.Cx + r, plate.Cz + r);
            foreach (var i in near)
            {   // no building of the roadside stands on the plate or in its gate
                if (!defs.TryGetValue(i.Prop, out var d) || i.Origin != null && i.Origin.StartsWith(plate.Id + "/", StringComparison.Ordinal)) continue; float a = i.YawDeg * (float)Math.PI / 180f, hw = d.widthM * i.Scale * 0.5f, hd = d.depthM * i.Scale * 0.5f; if (d.category == "vegetation" || d.category == "lights") { hw = Math.Min(hw, 0.6f); hd = Math.Min(hd, 0.6f); }
                for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++)
                    {
                        float lx = x * hw / 2f, lz = z * hd / 2f, wx = i.Pos.X + (float)Math.Cos(a) * lx + (float)Math.Sin(a) * lz, wz = i.Pos.Z - (float)Math.Sin(a) * lx + (float)Math.Cos(a) * lz; plate.ToLocal(wx, wz, out float u, out float v);
                        float gate = pl.kind == StartPlaces.Depot ? StartPlaces.DepotGateU : StartPlaces.HomeGateU, gh = pl.kind == StartPlaces.Depot ? StartPlaces.DepotGateHalf : StartPlaces.HomeGateHalf;
                        if (Math.Abs(u) < plate.HalfW - 0.1f && Math.Abs(v) < plate.HalfD - 0.1f || v > 0f && v < plate.HalfD + own.HalfFormationAt(pl.s) && Math.Abs(u - gate) < gh + 0.5f) return $"{pl.kind}: {i.Prop} stands in the way at u={u:F1} v={v:F1}";
                    }
            }
            for (int k = 0; k < StartPlaces.Spots(m, pl.kind).Count; k++)
            {   // the way out has no step a wheel would feel as a wall
                var way = StartPlaces.WayOut(m, pl.kind, k); for (int j = 1; j < way.Count; j++) { float run = (float)Math.Sqrt((way[j].X - way[j - 1].X) * (way[j].X - way[j - 1].X) + (way[j].Z - way[j - 1].Z) * (way[j].Z - way[j - 1].Z)), rise = Math.Abs(way[j].Y - way[j - 1].Y); if (rise > 0.17f || rise > 0.4f * run + 0.08f) return $"{pl.kind}: a step of {rise:F2} m on the way out of spot {k} at {j} of {way.Count}"; }
            }
        }
        return null;
    }
}

public class StartPlaceTests
{
    readonly ITestOutputHelper _out; public StartPlaceTests(ITestOutputHelper o) { _out = o; }
    static string Source => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../Assets/_Project/Resources/Routes/start_places.json"));
    static StartPlacesFile File1 => File.Exists(Fx.Path("start_places.json")) ? JsonSerializer.Deserialize<StartPlacesFile>(File.ReadAllText(Fx.Path("start_places.json")), Fx.Opt) : new StartPlacesFile();
    static RouteSpec Load(string id) => JsonSerializer.Deserialize<RouteSpec>(File.ReadAllText(Path.Combine(Environment.GetEnvironmentVariable("ARO_ROUTE_DIR") ?? AppContext.BaseDirectory, id + ".route.json")), Fx.Opt);
    public static IEnumerable<object[]> Worlds() => DriveRegions.All.Where(r => !r.Race).Select(r => new object[] { r.RouteId });

    [Fact]
    public void Find_the_places()
    {
        var how = Environment.GetEnvironmentVariable("ARO_WRITE_START_PLACES"); if (string.IsNullOrEmpty(how)) return;
        var f = File.Exists(Source) ? JsonSerializer.Deserialize<StartPlacesFile>(File.ReadAllText(Source), Fx.Opt) : new StartPlacesFile(); var l = f.places.ToList(); var dir = Environment.GetEnvironmentVariable("ARO_ROUTE_DIR"); var only = Environment.GetEnvironmentVariable("ARO_ROUTE");
        var ids = dir == null ? DriveRegions.All.Where(r => !r.Race).Select(r => r.RouteId) : Directory.GetFiles(dir, "*.route.json").Select(p => Path.GetFileName(p).Replace(".route.json", ""));
        foreach (var id in ids.Where(i => only == null || only.Split(',').Contains(i)))
            foreach (var kind in new[] { StartPlaces.Depot, StartPlaces.Home })
            {
                if (how == "all") l.RemoveAll(p => p.route == id && p.kind == kind); if (l.Any(p => p.route == id && p.kind == kind)) continue;
                var got = StartPlaceFinder.Find(() => Load(id), kind, l.Where(p => p.route == id).ToList(), out var why); Console.WriteLine($"[start] {id} {kind}: {(got == null ? "none" : $"{got.corridor} s={got.s} side={got.side} half={got.half}")} ({why})"); if (got != null) l.Add(got);
            }
        File.WriteAllText(Environment.GetEnvironmentVariable("ARO_START_OUT") ?? Source, "{\n \"schemaVersion\": 1,\n \"places\": [\n" + string.Join(",\n", l.OrderBy(p => p.route, StringComparer.Ordinal).ThenBy(p => p.kind, StringComparer.Ordinal).Select(p => "  " + JsonSerializer.Serialize(p, Fx.Opt))) + "\n ]\n}\n");
    }

    [Theory, MemberData(nameof(Worlds))]
    public void Every_world_has_a_depot_and_a_home_that_fit_its_road(string id)
    {
        var mine = File1.places.Where(p => p.route == id).ToArray(); Assert.Equal(new[] { "depot", "home" }, mine.Select(p => p.kind).OrderBy(k => k, StringComparer.Ordinal));
        Assert.Null(StartPlaceFinder.Check(() => Load(id), mine, Fx.LoadCatalog().props.ToDictionary(p => p.id)));
        var spec = Load(id); StartPlaces.AddTo(spec, File1); var m = RouteModel.Build(spec); Assert.Null(ServicePlaces(m));
        foreach (var kind in new[] { StartPlaces.Depot, StartPlaces.Home })
        {
            var plate = StartPlaces.PlateOf(m, kind); var spots = StartPlaces.Spots(m, kind); Assert.Equal(kind == StartPlaces.Depot ? 8 : 2, spots.Count);
            foreach (var p in spots)
            {   // on the plate, off every road, above the water, looking at the road the gate opens to
                Assert.True(plate.Contains(p.X, p.Z, -2f)); Assert.False(m.CorridorsNear(p.X, p.Z).Any(c => c.Spline.Nearest(p.X, p.Z, 60f, out float s, out float lat, out _) && Math.Abs(lat) < c.HalfFormationAt(s) + 6f)); Assert.False(RoadEnds.InWater(m, new V3(p.X, p.Y, p.Z)));
                var line = mine.Single(q => q.kind == kind); var own = line.corridor == "" ? m.Main : m.CorridorById(line.corridor); float a = p.YawDeg * (float)Math.PI / 180f; Assert.True(own.Spline.Nearest(p.X, p.Z, 100f, out _, out float l0, out _)); Assert.True(own.Spline.Nearest(p.X + 5f * (float)Math.Sin(a), p.Z + 5f * (float)Math.Cos(a), 100f, out _, out float l1, out _)); Assert.InRange(Math.Abs(l0) - Math.Abs(l1), 4.8f, 5.05f);
            }
            for (int i = 0; i < spots.Count; i++) for (int j = 0; j < i; j++) Assert.True(Math.Sqrt((spots[i].X - spots[j].X) * (spots[i].X - spots[j].X) + (spots[i].Z - spots[j].Z) * (spots[i].Z - spots[j].Z)) > 4.0);
        }
        for (int i = 0; i < StartPlaces.Bays; i++) { var b = StartPlaces.Bay(m, i); Assert.True(b.Found); Assert.True(StartPlaces.PlateOf(m, StartPlaces.Depot).Contains(b.X, b.Z, -3f)); }
    }
    /// <summary>A map as the game builds it, with its depot and its home (for other tests).</summary>
    public static RouteModel ModelOf(string id) { var spec = Load(id); StartPlaces.AddTo(spec, File1); return RouteModel.Build(spec); }
    static string ServicePlaces(RouteModel m) => m.Sites.Count >= 2 ? null : "the plates are missing";

    /// <summary>What stands on the plate leaves the vehicles and the bays free: the collision boxes of the hall, the yard and the house against every spot (a long lorry, a head backing into a bay).</summary>
    [Theory, InlineData("depot", 11.5f, 2.6f), InlineData("home", 4.9f, 2.0f)]
    public void Nothing_solid_stands_in_a_spot_or_in_the_gate(string kind, float length, float width)
    {
        var spec = Fx.Straight(2000f, Fx.Profile(lanes: 2)); StartPlaces.AddTo(spec, new StartPlacesFile { places = new[] { new StartPlaceSpec { route = spec.routeId, kind = kind, s = 1000f, half = 11f } } }); var m = RouteModel.Build(spec); var plate = StartPlaces.PlateOf(m, kind); var defs = Fx.LoadCatalog().props.ToDictionary(p => p.id);
        var boxes = plate.Spec.props.Where(p => defs[p.prop].HasBoxes).SelectMany(p => defs[p.prop].boxes.Select(b => (x0: b.x0 + p.x, x1: b.x1 + p.x, z0: b.z0 + p.z, z1: b.z1 + p.z, b.y0, p.prop))).ToList(); Assert.True(boxes.Count >= 8);
        void Free(float u, float v, float w, float l, string what) { foreach (var b in boxes) if (b.y0 < 3.8f) Assert.False(u - w / 2 < b.x1 && u + w / 2 > b.x0 && v - l / 2 < b.z1 && v + l / 2 > b.z0, $"{b.prop} stands in {what} ({b.x0:F1}..{b.x1:F1}, {b.z0:F1}..{b.z1:F1})"); }
        int n = 0; foreach (var s in StartPlaces.Spots(m, kind)) { plate.ToLocal(s.X, s.Z, out float u, out float v); Free(u, v, width, length, "spot " + n++); }
        float gate = kind == "depot" ? StartPlaces.DepotGateU : StartPlaces.HomeGateU, half = kind == "depot" ? StartPlaces.DepotGateHalf : StartPlaces.HomeGateHalf; Free(gate, plate.HalfD, 2f * half - 0.6f, 8f, "the gate");
        if (kind == "depot") for (int i = 0; i < StartPlaces.Bays; i++) { var b = StartPlaces.Bay(m, i); plate.ToLocal(b.X, b.Z, out float u, out float v); Free(u, v - 5.6f, 2.6f, 14f, "bay " + i); Free(u, v + 7f, 2.6f, 14f, "the room before bay " + i); }
        // straight out of the hall to the gate
        if (kind == "depot") Free(StartPlaces.DepotGateU, 12f, 4f, 40f, "the way out of the hall");
    }

    [Fact]
    public void Trucks_start_in_the_depot_and_cars_at_home()
    {
        Assert.Equal("depot", StartPlaces.KindFor("truck", 7500f)); Assert.Equal("depot", StartPlaces.KindFor("bus", 11000f)); Assert.Equal("home", StartPlaces.KindFor("bus", 2600f)); foreach (var c in new[] { "car", "van", "moto" }) Assert.Equal("home", StartPlaces.KindFor(c, 1300f));
    }

    [Fact]
    public void A_place_that_no_longer_fits_can_be_taken_out_and_a_world_without_one_is_left_alone()
    {
        var spec = Fx.Straight(); Assert.Equal(0, StartPlaces.AddTo(spec, File1)); Assert.True(spec.sites == null || spec.sites.Length == 0); Assert.Empty(StartPlaces.Spots(RouteModel.Build(spec), "home")); Assert.False(StartPlaces.Bay(RouteModel.Build(spec), 0).Found);
        var bad = new StartPlacesFile { places = new[] { new StartPlaceSpec { route = spec.routeId, kind = "depot", s = 500f, half = 1f } } }; Assert.Equal(1, StartPlaces.AddTo(spec, bad)); Assert.Throws<ArgumentException>(() => RouteModel.Build(spec)); StartPlaces.RemoveFrom(spec); Assert.NotNull(RouteModel.Build(spec));
    }

    /// <summary>The depot is full of things (parked trucks, forklifts, goods, trees), and none of them stands where a vehicle starts, on a way out, in the gate, in a bay or where a head backs up to one.</summary>
    [Fact]
    public void Nothing_in_the_depot_stands_in_the_way()
    {
        var spec = Load("ng-kano-city"); StartPlaces.AddTo(spec, File1); var m = RouteModel.Build(spec); var plate = StartPlaces.PlateOf(m, StartPlaces.Depot); var defs = Fx.LoadCatalog().props.ToDictionary(p => p.id);
        var things = new List<(string name, V2 at, float yaw, float hw, float hd, float ou, float ov)>();
        foreach (var t in StartPlaces.Parked) { var (w, len) = t.Model == "aro_titan_560" ? (2.6f, 10.1f) : t.Model == "aro_titan_440" ? (2.6f, 6.4f) : t.Model == "truck_medium_01" ? (2.6f, 9.6f) : (2.4f, 7.2f); things.Add((t.Model, new V2(t.U, t.V), t.YawDeg, w / 2, len / 2, 0f, 0f)); if (t.Body != null) things.Add((t.Body, new V2(t.U, t.V + 9.0f), 0f, 1.28f, 6.4f, 0f, 0f)); }
        foreach (var p in plate.Spec.props) { var d = defs[p.prop]; if (d.category == "vegetation") { things.Add((p.id, new V2(p.x, p.z), 0f, 0.4f, 0.4f, 0f, 0f)); continue; } foreach (var b in d.boxes ?? new BoxSpec[0]) if (b.y0 < 4f) things.Add((p.id, new V2(p.x, p.z), p.yawDeg, (b.x1 - b.x0) / 2, (b.z1 - b.z0) / 2, (b.x0 + b.x1) / 2, (b.z0 + b.z1) / 2)); }
        bool Hits((string name, V2 at, float yaw, float hw, float hd, float ou, float ov) t, float u, float v, float grow) { double a = t.yaw * Math.PI / 180; float du = u - t.at.X, dv = v - t.at.Y; float x = (float)(du * Math.Cos(a) - dv * Math.Sin(a)) - t.ou, y = (float)(du * Math.Sin(a) + dv * Math.Cos(a)) - t.ov; return Math.Abs(x) < t.hw + grow && Math.Abs(y) < t.hd + grow; }
        void Free(string what, float u, float v, float room, string but = null) { foreach (var t in things) if (t.name != but) Assert.False(Hits(t, u, v, room), $"{t.name} stands {what} at u={u:F1} v={v:F1}"); }
        int n = StartPlaces.Spots(m, StartPlaces.Depot).Count;
        for (int k = 0; k < n; k++)
        {
            var s = StartPlaces.Spots(m, StartPlaces.Depot)[k]; plate.ToLocal(s.X, s.Z, out float u, out float v); for (float d = -3.6f; d <= 3.6f; d += 0.6f) Free("on spot " + k, u, v + d, 1.45f);
            for (int j = 0; j < k; j++) { var q = StartPlaces.Spots(m, StartPlaces.Depot)[j]; plate.ToLocal(q.X, q.Z, out float u2, out float v2); Assert.True(Math.Abs(u - u2) > 3f || Math.Abs(v - v2) > 8f, $"spots {j} and {k}"); }
            if (k < 2) foreach (var w in StartPlaces.WayOut(m, StartPlaces.Depot, k)) { plate.ToLocal(w.X, w.Z, out float a, out float b); if (b < plate.HalfD) Free("on the way out of spot " + k, a, b, 1.3f); }
        }
        for (int i = 0; i < StartPlaces.Bays; i++) { var b = StartPlaces.Bay(m, i); plate.ToLocal(b.X, b.Z, out float u, out float v); for (float d = -11.5f; d <= 14f; d += 0.6f) Free("in bay " + i, u, v + d, 1.3f); }
        for (int i = 0; i < things.Count; i++) for (int j = 0; j < i; j++) if (things[i].name != things[j].name && !(things[i].name == "hall" || things[j].name == "hall") && things[i].hd > 1f && Hits(things[j], things[i].at.X, things[i].at.Y, 0.3f)) Assert.Fail(things[i].name + " stands in " + things[j].name);
    }

    /// <summary>The slabs of a yard cover it whole, once, with their joints, and no two neighbours show the same piece of the picture.</summary>
    [Fact]
    public void A_yard_is_poured_in_slabs()
    {
        var spec = Load("ng-kano-city"); StartPlaces.AddTo(spec, File1); var m = RouteModel.Build(spec); var plate = StartPlaces.PlateOf(m, StartPlaces.Depot); var mb = SiteGeometry.BuildChunk(plate, -1e6f, -1e6f, 1e6f, 1e6f, new V3(plate.Cx, 0f, plate.Cz));
        double Area(int sub) { double a = 0; var t = mb.Triangles[sub]; for (int i = 0; i < t.Count; i += 3) { var c = MeshBuffers.Cross(mb.Vertices[t[i + 1]] - mb.Vertices[t[i]], mb.Vertices[t[i + 2]] - mb.Vertices[t[i]]); Assert.True(c.Y > 0f); a += c.Y * 0.5; } return a; }
        double top = Area(RoadSub.Concrete), joint = Area(RoadSub.Drain); Assert.InRange(top + joint, 3599.0, 3601.0); Assert.InRange(joint, 40, 100); Assert.True(mb.Triangles[RoadSub.Concrete].Select(i => mb.Uvs[i]).Distinct().Count() > 144 * 3); Assert.True(mb.TriangleCount < 1800, mb.TriangleCount.ToString());
    }
}
