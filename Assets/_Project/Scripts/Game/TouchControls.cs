using System;
using System.Collections.Generic;
using System.Globalization;
using ARO.Backend;
using ARO.Input;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ET = UnityEngine.InputSystem.EnhancedTouch;

namespace ARO.Game
{
    /// <summary>
    /// The touch controls of the driving view, for the web, iPhone and Android alike: steering, pedals, gear, lights, horn, the camera choice and the player's own arrangement. This is only the Unity end of it: it hands the
    /// fingers (Input System, EnhancedTouch, as Unity recommends for several fingers at once) to <see cref="TouchDeck"/>, puts what comes back into <see cref="TouchVehicleInput"/>, and shows what
    /// <see cref="TouchScene"/> draws as ONE mesh with ONE texture. What the controls are, where they stand and how they feel is in NetCore/Touch*.cs, tested without Unity. docs/TOUCH_CONTROLS.md.
    /// They appear when the screen is touched (at once on a phone) and go when a key of the keyboard or a gamepad drives.
    /// </summary>
    [DefaultExecutionOrder(-60)]      // before the vehicle reads its input: a finger counts in the frame it lands
    public sealed class TouchControls : MonoBehaviour
    {
        const string OptionsKey = "aro.touch.v1", CameraKey = "aro.camera.v1", LearnedKey = "aro.touch.learned";
        DrivingSession _s; Hud _hud; CarScreen _car; Action _menu; TouchVehicleInput _input; readonly TouchDeck _deck = new TouchDeck(); readonly TouchBrush _brush = new TouchBrush();
        GameObject _root; TouchMesh _mesh; TouchAtlas _atlas; readonly List<Text> _words = new List<Text>(); Func<CameraView, bool> _offers;
        bool _touchMode, _shown, _tiltOn, _restored, _wasLearned, _logged; float _px = 1f, _nextScreen, _saveOptionsAt = -1f, _saveCameraAt = -1f, _nextLog; int _w, _h, _orbitSaved, _viewSaved = -1; TouchScreenSize _size; Rect _safe;
        readonly float[] _web = new float[6]; readonly TouchFinger[] _fingers = new TouchFinger[10]; readonly int[] _known = new int[10], _now = new int[10]; int _knownCount;
        PointerEventData _pointer; readonly List<RaycastResult> _under = new List<RaycastResult>();

        /// <summary>The controls as they stand now, for test pages and other parts of the driving display.</summary>
        public TouchDeck Deck => _deck;
        public bool Shown => _shown;
        /// <summary>Pixels at the left that the cut-out of the screen takes.</summary>
        public static float SafeLeft { get; private set; }
        /// <summary>Pixels in one point of this screen, and where the controls stand, for what other parts of the game put between them; null while there are none.</summary>
        public static float PixelsPerPoint { get; private set; } = 1f;
        public static TouchLayout Around { get; private set; }
        /// <summary>One of the controls' own panels is open (settings, views): lines of others stay away.</summary>
        public static bool PanelOpen { get; private set; }
        /// <summary>Called each frame by whoever shows words in the middle of the screen, so that the word beside the steering does not lie on them.</summary>
        public static void Quiet() => _quietTo = Time.unscaledTime + 0.25f;
        static float _quietTo;

        public void Init(DrivingSession s, Hud hud, CarScreen car, Action menu)
        {
            _s = s; _hud = hud; _car = car; _menu = menu; _input = gameObject.AddComponent<TouchVehicleInput>(); ET.EnhancedTouchSupport.Enable(); _touchMode = Application.isMobilePlatform; _offers = v => _s.Cam == null || _s.Cam.Profile == null || _s.Cam.Profile.IsAvailable(v);
            try { _deck.SetOptions(TouchOptions.Parse(PlayerPrefs.GetString(OptionsKey, ""))); _deck.Orbit = CameraOrbit.Parse(PlayerPrefs.GetString(CameraKey, "")); if (PlayerPrefs.GetInt(LearnedKey, 0) == 1) { _deck.Learn(); _wasLearned = true; } }
            catch (Exception e) { Debug.LogWarning("[Touch] could not read the saved choices: " + e.Message); }
            if (SmokeMode.Drive && Enum.TryParse(NightLighting.QueryValue(Application.absoluteURL, "steer") ?? "", true, out SteerStyle asked)) { var o = _deck.Options.Clone(); o.Style = asked; _deck.SetOptions(o); }      // the test page lets the player choose the steering before the start (?steer=wheel)
            Build(); if (_s.Cam != null) _s.Cam.Orbit = _deck.Orbit; Show(false); Debug.Log($"[Touch] ready style={_deck.Options.Style} mobile={Application.isMobilePlatform} touchscreen={(Touchscreen.current != null)}");
        }

