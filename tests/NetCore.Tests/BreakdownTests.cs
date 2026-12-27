using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;

public class EngineClassTests
{
    [Fact]
    public void A_higher_class_is_always_the_faster_car()
    {
        var cars = VehicleCatalog.All.Where(v => !EngineClasses.IsHeavy(v.Class)).ToList(); Assert.Equal(new[] { 1, 2, 3, 4, 5 }, cars.Select(c => EngineClasses.Of(c).Level).Distinct().OrderBy(x => x));      // every class has a car to buy
        foreach (var a in cars) foreach (var b in cars)
        {
            if (EngineClasses.Of(a).Level <= EngineClasses.Of(b).Level) continue;
            Assert.True(a.PowerHp > b.PowerHp, $"{a.Name} is a class above {b.Name} and must have more power");
            Assert.True(VehicleCatalog.SecondsTo(a, 100f, 0.36f) < VehicleCatalog.SecondsTo(b, 100f, 0.36f), $"{a.Name} ({EngineClasses.NameOf(a)}) must reach 100 km/h before {b.Name} ({EngineClasses.NameOf(b)})");
        }
    }

    [Fact]
    public void The_super_car_is_in_a_world_of_its_own()
    {
        var super = VehicleCatalog.Find("car_sport_01"); Assert.Equal("Super 730", EngineClasses.NameOf(super)); float t = VehicleCatalog.SecondsTo(super, 100f, 0.36f), t200 = VehicleCatalog.SecondsTo(super, 200f, 0.36f);
        Assert.InRange(t, 2.6f, 3.8f); foreach (var c in VehicleCatalog.All) if (c != super && !float.IsInfinity(VehicleCatalog.SecondsTo(c, 200f, 0.36f))) Assert.True(VehicleCatalog.SecondsTo(c, 200f, 0.36f) > t200 * 1.4f, c.Name);
        Assert.True(super.TopSpeedKmh <= super.DialKmh);
    }

    [Theory]
    [InlineData("car", 112f, "City 110")] [InlineData("car", 408f, "Sport 410")] [InlineData("van", 102f, "City 100")] [InlineData("truck", 184f, "Light duty 180")] [InlineData("truck", 440f, "Heavy duty 440")] [InlineData("bus", 286f, "Medium duty 290")]
    public void An_engine_is_named_by_its_class_and_its_horsepower(string kind, float hp, string name) => Assert.Equal(name, EngineClasses.NameOf(kind, hp));

    [Fact]
    public void The_garage_names_the_class_beside_the_power() { Assert.Equal("Sport  408 HP", new VehicleRow { Category = "car", Hp = 408 }.PowerText); Assert.Equal("n/a", new VehicleRow { Category = "car" }.PowerText); }

    [Fact]
    public void An_upgrade_can_lift_an_engine_into_the_next_class() { var s = VehicleCatalog.Find("car_hatch_01"); Assert.Equal("city", EngineClasses.Of(s).Id); Assert.Equal("road", EngineClasses.Of(s.Class, s.PowerHp * 1.65f).Id); }

    [Fact]
    public void Classes_go_up_step_by_step() { foreach (var g in EngineClasses.All.GroupBy(c => c.Heavy)) { var l = g.ToList(); for (int i = 0; i < l.Count; i++) { Assert.Equal(i + 1, l[i].Level); if (i > 0) Assert.True(l[i].FromHp > l[i - 1].FromHp); } Assert.Equal(0, l[0].FromHp); } }
}

public class BreakdownTests
{
    [Fact]
    public void A_little_damage_changes_nothing_and_a_lot_stops_the_engine()
    {
        for (float d = 0; d < 40; d += 5) { Assert.Equal(1f, EngineHealth.Power(d, 3.3)); Assert.Equal(180f, EngineHealth.TopSpeed(d, 180f)); Assert.Equal(0f, EngineHealth.Smoke(d)); }
        float last = 1f; for (float d = 40; d < 100; d += 2) { float p = Enumerable.Range(0, 200).Max(i => EngineHealth.Power(d, i * 0.05)); Assert.InRange(p, 0.3f, last + 1e-4f); last = p; }
        Assert.Equal(0f, EngineHealth.Power(100f, 1)); Assert.Equal(EngineHealth.LimpKmh, EngineHealth.TopSpeed(80f, 180f)); Assert.Equal(1f, EngineHealth.Smoke(100f), 3);
    }

    [Fact]
    public void The_sounds_of_a_crash_are_whole_and_a_wreck_is_longer()
    {
        foreach (var d in new[] { EngineTones.Crash(0f), EngineTones.Crash(0.5f), EngineTones.Crash(1f), EngineTones.Pop(), EngineTones.Beep() }) { Assert.All(d, x => Assert.True(!float.IsNaN(x) && System.Math.Abs(x) <= 1f)); Assert.InRange(d.Max(x => System.Math.Abs(x)), 0.3f, 1f); Assert.InRange(System.Math.Abs(d[^1]), 0f, 0.02f); }
        Assert.True(EngineTones.Crash(1f).Length > EngineTones.Crash(0f).Length); Assert.Equal(EngineTones.Crash(0.5f), EngineTones.Crash(0.5f));
    }

