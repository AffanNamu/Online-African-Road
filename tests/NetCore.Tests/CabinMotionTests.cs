using System;
using System.Linq;
using ARO.NetCore;
using Xunit;

/// <summary>The instruments, the gear selector and the driver's hand, the nod of a gear change, the lamps of the traffic and the sounds (CabinMotion, TrafficLampState, EngineTones).</summary>
public class CabinMotionTests
{
    static CabinMotion.Input Car(float kmh = 0f, float rpm = 750f, int gear = 1, float throttle = 0f) => new CabinMotion.Input { SpeedKmh = kmh, Rpm = rpm, IdleRpm = 750f, MaxRpm = 6600f, Gear = gear, Throttle = throttle, FuelShare = 0.8f };
    static CabinMotion Run(CabinMotion m, float seconds, CabinMotion.Input i, Action<CabinMotion> each = null) { for (float t = 0f; t < seconds; t += 1f / 60f) { m.Step(1f / 60f, i); each?.Invoke(m); } return m; }

    [Fact] public void SwitchingOnChecksEveryLampAndThenShowsOnlyWhatIsTrue()
    {
        var m = new CabinMotion(); float top = 0f; Run(m, 1.0f, Car(), x => { top = Math.Max(top, x.Check); Assert.Equal(DashSigns.All, x.Signs); }); Assert.InRange(top, 0.95f, 1f);
        Run(m, 1f, Car()); Assert.True(m.Check < 0f); Assert.Equal(DashSigns.Handbrake, m.Signs); Assert.Equal(LeverPlace.Park, m.Lever);
        var i = Car(60f, 2000f, 3, 0.4f); i.Lights = true; i.Indicator = -1; i.BlinkOn = true; i.FuelShare = 0.05f; i.DamagePct = 80f; Run(m, 2f, i); Assert.Equal(DashSigns.LowBeam | DashSigns.Left | DashSigns.LowFuel | DashSigns.Damage, m.Signs);
        i.HighBeam = true; i.Indicator = 0; i.Hazard = true; Run(m, 0.1f, i); Assert.Equal(DashSigns.HighBeam | DashSigns.Left | DashSigns.Right | DashSigns.LowFuel | DashSigns.Damage, m.Signs);
    }

    [Fact] public void TheFigureIsTheTrueSpeedAndDoesNotFlicker()
    {
        var m = new SpeedReading(); void Hold(float s, float kmh) { for (float t = 0f; t < s; t += 1f / 60f) m.Step(1f / 60f, kmh); } Hold(3f, 87f); Assert.Equal(87, m.Figure);
        int changes = 0, last = m.Figure; for (int k = 0; k < 600; k++) { m.Step(1f / 60f, 87.5f + 0.1f * (float)Math.Sin(k * 0.7f)); if (m.Figure != last) { changes++; last = m.Figure; } } Assert.True(changes <= 1, $"{changes} changes");
        Hold(2f, 0f); Assert.Equal(0, m.Figure);
        // pulling away hard it counts up without great leaps, stays close behind the true speed, and what the needles take always rounds to the figure
        m = new SpeedReading(); last = 0; int jump = 0; for (float t = 0f; t < 8f; t += 1f / 60f) { m.Step(1f / 60f, t * 14f); jump = Math.Max(jump, m.Figure - last); last = m.Figure; Assert.Equal(m.Figure, (int)Math.Round(m.Shown)); Assert.InRange(t * 14f - m.Figure, -1f, 3f); } Assert.InRange(jump, 1, 3);
    }

    [Fact] public void TheEngineMeterDropsAtOnceWhenAHigherGearTakesHold()
    {
        var m = new CabinMotion(); Run(m, 3f, Car(50f, 5900f, 2, 1f)); Assert.InRange(m.Rpm, 5700f, 5950f); Run(m, 0.25f, Car(50f, 3900f, 3, 1f)); Assert.InRange(m.Rpm, 3850f, 4150f); Assert.Equal(1, m.Shifts);
        // the nod of that change is small and gone within a second
        float most = 0f; Run(m, 1.2f, Car(50f, 3900f, 4, 1f), x => most = Math.Max(most, Math.Abs(x.Nod))); Assert.InRange(most, 0.08f, 0.9f); Assert.InRange(Math.Abs(m.Nod), 0f, 0.03f);
    }