        void Build()
        {
            _root = new GameObject("TouchCanvas", typeof(Canvas), typeof(GraphicRaycaster)); var c = _root.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = Order; c.pixelPerfect = false;      // one unit = one pixel: the shapes are drawn at the size they are shown
            var go = new GameObject("Shapes", typeof(RectTransform), typeof(CanvasRenderer), typeof(TouchMesh)); go.transform.SetParent(_root.transform, false); var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; _mesh = go.GetComponent<TouchMesh>(); _mesh.Over = OverControl;
        }

        void OnDestroy() { ET.EnhancedTouchSupport.Disable(); if (_root != null) Destroy(_root); Around = null; }
        void OnApplicationFocus(bool on) { if (!on) LetGo(); }
        void OnApplicationPause(bool paused) { if (paused) { LetGo(); Save(true); } }
        void LetGo() { _deck.Release(); if (_input != null) _input.ReleaseAll(); }

        RectTransform Card => _car != null ? _car.Card : null;
        void Show(bool on)
        {
            if (_shown == on && _root.activeSelf == on) return; _shown = on; _root.SetActive(on); LetGo(); if (!on) { _deck.ClosePanel(); if (_s.Cam != null) _s.Cam.HeadTurn = _s.Cam.HeadWider = 0f; } if (on && _s.Vehicle != null) _deck.Drive.Reverse = _s.Vehicle.CurrentGear == -1; TouchVehicleInput.Current = on ? _input : null; _hud.SetTouch(on, _safe, Card); Debug.Log("[Touch] controls " + (on ? "on" : "off"));
        }

        // ================================================================================================ each frame
        void Update()
        {
            if (!SmokeMode.Drive) { Step(); return; }
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Step(); _spent += System.Diagnostics.Stopwatch.GetTimestamp() - t0; if (++_frames < 40) return; Debug.Log(string.Format(CultureInfo.InvariantCulture, "[Touch] cost {0:0.000} ms a frame", _spent * 1000.0 / System.Diagnostics.Stopwatch.Frequency / _frames)); _spent = 0; _frames = 0;      // test pages only
        }
        long _spent; int _frames;

