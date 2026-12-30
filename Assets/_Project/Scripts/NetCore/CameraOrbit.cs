using System;
using System.Globalization;
using System.Text;

namespace ARO.NetCore
{
    /// <summary>
    /// Where the player has placed the camera, on top of the eight views of CameraModel: turned round the vehicle, higher or lower, nearer or further. Outside views keep the place (also for the next visit); inside
    /// views only look about and come back to the road when the finger is lifted. With nothing changed every view is exactly what it was before. Angles in degrees.
    /// </summary>
    public sealed class CameraOrbit
    {
        public const float MinDistance = 0.55f, MaxDistance = 2.4f, LowestDeg = 3f, HighestDeg = 87f, LookSide = 115f, LookUp = 32f;
        public sealed class Place { public float Yaw, Pitch, Distance = 1f; public bool Default => Yaw == 0f && Pitch == 0f && Distance == 1f; }
        readonly Place[] _p = new Place[CameraViews.Count];
        public CameraOrbit() { for (int i = 0; i < _p.Length; i++) _p[i] = new Place(); }
        public Place this[CameraView v] => _p[(int)v];
        /// <summary>The view to start in next time; null = the game's own first view.</summary>
        public CameraView? Remembered;
        /// <summary>True while a finger holds the camera: inside views do not swing back.</summary>
        public bool Held;
        /// <summary>Goes up with every change worth storing.</summary>
        public int Version { get; private set; }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
        static float Wrap(float a) { while (a > 180f) a -= 360f; while (a < -180f) a += 360f; return a; }

        /// <summary>A finger dragged this far, in degrees. To the right turns the camera to look from further left, as if the finger held the world.</summary>
        public void Turn(CameraViewConfig c, float dx, float dy)
        {
            var p = this[c.View];
            if (c.Rigid) { if (c.View == CameraView.FrontBumper) return; p.Yaw = Clamp(p.Yaw - dx, -LookSide, LookSide); p.Pitch = Clamp(p.Pitch + dy, -LookUp, LookUp); return; }
            p.Yaw = Wrap(p.Yaw + dx); float own = Elevation(c); p.Pitch = Clamp(own + p.Pitch - dy, LowestDeg, HighestDeg) - own; Version++;
        }
        /// <summary>Two fingers apart (above 1) bring the camera nearer.</summary>
        public void Pinch(CameraViewConfig c, float ratio) { if (c.Rigid || !(ratio > 0f)) return; var p = this[c.View]; p.Distance = Clamp(p.Distance / ratio, Math.Max(MinDistance, Math.Min(1f, 4.2f / Math.Max(0.1f, Reach(c)))), MaxDistance); Version++; }
        public void Reset(CameraView v) { var p = this[v]; p.Yaw = p.Pitch = 0f; p.Distance = 1f; Version++; }
        public void Choose(CameraView v) { Remembered = v; Version++; }

        /// <summary>Inside views come back to the road ahead once the finger is off.</summary>
        public void Relax(CameraViewConfig c, float dt)
        {
            if (Held || !c.Rigid) return; var p = this[c.View]; if (p.Yaw == 0f && p.Pitch == 0f) return; float k = (float)Math.Exp(-5f * dt); p.Yaw *= k; p.Pitch *= k; if (Math.Abs(p.Yaw) + Math.Abs(p.Pitch) < 0.05f) p.Yaw = p.Pitch = 0f;
        }

        static float Reach(CameraViewConfig c) { float x = c.X, y = c.Y - c.LookY, z = c.Z - c.LookZ; return (float)Math.Sqrt(x * x + y * y + z * z); }
        static float Elevation(CameraViewConfig c) => (float)(Math.Asin(Clamp((c.Y - c.LookY) / Math.Max(0.01f, Reach(c)), -1f, 1f)) * 180.0 / Math.PI);

        /// <summary>Moves a following view's offset (metres from the vehicle, x right, y up, z ahead) to where the player placed it. The point it looks at stays.</summary>
        public void Apply(CameraViewConfig c, ref float x, ref float y, ref float z)
        {
            var p = this[c.View]; if (p.Default || c.Rigid) return; float vx = x, vy = y - c.LookY, vz = z - c.LookZ, r = (float)Math.Sqrt(vx * vx + vy * vy + vz * vz); if (r < 0.01f) return;
            double az = Math.Atan2(vx, vz) + p.Yaw * Math.PI / 180.0, el = Clamp((float)(Math.Asin(Clamp(vy / r, -1f, 1f)) * 180.0 / Math.PI) + p.Pitch, LowestDeg, HighestDeg) * Math.PI / 180.0; double far = r * p.Distance, flat = Math.Cos(el) * far;
            x = (float)(Math.Sin(az) * flat); y = c.LookY + (float)(Math.Sin(el) * far); z = c.LookZ + (float)(Math.Cos(az) * flat);
        }

        // ---------------------------------------------------------------- kept on the device
        public string Serialize()
        {
            var ic = CultureInfo.InvariantCulture; var sb = new StringBuilder(); if (Remembered.HasValue) sb.Append("view=").Append(((int)Remembered.Value).ToString(ic)).Append('\n');
            for (int i = 0; i < _p.Length; i++) { var p = _p[i]; if (Outside((CameraView)i) && !p.Default) sb.Append(i.ToString(ic)).Append('=').Append(p.Yaw.ToString("0.#", ic)).Append(',').Append(p.Pitch.ToString("0.#", ic)).Append(',').Append(p.Distance.ToString("0.##", ic)).Append('\n'); }
            return sb.ToString();
        }
        public static CameraOrbit Parse(string text)
        {
            var o = new CameraOrbit(); if (string.IsNullOrEmpty(text)) return o; var ic = CultureInfo.InvariantCulture;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim(); int eq = line.IndexOf('='); if (eq <= 0) continue; string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                if (k == "view") { if (int.TryParse(v, NumberStyles.Integer, ic, out var n) && n >= 0 && n < CameraViews.Count) o.Remembered = (CameraView)n; continue; }
                var s = v.Split(','); if (!int.TryParse(k, NumberStyles.Integer, ic, out var i) || i < 0 || i >= CameraViews.Count || !Outside((CameraView)i) || s.Length != 3) continue;
                if (float.TryParse(s[0], NumberStyles.Float, ic, out var a) && float.TryParse(s[1], NumberStyles.Float, ic, out var b) && float.TryParse(s[2], NumberStyles.Float, ic, out var d) && Math.Abs(a) <= 180f && Math.Abs(b) <= 90f && d >= MinDistance && d <= MaxDistance) { var p = o._p[i]; p.Yaw = a; p.Pitch = b; p.Distance = d; }
            }
            return o;
        }
        static bool Outside(CameraView v) => v != CameraView.Cockpit && v != CameraView.DriverCabin && v != CameraView.FrontBumper;
    }
}