    [Fact] public void PullingAwayRevsTheEngineAndIdlingNeverStandsPerfectlyStill()
    {
        var m = new CabinMotion(); Run(m, 3f, Car()); float lo = 9e9f, hi = 0f; Run(m, 3f, Car(), x => { lo = Math.Min(lo, x.Rpm); hi = Math.Max(hi, x.Rpm); }); Assert.InRange(hi - lo, 5f, 80f); Assert.InRange(lo, 700f, 760f);
        Run(m, 0.6f, Car(3f, 750f, 1, 1f)); Assert.InRange(m.Rpm, 1900f, 3000f); var dry = Car(); dry.OutOfFuel = true; Run(m, 3f, dry); Assert.True(m.Rpm < 5f);
    }

    [Fact] public void TheHandTakesTheSelectorTurnsItAndGoesBackToTheWheel()
    {
        var m = new CabinMotion(); Run(m, 2f, Car()); Assert.Equal(0f, m.Hand); Assert.Equal(0, m.LeverMoves);
        float most = 0f, last = 0f, step = 0f; Run(m, 1.2f, Car(2f, 900f, 1, 0.5f), x => { most = Math.Max(most, x.Hand); step = Math.Max(step, Math.Abs(x.Hand - last)); last = x.Hand; });
        Assert.InRange(most, 0.99f, 1f); Assert.True(step < 0.12f, "the hand moves, it does not jump"); Assert.Equal(0f, m.Hand); Assert.Equal(LeverPlace.Drive, m.Lever); Assert.Equal(3f, m.LeverTurn); Assert.Equal(1, m.LeverMoves);
        // reverse, and at once drive again before the hand is back: both are done, one after the other
        Run(m, 0.6f, Car(0f, 750f, -1)); Run(m, 2.2f, Car(1f, 900f, 1, 0.4f)); Assert.Equal(LeverPlace.Drive, m.Lever); Assert.Equal(3, m.LeverMoves); Assert.Equal(0f, m.Hand);
        // changing up on the road is the gearbox's own work
        most = 0f; Run(m, 1f, Car(60f, 3000f, 3, 0.6f), x => most = Math.Max(most, x.Hand)); Assert.Equal(0f, most); Assert.Equal(3, m.LeverMoves);
        // standing with the handbrake on: parked
        var p = Car(); p.Handbrake = true; Run(m, 3f, p); Assert.Equal(LeverPlace.Park, m.Lever);
    }

    [Fact] public void InABendBothHandsStayOnTheWheel() { var m = new CabinMotion(); Run(m, 2f, Car()); var i = Car(3f, 900f, 1, 0.5f); i.Steer = 0.9f; float most = 0f; Run(m, 1.2f, i, x => most = Math.Max(most, x.Hand)); Assert.Equal(0f, most); Assert.Equal(LeverPlace.Drive, m.Lever); }

    [Fact] public void BrakingLeansForwardAndPullingAwayBack()
    {
        var m = new CabinMotion(); Run(m, 2f, Car(90f, 3000f, 5)); float v = 90f; for (int k = 0; k < 60; k++) { v -= 0.4f; m.Step(1f / 60f, Car(v, 3000f, 5)); } Assert.InRange(m.Nod, 0.5f, 1.3f);
        Run(m, 2f, Car(v, 3000f, 5)); Assert.InRange(Math.Abs(m.Nod), 0f, 0.05f);
    }

