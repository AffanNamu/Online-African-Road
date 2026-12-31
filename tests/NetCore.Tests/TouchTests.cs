using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;

namespace NetCore.Tests
{
    /// <summary>The touch controls without Unity: where they stand on every kind of screen, what fingers do, that the vehicle gets what the driver meant, and that drawing them costs next to nothing.</summary>
    public class TouchTests
    {
        static readonly (string name, TouchScreenSize s)[] Screens =
        {
            ("small iPhone", new TouchScreenSize(667, 375)), ("iPhone with notch", new TouchScreenSize(844, 390, 47, 47, 0, 21)), ("large iPhone", new TouchScreenSize(956, 440, 62, 62, 0, 21)), ("small Android", new TouchScreenSize(640, 360)),
            ("Android 20:9", new TouchScreenSize(800, 360, 28, 0)), ("Android camera right", new TouchScreenSize(915, 412, 0, 32)), ("phone browser with its bar", new TouchScreenSize(844, 340, 47, 47, 0, 21)), ("tablet", new TouchScreenSize(1180, 820, 0, 0, 24, 20)), ("old tablet", new TouchScreenSize(1024, 768)),
        };
        static readonly SteerStyle[] Styles = (SteerStyle[])Enum.GetValues(typeof(SteerStyle));
        static IEnumerable<TouchControl> On(TouchLayout l) => ((TouchControl[])Enum.GetValues(typeof(TouchControl))).Where(c => c != TouchControl.None && l.Has(c));
        static float Unit(TouchScreenSize s) => (float)Math.Sqrt(s.W / 1920f * (s.H / 1080f));
        static float Map(TouchScreenSize s) => (28f + 540f * 0.86f) * Unit(s) + s.InsetRight;      // the card of the car's map on a phone (Hud.CardCorner)
        static float Down(TouchScreenSize s) => (28f + 337.5f * 0.86f) * Unit(s) + s.InsetTop;
        static TouchVehicle Still => new TouchVehicle { Gear = 1 };
        static CameraViewConfig View(CameraView v = CameraView.RearChase) => CameraProfiles.Build("car", 1f, 1f, true)[v];
        static TouchDeck Deck(TouchOptions o = null, TouchScreenSize? s = null) { var d = new TouchDeck(); d.SetOptions(o ?? new TouchOptions()); var z = s ?? Screens[1].s; d.SetScreen(z, Map(z), Down(z)); return d; }
        static TouchFinger F(int id, float x, float y, bool began = false, bool ended = false) => new TouchFinger { Id = id, X = x, Y = y, Began = began, Ended = ended };
        static TouchFinger F(int id, TouchRect r, bool began = false, bool ended = false) => F(id, r.X, r.Y, began, ended);
        static TouchDrive Hold(TouchDeck d, int frames, TouchVehicle v, params TouchFinger[] f) { TouchDrive o = default; for (int i = 0; i < frames; i++) { var g = f.ToArray(); if (i > 0) for (int k = 0; k < g.Length; k++) g[k].Began = false; o = d.Step(g, g.Length, 1f / 60f, v, View()); } return o; }

        /// <summary>The list of a warehouse can be read and tapped on every phone, and the line that names the nearest one covers no control.</summary>
        [Fact]
        public void TheListOfAWarehouseFitsAPhone()
        {
            foreach (var (name, s) in Screens) foreach (var style in Styles) foreach (var swapped in new[] { false, true }) foreach (int size in new[] { TouchOptions.MinSize, 100, TouchOptions.MaxSize })
            {
                var l = Deck(new TouchOptions { Style = style, Swapped = swapped, Size = size }, s).Layout; var (row, card) = WarehousePanel.Place(l); float k = card.H / WarehousePanel.CardH; string at = $"{name} {style} swapped={swapped} {size}: row {row.Left:0},{row.Bottom:0},{row.W:0},{row.H:0} card {card.Left:0},{card.Bottom:0},{card.W:0},{card.H:0}";
                Assert.True(card.Left >= s.InsetLeft && card.Right <= s.W - s.InsetRight && card.Bottom >= s.InsetBottom && card.Top <= s.H - s.InsetTop, at); Assert.True(WarehousePanel.JobH * k >= 44f && WarehousePanel.TakeH * k >= 44f, at);
                Assert.True(row.H >= 44f && row.Left >= s.InsetLeft && row.Right <= s.W - s.InsetRight && row.Top <= s.H - s.InsetTop, at); foreach (var c in On(l)) if (c != TouchControl.Refuel) Assert.False(l[c].Overlaps(row), at + " over " + c + $" {l[c].Left:0},{l[c].Bottom:0},{l[c].W:0},{l[c].H:0}");
            }
        }

