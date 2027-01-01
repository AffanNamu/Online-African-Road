using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>What a race shows on the screen: the place, the time, who is ahead with which engine, how far it still is, the countdown, the result, and pedals for a phone. Also the RACE button while driving freely.</summary>
    public sealed class RaceHud : MonoBehaviour
    {
        static readonly Color Glass = new Color(0.035f, 0.036f, 0.044f, 0.80f), Mine = new Color(0.98f, 0.70f, 0.13f, 0.20f);
        RaceSession _race; DrivingSession _drive; GameObject _root, _panel, _result, _leave, _pads, _offer; Text _name, _place, _of, _time, _big, _hint; Transform _t; RectTransform _bar; bool _touched, _shown;
        readonly List<Row> _rows = new List<Row>(); readonly List<RectTransform> _dots = new List<RectTransform>(); int _dotsFor = -1; float _next, _goUntil;
        sealed class Row { public GameObject Go; public Image Back, Chip; public Text No, Name, Hp, Gap; }

        public void Init(RaceSession race, DrivingSession drive)
        {
            _race = race; _drive = drive; var canvas = UIKit.CreateCanvas("RaceHud", 6); _root = canvas.gameObject; _t = canvas.transform; var tl = new Vector2(0, 1);
            var p = UIGfx.Panel(_t, "RacePanel", Glass, tl, tl, new Vector2(28, -386), new Vector2(548, -28)); _panel = p.gameObject; var c = p.transform;
            _name = Lab(c, "", 20, Brand.Gold, TextAnchor.MiddleLeft, 22, 16, 300, 26); _time = Lab(c, "", 30, UIKit.TextCol, TextAnchor.MiddleRight, 318, 14, 180, 34);
            _place = Lab(c, "", 74, UIKit.TextCol, TextAnchor.MiddleLeft, 22, 46, 190, 84); _place.font = Brand.FontOf("ExtraBold"); _of = Lab(c, "", 26, UIKit.Muted, TextAnchor.MiddleLeft, 200, 76, 300, 36);
            for (int i = 0; i < 4; i++)
            {
                var back = UIGfx.Panel(c, "Row", Color.clear, tl, tl, new Vector2(12, -188 - i * 52), new Vector2(508, -142 - i * 52)); var r = new Row { Go = back.gameObject, Back = back }; var b = back.transform;
                r.No = Lab(b, "", 24, UIKit.TextCol, TextAnchor.MiddleCenter, 6, 6, 34, 34); r.Chip = UIGfx.Shape(b, "Chip", UIGfx.Disc, Color.white, new Vector2(56, -23), 20f, tl); r.Name = Lab(b, "", 24, UIKit.TextCol, TextAnchor.MiddleLeft, 78, 6, 190, 34); r.Hp = Lab(b, "", 22, Brand.Gold, TextAnchor.MiddleRight, 262, 6, 100, 34); r.Gap = Lab(b, "", 22, UIKit.Muted, TextAnchor.MiddleRight, 366, 6, 118, 34); _rows.Add(r);
            }
            var bar = UIGfx.Panel(_t, "Bar", Glass, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-360, 52), new Vector2(360, 78), true); _bar = bar.rectTransform;
            _big = UIKit.Label(_t, "", 190, UIKit.TextCol, TextAnchor.MiddleCenter, new Vector2(0, 0.52f), new Vector2(1, 0.86f), Vector2.zero, Vector2.zero); _big.font = Brand.FontOf("ExtraBold"); Edge(_big);
            _hint = UIKit.Label(_t, "", 30, UIKit.TextCol, TextAnchor.MiddleCenter, new Vector2(0, 0.45f), new Vector2(1, 0.52f), Vector2.zero, Vector2.zero); Edge(_hint);
            _leave = Press(_t, "LEAVE RACE", tl, new Vector2(28, -396), new Vector2(170, 46), Glass, UIKit.Muted, () => _race.Leave(), 18).gameObject; BuildPads(); Show(false);

            var oc = UIKit.CreateCanvas("RaceOffer", 6); _offer = oc.gameObject; var tr = new Vector2(1, 1); Press(oc.transform, "RACE", tr, new Vector2(-28f - CarScreen.CardWidth - 16f, -112), new Vector2(150, 66), Brand.Gold, Color.black, () => _race.OpenMenu()); _offer.SetActive(false);
        }

        static void Edge(Text t) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0f, 0f, 0f, 0.75f); o.effectDistance = new Vector2(3f, -3f); }
        /// <summary>A label placed from the parent's top left corner.</summary>
        internal static Text Lab(Transform p, string s, int size, Color col, TextAnchor a, float x, float y, float w, float h) { var tl = new Vector2(0, 1); var t = UIKit.Label(p, s, size, col, a, tl, tl, new Vector2(x, -y - h), new Vector2(x + w, -y)); t.horizontalOverflow = HorizontalWrapMode.Overflow; t.font = Brand.FontOf(size >= 24 ? "Bold" : "SemiBold"); return t; }

        /// <summary>A button whose top right (or the anchor's) corner stands at pos.</summary>
        internal static Button Press(Transform p, string text, Vector2 anchor, Vector2 pos, Vector2 size, Color back, Color ink, System.Action act, int font = 24)
        {
            var go = new GameObject("Btn_" + text, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(p, false); var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>(); img.sprite = UIGfx.Glass; img.type = Image.Type.Sliced; img.color = back; var b = go.GetComponent<Button>(); b.targetGraphic = img; var cb = b.colors; cb.highlightedColor = new Color(1f, 1f, 1f, 0.88f); cb.pressedColor = new Color(0.75f, 0.75f, 0.75f); b.colors = cb; b.onClick.AddListener(() => act());
            UIKit.Label(go.transform, text, font, ink, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(8, 0), new Vector2(-8, 0)).font = Brand.FontOf("Bold"); return b;
        }

        /// <summary>On-screen pedals and steering, for a phone. They only appear once the screen is touched, or on a phone.</summary>
        void BuildPads()
        {
            _pads = new GameObject("Pads", typeof(RectTransform)); _pads.transform.SetParent(_t, false); var rt = (RectTransform)_pads.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; var br = new Vector2(1, 0);
            Pad("GAS", br, new Vector2(-40, 60), new Vector2(200, 300), new Color(0.10f, 0.42f, 0.20f, 0.80f), v => RaceDriver.PadGas = v); Pad("BRAKE", br, new Vector2(-262, 60), new Vector2(190, 200), new Color(0.45f, 0.10f, 0.08f, 0.80f), v => RaceDriver.PadBrake = v);
            Pad("<", Vector2.zero, new Vector2(40, 300), new Vector2(170, 170), Glass, v => RaceDriver.PadSteer = -v); Pad(">", Vector2.zero, new Vector2(230, 300), new Vector2(170, 170), Glass, v => RaceDriver.PadSteer = v);
        }
        void Pad(string text, Vector2 corner, Vector2 pos, Vector2 size, Color col, System.Action<float> set) { var b = Press(_pads.transform, text, corner, pos, size, col, UIKit.TextCol, () => { }, 34); b.gameObject.AddComponent<HoldPad>().Set = set; }

        public void Show(bool on)
        {
            _shown = on; _root.SetActive(on); if (!on) { RaceDriver.PadGas = RaceDriver.PadBrake = RaceDriver.PadSteer = 0f; ShowResult(null); return; }
            ShowResult(null); _goUntil = 0f; _dotsFor = -1; _next = 0f; Refresh();
        }

        void Update()
        {
            if (_race == null) return; bool offer = _race.CanOffer; if (_offer.activeSelf != offer) _offer.SetActive(offer); if (offer) { var at = new Vector2(-28f - CarScreen.CardWidth - 16f, ARO.Input.TouchVehicleInput.Current != null ? -168f : -112f); var btn = (RectTransform)_offer.transform.GetChild(0); if (btn.anchoredPosition != at) btn.anchoredPosition = at; }      // below the small buttons of the touch controls
            if (!_shown || _race.Sim == null) return;
            if (UnityEngine.Input.touchCount > 0) _touched = true; bool pads = ARO.Input.TouchVehicleInput.Current == null && (_touched || Application.isMobilePlatform) && _race.State == RaceSession.Phase.Racing; if (_pads.activeSelf != pads) _pads.SetActive(pads);
            Arrange(); Centre(); if (Time.unscaledTime >= _next) { _next = Time.unscaledTime + 0.1f; Refresh(); }
        }

        /// <summary>On a phone the race's own things keep out of the cut-out of the screen, and the leave button is big enough for a thumb, beside the panel where no control is.</summary>
        void Arrange()
        {
            bool touch = ARO.Input.TouchVehicleInput.Current != null; float left = touch ? TouchControls.SafeLeft / Hud.PixelsPerUnit : 0f; if (touch == _forTouch && Mathf.Abs(left - _left) < 1f && Mathf.Abs(PanelH - _panelH) < 1f) return; _panelH = PanelH; _forTouch = touch; _left = left;
            var p = (RectTransform)_panel.transform; p.offsetMin = new Vector2(28f + left, -PanelH); p.offsetMax = new Vector2(548f + left, -28f); var b = (RectTransform)_leave.transform; b.anchoredPosition = touch ? new Vector2(564f + left, -28f) : new Vector2(28f, -PanelH - 10f); b.sizeDelta = touch ? new Vector2(150f, 100f) : new Vector2(170f, 46f); var word = _leave.GetComponentInChildren<Text>(); if (word != null) { word.fontSize = touch ? 30 : 18; word.color = touch ? UIKit.TextCol : UIKit.Muted; }
        }
        bool _forTouch; float _left, _panelH;
        /// <summary>The panel is as high as its list: alone against the clock there is one line.</summary>
        float PanelH => _race.Sim == null ? 386f : 386f - 52f * Mathf.Clamp(4 - _race.Sim.Racers.Count, 0, 3);

        void Centre()
        {
            var sim = _race.Sim; string big = "", hint = ""; int size = 190; var col = UIKit.TextCol;
            if (_race.State == RaceSession.Phase.Loading) { big = "GET READY"; size = 90; hint = _race.WaitingForPlayers ? $"On the grid: {_race.Room.OnGrid} of {_race.Room.Members} players" : "The cars are going to the line"; }
            else if (_race.Waiting) { big = "LOADING THE ROAD"; size = 72; hint = "Everybody waits, the clock too"; }
            else if (!sim.Started) { int left = Mathf.CeilToInt(-sim.Clock); big = left > 3 ? "READY" : left.ToString(); if (left > 3) size = 110; hint = _race.Event.Name + (_race.Event.Trial ? ": 2 km against the clock." : ": 2 km. The strongest engine wins."); }
            else if (sim.Clock < 1.4f) { big = "GO!"; col = UIKit.Good; }
            else if (_race.State == RaceSession.Phase.Over && _result == null && _race.Result != null) { int place = _race.Result.FindIndex(r => r.IsPlayer) + 1; big = _race.Event.Trial ? "FINISH: " + RaceSim.TimeText(sim.Player.FinishTime) : place == 1 ? "YOU WON!" : "FINISH: " + RaceSim.PlaceText(place); size = 110; col = place == 1 ? Brand.Gold : UIKit.TextCol; }
            if (_big.text != big) _big.text = big; _big.fontSize = size; _big.color = col; if (_hint.text != hint) _hint.text = hint;
        }

        /// <summary>Test pages: a picture without the display.</summary>
        public void Hide(bool hidden) => _root.SetActive(_shown && !hidden);

        /// <summary>The place, the list and the bar as they stand now.</summary>
        public void Refresh()
        {
            var sim = _race.Sim; if (sim == null || !_shown) return; var me = sim.Player; var order = sim.Order(); int place = order.IndexOf(me) + 1; _name.text = _race.Event.Name.ToUpperInvariant(); _place.text = sim.Started ? RaceSim.PlaceText(place) : "Grid"; _of.text = "of " + order.Count + (me.Finished ? "" : "   " + Mathf.Max(0f, sim.Track.FinishS - me.S).ToString("0") + " m to go");
            if (_race.Event.Trial) { _place.text = "Solo"; string left = Mathf.Max(0f, sim.Track.FinishS - me.S).ToString("0") + " m to go"; _of.text = me.Finished ? "" : left; }
            _time.text = RaceSim.TimeText(me.Finished ? me.FinishTime : Mathf.Max(0f, sim.Clock));
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i]; bool on = i < order.Count; if (r.Go.activeSelf != on) r.Go.SetActive(on); if (!on) continue; var x = order[i];
                r.Back.color = x.IsPlayer ? Mine : Color.clear; r.No.text = (i + 1).ToString(); r.Chip.color = Paint(x); r.Name.text = x.IsPlayer ? "You" : x.Name; r.Hp.text = x.Hp + " hp"; r.Gap.text = x.IsPlayer ? "" : x.Finished ? RaceSim.TimeText(x.FinishTime) : Gap(x.S - me.S);
            }
            if (_dotsFor != sim.Racers.Count) { foreach (var d in _dots) Destroy(d.gameObject); _dots.Clear(); _dotsFor = sim.Racers.Count; foreach (var x in sim.Racers.OrderBy(q => q.IsPlayer ? 1 : 0)) { var s = UIGfx.Shape(_bar, x.Name, UIGfx.Disc, Paint(x), Vector2.zero, x.IsPlayer ? 34f : 22f, new Vector2(0f, 0.5f)); _dots.Add(s.rectTransform); } }
            int k = 0; foreach (var x in sim.Racers.OrderBy(q => q.IsPlayer ? 1 : 0)) _dots[k++].anchoredPosition = new Vector2(20f + 680f * Mathf.Clamp01((x.S - sim.Track.StartS) / sim.Track.LengthM), 0f);
        }

        static string Gap(float m) => Mathf.Abs(m) < 0.5f ? "" : (m >= 0f ? "+" : "-") + Mathf.Abs(m).ToString("0") + " m";
        static Color Paint(Racer x) => x.IsPlayer ? Brand.Gold : new Color(Mathf.Max(0.22f, x.R), Mathf.Max(0.22f, x.G), Mathf.Max(0.22f, x.B), 1f);

        /// <summary>The result, with what decided it. Null takes it away.</summary>
        public bool ShowsResult => _result != null;
        public void ShowResult(List<Racer> list)
        {
            if (_result != null) { Destroy(_result); _result = null; } if (_panel != null) _panel.SetActive(list == null); if (_leave != null) _leave.SetActive(list == null); if (_bar != null) _bar.gameObject.SetActive(list == null); if (list == null) return;
            var mid = new Vector2(0.5f, 0.5f); var p = UIGfx.Panel(_t, "Result", new Color(0.035f, 0.036f, 0.044f, 0.95f), mid, mid, new Vector2(-470, -330), new Vector2(470, 330)); _result = p.gameObject; p.raycastTarget = true; var c = p.transform; var me = list.First(x => x.IsPlayer); int place = list.IndexOf(me) + 1; var best = list[0];
            if (_race.Event.Trial && list.Count == 1) { Trial(c, me); return; }
            var head = Lab(c, list.Count == 1 ? "YOU ARE HOME" : place == 1 ? "YOU WON!" : "YOU CAME " + RaceSim.PlaceText(place).ToUpperInvariant(), 58, place == 1 ? Brand.Gold : UIKit.TextCol, TextAnchor.MiddleCenter, 0, 26, 940, 70); head.font = Brand.FontOf("ExtraBold");
            int other = list.Where(x => !x.IsPlayer).Select(x => x.Hp).DefaultIfEmpty(0).Max(); bool weaker = me.Hp <= best.Hp;
            string why = other <= 0 ? "Nobody else came to the start line. Race again, or look for other drivers." : place == 1 ? (me.Hp > other ? "Your engine was the strongest: " + me.Hp + " hp against " + other + " hp." : "Well driven: the strongest engine had " + other + " hp, yours " + me.Hp + " hp.") : weaker ? best.Name + "'s engine has " + best.Hp + " hp, yours has " + me.Hp + " hp. A stronger engine wins this." : "You had the stronger engine. Stay on the gas from the green light to the line."; Lab(c, why, 21, UIKit.Muted, TextAnchor.MiddleCenter, 0, 100, 940, 34);
            for (int i = 0; i < list.Count && i < 6; i++)
            {
                var x = list[i]; var tl = new Vector2(0, 1); var row = UIGfx.Panel(c, "Row", x.IsPlayer ? Mine : new Color(1f, 1f, 1f, 0.05f), tl, tl, new Vector2(50, -218 - i * 72), new Vector2(890, -156 - i * 72)).transform;
                Lab(row, RaceSim.PlaceText(i + 1), 30, UIKit.TextCol, TextAnchor.MiddleLeft, 24, 12, 80, 38); UIGfx.Shape(row, "Chip", UIGfx.Disc, Paint(x), new Vector2(128, -31), 26f, tl); Lab(row, x.IsPlayer ? "You" : x.Name, 30, UIKit.TextCol, TextAnchor.MiddleLeft, 160, 12, 240, 38); Lab(row, RaceMenu.CarName(x.VehicleId), 22, UIKit.Muted, TextAnchor.MiddleLeft, 330, 12, 220, 38);
                Lab(row, x.Hp + " hp", 30, Brand.Gold, TextAnchor.MiddleRight, 530, 12, 130, 38); Lab(row, RaceSim.TimeText(x.FinishTime), 30, UIKit.TextCol, TextAnchor.MiddleRight, 680, 12, 140, 38);
            }
            if (list.Count <= 4 && _race.Pay.Why != null) { var pay = _race.Pay; var line = Lab(c, Coins(pay), 30, Brand.Gold, TextAnchor.MiddleCenter, 0, 456, 940, 40); line.font = Brand.FontOf("ExtraBold"); Lab(c, pay.Why, 20, UIKit.Muted, TextAnchor.MiddleCenter, 0, 496, 940, 30); }
            bool change = place != 1 && weaker; var bl = Vector2.zero; var dark = new Color(0.17f, 0.175f, 0.20f, 1f); Press(c, !change ? "RACE AGAIN" : "STRONGER ENGINE", bl, new Vector2(50, 34), new Vector2(270, 74), Brand.Gold, Color.black, () => { if (!change) _race.Again(); else _race.OpenShop(_race.CarId); });
            Press(c, !change ? "OTHER RACE" : "RACE AGAIN", bl, new Vector2(335, 34), new Vector2(270, 74), dark, UIKit.TextCol, () => { if (!change) _race.ChangeCar(); else _race.Again(); }); Press(c, "LEAVE", bl, new Vector2(620, 34), new Vector2(270, 74), dark, UIKit.TextCol, () => _race.Leave());
        }

        static string Coins(RacePay pay) => pay.Pending ? "One moment" : pay.Total > 0 ? "+" + RaceShop.N(pay.Total) + (RaceBank.Real ? " coins" : " test coins") : "No coins this time";

        /// <summary>The result of a time trial: the time, the best one of the class and the place it gives.</summary>
        void Trial(Transform c, Racer me)
        {
            var pay = _race.Pay; var cls = EngineClasses.Of(VehicleCatalog.Find(me.VehicleId).Class, me.Hp); var tl = new Vector2(0, 1); bool record = pay.Record && !pay.Pending;
            var head = Lab(c, record ? "YOUR BEST TIME!" : "TIME TRIAL", 50, record ? Brand.Gold : UIKit.TextCol, TextAnchor.MiddleCenter, 0, 30, 940, 64); head.font = Brand.FontOf("ExtraBold"); Lab(c, RaceMenu.CarName(me.VehicleId) + ", " + me.Hp + " hp, " + cls.Name + " class", 22, UIKit.Muted, TextAnchor.MiddleCenter, 0, 98, 940, 34);
            var time = Lab(c, RaceSim.TimeText(me.FinishTime), 112, UIKit.TextCol, TextAnchor.MiddleCenter, 0, 146, 940, 130); time.font = Brand.FontOf("ExtraBold");
            string[] a = { "Best this month", "Your place" }, b = { pay.Best > 0f ? RaceSim.TimeText(pay.Best) : "...", pay.Rank > 0 ? RaceSim.PlaceText(pay.Rank) : pay.Pending ? "..." : "Not ranked" }; if (!RaceBank.Real) { a[0] = "Best on this device"; b[1] = "Rankings open later"; }
            for (int i = 0; i < 2; i++) { var row = UIGfx.Panel(c, "Row", new Color(1f, 1f, 1f, 0.05f), tl, tl, new Vector2(50 + i * 427, -400), new Vector2(463 + i * 427, -300)).transform; Lab(row, a[i], 19, UIKit.Muted, TextAnchor.MiddleCenter, 0, 12, 413, 28); Lab(row, b[i], b[i].Length > 12 ? 24 : 34, Brand.Gold, TextAnchor.MiddleCenter, 0, 44, 413, 44).font = Brand.FontOf("Bold"); }
            var line = Lab(c, Coins(pay), 30, Brand.Gold, TextAnchor.MiddleCenter, 0, 438, 940, 40); line.font = Brand.FontOf("ExtraBold"); Lab(c, pay.Why ?? "", 20, UIKit.Muted, TextAnchor.MiddleCenter, 0, 482, 940, 30);
            var bl = Vector2.zero; var dark = new Color(0.17f, 0.175f, 0.20f, 1f); Press(c, "DRIVE AGAIN", bl, new Vector2(50, 34), new Vector2(270, 74), Brand.Gold, Color.black, () => _race.Again()); Press(c, "RANKINGS", bl, new Vector2(335, 34), new Vector2(270, 74), dark, UIKit.TextCol, () => _race.OpenBoard(cls.Id)); Press(c, "LEAVE", bl, new Vector2(620, 34), new Vector2(270, 74), dark, UIKit.TextCol, () => _race.Leave());
        }
    }

    /// <summary>A pad that is pressed as long as a finger (or the mouse) stays on it.</summary>
    public sealed class HoldPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action<float> Set;
        public void OnPointerDown(PointerEventData e) => Set?.Invoke(1f);
        public void OnPointerUp(PointerEventData e) => Set?.Invoke(0f);
        public void OnPointerExit(PointerEventData e) => Set?.Invoke(0f);
        void OnDisable() => Set?.Invoke(0f);
    }
}
