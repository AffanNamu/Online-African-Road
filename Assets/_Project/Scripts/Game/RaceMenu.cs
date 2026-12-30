using System.Linq;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>Before a race: which race, which car, which engine, and plainly who has the stronger one. The player races what they own (RaceBank); anything else leads to the garage (RaceShop, docs/RACES.md).</summary>
    public sealed class RaceMenu : MonoBehaviour
    {
        RaceSession _race; GameObject _root; RectTransform _box; RaceEvent _event; string _car; int _stage; Text _error;
        static readonly Color Dark = new Color(0.125f, 0.130f, 0.152f, 1f), Picked = new Color(0.98f, 0.70f, 0.13f, 1f);
        public bool IsOpen => _root != null && _root.activeSelf;

        public void Init(RaceSession race) { _race = race; var c = UIKit.CreateCanvas("RaceMenu", 8); _root = c.gameObject; transform.SetParent(_root.transform, false); _root.SetActive(false); RaceBank.Changed += Arrived; }
        void OnDestroy() { RaceBank.Changed -= Arrived; }
        void Arrived() { if (this != null && IsOpen) Open(_event, _car, _stage, _room); }

        public static string CarName(string id) { var s = VehicleCatalog.Find(id); return s != null ? s.Name : id; }

        bool _room;      // a race between the players of a convoy: the leader has chosen it, there are no computer drivers
        public void Open(RaceEvent e, string car, int stage, bool room = false)
        {
            _room = room; var purse = RaceShop.Purse; _event = e; _car = purse.Owns(car) ? car : purse.Cars.OrderByDescending(c => EngineUpgrades.PowerKw(VehicleCatalog.Find(c), purse.Stage(c))).First(); _stage = purse.Stage(_car); _root.SetActive(true); Draw(null);
        }
        public void Close() { if (_root != null) _root.SetActive(false); }

        void Draw(string error)
        {
            if (_box != null) Destroy(_box.gameObject); var mid = new Vector2(0.5f, 0.5f); var panel = UIGfx.Panel(_root.transform, "Box", new Color(0.035f, 0.036f, 0.044f, 0.96f), mid, mid, new Vector2(-620, -440), new Vector2(620, 440)); panel.raycastTarget = true; _box = panel.rectTransform; var c = panel.transform; var tl = new Vector2(0, 1);
            var h = RaceHud.Lab(c, "RACE", 46, UIKit.TextCol, TextAnchor.MiddleLeft, 44, 24, 400, 56); h.font = Brand.FontOf("ExtraBold"); RaceHud.Lab(c, _event.Trial ? "Two kilometres, alone against the clock." : "Two kilometres. The strongest engine wins.", 20, UIKit.Muted, TextAnchor.MiddleLeft, 200, 32, 500, 44);
            if (!_room && _race.FindPlayers != null) RaceHud.Press(c, "RACE REAL PLAYERS", new Vector2(1, 1), new Vector2(-268, -26), new Vector2(262, 54), new Color(0.30f, 0.23f, 0.07f, 1f), Brand.Gold, () => _race.RacePlayers(_event), 20);
            if (!_room) RaceHud.Press(c, "RANKINGS", new Vector2(1, 1), new Vector2(-44, -26), new Vector2(210, 54), Dark, Brand.Gold, () => _race.OpenBoard(EngineClasses.Of(VehicleCatalog.Find(_car).Class, EngineUpgrades.PowerHp(VehicleCatalog.Find(_car), _stage)).Id), 20);
            Section(c, _room ? "THE RACE OF YOUR CONVOY" : "WHICH RACE", 96); if (_room) Card(c, 44, 128, 376, 104, true, _event.Name, "against the players of your convoy", () => { }); else for (int i = 0; i < RaceEvents.All.Count; i++) { var e = RaceEvents.All[i]; Card(c, 44 + i * 232.4f, 128, 222.4f, 104, e == _event, e.Name, "over " + e.StrongestHp + " hp wins " + RaceShop.N(e.Prize), () => { _event = e; Draw(null); }); }
            if (!_room) Card(c, 44 + 4 * 232.4f, 128, 222.4f, 104, _event.Trial, RaceEvents.Trial.Name, "your best time counts", () => { _event = RaceEvents.Trial; _stage = RaceShop.Purse.Stage(_car); Draw(null); });
            Section(c, "YOUR CAR", 250); for (int i = 0; i < RaceEvents.Cars.Length; i++) { var id = RaceEvents.Cars[i]; Card(c, 44 + i % 5 * 232.4f, 280 + i / 5 * 94, 222.4f, 84, id == _car, CarName(id), RaceShop.Purse.Owns(id) ? EngineUpgrades.PowerHp(VehicleCatalog.Find(id), RaceShop.Purse.Stage(id)) + " hp, yours" : RaceShop.N(RacePrices.Car(id)) + " coins", () => { if (!RaceShop.Purse.Owns(id)) { _race.OpenShop(id); return; } _car = id; _stage = RaceShop.Purse.Stage(id); Draw(null); }, !RaceShop.Purse.Owns(id)); }
            var spec = VehicleCatalog.Find(_car); Section(c, "YOUR ENGINE", 474); for (int i = 0; i < EngineUpgrades.All.Count; i++) { var s = EngineUpgrades.All[i]; Card(c, 44 + i * 291, 504, 279, 104, s.Stage == _stage, s.Name + ": " + EngineUpgrades.PowerHp(spec, s.Stage) + " hp", s.Stage <= RaceShop.Purse.Stage(_car) ? s.Note : RaceShop.N(RacePrices.Engine(_car, s.Stage)) + " coins", () => { if (s.Stage > RaceShop.Purse.Stage(_car)) { _race.OpenShop(_car); return; } if (_event.Trial || RaceBank.Real) return; _stage = s.Stage; Draw(null); }, s.Stage > RaceShop.Purse.Stage(_car)); }

            int mine = EngineUpgrades.PowerHp(spec, _stage), best = _event.StrongestHp; bool ahead = mine > best; var cls = EngineClasses.Of(spec.Class, mine); float had = RaceShop.Purse.Best(cls.Id); var verdict = RaceHud.Lab(c, _event.Trial ? cls.Name + " class, " + mine + " hp. " + (had > 0f ? "Your best: " + RaceSim.TimeText(had) + "." : "Only engines of this class are compared.") : _room ? "Your engine: " + mine + " hp. The others choose theirs now." : ahead ? "You have the strongest engine: " + mine + " hp against " + best + " hp." : _event.Strongest.Name + " is stronger: " + best + " hp against your " + mine + " hp.", 32, ahead || _room ? UIKit.Good : UIKit.Bad, TextAnchor.MiddleCenter, 0, 630, 1240, 44); verdict.font = Brand.FontOf("ExtraBold");
            _error = RaceHud.Lab(c, error ?? (_room ? "A convoy race is for fun: nobody wins or loses coins." : RaceBank.News ?? (RaceBank.Real ? "You have " + RaceShop.N(RaceShop.Purse.Coins) + " coins." : "You have " + RaceShop.N(RaceShop.Purse.Coins) + " test coins. They are for trying the shop and are not your real wallet.")), 21, error != null ? UIKit.Bad : RaceBank.News != null && !_room ? Brand.Gold : UIKit.Muted, TextAnchor.MiddleCenter, 0, 682, 1240, 34);
            var bl = Vector2.zero; RaceHud.Press(c, _room ? "GO TO THE GRID" : _event.Trial ? "START THE CLOCK" : "START THE RACE", bl, new Vector2(44, 36), new Vector2(400, 84), Brand.Gold, Color.black, () => { RaceBank.News = null; var err = _race.Begin(_event, _car, _stage); if (err != null) Draw(err); }, 28); RaceHud.Press(c, "GARAGE AND COINS", bl, new Vector2(460, 36), new Vector2(290, 84), new Color(0.30f, 0.23f, 0.07f, 1f), Brand.Gold, () => _race.OpenShop(_car), 24);
            var back = _race.BackName; RaceHud.Press(c, back != null ? "BACK TO " + back.Replace("\u2013", "to").Replace("  ", " ").ToUpperInvariant() : "NOT NOW", bl, new Vector2(766, 36), new Vector2(260, 84), Dark, UIKit.TextCol, () => { if (_race.BackName != null) _race.GoBack(); else _race.CloseMenu(); }, 20); RaceHud.Press(c, "LOOK ROUND", bl, new Vector2(1042, 36), new Vector2(154, 84), Dark, UIKit.TextCol, () => _race.CloseMenu(), 18);
        }

        static void Section(Transform c, string s, float y) => RaceHud.Lab(c, s, 18, Brand.Gold, TextAnchor.MiddleLeft, 46, y, 400, 28);
        static void Card(Transform c, float x, float y, float w, float h, bool picked, string a, string b, System.Action act, bool locked = false)
        {
            var btn = RaceHud.Press(c, "", new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h), picked ? Picked : locked ? new Color(0.073f, 0.076f, 0.092f, 1f) : Dark, Color.white, act); btn.name = "Btn_" + a; var t = btn.transform;
            RaceHud.Lab(t, a, w < 250f ? 21 : 24, picked ? Color.black : locked ? UIKit.Muted : UIKit.TextCol, TextAnchor.MiddleLeft, 18, h * 0.5f - 36f, w - 36, 36); RaceHud.Lab(t, b, 15, picked ? new Color(0.15f, 0.12f, 0.03f) : UIKit.Muted, TextAnchor.MiddleLeft, 18, h * 0.5f + 4f, w - 36, 28);
        }
    }
}
