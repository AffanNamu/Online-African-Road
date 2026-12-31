using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>The coin shop's figures (docs/RACES.md). The owner's rule: career progression must be balanced and must not require real-money purchases.</summary>
public class RaceShopTests
{
    static int Hp(string car, int stage) => EngineUpgrades.PowerHp(VehicleCatalog.Find(car), stage);

    [Fact]
    public void EveryCarHasAPriceAndEveryRaceAPrize()
    {
        foreach (var id in RaceEvents.Cars) { Assert.True(RacePrices.Car(id) > 0, id); int last = 0; for (int s = 1; s < 4; s++) { int p = RacePrices.Engine(id, s); Assert.True(p > last && p % 100 == 0, $"{id} {s} {p}"); last = p; } }
        Assert.Equal(new[] { 1500, 3000, 5300 }, Enumerable.Range(1, 3).Select(k => RacePrices.Engine("car_hatch_01", k)).ToArray()); Assert.Equal(29800, RacePrices.Engine("car_coupe_01", 3));       // as docs/RACES.md says
        Assert.Equal(-1, RacePrices.Car("nobody")); Assert.Equal(-1, RacePrices.Engine("car_hatch_01", 4)); int prize = 0; foreach (var e in RaceEvents.All) { Assert.True(e.Prize > prize, e.Id); prize = e.Prize; }
        var byPrice = RaceEvents.Cars.OrderBy(RacePrices.Car).Select(c => Hp(c, 0)).ToList(); for (int i = 2; i < byPrice.Count; i++) Assert.True(byPrice[i] > byPrice[i - 1], "a dearer car has the stronger engine");       // the two smallest cost nearly the same
    }

    [Fact]
    public void ANewPlayerWinsTheirFirstRaceWithTheStartingCoins()
    {
        var p = new TestPurse(); Assert.True(p.Owns(RacePrices.Starter)); Assert.Null(p.BuyEngine(RacePrices.Starter, 1)); Assert.True(p.Coins > 0);
        Assert.True(Hp(RacePrices.Starter, 1) > RaceEvents.All[0].StrongestHp); Assert.True(Hp(RacePrices.Starter, 0) < RaceEvents.All[0].StrongestHp, "the first race teaches what an engine is for");
    }

    [Fact]
    public void ThePurseKeepsItsRules()
    {
        var p = new TestPurse(); Assert.Equal(5000, p.Coins); Assert.NotNull(p.BuyCar("car_sport_01")); Assert.NotNull(p.BuyEngine("car_saloon_01", 1)); Assert.NotNull(p.BuyEngine(RacePrices.Starter, 2)); Assert.NotNull(p.BuyCar(RacePrices.Starter));
        Assert.NotNull(p.BuyCar("x")); Assert.NotNull(p.AddPack(null, 1)); Assert.Equal(5000, p.Coins); Assert.Equal("You need 19,000 more coins.", p.BuyCar("car_saloon_01"));
        Assert.Null(p.AddPack(CoinPacks.Find("coins_48k"), 1)); Assert.Null(p.BuyCar("car_saloon_01")); Assert.Equal(53000 - 24000, p.Coins); Assert.Null(p.BuyEngine("car_saloon_01", 1)); Assert.NotNull(p.BuyEngine("car_saloon_01", 1)); Assert.Equal(1, p.Stage("car_saloon_01"));
        var q = TestPurse.Load(p.Save()); Assert.Equal(p.Save(), q.Save()); Assert.Equal(p.Coins, q.Coins); foreach (var bad in new[] { null, "", "junk", "1|-5|||", "9|1|a:1|1,1,1|" }) Assert.Equal(5000, TestPurse.Load(bad).Coins);
        Assert.False(TestPurse.Load("1|10|car_sport_01:9,x:1|0,0,0|").Owns("car_sport_01"));
    }

    [Fact]
    public void NobodySpendsAFortuneInADay()
    {
        var p = new TestPurse(); var big = CoinPacks.All.Last(); int n = 0; while (p.AddPack(big, 7) == null) n++; Assert.Equal(CoinPacks.DayLimitKobo / big.Kobo, n); Assert.NotNull(p.AddPack(big, 7)); Assert.Null(p.AddPack(big, 8));
    }