        /// <summary>The words and the button to connect a body (docs/LONG_TRUCKS.md) stand clear of every control, on every phone, for every steering, hand and size.</summary>
        [Fact]
        public void TheButtonToConnectABodyIsClearOfTheControls()
        {
            foreach (var (name, s) in Screens) foreach (var style in Styles) foreach (var swapped in new[] { false, true }) foreach (int size in new[] { TouchOptions.MinSize, 100, TouchOptions.MaxSize })
            {
                var d = Deck(new TouchOptions { Style = style, Swapped = swapped, Size = size }, s); var l = d.Layout; var (words, button) = HitchPanel.Place(l); string at = $"{name} {style} swapped={swapped} {size}: words {words.X:0},{words.Y:0},{words.W:0},{words.H:0} button {button.X:0},{button.Y:0},{button.W:0},{button.H:0}";
                Assert.True(button.H >= 44f && button.W >= 88f, "too small for a finger: " + at); Assert.True(words.W >= 150f, "no room for the words: " + at); Assert.False(Over(words, button), at);
                Assert.True(words.Bottom >= 188f * Unit(s), "on the speed: " + at); Assert.True(button.Top < s.H - 60f && button.Left > s.InsetLeft && button.Right < s.W - s.InsetRight, at);
                foreach (var c in On(l)) if (c != TouchControl.Refuel) { Assert.False(Over(button, l[c]), $"the button lies on {c}: {at}"); Assert.False(Over(words, l[c]), $"the words lie on {c} {l[c].X:0},{l[c].Y:0},{l[c].W:0},{l[c].H:0}: {at}"); }
            }
        }
        static bool Over(TouchRect a, TouchRect b) => a.Left < b.Right && b.Left < a.Right && a.Bottom < b.Top && b.Bottom < a.Top;

        [Fact]
        public void NothingOverlapsAndEverythingIsOnTheScreen()
        {
            foreach (var (name, s) in Screens) foreach (var style in Styles) foreach (bool swapped in new[] { false, true }) foreach (int size in new[] { 80, 100, 115, 130 })
            {
                var l = TouchLayout.Build(s, new TouchOptions { Style = style, Swapped = swapped, Size = size }, Map(s), Down(s)); string at = $"{name} {style} swapped={swapped} size={size}"; var all = On(l).Where(c => c != TouchControl.Refuel).ToList();
                foreach (var c in all) { var r = l[c]; Assert.True(r.Left >= 0 && r.Right <= s.W && r.Bottom >= s.InsetBottom && r.Top <= s.H - s.InsetTop, $"{at}: {c} leaves the screen"); }
                for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++) { var a = all[i]; var b = all[j]; if (style == SteerStyle.Wheel && (a == TouchControl.Steer && b == TouchControl.Horn || a == TouchControl.Horn && b == TouchControl.Steer)) continue; Assert.False(l[a].Overlaps(l[b], -0.5f), $"{at}: {a} and {b} overlap"); }
                Assert.True(l[TouchControl.Camera].Right <= s.W - Map(s), at + ": the small buttons stand on the map"); foreach (var c in all) Assert.True(l[c].Right <= s.W - Map(s) + 0.5f || l[c].Top <= s.H - Down(s) + 0.5f, $"{at}: {c} stands on the map");
            }
        }

        [Fact]
        public void ButtonsAreLargeEnoughForAThumb()
        {   // 44 points is Apple's rule for a target; the 42 high ones catch 5 more all round
            foreach (var (name, s) in Screens) { var l = TouchLayout.Build(s, new TouchOptions(), Map(s), Down(s)); foreach (var c in On(l)) { float w = l[c].W + 10f * l.Scale, h = l[c].H + 10f * l.Scale; Assert.True(w >= 44f && h >= 44f, $"{name}: {c} is {w:0} x {h:0}"); } Assert.True(l[TouchControl.Gas].H >= 100f, name); }
        }

        [Fact]
        public void WhatStandsHalfWayUpTheSideIsClearOfTheNotch()
        {
            var s = Screens[1].s; foreach (bool swapped in new[] { false, true }) { var l = TouchLayout.Build(s, new TouchOptions { Swapped = swapped }, Map(s), Down(s)); foreach (var c in new[] { TouchControl.GearDrive, TouchControl.GearReverse, TouchControl.Handbrake, TouchControl.Horn, TouchControl.IndicatorLeft, TouchControl.IndicatorRight }) Assert.True(l[c].Left >= 47f && l[c].Right <= s.W - 47f, c.ToString()); }
        }

