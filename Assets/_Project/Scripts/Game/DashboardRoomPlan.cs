using System;
using System.Linq;
using System.Threading.Tasks;
using ARO.Backend;
using ARO.Jobs;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>Multiplayer page: what the players of a room do together. Only the leader chooses; the server checks and tells everybody (ARO.NetCore.RoomPlan, migration 20261224000001).</summary>
    public sealed partial class DashboardScreen
    {
        string _planTab = RoomPlan.Drive; int _planPage; JobDto[] _planJobs; string _planJobsErr;

        static bool PlanComplete(ConvoyInfo c) => c != null && RoomPlan.Complete(c.activity, c.place, c.HasJob ? c.job.id : null, c.race, c.route != null && c.route.Exists);
        static string PlanMissing(ConvoyInfo c) => RoomPlan.Supported(c.activity) ? RoomPlan.Missing(c.activity) : "Choose a route to start.";

        /// <summary>What the lobby shows: the kind, the big line, and up to two facts.</summary>
        static (string kind, string title, string a, string b) PlanText(ConvoyInfo c)
        {
            bool hasRoute = c.route != null && c.route.Exists; var place = string.IsNullOrEmpty(c.place) ? null : RoomPlan.World(c.activity, c.place);
            if (c.activity == RoomPlan.Job)
            {
                if (!c.HasJob) return ("CONVOY JOB", "No job chosen yet", null, null); var j = JobService.ToJobDto(c.job);
                return ("CONVOY JOB", j.cargo_type + ": " + j.origin.name + " to " + j.destination.name, $"{j.distance_km:0.#} km", Money.Format(j.reward) + " coins each");
            }
            if (c.activity == RoomPlan.Race) { var e = RaceEvents.Find(c.race); return ("CONVOY RACE", e != null ? e.Name : "No race chosen yet", place != null ? place.Name : null, null); }
            if (!string.IsNullOrEmpty(c.place)) return ("CONVOY DRIVE", place != null ? place.Name : "A place your game does not have yet", null, null);
            return (RoomPlan.Supported(c.activity) ? "CONVOY DRIVE" : "ROUTE", hasRoute ? c.route.from + " to " + c.route.to : "Nothing chosen yet", hasRoute && c.route.distance_km > 0 ? $"{c.route.distance_km:0.#} km" : null, hasRoute && c.route.est_minutes > 0 ? JobMath.FormatDuration(c.route.est_minutes) : null);
        }

        /// <summary>One line for the list of open convoys; null while the leader has not chosen, and from a server that only knows routes.</summary>
        static string PlanLine(OpenConvoy c)
        {
            if (!RoomPlan.Supported(c.activity) || string.IsNullOrEmpty(c.place)) return null;
            if (c.activity == RoomPlan.Job) return string.IsNullOrEmpty(c.cargo) ? null : "Job: " + c.cargo;
            var where = RoomPlan.World(c.activity, c.place); if (c.activity == RoomPlan.Race) { var e = RaceEvents.Find(c.race); return e != null ? "Race: " + e.Name : null; }
            return where != null ? "Drive: " + where.Name : null;
        }

        void OpenPlanDialog()
        {
            if (_mpMine == null || !_mpMine.is_leader) { Toast("Only the leader chooses what the convoy does."); return; }
            if (!RoomPlan.Supported(_mpMine.activity)) { OpenRouteDialog(); return; }                  // a server that only knows routes
            _planTab = _mpMine.activity; _planPage = 0; BuildPlanDialog(); if (_planTab == RoomPlan.Job) _ = LoadPlanJobs();
        }

        void BuildPlanDialog()
        {
            var c = _mpMine; if (c == null) return;
            const float x0 = 510, tall = 860, y0 = (1080 - tall) / 2f; var m = OpenModal("What does your convoy do?", 900, tall);
            var kinds = new (string key, string title, string note, string icon)[] { (RoomPlan.Drive, "Convoy drive", "Meet and drive where you like", "ic_road"), (RoomPlan.Job, "Convoy job", "One job, everybody is paid", "ic_box"), (RoomPlan.Race, "Convoy race", "Your cars against each other", "ic_gauge") };
            for (int i = 0; i < kinds.Length; i++)
            {
                var k = kinds[i]; bool on = _planTab == k.key; float x = x0 + 28 + i * 284, y = y0 + 80;
                Ui.Outlined(m, "PlanCard", on ? new Color(Gold.r * 0.2f, Gold.g * 0.2f, Gold.b * 0.2f, 1f) : CardFill, on ? Gold : new Color(1, 1, 1, 0.14f), x, y, 272, 92, 14, on ? 2.4f : 1.2f);
                Ui.Icon(m, k.icon, on ? Gold : White, x + 16, y + 28, 36); Ui.Label(m, k.title, "Bold", 21, on ? Gold : White, x + 66, y + 18, 200, 28); Ui.Label(m, k.note, "Regular", 14, Soft, x + 66, y + 50, 204, 20);
                Ui.Click(m, "Btn_Plan_" + k.key, x, y, 272, 92, () => { _planTab = k.key; BuildPlanDialog(); if (k.key == RoomPlan.Job) _ = LoadPlanJobs(); });
            }
            const float ly = 196; float vh = tall - ly - 60;
            if (_planTab == RoomPlan.Job) { PlanJobs(m, x0, y0 + ly, vh); return; }
            var rows = _planTab == RoomPlan.Race
                ? RaceEvents.All.Select(e => (title: e.Name, note: RoomPlan.Places(RoomPlan.Race).First().Name + ", two kilometres", place: RoomPlan.Places(RoomPlan.Race).First().RouteId, race: e.Id)).ToArray()
                : RoomPlan.Places(RoomPlan.Drive).Select(r => (title: r.Name, note: r.Note, place: r.RouteId, race: (string)null)).ToArray();
            // every place has to fit into the window: two beside each other when there are many cities, and pages when there are more than sixteen
            const int down = 8; int cols = rows.Length > down ? 2 : 1, per = down * cols, pages = Mathf.Max(1, (rows.Length + per - 1) / per); if (_planPage >= pages) _planPage = 0; float w = cols == 2 ? 418 : 844;
            for (int i = 0; i < per && _planPage * per + i < rows.Length; i++)
            {
                var r = rows[_planPage * per + i]; bool now = c.activity == _planTab && c.place == r.place && (r.race == null || c.race == r.race); float x = x0 + 28 + i % cols * (w + 8), y = y0 + ly + i / cols * 74;
                Ui.Outlined(m, "PlanRow", CardFill, now ? Gold : new Color(1, 1, 1, 0.1f), x, y, w, 66, 12, now ? 2.2f : 1.2f);
                Ui.Label(m, r.title, "Bold", 20, White, x + 20, y + 9, w - 70, 26); var n = Ui.Label(m, r.note, "Regular", 15, Soft, x + 20, y + 37, w - (now ? 70 : 40), 20); n.horizontalOverflow = HorizontalWrapMode.Wrap; n.verticalOverflow = VerticalWrapMode.Truncate;
                if (now) Ui.Icon(m, "ic_check_circle", Brand.Good, x + w - 44, y + 19, 28);
                Ui.Click(m, "Btn_PlanPick_" + SafeName(r.race ?? r.place), x, y, w, 66, () => _ = ChoosePlan(_planTab, r.place, null, r.race));
            }
            if (pages > 1) { Ui.Label(m, "More places", "Bold", 19, Gold, x0 + 28, y0 + tall - 60, 844, 50, TextAnchor.MiddleCenter); Ui.Click(m, "Btn_PlanMore", x0 + 28, y0 + tall - 60, 844, 50, () => { _planPage++; BuildPlanDialog(); }); }
        }

        void PlanJobs(Transform m, float x0, float y, float h)
        {
            if (_planJobs == null) { Ui.Label(m, _planJobsErr ?? "Loading jobs...", "Regular", 19, _planJobsErr != null ? Brand.Bad : Muted, x0 + 28, y + 10, 800, 26); return; }
            var jobs = _planJobs.Where(j => j.eligible).ToArray();
            if (jobs.Length == 0) { Ui.Label(m, "There is no job you can take right now.", "SemiBold", 19, White, x0 + 28, y + 10, 800, 26); Ui.Label(m, "Finish the job you are on, or look again in a little while.", "Regular", 16, Soft, x0 + 28, y + 40, 800, 24); return; }
            Ui.Label(m, "Every driver takes the same job with their own truck, and each one is paid.", "Regular", 16, Soft, x0 + 28, y, 840, 22);
            for (int i = 0; i < Mathf.Min(jobs.Length, (int)((h - 28) / 70f)); i++)
            {
                var j = jobs[i]; bool now = _mpMine.HasJob && _mpMine.job.id == j.id; float ry = y + 30 + i * 70;
                Ui.Outlined(m, "PlanRow", CardFill, now ? Gold : new Color(1, 1, 1, 0.1f), x0 + 28, ry, 844, 62, 12, now ? 2.2f : 1.2f);
                Ui.Label(m, j.cargo_type, "Bold", 19, White, x0 + 48, ry + 8, 380, 26); Ui.Label(m, j.origin.name + " to " + j.destination.name, "Regular", 15, Soft, x0 + 48, ry + 35, 560, 20);
                Ui.Label(m, $"{j.distance_km:0.#} km", "SemiBold", 17, White, x0 + 600, ry + 20, 100, 24); Ui.Label(m, Money.Format(j.reward) + " coins", "Bold", 18, Gold, x0 + 706, ry + 19, 150, 26, TextAnchor.UpperRight);
                Ui.Click(m, "Btn_PlanJob_" + SafeName(j.code), x0 + 28, ry, 844, 62, () => _ = ChoosePlan(RoomPlan.Job, RoomPlan.Places(RoomPlan.Job).First().RouteId, j.id, null));
            }
        }

        async Task LoadPlanJobs()
        {
            _planJobs = null; _planJobsErr = null; var r = await _svc.Jobs.LoadBoard(30); if (this == null) return;
            if (r.Ok) _planJobs = r.Value; else _planJobsErr = r.UserMessage; Debug.Log($"[Multiplayer] plan jobs ok={r.Ok} open={(r.Ok ? r.Value.Count(j => j.eligible) : 0)}");
            if (_modal != null && _planTab == RoomPlan.Job) BuildPlanDialog();
        }

        async Task ChoosePlan(string activity, string place, string job, string race) => await Guard(async () =>
        {
            var r = await _svc.Convoys.SetPlan(activity, place, job, race);
            if (this == null) return;
            Debug.Log($"[Multiplayer] plan={activity} place={place} race={race ?? "-"} job={(job != null ? "chosen" : "-")} ok={r.Ok}" + (r.Ok ? "" : " error=" + r.ErrorCode));
            if (!r.Ok) { Toast(r.UserMessage, 5f); if (activity == RoomPlan.Job) _ = LoadPlanJobs(); return; }
            CloseModal(); await LoadMine();
        });
    }
}
