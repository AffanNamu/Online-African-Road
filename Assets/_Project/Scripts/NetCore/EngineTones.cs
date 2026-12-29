using System;

namespace ARO.NetCore
{
    /// <summary>
    /// The sounds of a vehicle worked out from how it is built, as ordinary recordings made once when the game starts (a browser plays those; it does not run a sound that is computed while it plays).
    /// An engine is two loops at one engine speed, one easy and one pulling, whose pitch and share the game changes; a third loop is road and wind. The short ones: a gear taking hold, the click of the
    /// selector, the relay of the indicators, the air of a lorry's brakes. Loops close on themselves without a click: everything in them turns a whole number of times.
    /// </summary>
    public static class EngineTones
    {
        public const int Rate = 22050;

        public enum Voice { Four, Six, Eight, Diesel, Lorry }

        /// <summary>The voice of a vehicle of the catalogue.</summary>
        public static Voice VoiceOf(VehicleSpec s)
        {
            if (s == null) return Voice.Diesel; if (s.Class == "truck" || s.Class == "bus") return Voice.Lorry; if (s.MaxRpm < 5000f) return Voice.Diesel;
            return s.Id == "car_lux_01" || s.Id == "car_sport_01" ? Voice.Eight : s.PowerKw > 190f ? Voice.Six : Voice.Four;
        }

        public static int Cylinders(Voice v) => v == Voice.Eight ? 8 : v == Voice.Six || v == Voice.Lorry ? 6 : 4;
        /// <summary>The engine speed the loops of a voice are made at: the pitch in the game is the engine's speed over this.</summary>
        public static float BaseRpm(Voice v) => v == Voice.Lorry ? 1200f : v == Voice.Diesel ? 1800f : 2400f;

        /// <summary>One second of an engine at its base speed. Every second turn of the crank each cylinder fires once, none exactly like the next; that is what makes it an engine and not a tone.</summary>
        public static float[] Engine(Voice v, bool pulling)
        {
            int cyl = Cylinders(v), cycles = (int)Math.Round(BaseRpm(v) / 120f), n = Rate; var d = new float[n]; var rng = new Random(11 + (int)v * 2 + (pulling ? 1 : 0)); bool diesel = v == Voice.Diesel || v == Voice.Lorry;
            // each cylinder: a push of pressure that rings in the exhaust
            float ring = v == Voice.Lorry ? 74f : diesel ? 96f : v == Voice.Eight ? 88f : v == Voice.Six ? 128f : 142f, die = pulling ? 42f : 58f; var own = new float[cyl]; for (int c = 0; c < cyl; c++) own[c] = 0.95f + 0.10f * (float)rng.NextDouble();
            for (int k = 0; k < cycles * cyl; k++)
            {
                float uneven = v == Voice.Eight ? (k % 8 == 2 || k % 8 == 5 ? 0.07f : 0f) : 0f, at = (k + uneven) / (cycles * cyl) * n, force = own[k % cyl] * (0.96f + 0.08f * (float)rng.NextDouble());
                int first = (int)Math.Ceiling(at), len = Math.Min(n, (int)(Rate * 0.11f));
                for (int i = 0; i < len; i++)
                {
                    float t = (first + i - at) / Rate, e = (float)Math.Exp(-t * die) * Math.Min(1f, t * 900f), s = (float)(Math.Sin(2 * Math.PI * ring * t) + 0.55 * Math.Sin(2 * Math.PI * ring * 2.03 * t + 0.4) + (pulling ? 0.42 : 0.16) * Math.Sin(2 * Math.PI * ring * 3.9 * t + 1.1) + (pulling ? 0.22 : 0.05) * Math.Sin(2 * Math.PI * ring * 7.1 * t));
                    if (diesel) s += (pulling ? 0.55f : 0.42f) * (float)Math.Exp(-t * 260f) * (float)Math.Sin(2 * Math.PI * 1450f * t + k);      // the knock of a diesel
                    d[(first + i) % n] += s * e * force;
                }
            }
            // the breath of the intake and the rattle of the valves
            var air = Noise(rng, n, pulling ? 0.22f : 0.12f); for (int i = 0; i < n; i++) d[i] += air[i] * (pulling ? 0.30f : 0.12f) * (0.6f + 0.4f * (float)Math.Sin(2 * Math.PI * cycles * cyl * i / n));
            return Level(Soft(d, pulling ? 1.0f : 0.75f), pulling ? 0.62f : 0.52f);
        }

