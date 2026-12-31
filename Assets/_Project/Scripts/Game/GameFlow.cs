using System.Collections.Generic;
using System.Threading.Tasks;
using ARO.Backend;
using ARO.Core;
using ARO.Multiplayer;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>Menu/screen state machine: Login -> Menu -> JobBoard / Garage / Profile -> Driving.</summary>
    public partial class GameFlow : MonoBehaviour
    {
        enum Screen { Login, Menu, Jobs, Garage, Profile, Convoy, Bus, Shop }

        GameServices _svc; DrivingSession _drive; Hud _hud; BusSession _bus;
        Canvas _canvas; RectTransform _panel; Text _toast; float _toastUntil;
        bool _busy;
        RaceSession _race;
        /// <summary>Races (docs/RACES.md): the race button takes the player to the race ground with the same world reload as choosing a region.</summary>
        public RaceSession Race { set { _race = value; if (value != null) { value.GoToRegion = SwitchRegion; value.FindPlayers = FindPlayers; } } }
        /// <summary>The race menu's "race real players": pause, open the convoy page and look for a race there.</summary>
        void FindPlayers(string race)
        {
            if (!_svc.Api.IsSignedIn || _svc.Profile == null) { _drive.Say("Sign in to race real players.", 6f); return; }
            if (_drive.Active) { _drive.Pause(true); _hud.SetVisible(false); } _canvas.gameObject.SetActive(true); ShowMenu(); if (_dash != null) _ = _dash.FindQuickRace(race);
        }
        bool _sessionLost;                                 // set by SupabaseClient.SessionExpired; handled on the main loop

        public void Init(GameServices svc, DrivingSession drive, Hud hud, BusSession bus)
        {
            _svc = svc; _drive = drive; _hud = hud; _bus = bus;
            _canvas = UIKit.CreateCanvas("Menus", 10);
            UIKit.Box(_canvas.transform, "Backdrop", new Color(0.03f, 0.04f, 0.06f, 0.78f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _toast = UIKit.Label(_canvas.transform, "", 26, UIKit.Accent, TextAnchor.LowerCenter, new Vector2(0, 0), new Vector2(1, 0.12f), Vector2.zero, Vector2.zero);
            // The server writes the payout / level-up / achievement notifications itself; we only refresh what we show.
            _drive.JobCompleted += async r => { if (r != null) Toast($"Job complete: +{r.reward:N0} coins, +{r.xp:N0} XP", 5f); await _svc.RefreshPlayer(); _ = _svc.Notifications.RefreshUnread(); };
            _bus.RunCompleted += async result => { await _svc.RefreshPlayer(); _ = _svc.Notifications.RefreshUnread(); };
            _svc.Session.StateChanged += (st, msg) => { if (!string.IsNullOrEmpty(msg) && !_svc.Session.IsStreet) Toast(msg, 6f); };      // a street comes and goes by itself: only a convoy's trouble is the player's business
            _svc.Api.SessionExpired += () => _sessionLost = true;
            _ = StartUp();
        }

        async Task StartUp()
        {
            if (SmokeMode.WorldMap)
            {   // CI preview only: fixture data so the map can be exercised without an account or a backend (never reachable from the UI)
                await Task.Yield(); LoadFixture();
                Debug.Log("[Smoke] worldmap scenario: fixture data, no sign-in"); OpenWorldMap();
                return;
            }
            if (SmokeMode.KanoStreet)
            {   // CI and review only: the Kano residential street in the running game, no account and no vehicle
                await Task.Yield();
                Debug.Log("[Smoke] kanostreet scenario: skipping sign-in");
                _canvas.gameObject.SetActive(false); _hud.SetVisible(false);
                ARO.World.KanoReviewScene.Begin(Application.absoluteURL);
                return;
            }
            if (SmokeMode.Drive)
            {
                await Task.Yield();
                Debug.Log("[Smoke] drive scenario: skipping sign-in");
                if (SmokeMode.RaceEvent != null && _race != null) { _canvas.gameObject.SetActive(false); _hud.SetVisible(true); _race.BeginSmoke(); return; }
                var testSpec = ARO.NetCore.VehicleCatalog.Find(SmokeMode.VehicleId ?? "truck_light_01");      // a long truck does not start with an almost empty tank
                _drive.Enter(new OwnedVehicleDto { id = "smoke-truck", definition_id = SmokeMode.VehicleId ?? "truck_light_01", fuel_l = testSpec != null && testSpec.Head ? testSpec.FuelL * 0.85f : 120, damage_pct = 0 });
                _canvas.gameObject.SetActive(false); _hud.SetVisible(SmokeMode.Orbit == null); _drive.Pause(false);
                if (SmokeMode.RaceMenu && _race != null) _race.OpenMenu(); if (SmokeMode.RaceShop && _race != null) _race.OpenShop(SmokeMode.VehicleId);
                if (SmokeMode.Orbit != null) VehicleReviewCam.Add(_drive, SmokeMode.Orbit, SmokeMode.Watch);
                return;
            }
            if (!_svc.Config.IsConfigured) { ShowLogin("Backend not configured (see docs/DEVELOPMENT.md). Jobs and persistence are disabled."); return; }
            string url = Application.absoluteURL ?? "";
            if (url.Contains("error_description="))   // an OAuth provider sent the player back with an error
            {
                string msg = "Sign-in was cancelled or failed. Please try again.";
                int i = url.IndexOf("error_description=", System.StringComparison.Ordinal);
                if (i >= 0) { string d = url.Substring(i + 18); int amp = d.IndexOf('&'); if (amp >= 0) d = d.Substring(0, amp); msg = UnityEngine.Networking.UnityWebRequest.UnEscapeURL(d).Replace('+', ' '); }
                ARO.Backend.WebBridge.ClearUrlHash(); ShowLogin(msg); return;
            }
            if (SmokeMode.AutoLogin(out string email, out string password))
            {   // CI only (loopback pages): sign in with throw-away test credentials so the browser test can reach the dashboard on a real backend
                Toast("Signing in...");
                var si = await _svc.Api.SignIn(email, password);
                if (si.Ok)
                {
                    await EnterMenu();
                    if (SmokeMode.PumpStart) { Debug.Log("[Smoke] pump scenario: free drive with the player's own truck"); StartDrive(null); }
                    else if (DriveRegionStore.TakeDriveAfterLoad() && _svc.Profile != null) { if (await ContinueRoom()) return; Debug.Log("[Route] driving " + DriveRegionStore.Current.Name + " after the world reload"); StartDrive(null); }
                    return;
                }
                ShowLogin(si.UserMessage); return;
            }
            Toast("Checking saved session...");
            if (await _svc.Api.TryCompleteOAuthRedirect(url) || await _svc.Api.TryRestoreSession())
            {
                await EnterMenu();
                if (DriveRegionStore.TakeDriveAfterLoad() && _svc.Api.IsSignedIn && _svc.Profile != null) { if (await ContinueRoom()) return; Debug.Log("[Route] driving " + DriveRegionStore.Current.Name + " after the world reload"); StartDrive(null); }
            }
            else ShowLogin(null);
        }

        void Update()
        {
            if (_toast != null && Time.unscaledTime > _toastUntil) _toast.text = "";
            if (_sessionLost) { _sessionLost = false; LoseSession(); }
            if (_svc.Api.IsSignedIn && _svc.Profile != null)
            {   // presence: the server marks us online while heartbeats arrive; notifications: the bell badge follows the server's unread count
                _svc.Presence.Tick(Activity(), CurrentRouteCode(), CurrentCity());
                _svc.Notifications.PollUnread();
            }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && _svc.Api.IsSignedIn && _map == null)
            {
                ToggleMenu();
            }
        }

        /// <summary>Escape, or the pause button of the touch controls: from the road to the menu and back.</summary>
        public void ToggleMenu()
        {
            if (!_svc.Api.IsSignedIn || _map != null) { Debug.Log("[Game] menu asked for without a signed-in player"); return; }
            if (_drive.Active) { _drive.Pause(true); _hud.SetVisible(false); _canvas.gameObject.SetActive(true); Show(Screen.Menu); }
            else if (_drive.Vehicle != null) Resume();
        }

        /// <summary>What the player is doing right now, as the presence service reports it to the server.</summary>
        string Activity() => _bus.Active && _drive.Active ? "bus" : _drive.Active ? "driving" : _svc.Session.State == ARO.NetCore.SessionState.InSession && !_svc.Session.IsStreet ? "convoy" : "menu";
        string CurrentRouteCode() => _drive.Active && _drive.Route != null && _drive.Route.Spec != null && _drive.Route.Spec.meta != null ? _drive.Route.Spec.meta.worldMapRouteId : null;

        /// <summary>The city the player drives in, for their friends to see; null on the long road, which has a name of its own.</summary>
        string CurrentCity() { string id = _drive.Active && _drive.Route != null ? _drive.Route.routeId : null; return id == null || id == DriveRegions.Shipped || !DriveRegions.Known(id) ? null : DriveRegions.Get(id).CityId; }

        /// <summary>The server rejected our session and it could not be refreshed: back to sign-in, with the reason.</summary>
        void LoseSession()
        {
            Debug.Log("[Session] expired: back to sign-in");
            _svc.Presence.Clock.Reset(); _svc.ClearPlayerCaches();
            if (_drive.Active) { _drive.Pause(true); _hud.SetVisible(false); }
            _canvas.gameObject.SetActive(false);
            ShowLogin("Your session expired. Please sign in again.");
        }

        void Toast(string m, float s = 4f, NoticeLevel? log = null) { _toast.text = m; _toastUntil = Time.unscaledTime + s; if (_dash != null && _dash.gameObject.activeInHierarchy) _dash.Toast(m, s); if (_map != null) _map.Notify(m, s); }

        // ---------------------------------------------------------------- panels
        RectTransform NewPanel(string title, float h = 760f)
        {
            if (_panel != null) Destroy(_panel.gameObject);
            Debug.Log("[Game] panel=" + title);
            var box = UIKit.Box(_canvas.transform, "Panel", UIKit.Panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-380, -h / 2f), new Vector2(380, h / 2f));
            _panel = box;
            UIKit.Label(box, "AFRICAN ROADS ONLINE", 20, UIKit.Accent, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -48), new Vector2(-32, -20));
            UIKit.Label(box, title, 44, UIKit.TextCol, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -110), new Vector2(-32, -50));
            var stack = UIKit.VStack(box, "Stack", Vector2.zero, 12, 32);
            stack.anchorMin = Vector2.zero; stack.anchorMax = Vector2.one; stack.offsetMin = new Vector2(0, 0); stack.offsetMax = new Vector2(0, -130);
            return stack;
        }

        void Show(Screen s)
        {
            switch (s)
            {
                case Screen.Menu: ShowMenu(); break;
                case Screen.Jobs: ShowMenu(); if (_dash != null) _dash.OpenJobs(); break;
                case Screen.Garage: ShowMenu(); if (_dash != null) _dash.OpenGarage(); break;
                case Screen.Profile: ShowMenu(); if (_dash != null) _dash.OpenProfile(); break;
                case Screen.Convoy: ShowMenu(); if (_dash != null) _dash.OpenMultiplayer(); break;
                case Screen.Bus: ShowMenu(); if (_dash != null) _dash.OpenBusRoutes(); break;
                case Screen.Shop: ShowMenu(); if (_dash != null) _dash.OpenVehicles(); break;
            }
        }

        // ---------------------------------------------------------------- login
        LoginScreen _login;

        void ShowLogin(string info)
        {
            GateKeeper.TravelCover.Release(); GateKeeper.TravelCover.Hide();
            if (_panel != null) Destroy(_panel.gameObject);
            if (_login != null) Destroy(_login.gameObject);
            if (_dash != null) Destroy(_dash.gameObject);
            CloseMap();
            _canvas.gameObject.SetActive(false);   // the login screen is a full-screen canvas of its own
            _login = LoginScreen.Create(_svc, async () =>
            {
                if (_login != null) Destroy(_login.gameObject);
                _canvas.gameObject.SetActive(true);
                await EnterMenu();
            }, info);
        }

        async Task EnterMenu()
        {
            Toast("Loading your profile...");
            string err = await _svc.RefreshPlayer();
            if (err != null) { _svc.Api.SignOut(); _svc.ClearPlayerCaches(); ShowLogin(err); return; }
            _svc.Presence.Clock.Reset();
            _ = LoadWorldState();
            ShowMenu();
        }

        /// <summary>The server's route/city state decides what the map and the dashboard show as open; until it answers they fail closed.</summary>
        async Task LoadWorldState()
        {
            var m = WorldMapScreen.Model(); if (m == null) return;
            await _svc.World.Load(m);
            Debug.Log("[World] state=" + _svc.World.State.State.ToString().ToLowerInvariant() + (_svc.World.State.Error != null ? " error=" + _svc.World.State.Error : ""));
            if (_dash != null && _dash.gameObject.activeInHierarchy) _dash.OnWorldChanged();
        }

        // ---------------------------------------------------------------- menu = the dashboard
        DashboardScreen _dash; JobDto[] _fixtureJobs;

        void LoadFixture()
        {
            _svc.Profile = new ProfileDto { id = "fixture", display_name = "Demo Driver", level = 5, experience = 2050, jobs_completed = 12, distance_km = 140 };
            _svc.Wallet = new WalletDto { player_id = "fixture", balance = 48750 };
            _svc.Definitions = new[] { new VehicleDefDto { id = "truck_light_01", category = "truck", name = "Savanna 4x2 Light Truck", fuel_capacity_l = 120, max_speed_kmh = 110 } };
            _svc.Vehicles = new[] { new OwnedVehicleDto { id = "fixture-truck", definition_id = "truck_light_01", fuel_l = 90, damage_pct = 4 } };
            LocationDto L(string slug, string n) => new LocationDto { slug = slug, name = n };
            _fixtureJobs = new[]
            {
                new JobDto { id = "1", code = "AFR-000101", cargo_type = "Electronics", required_category = "truck", difficulty = 3, distance_km = 3.0, reward = 266, origin = L("lagos-apapa-port", "Apapa Port Depot"), destination = L("lagos-mile12-market", "Mile 12 Market") },
                new JobDto { id = "2", code = "AFR-000102", cargo_type = "Fuel Drums", required_category = "truck", difficulty = 2, distance_km = 4.4, reward = 410, origin = L("lagos-mile12-market", "Mile 12 Market"), destination = L("lagos-ikeja-industrial", "Ikeja Industrial Estate") },
                new JobDto { id = "3", code = "AFR-000103", cargo_type = "Building Materials", required_category = "truck", difficulty = 4, distance_km = 6.1, reward = 780, origin = L("lagos-ikeja-industrial", "Ikeja Industrial Estate"), destination = L("ibadan-ojoo-depot", "Ojoo Freight Depot") },
                new JobDto { id = "4", code = "AFR-000104", cargo_type = "Food & Produce", required_category = "truck", difficulty = 5, distance_km = 9.8, reward = 1260, origin = L("ibadan-ojoo-depot", "Ojoo Freight Depot"), destination = L("ibadan-bodija-market", "Bodija Market") },
            };
        }

        void ShowMenu()
        {
            if (_panel != null) { Destroy(_panel.gameObject); _panel = null; }
            _canvas.gameObject.SetActive(false);
            if (_dash != null) Destroy(_dash.gameObject);
            if (_map != null) { Destroy(_map.gameObject); _map = null; }
            _dash = DashboardScreen.Create(_svc, _drive, _bus, DashActions());
        }

        void OpenPanel(System.Action show) { if (_dash != null) _dash.gameObject.SetActive(false); _canvas.gameObject.SetActive(true); show(); }
        void HideMenus() { _canvas.gameObject.SetActive(false); if (_dash != null) _dash.gameObject.SetActive(false); if (_map != null) { Destroy(_map.gameObject); _map = null; } }

        // ---------------------------------------------------------------- world map (strategic UI only; the 3D world is a separate system)
        WorldMapScreen _map;

        void OpenWorldMap()
        {
            if (_panel != null) { Destroy(_panel.gameObject); _panel = null; }
            _canvas.gameObject.SetActive(false); if (_dash != null) _dash.gameObject.SetActive(false);
            if (_map != null) Destroy(_map.gameObject);
            _map = WorldMapScreen.Create(_svc, _drive, new WorldMapActions
            {
                Back = ShowMenu,
                Jobs = () => { CloseMap(); ShowMenu(); if (_dash != null) _dash.OpenJobs(); },
                Bus = () => { CloseMap(); ShowMenu(); if (_dash != null) _dash.OpenBusRoutes(); },
                FreeDrive = () => { CloseMap(); if (_drive.Vehicle != null) Resume(); else { HideMenus(); StartDrive(null); } },
                DriveRegion = SwitchRegion,
                AcceptJob = job => _ = AcceptJob(job, false),
            }, _fixtureJobs);
        }
        void CloseMap() { if (_map != null) { Destroy(_map.gameObject); _map = null; } }

        DashboardActions DashActions() => new DashboardActions
        {
            Jobs = () => { if (_dash != null) _dash.OpenJobs(); }, Garage = () => { ShowMenu(); if (_dash != null) _dash.OpenGarage(); }, Shop = () => { ShowMenu(); if (_dash != null) _dash.OpenVehicles(); },
            Convoy = () => { if (_dash != null) _dash.OpenMultiplayer(); }, ConvoyDrive = c => _ = ConvoyDriveFlow(c), Bus = () => { if (_dash != null) _dash.OpenBusRoutes(); }, StartBus = StartBusRoute, Profile = () => { if (_dash != null) _dash.OpenProfile(); },
            FreeDrive = () => { if (_drive.Vehicle != null) Resume(); else { HideMenus(); StartDrive(null); } },
            Resume = Resume,
            SignOut = () => { _ = StreetOnline.StandDown(); _ = _svc.Presence.EndSession(); _svc.Api.SignOut(); _svc.ClearPlayerCaches(); if (_dash != null) Destroy(_dash.gameObject); ShowLogin(null); },
            AcceptJob = job => _ = AcceptJob(job),
            QuickJob = () => _ = QuickJob(),
            WorldMap = OpenWorldMap,
            Races = () => { if (_race != null) _race.Visit(); },
        };

        /// <summary>One tap: take the best-paying open job the player has a vehicle for.</summary>
        async Task QuickJob()
        {
            if (_busy) return; if (_drive.Job != null) { Toast("Finish or abandon your current job first."); return; }
            { var blocked = DriveRegions.Blocked(DriveRegionStore.Current, "job"); if (blocked != null) { Toast(blocked, 7f, NoticeLevel.Bad); return; } }
            Toast("Finding a job...");
            var r = await _svc.Jobs.LoadBoard();
            if (!r.Ok) { Toast(r.UserMessage, 5f); return; }
            JobDto best = null;
            foreach (var j in r.Value) if (j.eligible && FindVehicleFor(j.required_category) != null && (best == null || j.reward > best.reward)) best = j;
            if (best == null) { Toast("No open job you can take right now."); return; }
            await AcceptJob(best);
        }

        /// <summary>The recovery truck has brought the vehicle in: the drive pauses and the Garage opens on the repair page. False when nobody is signed in (a test page), so that the vehicle goes straight back to the road.</summary>
        public bool OpenGarageFromRoad()
        {
            if (_svc.Api == null || !_svc.Api.IsSignedIn || _svc.Profile == null) return false;
            _drive.Pause(true); _hud.SetVisible(false); Show(Screen.Garage); if (_dash != null) _dash.ShowRepairs(_drive.VehicleId); return true;
        }

        /// <summary>From the road to the convoys (an invitation came in while driving). The drive pauses, as with the menu key.</summary>
        public void OpenConvoysFromRoad() { if (_svc.Api == null || !_svc.Api.IsSignedIn || _map != null || !_drive.Active) return; _drive.Pause(true); _hud.SetVisible(false); _canvas.gameObject.SetActive(true); Show(Screen.Convoy); }

        void Resume() { HideMenus(); _hud.SetVisible(true); _drive.Pause(false); }

        /// <summary>Enter the world. A job needs its own vehicle (the one the server assigned); free drive uses the first truck.</summary>
        void StartDrive(JobDto job, string assignmentId = null, OwnedVehicleDto vehicle = null)
        {
            var owned = vehicle ?? (_drive.Vehicle == null ? System.Array.Find(_svc.Vehicles, v => v.id == GateKeeper.ComingVehicle) ?? FirstTruckOrAny() : null);
            if (owned != null && owned.id != _drive.VehicleId) _drive.Enter(owned);
            if (_drive.Vehicle == null) { Toast("You do not own a vehicle."); return; }
            if (job != null) _drive.BeginJob(job, assignmentId);
            HideMenus(); _hud.SetVisible(true); _drive.Pause(false);
        }

        OwnedVehicleDto FirstTruckOrAny() => FindVehicleFor("truck") ?? (_svc.Vehicles.Length > 0 ? _svc.Vehicles[0] : null);

        // ---------------------------------------------------------------- jobs
        /// <summary>A job taken on the spot at a warehouse (WarehouseStop): the same request, with the vehicle the player sits in.</summary>
        public Task<bool> AcceptHere(JobDto job) { foreach (var v in _svc.Vehicles) if (v.id == _drive.VehicleId) return AcceptJob(job, false, v); return AcceptJob(job, false); }

        async Task<bool> AcceptJob(JobDto job, bool showBoardOnError = true, OwnedVehicleDto with = null)
        {
            if (_busy) return false; if (_drive.Job != null) { Toast("Finish or abandon your current job first."); return false; }
            var blocked = DriveRegions.Blocked(DriveRegionStore.Current, "job"); if (blocked != null) { Toast(blocked, 7f, NoticeLevel.Bad); return false; }
            var owned = with ?? FindVehicleFor(job.required_category);
            if (owned == null) { Toast("You have no " + job.required_category + " for this job."); return false; }
            _busy = true; var r = await _svc.Jobs.Accept(job.id, owned.id); _busy = false;
            if (!r.Ok) { Toast(r.UserMessage, 6f, NoticeLevel.Bad); if (_dash != null) _dash.ReloadJobsPage(); return false; }
            StartDrive(job, r.Value, owned); return true;
        }

        OwnedVehicleDto FindVehicleFor(string category)
        {
            var cat = new Dictionary<string, string>(); foreach (var d in _svc.Definitions) cat[d.id] = d.category;
            foreach (var v in _svc.Vehicles) if (cat.TryGetValue(v.definition_id, out var c) && c == category) return v;
            return null;
        }

        // ---------------------------------------------------------------- convoy
        /// <summary>
        /// Start (leader) or join (member) the live drive of a convoy. The leader's start is validated by the server (route chosen, everyone ready,
        /// levels) before the live session is created; a failure at any step leaves the convoy in the lobby with the reason on screen.
        /// </summary>
        async Task ConvoyDriveFlow(ConvoyInfo c)
        {
            if (_busy || c == null) return;
            var world = RoomPlan.World(c.activity, c.place);
            if (world == null) { Toast("Your game does not have this place yet. Reload the page to get the newest game.", 7f, NoticeLevel.Bad); return; }
            if (FirstTruckOrAny() == null) { Toast("You need a vehicle to drive with the convoy.", 5f, NoticeLevel.Bad); return; }
            if (world.RouteId != DriveRegionStore.Current.RouteId)
            {   // everybody has to be in the same world: load it first, then this same step runs again there
                if (_drive.Job != null || _bus.Active) { Toast("Finish or abandon your job or bus route first.", 6f, NoticeLevel.Bad); return; }
                await ReloadWorld(world, c.id); return;
            }
            _busy = true; if (_dash != null && c.is_leader && !c.Driving) _dash.SetStarting(true); bool onTheRoad = false;
            try
            {
                bool others = c.Driving && c.activity != RoomPlan.Race && c.members != null && System.Array.Exists(c.members, m => m.connected && (_svc.Profile == null || m.player_id != _svc.Profile.id));
                if (!StreetOnline.ConvoyDrivesOn) await StreetOnline.StandDown();      // the room has a live session of its own
                if (c.is_leader && !c.Driving)
                {
                    Toast("Starting...");
                    var r = await _svc.Convoys.StartDriving();
                    if (!r.Ok) { Toast(r.UserMessage, 7f, NoticeLevel.Bad); if (_dash != null) _dash.ReloadMultiplayer(); return; }
                }
                else if (c.is_leader)
                {   // rejoining: the leader's game carried the live session. The others have driven on on the convoy's own street; with nobody there the room goes back to the lobby
                    if (others) { if (_svc.Session.State != ARO.NetCore.SessionState.InSession && !StreetOnline.ConvoyDrivesOn) StreetOnline.JoinConvoyStreet(c.id); }
                    else if (_svc.Session.State != ARO.NetCore.SessionState.InSession)
                    {
                        await _svc.Convoys.EndDriving();
                        Toast("The live session ended, so the convoy is back in the lobby. Start again when everyone is ready.", 7f, NoticeLevel.Bad); if (_dash != null) _dash.ReloadMultiplayer(); return;
                    }
                }
                else if (_svc.Session.State != ARO.NetCore.SessionState.InSession && !StreetOnline.ConvoyDrivesOn)
                {
                    Toast("Joining...");
                    var j = await _svc.Convoys.JoinLiveSession(c.id);
                    if (!j.Ok && others && j.ErrorCode == "session_failed") StreetOnline.JoinConvoyStreet(c.id);      // the leader's game has gone, the others are still on the road
                    else if (!j.Ok) { Toast(j.UserMessage, 7f, NoticeLevel.Bad); return; }
                }
                onTheRoad = true;
            }
            finally { _busy = false; if (_dash != null) _dash.SetStarting(false); }
            if (onTheRoad) await EnterRoom(c);
        }

        /// <summary>The live session stands: into the vehicle, everybody at a place of their own in the row, and for a shared job each with their own assignment of it.</summary>
        async Task EnterRoom(ConvoyInfo c)
        {
            int place = RoomPlan.Slot(c.members != null ? System.Array.ConvertAll(c.members, m => (m.player_id, m.is_leader)) : null, _svc.Profile != null ? _svc.Profile.id : null); _drive.StartSlot = RoomPlan.FromBack(c.members != null ? c.members.Length : 1, place); _drive.InRow = c.members != null && c.members.Length > 1;
            Debug.Log($"[Room] on the road: {(string.IsNullOrEmpty(c.activity) ? "drive" : c.activity)} place {place + 1} in the row, {(_svc.Session.IsHost ? "host" : "guest")}");
            if (c.activity == RoomPlan.Job && c.HasJob && _drive.Job == null)
            {
                var job = ARO.Jobs.JobService.ToJobDto(c.job); bool taken = await AcceptJob(job, false); Debug.Log($"[Room] job {job.code} taken={taken}");
                if (taken) return;                                          // AcceptJob has put the player in the right vehicle; when it could not, it has said why and the player drives along
            }
            HideMenus();
            if (c.activity == RoomPlan.Race && _drive.Vehicle != null)
            {   // already on the race ground (the usual case after "Race real players"): to a place of one's own in the row, and the race page opens again, now for this convoy
                if (_race != null) _race.RoomCame(); var own = System.Array.Find(_svc.Vehicles, v => v.id == _drive.VehicleId) ?? FirstTruckOrAny(); if (own != null) _drive.Enter(own);
            }
            if (_drive.Vehicle != null) Resume(); else StartDrive(null);
        }

        static string _roomAfterLoad;                                      // survives the world reload (not the page's): the room whose drive goes on in the new world

        /// <summary>After a reload for a room: ask the server what the room is now and go on. False when there is nothing to go on with.</summary>
        async Task<bool> ContinueRoom()
        {
            string id = _roomAfterLoad; _roomAfterLoad = null; bool journey = _journey; _journey = false; if (!journey || id == null) GateKeeper.TravelCover.Release(); if (id == null || _svc.Profile == null) return false;
            var r = await _svc.Convoys.LoadMine(); var c = r.Ok && r.Value.convoy != null && r.Value.convoy.Exists ? r.Value.convoy : null;
            Debug.Log($"[Room] world ready, room {(c != null && c.id == id ? c.phase : "gone")}");
            if (c == null || c.id != id) { GateKeeper.TravelCover.Release(); GateKeeper.TravelCover.Hide(); Toast("The convoy is not there any more.", 6f, NoticeLevel.Bad); return true; }
            if (journey) { await GoOnTogether(c); return true; }
            if (!c.is_leader && !c.Driving) { if (_dash != null) _dash.OpenMultiplayer(); return true; }      // the leader went back to the lobby meanwhile
            await ConvoyDriveFlow(c); return true;
        }

        // ---------------------------------------------------------------- where to drive (owner decision 2026-11-14: Kano in the route selection)
        /// <summary>
        /// Drive the chosen region. The one already loaded: free drive as before. Another one: the choice is stored and the world is reloaded (every world system is built for one route); the saved
        /// session signs the player straight back in and the drive starts. Not while a job, a bus route or a convoy is running.
        /// </summary>
        async void SwitchRegion(string routeId)
        {
            var target = DriveRegions.Get(routeId);
            if (target.RouteId == DriveRegionStore.Current.RouteId) { CloseMap(); if (_drive.Vehicle != null) Resume(); else { HideMenus(); StartDrive(null); } return; }
            var no = CannotTravel(); if (no != null) { Toast(no, 7f, NoticeLevel.Bad); return; }
            await ReloadWorld(target, null);
        }

        /// <summary>Why the player cannot change the map now, or null.</summary>
        public string CannotTravel()
        {
            if (SmokeMode.Drive) return null;
            if (_drive.Job != null && !(_drive.Desk is ContractDesk) || _bus.Active) return "Finish or abandon your job or bus route first.";
            if (_svc.Convoys.CurrentConvoyId != null) return "Leave your convoy first, or let its leader choose where you all drive.";
            if (!_svc.Api.RememberSession) return "Turn on \"remember me\" to switch region: the world reloads and signs you back in."; return null;
        }

        /// <summary>By road into the next map (GateKeeper): the same change of the world as on the world map, only the car comes in by the road it left on.</summary>
        public void TravelTo(ARO.NetCore.Gate gate) { if (_svc.Convoys.CurrentConvoyId != null) { LeadConvoy(gate); return; } if (SmokeMode.Drive) SmokeMode.Travelled = gate.There.route; _ = ReloadWorld(DriveRegions.Get(gate.There.route), null); }

        /// <summary>Loads another world (every world system is built for one route); the saved session signs the player straight back in. With a room, the room's drive goes on there; without one, free drive.</summary>
        async Task ReloadWorld(DriveRegion target, string room)
        {
            if (!SmokeMode.Drive && !_svc.Api.RememberSession) { Toast("Turn on \"remember me\" to switch region: the world reloads and signs you back in.", 7f, NoticeLevel.Bad); return; }
            if (_busy) return; _busy = true; _roomAfterLoad = room;
            if (!SmokeMode.Drive) DriveRegionStore.Choose(target.RouteId);
            Debug.Log("[Route] switching to " + target.Name + " (" + target.RouteId + "): reloading the world");
            Toast("Loading " + target.Name + "...", 30f);
            await StreetOnline.StandDown(stay: true);                         // say goodbye to the players of this world before it goes (first: a convoy must not look for its own street now)
            if (_svc.Session.State != ARO.NetCore.SessionState.Offline && !_svc.Session.IsStreet) await _svc.Session.LeaveAsync();
            if (!SmokeMode.Drive) _ = _svc.Presence.EndSession();
            Time.timeScale = 1f;                                              // static too: a paused drive must not leave the reloaded world frozen
            var nm = Unity.Netcode.NetworkManager.Singleton;                  // it keeps itself across scene loads; with no live session the reloaded scene's own one takes over
            if (nm != null && !nm.IsListening) Destroy(nm.gameObject);
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        // ---------------------------------------------------------------- bus (the routes page is part of the dashboard: DashboardBusRoutes)
        /// <summary>Asks the server to start a run and puts the player in the bus. Returns an error message, or null once the route has started.</summary>
        async Task<string> StartBusRoute(BusRouteDto route, OwnedVehicleDto bus)
        {
            if (_busy) return "One moment...";
            { var blocked = DriveRegions.Blocked(DriveRegionStore.Current, "bus"); if (blocked != null) return blocked; }
            _busy = true; Toast("Starting route...");
            string err = await _bus.Begin(route, bus); _busy = false;
            if (err != null) return err;
            HideMenus(); _hud.SetVisible(true); _drive.Pause(false);
            return null;
        }
    }
}
