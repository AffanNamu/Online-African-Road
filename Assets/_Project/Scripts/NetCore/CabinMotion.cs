using System;

namespace ARO.NetCore
{
    /// <summary>What the driver does with the gear selector: it says where the lever stands, not which ratio the gearbox is in.</summary>
    public enum LeverPlace { Park, Reverse, Neutral, Drive }

    /// <summary>The warning lamps of an instrument face, as bits.</summary>
    [Flags] public enum DashSigns { None = 0, Left = 1, Right = 2, LowBeam = 4, HighBeam = 8, Handbrake = 16, LowFuel = 32, Damage = 64, All = 127 }

    /// <summary>
    /// How a cabin answers to the driving: the instruments, the gear selector with the hand that turns it, and the small nod of a gear change. Presentation only: it is told what the vehicle does and
    /// decides nothing about it. Pure, so that tests can drive it second by second.
    ///   - The speed figure is the true speed, renewed ten times a second as a real digital one is, and it does not flicker between two numbers when the speed stands between them.
    ///   - The engine speed has the inertia of an engine: it climbs quickly, falls more slowly, drops at once when a higher gear takes hold, and rises a little when the driver pulls away from a standstill.
    ///   - For the first moments every lamp is lit and the ring runs up to its end and back: the check every car makes when it is switched on.
    /// </summary>
    public sealed class CabinMotion
    {
        public const float CheckSeconds = 1.5f, ReachSeconds = 0.30f, TurnSeconds = 0.24f, ReturnSeconds = 0.38f, FigureSeconds = 0.1f, LowFuelShare = 0.12f, DamageShare = 60f;

        /// <summary>What the vehicle is doing this frame.</summary>
        public struct Input { public float SpeedKmh, Rpm, IdleRpm, MaxRpm, Throttle, FuelShare, DamagePct, Steer; public int Gear, Indicator; public bool Brake, Handbrake, Lights, HighBeam, Hazard, OutOfFuel, BlinkOn; }

        /// <summary>The speed as the ring shows it, the figure in the middle, the engine speed.</summary>
        public float Speed { get; private set; }
        public int Figure { get; private set; }
        public float Rpm { get; private set; }
        /// <summary>0 to 1 while the ring runs up and back after switching on, else -1.</summary>
        public float Check { get; private set; } = 0f;
        public DashSigns Signs { get; private set; } = DashSigns.All;
        /// <summary>The place the instruments show and the selector points at (it turns while the hand is on it).</summary>
        public LeverPlace Lever { get; private set; } = LeverPlace.Park;
        public float LeverTurn { get; private set; }                 // 0 at park to 3 at drive, moving smoothly
        /// <summary>How far the right hand is on its way from the wheel (0) to the selector (1).</summary>
        public float Hand { get; private set; }
        /// <summary>The nod of the cabin and the lean of the head, degrees (positive: down, forwards).</summary>
        public float Nod { get; private set; }
        /// <summary>How often each thing has happened: whoever makes the sounds compares with what it saw last.</summary>
        public int Shifts { get; private set; }
        public int LeverMoves { get; private set; }
        /// <summary>The hardness of a gear change: 1 for a car, more for a lorry.</summary>
        public float Weight = 1f;

        float _time, _figureAt, _phase = -1f, _from, _shift, _spring, _springV, _lastSpeed, _lean; int _gear; LeverPlace _want = LeverPlace.Park; bool _started, _moved; float _rest;

