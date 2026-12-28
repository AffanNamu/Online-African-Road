using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ARO.Backend;
using ARO.Core;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Where the coins, vehicles, prizes and times of the race garage come from. When the server knows the race garage (migration 20261228000002) and the player is signed in, everything is in their account and only the
    /// server changes it. When it does not, the test purse of this device is used, as before. The screens read RaceShop.Purse either way and never decide a price or a prize themselves.
    /// </summary>
    public static class RaceBank
    {
        static GameServices _svc; static string _user; static bool _missing; static Task _loading;
        /// <summary>The account's real garage is shown (not test coins).</summary>
        public static bool Real => RaceShop.Purse.Real;
        /// <summary>The coins changed or the garage arrived.</summary>
        public static event Action Changed;
        /// <summary>Something good to tell the player once: a season's prize.</summary>
        public static string News;

        static bool Online => _svc != null && _svc.Config != null && _svc.Config.IsConfigured && _svc.Api.IsSignedIn && SmokeMode.RaceEvent == null;

        /// <summary>Asks the server for the garage. Many callers share one question; a server without the race garage is asked once and then left alone.</summary>
        public static Task Load(GameServices svc)
        {
            _svc = svc; if (_loading != null && !_loading.IsCompleted) return _loading; return _loading = Fetch();
        }
        static async Task Fetch()
        {
            if (!Online) { if (Real) { RaceShop.Purse = null; _user = null; Changed?.Invoke(); } return; }
            if (_missing) return; if (Real && _user != _svc.Api.UserId) RaceShop.Purse = null;
            string user = _svc.Api.UserId; var r = await _svc.Races.Garage(); if (!r.Ok) { if (r.ErrorCode != null && r.ErrorCode.StartsWith("Could not find the function")) { _missing = true; Debug.Log("[RaceBank] this server has no race garage yet: test coins"); } return; }
            if (!Online || _svc.Api.UserId != user) return; bool first = !Real; _user = user; var g = r.Value;
            RaceShop.Purse = TestPurse.FromServer((int)Math.Min(int.MaxValue, g.coins), (g.vehicles ?? new RaceVehicleDto[0]).Select(v => new TestPurse.Held { ServerId = v.id, Id = v.definition_id, Stage = v.engine_stage, Look = VehicleStyle.Load(v.style), SellPrice = (int)v.sell_price, SellBlock = v.sell_block }));
            if (_svc.Wallet != null) _svc.Wallet.balance = g.coins; Debug.Log($"[RaceBank] real garage: {g.vehicles?.Length ?? 0} vehicles"); Changed?.Invoke(); if (first) await Claim();
        }

        /// <summary>Prizes of seasons that are over: paid once each, however often this is asked.</summary>
        static async Task Claim()
        {
            var r = await _svc.Races.ClaimSeasons(); if (!r.Ok || r.Value.sum <= 0 || r.Value.items == null) return; var best = r.Value.items.OrderBy(i => i.rank).First();
            News = "You came " + RaceSim.PlaceText(best.rank) + " in the " + ClassName(best.@class) + " class of " + RaceSeasons.Name(best.season) + ": +" + RaceShop.N((int)r.Value.sum) + " coins."; await Fetch();
        }
        public static string ClassName(string id) => EngineClasses.All.FirstOrDefault(c => c.Id == id)?.Name ?? id;

        // ------------------------------------------------------------------------------------------------------------------ buying and selling: null = done, otherwise what is wrong
        public static Task<string> BuyCar(string id) => Real ? Do(() => _svc.Races.BuyVehicle(id), true) : Task.FromResult(RaceShop.Purse.BuyCar(id));
        public static Task<string> BuyEngine(string id, int stage) => Real ? Do(() => _svc.Races.BuyEngine(RaceShop.Purse.ServerId(id), stage), false) : Task.FromResult(RaceShop.Purse.BuyEngine(id, stage));
        public static Task<string> BuyLook(string id, VehicleStyle to) => Real ? Do(() => _svc.Races.BuyStyle(RaceShop.Purse.ServerId(id), to.Save()), false) : Task.FromResult(RaceShop.Purse.BuyLook(id, to));
        public static Task<string> Sell(string id) => Real ? Do(() => _svc.Races.Sell(RaceShop.Purse.ServerId(id)), true) : Task.FromResult(RaceShop.Purse.Sell(id));

        static async Task<string> Do(Func<Task<Result<string>>> call, bool vehicles)
        {
            if (!Online) return "You are not signed in."; var r = await call(); await Load(_svc); if (vehicles && r.Ok) await _svc.RefreshVehicles();       // also after a refusal: something may have changed under us
            return r.Ok ? null : r.UserMessage;
        }

        // ------------------------------------------------------------------------------------------------------------------ races
        /// <summary>Tells the server that a race begins; the answer holds the number the finish needs. Null with test coins.</summary>
        public static Task<Result<RaceStartDto>> Start(RaceEvent e, string car) { var id = Real && Online ? RaceShop.Purse.ServerId(car) : null; return id == null ? null : _svc.Races.Start(e.Id, id); }

        /// <summary>A finished race: the server (or the test purse) says what it pays.</summary>
        public static async Task<RacePay> Finish(Task<Result<RaceStartDto>> begun, RaceEvent e, string car, int stage, float seconds, int place)
        {
            string cls = EngineClasses.Of(VehicleCatalog.Find(car).Class, EngineUpgrades.PowerHp(VehicleCatalog.Find(car), stage)).Id;
            if (begun == null) { if (Real) return new RacePay { Why = "This race was not counted: the server could not be reached." }; var p = e.Trial ? RaceShop.Purse.FinishTrial(cls, seconds, RaceShop.Today) : RaceShop.Purse.Finish(e, place, RaceShop.Today); RaceShop.Keep(); return p; }
            var s = await begun; if (!s.Ok) return new RacePay { Why = "This race was not counted. " + s.UserMessage }; Result<RaceFinishDto> r = default;
            for (int turn = 0; turn < 3; turn++) { r = await _svc.Races.Finish(s.Value.run_id, seconds, place); if (r.Ok || r.ErrorCode != "offline" && r.ErrorCode != "timeout" && r.ErrorCode != "server_error") break; await Wait.Seconds(1.5f * (turn + 1)); }      // a lost answer: the server counts a race once, so asking again is safe
            await Load(_svc); if (!r.Ok) return new RacePay { Why = r.ErrorCode == "race_finished" ? "Your race is counted." : "This race was not counted. " + r.UserMessage }; var f = r.Value; var pay = new RacePay { Prize = (int)f.prize, TakingPart = (int)f.taking_part, Record = f.record, Rank = f.rank, Best = f.record || f.before <= 0 ? (float)f.seconds : (float)f.before };
            pay.Why = pay.Prize > 0 ? "Prize " + RaceShop.N(pay.Prize) + (pay.TakingPart > 0 ? " + " + pay.TakingPart + " for taking part" : "") : pay.TakingPart > 0 ? "For taking part" + (f.had_today > 0 ? ". You have today's prize already" : "") : "The coins for today are earned. The prizes come back tomorrow."; return pay;
        }

        // ------------------------------------------------------------------------------------------------------------------ rankings
        /// <summary>The ranking of a class in a month. With test coins only this device's own best time is known, and only for the running month: nobody else is made up.</summary>
        public static async Task<(RaceBoardDto board, string error)> Board(string engineClass, string season)
        {
            if (Real) { var r = await _svc.Races.Board(engineClass, season); return r.Ok ? (r.Value, null) : (null, r.UserMessage); }
            var rows = new List<RaceBoardRow>(); float t = RaceShop.Purse.Best(engineClass); if (t > 0f && season == RaceSeasons.Id(DateTime.UtcNow)) rows.Add(new RaceBoardRow { rank = 1, display_name = "You", player_id = "", seconds = t });
            return (new RaceBoardDto { @class = engineClass, season = season, current = true, total = rows.Count, items = rows.ToArray(), me = rows.Count == 0 ? null : new RaceBoardMe { rank = 1, seconds = t } }, null);
        }
        public static bool IsMe(RaceBoardRow r) => r != null && (r.player_id == "" || _svc != null && r.player_id == _svc.Api.UserId);
    }
}
