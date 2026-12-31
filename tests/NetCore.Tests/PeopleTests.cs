using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ARO.NetCore;
using Xunit;

/// <summary>
/// P2 of docs/FUNCTIONAL_PLACES_PROPOSAL.md (approved 2026-11-14): people built by code (PeopleKit) and where they stand and walk (CrowdPlanner). What is held: every figure builds within its budget with
/// believable proportions; the walk swings legs and arms in opposition; the crowd is the same whichever chunks are loaded; nobody is placed or walks on a carriageway, a shoulder, a plate or an island,
/// or inside a solid prop; fewer people at night; the bus boards and alights the server's numbers.
/// </summary>
public class PeopleTests
{
    static readonly JsonSerializerOptions Opt = new JsonSerializerOptions { IncludeFields = true };
    static readonly Dictionary<string, PropDef> Defs = Fx.LoadCatalog().props.ToDictionary(p => p.id);
    static PropDef Def(string id) => id != null && Defs.TryGetValue(id, out var d) ? d : null;
    static readonly Dictionary<string, RouteModel> Models = new Dictionary<string, RouteModel>();
    static RouteModel Model(string id) { lock (Models) { if (!Models.TryGetValue(id, out var m)) Models[id] = m = RouteModel.Build(JsonSerializer.Deserialize<RouteSpec>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, id + ".route.json")), Opt)); return m; } }
    public static IEnumerable<object[]> Routes => new[] { "ng-kano-city-e1", "ng-kano-city-f1", "ng-kano-city-p1", "ng-kano-city", "ng-lagos-ibadan" }.Select(r => new object[] { r });

    internal static IEnumerable<(float x0, float z0)> Chunks(RouteModel m, float pad = 300f)
    {
        const float size = 200f; float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (var c in m.AllCorridors) { minX = Math.Min(minX, c.RingX.Min()); maxX = Math.Max(maxX, c.RingX.Max()); minZ = Math.Min(minZ, c.RingZ.Min()); maxZ = Math.Max(maxZ, c.RingZ.Max()); }
        if (m.Spec.routeId == "ng-lagos-ibadan")
        {   // the shipped road is 120 km: the windows around its bus stop (km 2) and its fuel station (km 20.5)
            var seen = new HashSet<(float, float)>();
            foreach (float at in new[] { 2000f, 20500f })
            {
                var p = m.Main.Spline.PositionAt(at);
                for (float x = (float)Math.Floor((p.X - 400f) / size) * size; x < p.X + 400f; x += size)
                    for (float z = (float)Math.Floor((p.Z - 400f) / size) * size; z < p.Z + 400f; z += size) if (seen.Add((x, z))) yield return (x, z);
            }
            yield break;
        }
        for (float x = (float)Math.Floor((minX - pad) / size) * size; x < maxX + pad; x += size)
            for (float z = (float)Math.Floor((minZ - pad) / size) * size; z < maxZ + pad; z += size) yield return (x, z);
    }

    static (List<CrowdAgent> agents, List<PropInstance> props) Everything(RouteModel m)
    {
        var agents = new List<CrowdAgent>(); var props = new List<PropInstance>();
        foreach (var (x, z) in Chunks(m)) { var inst = PropScatter.PlaceChunk(m, x, z, x + 200f, z + 200f); props.AddRange(inst); agents.AddRange(CrowdPlanner.PlaceChunk(m, inst, Def, x, z, x + 200f, z + 200f)); }
        return (agents, props);
    }

    // ---------------------------------------------------------------------------------------------------------------- the figures
    [Fact]
    public void TenDesignsInKanoDressTwoOfThemChildrenEachInThreeColourways()
    {
        Assert.Equal(10, PeopleKit.Designs.Length); Assert.Equal(10, PeopleKit.Designs.Select(d => d.Id).Distinct().Count());
        Assert.Equal(2, PeopleKit.Designs.Count(d => d.Child));
        foreach (var d in PeopleKit.Designs) { Assert.Equal(3, d.Colourways.Length); Assert.All(d.Colourways, c => Assert.All(c, i => Assert.InRange(i, 0, PeopleKit.Palette.Length - 1))); Assert.False(string.IsNullOrWhiteSpace(d.What)); }
        Assert.True(PeopleKit.Palette.Length <= PeopleKit.PaletteSize * PeopleKit.PaletteSize);
        Assert.Contains(PeopleKit.Designs, d => d.Id.Contains("hijab")); Assert.Contains(PeopleKit.Designs, d => d.Id.Contains("babban_riga")); Assert.Contains(PeopleKit.Designs, d => d.Id.Contains("headload"));
    }

    [Fact]
    public void EveryFigureBuildsWithinItsBudgetWithBelievableProportions()
    {
        for (int d = 0; d < PeopleKit.Designs.Length; d++)
            for (int c = 0; c < 3; c++)
                for (int s = 0; s < PeopleKit.SkinCount; s++)
                {
                    var m0 = PeopleKit.Mesh(d, c, s, 0); var m1 = PeopleKit.Mesh(d, c, s, 1); string id = PeopleKit.Designs[d].Id;
                    Assert.InRange(m0.TriangleCount, 400, 1100); Assert.True(m1.TriangleCount < m0.TriangleCount * 0.75, $"{id}: LOD1 {m1.TriangleCount} vs {m0.TriangleCount}");
                    Assert.All(m0.Bone, b => Assert.InRange(b, 0, 4)); Assert.Equal(m0.Pos.Length, m0.Uv.Length); Assert.Equal(m0.Pos.Length, m0.Bone.Length);
                    Assert.All(m0.Tris, i => Assert.InRange(i, 0, m0.Pos.Length - 1));
                    Assert.All(m0.Uv, u => { Assert.InRange(u.X, 0f, 1f); Assert.InRange(u.Y, 0f, 1f); });
                    float h = m0.Height, lo = m0.Pos.Min(p => p.Y), wx = m0.Pos.Max(p => Math.Abs(p.X)), wz = m0.Pos.Max(p => Math.Abs(p.Z));
                    if (PeopleKit.Designs[d].Child) Assert.InRange(h, 1.0f, 1.35f); else Assert.InRange(h, 1.65f, id.Contains("headload") ? 2.05f : 1.9f);
                    Assert.InRange(lo, -0.01f, 0.01f); Assert.True(wx <= 0.45f && wz <= 0.35f, $"{id}: {wx:0.00} x {wz:0.00}"); Assert.True(m0.Pos.Length <= 620, $"{id}: {m0.Pos.Length} vertices");
                    Assert.Contains(m0.Uv, u => Math.Abs(u.X - PeopleKit.Cell(PeopleKit.Skin0 + s).X) < 1e-4 && Math.Abs(u.Y - PeopleKit.Cell(PeopleKit.Skin0 + s).Y) < 1e-4);   // the skin tone is used
                }
    }

    [Fact]
    public void TheWalkSwingsLegsAndArmsInOppositionAndTheIdleKeepsTheFeetStill()
    {
        const int man = 2;                                         // shirt and trousers: the full stride
        var m = PeopleKit.Mesh(man, 0, 0, 0); var f0 = PeopleKit.Frame(man, 0, 0, 0, 0); var f2 = PeopleKit.Frame(man, 0, 0, 0, 2); var idle = PeopleKit.Frame(man, 0, 0, 0, PeopleKit.WalkFrames + 1);
        Assert.Equal(m.Pos.Length, f2.Length);
        float FootZ(PersonMesh mesh, V3[] f, int bone) => Enumerable.Range(0, mesh.Pos.Length).Where(i => mesh.Bone[i] == bone && mesh.Pos[i].Y < 0.1f).Average(i => f[i].Z) - Enumerable.Range(0, mesh.Pos.Length).Where(i => mesh.Bone[i] == bone && mesh.Pos[i].Y < 0.1f).Average(i => mesh.Pos[i].Z);
        float l = FootZ(m, f2, PeopleKit.LegL), r = FootZ(m, f2, PeopleKit.LegR);
        Assert.True(l > 0.3f && r < -0.3f, $"quarter cycle: the left foot forward ({l:0.00}), the right back ({r:0.00})");
        Assert.Equal(PeopleKit.WalkAngle(PeopleKit.ArmL, 0.25f), -PeopleKit.WalkAngle(PeopleKit.ArmR, 0.25f));
        Assert.True(PeopleKit.WalkAngle(PeopleKit.ArmL, 0.25f) < 0 && PeopleKit.WalkAngle(PeopleKit.LegL, 0.25f) > 0, "the left arm swings back while the left leg swings forward");
        for (int i = 0; i < m.Pos.Length; i++)
        {
            if (m.Bone[i] == PeopleKit.Body) Assert.Equal(m.Pos[i].Y + PeopleKit.WalkBob(0.25f), f2[i].Y, 4);
            if (m.Bone[i] == PeopleKit.LegL || m.Bone[i] == PeopleKit.LegR) { Assert.Equal(m.Pos[i].Z, idle[i].Z, 4); Assert.Equal(m.Pos[i].Y, f0[i].Y, 4); }
        }
        // under a long robe the stride is short: the feet step forward, and no part of a leg leaves the hem by more than a shoe
        foreach (int robe in new[] { 0, 3, 4, 5, 6, 7, 9 })
        {
            var d = PeopleKit.Designs[robe]; Assert.InRange(d.Swing, 0.25f, 0.4f);
            var rm = PeopleKit.Mesh(robe, 0, 0, 0); var rf = PeopleKit.Frame(robe, 0, 0, 0, 2); float k = d.Child ? 0.72f : 1f;
            float step = FootZ(rm, rf, PeopleKit.LegL); Assert.InRange(step, 0.08f * k, 0.22f * k);
            float hemBack = Enumerable.Range(0, rm.Pos.Length).Where(i => rm.Bone[i] == PeopleKit.Body && rm.Pos[i].Y < 0.2f * k).Min(i => rm.Pos[i].Z);
            float shinBack = Enumerable.Range(0, rm.Pos.Length).Where(i => rm.Bone[i] == PeopleKit.LegR && rm.Pos[i].Y > 0.1f * k).Min(i => rf[i].Z);
            Assert.True(shinBack >= hemBack - 0.02f, $"{d.Id}: the rear shin is {hemBack - shinBack:0.000} m outside the hem");
        }
    }

    /// <summary>Every face of every part looks outwards (the game culls back faces: an inverted cap would be a hole in a hat, a basin or a hem).</summary>
    [Fact]
    public void EveryPartFacesOutwards()
    {
        void Check(PeopleKit.Builder b, V3 centre, string what)
        {
            for (int t = 0; t < b.T.Count; t += 3)
            {
                V3 p0 = b.P[b.T[t]], p1 = b.P[b.T[t + 1]], p2 = b.P[b.T[t + 2]]; var n = MeshBuffers.Cross(p1 - p0, p2 - p0); var mid = (p0 + p1 + p2) * (1f / 3f);
                Assert.True(MeshBuffers.Dot(n, mid - centre) > 0f, $"{what}: triangle {t / 3} faces inwards");
            }
        }
        foreach (int sides in new[] { 10, 6 })
        {
            var lathe = new PeopleKit.Builder { Sides = sides }; lathe.Lathe(0, 3, 0.1f, 0.05f, new[] { 0.2f, 0.10f, 0.08f, 0f, 0.6f, 0.22f, 0.16f, 0.01f, 1.0f, 0.20f, 0.14f, 0f, 1.3f, 0.06f, 0.05f, -0.01f }); Check(lathe, new V3(0.1f, 0.7f, 0.05f), "turned shape");
            var tube = new PeopleKit.Builder { Sides = sides }; tube.Tube(0, 3, 0.2f, -0.1f, 1.0f, 1.6f, 0.25f, 0.15f, 0.8f); Check(tube, new V3(0.2f, 1.3f, -0.1f), "capped tube");
            var blob = new PeopleKit.Builder { Sides = sides }; blob.Blob(0, 3, new V3(0.1f, 1.5f, 0.2f), 0.10f, 0.12f, 0.11f); Check(blob, new V3(0.1f, 1.5f, 0.2f), "blob");
            var box = new PeopleKit.Builder { Sides = sides }; box.Box(0, 3, new V3(-0.1f, 0f, -0.2f), new V3(0.3f, 0.4f, 0.1f)); Check(box, new V3(0.1f, 0.2f, -0.05f), "box");
        }
        for (int d = 0; d < PeopleKit.Designs.Length; d++)
        {   // the whole figure: its enclosed volume is positive (outward faces) and that of a person
            var m = PeopleKit.Mesh(d, 0, 0, 0); double vol = 0;
            for (int t = 0; t < m.Tris.Length; t += 3) vol += MeshBuffers.Dot(m.Pos[m.Tris[t]], MeshBuffers.Cross(m.Pos[m.Tris[t + 1]], m.Pos[m.Tris[t + 2]])) / 6.0;
            Assert.InRange(vol, PeopleKit.Designs[d].Child ? 0.02 : 0.05, 0.40);
        }
    }

    [Fact]
    public void ThePosesAreSharedByEveryColourwayAndSkinTone()
    {
        Assert.Same(PeopleKit.Frame(4, 0, 0, 0, 3), PeopleKit.Frame(4, 2, 1, 0, 3)); Assert.NotSame(PeopleKit.Frame(4, 0, 0, 0, 3), PeopleKit.Frame(4, 0, 0, 1, 3));
        Assert.Equal(PeopleKit.PoseKey(4, 0, 3), PeopleKit.PoseKey(4 + PeopleKit.Designs.Length, 0, 3 + PeopleKit.WalkFrames + PeopleKit.IdleFrames));
        Assert.Equal(PeopleKit.Mesh(4, 0, 0, 0).Pos, PeopleKit.Mesh(4, 2, 1, 0).Pos); Assert.NotEqual(PeopleKit.Mesh(4, 0, 0, 0).Uv, PeopleKit.Mesh(4, 2, 1, 0).Uv);
    }

    // ---------------------------------------------------------------------------------------------------------------- the crowd
    [Theory, MemberData(nameof(Routes))]
    public void TheCrowdIsTheSameWhicheverChunksAreLoadedAndEveryAgentBelongsToOneChunk(string route)
    {
        var m = Model(route); var a = Everything(m).agents; var b = Everything(RouteModel.Build(m.Spec)).agents;
        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++) { Assert.Equal(a[i].Source, b[i].Source); Assert.Equal(a[i].Anchor.X, b[i].Anchor.X); Assert.Equal(a[i].Anchor.Z, b[i].Anchor.Z); Assert.Equal(a[i].Design, b[i].Design); }
        Assert.Equal(a.Count, a.Select(x => (Math.Round(x.Anchor.X, 3), Math.Round(x.Anchor.Z, 3), x.Source, x.Design)).Distinct().Count());
        if (route == "ng-kano-city-e1") { Assert.True(a.Count >= 150, $"{a.Count} people"); Assert.True(a.Count(x => x.Source.StartsWith("walkway")) >= 20); Assert.True(a.Count(x => x.Source == "station:attendant") >= 10); Assert.Contains(a, x => x.Source == "mosque"); }
        if (route == "ng-lagos-ibadan") { Assert.Contains(a, x => x.Source == "station:attendant"); Assert.Contains(a, x => x.Source == "stop"); }
    }

    [Theory, MemberData(nameof(Routes))]
    public void NobodyStandsOrWalksOnACarriagewayOrInsideASolidProp(string route)
    {
        var m = Model(route); var (agents, props) = Everything(m); var boxes = PropBatcher.BoxColliders(props, Def);
        Assert.NotEmpty(agents);
        var plateAnchored = new HashSet<CrowdAgent>();          // people of a plate's own shelters, kiosks and stalls stand on the plate (never on a carriageway)
        foreach (var (x0, z0) in Chunks(m)) { var inst = PropScatter.PlaceChunk(m, x0, z0, x0 + 200f, z0 + 200f).Where(i => CrowdPlanner.OnPlate(m, i)).ToList(); foreach (var a in CrowdPlanner.PlaceChunk(m, inst, Def, x0, z0, x0 + 200f, z0 + 200f)) if (!a.Source.StartsWith("walkway")) plateAnchored.Add(a); }
        var anchors = plateAnchored.Select(b => (b.Source, b.Anchor.X, b.Anchor.Z)).ToHashSet(); var onPlate = agents.Where(a => anchors.Contains((a.Source, a.Anchor.X, a.Anchor.Z))).ToHashSet();
        // every box is filed under each 25 m square its circle touches: the same check for the same people, without asking every box of the city about every step (24 minutes for the bigger Kano)
        var near = boxes.SelectMany(b => { float q = 0.5f * (float)Math.Sqrt(b.Size.X * b.Size.X + b.Size.Z * b.Size.Z); return from i in Enumerable.Range(Cell(b.Centre.X - q), Cell(b.Centre.X + q) - Cell(b.Centre.X - q) + 1) from j in Enumerable.Range(Cell(b.Centre.Z - q), Cell(b.Centre.Z + q) - Cell(b.Centre.Z - q) + 1) select (cell: (i, j), box: b); }).ToLookup(t => t.cell, t => t.box);
        int Cell(float v) => (int)Math.Floor(v / 25f);
        if (route == "ng-kano-city-e1") Assert.True(onPlate.Count(a => a.Source.StartsWith("stop")) >= 8, $"the bus terminal's four shelters have people waiting ({onPlate.Count(a => a.Source.StartsWith("stop"))})");
        foreach (var a in agents)
            foreach (var p in a.Walks ? a.Path.Concat(Mid(a.Path)) : new[] { a.Spot })
            {
                Assert.True(CrowdPlanner.OffRoad(m, p.X, p.Z, 0.25f, plates: !onPlate.Contains(a)), $"{route}: {a.Source} at ({p.X:0.0}, {p.Z:0.0}) is on a road, a plate or an island");
                foreach (var b in near[(Cell(p.X), Cell(p.Z))])
                {
                    float r = -b.YawDeg * (float)Math.PI / 180f, dx = p.X - b.Centre.X, dz = p.Z - b.Centre.Z, lx = dx * (float)Math.Cos(r) + dz * (float)Math.Sin(r), lz = -dx * (float)Math.Sin(r) + dz * (float)Math.Cos(r);
                    Assert.False(Math.Abs(lx) < b.Size.X * 0.5f - 0.05f && Math.Abs(lz) < b.Size.Z * 0.5f - 0.05f, $"{route}: {a.Source} at ({p.X:0.0}, {p.Z:0.0}) is inside the {b.Prop} box");
                }
            }
    }

    [Theory] [InlineData("ng-lagos-island")] [InlineData("ng-lagos-apapa")] [InlineData("ng-lagos-victoria")] [InlineData("ng-abuja-central")] [InlineData("ng-kaduna-city")] [InlineData("ng-lokoja-city")] [InlineData("ng-yola-city")] [InlineData("ng-mubi-city")] [InlineData("ng-jos-city")] [InlineData("ng-jalingo-city")] [InlineData("ng-portharcourt-city")]
    public void AlmostNobodyOfTheNewCitiesStandsInAPropOrOnARoad(string route)
    {   // people are planned chunk by chunk, so the odd one still meets a prop of the next chunk: at most one in three hundred (before 29 December 2026 it was one in seven in Jos, where tricycles stood on the walkways)
        var m = Model(route); var (agents, props) = Everything(m); int bad = 0; int Cell(float v) => (int)Math.Floor(v / 25f);
        var near = PropBatcher.BoxColliders(props, Def).SelectMany(b => { float q = 0.5f * (float)Math.Sqrt(b.Size.X * b.Size.X + b.Size.Z * b.Size.Z); return from i in Enumerable.Range(Cell(b.Centre.X - q), Cell(b.Centre.X + q) - Cell(b.Centre.X - q) + 1) from j in Enumerable.Range(Cell(b.Centre.Z - q), Cell(b.Centre.Z + q) - Cell(b.Centre.Z - q) + 1) select (cell: (i, j), box: b); }).ToLookup(t => t.cell, t => t.box);
        foreach (var a in agents.Where(x => !x.Source.StartsWith("station")))
            if ((a.Walks ? a.Path : new[] { a.Spot }).Any(p => !CrowdPlanner.OffRoad(m, p.X, p.Z, 0.05f, plates: false) || near[(Cell(p.X), Cell(p.Z))].Any(b =>
            {
                float r = -b.YawDeg * (float)Math.PI / 180f, dx = p.X - b.Centre.X, dz = p.Z - b.Centre.Z;
                return Math.Abs(dx * (float)Math.Cos(r) + dz * (float)Math.Sin(r)) < b.Size.X * 0.5f - 0.05f && Math.Abs(-dx * (float)Math.Sin(r) + dz * (float)Math.Cos(r)) < b.Size.Z * 0.5f - 0.05f;
            }))) bad++;
        Assert.True(agents.Count > 5000 && bad * 300 <= agents.Count, $"{route}: {bad} of {agents.Count} people stand in a prop or on a road");
    }

    [Theory, MemberData(nameof(Routes))]
    public void EveryoneStandsOnTheGroundWhereTheyAre(string route)
    {
        var m = Model(route); var agents = Everything(m).agents;
        foreach (var a in agents.Where(x => !x.Source.StartsWith("walkway")))
            foreach (var p in a.Walks ? a.Path : new[] { a.Spot })
                Assert.True(Math.Abs(p.Y - m.GroundHeight(p.X, p.Z, p.Y)) < 0.02f, $"{route}: {a.Source} at ({p.X:0.0}, {p.Z:0.0}) stands at {p.Y:0.00}, the ground is at {m.GroundHeight(p.X, p.Z, p.Y):0.00}");
    }

    [Theory, InlineData("ng-kano-city-e1")]
    public void MostPeopleMove(string route)
    {   // owner, 2026-12-27: "some people sometimes they are staying in one place"
        var m = Model(route); var a = Everything(m).agents; var fronts = a.Where(x => x.Source.StartsWith("front") || x.Source.StartsWith("mosque") || x.Source.StartsWith("gate")).ToList(); int go = fronts.Count(x => x.Walks), all = a.Count(x => x.Walks);
        Assert.True(go >= fronts.Count * 0.6, $"{go} of {fronts.Count} people in front of buildings move about"); Assert.True(all >= a.Count * 0.6, $"{all} of {a.Count} people move");
        foreach (var w in fronts.Where(x => x.Source.EndsWith(":stroll")).Take(200)) { Assert.InRange(w.Length, 5.5f, 27f); Assert.InRange(w.Pause, 3f, 12f); }
    }

    [Theory, InlineData("ng-kano-city-e1"), InlineData("ng-lagos-ibadan")]
    public void NobodyStandsOnTheCornerOfAJunction(string route)
    {   // the rounded corners where two roads meet are paved too
        var m = Model(route); var a = Everything(m).agents; int bad = 0; string first = "";
        foreach (var c in m.AllCorridors) foreach (var f in c.Fillets)
            {
                var at = c.Spline.PositionAt(f.S); var polys = RoadGeometry.FilletPolygons(f.S, c.HalfPavedAt(f.S), f.HalfMouth, f.Radius);
                foreach (var w in a) foreach (var p in w.Walks ? w.Path.Concat(Mid(w.Path)) : new[] { w.Spot })
                    if (Math.Abs(p.X - at.X) < 60 && Math.Abs(p.Z - at.Z) < 60 && c.Spline.Nearest(p.X, p.Z, 60f, out float s, out float lat, out _) && polys.Any(q => InPolygon(q, s, lat * f.Side))) { bad++; if (first == "") first = $"{w.Source} ({p.X:0.0}, {p.Z:0.0})"; }
            }
        Assert.True(bad == 0, $"{bad} places on a junction corner, first {first}");
    }
    static bool InPolygon(V2[] f, float x, float z) { bool In = false; for (int i = 0, j = f.Length - 1; i < f.Length; j = i++) if (f[i].Y > z != f[j].Y > z && x < (f[j].X - f[i].X) * (z - f[i].Y) / (f[j].Y - f[i].Y) + f[i].X) In = !In; return In; }

    /// <summary>A walker who stops at the ends: the way there, a pause, the way back, a pause, without a jump in place or facing.</summary>
    [Fact]
    public void AWalkerStopsAndTurnsRoundAtTheEnds()
    {
        var w = CrowdAgent.Walker(new[] { new V3(0, 0, 0), new V3(0, 0, 10) }, 1f, 0f); w.Pause = 4f; w.At(5, out var p, out float y, out int f); Assert.Equal(5f, p.Z, 3); Assert.Equal(0f, y, 2); Assert.True(f < 8); w.At(11, out p, out y, out f); Assert.Equal(10f, p.Z, 3); Assert.Equal(0f, y, 2); Assert.True(f >= 8); w.At(19, out p, out y, out _); Assert.Equal(5f, p.Z, 3); Assert.Equal(180f, y, 2); w.At(25.5, out p, out _, out f); Assert.Equal(0f, p.Z, 3); Assert.True(f >= 8); w.At(28 + 5, out p, out _, out _); Assert.Equal(5f, p.Z, 3);
        float lz = 0, ly = 0; for (double t = 0; t < 60; t += 0.05) { w.At(t, out p, out y, out f); if (t > 0) { Assert.True(Math.Abs(p.Z - lz) < 0.06f, $"jump at {t}"); Assert.True(Math.Abs(((y - ly) % 360 + 540) % 360 - 180) < 16f, $"spin at {t}"); } lz = p.Z; ly = y; float mix = CrowdLook.Between(w, t, f, out int next); Assert.InRange(mix, 0f, 1f); Assert.Equal(f < 8, next < 8); }
    }

    static IEnumerable<V3> Mid(V3[] path) { for (int i = 1; i < path.Length; i++) yield return new V3((path[i].X + path[i - 1].X) * 0.5f, (path[i].Y + path[i - 1].Y) * 0.5f, (path[i].Z + path[i - 1].Z) * 0.5f); }

    [Fact]
    public void WalkersFollowTheWalkwayAtKerbTopHeightAndTurnAtTheEnds()
    {
        var m = Model("ng-kano-city-e1"); var walkers = Everything(m).agents.Where(a => a.Source.StartsWith("walkway")).ToList(); Assert.NotEmpty(walkers);
        foreach (var w in walkers.Take(30))
        {
            var c = m.AllCorridors.First(k => (k.Id ?? "main") == w.Source.Split(':')[1]);
            foreach (var p in w.Path) { Assert.True(c.Spline.Nearest(p.X, p.Z, 60f, out float s, out float lat, out _)); Assert.True(CrowdPlanner.OffRoad(m, p.X, p.Z, 0.3f), "beyond the kerb"); Assert.True(p.Y >= c.SurfaceY(s, 0f) - 0.3f); }
            Assert.True(w.At(0.0, out var a0, out _, out int f0) && (f0 < PeopleKit.WalkFrames || a0.X == w.Path[0].X && a0.Z == w.Path[0].Z || a0.X == w.Path[^1].X && a0.Z == w.Path[^1].Z), "walking, or standing a moment at an end"); Assert.InRange(w.Pause, 1.6f, 5f);
            double tEnd = w.Length / w.Speed; Assert.True(w.At(1000.0, out _, out _, out _));
            Assert.InRange(w.Speed, 1.0f, 1.5f); Assert.InRange(w.Length, 18f, 115f);
        }
    }

    [Fact]
    public void FewerPeopleAtNightAndNeverMoreThanTheBudgetNearestFirst()
    {
        Assert.Equal(1f, CrowdPlanner.Density(12f)); Assert.True(CrowdPlanner.Density(23f) < 0.2f && CrowdPlanner.Density(3f) < 0.2f); Assert.True(CrowdPlanner.Density(20f) < 1f && CrowdPlanner.Density(6f) < 1f); Assert.Equal(CrowdPlanner.Density(-1f), CrowdPlanner.Density(23f));
        var m = Model("ng-kano-city-e1"); var agents = Everything(m).agents; var eye = agents[agents.Count / 2].Anchor;
        var day = CrowdPlanner.Visible(agents, 100.0, eye, 150f, 60, CrowdPlanner.Density(12f)); var night = CrowdPlanner.Visible(agents, 100.0, eye, 150f, 60, CrowdPlanner.Density(23f));
        Assert.True(day.Count <= 60 && day.Count > night.Count, $"{day.Count} by day, {night.Count} at night");
        for (int i = 1; i < day.Count; i++) Assert.True(day[i].dist >= day[i - 1].dist);
        Assert.All(day, v => Assert.True(v.dist <= 150f));
        Assert.True(CrowdPlanner.Visible(agents, 100.0, eye, 150f, 20, 1f).Count <= 20, "the low tier budget");
        Assert.All(night, v => Assert.Contains(day.Select(d => d.agent), a => ReferenceEquals(a, v.agent) || day.Count == 60));      // the night's people are among the day's (the same ones, fewer)
    }

    [Theory, InlineData("ng-lagos-island", 6f), InlineData("ng-kaduna-city", 4f)]
    public void ACrowdedCityHasMoreWalkersSpreadOverTheWalkwayAndTheBudgetGoesToThoseInFront(string route, float per100)
    {
        var m = Model(route); Assert.Equal(per100, m.Spec.walkwayPeople); var st = CrowdPlanner.Stretches(m); float km = st.Sum(x => x.Length) / 1000f; Assert.InRange(st.Sum(x => x.Walkers) / (km * 10f), per100 * 0.9f, per100 * 1.15f);
        var p = m.Main.Spline.PositionAt(m.Main.Spline.Length * 0.8f); float x0 = (float)Math.Floor(p.X / 200f) * 200f, z0 = (float)Math.Floor(p.Z / 200f) * 200f; var crowd = new List<CrowdAgent>();
        for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) crowd.AddRange(CrowdPlanner.PlaceChunk(m, new List<PropInstance>(), _ => null, x0 + i * 200f, z0 + k * 200f, x0 + i * 200f + 200f, z0 + k * 200f + 200f).Where(a => a.Stand == null));      // the walkers: the tyre mender stands at his bench
        Assert.True(crowd.Count > 40, crowd.Count + " walkers"); foreach (var a in crowd) foreach (var q in a.Path) Assert.True(CrowdPlanner.OffRoad(m, q.X, q.Z, 0.05f), "off the walkway");
        Assert.True(crowd.Select(a => { var c = m.AllCorridors.First(k => (k.Id ?? "main") == a.Source.Split(':')[1]); c.Spline.Nearest(a.Path[0].X, a.Path[0].Z, 60f, out _, out float lat, out _); return (int)(Math.Abs(lat) * 10f); }).Distinct().Count() > 8, "single file");
        var eye = crowd[crowd.Count / 2].Anchor; var all = CrowdPlanner.Visible(crowd, 50.0, eye, 140f, 1000, 1f); var few = CrowdPlanner.Visible(crowd, 50.0, eye, 140f, 20, 1f, 0f, 1f);
        int front = all.Count(v => v.dist <= 12f || v.pos.Z >= eye.Z); Assert.Equal(20, few.Count); Assert.Equal(Math.Min(20, front), few.Count(v => v.dist <= 12f || v.pos.Z >= eye.Z)); for (int i = 1; i < few.Count; i++) Assert.True(few[i].dist >= few[i - 1].dist);
    }

    [Fact]
    public void TheBusBoardsAndAlightsTheServersNumbersFirstOffThenOn()
    {
        var door = new V3(10f, 0.3f, 5f); var kerb = new V3(1f, 0f, 0f); var along = new V3(0f, 0f, 1f);
        var a = CrowdPlanner.BusStop(door, kerb, along, boarded: 5, alighted: 3, t0: 100.0, seed: 7);
        Assert.Equal(8, a.Count); Assert.Equal(5, a.Count(x => x.Source == "bus:board")); Assert.Equal(3, a.Count(x => x.Source == "bus:alight"));
        Assert.Equal(24, CrowdPlanner.BusStop(door, kerb, along, 40, 30, 0, 1).Count);                               // at most 12 of each are drawn
        foreach (var x in a.Where(q => q.Source == "bus:board"))
        {
            Assert.True(x.At(90.0, out var wait, out _, out _), "boarding passengers already wait at the stop"); Assert.True(wait.X - door.X > 2f, "on the kerb side");
            Assert.False(x.At(x.T0 + x.Length / x.Speed + 0.5, out _, out _, out _), "gone into the bus");
            Assert.True(x.T0 > a.Where(q => q.Source == "bus:alight").Max(q => q.T0), "first off, then on");
            var end = x.Path[x.Path.Length - 1]; Assert.Equal(door.X, end.X); Assert.Equal(door.Z, end.Z);
        }
        foreach (var x in a.Where(q => q.Source == "bus:alight")) { Assert.False(x.At(99.0, out _, out _, out _)); Assert.True(x.At(x.T0 + 0.5, out var p, out _, out _)); Assert.True(Math.Abs(p.X - door.X) < 1.5f); }
        Assert.True(CrowdPlanner.EndOf(a) > 100.0 && CrowdPlanner.EndOf(a) < 140.0);
        Assert.Empty(CrowdPlanner.BusStop(door, kerb, along, 0, 0, 0, 1));
        var raised = CrowdPlanner.BusStop(door, kerb, along, 2, 2, 0, 1, (x, z) => x > door.X + 1f ? 0.45f : 0.3f);          // a kerb 15 cm above the carriageway
        Assert.All(raised, x => { Assert.Equal(0.45f, x.Source == "bus:board" ? x.Path[0].Y : x.Path[x.Path.Length - 1].Y); Assert.Equal(0.3f, x.Source == "bus:board" ? x.Path[x.Path.Length - 1].Y : x.Path[0].Y); });
    }
}