    [Fact]
    public void A_hurt_engine_cuts_out_for_moments_only()
    {
        int n = 0, all = 4000, runs = 0; bool was = false; for (int i = 0; i < all; i++) { bool m = EngineHealth.Misfires(85f, i * 0.02); if (m) n++; if (m && !was) runs++; was = m; }
        Assert.InRange(n / (float)all, 0.08f, 0.25f); Assert.InRange(runs, 30, 70); Assert.False(EngineHealth.Misfires(60f, 1.0));
    }

    static TroubleKind Run(TroubleWatch w, float seconds, float speed = 0f, float pedal = 0f, bool hand = false, float up = 1f, float fuel = 20f, float damage = 0f, bool pump = false, float drift = 0f, float x0 = 0f)
    { var k = TroubleKind.None; for (float t = 0; t < seconds; t += 0.02f) k = w.Step(0.02f, x0 + drift * t, 0f, speed, pedal, hand, up, fuel, damage, pump); return k; }

    [Fact]
    public void Standing_still_is_no_trouble()
    {
        Assert.Equal(TroubleKind.None, Run(new TroubleWatch(), 60f)); Assert.Equal(TroubleKind.None, Run(new TroubleWatch(), 60f, pedal: 1f, hand: true)); Assert.Equal(TroubleKind.None, Run(new TroubleWatch(), 30f, speed: 3f, pedal: 0.5f, drift: 0.8f));      // creeping in a queue
        var w = new TroubleWatch(); for (int i = 0; i < 5; i++) { Run(w, 4f, pedal: 1f); Assert.Equal(TroubleKind.None, Run(w, 1f)); }
    }

    [Fact]
    public void Trying_and_not_getting_away_is_being_stuck_until_the_vehicle_moves()
    {
        var w = new TroubleWatch(); Assert.Equal(TroubleKind.None, Run(w, 5f, pedal: 1f)); Assert.Equal(TroubleKind.Stuck, Run(w, 2f, pedal: 1f)); Assert.Equal(TroubleKind.Stuck, Run(w, 10f));      // letting the pedal go does not free anybody
        Assert.Equal(TroubleKind.None, Run(w, 1f, speed: 20f, pedal: 0f, drift: 5f, x0: 3f));
    }

    [Fact]
    public void A_dead_engine_an_empty_tank_and_a_turned_over_vehicle_are_seen()
    {
        Assert.Equal(TroubleKind.EngineDead, Run(new TroubleWatch(), 2f, damage: 100f)); Assert.Equal(TroubleKind.None, Run(new TroubleWatch(), 2f, speed: 40f, damage: 100f));      // still rolling
        Assert.Equal(TroubleKind.NoFuel, Run(new TroubleWatch(), 2f, fuel: 0f)); Assert.Equal(TroubleKind.None, Run(new TroubleWatch(), 5f, fuel: 0f, pump: true)); Assert.Equal(TroubleKind.Overturned, Run(new TroubleWatch(), 3f, up: 0.1f));
        foreach (TroubleKind k in System.Enum.GetValues(typeof(TroubleKind))) Assert.Equal(k == TroubleKind.None, TroubleWatch.Title(k) == "");
    }

    [Fact]
    public void Help_comes_when_called_waits_for_the_choice_and_finishes_once()
    {
        var c = new HelpCall(); Assert.False(c.Call()); c.Step(0.1f, TroubleKind.EngineDead); Assert.Equal(HelpStage.Offered, c.Stage); Assert.False(c.Choose(HelpChoice.Garage)); Assert.True(c.Call()); Assert.False(c.Call());
        for (float t = 0; t < HelpCall.ComingSeconds + 0.2f; t += 0.1f) Assert.False(c.Step(0.1f, TroubleKind.EngineDead)); Assert.Equal(HelpStage.Here, c.Stage); Assert.True(c.Holds);
        for (int i = 0; i < 600; i++) c.Step(0.1f, TroubleKind.EngineDead); Assert.Equal(HelpStage.Here, c.Stage);      // nobody hurries the driver
        Assert.True(c.Choose(HelpChoice.GetMoving)); int done = 0; for (int i = 0; i < 200; i++) if (c.Step(0.1f, i < 50 ? TroubleKind.EngineDead : TroubleKind.None)) done++; Assert.Equal(1, done); Assert.Equal(HelpStage.None, c.Stage);
    }

