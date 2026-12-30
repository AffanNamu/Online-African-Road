using System.Linq;
using System.Threading.Tasks;
using ARO.Backend;
using ARO.Multiplayer;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>"Race real players" of the race menu: finds a convoy that waits for a race and joins it, or opens one that others can find. From there everything is the convoy page as it is (ready, start, chat).</summary>
    public sealed partial class DashboardScreen
    {
        public async Task FindQuickRace(string race)
        {
            OpenMultiplayer(); var e = RaceEvents.Find(race); if (e == null || e.Trial) e = RaceEvents.All[1]; string place = RoomPlan.Places(RoomPlan.Race).First().RouteId;
            await LoadMine(true); if (this == null) return; if (_mpMine != null) { Toast("You are in a convoy already. Leave it to look for a quick race.", 6f); return; }
            Toast("Looking for drivers...", 20f); var list = await _svc.Convoys.ListOpen(50); if (this == null) return; if (!list.Ok) { Toast(list.UserMessage, 6f); return; }
            var open = list.Value.items ?? new OpenConvoy[0]; string id = QuickRace.Pick(open.Select(c => new QuickRace.Open { Id = c.id, Activity = c.activity, Place = c.place, Race = c.race, Phase = c.phase, Members = c.member_count, Capacity = c.capacity, Joinable = c.joinable, Password = c.has_password }), e.Id, place);
            if (id != null)
            {
                var c = open.First(x => x.id == id); await JoinConvoy(c); if (this == null || _mpMine == null) return; await SetReady(true); if (this == null) return;
                Toast("You are in " + c.leader + "'s " + (RaceEvents.Find(c.race)?.Name ?? "race") + " and ready. It starts when the leader starts it.", 8f); Debug.Log("[QuickRace] joined"); return;
            }
            bool made = false; await Guard(async () =>
            {
                var r = await _svc.Convoys.CreateLobby(new ConvoyService.NewConvoy { Name = QuickRace.Name(e, _svc.Profile != null ? _svc.Profile.display_name : null), Capacity = QuickRace.Players, Tags = new[] { "friendly" } }); if (this == null) return; if (!r.Ok) { Toast(r.UserMessage, 6f); return; }
                var p = await _svc.Convoys.SetPlan(RoomPlan.Race, place, null, e.Id); if (this == null) return; made = p.Ok; if (!p.Ok) Toast(p.UserMessage, 6f); _leftOnPurpose = false; _chat.Clear(); _chatLast = 0;
            });
            if (this == null) return; await LoadMine(); await LoadConvoys(true); if (made) Toast("Nobody was waiting, so you opened a " + e.Name + ". Others can join now. Start it when they are ready.", 9f); Debug.Log("[QuickRace] opened ok=" + made);
        }
    }
}
