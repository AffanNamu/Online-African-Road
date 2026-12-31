using System;
using System.Collections.Generic;
using ARO.Core;
using ARO.Multiplayer;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// The car's screen opened large (docs/CAR_SCREEN.md), 1600 x 940 on the 1920 x 1080 stage: Map, Places, Music, People, Car on the left, the song and the speed below. The same signs, letters and gold as the game's menu. Every button is at least 90 high and
    /// every word at least 26, so that it can be read and touched on a phone. The car drives on behind it.
    /// </summary>
    public sealed partial class CarScreenBig
    {
        const float W = 1600f, H = 940f, Rail = 170f, Dock = 130f, PW = W - Rail, PH = H - Dock;
        static readonly Color Back = new Color(0.035f, 0.043f, 0.059f), Card = new Color(0.071f, 0.086f, 0.114f, 0.97f), Row = new Color(1f, 1f, 1f, 0.055f), Mild = new Color(0.67f, 0.71f, 0.78f), Faint = new Color(1f, 1f, 1f, 0.10f), Red = new Color(0.34f, 0.10f, 0.09f);
        static readonly (string id, string icon, string name)[] Tabs = { ("map", "ic_map", "Map"), ("places", "ic_pin", "Places"), ("music", "ic_music", "Music"), ("people", "ic_people", "People"), ("car", "ic_gauge", "Car") };
        static readonly (PlaceKind kind, string icon, string name)[] Kinds = { (PlaceKind.Fuel, "ic_fuel", "Fuel"), (PlaceKind.Food, "ic_leaf", "Food"), (PlaceKind.Market, "ic_cart", "Markets"), (PlaceKind.Worship, "ic_people", "Worship"), (PlaceKind.Hospital, "ic_shield", "Hospitals"), (PlaceKind.Hotel, "ic_home", "Hotels"), (PlaceKind.Park, "ic_parking", "Motor parks"), (PlaceKind.Service, "ic_wrench", "Workshops"), (PlaceKind.Warehouse, "ic_box", "Warehouses"), (PlaceKind.School, "ic_monitor", "Schools"), (PlaceKind.Landmark, "ic_trophy", "Landmarks") };

        readonly CarScreen _s; GameObject _go; RectTransform _panel, _page, _mapPage; string _tab = ""; public MapFace Map { get; private set; } public bool IsOpen => _go != null && _go.activeSelf;
        /// <summary>The player is moving the map with a finger.</summary>
        public bool Moving => _touch != null && _touch.Busy && _tab == "map"; public Vector2? Pick { get; private set; } string _pickName;
        MapTouch _touch; readonly Dictionary<string, (Image back, Image icon, Text text)> _rail = new Dictionary<string, (Image, Image, Text)>(); int _kind, _cityPage, _songs = -1, _way = -1, _known = -1, _first;
        // map page
        GameObject _turn, _then, _trip, _ask, _pickCard, _again; Image _turnSign, _thenSign, _wholeSign; Text _far, _what, _into, _time, _left, _goal, _pickText, _pickMore, _clock; RectTransform _intoBox; Button _stop;
        // dock and car page
        Text _song, _artist, _speed, _unit; Image _playSign, _bar, _volume; RectTransform _playBox; Text _at, _len, _fuel, _cond, _gear, _kmh; Image _fuelBar, _condBar; Text _lights, _hazard; Image _lightsBack, _hazardBack; RectTransform _chooser; GameObject _musicKeys; Text _trouble;

        public CarScreenBig(CarScreen s) { _s = s; }

        // ------------------------------------------------------------------ open and close
        public void Open(string tab)
        {
            if (_go == null) Build(); _s.Mode = CarScreen.Look.Follow; _s.Zoom = 1f; Pick = null; _go.SetActive(true); Turn(tab); Debug.Log("[CarScreen] open " + tab);
        }
        public void Close() { if (_go == null || !_go.activeSelf) return; _go.SetActive(false); if (_s.Music != null) _s.Music.Chooser(default); _chooser = null; _s.Redraw(); Debug.Log("[CarScreen] closed"); }

        void Build()
        {
            var canvas = UIKit.CreateCanvas("CarScreenBig", 20); _go = canvas.gameObject; var dim = UIKit.Box(canvas.transform, "Outside", new Color(0f, 0f, 0f, 0.38f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); var db = dim.gameObject.AddComponent<Button>(); db.transition = Selectable.Transition.None; db.onClick.AddListener(Close);
            var stage = UIKit.Box(canvas.transform, "Stage", Color.clear, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-960, -540), new Vector2(960, 540)); stage.GetComponent<Image>().raycastTarget = false; stage.gameObject.AddComponent<StageFitter>();
            var p = Ui.Rounded(stage, "Panel", Back, 160, 70, W, H, 44); p.raycastTarget = true; p.gameObject.AddComponent<Mask>().showMaskGraphic = true; _panel = p.rectTransform; BuildMap(); _page = Ui.Box(_panel, "Page", Rail, 0, PW, PH);
            Ui.Flat(_panel, "RailBack", Back, 0, 0, Rail, H); Ui.Label(_panel, "ARO", "ExtraBold", 40, Color.white, 0, 26, Rail, 52, TextAnchor.MiddleCenter); Ui.Label(_panel, "DRIVE", "SemiBold", 19, Brand.Gold, 0, 74, Rail, 26, TextAnchor.MiddleCenter);
            for (int i = 0; i < Tabs.Length; i++)
            {
                var t = Tabs[i]; float y = 116 + i * 127; var b = Ui.Rounded(_panel, "Tab_" + t.id, Color.clear, 18, y, 134, 117, 26); var ic = Ui.Icon(b.transform, t.icon, Color.white, 43, 15, 48); var tx = Ui.Label(b.transform, t.name, "SemiBold", 26, Mild, 0, 69, 134, 36, TextAnchor.MiddleCenter); _rail[t.id] = (b, ic, tx); string id = t.id; Ui.Click(b.transform, "Btn_CarTab_" + id, 0, 0, 134, 117, () => Turn(id));
            }
            var x = Ui.Rounded(_panel, "Leave", Faint, 18, 760, 134, 132, 26); Sign(x.transform, "close", Color.white, 45, 22, 44); Ui.Label(x.transform, "Close", "SemiBold", 26, Color.white, 0, 80, 134, 36, TextAnchor.MiddleCenter); Ui.Click(x.transform, "Btn_CarClose", 0, 0, 134, 132, Close);
            BuildDock(); var rim = Ui.Rounded(stage, "Rim", new Color(1f, 1f, 1f, 0.14f), 160, 70, W, H, 44); rim.sprite = CarScreen.Rim;
        }

        static Image Sign(Transform p, string name, Color c, float x, float y, float size) { var go = new GameObject("Sign_" + name, typeof(RectTransform), typeof(Image)); Ui.Place(go, p, Ui.Anchor.TopLeft, x, y, size, size); var i = go.GetComponent<Image>(); i.sprite = CarIcons.Get(name); i.color = c; i.raycastTarget = false; return i; }
        static void On(GameObject g, bool on) { if (g != null && g.activeSelf != on) g.SetActive(on); }
        static void Say(Text t, string s) { if (t != null && t.text != s) t.text = s; }
        static void Fill(Image bar, float w, float f) { if (bar != null) bar.rectTransform.sizeDelta = new Vector2(Mathf.Max(bar.rectTransform.sizeDelta.y, w * Mathf.Clamp01(f)), bar.rectTransform.sizeDelta.y); }

        void Turn(string tab)
        {
            if (tab == "cities") { _kind = Kinds.Length + 1; tab = "places"; } if (!_rail.ContainsKey(tab)) tab = "map"; _tab = tab; foreach (var kv in _rail) { bool on = kv.Key == tab; kv.Value.back.color = on ? Brand.Gold : Color.clear; kv.Value.icon.color = on ? Brand.Ink : Color.white; kv.Value.text.color = on ? Brand.Ink : Mild; }
            _chooser = null; if (_s.Music != null) _s.Music.Chooser(default); _fuel = _cond = _gear = _kmh = _lights = _hazard = _at = _len = _trouble = null; _bar = _volume = _fuelBar = _condBar = null; UIKit.Clear(_page); _mapPage.gameObject.SetActive(tab == "map"); _songs = -1; _known = _s.Nav.MapDone ? 1 : 0;
            if (tab == "places") BuildPlaces(); else if (tab == "music") BuildMusic(); else if (tab == "people") BuildPeople(); else if (tab == "car") BuildCar(); _s.Redraw();
        }

        // ------------------------------------------------------------------ the map
        void BuildMap()
        {
            _mapPage = Ui.Box(_panel, "MapPage", Rail, 0, PW, PH); Map = new MapFace(_mapPage, 0, 0, PW, PH, 1.15f, true); var cover = new GameObject("Touch", typeof(RectTransform), typeof(Image)); Ui.Place(cover, _mapPage, Ui.Anchor.TopLeft, 0, 0, PW, PH); cover.GetComponent<Image>().color = new Color(1, 1, 1, 0.001f); _touch = cover.AddComponent<MapTouch>(); _touch.Moved = Drag; _touch.Tapped = Tap; _touch.Zoomed = Scale;
            var c = Ui.Rounded(_mapPage, "Turn", Brand.Gold, 24, 24, 476, 166, 30); _turn = c.gameObject; _turnSign = Sign(c.transform, "turn", Brand.Ink, 24, 28, 110); _far = Ui.Label(c.transform, "", "ExtraBold", 74, Brand.Ink, 156, 14, 300, 84, TextAnchor.MiddleLeft); _what = Ui.Label(c.transform, "", "Bold", 34, Brand.Ink, 158, 100, 300, 46, TextAnchor.MiddleLeft);
            var i = Ui.Rounded(_mapPage, "Into", Card, 24, 202, 476, 64, 24); _intoBox = i.rectTransform; _into = Ui.Label(i.transform, "", "SemiBold", 28, Color.white, 24, 0, 440, 64, TextAnchor.MiddleLeft); var th = Ui.Rounded(_mapPage, "Then", Card, 512, 24, 150, 84, 26); _then = th.gameObject; Ui.Label(th.transform, "then", "SemiBold", 27, Mild, 18, 0, 70, 84, TextAnchor.MiddleLeft); _thenSign = Sign(th.transform, "turn", Color.white, 90, 20, 44);
            var a = Ui.Rounded(_mapPage, "Ask", Card, 24, 24, 560, 112, 30); _ask = a.gameObject; Sign(a.transform, "pin", Brand.Gold, 22, 24, 64); Ui.Label(a.transform, "Where to?", "Bold", 38, Color.white, 104, 14, 430, 48, TextAnchor.MiddleLeft); Ui.Label(a.transform, "Touch the map, or choose a place", "Regular", 26, Mild, 104, 60, 440, 36, TextAnchor.MiddleLeft); Ui.Click(a.transform, "Btn_CarAsk", 0, 0, 560, 112, () => Turn("places"));
            _clock = Ui.Label(_mapPage, "", "Bold", 36, Color.white, PW - 320, 30, 170, 50, TextAnchor.MiddleRight); Ui.Drop(_clock, 0.8f);
            Key("plus", 24, () => Scale(0.7f)); Key("minus", 136, () => Scale(1.42f)); _wholeSign = Key("whole", 248, () => { _s.Mode = _s.Mode == CarScreen.Look.Whole ? CarScreen.Look.Follow : CarScreen.Look.Whole; _s.Zoom = 1f; _s.Redraw(); }); var back = Key("follow", 360, () => { _s.Mode = CarScreen.Look.Follow; _s.Zoom = 1f; Pick = null; _s.Redraw(); }); back.color = Brand.Gold; _again = back.transform.parent.gameObject;
            var t = Ui.Rounded(_mapPage, "Trip", Card, 24, PH - 134, PW - 48, 110, 30); _trip = t.gameObject; _time = Ui.Label(t.transform, "", "ExtraBold", 52, Brand.Gold, 32, 0, 330, 110, TextAnchor.MiddleLeft); _left = Ui.Label(t.transform, "", "Bold", 31, Color.white, 360, 14, 600, 42, TextAnchor.MiddleLeft); _goal = Ui.Label(t.transform, "", "Regular", 27, Mild, 360, 56, 720, 38, TextAnchor.MiddleLeft); var st = Ui.Rounded(t.transform, "Stop", Red, PW - 48 - 214, 10, 200, 90, 26); Ui.Label(st.transform, "Stop", "Bold", 31, new Color(1f, 0.66f, 0.62f), 0, 0, 200, 90, TextAnchor.MiddleCenter); _stop = Ui.Click(st.transform, "Btn_CarStop", 0, 0, 200, 90, () => { _s.Nav.Stop(); _s.Redraw(); });
            var pk = Ui.Rounded(_mapPage, "Pick", Card, 24, PH - 134, PW - 48, 110, 30); _pickCard = pk.gameObject; Sign(pk.transform, "pin", Color.white, 24, 24, 62); _pickText = Ui.Label(pk.transform, "", "Bold", 33, Color.white, 106, 14, 760, 44, TextAnchor.MiddleLeft); _pickMore = Ui.Label(pk.transform, "", "Regular", 27, Mild, 106, 57, 760, 38, TextAnchor.MiddleLeft); var no = Ui.Rounded(pk.transform, "No", Faint, PW - 48 - 374, 10, 120, 90, 26); Sign(no.transform, "close", Color.white, 40, 25, 40); Ui.Click(no.transform, "Btn_CarNo", 0, 0, 120, 90, () => { Pick = null; _s.Redraw(); }); GoKey(pk.transform, "Btn_CarGo", PW - 48 - 244, 10, 230, () => { if (Pick.HasValue) _s.Nav.GoTo(Pick.Value.x, Pick.Value.y, _pickName); Pick = null; _s.Mode = CarScreen.Look.Whole; _s.Redraw(); });
        }
        Image Key(string sign, float y, Action act) { var b = Ui.Rounded(_mapPage, "Key_" + sign, Card, PW - 124, y, 100, 100, 28); var s = Sign(b.transform, sign, Color.white, 27, 27, 46); Ui.Click(b.transform, "Btn_CarMap_" + sign, 0, 0, 100, 100, act); return s; }
        static void GoKey(Transform p, string name, float x, float y, float w, Action act) { var g = Ui.Rounded(p, "Go", Brand.Gold, x, y, w, 90, 26); Ui.Label(g.transform, "Go", "ExtraBold", 36, Brand.Ink, 0, 0, w, 90, TextAnchor.MiddleCenter); Ui.Click(g.transform, name, 0, 0, w, 90, act); }

        void Drag(Vector2 from, Vector2 to) { var p = _s.Paint; if (_s.Mode != CarScreen.Look.Free) Loose(); if (p.Ground(from, out float ax, out float az) && p.Ground(to, out float bx, out float bz)) { _s.Free.X += ax - bx; _s.Free.Z += az - bz; } _s.Redraw(); }
        /// <summary>Lets go of the car: from now on the map stays flat, north up, where the player puts it.</summary>
        void Loose() { var v = _s.Paint.View; if (v.TiltDeg > 1f) { v.TiltDeg = 0f; v.HeadingDeg = 0f; v.Height = Mathf.Max(400f, v.Height * 2.4f); } _s.Free = v; _s.Mode = CarScreen.Look.Free; _s.Paint.Draw(v, _s.Nav.Plan != null ? _s.Nav.Guide.S : -1f); }
        void Scale(float k) { if (_s.Mode == CarScreen.Look.Whole) Loose(); if (_s.Mode == CarScreen.Look.Follow) _s.Zoom = Mathf.Clamp(_s.Zoom * k, 0.5f, 8f); else { var m = _s.Nav.Map; _s.Free.Height = Mathf.Clamp(_s.Free.Height * k, 150f, Mathf.Max(2000f, Mathf.Max(m.MaxX - m.MinX, m.MaxZ - m.MinZ) * 1.7f)); } _s.Redraw(); }
        void Tap(Vector2 at)
        {
            if (!_s.Nav.CanChoose || !_s.Paint.Ground(at, out float x, out float z)) return; float reach = Mathf.Max(18f, _s.Paint.View.Height * 0.035f), best = reach * reach; MapPlace on = null; foreach (var p in _s.Nav.Map.Places) { float d = (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z); if (d < best) { best = d; on = p; } }
            _pickName = on != null ? on.Name : _s.Nav.RoadAt(x, z); if (on == null && _pickName.Length == 0) _pickName = "This place"; Pick = on != null ? new Vector2(on.X, on.Z) : new Vector2(x, z); string road = on != null ? _s.Nav.RoadAt(on.X, on.Z) : ""; _pickText.name = _pickMore.name = ""; CarGlance.Fit(_pickText, _pickName, 860f); CarGlance.Fit(_pickMore, NavWords.Metres(Straight(Pick.Value)) + " from here" + (road.Length > 0 ? "  \u00b7  " + road : ""), 860f); _s.Redraw();
        }
        float Straight(Vector2 p) { var v = _s.Drive.Vehicle; return v == null ? 0f : new Vector2(v.transform.position.x - p.x, v.transform.position.z - p.y).magnitude; }

        // ------------------------------------------------------------------ places
        void Title(string s, string more) { Ui.Label(_page, s, "ExtraBold", 48, Color.white, 40, 28, 700, 62, TextAnchor.MiddleLeft); if (!string.IsNullOrEmpty(more)) Ui.Label(_page, more, "Regular", 27, Mild, 42, 88, 1000, 36, TextAnchor.MiddleLeft); }

        void BuildPlaces()
        {
            bool free = _s.Nav.CanChoose; Title("Places", free ? "The nearest ones first" : _s.Nav.For == NavFor.Race ? "The race has its own finish line" : "Your " + (_s.Nav.For == NavFor.Bus ? "bus route" : "job") + " leads the way now"); int n = Kinds.Length; bool friends = false; foreach (var a in NetworkVehicle.Active) if (!a.IsMine && a.Shown != null) friends = true;
            var shown = new List<int>(); for (int i = 0; i < n; i++) { bool any = !_s.Nav.MapDone; foreach (var p in _s.Nav.Map.Places) if (p.Kind == Kinds[i].kind) { any = true; break; } if (any) shown.Add(i); } if (friends) shown.Add(n); int city = n + 1; var cities = _s.Nav.Cities(); if (cities.Count > 0) shown.Add(city); if (!shown.Contains(_kind)) _kind = shown.Count > 0 ? shown[0] : 0;      // only what this city has
            float kindStep = shown.Count > 12 ? 92f : 106f, kindTall = kindStep - 12f;      // seven rows still end above the music
            for (int c = 0; c < shown.Count; c++)
            {
                int k = shown[c]; bool on = _kind == k; float x = 40 + c % 2 * 236, y = 146 + c / 2 * kindStep; var b = Ui.Rounded(_page, "Kind", on ? Brand.Gold : Row, x, y, 224, kindTall, 24); Ui.Icon(b.transform, k == n ? "ic_people" : k == city ? "ic_road" : Kinds[k].icon, on ? Brand.Ink : Brand.Gold, 18, kindTall * 0.5f - 20f, 40); var t = Ui.Label(b.transform, k == n ? "Friends" : k == city ? "Cities" : Kinds[k].name, "SemiBold", 26, on ? Brand.Ink : Color.white, 70, 0, 150, kindTall, TextAnchor.MiddleLeft); if (t.preferredWidth > 148f) t.fontSize = 23; Ui.Click(b.transform, "Btn_CarKind_" + k, 0, 0, 224, kindTall, () => { _kind = k; Turn("places"); });
            }
            float lx = 544, lw = PW - lx - 40; int row = 0; float pitch = _kind == city ? 108f : 128f, tall = _kind == city ? 98f : 114f;
            void Line(string name, string more, Action go)
            {
                float y = 146 + row * pitch; var r = Ui.Rounded(_page, "Place", Row, lx, y, lw, tall, 26); CarGlance.Fit(Ui.Label(r.transform, "", "Bold", 32, Color.white, 28, tall * 0.5f - 41f, lw - 270, 44, TextAnchor.MiddleLeft), name, lw - 270); CarGlance.Fit(Ui.Label(r.transform, "", "Regular", 26, Mild, 28, tall * 0.5f + 3f, lw - 270, 36, TextAnchor.MiddleLeft), more, lw - 270); if (free) GoKey(r.transform, "Btn_CarPlace_" + row, lw - 192, tall * 0.5f - 45f, 180, go); row++;
            }
            if (_kind == n) { foreach (var a in NetworkVehicle.Active) if (row < 5 && !a.IsMine && a.Shown != null) { var who = a; var p = a.transform.position; Line(a.PlayerNameText.Replace('<', ' '), NavWords.Metres(Straight(new Vector2(p.x, p.z))) + " away  \u00b7  " + _s.Nav.RoadAt(p.x, p.z, "on the road"), () => { _s.Nav.Meet(who); Turn("map"); _s.Mode = CarScreen.Look.Whole; }); } return; }
            if (_kind == city)
            {   if (RoadPeople.Now != null) RoadPeople.Now.LoadCities();
                  // six fit; more of them come in fives, with a key to the next ones
                int five = cities.Count > 6 ? 5 : 6, pages = Mathf.Max(1, (cities.Count + five - 1) / five); if (_cityPage >= pages) _cityPage = 0;
                for (int i = _cityPage * five; i < cities.Count && row < five; i++) { var q = cities[i]; var c = q; int there = RoadPeople.PlayersIn(c.Route); Line(c.Name, Mathf.RoundToInt(c.Km) + " km  \u00b7  " + (there > 0 ? RoadPeople.Drivers(there) : c.By), () => { if (!_s.Nav.GoToCity(q.Route)) return; Turn("map"); _s.Mode = CarScreen.Look.Whole; }); }
                if (pages > 1) { var m = Ui.Rounded(_page, "More", Row, lx, 146 + 5 * pitch, lw, tall, 26); Ui.Label(m.transform, _cityPage + 1 < pages ? "More cities" : "The nearest again", "Bold", 32, Brand.Gold, 28, 0, lw - 200, tall, TextAnchor.MiddleLeft); Ui.Label(m.transform, (_cityPage + 1) + " of " + pages, "Regular", 26, Mild, lw - 172, 0, 144, tall, TextAnchor.MiddleRight); Ui.Click(m.transform, "Btn_CarCities", 0, 0, lw, tall, () => { _cityPage++; Turn("places"); }); }
                return;
            }
            var v = _s.Drive.Vehicle; if (v == null) return; var here = v.transform.position; foreach (var p in _s.Nav.Map.Near(Kinds[_kind].kind, here.x, here.z, 5)) { var q = p; string road = _s.Nav.RoadAt(p.X, p.Z); Line(p.Name, NavWords.Metres(Straight(new Vector2(p.X, p.Z))) + " away" + (road.Length > 0 ? "  \u00b7  " + road : ""), () => { _s.Nav.GoTo(q.X, q.Z, q.Name); Turn("map"); _s.Mode = CarScreen.Look.Whole; }); }
            if (row == 0) Ui.Paragraph(_page, _s.Nav.MapDone ? "There is none on this map." : "The map is still being drawn. It takes a few seconds.", "Regular", 30, Mild, lx, 160, lw, 90);
        }

        // ------------------------------------------------------------------ music
        void BuildMusic()
        {
            var m = _s.Music; if (m == null) { Title("Music", ""); return; } int own = 0; foreach (var s in m.Songs) if (s.Own) own++; Title("Music", m.Songs.Count == 0 ? "No songs yet" : (m.Songs.Count == 1 ? "1 song" : m.Songs.Count + " songs") + (own > 0 ? ", " + own + " of your own" : "")); _songs = m.Version;
            var add = Ui.Rounded(_page, "Own", Brand.Gold, PW - 460, 34, 420, 90, 28); Sign(add.transform, "plus", Brand.Ink, 28, 27, 36); Ui.Label(add.transform, "Play my own songs", "Bold", 30, Brand.Ink, 82, 0, 330, 90, TextAnchor.MiddleLeft); _chooser = add.rectTransform;
            const int most = 5; if (_first > Mathf.Max(0, m.Songs.Count - most)) _first = Mathf.Max(0, m.Songs.Count - most); float lw = 900;
            for (int i = 0; i < most && _first + i < m.Songs.Count; i++)
            {
                int k = _first + i; var s = m.Songs[k]; bool on = k == m.Index; float y = 146 + i * 114; var r = Ui.Rounded(_page, "Song", on ? new Color(0.976f, 0.710f, 0.129f, 0.16f) : Row, 40, y, lw, 102, 24); Sign(r.transform, on && m.Playing ? "pause" : "play", on ? Brand.Gold : Color.white, 30, 32, 38); CarGlance.Fit(Ui.Label(r.transform, "", "Bold", 30, on ? Brand.Gold : Color.white, 96, 12, lw - 230, 42, TextAnchor.MiddleLeft), s.Title, lw - 230); CarGlance.Fit(Ui.Label(r.transform, "", "Regular", 25, Mild, 96, 53, lw - 230, 34, TextAnchor.MiddleLeft), s.Artist, lw - 230); if (s.Seconds > 1f) Ui.Label(r.transform, SongNames.Time(s.Seconds), "SemiBold", 26, Mild, lw - 124, 0, 96, 102, TextAnchor.MiddleRight);
                Ui.Click(r.transform, "Btn_CarSong_" + i, 0, 0, s.Own ? lw - 110 : lw, 102, () => { if (k == m.Index) m.Toggle(); else m.Play(k); }); if (s.Own) { Sign(r.transform, "close", Mild, lw - 70, 36, 30); Ui.Click(r.transform, "Btn_CarSongOut_" + i, lw - 106, 0, 106, 102, () => m.Forget(k)); }
            }
            if (m.Songs.Count == 0) Ui.Paragraph(_page, "Touch \u201cPlay my own songs\u201d and choose the music on your phone or computer.", "Regular", 30, Mild, 42, 160, 860, 120);
            if (m.Songs.Count > most) { var up = Ui.Rounded(_page, "Up", Faint, 40, 722, 442, 70, 22); Ui.Label(up.transform, "Before", "SemiBold", 27, _first > 0 ? Color.white : Mild, 0, 0, 442, 70, TextAnchor.MiddleCenter); Ui.Click(up.transform, "Btn_CarSongsUp", 0, 0, 442, 70, () => { _first = Mathf.Max(0, _first - most); Turn("music"); }); var dn = Ui.Rounded(_page, "Down", Faint, 498, 722, 442, 70, 22); bool more = _first + most < m.Songs.Count; Ui.Label(dn.transform, "More", "SemiBold", 27, more ? Color.white : Mild, 0, 0, 442, 70, TextAnchor.MiddleCenter); Ui.Click(dn.transform, "Btn_CarSongsDown", 0, 0, 442, 70, () => { if (more) _first += most; Turn("music"); }); }
            float x = 976, w = PW - x - 40; var c = Ui.Rounded(_page, "Now", Card, x, 146, w, 560, 30); var disc = Ui.Rounded(c.transform, "Cover", new Color(0.13f, 0.115f, 0.075f), (w - 190) / 2f, 34, 190, 190, 34); Ui.Icon(disc.transform, "ic_music", Brand.Gold, 47, 47, 96); var tt = Ui.Label(c.transform, "", "Bold", 31, Color.white, 24, 238, w - 48, 44, TextAnchor.MiddleCenter); CarGlance.Fit(tt, m.Now != null ? m.Title : "Nothing playing", w - 48); CarGlance.Fit(Ui.Label(c.transform, "", "Regular", 25, Mild, 24, 280, w - 48, 34, TextAnchor.MiddleCenter), m.Artist, w - 48);
            _bar = Ui.Bar(c.transform, 30, 336, w - 60, 10, 0f, Brand.Gold); _at = Ui.Label(c.transform, "0:00", "SemiBold", 24, Mild, 30, 352, 120, 32); _len = Ui.Label(c.transform, "", "SemiBold", 24, Mild, w - 150, 352, 120, 32, TextAnchor.UpperRight);
            if (m.VolumeWorks) { Volume(c.transform, "minus", 24, 410, -10); Volume(c.transform, "plus", w - 114, 410, 10); Ui.Icon(c.transform, "ic_speaker", Color.white, w / 2f - 18, 414, 36); _volume = Ui.Bar(c.transform, 132, 466, w - 264, 12, SettingsStore.Current.Int("radio_volume") / 100f, Color.white); } else Ui.Paragraph(c.transform, "Use the buttons on your phone for the volume.", "Regular", 25, Mild, 30, 410, w - 60, 80, TextAnchor.UpperCenter);
            _trouble = Ui.Paragraph(_page, "", "Regular", 25, Mild, x, 722, w, 74, TextAnchor.UpperCenter); Say(_trouble, m.Trouble.Length > 0 ? m.Trouble : "Only you hear your own songs. They stay on your device.");
        }
        void Volume(Transform p, string sign, float x, float y, int by)
        {
            var b = Ui.Rounded(p, "Vol", Faint, x, y, 90, 90, 26); Sign(b.transform, sign, Color.white, 27, 27, 36); Ui.Click(b.transform, "Btn_CarVolume_" + sign, 0, 0, 90, 90, () => { var s = SettingsStore.Current.Clone(); int v = Mathf.Clamp(s.Int("radio_volume") + by, 0, 100); s.SetInt("radio_volume", v); SettingsStore.Save(s); Fill(_volume, PW - 976 - 40 - 264, v / 100f); });
        }

        // ------------------------------------------------------------------ the car
        void BuildCar()
        {
            var v = _s.Drive.Vehicle; if (v == null) return; Title(v.definition.displayName, ""); float w = 330, y = 122;
            Text Tile(float x, string head, out Image bar) { var c = Ui.Rounded(_page, "Tile", Row, x, y, w, 210, 28); Ui.Label(c.transform, head, "SemiBold", 27, Mild, 26, 20, w - 52, 38); var t = Ui.Label(c.transform, "", "ExtraBold", 62, Color.white, 26, 64, w - 52, 80, TextAnchor.MiddleLeft); bar = Ui.Bar(c.transform, 26, 166, w - 52, 14, 1f, Brand.Good); return t; }
            _kmh = Tile(40, SettingsEffect.SpeedUnit(RuntimeSettings.SpeedMph), out var none); none.gameObject.SetActive(false); none.transform.parent.Find("BarTrack").gameObject.SetActive(false); _gear = Ui.Label(_page, "", "Bold", 34, Brand.Gold, 66, y + 150, 250, 44, TextAnchor.MiddleLeft); _fuel = Tile(386, "Fuel", out _fuelBar); _cond = Tile(732, "Condition", out _condBar);
            float hx = 1078, hw = PW - hx - 40; Switch("Lights", hx, y, hw, () => v.SetLights(!v.LightsOn), out _lightsBack, out _lights); Switch("Hazard", hx, y + 110, hw, () => v.SetHazard(!v.Hazard), out _hazardBack, out _hazard);
            var k = Ui.Rounded(_page, "Job", Row, 40, 356, PW - 80, 416, 30); var t2 = k.transform; string head = "Free drive", big = "No job now", a = "Choose a place on the map and drive as you like.", b = ""; var nav = _s.Nav; var bus = _s.Hud.Bus; var job = _s.Drive.Job;
            if (nav.For == NavFor.Race) { var r = RaceSession.Now.Map; head = "Race"; big = r.Name; a = NavWords.Metres(r.LengthM) + ", " + r.Racers.Count + " cars"; }
            else if (bus != null && bus.Active) { head = "Bus route " + bus.Route.code; big = "Next stop: " + bus.NextStop.location.name; a = "Stop " + (bus.NextIndex + 1) + " of " + bus.Route.stops.Length + "  \u00b7  " + bus.State.Aboard + " of " + bus.Capacity + " passengers aboard"; b = "Fares so far: " + TripFormat.Money(bus.State.Revenue) + " coins"; }
            else if (job != null) { bool to = _s.Drive.Phase == JobPhase.ToDestination; head = "Your job " + job.code; big = (to ? "Deliver to " : "Pick up at ") + (to ? job.destination.name : job.origin.name); a = job.cargo_type + (to ? "" : "  \u00b7  then to " + job.destination.name); b = "Pays " + TripFormat.Money(job.reward) + " coins"; if (TrailerYard.Current != null && TrailerYard.Current.Wanted(out _, out var body)) big = "Fetch the " + body.ToLowerInvariant(); }
            else if (nav.Going) { head = "On the way"; big = nav.Goal; a = nav.Plan != null ? NavWords.Metres(nav.Guide.Left) + " to go" : "Finding the way"; }
            Ui.Label(t2, head, "SemiBold", 28, Brand.Gold, 32, 28, 900, 40); CarGlance.Fit(Ui.Label(t2, "", "ExtraBold", 46, Color.white, 32, 74, 1280, 60, TextAnchor.MiddleLeft), big, 1280); CarGlance.Fit(Ui.Label(t2, "", "Regular", 30, Mild, 32, 146, 1280, 44, TextAnchor.MiddleLeft), a, 1280); CarGlance.Fit(Ui.Label(t2, "", "SemiBold", 30, Color.white, 32, 200, 1280, 44, TextAnchor.MiddleLeft), b, 1280);
            var mp = Ui.Rounded(t2, "Show", Brand.Gold, 32, 296, 330, 90, 26); Ui.Label(mp.transform, "Show the map", "Bold", 31, Brand.Ink, 0, 0, 330, 90, TextAnchor.MiddleCenter); Ui.Click(mp.transform, "Btn_CarShowMap", 0, 0, 330, 90, () => Turn("map"));
        }
        void Switch(string name, float x, float y, float w, Action act, out Image back, out Text state) { back = Ui.Rounded(_page, "Switch", Row, x, y, w, 100, 28); Ui.Label(back.transform, name, "SemiBold", 29, Color.white, 26, 0, w - 52, 100, TextAnchor.MiddleLeft); state = Ui.Label(back.transform, "", "Bold", 29, Mild, 26, 0, w - 52, 100, TextAnchor.MiddleRight); Ui.Click(back.transform, "Btn_Car" + name, 0, 0, w, 100, () => { act(); _s.Redraw(); }); }

        // ------------------------------------------------------------------ the dock
        void BuildDock()
        {
            Ui.Flat(_panel, "Dock", Back, Rail, PH, PW, Dock); Ui.Flat(_panel, "Line", new Color(1f, 1f, 1f, 0.09f), Rail, PH, PW, 2); Ui.Flat(_panel, "Line2", new Color(1f, 1f, 1f, 0.09f), Rail - 2, 0, 2, H); var n = Ui.Rounded(_panel, "Note", new Color(0.13f, 0.115f, 0.075f), Rail + 24, PH + 20, 90, 90, 22); Ui.Icon(n.transform, "ic_music", Brand.Gold, 22, 22, 46);
            _song = Ui.Label(_panel, "", "Bold", 30, Color.white, Rail + 136, PH + 24, 480, 42, TextAnchor.MiddleLeft); _artist = Ui.Label(_panel, "", "Regular", 25, Mild, Rail + 136, PH + 66, 480, 36, TextAnchor.MiddleLeft); Ui.Click(_panel, "Btn_CarSong", Rail + 16, PH + 12, 600, 106, () => Turn("music"));
            var keys = Ui.Box(_panel, "Keys", Rail + 650, PH, 340, Dock); _musicKeys = keys.gameObject; Sign(keys, "back", Color.white, 38, 43, 44); Ui.Click(keys, "Btn_CarBack", 10, 15, 100, 100, () => _s.Music.Back()); var pl = Ui.Disc(keys, "Play", Brand.Gold, 122, 17, 96); _playSign = Sign(pl.transform, "play", Brand.Ink, 27, 27, 42); Ui.Click(keys, "Btn_CarPlay", 114, 9, 112, 112, () => { if (_s.Music.Songs.Count == 0) Turn("music"); else _s.Music.Toggle(); }); Sign(keys, "next", Color.white, 258, 43, 44); Ui.Click(keys, "Btn_CarNext", 230, 15, 100, 100, () => _s.Music.Next());
            _speed = Ui.Label(_panel, "", "ExtraBold", 56, Color.white, W - 330, PH, 180, Dock, TextAnchor.MiddleRight); _unit = Ui.Label(_panel, "", "SemiBold", 28, Mild, W - 138, PH + 8, 110, Dock, TextAnchor.MiddleLeft);
        }

        // ------------------------------------------------------------------ the words, a few times a second
        public void Tell(float hour, float fuel)
        {
            var nav = _s.Nav; var v = _s.Drive.Vehicle; var m = _s.Music; if (v == null) return; int kmh = Mathf.Max(0, Mathf.RoundToInt(SettingsEffect.SpeedFor(Mathf.Abs(v.MeterKmh), RuntimeSettings.SpeedMph))); Say(_speed, kmh.ToString()); Say(_unit, SettingsEffect.SpeedUnit(RuntimeSettings.SpeedMph));
            On(_musicKeys, m != null); if (m != null) { CarGlance.Fit(_song, m.Now != null ? m.Title : "Music", 480f); CarGlance.Fit(_artist, m.Now != null ? m.Artist : m.Songs.Count > 0 ? m.Songs.Count + " songs in your car" : "Play your own songs", 480f); _playSign.sprite = CarIcons.Get(m.Playing ? "pause" : "play"); }
            if (_tab == "map") TellMap(nav, hour);
            else if (_tab == "music" && m != null)
            {
                if (_songs != m.Version) Turn("music"); float l = m.Length, at = m.Seconds; Say(_at, SongNames.Time(at)); Say(_len, l > 1f ? SongNames.Time(l) : ""); Fill(_bar, PW - 976 - 40 - 60, l > 1f ? at / l : 0f);
                if (_chooser != null) { var c = new Vector3[4]; _chooser.GetWorldCorners(c); m.Chooser(new Rect(c[0].x / Screen.width, 1f - c[2].y / Screen.height, (c[2].x - c[0].x) / Screen.width, (c[2].y - c[0].y) / Screen.height)); }
            }
            else if (_tab == "car")
            {
                Say(_kmh, kmh.ToString()); Say(_gear, v.CurrentGear < 0 ? "Reverse" : v.CurrentGear == 0 ? "Neutral" : "Gear " + v.CurrentGear); Say(_fuel, Mathf.RoundToInt(fuel * 100f) + "%"); Fill(_fuelBar, 278, fuel); if (_fuelBar != null) _fuelBar.color = fuel < 0.15f ? Brand.Bad : Brand.Good; float c = 1f - v.damagePct / 100f; Say(_cond, Mathf.RoundToInt(c * 100f) + "%"); Fill(_condBar, 278, c); if (_condBar != null) _condBar.color = c < 0.4f ? Brand.Bad : Brand.Good;
                Say(_lights, v.LightsOn ? "On" : "Off"); Say(_hazard, v.Hazard ? "On" : "Off"); if (_lights != null) { _lights.color = v.LightsOn ? Brand.Gold : Mild; _hazard.color = v.Hazard ? Brand.Gold : Mild; }
            }
            else if (_tab == "people") TellPeople();
            else if (_tab == "places" && _known == 0 && nav.MapDone) Turn("places");
        }

        void TellMap(CarNav nav, float hour)
        {
            Say(_clock, CarScreen.Clock(hour)); var race = RaceSession.Now != null ? RaceSession.Now.Map : null; bool way = nav.Plan != null, turn = way || race != null, pick = Pick.HasValue; On(_turn, turn); On(_ask, !turn && nav.CanChoose); On(_pickCard, pick); On(_trip, !pick && (nav.Going || race != null)); On(_stop.transform.parent.gameObject, nav.For == NavFor.Player); On(_again, _s.Mode != CarScreen.Look.Follow || Mathf.Abs(_s.Zoom - 1f) > 0.01f); _wholeSign.color = _s.Mode == CarScreen.Look.Whole ? Brand.Gold : Color.white; bool then = false; string into = "";
            if (race != null) { int at = 1; for (int i = 0; i < race.Racers.Count; i++) if (race.Racers[i].IsPlayer) at = i + 1; _turnSign.sprite = CarIcons.Get("straight"); bool alone = race.Racers.Count < 2; Say(_far, alone ? "Solo" : NavWords.Ordinal(at)); Say(_what, alone ? "against the clock" : "of " + race.Racers.Count + " cars"); Say(_time, NavWords.Metres(race.ToGoM)); Say(_left, race.Name); CarGlance.Fit(_goal, "to the finish line", 720f); }
            else if (way)
            {
                var g = nav.Guide; var n = g.Next(out float m); _turnSign.sprite = CarIcons.Of(n); Say(_far, g.Arrived ? "Here" : n.Turn == NavTurn.UTurn ? "Now" : NavWords.Metres(m)); CarGlance.Fit(_what, n.Turn == NavTurn.Roundabout ? "Roundabout, " + NavWords.Ordinal(n.Exit) + " exit" : NavWords.Of(n), 306f); into = n.Turn == NavTurn.Arrive ? nav.Goal : string.IsNullOrEmpty(n.Road) ? "" : "into " + n.Road; then = g.Then(n, out var after) && !g.Arrived; if (then) { _thenSign.sprite = CarIcons.Of(after); }
                Say(_time, TripFormat.Eta(g.Seconds)); Say(_left, NavWords.Metres(g.Left) + (nav.City != null ? "  \u00b7  then " + Mathf.RoundToInt(nav.CityKm) + " km by road" : "  \u00b7  arrive " + CarScreen.Clock(hour + g.Seconds / 3600f))); CarGlance.Fit(_goal, nav.Goal, 720f);
            }
            else if (nav.Going) { Say(_time, nav.NoWay ? "No road" : "\u2026"); Say(_left, nav.NoWay ? "I cannot find a road there" : "Finding the way"); CarGlance.Fit(_goal, nav.Goal, 720f); }
            On(_then, then); On(_intoBox.gameObject, into.Length > 0); if (into.Length > 0) CarGlance.Fit(_into, into, 430f);
        }
    }

    /// <summary>Fingers and mouse on the big map: one drags it, two (or the wheel) bring it nearer or further, a short touch marks a place. Places are given as 0..1 from the bottom left of the map.</summary>
    public sealed class MapTouch : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IScrollHandler, IBeginDragHandler
    {
        public Action<Vector2, Vector2> Moved; public Action<Vector2> Tapped; public Action<float> Zoomed; public bool Busy => _down || _apart > 0f; bool _down, _dragged; float _apart, _at;
        Vector2 Place(Vector2 screen) { var rt = (RectTransform)transform; RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, null, out var p); var r = rt.rect; return new Vector2((p.x - r.xMin) / r.width, (p.y - r.yMin) / r.height); }
        public void OnPointerDown(PointerEventData e) { _down = true; _dragged = false; _at = Time.unscaledTime; }
        public void OnBeginDrag(PointerEventData e) => _dragged = true;
        public void OnDrag(PointerEventData e) { if (_apart > 0f || UnityEngine.Input.touchCount > 1) return; Moved?.Invoke(Place(e.position - e.delta), Place(e.position)); }
        public void OnPointerUp(PointerEventData e) { _down = false; if (!_dragged && _apart <= 0f && Time.unscaledTime - _at < 0.8f) Tapped?.Invoke(Place(e.position)); }
        public void OnScroll(PointerEventData e) { if (Mathf.Abs(e.scrollDelta.y) > 0.01f) Zoomed?.Invoke(e.scrollDelta.y > 0f ? 0.82f : 1.22f); }
        void Update()
        {
            if (UnityEngine.Input.touchCount == 2 && _down) { float d = (UnityEngine.Input.GetTouch(0).position - UnityEngine.Input.GetTouch(1).position).magnitude; if (_apart > 0f && d > 20f && Mathf.Abs(d - _apart) > 1f) Zoomed?.Invoke(Mathf.Clamp(_apart / d, 0.6f, 1.6f)); _apart = Mathf.Max(1f, d); _dragged = true; } else _apart = 0f;
        }
        void OnDisable() { _down = false; _apart = 0f; }
    }
}
