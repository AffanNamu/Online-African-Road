using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using ARO.NetCore;
using Xunit;
using Xunit.Abstractions;

namespace NetCore.Tests
{
    /// <summary>Contracts between cities (docs/CONTRACTS.md): what is offered, what it pays, what lateness and hard driving cost, and that the server's SQL counts with the same numbers and the same roads.</summary>
    public class ContractTests
    {
        readonly ITestOutputHelper _out; public ContractTests(ITestOutputHelper o) { _out = o; }
        static readonly string Root = Up("Assets/_Project"); static string Up(string p) { var d = AppContext.BaseDirectory; while (!Directory.Exists(Path.Combine(d, p))) d = Path.GetDirectoryName(d); return d; }
        static readonly JsonSerializerOptions Fields = new JsonSerializerOptions { IncludeFields = true };
        static readonly RoadNetwork Net = new RoadNetwork(JsonSerializer.Deserialize<RoadNetworkData>(File.ReadAllText(Path.Combine(Root, "Assets/_Project/Resources/WorldMap/road_network.json")), Fields));
        static readonly StartPlacesFile Starts = JsonSerializer.Deserialize<StartPlacesFile>(File.ReadAllText(Path.Combine(Root, "Assets/_Project/Resources/Routes/start_places.json")), Fields);
        static readonly string PlacesFile = Path.Combine(Root, "Assets/_Project/Resources/WorldMap/contract_places.json");
        static ContractPlaces All => JsonSerializer.Deserialize<ContractPlaces>(File.ReadAllText(PlacesFile), Fields);
        static readonly Dictionary<string, string> Names = new Dictionary<string, string> { ["ng-lagos-ibadan"] = "the Ibadan road", ["ng-kano-city"] = "Kano", ["ng-lagos-apapa"] = "Apapa port", ["ng-lagos-victoria"] = "Victoria Island" };
        static List<string> Maps() => Net.Data.links.SelectMany(l => new[] { l.a.route, l.b.route }).Distinct().Where(r => Starts.places.Any(p => p.route == r && p.kind == StartPlaces.Depot)).ToList();

        [Fact]
        public void EveryMapOnTheRoadNetworkHasADepotWithOffers()
        {
            var all = All; Assert.Equal(Net.Data.links.SelectMany(l => new[] { l.a.route, l.b.route }).Distinct().Count(), all.depots.Length); Assert.Equal(Net.Data.links.Length * 2, all.gates.Length);
            foreach (var p in all.depots) for (int round = 0; round < 40; round++)
            {
                var l = ContractBoard.For(p.route, all, Net, round, 3); Assert.Equal(3, l.Count); Assert.Equal(3, l.Select(c => c.id).Distinct().Count()); Assert.Equal(3, l.Select(c => c.toRoute + c.cargo).Distinct().Count());
                foreach (var c in l)
                {
                    Assert.NotEqual(p.route, c.toRoute); Assert.InRange(c.driveKm, 1f, 150f); var cargo = ContractRules.CargoOf(c.cargo); Assert.InRange(c.kg, cargo.MinKg, cargo.MaxKg); var body = TrailerCatalog.ForCargo(c.cargo, cargo.Image, out var load); Assert.True(c.kg <= body.MaxLoadKg, $"{c.cargo} {c.kg} kg on {body.Id}"); Assert.True(TrailerCatalog.LoadKg(body, load, c.kg) == c.kg);
                    Assert.True(c.pay >= 150 && c.pay <= 30000, $"{c.fromName} to {c.toName}: {c.pay}"); Assert.Equal(c.urgent, c.minutes > 0f); Assert.InRange(c.minLevel, 1, 4); Assert.True(c.xp > 0);
                }
            }
            foreach (var p in all.depots) foreach (var c in ContractBoard.For(p.route, all, Net, 1, 3)) _out.WriteLine($"{c.fromName} to {c.toName}: {c.cargo} {c.kg / 1000f:0.0} t, {c.maps} maps, {c.driveKm:0.0} km driven, {c.roadKm:0} km of road, {c.pay} coins, {c.xp} XP, level {c.minLevel}{(c.urgent ? $", {c.minutes:0} min" : "")}{(c.fragile ? ", fragile" : "")}");
        }

