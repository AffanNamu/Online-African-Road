using System.Linq;
using ARO.Multiplayer;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// In-drive HUD (dark glass): speed dial, vehicle status, job card, convoy list, toasts. The map is the car's own screen (CarScreen).
    /// Deliberately compact so the road stays visible; every number comes from tested formatting/gauge code.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        const float MaxDialKmh = 140f;
        static readonly Color Glass = new Color(0.05f, 0.07f, 0.09f, 0.72f);

        DrivingSession _s; GameServices _svc; GameObject _dialPanel, _hints, _walletBox; bool _inside;
        /// <summary>Where the car's screen puts its card (CarScreen), and whether the HUD is on.</summary>
        public Transform Root => _root.transform; public bool Shown => _root != null && _root.activeSelf;
        /// <summary>The driver looks from inside a cabin of its own: its dials and its tablet say what the big panels say outside, so those go (docs/CAR_SCREEN.md).</summary>
        public bool Inside { get => _inside; set { if (_inside == value) return; _inside = value; Panels(); } }
        void Panels() { _dialPanel.SetActive(!_inside && !_touch); _hints.SetActive(!_inside && !_touch); }
        /// <summary>Optional: when a bus run is active the job card shows the route instead.</summary>
        public BusSession Bus;
        /// <summary>Optional: refuel at a pump (P1). The HUD shows its line and a Refuel button (touch and mouse) while the vehicle stands at a pump.</summary>
        public PumpStop Pump; public System.Action OpenPeople;
        Text _pumpLine; GameObject _refuelBtn; bool _refuelLogged;
        Text _jobTitle;
        Text _unit, _speed, _gear, _job1, _job2, _jobReward, _wallet, _indicators, _prompt;
        Image _arc, _fuelFill, _dmgFill, _progress; RectTransform _needle; GameObject _root, _jobCard, _convoyPanel;
        Text[] _toast = new Text[3]; Image[] _toastBg = new Image[3];
        Text _camName; Button _camBtn; int _camShown = -1; bool _camLogged;
        float _smoothSpeed;

        public void Init(DrivingSession s, GameServices svc)
        {
            _s = s; _svc = svc;
            var canvas = UIKit.CreateCanvas("HUD", 5); _root = canvas.gameObject; transform.SetParent(_root.transform, false);
            var t = canvas.transform;
            BuildDial(t); BuildJobCard(t); BuildWallet(t); BuildCameraButton(t); BuildConvoy(t); BuildToasts(t);

            // Contextual prompt (centre-bottom), e.g. "Stop to load cargo".
            _prompt = UIKit.Label(t, "", 30, UIKit.TextCol, TextAnchor.MiddleCenter, new Vector2(0.25f, 0.16f), new Vector2(0.75f, 0.24f), Vector2.zero, Vector2.zero);
            BuildPump(t);
            _hints = UIKit.Label(t, "W/S drive   A/D steer   Space brake   L lights   Q/E indicators   H horn   F refuel   G trailer   C / Shift+C / 1-8 camera   M map   Esc menu", 16,
                new Color(1, 1, 1, 0.35f), TextAnchor.LowerCenter, new Vector2(0, 0), new Vector2(1, 0.035f), Vector2.zero, Vector2.zero).gameObject;
            SetVisible(false);
        }

        // ---------------------------------------------------------------- layout
        void BuildDial(Transform t)
        {
            var panel = UIGfx.Panel(t, "DialPanel", Glass, new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 28), new Vector2(560, 272)).transform; _dialPanel = panel.gameObject;
            // Zero-size node at the panel's bottom-left: children use (0,0) anchors, so anchoredPosition is measured from there.
            var originGo = new GameObject("Origin", typeof(RectTransform)); originGo.transform.SetParent(panel, false);
            var originRt = (RectTransform)originGo.transform; originRt.anchorMin = originRt.anchorMax = Vector2.zero; originRt.pivot = Vector2.zero; originRt.anchoredPosition = Vector2.zero; originRt.sizeDelta = Vector2.zero;
            var dial = originGo.transform;
            const float size = 214f; var c = new Vector2(122, 122);
            var back = UIGfx.Shape(dial, "Back", UIGfx.Ring, new Color(1, 1, 1, 0.10f), c, size, Vector2.zero); back.type = Image.Type.Filled; Arc(back, 0.75f);
            _arc = UIGfx.Shape(dial, "Arc", UIGfx.Ring, UIKit.Accent, c, size, Vector2.zero); _arc.type = Image.Type.Filled; Arc(_arc, 0f);
            // tick marks every 20 km/h
            for (int v = 0; v <= (int)MaxDialKmh; v += 20)
            {
                float a = Gauge.Angle(v, 0, MaxDialKmh, 135f, -135f);
                var tick = UIGfx.Panel(dial, "Tick", new Color(1, 1, 1, 0.45f), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                var rt = (RectTransform)tick.transform; rt.anchorMin = rt.anchorMax = new Vector2(0, 0); rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(3f, 11f);
                float r = size * 0.5f - 24f; float rad = (a + 90f) * Mathf.Deg2Rad;
                rt.anchoredPosition = c + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * r; rt.localRotation = Quaternion.Euler(0, 0, a);
            }
            var needle = UIGfx.Panel(dial, "Needle", UIKit.TextCol, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, pill: true);
            _needle = (RectTransform)needle.transform; _needle.anchorMin = _needle.anchorMax = Vector2.zero; _needle.pivot = new Vector2(0.5f, 0f);
            _needle.sizeDelta = new Vector2(5f, 78f); _needle.anchoredPosition = c;
            UIGfx.Shape(dial, "Hub", UIGfx.Disc, new Color(0.1f, 0.12f, 0.15f, 1f), c, 26f, Vector2.zero);

            _speed = Lbl(dial, "0", 62, UIKit.TextCol, TextAnchor.MiddleCenter, c + new Vector2(0, -52), new Vector2(130, 70));
            _unit = Lbl(dial, "km/h", 20, UIKit.Muted, TextAnchor.MiddleCenter, c + new Vector2(0, -92), new Vector2(100, 24));
            _gear = Lbl(dial, "D1", 26, UIKit.Accent, TextAnchor.MiddleCenter, c + new Vector2(0, 38), new Vector2(80, 30));

            // status column
            Lbl(dial, "FUEL", 17, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(262, 196), new Vector2(120, 22), true);
            _fuelFill = Bar(dial, new Vector2(262, 172), 260f, UIKit.Good);
            Lbl(dial, "CONDITION", 17, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(262, 128), new Vector2(160, 22), true);
            _dmgFill = Bar(dial, new Vector2(262, 104), 260f, UIKit.Good);
            _indicators = Lbl(dial, "", 20, UIKit.TextCol, TextAnchor.MiddleLeft, new Vector2(262, 52), new Vector2(260, 30), true);
        }

        static void Arc(Image img, float fill)
        {
            img.fillMethod = Image.FillMethod.Radial360; img.fillOrigin = (int)Image.Origin360.Top; img.fillClockwise = true;
            img.fillAmount = fill; img.rectTransform.localRotation = Quaternion.Euler(0, 0, 135f);   // arc starts bottom-left, sweeps 270 deg clockwise
        }

        void BuildJobCard(Transform t)
        {
            var card = UIGfx.Panel(t, "JobCard", Glass, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -214), new Vector2(520, -28));
            _jobCard = card.gameObject; var c = card.transform;
            _jobTitle = UIKit.Label(c, "CURRENT JOB", 16, UIKit.Accent, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -34), new Vector2(-22, -10));
            _job1 = UIKit.Label(c, "", 26, UIKit.TextCol, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -78), new Vector2(-22, -36));
            _job2 = UIKit.Label(c, "", 20, UIKit.Muted, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -112), new Vector2(-22, -80));
            _jobReward = UIKit.Label(c, "", 22, UIKit.Accent, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -146), new Vector2(-22, -114));
            UIGfx.Panel(c, "ProgBack", new Color(1, 1, 1, 0.10f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(22, 16), new Vector2(-22, 24), true);
            _progress = UIGfx.Panel(c, "Prog", UIKit.Accent, new Vector2(0, 0), new Vector2(1, 0), new Vector2(22, 16), new Vector2(-22, 24), true);
            _progress.type = Image.Type.Sliced;
        }

        /// <summary>The money, in a small chip under the car screen's card.</summary>
        void BuildWallet(Transform t)
        {
            float top = 28f + CarScreen.CardHeight + 12f; var wal = UIGfx.Panel(t, "Wallet", Glass, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-298, -top - 46f), new Vector2(-28, -top), true); _walletBox = wal.gameObject; _walletBox.SetActive(false);
            _wallet = UIKit.Label(wal.transform, "", 22, UIKit.Accent, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        /// <summary>
        /// Camera-switch button, top right beside the card of the car's screen (not over it): one tap goes to the next view; it names the current one.
        /// A normal uGUI button, so a finger, a mouse and a gamepad-driven pointer all work; nothing here needs a mouse. 150 x 76 on the 1920 x 1080 canvas.
        /// </summary>
        void BuildCameraButton(Transform t)
        {
            var go = new GameObject("Btn_Camera", typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(t, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-28f - CarScreen.CardWidth - 16f, -28f); rt.sizeDelta = new Vector2(150f, 76f);
            var img = go.GetComponent<Image>(); img.sprite = UIGfx.Glass; img.type = Image.Type.Sliced; img.color = Glass;
            _camBtn = go.GetComponent<Button>(); _camBtn.targetGraphic = img;
            var cb = _camBtn.colors; cb.highlightedColor = new Color(1f, 1f, 1f, 0.85f); cb.pressedColor = new Color(0.75f, 0.75f, 0.75f); _camBtn.colors = cb;
            _camBtn.onClick.AddListener(() => { Debug.Log("[Hud] camera button clicked"); if (_s != null && _s.Cam != null && _s.Active) _s.Cam.Next("button"); });
            UIKit.Label(go.transform, "CAMERA", 16, UIKit.Accent, TextAnchor.UpperCenter, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(4, 0), new Vector2(-4, -8));
            _camName = UIKit.Label(go.transform, "", 22, UIKit.TextCol, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(1, 0.62f), new Vector2(4, 4), new Vector2(-4, 0));
            _camName.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        /// <summary>The pump line (above the contextual prompt) and the Refuel button beside it, for touch and mouse; F and gamepad B do the same.</summary>
        void BuildPump(Transform t)
        {
            _pumpLine = UIKit.Label(t, "", 26, UIKit.Accent, TextAnchor.MiddleCenter, new Vector2(0.2f, 0.245f), new Vector2(0.8f, 0.30f), Vector2.zero, Vector2.zero);
            _pumpLine.horizontalOverflow = HorizontalWrapMode.Overflow;
            var go = new GameObject("Btn_Refuel", typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(t, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.31f); rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 4f); rt.sizeDelta = new Vector2(190f, 64f);
            var img = go.GetComponent<Image>(); img.sprite = UIGfx.Glass; img.type = Image.Type.Sliced; img.color = new Color(0.10f, 0.42f, 0.20f, 0.88f);
            var b = go.GetComponent<Button>(); b.targetGraphic = img;
            b.onClick.AddListener(() => { Debug.Log("[Hud] refuel button clicked"); if (Pump != null) Pump.Request(); });
            UIKit.Label(go.transform, "REFUEL", 24, UIKit.TextCol, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _refuelBtn = go; go.SetActive(false);
        }

        void BuildConvoy(Transform t)
        {
            var panel = UIGfx.Panel(t, "Convoy", Glass, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-300, -170), new Vector2(-28, 60));
            _convoyPanel = panel.gameObject; var open = _convoyPanel.AddComponent<Button>(); open.transition = Selectable.Transition.None; open.targetGraphic = panel; panel.raycastTarget = true; open.onClick.AddListener(() => { if (OpenPeople != null) OpenPeople(); });      // a touch on the list opens the People page: talk, meet, make friends
            _crewRt = panel.rectTransform; _crewRt.offsetMin = new Vector2(-346, -170); var p = panel.transform; _crewHead = Ui.Label(p, "", "Bold", 24, Brand.Gold, 20, 10, 150, 34, TextAnchor.MiddleLeft); _crewState = Ui.Label(p, "", "SemiBold", 20, Brand.Muted, 150, 10, 148, 34, TextAnchor.MiddleRight);
            for (int i = 0; i < CrewRows; i++) { float y = 48 + i * 38; var row = new CrewRow { Go = Ui.Box(p, "Driver" + i, 0, y, 318, 38).gameObject }; row.Crown = Ui.Icon(row.Go.transform, "ic_crown", Brand.Gold, 20, 8, 22); row.Name = Ui.Label(row.Go.transform, "", "SemiBold", 24, Color.white, 20, 0, 180, 38, TextAnchor.MiddleLeft); row.Far = Ui.Label(row.Go.transform, "", "Regular", 22, Brand.Muted, 178, 0, 120, 38, TextAnchor.MiddleRight); _crew[i] = row; }
            _crewHint = Ui.Label(p, "Touch to talk or meet", "Regular", 21, Brand.Muted, 20, 0, 280, 34, TextAnchor.MiddleLeft);
        }

        void BuildToasts(Transform t)
        {
            for (int i = 0; i < _toast.Length; i++)
            {
                float y = -34f - i * 62f;
                var bg = UIGfx.Panel(t, "Toast" + i, Glass, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-300, y - 50), new Vector2(300, y), true);
                _toastBg[i] = bg;
                _toast[i] = UIKit.Label(bg.transform, "", 22, UIKit.TextCol, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(20, 0), new Vector2(-20, 0));
                bg.gameObject.SetActive(false);
            }
        }

        // ---------------------------------------------------------------- helpers
        static Text Lbl(Transform parent, string text, int size, Color col, TextAnchor anchor, Vector2 pos, Vector2 box, bool leftAligned = false)
        {
            var tx = UIKit.Label(parent, text, size, col, anchor, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            var rt = tx.rectTransform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = leftAligned ? new Vector2(0, 0.5f) : new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box; return tx;
        }

        static Image Bar(Transform parent, Vector2 pos, float width, Color col)
        {
            var back = UIGfx.Panel(parent, "BarBack", new Color(1, 1, 1, 0.12f), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, true);
            var brt = (RectTransform)back.transform; brt.anchorMin = brt.anchorMax = Vector2.zero; brt.pivot = new Vector2(0, 0.5f); brt.anchoredPosition = pos; brt.sizeDelta = new Vector2(width, 10f);
            var fill = UIGfx.Panel(back.transform, "Fill", col, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);
            return fill;
        }

        static void Show(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }

        static void SetBar(Image fill, float f, Color good, Color bad)
        {
            f = Mathf.Clamp01(f); var rt = fill.rectTransform; rt.anchorMax = new Vector2(Mathf.Max(f, 0.04f), 1f);
            fill.color = Color.Lerp(bad, good, Mathf.Clamp01(f * 2f));
        }

        /// <summary>Screen centre of the camera button as fractions of the screen (origin top-left), for the browser test.</summary>
        public Vector2 CameraButtonCentre()
        {
            var corners = new Vector3[4]; ((RectTransform)_camBtn.transform).GetWorldCorners(corners);   // overlay canvas: world == screen pixels
            return new Vector2((corners[0].x + corners[2].x) * 0.5f / Screen.width, 1f - (corners[0].y + corners[2].y) * 0.5f / Screen.height);
        }

        /// <summary>The car's big screen is open: the camera button would look out from behind it.</summary>
        public bool Covered { set { _covered = value; bool on = !_touch && !value; if (_camBtn != null && _camBtn.gameObject.activeSelf != on) _camBtn.gameObject.SetActive(on); } }
        bool _covered, _touch; Rect _touchSafe; RectTransform _card; const float CardOnPhone = 0.86f;
        /// <summary>
        /// The driving display for a phone: while the touch controls show, their own speed line replaces the big dial (it stands where the left thumb steers), the camera button is one of theirs, the line of keyboard
        /// keys and the money go, the job card is larger, the map card a little smaller, and both keep clear of the notch. `safe` is the part of the screen without notch and rounded corners, in pixels. Off = everything as it was.
        /// </summary>
        public void SetTouch(bool on, Rect safe, RectTransform card)
        {
            if (_root == null || on == _touch && (!on || safe == _touchSafe)) return; _touch = on; _touchSafe = safe; _card = card; float k = PixelsPerUnit, left = on ? safe.xMin / k : 0f, right = on ? (Screen.width - safe.xMax) / k : 0f, top = on ? (Screen.height - safe.yMax) / k : 0f;
            Panels(); _camBtn.gameObject.SetActive(!on && !_covered); if (on) _refuelBtn.SetActive(false); var job = (RectTransform)_jobCard.transform; job.pivot = new Vector2(0f, 1f); job.anchoredPosition = new Vector2(28f + left, -28f - top); job.localScale = Vector3.one * (on ? 1.22f : 1f);
            if (card != null) { card.anchoredPosition = new Vector2(-28f - right, -28f - top); card.localScale = Vector3.one * (on ? CardOnPhone : 1f); }
        }
        /// <summary>The corner at the top right that the map card takes on a phone, in pixels: from the right edge and from the top.</summary>
        public static Vector2 CardCorner => new Vector2(28f + CarScreen.CardWidth * CardOnPhone, 28f + CarScreen.CardHeight * CardOnPhone) * PixelsPerUnit;
        /// <summary>The canvas scaler's own rule (UIKit.CreateCanvas: 1920 x 1080, width and height counting the same), so it is right before the canvas has been shown once.</summary>
        internal static float PixelsPerUnit => Mathf.Max(0.05f, Mathf.Sqrt(Screen.width / 1920f * (Screen.height / 1080f)));

        public void SetVisible(bool v) { if (_root) _root.SetActive(v); }

        // ---------------------------------------------------------------- update
        void Update()
        {
            if (_s == null) return;
            _s.Notifications.Tick(Time.unscaledDeltaTime);
            DrawToasts();
            if (_camName != null && _s.Cam != null && _s.Cam.Config != null && _camShown != (int)_s.Cam.View) { _camShown = (int)_s.Cam.View; _camName.text = CameraViews.Digit(_s.Cam.View) + "  " + _s.Cam.ViewName; }
            if (!_camLogged && _s.Vehicle != null && _s.Active && _camBtn != null && _camBtn.isActiveAndEnabled)
            {   // where the button is, for the browser test (fractions of the screen, origin top-left)
                _camLogged = true; var c = CameraButtonCentre(); Debug.Log($"[Hud] camera button x={c.x:0.000} y={c.y:0.000} screen={Screen.width}x{Screen.height}");
            }
            if (_s.Vehicle == null || !_s.Active) return;

            var v = _s.Vehicle; var def = v.definition;
            _smoothSpeed = v.MeterKmh;      // the very reading the meter in the cabin shows
            _speed.horizontalOverflow = HorizontalWrapMode.Overflow;   // 4 digits used to wrap onto a second line
            _speed.text = Mathf.Clamp(Mathf.RoundToInt(SettingsEffect.SpeedFor(_smoothSpeed, ARO.Core.RuntimeSettings.SpeedMph)), 0, 999).ToString();
            _unit.text = SettingsEffect.SpeedUnit(ARO.Core.RuntimeSettings.SpeedMph);
            _gear.text = v.CurrentGear < 0 ? "R" : "D" + v.CurrentGear;
            float dialMax = Mathf.Max(MaxDialKmh, Mathf.Ceil(def.maxSpeedKmh / 20f) * 20f);      // a car faster than the dial (a sports car, a race engine): the whole sweep is then its own top speed
            float frac = Gauge.Fraction(_smoothSpeed, 0f, dialMax);
            _arc.fillAmount = 0.75f * frac; _arc.color = frac > 0.85f ? UIKit.Bad : UIKit.Accent;
            _needle.localRotation = Quaternion.Euler(0, 0, Gauge.Angle(_smoothSpeed, 0f, dialMax, 135f, -135f));

            SetBar(_fuelFill, v.fuelL / Mathf.Max(1f, def.fuelCapacityL), UIKit.Good, UIKit.Bad);
            SetBar(_dmgFill, 1f - v.damagePct / 100f, UIKit.Good, UIKit.Bad);
            _indicators.text = (v.LightsOn ? "◐ LIGHTS   " : "") + (v.Indicator < 0 ? "◀  " : v.Indicator > 0 ? "▶  " : "") + (v.OutOfFuel ? "⚠ NO FUEL" : "");
            if (_svc.Wallet != null) _wallet.text = TripFormat.Money(_svc.Wallet.balance) + " coins";

            if (Bus != null && Bus.Active)
            {
                Show(_jobCard, !_inside); _jobTitle.text = "BUS ROUTE";
                var stop = Bus.NextStop; float d = Bus.DistanceToNext;
                _job1.text = Bus.Route.code + "  ·  " + Bus.Route.name;
                _job2.text = $"Stop {Bus.NextIndex + 1}/{Bus.Route.stops.Length}: {stop.location.name}  ·  {TripFormat.Distance(d)}";
                _jobReward.text = $"Aboard {Bus.State.Aboard}/{Bus.Capacity}   Fares {TripFormat.Money(Bus.State.Revenue)}";
                _progress.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, Bus.Progress), 0f);
                _prompt.text = BusRules.Prompt(stop.location.name, Bus.IsLastStop, Bus.IsFirstStop, d, v.SpeedKmh);
            }
            else if (_s.Job == null)
            {
                Show(_jobCard, false); _prompt.text = "";
            }
            else
            {
                Show(_jobCard, !_inside); _jobTitle.text = "CURRENT JOB";
                bool deliver = _s.Phase == JobPhase.ToDestination;
                var target = deliver ? _s.Job.destination : _s.Job.origin;
                float d = _s.DistanceToTarget;
                _job1.text = $"{_s.Job.code}  ·  {_s.Job.cargo_type}";
                _job2.text = (deliver ? "Deliver to " : "Pick up at ") + target.name + "  ·  " + TripFormat.Distance(d);
                _jobReward.text = _s.JobPay?.Invoke() ?? TripFormat.Money(_s.Job.reward) + " coins   " + new string('★', Mathf.Clamp(_s.Job.difficulty, 0, 5));
                float prog = deliver && _s.RouteDistance > 1f ? 1f - Mathf.Clamp01(d / _s.RouteDistance) : 0f;
                _progress.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, prog), 0f);
                bool on = deliver && _s.Desk != null && !_s.Desk.AtGoal;      // a contract that goes on: here the road leads to the next city
                if (on) _job2.text = "Drive on to " + target.name + "  ·  " + TripFormat.Distance(d);
                _prompt.text = on ? "" : d < (deliver ? DrivingSession.DeliverRadius : DrivingSession.PickupRadius) * 2f
                    ? (deliver ? "Come to a stop to deliver" : "Come to a stop to load cargo") : "";
            }
            bool money = !_inside && !_touch && !string.IsNullOrEmpty(_wallet.text); Show(_walletBox, money);
            if (Pump != null)
            {
                _pumpLine.text = Pump.Line;
                bool show = Pump.AtPump && !Pump.Filling && !_touch; if (_refuelBtn.activeSelf != show) _refuelBtn.SetActive(show);
                if (show && !_refuelLogged)
                {   // where the button is, for the browser test (fractions of the screen, origin top-left)
                    _refuelLogged = true; var k = new Vector3[4]; ((RectTransform)_refuelBtn.transform).GetWorldCorners(k);   // overlay canvas: world == screen pixels
                    Debug.Log($"[Hud] refuel button x={(k[0].x + k[2].x) * 0.5f / Screen.width:0.000} y={1f - (k[0].y + k[2].y) * 0.5f / Screen.height:0.000}");
                }
            }

            DrawConvoy();
        }

        // ---- the convoy panel: the SERVER's member list joined with the avatars that are really in the live session (ARO.NetCore.LiveRoster)
        float _nextConvoyPoll; bool _convoyPolling;
        async void PollConvoy() { _convoyPolling = true; try { await _svc.Convoys.LoadMine(); } finally { _convoyPolling = false; } }

        void DrawConvoy()
        {
            var info = _svc.Convoys.Mine.Value != null ? _svc.Convoys.Mine.Value.convoy : null; bool hasInfo = info != null && info.Exists && _svc.Convoys.CurrentConvoyId != null;
            if (_svc.Convoys.CurrentConvoyId != null && !_convoyPolling && Time.unscaledTime > _nextConvoyPoll) { _nextConvoyPoll = Time.unscaledTime + 5f; PollConvoy(); }
            bool live = NetworkVehicle.Players.Count > 0;
            int near = hasInfo || live ? 0 : StreetOnline.Others;
            Show(_convoyPanel, hasInfo || live || near > 0 && !_inside);      // the others of a street are on the map of the tablet
            if (near > 0 && _inside || Time.unscaledTime < _nextCrew) return; _nextCrew = Time.unscaledTime + 0.25f; _lines.Clear(); var at = _s != null && _s.Vehicle != null ? _s.Vehicle.transform.position : Vector3.zero;
            if (near > 0) { foreach (var a in NetworkVehicle.Active) if (!a.IsMine && a.Shown != null) _lines.Add(LineOf(a.PlayerNameText, a.transform.position, at, false)); _lines.Sort((a, b) => a.Metres.CompareTo(b.Metres)); DrawCrew("On this road", (near + 1) + " drivers", Brand.Muted); return; }
            if (!hasInfo && !live) return;
            var avatars = new System.Collections.Generic.Dictionary<string, (double x, double z)>(System.StringComparer.OrdinalIgnoreCase); string mine = null;
            foreach (var a in NetworkVehicle.Active) { string n = a.PlayerNameText; if (string.IsNullOrEmpty(n)) continue; avatars[n] = (a.transform.position.x, a.transform.position.z); if (a.IsMine) mine = n; }
            if (!hasInfo)
            {   // a live session without server data (e.g. the convoy call failed): show only what the session itself can say
                var ldr = NetworkVehicle.Players.Leader; foreach (var m in NetworkVehicle.Players.Members) _lines.Add(LineOf(m.Name, avatars, at, m == ldr, mine, true)); DrawCrew("Convoy", NetworkVehicle.Players.Count + " drivers", Brand.Muted); return;
            }
            var rows = LiveRoster.Build(info.members.Select(m => (m.display_name, m.is_leader, m.connected)), avatars, null, info.phase);
            var ui = ConvoyStates.Derive(new ConvoyFacts { InConvoy = true, Phase = info.phase, Session = _svc.Session.State, AnyMemberReady = false });
            foreach (var r in rows) _lines.Add(LineOf(r.Name, avatars, at, r.IsLeader, mine, r.Present)); DrawCrew("Convoy", ConvoyStates.Label(ui), ui == ConvoyUiState.Reconnecting ? Brand.Bad : ui == ConvoyUiState.InSession ? Brand.Good : Brand.Gold);
        }

        // ---- the list itself: at most five drivers, the nearest or the convoy's order; the whole list is on the People page
        const int CrewRows = 5; sealed class CrewRow { public GameObject Go; public Image Crown; public Text Name, Far; } struct CrewLine { public string Name, Far; public float Metres; public bool Leader, Gone, Me; }
        readonly CrewRow[] _crew = new CrewRow[CrewRows]; readonly System.Collections.Generic.List<CrewLine> _lines = new System.Collections.Generic.List<CrewLine>(); RectTransform _crewRt; Text _crewHead, _crewState, _crewHint; float _nextCrew;
        static CrewLine LineOf(string name, Vector3 p, Vector3 from, bool leader) { float m = new Vector2(p.x - from.x, p.z - from.z).magnitude; return new CrewLine { Name = (name ?? "").Replace('<', ' '), Metres = m, Far = NavWords.Metres(m), Leader = leader }; }
        static CrewLine LineOf(string name, System.Collections.Generic.Dictionary<string, (double x, double z)> avatars, Vector3 from, bool leader, string mine, bool present)
        {
            if (mine != null && string.Equals(name, mine, System.StringComparison.OrdinalIgnoreCase)) return new CrewLine { Name = "You", Far = "", Leader = leader, Me = true };
            if (!present || !avatars.TryGetValue(name ?? "", out var p)) return new CrewLine { Name = (name ?? "").Replace('<', ' '), Far = "Not here", Leader = leader, Gone = true }; return LineOf(name, new Vector3((float)p.x, 0f, (float)p.z), from, leader);
        }
        void DrawCrew(string head, string state, Color stateColor)
        {
            Put(_crewHead, head); Put(_crewState, state); _crewState.color = stateColor; int more = _lines.Count - CrewRows, n = Mathf.Min(_lines.Count, CrewRows);
            for (int i = 0; i < CrewRows; i++)
            {
                var row = _crew[i]; bool on = i < n; Show(row.Go, on); if (!on) continue; var l = _lines[i]; if (row.Crown.enabled != l.Leader) row.Crown.enabled = l.Leader; float x = l.Leader ? 48 : 20; var rt = row.Name.rectTransform; if (Mathf.Abs(rt.anchoredPosition.x - x) > 0.5f) rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
                CarGlance.Fit(row.Name, l.Name, 200f - x); row.Name.color = l.Gone ? Brand.Muted : l.Me ? Brand.Gold : Color.white; Put(row.Far, l.Far); row.Far.color = l.Gone ? Brand.Bad : Brand.Muted;
            }
            Put(_crewHint, more > 0 ? "and " + more + " more: touch to see all" : "Touch to talk or meet"); float y = 48 + n * 38 + 2; var h = _crewHint.rectTransform; h.anchoredPosition = new Vector2(h.anchoredPosition.x, -y); float tall = y + 40f, top = _crewRt.offsetMax.y; if (Mathf.Abs(_crewRt.offsetMin.y - (top - tall)) > 0.5f) _crewRt.offsetMin = new Vector2(_crewRt.offsetMin.x, top - tall);
        }
        static void Put(Text t, string s) { if (t.text != s) t.text = s; }

        void DrawToasts()
        {
            var items = _s.Notifications.Visible;
            for (int i = 0; i < _toast.Length; i++)
            {
                bool on = i < items.Count; _toastBg[i].gameObject.SetActive(on);
                if (!on) continue;
                var n = items[items.Count - 1 - i];   // newest on top
                _toast[i].text = n.Text;
                _toast[i].color = n.Level == Severity.Error ? UIKit.Bad : n.Level == Severity.Success ? UIKit.Good : n.Level == Severity.Warning ? UIKit.Accent : UIKit.TextCol;
                _toastBg[i].color = new Color(Glass.r, Glass.g, Glass.b, Mathf.Lerp(0f, Glass.a, Mathf.Clamp01(n.Remaining * 2f)));
            }
        }
    }
}
