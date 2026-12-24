using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    // Trees on the open ground of a city (Abuja, 2026-12-24): behind the houses, in the parks, along the edge of the map. Optional: a route without `greenery` is built exactly as before.

    /// <summary>One kind of tree: how often it is chosen and how far it is kept from a wall.</summary>
    [Serializable] public class GreenKind { public string prop; public float weight = 1f, room = 3f; }

    /// <summary>Trees scattered over all ground that no road, plate, building or water takes: at most `perHectare` where they stand thickest, in patches of about `patch` metres with open ground between; `bare` is the share left open.
    /// `keepOff`: circles (x, z, radius) that stay free, round the single landmarks.</summary>
    [Serializable]
    public class GreenerySpec
    {
        public GreenKind[] kinds = new GreenKind[0]; public float perHectare = 25f, patch = 170f, bare = 0.35f, margin = 3.5f; public float[] keepOff = new float[0];
        /// <summary>JsonUtility makes an empty object for a field the file does not have.</summary>
        public bool Exists => kinds != null && kinds.Length > 0;
    }

    public static class Greenery
    {
        const float Reach = 45f;                         // a building whose middle lies this far outside the chunk can still reach into it

        public static void Validate(RouteSpec spec, ISet<string> known, List<string> e)
        {
            var g = spec.greenery; if (g == null || !g.Exists) return;
            foreach (var k in g.kinds) { if (k == null || string.IsNullOrEmpty(k.prop) || !(k.weight > 0f) || !(k.room >= 0f && k.room <= 12f)) e.Add("greenery: a kind needs a prop, a weight above 0 and room of 0..12 m"); else if (known != null && !known.Contains(k.prop)) e.Add("greenery: unknown prop '" + k.prop + "'"); }
            if (!(g.perHectare >= 1f && g.perHectare <= 80f)) e.Add("greenery: perHectare must be 1..80"); if (!(g.patch >= 40f && g.patch <= 1000f)) e.Add("greenery: patch must be 40..1000 m");
            if (!(g.bare >= 0f && g.bare < 1f)) e.Add("greenery: bare must be 0..1"); if (!(g.margin >= 1f && g.margin <= 20f)) e.Add("greenery: margin must be 1..20 m"); if (g.keepOff != null && g.keepOff.Length % 3 != 0) e.Add("greenery: keepOff holds x, z, radius of each circle");
        }

        static float Patch(int seed, float x, float z)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(z); float fx = Mathx.SmoothStep(x - i), fz = Mathx.SmoothStep(z - j);
            return Mathx.Lerp(Mathx.Lerp(Mathx.Hash01(seed, i, j), Mathx.Hash01(seed, i + 1, j), fx), Mathx.Lerp(Mathx.Hash01(seed, i, j + 1), Mathx.Hash01(seed, i + 1, j + 1), fx), fz);
        }

        /// <summary>The trees of one chunk. Every cell of a fixed grid decides by itself, so the result does not depend on which chunks are loaded. `res` already holds the chunk's other props.</summary>
        public static void AddToChunk(RouteModel m, float minX, float minZ, float maxX, float maxZ, float density, List<PropInstance> res)
        {
            var g = m.Spec.greenery; if (g == null || !g.Exists) return;
            float cell = 100f / (float)Math.Sqrt(g.perHectare), total = 0f; foreach (var k in g.kinds) total += k.weight; int seed = m.Spec.seed + 90001, others = res.Count; List<FrontagePlacement> lots = null;
            for (int i = (int)Math.Floor(minX / cell) - 1; i <= maxX / cell + 1; i++)
                for (int j = (int)Math.Floor(minZ / cell) - 1; j <= maxZ / cell + 1; j++)
                {
                    float x = (i + 0.15f + 0.7f * Mathx.Hash01(seed, i, j)) * cell, z = (j + 0.15f + 0.7f * Mathx.Hash01(seed + 1, i, j)) * cell; if (x < minX || x >= maxX || z < minZ || z >= maxZ) continue;
                    float n = 0.65f * Patch(seed + 2, x / g.patch, z / g.patch) + 0.35f * Patch(seed + 3, x / g.patch * 2.7f, z / g.patch * 2.7f), p = Mathx.Clamp01((n - g.bare) / 0.25f); if (Mathx.Hash01(seed + 4, i, j) >= p * density) continue;
                    float w = Mathx.Hash01(seed + 5, i, j) * total; var kind = g.kinds[g.kinds.Length - 1]; foreach (var k in g.kinds) { if (w < k.weight) { kind = k; break; } w -= k.weight; }
                    if (m.Terrain.InsideFormation(x, z, g.margin)) continue; if (m.Water != null && m.Water.Shore(x, z) < ShoreGeometry.QuayWidth + 2f) continue;
                    bool free = true; for (int q = 0; g.keepOff != null && q + 2 < g.keepOff.Length && free; q += 3) { float dx = g.keepOff[q] - x, dz = g.keepOff[q + 1] - z, r = g.keepOff[q + 2] + kind.room; free = dx * dx + dz * dz >= r * r; }
                    for (int q = 0; q < others && free; q++) { float dx = res[q].Pos.X - x, dz = res[q].Pos.Z - z; free = dx * dx + dz * dz >= 16f; }
                    if (!free) continue; if (lots == null) lots = FrontagePlacer.Near(m, minX - Reach, minZ - Reach, maxX + Reach, maxZ + Reach);
                    foreach (var b in lots) if (b.Inside(x, z, kind.room)) { free = false; break; }
                    if (!free) continue;
                    res.Add(new PropInstance { Prop = kind.prop, Origin = "greenery", Pos = new V3(x, m.Terrain.HeightAt(x, z), z), YawDeg = 360f * Mathx.Hash01(seed + 6, i, j), Scale = 0.8f + 0.45f * Mathx.Hash01(seed + 7, i, j) });
                }
        }
    }
}