        void Step()
        {
            if (_s == null) return; int n = ReadFingers(); if (n > 0) _touchMode = true; else if (_touchMode && OtherDevice()) _touchMode = false;
            if (_s.Cam != null) RememberCamera(); bool want = _touchMode && _s.Active && _s.Vehicle != null && !(_car != null && _car.Big.IsOpen);      // the car's big screen covers the picture: hands off until it is closed
            if (want != _shown) Show(want); Save(false);
            PanelOpen = _shown && _deck.Panel != TouchPanel.None; if (!_shown) { Around = null; return; }
            if (Time.unscaledTime >= _nextScreen || Screen.width != _w || Screen.height != _h) ReadScreen(); Around = _deck.Layout;
            var veh = _s.Vehicle; var pump = _hud.Pump; if (_bodyOf != veh) { _bodyOf = veh; _body = veh.GetComponent<Rigidbody>(); _deck.Drive.Reverse = false; } var v = new TouchVehicle { ForwardSpeed = _body != null ? Vector3.Dot(_body.linearVelocity, veh.transform.forward) : 0f, Gear = veh.CurrentGear, Indicator = veh.Indicator, Lights = veh.LightsOn, HighBeam = veh.HighBeam, Hazard = veh.Hazard, AtPump = pump != null && pump.AtPump && !pump.Filling };
            if (_size.Portrait) { LetGo(); _brush.Begin(_atlas, 1f); TouchScene.TurnPhone(_size, _brush); Present(); return; }

            _deck.Layout.CabinWheel = _deck.Options.Style == SteerStyle.Wheel && _s.Cam != null && _s.Cam.View == CameraView.Cockpit && !_s.Cam.IsBlending ? CabinWheel() : default;
            if (Time.unscaledTime >= _nextHead || _s.Cam != null && _s.Cam.View != _headView) RestHead();
            var d = _deck.Step(_fingers, n, Time.unscaledDeltaTime, v, _s.Cam != null ? _s.Cam.Config : null, Tilt());
            _input.SetSteer(d.Steer); _input.SetThrottle(d.Throttle); _input.SetBrake(d.Brake); _input.SetHandbrake(d.Handbrake); _input.SetHorn(d.Horn); if (d.LightsPressed) _input.PressLights(); if (d.HighBeamPressed) _input.PressHighBeam(); if (d.LeftPressed) _input.PressIndicatorLeft(); if (d.RightPressed) _input.PressIndicatorRight(); if (d.HazardPressed) _input.PressHazard();
            if (_deck.ViewChosen.HasValue) _input.PressCameraSelect(CameraViews.Digit(_deck.ViewChosen.Value)); if (_deck.RefuelPressed && pump != null) pump.Request();
            if (_deck.OptionsChanged) { _saveOptionsAt = Time.unscaledTime + 0.6f; if (_deck.Layout.Scale * _px != _drawnFor) ReadScreen(true); Debug.Log($"[Touch] choices style={_deck.Options.Style} swapped={_deck.Options.Swapped} size={_deck.Options.Size} sensitivity={_deck.Options.Sensitivity}"); }
            if (_deck.Learned && !_wasLearned) { _wasLearned = true; try { PlayerPrefs.SetInt(LearnedKey, 1); } catch (Exception) { } }

            var view = _s.Cam != null ? _s.Cam.View : CameraViews.Default; bool inside = view == CameraView.Cockpit || view == CameraView.DriverCabin; _speed = Mathf.Lerp(_speed, veh.SpeedKmh, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime)); bool mph = ARO.Core.RuntimeSettings.SpeedMph;
            var look = new TouchScene.Look { Time = Time.unscaledTime, Inside = inside, ShowSpeed = !inside, SpeedLift = RaceSession.Now != null ? 26f : 0f, Speed = SettingsEffect.SpeedFor(_speed, mph), Unit = SettingsEffect.SpeedUnit(mph), Fuel = veh.definition != null ? veh.fuelL / Mathf.Max(1f, veh.definition.fuelCapacityL) : 1f, View = view, Offers = _offers, Quiet = Time.unscaledTime < _quietTo };
            _brush.Begin(_atlas, _deck.Layout.Scale); TouchScene.Paint(_deck, v, look, _brush); Present(); if (SmokeMode.Drive) LogForTests(d);
            if (_deck.MenuPressed) { Debug.Log("[Touch] menu pressed"); _menu?.Invoke(); }
        }
        /// <summary>The car's own steering wheel as it stands on the screen: the player can take it by the rim.</summary>
        TouchRect CabinWheel()
        {
            var veh = _s.Vehicle; if (_wheelOf != veh) { _wheelOf = veh; var rig = veh.GetComponent<ARO.Vehicles.VehicleRig>(); _wheel = rig != null && rig.driverRig != null ? rig.driverRig.steeringWheel : null; _wheelMesh = null; if (_wheel != null) foreach (var m in _wheel.GetComponentsInChildren<MeshFilter>()) if (m.sharedMesh != null && (_wheelMesh == null || m.sharedMesh.bounds.size.sqrMagnitude > _wheelMesh.sharedMesh.bounds.size.sqrMagnitude)) _wheelMesh = m; }
            if (_eye == null) _eye = _s.Cam.GetComponent<Camera>(); if (_wheelMesh == null || _wheelMesh.sharedMesh == null || _eye == null) return default;
            var b = _wheelMesh.sharedMesh.bounds; var e = b.extents; var t = _wheelMesh.transform; Vector3 u, v; if (e.x <= e.y && e.x <= e.z) { u = new Vector3(0f, e.y, 0f); v = new Vector3(0f, 0f, e.z); } else if (e.y <= e.x && e.y <= e.z) { u = new Vector3(e.x, 0f, 0f); v = new Vector3(0f, 0f, e.z); } else { u = new Vector3(e.x, 0f, 0f); v = new Vector3(0f, e.y, 0f); }
            float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f; for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; var p = _eye.WorldToScreenPoint(t.TransformPoint(b.center + u * Mathf.Cos(a) + v * Mathf.Sin(a))); if (p.z < 0.05f) return default; x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); }
            return new TouchRect((x0 + x1) * 0.5f / _px, (y0 + y1) * 0.5f / _px, (x1 - x0) / _px, (y1 - y0) / _px);
        }
        ARO.Vehicles.VehicleController _wheelOf; Transform _wheel; MeshFilter _wheelMesh; Camera _eye;

        float _nextHead; CameraView _headView; readonly float[] _corners = new float[24];

        /// <summary>In the inside view the driver's head rests so that the car's screen stands clear of the thumbs (TouchLayout.HeadFor).</summary>
        void RestHead()
        {
            _nextHead = Time.unscaledTime + 0.5f; var cam = _s.Cam; if (cam == null) return; _headView = cam.View; if (_headView != CameraView.Cockpit || cam.target != _s.Vehicle.transform || cam.Config == null) return;
            var rig = _s.Vehicle.GetComponent<ARO.Vehicles.VehicleRig>(); var screen = rig != null && rig.screen != null ? rig.screen.Surface : null; if (screen == null) { cam.HeadTurn = cam.HeadWider = 0f; return; }
            cam.Eye(cam.Config, out var eye, out var look); var back = Quaternion.Inverse(look); for (int i = 0; i < 8; i++) { var p = back * (Corner(screen, i) - eye); _corners[i * 3] = p.x; _corners[i * 3 + 1] = p.y; _corners[i * 3 + 2] = p.z; }
            var (turn, wider) = _deck.Layout.HeadFor(_corners, cam.Config.Fov); if (Mathf.Abs(turn - cam.HeadTurn) > 0.6f || wider != cam.HeadWider) { cam.HeadTurn = turn; cam.HeadWider = wider; if (SmokeMode.Drive) Debug.Log($"[Touch] head turn={turn:0.0} wider={wider:0}"); }
        }
        static Vector3 Corner(Renderer r, int i) { var b = r.localBounds; return r.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); }
        float _speed, _drawnFor; ARO.Vehicles.VehicleController _bodyOf; Rigidbody _body;

        // ---------------------------------------------------------------- the fingers
        int ReadFingers()
        {
            var active = ET.Touch.activeTouches; int n = 0, count = Mathf.Min(active.Count, _fingers.Length);
            for (int i = 0; i < count; i++)
            {
                var t = active[i]; if (!t.valid) continue; int id = t.touchId; bool known = false; for (int k = 0; k < _knownCount; k++) known |= _known[k] == id; bool ended = t.ended; var p = t.screenPosition;
                _fingers[n] = new TouchFinger { Id = id, X = p.x / _px, Y = p.y / _px, Began = !known, Ended = ended, OnOther = !known && OverOther(p), Covered = _covered }; _now[n++] = id;
            }
            _seenFirst = n; if (Touchscreen.current != null) foreach (var c in Touchscreen.current.touches)
            {   // a thumb that goes from the gas to the brake within one slow picture is sometimes left out of the list above: it is on the screen all the same
                if (n >= _fingers.Length || !c.isInProgress) continue; int id = c.touchId.ReadValue(); bool listed = false; for (int k = 0; k < n; k++) listed |= _now[k] == id; if (listed) continue; bool known = false; for (int k = 0; k < _knownCount; k++) known |= _known[k] == id; var p = c.position.ReadValue();
                _fingers[n] = new TouchFinger { Id = id, X = p.x / _px, Y = p.y / _px, Began = !known, OnOther = !known && OverOther(p), Covered = _covered }; _now[n++] = id;
            }
            _seenAll = n;
            for (int i = 0; i < n; i++) _known[i] = _now[i]; _knownCount = n; return n;
        }

        /// <summary>The finger landed on a button of something else (the race's leave button, a message): that button gets it, not the steering.</summary>
        bool OverOther(Vector2 at)
        {
            _covered = false; var es = EventSystem.current; if (es == null) return false; if (_pointer == null) _pointer = new PointerEventData(es); _pointer.position = at; _under.Clear(); es.RaycastAll(_pointer, _under); foreach (var u in _under) if (u.gameObject != _mesh.gameObject && (ExecuteEvents.GetEventHandler<IPointerClickHandler>(u.gameObject) != null || ExecuteEvents.GetEventHandler<IPointerDownHandler>(u.gameObject) != null || ExecuteEvents.GetEventHandler<IDragHandler>(u.gameObject) != null)) { _covered = u.sortingOrder > Order; return true; } return false;      // a word or a picture that does nothing stands in nobody's way
        }
        bool _covered; const int Order = 7; int _seenFirst, _seenAll;
        bool OverControl(Vector2 screen)
        {
            var l = _deck.Layout; if (l == null || !_shown) return false; float x = screen.x / _px, y = screen.y / _px; if (_deck.Panel == TouchPanel.Setup || _deck.Panel == TouchPanel.Arrange || _deck.Panel == TouchPanel.Views && _deck.Sheet.Contains(x, y)) return true;
            var c = l.Hit(x, y, true); return c != TouchControl.None && (c != TouchControl.Steer || l[TouchControl.Steer].Contains(x, y));
        }

        /// <summary>Somebody drives with the keyboard or a gamepad.</summary>
        static bool OtherDevice()
        {
            var k = Keyboard.current; if (k != null && (k.wKey.isPressed || k.aKey.isPressed || k.sKey.isPressed || k.dKey.isPressed || k.upArrowKey.isPressed || k.downArrowKey.isPressed || k.leftArrowKey.isPressed || k.rightArrowKey.isPressed || k.spaceKey.isPressed)) return true;
            var g = Gamepad.current; return g != null && (g.rightTrigger.ReadValue() > 0.2f || g.leftTrigger.ReadValue() > 0.2f || Mathf.Abs(g.leftStick.x.ReadValue()) > 0.3f);
        }

        /// <summary>How far the phone is turned like a steering wheel, in degrees. The sensor only runs while the player steers this way (it costs battery, and an iPhone asks for permission).</summary>
        float Tilt()
        {
            bool want = _deck.Options.Style == SteerStyle.Tilt; var a = Accelerometer.current; if (a != null && want != _tiltOn) { _tiltOn = want; if (want) InputSystem.EnableDevice(a); else InputSystem.DisableDevice(a); } if (!want) return 0f;
            var g = a != null ? a.acceleration.ReadValue() : UnityEngine.Input.acceleration; return g.sqrMagnitude < 0.01f ? 0f : Mathf.Atan2(g.x, Mathf.Sqrt(g.y * g.y + g.z * g.z)) * Mathf.Rad2Deg;
        }

        // ---------------------------------------------------------------- the screen
        void ReadScreen(bool redraw = false)
        {
            _nextScreen = Time.unscaledTime + 1f; _w = Screen.width; _h = Screen.height; float l, r, t, b;
            if (WebBridge.ScreenInfo(_web)) { _px = _w / _web[0]; l = _web[2]; r = _web[3]; t = _web[4]; b = _web[5]; }
            else { float dpi = Screen.dpi; _px = dpi > 50f ? dpi / 160f : Mathf.Min(_w, _h) / 390f; if (Mathf.Min(_w, _h) / _px < 280f || Mathf.Min(_w, _h) / _px > 1400f) _px = Mathf.Min(_w, _h) / 390f; var s = Screen.safeArea; l = s.xMin / _px; r = (_w - s.xMax) / _px; t = (_h - s.yMax) / _px; b = s.yMin / _px; }
            if (TestInsets(out var i)) { l = i.x; r = i.y; t = i.z; b = i.w; }
            _size = new TouchScreenSize(_w / _px, _h / _px, l, r, t, b); _safe = Rect.MinMaxRect(l * _px, b * _px, _w - r * _px, _h - t * _px); SafeLeft = _safe.xMin; PixelsPerPoint = _px; _hud.SetTouch(true, _safe, Card); var corner = Hud.CardCorner / _px; bool changed = _deck.SetScreen(_size, corner.x + r, corner.y + t) || _atlas == null || redraw; float k = _deck.Layout.Scale * _px;
            if (changed && k != _drawnFor) { _drawnFor = k; var clock = System.Diagnostics.Stopwatch.StartNew(); _atlas = TouchAtlas.Build(k); _mesh.SetAtlas(_atlas); Debug.Log($"[Touch] screen {_w}x{_h} = {_size.W:0}x{_size.H:0} points, insets {l:0},{r:0},{t:0},{b:0}, shapes {_atlas.Width}x{_atlas.Height} drawn in {clock.ElapsedMilliseconds} ms"); }
        }
        /// <summary>Test pages only: ?insets=47,47,0,21 stands for an iPhone's notch and home bar, which no test browser has.</summary>
        static bool TestInsets(out Vector4 v)
        {
            v = default; if (!SmokeMode.Drive) return false; var q = NightLighting.QueryValue(Application.absoluteURL, "insets"); if (string.IsNullOrEmpty(q)) return false; var p = q.Replace("%2C", ",").Split(','); if (p.Length != 4) return false;
            for (int i = 0; i < 4; i++) { if (!float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) return false; v[i] = f; } return true;
        }

        // ---------------------------------------------------------------- on the screen
        void Present()
        {
            _mesh.Set(_brush, _px); var w = _brush.Words;
            for (int i = 0; i < w.Count; i++)
            {
                if (i == _words.Count) { var go = new GameObject("Word", typeof(RectTransform), typeof(Text)); go.transform.SetParent(_root.transform, false); var nt = go.GetComponent<Text>(); nt.raycastTarget = false; nt.horizontalOverflow = HorizontalWrapMode.Overflow; nt.verticalOverflow = VerticalWrapMode.Overflow; var nr = nt.rectTransform; nr.anchorMin = nr.anchorMax = Vector2.zero; nr.pivot = new Vector2(0.5f, 0.5f); _words.Add(nt); }
                var x = w[i]; var t = _words[i]; if (!t.gameObject.activeSelf) t.gameObject.SetActive(true); var font = Brand.FontOf(x.Bold ? "Bold" : "SemiBold"); if (t.font != font) t.font = font; int size = Mathf.Max(6, Mathf.RoundToInt(x.Size * _px)); if (t.fontSize != size) t.fontSize = size;
                if (!ReferenceEquals(t.text, x.Text) && t.text != x.Text) t.text = x.Text; var a = x.Align < 0 ? TextAnchor.MiddleLeft : x.Align > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter; if (t.alignment != a) t.alignment = a; var c = new Color(x.Ink.R, x.Ink.G, x.Ink.B, x.Ink.A); if (t.color != c) t.color = c;
                var rt = t.rectTransform; var at = new Vector2(x.X * _px, x.Y * _px); if (rt.anchoredPosition != at) rt.anchoredPosition = at; var box = new Vector2(x.W * _px, x.H * _px); if (rt.sizeDelta != box) rt.sizeDelta = box;
            }
            for (int i = w.Count; i < _words.Count; i++) if (_words[i].gameObject.activeSelf) _words[i].gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- remembering
        void RememberCamera()
        {
            var cam = _s.Cam; if (cam.Orbit != _deck.Orbit) cam.Orbit = _deck.Orbit; if (cam.Config == null) return;
            if (!_restored)
            {
                _restored = true; bool test = (SmokeMode.Drive || SmokeMode.E2E) && !(Application.absoluteURL ?? "").Contains("remember=1");      // the test pages start every visit in the same view
                if (!test && _deck.Orbit.Remembered.HasValue && _deck.Orbit.Remembered.Value != cam.View) cam.Select(_deck.Orbit.Remembered.Value, "remembered"); _viewSaved = (int)cam.View; _orbitSaved = _deck.Orbit.Version; return;
            }
            if ((int)cam.View != _viewSaved) { _viewSaved = (int)cam.View; _deck.Orbit.Choose(cam.View); } if (_deck.Orbit.Version != _orbitSaved) { _orbitSaved = _deck.Orbit.Version; _saveCameraAt = Time.unscaledTime + 1f; }
        }

        void Save(bool now)
        {
            float t = Time.unscaledTime; bool o = _saveOptionsAt >= 0f && (now || t >= _saveOptionsAt), c = _saveCameraAt >= 0f && (now || t >= _saveCameraAt); if (!o && !c) return;
            try { if (o) PlayerPrefs.SetString(OptionsKey, _deck.Options.Serialize()); if (c) PlayerPrefs.SetString(CameraKey, _deck.Orbit.Serialize()); PlayerPrefs.Save(); Debug.Log("[Touch] kept" + (o ? " controls" : "") + (c ? " camera" : "")); }
            catch (Exception e) { Debug.LogWarning("[Touch] could not keep the choices: " + e.Message); } if (o) _saveOptionsAt = -1f; if (c) _saveCameraAt = -1f;
        }

        // ---------------------------------------------------------------- test pages: where everything is, and that nothing covers the car's screen, dials or hands
        void LogForTests(TouchDrive d)
        {
            if (Time.unscaledTime < _nextLog) return; _nextLog = Time.unscaledTime + 0.5f; var ic = CultureInfo.InvariantCulture; var v = _s.Vehicle;
            Debug.Log(string.Format(ic, "[Touch] t={0:0.00} steer={1:0.00} gas={2:0.00} brake={3:0.00} hand={4} gear={5} lever={6} kmh={7:0.0} view={8} panel={9} orbit={10:0},{11:0},{12:0.00} horn={13} lights={14}{15} ind={16} hazard={17} wheel={18:0.0} fingers={19}/{20}", Time.time, d.Steer, d.Throttle, d.Brake, d.Handbrake, v.CurrentGear, _deck.Drive.Reverse ? "R" : "D", v.SpeedKmh, _s.Cam.View, _deck.Panel, _deck.Orbit[_s.Cam.View].Yaw, _deck.Orbit[_s.Cam.View].Pitch, _deck.Orbit[_s.Cam.View].Distance, v.HornActive, v.LightsOn, v.HighBeam ? "+high" : "", v.Indicator, v.Hazard, v.axles != null && v.axles.Length > 0 && v.axles[0].left != null ? v.axles[0].left.steerAngle : 0f, _seenFirst, _seenAll));
            int key = (int)_s.Cam.View * 8 + (int)_deck.Panel + (_logged ? 0 : 1000) + 64 * (int)_deck.Options.Style + (_deck.Options.Swapped ? 512 : 0); if (key == _placesFor || _s.Cam.IsBlending || !_s.Cam.HeadAtRest) return; _placesFor = key; _logged = true; var sb = new System.Text.StringBuilder("[Touch] places"); var l = _deck.Layout;
            for (int i = 1; i < TouchLayout.Count; i++) { var c = (TouchControl)i; if (l.Has(c)) sb.AppendFormat(ic, " {0}={1:0},{2:0},{3:0},{4:0}", c, l[c].X, l[c].Y, l[c].W, l[c].H); } if (l.CabinWheel.W > 0f) sb.AppendFormat(ic, " CabinWheel={0:0},{1:0},{2:0},{3:0}", l.CabinWheel.X, l.CabinWheel.Y, l.CabinWheel.W, l.CabinWheel.H); foreach (var q in _deck.Keys) sb.AppendFormat(ic, " key{0}={1:0},{2:0},{3:0},{4:0}", (int)q.Id, q.R.X, q.R.Y, q.R.W, q.R.H); Debug.Log(sb.ToString());
            if (_s.Cam.View != CameraView.Cockpit) return; var rig = v.GetComponent<ARO.Vehicles.VehicleRig>(); if (rig == null || rig.screen == null) return; var rend = rig.screen.Surface; if (rend != null) Debug.Log("[Touch] car screen at " + OnScreen(rend));
        }
        int _placesFor = -1;
        string OnScreen(Renderer b)
        {
            var cam = Camera.main; float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f; for (int i = 0; i < 8; i++) { var p = cam.WorldToScreenPoint(Corner(b, i)); x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); }
            return string.Format(CultureInfo.InvariantCulture, "{0:0},{1:0},{2:0},{3:0}", (x0 + x1) * 0.5f / _px, (y0 + y1) * 0.5f / _px, (x1 - x0) / _px, (y1 - y0) / _px);
        }
    }

    /// <summary>All shapes of the touch controls as one mesh with one texture: one draw call. The mesh is only sent again when something moved or changed colour.</summary>
    public sealed class TouchMesh : MaskableGraphic, ICanvasRaycastFilter
    {
        Texture2D _tex; TouchVertex[] _v = new TouchVertex[0]; int _n; float _px = 1f; static byte[] _dark, _light;
        /// <summary>Whether a point of the screen is on a control, so that a click there does not also reach what lies below.</summary>
        public Func<Vector2, bool> Over;
        public override Texture mainTexture => _tex != null ? _tex : s_WhiteTexture;
        public bool IsRaycastLocationValid(Vector2 sp, Camera eventCamera) => Over != null && Over(sp);

        public void SetAtlas(TouchAtlas a)
        {
            if (_tex != null && (_tex.width != a.Width || _tex.height != a.Height)) { Destroy(_tex); _tex = null; } if (_tex == null) _tex = new Texture2D(a.Width, a.Height, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "TouchShapes" };
            var px = new Color32[a.Alpha.Length]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, a.Alpha[i]); _tex.SetPixels32(px); _tex.Apply(false, false); SetMaterialDirty(); SetVerticesDirty();
        }
        protected override void OnDestroy() { if (_tex != null) Destroy(_tex); base.OnDestroy(); }

        public void Set(TouchBrush b, float px)
        {
            bool same = b.Count == _n && px == _px; for (int i = 0; same && i < _n; i++) { ref var p = ref _v[i]; ref var q = ref b.V[i]; same = p.X == q.X && p.Y == q.Y && p.U == q.U && p.V == q.V && p.R == q.R && p.G == q.G && p.B == q.B && p.A == q.A; } if (same) return;
            if (_v.Length < b.Count) _v = new TouchVertex[Mathf.Max(b.Count, _v.Length * 2)]; Array.Copy(b.V, _v, b.Count); _n = b.Count; _px = px; SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = rectTransform.rect; bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear; if (linear && _dark == null) Tables(); var q = UIVertex.simpleVert;
            for (int i = 0; i < _n; i++)
            {
                ref var p = ref _v[i]; byte a = p.A; if (linear) { float l = (p.R * 0.3f + p.G * 0.6f + p.B * 0.1f) / 255f; a = (byte)(_dark[a] + (_light[a] - _dark[a]) * l); }
                q.position = new Vector3(r.xMin + p.X * _px, r.yMin + p.Y * _px, 0f); q.uv0 = new Vector4(p.U, p.V, 0f, 0f); q.color = new Color32(p.R, p.G, p.B, a); vh.AddVert(q);
            }
            for (int i = 0; i + 3 < _n; i += 4) { vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3); }
        }

        /// <summary>The look was chosen as a screen mixes colours. Where the renderer mixes them in linear light, dark glass would come out thinner and light lines stronger; these tables take that back.</summary>
        static void Tables() { _dark = new byte[256]; _light = new byte[256]; for (int i = 0; i < 256; i++) { float a = i / 255f; _dark[i] = (byte)(255f * (1f - Mathf.Pow(1f - a, 2.2f)) + 0.5f); _light[i] = (byte)(255f * Mathf.Pow(a, 1f + 1.2f * (1f - a)) + 0.5f); } }
    }
}
