using System;
using System.Collections.Generic;
using System.Linq;

namespace ARO.NetCore
{
    /// <summary>One step of the engine upgrade ladder. Power multiplies the engine's own power; the prices are the owner's to decide (docs/RACES.md) and live on the server, never here.</summary>
    public sealed class EngineStage { public int Stage; public string Name, Note; public float Power; }

    public static class EngineUpgrades
    {
        static readonly EngineStage[] _all =
        {
            new EngineStage { Stage = 0, Name = "Stock", Note = "The engine the car came with", Power = 1f },
            new EngineStage { Stage = 1, Name = "Street", Note = "Better air, exhaust and tuning", Power = 1.20f },
            new EngineStage { Stage = 2, Name = "Sport", Note = "Turbo and stronger parts", Power = 1.40f },
            new EngineStage { Stage = 3, Name = "Race", Note = "A full race engine", Power = 1.65f },
        };
        public static IReadOnlyList<EngineStage> All => _all;
        public static EngineStage Get(int stage) => _all[Math.Max(0, Math.Min(_all.Length - 1, stage))];
        /// <summary>An engine's number is its horsepower (EngineClasses): the whole game shows, compares and races with that one figure.</summary>
        public static int PowerHp(VehicleSpec s, int stage) => EngineClasses.Number(s.PowerHp * Get(stage).Power);
        public static float PowerKw(VehicleSpec s, int stage) => PowerHp(s, stage) / 1.35962f;
    }

    /// <summary>
    /// The race set-up (owner, 2026-12-23: a player "will win only based on his car, if his car have the most powerful engine"). In a race, and only there, every vehicle of a class races at the class weight, with
    /// the same race gearbox, tyres and shape of engine curve, and its top speed follows from its engine power alone. So the engine's power is the one thing that separates two cars. Ordinary driving reads the catalog as before.
    /// </summary>
    public static class RaceTune
    {
        public const float ClassMassCarKg = 1500f, ClassMassHeavyKg = 8000f;
        /// <summary>Race tyres, the same for everyone (the stiffness of the wheels, as VehicleSpec.Grip).</summary>
        public const float Tyres = 1.8f;
        const float IdleShare = 0.12f, UpShare = 0.915f, DownShare = 0.42f;      // of the highest engine speed. A diesel turns slower than a sports engine, but both pull over the same part of their range
        const float SpeedCar = 40f, SpeedHeavy = 21f;            // km/h per cube root of a kilowatt: air drag grows with the square of the speed, so the power it takes grows with the cube
        const float Useful = 0.90f;                              // of the engine's power reaches the wheels at the best engine speed
        static readonly float[] Box = { 3.70f, 2.40f, 1.75f, 1.38f, 1.15f, 1.0f };

        public static bool Heavy(VehicleSpec s) => s.Class == "truck" || s.Class == "bus";
        public static float ClassMass(VehicleSpec s) => Heavy(s) ? ClassMassHeavyKg : ClassMassCarKg;
        public static float TopSpeed(VehicleSpec s, float powerKw) => (Heavy(s) ? SpeedHeavy : SpeedCar) * (float)Math.Pow(powerKw, 1.0 / 3.0);

        /// <summary>How much of its torque the engine still has at an engine speed: the curve VehicleController drives with.</summary>
        public static float TorqueShare(VehicleSpec s, float rpm) { float x = Mathx.Clamp01((rpm - s.IdleRpm) / (s.MaxRpm - s.IdleRpm)); return 1f - x * x * x * 0.8f; }

