using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ARO.NetCore;
using Xunit;

/// <summary>Races (docs/RACES.md): the engine decides, nobody drives through anybody, and the track is a road a race fits on.</summary>
public class RaceModelTests
{
    static readonly float[] Lanes = { -6.75f, -2.25f, 2.25f, 6.75f };
    static RaceTrack Track => RaceTracks.All[0];
    static List<Racer> Field(RaceEvent e, string car, int stage)
    {
        var l = new List<Racer> { RaceSim.Make("You", car, stage, 0.34f, true) };
        foreach (var r in e.Rivals) l.Add(RaceSim.Make(r.Name, r.VehicleId, r.Stage, 0.34f, false));
        return l;
    }

    [Fact]
    public void AloneOnTheRoadMorePowerIsAlwaysFaster()
    {
        var all = (from id in RaceEvents.Cars from s in EngineUpgrades.All select RaceSim.Predict(Track, Lanes, new[] { RaceSim.Make("x", id, s.Stage, 0.34f, false) }, 1)[0]).OrderBy(r => r.Tuned.PowerKw).ToList();
        for (int i = 1; i < all.Count; i++) if (all[i].Tuned.PowerKw > all[i - 1].Tuned.PowerKw * 1.001f) Assert.True(all[i].FinishTime < all[i - 1].FinishTime, $"{all[i].VehicleId} stage {all[i].Stage} ({all[i].Hp} hp) was not faster than {all[i - 1].Hp} hp");
    }

    [Fact]
    public void TheStrongestEngineWinsEveryRace()
    {
        foreach (var e in RaceEvents.All) foreach (var id in RaceEvents.Cars) foreach (var s in EngineUpgrades.All)
        {
            var o = RaceSim.Predict(Track, Lanes, Field(e, id, s.Stage), 7); int top = o.Max(r => r.Hp);
            Assert.True(o[0].Hp >= top * 0.95f, $"{e.Id}: {o[0].Name} won with {o[0].Hp} hp against {top} hp");      // within 5 percent the start decides
            for (int i = 0; i + 1 < o.Count; i++) Assert.True(o[i].Hp >= o[i + 1].Hp * 0.95f, $"{e.Id}: {o[i].Hp} hp came in before {o[i + 1].Hp} hp");
        }
    }

    [Fact]
    public void AnUpgradeTurnsALostRaceIntoAWonOne()
    {
        var street = RaceEvents.Find("street");
        Assert.Equal("Amina", RaceSim.Predict(Track, Lanes, Field(street, "car_saloon_01", 0), 7)[0].Name);
        Assert.Equal("You", RaceSim.Predict(Track, Lanes, Field(street, "car_saloon_01", 1), 7)[0].Name);
    }

    [Fact]
    public void WheelSizeAndVehicleWeightDoNotMatter()
    {
        var a = RaceSim.Predict(Track, Lanes, new[] { RaceSim.Make("a", "car_saloon_01", 1, 0.30f, false) }, 1)[0].FinishTime;
        var b = RaceSim.Predict(Track, Lanes, new[] { RaceSim.Make("b", "car_saloon_01", 1, 0.42f, false) }, 1)[0].FinishTime;
        Assert.InRange(Math.Abs(a - b), 0f, 0.05f);
    }

    [Fact]
    public void TheCatalogIsNotTouched()
    {
        var s = VehicleCatalog.Find("car_saloon_01"); float t = s.TorqueNm, top = s.TopSpeedKmh, fd = s.FinalDrive, g = s.Gears[0];
        var r = RaceTune.For(s, 3, 0.34f); r.Gears[0] = 99f;
        Assert.Equal(t, s.TorqueNm); Assert.Equal(top, s.TopSpeedKmh); Assert.Equal(fd, s.FinalDrive); Assert.Equal(g, s.Gears[0]); Assert.NotSame(s, r); Assert.Equal(s.MassKg, r.MassKg);
    }

    [Fact]
    public void NobodyDrivesThroughAnybodyAndEverybodyStops()
    {
        foreach (var e in RaceEvents.All) foreach (var id in RaceEvents.Cars) foreach (var st in EngineUpgrades.All)
        {
            var l = Field(e, id, st.Stage); l[0].Driver = RaceDriverKind.Computer; var sim = new RaceSim(Track, Lanes, l, 3);
            for (int i = 0; i < 6000; i++)
            {
                sim.Step(0.02f);
                for (int a = 0; a < l.Count; a++) for (int b = a + 1; b < l.Count; b++)
                    Assert.False(Math.Abs(l[a].S - l[b].S) < 4.3f && Math.Abs(l[a].Lat - l[b].Lat) < 1.75f, $"{e.Id} {id} stage {st.Stage}: {l[a].Name} and {l[b].Name} touched at {sim.Clock:0.0} s");
            }
            foreach (var r in l) { Assert.True(r.Finished); Assert.Equal(0f, r.V); Assert.True(r.S < Track.FinishS + 860f, $"{r.Name} stopped {r.S - Track.FinishS:0} m after the finish"); }
        }
    }

