using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ARO.Backend;
using ARO.NetCore;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using NetState = ARO.NetCore.SessionState;        // SessionState also exists in the Unity SDK
using SdkState = Unity.Services.Multiplayer.SessionState;

namespace ARO.Multiplayer
{
    /// <summary>
    /// Unity Multiplayer Services session (Relay) wrapper. The Multiplayer SDK starts/stops the scene's NetworkManager
    /// for us (host on create, client on join). Lifecycle decisions (reconnect / give up) come from the unit-tested
    /// <see cref="SessionLifecycle"/>; this class only performs the engine/SDK side effects.
    /// </summary>
    public class SessionService
    {
        public const int MaxPlayers = 8;
        readonly SessionLifecycle _life = new SessionLifecycle(new ReconnectPolicy(5, 1, 15));
        ISession _session; bool _intentionalLeave; bool _initialised;

        public NetState State => _life.State;
        public string Message => _life.LastMessage;
        public string Code => _session?.Code;
        public bool IsHost => _session != null && _session.IsHost;
        public event Action<NetState, string> StateChanged;

        public SessionService() { _life.StateChanged += s => StateChanged?.Invoke(s, _life.LastMessage); }

        Task _signing;
        /// <summary>One sign-in at a time: a street and the list of streets may ask for it in the same moment.</summary>
        async Task EnsureServices()
        {
            if (_initialised && AuthenticationService.Instance.IsSignedIn) return; if (_signing == null || _signing.IsCompleted) _signing = SignIn(); await _signing;
        }

        async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            // UGS identity is anonymous and only used for Relay/session membership. Game identity + economy stay in Supabase.
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
            _initialised = true;
        }

        /// <summary>True while the session (or the attempt to get one) is a street where players simply meet, not a convoy.</summary>
        public bool IsStreet { get; private set; }

        /// <summary>Create a Relay-backed session as host. Returns the join code (null on failure; see Message).</summary>
        public async Task<string> CreateAsync(string name) =>
            await Open(false, ConnectTimeoutSeconds, "create", async () => await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions { MaxPlayers = MaxPlayers, Name = name, IsPrivate = true }.WithRelayNetwork(StreetRules.Region))) ? _session.Code : null;

        public Task<bool> JoinByCodeAsync(string code) => Open(false, ConnectTimeoutSeconds, "join", () => MultiplayerService.Instance.JoinSessionByCodeAsync(code));

        /// <summary>
        /// Meet whoever drives the same world: join an open street with that key, or open one and be its host. `street` comes from <see cref="StreetRules.Key"/>. No server of ours is asked and nothing is stored.
        /// </summary>
        public Task<bool> JoinStreetAsync(string street) => Open(true, StreetTimeoutSeconds, "street", () =>
        {
            var find = new QuickJoinOptions
            {
                Filters = new List<FilterOption> { new FilterOption(FilterField.StringIndex1, street, FilterOperation.Equal), new FilterOption(FilterField.AvailableSlots, "1", FilterOperation.GreaterOrEqual) },
                Timeout = TimeSpan.FromSeconds(5), CreateSession = true
            };
            var make = new SessionOptions
            {
                MaxPlayers = StreetRules.PlayersPerStreet, Name = street, IsPrivate = false,
                SessionProperties = new Dictionary<string, SessionProperty> { ["street"] = new SessionProperty(street, VisibilityPropertyOptions.Public, PropertyIndex.String1) }
            }.WithRelayNetwork(StreetRules.Region);
            return MultiplayerService.Instance.MatchmakeSessionAsync(find, make);
        });

        /// <summary>The open streets and how many players each one has, as the online service lists them (its public list: names and numbers, nobody's identity). Null when it could not be asked.</summary>
        public async Task<List<(string name, int players)>> StreetsAsync()
        {
            try
            {
                await EnsureServices(); var r = await MultiplayerService.Instance.QuerySessionsAsync(new QuerySessionsOptions { Count = 100 }); var l = new List<(string, int)>(); foreach (var s in r.Sessions) l.Add((s.Name, s.MaxPlayers - s.AvailableSlots)); return l;
            }
            catch (Exception e) { Debug.LogWarning("[Session] the list of streets did not come: " + e.Message); return null; }
        }

        /// <summary>Set when the caller has given up: a session that is created after that is left again, never kept.</summary>
        sealed class Gate { public bool Abandoned; }
        Gate _attempt; Task _work;
        public const float ConnectTimeoutSeconds = 25f, StreetTimeoutSeconds = 60f;

        /// <summary>Every way into a session: one attempt at a time, never waiting for ever, and a session that arrives after the caller gave up is left again.</summary>
        async Task<bool> Open(bool street, float timeout, string what, Func<Task<ISession>> open)
        {
            if (!_life.BeginConnect()) return false;
            IsStreet = street; var gate = _attempt = new Gate(); var work = OpenCore(what, open, gate); _work = work;
            if (await Task.WhenAny((Task)work, Wait.Seconds(timeout)) == (Task)work) return await work;
            if (gate.Abandoned) return false;                              // left while connecting
            gate.Abandoned = true;                                         // the service never answered: the caller must not wait forever (the convoy goes back to the lobby)
            Debug.LogWarning($"[Session] {what} timed out after {timeout:0} s");
            _life.OnConnectFailed("The multiplayer service did not answer in time. Try again in a moment.");
            return false;
        }

        async Task<bool> OpenCore(string what, Func<Task<ISession>> open, Gate gate)
        {
            try
            {
                Application.runInBackground = true;                        // a player who looks at another window must not stop the street for everyone
                await EnsureServices(); PrepareTransport();
                var s = await open();
                if (gate.Abandoned) { try { await s.LeaveAsync(); } catch (Exception e) { Debug.LogWarning("[Session] late session leave: " + e.Message); } return false; }
                _session = s; Hook(_session); _life.OnConnected();
                Debug.Log($"[Session] {what} ok as {(s.IsHost ? "host" : "guest")}, {s.PlayerCount} of {s.MaxPlayers} players");
                return true;
            }
            catch (Exception e) { Debug.LogWarning($"[Session] {what} failed: " + e); if (!gate.Abandoned) _life.OnConnectFailed(Friendly(e)); return false; }
        }

        /// <summary>Browsers have no UDP: the web build talks to the relay over secure WebSockets, and the transport must be told so before the session starts it.</summary>
        static void PrepareTransport()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var nm = NetworkManager.Singleton; if (nm != null && nm.TryGetComponent(out UnityTransport utp)) utp.UseWebSockets = true;