        /// <summary>The figures a vehicle races with. The vehicle keeps its own mass (its springs and tyres were made for it); its torque is scaled so that it accelerates as if it had the class mass.</summary>
        public static VehicleSpec For(VehicleSpec s, int stage, float wheelRadius)
        {
            float kw = EngineUpgrades.PowerKw(s, stage), peak = 0f, r = Math.Max(0.15f, wheelRadius);
            var t = s.Copy(); t.IdleRpm = s.MaxRpm * IdleShare; t.UpshiftRpm = s.MaxRpm * UpShare; t.DownshiftRpm = s.MaxRpm * DownShare; t.Grip = Tyres; t.PowerKw = kw;
            for (int i = 0; i <= 200; i++) { float rpm = t.IdleRpm + (t.UpshiftRpm - t.IdleRpm) * i / 200f; peak = Math.Max(peak, s.TorqueNm * TorqueShare(t, rpm) * rpm * (float)Math.PI / 30f / 1000f); }
            t.TopSpeedKmh = TopSpeed(s, kw);
            t.TorqueNm = s.TorqueNm * (kw * Useful / peak) * (s.MassKg / ClassMass(s));
            float wheelRpm = t.TopSpeedKmh / 3.6f / (2f * (float)Math.PI * r) * 60f;
            t.Gears = (float[])Box.Clone(); t.FinalDrive = t.UpshiftRpm * 0.97f / wheelRpm;          // the top gear reaches the top speed just before the engine would change up
            t.ReverseRatio = s.ReverseRatio * s.FinalDrive / t.FinalDrive;
            return t;
        }
    }

    /// <summary>A race ground: a world of its own (a route file made for racing, tools/races), with the start and finish lines on its main road and room to stop behind the finish. A new ground is a new file and a line here.</summary>
    public sealed class RaceTrack
    {
        public string Id, Name, RouteId; public float StartS, LengthM;
        public float FinishS => StartS + LengthM;
    }

    public static class RaceTracks
    {
        static readonly RaceTrack[] _all = { new RaceTrack { Id = "kano_raceway", Name = "Kano Raceway", RouteId = "ng-kano-raceway", StartS = 300f, LengthM = 2000f } };
        public static IReadOnlyList<RaceTrack> All => _all;
        public static RaceTrack ForRoute(string routeId) => _all.FirstOrDefault(t => t.RouteId == routeId);
    }

    public sealed class RaceRival { public string Name, VehicleId; public int Stage; public float R, G, B; }

    /// <summary>A race against computer drivers. Their engines are fixed and shown before the start: the player knows what it takes.</summary>
    public sealed class RaceEvent
    {
        public string Id, Name; public RaceRival[] Rivals;
        /// <summary>Coins for the first place, once a day (a proposal, see RacePrizes).</summary>
        public int Prize;
        /// <summary>A time trial: alone on the strip, against the clock. The best time of each engine class counts for the ranking.</summary>
        public bool Trial => Rivals.Length == 0;
        public int StrongestHp => Trial ? 0 : Rivals.Max(r => EngineUpgrades.PowerHp(VehicleCatalog.Find(r.VehicleId), r.Stage));
        public RaceRival Strongest => Rivals.OrderByDescending(r => EngineUpgrades.PowerKw(VehicleCatalog.Find(r.VehicleId), r.Stage)).First();
    }

