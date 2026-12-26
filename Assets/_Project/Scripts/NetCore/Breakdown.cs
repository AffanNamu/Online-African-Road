using System;

namespace ARO.NetCore
{
    /// <summary>Why a vehicle cannot go on.</summary>
    public enum TroubleKind { None, Stuck, Overturned, NoFuel, EngineDead }
    public enum HelpStage { None, Offered, Coming, Here, Working, Done }
    public enum HelpChoice { GetMoving, Garage }

    /// <summary>
    /// What damage does to the driving (owner, 2026-12-26: a car can crash on a bad road until help is called). Up to 40 % a vehicle drives exactly as it always did. From there the engine loses power,
    /// from 70 % it also misfires and will not go fast, and at 100 % it stops. The same damage figure the server keeps and the Garage repairs; no second one.
    /// </summary>
    public static class EngineHealth
    {
        public const float Trouble = 40f, Limp = 70f, Dead = 100f, LimpKmh = 45f;
        /// <summary>The share of its power the engine still gives, 1 down to 0.</summary>
        public static float Power(float damagePct, double time)
        {
            if (damagePct < Trouble) return 1f; if (damagePct >= Dead) return 0f;
            if (damagePct < Limp) return 1f - 0.30f * (damagePct - Trouble) / (Limp - Trouble);
            float p = 0.70f - 0.25f * (damagePct - Limp) / (Dead - Limp); return Misfires(damagePct, time) ? p * 0.12f : p;
        }
        /// <summary>A badly hurt engine cuts out for a moment, again and again, never quite evenly.</summary>
        public static bool Misfires(float damagePct, double time)
        {
            if (damagePct < Limp || damagePct >= Dead) return false; double t = time * 0.62; double cell = Math.Floor(t); double h = Math.Sin(cell * 12.9898) * 43758.5453; h -= Math.Floor(h);
            double at = 0.15 + 0.55 * h, len = 0.10 + 0.10 * (damagePct - Limp) / (Dead - Limp); double f = t - cell; return f >= at && f < at + len;
        }
        public static float TopSpeed(float damagePct, float kmh) => damagePct < Limp ? kmh : Math.Min(kmh, LimpKmh);
        /// <summary>Smoke from under the bonnet: 0 none, 1 thick and dark.</summary>
        public static float Smoke(float damagePct) => damagePct < Trouble + 10f ? 0f : Math.Min(1f, 0.15f + 0.85f * (damagePct - Trouble - 10f) / (Dead - Trouble - 10f));
    }

    /// <summary>
    /// Decides when a driver needs help: the engine is dead, the tank is empty, the vehicle lies on its side, or it does not get away although the driver tries. Fed once a frame; standing in traffic, parking or
    /// waiting at a light never counts, because then nobody presses the pedal.
    /// </summary>
    public sealed class TroubleWatch
    {
        public const float StuckSeconds = 6f, StuckMetres = 2.0f, Upright = 0.45f;
        public TroubleKind Kind { get; private set; }
        float _dead, _fuel, _side, _push, _x, _z; bool _from;

        public void Reset() { Kind = TroubleKind.None; _dead = _fuel = _side = _push = 0f; _from = false; }

        /// <summary>`pedal` 0 to 1 is the pedal that drives (forward or back); `up` is how upright the vehicle stands (1 upright, 0 on its side); `atPump`: an empty tank is no trouble there.</summary>
        public TroubleKind Step(float dt, float x, float z, float speedKmh, float pedal, bool handbrake, float up, float fuelL, float damagePct, bool atPump)
        {
            if (!(dt > 0f)) return Kind; if (dt > 0.5f) dt = 0.5f;
            _dead = damagePct >= EngineHealth.Dead && speedKmh < 4f ? _dead + dt : 0f;
            _fuel = fuelL <= 0f && speedKmh < 4f && !atPump ? _fuel + dt : 0f;
            _side = up < Upright && speedKmh < 6f ? _side + dt : 0f;
            if (pedal > 0.35f && !handbrake && damagePct < EngineHealth.Dead && fuelL > 0f)
            {
                if (!_from) { _from = true; _x = x; _z = z; _push = 0f; }
                float dx = x - _x, dz = z - _z; if (dx * dx + dz * dz > StuckMetres * StuckMetres) { _x = x; _z = z; _push = 0f; } else _push += dt;
            }
            else if (_push < StuckSeconds) { _from = false; _push = 0f; }                                                   // a pause in the trying starts the count again; once stuck, only getting away ends it
            else { float dx = x - _x, dz = z - _z; if (dx * dx + dz * dz > StuckMetres * StuckMetres) { _from = false; _push = 0f; } }
            Kind = _side > 2f ? TroubleKind.Overturned : _dead > 1.2f ? TroubleKind.EngineDead : _fuel > 1.2f ? TroubleKind.NoFuel : _push >= StuckSeconds ? TroubleKind.Stuck : TroubleKind.None;
            return Kind;
        }

