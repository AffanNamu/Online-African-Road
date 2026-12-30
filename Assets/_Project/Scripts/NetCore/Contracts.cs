using System;
using System.Collections.Generic;
using System.Linq;

namespace ARO.NetCore
{
    // Contracts between cities for the long trucks (docs/CONTRACTS.md; owner's directive of 2026-12-27, part E). Pure: the offers, what they pay, when they are late, what the cargo is worth after a hard drive.
    // The server's own functions (supabase/migrations/20261229000001_intercity_contracts.sql) decide what is really paid, with the same numbers: ContractTests reads both.

    /// <summary>How far a contract goes: inside one map, to a neighbour city or two, or across the country.</summary>
    public enum ContractClass { City, Regional, LongHaul }

    /// <summary>What long trucks carry. `Name` is the name on the job board (supabase cargo_types.name), from which the body and the load follow (TrailerCatalog.ForCargo).</summary>
    public sealed class ContractCargo
    {
        public string Name, Image; public int MinKg, MaxKg; public bool Fragile, Special;
        public ContractCargo(string name, string image, int min, int max, bool fragile = false, bool special = false) { Name = name; Image = image; MinKg = min; MaxKg = max; Fragile = fragile; Special = special; }
    }

    /// <summary>A place a contract starts or ends: the depot of a map (NetCore/StartPlaces), in the coordinates of that map.</summary>
    [Serializable] public sealed class ContractPlace { public string route, name; public float x, z; }
    /// <summary>The end of a road that leads on to another map, in the coordinates of this one.</summary>
    [Serializable] public sealed class ContractGate { public string link, route; public float x, z; }
    /// <summary>Resources/WorldMap/contract_places.json: where the depots and the gates of all maps are, so that a way through maps that are not loaded can be measured. Written from the maps by ContractTests.</summary>
    [Serializable] public sealed class ContractPlaces { public ContractPlace[] depots = new ContractPlace[0]; public ContractGate[] gates = new ContractGate[0]; public ContractPlace Find(string route) { foreach (var d in depots) if (d.route == route) return d; return null; } public ContractGate Gate(string link, string route) { foreach (var g in gates) if (g.link == link && g.route == route) return g; return null; } }

    [Serializable] public sealed class CargoContract
    {
        public string id, fromRoute, toRoute, fromName, toName, cargo; public int kg, maps, minLevel, xp, difficulty; public float roadKm, driveKm, minutes; public long pay; public bool fragile, special, urgent;
        public ContractClass Class => ContractRules.ClassOf(maps, roadKm);
    }

    public static class ContractRules
    {
        // ---- the pay. A road between two cities is not driven in full (the maps are towns, the way between them is a cover and a sign), so its kilometres count a twelfth of those that are driven.
        /// <summary>Streets are longer than the straight line between two places by about this much.</summary>
        public const float Winding = 1.3f;
        public const float RoadShare = 1f / 12f, CoinsPerKm = 60f, FragileMore = 0.25f, SpecialMore = 0.35f, UrgentMore = 0.20f, HeavyFrom = 20000f, HeavyMorePerTonne = 0.012f;
        // ---- time: generous, and only an urgent contract has any
        public const float MinutesPerKm = 2.2f, MinutesToStart = 8f, LatePerMinute = 0.02f, LateLeast = 0.60f;
        // ---- the cargo: what the truck suffers, the load suffers too; fragile loads more
        public const float CargoPerDamage = 1.0f, FragilePerDamage = 2.5f, FreeWear = 5f, CargoLeast = 0.40f;
        public const int RegionalLevel = 2, LongHaulLevel = 4; public const float LongHaulKm = 600f;
        /// <summary>Litres that the road between two cities takes, as a share of what it would really take: enough to feel, never a tank.</summary>
        public const float FuelShare = 1f / 12f, FuelKeptL = 15f;

        public static readonly ContractCargo[] Cargo =
        {
            new ContractCargo("Containers", "containers", 14000, 24000), new ContractCargo("Electronics", "general", 9000, 16000, fragile: true), new ContractCargo("Furniture", "general", 8000, 14000, fragile: true), new ContractCargo("Textiles", "general", 9000, 18000),
            new ContractCargo("Fuel (Diesel)", "tanker", 24000, 33000, special: true), new ContractCargo("Cement Bags", "cement", 22000, 27000), new ContractCargo("Steel Pipes", "pipes", 14000, 18000), new ContractCargo("Agricultural Goods", "food", 16000, 24000), new ContractCargo("Food & Produce", "food", 12000, 20000, fragile: true),
        };
        public static ContractCargo CargoOf(string name) { foreach (var c in Cargo) if (c.Name == name) return c; return null; }

