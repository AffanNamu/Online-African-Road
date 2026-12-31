using System.Linq;
using System.Threading.Tasks;
using ARO.Backend;
using ARO.Multiplayer;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// A convoy drives from city to city (docs/MULTIPLAYER.md, "A convoy goes on to the next city"). The leader drives out by a road; the others hear it and come along; in the next map everybody comes in by the same road, in a row.
    /// The server sees what it already knows: the drive ends, the leader chooses the next place, everybody is ready, the drive starts there. Nothing of it needs a change of the database.
    /// </summary>
    public partial class GameFlow
    {
        /// <summary>The roads out of this map; null where there are none.</summary>
        public GateKeeper Gates { get; set; }
        static bool _journey;                                              // like _roomAfterLoad it survives the world reload: the convoy comes in by road and goes on by itself
        const float TogetherS = 150f;                                      // so long everybody may take to load the next map

        /// <summary>Why the player cannot drive out of this map now, or null. A convoy that just drives may go on, led by its leader.</summary>
        public string CannotLeaveByRoad()
        {
            if (SmokeMode.Drive || _svc.Convoys.CurrentConvoyId == null) return CannotTravel(); if (!_svc.Api.RememberSession || _drive.Job != null && !(_drive.Desk is ContractDesk) || _bus.Active) return CannotTravel();
            var c = _svc.Convoys.Mine.Value != null ? _svc.Convoys.Mine.Value.convoy : null; if (c == null || !c.Driving || c.activity != RoomPlan.Drive || _svc.Session.IsStreet && !StreetOnline.ConvoyDrivesOn || _svc.Session.State != SessionState.InSession) return CannotTravel();
            return c.is_leader ? null : StreetOnline.ConvoyDrivesOn ? "Your convoy's leader is away. Leave the convoy to drive out alone." : "Your convoy's leader drives out first.";
        }

        /// <summary>The leader has driven out: the server gets the next place, the others are told, and the world changes.</summary>
        async void LeadConvoy(Gate gate)
        {
            string id = _svc.Convoys.CurrentConvoyId, to = gate.There.route; GateKeeper.TravelCover.Hold("The convoy goes on together"); Debug.Log($"[Journey] the leader goes on to {to}");
            var end = await _svc.Convoys.EndDriving(); var plan = end.Ok ? await _svc.Convoys.SetPlan(RoomPlan.Drive, to, null, null) : end;
            if (!plan.Ok) { Debug.Log("[Journey] not possible: " + plan.ErrorCode); Toast(plan.UserMessage, 7f, NoticeLevel.Bad); _drive.Say(plan.UserMessage, 7f, Severity.Warning); if (Gates != null) Gates.Stay(); return; }
            var me = NetworkVehicle.Mine; if (me != null) me.TellJourney(gate.Link.id); float t = Time.unscaledTime; while (Time.unscaledTime - t < 2.5f) await Task.Yield();      // the news has to leave before the session does
            _journey = true; await ReloadWorld(DriveRegions.Get(to), id);
        }

        /// <summary>A member comes along: the server says that this is the convoy's next place, then the car goes through the same gate.</summary>
        public async void FollowConvoy(Gate gate, string id)
        {
            var r = await _svc.Convoys.LoadMine(); var c = r.Ok ? r.Value.convoy : null; if (c == null || c.id != id || c.place != gate.There.route) { Debug.Log("[Journey] the convoy does not go there"); return; }
            var no = !_svc.Api.RememberSession || _drive.Job != null || _bus.Active ? CannotTravelAlone() : null; if (no != null) { _drive.Say(no, 7f, Severity.Warning); StayBehind(); return; }
            GateKeeper.Pass(gate, _drive); GateKeeper.TravelCover.Hold("The convoy goes on together"); Debug.Log($"[Journey] coming along to {gate.There.route}"); await Task.Yield(); await Task.Yield(); _journey = true; await ReloadWorld(DriveRegions.Get(gate.There.route), id);
        }
        string CannotTravelAlone() => _drive.Job != null || _bus.Active ? "You have a job of your own here, so the convoy goes on without you." : "Turn on \"remember me\" to travel with a convoy: the world reloads and signs you back in.";

        /// <summary>The player stays in this city: they leave the convoy and drive on among the players of this street.</summary>
        public async void StayBehind() { await _svc.Convoys.Leave(); Debug.Log("[Journey] stays behind"); _drive.Say("You stay here. The convoy goes on without you.", 6f); }

        /// <summary>In the next map: members say they are ready; the leader waits for them and starts; everybody joins the new live session.</summary>
        async Task GoOnTogether(ConvoyInfo c)
        {
            float t0 = Time.unscaledTime; string id = c.id, here = DriveRegionStore.Current.RouteId; bool asked = false; Debug.Log($"[Journey] in {here} as {(c.is_leader ? "leader" : "member")}");
            while (Time.unscaledTime - t0 < TogetherS)
            {
                var r = await _svc.Convoys.LoadMine(); if (this == null) return; var now = r.Ok ? r.Value.convoy : null;
                if (r.Ok && (now == null || !now.Exists || now.id != id)) { End("The convoy is not there any more."); return; }
                if (now != null && now.place != here) { End("The convoy has gone somewhere else."); return; }
                if (now != null && now.is_leader)
                {
                    var late = now.members.Where(m => !m.is_leader && (!m.ready || !m.connected)).Select(m => m.display_name).ToArray();
                    if (now.Driving || late.Length == 0 && _svc.Presence.Connected) { await Start(now); if (this == null || _svc.Session.State == SessionState.InSession) return; }
                    else GateKeeper.TravelCover.Hold(late.Length == 0 ? "One moment" : "Waiting for " + (late.Length > 2 ? late.Length + " drivers" : string.Join(" and ", late)));
                }
                else if (now != null)
                {
                    if (!now.Driving) { GateKeeper.TravelCover.Hold("Waiting for the leader"); var mine = now.members.FirstOrDefault(m => _svc.Profile != null && m.player_id == _svc.Profile.id); if (mine != null && !mine.ready) { var ok = await _svc.Convoys.SetReady(true); if (!asked) Debug.Log($"[Journey] ready={ok.Ok} {ok.ErrorCode}"); asked = true; } }
                    else if (await _svc.Convoys.HasLiveSession(id)) { await Start(now); if (this == null || _svc.Session.State == SessionState.InSession) return; }
                }
                float t = Time.unscaledTime; while (Time.unscaledTime - t < 3f) { await Task.Yield(); if (this == null) return; }
            }
            End("Not everybody has come along yet. Start again from here when all are ready.");

            async Task Start(ConvoyInfo info) { Debug.Log($"[Journey] together again after {Time.unscaledTime - t0:0} s"); GateKeeper.TravelCover.Release(); await ConvoyDriveFlow(info); }
            void End(string why) { Debug.Log("[Journey] ends: " + why); GateKeeper.TravelCover.Release(); GateKeeper.TravelCover.Hide(); Show(Screen.Convoy); Toast(why, 8f, NoticeLevel.Bad); }
        }
    }
}