    [Fact]
    public void APrizeIsPaidOnceADay()
    {
        var p = new TestPurse(); var e = RaceEvents.Find("street"); Assert.Equal(250 + 150, p.Finish(e, 2, 1).Total); Assert.Equal(250 + 150, p.Finish(e, 1, 1).Total); Assert.Equal(150, p.Finish(e, 1, 1).Total); Assert.Equal(650, p.Finish(e, 1, 2).Total);
        for (int i = 0; i < 40; i++) p.Finish(e, 1, 3); Assert.Equal(0, p.Finish(e, 1, 3).Total); Assert.Equal(300 + 0, p.Finish(RaceEvents.All[0], 1, 3).Total); Assert.Equal(0, RacePrizes.For(e, 4));
    }

    [Fact]
    public void BiggerPacksGiveMoreAndNoneBuysTheTopAtOnce()
    {
        int extra = -1; foreach (var c in CoinPacks.All) { Assert.True(c.ExtraPercent > extra, c.Id); extra = c.ExtraPercent; } Assert.Equal("\u20A61,500", CoinPacks.All[1].Naira); Assert.Equal("$2.99", CoinPacks.All[1].Dollars);
        int kings = RaceEvents.Find("kings").StrongestHp, cheapest = RaceEvents.Cars.SelectMany(c => Enumerable.Range(0, 4).Where(s => Hp(c, s) > kings).Select(s => RacePrices.Car(c) + Enumerable.Range(1, s).Sum(k => RacePrices.Engine(c, k)))).Min();
        Assert.True(CoinPacks.All.Last().Coins < cheapest, $"{cheapest}");
        Assert.Equal("30 minutes", RacePrices.DrivingTime(2400)); Assert.Equal("4.5 hours", RacePrices.DrivingTime(24000)); Assert.Equal("5 minutes", RacePrices.DrivingTime(100)); Assert.Equal("1 hour", RacePrices.DrivingTime(5000));
    }

    [Fact]
    public void EveryVehicleHasItsClass()
    {
        string C(string id, int stage) => EngineClasses.Of(VehicleCatalog.Find(id).Class, Hp(id, stage)).Name;
        Assert.Equal("City", C("car_hatch_01", 0)); Assert.Equal("Road", C("car_hatch_01", 2)); Assert.Equal("Super", C("car_sport_01", 0)); Assert.Equal(EngineClasses.NameOf(VehicleCatalog.Find("car_sport_01")), C("car_sport_01", 0) + " " + Hp("car_sport_01", 0));       // the shop, the garage and the races say the same number
        Assert.Equal(new[] { "City", "Road", "Sport", "Super" }, RaceEvents.All.Select(x => EngineClasses.Of("car", x.StrongestHp).Name).ToArray());
        var trucks = RacePrices.Trucks; Assert.True(trucks.Length >= 3 && trucks[0] == RacePrices.StarterTruck); for (int i = 1; i < trucks.Length; i++) Assert.True(RacePrices.Car(trucks[i]) > RacePrices.Car(trucks[i - 1]), "a dearer truck has the stronger engine: " + trucks[i]);
    }

    [Fact]
    public void ALookIsTriedOnFreeAndPaidOnce()
    {
        var p = new TestPurse(); string car = RacePrices.Starter; Assert.True(p.Look(car).Factory); Assert.Equal(new[] { car }, p.Cars.ToArray()); Assert.True(p.Owns(RacePrices.StarterTruck));
        var want = new VehicleStyle { Paint = "blue", Windows = "dark", Wheels = "mesh", WheelPaint = "gold" }; int price = VehicleStyles.Price(car, p.Look(car), want); Assert.Equal(300 + 200 + 800 + 200, price); Assert.Null(p.BuyLook(car, want)); Assert.Equal(5000 - price, p.Coins); Assert.NotNull(p.BuyLook(car, want));
        want.Paint = "red"; Assert.Equal("blue", p.Look(car).Paint); Assert.Equal(300, VehicleStyles.Price(car, p.Look(car), want)); Assert.Equal("blue/dark/mesh/gold", TestPurse.Load(p.Save()).Look(car).Save()); Assert.Equal(p.Save(), TestPurse.Load(p.Save()).Save());
        Assert.Null(p.BuyLook(car, new VehicleStyle())); Assert.Equal(5000 - price, p.Coins); Assert.True(p.Look(car).Factory); Assert.NotNull(p.BuyLook("car_sport_01", want)); Assert.NotNull(p.BuyLook(RacePrices.StarterTruck, new VehicleStyle { Wheels = "mesh" })); Assert.Null(p.BuyLook(RacePrices.StarterTruck, new VehicleStyle { WheelPaint = "white" }));
        Assert.True(VehicleStyle.Load("nonsense").Factory); Assert.True(VehicleStyle.Load("a/b/c/d").Factory); Assert.Equal("red///", VehicleStyle.Load("red/x/y/z").Save()); Assert.Equal(5000, TestPurse.Load("1|5000|car_hatch_01:0|1,0,0|").Coins);
        foreach (var c in VehicleStyles.Paints.Concat(VehicleStyles.Windows).Concat(VehicleStyles.WheelPaints)) Assert.True(VehicleStyles.TryHex(c.Hex, out _, out _, out _), c.Id); Assert.False(VehicleStyles.TryHex("xyz", out _, out _, out _));
    }

