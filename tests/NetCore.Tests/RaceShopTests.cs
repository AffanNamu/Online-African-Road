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