        [Fact]
        public void LeftStaysLeftWhenThePedalsChangeSides()
        {
            var s = Screens[1].s; foreach (bool swapped in new[] { false, true }) { var l = TouchLayout.Build(s, new TouchOptions { Swapped = swapped, Style = SteerStyle.Arrows }, Map(s), Down(s)); Assert.True(l[TouchControl.IndicatorLeft].X < l[TouchControl.IndicatorRight].X); Assert.True(l[TouchControl.SteerLeft].X < l[TouchControl.SteerRight].X); Assert.True(l[TouchControl.GearReverse].X < l[TouchControl.GearDrive].X); Assert.Equal(swapped, l[TouchControl.Gas].X < s.W / 2); }
        }

        // ---------------------------------------------------------------- driving
        [Fact]
        public void BothThumbsWorkAtTheSameTime()
        {
            var d = Deck(); var st = d.Layout[TouchControl.Steer]; var o = Hold(d, 40, Still, F(1, st.X + 40f, st.Y, true), F(2, d.Layout[TouchControl.Gas], true)); Assert.True(o.Steer > 0.2f && o.Steer < 0.9f, o.Steer.ToString()); Assert.True(o.Throttle > 0.8f); Assert.Equal(0f, o.Brake);
            o = Hold(d, 60, Still); Assert.Equal(0f, o.Steer); Assert.Equal(0f, o.Throttle);
        }

        [Fact]
        public void TheTrackComesToTheThumbWhereverItLands()
        {
            var d = Deck(); var o = Hold(d, 20, Still, F(1, 250f, 150f, true)); Assert.Equal(0f, o.Steer); Assert.Equal(250f, d.Drive.SlideX, 1);      // landing never jerks the wheel
            o = Hold(d, 30, Still, F(1, 250f - 90f, 150f)); Assert.True(o.Steer < -0.95f, o.Steer.ToString()); o = Hold(d, 30, Still, F(1, 250f - 40f, 150f)); Assert.True(o.Steer > -0.5f, "turning back answers at once: " + o.Steer);
        }

        [Fact]
        public void TheWheelTurnsWithTheFingerAndComesBack()
        {
            var d = Deck(new TouchOptions { Style = SteerStyle.Wheel }); var w = d.Layout[TouchControl.Steer]; for (int i = 0; i <= 30; i++) { double a = i * 3.0 * Math.PI / 180.0; var f = new[] { F(1, w.X + 60f * (float)Math.Sin(a), w.Y + 60f * (float)Math.Cos(a), i == 0) }; d.Step(f, 1, 1f / 60f, Still, View()); }
            Assert.Equal(90f, d.Drive.WheelAngle, 0); Assert.InRange(d.Drive.Steer, 0.25f, 0.45f); Hold(d, 60, Still); Assert.Equal(0f, d.Drive.WheelAngle); Assert.Equal(0f, d.Drive.Steer);
        }

        /// <summary>The owner's wish of 2026-12-26: a real wheel, the finger going round on the screen. Round and round for a calm player, on the drawn wheel and on the car's own in the inside view.</summary>
        [Fact]
        public void TheWheelGoesRoundLikeARealOne()
        {
            var d = Deck(new TouchOptions { Style = SteerStyle.Wheel, Sensitivity = 0 }); var w = d.Layout[TouchControl.Steer]; void turn(TouchRect r, float from, float to, float size) { for (int i = 0; i <= 80; i++) { double a = (from + (to - from) * i / 80.0) * Math.PI / 180.0; d.Step(new[] { F(1, r.X + r.W * size * (float)Math.Sin(a), r.Y + r.H * size * (float)Math.Cos(a), i == 0) }, 1, 1f / 60f, Still, View()); } }
            turn(w, 0f, 370f, 0.4f); Assert.Equal(370f, d.Drive.WheelAngle, 0); Assert.True(d.Drive.Steer > 0.9f); turn(w, 0f, 90f, 0.4f); Assert.Equal(380f, d.Drive.WheelAngle, 0); Hold(d, 60, Still); Assert.Equal(0f, d.Drive.WheelAngle);
            Assert.InRange(TouchModel.WheelLock(100), 60f, 120f); Assert.InRange(TouchModel.WheelLock(50), 180f, 270f);
            // across the hub: no jump
            d.Step(new[] { F(1, w.X - 50f, w.Y, true) }, 1, 0.02f, Still, View()); for (int i = 1; i <= 50; i++) d.Step(new[] { F(1, w.X - 50f + 2f * i, w.Y + 1f) }, 1, 0.02f, Still, View()); Assert.InRange(d.Drive.WheelAngle, -25f, 25f); Hold(d, 60, Still);
            // the car's own wheel
            var cabin = new TouchRect(422f, 20f, 230f, 170f); d.Step(new[] { F(1, 422f, 95f, true) }, 1, 0.02f, Still, View()); Assert.False(d.Drive.Steering); Hold(d, 3, Still); d.Layout.CabinWheel = cabin; turn(cabin, 0f, 120f, 0.45f); Assert.Equal(120f, d.Drive.WheelAngle, 0); Assert.True(d.Drive.Steer > 0.2f);
        }

