using System;
using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>The small signs of the car's screen (docs/CAR_SCREEN.md): the turns, the player's arrow, the pin of the destination, the keys of the music player. Drawn from a few strokes and shapes, smooth at the edge, white so that the caller tints them.</summary>
    public static class CarIcons
    {
        const int N = 128; static readonly Dictionary<string, Sprite> _made = new Dictionary<string, Sprite>();
        /// <summary>The sign of a step of the way.</summary>
        public static Sprite Of(NavStep s)
        {
            switch (s.Turn)
            {
                case NavTurn.SlightRight: return Get("slight", false); case NavTurn.Right: return Get("turn", false); case NavTurn.SharpRight: return Get("sharp", false); case NavTurn.SlightLeft: return Get("slight", true); case NavTurn.Left: return Get("turn", true); case NavTurn.SharpLeft: return Get("sharp", true);
                case NavTurn.UTurn: return Get("uturn", false); case NavTurn.Roundabout: return Get("round", false); case NavTurn.Arrive: return Get("pin", false); default: return Get("straight", false);
            }
        }

        /// <summary>slight, turn, sharp, uturn, round, straight, pin, car, play, pause, next, back, plus, minus, whole, follow, close, stop.</summary>
        public static Sprite Get(string name, bool mirrored = false)
        {
            string key = mirrored ? name + "-" : name; if (_made.TryGetValue(key, out var s) && s != null) return s; var f = Shape(name); var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f; px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - f(mirrored ? -u : u, v) * N * 0.5f) * 255f)); }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = "Car_" + key }; t.SetPixels32(px); t.Apply(true, true); s = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f); _made[key] = s; return s;
        }

        // distances to the edge, negative inside, in a square from -1 to 1 with y up
        static float Line(float x, float y, float r, params float[] p)
        {
            float d = float.MaxValue; for (int i = 0; i + 3 < p.Length; i += 2) { float ax = p[i], ay = p[i + 1], bx = p[i + 2] - ax, by = p[i + 3] - ay, t = Mathf.Clamp01(((x - ax) * bx + (y - ay) * by) / Mathf.Max(1e-6f, bx * bx + by * by)), ex = x - ax - bx * t, ey = y - ay - by * t; d = Mathf.Min(d, Mathf.Sqrt(ex * ex + ey * ey)); }
            return d - r;
        }
        static float Poly(float x, float y, float round, params float[] p)
        {
            int n = p.Length / 2; float d = float.MaxValue; bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float ax = p[j * 2], ay = p[j * 2 + 1], bx = p[i * 2], by = p[i * 2 + 1], ex = bx - ax, ey = by - ay, t = Mathf.Clamp01(((x - ax) * ex + (y - ay) * ey) / Mathf.Max(1e-6f, ex * ex + ey * ey)), dx = x - ax - ex * t, dy = y - ay - ey * t; d = Mathf.Min(d, dx * dx + dy * dy);
                if ((ay > y) != (by > y) && x < (bx - ax) * (y - ay) / (by - ay) + ax) inside = !inside;
            }
            return (inside ? -1f : 1f) * Mathf.Sqrt(d) - round;
        }
        static float Box(float x, float y, float cx, float cy, float hx, float hy, float r) { float qx = Mathf.Abs(x - cx) - hx + r, qy = Mathf.Abs(y - cy) - hy + r; return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r; }
        static float Min(params float[] d) { float m = d[0]; for (int i = 1; i < d.Length; i++) m = Mathf.Min(m, d[i]); return m; }

        static Func<float, float, float> Shape(string name)
        {
            const float w = 0.135f;
            switch (name)
            {
                case "turn": return (x, y) => Min(Line(x, y, w, -0.45f, -0.80f, -0.45f, 0.02f, -0.40f, 0.18f, -0.28f, 0.29f, -0.12f, 0.33f, 0.32f, 0.33f), Poly(x, y, 0.05f, 0.30f, 0.78f, 0.82f, 0.33f, 0.30f, -0.12f));
                case "slight": return (x, y) => Min(Line(x, y, w, -0.30f, -0.80f, -0.30f, -0.16f, -0.24f, 0.02f, 0.24f, 0.44f), Poly(x, y, 0.05f, -0.06f, 0.77f, 0.60f, 0.76f, 0.53f, 0.11f));
                case "sharp": return (x, y) => Min(Line(x, y, w, -0.42f, -0.80f, -0.42f, 0.42f, -0.36f, 0.56f, -0.22f, 0.60f, -0.08f, 0.54f, 0.34f, -0.02f), Poly(x, y, 0.05f, -0.02f, -0.29f, 0.64f, -0.42f, 0.70f, 0.24f));
                case "uturn": return (x, y) => { float arc = y > 0.2f ? Mathf.Abs(new Vector2(x + 0.02f, y - 0.2f).magnitude - 0.42f) - w : float.MaxValue; return Min(arc, Line(x, y, w, 0.40f, -0.80f, 0.40f, 0.2f), Line(x, y, w, -0.44f, 0.2f, -0.44f, -0.16f), Poly(x, y, 0.05f, -0.86f, -0.14f, -0.02f, -0.14f, -0.44f, -0.62f)); };
                case "round": return (x, y) => Min(Mathf.Abs(new Vector2(x, y - 0.02f).magnitude - 0.36f) - w * 0.92f, Line(x, y, w, 0f, -0.86f, 0f, -0.36f), Line(x, y, w, 0.27f, 0.28f, 0.48f, 0.49f), Poly(x, y, 0.05f, 0.28f, 0.82f, 0.82f, 0.82f, 0.82f, 0.28f));
                case "straight": return (x, y) => Min(Line(x, y, w, 0f, -0.80f, 0f, 0.30f), Poly(x, y, 0.05f, -0.46f, 0.26f, 0.46f, 0.26f, 0f, 0.80f));
                case "pin": return (x, y) => { float body = Mathf.Min(new Vector2(x, y - 0.30f).magnitude - 0.56f, Poly(x, y, 0f, -0.493f, 0.034f, 0.493f, 0.034f, 0f, -0.88f)); return Mathf.Max(body, 0.22f - new Vector2(x, y - 0.30f).magnitude); };
                case "car": return (x, y) => Poly(x, y, 0.05f, 0f, 0.84f, 0.62f, -0.74f, 0f, -0.40f, -0.62f, -0.74f);
                case "play": return (x, y) => Poly(x, y, 0.08f, -0.42f, 0.62f, 0.62f, 0f, -0.42f, -0.62f);
                case "pause": return (x, y) => Min(Box(x, y, -0.32f, 0f, 0.17f, 0.64f, 0.06f), Box(x, y, 0.32f, 0f, 0.17f, 0.64f, 0.06f));
                case "next": return (x, y) => Min(Poly(x, y, 0.06f, -0.56f, 0.56f, 0.34f, 0f, -0.56f, -0.56f), Box(x, y, 0.56f, 0f, 0.10f, 0.62f, 0.04f));
                case "back": return (x, y) => Min(Poly(x, y, 0.06f, 0.56f, 0.56f, -0.34f, 0f, 0.56f, -0.56f), Box(x, y, -0.56f, 0f, 0.10f, 0.62f, 0.04f));
                case "plus": return (x, y) => Min(Line(x, y, 0.10f, -0.56f, 0f, 0.56f, 0f), Line(x, y, 0.10f, 0f, -0.56f, 0f, 0.56f));
                case "minus": return (x, y) => Line(x, y, 0.10f, -0.56f, 0f, 0.56f, 0f);
                case "whole": return (x, y) => { float l = 0.36f, e = 0.62f; return Min(Line(x, y, 0.09f, -e, e - l, -e, e, -e + l, e), Line(x, y, 0.09f, e, e - l, e, e, e - l, e), Line(x, y, 0.09f, -e, -e + l, -e, -e, -e + l, -e), Line(x, y, 0.09f, e, -e + l, e, -e, e - l, -e)); };
                case "follow": return (x, y) => Poly(x, y, 0.05f, 0.66f, 0.70f, 0.04f, -0.72f, -0.10f, -0.06f, -0.76f, 0.10f);
                case "close": return (x, y) => Min(Line(x, y, 0.10f, -0.48f, -0.48f, 0.48f, 0.48f), Line(x, y, 0.10f, -0.48f, 0.48f, 0.48f, -0.48f));
                case "stop": return (x, y) => Box(x, y, 0f, 0f, 0.50f, 0.50f, 0.10f);
                default: return (x, y) => new Vector2(x, y).magnitude - 0.6f;
            }
        }
    }
}