        public static string Title(TroubleKind k)
        {
            switch (k) { case TroubleKind.EngineDead: return "Your engine has stopped"; case TroubleKind.NoFuel: return "Your tank is empty"; case TroubleKind.Overturned: return "Your vehicle has turned over"; case TroubleKind.Stuck: return "You are stuck"; default: return ""; }
        }
    }

    /// <summary>
    /// The call for help, from the button to the road again: Offered (the driver may call), Coming (the recovery truck drives up), Here (the driver picks: get me moving, or take me to the garage), Working, Done.
    /// Pure state and time; the scene around it is RoadsideHelp. Help on the road costs nothing and mends only what is needed to drive on slowly; the full repair is the Garage's, at the server's price.
    /// </summary>
    public sealed class HelpCall
    {
        public const float ComingSeconds = 9f, WorkSeconds = 4.5f, LoadSeconds = 7.5f, DoneSeconds = 3f;
        /// <summary>Damage after help on the road: enough to drive to a garage, still felt. Fuel: enough for the next station.</summary>
        public const float PatchedPct = 65f, HelpFuelL = 8f;
        public HelpStage Stage { get; private set; }
        public TroubleKind Kind { get; private set; }
        public HelpChoice Choice { get; private set; }
        /// <summary>Seconds in the present stage, and how much of it is over (0 to 1; 0 where it waits for the driver).</summary>
        public float Time { get; private set; }
        public float Share => Stage == HelpStage.Coming ? Math.Min(1f, Time / ComingSeconds) : Stage == HelpStage.Working ? Math.Min(1f, Time / Work) : 0f;
        float Work => Choice == HelpChoice.Garage ? LoadSeconds : WorkSeconds;
        public int SecondsLeft => Stage == HelpStage.Coming ? Math.Max(1, (int)Math.Ceiling(ComingSeconds - Time)) : 0;
        /// <summary>The player must not drive off while people work on the vehicle.</summary>
        public bool Holds => Stage == HelpStage.Here || Stage == HelpStage.Working;

        bool _arrived;
        /// <summary>The scene says that the vehicle stands in the garage.</summary>
        public void Arrive() { if (Stage == HelpStage.Done) _arrived = true; }
        void To(HelpStage s) { Stage = s; Time = 0f; _arrived = false; }
        public void Reset() { Kind = TroubleKind.None; To(HelpStage.None); }

        /// <summary>Returns true in the frame the work is finished: the moment to set the vehicle right.</summary>
        public bool Step(float dt, TroubleKind trouble)
        {
            Time += Math.Max(0f, dt);
            switch (Stage)
            {
                case HelpStage.None: if (trouble != TroubleKind.None) { Kind = trouble; To(HelpStage.Offered); } return false;
                case HelpStage.Offered: if (trouble == TroubleKind.None) Reset(); else Kind = trouble; return false;            // the driver got away without help
                case HelpStage.Coming: if (Time >= ComingSeconds) To(HelpStage.Here); return false;
                case HelpStage.Working: if (Time >= Work) { To(HelpStage.Done); return true; } return false;
                case HelpStage.Done: if (Time >= DoneSeconds && (Choice != HelpChoice.Garage || _arrived)) Reset(); return false;      // however slow the pictures come, the ride ends at the garage and not before
                default: return false;
            }
        }
        public bool Call() { if (Stage != HelpStage.Offered) return false; To(HelpStage.Coming); return true; }
        public bool Choose(HelpChoice c) { if (Stage != HelpStage.Here) return false; Choice = c; To(HelpStage.Working); return true; }

        /// <summary>The state of the vehicle after help. `serverDamagePct` is the damage the server knows of: the garage never leaves the vehicle better than that by itself, the rest is a paid repair there.</summary>
        public static void After(HelpChoice c, float damagePct, float serverDamagePct, float fuelL, float tankL, out float damage, out float fuel)
        {
            damage = c == HelpChoice.Garage ? Math.Min(damagePct, serverDamagePct) : Math.Min(damagePct, PatchedPct); fuel = Math.Max(fuelL, Math.Min(HelpFuelL, tankL));
        }
    }
}