    [Theory]
    [InlineData(1f)] [InlineData(-1f)]
    public void TheWheelsOfTheShopAreWholeWheels(float outward)
    {
        foreach (var w in VehicleStyles.Wheels) foreach (bool near in new[] { true, false })
        {
            var d = WheelBuilder.Build(w.Id, 0.33f, 0.22f, outward, near); int n = d.VertexCount; Assert.Equal(n * 3, d.Nrm.Length); Assert.Equal(n * 4, d.Col.Length); Assert.Equal(n * 4, d.Par.Length); Assert.True(d.Tris.Length % 3 == 0 && d.Tris.All(i => i >= 0 && i < n)); Assert.InRange(d.Tris.Length / 3, 500, near ? 6000 : 2000);
            float far = 0f, wide = 0f; int wrong = 0, painted = 0; for (int i = 0; i < n; i++) { far = Math.Max(far, (float)Math.Sqrt(d.Pos[i * 3 + 1] * d.Pos[i * 3 + 1] + d.Pos[i * 3 + 2] * d.Pos[i * 3 + 2])); wide = Math.Max(wide, Math.Abs(d.Pos[i * 3])); if (d.Par[i * 4 + 2] == 85) painted++; }
            Assert.InRange(far, 0.329f, 0.331f); Assert.InRange(wide, 0.109f, 0.111f); Assert.True(painted > n / 10, w.Id + " takes a colour");
            for (int t = 0; t < d.Tris.Length; t += 3)
            {   // the vehicle files wind their faces against their normals as this hand of axes counts
                float P(int k, int a) => d.Pos[d.Tris[t + k] * 3 + a]; float ux = P(1, 0) - P(0, 0), uy = P(1, 1) - P(0, 1), uz = P(1, 2) - P(0, 2), vx = P(2, 0) - P(0, 0), vy = P(2, 1) - P(0, 1), vz = P(2, 2) - P(0, 2); int q = d.Tris[t] * 3;
                if ((uy * vz - uz * vy) * d.Nrm[q] + (uz * vx - ux * vz) * d.Nrm[q + 1] + (ux * vy - uy * vx) * d.Nrm[q + 2] > 1e-6f) wrong++;
            }
            Assert.Equal(0, wrong);
        }
    }

    /// <summary>A player who never pays: races (and, in the second case, half the time jobs), buys the cheapest thing that wins the next race.</summary>
    [Theory]
    [InlineData(45, 0f, 12, 40, 75)]          // races only: a car that wins the Street race, the City cup, Kings of Kano, in days of 45 minutes
    [InlineData(45, 0.5f, 12, 35, 60)]
    public void EverythingCanBeEarnedWithoutMoney(int minutes, float jobs, int street, int city, int kings)
    {
        var p = new TestPurse(); var won = new Dictionary<string, int>(); int day = 0;
        while (won.Count < RaceEvents.All.Count && day < 400)
        {
            day++; float left = minutes, job = minutes * jobs; left -= job; int earned = (int)(job * RacePrices.JobCoinsPerMinute); p = Add(p, earned);
            Buy(p); string best = p.Cars.OrderByDescending(c => Hp(c, p.Stage(c))).First(); int hp = Hp(best, p.Stage(best));
            foreach (var e in RaceEvents.All.Reverse())
            {
                if (left < 2.5f) break; int place = 1 + e.Rivals.Count(r => Hp(r.VehicleId, r.Stage) > hp); if (place > 3) continue; p.Finish(e, place, day); left -= 2.5f; if (place == 1 && !won.ContainsKey(e.Id)) won[e.Id] = day;
            }
            while (left >= 2.5f) { p.Finish(RaceEvents.All[0], 1, day); left -= 2.5f; }
        }
        string log = string.Join(", ", won.Select(w => w.Key + " day " + w.Value)); Console.WriteLine($"   {minutes} min a day, {jobs:P0} jobs: {log}, coins left {p.Coins}");
        Assert.True(won.Count == 4 && won["danfo"] == 1 && won["street"] <= street && won["city"] <= city && won["kings"] <= kings, log);
        Assert.True(won["street"] >= 3 && won["kings"] >= 20, "and it is still something to work for: " + log);
    }
    [Fact]
    public void AVehicleIsSoldForPartOfItsPrice()
    {
        var p = Add(new TestPurse(), 60000); Assert.Null(p.BuyCar("car_saloon_01")); Assert.Null(p.BuyEngine("car_saloon_01", 1)); Assert.Equal(15600, p.SellPrice("car_saloon_01"));       // 60% of 24,000 and half of 2,400, as supabase/tests/56 pays
        int had = p.Coins; Assert.Null(p.SellBlock("car_saloon_01")); Assert.Null(p.Sell("car_saloon_01")); Assert.Equal(had + 15600, p.Coins); Assert.False(p.Owns("car_saloon_01")); Assert.NotNull(p.Sell("car_saloon_01"));
        foreach (var free in new[] { RacePrices.Starter, RacePrices.StarterTruck }) { Assert.Equal("", p.SellBlock(free)); Assert.NotNull(p.Sell(free)); Assert.True(p.Owns(free)); }
        foreach (var c in RaceEvents.Cars) if (c != RacePrices.Starter) { var q = Add(new TestPurse(), 900000); q.BuyCar(c); int paid = RacePrices.Car(c); for (int s = 0; s < EngineUpgrades.All.Count; s++) { if (s > 0) { Assert.Null(q.BuyEngine(c, s)); paid += RacePrices.Engine(c, s); } Assert.InRange(q.SellPrice(c), 1, paid - 1); } }       // buying and selling never earns
    }