    [Fact]
    public void NothingMovesBeforeTheSignal()
    {
        var sim = new RaceSim(Track, Lanes, Field(RaceEvents.All[0], "car_saloon_01", 0), 1); var s0 = sim.Racers.Select(r => r.S).ToArray();
        while (sim.Clock < 0f) { sim.Step(0.02f); if (sim.Clock < 0f) Assert.Equal(s0, sim.Racers.Select(r => r.S).ToArray()); }
        foreach (var r in sim.Racers) Assert.True(r.S + r.Length * 0.5f < Track.StartS, "a car stands over the line");
    }

    [Fact]
    public void ARaceGroundIsAWorldARaceFitsOn()
    {
        foreach (var t in RaceTracks.All)
        {
            Assert.True(DriveRegions.Known(t.RouteId)); Assert.True(DriveRegions.Get(t.RouteId).Race);
            var spec = JsonSerializer.Deserialize<RouteSpec>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, t.RouteId + ".route.json")), new JsonSerializerOptions { IncludeFields = true });
            Assert.Empty(RouteSpecValidator.Validate(spec)); Assert.Equal(0f, spec.traffic.densityScale);
            Assert.Equal(t.StartS, spec.waypoints.First(w => w.id == "wp_start").s); Assert.Equal(t.FinishS, spec.waypoints.First(w => w.id == "wp_finish").s);
            var c = RouteModel.Build(spec).Main; Assert.True(t.FinishS + 900f <= c.Length, "no room to stop"); Assert.Equal(Lanes, c.SectionAt(t.StartS).LaneCentres);
            for (float s = t.StartS - 30f; s < t.FinishS + 900f; s += 10f)
            {
                Assert.False(c.OnDeck(s)); Assert.Equal(Surface.Good, c.SurfaceAt(s)); Assert.Equal(4, c.SectionAt(s).LaneCentres.Length);
                Assert.True(Math.Abs(c.Spline.CurvatureAt(s)) < 1f / 1500f, $"a bend too tight for race speed at {s:0}"); Assert.True(Math.Abs(c.Spline.SlopeAt(s)) < 0.01f);
            }
        }
    }

    [Fact]
    public void AMapCanReadTheCourseAndEverybodysPlace()
    {
        var spec = JsonSerializer.Deserialize<RouteSpec>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, Track.RouteId + ".route.json")), new JsonSerializerOptions { IncludeFields = true }); var road = RouteModel.Build(spec).Main;
        var f = Field(RaceEvents.Find("street"), "car_saloon_01", 1); f[1].Id = "p2"; f[1].Driver = RaceDriverKind.Online; var sim = new RaceSim(Track, Lanes, f, 1); var map = new RaceMap(road, sim);
        float length = 0f; for (int i = 1; i < map.Course.Length; i++) length += (float)Math.Sqrt(Math.Pow(map.Course[i].X - map.Course[i - 1].X, 2) + Math.Pow(map.Course[i].Y - map.Course[i - 1].Y, 2)); Assert.InRange(length, Track.LengthM * 0.995f, Track.LengthM * 1.005f);
        Assert.Equal(map.Start, map.Course[0]); Assert.Equal(map.Finish, map.Course[map.Course.Length - 1]); Assert.Equal(4, map.Racers.Count); Assert.Equal(1, map.Racers.Count(d => d.IsPlayer));
        for (int i = 0; i < 500; i++) sim.Step(0.02f); sim.Place(sim.Player, Track.StartS + 1500f, 50f, 2.25f); sim.Place(f[1], Track.StartS + 1000f, 40f, -2.25f); map.Refresh();
        var me = map.Racers[0]; Assert.True(me.IsPlayer); Assert.Equal(1, me.Place); Assert.InRange(me.Done, 0.749f, 0.751f); Assert.InRange(map.ToGoM, 499f, 501f); Assert.Equal("p2", map.Racers[1].Id); Assert.Equal(RaceDriverKind.Online, map.Racers[1].Driver);
        road.Spline.Nearest(me.X, me.Z, 50f, out float s, out float lat, out _); Assert.InRange(s, Track.StartS + 1499f, Track.StartS + 1501f); Assert.InRange(lat, 2.0f, 2.5f);
    }

    [Theory]
    [InlineData("car_saloon_01", 0, 0.88f, 0.35f)]       // wheels that slip and drag
    [InlineData("car_saloon_01", 1, 0.86f, 0.30f)]
    [InlineData("car_sport_01", 2, 1.12f, 0f)]           // tyres that bite better than the rules
    public void ARealCarIsAsFastAsItsEngineWhateverItsWheelsLose(string id, int stage, float share, float drag)
    {
        var r = RaceSim.Make("x", id, stage, 0.34f, false); var rule = r.Copy(); var real = r.Copy(); var pace = new RacePace(r); float t = 0f, a = -1f, b = -1f;
        while ((a < 0f || b < 0f) && t < 90f)
        {
            t += 0.02f; if (a < 0f) { rule.V += RaceSim.Pull(rule, 1f) * 0.02f; rule.S += rule.V * 0.02f; if (rule.S >= 2000f) a = t; }
            real.V += (RaceSim.Pull(real, 1f) * share - drag * Math.Min(1f, real.V / 30f) + pace.Push(real.V, 1f, true, 1f, 0.02f)) * 0.02f; real.S += real.V * 0.02f; if (b < 0f && real.S >= 2000f) b = t;
        }
        Assert.InRange(b / a, 0.985f, 1.015f);
    }

    [Fact]
    public void ThePaceNeverDrivesForThePlayer()
    {
        var p = new RacePace(RaceSim.Make("x", "car_sport_01", 3, 0.34f, false)); Assert.Equal(0f, p.Push(40f, 0f, true, 1f, 0.02f)); Assert.Equal(0f, p.Push(40f, 1f, false, 1f, 0.02f));
        p.Push(40f, 1f, true, 1f, 0.02f); Assert.True(Math.Abs(p.Push(10f, 1f, true, 1f, 0.02f)) < 1f);        // after a knock it starts again from the speed the car has
    }

    [Fact]
    public void AnotherPlayerCanTakeAComputerDriversPlace()
    {
        var f = Field(RaceEvents.Find("street"), "car_saloon_01", 0); var friend = RaceSim.Make("Friend", "car_sport_01", 0, 0.34f, false); friend.Driver = RaceDriverKind.Online; f[3] = friend;
        var sim = new RaceSim(Track, Lanes, f, 1); float s0 = friend.S; for (int i = 0; i < 400; i++) sim.Step(0.02f); Assert.Equal(s0, friend.S);      // nobody moves a real player's car for them
        sim.Place(friend, Track.FinishS + 1f, 60f, 2.25f); sim.Step(0.02f); Assert.True(friend.Finished); Assert.Equal(1, sim.PlaceOf(friend));
        var other = sim.Racers.First(r => r.Driver == RaceDriverKind.Computer); float s1 = other.S; sim.Place(other, 9999f, 0f, 0f); Assert.Equal(s1, other.S);      // and the network cannot move a computer driver
    }

    [Theory]
    [InlineData(1.2f, 0f)] [InlineData(-1.2f, 0f)] [InlineData(0f, 0.05f)] [InlineData(3.5f, 0f)]
    public void TheSteeringHelpHoldsTheLane(float off, float heading)
    {
        foreach (float v in new[] { 8f, 30f, 60f, 90f })
        {
            float o = off, h = heading, curve = 1f / 1800f; const float L = 2.7f, dt = 0.03f, max = 0.6f;
            for (int i = 0; i < 1200; i++) { float d = LaneKeeper.Steer(o, h, curve, v, L, max, 0.5f) * max * 0.5f; h += (v * (float)Math.Tan(d) / (L * (1f + v * v * 0.0006f)) - v * curve) * dt; o += v * (float)Math.Sin(h) * dt; Assert.InRange(Math.Abs(o), 0f, Math.Abs(off) + 1.6f); }
            Assert.InRange(Math.Abs(o), 0f, 0.35f);
        }
    }

    [Fact]
    public void TheResultListIsCompleteAndLeavesTheRaceAlone()
    {
        var sim = new RaceSim(Track, Lanes, Field(RaceEvents.Find("street"), "car_sport_01", 0), 7); while (sim.Clock < 20f) sim.Step(0.02f);
        var before = sim.Racers.Select(r => r.S).ToArray(); sim.Player.FinishTime = 20f; var res = sim.Result();
        Assert.Equal(before, sim.Racers.Select(r => r.S).ToArray()); Assert.Equal(4, res.Count); Assert.True(res[0].IsPlayer); foreach (var r in res) Assert.True(r.Finished); Assert.Equal("Amina", res[1].Name); Assert.InRange(Math.Abs(res[1].FinishTime - 41.26f), 0f, 0.4f);
    }

    [Fact]
    public void PlacesAndTimesReadWell()
    {
        Assert.Equal("1st", RaceSim.PlaceText(1)); Assert.Equal("2nd", RaceSim.PlaceText(2)); Assert.Equal("3rd", RaceSim.PlaceText(3)); Assert.Equal("4th", RaceSim.PlaceText(4)); Assert.Equal("11th", RaceSim.PlaceText(11));
        Assert.Equal("0:41.26", RaceSim.TimeText(41.26f)); Assert.Equal("1:02.50", RaceSim.TimeText(62.5f)); Assert.Equal("-", RaceSim.TimeText(-1f));
    }
}