        [Fact]
        public void ArrowsAndTiltSteerBothWays()
        {
            var d = Deck(new TouchOptions { Style = SteerStyle.Arrows }); Assert.True(Hold(d, 60, Still, F(1, d.Layout[TouchControl.SteerLeft], true)).Steer < -0.9f); Assert.True(Hold(d, 60, Still, F(1, d.Layout[TouchControl.SteerRight])).Steer > 0.9f);      // the thumb slid over without being lifted
            var t = Deck(new TouchOptions { Style = SteerStyle.Tilt }); TouchDrive o = default; for (int i = 0; i < 60; i++) o = t.Step(new TouchFinger[0], 0, 1f / 60f, Still, View(), 30f); Assert.True(o.Steer > 0.9f); for (int i = 0; i < 60; i++) o = t.Step(new TouchFinger[0], 0, 1f / 60f, Still, View(), 1f); Assert.Equal(0f, o.Steer);
        }

        [Fact]
        public void AHighTouchPressesHarderAndTheThumbCanSlideToTheBrake()
        {
            var d = Deck(); var g = d.Layout[TouchControl.Gas]; var b = d.Layout[TouchControl.Brake]; var go = new TouchVehicle { Gear = 2, ForwardSpeed = 10f }; float low = Hold(d, 30, go, F(1, g.X, g.Bottom + 4f, true)).Throttle, high = Hold(d, 30, go, F(1, g.X, g.Top - 4f)).Throttle; Assert.True(low < 0.45f && high > 0.99f, $"{low} {high}");
            Assert.True(Hold(d, 30, go, F(1, g.X, g.Top + 60f)).Throttle > 0.99f, "off the top still holds it"); var o = Hold(d, 30, go, F(1, b)); Assert.Equal(0f, o.Throttle); Assert.True(o.Brake > 0.5f);
        }

        [Fact]
        public void AQuickTapWithinOneFrameCounts()
        {
            var d = Deck(); var lamp = d.Layout[TouchControl.Lights]; TouchDrive tap(TouchVehicle v, int id) => d.Step(new[] { F(id, lamp, true, true) }, 1, 0.05f, v, View());
            Assert.True(tap(Still, 1).LightsPressed); var on = Still; on.Lights = true; Assert.True(tap(on, 2).HighBeamPressed); on.HighBeam = true; Assert.True(tap(on, 3).LightsPressed); Assert.False(d.Step(new TouchFinger[0], 0, 0.05f, on, View()).LightsPressed);
        }

        [Fact]
        public void AFingerThatWasDownBeforeDoesNothing() { var d = Deck(); Assert.Equal(0f, Hold(d, 20, Still, F(7, d.Layout[TouchControl.Gas])).Throttle); }

        [Fact]
        public void ATouchOnAnotherButtonOfTheGameNeverSteers() { var d = Deck(); var f = F(1, 220f, 200f, true); f.OnOther = true; Hold(d, 3, Still, f); Assert.False(d.Drive.Steering); }

