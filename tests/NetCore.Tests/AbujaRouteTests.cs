using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>Central Abuja (tools/cities/abuja.py, docs/ABUJA_CITY.md): the avenues between the City Gate and the National Assembly, under Aso Rock.</summary>
public class AbujaRouteTests : CityDistrict<AbujaRouteTests>
{
    protected override string Id => "ng-abuja-central"; protected override string SkylineFile => "abuja_skyline.json"; protected override float LongestMain => 19000f;

    [Fact]
    public void TheCapitalHasItsLandmarksMinistriesChurchesAndMosques()
    {
        var spec = Load(); int single(string p) => spec.skyline.Where(s => !s.beyond && s.prop == p).Sum(s => s.at.Length / 4);
        foreach (var p in new[] { "lmk_abuja_national_mosque_a", "lmk_abuja_christian_centre_a", "lmk_abuja_national_assembly_a", "lmk_abuja_city_gate_a", "lmk_abuja_millennium_tower_a" }) Assert.Equal(1, single(p));
        Assert.Equal(12, single("abuja_stadium_bay_a")); Assert.True(Placed(k => k.StartsWith("abuja_ministry_")) >= 60, "ministries"); Assert.True(Placed(k => k.Contains("church") || k.Contains("chapel")) >= 5, "churches"); Assert.True(Placed(k => k.Contains("mosque")) >= 5, "mosques");
    }

    [Fact]
    public void TheHillsAreClosedMeshesThatStandWhereThePlanPutsThem()
    {
        Assert.Contains(M.Spec.hills, h => h.id.Contains("aso"));
        foreach (var h in M.Spec.hills)
        {
            var a = HillGeometry.Build(h); var b = HillGeometry.Build(h); Assert.Equal(a.Vertices.Count, b.Vertices.Count); float top = a.Vertices.Max(v => v.Y); Assert.InRange(top, h.height * 0.6f, h.height * 1.35f); Assert.True(a.Vertices.Min(v => v.Y) < 0f, h.id + " hangs over the ground");
            Assert.True(Enumerable.Range(0, HillSub.Count).Sum(s => a.Triangles[s].Count) / 3 < 4000, h.id + " is too heavy"); for (int i = 0; i < a.Vertices.Count; i++) { Assert.Equal(a.Vertices[i].X, b.Vertices[i].X); Assert.Equal(a.Vertices[i].Y, b.Vertices[i].Y); }
        }
        var bad = Load(); bad.hills[0].x = M.Main.Spline.PositionAt(500f).X; bad.hills[0].z = M.Main.Spline.PositionAt(500f).Z; Assert.Contains(RouteSpecValidator.Validate(bad, Defs.Keys.ToHashSet()), e => e.Contains("its foot must stay clear"));
    }

    [Fact]
    public void TreesFillTheOpenGroundAndLeaveRoadsHousesAndLandmarksFree()
    {
        var p = M.Main.Spline.PositionAt(M.Main.Length * 0.3f); float x0 = (float)Math.Floor(p.X / 200f) * 200f, z0 = (float)Math.Floor(p.Z / 200f) * 200f; int trees = 0; var kinds = M.Spec.greenery.kinds.ToDictionary(k => k.prop);
        for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++)
            {
                float x = x0 + i * 200f, z = z0 + j * 200f; var lots = FrontagePlacer.Near(M, x - 60f, z - 60f, x + 260f, z + 260f);
                foreach (var t in PropScatter.PlaceChunk(M, x, z, x + 200f, z + 200f).Where(q => q.Origin == "greenery"))
                {
                    trees++; Assert.InRange(t.Pos.X, x, x + 200f); Assert.InRange(t.Pos.Z, z, z + 200f); Assert.False(M.Terrain.InsideFormation(t.Pos.X, t.Pos.Z, 2f)); Assert.DoesNotContain(lots, b => b.Inside(t.Pos.X, t.Pos.Z, kinds[t.Prop].room - 0.01f));
                    var o = M.Spec.greenery.keepOff; for (int q = 0; q + 2 < o.Length; q += 3) Assert.True(Math.Sqrt((o[q] - t.Pos.X) * (o[q] - t.Pos.X) + (o[q + 1] - t.Pos.Z) * (o[q + 1] - t.Pos.Z)) >= o[q + 2]);
                }
            }
        Assert.InRange(trees, 200, 2500);                       // 100 hectares
        var spec = Load(); spec.greenery.perHectare = 500f; spec.greenery.kinds[0].prop = "no_such_tree"; var e = RouteSpecValidator.Validate(spec, Defs.Keys.ToHashSet()); Assert.Contains(e, s => s.Contains("perHectare")); Assert.Contains(e, s => s.Contains("unknown prop 'no_such_tree'"));
    }

    [Fact]
    public void NoTreeStandsBetweenTheRoadAndTheNationalAssembly()
    {
        var v = M.Spec.openViews; Assert.True(v.Length >= 3 && v.Length % 3 == 0); int lights = 0;
        for (int q = 0; q < v.Length; q += 3)
            for (float x = (float)Math.Floor((v[q] - v[q + 2]) / 200f) * 200f; x < v[q] + v[q + 2]; x += 200f) for (float z = (float)Math.Floor((v[q + 1] - v[q + 2]) / 200f) * 200f; z < v[q + 1] + v[q + 2]; z += 200f)
                foreach (var t in PropScatter.PlaceChunk(M, x, z, x + 200f, z + 200f).Where(t => Math.Sqrt((t.Pos.X - v[q]) * (t.Pos.X - v[q]) + (t.Pos.Z - v[q + 1]) * (t.Pos.Z - v[q + 1])) < v[q + 2])) { Assert.DoesNotContain("_tree_", t.Prop); if (t.Origin.StartsWith("lights_")) lights++; }
        Assert.True(lights >= 2, "the street lights stay"); var bad = Load(); bad.openViews = new[] { 1f, 2f }; Assert.Contains(RouteSpecValidator.Validate(bad, Defs.Keys.ToHashSet()), e => e.Contains("openViews"));
    }

    [Fact]
    public void AsoRockIsOneRoundRockWithASteepFace()
    {
        var h = M.Spec.hills.Single(k => k.id == "aso_rock"); Assert.Equal(1f, h.dome); var a = HillGeometry.Build(h); Assert.True(a.Validate(out var e), e); float top = a.Vertices.Max(v => v.Y); Assert.InRange(top, 350f, 450f);
        double At(float lo, float hi) => a.Vertices.Where(v => { double u = Math.Sqrt(v.X * v.X + v.Z * v.Z) / ((h.radiusX + h.radiusZ) * 0.5); return u >= lo && u < hi; }).Average(v => v.Y);
        Assert.True(At(0f, 0.35f) > top * 0.8f, "the top is rounded, not a point"); Assert.True(a.Triangles[HillSub.Rock].Count > 5 * a.Triangles[HillSub.Scrub].Count, "bare rock"); var bad = Load(); bad.hills[0].dome = 2f; Assert.Contains(RouteSpecValidator.Validate(bad, Defs.Keys.ToHashSet()), x => x.Contains("dome must be"));
    }
}
