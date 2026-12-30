using System;

namespace ARO.NetCore
{
    public enum WearPart { Oil, Brakes, Tyres }

    /// <summary>
    /// What distance does to a vehicle (owner's directive, 2026-12-27: vehicle maintenance and condition): engine oil, brakes and tyres wear with the kilometres driven, each with its own life, and are made new
    /// by a service in the Garage. It stands beside the damage figure (EngineHealth), which comes only from crashes. The server works the same wear out of its own odometer (migration 20261231000001);
    /// during a drive the game counts on from there. Up to <see cref="Feels"/> per cent nothing changes in the driving; from there it is a slow loss, never a sudden one.
    /// </summary>
    public struct VehicleWear
    {
        public const float Feels = 60f, Due = 85f;
        /// <summary>Kilometres until the part is worn out. The server's game_config has the same (wear_oil_km, wear_brakes_km, wear_tyres_km).</summary>
        public static float LifeKm(WearPart p) => p == WearPart.Oil ? 250f : p == WearPart.Brakes ? 400f : 600f;

        /// <summary>Per cent worn, 0 new to 100 worn out.</summary>
        public float Oil, Brakes, Tyres;
        public VehicleWear(double oil, double brakes, double tyres) { Oil = Clamp(oil); Brakes = Clamp(brakes); Tyres = Clamp(tyres); }

        public float Of(WearPart p) => p == WearPart.Oil ? Oil : p == WearPart.Brakes ? Brakes : Tyres;
        public void Drive(float km)
        {
            if (!(km > 0f)) return; Oil = Clamp(Oil + km / LifeKm(WearPart.Oil) * 100f); Brakes = Clamp(Brakes + km / LifeKm(WearPart.Brakes) * 100f); Tyres = Clamp(Tyres + km / LifeKm(WearPart.Tyres) * 100f);
        }

        /// <summary>The share of its grip a tyre still has. `weather` is the weather's own share (1 dry): a tyre without tread loses twice as much on a wet road.</summary>
        public float Grip(float weather) { float w = Clamp01((1f - weather) / 0.3f); return 1f - 0.18f * Late(Tyres) * (1f + w); }
        /// <summary>The share of its braking force.</summary>
        public float Braking => 1f - 0.35f * Late(Brakes);
        /// <summary>The share of its power an engine with this oil still gives.</summary>
        public float Power => 1f - 0.18f * Late(Oil);

        /// <summary>The part that is due for a service, the most worn first; null when none is.</summary>
        public WearPart? DuePart { get { WearPart? p = null; float most = Due; foreach (WearPart x in All) if (Of(x) >= most) { most = Of(x) + 1e-4f; p = x; } return p; } }
        public static readonly WearPart[] All = { WearPart.Oil, WearPart.Brakes, WearPart.Tyres };

        public static string Name(WearPart p) => p == WearPart.Oil ? "Engine oil" : p == WearPart.Brakes ? "Brakes" : "Tyres";
        /// <summary>The word the server's service_vehicle knows the part by.</summary>
        public static string Key(WearPart p) => p == WearPart.Oil ? "oil" : p == WearPart.Brakes ? "brakes" : "tyres";
        public static string State(float wear) => wear < 5f ? "New" : wear < Feels ? "Good" : wear < Due ? "Getting worn" : wear < 100f ? "Service now" : "Worn out";
        /// <summary>What the driver is told on the road when a part is due.</summary>
        public static string Tell(WearPart p) => p == WearPart.Oil ? "The engine oil is old and the engine loses power. Have it changed in the Garage." : p == WearPart.Brakes ? "The brakes are worn. Leave more room to stop, and have them changed in the Garage." : "The tyres are worn and hold the road badly. Have them changed in the Garage.";

        static float Late(float wear) => Clamp01((wear - Feels) / (100f - Feels));
        static float Clamp(double v) => double.IsNaN(v) ? 0f : (float)Math.Max(0.0, Math.Min(100.0, v));
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