        public void Step(float dt, Input i)
        {
            dt = Math.Max(0f, Math.Min(dt, 0.1f)); if (dt <= 0f) return; _time += dt;
            if (!_started) { _started = true; _gear = i.Gear; _lastSpeed = i.SpeedKmh; Rpm = i.IdleRpm; }
            // ---- switched on
            Check = _time < CheckSeconds ? (_time < CheckSeconds * 0.5f ? Ease(_time / (CheckSeconds * 0.5f)) : Ease(2f - _time / (CheckSeconds * 0.5f))) : -1f;
            // ---- speed
            Speed += (i.SpeedKmh - Speed) * Gain(18f, dt);
            if (_time >= _figureAt) { _figureAt = _time + FigureSeconds; if (Math.Abs(Speed - Figure) > 0.65f || i.SpeedKmh < 0.4f) Figure = (int)Math.Round(Math.Max(0f, i.SpeedKmh < 0.4f ? 0f : Speed)); }
            // ---- engine
            bool shifted = _gear > 0 && i.Gear > 0 && i.Gear != _gear; if (shifted) { Shifts++; _shift = 0.22f; _springV += (i.Gear > _gear ? 5.5f : -3.5f) * Weight; }
            _shift = Math.Max(0f, _shift - dt); float span = Math.Max(1f, i.MaxRpm - i.IdleRpm), slip = Math.Max(0f, 1f - i.SpeedKmh / 28f), target = i.OutOfFuel ? 0f : Math.Max(i.Rpm, i.IdleRpm + span * 0.34f * Clamp01(i.Throttle) * slip);
            if (!i.OutOfFuel && target <= i.IdleRpm + 1f) target += span * 0.0022f * (float)(Math.Sin(_time * 7.3f) + 0.6 * Math.Sin(_time * 17.9f));       // an engine never idles perfectly still
            Rpm += (target - Rpm) * Gain(_shift > 0f ? 17f : target > Rpm ? 9f : 5f, dt);
            // ---- the lever: parked until the driver moves off, parked again when the car stands with its handbrake on
            if (i.SpeedKmh > 1f || i.Throttle > 0.05f || i.Gear < 0 && i.Brake) _moved = true;
            _rest = i.Handbrake && i.SpeedKmh < 0.5f && i.Throttle < 0.05f ? _rest + dt : 0f; if (_rest > 1.2f) _moved = false;
            _want = !_moved ? LeverPlace.Park : i.Gear < 0 ? LeverPlace.Reverse : i.Gear == 0 ? LeverPlace.Neutral : LeverPlace.Drive;
            Reach(dt, Math.Abs(i.Steer) < 0.55f); _gear = i.Gear;
            // ---- the nod: a gear change nudges it, braking and pulling away lean it, and it settles
            float accel = (i.SpeedKmh - _lastSpeed) / 3.6f / dt; _lastSpeed = i.SpeedKmh; _lean += (Math.Max(-1.3f, Math.Min(1.0f, -accel * 0.16f)) - _lean) * Gain(5f, dt);
            float left = dt; while (left > 1e-5f) { float h = Math.Min(left, 1f / 120f); left -= h; _springV += (-150f * _spring - 15f * _springV) * h; _spring += _springV * h; }
            Nod = _spring + _lean;
            // ---- the lamps
            var s = DashSigns.None;
            if ((i.Hazard || i.Indicator < 0) && i.BlinkOn) s |= DashSigns.Left; if ((i.Hazard || i.Indicator > 0) && i.BlinkOn) s |= DashSigns.Right;
            if (i.Lights) s |= i.HighBeam ? DashSigns.HighBeam : DashSigns.LowBeam; if (i.Handbrake || Lever == LeverPlace.Park) s |= DashSigns.Handbrake;
            if (i.FuelShare < LowFuelShare) s |= DashSigns.LowFuel; if (i.DamagePct >= DamageShare) s |= DashSigns.Damage; Signs = Check >= 0f ? DashSigns.All : s;
        }

        void Reach(float dt, bool free)
        {
            if (_phase < 0f)
            {
                if (_want == Lever) { Hand = 0f; LeverTurn = (int)Lever; return; }
                _from = LeverTurn; _phase = 0f; _hand = free;                                             // in a bend both hands stay on the wheel: the selector turns by itself
            }
            _phase += dt; float hold = ReachSeconds + TurnSeconds;
            if (_phase >= ReachSeconds * 0.8f && _want != Lever && _phase < hold) { Lever = _want; LeverMoves++; _springV += 2.2f * Weight; }
            float turn = Clamp01((_phase - ReachSeconds * 0.8f) / TurnSeconds); LeverTurn = _from + ((int)Lever - _from) * Ease(turn);
            Hand = !_hand ? 0f : _phase < ReachSeconds ? Ease(_phase / ReachSeconds) : _phase < hold ? 1f : Ease(1f - (_phase - hold) / ReturnSeconds);
            if (_phase >= hold + ReturnSeconds) { _phase = -1f; Hand = 0f; LeverTurn = (int)Lever; }
        }
        bool _hand;

        static float Gain(float rate, float dt) => 1f - (float)Math.Exp(-rate * dt);
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        static float Ease(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }
    }

    /// <summary>What a driver in the traffic does with the pedals and the indicators, read from how the vehicle moves: the lamps behind follow it.</summary>
    public struct TrafficLampState
    {
        public bool Brake; public int Turn; float _speed, _slow, _hold; bool _known;
        /// <summary>`metres` travelled in `dt` seconds; `turn` the way it will turn at the junction ahead (-1 left, 1 right).</summary>
        public void Step(float metres, float dt, int turn)
        {
            if (dt <= 0f) return; float v = Math.Max(0f, metres) / dt; if (!_known || v > 70f) { _known = true; _speed = v > 70f ? _speed : v; return; }
            float a = (v - _speed) / dt; _speed += (v - _speed) * (1f - (float)Math.Exp(-12f * dt)); _slow += (a - _slow) * (1f - (float)Math.Exp(-8f * dt));
            _hold = _slow < -0.9f || _speed < 0.35f ? 0.25f : Math.Max(0f, _hold - dt); Brake = _hold > 0f; Turn = turn;      // held a moment, so that the lamps do not flicker
        }
    }
}
