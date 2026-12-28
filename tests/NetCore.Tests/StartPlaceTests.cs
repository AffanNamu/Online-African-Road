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
            for (float s = 90f; s < c.Length - 90f; s += 15f)
                foreach (int side in new[] { 1, -1 })
                {
                    var sec = c.SectionAt(s); if (side < 0 && (sec.HasMedian || sec.Spec.lanesPerDirection > 1)) continue;       // a divided or wide road is joined on its right
                    float half = float.MaxValue, most = 0f; for (float d = -w * 0.6f; d <= w * 0.6f; d += 6f) { float h = c.HalfFormationAt(s + d); half = Math.Min(half, h); most = Math.Max(most, h); }
                    if (most - half > 0.3f || c.Runs[c.RunIndexAt(s)].Section != c.Runs[c.RunIndexAt(s - 45f)].Section || c.Runs[c.RunIndexAt(s)].Section != c.Runs[c.RunIndexAt(s + 45f)].Section) continue;
                    c.Spline.FrameAt(s - 45f, out var p0, out var f0, out _); c.Spline.FrameAt(s + 45f, out var p1, out var f1, out _); if (f0.X * f1.X + f0.Z * f1.Z < 0.9992f || Math.Abs(p1.Y - p0.Y) > 1.1f) continue;      // straight and level
                    if (c.InBridge(s - 60f, out _) || c.InBridge(s, out _) || c.InBridge(s + 60f, out _)) continue;
                    var p = new StartPlaceSpec { route = bare.Spec.routeId, kind = kind, corridor = c.IsMain ? "" : c.Id, s = s, side = side, half = (float)Math.Round(most, 2) };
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
    public static IEnumerable<object[]> Worlds() => DriveRegions.All.Select(r => new object[] { r.RouteId });

    [Fact]
    public void Find_the_places()
    {
        var how = Environment.GetEnvironmentVariable("ARO_WRITE_START_PLACES"); if (string.IsNullOrEmpty(how)) return;
        var f = File.Exists(Source) ? JsonSerializer.Deserialize<StartPlacesFile>(File.ReadAllText(Source), Fx.Opt) : new StartPlacesFile(); var l = f.places.ToList(); var dir = Environment.GetEnvironmentVariable("ARO_ROUTE_DIR"); var only = Environment.GetEnvironmentVariable("ARO_ROUTE");
        var ids = dir == null ? DriveRegions.All.Select(r => r.RouteId) : Directory.GetFiles(dir, "*.route.json").Select(p => Path.GetFileName(p).Replace(".route.json", ""));
        foreach (var id in ids.Where(i => only == null || only.Split(',').Contains(i)))
            foreach (var kind in new[] { StartPlaces.Depot, StartPlaces.Home })
            {
                if (how == "all") l.RemoveAll(p => p.route == id && p.kind == kind); if (l.Any(p => p.route == id && p.kind == kind)) continue;
                var got = StartPlaceFinder.Find(() => Load(id), kind, l.Where(p => p.route == id).ToList(), out var why); Console.WriteLine($"[start] {id} {kind}: {(got == null ? "none" : $"{got.corridor} s={got.s} side={got.side} half={got.half}")} ({why})"); if (got != null) l.Add(got);
            }
        File.WriteAllText(Source, "{\n \"schemaVersion\": 1,\n \"places\": [\n" + string.Join(",\n", l.OrderBy(p => p.route, StringComparer.Ordinal).ThenBy(p => p.kind, StringComparer.Ordinal).Select(p => "  " + JsonSerializer.Serialize(p, Fx.Opt))) + "\n ]\n}\n");
    }
}