    public static class RaceEvents
    {
        static RaceRival Rv(string name, string id, int stage, float r, float g, float b) => new RaceRival { Name = name, VehicleId = id, Stage = stage, R = r, G = g, B = b };
        static readonly RaceEvent[] _all =
        {
            new RaceEvent { Id = "danfo", Name = "Danfo run", Prize = 300, Rivals = new[] { Rv("Sani", "van_danfo_01", 0, 0.93f, 0.62f, 0.04f), Rv("Ngozi", "van_danfo_01", 1, 0.10f, 0.36f, 0.20f), Rv("Ibrahim", "van_danfo_01", 0, 0.70f, 0.70f, 0.68f) } },
            new RaceEvent { Id = "street", Name = "Street race", Prize = 500, Rivals = new[] { Rv("Tunde", "van_danfo_01", 2, 0.93f, 0.62f, 0.04f), Rv("Musa", "car_hatch_01", 2, 0.05f, 0.16f, 0.42f), Rv("Amina", "suv_sahel_01", 0, 0.72f, 0.72f, 0.70f) } },
            new RaceEvent { Id = "city", Name = "Kano cup", Prize = 1500, Rivals = new[] { Rv("Chidi", "car_saloon_01", 2, 0.75f, 0.76f, 0.78f), Rv("Halima", "suv_family_01", 1, 0.03f, 0.20f, 0.12f), Rv("Emeka", "car_lux_01", 0, 0.02f, 0.02f, 0.025f) } },
new RaceEvent { Id = "kings", Name = "Kings of Kano", Prize = 4000, Rivals = new[] { Rv("Bello", "car_lux_01", 1, 0.02f, 0.02f, 0.025f), Rv("Zainab", "car_coupe_01", 3, 0.82f, 0.82f, 0.80f), Rv("Danladi", "car_lux_01", 2, 0.02f, 0.10f, 0.42f) } },
        };
        /// <summary>The races against computer drivers.</summary>
        public static IReadOnlyList<RaceEvent> All => _all;
        public static readonly RaceEvent Trial = new RaceEvent { Id = "trial", Name = "Time trial", Prize = 0, Rivals = new RaceRival[0] };
        public static RaceEvent Find(string id) => id == Trial.Id ? Trial : _all.FirstOrDefault(e => e.Id == id);
        /// <summary>The cars a player can race today (cars and vans; the truck class comes with its own rivals).</summary>
        public static readonly string[] Cars = { "van_danfo_01", "car_hatch_01", "pickup_01", "car_saloon_01", "van_family_01", "suv_sahel_01", "suv_family_01", "car_coupe_01", "car_lux_01", "car_sport_01" };
    }

    /// <summary>Who drives a car in a race: the player on this device, the computer, or another player over the network (their car's place then comes from their own game, RaceSim.Place).</summary>
    public enum RaceDriverKind { Computer, Here, Online }

    /// <summary>One vehicle in a race. S is the distance of its middle along the road, Lat its place across it (positive = right of the centre line).</summary>
    public sealed class Racer
    {
        /// <summary>Who this is for a room of players (their player id); empty for a computer driver.</summary>
        public string Id = "";
        public string Name, VehicleId; public int Stage, Hp, Slot; public RaceDriverKind Driver; public bool IsPlayer => Driver == RaceDriverKind.Here; public VehicleSpec Tuned; public float WheelRadius = 0.34f, Length = 4.6f;
        public float R, G, B;
        public float S, V, Accel, Lat, LatV, Rpm, Reaction; public int Gear, Lane; public bool Braking;
        /// <summary>This player's own game says when they are home (a race of a room); it is not worked out here.</summary>
        public bool TimeIsTold;
        public float FinishTime = -1f; public bool Finished => FinishTime >= 0f;
        public Racer Copy() => (Racer)MemberwiseClone();
    }

    /// <summary>
    /// The race: the clock, the computer drivers and the order. Pure and deterministic; the game steps it with the physics clock and tells it where the player's real car is. The computer drivers use the same
    /// engine, gears and tyres as the player's car would (RaceTune), so nobody is given speed that their engine does not have.
    /// </summary>
    public sealed class RaceSim
    {
        public const float GridGapM = 8f, CountdownS = 4f, StopDecel = 7.0f, LaneSpeed = 2.8f;
        public readonly RaceTrack Track; public readonly float[] Lanes; public readonly List<Racer> Racers = new List<Racer>();
        /// <summary>Seconds since the start signal; negative during the countdown.</summary>
        public float Clock { get; private set; }
        public bool Started => Clock >= 0f;
        /// <summary>1 = dry road, less in the rain (what the weather does to the player's tyres it does to everyone's).</summary>
        public float Grip = 1f;