        [Fact]
        public void AFingerOnAPanelAboveTheControlsPressesNothingBeneath()
        {
            foreach (var c in new[] { TouchControl.Setup, TouchControl.Menu, TouchControl.Camera, TouchControl.Gas, TouchControl.GearReverse })
            {
                var d = Deck(); var at = d.Layout[c]; var f = F(1, at, true); f.OnOther = f.Covered = true; var r = d.Step(new[] { f }, 1, 0.05f, Still, View()); Assert.Equal(TouchPanel.None, d.Panel); Assert.False(d.MenuPressed || r.MenuPressed || d.Drive.Reverse); f.Began = false; Assert.Equal(0f, Hold(d, 10, Still, f).Throttle);
                f.Began = true; f.Id = 2; f.Covered = false; d.Step(new[] { f }, 1, 0.05f, Still, View()); if (c == TouchControl.Setup) Assert.Equal(TouchPanel.Setup, d.Panel); if (c == TouchControl.GearReverse) Assert.True(d.Drive.Reverse);
            }
        }

        // ---------------------------------------------------------------- the lever, against the rules of VehicleController.FixedUpdate
        sealed class Car
        {
            public float V; public int Gear = 1;
            public void Step(TouchDrive s, float dt)
            {
                float throttle = s.Throttle, brake = s.Brake; if (Gear == -1) { if (s.Throttle > 0.1f && V > -0.5f && s.Brake < 0.1f) Gear = 1; else { throttle = s.Brake; brake = s.Throttle; } } else if (s.Brake > 0.1f && s.Throttle < 0.1f && V < 0.5f) Gear = -1;
                V += throttle * 4f * (Gear == -1 ? -1f : 1f) * dt; float stop = (brake * 8f + (s.Handbrake ? 9f : 0f) + 0.3f) * dt; V = Math.Abs(V) <= stop ? 0f : V - Math.Sign(V) * stop;
            }
        }
        static void Run(Car c, bool reverse, float gas, float brake, float secs) { for (float t = 0; t < secs; t += 0.02f) { var d = new TouchDrive(); TouchGearbox.Apply(reverse, gas, brake, c.V, c.Gear, ref d); c.Step(d, 0.02f); } }

        [Fact]
        public void InDTheBrakeStopsAndHoldsAndNeverReverses() { var c = new Car(); Run(c, false, 1f, 0f, 3f); Assert.True(c.V > 5f); Run(c, false, 0f, 1f, 8f); Assert.Equal(0f, c.V); Assert.Equal(1, c.Gear); Run(c, false, 0f, 0.4f, 4f); Assert.Equal(1, c.Gear); }
        [Fact]
        public void InRTheGasGoesBackAndTheBrakeStops() { var c = new Car(); Run(c, true, 1f, 0f, 3f); Assert.True(c.V < -5f, c.V.ToString()); Run(c, true, 0f, 1f, 6f); Assert.Equal(0f, c.V); Run(c, true, 0f, 1f, 3f); Assert.True(c.V == 0f); Run(c, false, 1f, 0f, 2f); Assert.True(c.V > 2f, "D goes forward again: " + c.V); }
        [Fact]
        public void TheLeverDoesNotMoveAtSpeed()
        {
            var d = Deck(); var r = d.Layout[TouchControl.GearReverse]; Hold(d, 2, new TouchVehicle { Gear = 3, ForwardSpeed = 20f }, F(1, r, true)); Assert.False(d.Drive.Reverse); Assert.True(d.Drive.LeverRefused < 1f); Hold(d, 1, Still); Hold(d, 2, Still, F(2, r, true)); Assert.True(d.Drive.Reverse);
        }

        // ---------------------------------------------------------------- camera
        [Fact]
        public void AnUntouchedCameraIsExactlyTheOldOne() { var o = new CameraOrbit(); foreach (CameraView v in Enum.GetValues(typeof(CameraView))) { var c = View(v); float x = c.X, y = c.Y, z = c.Z; o.Apply(c, ref x, ref y, ref z); Assert.Equal((c.X, c.Y, c.Z), (x, y, z)); } }

        [Fact]
        public void TheCameraGoesRoundTheCarAndNeverUnderTheRoad()
        {
            var c = View(); var o = new CameraOrbit(); for (int i = 0; i < 18; i++) o.Turn(c, 10f, 0f); float x = c.X, y = c.Y, z = c.Z; o.Apply(c, ref x, ref y, ref z); Assert.True(z > 4f, "in front of the car: " + z); Assert.Equal(c.Y, y, 2);
            foreach (float up in new[] { 400f, -400f }) { o.Turn(c, 0f, up); x = c.X; y = c.Y; z = c.Z; o.Apply(c, ref x, ref y, ref z); Assert.True(y >= c.LookY, $"height {y}"); } o.Pinch(c, 0.001f); Assert.Equal(CameraOrbit.MaxDistance, o[c.View].Distance); o.Pinch(c, 1000f); x = c.X; y = c.Y; z = c.Z; o.Apply(c, ref x, ref y, ref z); Assert.True(Math.Sqrt(x * x + (y - c.LookY) * (y - c.LookY) + (z - c.LookZ) * (z - c.LookZ)) > 4.1, "stays out of the car");
        }

