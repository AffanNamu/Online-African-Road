using ARO.NetCore;
using UnityEngine;

namespace ARO.World
{
    /// <summary>
    /// Materials for the generated world. Everything derives from one URP Lit template (so the shader is guaranteed to be in the player build)
    /// and uses small PROCEDURAL tiling textures (no external art). These are development materials: production PBR sets replace the textures
    /// without any code change. Texture memory: about 0.7 MB asphalt, 3.1 MB per ground texture (768 px with mipmaps), the rest below 0.25 MB each.
    /// </summary>
    public sealed class WorldMaterials
    {
        public readonly Material[] Road = new Material[RoadSub.CountE1];     // slots 0..6 are the original road strips; 7..11 (kerb, painted kerb, walkway, planter, gutter) exist only in the mesh of a corridor that uses them
        public readonly Material[] Prop = new Material[PropSub.Count];
        public Material TerrainLush, TerrainDry;
        /// <summary>The ground texture covers 1 / GroundTiling terrain UV tiles (16 m each): 64 m.</summary>
        public const float GroundTiling = 0.25f;
        /// <summary>True when the three emissive prop slots (lamp, glow, beacon) use the unlit ARO/LampEmit material that StreetLightSystem drives; false when they are the plain lit fallback.</summary>
        public bool Emissive { get; private set; }

        public Material[] WeatherSet => new[] { Road[RoadSub.Asphalt], Road[RoadSub.Shoulder] };

