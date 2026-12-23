using System;

namespace ARO.NetCore
{
    /// <summary>The horns of the traffic, worked out from their notes: two plates a third apart for a car, one thin voice for an okada, a deep chord for a lorry or a bus, three notes in a row for a danfo.</summary>
    public static class HornTones
    {
        public const int Rate = 22050;

        /// <summary>`turn` 0 to 2: a tap, two taps, a longer blast.</summary>
        public static void Horn(string kind, int turn, out float[] data)
        {
            float[] notes; switch (kind) { case "bike": notes = new[] { 622f }; break; case "keke": notes = new[] { 466f, 474f }; break; case "truck": notes = new[] { 185f, 233f, 277f }; break; default: notes = new[] { 415f, 523f }; break; }
            (float at, float len, float up)[] taps;
            if (kind == "danfo") taps = turn == 0 ? new[] { (0f, .13f, 1f), (.17f, .13f, 1.26f), (.34f, .30f, 1.5f) } : turn == 1 ? new[] { (0f, .12f, 1.26f), (.16f, .12f, 1.26f), (.32f, .28f, 1f) } : new[] { (0f, .55f, 1.12f) };
            else taps = turn == 0 ? new[] { (0f, .22f, 1f) } : turn == 1 ? new[] { (0f, .13f, 1f), (.20f, .24f, 1f) } : new[] { (0f, kind == "truck" ? .95f : .62f, 1f) };
            float end = 0f; foreach (var t in taps) end = Math.Max(end, t.at + t.len); data = new float[(int)((end + 0.10f) * Rate)]; float top = 1e-6f;
            foreach (var (at, len, up) in taps)
                for (int n = 0, first = (int)(at * Rate); n < (int)((len + 0.05f) * Rate) && first + n < data.Length; n++)
                {
                    float t = n / (float)Rate, env = Math.Min(1f, t / 0.008f) * (t > len ? Math.Max(0f, 1f - (t - len) / 0.05f) : 1f), s = 0f;
                    foreach (var f0 in notes) { float f = f0 * up; for (int h = 1; h <= 9 && f * h < Rate * 0.45f; h++) s += (float)Math.Sin(2.0 * Math.PI * f * h * t + h * 0.7f) * (h == 2 || h == 3 ? 1.1f : 1f) / (0.6f + h * 0.8f); }
                    data[first + n] += (float)Math.Tanh(s * 0.9f / notes.Length) * env;
                }
            foreach (var v in data) top = Math.Max(top, Math.Abs(v)); for (int i = 0; i < data.Length; i++) data[i] *= 0.9f / top;
        }
    }
}