        public static ContractClass ClassOf(int maps, float roadKm) => maps <= 1 || roadKm < 20f ? ContractClass.City : roadKm < LongHaulKm ? ContractClass.Regional : ContractClass.LongHaul;
        public static int LevelFor(ContractClass c) => c == ContractClass.City ? 1 : c == ContractClass.Regional ? RegionalLevel : LongHaulLevel;
        public static int Difficulty(ContractClass c, bool fragile, bool special) => Math.Min(5, 1 + (int)c + (fragile ? 1 : 0) + (special ? 1 : 0));
        /// <summary>The kilometres a contract is paid for: those driven in its maps, and a twelfth of the road between them.</summary>
        public static float PaidKm(float driveKm, float roadKm) => driveKm + roadKm * RoadShare;

        public static long Pay(float driveKm, float roadKm, int kg, bool fragile, bool special, bool urgent)
        {
            double more = 1.0 + (fragile ? FragileMore : 0f) + (special ? SpecialMore : 0f) + (urgent ? UrgentMore : 0f) + Math.Max(0.0, kg - HeavyFrom) / 1000.0 * HeavyMorePerTonne; return (long)(Math.Round(PaidKm(driveKm, roadKm) * CoinsPerKm * more / 10.0, MidpointRounding.AwayFromZero) * 10);
        }
        public static int Xp(float driveKm, float roadKm, int difficulty) => (int)Math.Ceiling(PaidKm(driveKm, roadKm) * (5 + difficulty * 2));
        /// <summary>Minutes until an urgent contract is late; 0 for one without a time.</summary>
        public static float Minutes(float driveKm, bool urgent) => urgent ? (float)Math.Ceiling(MinutesToStart + driveKm * MinutesPerKm) : 0f;

        /// <summary>The share of the pay that is left when it comes `lateMin` minutes late: two in a hundred for every minute begun, never less than sixty in a hundred.</summary>
        public static float LateShare(float lateMin) => lateMin <= 0f ? 1f : Math.Max(LateLeast, 1f - LatePerMinute * (float)Math.Ceiling(lateMin));
        /// <summary>The cargo in percent after the truck took `damage` percent more on the way.</summary>
        public static float CargoPercent(float damage, bool fragile) => Math.Max(0f, 100f - Math.Max(0f, damage) * (fragile ? FragilePerDamage : CargoPerDamage));
        /// <summary>The share of the pay for cargo in that state: a few scratches are nobody's business, below that it falls with the cargo, never under forty in a hundred.</summary>
        public static float CargoShare(float cargoPercent) => cargoPercent >= 100f - FreeWear ? 1f : Math.Max(CargoLeast, cargoPercent / (100f - FreeWear));
        public static long Paid(long pay, float lateMin, float cargoPercent) => (long)Math.Round(pay * (double)LateShare(lateMin) * CargoShare(cargoPercent), MidpointRounding.AwayFromZero);

        /// <summary>Litres left after the road between two maps; the tank is never run dry behind the cover.</summary>
        public static float FuelAfter(float litres, float km, float burnPerKm) => Math.Max(Math.Min(litres, FuelKeptL), litres - km * burnPerKm * FuelShare);
    }

    /// <summary>The offers of one depot. Real ones come from the server; these are made by the same rules for a drive without one (a test page), the same for everybody for as long as `round` stands.</summary>
    public static class ContractBoard
    {
        public const int Offers = 6;

        /// <summary>The kilometres driven inside the maps of a way: from the depot to the first gate, from gate to gate, from the last one to the other depot, and a little more, because streets wind. -1 when a place is not known.</summary>
        public static float DriveKm(ContractPlaces all, string from, string to, IReadOnlyList<Gate> way)
        {
            var a = all.Find(from); var z = all.Find(to); if (a == null || z == null) return -1f; float x = a.x, y = a.z; double m = 0; double D(float px, float pz) => Math.Sqrt((px - x) * (double)(px - x) + (pz - y) * (double)(pz - y));
            foreach (var g in way) { var o = all.Gate(g.Link.id, g.Here.route); var i = all.Gate(g.Link.id, g.There.route); if (o == null || i == null) return -1f; m += D(o.x, o.z); x = i.x; y = i.z; } m += D(z.x, z.z); return (float)Math.Round(m / 1000.0 * ContractRules.Winding, 1, MidpointRounding.AwayFromZero);
        }