        /// <summary>`ground` (TerrainSpec.materialByZone): "coast" = a big town by the sea, worn concrete, tarmac and grey sand; "garden" = Abuja, mown grass over red-brown earth; empty = the savanna's grass and red laterite.</summary>
        public static WorldMaterials Create(Material template, string ground = null)
        {
            bool coast = ground == "coast", garden = ground == "garden";
            Shader fallback = Shader.Find("Universal Render Pipeline/Lit");
            Material Make(string name, Color col, float smooth, float metal, Texture2D tex)
            {
                var m = template != null ? new Material(template) : new Material(fallback);
                m.name = "ARO_" + name; m.enableInstancing = true;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col); else m.color = col;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                if (tex != null) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); else m.mainTexture = tex; }
                return m;
            }
            var w = new WorldMaterials();
            w.Road[RoadSub.Asphalt] = Make("Asphalt", Color.white, 0.18f, 0f, ProcTex.Grain(256, new Color(0.15f, 0.15f, 0.16f), new Color(0.24f, 0.24f, 0.25f), 3, 11, 0.07f));
            w.Road[RoadSub.Shoulder] = Make("Shoulder", Color.white, 0.12f, 0f, ProcTex.Grain(128, new Color(0.30f, 0.29f, 0.27f), new Color(0.40f, 0.38f, 0.34f), 3, 12, 0.06f));
            w.Road[RoadSub.Verge] = Make("Verge", Color.white, 0.05f, 0f, coast ? ProcTex.Grain(128, new Color(0.40f, 0.37f, 0.32f), new Color(0.53f, 0.49f, 0.42f), 4, 13, 0.08f) : ProcTex.Grain(128, new Color(0.40f, 0.27f, 0.17f), new Color(0.52f, 0.37f, 0.23f), 4, 13, 0.08f));
            w.Road[RoadSub.Concrete] = Make("Concrete", Color.white, 0.10f, 0f, ProcTex.Grain(128, new Color(0.58f, 0.58f, 0.56f), new Color(0.72f, 0.72f, 0.70f), 3, 14, 0.04f));
            w.Road[RoadSub.MarkWhite] = Make("MarkWhite", new Color(0.92f, 0.92f, 0.88f), 0.25f, 0f, null);
            w.Road[RoadSub.MarkYellow] = Make("MarkYellow", new Color(0.95f, 0.72f, 0.10f), 0.25f, 0f, null);
            w.Road[RoadSub.Metal] = Make("GuardrailMetal", new Color(0.62f, 0.64f, 0.66f), 0.55f, 0.6f, null);
            // E1 strips (urban cross-sections): development materials like the rest; production PBR sets replace the textures without code changes
            w.Road[RoadSub.Kerb] = Make("Kerb", Color.white, 0.10f, 0f, ProcTex.Grain(128, new Color(0.62f, 0.62f, 0.60f), new Color(0.76f, 0.76f, 0.73f), 3, 18, 0.03f));
            w.Road[RoadSub.KerbPainted] = Make("KerbPainted", Color.white, 0.12f, 0f, ProcTex.Stripes(16, new Color(0.93f, 0.93f, 0.90f), new Color(0.05f, 0.05f, 0.05f), 4));
            w.Road[RoadSub.Sidewalk] = Make("Sidewalk", Color.white, 0.08f, 0f, ProcTex.Grain(128, new Color(0.60f, 0.58f, 0.54f), new Color(0.74f, 0.72f, 0.67f), 3, 15, 0.05f));
            w.Road[RoadSub.Planter] = Make("Planter", Color.white, 0.04f, 0f, ProcTex.Patchy(128, new Color(0.18f, 0.30f, 0.08f), new Color(0.30f, 0.42f, 0.13f), new Color(0.36f, 0.27f, 0.16f), 16));
            w.Road[RoadSub.Drain] = Make("Drain", Color.white, 0.10f, 0f, ProcTex.Grain(128, new Color(0.26f, 0.26f, 0.26f), new Color(0.36f, 0.36f, 0.35f), 3, 17, 0.05f));
            // The ground (owner direction of 2026-11-15, realistic look): savanna, not a 16 m carpet. One 768 px texture covers 64 m (the material tiles it at a quarter of the terrain's 16 m UV
            // tile: 12 px per metre, repeating four times less often than before; 768 rather than 1024 px because WebGL builds it at start-up, about 0.2 s natively), with grass patches over laterite at three scales, tufts with darker hollows and pebbles in the bare soil.
            // Prototyped as pictures first; the mean brightness stays within 10% of the old textures, so the measured lighting checks hold.
            w.TerrainLush = Make("TerrainLush", Color.white, 0.04f, 0f, garden ? ProcTex.Ground(768, new Color(0.37f, 0.40f, 0.20f), new Color(0.19f, 0.31f, 0.10f), new Color(0.43f, 0.31f, 0.21f), new Color(0.33f, 0.24f, 0.16f), 0.15f, 21) : coast ? ProcTex.Ground(768, new Color(0.45f, 0.44f, 0.27f), new Color(0.24f, 0.33f, 0.13f), new Color(0.55f, 0.50f, 0.41f), new Color(0.42f, 0.38f, 0.31f), 0.06f, 21) : ProcTex.Ground(768, new Color(0.44f, 0.38f, 0.21f), new Color(0.21f, 0.30f, 0.10f), new Color(0.44f, 0.29f, 0.18f), new Color(0.33f, 0.22f, 0.14f), 0.10f, 21));
            w.TerrainDry = Make("TerrainDry", Color.white, 0.04f, 0f, garden ? ProcTex.Ground(768, new Color(0.40f, 0.42f, 0.22f), new Color(0.22f, 0.34f, 0.12f), new Color(0.46f, 0.35f, 0.25f), new Color(0.36f, 0.27f, 0.19f), 0.09f, 22) : coast ? ProcTex.City(768, 24) : ProcTex.Ground(768, new Color(0.62f, 0.53f, 0.33f), new Color(0.36f, 0.40f, 0.18f), new Color(0.60f, 0.42f, 0.27f), new Color(0.44f, 0.31f, 0.20f), -0.12f, 22));
            foreach (var t in new[] { w.TerrainLush, w.TerrainDry }) { t.mainTextureScale = new Vector2(GroundTiling, GroundTiling); if (t.HasProperty("_BaseMap")) t.SetTextureScale("_BaseMap", new Vector2(GroundTiling, GroundTiling)); }
            w.Prop[PropSub.Wall] = Make("PropWall", new Color(0.80f, 0.74f, 0.64f), 0.08f, 0f, null);
            w.Prop[PropSub.Roof] = Make("PropRoof", new Color(0.46f, 0.30f, 0.24f), 0.30f, 0.25f, null);
            w.Prop[PropSub.Foliage] = Make("PropFoliage", new Color(0.13f, 0.31f, 0.09f), 0.05f, 0f, null);
            w.Prop[PropSub.Trunk] = Make("PropTrunk", new Color(0.36f, 0.26f, 0.17f), 0.05f, 0f, null);
            w.Prop[PropSub.Metal] = Make("PropMetal", new Color(0.50f, 0.52f, 0.55f), 0.45f, 0.5f, null);
            w.Prop[PropSub.SignPanel] = Make("PropSignPanel", new Color(0.03f, 0.34f, 0.19f), 0.20f, 0f, null);
            w.Prop[PropSub.Accent] = Make("PropAccent", new Color(0.86f, 0.55f, 0.10f), 0.20f, 0f, null);
            w.Prop[PropSub.Glass] = Make("PropGlass", new Color(0.10f, 0.14f, 0.20f), 0.90f, 0f, null);
            // The emissive slots (lit lamp faces, lit windows and bulbs, mast beacons). These plain lit materials are the safe default: every slot of a prop mesh has a material, and a prop looks like a pale
            // lamp or a dull window in daylight. The street-lighting system (StreetLightSystem) replaces them with its unlit emissive material that follows the lamp factor.
            w.Prop[PropSub.Lamp] = Make("PropLamp", new Color(0.78f, 0.76f, 0.70f), 0.35f, 0f, null);
            w.Prop[PropSub.Glow] = Make("PropGlow", new Color(0.30f, 0.30f, 0.28f), 0.60f, 0f, null);
            w.Prop[PropSub.Beacon] = Make("PropBeacon", new Color(0.35f, 0.05f, 0.04f), 0.40f, 0f, null);
            var emit = Resources.Load<Material>("Lighting/ARO_LampEmit");
            if (emit != null && emit.shader != null && emit.shader.isSupported)
            {   // the real emissive materials: unlit, lit by the lamp factor (StreetLightSystem); these replace the plain fallbacks above
                EmitSlot(w, PropSub.Lamp, emit, new Color(0.62f, 0.64f, 0.66f)); EmitSlot(w, PropSub.Glow, emit, new Color(0.10f, 0.14f, 0.20f)); EmitSlot(w, PropSub.Beacon, emit, new Color(0.35f, 0.05f, 0.04f));
                w.Emissive = true;
            }
            return w;
        }

        static void EmitSlot(WorldMaterials w, int sub, Material template, Color off)
        {
            Kill(w.Prop[sub]); var m = new Material(template) { name = "ARO_PropEmit" + sub }; m.SetColor("_BaseColor", off); m.SetColor("_EmissionColor", Color.black); w.Prop[sub] = m;
        }

        public void DestroyAll()
        {
            foreach (var m in Road) Kill(m);
            foreach (var m in Prop) Kill(m);
            Kill(TerrainLush); Kill(TerrainDry);
        }

        // Destroy() is play-mode only (it logs an error in edit mode, where the tests run); DestroyImmediate is the edit-mode equivalent.
        static void Kill(Object o) { if (o == null) return; if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
    }

    /// <summary>Small seamless procedural textures (periodic value noise). Development art only.</summary>
    public static class ProcTex
    {
        static float Hash(int seed, int x, int y)
        {
            unchecked { uint h = (uint)(seed * 374761393 + x * 668265263 + y * 2147483647); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xFFFF) / 65535f; }
        }

        // Periodic value noise: `cells` lattice cells wrap around the texture, so it tiles without seams.
        static float Noise(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells; int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y); float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int xa = ((x0 % cells) + cells) % cells, xb = (xa + 1) % cells, ya = ((y0 % cells) + cells) % cells, yb = (ya + 1) % cells;
            float a = Hash(seed, xa, ya), b = Hash(seed, xb, ya), c = Hash(seed, xa, yb), d = Hash(seed, xb, yb);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int baseCells, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f; int cells = baseCells;
            for (int o = 0; o < octaves; o++) { sum += amp * Noise(u, v, cells, seed + o * 31); norm += amp; amp *= 0.5f; cells *= 2; }
            return sum / norm;
        }

        static Texture2D Finish(Color32[] px, int size, string name, bool keepReadable)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels32(px); t.Apply(true, !keepReadable);       // after upload the CPU copy is dropped (halves the memory) unless a test needs to read the pixels
            return t;
        }

        /// <summary>Fine grain between two colours (asphalt, dust, concrete).</summary>
        public static Texture2D Grain(int size, Color a, Color b, int baseCells, int seed, float speckle, bool keepReadable = false)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float n = Fbm(u, v, baseCells * 4, 4, seed);
                    float g = Hash(seed + 99, x, y);
                    var c = Color.Lerp(a, b, n); float s = (g - 0.5f) * speckle * 2f;
                    px[y * size + x] = new Color32(Cb(c.r + s), Cb(c.g + s), Cb(c.b + s), 255);
                }
            return Finish(px, size, "ProcGrain" + seed, keepReadable);
        }

        /// <summary>Bands of two colours across the texture's V direction (a painted kerb: with the road's 4 m texture tile, `bands` = 4 gives 1 m stripes along the road).</summary>
        public static Texture2D Stripes(int size, Color a, Color b, int bands)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                var c = ((y * bands / size) & 1) == 0 ? a : b;
                for (int x = 0; x < size; x++) px[y * size + x] = new Color32(Cb(c.r), Cb(c.g), Cb(c.b), 255);
            }
            return Finish(px, size, "ProcStripes" + bands, false);
        }

        /// <summary>Large soft patches of a second colour over a two-colour base (grass and soil).</summary>
        public static Texture2D Patchy(int size, Color a, Color b, Color patch, int seed, bool keepReadable = false)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    var c = Color.Lerp(a, b, Fbm(u, v, 6, 4, seed));
                    float p = Mathf.Clamp01((Fbm(u, v, 3, 3, seed + 500) - 0.55f) / 0.25f); p = p * p * (3f - 2f * p); c = Color.Lerp(c, patch, p * 0.7f);
                    float g = (Hash(seed + 7, x, y) - 0.5f) * 0.08f;
                    px[y * size + x] = new Color32(Cb(c.r + g), Cb(c.g + g), Cb(c.b + g), 255);
                }
            return Finish(px, size, "ProcPatchy" + seed, keepReadable);
        }

        static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }

        /// <summary>
        /// Savanna ground: patches of grass (dry gold to green) over laterite soil at three scales (about 20 m, 5 m and 0.7 m over a 64 m texture), grass tufts with lit tops and darker hollows,
        /// pebbles in the bare soil. `cover` shifts the share of grass (+ more, - less). Seamless (periodic noise). The same formulas were prototyped as pictures before this was written.
        /// </summary>
        public static Texture2D Ground(int size, Color dryGrass, Color greenGrass, Color soil, Color darkSoil, float cover, int seed, bool keepReadable = false)
        {
            var px = new Color32[size * size]; int tuftA = Mathf.Max(4, size / 6), tuftB = Mathf.Max(8, size / 3);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float macro = Fbm(u, v, 3, 3, seed), mid = Fbm(u, v, 12, 3, seed + 100), fine = Fbm(u, v, 96, 2, seed + 200);
                    float tuft = Noise(u, v, tuftA, seed + 300) * 0.55f + Noise(u, v, tuftB, seed + 301) * 0.45f;
                    float grass = Smooth(0.42f - cover, 0.62f - cover, macro * 0.55f + mid * 0.45f + (fine - 0.5f) * 0.25f);
                    var g = Color.Lerp(dryGrass, greenGrass, Smooth(0.45f, 0.75f, mid * 0.7f + macro * 0.3f)) * (0.80f + 0.32f * tuft);
                    var so = Color.Lerp(soil, darkSoil, Smooth(0.25f, 0.85f, mid * 0.6f + fine * 0.4f) * 0.8f);
                    float peb = Hash(seed + 7, x, y); if (peb > 0.985f) so *= 1.35f; else if (peb < 0.012f) so *= 0.7f;
                    var c = Color.Lerp(so, g, grass * (0.75f + 0.25f * tuft)); float n = 1f + (Hash(seed + 9, x, y) - 0.5f) * 0.07f;
                    px[y * size + x] = new Color32(Cb(c.r * n), Cb(c.g * n), Cb(c.b * n), 255);
                }
            return Finish(px, size, "ProcGround" + seed, keepReadable);
        }

        /// <summary>
        /// Forest seen from outside, one tile of about 110 m with some 260 crowns: every crown lit on top and dark at its foot, no two the same green, gaps between them nearly black, dry ones here and there. Seamless; the wooded slopes of
        /// Mount Patti (Lokoja). Prototyped as a picture with the same formulas first.
        /// </summary>
        public static Texture2D Canopy(int size, int seed, bool keepReadable = false)
        {
            const int N = 16; var px = new Color32[size * size]; Color dark = new Color(0.050f, 0.075f, 0.030f), deep = new Color(0.120f, 0.200f, 0.065f), light = new Color(0.260f, 0.345f, 0.115f), dry = new Color(0.350f, 0.290f, 0.140f);
            float H(int a, int b, int k) => ARO.NetCore.Mathx.Hash01(seed + k, ((a % N) + N) % N, ((b % N) + N) % N);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size, fx = u * N, fy = v * N, best = 9f, bx = 0f, by = 0f; int cx = Mathf.FloorToInt(fx), cy = Mathf.FloorToInt(fy), wa = 0, wb = 0;
                    for (int a = cx - 1; a <= cx + 1; a++) for (int b = cy - 1; b <= cy + 1; b++)
                        {
                            float qx = a + 0.15f + 0.7f * H(a, b, 1) - fx, qy = b + 0.15f + 0.7f * H(a, b, 2) - fy, d = Mathf.Sqrt(qx * qx + qy * qy) / (0.62f + 0.42f * H(a, b, 3)); if (d < best) { best = d; wa = a; wb = b; bx = qx; by = qy; }
                        }
                    float fine = Fbm(u, v, 40, 3, seed + 20), round = Mathf.Clamp01(1f - best + (fine - 0.5f) * 0.35f), lit = Mathf.Clamp01(0.45f + 0.55f * round - 0.45f * by - 0.12f * bx), kind = H(wa, wb, 4);
                    var c = Color.Lerp(deep, light, Mathf.Clamp01(0.75f * kind + 0.5f * (fine - 0.35f))); if (kind > 0.90f) c = Color.Lerp(c, dry, 0.45f); c = Color.Lerp(dark, c, Smooth(0.03f, 0.34f, round) * (0.35f + 0.65f * lit)) * (0.80f + 0.45f * fine);
                    px[y * size + x] = new Color32(Cb(c.r), Cb(c.g), Cb(c.b), 255);
                }
            return Finish(px, size, "ProcCanopy" + seed, keepReadable);
        }

        /// <summary>Bare granite seen from far: warm grey with paler sheets, dark water streaks running down the V direction, rust and lichen patches, shrubs in the cracks.</summary>
        public static Texture2D Rock(int size, int seed, bool keepReadable = false)
        {
            var px = new Color32[size * size]; Color a = new Color(0.55f, 0.51f, 0.47f), b = new Color(0.40f, 0.37f, 0.35f), rust = new Color(0.50f, 0.38f, 0.28f), dark = new Color(0.17f, 0.17f, 0.17f), bush = new Color(0.21f, 0.26f, 0.12f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size, broad = Fbm(u, v, 3, 4, seed), fine = Fbm(u, v, 24, 3, seed + 40), wob = (Fbm(u, v, 4, 2, seed + 70) - 0.5f) * 0.05f;
                    var c = Color.Lerp(Color.Lerp(a, b, Smooth(0.35f, 0.65f, broad)), rust, 0.55f * Smooth(0.55f, 0.75f, Fbm(u, v, 5, 3, seed + 90)));
                    float streak = Noise(u + wob, 0.5f + v * 0.04f, 46, seed + 110) * 0.6f + Noise(u + wob, 0.2f + v * 0.03f, 17, seed + 130) * 0.4f; c = Color.Lerp(c, dark, 0.62f * Smooth(0.56f, 0.78f, streak) * Smooth(0.30f, 0.60f, Fbm(u, v, 6, 2, seed + 150)));
                    float green = Smooth(0.62f, 0.72f, Fbm(u, v, 14, 3, seed + 170) * 0.7f + broad * 0.3f); c = Color.Lerp(c, bush, 0.8f * green) * (0.86f + 0.28f * fine); px[y * size + x] = new Color32(Cb(c.r), Cb(c.g), Cb(c.b), 255);
                }
            return Finish(px, size, "ProcRock" + seed, keepReadable);
        }

        /// <summary>
        /// The ground between the houses of a big coastal town, one 64 m texture: cast concrete yards with 4 m slabs, grey sand, thin worn tarmac, weeds in the cracks. Low contrast on purpose: seen from a bridge it repeats many
        /// times. Seamless; prototyped as a picture with the same formulas first.
        /// </summary>
        public static Texture2D City(int size, int seed, bool keepReadable = false)
        {
            var px = new Color32[size * size]; int tuftA = Mathf.Max(4, size / 6), tuftB = Mathf.Max(8, size / 3), slab = Mathf.Max(4, size / 16);
            Color sandA = new Color(0.56f, 0.52f, 0.45f), sandB = new Color(0.46f, 0.42f, 0.36f), concA = new Color(0.57f, 0.55f, 0.51f), concB = new Color(0.47f, 0.455f, 0.42f), tarA = new Color(0.34f, 0.335f, 0.33f), tarB = new Color(0.26f, 0.26f, 0.26f), dry = new Color(0.42f, 0.42f, 0.24f), green = new Color(0.22f, 0.33f, 0.13f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size, macro = Fbm(u, v, 4, 3, seed), mid = Fbm(u, v, 12, 3, seed + 100), fine = Fbm(u, v, 96, 2, seed + 200);
                    float pave = Smooth(0.36f, 0.62f, macro * 0.45f + mid * 0.35f + fine * 0.2f), tar = Smooth(0.50f, 0.66f, Fbm(u, v, 9, 4, seed + 400) * 0.75f + fine * 0.25f) * 0.42f;
                    var conc = Color.Lerp(concA, concB, Smooth(0.3f, 0.8f, mid * 0.5f + fine * 0.5f)); int jx = x % slab, jy = y % slab; bool joint = jx == 0 || jy == 0; conc *= 1f + (Hash(seed + 60, x / slab, y / slab) - 0.5f) * 0.07f - (joint ? 0.10f : 0f);
                    var c = Color.Lerp(Color.Lerp(Color.Lerp(sandA, sandB, Smooth(0.25f, 0.85f, mid * 0.6f + fine * 0.4f)), conc, pave), Color.Lerp(tarA, tarB, Smooth(0.3f, 0.8f, fine)), tar);
                    float weeds = Smooth(0.58f, 0.72f, Fbm(u, v, 9, 3, seed + 500) * 0.6f + mid * 0.2f + fine * 0.2f) * (1f - 0.8f * pave) * (1f - 1.6f * tar);
                    if (weeds > 0.001f) { float tuft = Noise(u, v, tuftA, seed + 300) * 0.55f + Noise(u, v, tuftB, seed + 301) * 0.45f; c = Color.Lerp(c, Color.Lerp(dry, green, Smooth(0.4f, 0.7f, mid)) * (0.8f + 0.32f * tuft), weeds * (0.75f + 0.25f * tuft)); }
                    float peb = Hash(seed + 7, x, y), n = (peb > 0.988f ? 1.3f : peb < 0.012f ? 0.72f : 1f) * (1f + (Hash(seed + 9, x, y) - 0.5f) * 0.07f);
                    px[y * size + x] = new Color32(Cb(c.r * n), Cb(c.g * n), Cb(c.b * n), 255);
                }
            return Finish(px, size, "ProcCity" + seed, keepReadable);
        }

        static byte Cb(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
    }
}
