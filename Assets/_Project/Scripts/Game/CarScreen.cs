using System;
using System.Globalization;
using ARO.Core;
using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// The screen of the car (docs/CAR_SCREEN.md). Inside, the live map lies on the cabin's own tablet and the panels of the outside views are gone; outside, the same map stands in a small card in the corner. A touch on either opens the
    /// big screen: map, places, music, car. One map is drawn, for whichever of them is seen, and only when something moved.
    /// </summary>
    public sealed class CarScreen : MonoBehaviour
    {
        public const int Hidden = 29; static readonly Vector3 Away = new Vector3(0f, -6000f, 0f);
        /// <summary>The card of the outside views on the 1920 x 1080 canvas; larger on a phone.</summary>
        public static float CardWidth => Application.isMobilePlatform ? 540f : 460f; public static float CardHeight => CardWidth / 1.6f;
        public enum Look { Follow, Whole, Free }
        /// <summary>The hour the game's sky shows, for the clock.</summary>
        public Func<float> Hour = () => DateTime.UtcNow.Hour + 1f;
        public CarNav Nav { get; private set; } public CarMusic Music { get; private set; } public DrivingSession Drive { get; private set; } public Hud Hud { get; private set; } public MapPainter Paint { get; private set; } public CarScreenBig Big { get; private set; }

        CarGlance _card, _tablet; GameObject _cardGo; Canvas _root, _tabletCanvas; Camera _cam; RenderTexture _tabletRt; VehicleController _of; VehicleRig _rig; int _way = -1, _set = -1, _smooth; bool _blocks, _said; float _next, _nextWords, _head, _kmh, _lastX, _lastZ, _lastHead, _slow = 1f, _pressed = -1f, _nextSay; MapFace _on; Rect _tabletAt; string _want; float _wantAt;
        // how the big map is looked at
        public Look Mode = Look.Follow; public float Zoom = 1f; public MapEye Free; bool _dirty = true;

        public static CarScreen Create(DrivingSession drive, Hud hud, CarNav nav, CarMusic music, string tier)
        {
            if (nav == null) return null; var s = new GameObject("CarScreen").AddComponent<CarScreen>(); s.Drive = drive; s.Hud = hud; s.Nav = nav; s.Music = music; s.Build(tier); return s;
        }

        void Build(string tier)
        {
            Paint = new MapPainter(); if (Paint.Ready) Paint.SetRoads(Nav.Map); _smooth = tier == "low" ? 2 : 4; _slow = tier == "low" ? 1f / 12f : tier == "medium" ? 1f / 20f : 1f / 30f; if (Camera.main != null) Camera.main.cullingMask &= ~(1 << Hidden);
            BuildCard(); Big = new CarScreenBig(this); _want = SmokeMode.Travelled == null ? SmokeMode.ScreenPage : null; _wantAt = -1f; if (SmokeMode.GoTo != null) StartCoroutine(TestGoal());
        }

        /// <summary>The card itself, for the display on a phone (Hud.SetTouch).</summary>
        public RectTransform Card => (RectTransform)_cardGo.transform;

        /// <summary>The card of the outside views, top right in the HUD.</summary>
        void BuildCard()
        {
            float w = CardWidth, h = CardHeight; var t = Hud.Root; var back = Ui.Rounded(t, "MapCard", new Color(0.035f, 0.043f, 0.059f, 1f), 28, 28, w, h, 24, Ui.Anchor.TopRight); back.transform.SetAsFirstSibling(); _cardGo = back.gameObject; back.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var inner = Ui.Box(back.transform, "Glance", 0, 0, CarGlance.W, CarGlance.H); inner.localScale = Vector3.one * (w / CarGlance.W); _card = new CarGlance(inner, true); var rim = Ui.Rounded(back.transform, "Rim", new Color(1f, 1f, 1f, 0.16f), 0, 0, w, h, 24); rim.sprite = Rim; Ui.Click(back.transform, "Btn_CarScreen", 0, 0, w, h, () => Big.Open("map")); _cardGo.SetActive(false); _root = t.GetComponentInParent<Canvas>();
        }

        static Sprite _rim;
        /// <summary>A hairline round a rounded box, over the edge of its mask.</summary>
        public static Sprite Rim
        {
            get
            {
                if (_rim != null) return _rim; const int n = 64; var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float qx = Mathf.Abs(x + 0.5f - 32f) - 14f, qy = Mathf.Abs(y + 0.5f - 32f) - 14f, d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - 18f; px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(1.6f - Mathf.Abs(d + 0.9f)) * 255f)); }
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; t.SetPixels32(px); t.Apply(false, true); return _rim = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(20, 20, 20, 20));
            }
        }

        /// <summary>The tablet's face: a canvas and a camera of its own far below the world, drawn into the picture the cabin shows. Made the first time somebody sits inside.</summary>
        void BuildTablet()
        {
            int w = RuntimeSettings.TierName == "Low" ? 768 : 1024, h = w * 5 / 8; _tabletRt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = "CarTablet", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8, wrapMode = TextureWrapMode.Clamp }; _tabletRt.Create();
            var go = new GameObject("TabletCanvas", typeof(Canvas), typeof(CanvasScaler)); go.transform.SetParent(transform, false); go.layer = Hidden; _tabletCanvas = go.GetComponent<Canvas>(); _tabletCanvas.renderMode = RenderMode.WorldSpace; go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = w / CarGlance.W; var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(CarGlance.W, CarGlance.H); rt.position = Away; rt.localScale = Vector3.one * 0.01f;
            _tablet = new CarGlance(go.transform, false, 34f); Layer(go.transform, Hidden); var cg = new GameObject("TabletCamera"); cg.transform.SetParent(transform, false); cg.transform.position = Away + Vector3.back * 5f; _cam = cg.AddComponent<Camera>(); _cam.enabled = false; _cam.orthographic = true; _cam.orthographicSize = CarGlance.H * 0.005f; _cam.nearClipPlane = 1f; _cam.farClipPlane = 10f;
            _cam.cullingMask = 1 << Hidden; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.035f, 0.043f, 0.059f); _cam.allowHDR = false; _cam.allowMSAA = false; _cam.targetTexture = _tabletRt; _tabletCanvas.worldCamera = _cam;
        }
        public static void Layer(Transform t, int layer) { t.gameObject.layer = layer; for (int i = 0; i < t.childCount; i++) Layer(t.GetChild(i), layer); }

        public static string Clock(float hour) { hour = Mathf.Repeat(hour, 24f); int m = Mathf.FloorToInt(hour * 60f); return (m / 60).ToString("00") + ":" + (m % 60).ToString("00"); }
        public void Redraw() { _dirty = true; _nextWords = 0f; }

        // ------------------------------------------------------------------ each frame
        void LateUpdate()
        {
            if (!Paint.Ready) return; if (Nav.MapDone && !_blocks) { _blocks = true; Paint.SetBlocks(Nav.Map); } if (_blocks && Paint.Step()) _dirty = true; if (_way != Nav.Version) { _way = Nav.Version; Paint.SetWay(Nav.Plan); _dirty = true; }
            var v = Drive.Vehicle; if (v != _of) { _of = v; _rig = v != null ? v.GetComponent<VehicleRig>() : null; if (v != null) _head = v.transform.eulerAngles.y; _dirty = true; } bool on = v != null && Drive.Active && Hud.Shown;
            if (!on) { Covers = Inside = false; if (Big.IsOpen) Big.Close(); if (_cardGo.activeSelf) _cardGo.SetActive(false); return; }
            bool inside = _rig != null && _rig.screen != null && _rig.screen.InView, tablet = inside && Tablet(out _tabletAt); Hud.Inside = Inside = inside; Hud.Covered = Big.IsOpen; Covers = Big.IsOpen; bool card = !tablet && !Big.IsOpen && RuntimeSettings.ShowMinimap; if (_cardGo.activeSelf != card) { _cardGo.SetActive(card); _dirty = true; }
            if (tablet && _tablet == null) BuildTablet(); Keys(tablet); Test();
            var face = Big.IsOpen ? Big.Map : tablet ? _tablet.Map : card ? _card.Map : null; if (face != _on) { _on = face; _dirty = true; _nextWords = 0f; }
            var p = v.transform.position; float dt = Mathf.Min(Time.unscaledDeltaTime, 0.2f); _head = Mathf.LerpAngle(_head, v.transform.eulerAngles.y, 1f - Mathf.Exp(-dt * 7f)); _kmh = Mathf.Lerp(_kmh, v.SpeedKmh, 1f - Mathf.Exp(-dt * 1.2f));
            bool words = Time.unscaledTime >= _nextWords; float hour = Hour();
            if (face != null && (Time.unscaledTime >= _next || Big.Moving))
            {
                bool moved = Mathf.Abs(p.x - _lastX) + Mathf.Abs(p.z - _lastZ) > 0.05f || Mathf.Abs(Mathf.DeltaAngle(_head, _lastHead)) > 0.05f || Nav.Others().Count > 0; if (moved || _dirty || Big.Moving) { Draw(face, p); _lastX = p.x; _lastZ = p.z; _lastHead = _head; _dirty = false; _next = Time.unscaledTime + _slow; if (tablet) words = true; }
            }
            if (!words && !_dirty) return; if (Time.unscaledTime >= _nextWords) { _nextWords = Time.unscaledTime + 0.2f; float fuel = Mathf.Clamp01(v.fuelL / Mathf.Max(1f, v.definition.fuelCapacityL)); if (Big.IsOpen) Big.Tell(hour, fuel); if (card) _card.Tell(Nav, hour, fuel, Music); if (tablet) _tablet.Tell(Nav, hour, fuel, Music); }
            if (tablet && !Big.IsOpen) { _cam.Render(); _rig.screen.Show(_tabletRt); if (SmokeMode.Drive && Time.unscaledTime > _nextSay) { _nextSay = Time.unscaledTime + 4f; Debug.Log($"[CarScreen] tablet at x={_tabletAt.center.x.ToString("0.000", CultureInfo.InvariantCulture)} y={(1f - _tabletAt.center.y).ToString("0.000", CultureInfo.InvariantCulture)}"); } if (!_said) { _said = true; Debug.Log($"[CarScreen] the map is on the tablet of {v.definition.id}, {_tabletRt.width}x{_tabletRt.height}, seen at {_tabletAt.width.ToString("0.000", CultureInfo.InvariantCulture)} x {_tabletAt.height.ToString("0.000", CultureInfo.InvariantCulture)} of the screen"); } }
        }

        void Draw(MapFace face, Vector3 car)
        {
            int w, h; if (face == Big.Map) { float k = _root != null ? _root.scaleFactor : 1f; w = Mathf.Clamp(Mathf.RoundToInt(face.Area.rect.width * k / 32f) * 32, 640, 1600); h = Mathf.RoundToInt(w / face.Aspect); } else if (_tablet != null && face == _tablet.Map) { w = _tabletRt.width; h = _tabletRt.height; } else { float k = _root != null ? _root.scaleFactor : 1f; w = Mathf.Clamp(Mathf.RoundToInt(((RectTransform)_cardGo.transform).sizeDelta.x * k / 32f) * 32, 320, 960); h = w * 5 / 8; }
            Paint.Size(w, h, _smooth); var e = Eye(face == Big.Map, face.Aspect, car, _tablet != null && face == _tablet.Map ? 0.21f : 0.29f); Paint.Draw(e, Nav.Plan != null ? Nav.Guide.S : -1f); face.Put(Paint, Nav, car.x, car.z, _head, face == Big.Map ? Big.Pick : null);
        }

        MapEye Eye(bool big, float aspect, Vector3 car, float ahead)
        {
            if (big && Mode == Look.Free) return Free; if (big && Mode == Look.Whole) return WholeWay(aspect, car);
            float next = 1e6f; if (Nav.Plan != null) Nav.Guide.Next(out next); var e = MapEye.Drive(car.x, car.z, _head, _kmh, next, ahead); if (big && Mathf.Abs(Zoom - 1f) > 0.01f) { float r = _head * Mathf.Deg2Rad, a = e.Height * ahead; e.Height *= Zoom; e.X = car.x + Mathf.Sin(r) * a * Zoom; e.Z = car.z + Mathf.Cos(r) * a * Zoom; } return e;
        }

        /// <summary>All of the way still to drive, flat and north up; the whole city when nobody is going anywhere.</summary>
        MapEye WholeWay(float aspect, Vector3 car)
        {
            float x0 = car.x, x1 = car.x, z0 = car.z, z1 = car.z; if (Nav.Plan != null) { foreach (var q in Nav.Plan.Points) if (q.S >= Nav.Guide.S) { x0 = Mathf.Min(x0, q.X); x1 = Mathf.Max(x1, q.X); z0 = Mathf.Min(z0, q.Z); z1 = Mathf.Max(z1, q.Z); } } else { x0 = Nav.Map.MinX; x1 = Nav.Map.MaxX; z0 = Nav.Map.MinZ; z1 = Nav.Map.MaxZ; }
            float left = 0.03f, right = 0.11f, low = 0.19f, high = 0.10f, w = x1 - x0 + 120f, h = z1 - z0 + 120f, tall = Mathf.Max(h / (1f - low - high), w / (1f - left - right) / aspect);      // the cards and keys lie over the edges: the way goes into the free middle
            return new MapEye { X = (x0 + x1) * 0.5f + (right - left) * 0.5f * tall * aspect, Z = (z0 + z1) * 0.5f - (low - high) * 0.5f * tall, Height = tall * 0.5f / Mathf.Tan(MapPainter.Fov * 0.5f * Mathf.Deg2Rad) };
        }

        /// <summary>Where the cabin's tablet stands on the screen (0..1 from the bottom left). False when the driver does not see it.</summary>
        bool Tablet(out Rect at)
        {
            at = default; var cam = Camera.main; var r = _rig.screen.Surface; if (cam == null || r == null) return false; var b = r.localBounds; var t = r.transform; var c = t.TransformPoint(b.center); if (Vector3.Dot(cam.transform.position - c, _of.transform.forward) > -0.02f) return false;      // it looks to the back of the car
            float x0 = 9f, y0 = 9f, x1 = -9f, y1 = -9f; for (int i = 0; i < 8; i++) { var p = cam.WorldToViewportPoint(t.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f)))); if (p.z < 0.01f) return false; x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); }
            at = Rect.MinMaxRect(x0, y0, x1, y1); return at.center.x > 0.02f && at.center.x < 0.98f && at.center.y > 0.02f && at.center.y < 0.98f && at.width > 0.05f;
        }

        void Keys(bool tablet)
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.P)) { if (Big.IsOpen) Big.Close(); else Big.Open("people"); return; }
            if (UnityEngine.Input.GetKeyDown(KeyCode.M)) { if (Big.IsOpen) Big.Close(); else Big.Open("map"); return; } if (!tablet || Big.IsOpen) return;
            // a finger is read as a finger: it counts when it goes up, with the place where it came down, so that a press inside one slow frame is not lost
            int n = UnityEngine.Input.touchCount; if (n > 0) _fingers = Time.unscaledTime; for (int i = 0; i < n; i++) { var t = UnityEngine.Input.GetTouch(i); if (t.phase == TouchPhase.Ended && Hit(t.rawPosition) && Hit(t.position) && !Covered(t.rawPosition)) { Touched(); return; } }
            if (n > 0 || Time.unscaledTime - _fingers < 1f) { _pressed = -1f; return; } var m = UnityEngine.Input.mousePosition;
            if (UnityEngine.Input.GetMouseButtonDown(0)) _pressed = Hit(m) && !Covered(m) ? Time.unscaledTime : -1f;
            if (UnityEngine.Input.GetMouseButtonUp(0)) { if (_pressed >= 0f && Time.unscaledTime - _pressed < 1.5f + Time.unscaledDeltaTime * 2f && Hit(m)) Touched(); _pressed = -1f; }
        }
        /// <summary>The big screen lies over the drive: signs of the road keep behind it (GateKeeper).</summary>
        public static bool Covers { get; private set; }
        /// <summary>The player looks out of the driver's seat: messages keep off the dashboard.</summary>
        public static bool Inside { get; private set; }
        void Touched() { Debug.Log("[CarScreen] the tablet was touched"); _pressed = -1f; Big.Open("map"); }
        /// <summary>A button or a panel lies over that place.</summary>
        static bool Covered(Vector2 at) { var e = EventSystem.current; if (e == null) return false; _over.Clear(); e.RaycastAll(new PointerEventData(e) { position = at }, _over); return _over.Count > 0; }
        static readonly System.Collections.Generic.List<RaycastResult> _over = new System.Collections.Generic.List<RaycastResult>(); float _fingers = -9f;
        bool Hit(Vector2 m) { var p = new Vector2(m.x / Screen.width, m.y / Screen.height); float gx = 0.012f, gy = 0.02f; return p.x > _tabletAt.xMin - gx && p.x < _tabletAt.xMax + gx && p.y > _tabletAt.yMin - gy && p.y < _tabletAt.yMax + gy; }

        // ------------------------------------------------------------------ test pages (SmokeMode)
        void Test() { if (_want == null) return; if (_wantAt < 0f) _wantAt = Time.unscaledTime + 3f; if (Time.unscaledTime < _wantAt || !Nav.MapDone) return; Big.Open(_want); Debug.Log("[CarScreen] test page opened " + _want); _want = null; }
        System.Collections.IEnumerator TestGoal()
        {
            if (SmokeMode.Travelled != null) yield break; while (!Nav.MapDone || Drive.Vehicle == null) yield return null; var parts = SmokeMode.GoTo.Split(':'); int n = parts.Length > 1 && int.TryParse(parts[1], out int k) ? k : 1; var p = Drive.Vehicle.transform.position;
            if (parts[0] == "job") { ARO.Backend.LocationDto L(PlaceKind k, int nth) { var a = Nav.Map.Near(k, p.x, p.z, nth); var q = a[a.Count - 1]; return new ARO.Backend.LocationDto { name = q.Name, world_x = q.X, world_z = q.Z }; } Drive.BeginJob(new ARO.Backend.JobDto { code = "TEST-1", cargo_type = "Rice", reward = 18500, difficulty = 2, origin = L(PlaceKind.Market, 2), destination = L(PlaceKind.Hotel, 1) }, "test"); yield break; }      // the job of a test page: the way to its pick-up; no server knows it
            if (parts[0] == "city") { foreach (var c in Nav.Cities()) if (parts.Length > 1 && c.Route.Contains(parts[1])) { Nav.GoToCity(c.Route); break; } yield break; }      // by road to another city
            if (!Enum.TryParse(parts[0], true, out PlaceKind kind)) yield break; var l = Nav.Map.Near(kind, p.x, p.z, n); if (l.Count == 0) { Debug.LogWarning("[CarScreen] no such place here: " + parts[0]); yield break; } var g = l[l.Count - 1]; Nav.GoTo(g.X, g.Z, g.Name);
        }

        void OnDestroy() { Covers = Inside = false; Paint?.Release(); if (_tabletRt != null) { _tabletRt.Release(); Destroy(_tabletRt); } }
    }
}
