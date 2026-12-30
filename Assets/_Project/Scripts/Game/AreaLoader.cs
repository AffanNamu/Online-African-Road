using System.Collections;
using ARO.NetCore;
using ARO.World;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// The loading map between the areas of a city (NetCore.AreaPlan says when). The drive stops where it is (game time stands still: speed, traffic and lights go on exactly as they were), a map of the area with the player on it
    /// and a progress bar cover the screen, the streamer makes the area ready (ChunkStreamer.Prepare), and the drive goes on. In a live convoy nothing stops for one player: the area is then prepared quietly in small slices.
    /// </summary>
    public class AreaLoader : MonoBehaviour
    {
        const float LoadingBudgetMs = 90f, QuietBudgetMs = 4f, MinSeconds = 1.4f; const int MapPx = 512, LandPx = 128;
        DrivingSession _drive; ChunkStreamer _streamer; RouteDefinition _route; System.Func<bool> _live; float _metres; V3 _centre; bool _have, _busy, _once;
        Canvas _canvas; Image _bar; Text _percent, _title; RawImage _land, _roads; RectTransform _you; CanvasGroup _group; float _barWidth;
        public bool Busy => _busy; /// <summary>The first area stands and the loading map goes away.</summary>
        public event System.Action Ready; public static int Loads { get; private set; }

        /// <summary>Something else that has to stand before the first picture (the trucks of a depot); waited for a few seconds at most.</summary>
        public System.Func<bool> Also;
        const float AlsoSeconds = 5f, StartMetres = 420f;

        /// <summary>For a route that is not driven in areas the map covers the start alone: nobody sees an empty yard with the hall missing.</summary>
        public static AreaLoader Create(DrivingSession drive, ChunkStreamer streamer, RouteDefinition route, System.Func<bool> liveSession, string areaName)
        {
            float metres = route != null && route.Model != null ? AreaPlan.MetresOf(route.Model.Spec) : 0f; if (metres > 0f && SmokeMode.AreaMetres > 0f) metres = SmokeMode.AreaMetres; if (route == null || route.Model == null) return null; bool once = metres <= 0f; if (once) metres = StartMetres;
            var a = new GameObject("AreaLoader").AddComponent<AreaLoader>(); a._drive = drive; a._streamer = streamer; a._route = route; a._live = liveSession; a._metres = metres; a._once = once; a.Build(areaName);
            drive.HoldFor = () => a._busy; drive.VehicleSpawned += v => a.Begin(v.transform, true); Loads = 0;
            Debug.Log(once ? $"[Area] {route.Model.Spec.routeId}: loading map at the start" : $"[Area] {route.Model.Spec.routeId} is driven in areas: loading map every {metres:0} m from the middle of an area"); return a;
        }

        void Update()
        {
            if (_busy || _once || !_have || _drive.Vehicle == null || !_drive.Active) return;
            var p = _drive.Vehicle.transform.position; if (AreaPlan.Leaves(new V3(p.x, p.y, p.z), _centre, _metres)) Begin(_drive.Vehicle.transform, false);
        }

        void Begin(Transform vehicle, bool spawn) { if (_busy && !spawn) return; StopAllCoroutines(); HideWorld(false); StartCoroutine(Load(vehicle, spawn)); }

        IEnumerator Load(Transform vehicle, bool spawn)
        {
            _busy = true; bool quiet = !spawn && _live != null && _live(); var p = vehicle.position; var f = vehicle.forward; _centre = AreaPlan.Centre(new V3(p.x, p.y, p.z), f.x, f.z, _metres); _have = true; Loads++;
            float radius = AreaPlan.Radius(_metres, _streamer.tier.LoadRadiusChunks, _streamer.chunkSize), t0 = Time.unscaledTime; var c = new Vector3(_centre.X, _centre.Y, _centre.Z);
            if (quiet) { _busy = false; yield return _streamer.Prepare(c, radius, QuietBudgetMs, null); yield break; }
            float scale = Time.timeScale; if (!spawn) Time.timeScale = 0f;
            Paint(p, vehicle.eulerAngles.y); Show(0f); _group.alpha = 1f; _canvas.gameObject.SetActive(true); yield return null; yield return null; HideWorld(true);
            var work = _streamer.Prepare(c, radius, LoadingBudgetMs, Show); while (work.MoveNext()) yield return work.Current;
            while (Time.unscaledTime - t0 < MinSeconds) yield return null;
            if (spawn && Also != null) { float t1 = Time.unscaledTime; while (!Also() && Time.unscaledTime - t1 < AlsoSeconds) yield return null; }
            Ready?.Invoke(); HideWorld(false); yield return null; yield return null;             // two frames of the finished world behind the map, so the first picture is not a frozen one
            _busy = false; if (!spawn && Time.timeScale == 0f && _drive.Active) Time.timeScale = scale > 0f ? scale : 1f;
            Debug.Log($"[Area] loading map {Loads} was up for {Time.unscaledTime - t0:0.0} s{(spawn ? " (start of the drive)" : "")}");
            for (float a = 1f; a > 0f; a -= Time.unscaledDeltaTime * 3f) { _group.alpha = a; yield return null; }
            _canvas.gameObject.SetActive(false);
        }

        // While the map covers everything the world is not drawn at all: the whole frame goes to the preparation (in the first pictures 45 ms of work waited for a 700 ms picture nobody saw).
        readonly System.Collections.Generic.List<(Camera, int, CameraClearFlags)> _hidden = new System.Collections.Generic.List<(Camera, int, CameraClearFlags)>();
        void HideWorld(bool on)
        {
            if (on && _hidden.Count == 0) foreach (var c in Camera.allCameras) { _hidden.Add((c, c.cullingMask, c.clearFlags)); c.cullingMask = 0; c.clearFlags = CameraClearFlags.SolidColor; }
            else if (!on) { foreach (var (c, mask, flags) in _hidden) if (c != null && c.cullingMask == 0) { c.cullingMask = mask; c.clearFlags = flags; } _hidden.Clear(); }
        }

        void OnDestroy() { HideWorld(false); if (_busy && Time.timeScale == 0f) Time.timeScale = 1f; }

        // ------------------------------------------------------------------ the screen
        void Build(string areaName)
        {
            _canvas = UIKit.CreateCanvas("LoadingMap", 900); _group = _canvas.gameObject.AddComponent<CanvasGroup>(); _canvas.transform.SetParent(transform, false);
            var back = UIKit.Box(_canvas.transform, "Back", new Color(0.035f, 0.045f, 0.06f, 1f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); back.GetComponent<Image>().raycastTarget = true;
            var stage = new GameObject("Stage", typeof(RectTransform)).GetComponent<RectTransform>(); stage.SetParent(back, false); stage.anchorMin = stage.anchorMax = stage.pivot = new Vector2(0.5f, 0.5f); stage.sizeDelta = new Vector2(1920, 1080);
            const float S = 620f, X = 1920f / 2 - S / 2, Y = 130f;
            Ui.Rounded(stage, "Frame", new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, 0.9f), X - 5, Y - 5, S + 10, S + 10, 26);
            _land = Raw(stage, "Land", X, Y, S); _roads = Raw(stage, "Roads", X, Y, S);
            _you = Ui.Disc(stage, "You", Brand.Gold, X + S / 2 - 13, Y + S / 2 - 13, 26).rectTransform; Ui.Disc(_you, "Dot", Brand.Ink, 7, 7, 12);
            _title = Ui.Label(stage, "Loading map", "Bold", 44, Color.white, 460, Y + S + 34, 1000, 60, TextAnchor.MiddleCenter);
            Ui.Label(stage, areaName, "Regular", 26, Brand.Muted, 460, Y + S + 92, 1000, 40, TextAnchor.MiddleCenter);
            _barWidth = 900f; Ui.Rounded(stage, "Track", new Color(1f, 1f, 1f, 0.12f), 510, Y + S + 150, _barWidth, 16, 8); _bar = Ui.Rounded(stage, "Bar", Brand.Gold, 510, Y + S + 150, 16, 16, 8);
            _percent = Ui.Label(stage, "0%", "SemiBold", 24, Color.white, 460, Y + S + 176, 1000, 36, TextAnchor.MiddleCenter); _canvas.gameObject.SetActive(false);
        }

        static RawImage Raw(Transform parent, string name, float x, float y, float s)
        { var go = new GameObject(name, typeof(RectTransform), typeof(RawImage)); Ui.Place(go, parent, Ui.Anchor.TopLeft, x, y, s, s); var r = go.GetComponent<RawImage>(); r.raycastTarget = false; return r; }

        void Show(float f) { f = Mathf.Clamp01(f); _bar.rectTransform.sizeDelta = new Vector2(Mathf.Max(16f, _barWidth * f), 16f); _percent.text = Mathf.RoundToInt(f * 100f) + "%"; }

        /// <summary>Paints the area's map: land and water, every street (wide roads thicker, the main drive in gold), the player.</summary>
        void Paint(Vector3 at, float yaw)
        {
            var m = _route.Model; float half = _metres * 1.15f, x0 = _centre.X - half, z0 = _centre.Z - half, span = half * 2f;
            var lt = new Texture2D(LandPx, LandPx, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var lp = new Color32[LandPx * LandPx]; var land = new Color32(58, 62, 58, 255); var sea = new Color32(26, 62, 92, 255);
            for (int j = 0; j < LandPx; j++) for (int i = 0; i < LandPx; i++) lp[j * LandPx + i] = m.Water == null || m.Water.Shore(x0 + (i + 0.5f) * span / LandPx, z0 + (j + 0.5f) * span / LandPx) > 0f ? land : sea;
            lt.SetPixels32(lp); lt.Apply(false); Swap(_land, lt);
            var rt = new Texture2D(MapPx, MapPx, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[MapPx * MapPx]; var street = new Color32(205, 208, 212, 255); var gold = new Color32(249, 181, 33, 255);
            void Dot(float x, float z, int r, Color32 c)
            {
                int u = (int)((x - x0) / span * MapPx), v = (int)((z - z0) / span * MapPx);
                for (int b = -r; b <= r; b++) for (int a = -r; a <= r; a++) if (a * a + b * b <= r * r + 1 && u + a >= 0 && v + b >= 0 && u + a < MapPx && v + b < MapPx) px[(v + b) * MapPx + u + a] = c;
            }
            float step = span / MapPx * 1.2f;
            void Line(RoadCorridor c, int r, Color32 col) { for (float s = 0f; s <= c.Length; s += step) { var p = c.Spline.PositionAt(s); if (p.X > x0 - 20f && p.X < x0 + span + 20f && p.Z > z0 - 20f && p.Z < z0 + span + 20f) Dot(p.X, p.Z, r, col); } }
            foreach (var c in m.AllCorridors) if (c != m.Main) Line(c, c.MaxFormationHalf > 9f ? 2 : 1, street);
            Line(m.Main, 2, gold); rt.SetPixels32(px); rt.Apply(false); Swap(_roads, rt);
            float S = _land.rectTransform.sizeDelta.x, ox = _land.rectTransform.anchoredPosition.x, oy = _land.rectTransform.anchoredPosition.y;
            _you.anchoredPosition = new Vector2(ox + (at.x - x0) / span * S - 13f, oy - (1f - (at.z - z0) / span) * S + 13f);
        }
        static void Swap(RawImage r, Texture2D t) { var old = r.texture; r.texture = t; if (old != null) Destroy(old); }
    }
}