        [Fact]
        public void LookingAboutInsideComesBackToTheRoad() { var c = View(CameraView.Cockpit); var o = new CameraOrbit { Held = true }; o.Turn(c, -60f, 0f); o.Relax(c, 1f); Assert.Equal(60f, o[c.View].Yaw); o.Held = false; for (int i = 0; i < 240; i++) o.Relax(c, 1f / 60f); Assert.True(o[c.View].Default); }

        [Fact]
        public void TheCameraPlaceIsKept()
        {
            var o = new CameraOrbit(); o.Turn(View(), 25f, -10f); o.Pinch(View(), 0.8f); o.Choose(CameraView.Left); var p = CameraOrbit.Parse(o.Serialize()); Assert.Equal(CameraView.Left, p.Remembered); Assert.Equal(25f, p[CameraView.RearChase].Yaw, 1); Assert.Equal(o[CameraView.RearChase].Distance, p[CameraView.RearChase].Distance, 2);
            foreach (var bad in new[] { "", "view=99", "view=x\n2=1,2", "2=NaN,0,1\n=3", "9=1,1,1", "2=1,1,900" }) { var q = CameraOrbit.Parse(bad); Assert.Null(q.Remembered); Assert.True(q[CameraView.RearChase].Default, bad); }
        }

        [Fact]
        public void OneFreeFingerTurnsTwoPinchTwoTapsPutItBack()
        {
            var d = Deck(); TouchDrive s(params TouchFinger[] f) => d.Step(f, f.Length, 1f / 60f, Still, View()); s(F(1, 450f, 200f, true)); for (int i = 1; i < 20; i++) s(F(1, 450f + i * 5f, 200f)); s(F(1, 545f, 200f, false, true)); Assert.True(d.Orbit[CameraView.RearChase].Yaw > 20f);
            s(F(2, 440f, 200f, true), F(3, 480f, 200f, true)); for (int i = 1; i < 10; i++) s(F(2, 440f - i * 4f, 200f), F(3, 480f + i * 4f, 200f)); Assert.True(d.Orbit[CameraView.RearChase].Distance < 0.95f); s();
            s(F(4, 450f, 200f, true)); s(F(4, 450f, 200f, false, true)); s(F(5, 452f, 201f, true)); s(F(5, 452f, 201f, false, true)); Assert.True(d.Orbit[CameraView.RearChase].Default);
        }

        // ---------------------------------------------------------------- panels
        [Fact]
        public void PanelsFitEveryScreen()
        {
            foreach (var (name, s) in Screens) foreach (var p in new[] { TouchPanel.Views, TouchPanel.Setup, TouchPanel.Arrange })
            {
                var d = Deck(null, s); d.Open(p); Assert.True(d.Sheet.Left >= 0 && d.Sheet.Right <= s.W && d.Sheet.Bottom >= 0 && d.Sheet.Top <= s.H, $"{name} {p}: the panel leaves the screen"); foreach (var a in d.Keys) { Assert.True(a.R.Left >= 0 && a.R.Right <= s.W && a.R.Bottom >= 0, $"{name} {p} {a.Id}"); foreach (var b in d.Keys) if (a.Id != b.Id) Assert.False(a.R.Overlaps(b.R, -0.5f), $"{name} {p}: {a.Id} and {b.Id} overlap"); }
            }
        }

        [Fact]
        public void TheCameraButtonOpensTheChoiceAndATileChooses()
        {
            var d = Deck(); Hold(d, 2, Still, F(1, d.Layout[TouchControl.Camera], true)); Assert.Equal(TouchPanel.Views, d.Panel); d.Step(new TouchFinger[0], 0, 0.02f, Still, View()); var tile = d.Keys.First(k => k.Id == TouchKey.View0 + (int)CameraView.Overhead); d.Step(new[] { F(2, tile.R, true) }, 1, 0.02f, Still, View()); Assert.Equal(CameraView.Overhead, d.ViewChosen);
            var o = Hold(d, 30, Still, F(3, d.Layout[TouchControl.Gas], true)); Assert.True(o.Throttle > 0.8f, "driving goes on while the choice is open");
        }