#endif
        }

        public async Task LeaveAsync()
        {
            _intentionalLeave = true;
            if (_attempt != null) _attempt.Abandoned = true;               // an attempt still under way must not end in a session nobody wants
            if (_work != null && !_work.IsCompleted) await Task.WhenAny(_work, Wait.Seconds(ConnectTimeoutSeconds));
            var s = _session; _session = null;
            try { if (s != null) await s.LeaveAsync(); } catch (Exception e) { Debug.LogWarning("[Session] leave: " + e.Message); }
            _life.OnDisconnected(DisconnectReason.Intentional);
            _intentionalLeave = false;
        }

        void Hook(ISession s)
        {
            s.StateChanged += OnSessionState;
            s.RemovedFromSession += () => HandleLoss(DisconnectReason.Kicked);
            s.Deleted += () => HandleLoss(DisconnectReason.HostLeft);
        }

        void OnSessionState(SdkState state)
        {
            if (_intentionalLeave) return;
            if (state == SdkState.Disconnected) HandleLoss(DisconnectReason.TransportFailure);
            else if (state == SdkState.Deleted) HandleLoss(DisconnectReason.HostLeft);
        }

        /// <summary>The live connection itself, whatever the session record says: a host whose browser closed leaves the record behind for a while.</summary>
        public bool NetworkAlive { get { var nm = NetworkManager.Singleton; return nm != null && nm.IsListening && (nm.IsServer || nm.IsConnectedClient); } }

        /// <summary>How many others hang on this player's game; -1 when somebody else carries the session.</summary>
        public int Guests { get { var nm = NetworkManager.Singleton; return nm != null && nm.IsListening && nm.IsServer ? nm.ConnectedClientsIds.Count - 1 : -1; } }

        bool _traced;
        /// <summary>Test pages: the network's own words about the connection, so a failed meeting can be explained from the log.</summary>
        public void Trace()
        {
            var nm = NetworkManager.Singleton; if (_traced || nm == null) return; _traced = true; nm.LogLevel = LogLevel.Developer;
            nm.OnConnectionEvent += (m, e) => Debug.Log($"[Online] connection event {e.EventType} client {e.ClientId}"); nm.OnTransportFailure += () => Debug.Log("[Online] transport failure");
            nm.OnClientStopped += host => Debug.Log($"[Online] connection stopped, reason: {(string.IsNullOrEmpty(nm.DisconnectReason) ? "none given" : nm.DisconnectReason)}");
        }

        async void HandleLoss(DisconnectReason reason)
        {
            if (_intentionalLeave || _life.State != NetState.InSession) return;
            var decision = _life.OnDisconnected(reason);
            string sessionId = _session?.Id;
            while (decision.Reconnect && sessionId != null)
            {
                await Awaitable.WaitForSecondsAsync((float)decision.Delay.TotalSeconds);   // WebGL-safe (no threads)
                if (_life.State != NetState.Reconnecting) return;                       // player left meanwhile
                try
                {
                    _session = await MultiplayerService.Instance.ReconnectToSessionAsync(sessionId);
                    Hook(_session); _life.OnConnected(); return;
                }
                catch (Exception e) { Debug.LogWarning("[Session] reconnect failed: " + e.Message); decision = _life.OnReconnectFailed(); }
            }
        }

        static string Friendly(Exception e)
        {
            string m = e.Message ?? "";
            if (m.Contains("full", StringComparison.OrdinalIgnoreCase)) return "That convoy session is full.";
            if (m.Contains("not found", StringComparison.OrdinalIgnoreCase) || m.Contains("404")) return "That session no longer exists.";
            return "Could not reach the multiplayer service. Check your connection.";
        }
    }
}