        public RaceSim(RaceTrack track, IEnumerable<float> lanes, IEnumerable<Racer> racers, int seed)
        {
            Track = track; Lanes = lanes.OrderBy(x => x).ToArray(); if (Lanes.Length == 0) throw new ArgumentException("a race needs a lane");
            // everybody starts on the same line, one car to a lane: the strongest rival and the player side by side in the middle, the others outside them. A field larger than the lanes fills a second row
            Racers.AddRange(racers.OrderBy(r => r.IsPlayer ? 1 : 0).ThenByDescending(r => r.Tuned.PowerKw)); var me = Racers.FirstOrDefault(r => r.IsPlayer);
            if (me != null && Racers.Count > 2) { Racers.Remove(me); Racers.Insert(1, me); }
            var middleOut = Enumerable.Range(0, Lanes.Length).OrderBy(l => Math.Abs(l - (Lanes.Length - 1) * 0.5f)).ThenBy(l => l).ToArray();
            for (int i = 0; i < Racers.Count; i++)
            {
                var r = Racers[i]; r.Slot = i; r.Lane = middleOut[i % Lanes.Length]; r.S = SlotS(i); r.Lat = Lanes[r.Lane]; r.V = 0f; r.Gear = 0; r.FinishTime = -1f;
                r.Reaction = r.Driver == RaceDriverKind.Computer ? 0.12f + 0.16f * Mathx.Hash01(seed, i) : 0f;
            }
            Clock = -CountdownS;
        }

        /// <summary>A race between the players of a room: each has the place on the grid that the room gives them, the same on everybody's device.</summary>
        public void Join(Racer r, int slot)
        {
            if (!Racers.Contains(r)) Racers.Add(r); var middleOut = Enumerable.Range(0, Lanes.Length).OrderBy(l => Math.Abs(l - (Lanes.Length - 1) * 0.5f)).ThenBy(l => l).ToArray();
            r.Slot = slot; r.Lane = middleOut[slot % Lanes.Length]; r.S = SlotS(slot); r.Lat = Lanes[r.Lane]; r.V = 0f; r.Gear = 0; r.FinishTime = -1f; r.Reaction = 0f;
        }
        /// <summary>The clock of a race with others is the shared one, not the sum of this device's steps.</summary>
        public void SetClock(float t) { Clock = t; }

        public float SlotS(int slot) => Track.StartS - 3.2f - slot / Lanes.Length * GridGapM;
        public Racer Player => Racers.FirstOrDefault(r => r.IsPlayer);

        /// <summary>Where a car that a person drives really is: this player's from its physics, another player's from the network. Call before Step.</summary>
        public void Place(Racer r, float s, float v, float lat) { if (r == null || r.Driver == RaceDriverKind.Computer) return; r.LatV = 0f; r.S = s; r.V = v; r.Lat = lat; if (r.Driver == RaceDriverKind.Online) r.Lane = NearestLane(lat); }

        public int NearestLane(float lat) { int b = 0; for (int i = 1; i < Lanes.Length; i++) if (Math.Abs(Lanes[i] - lat) < Math.Abs(Lanes[b] - lat)) b = i; return b; }

        public void Step(float dt)
        {
            Clock += dt;
            foreach (var r in Racers)
            {
                if (r.Driver == RaceDriverKind.Computer) Drive(r, dt);
                if (!r.TimeIsTold && !r.Finished && r.S >= Track.FinishS && Started) r.FinishTime = Math.Max(0.01f, Clock - (r.V > 0.5f ? (r.S - Track.FinishS) / r.V : 0f));
            }
        }

        /// <summary>The acceleration of a race car at a speed with the pedal down: engine curve, race gearbox, the tyres' hold and the top speed. The gear changes with it.</summary>
        public static float Pull(Racer r, float grip)
        {
            var s = r.Tuned; float wheelRpm = r.V / (2f * (float)Math.PI * r.WheelRadius) * 60f;
            for (int i = 0; i < 6; i++)
            {
                r.Rpm = Mathx.Clamp(wheelRpm * s.Gears[r.Gear] * s.FinalDrive, s.IdleRpm, s.MaxRpm);
                if (r.Rpm > s.UpshiftRpm && r.Gear < s.Gears.Length - 1) r.Gear++; else if (r.Rpm < s.DownshiftRpm && r.Gear > 0) { r.Gear--; if (wheelRpm * s.Gears[r.Gear] * s.FinalDrive > s.UpshiftRpm) { r.Gear++; break; } } else break;
            }
            if (r.V * 3.6f >= s.TopSpeedKmh) return 0f;
            float force = s.TorqueNm * RaceTune.TorqueShare(s, r.Rpm) * s.Gears[r.Gear] * s.FinalDrive / r.WheelRadius, hold = s.MassKg * 9.81f * 0.55f * s.Grip * 0.6f * grip;
            return Math.Min(force, hold) / s.MassKg;
        }