        [Fact]
        public void TheChoicesPanelStopsTheCarAndChangesTheStyle()
        {
            var d = Deck(); Hold(d, 2, Still, F(1, d.Layout[TouchControl.Setup], true)); Assert.Equal(TouchPanel.Setup, d.Panel); var o = d.Step(new TouchFinger[0], 0, 0.02f, new TouchVehicle { Gear = 3, ForwardSpeed = 12f }, View()); Assert.True(o.Brake > 0.3f && o.Throttle == 0f);
            var w = d.Keys.First(k => k.Id == TouchKey.StyleWheel).R; d.Step(new[] { F(2, w, true) }, 1, 0.02f, Still, View()); Assert.True(d.OptionsChanged); Assert.Equal(SteerStyle.Wheel, d.Options.Style); Assert.Equal(TouchPanel.Setup, d.Panel); d.Step(new TouchFinger[0], 0, 0.02f, Still, View());
            var sl = d.Keys.First(k => k.Id == TouchKey.Size).R; d.Step(new[] { F(3, sl.Right, sl.Y, true) }, 1, 0.02f, Still, View()); Assert.Equal(TouchOptions.MaxSize, d.Options.Size); d.Step(new[] { F(3, sl.Left, sl.Y) }, 1, 0.02f, Still, View()); Assert.Equal(TouchOptions.MinSize, d.Options.Size); d.Step(new TouchFinger[0], 0, 0.02f, Still, View());
            d.Step(new[] { F(4, d.Keys.First(k => k.Id == TouchKey.Reset).R, true) }, 1, 0.02f, Still, View()); Assert.Equal(new TouchOptions().Serialize(), d.Options.Serialize());
        }

        [Fact]
        public void AButtonCanBeMovedAndStaysOnTheScreen()
        {
            foreach (var style in Styles) foreach (var c in new[] { TouchControl.Gas, TouchControl.Handbrake, TouchControl.Hazard, style == SteerStyle.Arrows ? TouchControl.SteerRight : TouchControl.Steer })
            {
                var d = Deck(new TouchOptions { Style = style }); d.Open(TouchPanel.Arrange); var r = d.Layout[c]; float by = r.X > d.Layout.Screen.W / 2 ? -30f : 30f, gx = r.X + (style == SteerStyle.Wheel && c == TouchControl.Steer ? 50f : 0f); d.Step(new[] { F(1, gx, r.Y, true) }, 1, 0.02f, Still, View()); d.Step(new[] { F(1, gx + by, r.Y + 25f) }, 1, 0.02f, Still, View());
                Assert.Equal(r.X + by, d.Layout[c].X, 0); Assert.Equal(r.Y + 25f, d.Layout[c].Y, 0); d.Step(new[] { F(1, gx - 5000f, r.Y + 5000f) }, 1, 0.02f, Still, View()); var q = d.Layout[c]; Assert.True(q.Left >= 0 && q.Top <= d.Layout.Screen.H, $"{style} {c}"); var kept = q;
                d.Step(new TouchFinger[0], 0, 0.02f, Still, View()); var again = Deck(TouchOptions.Parse(d.Options.Serialize())); Assert.Equal(kept.X, again.Layout[c].X, 0); Assert.Equal(kept.Y, again.Layout[c].Y, 0);
            }
        }

        [Fact]
        public void ChoicesAreKeptAndADamagedTextStillWorks()
        {
            var o = new TouchOptions { Style = SteerStyle.Tilt, Swapped = true, Size = 120, Strength = 60, Sensitivity = 80 }; o.Moved[TouchControl.Horn] = (12.5f, -30f); Assert.Equal(o.Serialize(), TouchOptions.Parse(o.Serialize()).Serialize());
            foreach (var bad in new[] { null, "", "style=plane\nsize=9000\nstrength=-4\nsensitivity=x\nmove.Horn=a,b\nmove.Menu=5,5\n===", "move.Gas=1e30,5" }) { var p = TouchOptions.Parse(bad); Assert.InRange(p.Size, TouchOptions.MinSize, TouchOptions.MaxSize); Assert.InRange(p.Strength, TouchOptions.MinStrength, 100); Assert.Equal(SteerStyle.Slide, p.Style); Assert.Empty(p.Moved); }
        }

