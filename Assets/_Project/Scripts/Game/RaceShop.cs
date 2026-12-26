using System;
using System.Linq;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// The race garage (cars and engines) and the coin shop, in the game's near-black, gold and white. A TEST SHOP: it spends test coins that live on this device (TestPurse), takes no money, and touches neither the
    /// player's real wallet nor the server. What a real shop needs is written in docs/RACES.md and waits for the owner.
    /// </summary>
    public sealed class RaceShop : MonoBehaviour
    {
        const string PurseKey = "aro.race.testpurse";
        static TestPurse _purse;
        /// <summary>The test purse of this device.</summary>
        public static TestPurse Purse { get => _purse ?? (_purse = TestPurse.Load(PlayerPrefs.GetString(PurseKey, ""))); set => _purse = value; }
        public static void Keep() { if (SmokeMode.RaceEvent != null) return; PlayerPrefs.SetString(PurseKey, Purse.Save()); PlayerPrefs.Save(); }
        /// <summary>Days as they are counted in Nigeria.</summary>
        public static int Today => (int)(DateTime.UtcNow.AddHours(1) - new DateTime(2026, 1, 1)).TotalDays;
        public static string N(int coins) => coins.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        static readonly Color Back = new Color(0.031f, 0.032f, 0.038f, 1f), Tile = new Color(0.078f, 0.082f, 0.098f, 1f), Raised = new Color(0.125f, 0.130f, 0.152f, 1f), Line = new Color(1f, 1f, 1f, 0.10f), White = new Color(0.96f, 0.96f, 0.97f, 1f), Dim = new Color(0.50f, 0.52f, 0.57f, 1f);
        const float ScaleHp = 880f;

        RaceSession _race; GameObject _root; RectTransform _stage, _page; ShowroomStage _show; bool _coins, _good; string _car = RacePrices.Starter, _msg; Text _toast; float _toastUntil;
        public bool IsOpen => _root != null && _root.activeSelf;

        public void Init(RaceSession race)
        {
            _race = race; var c = UIKit.CreateCanvas("RaceShop", 9); _root = c.gameObject; transform.SetParent(_root.transform, false); var back = new GameObject("Back", typeof(RectTransform), typeof(Image)); back.transform.SetParent(_root.transform, false);
            var rt = (RectTransform)back.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; back.GetComponent<Image>().color = Back;       // takes every click that hits nothing else
            var go = new GameObject("Stage", typeof(RectTransform), typeof(StageFitter)); go.transform.SetParent(_root.transform, false); _stage = (RectTransform)go.transform; _stage.anchorMin = _stage.anchorMax = _stage.pivot = new Vector2(0.5f, 0.5f); _stage.sizeDelta = new Vector2(1920f, 1080f);
            _root.SetActive(false);
        }

        public void Open(string car, bool coins)
        {
            if (Array.IndexOf(RaceEvents.Cars, car) >= 0) _car = car; _coins = coins; _msg = null; _root.SetActive(true);
            if (_show == null) { _show = ShowroomStage.Create(1100, 700); _show.transform.position = new Vector3(200f, 0f, 0f); }      // beside the Garage page's own room, never in it
            _show.Enter(); Load(); Draw(); Debug.Log($"[Shop] open page={(coins ? "coins" : "garage")} car={_car} coins={Purse.Coins}");
        }
        public void Close() { if (!IsOpen) return; if (_show != null) _show.Exit(); _root.SetActive(false); }
        void OnDestroy() { if (_show != null) Destroy(_show.gameObject); }

        void Update()
        {
            if (!IsOpen) return; if (!_coins && _show != null) _show.Tick(Time.unscaledDeltaTime);
            if (_toast != null && _toast.text.Length > 0 && Time.unscaledTime > _toastUntil) _toast.text = "";
        }

        void Load() { if (_show != null && (_show.DefinitionId != _car || _show.State != ShowroomState.Ready)) _show.Load(_car); }
        void Say(string error, string done) { _msg = error ?? done; _good = error == null; _toastUntil = Time.unscaledTime + 6f; if (error == null) Keep(); Debug.Log($"[Shop] {(error == null ? "ok" : "no")}: {_msg} coins={Purse.Coins}"); Draw(); }

        // ------------------------------------------------------------------------------------------------------------------ the page
        void Draw()
        {
            if (_page != null) Destroy(_page.gameObject); _page = Ui.Box(_stage, "Page", 0, 0, 1920, 1080); var p = _page;
            Ui.Label(p, _coins ? "Coin shop" : "Race garage", "ExtraBold", 42, White, 48, 38, 420, 56, TextAnchor.MiddleLeft);
            Tab(p, "Cars and engines", 470, 268, !_coins, () => { _coins = false; _msg = null; Load(); Draw(); Debug.Log("[Shop] page garage"); }); Tab(p, "Coins", 750, 150, _coins, () => { _coins = true; _msg = null; Draw(); Debug.Log("[Shop] page coins"); });
            var chip = Ui.Outlined(p, "Wallet", Tile, new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, 0.55f), 1330, 34, 330, 64, 32); Coin(chip.transform, 16, 15, 34); Ui.Label(chip.transform, N(Purse.Coins), "ExtraBold", 28, White, 62, 6, 150, 52, TextAnchor.MiddleLeft);
            Ui.Label(chip.transform, "test coins", "SemiBold", 17, Brand.Muted, 206, 6, 104, 52, TextAnchor.MiddleRight);
            Btn(p, "Close", "Back to the race", 1680, 34, 192, 64, Raised, White, 18, () => _race.CloseShop());
            if (_coins) Coins(p); else Garage(p);
            _toast = Ui.Label(p, _msg != null && Time.unscaledTime < _toastUntil ? _msg : "", "Bold", 24, _good ? Brand.Good : Brand.Bad, 930, 38, 380, 56, TextAnchor.MiddleLeft); _toast.horizontalOverflow = HorizontalWrapMode.Wrap; _toast.fontSize = 20;
        }

        void Garage(RectTransform p)
        {
            var spec = VehicleCatalog.Find(_car); bool own = Purse.Owns(_car); int now = own ? Purse.Stage(_car) : 0, hp = EngineUpgrades.PowerHp(spec, now);
            // the cars, the weakest first
            var cars = RaceEvents.Cars.OrderBy(c => VehicleCatalog.Find(c).PowerKw).ToArray();
            for (int i = 0; i < cars.Length; i++)
            {
                string id = cars[i]; bool sel = id == _car, mine = Purse.Owns(id); float y = 140 + i * 88.8f; var t = Ui.Outlined(p, "Car_" + id, sel ? new Color(0.17f, 0.135f, 0.05f, 1f) : Tile, sel ? Brand.Gold : Line, 48, y, 380, 80, 16, sel ? 2.5f : 1.5f).transform;
                Ui.Label(t, RaceMenu.CarName(id), "Bold", 21, White, 20, 12, 230, 28, TextAnchor.MiddleLeft); Ui.Label(t, EngineUpgrades.PowerHp(VehicleCatalog.Find(id), mine ? Purse.Stage(id) : 0) + " hp", "SemiBold", 17, Brand.Muted, 20, 42, 200, 24, TextAnchor.MiddleLeft);
                if (mine) Ui.Label(t, "Yours", "Bold", 18, Brand.Good, 220, 0, 140, 80, TextAnchor.MiddleRight); else Price(t, RacePrices.Car(id), 360, 40, 19, White);
                Ui.Click(t, "Pick_" + id, 0, 0, 380, 80, () => { _car = id; _msg = null; Load(); Draw(); });
            }

            // the car itself, in the round
            var raw = Ui.Photo(p, "Showroom", _show != null ? _show.Output : null, new Rect(0, 0, 1, 1), 452, 140, 880, 560, 22); raw.raycastTarget = true; var surf = raw.gameObject.AddComponent<ShowroomSurface>(); surf.Rect = raw.rectTransform;
            surf.Orbit = (x, y) => _show.OrbitBy(x, y); surf.Zoom = z => _show.ZoomBy(z); surf.Pan = (x, y) => { };
            var name = Ui.Label(p, RaceMenu.CarName(_car), "ExtraBold", 44, White, 484, 160, 600, 56, TextAnchor.MiddleLeft); Ui.Drop(name); var sub = Ui.Label(p, own ? hp + " hp, " + EngineUpgrades.Get(now).Name.ToLowerInvariant() + " engine" : hp + " hp as it comes", "SemiBold", 22, Brand.Gold, 484, 214, 600, 32, TextAnchor.MiddleLeft); Ui.Drop(sub);
            if (_show != null && _show.State == ShowroomState.Failed) Ui.Label(p, "The picture of this car could not be loaded.", "SemiBold", 22, Brand.Muted, 452, 400, 880, 40, TextAnchor.MiddleCenter);
            bool inside = _show != null && _show.InteriorView; Btn(p, "View", inside ? "See outside" : "Sit inside", 1130, 626, 178, 52, new Color(0.02f, 0.02f, 0.025f, 0.82f), White, 19, () => { if (_show.InteriorView) _show.ResetCamera(); else _show.SetView(ViewPreset.Interior); Draw(); Debug.Log("[Shop] view " + (_show.InteriorView ? "inside" : "outside")); });
            if (!inside) Ui.Label(p, "Drag to turn the car", "Regular", 17, Brand.Muted, 484, 626, 400, 52, TextAnchor.MiddleLeft);

            Power(p, spec, now, hp);

            // the engines, one step at a time
            for (int s = 0; s < EngineUpgrades.All.Count; s++)
            {
                var e = EngineUpgrades.All[s]; bool fitted = own && s == now, had = own && s < now, next = own && s == now + 1; var t = Ui.Outlined(p, "Engine_" + s, next ? new Color(0.17f, 0.135f, 0.05f, 1f) : Tile, next ? Brand.Gold : Line, 1356, 140 + s * 162, 516, 150, 18, next ? 2.5f : 1.5f).transform;
                Color ink = fitted || next ? White : Brand.Muted; Ui.Label(t, e.Name + " engine", "Bold", 25, ink, 24, 16, 300, 34, TextAnchor.MiddleLeft); Ui.Label(t, EngineUpgrades.PowerHp(spec, s) + " hp", "ExtraBold", 34, next ? Brand.Gold : ink, 292, 12, 200, 42, TextAnchor.MiddleRight);
                Ui.Label(t, s == 0 ? e.Note : "+" + Mathf.RoundToInt((e.Power - 1f) * 100f) + "% power. " + e.Note, "Regular", 17, Brand.Muted, 24, 52, 468, 26, TextAnchor.MiddleLeft); int price = RacePrices.Engine(_car, s);
                if (fitted) { Ui.Icon(t, "icon_check", Brand.Good, 24, 99, 22); Ui.Label(t, "In your car", "Bold", 19, Brand.Good, 56, 92, 300, 36, TextAnchor.MiddleLeft); }
                else if (had) Ui.Label(t, "Replaced by a stronger one", "SemiBold", 18, Dim, 24, 92, 400, 36, TextAnchor.MiddleLeft);
                else if (next) { int st = s; BuyBtn(t, "Fit_" + s, price, 24, 88, 200, 48, () => Say(Purse.BuyEngine(_car, st), EngineUpgrades.Get(st).Name + " engine fitted: " + EngineUpgrades.PowerHp(spec, st) + " hp")); Ui.Label(t, "or drive about " + RacePrices.DrivingTime(price), "Regular", 16, Brand.Muted, 240, 88, 260, 48, TextAnchor.MiddleLeft); }
                else if (s == 0) Ui.Label(t, "Comes with the car", "SemiBold", 18, Dim, 24, 92, 400, 36, TextAnchor.MiddleLeft);
                else { Price(t, price, 24, 110, 19, Brand.Muted, true); Ui.Label(t, own ? "after the " + EngineUpgrades.Get(s - 1).Name + " engine" : "once the car is yours", "Regular", 16, Dim, 200, 92, 292, 36, TextAnchor.MiddleRight); }
            }

            // what to do now
            var act = Ui.Outlined(p, "Act", Tile, Line, 1356, 788, 516, 236, 22).transform;
            if (own)
            {
                var best = RaceEvents.All.LastOrDefault(r => r.StrongestHp < hp); Ui.Label(act, best != null ? "Ready for the " + best.Name : "Not strong enough yet", "ExtraBold", 27, White, 28, 24, 460, 38, TextAnchor.MiddleLeft);
                Ui.Label(act, best != null ? "First prize " + N(best.Prize) + " coins, once a day" : "The next engine wins the " + RaceEvents.All[0].Name, "Regular", 19, Brand.Muted, 28, 64, 460, 30, TextAnchor.MiddleLeft); Btn(act, "Race", "Race this car", 28, 128, 460, 80, Brand.Gold, Brand.Ink, 28, () => _race.RaceFromShop(best ?? RaceEvents.All[0], _car));
            }
            else
            {
                int price = RacePrices.Car(_car); Ui.Label(act, "Make it yours", "ExtraBold", 27, White, 28, 24, 460, 38, TextAnchor.MiddleLeft); Ui.Label(act, "Or drive about " + RacePrices.DrivingTime(price) + " to earn it", "Regular", 19, Brand.Muted, 28, 64, 460, 30, TextAnchor.MiddleLeft);
                BuyBtn(act, "BuyCar", price, 28, 128, 460, 80, () => { string e = Purse.BuyCar(_car); Say(e, "The " + RaceMenu.CarName(_car) + " is yours"); });
            }
        }

        /// <summary>One line that says it all: the engine's power, and what every race takes.</summary>
        void Power(RectTransform p, VehicleSpec spec, int now, int hp)
        {
            var t = Ui.Outlined(p, "Power", Tile, Line, 452, 724, 880, 300, 22).transform; var beaten = RaceEvents.All.Where(r => r.StrongestHp < hp).ToList(); int ahead = now + 1 < EngineUpgrades.All.Count ? EngineUpgrades.PowerHp(spec, now + 1) : hp;
            Ui.Label(t, hp + " hp", "ExtraBold", 40, Brand.Gold, 32, 18, 230, 52, TextAnchor.MiddleLeft); Ui.Label(t, beaten.Count == 0 ? "wins no race yet" : beaten.Count == RaceEvents.All.Count ? "wins every race" : "wins up to the " + beaten.Last().Name, "Bold", 24, White, 250, 18, 600, 52, TextAnchor.MiddleLeft);
            const float x0 = 36f, w = 808f, y = 126f, h = 26f; float At(float v) => w * Mathf.Clamp01(v / ScaleHp); Ui.Rounded(t, "Track", new Color(1f, 1f, 1f, 0.08f), x0, y, w, h, h / 2f); if (ahead > hp) Ui.Rounded(t, "Next", new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, 0.30f), x0, y, At(ahead), h, h / 2f); Ui.Rounded(t, "Now", Brand.Gold, x0, y, Mathf.Max(h, At(hp)), h, h / 2f);
            foreach (var r in RaceEvents.All)
            {
                float x = x0 + At(r.StrongestHp); bool ok = hp > r.StrongestHp; Ui.Flat(t, "Mark", White, x - 1.5f, y - 12f, 3f, h + 26f); int k = r.Name.IndexOf(' '); Ui.Label(t, r.Name.Substring(0, k) + "\n" + r.Name.Substring(k + 1), "Bold", 17, ok ? White : Brand.Muted, x - 60f, y + 46f, 120f, 46f, TextAnchor.MiddleCenter);
                Ui.Label(t, "over " + r.StrongestHp, "SemiBold", 15, ok ? Brand.Good : Dim, x - 60f, y + 94f, 120f, 22f, TextAnchor.MiddleCenter);
            }
            if (ahead > hp) Ui.Label(t, "the lighter part: " + ahead + " hp with the " + EngineUpgrades.Get(now + 1).Name + " engine", "Regular", 16, Brand.Muted, 440, 256, 404, 28, TextAnchor.MiddleRight);
        }

        void Coins(RectTransform p)
        {
            for (int i = 0; i < CoinPacks.All.Count; i++)
            {
                var k = CoinPacks.All[i]; bool best = i == CoinPacks.All.Count - 1; var t = Ui.Outlined(p, "Pack_" + k.Id, best ? new Color(0.17f, 0.135f, 0.05f, 1f) : Tile, best ? Brand.Gold : Line, 48 + i * 461, 140, 441, 488, 24, best ? 2.5f : 1.5f).transform;
                Pile(t, i); Ui.Label(t, N(k.Coins), "ExtraBold", 54, White, 0, 222, 441, 66, TextAnchor.MiddleCenter); Ui.Label(t, "coins", "SemiBold", 20, Brand.Muted, 0, 284, 441, 28, TextAnchor.MiddleCenter);
                if (k.ExtraPercent > 0) { var tag = Ui.Rounded(t, "Extra", new Color(0.36f, 0.82f, 0.52f, 0.16f), 152, 322, 137, 34, 17); Ui.Label(tag.transform, k.ExtraPercent + "% more", "Bold", 17, Brand.Good, 0, 0, 137, 34, TextAnchor.MiddleCenter); }
                var pack = k; Btn(t, "Get", k.Naira, 32, 376, 377, 68, Brand.Gold, Brand.Ink, 30, () => Say(Purse.AddPack(pack, Today), N(pack.Coins) + " test coins added")); Ui.Label(t, k.Dollars + " outside Nigeria", "Regular", 17, Brand.Muted, 0, 448, 441, 28, TextAnchor.MiddleCenter);
            }

            var earn = Ui.Outlined(p, "Earn", Tile, Line, 48, 652, 902, 330, 24).transform; Ui.Label(earn, "Or win them", "ExtraBold", 30, White, 32, 22, 500, 42, TextAnchor.MiddleLeft); Ui.Label(earn, "first prize, once a day", "Regular", 18, Brand.Muted, 500, 22, 370, 42, TextAnchor.MiddleRight);
            for (int i = 0; i < RaceEvents.All.Count; i++) { var r = RaceEvents.All[i]; float x = 32 + i % 2 * 426, y = 84 + i / 2 * 82; var row = Ui.Rounded(earn, "Prize", Raised, x, y, 412, 70, 14).transform; Ui.Icon(row, "ic_trophy", Brand.Gold, 18, 20, 30); Ui.Label(row, r.Name, "Bold", 21, White, 64, 0, 220, 70, TextAnchor.MiddleLeft); Price(row, r.Prize, 392, 35, 22, White); }
            Ui.Label(earn, "Every finished race also pays " + RacePrizes.TakingPart + " coins, up to " + RacePrizes.PaidRacesADay + " races a day.", "SemiBold", 18, White, 32, 254, 840, 28, TextAnchor.MiddleLeft); Ui.Label(earn, "Driving jobs pays about " + Mathf.RoundToInt(RacePrices.JobCoinsPerMinute) + " coins a minute.", "SemiBold", 18, White, 32, 284, 840, 28, TextAnchor.MiddleLeft);

            var free = Ui.Outlined(p, "Free", Tile, Line, 970, 652, 902, 330, 24).transform; Ui.Label(free, "You never have to pay", "ExtraBold", 30, White, 32, 22, 840, 42, TextAnchor.MiddleLeft);
            Ui.Label(free, "Racing 45 minutes a day, without buying coins", "Regular", 18, Brand.Muted, 32, 62, 840, 30, TextAnchor.MiddleLeft); string[] days = { "Day 1", "Day 9", "Day 32", "Day 60" };         // RaceShopTests.EverythingCanBeEarnedWithoutMoney, races only
            Ui.Rounded(free, "Road", new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, 0.45f), 116, 143, 670, 6, 3); for (int i = 0; i < 4; i++) { float x = 116 + 670f * i / 3f; Ui.Disc(free, "Stop", Brand.Gold, x - 17, 129, 34); Ui.Disc(free, "Hole", Tile, x - 9, 137, 18); Ui.Label(free, days[i], "ExtraBold", 24, White, x - 105, 176, 210, 34, TextAnchor.MiddleCenter); Ui.Label(free, "wins the\n" + RaceEvents.All[i].Name, "SemiBold", 17, Brand.Muted, x - 105, 212, 210, 46, TextAnchor.MiddleCenter); }
            Ui.Label(free, "One player can spend at most \u20A6" + N(CoinPacks.DayLimitKobo / 100) + " a day.", "SemiBold", 18, White, 32, 284, 840, 28, TextAnchor.MiddleLeft);
            Ui.Label(p, "Test shop: no money is taken, and these are not real coins. Coins are for the game only and are never paid out as money.", "SemiBold", 19, Brand.Muted, 48, 1002, 1824, 34, TextAnchor.MiddleCenter);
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
