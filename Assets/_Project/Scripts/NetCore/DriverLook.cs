using System;

namespace ARO.NetCore
{
    /// <summary>
    /// What a player's driver wears, so that two players in the same model of car are two different people: the colour of the shirt, kaftan or racing top and the tone of the skin. The number travels with the
    /// player (one byte), every client dresses the same person the same way. Look 0 is the driver exactly as the vehicle file has them. Pure: colours in, colours out.
    /// </summary>
    public static class DriverLook
    {
        // the cloth colours are plain, washable everyday ones; index 0 is never used (look 0 changes nothing)
        static readonly byte[][] Tops =
        {
            null, new byte[] { 236, 233, 222 }, new byte[] { 24, 92, 66 }, new byte[] { 128, 32, 38 }, new byte[] { 34, 58, 112 }, new byte[] { 196, 142, 36 }, new byte[] { 92, 52, 104 }, new byte[] { 176, 84, 40 }, new byte[] { 70, 74, 80 },
        };
        static readonly float[] Skin = { 1f, 0.78f, 0.90f, 1.12f, 1.24f };
        public static int TopCount => Tops.Length - 1;
        public static int SkinCount => Skin.Length;

        /// <summary>A look for a player, the same on every visit: from their id (1..255, never 0). No id: 0, the driver as modelled.</summary>
        public static byte For(string playerId)
        {
            if (string.IsNullOrEmpty(playerId)) return 0;
            uint h = 2166136261; foreach (char c in playerId) { h ^= c; h *= 16777619; }
            return (byte)(1 + h % (uint)(TopCount * SkinCount));
        }

        public static int TopOf(byte look) => look == 0 ? 0 : 1 + (look - 1) % TopCount;
        public static float SkinOf(byte look) => look == 0 ? 1f : Skin[(look - 1) / TopCount % SkinCount];

        /// <summary>
        /// Recolours a driver mesh in place. `col` has 4 bytes a vertex (rgb + baked shadow), `par` 4 (metal, smoothness, paint mask, surface kind: 0 plain, 128 cloth), `arm` says which vertices follow an
        /// arm. The top is the cloth the arms wear most; every piece of that same cloth changes with it and keeps its folds, trousers, cap and shoes stay. Returns the number of cloth vertices changed.
        /// </summary>
        public static int Dress(byte[] col, byte[] par, bool[] arm, byte look)
        {
            if (look == 0) return 0;
            int n = col.Length / 4; if (par.Length != n * 4 || arm.Length != n) throw new ArgumentException("driver mesh: the lists do not have the same length");
            float skin = SkinOf(look);
            if (skin != 1f) for (int i = 0; i < n; i++) if (IsSkin(par, i)) for (int k = 0; k < 3; k++) col[i * 4 + k] = Byte(col[i * 4 + k] * skin);
            var top = TopColour(col, par, arm); if (top == null) return 0;
            var to = Tops[TopOf(look)]; float light = Light(top[0], top[1], top[2]); int changed = 0;
            for (int i = 0; i < n; i++)
            {
                if (!IsCloth(par, i) || !Same(col, i, top, light)) continue;
                float f = Math.Min(1.35f, Light(col[i * 4], col[i * 4 + 1], col[i * 4 + 2]) / light);
                for (int k = 0; k < 3; k++) col[i * 4 + k] = Byte(to[k] * f); changed++;
            }
            return changed;
        }

        static bool IsCloth(byte[] par, int i) => Math.Abs(par[i * 4 + 3] - 128) < 20;
        /// <summary>Skin is a plain surface with a little shine; close-cropped hair has none, eyes and glasses have much more.</summary>
        static bool IsSkin(byte[] par, int i) => par[i * 4 + 3] < 20 && par[i * 4 + 1] > 80 && par[i * 4 + 1] < 130;
        static float Light(float r, float g, float b) => Math.Max(1f, (r + g + b) / 3f);
        static byte Byte(float v) => (byte)Math.Max(0f, Math.Min(255f, (float)Math.Round(v)));

        static bool Same(byte[] col, int i, float[] top, float light)
        {
            float l = Light(col[i * 4], col[i * 4 + 1], col[i * 4 + 2]), f = l / light; if (f < 0.5f || f > 1.7f) return false;
            float d = 0f; for (int k = 0; k < 3; k++) d = Math.Max(d, Math.Abs(col[i * 4 + k] / l - top[k] / light)); return d < 0.16f;
        }

        /// <summary>The commonest cloth colour on the arms (in steps of 16), averaged; null when the arms wear no cloth.</summary>
        static float[] TopColour(byte[] col, byte[] par, bool[] arm)
        {
            var count = new int[4096]; int best = -1, n = col.Length / 4;
            for (int i = 0; i < n; i++) if (arm[i] && IsCloth(par, i)) { int b = Bin(col, i); if (++count[b] > (best < 0 ? 0 : count[best])) best = b; }
            if (best < 0) return null; var s = new float[3]; int m = 0;
            for (int i = 0; i < n; i++) if (arm[i] && IsCloth(par, i) && Bin(col, i) == best) { for (int k = 0; k < 3; k++) s[k] += col[i * 4 + k]; m++; }
            for (int k = 0; k < 3; k++) s[k] /= m; return s;
        }
        static int Bin(byte[] col, int i) => (col[i * 4] >> 4) << 8 | (col[i * 4 + 1] >> 4) << 4 | col[i * 4 + 2] >> 4;
    }
}