        void Drive(Racer r, float dt)
        {
            if (Clock < r.Reaction) { r.V = 0f; r.Accel = 0f; r.Rpm = r.Tuned.IdleRpm; return; }
            float a;
            if (r.Finished) { a = r.V > 0f ? -StopDecel : 0f; r.Braking = r.V > 0f; }
            else
            {
                a = Pull(r, Grip); r.Braking = false; ChooseLane(r);
                var lead = Ahead(r, r.Lat, out float gap);
                bool round = Math.Abs(Lanes[r.Lane] - r.Lat) > 0.6f && gap > 0.8f && r.V < 4f;                 // creeping round a car that stands still
                if (!round && lead != null && gap < 5f + Math.Max(0f, r.V - lead.V) * 0.8f && r.V > lead.V - 0.3f) { a = Math.Min(a, gap < 2f ? -5f : (lead.V - r.V) * 1.5f); r.Braking = a < -1f; }
            }
            r.Accel = a; float v0 = r.V; r.V = Math.Max(0f, Math.Min(r.V + a * dt, Math.Max(v0, r.Tuned.TopSpeedKmh / 3.6f))); r.S += (v0 + r.V) * 0.5f * dt;
            float want = Lanes[r.Lane] - r.Lat, limit = LaneSpeed * Mathx.Clamp01(r.V / 5f); r.LatV = Mathx.Lerp(r.LatV, Mathx.Clamp(want * 1.6f, -limit, limit), Math.Min(1f, dt * 4f)); r.Lat += r.LatV * dt;
        }

        Racer Ahead(Racer r, float lat, out float gap)
        {
            Racer best = null; gap = float.MaxValue;
            foreach (var o in Racers) { if (o == r || o.S <= r.S || Math.Abs(o.Lat - lat) > 2.2f) continue; float g = o.S - r.S - (o.Length + r.Length) * 0.5f; if (g < gap) { gap = g; best = o; } }
            return best;
        }

        /// <summary>Goes round a slower car: into the lane where there is more room, when nobody is beside it there. Also what the player's steering help and the test driver use.</summary>
        public void ChooseLane(Racer r)
        {
            if (Lanes.Length < 2 || Math.Abs(r.Lat - Lanes[r.Lane]) > 0.6f) return;                        // still changing
            var lead = Ahead(r, r.Lat, out float gap); if (lead == null || gap > 10f + Math.Max(0f, r.V - lead.V) * 3f || r.V < lead.V - 1f) return;
            int best = r.Lane; float room = gap;
            for (int l = Math.Max(0, r.Lane - 1); l <= Math.Min(Lanes.Length - 1, r.Lane + 1); l++)
            {
                if (l == r.Lane || !Clear(r, l)) continue;
                var o = Ahead(r, Lanes[l], out float g); if (o == null) g = 1e6f; if (g > room + 6f) { room = g; best = l; }
            }
            r.Lane = best;
        }

        bool Clear(Racer r, int lane)
        {
            foreach (var o in Racers)
            {
                if (o == r || (Math.Abs(o.Lat - Lanes[lane]) > 2.2f && o.Lane != lane)) continue; float d = o.S - r.S, need = (o.Length + r.Length) * 0.5f + 1.2f;
                if (Math.Abs(d) < need || (d < 0f && -d < need + Math.Max(0f, o.V - r.V) * 2.2f)) return false;
            }
            return true;
        }

        /// <summary>The order: those who have finished by their time, then the others by how far they are.</summary>
        public List<Racer> Order() => Racers.OrderBy(r => r.Finished ? 0 : 1).ThenBy(r => r.Finished ? r.FinishTime : -r.S).ToList();
        public int PlaceOf(Racer r) => Order().IndexOf(r) + 1;
        public bool AllRivalsFinished { get { foreach (var r in Racers) if (!r.IsPlayer && !r.Finished) return false; return true; } }

