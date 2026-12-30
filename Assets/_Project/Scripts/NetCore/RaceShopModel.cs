using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ARO.NetCore
{
    /// <summary>
    /// What cars and engines cost, in game coins. The test shop charges these; a player's real garage is charged by the database (20261228000002_races_and_garage.sql), where nobody's phone can change a price, and RaceServerTests keeps the two equal.
    /// The scale is the live game's: a job pays about 85 coins for a minute of driving, a small van costs 38,000.
    /// </summary>
    public static class RacePrices
    {
        /// <summary>The car every new racer owns. It can win the first race with one engine step, which the starting coins pay for.</summary>
        public const string Starter = "car_hatch_01";
        public const int StartCoins = 5000;
        /// <summary>The lorry every player owns.</summary>
        public const string StarterTruck = "truck_light_01";
        static readonly Dictionary<string, int> _cars = new Dictionary<string, int>
        {
            ["van_danfo_01"] = 14000, ["car_hatch_01"] = 15000, ["pickup_01"] = 20000, ["car_saloon_01"] = 24000, ["van_family_01"] = 28000, ["suv_sahel_01"] = 36000, ["suv_family_01"] = 48000,
            ["car_coupe_01"] = 85000, ["car_lux_01"] = 100000, ["car_sport_01"] = 150000,
            ["truck_light_01"] = 40000, ["bus_city_01"] = 45000, ["truck_medium_01"] = 60000, ["aro_titan_40"] = 80000, ["aro_titan_60"] = 84000, ["aro_titan_440"] = 88000, ["aro_titan_460"] = 92000, ["aro_titan_480"] = 95000, ["aro_titan_560"] = 110000, ["aro_titan_620"] = 120000,
        };
        /// <summary>The lorries and buses of the shop: those of the price list that this build of the game has (the long Aro Titans come with their own branch).</summary>
        public static string[] Trucks => _cars.Keys.Where(k => { var v = VehicleCatalog.Find(k); return v != null && RaceTune.Heavy(v); }).OrderBy(k => VehicleCatalog.Find(k).PowerKw).ToArray();
        static readonly float[] Share = { 0f, 0.10f, 0.20f, 0.35f };
        public static int Car(string id) => _cars.TryGetValue(id ?? "", out var p) ? p : -1;
        /// <summary>The price of one engine step (0 = the engine the car came with). Steps are bought in order.</summary>
        public static int Engine(string carId, int stage) { int car = Car(carId); return car < 0 || stage < 0 || stage >= Share.Length ? -1 : (int)(Math.Round(car * Share[stage] / 100.0, MidpointRounding.AwayFromZero) * 100); }

        /// <summary>About what a job pays for a minute of driving (generate_jobs: 40 + 15 x difficulty a kilometre, at 60 km/h).</summary>
        public const float JobCoinsPerMinute = 85f;
        /// <summary>How long a price takes to earn by driving jobs, in words.</summary>
        public static string DrivingTime(int coins)
        {
            float min = coins / JobCoinsPerMinute; if (min < 7.5f) return "5 minutes"; if (min < 55f) return ((int)Math.Round(min / 5f) * 5) + " minutes";
            float h = min / 60f; string n = h < 9.5f ? (Math.Round(h * 2f) / 2f).ToString("0.#", CultureInfo.InvariantCulture) : Math.Round(h).ToString("0", CultureInfo.InvariantCulture); return n == "1" ? "1 hour" : n + " hours";
        }
    }

    /// <summary>Coins for money. Prices in kobo and cents, as payment companies count them. Coins are for the game only: they are never paid out, given to another player or staked on a race.</summary>
    public sealed class CoinPack
    {
        public string Id, Name; public int Coins, Kobo, Cents;
        public string Naira => "\u20A6" + (Kobo / 100).ToString("N0", CultureInfo.InvariantCulture);
        public string Dollars => "$" + (Cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);
        /// <summary>How many more coins this pack gives for the same money than the smallest one, in per cent.</summary>
        public int ExtraPercent { get { var first = CoinPacks.All[0]; return (int)Math.Round(((double)Coins / Kobo) / ((double)first.Coins / first.Kobo) * 100 - 100); } }
    }

    public static class CoinPacks
    {
        static readonly CoinPack[] _all =
        {
            new CoinPack { Id = "coins_5k", Name = "Pocket", Coins = 5000, Kobo = 500_00, Cents = 0_99 },
            new CoinPack { Id = "coins_17k", Name = "Glovebox", Coins = 16500, Kobo = 1500_00, Cents = 2_99 },
            new CoinPack { Id = "coins_48k", Name = "Boot full", Coins = 48000, Kobo = 4000_00, Cents = 6_99 },
            new CoinPack { Id = "coins_130k", Name = "Truckload", Coins = 130000, Kobo = 10000_00, Cents = 17_99 },
        };
        public static IReadOnlyList<CoinPack> All => _all;
        public static CoinPack Find(string id) => _all.FirstOrDefault(p => p.Id == id);
        /// <summary>The most one player can spend in a day, so that nobody (a child on a parent's phone above all) spends a fortune at once.</summary>
        public const int DayLimitKobo = 20000_00;
    }

    /// <summary>What a finished race pays. The full prize once a day for each race, and a little for taking part, a limited number of times a day.</summary>
    public struct RacePay
    {
        public int Prize, TakingPart; public int Total => Prize + TakingPart; public string Why;
        /// <summary>A time trial: is this the best time so far, what is the best one, and the place in the ranking of the month (0 = not known).</summary>
        public bool Record; public float Best; public int Rank;
        /// <summary>The server has not answered yet.</summary>
        public bool Pending;
    }

    /// <summary>The seasons of the time trial: one calendar month, one ranking for each class of engine.</summary>
    public static class RaceSeasons
    {
        public const int MinRacers = 3;
        /// <summary>What a place in a class pays when the month is over.</summary>
        public static int Prize(int rank) => rank == 1 ? 10000 : rank == 2 ? 6000 : rank == 3 ? 3000 : rank > 3 && rank <= 10 ? 1000 : 0;
        public static string Id(DateTime utc) => utc.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        public static string Before(string season) => DateTime.TryParseExact(season + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? Id(d.AddMonths(-1)) : season;
        /// <summary>"December 2026".</summary>
        public static string Name(string season) => DateTime.TryParseExact(season + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("MMMM yyyy", CultureInfo.InvariantCulture) : season ?? "";
        /// <summary>"3 days left", counted from now to the first of next month (UTC, as the server does).</summary>
        public static string Left(DateTime utc) { var end = new DateTime(utc.Year, utc.Month, 1).AddMonths(1); var t = end - utc; int days = (int)Math.Floor(t.TotalDays), hours = Math.Max(1, (int)Math.Floor(t.TotalHours)); return days > 1 ? days + " days left" : days == 1 ? "1 day left" : hours == 1 ? "1 hour left" : hours + " hours left"; }
    }

    public static class RacePrizes
    {
        public const int TakingPart = 150, PaidRacesADay = 20;
        /// <summary>First place the whole prize, second half, third a quarter.</summary>
        public static int For(RaceEvent e, int place) => place == 1 ? e.Prize : place == 2 ? e.Prize / 2 : place == 3 ? e.Prize / 4 : 0;
    }

    /// <summary>
    /// A player's coins and vehicles as the race garage shows them. Two kinds. TEST COINS: kept on this device, for trying the shop; they follow the rules the server keeps (one step at a time, never below nothing, a
    /// prize once a day) but are not the player's wallet, and nothing of them reaches the server. REAL (FromServer): a copy of what the player's account holds; only the server changes it, so buying and selling here is refused.
    /// </summary>
    public sealed class TestPurse
    {
        public int Coins { get; private set; } = RacePrices.StartCoins;
        readonly SortedDictionary<string, int> _cars = new SortedDictionary<string, int>(StringComparer.Ordinal) { [RacePrices.Starter] = 0, [RacePrices.StarterTruck] = 0 };
        readonly SortedDictionary<string, VehicleStyle> _looks = new SortedDictionary<string, VehicleStyle>(StringComparer.Ordinal);
        readonly SortedDictionary<string, int> _paid = new SortedDictionary<string, int>(StringComparer.Ordinal);         // race -> the prize already paid today
        readonly SortedDictionary<string, float> _best = new SortedDictionary<string, float>(StringComparer.Ordinal);         // engine class -> the best time trial, in seconds
        int _day, _races, _spentKobo;

        /// <summary>What the player's account holds, as the server last said it.</summary>
        public sealed class Held { public string ServerId, Id, SellBlock; public int Stage, SellPrice; public VehicleStyle Look; }
        public bool Real { get; private set; }
        readonly Dictionary<string, Held> _held = new Dictionary<string, Held>(StringComparer.Ordinal);
        public static TestPurse FromServer(int coins, IEnumerable<Held> vehicles)
        {
            var p = new TestPurse { Real = true, Coins = coins }; p._cars.Clear();
            foreach (var h in vehicles) { if (h == null || string.IsNullOrEmpty(h.Id) || p._held.ContainsKey(h.Id)) continue; p._held[h.Id] = h; p._cars[h.Id] = h.Stage; if (h.Look != null && !h.Look.Factory) p._looks[h.Id] = h.Look.Copy(); } return p;
        }
        /// <summary>The vehicle's number in the player's account (null for test vehicles).</summary>
        public string ServerId(string car) => _held.TryGetValue(car ?? "", out var h) ? h.ServerId : null;
        public Held ByServerId(string id) => _held.Values.FirstOrDefault(h => h.ServerId == id);
        const string OnlyServer = "Only the server can change a real garage.";

        /// <summary>What a dealer pays: six tenths of the price, and half of what the engines cost.</summary>
        public int SellPrice(string id)
        {
            if (!Owns(id)) return 0; if (_held.TryGetValue(id, out var h)) return h.SellPrice; int half = 0; for (int s = 1; s <= Stage(id); s++) half += RacePrices.Engine(id, s); return (RacePrices.Car(id) * 60 + half * 50) / 100 / 100 * 100;
        }
        /// <summary>Why a vehicle cannot be sold now: null when it can, "" when it never can (the free ones).</summary>
        public string SellBlock(string id)
        {
            if (!Owns(id) || id == RacePrices.Starter || id == RacePrices.StarterTruck) return ""; if (!_held.TryGetValue(id, out var h) || string.IsNullOrEmpty(h.SellBlock)) return null;
            switch (h.SellBlock) { case "starter_vehicle": return ""; case "vehicle_on_job": return "It is on a job. Finish the job first."; case "vehicle_on_route": return "It is on a bus route. Finish the route first."; case "in_convoy_drive": return "Your convoy is driving. Sell it afterwards."; default: return "It cannot be sold now."; }
        }
        public string Sell(string id)
        {
            if (Real) return OnlyServer; if (!Owns(id)) return "It is not yours."; string no = SellBlock(id); if (no != null) return no == "" ? "Your first vehicle stays with you." : no; Coins += SellPrice(id); _cars.Remove(id); _looks.Remove(id); return null;
        }
        /// <summary>The best time trial on this device in a class of engines, in seconds; 0 = none yet.</summary>
        public float Best(string engineClass) => _best.TryGetValue(engineClass ?? "", out var t) ? t : 0f;

        public bool Owns(string car) => _cars.ContainsKey(car ?? "");
        public int Stage(string car) => _cars.TryGetValue(car ?? "", out var s) ? s : 0;
        /// <summary>The cars this player can race.</summary>
        public IEnumerable<string> Cars => _cars.Keys.Where(c => Array.IndexOf(RaceEvents.Cars, c) >= 0);
        /// <summary>How the player's own vehicle looks (a copy).</summary>
        public VehicleStyle Look(string car) => _looks.TryGetValue(car ?? "", out var l) ? l.Copy() : new VehicleStyle();
        /// <summary>Pays for a new look and keeps it.</summary>
        public string BuyLook(string id, VehicleStyle to)
        {
            if (Real) return OnlyServer; if (!Owns(id)) return "Buy it first."; var now = Look(id); if (now.Same(to)) return "It looks like that already."; if (to.Wheels != "" && !VehicleStyles.TakesWheels(VehicleCatalog.Find(id))) return "This one keeps its own wheels.";
            int price = VehicleStyles.Price(id, now, to); if (Coins < price) return Short(price); Coins -= price; if (to.Factory) _looks.Remove(id); else _looks[id] = to.Copy(); return null;
        }
        void Day(int day) { if (day == _day) return; _day = day; _races = 0; _spentKobo = 0; _paid.Clear(); }

        /// <summary>Buys a car. Returns what is wrong, or null.</summary>
        public string BuyCar(string id)
        {
            if (Real) return OnlyServer; int price = RacePrices.Car(id); if (price < 0) return "That car is not for sale."; if (Owns(id)) return "That car is yours already."; if (Coins < price) return Short(price);
            Coins -= price; _cars[id] = 0; return null;
        }

        /// <summary>Buys the next engine step of a car.</summary>
        public string BuyEngine(string id, int stage)
        {
            if (Real) return OnlyServer; if (!Owns(id)) return "Buy the car first."; int now = Stage(id), price = RacePrices.Engine(id, stage); if (price < 0) return "There is no such engine.";
            if (stage <= now) return "That engine is in your car already."; if (stage > now + 1) return "The " + EngineUpgrades.Get(now + 1).Name + " engine comes first."; if (Coins < price) return Short(price);
            Coins -= price; _cars[id] = stage; return null;
        }
        string Short(int price) => "You need " + (price - Coins).ToString("N0", CultureInfo.InvariantCulture) + " more coins.";

        /// <summary>A coin pack in the test shop: the coins come at once and no money is taken.</summary>
        public string AddPack(CoinPack p, int day)
        {
            if (Real) return "Coin packs are not on sale."; if (p == null) return "There is no such pack."; Day(day); if (_spentKobo + p.Kobo > CoinPacks.DayLimitKobo) return "That is over the limit for one day. Try again tomorrow, or win a race.";
            _spentKobo += p.Kobo; Coins += p.Coins; return null;
        }

        /// <summary>A finished time trial on this device: it pays for taking part, and the best time of the class is kept.</summary>
        public RacePay FinishTrial(string engineClass, float seconds, int day)
        {
            Day(day); var pay = new RacePay(); if (_races < RacePrizes.PaidRacesADay) { pay.TakingPart = RacePrizes.TakingPart; _races++; } float had = Best(engineClass); pay.Record = had <= 0f || seconds < had; if (pay.Record) _best[engineClass] = seconds; pay.Best = Best(engineClass);
            pay.Why = pay.Total > 0 ? "For taking part" : "The coins for today are earned."; Coins += pay.Total; return pay;
        }

        /// <summary>A finished race. A better place later the same day pays the difference.</summary>
        public RacePay Finish(RaceEvent e, int place, int day)
        {
            Day(day); int prize = RacePrizes.For(e, place); _paid.TryGetValue(e.Id, out int had); var pay = new RacePay { Prize = Math.Max(0, prize - had) }; if (prize > had) _paid[e.Id] = prize;
            if (_races < RacePrizes.PaidRacesADay) { pay.TakingPart = RacePrizes.TakingPart; _races++; }
            pay.Why = pay.Prize > 0 ? "Prize " + pay.Prize.ToString("N0", CultureInfo.InvariantCulture) + (pay.TakingPart > 0 ? " + " + pay.TakingPart + " for taking part" : "") : pay.TakingPart > 0 ? "For taking part" + (had > 0 ? ". You have today's prize already" : "") : "The coins for today are earned. The prizes come back tomorrow";
            Coins += pay.Total; return pay;
        }

        public string Save() => string.Join("|", "3", Coins.ToString(CultureInfo.InvariantCulture), string.Join(",", _cars.Select(c => c.Key + ":" + c.Value)), _day + "," + _races + "," + _spentKobo, string.Join(",", _paid.Select(c => c.Key + ":" + c.Value)), string.Join(",", _looks.Select(c => c.Key + ":" + c.Value.Save())), string.Join(",", _best.Select(c => c.Key + ":" + c.Value.ToString("0.00", CultureInfo.InvariantCulture))));
        /// <summary>A purse from its saved text; a fresh one if the text is missing or makes no sense.</summary>
        public static TestPurse Load(string text)
        {
            var p = new TestPurse(); var f = (text ?? "").Split('|'); if (!(f.Length == 5 && f[0] == "1" || f.Length == 6 && f[0] == "2" || f.Length == 7 && f[0] == "3") || !int.TryParse(f[1], out int coins) || coins < 0) return p;
            p.Coins = coins; foreach (var c in f[2].Split(',')) { var k = c.Split(':'); if (k.Length == 2 && RacePrices.Car(k[0]) >= 0 && int.TryParse(k[1], out int s) && s >= 0 && s < EngineUpgrades.All.Count) p._cars[k[0]] = s; }
            var d = f[3].Split(','); if (d.Length == 3 && int.TryParse(d[0], out int day) && int.TryParse(d[1], out int races) && int.TryParse(d[2], out int spent)) { p._day = day; p._races = races; p._spentKobo = spent; }
            foreach (var c in f[4].Split(',')) { var k = c.Split(':'); if (k.Length == 2 && RaceEvents.Find(k[0]) != null && int.TryParse(k[1], out int s)) p._paid[k[0]] = s; }
            if (f.Length == 7) foreach (var c in f[6].Split(',')) { var k = c.Split(':'); if (k.Length == 2 && float.TryParse(k[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float t) && t > 0f) p._best[k[0]] = t; }
            if (f.Length >= 6) foreach (var c in f[5].Split(',')) { var k = c.Split(':'); if (k.Length == 2 && p.Owns(k[0])) { var l = VehicleStyle.Load(k[1]); if (!l.Factory) p._looks[k[0]] = l; } } return p;
        }
    }
}