    [Fact]
    public void ATimeTrialKeepsTheBestTimeOfEachClass()
    {
        var p = new TestPurse(); Assert.Equal(0f, p.Best("road")); var a = p.FinishTrial("road", 46.2f, 5); Assert.True(a.Record && a.TakingPart == RacePrizes.TakingPart && a.Prize == 0); var b = p.FinishTrial("road", 46.9f, 5); Assert.False(b.Record); Assert.Equal(46.2f, b.Best); Assert.True(p.FinishTrial("road", 45.1f, 5).Record);
        var q = TestPurse.Load(p.Save()); Assert.Equal(45.1f, q.Best("road"), 2); Assert.Equal(0f, q.Best("sport")); Assert.Equal(p.Coins, q.Coins); for (int i = 0; i < 40; i++) p.FinishTrial("city", 60f, 6); Assert.Equal(q.Coins + RacePrizes.PaidRacesADay * RacePrizes.TakingPart, p.Coins);
        Assert.Same(RaceEvents.Trial, RaceEvents.Find("trial")); Assert.DoesNotContain(RaceEvents.Trial, RaceEvents.All); Assert.True(RaceEvents.Trial.Trial && RaceEvents.Trial.StrongestHp == 0);
    }

    [Fact]
    public void ARealGarageIsOnlyChangedByTheServer()
    {
        var p = TestPurse.FromServer(90000, new[] { new TestPurse.Held { ServerId = "a", Id = "car_hatch_01", SellBlock = "starter_vehicle" }, new TestPurse.Held { ServerId = "b", Id = "car_saloon_01", Stage = 2, SellPrice = 777, SellBlock = "vehicle_on_job", Look = VehicleStyle.Load("blue///") } });
        Assert.True(p.Real && p.Owns("car_saloon_01") && p.Stage("car_saloon_01") == 2 && !p.Owns(RacePrices.StarterTruck)); Assert.Equal("b", p.ServerId("car_saloon_01")); Assert.Equal("blue", p.Look("car_saloon_01").Paint); Assert.Equal(777, p.SellPrice("car_saloon_01")); Assert.Contains("job", p.SellBlock("car_saloon_01")); Assert.Equal("", p.SellBlock("car_hatch_01"));
        Assert.NotNull(p.BuyCar("pickup_01")); Assert.NotNull(p.BuyEngine("car_saloon_01", 3)); Assert.NotNull(p.Sell("car_saloon_01")); Assert.NotNull(p.AddPack(CoinPacks.All[0], 1)); Assert.NotNull(p.BuyLook("car_saloon_01", new VehicleStyle())); Assert.Equal(90000, p.Coins);
    }