        /// <summary>The result list for the moment the player is home: whoever is still on the road gets the time they are on their way to, worked out on copies. The race itself goes on unchanged.</summary>
        public List<Racer> Result()
        {
            var sim = new RaceSim(Track, Lanes, new Racer[0], 0) { Clock = Clock, Grip = Grip }; foreach (var r in Racers) { var c = r.Copy(); if (c.Driver == RaceDriverKind.Online && !c.Finished) { c.Driver = RaceDriverKind.Computer; c.Reaction = 0f; c.TimeIsTold = false; } sim.Racers.Add(c); }
            for (int i = 0; i < 20000 && !sim.AllRivalsFinished; i++) sim.Step(0.02f);
            return sim.Order();
        }

        /// <summary>The race as it goes when every car, the player's too, is driven by the computer: what the garage can promise and the tests check.</summary>
        public static List<Racer> Predict(RaceTrack track, IEnumerable<float> lanes, IEnumerable<Racer> racers, int seed)
        {
            var sim = new RaceSim(track, lanes, racers, seed); foreach (var r in sim.Racers) if (r.Driver != RaceDriverKind.Computer) { r.Driver = RaceDriverKind.Computer; r.Reaction = 0.25f; }
            for (int i = 0; i < 20000 && !sim.AllRivalsFinished; i++) sim.Step(0.02f);
            return sim.Order();
        }

        public static Racer Make(string name, string vehicleId, int stage, float wheelRadius, bool player)
        {
            var spec = VehicleCatalog.Find(vehicleId); if (spec == null) throw new ArgumentException("unknown vehicle " + vehicleId);
            return new Racer { Name = name, VehicleId = vehicleId, Stage = EngineUpgrades.Get(stage).Stage, Hp = EngineUpgrades.PowerHp(spec, stage), Tuned = RaceTune.For(spec, stage, wheelRadius), WheelRadius = wheelRadius, Driver = player ? RaceDriverKind.Here : RaceDriverKind.Computer };
        }

