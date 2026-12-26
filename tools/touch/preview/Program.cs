using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ARO.NetCore;

// Usage: dotnet run -- <out-dir>      Writes one raw RGBA picture (top row first) and one list of words per scene; shots.py puts them over photos of the game.
static class Program
{
    sealed class Shot { public string Name; public TouchScreenSize Screen; public float Dpr = 2f; public TouchOptions O = new TouchOptions(); public CameraView View = CameraView.RearChase; public TouchPanel Panel; public (float x, float y)[] Fingers = new (float, float)[0]; public (float x, float y)[] To; public TouchVehicle V; public float Speed = 58f; public bool Learned = true, Reverse; public float Tilt; }

    static void Main(string[] args)
    {
        string dir = args[0]; Directory.CreateDirectory(dir); var ic = CultureInfo.InvariantCulture; var index = new StringBuilder();
        foreach (var s in Shots())
        {
            var d = new TouchDeck(); d.SetOptions(s.O); float unit = (float)Math.Sqrt(s.Screen.W / 1920f * (s.Screen.H / 1080f)); d.SetScreen(s.Screen, (28f + 540f * 0.86f) * unit + s.Screen.InsetRight, (28f + 337.5f * 0.86f) * unit + s.Screen.InsetTop); /* the last two: the corner of the car's map card */ if (s.Learned) d.Learn(); if (s.Panel != TouchPanel.None) d.Open(s.Panel); d.Drive.Reverse = s.Reverse; var view = CameraProfiles.Build("car", 1f, 1f, true)[s.View];
            var f = new TouchFinger[s.Fingers.Length]; for (int step = 0; step < 40; step++) { for (int i = 0; i < f.Length; i++) { float t = Math.Min(1f, step / 12f); var a = s.Fingers[i]; var b = s.To != null && i < s.To.Length ? s.To[i] : a; f[i] = new TouchFinger { Id = i + 1, Began = step == 0, X = a.x + (b.x - a.x) * t, Y = a.y + (b.y - a.y) * t }; } d.Step(f, f.Length, 1f / 60f, s.V, view, s.Tilt); }
            var brush = new TouchBrush(); var atlas = TouchAtlas.Build(s.Dpr * d.Layout.Scale); brush.Begin(atlas, d.Layout.Scale); TouchScene.Paint(d, s.V, new TouchScene.Look { Time = 0.2f, Inside = s.View == CameraView.Cockpit || s.View == CameraView.DriverCabin, Speed = s.Speed, Fuel = 0.7f, Unit = "km/h", ShowSpeed = !(s.View == CameraView.Cockpit || s.View == CameraView.DriverCabin), View = s.View }, brush);
            int W = (int)(s.Screen.W * s.Dpr), H = (int)(s.Screen.H * s.Dpr); File.WriteAllBytes(Path.Combine(dir, s.Name + ".rgba"), Raster(brush, atlas, W, H, s.Dpr)); var w = new StringBuilder();
            foreach (var t in brush.Words) w.Append(string.Join("\t", t.Text, t.X.ToString(ic), t.Y.ToString(ic), t.W.ToString(ic), t.Size.ToString(ic), t.Bold ? "1" : "0", t.Align.ToString(ic), t.Ink.R.ToString(ic), t.Ink.G.ToString(ic), t.Ink.B.ToString(ic), t.Ink.A.ToString(ic))).Append('\n');
            File.WriteAllText(Path.Combine(dir, s.Name + ".words"), w.ToString()); index.Append(string.Join("\t", s.Name, W, H, s.Dpr.ToString(ic), s.View == CameraView.Cockpit ? "inside" : "outside")).Append('\n'); Console.WriteLine($"{s.Name}: {brush.Count / 4} quads, {brush.Words.Count} words, one {atlas.Width}x{atlas.Height} texture");
        }
        File.WriteAllText(Path.Combine(dir, "index.tsv"), index.ToString());
    }

