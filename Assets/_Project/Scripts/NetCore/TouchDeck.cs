using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    public enum TouchPanel { None, Views, Setup, Arrange }

    /// <summary>Something in an open panel that can be pressed. The camera tiles use 100 + the view's number.</summary>
    public enum TouchKey { None, Close, StyleSlide, StyleWheel, StyleArrows, StyleTilt, Sensitivity, Size, Strength, PedalsLeft, PedalsRight, Arrange, Reset, Done, ViewReset, View0 = 100 }

    /// <summary>
    /// Everything a phone player touches while driving: the controls (TouchModel), the camera under free fingers (CameraOrbit), and the panels: the camera choice, the control choices and moving the buttons about.
    /// It decides which finger belongs to what, once, when the finger comes down. No Unity in here: the game's part is Game/TouchControls.cs.
    /// </summary>
    public sealed class TouchDeck
    {
        public struct Key { public TouchKey Id; public TouchRect R; }

        public readonly TouchModel Drive = new TouchModel();
        public CameraOrbit Orbit = new CameraOrbit();
        public TouchOptions Options { get; private set; } = new TouchOptions();
        public TouchLayout Layout => Drive.Layout;
        public TouchPanel Panel { get; private set; }
        public TouchRect Sheet { get; private set; }
        /// <summary>The seconds the panel has been open, for its entrance.</summary>
        public float PanelAge { get; private set; }
        public readonly List<Key> Keys = new List<Key>();
        public TouchControl Arranging { get; private set; }
        /// <summary>The order of the camera choices: inside the car first, then round it.</summary>
        public static readonly CameraView[] ViewOrder = { CameraView.Cockpit, CameraView.DriverCabin, CameraView.FrontBumper, CameraView.RearChase, CameraView.FarChase, CameraView.Left, CameraView.Right, CameraView.Overhead };

        // ---- what happened in the last step, for the game to act on
        public bool OptionsChanged, MenuPressed, RefuelPressed; public CameraView? ViewChosen;
        /// <summary>The player has steered and has pressed the gas at least once: the first-time words can go.</summary>
        public bool Learned { get; private set; }
        float _steerUsed, _gasUsed;

        TouchScreenSize _screen; float _topRight, _topDown; bool _built;
        const int Max = 10; readonly int[] _id = new int[Max], _own = new int[Max]; readonly TouchKey[] _key = new TouchKey[Max]; readonly float[] _x = new float[Max], _y = new float[Max], _moved = new float[Max]; readonly bool[] _seen = new bool[Max]; int _n;
        readonly TouchFinger[] _drive = new TouchFinger[Max]; float _tapAge = 9f, _tapX, _tapY, _pinch = -1f, _arrFromX, _arrFromY; (float dx, float dy) _arrStart;
        const int OwnDrive = 0, OwnPanel = 1, OwnCamera = 2, OwnNothing = 3;

        public void Learn() { Learned = true; }
        public void SetOptions(TouchOptions o) { Options = o; Rebuild(); }

        /// <summary>Tell the deck the screen it is on; it only rebuilds when something changed. True when it did.</summary>
        public bool SetScreen(TouchScreenSize s, float topRightTaken, float topRightDown = 0f)
        {
            if (_built && _screen.Same(s) && Math.Abs(topRightTaken - _topRight) < 0.5f && Math.Abs(topRightDown - _topDown) < 0.5f) return false; _screen = s; _topRight = topRightTaken; _topDown = topRightDown; _built = true; Rebuild(); return true;
        }
        void Rebuild() { if (!_built) return; Drive.SetLayout(TouchLayout.Build(_screen, Options, _topRight, _topDown), Options); if (Panel != TouchPanel.None) Open(Panel, true); }
        public void Release() { _n = 0; _pinch = -1f; Orbit.Held = false; Drive.Release(); }
        public void ClosePanel() { if (Panel != TouchPanel.None) Open(TouchPanel.None); }

        // ================================================================================================ panels
        public void Open(TouchPanel p, bool again = false)
        {
            Panel = p; if (!again) PanelAge = 0f; Keys.Clear(); Arranging = TouchControl.None; if (!again) Release(); if (Layout == null || p == TouchPanel.None) return;
            float k = Math.Min(Layout.Scale * 100f / Options.Size, 1.25f), W = _screen.W, H = _screen.H, safeL = Math.Max(8f, _screen.InsetLeft), safeR = Math.Max(8f, _screen.InsetRight), mid = (safeL + W - safeR) * 0.5f, wide = W - safeL - safeR;
            if (p == TouchPanel.Views)
            {
                float gap = 4f * k, pad = 8f * k, room = _topRight > 0f ? W - _topRight - 8f * k - safeL : wide, tw = Math.Min(62f * k, (room - pad * 2f - gap * 8f) / 8f), th = 64f * k, sw = tw * 8f + gap * 8f + pad * 2f, sh = th + pad * 2f; float top = Layout[TouchControl.Camera].Bottom - 8f * k; Sheet = TouchRect.At(Math.Min(mid - sw * 0.5f, safeL + room - sw), top - sh, sw, sh);      // beside the map card, never on it
                float x = Sheet.Left + pad; for (int i = 0; i < ViewOrder.Length; i++) { Keys.Add(new Key { Id = TouchKey.View0 + (int)ViewOrder[i], R = TouchRect.At(x, Sheet.Bottom + pad, tw, th) }); x += tw + (i == 2 ? gap * 2f : gap); }      // a wider gap parts inside from outside
                Keys.Add(new Key { Id = TouchKey.ViewReset, R = new TouchRect(Sheet.X, Sheet.Bottom - 22f * k, 168f * k, 32f * k) });
            }
            else if (p == TouchPanel.Setup)
            {
                float sw = Math.Min(580f * k, wide), sh = Math.Min(322f * k, H - Math.Max(8f, _screen.InsetTop) - Math.Max(8f, _screen.InsetBottom)), pad = 20f * k; Sheet = new TouchRect(mid, H * 0.5f, sw, sh); float l = Sheet.Left + pad, inner = sw - pad * 2f, y = Sheet.Top;
                Keys.Add(new Key { Id = TouchKey.Close, R = TouchRect.At(Sheet.Right - pad - 36f * k + 6f * k, y - 14f * k - 36f * k, 36f * k, 36f * k) });
                float gap = 10f * k, cw = (inner - gap * 3f) / 4f, ch = Math.Min(92f * k, sh * 0.30f), cy = y - 58f * k - ch; for (int i = 0; i < 4; i++) Keys.Add(new Key { Id = TouchKey.StyleSlide + i, R = TouchRect.At(l + i * (cw + gap), cy, cw, ch) });
                float sgap = 22f * k, slw = (inner - sgap * 2f) / 3f, sy = cy - 64f * k; for (int i = 0; i < 3; i++) Keys.Add(new Key { Id = TouchKey.Sensitivity + i, R = TouchRect.At(l + i * (slw + sgap), sy, slw, 30f * k) });
                float by = Sheet.Bottom + 18f * k, bh = 42f * k, seg = 74f * k; Keys.Add(new Key { Id = TouchKey.PedalsLeft, R = TouchRect.At(l, by, seg, bh) }); Keys.Add(new Key { Id = TouchKey.PedalsRight, R = TouchRect.At(l + seg, by, seg, bh) });
                float rw = 96f * k, aw = 168f * k; Keys.Add(new Key { Id = TouchKey.Reset, R = TouchRect.At(Sheet.Right - pad - rw, by, rw, bh) }); Keys.Add(new Key { Id = TouchKey.Arrange, R = TouchRect.At(Sheet.Right - pad - rw - gap - aw, by, aw, bh) });
            }
            else
            {
                float sw = Math.Min(430f * k, wide), sh = 54f * k; Sheet = new TouchRect(mid, H * 0.62f, sw, sh); float bh = 40f * k; Keys.Add(new Key { Id = TouchKey.Done, R = TouchRect.At(Sheet.Right - 7f * k - 76f * k, Sheet.Y - bh * 0.5f, 76f * k, bh) }); Keys.Add(new Key { Id = TouchKey.Reset, R = TouchRect.At(Sheet.Right - 14f * k - 76f * k - 76f * k, Sheet.Y - bh * 0.5f, 76f * k, bh) });
            }
        }

        TouchKey KeyAt(float x, float y) { foreach (var q in Keys) if (q.R.Contains(x, y, 4f)) return q.Id; return TouchKey.None; }
        TouchRect RectOf(TouchKey id) { foreach (var q in Keys) if (q.Id == id) return q.R; return default; }
        void Changed(TouchOptions o) { Options = o; OptionsChanged = true; Rebuild(); }

        void Press(TouchKey id, CameraView now)
        {
            if (id >= TouchKey.View0) { ViewChosen = (CameraView)(id - TouchKey.View0); return; }
            var o = Options.Clone();
            switch (id)
            {
                case TouchKey.Close: Open(TouchPanel.None); break;
                case TouchKey.StyleSlide: case TouchKey.StyleWheel: case TouchKey.StyleArrows: case TouchKey.StyleTilt: o.Style = (SteerStyle)(id - TouchKey.StyleSlide); if (o.Style != Options.Style) { o.Moved.Remove(TouchControl.Steer); Changed(o); } break;
                case TouchKey.PedalsLeft: case TouchKey.PedalsRight: o.Swapped = id == TouchKey.PedalsLeft; if (o.Swapped != Options.Swapped) { o.Moved.Clear(); Changed(o); } break;
                case TouchKey.Arrange: Open(TouchPanel.Arrange); break;
                case TouchKey.Done: Open(TouchPanel.None); break;
                case TouchKey.Reset: if (Panel == TouchPanel.Arrange) { o.Moved.Clear(); Changed(o); } else Changed(new TouchOptions()); break;
                case TouchKey.ViewReset: Orbit.Reset(now); break;
            }
        }

        void Slide(TouchKey id, float x)
        {
            var r = RectOf(id); float f = Math.Max(0f, Math.Min(1f, (x - r.Left) / Math.Max(1f, r.W))); int was, now; var o = Options.Clone();
            if (id == TouchKey.Sensitivity) { was = Options.Sensitivity; now = o.Sensitivity = Snap(f * 100f); } else if (id == TouchKey.Size) { was = Options.Size; now = o.Size = Snap(TouchOptions.MinSize + f * (TouchOptions.MaxSize - TouchOptions.MinSize)); }
            else { was = Options.Strength; now = o.Strength = Snap(TouchOptions.MinStrength + f * (100 - TouchOptions.MinStrength)); }
            if (now != was) Changed(o);
        }
        static int Snap(float v) => (int)Math.Round(v / 5f) * 5;
        static bool IsSlider(TouchKey k) => k == TouchKey.Sensitivity || k == TouchKey.Size || k == TouchKey.Strength;

        // ================================================================================================ each frame
        /// <param name="view">The camera view of this moment (its configuration, for what may be turned and how far); null when there is none.</param>
        public TouchDrive Step(TouchFinger[] fingers, int count, float dt, TouchVehicle v, CameraViewConfig view, float tiltDegrees = 0f)
        {
            OptionsChanged = MenuPressed = RefuelPressed = false; ViewChosen = null; PanelAge += dt; _tapAge += dt; int nd = 0; Array.Clear(_seen, 0, Max); if (Layout == null) return default;
            for (int f = 0; f < count; f++)
            {
                var t = fingers[f]; int i = Find(t.Id);
                if (i < 0)
                {
                    if (!t.Began || _n >= Max) continue; i = _n++; _id[i] = t.Id; _x[i] = t.X; _y[i] = t.Y; _moved[i] = 0f; _key[i] = TouchKey.None; _own[i] = Owner(t, v, i, view != null ? view.View : CameraViews.Default); if (i >= _n) continue;
                }
                _seen[i] = !t.Ended; float dx = t.X - _x[i], dy = t.Y - _y[i]; _moved[i] += Math.Abs(dx) + Math.Abs(dy);
                if (_own[i] == OwnDrive) { if (nd < Max) _drive[nd++] = t; }
                else if (_own[i] == OwnPanel) { if (IsSlider(_key[i])) Slide(_key[i], t.X); else if (Panel == TouchPanel.Arrange && Arranging != TouchControl.None) MoveControl(t.X - _arrFromX, t.Y - _arrFromY); }
                else if (_own[i] == OwnCamera && view != null && !Pinching() && _moved[i] > 7f) Orbit.Turn(view, dx * 0.38f, dy * 0.30f);
                if (t.Ended && _own[i] == OwnCamera && _moved[i] < 12f && view != null) { if (_tapAge < 0.35f && Math.Abs(t.X - _tapX) + Math.Abs(t.Y - _tapY) < 60f) { Orbit.Reset(view.View); _tapAge = 9f; } else { _tapAge = 0f; _tapX = t.X; _tapY = t.Y; } }
                _x[i] = t.X; _y[i] = t.Y;
            }
            Pinch(view);
            for (int i = _n - 1; i >= 0; i--) if (!_seen[i]) { if (_own[i] == OwnPanel) Arranging = TouchControl.None; _n--; _id[i] = _id[_n]; _own[i] = _own[_n]; _key[i] = _key[_n]; _x[i] = _x[_n]; _y[i] = _y[_n]; _moved[i] = _moved[_n]; _seen[i] = _seen[_n]; }
            Orbit.Held = false; for (int i = 0; i < _n; i++) if (_own[i] == OwnCamera) Orbit.Held = true; if (view != null) Orbit.Relax(view, dt);

            bool modal = Panel == TouchPanel.Setup || Panel == TouchPanel.Arrange; var d = Drive.Step(_drive, modal ? 0 : nd, dt, v, modal ? 0f : tiltDegrees);
            if (modal) { d = default; TouchGearbox.Apply(Drive.Reverse, 0f, 0.55f, v.ForwardSpeed, v.Gear, ref d); return d; }      // hands are off the wheel: the vehicle brakes gently and stands
            if (d.SetupPressed) Open(TouchPanel.Setup); else if (d.CameraPressed) Open(Panel == TouchPanel.Views ? TouchPanel.None : TouchPanel.Views); if (d.MenuPressed) { MenuPressed = true; ClosePanel(); } RefuelPressed = d.RefuelPressed;
            if (Math.Abs(d.Steer) > 0.2f) _steerUsed += dt; if (Drive.Gas > 0.5f) _gasUsed += dt; if (_steerUsed > 1.2f && _gasUsed > 2.5f) Learned = true;
            return d;
        }

        int Owner(TouchFinger t, TouchVehicle v, int slot, CameraView now)
        {
            if (t.Covered) return OwnNothing;
            if (Panel != TouchPanel.None)
            {
                var k = KeyAt(t.X, t.Y);
                if (k != TouchKey.None)
                {
                    _key[slot] = k; int before = _n; Press(k, now); if (IsSlider(k)) Slide(k, t.X);
                    if (_n != before) { _n = 1; _id[0] = t.Id; _x[0] = t.X; _y[0] = t.Y; _key[0] = TouchKey.None; _own[0] = OwnNothing; }       // the panel changed and let every finger go; this one stays without a job
                    return OwnPanel;
                }
                if (Panel == TouchPanel.Arrange)
                {
                    var c = Layout.Hit(t.X, t.Y, false); if (c == TouchControl.Steer && !Layout[TouchControl.Steer].Contains(t.X, t.Y, 8f)) c = TouchControl.None; if (c == TouchControl.None && Layout.Has(TouchControl.Steer) && Layout[TouchControl.Steer].Contains(t.X, t.Y, 8f)) c = TouchControl.Steer; c = Leader(c);
                    if (c != TouchControl.None && Arranging == TouchControl.None) { Arranging = c; _arrFromX = t.X; _arrFromY = t.Y; _arrStart = Options.Moved.TryGetValue(c, out var m) ? m : (0f, 0f); } return OwnPanel;
                }
                if (Panel == TouchPanel.Setup) { if (!Sheet.Contains(t.X, t.Y, 4f)) { Open(TouchPanel.None); _n = 1; _id[0] = t.Id; _x[0] = t.X; _y[0] = t.Y; _own[0] = OwnNothing; } return OwnNothing; }
                if (Sheet.Contains(t.X, t.Y)) return OwnNothing;
            }
            var hit = Layout.Hit(t.X, t.Y, v.AtPump); bool zone = hit == TouchControl.Steer && !Layout[TouchControl.Steer].Contains(t.X, t.Y, 8f * Layout.Scale);
            if (hit != TouchControl.None && !(zone && t.OnOther)) return OwnDrive; return t.OnOther ? OwnNothing : OwnCamera;
        }

        /// <summary>The control under whose name a family is stored.</summary>
        TouchControl Leader(TouchControl c)
        {
            switch (c)
            {
                case TouchControl.GearReverse: return TouchControl.GearDrive; case TouchControl.IndicatorLeft: case TouchControl.IndicatorRight: return TouchControl.Hazard; case TouchControl.SteerLeft: case TouchControl.SteerRight: return TouchControl.Steer;
                case TouchControl.Horn when Options.Style == SteerStyle.Wheel: return TouchControl.Steer; case TouchControl.Menu: case TouchControl.Camera: case TouchControl.Setup: case TouchControl.Refuel: return TouchControl.None; default: return c;
            }
        }

        void MoveControl(float dx, float dy)
        {
            var o = Options.Clone(); float k = Layout.Scale; var lead = Arranging == TouchControl.Steer && Options.Style == SteerStyle.Arrows ? TouchControl.SteerLeft : Arranging; o.Moved.Remove(Arranging); var home = TouchLayout.Build(_screen, o, _topRight, _topDown)[lead];
            o.Moved[Arranging] = (_arrStart.dx + dx / k, _arrStart.dy + dy / k); var at = TouchLayout.Build(_screen, o, _topRight, _topDown); var r = at[lead]; o.Moved[Arranging] = ((r.X - home.X) / k, (r.Y - home.Y) / k);      // stored as where it really stands, so a drag past the edge leaves nothing over
            Options = o; OptionsChanged = true; Drive.SetLayout(at, o);
        }

        // ---------------------------------------------------------------- two fingers on the picture
        bool Pinching() { int n = 0; for (int i = 0; i < _n; i++) if (_own[i] == OwnCamera && _seen[i]) n++; return n >= 2; }
        void Pinch(CameraViewConfig view)
        {
            int a = -1, b = -1; for (int i = 0; i < _n; i++) if (_own[i] == OwnCamera && _seen[i]) { if (a < 0) a = i; else if (b < 0) b = i; }
            if (b < 0 || view == null) { _pinch = -1f; return; } float dx = _x[a] - _x[b], dy = _y[a] - _y[b], d = Math.Max(20f, (float)Math.Sqrt(dx * dx + dy * dy)); if (_pinch > 0f && d != _pinch) Orbit.Pinch(view, d / _pinch); _pinch = d;
        }

        int Find(int id) { for (int i = 0; i < _n; i++) if (_id[i] == id) return i; return -1; }
    }
}
