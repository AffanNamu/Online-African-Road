using System;
using System.Linq;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// The race garage (cars and trucks by class, engines, colours, wheels, selling) and the coins page, in the game's near-black, gold and white. It shows and spends what RaceBank gives it: the player's own account when the server
    /// has the race garage, otherwise test coins on this device. It takes no money: coin packs exist in the test shop only (docs/RACES.md).
    /// </summary>
    public sealed class RaceShop : MonoBehaviour
    {
        const string PurseKey = "aro.race.testpurse";
        static TestPurse _purse;
        /// <summary>The test purse of this device.</summary>
        public static TestPurse Purse { get => _purse ?? (_purse = TestPurse.Load(PlayerPrefs.GetString(PurseKey, ""))); set => _purse = value; }
        public static void Keep() { if (SmokeMode.RaceEvent != null || Purse.Real) return; PlayerPrefs.SetString(PurseKey, Purse.Save()); PlayerPrefs.Save(); }
        /// <summary>Days as they are counted in Nigeria.</summary>
        public static int Today => (int)(DateTime.UtcNow.AddHours(1) - new DateTime(2026, 1, 1)).TotalDays;
        public static string N(int coins) => coins.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        static readonly Color Back = new Color(0.031f, 0.032f, 0.038f, 1f), Tile = new Color(0.078f, 0.082f, 0.098f, 1f), Raised = new Color(0.125f, 0.130f, 0.152f, 1f), Line = new Color(1f, 1f, 1f, 0.10f), White = new Color(0.96f, 0.96f, 0.97f, 1f), Dim = new Color(0.50f, 0.52f, 0.57f, 1f);
        enum Part { Engine, Colour, Wheels }
        static readonly Color Chosen = new Color(0.17f, 0.135f, 0.05f, 1f);

        RaceSession _race; GameObject _root; RectTransform _stage, _page; ShowroomStage _show; bool _coins, _good, _busy, _selling; Part _part; VehicleStyle _try = new VehicleStyle(); string _shown; string _car = RacePrices.Starter, _msg; Text _toast; float _toastUntil;
        public bool IsOpen => _root != null && _root.activeSelf;

        public void Init(RaceSession race)
        {
            _race = race; var c = UIKit.CreateCanvas("RaceShop", 9); _root = c.gameObject; transform.SetParent(_root.transform, false); var back = new GameObject("Back", typeof(RectTransform), typeof(Image)); back.transform.SetParent(_root.transform, false);
            var rt = (RectTransform)back.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; back.GetComponent<Image>().color = Back;       // takes every click that hits nothing else
            var go = new GameObject("Stage", typeof(RectTransform), typeof(StageFitter)); go.transform.SetParent(_root.transform, false); _stage = (RectTransform)go.transform; _stage.anchorMin = _stage.anchorMax = _stage.pivot = new Vector2(0.5f, 0.5f); _stage.sizeDelta = new Vector2(1920f, 1080f);
            _root.SetActive(false); RaceBank.Changed += Arrived;
        }
        void Arrived() { if (this != null && IsOpen && !_busy) { if (!Purse.Owns(_car) || _part == Part.Engine) _try = Purse.Look(_car); Dress(); Draw(); } }

        public void Open(string car, bool coins)
        {
            if (RacePrices.Car(car) >= 0 && VehicleCatalog.Find(car) != null) _car = car; _coins = coins; _part = Part.Engine; _selling = false; _try = Purse.Look(_car); _msg = null; _root.SetActive(true);
            if (_show == null) { _show = ShowroomStage.Create(1100, 700); _show.transform.position = new Vector3(200f, 0f, 0f); _show.Studio(); }      // beside the Garage page's own room, never in it
            _show.Enter(); Load(); Draw(); Debug.Log($"[Shop] open page={(coins ? "coins" : "garage")} car={_car} coins={Purse.Coins}");
        }
        public void Close() { if (!IsOpen) return; if (_show != null) _show.Exit(); _root.SetActive(false); }
        void OnDestroy() { RaceBank.Changed -= Arrived; if (_show != null) Destroy(_show.gameObject); }

        void Update()
        {
            if (!IsOpen) return; if (!_coins && _show != null) _show.Tick(Time.unscaledDeltaTime);
            if (SmokeMode.ShopPhotos && UnityEngine.Input.GetKeyDown(KeyCode.N)) { var all = RaceEvents.Cars.Concat(RacePrices.Trucks).ToArray(); int at = Array.IndexOf(all, _car); if (at + 1 < all.Length) Pick(all[at + 1]); }
            if (_toast != null && _toast.text.Length > 0 && Time.unscaledTime > _toastUntil) _toast.text = "";
        }

        static string ClassName(EngineClass c) => c.Heavy ? c.Name : c.Name + " class";
        bool Heavy => RaceTune.Heavy(VehicleCatalog.Find(_car));
        void Load()
        {
            if (_show == null) return; if (_show.DefinitionId != _car || _show.State != ShowroomState.Ready) { _shown = null; if (_show.Load(_car)) { _show.Orbit.HomeDistance *= Heavy ? 0.80f : 0.66f; _show.Orbit.HomePitch = 9f; _show.Orbit.Reset(true); } }
            Dress();
        }
        /// <summary>The look being tried on, put on the car in the room at once: nothing is paid until the player says so.</summary>
        void Dress() { string look = _car + _try.Save(); if (_show == null || _show.State != ShowroomState.Ready || look == _shown || _show.Model == null) return; _shown = look; ARO.Vehicles.VehicleDresser.Apply(_show.Model.GetComponent<ARO.Vehicles.VehicleRig>(), _car, _try); _show.MarkDirty(); }
        void Pick(string id) { _car = id; _msg = null; _selling = false; _try = Purse.Look(id); Load(); Draw(); }
        void Show(Part p) { if (_part != p && _show != null && _show.State == ShowroomState.Ready) { if (p == Part.Wheels) _show.SetView(ViewPreset.Wheel); else if (_part == Part.Wheels || _show.InteriorView) _show.ResetCamera(); } _part = p; _msg = null; Draw(); Debug.Log("[Shop] part " + p); }
        void TryOn(Action<VehicleStyle> change) { _selling = false; change(_try); _msg = null; Dress(); Draw(); Debug.Log($"[Shop] trying {_car} {_try.Save()} price={VehicleStyles.Price(_car, Purse.Look(_car), _try)}"); }
        /// <summary>Buys or sells: one thing at a time, the answer in words. With an account the server is asked, so a second tap waits for the first answer.</summary>
        async void Do(Func<System.Threading.Tasks.Task<string>> act, string done)
        {
            if (_busy) return; _busy = true; string wrong; var asked = act(); if (!asked.IsCompleted) { _msg = "One moment..."; _good = true; _toastUntil = Time.unscaledTime + 30f; Draw(); }
            try { wrong = await asked; } catch (Exception e) { Debug.LogException(e); wrong = "That did not work. Try again."; } finally { _busy = false; }
            if (this == null) return; _selling = false; if (!Purse.Owns(_car) || wrong == null) _try = Purse.Look(_car); Say(wrong, done); if (IsOpen) Dress();
        }
        void Say(string error, string done) { _msg = error ?? done; _good = error == null; _toastUntil = Time.unscaledTime + 6f; if (error == null) Keep(); Debug.Log($"[Shop] {(error == null ? "ok" : "no")}: {_msg} coins={Purse.Coins}"); Draw(); }

        // ------------------------------------------------------------------------------------------------------------------ the page
        void Draw()
        {
            if (_page != null) Destroy(_page.gameObject); _page = Ui.Box(_stage, "Page", 0, 0, 1920, 1080); var p = _page;
            Ui.Label(p, _coins ? Purse.Real ? "Coins" : "Coin shop" : "Race garage", "ExtraBold", 42, White, 48, 38, 420, 56, TextAnchor.MiddleLeft); bool heavy = Heavy;
            Tab(p, "Cars", 440, 130, !_coins && !heavy, () => { bool was = Heavy; _coins = false; Pick(was ? RacePrices.Starter : _car); Debug.Log("[Shop] page cars"); }); Tab(p, "Trucks", 580, 160, !_coins && heavy, () => { bool was = Heavy; _coins = false; if (_part == Part.Wheels) _part = Part.Engine; Pick(was ? _car : RacePrices.StarterTruck); Debug.Log("[Shop] page trucks"); }); Tab(p, "Coins", 750, 130, _coins, () => { _coins = true; _msg = null; Draw(); Debug.Log("[Shop] page coins"); });
            var chip = Ui.Outlined(p, "Wallet", Tile, new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, 0.55f), 1330, 34, 330, 64, 32); Coin(chip.transform, 16, 15, 34); Ui.Label(chip.transform, N(Purse.Coins), "ExtraBold", 28, White, 62, 6, 150, 52, TextAnchor.MiddleLeft);
            Ui.Label(chip.transform, Purse.Real ? "coins" : "test coins", "SemiBold", 17, Brand.Muted, 206, 6, 104, 52, TextAnchor.MiddleRight);
            Btn(p, "Close", "Back to the race", 1680, 34, 192, 64, Raised, White, 18, () => _race.CloseShop());
            if (_coins) Coins(p); else Garage(p);
            _toast = Ui.Label(p, _msg != null && Time.unscaledTime < _toastUntil ? _msg : "", "Bold", 24, _good ? Brand.Good : Brand.Bad, 930, 38, 380, 56, TextAnchor.MiddleLeft); _toast.horizontalOverflow = HorizontalWrapMode.Wrap; _toast.fontSize = 20;
        }

        void Garage(RectTransform p)
        {
            var spec = VehicleCatalog.Find(_car); bool own = Purse.Owns(_car), heavy = Heavy; int now = own ? Purse.Stage(_car) : 0, hp = EngineUpgrades.PowerHp(spec, now); var cls = EngineClasses.Of(spec.Class, hp);
            Vehicles(p, heavy);

            // the car itself, in the round
            var raw = Ui.Photo(p, "Showroom", _show != null ? _show.Output : null, new Rect(0, 0, 1, 1), 452, 140, 880, 560, 22); raw.raycastTarget = true; var surf = raw.gameObject.AddComponent<ShowroomSurface>(); surf.Rect = raw.rectTransform;
            surf.Orbit = (x, y) => _show.OrbitBy(x, y); surf.Zoom = z => _show.ZoomBy(z); surf.Pan = (x, y) => { }; if (SmokeMode.ShopPhotos) return;
            var name = Ui.Label(p, RaceMenu.CarName(_car), "ExtraBold", heavy ? 34 : 44, White, 484, 160, 700, 56, TextAnchor.MiddleLeft); Ui.Drop(name); var sub = Ui.Label(p, hp + " hp, " + ClassName(cls), "SemiBold", 22, Brand.Gold, 484, 214, 600, 32, TextAnchor.MiddleLeft); Ui.Drop(sub);
            if (_show != null && _show.State == ShowroomState.Failed) Ui.Label(p, "The picture of this one could not be loaded.", "SemiBold", 22, Brand.Muted, 452, 400, 880, 40, TextAnchor.MiddleCenter);
            bool inside = _show != null && _show.InteriorView; Btn(p, "View", inside ? "See outside" : "Sit inside", 1130, 626, 178, 52, new Color(0.02f, 0.02f, 0.025f, 0.82f), White, 19, () => { if (_show.InteriorView) _show.ResetCamera(); else _show.SetView(ViewPreset.Interior); Draw(); Debug.Log("[Shop] view " + (_show.InteriorView ? "inside" : "outside")); });
            if (!inside) { var drag = Ui.Label(p, "Drag to turn it round", "SemiBold", 17, White, 484, 626, 400, 52, TextAnchor.MiddleLeft); Ui.Drop(drag); }

            Power(p, spec, now, hp);

            // what to change: engine, colour, wheels
            Ui.Rounded(p, "Parts", Tile, 1356, 140, 516, 58, 29); foreach (Part k in new[] { Part.Engine, Part.Colour, Part.Wheels }) { var part = k; float x = 1362 + (int)k * 168; bool on = _part == k; if (on) Ui.Rounded(p, "On", Raised, x, 146, 168, 46, 23); Ui.Label(p, k.ToString(), "Bold", 20, on ? Brand.Gold : Brand.Muted, x, 146, 168, 46, TextAnchor.MiddleCenter); Ui.Click(p, "Part_" + k, x, 146, 168, 46, () => Show(part)); }
            if (_part == Part.Engine) Engines(p, spec, own, now); else if (_part == Part.Colour) Colours(p); else Wheels(p, heavy);
            Act(p, own, hp, heavy);
        }

        /// <summary>The list on the left: every class with its vehicles, the weakest first.</summary>
        void Vehicles(RectTransform p, bool heavy)
        {
            var ids = heavy ? RacePrices.Trucks : RaceEvents.Cars.OrderBy(c => VehicleCatalog.Find(c).PowerKw).ToArray(); var classes = EngineClasses.All.Where(c => c.Heavy == heavy && ids.Any(i => EngineClasses.Of(VehicleCatalog.Find(i)) == c)).ToList();
            float gap = 6f, row = Mathf.Min(72f, (884f - classes.Count * 38f - ids.Length * gap) / ids.Length), y = 140f;
            foreach (var c in classes)
            {
                var here = ids.Where(i => EngineClasses.Of(VehicleCatalog.Find(i)) == c).ToArray(); var next = EngineClasses.All.FirstOrDefault(n => n.Heavy == heavy && n.FromHp > c.FromHp);
                Ui.Label(p, ClassName(c), "Bold", 18, new Color(c.R, c.G, c.B, 1f), 52, y, 200, 32, TextAnchor.MiddleLeft); Ui.Label(p, next == null ? c.FromHp + " hp and more" : c.FromHp == 0 ? "under " + next.FromHp + " hp" : c.FromHp + " to " + (next.FromHp - 1) + " hp", "SemiBold", 15, Dim, 224, y, 200, 32, TextAnchor.MiddleRight); y += 38f;
                foreach (var id in here)
                {
                    bool sel = id == _car, mine = Purse.Owns(id); int hp = EngineUpgrades.PowerHp(VehicleCatalog.Find(id), mine ? Purse.Stage(id) : 0); var t = Ui.Outlined(p, "Car_" + id, sel ? Chosen : Tile, sel ? Brand.Gold : Line, 48, y, 380, row, 15, sel ? 2.5f : 1.5f).transform;
                    string n = RaceMenu.CarName(id).Replace(" Light Truck", "").Replace(" Medium Truck", ""); Ui.Label(t, n, "Bold", n.Length > 20 ? 17 : 20, White, 20, row * 0.5f - 27f, 250, 28, TextAnchor.MiddleLeft); Ui.Label(t, hp + " hp", "SemiBold", 16, Brand.Muted, 20, row * 0.5f + 1f, 200, 24, TextAnchor.MiddleLeft);
                    if (mine) Ui.Label(t, "Yours", "Bold", 17, Brand.Good, 220, 0, 142, row, TextAnchor.MiddleRight); else Price(t, RacePrices.Car(id), 362, row / 2f, 18, White); var pick = id; Ui.Click(t, "Pick_" + id, 0, 0, 380, row, () => Pick(pick)); y += row + gap;
                }
            }
        }

        /// <summary>The engines, one step at a time.</summary>
        void Engines(RectTransform p, VehicleSpec spec, bool own, int now)
        {
            for (int s = 0; s < EngineUpgrades.All.Count; s++)
            {
                var e = EngineUpgrades.All[s]; bool fitted = own && s == now, had = own && s < now, next = own && s == now + 1; var t = Ui.Outlined(p, "Engine_" + s, next ? Chosen : Tile, next ? Brand.Gold : Line, 1356, 212 + s * 142, 516, 132, 18, next ? 2.5f : 1.5f).transform;
                Color ink = fitted || next ? White : Brand.Muted; Ui.Label(t, e.Name + " engine", "Bold", 24, ink, 24, 10, 300, 34, TextAnchor.MiddleLeft); Ui.Label(t, EngineUpgrades.PowerHp(spec, s) + " hp", "ExtraBold", 32, next ? Brand.Gold : ink, 292, 8, 200, 40, TextAnchor.MiddleRight);
                Ui.Label(t, s == 0 ? "The engine it came with" : "+" + Mathf.RoundToInt((e.Power - 1f) * 100f) + "% power. " + e.Note, "Regular", 17, Brand.Muted, 24, 44, 468, 26, TextAnchor.MiddleLeft); int price = RacePrices.Engine(_car, s);
                if (fitted) { Ui.Icon(t, "icon_check", Brand.Good, 24, 88, 22); Ui.Label(t, "Fitted", "Bold", 19, Brand.Good, 56, 81, 300, 36, TextAnchor.MiddleLeft); }
                else if (had) Ui.Label(t, "Replaced by a stronger one", "SemiBold", 18, Dim, 24, 81, 400, 36, TextAnchor.MiddleLeft);
                else if (next) { int st = s; BuyBtn(t, "Fit_" + s, price, 24, 76, 200, 46, () => Do(() => RaceBank.BuyEngine(_car, st), EngineUpgrades.Get(st).Name + " engine fitted: " + EngineUpgrades.PowerHp(spec, st) + " hp")); Ui.Label(t, "or drive about " + RacePrices.DrivingTime(price), "Regular", 16, Brand.Muted, 240, 76, 260, 46, TextAnchor.MiddleLeft); }
                else if (s == 0) Ui.Label(t, "Comes with it", "SemiBold", 18, Dim, 24, 81, 400, 36, TextAnchor.MiddleLeft);
                else { Price(t, price, 24, 99, 19, Brand.Muted, true); Ui.Label(t, own ? "after the " + EngineUpgrades.Get(s - 1).Name + " engine" : "once it is yours", "Regular", 16, Dim, 200, 81, 292, 36, TextAnchor.MiddleRight); }
            }
        }

        void Colours(RectTransform p)
        {
            var had = Purse.Look(_car); var t = Ui.Outlined(p, "Colours", Tile, Line, 1356, 212, 516, 558, 22).transform; Heading(t, "Body colour", 20, VehicleStyles.Paints, _try.Paint, had.Paint, id => VehicleStyles.PaintPrice(_car, id));
            Swatches(t, VehicleStyles.Paints, _try.Paint, had.Paint, 78, 5, id => TryOn(s => s.Paint = id)); Heading(t, "Windows", 366, VehicleStyles.Windows, _try.Windows, had.Windows, id => VehicleStyles.WindowsPrice(_car, id));
            Pills(t, VehicleStyles.Windows, _try.Windows, had.Windows, 424, 3, 58, id => TryOn(s => s.Windows = id));
        }

        void Wheels(RectTransform p, bool heavy)
        {
            var had = Purse.Look(_car); var t = Ui.Outlined(p, "Wheels", Tile, Line, 1356, 212, 516, 558, 22).transform; float y = 20;
            if (!heavy) { Heading(t, "Wheel design", 20, VehicleStyles.Wheels, _try.Wheels, had.Wheels, id => VehicleStyles.WheelsPrice(_car, id)); Pills(t, VehicleStyles.Wheels, _try.Wheels, had.Wheels, 78, 2, 58, id => TryOn(s => s.Wheels = id)); y = 306; }
            Heading(t, "Wheel colour", y, VehicleStyles.WheelPaints, _try.WheelPaint, had.WheelPaint, id => VehicleStyles.WheelPaintPrice(_car, id)); Swatches(t, VehicleStyles.WheelPaints, _try.WheelPaint, had.WheelPaint, y + 58, 4, id => TryOn(s => s.WheelPaint = id)); if (heavy) Ui.Paragraph(t, "Trucks and buses keep their own wheels, because the wheels carry the load.", "Regular", 17, Brand.Muted, 26, 300, 464, 60);
        }

        static void Heading(Transform t, string s, float y, System.Collections.Generic.IReadOnlyList<StyleChoice> from, string on, string had, Func<string, int> price)
        {
            var c = from.FirstOrDefault(x => x.Id == on); Ui.Label(t, s, "ExtraBold", 23, White, 26, y, 260, 40, TextAnchor.MiddleLeft); if (on == had) Ui.Label(t, on == "" ? "as it came" : c.Name, "SemiBold", 17, Brand.Muted, 250, y, 240, 40, TextAnchor.MiddleRight);
            else if (on == "") Ui.Label(t, "back to factory: free", "SemiBold", 17, Brand.Good, 250, y, 240, 40, TextAnchor.MiddleRight); else { Price(t, price(on), 490, y + 20, 18, White); Ui.Label(t, c.Name, "SemiBold", 17, Brand.Gold, 200, y, 190, 40, TextAnchor.MiddleRight); }
        }

        /// <summary>Round colours to tap: the first is the one it came with.</summary>
        static void Swatches(Transform t, System.Collections.Generic.IReadOnlyList<StyleChoice> from, string on, string had, float y0, int columns, Action<string> pick)
        {
            float step = 464f / columns, d = columns > 4 ? 72f : 80f, down = columns > 4 ? 92f : 98f;
            for (int i = 0; i <= from.Count; i++)
            {
                var c = i == 0 ? null : from[i - 1]; string id = c == null ? "" : c.Id; float x = 26 + (i % columns + 0.5f) * step - d / 2f, y = y0 + i / columns * down; if (id == on) Ui.Disc(t, "Ring", Brand.Gold, x - 6, y - 6, d + 12); if (id == on) Ui.Disc(t, "Gap", Tile, x - 2, y - 2, d + 4);
                Ui.Disc(t, "Rim", new Color(1f, 1f, 1f, 0.22f), x, y, d); VehicleStyles.TryHex(c == null ? "24262B" : c.Hex, out float r, out float g, out float b); Ui.Disc(t, "Colour", new Color(r, g, b, 1f), x + 2, y + 2, d - 4);
                if (c == null) Ui.Label(t, "As it\ncame", "Bold", 14, White, x, y, d, d, TextAnchor.MiddleCenter); else { Ui.Disc(t, "Shine", new Color(1f, 1f, 1f, 0.16f), x + d * 0.20f, y + d * 0.14f, d * 0.34f); if (id == had) Ui.Icon(t, "icon_check", r + g + b > 1.6f ? Brand.Ink : White, x + d * 0.34f, y + d * 0.34f, d * 0.32f); }
                var k = id; Ui.Click(t, "Colour_" + (id == "" ? "factory" : id), x, y, d, d, () => pick(k));
            }
        }

        static void Pills(Transform t, System.Collections.Generic.IReadOnlyList<StyleChoice> from, string on, string had, float y0, int columns, float h, Action<string> pick)
        {
            float w = (464f - (columns - 1) * 12f) / columns;
            for (int i = 0; i <= from.Count; i++)
            {
                var c = i == 0 ? null : from[i - 1]; string id = c == null ? "" : c.Id; float x = 26 + i % columns * (w + 12f), y = y0 + i / columns * (h + 12f); bool sel = id == on; var b = Ui.Outlined(t, "Pill_" + id, sel ? Chosen : Raised, sel ? Brand.Gold : Line, x, y, w, h, 16, sel ? 2.5f : 1.5f).transform;
                Ui.Label(b, c == null ? "As it came" : c.Name, "Bold", 18, sel ? White : Brand.Muted, 0, 0, w, h, TextAnchor.MiddleCenter); if (id == had && id != "") Ui.Icon(b, "icon_check", Brand.Good, w - 34, h / 2f - 10, 20); var k = id; Ui.Click(b, "Choose_" + (id == "" ? "factory" : id), 0, 0, w, h, () => pick(k));
            }
        }

        /// <summary>The one thing to do now: buy it, pay for the new look, or go.</summary>
        void Act(RectTransform p, bool own, int hp, bool heavy)
        {
            var act = Ui.Outlined(p, "Act", Tile, Line, 1356, 788, 516, 236, 22).transform; var had = Purse.Look(_car); string title, line; bool look = _part != Part.Engine && !_try.Same(had);
            if (_selling && own)
            {
                int back = Purse.SellPrice(_car); Ui.Label(act, "Sell it?", "ExtraBold", 27, White, 28, 24, 300, 38, TextAnchor.MiddleLeft); Price(act, back, 488, 43, 26, Brand.Gold); Ui.Label(act, "Its engine and its look go with it, for good.", "Regular", 19, Brand.Muted, 28, 64, 460, 30, TextAnchor.MiddleLeft); string sold = RaceMenu.CarName(_car);
                Btn(act, "Keep", "Keep it", 28, 128, 222, 80, Brand.Gold, Brand.Ink, 26, () => { _selling = false; Draw(); }); Btn(act, "SellNow", "Sell it", 266, 128, 222, 80, Raised, Brand.Bad, 26, () => Do(() => RaceBank.Sell(_car), sold + " sold: +" + N(back) + " coins")); return;
            }
            if (look && own)
            {
                int price = VehicleStyles.Price(_car, had, _try); title = "Like it?"; line = price == 0 ? "Back to the factory look costs nothing" : "Or drive about " + RacePrices.DrivingTime(price) + " to earn it"; void Pay() { var to = _try.Copy(); Do(() => RaceBank.BuyLook(_car, to), "Your new look is on"); }
                if (price == 0) Btn(act, "Look", "Change it back", 28, 128, 460, 80, Brand.Gold, Brand.Ink, 26, Pay); else BuyBtn(act, "Look", price, 28, 128, 460, 80, Pay); Ui.Label(act, "Undo", "Bold", 18, Brand.Muted, 380, 24, 108, 38, TextAnchor.MiddleRight); Ui.Click(act, "Undo", 380, 18, 118, 48, () => TryOn(s => { s.Paint = had.Paint; s.Windows = had.Windows; s.Wheels = had.Wheels; s.WheelPaint = had.WheelPaint; }));
            }
            else if (!own) { int price = RacePrices.Car(_car); title = "Make it yours"; line = look ? "First the vehicle, then its new look" : "Or drive about " + RacePrices.DrivingTime(price) + " to earn it"; BuyBtn(act, "BuyCar", price, 28, 128, 460, 80, () => Do(() => RaceBank.BuyCar(_car), "The " + RaceMenu.CarName(_car) + " is yours")); }
            else if (heavy) { title = "Ready to roll"; line = "Try it on the race ground"; Btn(act, "Drive", "Take it for a drive", 28, 128, 460, 80, Brand.Gold, Brand.Ink, 26, () => { var e = _race.TestDrive(_car); if (e != null) Say(e, null); }); }
            else
            {
                var best = RaceEvents.All.LastOrDefault(r => r.StrongestHp < hp); title = best != null ? "Ready for the " + best.Name : "Not strong enough yet"; line = best != null ? "First prize " + N(best.Prize) + " coins, once a day" : "The next engine wins the " + RaceEvents.All[0].Name;
                Btn(act, "Race", "Race this car", 28, 128, 460, 80, Brand.Gold, Brand.Ink, 28, () => _race.RaceFromShop(best ?? RaceEvents.All[0], _car));
            }
            if (own && !look && Purse.SellBlock(_car) != "")
            {
                Ui.Label(act, "Sell", "Bold", 18, Brand.Muted, 380, 24, 108, 38, TextAnchor.MiddleRight); Ui.Click(act, "Sell", 380, 12, 118, 56, () => { string no = _race.Drives(Purse.ServerId(_car)) ? "You are driving it now. Take another vehicle first." : Purse.SellBlock(_car); if (no != null) { Say(no, null); return; } _selling = true; _msg = null; Draw(); Debug.Log($"[Shop] sell {_car} for {Purse.SellPrice(_car)}?"); });
            }
            Ui.Label(act, title, "ExtraBold", 25, White, 28, 24, 356, 38, TextAnchor.MiddleLeft); Ui.Label(act, line, "Regular", 19, Brand.Muted, 28, 64, 460, 30, TextAnchor.MiddleLeft);
        }

        /// <summary>One line that says it all: the engine's power, and what every race takes (for trucks: where the classes begin).</summary>
        void Power(RectTransform p, VehicleSpec spec, int now, int hp)
        {
            bool heavy = RaceTune.Heavy(spec); float scale = heavy ? 1040f : 880f; var marks = heavy ? EngineClasses.All.Where(c => c.Heavy && c.FromHp > 0).Select(c => (name: c.Name, hp: c.FromHp, from: true)).ToList() : RaceEvents.All.Select(r => (name: r.Name, hp: r.StrongestHp, from: false)).ToList();
            var t = Ui.Outlined(p, "Power", Tile, Line, 452, 724, 880, 300, 22).transform; var beaten = RaceEvents.All.Where(r => r.StrongestHp < hp).ToList(); int ahead = now + 1 < EngineUpgrades.All.Count ? EngineUpgrades.PowerHp(spec, now + 1) : hp;
            Ui.Label(t, hp + " hp", "ExtraBold", 40, Brand.Gold, 32, 18, 230, 52, TextAnchor.MiddleLeft); Ui.Label(t, heavy ? EngineClasses.Of(spec.Class, hp).Name : beaten.Count == 0 ? "wins no race yet" : beaten.Count == RaceEvents.All.Count ? "wins every race" : "wins up to the " + beaten.Last().Name, "Bold", 24, White, 250, 18, 600, 52, TextAnchor.MiddleLeft);
            const float x0 = 36f, w = 808f, y = 126f, h = 26f; float At(float v) => w * Mathf.Clamp01(v / scale); Ui.Rounded(t, "Track", new Color(1f, 1f, 1f, 0.08f), x0, y, w, h, h / 2f); if (ahead > hp) Ui.Rounded(t, "Next", new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, 0.30f), x0, y, At(ahead), h, h / 2f); Ui.Rounded(t, "Now", Brand.Gold, x0, y, Mathf.Max(h, At(hp)), h, h / 2f);
            foreach (var r in marks)
            {
                float x = x0 + At(r.hp); bool ok = r.from ? hp >= r.hp : hp > r.hp; Ui.Flat(t, "Mark", White, x - 1.5f, y - 12f, 3f, h + 26f); int k = r.name.IndexOf(' '); Ui.Label(t, r.name.Substring(0, k) + "\n" + r.name.Substring(k + 1), "Bold", 17, ok ? White : Brand.Muted, x - 60f, y + 46f, 120f, 46f, TextAnchor.MiddleCenter);
                Ui.Label(t, (r.from ? "from " : "over ") + r.hp, "SemiBold", 15, ok ? Brand.Good : Dim, x - 60f, y + 94f, 120f, 22f, TextAnchor.MiddleCenter);
            }
            if (ahead > hp) Ui.Label(t, "the lighter part: " + ahead + " hp with the " + EngineUpgrades.Get(now + 1).Name + " engine", "Regular", 16, Brand.Muted, 440, 256, 404, 28, TextAnchor.MiddleRight);
        }

        void Coins(RectTransform p)
        {
            if (Purse.Real) Season(p); else for (int i = 0; i < CoinPacks.All.Count; i++)
            {
                var k = CoinPacks.All[i]; bool best = i == CoinPacks.All.Count - 1; var t = Ui.Outlined(p, "Pack_" + k.Id, best ? new Color(0.17f, 0.135f, 0.05f, 1f) : Tile, best ? Brand.Gold : Line, 48 + i * 461, 140, 441, 488, 24, best ? 2.5f : 1.5f).transform;
                Pile(t, i); Ui.Label(t, N(k.Coins), "ExtraBold", 54, White, 0, 222, 441, 66, TextAnchor.MiddleCenter); Ui.Label(t, "coins", "SemiBold", 20, Brand.Muted, 0, 284, 441, 28, TextAnchor.MiddleCenter);
                if (k.ExtraPercent > 0) { var tag = Ui.Rounded(t, "Extra", new Color(0.36f, 0.82f, 0.52f, 0.16f), 152, 322, 137, 34, 17); Ui.Label(tag.transform, k.ExtraPercent + "% more", "Bold", 17, Brand.Good, 0, 0, 137, 34, TextAnchor.MiddleCenter); }
                var pack = k; Btn(t, "Get", k.Naira, 32, 376, 377, 68, Brand.Gold, Brand.Ink, 30, () => Say(Purse.AddPack(pack, Today), N(pack.Coins) + " test coins added")); Ui.Label(t, k.Dollars + " outside Nigeria", "Regular", 17, Brand.Muted, 0, 448, 441, 28, TextAnchor.MiddleCenter);
            }

            var earn = Ui.Outlined(p, "Earn", Tile, Line, 48, 652, 902, 330, 24).transform; Ui.Label(earn, Purse.Real ? "Races pay every day" : "Or win them", "ExtraBold", 30, White, 32, 22, 500, 42, TextAnchor.MiddleLeft); Ui.Label(earn, "first prize, once a day", "Regular", 18, Brand.Muted, 500, 22, 370, 42, TextAnchor.MiddleRight);
            for (int i = 0; i < RaceEvents.All.Count; i++) { var r = RaceEvents.All[i]; float x = 32 + i % 2 * 426, y = 84 + i / 2 * 82; var row = Ui.Rounded(earn, "Prize", Raised, x, y, 412, 70, 14).transform; Ui.Icon(row, "ic_trophy", Brand.Gold, 18, 20, 30); Ui.Label(row, r.Name, "Bold", 21, White, 64, 0, 220, 70, TextAnchor.MiddleLeft); Price(row, r.Prize, 392, 35, 22, White); }
            Ui.Label(earn, "Every finished race also pays " + RacePrizes.TakingPart + " coins, up to " + RacePrizes.PaidRacesADay + " races a day.", "SemiBold", 18, White, 32, 254, 840, 28, TextAnchor.MiddleLeft); Ui.Label(earn, "Driving jobs pays about " + Mathf.RoundToInt(RacePrices.JobCoinsPerMinute) + " coins a minute.", "SemiBold", 18, White, 32, 284, 840, 28, TextAnchor.MiddleLeft);

            var free = Ui.Outlined(p, "Free", Tile, Line, 970, 652, 902, 330, 24).transform; Ui.Label(free, Purse.Real ? "What it leads to" : "You never have to pay", "ExtraBold", 30, White, 32, 22, 840, 42, TextAnchor.MiddleLeft);
            Ui.Label(free, Purse.Real ? "Racing 45 minutes a day" : "Racing 45 minutes a day, without buying coins", "Regular", 18, Brand.Muted, 32, 62, 840, 30, TextAnchor.MiddleLeft); string[] days = { "Day 1", "Day 9", "Day 32", "Day 62" };         // RaceShopTests.EverythingCanBeEarnedWithoutMoney, races only
            Ui.Rounded(free, "Road", new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, 0.45f), 116, 143, 670, 6, 3); for (int i = 0; i < 4; i++) { float x = 116 + 670f * i / 3f; Ui.Disc(free, "Stop", Brand.Gold, x - 17, 129, 34); Ui.Disc(free, "Hole", Tile, x - 9, 137, 18); Ui.Label(free, days[i], "ExtraBold", 24, White, x - 105, 176, 210, 34, TextAnchor.MiddleCenter); Ui.Label(free, "wins the\n" + RaceEvents.All[i].Name, "SemiBold", 17, Brand.Muted, x - 105, 212, 210, 46, TextAnchor.MiddleCenter); }
            if (!Purse.Real) Ui.Label(free, "One player can spend at most \u20A6" + N(CoinPacks.DayLimitKobo / 100) + " a day.", "SemiBold", 18, White, 32, 284, 840, 28, TextAnchor.MiddleLeft);
            Ui.Label(p, Purse.Real ? "Coins are earned by playing. They are for the game only and are never paid out as money." : "Test shop: no money is taken, and these are not real coins. Coins are for the game only and are never paid out as money.", "SemiBold", 19, Brand.Muted, 48, 1002, 1824, 34, TextAnchor.MiddleCenter);
        }

        /// <summary>What the time trials of a month pay, in the place where the test shop has its coin packs.</summary>
        void Season(RectTransform p)
        {
            string[] who = { "1st in your class", "2nd in your class", "3rd in your class", "4th to 10th" }; int[] rank = { 1, 2, 3, 4 };
            for (int i = 0; i < 4; i++)
            {
                bool best = i == 0; var t = Ui.Outlined(p, "Season_" + i, best ? Chosen : Tile, best ? Brand.Gold : Line, 48 + i * 461, 140, 441, 488, 24, best ? 2.5f : 1.5f).transform; Pile(t, 3 - i); Ui.Label(t, N(RaceSeasons.Prize(rank[i])), "ExtraBold", 54, White, 0, 222, 441, 66, TextAnchor.MiddleCenter); Ui.Label(t, "coins", "SemiBold", 20, Brand.Muted, 0, 284, 441, 28, TextAnchor.MiddleCenter);
                Ui.Label(t, who[i], "Bold", 26, best ? Brand.Gold : White, 0, 340, 441, 40, TextAnchor.MiddleCenter); if (best) Btn(t, "Trial", "Drive a time trial", 32, 396, 377, 64, Brand.Gold, Brand.Ink, 24, () => _race.OpenTrial()); else Ui.Label(t, "time trials of " + RaceSeasons.Name(RaceSeasons.Id(DateTime.UtcNow)), "Regular", 18, Brand.Muted, 0, 408, 441, 30, TextAnchor.MiddleCenter);
            }
        }

        // ------------------------------------------------------------------------------------------------------------------ pieces
        static void Tab(Transform p, string s, float x, float w, bool on, Action act) { Ui.Rounded(p, "Tab_" + s, on ? Raised : Color.clear, x, 38, w, 56, 28); Ui.Label(p, s, "Bold", 21, on ? Brand.Gold : Brand.Muted, x, 38, w, 56, TextAnchor.MiddleCenter); Ui.Click(p, "Go_" + s, x, 38, w, 56, act); }
        static void Btn(Transform p, string name, string s, float x, float y, float w, float h, Color back, Color ink, int size, Action act) { var b = Ui.Rounded(p, "Btn_" + name, back, x, y, w, h, Mathf.Min(18f, h / 2f)); Ui.Label(b.transform, s, "Bold", size, ink, 0, 0, w, h, TextAnchor.MiddleCenter); Ui.Click(b.transform, "Click_" + name, 0, 0, w, h, act); }
        static void BuyBtn(Transform p, string name, int coins, float x, float y, float w, float h, Action act)
        {
            bool can = Purse.Coins >= coins; var b = Ui.Rounded(p, "Btn_" + name, can ? Brand.Gold : Raised, x, y, w, h, Mathf.Min(18f, h / 2f)); int size = h > 60 ? 28 : 21; float c = size * 1.2f; var t = Ui.Label(b.transform, N(coins), "ExtraBold", size, can ? Brand.Ink : White, 0, 0, w, h, TextAnchor.MiddleCenter);
            float tw = t.preferredWidth, x0 = (w - tw - c - 10f) / 2f; ((RectTransform)t.transform).anchoredPosition = new Vector2((c + 10f) / 2f, 0f); Coin(b.transform, x0, (h - c) / 2f, c, can); Ui.Click(b.transform, "Click_" + name, 0, 0, w, h, act);
        }
        /// <summary>A price with a coin in front of it, ending at x (or starting there), its middle at y.</summary>
        static void Price(Transform p, int coins, float x, float y, int size, Color ink, bool fromLeft = false)
        {
            float c = size * 1.15f; var t = Ui.Label(p, N(coins), "Bold", size, ink, fromLeft ? x + c + 8f : x - 160f, y - 20f, 160f, 40f, fromLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight); Coin(p, fromLeft ? x : x - t.preferredWidth - c - 8f, y - c / 2f, c);
        }
        static readonly Color Edge = new Color(0.62f, 0.40f, 0.05f, 1f), Face = new Color(1.00f, 0.77f, 0.24f, 1f), Inner = new Color(0.86f, 0.58f, 0.09f, 1f);
        static void Coin(Transform p, float x, float y, float d, bool onGold = false) { Ui.Disc(p, "Coin", onGold ? Brand.Ink : Edge, x, y, d); Ui.Disc(p, "Face", Face, x + d * 0.07f, y + d * 0.05f, d * 0.86f); Ui.Disc(p, "Inner", Inner, x + d * 0.22f, y + d * 0.20f, d * 0.56f); }

        /// <summary>Coins seen from a little above, in stacks: a bigger pack is a bigger heap.</summary>
        static void Pile(Transform p, int size)
        {
            int[][] heap = { new[] { 4 }, new[] { 4, 7 }, new[] { 6, 10, 7 }, new[] { 6, 10, 13, 11, 7 } }; var h = heap[Mathf.Clamp(size, 0, 3)]; float w = h.Length > 3 ? 86f : 104f, step = w * 0.86f, x0 = 220.5f - (h.Length - 1) * step / 2f;
            var order = Enumerable.Range(0, h.Length).OrderByDescending(i => h[i]); foreach (int i in order)
            {
                float x = x0 + i * step - w / 2f, y = 176f - (h.Length > 1 ? (h.Length - 1 - Mathf.Abs(i * 2 - (h.Length - 1))) * 5f : 0f); Oval(p, new Color(0f, 0f, 0f, 0.35f), x - 6, y + 6, w + 12, w * 0.40f);
                for (int k = 0; k < h[i]; k++) { float yy = y - k * 11.5f, dx = ((i * 7 + k * 5) % 5 - 2) * 0.9f; Oval(p, Edge, x + dx, yy + 6f, w, w * 0.36f); Oval(p, k == h[i] - 1 ? Face : Color.Lerp(Edge, Face, 0.70f), x + dx, yy, w, w * 0.36f); if (k == h[i] - 1) { Oval(p, Inner, x + dx + w * 0.16f, yy + w * 0.06f, w * 0.68f, w * 0.24f); Oval(p, Face, x + dx + w * 0.21f, yy + w * 0.085f, w * 0.58f, w * 0.20f); } }
            }
        }
        static void Oval(Transform p, Color c, float x, float y, float w, float h) { var d = Ui.Disc(p, "Coin", c, x, y, w); d.rectTransform.sizeDelta = new Vector2(w, h); }
    }
}
