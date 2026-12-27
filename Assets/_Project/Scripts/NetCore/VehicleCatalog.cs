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
        public bool Head;                                        // the front part of a long truck: it drives alone and takes a body of TrailerCatalog behind it
        public bool Existing;                                    // one of the vehicles of the live backend: its definition stays as SceneBuilder made it
        public float PowerHp => PowerKw * 1.35962f;
        /// <summary>A copy to change (the race set-up); the catalog's own figures are never touched.</summary>
        public VehicleSpec Copy() => (VehicleSpec)MemberwiseClone();
        public float PowerToWeight => PowerKw / (MassKg / 1000f);   // kW per tonne
    }

    public static class VehicleCatalog
    {
        static readonly float[] Twelve = { 11.7f, 9.0f, 7.05f, 5.54f, 4.35f, 3.41f, 2.69f, 2.12f, 1.64f, 1.29f, 1.0f, 0.78f };
        static readonly float[] Six = { 3.6f, 2.2f, 1.55f, 1.18f, 0.94f, 0.78f };
        static readonly VehicleSpec[] _all =
        {
            new VehicleSpec { Id = "truck_light_01", DialKmh = 160, DialRpm = 4000, Name = "Savanna 4x2 Light Truck", Class = "truck", Existing = true, PowerKw = 135, TorqueNm = 900, MassKg = 4200, TopSpeedKmh = 110, Gears = new[] { 3.9f, 2.3f, 1.5f, 1.0f, 0.8f }, ReverseRatio = 3.6f, FinalDrive = 4.1f, BrakeTorqueNm = 4500, MaxSteerDeg = 32, FuelL = 120, BurnLPerKm = 0.22f, CargoKg = 4000 },
            new VehicleSpec { Id = "truck_medium_01", DialKmh = 160, DialRpm = 4000, Name = "Harmattan 6x2 Medium Truck", Class = "truck", Existing = true, PowerKw = 210, TorqueNm = 1400, MassKg = 8500, TopSpeedKmh = 100, Gears = new[] { 4.5f, 2.8f, 1.8f, 1.2f, 0.9f, 0.75f }, ReverseRatio = 4f, FinalDrive = 4.6f, BrakeTorqueNm = 7500, MaxSteerDeg = 28, FuelL = 250, BurnLPerKm = 0.32f, CargoKg = 9000 },
            new VehicleSpec { Id = "bus_city_01", DialKmh = 140, DialRpm = 4000, Name = "Danfo City Bus", Class = "bus", Existing = true, PowerKw = 165, TorqueNm = 1100, MassKg = 9500, TopSpeedKmh = 90, Gears = new[] { 3.9f, 2.3f, 1.5f, 1.0f, 0.8f }, ReverseRatio = 3.8f, FinalDrive = 4.4f, BrakeTorqueNm = 6500, MaxSteerDeg = 30, FuelL = 180, BurnLPerKm = 0.28f, Seats = 40 },
            new VehicleSpec { Id = "car_sport_01", Name = "Zuma GT", Class = "car", PowerKw = 540, TorqueNm = 830, MassKg = 1480, TopSpeedKmh = 315, Gears = new[] { 3.2f, 2.15f, 1.6f, 1.25f, 1.0f, 0.82f }, ReverseRatio = 3.1f, FinalDrive = 3.55f, BrakeTorqueNm = 3600, MaxSteerDeg = 33, FuelL = 72, BurnLPerKm = 0.14f, Seats = 2,
                IdleRpm = 900, MaxRpm = 8200, UpshiftRpm = 7400, DownshiftRpm = 3600, Grip = 2.7f, SideGrip = 2.7f, SuspensionHz = 2.0f, SuspensionTravelM = 0.18f, CentreOfMassY = 0.42f, DialKmh = 320, DialRpm = 9000 },
            new VehicleSpec { Id = "car_saloon_01", Name = "Zuma Saloon", Class = "car", PowerKw = 150, TorqueNm = 245, MassKg = 1520, TopSpeedKmh = 210, Gears = new[] { 3.55f, 2.05f, 1.4f, 1.08f, 0.86f, 0.7f }, ReverseRatio = 3.3f, FinalDrive = 3.9f, BrakeTorqueNm = 2800, MaxSteerDeg = 36, FuelL = 60, BurnLPerKm = 0.08f, Seats = 5,
                IdleRpm = 750, MaxRpm = 6600, UpshiftRpm = 6000, DownshiftRpm = 2600, Grip = 1.6f, SideGrip = 1.8f, SuspensionHz = 1.5f, SuspensionTravelM = 0.22f, CentreOfMassY = 0.48f, DialKmh = 240, DialRpm = 8000 },
            new VehicleSpec { Id = "car_hatch_01", Name = "Tarmac Hatch", Class = "car", PowerKw = 82, TorqueNm = 150, MassKg = 1120, TopSpeedKmh = 180, Gears = new[] { 3.6f, 2.0f, 1.4f, 1.05f, 0.85f }, ReverseRatio = 3.4f, FinalDrive = 4.1f, BrakeTorqueNm = 2200, MaxSteerDeg = 37, FuelL = 45, BurnLPerKm = 0.06f, Seats = 5,
                IdleRpm = 800, MaxRpm = 6200, UpshiftRpm = 5700, DownshiftRpm = 2500, Grip = 1.5f, SideGrip = 1.7f, SuspensionHz = 1.6f, SuspensionTravelM = 0.20f, CentreOfMassY = 0.50f, DialKmh = 220, DialRpm = 7000 },
            new VehicleSpec { Id = "car_lux_01", Name = "Obudu Regent", Class = "car", PowerKw = 320, TorqueNm = 620, MassKg = 1980, TopSpeedKmh = 250, Gears = new[] { 4.4f, 2.7f, 1.8f, 1.3f, 1.0f, 0.78f }, ReverseRatio = 3.6f, FinalDrive = 3.0f, BrakeTorqueNm = 4000, MaxSteerDeg = 36, FuelL = 80, BurnLPerKm = 0.13f, Seats = 5,
                IdleRpm = 650, MaxRpm = 6200, UpshiftRpm = 5600, DownshiftRpm = 2500, Grip = 1.8f, SideGrip = 2.0f, SuspensionHz = 1.3f, SuspensionTravelM = 0.24f, CentreOfMassY = 0.5f, DialKmh = 280, DialRpm = 8000 },
            new VehicleSpec { Id = "car_coupe_01", Name = "Zuma RS", Class = "car", PowerKw = 300, TorqueNm = 460, MassKg = 1430, TopSpeedKmh = 280, Gears = new[] { 3.5f, 2.25f, 1.6f, 1.25f, 1.0f, 0.82f }, ReverseRatio = 3.3f, FinalDrive = 3.45f, BrakeTorqueNm = 3600, MaxSteerDeg = 35, FuelL = 64, BurnLPerKm = 0.12f, Seats = 4,
                IdleRpm = 850, MaxRpm = 8000, UpshiftRpm = 7300, DownshiftRpm = 3500, Grip = 2.0f, SideGrip = 2.2f, SuspensionHz = 1.9f, SuspensionTravelM = 0.17f, CentreOfMassY = 0.43f, DialKmh = 320, DialRpm = 9000 },
            new VehicleSpec { Id = "suv_family_01", Name = "Obudu Highland", Class = "car", PowerKw = 205, TorqueNm = 350, MassKg = 1980, TopSpeedKmh = 200, Gears = new[] { 4.1f, 2.4f, 1.6f, 1.15f, 0.88f, 0.7f }, ReverseRatio = 3.7f, FinalDrive = 3.8f, BrakeTorqueNm = 3500, MaxSteerDeg = 37, FuelL = 72, BurnLPerKm = 0.11f, Seats = 7,
                IdleRpm = 700, MaxRpm = 6500, UpshiftRpm = 5900, DownshiftRpm = 2500, Grip = 1.55f, SideGrip = 1.7f, SuspensionHz = 1.45f, SuspensionTravelM = 0.25f, CentreOfMassY = 0.6f, DialKmh = 240, DialRpm = 8000 },
            new VehicleSpec { Id = "van_family_01", Name = "Zuma Family", Class = "car", PowerKw = 160, TorqueNm = 300, MassKg = 1950, TopSpeedKmh = 185, Gears = new[] { 4.0f, 2.3f, 1.5f, 1.1f, 0.85f }, ReverseRatio = 3.7f, FinalDrive = 3.9f, BrakeTorqueNm = 3300, MaxSteerDeg = 37, FuelL = 76, BurnLPerKm = 0.11f, Seats = 7,
                IdleRpm = 700, MaxRpm = 6000, UpshiftRpm = 5500, DownshiftRpm = 2300, Grip = 1.5f, SideGrip = 1.6f, SuspensionHz = 1.45f, SuspensionTravelM = 0.23f, CentreOfMassY = 0.58f, DialKmh = 220, DialRpm = 7000 },
            new VehicleSpec { Id = "pickup_01", Name = "Sahel Hauler", Class = "car", PowerKw = 125, TorqueNm = 400, MassKg = 2050, TopSpeedKmh = 175, Gears = new[] { 4.3f, 2.4f, 1.55f, 1.12f, 0.86f }, ReverseRatio = 4.0f, FinalDrive = 3.9f, BrakeTorqueNm = 3600, MaxSteerDeg = 36, FuelL = 80, BurnLPerKm = 0.1f, Seats = 5,
                IdleRpm = 750, MaxRpm = 4600, UpshiftRpm = 4000, DownshiftRpm = 1800, Grip = 1.5f, SideGrip = 1.6f, SuspensionHz = 1.5f, SuspensionTravelM = 0.28f, CentreOfMassY = 0.62f, DialKmh = 220, DialRpm = 6000 },
            new VehicleSpec { Id = "suv_sahel_01", Name = "Sahel 4x4", Class = "car", PowerKw = 170, TorqueNm = 500, MassKg = 2300, TopSpeedKmh = 180, Gears = new[] { 4.2f, 2.35f, 1.5f, 1.12f, 0.85f, 0.7f }, ReverseRatio = 3.9f, FinalDrive = 3.9f, BrakeTorqueNm = 3800, MaxSteerDeg = 36, FuelL = 110, BurnLPerKm = 0.13f, Seats = 5,
                IdleRpm = 700, MaxRpm = 4500, UpshiftRpm = 4000, DownshiftRpm = 1800, Grip = 1.5f, SideGrip = 1.6f, SuspensionHz = 1.35f, SuspensionTravelM = 0.30f, CentreOfMassY = 0.66f, DialKmh = 220, DialRpm = 6000 },
            new VehicleSpec { Id = "van_danfo_01", Name = "Lagos Danfo", Class = "van", PowerKw = 75, TorqueNm = 175, MassKg = 2100, TopSpeedKmh = 125, Gears = new[] { 4.3f, 2.5f, 1.6f, 1.15f, 0.88f }, ReverseRatio = 4.1f, FinalDrive = 4.3f, BrakeTorqueNm = 3000, MaxSteerDeg = 38, FuelL = 60, BurnLPerKm = 0.11f, Seats = 14,
                IdleRpm = 800, MaxRpm = 5400, UpshiftRpm = 4800, DownshiftRpm = 2100, Grip = 1.4f, SideGrip = 1.5f, SuspensionHz = 1.5f, SuspensionTravelM = 0.24f, CentreOfMassY = 0.62f, DialKmh = 160, DialRpm = 6000 },
            // the heads of the long trucks (tools/blender/vehicle_kit/tractor.py). The 480 has the id and the figures it already has in the live catalogue (480 HP, 2,300 Nm, 6x4, 12 gears, 1,200 litres).
            // The engine follows the number in the name: town heads 40 and 60 (340 and 400 HP), road heads 440, 460, 480 (their number is their HP), long noses 560 and 620 (the same, and the strongest).
            new VehicleSpec { Id = "aro_titan_40", Name = "ARO Titan 40", Class = "truck", Head = true, PowerKw = 250, TorqueNm = 1700, MassKg = 7000, TopSpeedKmh = 105, Gears = (float[])Twelve.Clone(), ReverseRatio = 11.0f, FinalDrive = 2.85f, BrakeTorqueNm = 9800, MaxSteerDeg = 42, FuelL = 600, BurnLPerKm = 0.34f, CargoKg = 30000,
                IdleRpm = 600, MaxRpm = 2300, UpshiftRpm = 1750, DownshiftRpm = 1050, Grip = 1.6f, SideGrip = 1.9f, SuspensionHz = 1.6f, SuspensionTravelM = 0.26f, CentreOfMassY = 0.95f, DialKmh = 160, DialRpm = 3000, SteerWheelDeg = 130f },
            new VehicleSpec { Id = "aro_titan_60", Name = "ARO Titan 60", Class = "truck", Head = true, PowerKw = 294, TorqueNm = 1950, MassKg = 9000, TopSpeedKmh = 110, Gears = (float[])Twelve.Clone(), ReverseRatio = 11.0f, FinalDrive = 2.9f, BrakeTorqueNm = 8400, MaxSteerDeg = 42, FuelL = 1200, BurnLPerKm = 0.35f, CargoKg = 32000,
                IdleRpm = 600, MaxRpm = 2300, UpshiftRpm = 1750, DownshiftRpm = 1050, Grip = 1.6f, SideGrip = 1.9f, SuspensionHz = 1.6f, SuspensionTravelM = 0.26f, CentreOfMassY = 1.0f, DialKmh = 160, DialRpm = 3000, SteerWheelDeg = 130f },
            new VehicleSpec { Id = "aro_titan_440", Name = "ARO Titan 440", Class = "truck", Head = true, PowerKw = 324, TorqueNm = 2100, MassKg = 7300, TopSpeedKmh = 115, Gears = (float[])Twelve.Clone(), ReverseRatio = 11.0f, FinalDrive = 2.85f, BrakeTorqueNm = 9800, MaxSteerDeg = 42, FuelL = 800, BurnLPerKm = 0.36f, CargoKg = 34000,
                IdleRpm = 600, MaxRpm = 2300, UpshiftRpm = 1750, DownshiftRpm = 1050, Grip = 1.6f, SideGrip = 1.9f, SuspensionHz = 1.6f, SuspensionTravelM = 0.26f, CentreOfMassY = 0.95f, DialKmh = 160, DialRpm = 3000, SteerWheelDeg = 130f },
            new VehicleSpec { Id = "aro_titan_460", Name = "ARO Titan 460", Class = "truck", Head = true, PowerKw = 338, TorqueNm = 2200, MassKg = 8900, TopSpeedKmh = 118, Gears = (float[])Twelve.Clone(), ReverseRatio = 11.0f, FinalDrive = 2.9f, BrakeTorqueNm = 8200, MaxSteerDeg = 42, FuelL = 1000, BurnLPerKm = 0.37f, CargoKg = 38000,
                IdleRpm = 600, MaxRpm = 2300, UpshiftRpm = 1750, DownshiftRpm = 1050, Grip = 1.6f, SideGrip = 1.9f, SuspensionHz = 1.6f, SuspensionTravelM = 0.26f, CentreOfMassY = 1.0f, DialKmh = 160, DialRpm = 3000, SteerWheelDeg = 130f },
            new VehicleSpec { Id = "aro_titan_480", Name = "ARO Titan 480", Class = "truck", Head = true, PowerKw = 353, TorqueNm = 2300, MassKg = 9200, TopSpeedKmh = 120, Gears = (float[])Twelve.Clone(), ReverseRatio = 11.0f, FinalDrive = 2.9f, BrakeTorqueNm = 8400, MaxSteerDeg = 42, FuelL = 1200, BurnLPerKm = 0.38f, CargoKg = 40000,
                IdleRpm = 600, MaxRpm = 2300, UpshiftRpm = 1750, DownshiftRpm = 1050, Grip = 1.6f, SideGrip = 1.9f, SuspensionHz = 1.6f, SuspensionTravelM = 0.26f, CentreOfMassY = 1.0f, DialKmh = 160, DialRpm = 3000, SteerWheelDeg = 130f },
            new VehicleSpec { Id = "aro_titan_560", Name = "ARO Titan 560", Class = "truck", Head = true, PowerKw = 412, TorqueNm = 2700, MassKg = 9600, TopSpeedKmh = 128, Gears = (float[])Twelve.Clone(), ReverseRatio = 11.0f, FinalDrive = 2.9f, BrakeTorqueNm = 8400, MaxSteerDeg = 45, FuelL = 1200, BurnLPerKm = 0.42f, CargoKg = 43000,
                IdleRpm = 600, MaxRpm = 2300, UpshiftRpm = 1750, DownshiftRpm = 1050, Grip = 1.6f, SideGrip = 1.9f, SuspensionHz = 1.6f, SuspensionTravelM = 0.26f, CentreOfMassY = 1.0f, DialKmh = 180, DialRpm = 3000, SteerWheelDeg = 130f },
            new VehicleSpec { Id = "aro_titan_620", Name = "ARO Titan 620", Class = "truck", Head = true, PowerKw = 456, TorqueNm = 3000, MassKg = 9500, TopSpeedKmh = 135, Gears = (float[])Twelve.Clone(), ReverseRatio = 11.0f, FinalDrive = 2.9f, BrakeTorqueNm = 8400, MaxSteerDeg = 45, FuelL = 1200, BurnLPerKm = 0.41f, CargoKg = 46000,
                IdleRpm = 600, MaxRpm = 2300, UpshiftRpm = 1750, DownshiftRpm = 1050, Grip = 1.6f, SideGrip = 1.9f, SuspensionHz = 1.6f, SuspensionTravelM = 0.26f, CentreOfMassY = 1.0f, DialKmh = 180, DialRpm = 3000, SteerWheelDeg = 130f },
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
