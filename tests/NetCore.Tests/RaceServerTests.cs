using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ARO.NetCore;
using Xunit;

/// <summary>
/// The server's figures for races and the race garage (supabase/migrations/20261228000002_races_and_garage.sql) are the game's own: vehicles, prices, looks, races and the least time of every engine are written into the
/// migration from the same code the game runs, and this test fails when the two differ. To write them again before the migration is live: ARO_WRITE_RACE_FIGURES=1 dotnet test --filter RaceServer. Once it is live, a
/// change of a figure needs a migration of its own.
/// </summary>
public class RaceServerTests
{
    const string Begin = "--@@FIGURES@@", End = "--@@END@@", File0 = "20261228000002_races_and_garage.sql";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "supabase", "migrations"))) d = d.Parent; return d?.FullName ?? "/home/claude/online-african-road"; }
    static string F(double v, string f = "0.###") => v.ToString(f, Inv);
    static string Q(string s) => "'" + s.Replace("'", "''") + "'";

    /// <summary>The least time a car with this engine needs for the course: alone on the road and gone the moment the light turns green.</summary>
    static readonly float[] Lanes = { -6f, -2f, 2f, 6f };
    static float Least(string id, int stage)
    {
        var sim = new RaceSim(RaceTracks.All[0], Lanes, new[] { RaceSim.Make("x", id, stage, 0.34f, false) }, 1); var r = sim.Racers[0]; r.Reaction = 0f; for (int i = 0; i < 20000 && !r.Finished; i++) sim.Step(0.02f); return r.FinishTime;
    }

    static readonly Dictionary<string, (string cls, string drive, string engine, string fuel, string text, int level)> Words = new Dictionary<string, (string, string, string, string, string, int)>
    {
        ["van_danfo_01"] = ("City Minibus", null, "Petrol", "Petrol", "The yellow minibus of every Lagos street. Small engine, big heart.", 1),
        ["car_hatch_01"] = ("Compact Car", null, "Petrol", "Petrol", "The first car of every driver: light, cheap to run and easy to tune.", 1),
        ["pickup_01"] = ("Pickup", "4x4", "Turbo Diesel", "Diesel", "A pickup for work and rough roads.", 1),
        ["car_saloon_01"] = ("Saloon", null, "Petrol", "Petrol", "A clean saloon for the city and the highway.", 1),
        ["van_family_01"] = ("Family Van", null, "Petrol", "Petrol", "Room for the whole family, and more power than it looks.", 1),
        ["suv_sahel_01"] = ("Off-road SUV", "4x4", "Turbo Diesel", "Diesel", "A square 4x4 for sand, rain and broken roads.", 1),
        ["suv_family_01"] = ("SUV", "4x4", "Turbo Petrol", "Petrol", "A large, quiet SUV with real power.", 1),
        ["car_coupe_01"] = ("Sports Coupe", null, "Twin Turbo Petrol", "Petrol", "A coupe that was built to be fast.", 1),
        ["car_lux_01"] = ("Luxury Saloon", null, "V8 Petrol", "Petrol", "The car of chairmen: calm inside, very strong outside.", 1),
        ["car_sport_01"] = ("Supercar", null, "V10 Petrol", "Petrol", "The strongest car in the game.", 1),
        ["aro_titan_40"] = ("Tractor Unit", "4x2", "ARO Turbo Diesel", "Diesel", "The town head of the ARO Titan line.", 4),
        ["aro_titan_60"] = ("Tractor Unit", "6x4", "ARO Turbo Diesel", "Diesel", "A town head with three axles, a tall shield and a steel guard.", 5),
        ["aro_titan_440"] = ("Heavy Tractor Unit", "4x2", "ARO D12 Turbo Diesel", "Diesel", "A long-road head for containers and tanks.", 7),
        ["aro_titan_460"] = ("Heavy Tractor Unit", "6x4", "ARO D12 Turbo Diesel", "Diesel", "A long-road head for heavy bodies.", 8),
        ["aro_titan_560"] = ("Heavy Tractor Unit", "6x4", "ARO D15 Turbo Diesel", "Diesel", "The long-nose classic: chrome, two pipes and a deep voice.", 12),
        ["aro_titan_620"] = ("Heavy Tractor Unit", "6x4", "ARO D16 Turbo Diesel", "Diesel", "The strongest head on African roads.", 15),
    };

    static string Figures()
    {
        var b = new StringBuilder(); b.Append(Begin + "\n");
        string Stats(VehicleSpec s) => "'{\"powerHp\":" + F(s.PowerHp) + ",\"massKg\":" + F(s.MassKg) + ",\"torqueNm\":" + F(s.TorqueNm) + ",\"fuelBurnLPerKm\":" + F(s.BurnLPerKm) + "}'";
        b.Append("insert into vehicle_definitions(id, category, name, price, cargo_capacity_kg, passenger_capacity, fuel_capacity_l, max_speed_kmh, stats, unlock_level, description, vehicle_class, drive, engine, engine_hp, torque_nm, fuel_type, weight_kg, weight_basis, features, availability, picture_key, sort_order) values\n");
        var rows = new List<string>(); int sort = 400;
        foreach (var id in RaceEvents.Cars.Concat(new[] { "aro_titan_40", "aro_titan_60", "aro_titan_440", "aro_titan_460", "aro_titan_560", "aro_titan_620" }))
        {
            var s = VehicleCatalog.Find(id); var w = Words[id]; string N(string x) => x == null ? "null" : Q(x); var cls = EngineClasses.Of(s);
            rows.Add($" ({Q(id)}, {Q(s.Class)}, {Q(s.Name)}, {RacePrices.Car(id)}, {s.CargoKg}, {(s.Head ? 0 : s.Seats)}, {F(s.FuelL)}, {F(s.TopSpeedKmh)}, {Stats(s)}, {w.level}, {Q(w.text)}, {Q(w.cls)}, {N(w.drive)}, {Q(w.engine)}, {EngineClasses.Number(s.PowerHp)}, {F(s.TorqueNm)}, {Q(w.fuel)}, {F(s.MassKg)}, 'kerb', array[{Q(cls.Name + (cls.Heavy ? "" : " class"))}], 'available', {Q(id)}, {(s.Head ? 90 + EngineClasses.Number(s.PowerHp) / 100 : sort)})"); if (!s.Head) sort += 10;
        }
        b.Append(string.Join(",\n", rows) + "\non conflict (id) do nothing;\n");
        var t480 = VehicleCatalog.Find("aro_titan_480"); b.Append($"update vehicle_definitions set availability = 'available', stats = {Stats(t480)} where id = 'aro_titan_480';          -- its model is in the game now\n");
        foreach (var id in new[] { "truck_light_01", "truck_medium_01", "bus_city_01" }) { var s = VehicleCatalog.Find(id); b.Append($"update vehicle_definitions set stats = stats || '{{\"powerHp\":{F(s.PowerHp)}}}', engine_hp = {EngineClasses.Number(s.PowerHp)} where id = {Q(id)};\n"); }
        b.Append("insert into race_events(id, name, kind, prize, rivals_hp, sort_order) values\n"); rows.Clear(); sort = 10;
        foreach (var e in RaceEvents.All) { rows.Add($" ({Q(e.Id)}, {Q(e.Name)}, 'race', {e.Prize}, '{{{string.Join(",", e.Rivals.Select(r => EngineUpgrades.PowerHp(VehicleCatalog.Find(r.VehicleId), r.Stage)))}}}', {sort})"); sort += 10; }
        rows.Add(" ('trial', 'Time trial', 'trial', 0, '{}', 100)"); b.Append(string.Join(",\n", rows) + ";\n");
        var times = new SortedDictionary<int, float>(); foreach (var id in RaceEvents.Cars) foreach (var st in EngineUpgrades.All) { int hp = EngineUpgrades.PowerHp(VehicleCatalog.Find(id), st.Stage); float t = Least(id, st.Stage); times[hp] = times.TryGetValue(hp, out var had) ? Math.Min(had, t) : t; }
        b.Append("insert into race_times(hp, best_s) values\n " + string.Join(", ", times.Select((t, i) => (i > 0 && i % 8 == 0 ? "\n " : "") + $"({t.Key}, {F(t.Value, "0.00")})")) + ";\n");
        b.Append("insert into style_parts(kind, id, share, least) values\n"); rows.Clear();
        void Part(string kind, IEnumerable<StyleChoice> l, double share, int least) => rows.Add(" " + string.Join(", ", l.Select(c => $"({Q(kind)}, {Q(c.Id)}, {F(share * c.Times, "0.####")}, {least})")));
        Part("paint", VehicleStyles.Paints, 0.02, 300); Part("windows", VehicleStyles.Windows, 0.01, 200); Part("wheels", VehicleStyles.Wheels, 0.04, 500); Part("wheel_paint", VehicleStyles.WheelPaints, 0.01, 200);
        b.Append(string.Join(",\n", rows) + ";\n" + End); return b.ToString();
    }

    internal static string Sql() => File.ReadAllText(Path.Combine(Root(), "supabase", "migrations", File0)).Replace("\r\n", "\n");

    [Fact]
    public void TheServersFiguresAreTheGames()
    {
        string sql = Sql(), now = Figures(); int a = sql.IndexOf(Begin, StringComparison.Ordinal), z = sql.IndexOf(End, StringComparison.Ordinal) + End.Length; Assert.True(a > 0 && z > a);
        if (Environment.GetEnvironmentVariable("ARO_WRITE_RACE_FIGURES") == "1") { File.WriteAllText(Path.Combine(Root(), "supabase", "migrations", File0), sql.Substring(0, a) + now + sql.Substring(z)); return; }
        Assert.Equal(now, sql.Substring(a, z - a));
    }

    /// <summary>The rule the server checks a time with: an engine's class, the slowest honest time of a rival, and that no stronger engine is ever slower.</summary>
    [Fact]
    public void AStrongerEngineNeverNeedsMoreTime()
    {
        var all = RaceEvents.Cars.SelectMany(c => EngineUpgrades.All.Select(s => (hp: EngineUpgrades.PowerHp(VehicleCatalog.Find(c), s.Stage), t: Least(c, s.Stage)))).OrderBy(x => x.hp).ToList();
        for (int i = 1; i < all.Count; i++) if (all[i].hp > all[i - 1].hp) Assert.True(all[i].t < all[i - 1].t, all[i].hp + " hp"); else Assert.True(Math.Abs(all[i].t - all[i - 1].t) < 0.02f, all[i].hp + " hp differs from car to car");
        Assert.True(Sql().Contains("p_hp >= 600 then 'super' when p_hp >= 400 then 'sport' when p_hp >= 250 then 'power' when p_hp >= 150 then 'road' else 'city'")); Assert.Equal(new[] { 0, 150, 250, 400, 600 }, EngineClasses.All.Where(c => !c.Heavy).Select(c => c.FromHp).ToArray());
        // in the game a rival is never slower than the server allows for
        foreach (var e in RaceEvents.All) for (int seed = 1; seed <= 8; seed++)
        {
            var racers = e.Rivals.Select(r => RaceSim.Make(r.Name, r.VehicleId, r.Stage, 0.34f, false)).ToList(); racers.Add(RaceSim.Make("You", "car_sport_01", 3, 0.34f, true)); var end = RaceSim.Predict(RaceTracks.All[0], Lanes, racers, seed);
            foreach (var r in end.Where(r => r.VehicleId != "car_sport_01")) Assert.InRange(r.FinishTime, Least(r.VehicleId, r.Stage), Least(r.VehicleId, r.Stage) + 0.6f);
        }
    }
}
