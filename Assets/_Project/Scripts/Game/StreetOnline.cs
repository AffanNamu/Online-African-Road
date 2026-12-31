using System.Threading.Tasks;
using ARO.Multiplayer;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Real players on the same road. While the player sits in a vehicle this keeps them on a street with others who drive the same world (ARO.NetCore.StreetRules): it joins one that has room, opens one
    /// when there is none, and finds the next when a street ends (its host went away). It works in the background: whoever is alone, offline or in a convoy just drives.
    /// </summary>
    public sealed class StreetOnline : MonoBehaviour
    {
        /// <summary>The one switch for meeting players on the road.</summary>
        public static bool SwitchedOn = true;
        static StreetOnline _it;

        GameServices _svc; DrivingSession _drive; readonly StreetRetry _retry = new StreetRetry(); readonly StreetLine _line = new StreetLine(); readonly ConvoyLine _convoy = new ConvoyLine(); bool _busy, _stay, _loopback, _onConvoy, _lookedBack, _host; float _nextLog; double _alone = -1, _left = -1; bool _company;

        public void Init(GameServices svc, DrivingSession drive) { _it = this; _svc = svc; _drive = drive; _loopback = BackendOverride.PageIsLoopback(Application.absoluteURL);      // the browser tests of the rest of the game must not turn up on a real player's street
            if (SmokeMode.NetRoom != null || SmokeMode.E2E) gameObject.AddComponent<OnlineTestEyes>();
            if (SmokeMode.NetCam) gameObject.AddComponent<OnlineReviewCam>(); }
        void OnDestroy() { if (_it == this) _it = null; }

        /// <summary>Other players on this street who sit in a vehicle.</summary>
        public static int Others { get { if (_it == null || !_it._svc.Session.IsStreet) return 0; int n = 0; foreach (var a in NetworkVehicle.Active) if (!a.IsMine && a.Shown != null) n++; return n; } }

        /// <summary>The convoy drives on on a street of its own, because its leader's game has gone.</summary>
        public static bool ConvoyDrivesOn => _it != null && _it._convoy.On;
        /// <summary>Come to the others of a convoy on the road whose leader's session is gone.</summary>
        public static void JoinConvoyStreet(string convoyId) { if (_it == null) return; _it._convoy.Begin(convoyId); _it._lookedBack = true; Debug.Log("[Online] to the convoy's own street"); }

        /// <summary>Leave the street now (a convoy starts, another world loads, sign-out). With `stay` it does not look for another one.</summary>
        public static async Task StandDown(bool stay = false)
        {
            if (_it == null) return; _it._stay |= stay; _it._line.Reset(); var s = _it._svc.Session;
            if (s.IsStreet && s.State != SessionState.Offline) await s.LeaveAsync();
        }

        void Update()
        {
            var s = _svc.Session; bool test = SmokeMode.NetRoom != null; double now = Time.unscaledTimeAsDouble;
            bool wanted = !_stay && StreetRules.Wanted(SwitchedOn, _drive.Vehicle != null, test || !_loopback && _svc.Api.IsSignedIn && _svc.Profile != null, _svc.Convoys.CurrentConvoyId != null);
            if (test || SmokeMode.E2E && s.State == SessionState.InSession) TestLog();
            if (_busy) return; Convoy(now); if (_busy) return; bool own = _convoy.On; if (own) wanted = !_stay && _drive.Vehicle != null;
            if (s.State == SessionState.InSession && s.IsStreet)
            {
                if (!wanted || own != _onConvoy) { Leave(); return; }
                if (own && LookBack(now)) return;
                if (_line.Dead(s.NetworkAlive, now)) { Debug.Log("[Online] this street has ended: looking for another"); _retry.Ended(now); Leave(); }
                return;
            }
            if (wanted && (s.State == SessionState.Offline || s.State == SessionState.Failed) && _retry.Due(now)) Join(now);
        }

        /// <summary>Has the convoy lost its leader's session? Then it goes on on a street of its own.</summary>
        void Convoy(double now)
        {
            var s = _svc.Session; string id = _svc.Convoys.CurrentConvoyId; var c = id != null && _svc.Convoys.Mine.Value != null ? _svc.Convoys.Mine.Value.convoy : null; if (c != null && c.id != id) c = null;
            bool live = s.State == SessionState.InSession && !s.IsStreet, alive = live && s.NetworkAlive, dead = live && _line.Dead(alive, now), driving = c != null && c.Driving && c.activity != RoomPlan.Race;
            if (alive) _host = s.IsHost; if (id == null) _lookedBack = false; if (id != null && c == null) return;      // the server's answer about it is on its way
            // the leader's phone was away for a while (a call): the others have driven on on the convoy's street, so the leader goes there as well
            int guests = alive ? s.Guests : -1; if (guests > 0) { _company = true; _left = -1; } else if (guests < 0 || !driving) { _company &= driving && alive; _left = -1; }
            else if (_company && c.members != null && System.Array.Exists(c.members, m => m.connected && !m.is_leader)) { if (_left < 0) _left = now; if (now - _left > 12.0) { _company = false; _left = -1; Debug.Log("[Online] the others have driven on"); JoinConvoyStreet(id); Leave(); return; } }
            if (!_convoy.Step(id, driving, alive, dead || s.State == SessionState.Offline || s.State == SessionState.Failed, now)) return;
            Debug.Log("[Online] the convoy's session has ended: it drives on on its own street"); _drive.Say(_host ? "The connection was lost. Your convoy comes together again." : "The leader's game has gone. The convoy drives on together.", 7f);
            _alone = -1; _retry.Ended(now); if (live) Leave();
        }

        /// <summary>Alone on the convoy's street for a while: perhaps the others never lost the leader. One look back.</summary>
        bool LookBack(double now)
        {
            if (_lookedBack || !_svc.Session.NetworkAlive || Others > 0) { _alone = -1; return false; } if (_alone < 0) _alone = now; if (now - _alone < 15.0) return false;
            _lookedBack = true; _alone = -1; _convoy.LookBack(); Back(_svc.Convoys.CurrentConvoyId); return true;
        }
        async void Back(string id)
        {
            _busy = true; try { await _svc.Session.LeaveAsync(); var r = await _svc.Convoys.JoinLiveSession(id); Debug.Log($"[Online] back to the leader's session ok={r.Ok}"); if (!r.Ok) _convoy.Begin(id); } finally { _busy = false; _line.Reset(); }
        }

        async void Join(double now)
        {
            bool own = _convoy.On; string key = _drive.Route == null ? null : own ? StreetRules.ConvoyKey(_drive.Route.routeId, _svc.Convoys.CurrentConvoyId) : StreetRules.Key(_drive.Route.routeId, SmokeMode.NetRoom); _onConvoy = own; if (key == null) { _retry.Failed(now); return; }
            _busy = true; if (SmokeMode.NetRoom != null) _svc.Session.Trace();
            try { if (await _svc.Session.JoinStreetAsync(key)) { _retry.Joined(); Debug.Log($"[Online] on street {key} as {(_svc.Session.IsHost ? "host" : "guest")}"); } else { _retry.Failed(Time.unscaledTimeAsDouble); Debug.Log($"[Online] no street {key}: {_svc.Session.Message}"); } }
            finally { _busy = false; _line.Reset(); }
        }

        async void Leave() { _busy = true; try { await _svc.Session.LeaveAsync(); } finally { _busy = false; _line.Reset(); } }

        /// <summary>Test pages: what this player sees of the others, once a second, for the browser test to compare with what the others say of themselves.</summary>
        void TestLog()
        {
            if (Time.unscaledTime < _nextLog) return; _nextLog = Time.unscaledTime + 1f; var ci = System.Globalization.CultureInfo.InvariantCulture;
            string P(Vector3 p) => $"({p.x.ToString("F1", ci)},{p.y.ToString("F1", ci)},{p.z.ToString("F1", ci)})"; long ms = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (_drive.Vehicle != null) Debug.Log($"[Online] at={ms} self {(SmokeMode.NetRoom != null || _svc.Profile == null ? SmokeMode.NetName : _svc.Profile.display_name)} pos={P(_drive.Vehicle.transform.position)} kmh={_drive.Vehicle.SpeedKmh.ToString("F1", ci)} session={_svc.Session.State} line={_svc.Session.NetworkAlive}");
            foreach (var a in NetworkVehicle.Active) if (!a.IsMine) Debug.Log($"[Online] at={ms} sees {a.PlayerNameText} in {a.DefinitionText} pos={P(a.transform.position)} kmh={a.SpeedKmh.ToString("F1", ci)} drawn={a.Shown != null} age={a.Motion.Value.Age.ToString("F2", ci)} solid={a.Body != null && a.Body.Solid} flags={a.Motion.Value.Flags}");
        }
    }
}
