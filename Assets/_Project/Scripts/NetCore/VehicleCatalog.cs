using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>
    /// The engine and chassis figures of one vehicle: the ONE place they live. The driving physics, the garage bars and (later) races read them from here. The three vehicles that existed before keep
    /// exactly the figures they had; everything else is new.
    /// </summary>
    public sealed class VehicleSpec
    {
        public string Id, Name, Class;                           // Class: car, truck, bus, van
        public float PowerKw, TorqueNm, MassKg, TopSpeedKmh, FinalDrive, ReverseRatio, BrakeTorqueNm, MaxSteerDeg, FuelL, BurnLPerKm;
        public float IdleRpm = 800f, MaxRpm = 3200f, UpshiftRpm = 2700f, DownshiftRpm = 1400f;
        public float[] Gears; public int CargoKg, Seats;
        public float Grip = 1.6f, SideGrip = 1.8f;               // tyre stiffness of the wheel colliders
        public float SuspensionHz = 1.5f, SuspensionTravelM = 0.24f, CentreOfMassY = 0.5f;
        public float SteerWheelDeg = 95f;                        // how far the steering wheel turns at full lock (the hands stay on it)
        public float DialKmh = 200f, DialRpm = 6000f;            // the full scale of the drawn dials (vehicle_kit specs: dial_kmh, dial_rpm)
        public bool Existing;                                    // one of the vehicles of the live backend: its definition stays as SceneBuilder made it
        public float PowerHp => PowerKw * 1.35962f;
        public float PowerToWeight => PowerKw / (MassKg / 1000f);   // kW per tonne
    }

    public static class VehicleCatalog
    {
        static readonly float[] Six = { 3.6f, 2.2f, 1.55f, 1.18f, 0.94f, 0.78f };
        static readonly VehicleSpec[] _all =
        {
            new VehicleSpec { Id = "truck_light_01", Name = "Savanna 4x2 Light Truck", Class = "truck", Existing = true, PowerKw = 135, TorqueNm = 900, MassKg = 4200, TopSpeedKmh = 110, Gears = new[] { 3.9f, 2.3f, 1.5f, 1.0f, 0.8f }, ReverseRatio = 3.6f, FinalDrive = 4.1f, BrakeTorqueNm = 4500, MaxSteerDeg = 32, FuelL = 120, BurnLPerKm = 0.22f, CargoKg = 4000 },
            new VehicleSpec { Id = "truck_medium_01", Name = "Harmattan 6x2 Medium Truck", Class = "truck", Existing = true, PowerKw = 210, TorqueNm = 1400, MassKg = 8500, TopSpeedKmh = 100, Gears = new[] { 4.5f, 2.8f, 1.8f, 1.2f, 0.9f, 0.75f }, ReverseRatio = 4f, FinalDrive = 4.6f, BrakeTorqueNm = 7500, MaxSteerDeg = 28, FuelL = 250, BurnLPerKm = 0.32f, CargoKg = 9000 },
            new VehicleSpec { Id = "bus_city_01", Name = "Danfo City Bus", Class = "bus", Existing = true, PowerKw = 165, TorqueNm = 1100, MassKg = 9500, TopSpeedKmh = 90, Gears = new[] { 3.9f, 2.3f, 1.5f, 1.0f, 0.8f }, ReverseRatio = 3.8f, FinalDrive = 4.4f, BrakeTorqueNm = 6500, MaxSteerDeg = 30, FuelL = 180, BurnLPerKm = 0.28f, Seats = 40 },
            new VehicleSpec { Id = "car_sport_01", Name = "Zuma GT", Class = "car", PowerKw = 380, TorqueNm = 560, MassKg = 1480, TopSpeedKmh = 290, Gears = new[] { 3.2f, 2.15f, 1.6f, 1.25f, 1.0f, 0.82f }, ReverseRatio = 3.1f, FinalDrive = 3.55f, BrakeTorqueNm = 3600, MaxSteerDeg = 33, FuelL = 72, BurnLPerKm = 0.14f, Seats = 2,
                IdleRpm = 900, MaxRpm = 8200, UpshiftRpm = 7400, DownshiftRpm = 3600, Grip = 2.0f, SideGrip = 2.3f, SuspensionHz = 2.0f, SuspensionTravelM = 0.18f, CentreOfMassY = 0.42f, DialKmh = 320, DialRpm = 9000 },
        };
        public static IReadOnlyList<VehicleSpec> All => _all;
        public static VehicleSpec Find(string id) { foreach (var s in _all) if (s.Id == id) return s; return null; }

        /// <summary>
        /// Seconds from standstill to a speed on a flat dry road, from the same torque curve, gears and shift points the driving code uses (no driver, no wheelspin beyond the tyres' grip). Races and the
        /// garage compare vehicles with it. Infinity when the vehicle cannot reach the speed.
        /// </summary>
        public static float SecondsTo(VehicleSpec s, float kmh, float wheelRadius)
        {
            if (s == null || kmh > s.TopSpeedKmh) return float.PositiveInfinity;
            const float dt = 0.01f; float v = 0f, t = 0f; int gear = 0; float target = kmh / 3.6f;
            while (v < target && t < 120f)
            {
                float wheelRpm = v / (2f * (float)Math.PI * wheelRadius) * 60f, rpm = Math.Min(Math.Max(wheelRpm * s.Gears[gear] * s.FinalDrive, s.IdleRpm), s.MaxRpm);
                if (rpm > s.UpshiftRpm && gear < s.Gears.Length - 1) { gear++; continue; }
                float x = (rpm - s.IdleRpm) / (s.MaxRpm - s.IdleRpm), k = 1f - x * x * x * 0.8f, force = s.TorqueNm * k * s.Gears[gear] * s.FinalDrive / wheelRadius;
                v += Math.Min(force, s.MassKg * 9.81f * 0.55f * s.Grip * 0.6f) / s.MassKg * dt; t += dt;
            }
            return t >= 120f ? float.PositiveInfinity : t;
        }
    }
}
