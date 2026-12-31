using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ARO.NetCore
{
    // The touch controls of the driving view, without Unity: where every control stands on a screen of any size, what the fingers mean, and what the vehicle is told. One set for the web, iPhone and Android versions.
    // Everything here is in POINTS (about 1/160 inch on Android, a CSS pixel on the web, a point on an iPhone), origin bottom left, y up, so a button has the same size under the thumb on every phone.
    // Rules and numbers with their reasons: docs/TOUCH_CONTROLS.md. The drawing of it is TouchScene; the only Unity part is Game/TouchControls.cs.

    public enum TouchControl { None, Steer, SteerLeft, SteerRight, Gas, Brake, GearReverse, GearDrive, Handbrake, Horn, Lights, IndicatorLeft, Hazard, IndicatorRight, Menu, Camera, Setup, Refuel }

    /// <summary>Slide: the thumb slides sideways, wherever it lands. Wheel: a steering wheel is turned. Arrows: left and right buttons. Tilt: the phone itself is the wheel.</summary>
    public enum SteerStyle { Slide, Wheel, Arrows, Tilt }

    /// <summary>A control's place: its centre and its size.</summary>
    public readonly struct TouchRect
    {
        public readonly float X, Y, W, H;
        public TouchRect(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
        public float Left => X - W * 0.5f; public float Right => X + W * 0.5f; public float Bottom => Y - H * 0.5f; public float Top => Y + H * 0.5f;
        public bool Contains(float x, float y, float grow = 0f) => x >= Left - grow && x <= Right + grow && y >= Bottom - grow && y <= Top + grow;
        public bool Overlaps(TouchRect o, float gap = 0f) => Left < o.Right + gap && o.Left < Right + gap && Bottom < o.Top + gap && o.Bottom < Top + gap;
        public TouchRect Moved(float dx, float dy) => new TouchRect(X + dx, Y + dy, W, H);
        /// <summary>From a corner: x and y of the lower left point.</summary>
        public static TouchRect At(float left, float bottom, float w, float h) => new TouchRect(left + w * 0.5f, bottom + h * 0.5f, w, h);
    }

    /// <summary>The player's choices for the touch controls. Stored as text on the device; a damaged or older text still gives valid choices.</summary>
    public sealed class TouchOptions
    {
        public SteerStyle Style = SteerStyle.Slide;
        /// <summary>The pedals on the left and the steering on the right.</summary>
        public bool Swapped;
        /// <summary>Per cent: the size of the controls, how strongly they show when untouched, how quickly the steering answers (50 = as designed).</summary>
        public int Size = 100, Strength = 100, Sensitivity = 50;
        /// <summary>Where the player moved a control to, as an offset from its designed place, in points of the designed size.</summary>
        public readonly Dictionary<TouchControl, (float dx, float dy)> Moved = new Dictionary<TouchControl, (float, float)>();

        public const int MinSize = 80, MaxSize = 130, MinStrength = 40;
        public static readonly TouchControl[] Movable = { TouchControl.Steer, TouchControl.Gas, TouchControl.Brake, TouchControl.GearDrive, TouchControl.Handbrake, TouchControl.Horn, TouchControl.Lights, TouchControl.Hazard };

        public TouchOptions Clone() { var o = new TouchOptions { Style = Style, Swapped = Swapped, Size = Size, Strength = Strength, Sensitivity = Sensitivity }; foreach (var kv in Moved) o.Moved[kv.Key] = kv.Value; return o; }

        public string Serialize()
        {
            var c = CultureInfo.InvariantCulture; var sb = new StringBuilder();
            sb.Append("style=").Append(Style.ToString().ToLowerInvariant()).Append("\nswapped=").Append(Swapped ? '1' : '0').Append("\nsize=").Append(Size.ToString(c)).Append("\nstrength=").Append(Strength.ToString(c)).Append("\nsensitivity=").Append(Sensitivity.ToString(c)).Append('\n');
            foreach (var m in Movable) if (Moved.TryGetValue(m, out var d)) sb.Append("move.").Append(m.ToString()).Append('=').Append(d.dx.ToString("0.#", c)).Append(',').Append(d.dy.ToString("0.#", c)).Append('\n');
            return sb.ToString();
        }

        public static TouchOptions Parse(string text)
        {
            var o = new TouchOptions(); if (string.IsNullOrEmpty(text)) return o; var c = CultureInfo.InvariantCulture;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim(); int eq = line.IndexOf('='); if (eq <= 0) continue; string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                if (k == "style") { foreach (SteerStyle s in Enum.GetValues(typeof(SteerStyle))) if (string.Equals(s.ToString(), v, StringComparison.OrdinalIgnoreCase)) o.Style = s; }
                else if (k == "swapped") o.Swapped = v == "1";
                else if (k == "size" && int.TryParse(v, NumberStyles.Integer, c, out var n)) o.Size = Clamp(n, MinSize, MaxSize);
                else if (k == "strength" && int.TryParse(v, NumberStyles.Integer, c, out n)) o.Strength = Clamp(n, MinStrength, 100);
                else if (k == "sensitivity" && int.TryParse(v, NumberStyles.Integer, c, out n)) o.Sensitivity = Clamp(n, 0, 100);
                else if (k.StartsWith("move.", StringComparison.Ordinal))
                {
                    var p = v.Split(',');
                    foreach (var m in Movable) if (k.Substring(5) == m.ToString() && p.Length == 2 && float.TryParse(p[0], NumberStyles.Float, c, out var x) && float.TryParse(p[1], NumberStyles.Float, c, out var y) && Math.Abs(x) < 3000f && Math.Abs(y) < 3000f) o.Moved[m] = (x, y);
                }
            }
            return o;
        }
        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }

    /// <summary>The screen the controls stand on, in points: its size, and how far the notch, the rounded corners and the home bar reach in from each side.</summary>
    public struct TouchScreenSize
    {
        public float W, H, InsetLeft, InsetRight, InsetTop, InsetBottom;
        public TouchScreenSize(float w, float h, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f) { W = w; H = h; InsetLeft = left; InsetRight = right; InsetTop = top; InsetBottom = bottom; }
        public bool Portrait => H > W;
        public bool Same(TouchScreenSize o) => W == o.W && H == o.H && InsetLeft == o.InsetLeft && InsetRight == o.InsetRight && InsetTop == o.InsetTop && InsetBottom == o.InsetBottom;
    }

    /// <summary>Where every control stands. Built once per screen and choice, never per frame.</summary>
    public sealed class TouchLayout
    {
        readonly TouchRect[] _at = new TouchRect[Count]; readonly bool[] _on = new bool[Count];
        public static readonly int Count = Enum.GetValues(typeof(TouchControl)).Length;
        public TouchScreenSize Screen; public SteerStyle Style; public bool Swapped;
        /// <summary>How much larger than designed everything is (a small phone below 1, a tablet above).</summary>
        public float Scale;
        /// <summary>The part of the screen where a thumb may land to steer by sliding.</summary>
        public TouchRect SteerZone;

        public bool Has(TouchControl c) => _on[(int)c];
        public TouchRect this[TouchControl c] => _at[(int)c];
        void Put(TouchControl c, TouchRect r) { _at[(int)c] = r; _on[(int)c] = true; }

        /// <summary>The size of the controls on a screen: as designed on a phone with a short side of 390 points, smaller on small phones, a little larger on tablets (which are held further away).</summary>
        public static float ScaleFor(float shortSide, int sizePercent)
        {
            float k = shortSide >= 600f ? 1.2f : Math.Max(0.84f, Math.Min(1.06f, shortSide / 390f));
            return k * Math.Max(TouchOptions.MinSize, Math.Min(TouchOptions.MaxSize, sizePercent)) / 100f;
        }

        /// <summary>The column of the pedals side, from the gas to the handbrake, and the row at the top, in designed points: larger controls than the screen has room for are never made.</summary>
        const float Column = 122f + 12f + 42f + 10f + 50f + 10f + 44f;

        /// <summary>
        /// Inside the car the thumbs must not lie on the car's own screen. The buttons stay where the hands know them, so the head gives way: it rests a few degrees to the side, and sees a little wider, just enough.
        /// </summary>
        /// <param name="corners">The eight corners of the car's screen as x (right), y (up), z (forward) seen from the driver's eye, looking straight on.</param>
        /// <param name="fov">The height of view in degrees.</param>
        /// <returns>Degrees to the right, and degrees more of height of view.</returns>
        public (float Turn, float Wider) HeadFor(float[] corners, float fov)
        {
            float best = float.MaxValue, turn = 0f, wider = 0f;
            for (int w = 0; w <= 4; w++) for (int t = 0; t <= 18; t++)
            {
                float covered = Covered(OnScreen(corners, fov + w * 2f, t * 0.5f)), cost = covered * 1000f + t * 0.5f + w * 1.4f; if (cost < best) { best = cost; turn = t * 0.5f; wider = w * 2f; }
            }
            return (turn, wider);
        }
        public TouchRect OnScreen(float[] c, float fov, float turn)
        {
            float a = turn * (float)Math.PI / 180f, sn = (float)Math.Sin(a), cs = (float)Math.Cos(a), f = Screen.H * 0.5f / (float)Math.Tan(fov * Math.PI / 360f), x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
            for (int i = 0; i + 2 < c.Length; i += 3) { float x = c[i] * cs - c[i + 2] * sn, z = Math.Max(0.05f, c[i] * sn + c[i + 2] * cs), px = Screen.W * 0.5f + x / z * f, py = Screen.H * 0.5f + c[i + 1] / z * f; x0 = Math.Min(x0, px); x1 = Math.Max(x1, px); y0 = Math.Min(y0, py); y1 = Math.Max(y1, py); }
            return new TouchRect((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, x1 - x0, y1 - y0);
        }
        /// <summary>The share of a place on the screen that lies under buttons.</summary>
        public float Covered(TouchRect r)
        {
            float sum = 0f; for (int i = 1; i < Count; i++) { var c = (TouchControl)i; if (c == TouchControl.Refuel || !Has(c)) continue; var q = this[c]; float w = Math.Min(q.Right, r.Right) - Math.Max(q.Left, r.Left) + 3f, h = Math.Min(q.Top, r.Top) - Math.Max(q.Bottom, r.Bottom) + 3f; if (w > 0f && h > 0f) sum += w * h; }
            return sum / Math.Max(1f, r.W * r.H);
        }

        /// <param name="topRightTaken">Points at the top right that something else uses (the small map); the row of small buttons stands to its left.</param>
        /// <param name="topRightDown">How far down that reaches.</param>
        public static TouchLayout Build(TouchScreenSize s, TouchOptions o, float topRightTaken = 0f, float topRightDown = 0f)
        {
            // large controls on a small screen: as large as fits below the map (judged before the player moved anything: what they put there themselves stays there)
            float k = ScaleFor(Math.Min(s.W, s.H), o.Size); var plain = o; if (o.Moved.Count > 0) { plain = o.Clone(); plain.Moved.Clear(); }
            for (int i = 0; ; i++, k *= 0.96f) { var l = Build(s, plain, topRightTaken, topRightDown, k); if (i == 12 || !l.OnMap(topRightTaken, topRightDown)) return plain == o ? l : Build(s, o, topRightTaken, topRightDown, k); }
        }
        bool OnMap(float taken, float down) { if (taken <= 0f || down <= 0f) return false; for (int i = 1; i < Count; i++) if (_on[i] && i != (int)TouchControl.Refuel && _at[i].Right > Screen.W - taken + 0.5f && _at[i].Top > Screen.H - down + 0.5f) return true; return false; }

        static TouchLayout Build(TouchScreenSize s, TouchOptions o, float topRightTaken, float topRightDown, float k)
        {
            float shortSide = Math.Min(s.W, s.H); var l = new TouchLayout { Screen = s, Style = o.Style, Swapped = o.Swapped, Scale = k };
            k = Math.Min(k, (s.H - s.InsetTop - s.InsetBottom - (shortSide >= 600f ? shortSide * 0.07f : 0f) - 18f) / (Column + 12f)); l.Scale = k;
            // The designed picture has the pedals right. A swapped one is the same picture in a mirror, so the insets change sides with it.
            float inPedal = o.Swapped ? s.InsetLeft : s.InsetRight, inSteer = o.Swapped ? s.InsetRight : s.InsetLeft;
            // Low in the corner there is no notch (it sits half way up the side), only the rounded corner: pedals and steering may stand further out than what is above them.
            float low(float inset) => inset > 0f ? Math.Max(18f * k, Math.Min(inset, 24f)) : 18f * k; float high(float inset) => Math.Max(18f * k, inset + 6f);
            float tablet = shortSide >= 600f ? shortSide * 0.07f : 0f, bottom = Math.Max(16f * k, s.InsetBottom + 4f) + tablet;
            float R(float fromEdge) => s.W - fromEdge;

            // ---- the right thumb: gas in the corner, brake beside it, the gear above them, the handbrake above that
            float pr = low(inPedal), gasW = 66f * k, gasH = 122f * k, brW = 62f * k, brH = 96f * k, gap = 10f * k;
            l.Put(TouchControl.Gas, TouchRect.At(R(pr + gasW), bottom, gasW, gasH)); l.Put(TouchControl.Brake, TouchRect.At(R(pr + gasW + gap + brW), bottom, brW, brH));
            float hr = high(inPedal), segW = 50f * k, segH = 42f * k, gearY = bottom + gasH + 12f * k;
            l.Put(TouchControl.GearDrive, TouchRect.At(R(hr + segW), gearY, segW, segH)); l.Put(TouchControl.GearReverse, TouchRect.At(R(hr + segW * 2f), gearY, segW, segH));
            float round = 50f * k, hbY = gearY + segH + 10f * k; bool above = o.Swapped || hbY + round <= s.H - topRightDown - 2f;      // no room under the map: beside the lever
            l.Put(TouchControl.Handbrake, above ? TouchRect.At(R(hr + round), hbY, round, round) : TouchRect.At(R(hr + segW * 2f + 10f * k + round), gearY + (segH - round) * 0.5f + 2f * k, round, round));

            // ---- the left thumb: steering in the corner, the indicators above it, horn and lights above them
            float sl = low(inSteer), rowW = 50f * k, rowH = 42f * k, rowGap = 5f * k, rowY, hl = high(inSteer);
            if (o.Style == SteerStyle.Wheel) { float d = 150f * k; l.Put(TouchControl.Steer, TouchRect.At(sl, bottom, d, d)); rowY = bottom + d + 10f * k; }
            else if (o.Style == SteerStyle.Arrows) { float w = 80f * k, h = 78f * k; l.Put(TouchControl.SteerLeft, TouchRect.At(sl, bottom, w, h)); l.Put(TouchControl.SteerRight, TouchRect.At(sl + w + 10f * k, bottom, w, h)); rowY = bottom + h + 16f * k; }
            else if (o.Style == SteerStyle.Tilt) { float w = 160f * k, h = 26f * k; l.Put(TouchControl.Steer, TouchRect.At(sl, bottom, w, h)); rowY = bottom + h + 14f * k; }
            else { float w = 168f * k, h = 60f * k; l.Put(TouchControl.Steer, TouchRect.At(sl, bottom + 6f * k, w, h)); rowY = bottom + 6f * k + h + 18f * k; }
            l.Put(TouchControl.IndicatorLeft, TouchRect.At(hl, rowY, rowW, rowH)); l.Put(TouchControl.Hazard, TouchRect.At(hl + rowW + rowGap, rowY, rowW, rowH)); l.Put(TouchControl.IndicatorRight, TouchRect.At(hl + (rowW + rowGap) * 2f, rowY, rowW, rowH));
            if (o.Style == SteerStyle.Wheel)
            {   // the wheel is tall: its hub is the horn, as in a car, and the lights stand beside it
                var w = l[TouchControl.Steer]; float hub = 46f * k; l.Put(TouchControl.Horn, new TouchRect(w.X, w.Y, hub, hub)); l.Put(TouchControl.Lights, TouchRect.At(w.Right + 12f * k, bottom, round, round));
            }
            else { float y = rowY + rowH + 10f * k; l.Put(TouchControl.Horn, TouchRect.At(hl, y, round, round)); l.Put(TouchControl.Lights, TouchRect.At(hl + round + 10f * k, y, round, round)); }

            if (o.Swapped) for (int i = 0; i < Count; i++) if (l._on[i]) { var r = l._at[i]; l._at[i] = new TouchRect(s.W - r.X, r.Y, r.W, r.H); }
            if (o.Swapped) { l.Swap(TouchControl.IndicatorLeft, TouchControl.IndicatorRight); l.Swap(TouchControl.SteerLeft, TouchControl.SteerRight); l.Swap(TouchControl.GearReverse, TouchControl.GearDrive); }      // left stays left

            // ---- the small buttons at the top, left of the map; the same for both hands
            float topW = 44f * k, topY = s.H - Math.Max(12f * k, s.InsetTop + 6f) - topW, x = s.W - Math.Max(high(s.InsetRight), topRightTaken + 10f * k);
            foreach (var c in new[] { TouchControl.Camera, TouchControl.Setup, TouchControl.Menu }) { l.Put(c, TouchRect.At(x - topW, topY, topW, topW)); x -= topW + 8f * k; }
            float rf = 150f * k; l.Put(TouchControl.Refuel, TouchRect.At((s.W - rf) * 0.5f, s.H * 0.30f, rf, 46f * k));

            foreach (var m in o.Moved) l.Move(m.Key, m.Value.dx * k, m.Value.dy * k);
            float zoneW = s.W * 0.42f, zoneH = s.H * 0.60f; l.SteerZone = TouchRect.At(o.Swapped ? s.W - zoneW : 0f, 0f, zoneW, zoneH);
            return l;
        }

        void Swap(TouchControl a, TouchControl b) { var t = _at[(int)a]; _at[(int)a] = _at[(int)b]; _at[(int)b] = t; }

        /// <summary>The controls that move together with one: the two halves of the gear switch, the row of indicators, the two arrows, the wheel and its horn.</summary>
        public static TouchControl[] Family(TouchControl c, SteerStyle style)
        {
            switch (c)
            {
                case TouchControl.GearDrive: case TouchControl.GearReverse: return new[] { TouchControl.GearReverse, TouchControl.GearDrive };
                case TouchControl.IndicatorLeft: case TouchControl.Hazard: case TouchControl.IndicatorRight: return new[] { TouchControl.IndicatorLeft, TouchControl.Hazard, TouchControl.IndicatorRight };
                case TouchControl.Steer: case TouchControl.SteerLeft: case TouchControl.SteerRight: return style == SteerStyle.Arrows ? new[] { TouchControl.SteerLeft, TouchControl.SteerRight } : style == SteerStyle.Wheel ? new[] { TouchControl.Steer, TouchControl.Horn } : new[] { TouchControl.Steer };
                case TouchControl.Horn when style == SteerStyle.Wheel: return new[] { TouchControl.Steer, TouchControl.Horn };
                default: return new[] { c };
            }
        }

        /// <summary>Moves a control (and its family) and keeps it whole on the screen, clear of the rounded corners and the home bar.</summary>
        public void Move(TouchControl c, float dx, float dy)
        {
            if (c == TouchControl.Horn && Style == SteerStyle.Wheel) return;
            var fam = Family(c, Style); float l = float.MaxValue, r = float.MinValue, b = float.MaxValue, t = float.MinValue; bool any = false;
            foreach (var f in fam) if (Has(f)) { var q = this[f]; l = Math.Min(l, q.Left); r = Math.Max(r, q.Right); b = Math.Min(b, q.Bottom); t = Math.Max(t, q.Top); any = true; }
            if (!any) return; const float edge = 8f;
            dx = Math.Max(edge - l, Math.Min(Screen.W - edge - r, dx)); dy = Math.Max(edge - b, Math.Min(Screen.H - edge - t, dy));
            foreach (var f in fam) if (Has(f)) _at[(int)f] = _at[(int)f].Moved(dx, dy);
        }

        /// <summary>Wheel, in the inside view: where the car's own steering wheel stands on the screen (width 0: not in view). It can be taken by the rim and turned, like the drawn one.</summary>
        public TouchRect CabinWheel;
        /// <summary>The wheel a finger is on, the drawn one first.</summary>
        public bool WheelAt(float x, float y, out TouchRect wheel)
        {
            wheel = this[TouchControl.Steer]; float dx = x - wheel.X, dy = y - wheel.Y, rad = wheel.W * 0.5f + 14f * Scale; if (dx * dx + dy * dy <= rad * rad) return true;
            wheel = CabinWheel; if (wheel.W < 40f || wheel.H < 20f) return false; dx = (x - wheel.X) / (wheel.W * 0.56f); dy = (y - wheel.Y) / (wheel.H * 0.56f); return dx * dx + dy * dy <= 1f;
        }

        /// <summary>The control under a finger. Buttons catch a few points around themselves; the nearest wins where two reach.</summary>
        public TouchControl Hit(float x, float y, bool refuel)
        {
            var best = TouchControl.None; float dist = float.MaxValue;
            for (int i = 1; i < Count; i++)
            {
                var c = (TouchControl)i; if (!_on[i] || c == TouchControl.Refuel && !refuel || c == TouchControl.Steer) continue; var r = _at[i]; if (!r.Contains(x, y, 5f * Scale)) continue;
                float dx = (x - r.X) / r.W, dy = (y - r.Y) / r.H, d = dx * dx + dy * dy; if (d < dist) { dist = d; best = c; }
            }
            if (best != TouchControl.None) return best;
            if (Style == SteerStyle.Slide) return this[TouchControl.Steer].Contains(x, y, 8f * Scale) || SteerZone.Contains(x, y) ? TouchControl.Steer : TouchControl.None;
            if (Style == SteerStyle.Wheel) return WheelAt(x, y, out _) ? TouchControl.Steer : TouchControl.None;
            return TouchControl.None;
        }
    }

    /// <summary>One finger, as the screen reports it this frame.</summary>
    public struct TouchFinger
    {
        public int Id; public float X, Y;
        /// <summary>The finger came down this frame. / It has already been lifted (a quick tap can do both within one slow frame).</summary>
        public bool Began, Ended;
        /// <summary>It came down on another button of the game (a menu, "leave race"): it may still press a control, but never starts the steering.</summary>
        public bool OnOther;
        /// <summary>It came down on a button that lies above the controls (the list of a warehouse): that button has it alone, nothing beneath is pressed.</summary>
        public bool Covered;
    }

    /// <summary>What the vehicle reports back.</summary>
    public struct TouchVehicle { public float ForwardSpeed /* m/s, negative backwards */; public int Gear, Indicator; public bool Lights, HighBeam, Hazard, AtPump; }

    /// <summary>What the driver wants, ready for the vehicle's input.</summary>
    public struct TouchDrive { public float Steer, Throttle, Brake; public bool Handbrake, Horn, LightsPressed, HighBeamPressed, LeftPressed, RightPressed, HazardPressed, CameraPressed, MenuPressed, SetupPressed, RefuelPressed; }

    /// <summary>
    /// The automatic gearbox lever of the touch controls. The vehicle itself has no lever: at a standstill its brake means reverse. A phone player expects what a car does (D: gas goes forward; R: gas goes back; the
    /// brake only ever brakes and holds), so this turns lever and pedals into the inputs the vehicle already understands. The driving code is not changed.
    /// </summary>
    public static class TouchGearbox
    {
        /// <summary>Below this speed (m/s) the brake pedal holds the vehicle with the handbrake, because the vehicle's own brake would put it in reverse.</summary>
        public const float HoldBelow = 0.8f;
        /// <summary>The lever only moves below this speed (m/s): 15 km/h.</summary>
        public const float LeverBelow = 15f / 3.6f;

        public static void Apply(bool reverse, float gas, float brake, float forward, int gear, ref TouchDrive d)
        {
            d.Throttle = d.Brake = 0f;
            if (!reverse)
            {
                if (gear == -1 && forward < -HoldBelow) { d.Throttle = Math.Max(gas, brake); return; }        // still rolling back in reverse gear: there the vehicle's throttle is its brake
                d.Throttle = brake > 0.05f ? 0f : gas;
                if (brake > 0.05f) { if (forward > HoldBelow) d.Brake = brake; else d.Handbrake = true; }
                return;
            }
            if (gear != -1)
            {   // not yet in reverse: the vehicle's brake first stops it and then engages reverse
                if (brake > 0.05f) { if (forward > HoldBelow) d.Brake = brake; else d.Handbrake = true; } else d.Brake = gas;
                return;
            }
            if (brake > 0.05f) { if (forward < -HoldBelow) d.Throttle = brake; else d.Handbrake = true; } else d.Brake = gas;
        }
    }

    /// <summary>The fingers, the steering and the pedals over time. Call Step once per frame; it allocates nothing.</summary>
    public sealed class TouchModel
    {
        public TouchLayout Layout { get; private set; }
        public TouchOptions Options { get; private set; } = new TouchOptions();
        /// <summary>The lever: true = R.</summary>
        public bool Reverse;
        /// <summary>-1..1, as sent to the vehicle.</summary>
        public float Steer { get; private set; }
        /// <summary>The pedals, 0..1, as sent to the vehicle.</summary>
        public float Gas { get; private set; }
        public float Brake { get; private set; }
        /// <summary>Slide: where the track stands now (it comes to the thumb) and how far the thumb is from its middle, in points. Wheel: how far it is turned, in degrees, clockwise.</summary>
        public float SlideX { get; private set; }
        public float SlideY { get; private set; }
        public float SlideOffset { get; private set; }
        public float WheelAngle { get; private set; }
        /// <summary>0..1 for each control: how far its pressed look has come. For the drawing.</summary>
        public readonly float[] Glow = new float[TouchLayout.Count];
        /// <summary>Seconds since a refused lever change (too fast), for a short shake; large when none.</summary>
        public float LeverRefused { get; private set; } = 99f;
        /// <summary>The player presses the gas and nothing moves: the other gear should be pointed out.</summary>
        public float StuckFor { get; private set; }

        const int MaxFingers = 10; readonly int[] _id = new int[MaxFingers]; readonly TouchControl[] _on = new TouchControl[MaxFingers]; readonly bool[] _seen = new bool[MaxFingers]; int _n;
        readonly bool[] _down = new bool[TouchLayout.Count], _hit = new bool[TouchLayout.Count]; float _gasWant, _brakeWant, _steerWant, _slideFrom, _angle0, _tilt; bool _steering, _lampHigh;

        public void SetLayout(TouchLayout l, TouchOptions o) { Layout = l; Options = o; Release(); }
        public bool IsDown(TouchControl c) => _down[(int)c];
        public bool AnyDown => _n > 0;

        /// <summary>All fingers off (the menu opened, the app went to the background, another device took over).</summary>
        public void Release()
        {
            _n = 0; Array.Clear(_down, 0, _down.Length); Array.Clear(Glow, 0, Glow.Length); Steer = Gas = Brake = _steerWant = SlideOffset = WheelAngle = _tilt = StuckFor = 0f; _steering = false; Home();
        }
        void Home() { if (Layout != null && Layout.Has(TouchControl.Steer)) { SlideX = Layout[TouchControl.Steer].X; SlideY = Layout[TouchControl.Steer].Y; } }

        // ---------------------------------------------------------------- the feel, in numbers
        static float Sens(int percent) => Math.Max(0, Math.Min(100, percent)) / 100f;
        /// <summary>Slide: how far the thumb goes for full lock, in designed points.</summary>
        public static float SlideTravel(int sensitivity) => 92f - 48f * Sens(sensitivity);
        /// <summary>Wheel: degrees for full lock. Like a real one it goes round more than once when the player likes it calm: from one turn and a bit each way down to a third of a turn.</summary>
        public static float WheelLock(int sensitivity) => 380f - 300f * Sens(sensitivity);
        /// <summary>Tilt: degrees for full lock.</summary>
        public static float TiltLock(int sensitivity) => 40f - 24f * Sens(sensitivity);
        /// <summary>Arrows: full lock is reached after 1 / this seconds.</summary>
        public static float ArrowRate(int sensitivity) => 1.6f + 3.2f * Sens(sensitivity);

        /// <summary>Fine near the middle, full at the end: a small thumb movement holds a lane, a large one takes a corner.</summary>
        public static float Curve(float v)
        {
            float a = Math.Min(1f, Math.Abs(v)); if (a < 0.03f) return 0f; a = (a - 0.03f) / 0.97f; return Math.Sign(v) * (0.45f * a + 0.55f * a * a * a);
        }

        /// <summary>A pedal answers to where the thumb is on it: low = gentle, from two thirds up = all the way. A thumb that slides off the top keeps it down.</summary>
        public static float Pedal(float y, TouchRect r) { float f = (y - r.Bottom) / r.H; return Math.Max(0.3f, Math.Min(1f, 0.3f + 0.7f * f / 0.62f)); }

        static float Toward(float v, float to, float step) => v < to ? Math.Min(to, v + step) : Math.Max(to, v - step);
        static bool Pedals(TouchControl c) => c == TouchControl.Gas || c == TouchControl.Brake;
        static bool Arrow(TouchControl c) => c == TouchControl.SteerLeft || c == TouchControl.SteerRight;

        /// <param name="tiltDegrees">How far the phone is turned like a wheel, clockwise positive; only used by the Tilt style.</param>
        public TouchDrive Step(TouchFinger[] fingers, int count, float dt, TouchVehicle v, float tiltDegrees = 0f)
        {
            var d = new TouchDrive(); if (Layout == null) return d; dt = Math.Max(0f, Math.Min(0.1f, dt)); float k = Layout.Scale;
            Array.Clear(_hit, 0, _hit.Length); Array.Clear(_seen, 0, _seen.Length); Array.Clear(_down, 0, _down.Length); _gasWant = _brakeWant = 0f; bool steerNow = false; float arrows = 0f;

            for (int f = 0; f < count; f++)
            {
                var t = fingers[f]; int i = Find(t.Id);
                if (i < 0)
                {
                    if (!t.Began || _n >= MaxFingers) continue;                                                // a finger that was already down when the controls appeared does nothing
                    var c = t.Covered ? TouchControl.None : Layout.Hit(t.X, t.Y, v.AtPump); if (c == TouchControl.Steer && (t.OnOther && !Layout[TouchControl.Steer].Contains(t.X, t.Y, 8f * k) || Held(TouchControl.Steer))) c = TouchControl.None;
                    i = _n++; _id[i] = t.Id; _on[i] = c; _hit[(int)c] = c != TouchControl.None; if (c == TouchControl.Steer) Grab(t.X, t.Y);
                }
                _seen[i] = !t.Ended; var on = _on[i];
                if (Pedals(on) || Arrow(on))
                {   // the thumb may slide from one pedal (or arrow) to the other without being lifted
                    var other = Layout.Hit(t.X, t.Y, false); if (other != on && (Pedals(on) && Pedals(other) || Arrow(on) && Arrow(other))) _on[i] = on = other;
                }
                _down[(int)on] = on != TouchControl.None;
                if (on == TouchControl.Gas) _gasWant = Math.Max(_gasWant, Pedal(t.Y, Layout[on])); else if (on == TouchControl.Brake) _brakeWant = Math.Max(_brakeWant, Pedal(t.Y, Layout[on]));
                else if (on == TouchControl.SteerLeft) arrows -= 1f; else if (on == TouchControl.SteerRight) arrows += 1f;
                else if (on == TouchControl.Steer) { steerNow = !t.Ended; Drag(t.X, t.Y); }
            }
            for (int i = _n - 1; i >= 0; i--) if (!_seen[i]) { _n--; _id[i] = _id[_n]; _on[i] = _on[_n]; _seen[i] = _seen[_n]; }

            // ---- steering
            _steering = steerNow;
            switch (Options.Style)
            {
                case SteerStyle.Arrows: _steerWant = arrows; Steer = Toward(Steer, _steerWant, (arrows == 0f || arrows * Steer < 0f ? 6f : ArrowRate(Options.Sensitivity)) * dt); break;
                case SteerStyle.Tilt:
                    _tilt += (tiltDegrees - _tilt) * Math.Min(1f, dt * 12f); float a = Math.Abs(_tilt) < 1.5f ? 0f : _tilt - Math.Sign(_tilt) * 1.5f; _steerWant = Curve(Math.Max(-1f, Math.Min(1f, a / TiltLock(Options.Sensitivity)))); Steer = Toward(Steer, _steerWant, 9f * dt); break;
                case SteerStyle.Wheel:
                    if (!steerNow) WheelAngle = Toward(WheelAngle, 0f, WheelLock(Options.Sensitivity) * 3f * dt); { float w = Math.Max(-1f, Math.Min(1f, WheelAngle / WheelLock(Options.Sensitivity))); _steerWant = 0.72f * w + 0.28f * w * w * w; } Steer = Toward(Steer, _steerWant, 9f * dt); break;
                default:
                    if (!steerNow) { SlideOffset = Toward(SlideOffset, 0f, 340f * k * dt); if (SlideOffset == 0f) Home(); }
                    _steerWant = Curve(SlideOffset / (SlideTravel(Options.Sensitivity) * k)); Steer = Toward(Steer, _steerWant, 9f * dt); break;
            }

            // ---- pedals: quick, not a switch
            Gas = Toward(Gas, _gasWant, (_gasWant > Gas ? 5f : 9f) * dt); Brake = Toward(Brake, _brakeWant, (_brakeWant > Brake ? 7f : 12f) * dt);

            // ---- the lever
            LeverRefused += dt; bool wantR = _hit[(int)TouchControl.GearReverse], wantD = _hit[(int)TouchControl.GearDrive];
            if (wantR || wantD) { if (wantR != Reverse && Math.Abs(v.ForwardSpeed) > TouchGearbox.LeverBelow) LeverRefused = 0f; else Reverse = wantR; }
            StuckFor = Gas > 0.5f && Brake < 0.05f && Math.Abs(v.ForwardSpeed) < 0.4f ? StuckFor + dt : 0f;

            d.Steer = Steer; d.Handbrake = _down[(int)TouchControl.Handbrake]; TouchGearbox.Apply(Reverse, Gas, Brake, v.ForwardSpeed, v.Gear, ref d);
            d.Horn = _down[(int)TouchControl.Horn]; d.LeftPressed = _hit[(int)TouchControl.IndicatorLeft]; d.RightPressed = _hit[(int)TouchControl.IndicatorRight]; d.HazardPressed = _hit[(int)TouchControl.Hazard];
            // one lamp button: off, dipped, high, off. The vehicle has a lights switch and a high beam switch.
            if (_hit[(int)TouchControl.Lights]) { if (!v.Lights || v.HighBeam) d.LightsPressed = true; else d.HighBeamPressed = true; }
            d.CameraPressed = _hit[(int)TouchControl.Camera]; d.MenuPressed = _hit[(int)TouchControl.Menu]; d.SetupPressed = _hit[(int)TouchControl.Setup]; d.RefuelPressed = _hit[(int)TouchControl.Refuel];

            for (int i = 1; i < Glow.Length; i++) Glow[i] = Toward(Glow[i], _down[i] || _hit[i] ? 1f : 0f, (_down[i] || _hit[i] ? 14f : 5f) * dt);
            return d;
        }

        /// <summary>The finger the steering follows is on the screen.</summary>
        public bool Steering => _steering;

        int Find(int id) { for (int i = 0; i < _n; i++) if (_id[i] == id) return i; return -1; }
        bool Held(TouchControl c) { for (int i = 0; i < _n; i++) if (_on[i] == c) return true; return false; }

        void Grab(float x, float y)
        {
            var r = Layout[TouchControl.Steer];
            if (Options.Style == SteerStyle.Wheel) { if (!Layout.WheelAt(x, y, out _hub)) _hub = r; _angle0 = Angle(x, y); return; }
            if (r.Contains(x, y, 8f * Layout.Scale)) { SlideX = r.X; SlideY = r.Y; _slideFrom = r.X; }        // on the track: its middle is straight ahead
            else
            {   // anywhere else in the thumb's part of the screen: straight ahead is where the thumb landed, and the track comes to it
                float hw = r.W * 0.5f, hh = r.H * 0.5f; _slideFrom = x; SlideX = Math.Max(hw + 4f, Math.Min(Layout.Screen.W - hw - 4f, x)); SlideY = Math.Max(hh + 4f, y);
            }
        }

        void Drag(float x, float y)
        {
            float k = Layout.Scale;
            if (Options.Style == SteerStyle.Wheel)
            {
                float ux = (x - _hub.X) / _hub.W, uy = (y - _hub.Y) / _hub.H; if (ux * ux + uy * uy < 0.012f) { _overHub = true; return; } if (_overHub) { _overHub = false; _angle0 = Angle(x, y); return; }      // across the hub a finger has no direction: it takes the rim again on the other side
                float a = Angle(x, y), da = a - _angle0; while (da > 180f) da -= 360f; while (da < -180f) da += 360f; _angle0 = a; float lockAt = WheelLock(Options.Sensitivity);
                WheelAngle = Math.Max(-lockAt, Math.Min(lockAt, WheelAngle + da)); return;
            }
            float travel = SlideTravel(Options.Sensitivity) * k, off = x - _slideFrom;
            if (off > travel) { _slideFrom = x - travel; off = travel; } else if (off < -travel) { _slideFrom = x + travel; off = -travel; }      // past full lock the middle follows, so turning back answers at once
            SlideOffset = off;
        }

        /// <summary>The direction from the wheel's middle to the finger, in degrees, clockwise.</summary>
        float Angle(float x, float y) => (float)(Math.Atan2((x - _hub.X) / _hub.W, (y - _hub.Y) / _hub.H) * 180.0 / Math.PI);
        TouchRect _hub; bool _overHub;
    }
}
