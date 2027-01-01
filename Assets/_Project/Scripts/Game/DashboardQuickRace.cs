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
        string _quick, _quickRace; float _quickSince, _quickLook, _quickGo, _quickNext; bool _quickSaid, _quickDrove; int _quickTries;      // the convoy a quick race is in: it starts by itself, and brings its players onto the road by itself
        static QuickRace.Open[] Waiting(OpenConvoyList l) => (l.items ?? new OpenConvoy[0]).Select(c => new QuickRace.Open { Id = c.id, Activity = c.activity, Place = c.place, Race = c.race, Phase = c.phase, Members = c.member_count, Capacity = c.capacity, Joinable = c.joinable, Password = c.has_password }).ToArray();
        void QuickIn(string race) { _quick = _mpMine != null ? _mpMine.id : null; _quickRace = race; _quickSince = Time.unscaledTime; _quickLook = Time.unscaledTime + QuickRace.LookEvery(0f); _quickGo = -1f; _quickNext = 0f; _quickTries = 0; _quickSaid = _quickDrove = false; Refill("MpMain", BuildMpMain); }
        /// <summary>In the lobby of a quick race: what happens next, so that nobody wonders what to press.</summary>
        void BuildQuickNote(float X, float Y, float W, int rows)
        {
            var c = _mpMine; if (_quick == null || c == null || c.id != _quick || c.Driving || rows > 5) return; const float h = 96; float y = Y + 568; bool alone = c.member_count < 2;
            Ui.Outlined(_stage, "QuickNote", new Color(0.13f, 0.10f, 0.03f, 0.95f), new Color(Gold.r, Gold.g, Gold.b, 0.55f), X + 20, y, W - 40, h, 16, 1.4f); Ui.Icon(_stage, "ic_gauge", Gold, X + 44, y + 26, 44);
            Ui.Label(_stage, alone ? "Looking for another driver" : c.member_count + " drivers are in", "Bold", 24, White, X + 110, y + 16, 700, 32);
            Ui.Label(_stage, alone ? "The race starts by itself when somebody joins. You can invite a friend too." : "The race starts by itself when everybody is ready, and takes you to the start line.", "Regular", 17, Soft, X + 110, y + 52, 900, 26);
        }

        /// <summary>Called while the Multiplayer page is open. Alone: look again for others. With company: a short countdown, then the race. The leader can start sooner with the button, and everybody can leave, as in any convoy.</summary>
        void QuickTick(float now)
        {
            if (_quick == null || _mpBusy) return; var c = _mpMine; if (c == null || c.id != _quick || c.activity != RoomPlan.Race) { _quick = null; return; }
            bool inside = _svc.Session.State == SessionState.InSession && !_svc.Session.IsStreet;
            if (c.Driving)
            {   // the convoy drives a moment before its live session stands: the others come when there is something to join, and try again when that fails
                if (inside) { _quick = null; return; } _quickDrove = true; if (c.is_leader || !c.session_active || now < _quickNext) return;
                _quickNext = now + 15f; Debug.Log("[QuickRace] the race begins"); _act.ConvoyDrive(c); return;
            }
            if (!c.is_leader)
            {   // back in the lobby because the start did not work: still in, so ready again
                var me = c.members.FirstOrDefault(m => m.player_id == _svc.Profile.id); if (_quickDrove && me != null && !me.ready && now > _quickNext) { _quickDrove = false; _quickNext = now + 5f; _ = SetReady(true); } return;
            }
            if (now < _quickNext) return; int n = c.member_count;
            if (n < 2) { _quickGo = -1f; if (now > _quickLook) { _quickLook = now + QuickRace.LookEvery(now - _quickSince); _ = QuickLook(); } return; }
            if (!MpStartCheck().Allowed || !c.members.All(m => m.player_id == c.leader_id || m.ready)) { _quickGo = -1f; return; }
            float wait = QuickRace.StartsIn(n); if (_quickGo < 0f) { _quickGo = now + wait; _quickSaid = wait <= 5f; Toast(n + " drivers are ready. The race starts in " + (int)wait + " seconds, or when you press Start.", Mathf.Min(wait, 12f)); } else _quickGo = Mathf.Min(_quickGo, now + wait);
            if (!_quickSaid && now > _quickGo - 5f) { _quickSaid = true; Toast("The race starts in 5 seconds.", 5f); }
            if (now > _quickGo)
            {
                _quickGo = -1f; _quickSaid = false; _quickNext = now + 20f; Debug.Log("[QuickRace] starts with " + n); _act.ConvoyDrive(c);
                if (++_quickTries >= 3) { _quick = null; Refill("MpMain", BuildMpMain); }      // after three starts that did not work the leader decides, with the button
            }
        }
        async Task QuickLook()
        {
            string mine = _quick, race = _quickRace; var list = await _svc.Convoys.ListOpen(50); if (this == null || !list.Ok || _quick != mine || _mpBusy || _mpMine == null || _mpMine.member_count > 1) return;
            string id = QuickRace.Move(Waiting(list.Value), race, RoomPlan.Places(RoomPlan.Race).First().RouteId, mine); if (id == null) return;
            Debug.Log("[QuickRace] another race waits, moving there"); _quick = null; await LeaveConvoy(); if (this == null || _mpMine != null) return; await FindQuickRace(race);
        }

        public async Task FindQuickRace(string race)
        {
            OpenMultiplayer(); var e = RaceEvents.Find(race); if (e == null || e.Trial) e = RaceEvents.All[1]; string place = RoomPlan.Places(RoomPlan.Race).First().RouteId;
            await LoadMine(true); if (this == null) return; if (_mpMine != null) { Toast("You are in a convoy already. Leave it to look for a quick race.", 6f); return; }
            Toast("Looking for drivers...", 20f); var list = await _svc.Convoys.ListOpen(50); if (this == null) return; if (!list.Ok) { Toast(list.UserMessage, 6f); return; }
            var open = list.Value.items ?? new OpenConvoy[0]; string id = QuickRace.Pick(Waiting(list.Value), e.Id, place);
            if (id != null)
            {
                var c = open.First(x => x.id == id); await JoinConvoy(c); if (this == null || _mpMine == null) return; await SetReady(true); if (this == null) return; QuickIn(e.Id);
                Toast("You are in " + c.leader + "'s " + (RaceEvents.Find(c.race)?.Name ?? "race") + " and ready. Wait here: the race takes you to the start line.", 8f); Debug.Log("[QuickRace] joined"); return;
            }
            bool made = false; await Guard(async () =>
            {
                var r = await _svc.Convoys.CreateLobby(new ConvoyService.NewConvoy { Name = QuickRace.Name(e, _svc.Profile != null ? _svc.Profile.display_name : null), Capacity = QuickRace.Players, Tags = new[] { "friendly" } }); if (this == null) return; if (!r.Ok) { Toast(r.UserMessage, 6f); return; }
                var p = await _svc.Convoys.SetPlan(RoomPlan.Race, place, null, e.Id); if (this == null) return; made = p.Ok; if (!p.Ok) Toast(p.UserMessage, 6f); _leftOnPurpose = false; _chat.Clear(); _chatLast = 0;
            });
            if (this == null) return; await LoadMine(); await LoadConvoys(true); if (made) { QuickIn(e.Id); Toast("Nobody was waiting, so you opened a " + e.Name + ". It starts by itself when another driver joins.", 9f); } Debug.Log("[QuickRace] opened ok=" + made);
        }
    }
}
