using ARO.Backend;
using ARO.NetCore;
using ARO.Vehicles;
using ARO.World;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// New tyres on the road: stop beside a tyre mender's stand (RoadsideStands) and press F, or the same button as at a pump. The server decides, charges and answers, with the same request as the Garage's "Change" button
    /// (service_vehicle, part "tyres"; docs/VEHICLE_CARE.md). On a server that does not know wear yet nothing is offered: the stand is then only part of the street. PumpStop shows its line and passes on the press.
    /// </summary>
    public sealed class TyreStop : MonoBehaviour
    {
        DrivingSession _s; GameServices _svc; StandRenderer _stands; float _next, _nextQuote; bool _quoting, _paying, _at; ServiceQuote _quote; string _of; VehicleController _v;
        /// <summary>What the HUD says beside a stand ("" when there is nothing to say).</summary>
        public string Line { get; private set; } = "";
        /// <summary>The vehicle stands beside a stand and its tyres can be changed there.</summary>
        public bool Offers { get; private set; }

        public void Init(DrivingSession s, GameServices svc, StandRenderer stands) { _s = s; _svc = svc; _stands = stands; }
        bool Online => _svc != null && _svc.Config != null && _svc.Config.IsConfigured && _svc.Api.IsSignedIn && !string.IsNullOrEmpty(_s.VehicleId) && _s.VehicleId != "smoke-truck";

        void Update()
        {
            if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.25f; var v = _s != null && _s.Active ? _s.Vehicle : null; if (_v != v || _of != _s.VehicleId) { _v = v; _of = _s.VehicleId; _quote = null; _nextQuote = 0f; }
            bool at = false; if (v != null && v.SpeedKmh < TyreMender.StopKmh) { var p = v.transform.position; foreach (var s in _stands.Near) if (TyreMender.Beside(s, p.x, p.z)) at = true; }
            if (at && !_at) { _quote = null; _nextQuote = 0f; Debug.Log($"[Tyres] beside a tyre mender, worn {v.Wear.Tyres:0} %"); } _at = at;
            if (at && _quote == null && !_quoting && Online && Time.unscaledTime >= _nextQuote) Quote(); Say();
        }

        async void Quote()
        {
            _quoting = true; _nextQuote = Time.unscaledTime + 20f; string of = _of; var q = await _svc.Garage.Quote(of); _quoting = false; if (this == null || of != _of) return; if (q.Ok && q.Value != null) { _quote = q.Value; Say(); }
        }

        void Say()
        {
            bool known = _at && _quote != null && _quote.wear_known; Offers = known && !_paying && _quote.tyres_wear_pct >= TyreMender.FromPct; Line = !known ? "" : _paying ? TyreMender.Paying : TyreMender.Prompt(_quote.tyres_wear_pct, _quote.tyres_cost, "F");
        }

        public async void Request()
        {
            if (!Offers || _v == null || _paying) return; if (_quote.balance < _quote.tyres_cost) { _s.Say("Not enough money for new tyres.", 4f, Severity.Warning); return; } _paying = true; Say(); var v = _v; var r = await _svc.Garage.Service(_of, VehicleWear.Key(WearPart.Tyres)); _paying = false; if (this == null) return;
            Debug.Log($"[Tyres] change ok={r.Ok} error={r.ErrorCode}"); _quote = null; _nextQuote = 0f; if (!r.Ok) { Say(); _s.Say(r.UserMessage ?? "The tyres were not changed. Try again.", 6f, Severity.Error); return; }
            var n = r.Value; if (v != null) v.Wear = new VehicleWear(n.oil_wear_pct, n.brakes_wear_pct, n.tyres_wear_pct); _ = _svc.RefreshWallet(); Say(); _s.Say($"New tyres are on. You paid {GarageRules.Naira(n.cost)}.", 5f, Severity.Success);
        }
    }
}
