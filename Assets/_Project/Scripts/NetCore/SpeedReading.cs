using System;

namespace ARO.NetCore
{
    /// <summary>
    /// What a vehicle's speed meters show. There is one reading per vehicle (VehicleController.MeterKmh), and the meter in the cabin and the one in the corner of the screen both take it, so they can never
    /// disagree. The figure is the true speed, changes at most ten times a second and does not flicker between two numbers.
    /// </summary>
    public sealed class SpeedReading
    {
        public const float FigureSeconds = 0.1f; float _time, _figureAt;
        /// <summary>The speed for a needle: smooth, a few hundredths of a second behind.</summary>
        public float Speed { get; private set; }
        public int Figure { get; private set; }
        /// <summary>The needle's speed, held where it still rounds to the figure.</summary>
        public float Shown => Math.Max(Figure - 0.49f, Math.Min(Figure + 0.49f, Speed));

        public void Step(float dt, float kmh)
        {
            dt = Math.Max(0f, Math.Min(dt, 0.1f)); if (dt <= 0f) return; _time += dt; Speed += (kmh - Speed) * (1f - (float)Math.Exp(-18f * dt));
            if (_time < _figureAt) return; _figureAt = _time + FigureSeconds; if (Math.Abs(Speed - Figure) > 0.65f || kmh < 0.4f) Figure = (int)Math.Round(Math.Max(0f, kmh < 0.4f ? 0f : Speed));
        }
    }
}
