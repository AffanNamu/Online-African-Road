using ARO.NetCore;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>What the car's screen shows while driving (docs/CAR_SCREEN.md), 640 x 400: the map, the next turn, the time and the way left, the song. Few things, large enough to read on a phone. One lies on the tablet in the cabin, one in the corner of the outside views.</summary>
    public sealed class CarGlance
    {
        public const float W = 640f, H = 400f;
        static readonly Color Dark = new Color(0.035f, 0.043f, 0.059f, 0.93f), Mild = new Color(0.72f, 0.76f, 0.83f);
        public readonly MapFace Map; readonly GameObject _turn, _then, _ask, _fuel, _song; readonly Image _turnSign, _thenSign, _note; readonly RectTransform _turnBox, _songBox; readonly Text _far, _road, _clock, _time, _left, _fuelText, _title, _askText;

        /// <summary>`lift`: how far the lower line stands above the edge; more in the cabin, where the dashboard may hide the edge of the tablet.</summary>
        public CarGlance(Transform p, bool names, float lift = 0f)
        {
            Map = new MapFace(p, 0, 0, W, H, 0.92f, names);
            Ui.Gradient(p, "Under", new Color(0.02f, 0.027f, 0.039f, 0f), new Color(0.02f, 0.027f, 0.039f, 0.97f), false, 0, H - 136 - lift, W, 60); Ui.Flat(p, "Under2", new Color(0.02f, 0.027f, 0.039f, 0.97f), 0, H - 76 - lift, W, 76 + lift); Ui.Gradient(p, "Over", new Color(0.02f, 0.027f, 0.039f, 0.62f), new Color(0.02f, 0.027f, 0.039f, 0f), false, 0, 0, W, 84);
            var c = Ui.Rounded(p, "Turn", Brand.Gold, 14, 14, 320, 116, 24); _turn = c.gameObject; _turnBox = c.rectTransform; var t = c.transform; _turnSign = Sign(t, 16, 18, 80); _far = Ui.Label(t, "", "ExtraBold", 54, Brand.Ink, 106, 8, 200, 62, TextAnchor.MiddleLeft); _road = Ui.Label(t, "", "Bold", 27, Brand.Ink, 108, 68, 206, 36, TextAnchor.MiddleLeft);
            var h = Ui.Rounded(p, "Then", Dark, 14, 138, 116, 56, 20); _then = h.gameObject; Ui.Label(h.transform, "then", "SemiBold", 23, Mild, 14, 0, 60, 56, TextAnchor.MiddleLeft); _thenSign = Sign(h.transform, 74, 11, 34); _thenSign.color = Color.white;
            var a = Ui.Rounded(p, "Ask", Dark, 14, 14, 250, 84, 24); _ask = a.gameObject; var pin = Sign(a.transform, 16, 18, 48); pin.sprite = CarIcons.Get("pin"); pin.color = Brand.Gold; _askText = Ui.Label(a.transform, "Where to?", "Bold", 31, Color.white, 76, 0, 170, 84, TextAnchor.MiddleLeft);
            _clock = Ui.Label(p, "", "Bold", 31, Color.white, W - 218, 14, 200, 40, TextAnchor.MiddleRight); var f = Ui.Rounded(p, "Fuel", new Color(0.36f, 0.09f, 0.08f, 0.95f), W - 128, 60, 112, 46, 20); _fuel = f.gameObject; Ui.Icon(f.transform, "ic_fuel", Color.white, 12, 9, 28); _fuelText = Ui.Label(f.transform, "", "Bold", 25, Color.white, 44, 0, 64, 46, TextAnchor.MiddleLeft);
            _time = Ui.Label(p, "", "ExtraBold", 48, Brand.Gold, 20, H - 68 - lift, 260, 58, TextAnchor.MiddleLeft); _left = Ui.Label(p, "", "Bold", 30, Color.white, 20, H - 63 - lift, 200, 58, TextAnchor.MiddleLeft);
            var s = Ui.Rounded(p, "Song", Dark, W - 252, H - 66 - lift, 238, 54, 27); _song = s.gameObject; _songBox = s.rectTransform; _note = Ui.Icon(s.transform, "ic_music", Brand.Gold, 14, 12, 30); _title = Ui.Label(s.transform, "", "SemiBold", 23, Color.white, 54, 0, 176, 54, TextAnchor.MiddleLeft);
        }

        static Image Sign(Transform p, float x, float y, float size) { var go = new GameObject("Sign", typeof(RectTransform), typeof(Image)); Ui.Place(go, p, Ui.Anchor.TopLeft, x, y, size, size); var i = go.GetComponent<Image>(); i.color = Brand.Ink; i.raycastTarget = false; return i; }
        static void On(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }
        static void Say(Text t, string s) { if (t.text != s) t.text = s; }

        /// <summary>Cuts a text to the room it has, with dots at the end.</summary>
        public static void Fit(Text t, string s, float room)
        {
            if (s == null) s = ""; if (t.name == s) return; t.name = s; t.text = s; if (s.Length < 4 || t.preferredWidth <= room) return; int lo = 1, hi = s.Length - 1; while (lo < hi) { int m = (lo + hi + 1) / 2; t.text = s.Substring(0, m).TrimEnd() + "\u2026"; if (t.preferredWidth <= room) lo = m; else hi = m - 1; }
            t.text = s.Substring(0, lo).TrimEnd() + "\u2026";
        }

        /// <summary>The words, a few times a second.</summary>
        public void Tell(CarNav nav, float hour, float fuel, CarMusic music)
        {
            Say(_clock, CarScreen.Clock(hour)); On(_fuel, fuel < 0.12f); if (_fuel.activeSelf) Say(_fuelText, Mathf.CeilToInt(fuel * 100f) + "%");
            var race = RaceSession.Now != null ? RaceSession.Now.Map : null; bool way = nav.Plan != null, turn = race != null || way; On(_turn, turn); On(_ask, !turn); if (!turn) { Say(_askText, nav.NoWay ? "No road there" : nav.Going ? "Finding it\u2026" : "Where to?"); }
            bool then = false;
            if (race != null) { _turnSign.sprite = CarIcons.Get("straight"); Say(_far, NavWords.Metres(race.ToGoM)); Fit(_road, "to the finish", 236); Wide(Mathf.Max(272f, 108f + Mathf.Max(_far.preferredWidth, _road.preferredWidth) + 22f)); int at = 1; for (int i = 0; i < race.Racers.Count; i++) if (race.Racers[i].IsPlayer) at = i + 1; bool alone = race.Racers.Count < 2; Say(_time, alone ? "" : NavWords.Ordinal(at)); Say(_left, alone ? "Time trial" : "of " + race.Racers.Count); Beside(); }
            else if (way)
            {
                var n = nav.Guide.Next(out float m); _turnSign.sprite = CarIcons.Of(n); bool there = nav.Guide.Arrived; Say(_far, there ? "Here" : n.Turn == NavTurn.UTurn ? "Turn" : NavWords.Metres(m)); string road = there ? nav.Goal : n.Turn == NavTurn.UTurn ? "round here" : n.Turn == NavTurn.Arrive ? nav.Goal : n.Turn == NavTurn.Roundabout ? NavWords.Ordinal(n.Exit) + " exit" : string.IsNullOrEmpty(n.Road) ? NavWords.Of(n) : n.Road; Fit(_road, road, 236); Wide(Mathf.Max(272f, 108f + Mathf.Max(_far.preferredWidth, _road.preferredWidth) + 22f));
                then = nav.Guide.Then(n, out var after) && !there; if (then) { _thenSign.sprite = CarIcons.Of(after); }
                Say(_time, TripFormat.Eta(nav.Guide.Seconds)); Say(_left, NavWords.Metres(nav.Guide.Left)); Beside();
            }
            else { Say(_time, ""); Say(_left, ""); }
            On(_then, then); bool song = music != null && music.Has; On(_song, song); if (song) { Fit(_title, music.Title, turn ? 150f : 330f); float w = 54f + _title.preferredWidth + 20f; _songBox.sizeDelta = new Vector2(w, 54f); _songBox.anchoredPosition = new Vector2(W - 14f - w, _songBox.anchoredPosition.y); _note.color = music.Playing ? Brand.Gold : Mild; }
        }
        void Beside() => _left.rectTransform.anchoredPosition = new Vector2(20f + _time.preferredWidth + 16f, _left.rectTransform.anchoredPosition.y);
        void Wide(float w) { if (Mathf.Abs(_turnBox.sizeDelta.x - w) > 0.5f) _turnBox.sizeDelta = new Vector2(w, 116f); }
    }
}
