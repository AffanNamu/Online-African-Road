using System;

namespace ARO.NetCore
{
    /// <summary>
    /// Where a player's car is and how it moves, as its driver's own game says it, and where it must be a moment later. Every player's news is old when it arrives (Lagos to the relay in Europe and back out: 100 to
    /// 250 ms). Drawn as it arrives, a car 5 m ahead of you would be 5 m further back on its driver's screen, and the two would never agree on a crash. So each game works out where the other car is NOW: it goes on
    /// as it went, along the same bend, for as long as the news is old. Units: metres, degrees, seconds.
    /// </summary>
    public struct CarMotion
    {
        /// <summary>Older news than this says nothing about now: the car is held where it would have been, and nobody can hit it (Fresh).</summary>
        public const float MaxAheadS = 0.45f, StaleS = 0.9f;
        public float X, Y, Z, Yaw, Pitch, Roll, Vx, Vy, Vz, YawRate;
        public float Speed => (float)Math.Sqrt(Vx * Vx + Vz * Vz);
        public bool Moving => Speed > 0.3f || Math.Abs(YawRate) > 2f || Math.Abs(Vy) > 0.3f;

        /// <summary>The same car `age` seconds on. A clock that is a little off (a negative age) reads as no time at all.</summary>
        public CarMotion After(float age)
        {
            float t = float.IsNaN(age) ? 0f : Math.Max(0f, Math.Min(MaxAheadS, age)); var m = this; if (t <= 0f) return m;
            double w = YawRate * Math.PI / 180.0, a = w * t, sx, sz;           // the speed turns with the car: an arc, and a straight line when it does not turn
            if (Math.Abs(a) < 1e-4) { sx = Vx * t; sz = Vz * t; m.Vx = Vx; m.Vz = Vz; }
            else
            {
                double s = Math.Sin(a) / w, c = (1.0 - Math.Cos(a)) / w;       // heading turns clockwise seen from above (Unity's yaw): x' = x cos + z sin
                sx = Vx * s + Vz * c; sz = Vz * s - Vx * c; m.Vx = (float)(Vx * Math.Cos(a) + Vz * Math.Sin(a)); m.Vz = (float)(Vz * Math.Cos(a) - Vx * Math.Sin(a));
            }
            m.X = X + (float)sx; m.Z = Z + (float)sz; m.Y = Y + Vy * t; m.Yaw = Yaw + YawRate * t; return m;
        }

        /// <summary>Is news of this age still good enough to crash into? A car that stands sends none, and stays where it is.</summary>
        public bool Fresh(float age) => !Moving || age < StaleS;

        // ---------------------------------------------------------------- on the wire: angles in 1/100 of a degree, speeds in cm/s
        public static short Angle(float deg) { if (float.IsNaN(deg) || float.IsInfinity(deg)) return 0; double d = Math.IEEERemainder(deg, 360.0); return (short)Math.Round(d * 100.0 >= 18000 ? -18000 : d * 100.0); }
        public static float Angle(short q) => q / 100f;
        public static short Rate(float v) => float.IsNaN(v) ? (short)0 : (short)Math.Round(Math.Max(-327f, Math.Min(327f, v)) * 100f);
        public static float Rate(short q) => q / 100f;
        /// <summary>A place from another player's game: garbage must not reach the physics.</summary>
        public static float Place(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : Math.Max(-200000f, Math.Min(200000f, v));
    }
}
