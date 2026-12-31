using ARO.NetCore;
using ARO.Vehicles;
using ARO.World;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Test pages only (?smoke=drive&amp;people=1&amp;street=danfo|seller|tyres): `danfo` waits until a danfo of the traffic stops for passengers not far away and films it from the walkway; `seller` puts the player's car at the
    /// kerb where the traffic waits before a junction and films the street seller who comes to its window; `tyres` puts it beside the nearest tyre mender. The game stands still at every picture: "[StreetCam] shot N at T: ...". People, danfos and sellers are the game's own.
    /// </summary>
    public class StreetCam : MonoBehaviour
    {
        public CrowdRenderer crowd; public DrivingSession drive; public TrafficManager traffic;
        static readonly float[] DanfoAt = { 0.4f, 1.4f, 2.4f, 3.6f, 5.0f, 7.0f }, SellerAt = { 0.1f, 1.0f, 2.2f }, TyresAt = { 1.0f, 1.6f, 2.2f };
        float _ready = -1f, _t = -1f, _hold; int _shot; bool _seller, _tyres, _put; Vector3 _at, _fwd, _right; NetTrafficSim.PassengerCall _call; Hawkers.Seller _who;

        void Start() { _seller = SmokeMode.Street == "seller"; _tyres = SmokeMode.Street == "tyres"; if (!_seller && !_tyres && traffic != null) traffic.PassengerStop += Stops; }
        void OnDestroy() { if (traffic != null) traffic.PassengerStop -= Stops; }

        void Update()
        {
            var v = drive != null ? drive.Vehicle : null; if (v == null || !crowd.Real || drive.Holding) return; if (_ready < 0f) { _ready = Time.unscaledTime + 9f; traffic.StopOften(_seller ? 1f : 25f); return; } if (Time.unscaledTime < _ready) return;
            if (_hold > 0f && Time.unscaledTime >= _hold) { _hold = -1f; Time.timeScale = 1f; Time.captureDeltaTime = 0.05f; } if (_tyres && _t < 0f) { Tyres(v); return; } if (!_seller || _t >= 0f) return;
            if (!_put) { Put(v); return; } if (crowd.Sellers == null) return; foreach (var s in crowd.Sellers.Sellers) if (s.Offers && (new Vector3(s.Agent.Spot.X, 0f, s.Agent.Spot.Z) - new Vector3(v.transform.position.x, 0f, v.transform.position.z)).magnitude < 4f) { _who = s; Begin(v.transform.position, v.transform.forward, "a seller at the window"); return; }
        }

        void Tyres(VehicleController v)
        {   // the nearest stand of the loaded ground; the car stands beside it at the kerb, a little further on
            var all = new System.Collections.Generic.List<CrowdAgent>(); crowd.streamer.CollectCrowd(all); RoadsideStand best = null; float d = 1e9f; var p = v.transform.position; foreach (var a in all) if (a.Stand != null) { float q = new Vector2(a.Stand.At.X - p.x, a.Stand.At.Z - p.z).magnitude; if (q < d) { d = q; best = a.Stand; } } if (best == null) return;
            var f = Quaternion.Euler(0f, best.YawDeg, 0f); var at = new Vector3(best.At.X, 0f, best.At.Z); if (!_put)
            {
                float o = 3f; while (o < 9f && CrowdPlanner.OffRoad(crowd.streamer.route.Model, at.x + (f * Vector3.forward).x * o, at.z + (f * Vector3.forward).z * o, 0f)) o += 0.2f; var to = at + f * new Vector3(5.4f, 0f, o + 1.3f); to.y = crowd.streamer.route.GroundY(to.x, to.z, best.At.Y) + 0.6f; var r = Quaternion.LookRotation(f * Vector3.right, Vector3.up);
                var rb = v.GetComponent<Rigidbody>(); rb.linearVelocity = rb.angularVelocity = Vector3.zero; rb.position = to; rb.rotation = r; v.transform.SetPositionAndRotation(to, r); _put = true; _ready = Time.unscaledTime + 7f; Debug.Log($"[StreetCam] the car stands beside a tyre mender, {d:0} m from its start"); return;
            }
            at.y = best.At.Y; Begin(at, f * Vector3.forward, "a tyre mender's stand");
        }

        void Put(VehicleController v)
        {   // the place nearest to where the car stands; the way beside the line leads back from the junction, the car looks to the junction, the kerb is on its right
            var h = crowd.Sellers; if (h == null || h.Places.Count == 0) return; Hawkers.Place best = null; float d = 1e9f; var p = v.transform.position;
            foreach (var x in h.Places) { if (x.Way.Length < 9) continue; float q = (new Vector3(x.Way[4].X, 0f, x.Way[4].Z) - new Vector3(p.x, 0f, p.z)).magnitude; if (q < d) { d = q; best = x; } } if (best == null) return;
            var a = best.Way[4]; var b = best.Way[5]; var f = new Vector3(a.X - b.X, 0f, a.Z - b.Z).normalized; var r = Vector3.Cross(Vector3.up, f); var at = new Vector3(a.X, 0f, a.Z) - r * 2.0f; at.y = crowd.streamer.route.GroundY(at.x, at.z, a.Y) + 0.6f;
            var rb = v.GetComponent<Rigidbody>(); rb.linearVelocity = rb.angularVelocity = Vector3.zero; rb.position = at; rb.rotation = Quaternion.LookRotation(f, Vector3.up); v.transform.SetPositionAndRotation(at, rb.rotation); _put = true; _ready = Time.unscaledTime + 6f; Debug.Log($"[StreetCam] the car stands where the traffic waits, {d:0} m from its start");
        }

        void Stops(NetTrafficSim.PassengerCall c)
        {
            if (_t >= 0f || _ready < 0f || Time.unscaledTime < _ready || !c.Standing || c.Small || c.On + c.Off < 3) return; var cam = Camera.main; var at = new Vector3(c.Door.X, c.Door.Y, c.Door.Z); if (cam == null || (cam.transform.position - at).magnitude > 120f) return; _call = c; Begin(at, new Vector3(c.Forward.X, 0f, c.Forward.Z), $"a danfo stands, {c.Off} out and {c.On} in");
        }

        void Begin(Vector3 at, Vector3 fwd, string what)
        {
            _t = 0f; _at = at; _fwd = fwd; _fwd.y = 0f; _fwd.Normalize(); _right = Vector3.Cross(Vector3.up, _fwd); var follow = FindFirstObjectByType<FollowCamera>(); if (follow != null) follow.enabled = false; Time.captureDeltaTime = 0.05f; Debug.Log("[StreetCam] " + what);
        }

        void LateUpdate()
        {
            if (_t < 0f) return; var cam = Camera.main; if (cam == null) return; if (_hold <= 0f) _t += Time.deltaTime; var times = _seller ? SellerAt : _tyres ? TyresAt : DanfoAt;
            if (_tyres) { cam.transform.position = _at + (_shot == 0 ? _fwd * 5.6f + _right * -2.6f : _shot == 1 ? _fwd * 3.4f + _right * 2.0f : _fwd * 9.5f - _right * 7f) + Vector3.up * (_shot == 2 ? 2.4f : 1.6f); cam.transform.LookAt(_at + Vector3.up * (_shot == 2 ? 1.1f : 1.0f)); }
            else if (_seller) { cam.transform.position = _at + _fwd * (_shot >= 2 ? -3.4f : 5.0f) + _right * 3.6f + Vector3.up * 1.2f; cam.transform.LookAt(_at + _right * 0.8f + Vector3.up * 0.75f); }
            else { cam.transform.position = _at + _fwd * 6.2f + _right * 4.6f + Vector3.up * 1.7f; cam.transform.LookAt(_at + _right * 0.9f - _fwd * 0.6f + Vector3.up * 0.9f); }
            if (_hold > 0f || _shot >= times.Length || _t < times[_shot]) return; _shot++; int near = 0; foreach (var s in crowd.Shown) if ((s.pos - _at).magnitude < 7f) near++;
            Debug.Log(System.FormattableString.Invariant($"[StreetCam] shot {_shot} at {_t:0.00}: {near} people here, {(_tyres ? "stand" : _seller ? "offers=" + _who.Offers : "out=" + _call.Off + " in=" + _call.On)}")); Time.captureDeltaTime = 0f; Time.timeScale = 0f; _hold = Time.unscaledTime + 9f;
        }
    }
}
