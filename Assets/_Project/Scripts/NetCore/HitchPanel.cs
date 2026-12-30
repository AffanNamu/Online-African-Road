using System;

namespace ARO.NetCore
{
    /// <summary>
    /// Where the way to connect and drop a body stands on a phone (docs/LONG_TRUCKS.md, "On a phone"), in points from the lower left: a line of words and a button large enough for a finger, above the speed and clear of every pedal,
    /// lever and wheel, for each steering, hand and size of the controls. On a narrow phone the button stands above the words.
    /// </summary>
    public static class HitchPanel
    {
        public const float WordsW = 300f, WordsH = 64f, ButtonW = 140f, ButtonH = 56f, Gap = 8f, Edge = 8f, LeastFinger = 44f;

        public static (TouchRect Words, TouchRect Button) Place(TouchLayout l)
        {
            float k = Math.Max(0.86f, Math.Min(1.2f, l.Scale)), h = WordsH * k, bh = Math.Max(LeastFinger + 2f, ButtonH * k), bw = ButtonW * k, y = 200f * (float)Math.Sqrt(l.Screen.W / 1920f * (l.Screen.H / 1080f));      // the speed ends there: the display's own measure (UIKit.CreateCanvas)
             var one = Free(l, y, y + h);
            float room = one.Right - one.Left - Edge * 2f, both = WordsW * k + Gap + bw;
            if (room >= both) { float x = Middle(one, both, l.Screen.W); return (TouchRect.At(x, y, WordsW * k, h), TouchRect.At(x + WordsW * k + Gap, y + (h - bh) * 0.5f, bw, bh)); }
            var two = Free(l, y + h + Gap, y + h + Gap + bh); float w = Math.Min(WordsW * k, room); bw = Math.Min(bw, two.Right - two.Left - Edge * 2f);
            return (TouchRect.At(Middle(one, w, l.Screen.W), y, w, h), TouchRect.At(Middle(two, bw, l.Screen.W), y + h + Gap, bw, bh));
        }

        /// <summary>As near to the middle of the screen as the controls leave it.</summary>
        static float Middle((float Left, float Right) free, float w, float screen) => Math.Max(free.Left + Edge, Math.Min(free.Right - Edge - w, (screen - w) * 0.5f));

        /// <summary>The empty part of the screen between the controls of the two hands, at that height.</summary>
        static (float Left, float Right) Free(TouchLayout l, float y0, float y1)
        {
            float a = l.Screen.InsetLeft, b = l.Screen.W - l.Screen.InsetRight;
            for (int i = 1; i < TouchLayout.Count; i++)
            {
                var c = (TouchControl)i; if (c == TouchControl.Refuel || !l.Has(c)) continue; var r = l[c]; if (r.Top < y0 - 4f || r.Bottom > y1 + 4f) continue;
                if (r.X < l.Screen.W * 0.5f) a = Math.Max(a, r.Right); else b = Math.Min(b, r.Left);
            }
            return (a, b);
        }
    }

    /// <summary>
    /// The list of a warehouse on a phone (Game/WarehouseStop.cs), in points from the lower left. The list stands in the middle, as high as the screen allows, over the road: the truck stands still while it is read, and LATER closes it.
    /// The line that names the nearest warehouse stands under the job's card, wherever the controls leave room, and all of it is the button.
    /// </summary>
    public static class WarehousePanel
    {
        /// <summary>The panels' own measure, as they are drawn for a large screen.</summary>
        public const float CardW = 492f, CardH = 546f, RowW = 492f, RowH = 92f, JobH = 106f, TakeH = 82f;

        public static (TouchRect Row, TouchRect Card) Place(TouchLayout l)
        {
            var s = l.Screen; float u = (float)Math.Sqrt(s.W / 1920f * (s.H / 1080f)), high = s.H - s.InsetTop - s.InsetBottom - 12f, k = Math.Min(Math.Min(high / CardH, 0.9f), (s.W - s.InsetLeft - s.InsetRight - 16f) / CardW);
            var card = TouchRect.At((s.W - CardW * k) * 0.5f, s.InsetBottom + 6f + (high - CardH * k) * 0.5f, CardW * k, CardH * k);
            float r = Math.Max(u, 0.5f), h = RowH * r, w = RowW * r, x = s.InsetLeft + 28f * u, top = s.H - s.InsetTop - 232f * u;
            for (int i = 1; i < TouchLayout.Count; i++) { var c = (TouchControl)i; if (c == TouchControl.Refuel || !l.Has(c)) continue; var q = l[c]; if (q.Left < x + w && q.Right > x && q.Top > top - h && q.Bottom < top) { if (q.X < s.W * 0.5f && q.Right + 8f + w < s.W * 0.72f) x = q.Right + 8f; else top = Math.Min(s.H - s.InsetTop - 6f, q.Top + 8f + h); } }
            return (TouchRect.At(x, top - h, w, h), card);
        }
    }
}