        /// <summary>Two seconds of tyres and wind.</summary>
        public static float[] Road() { var rng = new Random(5); var low = Noise(rng, Rate * 2, 0.035f); var high = Noise(rng, Rate * 2, 0.35f); var d = new float[low.Length]; for (int i = 0; i < d.Length; i++) d[i] = low[i] * 1.0f + high[i] * 0.16f; return Level(d, 0.5f); }

        /// <summary>A gear takes hold: a soft low knock through the floor, deeper in a lorry.</summary>
        public static float[] Shift(Voice v) => Burst(v == Voice.Lorry ? 0.20f : 0.13f, v == Voice.Lorry ? 52f : 78f, v == Voice.Lorry ? 22f : 34f, 0.10f, 0.75f, 3);
        /// <summary>The selector clicks into its place.</summary>
        public static float[] Click() { var a = Burst(0.07f, 1150f, 90f, 0.35f, 0.5f, 8); var d = new float[(int)(Rate * 0.13f)]; for (int i = 0; i < a.Length; i++) { d[i] += a[i]; int j = i + (int)(Rate * 0.045f); if (j < d.Length) d[j] += a[i] * 0.6f; } return Level(d, 0.5f); }
        /// <summary>The relay of the indicators: on is brighter than off.</summary>
        public static float[] Tick(bool on) => Burst(0.03f, on ? 2100f : 1500f, 210f, 0.25f, on ? 0.42f : 0.34f, on ? 9 : 10);
        /// <summary>A crash: the dull blow, sheet metal folding, and bits that ring on. `hard` 0 a scrape of the bumper, 1 a wreck.</summary>
        public static float[] Crash(float hard)
        {
            hard = Math.Max(0f, Math.Min(1f, hard)); float len = 0.45f + 0.75f * hard; int n = (int)(Rate * len); var rough = Noise(new Random(31), n, 0.55f); var deep = Noise(new Random(32), n, 0.05f); var d = new float[n]; var rng = new Random(33); int rings = 4 + (int)(5 * hard);
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; float fold = 0.55f + 0.45f * (float)Math.Sin(2 * Math.PI * (19f * t + 6f * t * t)); d[i] = deep[i] * 3.2f * (float)Math.Exp(-t * 11f) + rough[i] * fold * (0.35f + 0.5f * hard) * (float)Math.Exp(-t * (9f - 4f * hard)); }
            for (int k = 0; k < rings; k++) { float f = 380f + 1900f * (float)rng.NextDouble(), at = 0.02f + 0.22f * len * (float)rng.NextDouble(), g = 0.10f + 0.10f * (float)rng.NextDouble(); for (int i = (int)(at * Rate); i < n; i++) { float t = i / (float)Rate - at; d[i] += g * (float)(Math.Sin(2 * Math.PI * f * t) * Math.Exp(-t * 13f)); } }
            for (int i = 0; i < 300; i++) d[n - 1 - i] *= i / 300f; return Level(d, 0.55f + 0.4f * hard);
        }
        /// <summary>Something soft against the bumper: a dull, short thud, nothing that rings.</summary>
        public static float[] Thud() => Burst(0.22f, 68f, 19f, 0.12f, 0.8f, 14);
        /// <summary>A hurt engine misses a beat: a soft bang in the exhaust.</summary>
        public static float[] Pop() => Burst(0.16f, 96f, 26f, 0.35f, 0.8f, 12);
        /// <summary>The warning of a truck that backs up: one tone and as long a silence, as a loop.</summary>
        public static float[] Beep() { int n = Rate; var d = new float[n]; for (int i = 0; i < n / 2; i++) { float t = i / (float)Rate; d[i] = 0.5f * Math.Min(1f, Math.Min(i, n / 2 - i) / 220f) * (float)(Math.Sin(2 * Math.PI * 1120 * t) + 0.25 * Math.Sin(2 * Math.PI * 2240 * t)); } return Level(d, 0.6f); }

