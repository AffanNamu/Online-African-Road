using System.Text;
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

        GameServices _svc; DrivingSession _drive; readonly StreetRetry _retry = new StreetRetry(); readonly StreetLine _line = new StreetLine(); bool _busy, _stay, _loopback; float _nextLog;

        public void Init(GameServices svc, DrivingSession drive) { _it = this; _svc = svc; _drive = drive; _loopback = BackendOverride.PageIsLoopback(Application.absoluteURL);      // the browser tests of the rest of the game must not turn up on a real player's street
            if (SmokeMode.NetRoom != null || SmokeMode.E2E) gameObject.AddComponent<OnlineTestEyes>();
            if (SmokeMode.NetCam) gameObject.AddComponent<OnlineReviewCam>(); }
        void OnDestroy() { if (_it == this) _it = null; }

        /// <summary>Other players on this street who sit in a vehicle.</summary>
        public static int Others { get { if (_it == null || !_it._svc.Session.IsStreet) return 0; int n = 0; foreach (var a in NetworkVehicle.Active) if (!a.IsMine && a.Shown != null) n++; return n; } }

        /// <summary>The little panel in the drive: who is on the road here and how far away.</summary>
        public static string PanelText(Vector3 from)
        {
            var sb = new StringBuilder(); sb.Append("ON THIS ROAD  (").Append(Others + 1).Append(")\n");
            foreach (var a in NetworkVehicle.Active)
            {
                if (a.IsMine || a.Shown == null) continue; float d = Vector3.Distance(from, a.transform.position);
                sb.Append(a.PlayerNameText.Replace('<', ' ')).Append("  ").Append(d >= 1000f ? (d / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(d) + " m").Append('\n');
            }
            return sb.Append("<color=#f9b521>Touch to talk or meet</color>").ToString();
        }

        /// <summary>Leave the street now (a convoy starts, another world loads, sign-out). With `stay` it does not look for another one.</summary>
        public static async Task StandDown(bool stay = false)
        {
            if (_it == null) return; _it._stay |= stay; var s = _it._svc.Session;
            if (s.IsStreet && s.State != SessionState.Offline) await s.LeaveAsync();
        }

        void Update()
        {
            var s = _svc.Session; bool test = SmokeMode.NetRoom != null; double now = Time.unscaledTimeAsDouble;
            bool wanted = !_stay && StreetRules.Wanted(SwitchedOn, _drive.Vehicle != null, test || !_loopback && _svc.Api.IsSignedIn && _svc.Profile != null, _svc.Convoys.CurrentConvoyId != null);
            if (test || SmokeMode.E2E && s.State == SessionState.InSession) TestLog();
            if (_busy) return;
            if (s.State == SessionState.InSession && s.IsStreet)
            {
                if (!wanted) { Leave(); return; }
                if (_line.Dead(s.NetworkAlive, now)) { Debug.Log("[Online] this street has ended: looking for another"); _retry.Ended(now); Leave(); }
                return;
            }
            if (wanted && (s.State == SessionState.Offline || s.State == SessionState.Failed) && _retry.Due(now)) Join(now);
        }

        async void Join(double now)
        {
            string key = _drive.Route != null ? StreetRules.Key(_drive.Route.routeId, SmokeMode.NetRoom) : null; if (key == null) { _retry.Failed(now); return; }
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
