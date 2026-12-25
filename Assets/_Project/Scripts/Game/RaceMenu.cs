using ARO.NetCore;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>Before a race: which race, which car, which engine, and plainly who has the stronger one. Every car and engine is open for now: what a player owns and what an engine costs are server rules that come later (docs/RACES.md).</summary>
    public sealed class RaceMenu : MonoBehaviour
    {
        RaceSession _race; GameObject _root; RectTransform _box; RaceEvent _event; string _car; int _stage; Text _error;
        static readonly Color Dark = new Color(0.16f, 0.19f, 0.24f, 1f), Picked = new Color(0.98f, 0.70f, 0.13f, 1f);
        public bool IsOpen => _root != null && _root.activeSelf;

        public void Init(RaceSession race) { _race = race; var c = UIKit.CreateCanvas("RaceMenu", 8); _root = c.gameObject; transform.SetParent(_root.transform, false); _root.SetActive(false); }

        public static string CarName(string id) { var s = VehicleCatalog.Find(id); return s != null ? s.Name : id; }

        bool _room;      // a race between the players of a room: the leader has chosen it, there are no computer drivers
        public void Open(RaceEvent e, string car, int stage, bool room = false) { _room = room; _event = e; _car = System.Array.IndexOf(RaceEvents.Cars, car) >= 0 ? car : "car_saloon_01"; _stage = EngineUpgrades.Get(stage).Stage; _root.SetActive(true); Draw(null); }
        public void Close() { if (_root != null) _root.SetActive(false); }

        void Draw(string error)
        {
            if (_box != null) Destroy(_box.gameObject); var mid = new Vector2(0.5f, 0.5f); var panel = UIGfx.Panel(_root.transform, "Box", new Color(0.05f, 0.07f, 0.09f, 0.96f), mid, mid, new Vector2(-620, -440), new Vector2(620, 440)); panel.raycastTarget = true; _box = panel.rectTransform; var c = panel.transform; var tl = new Vector2(0, 1);
            var h = RaceHud.Lab(c, "RACE", 46, UIKit.TextCol, TextAnchor.MiddleLeft, 44, 24, 400, 56); h.fontStyle = FontStyle.Bold; RaceHud.Lab(c, "Two kilometres. The strongest engine wins.", 24, UIKit.Muted, TextAnchor.MiddleLeft, 200, 32, 700, 44);
            Section(c, _room ? "THE RACE OF YOUR CONVOY" : "WHICH RACE", 96); if (_room) Card(c, 44, 128, 376, 104, true, _event.Name, "against the players of your convoy", () => { }); else for (int i = 0; i < RaceEvents.All.Count; i++) { var e = RaceEvents.All[i]; Card(c, 44 + i * 388, 128, 376, 104, e == _event, e.Name, "strongest engine: " + e.StrongestHp + " hp", () => { _event = e; Draw(null); }); }
            Section(c, "YOUR CAR", 250); for (int i = 0; i < RaceEvents.Cars.Length; i++) { var id = RaceEvents.Cars[i]; Card(c, 44 + i % 5 * 232.4f, 280 + i / 5 * 94, 222.4f, 84, id == _car, CarName(id), EngineUpgrades.PowerHp(VehicleCatalog.Find(id), 0) + " hp as it comes", () => { _car = id; Draw(null); }); }
            var spec = VehicleCatalog.Find(_car); Section(c, "YOUR ENGINE", 474); for (int i = 0; i < EngineUpgrades.All.Count; i++) { var s = EngineUpgrades.All[i]; Card(c, 44 + i * 291, 504, 279, 104, s.Stage == _stage, s.Name + ": " + EngineUpgrades.PowerHp(spec, s.Stage) + " hp", s.Note, () => { _stage = s.Stage; Draw(null); }); }

            int mine = EngineUpgrades.PowerHp(spec, _stage), best = _event.StrongestHp; bool ahead = mine > best; var verdict = RaceHud.Lab(c, _room ? "Your engine: " + mine + " hp. The others choose theirs now." : ahead ? "You have the strongest engine: " + mine + " hp against " + best + " hp." : _event.Strongest.Name + " is stronger: " + best + " hp against your " + mine + " hp.", 32, ahead || _room ? UIKit.Good : UIKit.Bad, TextAnchor.MiddleCenter, 0, 630, 1240, 44); verdict.fontStyle = FontStyle.Bold;
            _error = RaceHud.Lab(c, error ?? "Every car and engine is open while we test. No coins are won or lost.", 21, error != null ? UIKit.Bad : UIKit.Muted, TextAnchor.MiddleCenter, 0, 682, 1240, 34);
            var bl = Vector2.zero; RaceHud.Press(c, _room ? "GO TO THE GRID" : "START THE RACE", bl, new Vector2(44, 36), new Vector2(560, 84), UIKit.Accent, Color.black, () => { var err = _race.Begin(_event, _car, _stage); if (err != null) Draw(err); }, 30);
            var back = _race.BackName; RaceHud.Press(c, back != null ? "BACK TO " + back.Replace("\u2013", "to").Replace("  ", " ").ToUpperInvariant() : "NOT NOW", bl, new Vector2(624, 36), new Vector2(360, 84), Dark, UIKit.TextCol, () => { if (_race.BackName != null) _race.GoBack(); else _race.CloseMenu(); }, 22); RaceHud.Press(c, "LOOK ROUND", bl, new Vector2(1004, 36), new Vector2(192, 84), Dark, UIKit.TextCol, () => _race.CloseMenu(), 22);
        }

        static void Section(Transform c, string s, float y) => RaceHud.Lab(c, s, 18, UIKit.Accent, TextAnchor.MiddleLeft, 46, y, 400, 28);
        static void Card(Transform c, float x, float y, float w, float h, bool picked, string a, string b, System.Action act)
        {
            var btn = RaceHud.Press(c, "", new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h), picked ? Picked : Dark, Color.white, act); btn.name = "Btn_" + a; var t = btn.transform;
            RaceHud.Lab(t, a, 25, picked ? Color.black : UIKit.TextCol, TextAnchor.MiddleLeft, 18, h * 0.5f - 36f, w - 36, 36); RaceHud.Lab(t, b, 18, picked ? new Color(0.15f, 0.12f, 0.03f) : UIKit.Muted, TextAnchor.MiddleLeft, 18, h * 0.5f + 4f, w - 36, 28);
        }
    }
}
