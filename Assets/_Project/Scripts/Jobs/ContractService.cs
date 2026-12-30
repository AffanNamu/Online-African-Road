using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using ARO.Backend;
using ARO.Core;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Jobs
{
    /// <summary>Who starts, follows and closes the job a player drives: the job board (JobService), or the contracts between cities (Game/ContractDesk).</summary>
    public interface IJobDesk
    {
        /// <summary>False while the load has to go on to another map: then the end of the drive here is a road, not a place to unload.</summary>
        bool AtGoal { get; }
        Task<Result<string>> Start(string assignmentId, Vector3 pos); Task<Result<TelemetryResult>> SubmitTelemetry(string assignmentId, Vector3 pos); Task<Result<string>> Abandon(string assignmentId); Task<Result<CompleteJobResult>> Complete(string assignmentId, float damagePct);
        /// <summary>What to tell the driver when the load is handed over, or null for the ordinary words.</summary>
        string Done(CompleteJobResult r);
    }

    /// <summary>
    /// The server's side of the contracts (supabase/migrations/20261229000001_intercity_contracts.sql). Thin: the server makes the offers, checks every map the truck drives through with its own clock, and pays.
    /// A server that does not have these functions yet answers with an error, and the game then shows no contracts.
    /// </summary>
    public class ContractService
    {
        readonly SupabaseClient _api; public ContractService(SupabaseClient api) { _api = api; }

        [Serializable] class BoardReply { public CargoContract[] items; }
        public async Task<Result<List<CargoContract>>> Board(string route) { var r = await _api.Call<BoardReply>("contract_board", JsonArgs.Obj(("p_route", route))); return r.Ok ? Result<List<CargoContract>>.Success(new List<CargoContract>(r.Value.items ?? new CargoContract[0])) : Result<List<CargoContract>>.Fail(r.ErrorCode, r.UserMessage); }
        public async Task<Result<string>> Accept(string contract, string vehicle) { var r = await _api.Rpc("accept_contract", JsonArgs.Obj(("p_contract", contract), ("p_vehicle", vehicle))); return r.Ok ? Result<string>.Success(r.Value.Trim('"')) : r; }

        static string At(string id, string route, Vector3 p) => "{\"p_run\":\"" + id + "\"" + (route != null ? ",\"p_route\":\"" + route + "\"" : "") + ",\"p_x\":" + p.x.ToString("F2", CultureInfo.InvariantCulture) + ",\"p_z\":" + p.z.ToString("F2", CultureInfo.InvariantCulture) + "}";
        public Task<Result<string>> Start(string run, Vector3 pos) => _api.Rpc("start_contract", At(run, null, pos));
        public Task<Result<string>> EnterMap(string run, string route, Vector3 pos) => _api.Rpc("contract_enter_map", At(run, route, pos));
        public async Task<Result<TelemetryResult>> Telemetry(string run, string route, Vector3 pos) { var r = await _api.Rpc("contract_telemetry", At(run, route, pos)); return r.Ok ? Result<TelemetryResult>.Success(JsonUtility.FromJson<TelemetryResult>(r.Value)) : Result<TelemetryResult>.Fail(r.ErrorCode, r.UserMessage); }
        public Task<Result<string>> Abandon(string run) => _api.Rpc("abandon_contract", JsonArgs.Obj(("p_run", run)));
        public async Task<Result<CompleteJobResult>> Complete(string run, float damage) { var r = await _api.Rpc("complete_contract", "{\"p_run\":\"" + run + "\",\"p_damage_pct\":" + damage.ToString("F2", CultureInfo.InvariantCulture) + "}"); return r.Ok ? Result<CompleteJobResult>.Success(JsonUtility.FromJson<CompleteJobResult>(r.Value)) : Result<CompleteJobResult>.Fail(r.ErrorCode, r.UserMessage); }
    }
}
