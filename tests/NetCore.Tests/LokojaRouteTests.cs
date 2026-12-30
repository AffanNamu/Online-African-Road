using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>Lokoja (tools/cities/lokoja.py, docs/LOKOJA_CITY.md): the river road under Mount Patti, the old town, and the Niger and the Benue side by side in their own colours.</summary>
public class LokojaRouteTests : CityDistrict<LokojaRouteTests>
{
    protected override string Id => "ng-lokoja-city"; protected override string SkylineFile => "lokoja_skyline.json"; protected override float LongestMain => 18000f;

    [Fact]
    public void TheTownHasItsOldHouseRustRoofsChurchesMosquesAndCanoes()
    {
        Assert.Equal(1, Placed(k => k == "lmk_lokoja_lugard_house_a")); Assert.True(Placed(k => k == "lokoja_bungalow_rust_a") >= 600, "bungalows"); Assert.True(Placed(k => k == "lokoja_storey_rust_a") >= 300, "storey houses");
        Assert.True(Placed(k => k.Contains("church") || k.Contains("chapel")) >= 15, "churches"); Assert.True(Placed(k => k.Contains("mosque")) >= 15, "mosques"); Assert.True(M.Spec.props.Count(p => p.prop == "lokoja_canoes_a") >= 5, "canoes");
    }

    [Fact]
    public void EveryRoadIsDryAndTheBridgeCrossesTheCreek()
    {
        Assert.Single(M.Spec.bridges); var w = M.Water; Assert.True(w.Spec.River); int wet = 0; foreach (var c in M.AllCorridors) for (float s = 3f; s < c.Length; s += 6f) { var q = c.Spline.PositionAt(s); if (w.Shore(q.X, q.Z) < 0f) { wet++; Assert.True(c.InBridge(s, out _) && q.Y > w.Spec.level + 4.5f, c.Id + " at " + s + " is in the water"); } }
        Assert.InRange(wet, 4, 30);
    }

    [Fact]
    public void TheSeamRunsInTheWaterBelowTheIslandAndOverTheIslandAboveIt()
    {
        var w = M.Water.Spec; Assert.True(w.TwoColours); float At(float z) { float t = Math.Max(w.seam[4], Math.Min(w.seam[5], z / 1000f)); return w.seam[0] + t * (w.seam[1] + t * (w.seam[2] + t * w.seam[3])); }
        for (float z = -9000f; z <= -4900f; z += 100f) Assert.False(M.Water.OnLand(At(z), z), "the seam is on land at " + z);              // below the island the two waters touch
        for (float z = -3600f; z <= 1200f; z += 100f) Assert.True(M.Water.OnLand(At(z), z), "the seam leaves the island at " + z);          // beside it each keeps to its own channel
        var bad = Load(); bad.water.seam = new[] { 1f, 2f }; Assert.Contains(RouteSpecValidator.Validate(bad, Defs.Keys.ToHashSet()), e => e.Contains("seam needs"));
    }

    [Fact]
    public void MountPattiHasALevelTopWoodedSlopesAndNoRoadOnItsFoot()
    {
        var p = M.Spec.hills.Single(h => h.id == "patti_east"); var a = HillGeometry.Build(p); var top = a.Vertices.Max(v => v.Y); Assert.InRange(top, p.height * 0.9f, p.height * 1.15f);
        double Mean(float lo, float hi) => a.Vertices.Where(v => { double u = Math.Sqrt(v.X * v.X / (p.radiusX * p.radiusX) + v.Z * v.Z / (p.radiusZ * p.radiusZ)); return u >= lo && u < hi; }).Average(v => v.Y); Assert.True(Mean(0f, 0.3f) > p.height * 0.85f); Assert.True(Mean(0.8f, 0.95f) < p.height * 0.35f);
        foreach (var h in M.Spec.hills)
        {
            var hill = HillGeometry.Build(h); var t = HillGeometry.Trees(h, hill); Assert.True(t.TriangleCount <= 15 * 1200, h.id); if (h.trees <= 0f) { Assert.True(t.IsEmpty); continue; } Assert.True(t.TriangleCount >= 15 * 400, h.id + ": " + t.TriangleCount); Assert.True(t.Validate(out var e), e);
            Assert.True(MeshBuffers.Cross(t.Vertices[t.Triangles[0][1]] - t.Vertices[t.Triangles[0][0]], t.Vertices[t.Triangles[0][2]] - t.Vertices[t.Triangles[0][0]]).Y > 0f, "the crowns face inwards"); Assert.True(HillGeometry.Trees(h, hill, 0.35f).TriangleCount < t.TriangleCount * 0.5f);
        }
        var bad = Load(); var road = M.Main.Spline.PositionAt(4500f); bad.hills[0].x = road.X - bad.hills[0].radiusX; bad.hills[0].z = road.Z; Assert.Contains(RouteSpecValidator.Validate(bad, Defs.Keys.ToHashSet()), e => e.Contains("its foot must stay clear"));
    }

    [Fact]
    public void TheWoodsStandOnLandNoRoadReaches()
    {
        foreach (var w in M.Spec.woods)
        {
            var t = HillGeometry.Wood(w, 9f); Assert.InRange(t.TriangleCount / 15, 20, 950); Assert.True(t.Validate(out var e), e); int wet = 0, n = 0; for (int i = 0; i < t.Vertices.Count; i += 11) { n++; if (!M.Water.OnLand(t.Vertices[i].X, t.Vertices[i].Z)) wet++; } Assert.True(wet <= n * 0.02, w.id + ": " + wet + " of " + n + " trees in the water");
            foreach (var c in M.AllCorridors) for (float s = 0f; s < c.Length; s += 50f) { var q = c.Spline.PositionAt(s); for (int i = 0; i < t.Vertices.Count; i += 11 * 7) Assert.True(Math.Abs(t.Vertices[i].X - q.X) + Math.Abs(t.Vertices[i].Z - q.Z) > 300f, w.id + " comes near " + c.Id); }
        }
    }
}
