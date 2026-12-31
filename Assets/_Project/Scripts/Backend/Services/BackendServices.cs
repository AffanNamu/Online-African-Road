using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ARO.Core;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Backend
{
    /// <summary>
    /// Shared plumbing for the domain services. Every service talks to the backend ONLY through SupabaseClient (auth, retries, timeouts, error
    /// mapping live there), keeps each piece of data in a Loadable so a screen can show Loading / Empty / Unavailable honestly, and never
    /// substitutes invented data when a call fails.
    /// </summary>
    public abstract class ServiceBase
    {
        protected readonly SupabaseClient Api;
        protected ServiceBase(SupabaseClient api) { Api = api; }
        protected static double Now => Time.unscaledTime;

        /// <summary>Runs a read, publishes its honest state on the Loadable and returns the raw result.</summary>
        protected async Task<Result<T>> Track<T>(Loadable<T> state, Func<Task<Result<T>>> call, Func<T, bool> isEmpty = null)
        {
            state.Begin(); int generation = state.Generation;
            var r = await call();
            if (!state.IsCurrent(generation)) return r;     // a newer load of the same data started while this one was in flight: its answer is the one to keep, an older one must not overwrite it
            if (r.Ok) state.Succeed(r.Value, isEmpty != null && isEmpty(r.Value), Now);
            else state.Fail(KindOf(r.ErrorCode), r.UserMessage, Now);
            return r;
        }

        /// <summary>Maps the canonical error codes SupabaseClient emits back to a failure kind.</summary>
        public static FailureKind KindOf(string code)
        {
            switch (code)
            {
                case "offline": return FailureKind.Offline;
                case "timeout": return FailureKind.Timeout;
                case "session_expired": return FailureKind.SessionExpired;
                case "rate_limited": return FailureKind.RateLimited;
                case "server_error": return FailureKind.Server;
                case "forbidden": return FailureKind.Forbidden;
                default: return FailureKind.Client;
            }
        }
    }

    // ---------------------------------------------------------------------------------------------------------------- PlayerService
    /// <summary>Profile, the dashboard summary (one round trip for the home screen) and public player lookups.</summary>
    public sealed class PlayerService : ServiceBase
    {
        public readonly Loadable<DashboardSummary> Summary = new Loadable<DashboardSummary>();
        public PlayerService(SupabaseClient api) : base(api) { }

        public Task<Result<DashboardSummary>> LoadSummary() => Track(Summary, () => Api.Call<DashboardSummary>("get_dashboard_summary"));
        public Task<Result<ProfileFull>> GetProfile() => Api.Call<ProfileFull>("get_my_profile");

        /// <summary>Only display name, username, avatar and country can be changed; null leaves a field alone. XP, level, distance and coins have no client path.</summary>
        public Task<Result<ProfileFull>> UpdateProfile(string displayName = null, string username = null, string avatarId = null, string countryCode = null) =>
            Api.Call<ProfileFull>("update_my_profile", JsonArgs.Obj(("p_display_name", displayName), ("p_username", username), ("p_avatar_id", avatarId), ("p_country_code", countryCode)), idempotent: false);

        // first-run onboarding and the player's preferences: the lists are the server's reference data, the answers are validated and stored by the server
        public readonly Loadable<CountryRow[]> Countries = new Loadable<CountryRow[]>(); public readonly Loadable<LanguageRow[]> Languages = new Loadable<LanguageRow[]>();
        public Task<Result<CountryRow[]>> LoadCountries() => Track(Countries, () => Api.Select<CountryRow>("countries?select=code,name&order=name"), v => v == null || v.Length == 0);
        public Task<Result<LanguageRow[]>> LoadLanguages() => Track(Languages, () => Api.Select<LanguageRow>("languages?select=code,name,native_name,ui_ready&order=name"), v => v == null || v.Length == 0);
        public Task<Result<ProfileFull>> CompleteOnboarding(string countryCode, string languageCode, string playStyle, string displayName = null) =>
            Api.Call<ProfileFull>("complete_onboarding", JsonArgs.Obj(("p_country_code", countryCode), ("p_language_code", languageCode), ("p_play_style", playStyle), ("p_display_name", displayName)));
        /// <summary>Null leaves a value alone. Language and play style only; the country is changed with UpdateProfile.</summary>
        public Task<Result<ProfileFull>> SetPreferences(string languageCode = null, string playStyle = null) =>
            Api.Call<ProfileFull>("set_my_preferences", JsonArgs.Obj(("p_language_code", languageCode), ("p_play_style", playStyle)), idempotent: false);

        public Task<Result<PublicProfile>> GetPublic(string playerId) => Api.Call<PublicProfile>("get_public_profile", JsonArgs.Obj(("p_player", playerId)));
        public Task<Result<PersonDto>> FindByUsername(string username) => Api.Call<PersonDto>("find_player", JsonArgs.Obj(("p_username", username)));
        public Task<Result<WalletInfo>> GetWallet() => Api.Call<WalletInfo>("get_my_wallet");
    }

    // ---------------------------------------------------------------------------------------------------------------- PresenceService
    /// <summary>
    /// Keeps the player's server-side session alive. The server decides who is online: a session with no heartbeat for the timeout is offline,
    /// whatever the client does. Call Tick every frame; it talks to the server only when HeartbeatClock says so.
    /// </summary>
    public sealed class PresenceService : ServiceBase
    {
        public readonly HeartbeatClock Clock = new HeartbeatClock();
        public readonly Loadable<int> Online = new Loadable<int>();
        public string SessionId { get; private set; }
        string _lastActivity, _lastRoute, _lastCity, _noCity; double _lastSentAt = double.NegativeInfinity;
        public PresenceService(SupabaseClient api) : base(api) { }

        /// <summary>True while the last answer from the server is inside the presence timeout.</summary>
        public bool Connected => Api.IsSignedIn && Clock.Connected(Now);

        public void Tick(string activity, string routeCode, string citySlug)
        {
            if (!Api.IsSignedIn) return;
            double now = Now; if (citySlug != null && citySlug == _noCity) citySlug = null;      // this server does not know the city: the friends see "Driving"
            if (Clock.HasSession && (activity != _lastActivity || routeCode != _lastRoute || citySlug != _lastCity) && now - _lastSentAt >= 5) Clock.Nudge(now);
            switch (Clock.Next(now))
            {
                case PresenceAction.StartSession: Clock.Began(); _ = StartSession(activity, routeCode, citySlug); break;
                case PresenceAction.SendHeartbeat: Clock.Began(); _ = Beat(activity, routeCode, citySlug); break;
            }
        }

        async Task StartSession(string activity, string route, string city)
        {
            var r = await Api.Call<SessionStarted>("start_session", JsonArgs.Obj(("p_client", "webgl")), idempotent: false);
            if (!r.Ok) { Clock.Failed(Now, false); Online.Fail(KindOf(r.ErrorCode), r.UserMessage, Now); return; }
            SessionId = r.Value.session_id; Clock.SessionStarted(Now, r.Value.ttl_seconds);
            Debug.Log("[Presence] session started " + SessionId);
            await Beat(activity, route, city, true);
        }

        async Task Beat(string activity, string route, string city, bool follow = false)
        {
            if (follow) Clock.Began();
            _lastActivity = activity; _lastRoute = route; _lastCity = city; _lastSentAt = Now;
            var r = await Api.Call<HeartbeatAck>("heartbeat", JsonArgs.Obj(("p_session", SessionId), ("p_activity", activity), ("p_route", route), ("p_city", city)), idempotent: false);
            if (r.Ok) { Clock.BeatAccepted(Now); Online.Succeed(r.Value.online_players, false, Now); return; }
            if (r.ErrorCode == "unknown_city" && city != null) { _noCity = city; await Beat(activity, route, null, true); return; }
            bool gone = r.ErrorCode == "session_expired" || r.ErrorCode == "session_not_found";
            Clock.Failed(Now, gone);
            if (gone) SessionId = null;
            if (!gone) Online.Fail(KindOf(r.ErrorCode), r.UserMessage, Now);
        }

        public Task<Result<long>> GetOnlineCount() => Api.CallNumber("get_online_count");
        public Task<Result<MyPresence>> GetMine() => Api.Call<MyPresence>("get_my_presence");

        /// <summary>Logs out cleanly so the player disappears from the online count immediately instead of after the timeout.</summary>
        public async Task EndSession()
        {
            string id = SessionId; Clock.Reset(); SessionId = null; Online.Reset();
            if (string.IsNullOrEmpty(id) || !Api.IsSignedIn) return;
            await Api.Rpc("end_session", JsonArgs.Obj(("p_session", id)));
        }
    }

    // ---------------------------------------------------------------------------------------------------------------- FriendService
    public sealed class FriendService : ServiceBase
    {
        public readonly Loadable<PeopleList> Friends = new Loadable<PeopleList>();
        public readonly Loadable<PeopleList> Recent = new Loadable<PeopleList>();
        public readonly Loadable<FriendRequests> Requests = new Loadable<FriendRequests>();
        public FriendService(SupabaseClient api) : base(api) { }

        public Task<Result<PeopleList>> LoadFriends() => Track(Friends, () => Api.Call<PeopleList>("list_friends"), v => v.items == null || v.items.Length == 0);
        public Task<Result<PeopleList>> LoadRecent(int limit = 20) => Track(Recent, () => Api.Call<PeopleList>("list_recent_players", JsonArgs.Obj(("p_limit", limit))), v => v.items == null || v.items.Length == 0);
        public Task<Result<FriendRequests>> LoadRequests() => Track(Requests, () => Api.Call<FriendRequests>("list_friend_requests"), v => (v.incoming == null || v.incoming.Length == 0) && (v.outgoing == null || v.outgoing.Length == 0));
        public Task<Result<string>> Status(string playerId) => Api.CallText("get_friend_status", JsonArgs.Obj(("p_player", playerId)), idempotent: true);
        public Task<Result<FriendSendResult>> Send(string playerId) => Api.Call<FriendSendResult>("send_friend_request", JsonArgs.Obj(("p_player", playerId)), idempotent: false);
        public Task<Result<string>> Respond(string requestId, bool accept) => Api.CallText("respond_friend_request", JsonArgs.Obj(("p_request", requestId), ("p_accept", accept)));
        public Task<Result<string>> Remove(string playerId) => Api.Rpc("remove_friend", JsonArgs.Obj(("p_player", playerId)));
        /// <summary>Exact username lookup (the server does not list or prefix-search players, so nobody can be enumerated).</summary>
        public Task<Result<PersonDto>> Find(string username) => Api.Call<PersonDto>("find_player", JsonArgs.Obj(("p_username", username)), idempotent: true);
        // ---- messages between friends
        /// <summary>Unread lines per friend. A server that does not have the messages yet answers "Could not find the function": then the Message button stays off (CanWrite) and nobody asks again in this visit.</summary>
        public readonly Loadable<FriendChatList> Chats = new Loadable<FriendChatList>();
        public bool CanWrite { get; private set; }
        bool _noChats;
        public async Task<Result<FriendChatList>> LoadChats()
        {
            if (_noChats) return Result<FriendChatList>.Fail("not_here", "");
            var r = await Track(Chats, () => Api.Call<FriendChatList>("list_friend_chats"), v => v.items == null || v.items.Length == 0);
            if (r.Ok) CanWrite = true; else if (FriendChatRules.ServerHasNone(r.ErrorCode)) { _noChats = true; CanWrite = false; }
            return r;
        }
        public int UnreadFrom(string playerId) { var l = Chats.Value; if (l != null && l.items != null) foreach (var c in l.items) if (c.player_id == playerId) return c.unread; return 0; }
        public Task<Result<FriendLinePage>> Lines(string playerId, long after) => Api.Call<FriendLinePage>("list_friend_messages", JsonArgs.Obj(("p_player", playerId), ("p_after", after), ("p_limit", 50)));
        public Task<Result<FriendLineSent>> Write(string playerId, string body) => Api.Call<FriendLineSent>("send_friend_message", JsonArgs.Obj(("p_player", playerId), ("p_body", body)), idempotent: false);
        public Task<Result<Received>> ReportLine(long id, string reason) => Api.Call<Received>("report_friend_message", JsonArgs.Obj(("p_message", id), ("p_reason", reason)), idempotent: false);
        public Task<Result<PublicProfile>> PublicProfile(string playerId) => Api.Call<PublicProfile>("get_public_profile", JsonArgs.Obj(("p_player", playerId)), idempotent: true);
    }

    // ---------------------------------------------------------------------------------------------------------------- NotificationService
    public sealed class NotificationService : ServiceBase
    {
        public readonly Loadable<NotificationList> Inbox = new Loadable<NotificationList>();
        public readonly Loadable<int> Unread = new Loadable<int>();
        double _nextPoll;
        public NotificationService(SupabaseClient api) : base(api) { }

        public int UnreadCount => Unread.State == LoadState.Ready || Unread.State == LoadState.Empty ? Unread.Value : 0;

        /// <summary>Cheap badge refresh (one tiny call), at most every `everySeconds`. Safe to call every frame.</summary>
        public void PollUnread(double everySeconds = 30)
        {
            if (!Api.IsSignedIn || Unread.State == LoadState.Loading || Now < _nextPoll) return;
            _nextPoll = Now + everySeconds; _ = RefreshUnread();
        }

        public async Task<Result<long>> RefreshUnread()
        {
            Unread.Begin();
            var r = await Api.CallNumber("get_unread_notification_count");
            if (r.Ok) Unread.Succeed((int)r.Value, r.Value == 0, Now); else Unread.Fail(KindOf(r.ErrorCode), r.UserMessage, Now);
            return r;
        }

        public async Task<Result<NotificationList>> LoadInbox(int limit = 30)
        {
            var r = await Track(Inbox, () => Api.Call<NotificationList>("list_notifications", JsonArgs.Obj(("p_limit", limit), ("p_before", null), ("p_unread_only", false))), v => v.items == null || v.items.Length == 0);
            if (r.Ok) Unread.Succeed(r.Value.unread, r.Value.unread == 0, Now);
            return r;
        }

        public async Task<Result<string>> MarkRead(string id)
        {
            var r = await Api.Rpc("mark_notification_read", JsonArgs.Obj(("p_id", id)));
            if (r.Ok) _ = RefreshUnread();
            return r;
        }

        public async Task<Result<long>> MarkAllRead()
        {
            var r = await Api.CallNumber("mark_all_notifications_read", "{}", idempotent: false);
            if (r.Ok) Unread.Succeed(0, true, Now);
            return r;
        }

        public void Reset() { Inbox.Reset(); Unread.Reset(); _nextPoll = 0; }
    }

    // ---------------------------------------------------------------------------------------------------------------- VehicleService
    public sealed class VehicleService : ServiceBase
    {
        public readonly Loadable<VehicleList> Garage = new Loadable<VehicleList>();
        public readonly Loadable<CatalogList> Catalog = new Loadable<CatalogList>();
        public VehicleService(SupabaseClient api) : base(api) { }

        public Task<Result<VehicleList>> LoadGarage() => Track(Garage, () => Api.Call<VehicleList>("list_my_vehicles"), v => v.items == null || v.items.Length == 0);
        public Task<Result<CatalogList>> LoadCatalog() => Track(Catalog, () => Api.Call<CatalogList>("list_vehicle_catalog"), v => v.items == null || v.items.Length == 0);
        public Task<Result<JobFitDto>> JobFit(string definitionId) => Api.Call<JobFitDto>("get_vehicle_job_fit", JsonArgs.Obj(("p_definition", definitionId)));
        public Task<Result<SkinList>> Skins(string vehicleId) => Api.Call<SkinList>("list_vehicle_skins", JsonArgs.Obj(("p_vehicle", vehicleId)));
        public Task<Result<string>> BuySkin(string skinId) => Api.Rpc("buy_vehicle_skin", JsonArgs.Obj(("p_skin", skinId)));
        public Task<Result<string>> ApplySkin(string vehicleId, string skinId) => Api.Rpc("apply_vehicle_skin", JsonArgs.Obj(("p_vehicle", vehicleId), ("p_skin", skinId)));
        public Task<Result<ServiceQuote>> Quote(string vehicleId) => Api.Call<ServiceQuote>("get_vehicle_service_quote", JsonArgs.Obj(("p_vehicle", vehicleId)));
        public Task<Result<string>> Repair(string vehicleId) => Api.Rpc("repair_vehicle", JsonArgs.Obj(("p_vehicle", vehicleId)));
        public Task<Result<string>> Refuel(string vehicleId) => Api.Rpc("buy_fuel", JsonArgs.Obj(("p_vehicle", vehicleId), ("p_liters", 9999)));
        /// <summary>
        /// Refuel at a pump (P1): a full tank, with the game's current fuel reading. The server uses the reading only when it is LOWER than its own level (claiming less only means paying for more) and
        /// answers the litres, the price and the level after the pump. A purchase: never retried by the client (idempotent: false), so a lost answer cannot charge twice.
        /// </summary>
        public Task<Result<FuelPurchase>> RefuelAtPump(string vehicleId, double currentL) =>
            Api.Call<FuelPurchase>("buy_fuel", JsonArgs.Obj(("p_vehicle", vehicleId), ("p_liters", 9999), ("p_current_l", System.Math.Round(System.Math.Max(0.0, currentL), 2))), idempotent: false);
        public Task<Result<string>> SetActive(string vehicleId) => Api.Rpc("set_active_vehicle", JsonArgs.Obj(("p_vehicle", vehicleId)));
        public Task<Result<string>> Rename(string vehicleId, string name) => Api.Rpc("rename_vehicle", JsonArgs.Obj(("p_vehicle", vehicleId), ("p_name", name)));
        public Task<Result<string>> Customize(string vehicleId, string colorHex, string livery, string plate)
        {
            var parts = new List<string>();
            if (colorHex != null) parts.Add("\"color\":" + JsonArgs.Escape(colorHex));
            if (livery != null) parts.Add("\"livery\":" + JsonArgs.Escape(livery));
            if (plate != null) parts.Add("\"plate\":" + JsonArgs.Escape(plate));
            return Api.Rpc("set_vehicle_customization", "{\"p_vehicle\":" + JsonArgs.Escape(vehicleId) + ",\"p_data\":{" + string.Join(",", parts) + "}}");
        }

        /// <summary>Maps the server's vehicle card to the shape the older panels use.</summary>
        public static OwnedVehicleDto ToOwned(VehicleInfo v) => new OwnedVehicleDto
        {
            id = v.id, definition_id = v.definition_id, fuel_l = v.fuel_l, damage_pct = v.damage_pct, odometer_km = v.mileage_km,
            name = v.name, status = v.status, selected = v.selected,
        };
    }

    // ---------------------------------------------------------------------------------------------------------------- RaceService
    /// <summary>The race garage, races, time trials and seasons. Anything that moves coins is never sent twice by the client (idempotent: false).</summary>
    public sealed class RaceService : ServiceBase
    {
        public RaceService(SupabaseClient api) : base(api) { }
        public Task<Result<RaceGarageDto>> Garage() => Api.Call<RaceGarageDto>("get_race_garage");
        public Task<Result<string>> BuyVehicle(string definition) => Api.Rpc("buy_vehicle", JsonArgs.Obj(("p_definition", definition)));
        public Task<Result<string>> BuyEngine(string vehicle, int stage) => Api.Rpc("buy_vehicle_engine", JsonArgs.Obj(("p_vehicle", vehicle), ("p_stage", stage)));
        public Task<Result<string>> BuyStyle(string vehicle, string style) => Api.Rpc("buy_vehicle_style", JsonArgs.Obj(("p_vehicle", vehicle), ("p_style", style)));
        public Task<Result<string>> Sell(string vehicle) => Api.Rpc("sell_vehicle", JsonArgs.Obj(("p_vehicle", vehicle)));
        public Task<Result<RaceStartDto>> Start(string raceEvent, string vehicle) => Api.Call<RaceStartDto>("start_race", JsonArgs.Obj(("p_event", raceEvent), ("p_vehicle", vehicle)), idempotent: false);
        public Task<Result<RaceFinishDto>> Finish(string run, double seconds, int place) => Api.Call<RaceFinishDto>("finish_race", JsonArgs.Obj(("p_run", run), ("p_seconds", System.Math.Round(seconds, 2)), ("p_place", place)), idempotent: false);
        public Task<Result<RaceBoardDto>> Board(string engineClass, string season) => Api.Call<RaceBoardDto>("get_race_board", JsonArgs.Obj(("p_class", engineClass), ("p_season", season), ("p_limit", 10), ("p_offset", 0)));
        public Task<Result<SeasonPrizesDto>> ClaimSeasons() => Api.Call<SeasonPrizesDto>("claim_season_prizes", "{}", idempotent: false);
    }

    // ---------------------------------------------------------------------------------------------------------------- WorldService
    public sealed class WorldService : ServiceBase
    {
        public readonly Loadable<WorldState> State = new Loadable<WorldState>();
        public WorldService(SupabaseClient api) : base(api) { }

        public async Task<Result<WorldState>> Load(WorldMapModel model = null)
        {
            var r = await Track(State, () => Api.Call<WorldState>("get_world_state"), v => v.routes == null || v.routes.Length == 0);
            if (model != null) { if (r.Ok) Apply(model, r.Value); else model.ClearServerState(); }
            return r;
        }

        /// <summary>The server's verdict replaces any client-side idea of what is open (routes are matched by code = map route id).</summary>
        public static void Apply(WorldMapModel model, WorldState w)
        {
            model.ApplyServerState((w.routes ?? new WorldRoute[0]).Select(r => new ServerRouteState { code = r.code, effectiveStatus = r.effective_status, unlockLevel = r.unlock_level }));
        }
    }

    // ---------------------------------------------------------------------------------------------------------------- ProgressionService
    public sealed class ProgressionService : ServiceBase
    {
        public readonly Loadable<ProgressionDto> Progress = new Loadable<ProgressionDto>();
        public ProgressionService(SupabaseClient api) : base(api) { }
        public Task<Result<ProgressionDto>> Load() => Track(Progress, () => Api.Call<ProgressionDto>("get_my_progression"));
        public Task<Result<AchievementList>> Achievements() => Api.Call<AchievementList>("list_my_achievements");
    }

    // ---------------------------------------------------------------------------------------------------------------- LeaderboardService
    public sealed class LeaderboardService : ServiceBase
    {
        public readonly Loadable<LeaderboardPage> Board = new Loadable<LeaderboardPage>(), Friends = new Loadable<LeaderboardPage>(), Weekly = new Loadable<LeaderboardPage>();
        public LeaderboardService(SupabaseClient api) : base(api) { }
        /// <summary>metric: xp | distance | jobs | earnings; period: all | weekly (weekly has no xp board). Ranks are computed by the server from its own records.</summary>
        public Task<Result<LeaderboardPage>> Get(string metric, string period = "all", int limit = 20, int offset = 0) =>
            Api.Call<LeaderboardPage>("get_leaderboard", JsonArgs.Obj(("p_metric", metric), ("p_period", period), ("p_limit", limit), ("p_offset", offset)));
        public Task<Result<LeaderboardPage>> LoadBoard(string metric, string period, int limit, int offset) => Track(Board, () => Get(metric, period, limit, offset), v => v.items == null || v.items.Length == 0);
        /// <summary>The caller and their accepted friends ranked among themselves (server: get_friends_leaderboard).</summary>
        public Task<Result<LeaderboardPage>> LoadFriends(string metric, string period) =>
            Track(Friends, () => Api.Call<LeaderboardPage>("get_friends_leaderboard", JsonArgs.Obj(("p_metric", metric), ("p_period", period))), v => v.items == null || v.items.Length <= 1);
        /// <summary>This week's best players by completed jobs (the "top drivers this week" panel).</summary>
        public Task<Result<LeaderboardPage>> LoadWeekly() => Track(Weekly, () => Get("jobs", "weekly", 3, 0), v => v.items == null || v.items.Length == 0);
        /// <summary>Ranked players whose name or username contains the text, each with the GLOBAL rank on that board (server: search_leaderboard).</summary>
        public Task<Result<LeaderboardPage>> Search(string metric, string period, string query, int limit = 10) =>
            Api.Call<LeaderboardPage>("search_leaderboard", JsonArgs.Obj(("p_metric", metric), ("p_period", period), ("p_query", query), ("p_limit", limit)));
    }

    // ---------------------------------------------------------------------------------------------------------------- AdsService
    /// <summary>Advertising: the manifest of what is showing on which board, and the aggregated exposure the game measured. Both are optional extras: the game never waits for them and never fails because of them.</summary>
    public sealed class AdsService : ServiceBase
    {
        public AdsService(SupabaseClient api) : base(api) { }
        public Task<Result<AdManifestDto>> LoadManifest(string route, string sinceVersion) =>
            Api.Call<AdManifestDto>("get_ad_manifest", "{\"p_route\":\"" + (route ?? "") + "\",\"p_since\":" + (string.IsNullOrEmpty(sinceVersion) ? "null" : "\"" + sinceVersion + "\"") + "}");
        /// <summary>batchJson is the array from AdExposureMeter.ToJson. Not retried: a lost batch is only a lost sample.</summary>
        public Task<Result<AdExposureAck>> SendExposure(string batchJson) => Api.Call<AdExposureAck>("record_ad_exposure", "{\"p_batch\":" + batchJson + "}", false);
    }

    // ---------------------------------------------------------------------------------------------------------------- ContentService
    /// <summary>Authored in-house content (news). Served by the backend so it can change without a new build; it is labelled authored, never external news.</summary>
    public sealed class ContentService : ServiceBase
    {
        public readonly Loadable<ContentList> News = new Loadable<ContentList>();
        public readonly Loadable<ContentList> Hero = new Loadable<ContentList>();
        public ContentService(SupabaseClient api) : base(api) { }
        public Task<Result<ContentList>> LoadNews(int limit = 8) => Track(News, () => Api.Call<ContentList>("get_content", JsonArgs.Obj(("p_kind", "news"), ("p_limit", limit))), v => v.items == null || v.items.Length == 0);
        /// <summary>The dashboard's hero banners (copy, picture key and button action), managed on the server.</summary>
        public Task<Result<ContentList>> LoadHero(int limit = 6) => Track(Hero, () => Api.Call<ContentList>("get_content", JsonArgs.Obj(("p_kind", "hero"), ("p_limit", limit))), v => v.items == null || v.items.Length == 0);
    }
}