        /// <summary>The depots and gates the server checks a truck against are the game's own: read from the maps, written into the migration (ARO_WRITE_CONTRACTS=1), compared on every run.</summary>
        [Fact]
        public void TheServerKnowsTheSameDepotsAndGates()
        {
            string sql = Path.Combine(Root, "supabase/migrations/20261229000001_intercity_contracts.sql"), text = File.ReadAllText(sql); const string A = "-- BEGIN MAP DATA (written by ContractTests, ARO_WRITE_CONTRACTS=1)\n", B = "-- END MAP DATA"; int a = text.IndexOf(A, StringComparison.Ordinal) + A.Length, b = text.IndexOf(B, StringComparison.Ordinal); Assert.True(a > A.Length && b >= a);
            var models = new Dictionary<string, RouteModel>(); foreach (var r in Maps()) models[r] = StartPlaceTests.ModelOf(r); string N(double v) => v.ToString(CultureInfo.InvariantCulture); string Q(string s) => "'" + s.Replace("'", "''") + "'"; float R(float v) => (float)Math.Round(v); var o = new System.Text.StringBuilder("insert into contract_depots(route, name, world_x, world_z) values\n");
            var all = new ContractPlaces { depots = Maps().Select(r => { var l = StartPlaces.Spots(models[r], StartPlaces.Depot); Assert.True(l.Count > 0, r + " has no depot"); return new ContractPlace { route = r, name = Names.TryGetValue(r, out var n) ? n : DriveRegions.Get(r).Name, x = R(l[0].X), z = R(l[0].Z) }; }).ToArray() };
            ContractGate End(LinkEnd here, LinkEnd there, RoadLink l) { var g = GatePlace.Of(models[here.route], new Gate { Link = l, Here = here, There = there }); Assert.True(g != null, l.id + ": no gate in " + here.route); return new ContractGate { link = l.id, route = here.route, x = R(g.At.X), z = R(g.At.Z) }; }
            all.gates = Net.Data.links.SelectMany(l => new[] { End(l.a, l.b, l), End(l.b, l.a, l) }).ToArray(); string json = "{\n \"depots\": [\n" + string.Join(",\n", all.depots.Select(d => $"  {{\"route\":\"{d.route}\",\"name\":\"{d.name}\",\"x\":{N(d.x)},\"z\":{N(d.z)}}}")) + "\n ],\n \"gates\": [\n" + string.Join(",\n", all.gates.Select(g => $"  {{\"link\":\"{g.link}\",\"route\":\"{g.route}\",\"x\":{N(g.x)},\"z\":{N(g.z)}}}")) + "\n ]\n}\n";
            o.Append(string.Join(",\n", all.depots.Select(d => $"  ({Q(d.route)}, {Q(d.name)}, {N(d.x)}, {N(d.z)})"))).Append(";\ninsert into contract_links(id, km, a_route, a_x, a_z, b_route, b_x, b_z) values\n"); string G(ContractGate g) => $"{Q(g.route)}, {N(g.x)}, {N(g.z)}";
            o.Append(string.Join(",\n", Net.Data.links.Select(l => $"  ({Q(l.id)}, {N(Math.Round(l.km, 2))}, {G(all.Gate(l.id, l.a.route))}, {G(all.Gate(l.id, l.b.route))})"))).Append(";\n");
            if (Environment.GetEnvironmentVariable("ARO_WRITE_CONTRACTS") == "1") { File.WriteAllText(sql, text.Substring(0, a) + o + text.Substring(b)); File.WriteAllText(PlacesFile, json); return; } Assert.Equal(o.ToString(), text.Substring(a, b - a)); Assert.Equal(json, File.ReadAllText(PlacesFile));
        }

        /// <summary>The server counts with the numbers of ContractRules.</summary>
        [Fact]
        public void TheServerCountsWithTheSameNumbers()
        {
            string sql = File.ReadAllText(Path.Combine(Root, "supabase/migrations/20261229000001_intercity_contracts.sql")); void Has(string t) => Assert.Contains(t, sql); string V(float f) => f.ToString("0.0###", CultureInfo.InvariantCulture);
            Has("('contract_winding', 1.3,"); Assert.Equal(1.3f, ContractRules.Winding); Has("('contract_road_share', 1.0 / 12.0,"); Assert.Equal(1f / 12f, ContractRules.RoadShare); Assert.Equal(ContractRules.RoadShare, ContractRules.FuelShare); Has($"('contract_coins_per_km', {ContractRules.CoinsPerKm:0},"); Has("('contract_minutes_per_km', 2.2,"); Assert.Equal(2.2f, ContractRules.MinutesPerKm); Has($"('contract_minutes_start', {ContractRules.MinutesToStart:0},");
            Has("('contract_late_per_minute', 0.02,"); Assert.Equal(0.02f, ContractRules.LatePerMinute); Has("('contract_late_least', 0.60,"); Assert.Equal(0.60f, ContractRules.LateLeast); Has("('contract_cargo_least', 0.40,"); Assert.Equal(0.40f, ContractRules.CargoLeast); Has($"('contract_fuel_kept_l', {ContractRules.FuelKeptL:0},");
            Has("p_fragile then 0.25"); Assert.Equal(0.25f, ContractRules.FragileMore); Has("p_special then 0.35"); Assert.Equal(0.35f, ContractRules.SpecialMore); Has("p_urgent then 0.20"); Assert.Equal(0.20f, ContractRules.UrgentMore); Has("p_kg - 20000) / 1000.0 * 0.012"); Assert.Equal(20000f, ContractRules.HeavyFrom); Assert.Equal(0.012f, ContractRules.HeavyMorePerTonne);
            Has("p_fragile then 2.5 else 1 end"); Assert.Equal(2.5f, ContractRules.FragilePerDamage); Assert.Equal(1f, ContractRules.CargoPerDamage); Has("p_cargo_pct >= 95 then 1"); Assert.Equal(5f, ContractRules.FreeWear); Has("r.km < 20 then 0 when r.km < 600 then 1 else 2"); Has("case v_class when 0 then 1 when 1 then 2 else 4 end"); Assert.Equal((1, 2, 4), (ContractRules.LevelFor(ContractClass.City), ContractRules.RegionalLevel, ContractRules.LongHaulLevel));
            foreach (var c in ContractRules.Cargo) Has($"('{c.Name}', {c.MinKg}, {c.MaxKg}, {c.Fragile.ToString().ToLowerInvariant()}, {c.Special.ToString().ToLowerInvariant()})");
        }

