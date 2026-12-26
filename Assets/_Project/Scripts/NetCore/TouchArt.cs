using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>
    /// The shapes of the touch controls, drawn by code: no picture files, sharp on every screen because each one is drawn at the size it is shown at. A shape is a signed distance in points (below 0 = inside), so
    /// its edge is smooth at any scale. All of them share one texture, so the whole set of controls is one draw call. White with coverage in the alpha; the colour comes from TouchScene.
    /// </summary>
    public enum TouchIcon
    {
        Pause, Camera, Sliders, Horn, LampLow, LampHigh, ArrowLeft, ArrowRight, Hazard, Handbrake, LetterD, LetterR, ChevronLeft, ChevronRight, ChevronUp, PedalGrip, BrakeGrip, SmallWheel, Fuel, Check, Reset, Move, Phone, Close, Hand,
        CarTop, CarTopSmall, Driver, Eye, Dot, Cone
    }

    public sealed class TouchAtlas
    {
        public struct Cell { public int X, Y, W, H; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        /// <summary>Coverage, bottom row first.</summary>
        public byte[] Alpha { get; private set; }
        /// <summary>Pixels per point.</summary>
        public float Px { get; private set; }
        readonly Dictionary<int, Cell> _cells = new Dictionary<int, Cell>();

        const int FillKey = 10000, LineKey = 20000, WheelFill = 30001, WheelLine = 30002, GlowKey = 30003;
        public static readonly int[] Radii = { 5, 8, 11, 14, 18, 20, 22, 25, 30 };
        public Cell Icon(TouchIcon i) => _cells[(int)i];
        /// <summary>The smallest drawn corner radius that is not below the one asked for.</summary>
        public static int RadiusFor(float r) { foreach (var q in Radii) if (q >= r - 0.6f) return q; return Radii[Radii.Length - 1]; }
        public Cell Fill(int radius) => _cells[FillKey + radius];
        public Cell Line(int radius) => _cells[LineKey + radius];
        public Cell Wheel(bool line) => _cells[line ? WheelLine : WheelFill];
        public Cell Glow => _cells[GlowKey];

        public const float IconBox = 30f, WheelBox = 154f;

        /// <param name="px">Pixels per point of the screen times the scale of the controls. More than 2.8 is not drawn: the eye does not see it, and the texture stays within 1024 x 1024 (4 MB) on every phone.</param>
        public static TouchAtlas Build(float px)
        {
            var a = new TouchAtlas { Px = Math.Max(1f, Math.Min(2.8f, px)) }; float s = a.Px; var todo = new List<(int key, int w, int h, Func<float, float, float> draw)>();
            int size(float pt) => (int)Math.Ceiling(pt * s) + 2;
            foreach (var r0 in Radii)
            {
                float r = r0; int n = size(r * 2f + 2f); float half = r + 1f;
                todo.Add((FillKey + r0, n, n, (x, y) => Cover(Round(x, y, 0, 0, half, half, r), s))); todo.Add((LineKey + r0, n, n, (x, y) => Cover(Math.Abs(Round(x, y, 0, 0, half, half, r) + 0.6f) - 0.6f, s)));
            }
            // the wheel is the same left and right, so only its left half is kept (with two columns past the middle, so that the halves meet without a seam)
            int wh = size(WheelBox), ww = wh / 2 + 2; float mid = -(ww * 0.5f - 2f) / s; todo.Add((WheelFill, ww, wh, (x, y) => Cover(WheelShape(x + mid, y), s))); todo.Add((WheelLine, ww, wh, (x, y) => Cover(Math.Abs(WheelShape(x + mid, y) + 0.6f) - 0.6f, s)));
            int g = size(48f); todo.Add((GlowKey, g, g, (x, y) => { float d = 1f - (float)Math.Sqrt(x * x + y * y) / 24f; return d <= 0f ? 0f : d * d; }));
            int ic = size(IconBox); foreach (TouchIcon i in Enum.GetValues(typeof(TouchIcon))) { var k = i; todo.Add(((int)k, ic, ic, (x, y) => Cover(Shape(k, x, y), s))); }

            // shelves, tallest first
            todo.Sort((p, q) => q.h != p.h ? q.h.CompareTo(p.h) : p.key.CompareTo(q.key)); long area = 0; int widest = 0; foreach (var t in todo) { area += (long)(t.w + 2) * (t.h + 2); widest = Math.Max(widest, t.w + 2); }
            int W = 256; while (W < widest || (long)W * W < area * 11 / 10) W *= 2; int cx = 1, cy = 1, shelf = 0;
            foreach (var t in todo) { if (cx + t.w + 1 > W) { cx = 1; cy += shelf + 2; shelf = 0; } a._cells[t.key] = new Cell { X = cx, Y = cy, W = t.w, H = t.h }; cx += t.w + 2; shelf = Math.Max(shelf, t.h); }
            int H = 64; while (H < cy + shelf + 1) H *= 2; a.Width = W; a.Height = H; a.Alpha = new byte[W * H];
            foreach (var t in todo)
            {
                var c = a._cells[t.key];
                for (int y = 0; y < c.H; y++) { int row = (c.Y + y) * W + c.X; float py = (y + 0.5f - c.H * 0.5f) / s; for (int x = 0; x < c.W; x++) { float v = t.draw((x + 0.5f - c.W * 0.5f) / s, py); a.Alpha[row + x] = v <= 0f ? (byte)0 : v >= 1f ? (byte)255 : (byte)(v * 255f + 0.5f); } }
            }
            return a;
        }

        // ---------------------------------------------------------------- distances, in points
        static float Cover(float d, float s) => 0.5f - d * s;
        static float Len(float x, float y) => (float)Math.Sqrt(x * x + y * y);
        static float Round(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Math.Abs(x - cx) - (hw - r), qy = Math.Abs(y - cy) - (hh - r); return Len(Math.Max(qx, 0f), Math.Max(qy, 0f)) + Math.Min(Math.Max(qx, qy), 0f) - r;
        }
        static float Seg(float x, float y, float ax, float ay, float bx, float by, float half)
        {
            float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay, t = Math.Max(0f, Math.Min(1f, (px * dx + py * dy) / (dx * dx + dy * dy + 1e-9f))); return Len(px - dx * t, py - dy * t) - half;
        }
        static float Disc(float x, float y, float cx, float cy, float r) => Len(x - cx, y - cy) - r;
        static float Ring(float x, float y, float cx, float cy, float r, float half) => Math.Abs(Len(x - cx, y - cy) - r) - half;
        /// <summary>A round-ended arc: middle direction and half opening in degrees, anticlockwise from the right.</summary>
        static float Arc(float x, float y, float cx, float cy, float r, float mid, float open, float half)
        {
            double a = Math.Atan2(y - cy, x - cx) * 180.0 / Math.PI - mid; while (a > 180) a -= 360; while (a < -180) a += 360; if (Math.Abs(a) <= open) return Ring(x, y, cx, cy, r, half);
            double e = (mid + (a > 0 ? open : -open)) * Math.PI / 180.0; return Disc(x, y, cx + r * (float)Math.Cos(e), cy + r * (float)Math.Sin(e), half);
        }
        static float Poly(float x, float y, float[] p)
        {
            int n = p.Length / 2; float d = float.MaxValue; bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float ax = p[i * 2], ay = p[i * 2 + 1], bx = p[j * 2], by = p[j * 2 + 1]; d = Math.Min(d, Seg(x, y, ax, ay, bx, by, 0f));
                if ((ay > y) != (by > y) && x < (bx - ax) * (y - ay) / (by - ay) + ax) inside = !inside;
            }
            return inside ? -d : d;
        }
        // the corners of the shapes, kept once (a new array per pixel would be megabytes of waste)
        static readonly float[] P1 = { -5.4f, 5.6f, -3.4f, 9.2f, 3.4f, 9.2f, 5.4f, 5.6f },
            P2 = { 3f, 4.4f, 11f, 9f, 11f, -3f, 3f, 1.6f },
            P3 = { 11.5f, 0f, 1.8f, 9f, 1.8f, 4.2f, -10f, 4.2f, -10f, -4.2f, 1.8f, -4.2f, 1.8f, -9f },
            P4 = { 0f, 10f, 10.4f, -7.6f, -10.4f, -7.6f },
            P5 = { 0f, 3.2f, 4.6f, -4.6f, -4.6f, -4.6f },
            P6 = { 9.6f, 7.6f, 9.6f, 0.8f, 3.4f, 4.4f },
            P7 = { 0f, -6f, 6.4f, 6f, -6.4f, 6f };
        static float Min(float a, float b) => a < b ? a : b;
        static float Min(float a, float b, float c) => Min(a, Min(b, c));
        static float Line(float shape, float half) => Math.Abs(shape) - half;
        static float Cut(float a, float b) => Math.Max(a, -b);

        /// <summary>The steering wheel: a flat-bottomed rim, two broad spokes and one below.</summary>
        static float WheelShape(float x, float y)
        {
            float outer = Math.Max(Disc(x, y, 0, 0, 75f), -(y + 64f)), inner = Math.Max(Disc(x, y, 0, 0, 58f), -(y + 47f)); float rim = Cut(outer, inner);
            float spokes = Math.Max(Min(Round(x, y, 0, 1f, 62f, 9f, 6f), Round(x, y, 0, -30f, 8f, 26f, 6f)), inner); return Min(rim, spokes, Disc(x, y, 0, 0, 27f));
        }

        static float Shape(TouchIcon i, float x, float y)
        {
            const float w = 1.15f;
            switch (i)
            {
                case TouchIcon.Pause: return Min(Round(x, y, -4.4f, 0, 1.9f, 7.6f, 1.7f), Round(x, y, 4.4f, 0, 1.9f, 7.6f, 1.7f));
                case TouchIcon.Close: return Min(Seg(x, y, -6f, -6f, 6f, 6f, 1.3f), Seg(x, y, -6f, 6f, 6f, -6f, 1.3f));
                case TouchIcon.Check: return Min(Seg(x, y, -7f, 0f, -2f, -5.5f, 1.4f), Seg(x, y, -2f, -5.5f, 7.5f, 5.5f, 1.4f));
                case TouchIcon.Camera:
                {
                    float body = Min(Round(x, y, 0, -1.2f, 11.2f, 7.6f, 3.2f), Poly(x, y, P1)); return Min(Line(body, w), Ring(x, y, 0, -1.2f, 4.1f, w));
                }
                case TouchIcon.Sliders:
                {
                    float d = Min(Seg(x, y, -9.5f, 6.5f, 9.5f, 6.5f, w), Seg(x, y, -9.5f, 0f, 9.5f, 0f, w), Seg(x, y, -9.5f, -6.5f, 9.5f, -6.5f, w));
                    float knobs = Min(Disc(x, y, 3.6f, 6.5f, 2.1f), Disc(x, y, -4.2f, 0f, 2.1f), Disc(x, y, 1.2f, -6.5f, 2.1f)); return Min(Cut(d, knobs - 1.5f), Line(knobs, w));
                }
                case TouchIcon.Horn:
                {   // a bugle: mouthpiece, tube, bell, and the loop below
                    float tube = Seg(x, y, -11f, 3f, 3f, 3f, w), mouth = Seg(x, y, -11.4f, 0.8f, -11.4f, 5.2f, w), bell = Line(Poly(x, y, P2), w), loop = Line(Round(x, y, -2.6f, -1.6f, 5.6f, 4.6f, 4.5f), w); return Min(Min(tube, mouth), bell, loop);
                }
                case TouchIcon.LampLow: case TouchIcon.LampHigh:
                {
                    float shell = Line(Math.Max(Disc(x, y, 1.4f, 0f, 8.4f), -(x - 1.4f)), w), d = shell; float drop = i == TouchIcon.LampLow ? 2.6f : 0f;
                    for (int k = 0; k < 4; k++) { float yy = 6.3f - k * 4.2f; d = Min(d, Seg(x, y, -2.2f, yy, -11f, yy - drop, w)); }
                    return d;
                }
                case TouchIcon.ArrowLeft: x = -x; goto case TouchIcon.ArrowRight;
                case TouchIcon.ArrowRight: return Poly(x, y, P3) - 0.7f;
                case TouchIcon.Hazard: return Min(Line(Poly(x, y, P4) - 1f, w), Line(Poly(x, y, P5) - 0.3f, 0.95f));
                case TouchIcon.Handbrake:
                {
                    float p = Min(Seg(x, y, -2f, -4.4f, -2f, 4.4f, w), Line(Math.Max(Round(x, y, 0.2f, 2f, 3.4f, 2.4f, 2.4f), -(x + 2f)), w)); return Min(Min(Ring(x, y, 0, 0, 8.2f, w), p), Min(Arc(x, y, 0, 0, 12f, 0f, 38f, w), Arc(x, y, 0, 0, 12f, 180f, 38f, w)));
                }
                case TouchIcon.LetterD: return Line(Math.Max(Round(x, y, -1.4f, 0f, 6.4f, 6.8f, 6.4f), -(x + 4.4f)), 1.45f);
                case TouchIcon.LetterR: return Min(Seg(x, y, -4.2f, -6.8f, -4.2f, 6.8f, 1.45f), Line(Math.Max(Round(x, y, 0f, 3.3f, 4.4f, 3.5f, 3.5f), -(x + 4.2f)), 1.45f), Seg(x, y, 0.4f, -0.2f, 4.6f, -6.8f, 1.45f));
                case TouchIcon.ChevronLeft: x = -x; goto case TouchIcon.ChevronRight;
                case TouchIcon.ChevronRight: return Min(Seg(x, y, -3.6f, 8.4f, 4.4f, 0f, 1.7f), Seg(x, y, 4.4f, 0f, -3.6f, -8.4f, 1.7f));
                case TouchIcon.ChevronUp: return Min(Seg(x, y, -6.4f, -2.8f, 0f, 3.4f, 1.5f), Seg(x, y, 0f, 3.4f, 6.4f, -2.8f, 1.5f));
                case TouchIcon.PedalGrip: { float d = float.MaxValue; for (int k = -2; k <= 2; k++) d = Min(d, Seg(x, y, -5.4f, k * 5.4f, 5.4f, k * 5.4f, 1.1f)); return d; }
                case TouchIcon.BrakeGrip: { float d = float.MaxValue; for (int k = -1; k <= 1; k++) d = Min(d, Seg(x, y, -9.6f, k * 5.4f, 9.6f, k * 5.4f, 1.1f)); return d; }
                case TouchIcon.SmallWheel: return Min(Min(Ring(x, y, 0, 0, 9.4f, 1.35f), Disc(x, y, 0, 0, 2.7f)), Min(Seg(x, y, -8.6f, 1.6f, -2f, 0.4f, 1.1f), Seg(x, y, 8.6f, 1.6f, 2f, 0.4f, 1.1f), Seg(x, y, 0f, -8.8f, 0f, -2f, 1.1f)));
                case TouchIcon.Fuel: return Min(Min(Line(Round(x, y, -2.6f, 0f, 5.8f, 9f, 1.8f), w), Seg(x, y, -5.6f, 2.4f, 0.4f, 2.4f, w)), Min(Seg(x, y, 3.2f, -2f, 6.4f, -2f, w), Seg(x, y, 3.2f, -9f, -8.6f, -9f, w)), Min(Seg(x, y, 8.6f, -5f, 8.6f, 4f, w), Seg(x, y, 8.6f, 4f, 5.4f, 7.4f, w), Arc(x, y, 7.1f, -5f, 1.5f, 270f, 90f, w)));
                case TouchIcon.Reset: return Min(Arc(x, y, 0, 0, 7.8f, 235f, 145f, 1.25f), Poly(x, y, P6) - 0.4f);
                case TouchIcon.Move: { float d = Min(Seg(x, y, -9f, 0f, 9f, 0f, w), Seg(x, y, 0f, -9f, 0f, 9f, w)); for (int k = 1; k >= -1; k -= 2) { d = Min(d, Seg(x, y, 10f * k, 0f, 6.8f * k, 3.2f, w), Seg(x, y, 10f * k, 0f, 6.8f * k, -3.2f, w)); d = Min(d, Seg(x, y, 0f, 10f * k, 3.2f, 6.8f * k, w), Seg(x, y, 0f, 10f * k, -3.2f, 6.8f * k, w)); } return d; }
                case TouchIcon.Phone:
                {
                    float c = 0.966f, n = 0.259f, rx = x * c + y * n, ry = -x * n + y * c; return Min(Line(Round(rx, ry, 0, 0, 9.6f, 5.6f, 1.8f), w), Arc(x, y, 0, 0, 13f, 28f, 14f, w), Arc(x, y, 0, 0, 13f, 208f, 14f, w));
                }
                case TouchIcon.Hand: return Min(Line(Round(x, y, 0f, 0f, 9f, 5f, 5f), w), Disc(x, y, 3.8f, 0f, 2.6f));
                case TouchIcon.CarTop: return CarFromAbove(x, y, 1f);
                case TouchIcon.CarTopSmall: return CarFromAbove(x, y - 5.5f, 0.62f);
                case TouchIcon.Driver: return Min(Disc(x, y, 0, 6f, 4.1f), Line(Math.Max(Disc(x, y, 0f, -8.6f, 9f), -(y + 8.6f)), w), Arc(x, y, 0f, -9.4f, 4.2f, 90f, 74f, w));
                case TouchIcon.Eye: return Min(Line(Math.Max(Disc(x, y, 0f, -6.6f, 12.2f), Disc(x, y, 0f, 6.6f, 12.2f)), w), Disc(x, y, 0, 0, 3.1f));
                case TouchIcon.Dot: return Disc(x, y, 0, 0, 2.7f);
                case TouchIcon.Cone: return Poly(x, y, P7) - 0.4f;      // what a camera sees, looking up
            }
            return 1f;
        }

        static float CarFromAbove(float x, float y, float k)
        {
            x /= k; y /= k; float body = Line(Round(x, y, 0f, 0f, 5.4f, 10.4f, 3.8f), 1.05f / k), screen = Arc(x, y, 0f, -1.6f, 6.2f, 90f, 34f, 1f / k), rear = Seg(x, y, -2.8f, -5.6f, 2.8f, -5.6f, 1f / k); return Min(body, screen, rear) * k;
        }
    }
}
