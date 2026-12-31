using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    public struct TouchVertex { public float X, Y, U, V; public byte R, G, B, A; }
    /// <summary>A line of text over the shapes. Align: -1 left, 0 middle, 1 right.</summary>
    public struct TouchWord { public string Text; public float X, Y, W, H, Size; public bool Bold; public int Align; public TouchInk Ink; }
    public struct TouchInk
    {
        public float R, G, B, A; public TouchInk(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }
        public TouchInk Fade(float a) => new TouchInk(R, G, B, A * a); public TouchInk With(float a) => new TouchInk(R, G, B, a);
        public static TouchInk Mix(TouchInk p, TouchInk q, float t) => new TouchInk(p.R + (q.R - p.R) * t, p.G + (q.G - p.G) * t, p.B + (q.B - p.B) * t, p.A + (q.A - p.A) * t);
    }

    /// <summary>Collects quads for one mesh and one texture: four corners each, in points. Nothing is allocated once it has grown.</summary>
    public sealed class TouchBrush
    {
        public TouchVertex[] V = new TouchVertex[2048]; public int Count; public readonly List<TouchWord> Words = new List<TouchWord>(); public TouchAtlas Atlas; public float Scale = 1f;
        float _px, _py, _sin, _cos = 1f, _clipTop = float.MaxValue; bool _turn;

        public void Begin(TouchAtlas a, float scale) { Atlas = a; Scale = scale; Count = 0; Words.Clear(); _turn = false; _clipTop = float.MaxValue; }
        /// <summary>Turn what follows round a point, clockwise.</summary>
        public void Turn(float x, float y, float degrees) { _px = x; _py = y; double r = -degrees * Math.PI / 180.0; _sin = (float)Math.Sin(r); _cos = (float)Math.Cos(r); _turn = degrees != 0f; }
        public void NoTurn() { _turn = false; }
        /// <summary>Nothing above this height is drawn (the level in a pedal).</summary>
        public void ClipAbove(float y) { _clipTop = y; }
        public void NoClip() { _clipTop = float.MaxValue; }

        static byte B(float v) => v <= 0f ? (byte)0 : v >= 1f ? (byte)255 : (byte)(v * 255f + 0.5f);
        void Quad(float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, TouchInk low, TouchInk high)
        {
            if (y0 >= _clipTop || x1 <= x0 || y1 <= y0) return; if (y1 > _clipTop) { float t = (_clipTop - y0) / (y1 - y0); high = TouchInk.Mix(low, high, t); v1 = v0 + (v1 - v0) * t; y1 = _clipTop; }
            if (Count + 4 > V.Length) Array.Resize(ref V, V.Length * 2); Put(x0, y0, u0, v0, low); Put(x0, y1, u0, v1, high); Put(x1, y1, u1, v1, high); Put(x1, y0, u1, v0, low);
        }
        void Put(float x, float y, float u, float v, TouchInk c)
        {
            if (_turn) { float dx = x - _px, dy = y - _py; x = _px + dx * _cos - dy * _sin; y = _py + dx * _sin + dy * _cos; }
            V[Count++] = new TouchVertex { X = x, Y = y, U = u, V = v, R = B(c.R), G = B(c.G), B = B(c.B), A = B(c.A) };
        }
        void Cell(TouchAtlas.Cell c, float x, float y, float w, float h, TouchInk low, TouchInk high) { float iw = 1f / Atlas.Width, ih = 1f / Atlas.Height; Quad(x - w * 0.5f, y - h * 0.5f, x + w * 0.5f, y + h * 0.5f, c.X * iw, c.Y * ih, (c.X + c.W) * iw, (c.Y + c.H) * ih, low, high); }

        /// <summary>An icon at its natural size (or a multiple of it).</summary>
        public void Icon(TouchIcon i, float x, float y, TouchInk c, float size = 1f) { var q = Atlas.Icon(i); float w = q.W / Atlas.Px * Scale * size; Cell(q, x, y, w, w, c, c); }
        public void Glow(float x, float y, float size, TouchInk c) => Cell(Atlas.Glow, x, y, size, size, c, c);
        public void Wheel(float x, float y, float d, bool line, TouchInk c) 
        {
            var q = Atlas.Wheel(line); float k = d / 150f / Atlas.Px, half = (q.W - 2) * k, h = q.H * k * 0.5f, iw = 1f / Atlas.Width, ih = 1f / Atlas.Height, u0 = q.X * iw, u1 = (q.X + q.W - 2) * iw, v0 = q.Y * ih, v1 = (q.Y + q.H) * ih; Quad(x - half, y - h, x, y + h, u0, v0, u1, v1, c, c); Quad(x, y - h, x + half, y + h, u1, v0, u0, v1, c, c);
        }

        /// <summary>A rounded box (or its thin edge), its colour running from the bottom to the top. The corners keep their shape at every size.</summary>
        public void Box(TouchRect r, float radius, bool line, TouchInk low, TouchInk high)
        {
            float rad = Math.Min(radius, Math.Min(r.W, r.H) * 0.5f); int drawn = TouchAtlas.RadiusFor(rad / Scale); var c = line ? Atlas.Line(drawn) : Atlas.Fill(drawn); float iw = 1f / Atlas.Width, ih = 1f / Atlas.Height, pad = (c.W / Atlas.Px - (drawn * 2f + 2f)) * 0.5f;      // clear pixels round the shape
            float cut = (drawn + pad) / (c.W / Atlas.Px) * c.W, corner = Math.Min(drawn * Scale, Math.Min(r.W, r.H) * 0.5f), over = pad * corner / drawn;
            float x0 = r.Left - over, x1 = r.Left + corner, x2 = r.Right - corner, x3 = r.Right + over, y0 = r.Bottom - over, y1 = r.Bottom + corner, y2 = r.Top - corner, y3 = r.Top + over;
            float u0 = c.X * iw, u1 = (c.X + cut) * iw, u2 = (c.X + c.W - cut) * iw, u3 = (c.X + c.W) * iw, v0 = c.Y * ih, v1 = (c.Y + cut) * ih, v2 = (c.Y + c.H - cut) * ih, v3 = (c.Y + c.H) * ih;
            float h = Math.Max(0.001f, r.H); var a = low; var b = TouchInk.Mix(low, high, corner / h); var d = TouchInk.Mix(low, high, 1f - corner / h);
            Row(y0, y1, v0, v1, a, b); Row(y1, y2, v1, v2, b, d); Row(y2, y3, v2, v3, d, high);
            void Row(float ya, float yb, float va, float vb, TouchInk p, TouchInk q) { Quad(x0, ya, x1, yb, u0, va, u1, vb, p, q); Quad(x1, ya, x2, yb, u1, va, u2, vb, p, q); Quad(x2, ya, x3, yb, u2, va, u3, vb, p, q); }
        }
        public void Word(string text, float x, float y, float w, float size, TouchInk ink, bool bold = false, int align = 0) => Words.Add(new TouchWord { Text = text, X = x, Y = y, W = w, H = size * 1.5f, Size = size, Bold = bold, Align = align, Ink = ink });
    }

    /// <summary>
    /// Draws the deck: near-black glass with a thin light edge, white signs, and gold for whatever is pressed or on (the colours of the game's menus). The same picture everywhere: the game puts these quads on the
    /// screen, and tools/touch/preview draws them over a photo of the game without Unity.
    /// </summary>
    public static class TouchScene
    {
        public static readonly TouchInk Glass = new TouchInk(0.035f, 0.043f, 0.060f), White = new TouchInk(0.97f, 0.975f, 0.985f), Gold = new TouchInk(0.98f, 0.70f, 0.13f), Red = new TouchInk(0.93f, 0.26f, 0.20f), Dark = new TouchInk(0.05f, 0.05f, 0.06f), Grey = new TouchInk(0.66f, 0.69f, 0.75f);

        public struct Look
        {
            /// <summary>Other words stand in the middle (a body to connect, the list of a warehouse): the first-time word waits.</summary>
            public bool Quiet;
            /// <summary>Seconds, for blinking and breathing.</summary>
            public float Time;
            /// <summary>The view is inside the car: everything is fainter, and the speed is on the car's own dials.</summary>
            public bool Inside;
            public float Speed; public string Unit; /** 0..1 */ public float Fuel; public bool ShowSpeed; /** points the speed moves up, above a bar of the race */ public float SpeedLift;
            public CameraView View; public Func<CameraView, bool> Offers;
        }

        static string[] _numbers;
        static string Number(int n) { if (_numbers == null) { _numbers = new string[400]; for (int i = 0; i < _numbers.Length; i++) _numbers[i] = i.ToString(System.Globalization.CultureInfo.InvariantCulture); } return _numbers[Math.Max(0, Math.Min(_numbers.Length - 1, n))]; }

        public static void Paint(TouchDeck deck, TouchVehicle v, Look look, TouchBrush b)
        {
            var l = deck.Layout; if (l == null) return; float k = l.Scale; bool arrange = deck.Panel == TouchPanel.Arrange, setup = deck.Panel == TouchPanel.Setup; float rest = deck.Options.Strength / 100f * (look.Inside && !arrange ? 0.78f : 1f);
            if (!setup)
            {
                Steering(deck, look, b, rest); Pedal(deck, TouchControl.Gas, TouchIcon.PedalGrip, Gold, deck.Drive.Gas, b, rest); Pedal(deck, TouchControl.Brake, TouchIcon.BrakeGrip, Red, deck.Drive.Brake, b, rest); Gear(deck, look, b, rest);
                bool blink = look.Time * 1.5f % 1f < 0.55f;
                Button(deck, TouchControl.IndicatorLeft, TouchIcon.ArrowLeft, (v.Indicator < 0 || v.Hazard) && blink, b, rest, 14f); Button(deck, TouchControl.Hazard, TouchIcon.Hazard, v.Hazard && blink, b, rest, 14f); Button(deck, TouchControl.IndicatorRight, TouchIcon.ArrowRight, (v.Indicator > 0 || v.Hazard) && blink, b, rest, 14f);
                if (deck.Options.Style != SteerStyle.Wheel) Button(deck, TouchControl.Horn, TouchIcon.Horn, false, b, rest, 99f); Button(deck, TouchControl.Lights, v.HighBeam ? TouchIcon.LampHigh : TouchIcon.LampLow, v.Lights, b, rest, 99f); Button(deck, TouchControl.Handbrake, TouchIcon.Handbrake, false, b, rest, 99f);
                if (!arrange) { Button(deck, TouchControl.Menu, TouchIcon.Pause, false, b, rest, 99f); Button(deck, TouchControl.Camera, TouchIcon.Camera, deck.Panel == TouchPanel.Views, b, rest, 99f); Button(deck, TouchControl.Setup, TouchIcon.Sliders, false, b, rest, 99f); }
                if (v.AtPump && !arrange) Refuel(deck, b);
                if (look.ShowSpeed && !arrange) Speed(l, look, b);
                if (!deck.Learned && deck.Panel == TouchPanel.None) FirstTime(deck, look.Quiet, b);
            }
            if (deck.Panel == TouchPanel.Views) Views(deck, look, b); else if (setup) Setup(deck, b); else if (arrange) Arrange(deck, b);
        }

        // ---------------------------------------------------------------- the pieces
        static void Surface(TouchBrush b, TouchRect r, float radius, float alpha, float edge, float press = 0f)
        {
            var g = Glass.With(alpha); b.Box(r, radius, false, TouchInk.Mix(g, Gold.With(0.96f), press), TouchInk.Mix(new TouchInk(0.10f, 0.115f, 0.145f, alpha), Gold.With(0.96f), press)); if (press < 0.99f) b.Box(r, radius, true, White.With(edge * 0.35f * (1f - press)), White.With(edge * (1f - press)));
        }
        static TouchRect Pressed(TouchRect r, float g) => new TouchRect(r.X, r.Y, r.W * (1f - 0.05f * g), r.H * (1f - 0.05f * g));

        static void Button(TouchDeck d, TouchControl c, TouchIcon icon, bool on, TouchBrush b, float rest, float radius)
        {
            var l = d.Layout; if (!l.Has(c)) return; float g = d.Drive.Glow[(int)c], k = l.Scale; var r = Pressed(l[c], g); float rad = Math.Min(radius * k, r.H * 0.5f);
            Surface(b, r, rad, 0.50f * rest + 0.08f, 0.34f * rest, g); if (on) { b.Glow(r.X, r.Y, r.H * 1.9f, Gold.With(0.20f)); b.Box(r, rad, true, Gold.With(0.85f), Gold); }
            var ink = TouchInk.Mix((on ? Gold : White).With(Math.Max(0.55f, 0.92f * rest)), Dark, g); b.Icon(icon, r.X, r.Y, ink, r.H / (44f * k) * 0.94f);
        }

        static void Pedal(TouchDeck d, TouchControl c, TouchIcon grip, TouchInk colour, float level, TouchBrush b, float rest)
        {
            var l = d.Layout; float g = d.Drive.Glow[(int)c], k = l.Scale; var r = Pressed(l[c], g * 0.7f); float rad = 20f * k; Surface(b, r, rad, 0.52f * rest + 0.08f, 0.36f * rest);
            if (level > 0.01f) { b.ClipAbove(r.Bottom + r.H * Math.Min(1f, 0.08f + 0.92f * level)); b.Box(r, rad, false, colour.With(0.98f), TouchInk.Mix(colour, White, 0.14f).With(0.96f)); b.NoClip(); b.Box(r, rad, true, colour.With(0.9f), colour); }
            var ink = TouchInk.Mix(White.With(Math.Max(0.5f, 0.86f * rest)), Dark, Math.Min(1f, level * 1.6f)); b.Icon(grip, r.X, r.Y + (d.Learned ? 0f : 7f * k), ink, c == TouchControl.Gas ? 1.5f : 1.32f);
        }

        static void Gear(TouchDeck d, Look look, TouchBrush b, float rest)
        {
            var l = d.Layout; var pr = l[TouchControl.GearReverse]; var pd = l[TouchControl.GearDrive]; float k = l.Scale, shake = d.Drive.LeverRefused < 0.4f ? (float)Math.Sin(d.Drive.LeverRefused * 50f) * 4f * k * (1f - d.Drive.LeverRefused / 0.4f) : 0f; bool rev = d.Drive.Reverse;
            var both = new TouchRect((pr.X + pd.X) * 0.5f + shake, pr.Y, Math.Max(pr.Right, pd.Right) - Math.Min(pr.Left, pd.Left), pr.H); Surface(b, both, 21f * k, 0.52f * rest + 0.08f, 0.34f * rest);
            var on = (rev ? pr : pd).Moved(shake, 0f); var pill = new TouchRect(on.X, on.Y, on.W - 6f * k, on.H - 6f * k); b.Box(pill, 18f * k, false, Gold.With(0.92f * Math.Max(0.7f, rest)), TouchInk.Mix(Gold, White, 0.12f).With(0.95f * Math.Max(0.7f, rest)));
            if (d.Drive.StuckFor > 1.6f) { var o = rev ? pd : pr; float p = 0.5f + 0.5f * (float)Math.Sin(look.Time * 7f); b.Box(new TouchRect(o.X, o.Y, o.W - 6f * k, o.H - 6f * k), 18f * k, true, Gold.With(p), Gold.With(p)); }      // pressing the gas and going nowhere: the other gear may be meant
            b.Icon(TouchIcon.LetterR, pr.X + shake, pr.Y, rev ? Dark : White.With(0.85f)); b.Icon(TouchIcon.LetterD, pd.X + shake, pd.Y, rev ? White.With(0.85f) : Dark);
        }

        static void Steering(TouchDeck d, Look look, TouchBrush b, float rest)
        {
            var l = d.Layout; float k = l.Scale, g = Math.Max(d.Drive.Glow[(int)TouchControl.Steer], 0f), a = Math.Min(1f, rest + 0.25f * g);
            switch (d.Options.Style)
            {
                case SteerStyle.Arrows:
                    foreach (bool left in Sides) { var c = left ? TouchControl.SteerLeft : TouchControl.SteerRight; float p = d.Drive.Glow[(int)c]; var r = Pressed(l[c], p); Surface(b, r, 22f * k, 0.52f * rest + 0.08f, 0.36f * rest, p); b.Icon(left ? TouchIcon.ChevronLeft : TouchIcon.ChevronRight, r.X, r.Y, TouchInk.Mix(White.With(Math.Max(0.55f, 0.92f * rest)), Dark, p), 1.35f); }
                    break;
                case SteerStyle.Wheel:
                {
                    var r = l[TouchControl.Steer]; b.Turn(r.X, r.Y, d.Drive.WheelAngle); b.Wheel(r.X, r.Y, r.W, false, Glass.With(0.62f * a)); b.Wheel(r.X, r.Y, r.W, true, White.With(0.34f * a)); b.Box(new TouchRect(r.X, r.Y + r.W * 0.444f, 20f * k, 10f * k), 5f * k, false, Gold, Gold); b.NoTurn();
                    float p = d.Drive.Glow[(int)TouchControl.Horn]; var h = l[TouchControl.Horn]; if (p > 0.01f) b.Box(h, h.W * 0.5f, false, Gold.With(0.95f * p), Gold.With(0.95f * p)); b.Icon(TouchIcon.Horn, h.X, h.Y, TouchInk.Mix(White.With(0.9f * a), Dark, p)); break;
                }
                case SteerStyle.Tilt:
                {
                    var r = l[TouchControl.Steer]; Surface(b, r, r.H * 0.5f, 0.50f * rest + 0.08f, 0.34f * rest); float run = r.W * 0.5f - 13f * k, x = r.X + d.Drive.Steer * run; Bar(b, r.X, x, r.Y, 4f * k); b.Box(new TouchRect(r.X, r.Y, 2f * k, 12f * k), 1f * k, false, White.With(0.5f * a), White.With(0.5f * a)); b.Box(new TouchRect(x, r.Y, 18f * k, 18f * k), 9f * k, false, Gold, Gold);
                    b.Icon(TouchIcon.Phone, r.Right + 20f * k, r.Y, White.With(0.7f * a), 0.8f); break;
                }
                default:
                {
                    var at = l[TouchControl.Steer]; var r = new TouchRect(d.Drive.SlideX, d.Drive.SlideY, at.W, at.H); Surface(b, r, r.H * 0.5f, 0.46f * a + 0.08f, 0.36f * a); float knob = 46f * k, run = r.W * 0.5f - knob * 0.5f - 7f * k, off = d.Drive.SlideOffset / (TouchModel.SlideTravel(d.Options.Sensitivity) * k) * run, x = r.X + off;
                    for (int i = -3; i <= 3; i++) { float tx = r.X + i * run / 3f, h = i == 0 ? 16f : 10f - Math.Abs(i) * 1.4f; bool passed = off > 0f ? i > 0 && tx < x : off < 0f && i < 0 && tx > x; b.Box(new TouchRect(tx, r.Y, 2f * k, h * k), 1f * k, false, (passed ? Gold : White).With((passed ? 0.9f : 0.32f) * a), (passed ? Gold : White).With((passed ? 0.9f : 0.32f) * a)); }
                    if (Math.Abs(off) > 2f) Bar(b, r.X, x, r.Y, 3f * k);
                    var kn = new TouchRect(x, r.Y, knob, knob); if (g > 0.01f) b.Glow(x, r.Y, knob * 1.9f, Gold.With(0.30f * g)); b.Box(kn, knob * 0.5f, false, Dark.With(0.92f * Math.Max(0.75f, a)), new TouchInk(0.16f, 0.18f, 0.22f, 0.92f * Math.Max(0.75f, a))); b.Box(kn, knob * 0.5f, true, Gold.With(0.95f), Gold);
                    b.Turn(x, r.Y, d.Drive.Steer * 100f); b.Icon(TouchIcon.SmallWheel, x, r.Y, Gold, 1.06f); b.NoTurn(); break;
                }
            }
        }
        static readonly bool[] Sides = { true, false };
        static void Bar(TouchBrush b, float from, float to, float y, float h) { float x0 = Math.Min(from, to), x1 = Math.Max(from, to); if (x1 - x0 > 1f) b.Box(new TouchRect((x0 + x1) * 0.5f, y, x1 - x0, h), h * 0.5f, false, Gold.With(0.9f), Gold.With(0.9f)); }

        static void Refuel(TouchDeck d, TouchBrush b) { var r = d.Layout[TouchControl.Refuel]; float k = d.Layout.Scale; b.Box(r, r.H * 0.5f, false, Gold.With(0.96f), TouchInk.Mix(Gold, White, 0.15f).With(0.98f)); b.Icon(TouchIcon.Fuel, r.Left + 30f * k, r.Y, Dark, 0.95f); b.Word("Refuel", r.X + 14f * k, r.Y, r.W - 60f * k, 17f * k, Dark, true); }

        static void Speed(TouchLayout l, Look look, TouchBrush b)
        {
            float k = l.Scale, x = l.Screen.W * 0.5f + (look.View == CameraView.Overhead ? 128f * k : 0f), y = Math.Max(12f * k, l.Screen.InsetBottom + 2f) + look.SpeedLift; var bar = new TouchRect(x, y + 3f * k, 104f * k, 4f * k); b.Box(bar, 2f * k, false, Dark.With(0.55f), Dark.With(0.55f)); float f = Math.Max(0.03f, Math.Min(1f, look.Fuel)); var ink = look.Fuel < 0.15f ? Red : White.With(0.9f);
            b.Box(TouchRect.At(bar.Left, bar.Bottom, bar.W * f, bar.H), 2f * k, false, ink, ink); b.Icon(TouchIcon.Fuel, bar.Left - 13f * k, bar.Y, ink, 0.56f); b.Word(Number((int)Math.Round(look.Speed)), x - 43f * k, y + 30f * k, 120f * k, 42f * k, White, true, 1); b.Word(look.Unit ?? "km/h", x + 47f * k, y + 22f * k, 60f * k, 13f * k, White.With(0.85f), false, -1);
        }

        static void FirstTime(TouchDeck d, bool quiet, TouchBrush b)
        {
            var l = d.Layout; float k = l.Scale; string how = d.Options.Style == SteerStyle.Slide ? "Slide to steer" : d.Options.Style == SteerStyle.Wheel ? "Turn to steer" : d.Options.Style == SteerStyle.Tilt ? "Tilt the phone to steer" : "Press to steer"; var s = l.Has(TouchControl.Steer) ? l[TouchControl.Steer] : l[TouchControl.SteerRight]; float side = l.Swapped ? -1f : 1f;
            float w = d.Options.Style == SteerStyle.Tilt ? 176f * k : 124f * k; if (!quiet) Tag(b, how, side > 0 ? s.Right + w * 0.5f + (d.Options.Style == SteerStyle.Tilt ? 38f : 10f) * k : s.Left - w * 0.5f - 10f * k, s.Y, w, k);
            foreach (bool gas in Sides) { var p = l[gas ? TouchControl.Gas : TouchControl.Brake]; b.Word(gas ? "Go" : "Brake", p.X, p.Bottom + 15f * k, p.W, 12.5f * k, White, true); }
        }
        static void Tag(TouchBrush b, string text, float x, float y, float w, float k) { var r = new TouchRect(x, y, w, 28f * k); b.Box(r, 14f * k, false, White.With(0.94f), White.With(0.94f)); b.Word(text, x, y, w, 13f * k, Dark, true); }

        /// <summary>The phone is held upright: driving needs it sideways.</summary>
        public static void TurnPhone(TouchScreenSize s, TouchBrush b)
        {
            b.Box(new TouchRect(s.W * 0.5f, s.H * 0.5f, s.W + 40f, s.H + 40f), 5f, false, Dark.With(0.82f), Dark.With(0.82f)); b.Icon(TouchIcon.Phone, s.W * 0.5f, s.H * 0.5f + 44f, Gold, 2.4f); b.Word("Turn your phone sideways", s.W * 0.5f, s.H * 0.5f - 20f, s.W - 40f, 19f, White, true); b.Word("Driving needs the wide screen", s.W * 0.5f, s.H * 0.5f - 48f, s.W - 40f, 13.5f, Grey);
        }

        // ---------------------------------------------------------------- the panels
        static void Plate(TouchBrush b, TouchRect r, float radius, float alpha) { b.Box(r, radius, false, Glass.With(alpha), new TouchInk(0.075f, 0.087f, 0.112f, alpha)); b.Box(r, radius, true, White.With(0.07f), White.With(0.24f)); }
        static void Tile(TouchBrush b, TouchRect r, float radius, bool on) { if (on) { b.Box(r, radius, false, Gold.With(0.14f), Gold.With(0.22f)); b.Box(r, radius, true, Gold.With(0.9f), Gold); } else { b.Box(r, radius, false, White.With(0.05f), White.With(0.09f)); b.Box(r, radius, true, White.With(0.05f), White.With(0.14f)); } }

        public static string ViewWord(CameraView v)
        {
            switch (v) { case CameraView.Cockpit: return "My eyes"; case CameraView.DriverCabin: return "Driver"; case CameraView.FrontBumper: return "Bumper"; case CameraView.RearChase: return "Behind"; case CameraView.FarChase: return "Far"; case CameraView.Left: return "Left"; case CameraView.Right: return "Right"; default: return "Top"; }
        }

        static void Views(TouchDeck d, Look look, TouchBrush b)
        {
            float k = d.Layout.Scale; Plate(b, d.Sheet, 20f * k, 0.90f); bool changed = !d.Orbit[look.View].Default && look.View != CameraView.Cockpit && look.View != CameraView.DriverCabin, inside = look.View == CameraView.Cockpit || look.View == CameraView.DriverCabin;
            foreach (var q in d.Keys)
            {
                if (q.Id == TouchKey.ViewReset) { if (changed) { b.Box(q.R, 16f * k, false, Glass.With(0.88f), Glass.With(0.88f)); b.Box(q.R, 16f * k, true, White.With(0.1f), White.With(0.25f)); b.Icon(TouchIcon.Reset, q.R.Left + 20f * k, q.R.Y, White, 0.72f); b.Word("Back to the usual place", q.R.X + 10f * k, q.R.Y, q.R.W - 30f * k, 11.5f * k, White); } else if (look.View != CameraView.FrontBumper) { b.Box(q.R, 16f * k, false, Glass.With(0.7f), Glass.With(0.7f)); b.Word(inside ? "Drag to look round" : "Drag to turn, pinch to zoom", q.R.X, q.R.Y, q.R.W, 11.5f * k, White.With(0.92f)); } continue; }
                var v = (CameraView)(q.Id - TouchKey.View0); bool on = v == look.View, ok = look.Offers == null || look.Offers(v); float a = ok ? 1f : 0.3f; Tile(b, q.R, 14f * k, on); float y = q.R.Y + 9f * k, x = q.R.X; var ink = (on ? Gold : White).With(0.95f * a);
                switch (v)
                {
                    case CameraView.Cockpit: b.Icon(TouchIcon.Eye, x, y, ink); break;
                    case CameraView.DriverCabin: b.Icon(TouchIcon.Driver, x, y, ink); break;
                    default: ViewSign(b, v, x, y, ink, Gold.With(a), k); break;
                }
                b.Word(ViewWord(v), x, q.R.Bottom + 12f * k, q.R.W, 11f * k, ink, on);
            }
        }

        /// <summary>A small car seen from above with the place of the camera beside it.</summary>
        static void ViewSign(TouchBrush b, CameraView v, float x, float y, TouchInk car, TouchInk cam, float k)
        {
            if (v == CameraView.Overhead) { b.Icon(TouchIcon.CarTop, x, y, car, 0.95f); b.Icon(TouchIcon.Dot, x, y, cam, 1.15f); return; }
            float dx = v == CameraView.Left ? -15f : v == CameraView.Right ? 15f : 0f, dy = v == CameraView.FrontBumper ? 9f : v == CameraView.RearChase ? -14f : v == CameraView.FarChase ? -13f : 0f, turn = v == CameraView.Left ? 90f : v == CameraView.Right ? -90f : 0f;
            b.Icon(v == CameraView.FarChase ? TouchIcon.CarTopSmall : TouchIcon.CarTop, x, y + (v == CameraView.RearChase ? 3.5f * k : v == CameraView.FrontBumper ? -3f * k : 1.5f * k), car, 0.84f); float cx = x + dx * k * 0.9f, cy = y + dy * k; b.Turn(cx, cy, turn); b.Icon(TouchIcon.Cone, cx, cy + 6f * k, cam.Fade(0.38f), 0.72f); b.NoTurn(); b.Icon(TouchIcon.Dot, cx, cy, cam);
        }

        static readonly string[] StyleWords = { "Slide", "Wheel", "Arrows", "Tilt" }, SliderWords = { "Steering", "Button size", "How visible" }, Low = { "Calm", "Small", "Faint" }, High = { "Quick", "Large", "Clear" };
        static void Setup(TouchDeck d, TouchBrush b)
        {
            var s = d.Layout.Screen; float k = Math.Min(d.Layout.Scale * 100f / d.Options.Size, 1.25f); var o = d.Options; b.Box(new TouchRect(s.W * 0.5f, s.H * 0.5f, s.W + 40f, s.H + 40f), 5f, false, Dark.With(0.45f), Dark.With(0.45f)); Plate(b, d.Sheet, 25f * k, 0.965f); float l = d.Sheet.Left + 20f * k;
            b.Word("Your controls", l + 110f * k, d.Sheet.Top - 32f * k, 220f * k, 19f * k, White, true, -1);
            foreach (var q in d.Keys)
            {
                var r = q.R;
                if (q.Id >= TouchKey.StyleSlide && q.Id <= TouchKey.StyleTilt)
                {
                    int i = q.Id - TouchKey.StyleSlide; bool on = (int)o.Style == i; Tile(b, r, 14f * k, on); var ink = on ? Gold : White.With(0.92f); float y = r.Y + 12f * k;
                    if (i == 0) { b.Box(new TouchRect(r.X, y, 74f * k, 24f * k), 11f * k, true, ink.Fade(0.7f), ink.Fade(0.7f)); b.Box(new TouchRect(r.X + 13f * k, y, 18f * k, 18f * k), 8f * k, false, ink, ink); b.Box(new TouchRect(r.X, y, 2f * k, 8f * k), 1f * k, false, ink.Fade(0.6f), ink.Fade(0.6f)); }
                    else if (i == 1) b.Icon(TouchIcon.SmallWheel, r.X, y, ink, 1.45f); else if (i == 2) { b.Icon(TouchIcon.ChevronLeft, r.X - 15f * k, y, ink, 1.05f); b.Icon(TouchIcon.ChevronRight, r.X + 15f * k, y, ink, 1.05f); } else b.Icon(TouchIcon.Phone, r.X, y, ink, 1.3f);
                    b.Word(StyleWords[i], r.X, r.Bottom + 16f * k, r.W, 13.5f * k, ink, on); continue;
                }
                if (q.Id >= TouchKey.Sensitivity && q.Id <= TouchKey.Strength)
                {
                    int i = q.Id - TouchKey.Sensitivity; float f = i == 0 ? o.Sensitivity / 100f : i == 1 ? (o.Size - TouchOptions.MinSize) / (float)(TouchOptions.MaxSize - TouchOptions.MinSize) : (o.Strength - TouchOptions.MinStrength) / (float)(100 - TouchOptions.MinStrength);
                    b.Word(SliderWords[i], r.X, r.Top + 9f * k, r.W, 12.5f * k, White, true, -1); b.Word(Low[i], r.X, r.Bottom - 5f * k, r.W, 10.5f * k, Grey, false, -1); b.Word(High[i], r.X, r.Bottom - 5f * k, r.W, 10.5f * k, Grey, false, 1);
                    b.Box(new TouchRect(r.X, r.Y, r.W, 5f * k), 2.5f * k, false, White.With(0.16f), White.With(0.16f)); float x = r.Left + r.W * f; if (f > 0.01f) b.Box(TouchRect.At(r.Left, r.Y - 2.5f * k, r.W * f, 5f * k), 2.5f * k, false, Gold, Gold); b.Box(new TouchRect(x, r.Y, 22f * k, 22f * k), 11f * k, false, White, White); continue;
                }
                switch (q.Id)
                {
                    case TouchKey.Close: b.Box(r, r.H * 0.5f, false, White.With(0.08f), White.With(0.12f)); b.Icon(TouchIcon.Close, r.X, r.Y, White, 0.86f); break;
                    case TouchKey.PedalsLeft: Tile(b, new TouchRect(r.Right, r.Y, r.W * 2f, r.H), 20f * k, false); Half(b, r, o.Swapped, "Left", k); b.Word("Pedals", r.Right, r.Top + 10f * k, r.W * 2f, 12.5f * k, White, true, -1); break;
                    case TouchKey.PedalsRight: Half(b, r, !o.Swapped, "Right", k); break;
                    case TouchKey.Arrange: Tile(b, r, 20f * k, false); b.Icon(TouchIcon.Move, r.Left + 24f * k, r.Y, White, 0.78f); b.Word("Move the buttons", r.X + 14f * k, r.Y, r.W - 44f * k, 13f * k, White, true); break;
                    case TouchKey.Reset: Tile(b, r, 20f * k, false); b.Icon(TouchIcon.Reset, r.Left + 22f * k, r.Y, White, 0.74f); b.Word("Reset", r.X + 12f * k, r.Y, r.W - 40f * k, 13f * k, White, true); break;
                }
            }
        }
        static void Half(TouchBrush b, TouchRect r, bool on, string word, float k) { if (on) b.Box(new TouchRect(r.X, r.Y, r.W - 6f * k, r.H - 6f * k), 18f * k, false, Gold, TouchInk.Mix(Gold, White, 0.1f)); b.Word(word, r.X, r.Y, r.W, 13f * k, on ? Dark : White, true); }

        static readonly TouchControl[] Framed = { TouchControl.Steer, TouchControl.SteerLeft, TouchControl.SteerRight, TouchControl.Gas, TouchControl.Brake, TouchControl.GearReverse, TouchControl.Handbrake, TouchControl.Horn, TouchControl.Lights, TouchControl.Hazard };
        static void Arrange(TouchDeck d, TouchBrush b)
        {
            var l = d.Layout; float k = l.Scale, kk = Math.Min(k * 100f / d.Options.Size, 1.25f);
            foreach (var c in Framed)
            {
                if (!l.Has(c) || c == TouchControl.Horn && l.Style == SteerStyle.Wheel || c == TouchControl.SteerRight) continue; var fam = TouchLayout.Family(c, l.Style); float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f; bool held = false; foreach (var f in fam) { var r = l[f]; x0 = Math.Min(x0, r.Left); x1 = Math.Max(x1, r.Right); y0 = Math.Min(y0, r.Bottom); y1 = Math.Max(y1, r.Top); held |= f == d.Arranging; }
                var frame = TouchRect.At(x0 - 4f * k, y0 - 4f * k, x1 - x0 + 8f * k, y1 - y0 + 8f * k); b.Box(frame, 23f * k, true, Gold.With(held ? 1f : 0.6f), Gold.With(held ? 1f : 0.6f)); if (held) b.Box(frame, 23f * k, false, Gold.With(0.12f), Gold.With(0.12f));
            }
            Plate(b, d.Sheet, 25f * kk, 0.93f); b.Word("Drag any button", d.Sheet.Left + 18f * kk + 110f * kk, d.Sheet.Y, 220f * kk, 14.5f * kk, White, true, -1);
            foreach (var q in d.Keys) { bool done = q.Id == TouchKey.Done; if (done) b.Box(q.R, 20f * kk, false, Gold, TouchInk.Mix(Gold, White, 0.1f)); else Tile(b, q.R, 20f * kk, false); b.Word(done ? "Done" : "Reset", q.R.X, q.R.Y, q.R.W, 13.5f * kk, done ? Dark : White, true); }
        }
    }
}
