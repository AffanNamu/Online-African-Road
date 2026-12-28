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
}