    [Fact]
    public void The_ride_to_the_garage_ends_when_the_vehicle_is_there()
    {
        var c = new HelpCall(); c.Step(0.1f, TroubleKind.Stuck); c.Call(); for (int i = 0; i < 100; i++) c.Step(0.1f, TroubleKind.None); Assert.True(c.Choose(HelpChoice.Garage)); int done = 0; for (int i = 0; i < 300; i++) if (c.Step(0.33f, TroubleKind.None)) done++;
        Assert.Equal((1, HelpStage.Done), (done, c.Stage)); c.Arrive(); c.Step(0.1f, TroubleKind.None); Assert.Equal(HelpStage.None, c.Stage); c.Arrive(); Assert.Equal(HelpStage.None, c.Stage);
    }

    [Fact]
    public void An_offer_goes_away_when_the_driver_gets_free() { var c = new HelpCall(); c.Step(0.1f, TroubleKind.Stuck); c.Step(0.1f, TroubleKind.None); Assert.Equal(HelpStage.None, c.Stage); }

    [Fact]
    public void Help_mends_enough_to_drive_and_never_more_than_the_server_knows()
    {
        HelpCall.After(HelpChoice.GetMoving, 100f, 10f, 0f, 60f, out var d, out var f); Assert.Equal(HelpCall.PatchedPct, d); Assert.Equal(HelpCall.HelpFuelL, f); Assert.True(EngineHealth.Power(d, 0) > 0.6f);
        HelpCall.After(HelpChoice.GetMoving, 20f, 10f, 30f, 60f, out d, out f); Assert.Equal((20f, 30f), (d, f));
        HelpCall.After(HelpChoice.Garage, 100f, 10f, 30f, 60f, out d, out f); Assert.Equal(10f, d); HelpCall.After(HelpChoice.Garage, 5f, 10f, 30f, 60f, out d, out f); Assert.Equal(5f, d);
    }
}

public class HelpPathTests
{
    [Fact]
    public void Without_a_road_the_way_is_straight_and_the_truck_ends_in_front()
    {
        var p = HelpPath.Find(null, 10f, 20f, 0f, 2f, 3f); Assert.False(p.OnRoad); p.At(5f, 0f, out var at, out var f); Assert.Equal((10f, 3f, 25f), (at.X, at.Y, at.Z)); Assert.Equal(1f, f.Z); p.At(0f, 2f, out at, out _); Assert.Equal(12f, at.X);      // right of the way north is east
        const float car = 4.8f, truck = 8.4f, clear = (car + truck) / 2f; float last = -1000f; for (int i = 0; i <= 200; i++) { float a = HelpPath.Ahead(i / 200f, car, truck); Assert.True(a >= last); last = a; }
        Assert.Equal(HelpPath.StopAhead(car, truck), last, 3); Assert.Equal(-HelpPath.StartBehind, HelpPath.Ahead(0f, car, truck), 3);
        for (float a = -clear - 2.4f; a < clear + 2.4f; a += 0.2f) Assert.True(p.Lane - p.Right(a, car, truck) > 3.0f, $"it would touch the vehicle at {a} m");      // also with its axles, 2.4 m before and behind its middle
        Assert.Equal(p.Lane, p.Right(last - 2.4f, car, truck), 1); Assert.Equal(p.Lane, p.Right(-60f, car, truck), 3);
    }

    [Theory] [InlineData(1f)] [InlineData(-1f)]
    public void On_a_road_it_follows_the_bend_on_the_drivers_own_side(float way)
    {
        var m = RouteModel.Build(Fx.LoadRoute()); var c = m.Main; float s = c.Length * 0.4f; c.Spline.FrameAt(s, out var at, out var f, out var r); float half = c.RunAt(s).Section.CarriagewayHalfWidth;
        var p = HelpPath.Find(m, at.X + r.X * (half + 3f) * way, at.Z + r.Z * (half + 3f) * way, f.X * way, f.Z * way, at.Y); Assert.True(p.OnRoad); Assert.InRange(p.Lane, 0.4f, half - 0.9f);      // it stood beside the road: help brings it back to its lane
        p.At(0f, p.Lane, out var back, out var fw); Assert.True(c.Spline.Nearest(back.X, back.Z, 40f, out _, out float lat, out _)); Assert.InRange(lat * way, 0.3f, half - 0.8f); Assert.True(fw.X * f.X * way + fw.Z * f.Z * way > 0.99f);
        for (float a = -78f; a < 90f; a += 6f) { p.At(a, p.Lane, out var q, out var qf); Assert.True(c.Spline.Nearest(q.X, q.Z, 40f, out _, out float l2, out _)); Assert.InRange(l2 * way, p.Lane - 0.3f, p.Lane + 0.3f); Assert.InRange(qf.X * qf.X + qf.Z * qf.Z, 0.999f, 1.001f); }
    }
}