        [Fact]
        public void TheOwnersRoutesAreThere()
        {
            foreach (var (a, b, least) in new[] { ("ng-kano-city", "ng-lagos-island", 900f), ("ng-kano-city", "ng-yola-city", 700f), ("ng-yola-city", "ng-lagos-apapa", 1000f) })
            {
                var way = Net.Way(a, b); Assert.NotNull(way); float km = way.Sum(g => g.Link.km); Assert.True(km >= least, $"{a} to {b}: {km} km"); var c = ContractBoard.Make("x", All.Find(a), All.Find(b), way.Count + 1, km, ContractBoard.DriveKm(All, a, b, way), ContractRules.CargoOf("Containers"), 20000, false);
                Assert.Equal(ContractClass.LongHaul, c.Class); Assert.Equal(ContractRules.LongHaulLevel, c.minLevel); _out.WriteLine($"{c.fromName} to {c.toName}: {c.maps} maps, {c.driveKm} km driven, {c.roadKm} km of road, {c.pay} coins");
            }
        }

        [Fact]
        public void FurtherHeavierAndHarderPaysBetter()
        {
            long P(float drive, float km, int kg = 15000, bool f = false, bool s = false, bool u = false) => ContractRules.Pay(drive, km, kg, f, s, u);
            Assert.True(P(3, 400) > P(2, 200)); Assert.True(P(3, 400, 30000) > P(3, 400)); Assert.True(P(3, 400, f: true) > P(3, 400)); Assert.True(P(3, 400, s: true) > P(3, 400, f: true)); Assert.True(P(3, 400, u: true) > P(3, 400)); Assert.Equal(0, P(4, 977, 27500) % 10);
        }

        [Fact]
        public void LatenessAndHardDrivingCostButNeverEverything()
        {
            Assert.Equal(1f, ContractRules.LateShare(-3f)); Assert.Equal(1f, ContractRules.LateShare(0f)); Assert.Equal(0.98f, ContractRules.LateShare(0.2f), 3); Assert.Equal(0.60f, ContractRules.LateShare(500f), 3);
            Assert.Equal(100f, ContractRules.CargoPercent(0f, true)); Assert.Equal(75f, ContractRules.CargoPercent(10f, true), 3); Assert.Equal(90f, ContractRules.CargoPercent(10f, false), 3); Assert.Equal(1f, ContractRules.CargoShare(96f)); Assert.True(ContractRules.CargoShare(75f) < 0.8f); Assert.Equal(ContractRules.CargoLeast, ContractRules.CargoShare(0f), 3);
            var run = new ContractRun { contract = new CargoContract { pay = 1000, minutes = 30f, fragile = true, urgent = true }, loaded = true, loadedAt = 0, damageAtStart = 12f }; Assert.Equal(1000, run.PaysNow(29 * 60, 12f)); Assert.Equal("1 min left", run.Clock(29.5 * 60)); Assert.Equal("5 min late", run.Clock(34.2 * 60)); Assert.Equal(900, run.PaysNow(34.2 * 60, 12f)); Assert.True(run.PaysNow(0, 32f) < 600);
            run.contract.minutes = 0f; Assert.Equal("", run.Clock(1e6)); Assert.Equal(1000, run.PaysNow(1e6, 12f));
        }

        [Fact]
        public void TheRoadBetweenCitiesTakesFuelButNeverTheLastOfIt()
        {
            Assert.True(ContractRules.FuelAfter(300f, 390f, 0.4f) < 290f); Assert.True(ContractRules.FuelAfter(300f, 390f, 0.4f) > 250f); Assert.Equal(ContractRules.FuelKeptL, ContractRules.FuelAfter(16f, 3000f, 0.5f)); Assert.Equal(9f, ContractRules.FuelAfter(9f, 500f, 0.5f));      // a tank that was nearly empty is not filled either
        }
    }
}