    [Fact]
    public void ASeasonIsAMonth()
    {
        var t = new DateTime(2026, 12, 28, 3, 0, 0, DateTimeKind.Utc); Assert.Equal("2026-12", RaceSeasons.Id(t)); Assert.Equal("2026-11", RaceSeasons.Before("2026-12")); Assert.Equal("2025-12", RaceSeasons.Before("2026-01")); Assert.Equal("December 2026", RaceSeasons.Name("2026-12")); Assert.Equal("3 days left", RaceSeasons.Left(t));
        Assert.Equal("1 day left", RaceSeasons.Left(t.AddDays(2))); Assert.Equal("1 hour left", RaceSeasons.Left(new DateTime(2026, 12, 31, 23, 30, 0))); Assert.Equal(new[] { 10000, 6000, 3000, 1000, 1000, 0 }, new[] { 1, 2, 3, 4, 10, 11 }.Select(RaceSeasons.Prize));
        string sql = RaceServerTests.Sql(); Assert.Contains("when p_rank = 1 then 10000 when p_rank = 2 then 6000 when p_rank = 3 then 3000 when p_rank <= 10 then 1000", sql); Assert.Contains("('season_min_racers', " + RaceSeasons.MinRacers, sql);
    }
    [Fact]
    public void AQuickRaceJoinsTheFullestOneThatWaits()
    {
        QuickRace.Open O(string id, string race, int n, string phase = "lobby", bool ok = true, bool pw = false, string activity = "race", string place = "x", int cap = 4) => new QuickRace.Open { Id = id, Race = race, Members = n, Capacity = cap, Phase = phase, Joinable = ok, Password = pw, Activity = activity, Place = place };
        Assert.Null(QuickRace.Pick(null, "city", "x")); Assert.Null(QuickRace.Pick(new[] { O("a", "city", 1, "driving"), O("b", "city", 1, ok: false), O("c", "city", 1, pw: true), O("d", null, 1, activity: "drive"), O("e", "city", 4), O("f", "city", 5, cap: 8), O("g", "city", 1, place: "y"), O("h", "trial", 1) }, "city", "x"));
        Assert.Equal("c", QuickRace.Pick(new[] { O("a", "kings", 3), O("b", "city", 1), O("c", "city", 2) }, "city", "x")); Assert.Equal("a", QuickRace.Pick(new[] { O("a", "kings", 3), O("b", "street", 1) }, "city", "x"));
        // two who opened a race at the same moment: exactly one of them moves; company wins over the smaller id; a race under way or full moves nobody
        var two = new[] { O("a", "city", 1), O("b", "city", 1) }; Assert.Null(QuickRace.Move(two, "city", "x", "a")); Assert.Equal("a", QuickRace.Move(two, "city", "x", "b")); Assert.Null(QuickRace.Move(null, "city", "x", "a"));
        Assert.Equal("z", QuickRace.Move(new[] { O("a", "city", 1), O("m", "city", 1), O("z", "city", 2) }, "city", "x", "m")); Assert.Null(QuickRace.Move(new[] { O("a", "city", 2, "driving"), O("b", "city", 4), O("m", "city", 1) }, "city", "x", "m"));
        Assert.True(QuickRace.StartsIn(4) < QuickRace.StartsIn(2)); Assert.True(QuickRace.LookEvery(0f) < QuickRace.LookEvery(200f));
        Assert.Equal("Kano cup with Ada", QuickRace.Name(RaceEvents.Find("city"), " Ada ")); Assert.True(QuickRace.Name(RaceEvents.Find("kings"), new string('a', 60)).Length <= 32);
    }

    static TestPurse Add(TestPurse p, int coins) { if (coins == 0) return p; var f = p.Save().Split('|'); f[1] = (p.Coins + coins).ToString(); return TestPurse.Load(string.Join("|", f)); }
    /// <summary>Saves for the cheapest car and engine that beats the next race still unbeaten.</summary>
    static void Buy(TestPurse p)
    {
        int have = p.Cars.Max(c => Hp(c, p.Stage(c))); var next = RaceEvents.All.FirstOrDefault(e => e.StrongestHp >= have); if (next == null) return;
        int Cost(string c, int s) { int sum = p.Owns(c) ? 0 : RacePrices.Car(c); for (int k = (p.Owns(c) ? p.Stage(c) : 0) + 1; k <= s; k++) sum += RacePrices.Engine(c, k); return sum; }
        var goal = RaceEvents.Cars.SelectMany(c => Enumerable.Range(0, 4).Select(s => (c, s))).Where(x => Hp(x.c, x.s) > next.StrongestHp).OrderBy(x => Cost(x.c, x.s)).First(); if (Cost(goal.c, goal.s) > p.Coins) return;
        if (!p.Owns(goal.c)) Assert.Null(p.BuyCar(goal.c)); while (p.Stage(goal.c) < goal.s) Assert.Null(p.BuyEngine(goal.c, p.Stage(goal.c) + 1));
    }
}
