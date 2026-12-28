using System;

namespace ARO.NetCore
{
    /// <summary>What a computer driver does about the others: blows the horn, throws up a hand, calls out something short, or a danfo calls for passengers.</summary>
    public enum ReactionKind { Horn, Hand, Shout, Passengers }

    public readonly struct Reaction
    {
        public readonly int Agent; public readonly ReactionKind Kind; public readonly string Line;
        public Reaction(int agent, ReactionKind kind, string line = null) { Agent = agent; Kind = kind; Line = line; }
    }

    /// <summary>
    /// How the computer drivers of a city drive. A route picks one by name (traffic.style in its file; docs/DRIVING_STYLES.md); a route that names none drives "calm", with exactly the car following it
    /// always had. "hurried" is a Lagos afternoon: little distance, quick starts, danfos that stop for passengers without warning and rush off again, cars that cut into the next lane, okadas and
    /// kekes that squeeze past whatever stands. The lines drivers call out are friendly: no insults, nothing about where anybody comes from or what they believe (a test reads them).
    /// </summary>
    public sealed class DrivingStyle
    {
        public string Name = "calm";
        // car following, as factors on the figures of the vehicle's kind (IdmParams)
        public float Headway = 1f, StandGap = 1f, Accel = 1f, Brake = 1f;
        public float FactorLow = 0.85f, FactorHigh = 1.10f, OverLimit = 1.05f;      // the driver's own speed, and how much of the limit is taken
        public float GapSeconds = 4f, MinGapSeconds = 1.5f, ReleaseRate = 0.1f;     // the gap wanted at a junction, and how a long wait shrinks it
        public bool Weaves;                                                         // changes lane, squeezes past
        public float CutInGap = 12f;                                                // the room behind that is enough to pull into the next lane, metres
        public float PassengerStopsPerMinute, StopShort = 4f, StopLong = 9f, StopBrake = 3.5f;
        public float Patience = 7f, HornEvery = 9f, HandChance = 0.15f, ShoutChance = 0.10f;      // seconds behind somebody who could go before the horn; then how often, and what comes with it
        public float BeepWhenPassing;                                               // how often a driver taps the horn when squeezing past or pulling into the next lane
        public bool HornsInQueues;                                                  // also when the one in front is stuck too
        public int Cars = 45, Taxis = 15, Minibuses = 15, Trucks = 15, Motorcycles = 10;           // of every hundred
        /// <summary>On the streets of a town there are more okadas (owner, 2026-12-27): of every hundred; the others share the rest as above.</summary>
        public int TownMotorcycles = 20;
        public string[] Blocked = { "Easy, my friend.", "You fit go now.", "Road dey free o.", "No wahala, take your time.", "After you!" };
        public string[] Calls = { "Enter, enter!", "One more person!" };

        public IdmParams Tune(IdmParams p) => new IdmParams { DesiredSpeed = p.DesiredSpeed, MaxAccel = p.MaxAccel * Accel, ComfortDecel = p.ComfortDecel * Brake, TimeHeadway = p.TimeHeadway * Headway, MinGap = Math.Max(0.8f, p.MinGap * StandGap), Length = p.Length };

        public TrafficKind Pick(int r) => r < Cars ? TrafficKind.Car : r < Cars + Taxis ? TrafficKind.Taxi : r < Cars + Taxis + Minibuses ? TrafficKind.Minibus : r < Cars + Taxis + Minibuses + Trucks ? TrafficKind.Truck : TrafficKind.Motorcycle;

        /// <summary>The same for a street network; `r` 0 to 99.</summary>
        public TrafficKind PickTown(int r) => r < TownMotorcycles ? TrafficKind.Motorcycle : Pick((r - TownMotorcycles) * (Cars + Taxis + Minibuses + Trucks) / (100 - TownMotorcycles));

        public static readonly DrivingStyle Calm = new DrivingStyle();

        public static readonly DrivingStyle Brisk = new DrivingStyle
        {
            Name = "brisk", Headway = 0.85f, StandGap = 0.85f, Accel = 1.2f, Brake = 1.15f, FactorLow = 0.92f, FactorHigh = 1.18f, OverLimit = 1.12f, GapSeconds = 3.4f, MinGapSeconds = 1.4f, ReleaseRate = 0.12f,
            Weaves = true, CutInGap = 8f, PassengerStopsPerMinute = 0.5f, StopBrake = 2.8f, Patience = 3.5f, HornEvery = 6f, BeepWhenPassing = 0.25f, HandChance = 0.2f, ShoutChance = 0.2f,
            Blocked = new[] { "Oga, green light!", "Abeg shift small.", "You fit go now.", "We dey wait o.", "Move small, thank you!" }
        };

        public static readonly DrivingStyle Hurried = new DrivingStyle
        {
            Name = "hurried", Headway = 0.55f, StandGap = 0.6f, Accel = 1.45f, Brake = 1.35f, FactorLow = 1.0f, FactorHigh = 1.28f, OverLimit = 1.18f, GapSeconds = 2.6f, MinGapSeconds = 1.2f, ReleaseRate = 0.2f,
            Weaves = true, CutInGap = 3f, PassengerStopsPerMinute = 1.6f, StopShort = 3f, StopLong = 7f, StopBrake = 4.5f, Patience = 1.4f, HornEvery = 3.5f, HandChance = 0.35f, ShoutChance = 0.4f, HornsInQueues = true, BeepWhenPassing = 0.6f,
            Cars = 36, Taxis = 18, Minibuses = 24, Trucks = 8, Motorcycles = 14, TownMotorcycles = 23,
            Blocked = new[] { "Oga, abeg move!", "Shift small na!", "My guy, go now!", "Wetin dey happen for front?", "I dey late o!", "Oga driver, sleep don catch you?", "Abeg, abeg, abeg!", "Road no be parking space o!", "Small small, we go reach.", "Chairman, carry go!" },
            Calls = new[] { "Enter with your change o!", "One more person, one more!", "Hold your change!", "Two chance dey back!", "O wa o! Somebody dey drop!", "Go, driver, go!" }
        };

        /// <summary>The style a route names. An empty or unknown name is calm: a city never fails to load because of a word.</summary>
        public static DrivingStyle For(string name)
        {
            switch ((name ?? "").Trim().ToLowerInvariant()) { case "hurried": return Hurried; case "brisk": return Brisk; default: return Calm; }
        }

        public static readonly string[] Names = { "calm", "brisk", "hurried" };
    }
}
