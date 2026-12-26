using System;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>Kaduna (tools/cities/kaduna.py, docs/KADUNA_CITY.md): the highway from Kawo, Ahmadu Bello Way and three bridges over a river with natural banks.</summary>
public class KadunaRouteTests : CityDistrict<KadunaRouteTests>
{
    protected override string Id => "ng-kaduna-city"; protected override string SkylineFile => "kaduna_skyline.json"; protected override float LongestMain => 14000f;

    [Fact]
    public void TheCityHasItsLandmarksChurchesAndMosques()
    {
        int single(string p) => M.Spec.skyline.Where(s => !s.beyond && s.prop == p).Sum(s => s.at.Length / 4); foreach (var p in new[] { "lmk_kaduna_lugard_hall_a", "lmk_kaduna_sultan_bello_mosque_a" }) Assert.Equal(1, single(p));
        Assert.Equal(4, M.Spec.props.Count(p => p.prop == "kaduna_rail_span_a")); Assert.True(Placed(k => k.Contains("church") || k.Contains("chapel")) >= 20, "churches"); Assert.True(Placed(k => k.Contains("mosque")) >= 20, "mosques"); Assert.True(Placed(k => k == "kaduna_office_dark_a") >= 20, "offices");
    }

    [Fact]
    public void ThreeBridgesCrossTheRiverAndEveryOtherRoadIsDry()
    {
        Assert.Single(M.Spec.bridges); Assert.Equal(2, M.Spec.roads.Count(r => r.decks != null && r.decks.Length > 0)); var w = M.Water; Assert.True(w.Spec.River);
        int ground = 0, wet = 0; foreach (var c in M.AllCorridors) for (float s = 3f; s < c.Length; s += 6f) { var q = c.Spline.PositionAt(s); bool deck = c.InBridge(s, out _); if (w.Shore(q.X, q.Z) < 0f) { wet++; Assert.True(deck && q.Y > w.Spec.level + 6f, c.Id + " at " + s + " is in the river"); } else if (!deck) { ground++; Assert.True(q.Y > w.Spec.level + 1f, c.Id); } }
        Assert.True(ground > 10000 && wet > 60, ground + " " + wet);
    }

    [Fact]
    public void TheRiverBankIsAWholeSlopeAboveTheGroundWithAFenceAtTheWater()
    {
        var w = M.Water; float land = 10f, last = -1e9f; for (float d = -2.5f; d <= ShoreGeometry.QuayWidth; d += 0.5f)
        {   // the seen bank rises all the way and hides the coarse ground under it
            float y = ShoreGeometry.BankHeight(w.Spec, land, d), t = d <= 3f ? w.Spec.bed : Mathx.Lerp(w.Spec.bed, land, Mathx.SmoothStep(Mathx.Clamp01((d - 3f) / (w.Spec.bank - 3f)))); Assert.True(y > last); last = y; Assert.True(y >= t + 0.04f, d + ": bank " + y + " ground " + t);
        }
        Assert.True(ShoreGeometry.BankHeight(w.Spec, land, -2.5f) < w.Spec.level - 0.5f); var p = M.Main.Spline.PositionAt(M.Spec.bridges[0].startS); int tris = 0, fence = 0; float x0 = (float)Math.Floor(p.X / 200f) * 200f, z0 = (float)Math.Floor(p.Z / 200f) * 200f;
        for (int i = -3; i <= 3; i++) for (int j = -3; j <= 3; j++)
            {
                float x = x0 + i * 200f, z = z0 + j * 200f; var o = new V3(x, 0f, z); var a = ShoreGeometry.BuildChunk(M, x, z, x + 200f, z + 200f, o); var f = ShoreGeometry.Fence(M, x, z, x + 200f, z + 200f, o); Assert.Equal(a.IsEmpty, f.IsEmpty); if (a.IsEmpty) continue; Assert.True(a.Validate(out var e), e); Assert.True(f.Validate(out e), e); tris += a.TriangleCount; fence += f.TriangleCount;
                var v = a.Triangles[RoadSub.Verge]; for (int k = 0; k < v.Count; k += 3) Assert.True(MeshBuffers.Cross(a.Vertices[v[k + 1]] - a.Vertices[v[k]], a.Vertices[v[k + 2]] - a.Vertices[v[k]]).Y > 0f, "a piece of the bank faces down"); Assert.Empty(a.Triangles[RoadSub.Concrete]);
            }
        Assert.True(tris > 1500 && fence > 200, tris + " " + fence);
        var bad = Load(); bad.water.shore = "cliff"; Assert.Contains(RouteSpecValidator.Validate(bad, Defs.Keys.ToHashSet()), e => e.Contains("water: shore must be"));
    }
}
