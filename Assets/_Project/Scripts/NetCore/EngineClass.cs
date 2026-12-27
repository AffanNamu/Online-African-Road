using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>
    /// The class of an engine (owner, 2026-12-26: "based on car number, the engine should be separate ... you have to categorize"). An engine's name is its class and its number, and the number IS its horsepower,
    /// so a higher number is always a stronger engine and a higher class always a faster car. Cars and vans have five classes, trucks and buses three of their own: a lorry's 440 horsepower pull a load, they do not race.
    /// </summary>
    public sealed class EngineClass
    {
        public string Id, Name, Note; public int Level, FromHp; public bool Heavy;
        /// <summary>The class's colour (game palette: from calm white to gold and red).</summary>
        public float R, G, B;
    }

    public static class EngineClasses
    {
        static readonly EngineClass[] _all =
        {
            new EngineClass { Id = "city", Name = "City", Level = 1, FromHp = 0, Note = "Light on fuel, easy to drive", R = 0.72f, G = 0.78f, B = 0.84f },
            new EngineClass { Id = "road", Name = "Road", Level = 2, FromHp = 150, Note = "Strong enough for long roads", R = 0.36f, G = 0.80f, B = 0.55f },
            new EngineClass { Id = "power", Name = "Power", Level = 3, FromHp = 250, Note = "Pulls hard from every speed", R = 0.30f, G = 0.65f, B = 0.98f },
            new EngineClass { Id = "sport", Name = "Sport", Level = 4, FromHp = 400, Note = "Built to be fast", R = 0.98f, G = 0.71f, B = 0.13f },
            new EngineClass { Id = "super", Name = "Super", Level = 5, FromHp = 600, Note = "The most powerful engines in the game", R = 0.96f, G = 0.26f, B = 0.21f },
            new EngineClass { Id = "light", Name = "Light duty", Heavy = true, Level = 1, FromHp = 0, Note = "Deliveries in town", R = 0.72f, G = 0.78f, B = 0.84f },
            new EngineClass { Id = "medium", Name = "Medium duty", Heavy = true, Level = 2, FromHp = 260, Note = "Loads between towns", R = 0.36f, G = 0.80f, B = 0.55f },
            new EngineClass { Id = "heavy", Name = "Heavy duty", Heavy = true, Level = 3, FromHp = 400, Note = "Long trucks with a trailer", R = 0.98f, G = 0.71f, B = 0.13f },
        };
        public static IReadOnlyList<EngineClass> All => _all;
        public static bool IsHeavy(string vehicleClass) => vehicleClass == "truck" || vehicleClass == "bus";
        /// <summary>The class an engine of so many horsepower belongs to (an upgraded engine can climb into the next one).</summary>
        public static EngineClass Of(string vehicleClass, float hp) { bool heavy = IsHeavy(vehicleClass); EngineClass best = null; foreach (var c in _all) if (c.Heavy == heavy && hp >= c.FromHp) best = c; return best; }
        public static EngineClass Of(VehicleSpec s) => s == null ? null : Of(s.Class, s.PowerHp);
        /// <summary>The number of an engine: its horsepower, rounded to ten as engine names are.</summary>
        public static int Number(float hp) => (int)Math.Round(hp / 10f) * 10;
        /// <summary>"Super 730", "City 110", "Medium duty 290".</summary>
        public static string NameOf(string vehicleClass, float hp) => Of(vehicleClass, hp).Name + " " + Number(hp);
        public static string NameOf(VehicleSpec s) => s == null ? "" : NameOf(s.Class, s.PowerHp);
    }
}