    static IEnumerable<Shot> Shots()
    {
        var phone = new TouchScreenSize(844, 390, 47, 47, 0, 21); var small = new TouchScreenSize(667, 375); var android = new TouchScreenSize(873, 393, 28, 0, 0, 0); var tablet = new TouchScreenSize(1180, 820, 0, 0, 24, 20); var drive = new TouchVehicle { ForwardSpeed = 16f, Gear = 3 };
        yield return new Shot { Name = "phone-outside", Screen = phone, V = drive, Fingers = new[] { (110f, 62f), (790f, 100f) }, To = new[] { (146f, 60f), (790f, 100f) } };
        yield return new Shot { Name = "phone-inside", Screen = phone, View = CameraView.Cockpit, V = drive };
        yield return new Shot { Name = "phone-first", Screen = phone, V = new TouchVehicle { Gear = 1 }, Speed = 0, Learned = false };
        yield return new Shot { Name = "wheel", Screen = phone, O = new TouchOptions { Style = SteerStyle.Wheel }, V = new TouchVehicle { ForwardSpeed = 9f, Gear = 2, Indicator = 1, Lights = true }, Fingers = new[] { (60f, 140f) }, To = new[] { (125f, 165f) }, Speed = 32 };
        yield return new Shot { Name = "arrows-left-handed", Screen = android, O = new TouchOptions { Style = SteerStyle.Arrows, Swapped = true }, V = drive, Fingers = new[] { (830f, 60f), (170f, 70f) } };
        yield return new Shot { Name = "tilt", Screen = android, O = new TouchOptions { Style = SteerStyle.Tilt }, V = drive, Tilt = 20f, Fingers = new[] { (820f, 90f) } };
        yield return new Shot { Name = "views", Screen = phone, View = CameraView.Cockpit, V = drive, Panel = TouchPanel.Views };
        yield return new Shot { Name = "setup", Screen = phone, View = CameraView.Cockpit, V = drive, Panel = TouchPanel.Setup };
        yield return new Shot { Name = "arrange", Screen = phone, V = drive, Panel = TouchPanel.Arrange };
        yield return new Shot { Name = "small-phone", Screen = small, V = new TouchVehicle { ForwardSpeed = 0f, Gear = 1, AtPump = true, Hazard = true }, Speed = 0 };
        yield return new Shot { Name = "small-inside", Screen = small, View = CameraView.Cockpit, V = drive };
        yield return new Shot { Name = "small-setup", Screen = small, V = drive, Panel = TouchPanel.Setup };
        yield return new Shot { Name = "tablet", Screen = tablet, V = drive };
    }

    static byte[] Raster(TouchBrush b, TouchAtlas a, int W, int H, float dpr)
    {
        var o = new float[W * H * 4];
        for (int q = 0; q < b.Count; q += 4)
        {
            var p0 = b.V[q]; var p1 = b.V[q + 1]; var p3 = b.V[q + 3]; float ex = p3.X - p0.X, ey = p3.Y - p0.Y, fx = p1.X - p0.X, fy = p1.Y - p0.Y, det = ex * fy - ey * fx; if (Math.Abs(det) < 1e-9f) continue; var p2 = b.V[q + 2];
            float minX = Math.Min(Math.Min(p0.X, p1.X), Math.Min(p2.X, p3.X)) * dpr, maxX = Math.Max(Math.Max(p0.X, p1.X), Math.Max(p2.X, p3.X)) * dpr, minY = Math.Min(Math.Min(p0.Y, p1.Y), Math.Min(p2.Y, p3.Y)) * dpr, maxY = Math.Max(Math.Max(p0.Y, p1.Y), Math.Max(p2.Y, p3.Y)) * dpr;
            for (int y = Math.Max(0, (int)minY); y <= Math.Min(H - 1, (int)maxY); y++)
                for (int x = Math.Max(0, (int)minX); x <= Math.Min(W - 1, (int)maxX); x++)
                {
                    float px = (x + 0.5f) / dpr - p0.X, py = (y + 0.5f) / dpr - p0.Y, s = (px * fy - py * fx) / det, t = (ex * py - ey * px) / det; if (s < 0f || s >= 1f || t < 0f || t >= 1f) continue;
                    float cov = Sample(a, (p0.U + (p3.U - p0.U) * s) * a.Width - 0.5f, (p0.V + (p1.V - p0.V) * t) * a.Height - 0.5f); float al = cov * (p0.A + (p1.A - p0.A) * t) / 255f; if (al <= 0f) continue; int i = ((H - 1 - y) * W + x) * 4;
                    float r = (p0.R + (p1.R - p0.R) * t) / 255f, g = (p0.G + (p1.G - p0.G) * t) / 255f, bl = (p0.B + (p1.B - p0.B) * t) / 255f, k = 1f - al; o[i] = r * al + o[i] * k; o[i + 1] = g * al + o[i + 1] * k; o[i + 2] = bl * al + o[i + 2] * k; o[i + 3] = al + o[i + 3] * k;
                }
        }
        var z = new byte[o.Length]; for (int i = 0; i < z.Length; i++) z[i] = (byte)(Math.Min(1f, o[i]) * 255f + 0.5f); return z;      // premultiplied
    }
    static float Sample(TouchAtlas a, float x, float y) { int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y); float fx = x - x0, fy = y - y0; return (At(a, x0, y0) * (1 - fx) * (1 - fy) + At(a, x0 + 1, y0) * fx * (1 - fy) + At(a, x0, y0 + 1) * (1 - fx) * fy + At(a, x0 + 1, y0 + 1) * fx * fy) / 255f; }
    static float At(TouchAtlas a, int x, int y) => a.Alpha[Math.Max(0, Math.Min(a.Height - 1, y)) * a.Width + Math.Max(0, Math.Min(a.Width - 1, x))];
}