        public static List<CargoContract> For(string route, ContractPlaces all, RoadNetwork net, int round, int offers = Offers)
        {
            var l = new List<CargoContract>(); var here = all != null ? all.Find(route) : null; if (here == null || net == null) return l; uint s = Hash(here.route) ^ (uint)round * 2654435761u; float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; if (s == 0) s = 1; return (s & 0xffffff) / 16777216f; } for (int i = 0; i < 4; i++) Next();
            var to = new List<(ContractPlace p, List<Gate> way, float km)>(); foreach (var p in all.depots) { if (p.route == here.route) continue; var way = net.Way(here.route, p.route); if (way == null || way.Count == 0) continue; float km = 0f; foreach (var g in way) km += g.Link.km; to.Add((p, way, km)); }
            if (to.Count == 0) return l; to = to.OrderBy(q => q.km).ThenBy(q => q.p.route, StringComparer.Ordinal).ToList(); var used = new HashSet<string>(); int cargo = (int)(Next() * ContractRules.Cargo.Length);
            for (int i = 0; i < offers * 6 && l.Count < offers; i++)
            {   // near, middle and far take turns, so that a new driver and an old hand both find something
                int third = Math.Max(1, (to.Count + 2) / 3), k = Math.Min(to.Count - 1, (l.Count % 3) * third + (int)(Next() * third)); var q = to[k]; var c = ContractRules.Cargo[cargo++ % ContractRules.Cargo.Length]; if (!used.Add(q.p.route + "|" + c.Name)) continue;
                bool urgent = Next() < 0.34f; int kg = (int)Math.Round((c.MinKg + (c.MaxKg - c.MinKg) * Next()) / 500f) * 500; l.Add(Make($"{here.route}-{round}-{l.Count + 1}", here, q.p, q.way.Count + 1, q.km, DriveKm(all, here.route, q.p.route, q.way), c, kg, urgent));
            }
            return l;
        }

        public static CargoContract Make(string id, ContractPlace from, ContractPlace to, int maps, float km, float drive, ContractCargo c, int kg, bool urgent)
        {
            var cls = ContractRules.ClassOf(maps, km); int d = ContractRules.Difficulty(cls, c.Fragile, c.Special);
            return new CargoContract { id = id, fromRoute = from.route, toRoute = to.route, fromName = from.name, toName = to.name, driveKm = drive, cargo = c.Name, kg = kg, maps = maps, roadKm = km, fragile = c.Fragile, special = c.Special, urgent = urgent, difficulty = d, minLevel = ContractRules.LevelFor(cls), minutes = ContractRules.Minutes(drive, urgent), pay = ContractRules.Pay(drive, km, kg, c.Fragile, c.Special, urgent), xp = ContractRules.Xp(drive, km, d) };
        }
        static uint Hash(string s) { uint h = 2166136261; foreach (char c in s ?? "") { h ^= c; h *= 16777619; } return h == 0 ? 1 : h; }
    }

    /// <summary>A contract on its way. It outlives the change of a map (Game/ContractDesk keeps it), so everything it needs is in it: which body is on, when it was loaded, how the truck was then.</summary>
    [Serializable] public sealed class ContractRun
    {
        public CargoContract contract; public string assignment; public bool loaded; public double loadedAt; public float damageAtStart, damageOnTheWay; public string body, load; public float loadKg;
        public float LateMinutes(double nowSeconds) => contract == null || !loaded || contract.minutes <= 0f ? 0f : (float)((nowSeconds - loadedAt) / 60.0) - contract.minutes;
        public float CargoPercent(float damageNow) => ContractRules.CargoPercent(Math.Max(0f, damageNow - damageAtStart), contract != null && contract.fragile);
        public long PaysNow(double nowSeconds, float damageNow) => contract == null ? 0 : ContractRules.Paid(contract.pay, LateMinutes(nowSeconds), CargoPercent(damageNow));
        /// <summary>"12 min left", "3 min late" or "" for a contract without a time.</summary>
        public string Clock(double nowSeconds) { if (contract == null || !loaded || contract.minutes <= 0f) return ""; float l = LateMinutes(nowSeconds); return l <= 0f ? Math.Max(1, (int)Math.Ceiling(-l)) + " min left" : (int)Math.Ceiling(l) + " min late"; }
    }
}