        /// <summary>The air a lorry or a bus lets go when its brakes come off.</summary>
        public static float[] Air()
        {
            int n = (int)(Rate * 0.75f); var d = Noise(new Random(21), n, 0.8f); var low = Noise(new Random(22), n, 0.25f); for (int i = 0; i < n; i++) { float t = i / (float)Rate; d[i] = (d[i] - low[i] * 0.6f) * Math.Min(1f, t * 60f) * (float)Math.Exp(-t * 5.2f) * Math.Min(1f, (n - i) / 300f); } return Level(d, 0.5f);
        }

        static float[] Burst(float seconds, float hz, float die, float grit, float level, int seed)
        {
            int n = (int)(Rate * seconds); var d = new float[n]; var rng = new Random(seed); float lp = 0f;
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; lp += ((float)rng.NextDouble() * 2f - 1f - lp) * 0.3f; d[i] = ((float)Math.Sin(2 * Math.PI * hz * t * (1f - 0.25f * Math.Min(1f, t / seconds))) + lp * grit * 3f) * (float)Math.Exp(-t * die) * Math.Min(1f, t * 1500f) * Math.Min(1f, (n - i) / 60f); }
            return Level(d, level);
        }

        /// <summary>Noise that closes on itself: the filter goes round the loop twice, so its end meets its beginning.</summary>
        static float[] Noise(Random rng, int n, float open)
        {
            var w = new float[n]; for (int i = 0; i < n; i++) w[i] = (float)rng.NextDouble() * 2f - 1f; var d = new float[n]; float y = 0f, z = 0f; for (int r = 0; r < 2; r++) for (int i = 0; i < n; i++) { y += (w[i] - y) * open; z += (y - z) * open; d[i] = z; }
            float top = 1e-6f; foreach (var v in d) top = Math.Max(top, Math.Abs(v)); for (int i = 0; i < n; i++) d[i] /= top; return d;
        }
        static float[] Soft(float[] d, float drive) { float top = 1e-6f; foreach (var v in d) top = Math.Max(top, Math.Abs(v)); for (int i = 0; i < d.Length; i++) d[i] = (float)Math.Tanh(d[i] / top * drive * 1.6f); return d; }
        static float[] Level(float[] d, float peak) { double mean = 0; foreach (var v in d) mean += v; mean /= d.Length; float top = 1e-6f; for (int i = 0; i < d.Length; i++) { d[i] -= (float)mean; top = Math.Max(top, Math.Abs(d[i])); } for (int i = 0; i < d.Length; i++) d[i] *= peak / top; return d; }

        /// <summary>How loud each loop is: the share of the pulling one follows the pedal and the engine's speed; the road grows with the speed and with how rough it is.</summary>
        public static void Mix(float rpm01, float throttle, float speed01, float rough, out float easy, out float pulling, out float road)
        {
            float load = Math.Max(0f, Math.Min(1f, throttle)), r = Math.Max(0f, Math.Min(1f, rpm01)); float p = load * (0.45f + 0.55f * r); easy = (0.34f + 0.22f * r) * (1f - 0.65f * p); pulling = p * (0.42f + 0.40f * r); road = Math.Min(0.6f, 0.42f * speed01 * speed01 + 0.10f * speed01 + 0.25f * rough * Math.Min(1f, speed01 * 6f));
        }
    }
}