        /// <summary>The screens of three cabins as the driver's eye sees them (measured on pictures of the real game of 2026-12-25): the thumbs used to lie on them.</summary>
        [Fact]
        public void InsideTheCarTheThumbsLeaveTheCarsScreenFree()
        {
            var cabins = new[] { (0.43f, 0.955f, -0.40f, -0.10f), (0.436f, 1.03f, -0.426f, -0.04f), (0.35f, 0.75f, -0.42f, -0.10f) };
            foreach (var (x0, x1, y0, y1) in cabins)
            {
                var c = new[] { x0, y0, 1f, x1, y0, 1f, x0, y1, 1f, x1, y1, 1f };
                foreach (var s in new[] { new TouchScreenSize(844, 390, 47, 47, 0, 21), new TouchScreenSize(873, 393, 28, 0, 0, 0), new TouchScreenSize(932, 430, 59, 59, 0, 21) })
                {
                    var d = Deck(null, s); var (turn, wider) = d.Layout.HeadFor(c, 64f); Assert.InRange(turn, 0f, 7f); Assert.InRange(wider, 0f, 8f); Assert.True(d.Layout.Covered(d.Layout.OnScreen(c, 64f + wider, turn)) < 0.001f, $"{s.W}x{s.H} {x1}: turn {turn} wider {wider}");
                }
                var small = Deck(null, Screens[0].s); var (st, sw) = small.Layout.HeadFor(c, 64f); Assert.True(small.Layout.Covered(small.Layout.OnScreen(c, 64f + sw, st)) < 0.12f, $"small {x1}: {small.Layout.Covered(small.Layout.OnScreen(c, 64f + sw, st))} turn {st} wider {sw}");
            }
            var free = Deck(); Assert.Equal((0f, 0f), free.Layout.HeadFor(new[] { 0.1f, -0.3f, 1f, 0.4f, -0.1f, 1f }, 64f));      // a screen in the middle: the head stays straight
        }

        [Fact]
        public void TheCameraChoiceStandsBesideTheMap()
        {
            foreach (var (s, card, down) in new[] { (new TouchScreenSize(844, 390, 47, 47, 0, 21), 243f, 126f), (new TouchScreenSize(667, 375, 0, 0, 0, 0), 171f, 111f), (new TouchScreenSize(873, 393, 28, 0, 0, 0), 200f, 118f) })
            {
                var d = new TouchDeck(); d.SetScreen(s, card, down); d.Open(TouchPanel.Views); Assert.True(d.Sheet.Right <= s.W - card, $"{s.W}: {d.Sheet.Right}"); Assert.True(d.Sheet.Left >= s.InsetLeft); foreach (var q in d.Keys) if (q.Id != TouchKey.ViewReset) Assert.True(q.R.W >= 44f, $"{s.W}: a choice only {q.R.W} wide");
            }
        }

        // ---------------------------------------------------------------- drawing
        [Fact]
        public void DrawingIsOneTextureFewQuadsAndNoGarbage()
        {
            foreach (var style in Styles)
            {
                var d = Deck(new TouchOptions { Style = style }); d.Learn(); var a = TouchAtlas.Build(3f * d.Layout.Scale); Assert.True(a.Width <= 1024 && a.Height <= 1024, $"{a.Width}x{a.Height}"); var b = new TouchBrush(); var v = new TouchVehicle { Gear = 2, Lights = true, Indicator = 1, ForwardSpeed = 8f }; var fingers = new[] { F(1, d.Layout[TouchControl.Gas], true) }; Func<CameraView, bool> all = _ => true; var view = View();
                void frame(int i) { fingers[0].Began = i == 0; d.Step(fingers, 1, 1f / 60f, v, view); b.Begin(a, d.Layout.Scale); TouchScene.Paint(d, v, new TouchScene.Look { Time = i / 60f, Speed = 30 + i % 9, Fuel = 0.5f, Unit = "km/h", ShowSpeed = true, View = CameraView.RearChase, Offers = all }, b); }
                for (int i = 0; i < 60; i++) frame(i); long before = GC.GetAllocatedBytesForCurrentThread(); for (int i = 60; i < 360; i++) frame(i); long waste = GC.GetAllocatedBytesForCurrentThread() - before; Assert.True(waste < 300 * 24, $"{style}: {waste} bytes in 300 frames"); Assert.InRange(b.Count / 4, 60, 420);
                for (int i = 0; i < b.Count; i++) { var q = b.V[i]; Assert.True(q.U >= 0f && q.U <= 1f && q.V >= 0f && q.V <= 1f && Math.Abs(q.X) < 5000f && Math.Abs(q.Y) < 5000f); }
            }
        }
    }
}
