using System;
using ARO.NetCore;
using Xunit;

public class BumpTests
{
    static CarMotion Car(float vx, float vz, float yawRate = 0f, float yaw = 0f) => new CarMotion { X = 100f, Y = 2f, Z = 50f, Vx = vx, Vz = vz, Yaw = yaw, YawRate = yawRate };

    [Fact] public void ACarGoesOnAsItWent()
    {
        var m = Car(20f, 0f).After(0.2f); Assert.Equal(104f, m.X, 2); Assert.Equal(50f, m.Z, 2);
        Assert.Equal(100f + 20f * CarMotion.MaxAheadS, Car(20f, 0f).After(5f).X, 2);          // old news is not stretched for ever
        Assert.Equal(100f, Car(20f, 0f).After(-0.3f).X, 3); Assert.Equal(100f, Car(20f, 0f).After(float.NaN).X, 3);
    }

    [Fact] public void InABendItStaysOnTheBend()
    {
        // 20 m/s heading north (yaw 0, +z), turning right 45 degrees a second: compare with many small steps
        var a = Car(0f, 20f, 45f).After(0.4f); double x = 100, z = 50, yaw = 0; const int n = 4000; for (int i = 0; i < n; i++) { double y = yaw * Math.PI / 180; x += Math.Sin(y) * 20 * 0.4 / n; z += Math.Cos(y) * 20 * 0.4 / n; yaw += 45 * 0.4 / n; }
        Assert.Equal(x, a.X, 1); Assert.Equal(z, a.Z, 1); Assert.Equal(18f, a.Yaw, 2); Assert.True(a.Vx > 0f); Assert.Equal(20f, a.Speed, 2);
    }

    [Fact] public void WhatGoesOverTheWireComesBack()
    {
        foreach (var d in new[] { 0f, 12.34f, 179.99f, -179.99f, 359f, 725.5f, -400f }) Assert.Equal(0.0, Math.IEEERemainder(CarMotion.Angle(CarMotion.Angle(d)) - d, 360.0), 2);
        Assert.Equal(-55.5f, CarMotion.Rate(CarMotion.Rate(-55.5f)), 2); Assert.Equal(327f, CarMotion.Rate(CarMotion.Rate(9999f)), 1);
        Assert.Equal((short)0, CarMotion.Angle(float.NaN)); Assert.Equal((short)0, CarMotion.Angle(float.PositiveInfinity)); Assert.Equal((short)0, CarMotion.Rate(float.NaN)); Assert.Equal(0f, CarMotion.Place(float.NaN)); Assert.Equal(200000f, CarMotion.Place(1e9f));
    }

    [Fact] public void OldNewsOfAMovingCarIsNothingToCrashInto() { Assert.True(Car(20f, 0f).Fresh(0.3f)); Assert.False(Car(20f, 0f).Fresh(1.2f)); Assert.True(Car(0f, 0f).Fresh(60f)); }

    [Fact] public void WhoDroveIntoWhom()
    {
        Assert.Equal(0f, BumpRules.Blame(-10f, 25f));      // driving away and hit from behind
        Assert.Equal(1f, BumpRules.Blame(15f, 0f));        // into a car that stands
        Assert.Equal(0.5f, BumpRules.Blame(20f, 20f), 3); Assert.Equal(0.75f, BumpRules.Blame(30f, 10f), 3); Assert.Equal(15f, BumpRules.Closing(-10f, 25f), 3); Assert.Equal(0f, BumpRules.Closing(-5f, 2f));
    }

    [Fact] public void WeightDecidesWhoIsPushed()
    {
        float car = BumpRules.MaxPush(1400f, 40000f, 10f), truck = BumpRules.MaxPush(40000f, 1400f, 10f); Assert.InRange(car, 11f, 13.5f); Assert.InRange(truck, 0.8f, 1.5f);
        Assert.Equal(BumpRules.SlackMs, BumpRules.MaxPush(1400f, 1400f, -4f)); Assert.True(CarCrash.MostTurn * 57.3f <= 150f);
    }

    [Fact] public void AGameThatLiesCannotThrowYou()
    {
        Assert.Equal(0f, BumpRules.Told(20f, 20f, 60f, 8f, 1400f, 1400f));             // far away
        float lie = BumpRules.Told(500f, 0f, 5f, 8f, 1400f, 40000f); Assert.InRange(lie, 0f, 6.5f); Assert.Equal(0f, BumpRules.Told(float.NaN, 5f, 5f, 8f, 1400f, 1400f));
        Assert.InRange(BumpRules.Told(10f, 10f, 5f, 8f, 1400f, 1400f), 6f, 6.5f);
    }

    [Fact] public void ThreeHardHitsInAMinute()
    {
        var w = new RamWatch(); Assert.False(w.Hit(0, 60f, 1f)); Assert.False(w.Hit(0.5, 60f, 1f)); Assert.False(w.Hit(10, 60f, 1f)); Assert.False(w.Hit(12.5, 60f, 0.3f)); Assert.False(w.Hit(15, 10f, 1f)); Assert.True(w.Hit(20, 60f, 0.9f));
        Assert.True(w.Out(20)); Assert.True(w.Out(64)); Assert.False(w.Out(65.1)); Assert.False(w.Hit(66, 60f, 1f));
        var slow = new RamWatch(); Assert.False(slow.Hit(0, 60f, 1f)); Assert.False(slow.Hit(50, 60f, 1f)); Assert.False(slow.Hit(70, 60f, 1f)); Assert.False(slow.Out(70));
    }

