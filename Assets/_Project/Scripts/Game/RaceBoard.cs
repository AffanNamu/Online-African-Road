using System;
using System.Linq;
using ARO.Backend;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>The ranking of the time trials: one for each class of engine, a new season every month. The rows come from RaceBank (the server, or this device's own times when the server has no rankings yet).</summary>
    public sealed class RaceBoard : MonoBehaviour
    {
        static readonly Color Back = new Color(0.031f, 0.032f, 0.038f, 1f), Tile = new Color(0.078f, 0.082f, 0.098f, 1f), Raised = new Color(0.125f, 0.130f, 0.152f, 1f), Line = new Color(1f, 1f, 1f, 0.10f), White = new Color(0.96f, 0.96f, 0.97f, 1f), Mine = new Color(0.17f, 0.135f, 0.05f, 1f);
        RaceSession _race; GameObject _root; RectTransform _stage, _page; string _class = "city", _season, _error; RaceBoardDto _board; bool _loading; int _ask;
        public bool IsOpen => _root != null && _root.activeSelf;

        public void Init(RaceSession race)
        {
            _race = race; var c = UIKit.CreateCanvas("RaceBoard", 9); _root = c.gameObject; transform.SetParent(_root.transform, false); var back = new GameObject("Back", typeof(RectTransform), typeof(Image)); back.transform.SetParent(_root.transform, false);
            var rt = (RectTransform)back.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; back.GetComponent<Image>().color = Back;
            var go = new GameObject("Stage", typeof(RectTransform), typeof(StageFitter)); go.transform.SetParent(_root.transform, false); _stage = (RectTransform)go.transform; _stage.anchorMin = _stage.anchorMax = _stage.pivot = new Vector2(0.5f, 0.5f); _stage.sizeDelta = new Vector2(1920f, 1080f); _root.SetActive(false);
        }

        public void Open(string engineClass) { _class = engineClass ?? _class; _season = RaceSeasons.Id(DateTime.UtcNow); _root.SetActive(true); Ask(); Debug.Log("[Board] open class=" + _class); }
        public void Close() { if (_root != null) _root.SetActive(false); }

        async void Ask()
        {
            int turn = ++_ask; _loading = true; _error = null; _board = null; Draw(); (RaceBoardDto board, string error) r;
            try { r = await RaceBank.Board(_class, _season); } catch (Exception e) { Debug.LogException(e); r = (null, "The ranking could not be loaded."); }
            if (this == null || turn != _ask) return; _loading = false; _board = r.board; _error = r.error; if (IsOpen) Draw();
        }

        void Draw()
        {
            if (_page != null) Destroy(_page.gameObject); _page = Ui.Box(_stage, "Page", 0, 0, 1920, 1080); var p = _page; string now = RaceSeasons.Id(DateTime.UtcNow), before = RaceSeasons.Before(now); bool running = _season == now;
            Ui.Label(p, "Rankings", "ExtraBold", 42, White, 48, 38, 420, 56, TextAnchor.MiddleLeft); Ui.Label(p, "Time trials, two kilometres", "Regular", 22, Brand.Muted, 290, 42, 500, 52, TextAnchor.MiddleLeft);
            Tab(p, "This month", 1240, 150, running, () => { _season = now; Ask(); }); Tab(p, "Last month", 1396, 150, !running, () => { _season = before; Ask(); }); Btn(p, "Close", "Back to the race", 1640, 34, 232, 64, Raised, White, 19, () => _race.CloseBoard());

            var classes = EngineClasses.All.Where(c => !c.Heavy).ToList(); for (int i = 0; i < classes.Count; i++)
            {   // the five classes: which engines meet in each
                var c = classes[i]; bool on = c.Id == _class; string range = i + 1 == classes.Count ? c.FromHp + " hp and more" : c.FromHp == 0 ? "under " + classes[i + 1].FromHp + " hp" : c.FromHp + " to " + (classes[i + 1].FromHp - 10) + " hp"; float w = 353f, x = 48 + i * (w + 14.75f);
                var t = Ui.Outlined(p, "Class_" + c.Id, on ? Mine : Tile, on ? Brand.Gold : Line, x, 130, w, 92, 20, on ? 2.5f : 1.5f).transform; Ui.Rounded(t, "Mark", new Color(c.R, c.G, c.B, 1f), 22, 24, 8, 44, 4); Ui.Label(t, c.Name, "ExtraBold", 26, White, 48, 12, 280, 38, TextAnchor.MiddleLeft); Ui.Label(t, range, "SemiBold", 17, Brand.Muted, 48, 50, 280, 28, TextAnchor.MiddleLeft); var id = c.Id; Ui.Click(t, "Pick_" + id, 0, 0, w, 92, () => { _class = id; Ask(); });
            }

            var list = Ui.Outlined(p, "List", Tile, Line, 48, 246, 1210, 778, 24).transform; Ui.Label(list, RaceBank.ClassName(_class) + " class, " + RaceSeasons.Name(_season), "ExtraBold", 28, White, 32, 18, 700, 44, TextAnchor.MiddleLeft);
            if (_board != null && RaceBank.Real) Ui.Label(list, _board.total == 1 ? "1 driver" : RaceShop.N(_board.total) + " drivers", "SemiBold", 18, Brand.Muted, 760, 18, 418, 44, TextAnchor.MiddleRight);
            string say = _loading ? "Loading the ranking..." : _error ?? (_board == null || _board.items == null || _board.items.Length == 0 ? running ? "No time in this class yet. Be the first." : "Nobody drove a time in this class." : null);
            if (say != null) { Ui.Label(list, say, "SemiBold", 24, Brand.Muted, 0, 330, 1210, 44, TextAnchor.MiddleCenter); if (_error != null) Btn(list, "Again", "Try again", 505, 392, 200, 60, Raised, White, 20, Ask); }
            else for (int i = 0; i < _board.items.Length && i < 10; i++) Row(list, _board.items[i].rank, _board.items[i].display_name, RaceBank.IsMe(_board.items[i]), _board.items[i].definition_id, _board.items[i].hp, _board.items[i].seconds, 76 + i * 68);

            // the side: my own place, what the month pays, and the way in
            var me = _board != null && _board.me != null && _board.me.rank > 0 ? _board.me : null; var mine = Ui.Outlined(p, "Me", me != null ? Mine : Tile, me != null ? Brand.Gold : Line, 1282, 246, 590, 216, 24).transform; Ui.Label(mine, "Your best time", "Bold", 20, Brand.Muted, 32, 20, 300, 32, TextAnchor.MiddleLeft);
            Ui.Label(mine, me != null ? RaceSim.TimeText((float)me.seconds) : "None yet", "ExtraBold", me != null ? 58 : 38, me != null ? Brand.Gold : White, 32, 60, 340, 76, TextAnchor.MiddleLeft); if (me != null && RaceBank.Real) { Ui.Label(mine, RaceSim.PlaceText(me.rank), "ExtraBold", 46, White, 340, 66, 218, 66, TextAnchor.MiddleRight); }
            Ui.Label(mine, me == null ? "One run in this class puts you on the list" : !RaceBank.Real ? "On this device" : _board.total > 1 ? "of " + RaceShop.N(_board.total) + " drivers in this class" : "The first driver in this class", "Regular", 18, Brand.Muted, 32, 152, 526, 30, TextAnchor.MiddleLeft);

            var pays = Ui.Outlined(p, "Pays", Tile, Line, 1282, 484, 590, 366, 24).transform; Ui.Label(pays, "The month pays", "ExtraBold", 26, White, 32, 18, 300, 42, TextAnchor.MiddleLeft); Ui.Label(pays, running ? RaceSeasons.Left(DateTime.UtcNow) : "over", "SemiBold", 18, Brand.Gold, 340, 18, 218, 42, TextAnchor.MiddleRight);
            string[] who = { "1st", "2nd", "3rd", "4th to 10th" }; for (int i = 0; i < 4; i++) { var row = Ui.Rounded(pays, "Prize", Raised, 32, 74 + i * 56, 526, 48, 12).transform; Ui.Icon(row, "ic_trophy", i == 0 ? Brand.Gold : Brand.Muted, 16, 12, 24); Ui.Label(row, who[i], "Bold", 20, White, 56, 0, 260, 48, TextAnchor.MiddleLeft); Ui.Label(row, RaceShop.N(RaceSeasons.Prize(i + 1)) + " coins", "Bold", 20, White, 250, 0, 258, 48, TextAnchor.MiddleRight); }
            Ui.Label(pays, RaceBank.Real ? "In every class with at least " + RaceSeasons.MinRacers + " drivers" : "Starts when the rankings between players open", "Regular", 17, Brand.Muted, 32, 310, 526, 32, TextAnchor.MiddleLeft);
            Btn(p, "Trial", "Drive a time trial", 1282, 872, 590, 90, Brand.Gold, Brand.Ink, 30, () => _race.OpenTrial());
            Ui.Label(p, RaceBank.Real ? "Every car can win in its own class." : "Test game: these are your own times on this device.", "SemiBold", 18, Brand.Muted, 1282, 976, 590, 40, TextAnchor.MiddleCenter);
        }

        static void Row(Transform p, int rank, string name, bool mine, string car, int hp, double seconds, float y)
        {
            var row = Ui.Rounded(p, "Row_" + rank, mine ? Mine : rank % 2 == 1 ? Raised : Color.clear, 24, y, 1162, 62, 14).transform; Ui.Label(row, rank.ToString(), "ExtraBold", 26, rank <= 3 ? Brand.Gold : White, 18, 0, 70, 62, TextAnchor.MiddleCenter); Ui.Label(row, mine ? "You" : string.IsNullOrEmpty(name) ? "A player" : name, "Bold", 24, mine ? Brand.Gold : White, 112, 0, 380, 62, TextAnchor.MiddleLeft);
            if (!string.IsNullOrEmpty(car)) { Ui.Label(row, RaceMenu.CarName(car), "Regular", 20, Brand.Muted, 500, 0, 270, 62, TextAnchor.MiddleLeft); Ui.Label(row, hp + " hp", "SemiBold", 20, White, 780, 0, 150, 62, TextAnchor.MiddleRight); } Ui.Label(row, RaceSim.TimeText((float)seconds), "ExtraBold", 26, White, 950, 0, 186, 62, TextAnchor.MiddleRight);
        }
        static void Tab(Transform p, string s, float x, float w, bool on, Action act) { Ui.Rounded(p, "Tab_" + s, on ? Raised : Color.clear, x, 38, w, 56, 28); Ui.Label(p, s, "Bold", 20, on ? Brand.Gold : Brand.Muted, x, 38, w, 56, TextAnchor.MiddleCenter); Ui.Click(p, "Go_" + s, x, 38, w, 56, act); }
        static void Btn(Transform p, string name, string s, float x, float y, float w, float h, Color back, Color ink, int size, Action act) { var b = Ui.Rounded(p, "Btn_" + name, back, x, y, w, h, Mathf.Min(18f, h / 2f)); Ui.Label(b.transform, s, "Bold", size, ink, 0, 0, w, h, TextAnchor.MiddleCenter); Ui.Click(b.transform, "Click_" + name, 0, 0, w, h, act); }
    }
}