    [Fact] public void TrafficLampsFollowThePedals()
    {
        var s = new TrafficLampState(); const float dt = 0.02f; for (int k = 0; k < 100; k++) s.Step(14f * dt, dt, 0); Assert.False(s.Brake);
        float v = 14f; for (int k = 0; k < 40; k++) { v -= 2.4f * dt; s.Step(v * dt, dt, 1); } Assert.True(s.Brake); Assert.Equal(1, s.Turn);
        for (int k = 0; k < 60; k++) s.Step(v * dt, dt, 0); Assert.False(s.Brake); for (int k = 0; k < 200; k++) { v = Math.Max(0f, v - 3f * dt); s.Step(v * dt, dt, 0); } Assert.True(s.Brake, "it stands with its foot on the brake");
        int changes = 0; bool was = s.Brake; for (int k = 0; k < 300; k++) { v = Math.Min(12f, v + 1.4f * dt); s.Step(v * dt * (1f + 0.02f * (k % 2)), dt, 0); if (s.Brake != was) { changes++; was = s.Brake; } } Assert.True(changes <= 2, $"{changes} flickers"); Assert.False(s.Brake);
    }

    [Theory] [InlineData(EngineTones.Voice.Four)] [InlineData(EngineTones.Voice.Six)] [InlineData(EngineTones.Voice.Eight)] [InlineData(EngineTones.Voice.Diesel)] [InlineData(EngineTones.Voice.Lorry)]
    public void AnEngineLoopClosesWithoutAClickAndSoundsAtItsFiringRate(EngineTones.Voice v)
    {
        foreach (bool pulling in new[] { false, true })
        {
            var d = EngineTones.Engine(v, pulling); Assert.Equal(EngineTones.Rate, d.Length); Assert.All(d, x => Assert.True(!float.IsNaN(x) && Math.Abs(x) <= 0.7f)); float rms = (float)Math.Sqrt(d.Average(x => x * x)); Assert.InRange(rms, 0.06f, 0.45f);
            float usual = 0f; for (int i = 1; i < d.Length; i++) usual = Math.Max(usual, Math.Abs(d[i] - d[i - 1])); Assert.True(Math.Abs(d[0] - d[d.Length - 1]) <= usual, "the seam is no larger a step than the sound itself makes");
            // the envelope beats as often as the cylinders fire (the ringing of the pipe lies above one and a half times that)
            float fire = EngineTones.BaseRpm(v) / 120f * EngineTones.Cylinders(v), best = 0f; int at = 0; for (int hz = 20; hz <= (int)(fire * 1.5f); hz++) { double a = 0, b = 0; for (int i = 0; i < d.Length; i++) { double p = 2 * Math.PI * hz * i / EngineTones.Rate, e = Math.Abs(d[i]); a += e * Math.Cos(p); b += e * Math.Sin(p); } float m = (float)Math.Sqrt(a * a + b * b); if (m > best) { best = m; at = hz; } }
            Assert.True(Math.Abs(at % fire) < 1.5f || Math.Abs(at % fire - fire) < 1.5f, $"{v} beats at {at} Hz, fires at {fire}");
        }
    }

    [Fact] public void EveryVehicleHasAVoiceAndTheShortSoundsEndInSilence()
    {
        foreach (var s in VehicleCatalog.All) { var v = EngineTones.VoiceOf(s); Assert.InRange(s.MaxRpm / EngineTones.BaseRpm(v), 1.2f, 3.6f); Assert.InRange(s.IdleRpm / EngineTones.BaseRpm(v), 0.2f, 0.9f); }
        foreach (var d in new[] { EngineTones.Shift(EngineTones.Voice.Four), EngineTones.Shift(EngineTones.Voice.Lorry), EngineTones.Click(), EngineTones.Tick(true), EngineTones.Tick(false), EngineTones.Air() }) { Assert.InRange(d.Max(x => Math.Abs(x)), 0.2f, 0.8f); Assert.InRange(Math.Abs(d[d.Length - 1]), 0f, 0.03f); Assert.True(d.Length < EngineTones.Rate); }
        EngineTones.Mix(0.1f, 0f, 0f, 0f, out var easy, out var pull, out var road); Assert.True(easy > 0.2f && pull == 0f && road == 0f); EngineTones.Mix(0.9f, 1f, 0.9f, 0.2f, out easy, out pull, out road); Assert.True(pull > easy && road > 0.2f && easy + pull + road < 1.8f);
    }
}