    [Fact] public void NobodyBarsTheRoad()
    {
        var s = new StuckWatch(); for (int i = 0; i < 140; i++) Assert.False(s.Step(0.02f, true, 1f, true, 0f)); for (int i = 0; i < 20; i++) s.Step(0.02f, true, 1f, true, 0f); Assert.True(s.Open);
        Assert.True(s.Step(0.02f, false, 20f, true, 1f)); Assert.False(s.Step(0.02f, false, 20f, true, 4f));
        var calm = new StuckWatch(); for (int i = 0; i < 1000; i++) Assert.False(calm.Step(0.02f, true, 0f, false, 0f));      // two that just stand together
        var push = new StuckWatch(); for (int i = 0; i < 1000; i++) Assert.False(push.Step(0.02f, true, 20f, true, 0f));      // pushing works: no need
    }

    [Fact] public void TheSpaceBetweenTwoCars()
    {
        var a = new Footprint(0f, 0f, 0f, 1f, 2.5f); Assert.Equal(5f, Footprint.Gap(a, new Footprint(0f, 10f, 180f, 1f, 2.5f)), 3); Assert.Equal(2f, Footprint.Gap(a, new Footprint(4f, 0f, 0f, 1f, 2.5f)), 3);
        Assert.Equal(1.5f, Footprint.Gap(a, new Footprint(5f, 0f, 90f, 1f, 2.5f)), 3); Assert.True(Footprint.Gap(a, new Footprint(1f, 1f, 30f, 1f, 2.5f)) < 0f); Assert.True(Footprint.Gap(a, new Footprint(3f, 4.6f, 45f, 1f, 2.5f)) > -1f);
    }

    [Fact] public void TouchingForLongDoesNotAddUpToAThrow()
    {
        // the browser test of 2026-12-27: a sports car (1,480 kg) drove at 72 km/h into a standing one (2,100 kg); the little too much of every step had added up to 60 km/h upwards and sideways
        var me = new Slab { HalfW = 0.95f, HalfL = 2.4f, Kg = 2100f, Z = 4.7f }; var they = new Slab { HalfW = 0.95f, HalfL = 2.2f, Kg = 1480f, Vz = 20f };
        for (int i = 0; i < 100; i++) { if (CarCrash.Meet(me, they, 0.02f, out var m)) CarCrash.Solve(ref me, ref they, m, 0.02f); me.Z += me.Vz * 0.02f; they.Z += they.Vz * 0.02f; they.Vz = Math.Max(8f, they.Vz - 0.2f); Assert.InRange(me.Vz, 0f, 13f); }
        var wall = new Slab { HalfW = 5f, HalfL = 5f, Kg = 1e7f }; var car = new Slab { HalfW = 0.95f, HalfL = 2.4f, Kg = 1000f, Z = 7.41f, Vz = -3f }; Assert.True(CarCrash.Meet(car, wall, 0.02f, out var w)); CarCrash.Solve(ref car, ref wall, w, 0.02f); Assert.InRange(car.Vz, -0.51f, 1f);      // a wall stops me
        car.Vz = 15f; wall.Vz = 2f; Assert.False(CarCrash.Meet(car, wall, 0.02f, out w));                    // already faster than the other one: not pushed at all
    }

    [Fact] public void WhoHitsWhom()
    {
        Assert.True(BumpPair.Solid(BumpFlags.None, BumpFlags.None, true, false, false));
        foreach (BumpFlags f in new[] { BumpFlags.Arriving, BumpFlags.Away, BumpFlags.OutForRamming, BumpFlags.OffTheRace }) { Assert.False(BumpPair.Solid(f, BumpFlags.None, true, false, false)); Assert.False(BumpPair.Solid(BumpFlags.None, f, true, false, false)); }
        Assert.False(BumpPair.Solid(0, 0, false, false, false)); Assert.False(BumpPair.Solid(0, 0, true, true, false)); Assert.False(BumpPair.Solid(0, 0, true, false, true));
        Assert.True(BumpPair.OffTheRace(true, true, 1f, 0f, false)); Assert.False(BumpPair.OffTheRace(true, false, 3f, 5f, false)); Assert.True(BumpPair.OffTheRace(true, false, 20f, 5f, false)); Assert.True(BumpPair.OffTheRace(true, false, 20f, 0f, true)); Assert.False(BumpPair.OffTheRace(false, false, 20f, 9f, true));
    }

    [Fact] public void AfterAHitTheOtherCarIsFreeForAMomentAndComesBackSoftly()
    {
        Assert.Equal(0f, BumpPair.Follow(0f, false)); Assert.Equal(0f, BumpPair.Follow(0.2f, false)); Assert.InRange(BumpPair.Follow(0.55f, false), 0.4f, 0.6f); Assert.Equal(1f, BumpPair.Follow(2f, false)); Assert.Equal(0.35f, BumpPair.Follow(2f, true));
        float was = 0f; for (float t = 0f; t < 1.2f; t += 0.02f) { float f = BumpPair.Follow(t, false); Assert.True(f >= was && f - was < 0.08f); was = f; }
    }
}