        public static string PlaceText(int place) => place + (place % 100 >= 11 && place % 100 <= 13 ? "th" : place % 10 == 1 ? "st" : place % 10 == 2 ? "nd" : place % 10 == 3 ? "rd" : "th");
        public static string TimeText(float s) => s < 0f ? "-" : ((int)(s / 60f)) + ":" + (s % 60f).ToString("00.00", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A race as a map can draw it: the course as a line of world points, the start and the finish on it, and where every racer is now. This is all that the map screen in the car (or any other map) needs to read;
    /// it never touches the race. RaceSession.Map holds it while a race is on and is null otherwise.
    /// </summary>
    public sealed class RaceMap
    {
        public sealed class Dot { public string Id, Name; public float X, Z, HeadingDeg, Done, R, G, B; public int Place; public bool IsPlayer, Finished; public RaceDriverKind Driver; }
        /// <summary>World x and z along the middle of the strip, from the start line to the finish line, every StepM metres.</summary>
        public readonly V2[] Course; public const float StepM = 20f;
        public readonly string Name; public readonly V2 Start, Finish; public readonly float LengthM, WidthM;
        /// <summary>The racers, first place first. The same objects from one Refresh to the next.</summary>
        public readonly List<Dot> Racers = new List<Dot>();
        /// <summary>Metres the player still has to go, and their next goal on the map (the finish).</summary>
        public float ToGoM { get; private set; }
        readonly RoadCorridor _road; readonly RaceSim _sim; readonly Dictionary<Racer, Dot> _of = new Dictionary<Racer, Dot>();

        public RaceMap(RoadCorridor road, RaceSim sim)
        {
            _road = road; _sim = sim; var t = sim.Track; Name = t.Name; LengthM = t.LengthM; WidthM = sim.Lanes[sim.Lanes.Length - 1] - sim.Lanes[0] + 4.5f; int n = Math.Max(1, (int)Math.Ceiling(t.LengthM / StepM)); Course = new V2[n + 1];
            for (int i = 0; i <= n; i++) Course[i] = At(t.StartS + t.LengthM * i / n, 0f); Start = Course[0]; Finish = Course[n];
            foreach (var r in sim.Racers) { var d = new Dot { Id = r.Id, Name = r.Name, IsPlayer = r.IsPlayer, R = r.R, G = r.G, B = r.B }; _of[r] = d; Racers.Add(d); } Refresh();
        }

        V2 At(float s, float lat) { _road.Spline.FrameAt(s, out var p, out _, out var r); return new V2(p.X + r.X * lat, p.Z + r.Z * lat); }

        /// <summary>Brings the places up to date; RaceSession does it with every step of the race.</summary>
        public void Refresh()
        {
            var order = _sim.Order(); Racers.Clear();
            for (int i = 0; i < order.Count; i++)
            {
                var r = order[i]; if (!_of.TryGetValue(r, out var d)) _of[r] = d = new Dot { Id = r.Id, Name = r.Name, IsPlayer = r.IsPlayer, R = r.R, G = r.G, B = r.B }; /* a player of the convoy who came to the grid later */ float s = Math.Max(0f, Math.Min(_road.Length, r.S)); var p = At(s, r.Lat); _road.Spline.TangentAt(s, out float tx, out float tz);
                d.X = p.X; d.Z = p.Y; d.HeadingDeg = (float)(Math.Atan2(tx, tz) * 180.0 / Math.PI); d.Done = Mathx.Clamp01((r.S - _sim.Track.StartS) / LengthM); d.Place = i + 1; d.Finished = r.Finished; d.Driver = r.Driver; Racers.Add(d); if (r.IsPlayer) ToGoM = Math.Max(0f, _sim.Track.FinishS - r.S);
            }
        }
    }

    /// <summary>
    /// Holds a car with real wheels to what its engine is worth in a race. Wheel slip, heavy rims and which axle is driven take a different share of the power in every model (the first race pictures: 245 hp in
    /// the front-driven saloon lost to 231 hp), so while the pedal is down a reference speed grows by the race rules, and the car is pushed or held back gently towards it. Off the pedal, on the brake, in the air or
    /// after a knock there is no reference: the car is then as fast as it really is.
    /// </summary>
    public sealed class RacePace
    {
        const float Gain = 5f, MostPush = 3.5f, Knock = 1.5f;       // 1/s, m/s2, m/s
        readonly Racer _r; bool _on;
        public RacePace(Racer r) { _r = r.Copy(); }
        /// <summary>Extra acceleration along the road (m/s2) for this step.</summary>
        public float Push(float speed, float throttle, bool free, float grip, float dt)
        {
            if (!free || throttle < 0.05f || speed < -0.5f) { _on = false; return 0f; }
            if (!_on || Math.Abs(_r.V - speed) > Knock) { _on = true; _r.V = Math.Max(0f, speed); }
            _r.V = Math.Min(_r.V + RaceSim.Pull(_r, grip) * Mathx.Clamp01(throttle) * dt, Math.Max(_r.V, _r.Tuned.TopSpeedKmh / 3.6f));
            return Mathx.Clamp((_r.V - speed) * Gain, -MostPush, MostPush);
        }
    }

    /// <summary>
    /// Steering that holds a car in a lane: the race's steering help (the player presses the pedal and chooses the lane; the engine decides) and the test driver. Everything is relative to the road:
    /// errors are positive to the right, and so is the answer (-1..1, as in VehicleInputState).
    /// </summary>
    public static class LaneKeeper
    {
        /// <param name="off">metres the car stands right of the lane's middle</param>
        /// <param name="heading">radians the car points right of the road</param>
        /// <param name="curvature">of the road, 1/m, positive when it turns right</param>
        public static float Steer(float off, float heading, float curvature, float speedMs, float wheelbase, float maxSteerRad, float authority)
        {
            float v = Math.Max(6f, speedMs), angle = -heading * Mathx.Clamp(1.1f - v * 0.006f, 0.6f, 1.1f) - (float)Math.Atan2(0.9f * off, v) + wheelbase * curvature * (1f + v * v * 0.0006f);
            return Mathx.Clamp(angle / (maxSteerRad * Math.Max(0.1f, authority)), -1f, 1f);
        }
    }
}
