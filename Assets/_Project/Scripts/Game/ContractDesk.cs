using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ARO.Backend;
using ARO.Core;
using ARO.Jobs;
using ARO.NetCore;
using ARO.Vehicles;
using ARO.World;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Contracts between cities (docs/CONTRACTS.md): the depot of every map offers loads for other cities. The driver takes one there, connects the body it needs, drives by the roads that join the maps, and hands it over at the depot of the city it is for.
    /// The way through each map is the ordinary job drive (DrivingSession): this class says where it leads in this map (the depot, or the road out), carries the contract over the change of the map, and answers for the server.
    /// With an account the server makes the offers and pays (ContractService). Without one, on a test page (?contracts=1), the same rules make them here, nothing is paid, and the driver is told so.
    /// </summary>
    public sealed class ContractDesk : MonoBehaviour, IJobDesk
    {
        static ContractRun _run; static float _fuel = -1f, _damage = -1f; static VehicleWear _wear; const string KeepKey = "aro.contract";
        /// <summary>The contract on its way, or null. It lives on while the next map is loaded.</summary>
        public static ContractRun Run => _run;
        public static ContractDesk Current { get; private set; }

        DrivingSession _s; GameServices _svc; RouteModel _m; string _here; readonly Dictionary<string, CargoContract> _offers = new Dictionary<string, CargoContract>(); float _nextKeep; bool _late;
        static bool Practice => SmokeMode.Contracts;
        bool Online => _svc != null && _svc.Config != null && _svc.Config.IsConfigured && _svc.Api.IsSignedIn && !SmokeMode.Drive;
        static double Now => (DateTime.UtcNow - new DateTime(2020, 1, 1)).TotalSeconds;

        public void Init(DrivingSession s, GameServices svc, RouteDefinition route)
        {
            _s = s; _svc = svc; _m = route != null ? route.Model : null; _here = _m != null ? _m.Spec.routeId : ""; Current = this; if (_run == null && Practice) Recall(); s.VehicleSpawned += Spawned;
        }
        void OnDestroy() { if (_s != null) { _s.VehicleSpawned -= Spawned; if (ReferenceEquals(_s.Desk, this)) _s.Desk = null; } if (Current == this) Current = null; }

        // ---------------------------------------------------------------- the places
        static ContractPlaces _places;
        /// <summary>The depots that take part, and the roads out of every map (Resources/WorldMap/contract_places.json).</summary>
        static ContractPlaces Places { get { if (_places == null) { var ta = Resources.Load<TextAsset>("WorldMap/contract_places"); _places = ta != null ? JsonUtility.FromJson<ContractPlaces>(ta.text) : new ContractPlaces(); } return _places; } }
        static string CityOf(string route) { var p = Places.Find(route); return p != null ? p.name : DriveRegions.Get(route).Name; }
        bool Depot(out Vector3 at) { at = Vector3.zero; if (_m == null) return false; var l = StartPlaces.Spots(_m, StartPlaces.Depot); if (l.Count == 0) return false; at = new Vector3(l[0].X, l[0].Y, l[0].Z); return true; }

        // ---------------------------------------------------------------- the offers
        /// <summary>What this map's depot offers, as jobs for the list of a warehouse (WarehouseStop). Empty where there is no depot, no road out, or no server and no test.</summary>
        public async Task<JobDto[]> Offers()
        {
            if (_run != null || !Depot(out var at)) return new JobDto[0]; List<CargoContract> l;
            if (Practice) l = ContractBoard.For(_here, Places, GateKeeper.Network, (int)(Now / 1800.0), Warehouses.ShownJobs);
            else if (Online) { var r = await _svc.Contracts.Board(_here); if (!r.Ok) return new JobDto[0]; l = r.Value; }
            else return new JobDto[0];
            _offers.Clear(); var jobs = new List<JobDto>(); foreach (var c in l) { _offers[c.id] = c; var j = ToJob(c, at, at); j.destination.name = c.toName; j.cargo_description = c.urgent ? $"{c.minutes:0} min once loaded" : c.fragile ? "fragile, drive softly" : "no hurry"; jobs.Add(j); } return jobs.ToArray();
        }

        public bool IsOffer(JobDto j) => j != null && j.id != null && _offers.ContainsKey(j.id);

        JobDto ToJob(CargoContract c, Vector3 from, Vector3 to)
        {
            var cargo = ContractRules.CargoOf(c.cargo); int level = _svc != null && _svc.Profile != null ? _svc.Profile.level : 99; bool can = Practice || level >= c.minLevel; bool last = c.toRoute == _here;
            string name = last ? c.toName : NextName(c, out int left) + (left > 1 ? ", on the way to " + c.toName : "");
            return new JobDto { id = c.id, code = "ARO-" + (c.urgent ? "EXPRESS" : c.Class == ContractClass.LongHaul ? "LONG" : c.Class == ContractClass.Regional ? "CITY" : "TOWN"), cargo_type = c.cargo, cargo_image = cargo != null ? cargo.Image : null, cargo_weight_kg = c.kg, required_category = "truck", difficulty = c.difficulty, xp_reward = c.xp, reward = c.pay, distance_km = c.roadKm, min_level = c.minLevel, eligible = can, blocked_reason = can ? null : "level_too_low",
                fragile = c.fragile, special_handling = c.special, max_participants = 1, origin = new LocationDto { slug = "depot-" + c.fromRoute, name = "the Aro depot in " + c.fromName, city = c.fromName, world_x = from.x, world_z = from.z }, destination = new LocationDto { slug = "depot-" + c.toRoute, name = name, city = c.toName, world_x = to.x, world_z = to.z } };
        }

        string NextName(CargoContract c, out int left) { var way = GateKeeper.Network.Way(_here, c.toRoute); left = way == null ? 0 : way.Count; return left == 0 ? c.toName : way[0].There.name; }

        /// <summary>Where the load goes in this map: its depot, or the end of the road that leads on.</summary>
        bool Target(CargoContract c, out Vector3 at)
        {
            if (c.toRoute == _here) return Depot(out at); at = Vector3.zero; var way = GateKeeper.Network.Way(_here, c.toRoute); if (way == null || way.Count == 0) return false; var p = GatePlace.Of(_m, way[0]); if (p == null) return false; var q = p.At - p.Out * 6f; at = new Vector3(q.X, q.Y, q.Z); return true;
        }

        // ---------------------------------------------------------------- taking one
        public async Task<bool> Take(JobDto j)
        {
            if (_run != null || _s.Job != null || !IsOffer(j)) return false; var c = _offers[j.id]; string id = c.id; if (!Depot(out var from) || !Target(c, out var to)) return false;
            if (!Practice) { var r = await _svc.Contracts.Accept(c.id, _s.VehicleId); if (!r.Ok) { _s.Say(r.UserMessage, 6f, Severity.Error); return false; } id = r.Value; }
            _run = new ContractRun { contract = c, assignment = id }; Keep(true); Begin(from, to, false); Debug.Log($"[Contract] took {c.cargo} {c.kg} kg from {c.fromRoute} to {c.toRoute}: {c.maps} maps, {c.roadKm:0} km of road, {c.pay} coins{(c.urgent ? ", " + c.minutes.ToString("0") + " min" : "")}"); return true;
        }

        void Begin(Vector3 from, Vector3 to, bool loaded) { _s.Desk = this; _s.JobPay = Pay; _s.BeginJob(ToJob(_run.contract, from, to), _run.assignment, loaded); }

        // ---------------------------------------------------------------- from map to map
        /// <summary>The vehicle leaves this map by road (GateKeeper): what it carries and how it is goes along.</summary>
        public static void Leave(Gate g, VehicleController v)
        {
            if (v == null) return; _damage = v.damagePct; _wear = v.Wear; _fuel = _run != null ? ContractRules.FuelAfter(v.fuelL, g.Link.km, v.definition != null && v.definition.stats != null ? v.definition.stats.fuelBurnLPerKm : 0.35f) : v.fuelL; if (_run != null) { _run.damageOnTheWay = _damage; Debug.Log(System.FormattableString.Invariant($"[Contract] on the road by {g.Link.id}: {g.Link.km:0} km, fuel {v.fuelL:0} -> {_fuel:0} l")); }
        }

        static bool _carried;
        /// <summary>A test page that starts with a load on (SmokeMode.Carry).</summary>
        static void Carry()
        {
            if (_run != null || _carried || !SmokeMode.Carry(out var a, out var b)) return; _carried = true; var from = Places.Find(a); var to = Places.Find(b); var way = from == null || to == null ? null : GateKeeper.Network.Way(a, b); if (way == null || way.Count == 0) return; float km = 0f; foreach (var g in way) km += g.Link.km;
            var c = ContractBoard.Make("carry", from, to, way.Count + 1, km, ContractBoard.DriveKm(Places, a, b, way), ContractRules.CargoOf("Containers"), 20000, true); _run = new ContractRun { contract = c, assignment = c.id, loaded = true, loadedAt = Now }; Debug.Log($"[Contract] carries {c.cargo} {c.kg} kg from {a} to {b}: {c.pay} coins, {c.minutes:0} min");
        }

        void Spawned(VehicleController v)
        {
            Carry();
            if (_damage >= 0f && v != null) { v.damagePct = Mathf.Max(v.damagePct, _damage); v.Wear = _wear; if (_fuel >= 0f) v.fuelL = Mathf.Min(_fuel, v.definition != null ? v.definition.fuelCapacityL : _fuel); } _damage = _fuel = -1f; if (_run == null || v == null) return;
            var spec = v.definition != null ? VehicleCatalog.Find(v.definition.id) : null; if (spec == null || !spec.Head) return;      // in another vehicle the contract waits
            if (!_run.loaded && _run.contract.fromRoute != _here || !Target(_run.contract, out var to)) { _s.Say("Your contract waits in " + _run.contract.fromName + ".", 6f); return; }
            Depot(out var from); Begin(from, to, _run.loaded); if (_run.loaded && !Practice) _ = _svc.Contracts.EnterMap(_run.assignment, _here, v.transform.position);
            if (_run.loaded) _s.Say(_run.contract.toRoute == _here ? "Welcome to " + _run.contract.toName + ". Bring the load to the Aro depot." : "On through " + CityOf(_here) + " to " + _run.contract.toName + ".", 7f);
        }

        // ---------------------------------------------------------------- the desk that DrivingSession asks (IJobDesk)
        public bool AtGoal => _run == null || _run.contract.toRoute == _here;

        public async Task<Result<string>> Start(string assignment, Vector3 pos)
        {
            if (_run == null) return Result<string>.Fail("assignment_not_found", "This contract is not open any more."); if (!Practice) { var r = await _svc.Contracts.Start(assignment, pos); if (!r.Ok) return r; }
            _run.loaded = true; _run.loadedAt = Now; _run.damageAtStart = _s.Vehicle != null ? _s.Vehicle.damagePct : 0f; Keep(true); Debug.Log($"[Contract] loaded {_run.contract.cargo}"); return Result<string>.Success("");
        }
        public Task<Result<TelemetryResult>> SubmitTelemetry(string assignment, Vector3 pos) => Practice ? Task.FromResult(Result<TelemetryResult>.Success(new TelemetryResult { accepted = true })) : _svc.Contracts.Telemetry(assignment, _here, pos);
        public async Task<Result<string>> Abandon(string assignment) { Result<string> r = Practice ? Result<string>.Success("") : await _svc.Contracts.Abandon(assignment); End(); return r; }

        public async Task<Result<CompleteJobResult>> Complete(string assignment, float damage)
        {
            if (_run == null) return Result<CompleteJobResult>.Fail("assignment_not_found", "This contract is not open any more."); var c = _run.contract; float cargo = _run.CargoPercent(damage), late = _run.LateMinutes(Now); CompleteJobResult done;
            if (Practice) done = new CompleteJobResult { reward = _run.PaysNow(Now, damage), xp = c.xp }; else { var r = await _svc.Contracts.Complete(assignment, damage); if (!r.Ok) return r; done = r.Value; }
            Debug.Log(System.FormattableString.Invariant($"[Contract] delivered {c.cargo} to {c.toRoute}: cargo {cargo:0} %, {(late > 0f ? late.ToString("0") + " min late" : "in time")}, {done.reward} of {c.pay} coins")); End(); return Result<CompleteJobResult>.Success(done);
        }
        /// <summary>What the driver reads when a load is handed over; a test drive says that nothing was paid.</summary>
        public string Done(CompleteJobResult r) => Practice ? $"Delivered! In the full game this pays {r.reward:N0} coins and {r.xp:N0} XP." : null;

        void End() { _run = null; _offers.Clear(); PlayerPrefs.DeleteKey(KeepKey); if (_s != null) { _s.JobPay = null; } }

        /// <summary>The line under the job: what it pays as things stand, the time left, the state of the cargo.</summary>
        string Pay()
        {
            if (_run == null) return null; float d = _s.Vehicle != null ? _s.Vehicle.damagePct : 0f; string clock = _run.Clock(Now); return TripFormat.Money(_run.loaded ? _run.PaysNow(Now, d) : _run.contract.pay) + " coins" + (_run.loaded ? $"   Cargo {_run.CargoPercent(d):0}%" : "") + (clock.Length > 0 ? "   " + clock : _run.contract.urgent ? $"   {_run.contract.minutes:0} min once loaded" : "");
        }

        void Update()
        {
            if (_run == null || !_run.loaded) return; if (!_late && _run.LateMinutes(Now) > 0f) { _late = true; _s.Say("The load is late. It still pays, a little less every minute.", 6f, Severity.Warning); }
            if (Time.unscaledTime >= _nextKeep) { _nextKeep = Time.unscaledTime + 5f; if (_s.Vehicle != null) _run.damageOnTheWay = _s.Vehicle.damagePct; Keep(false); }
        }

        // ---------------------------------------------------------------- a phone may close the test page and load it again (LastPlace)
        [Serializable] class Kept { public ContractRun run; public double at; }
        void Keep(bool now) { if (!Practice || !(Application.absoluteURL ?? "").Contains("remember=1")) return; PlayerPrefs.SetString(KeepKey, JsonUtility.ToJson(new Kept { run = _run, at = Now })); if (now) PlayerPrefs.Save(); }
        void Recall()
        {
            var t = PlayerPrefs.GetString(KeepKey, ""); if (t.Length == 0) return; try { var k = JsonUtility.FromJson<Kept>(t); if (k != null && k.run != null && k.run.contract != null && Now - k.at < 3600 && LastPlace.Going) { _run = k.run; _damage = _run.damageOnTheWay; Debug.Log("[Contract] goes on after the page was loaded again"); } else PlayerPrefs.DeleteKey(KeepKey); }
            catch (Exception e) { PlayerPrefs.DeleteKey(KeepKey); Debug.LogWarning("[Contract] what was kept could not be read: " + e.Message); }
        }
    }
}
