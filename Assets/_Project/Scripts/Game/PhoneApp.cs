#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// What only the phone apps need (docs/PHONE_APPS.md); the web page does not contain it. The screen stays on while somebody drives (a thumb that rests on the gas is not a touch every second), and a TEST app
    /// shows one small line at the bottom: its number, how long it took to open and the pictures per second, so the owner can judge a real phone and send a screenshot. A store app has no such line.
    /// </summary>
    public sealed class PhoneApp : MonoBehaviour
    {
        static float _open = -1f;
        DrivingSession _drive; Text _line; int _frames; float _since, _slowest; bool _awake;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { var go = new GameObject("PhoneApp"); DontDestroyOnLoad(go); go.AddComponent<PhoneApp>(); }

        static bool IsTest => Application.identifier.EndsWith(".test");

        void Start()
        {
            Debug.Log($"[Phone] {Application.identifier} {Application.version} on {SystemInfo.deviceModel}, {SystemInfo.operatingSystem}, {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}), memory {SystemInfo.systemMemorySize} MB, screen {Screen.width}x{Screen.height} safe {Screen.safeArea}");
            if (!IsTest) return;
            var c = new GameObject("TestLine").AddComponent<Canvas>(); c.transform.SetParent(transform, false); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 30000;
            var s = c.gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1600, 720); s.matchWidthOrHeight = 1f;
            _line = new GameObject("Line").AddComponent<Text>(); _line.transform.SetParent(c.transform, false); _line.raycastTarget = false; _line.font = Brand.FontOf("SemiBold"); _line.fontSize = 17; _line.alignment = TextAnchor.LowerCenter;
            _line.color = new Color(1f, 1f, 1f, 0.6f); _line.horizontalOverflow = HorizontalWrapMode.Overflow; _line.verticalOverflow = VerticalWrapMode.Overflow;
            var r = _line.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0f); r.anchoredPosition = new Vector2(0f, 4f); r.sizeDelta = new Vector2(700f, 24f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_open < 0f && Time.frameCount > 2) { _open = Time.realtimeSinceStartup; Debug.Log("[Phone] first pictures after " + _open.ToString("0.0", CultureInfo.InvariantCulture) + " s"); dt = 0f; _since = 0f; _frames = 0; }
            _frames++; _since += dt; if (dt > _slowest) _slowest = dt;
            if (_since < 1f) return;
            if (_drive == null) _drive = FindFirstObjectByType<DrivingSession>();
            bool driving = _drive != null && _drive.Vehicle != null && _drive.Active;
            if (driving != _awake) { _awake = driving; Screen.sleepTimeout = driving ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting; }
            if (_line != null) _line.text = string.Format(CultureInfo.InvariantCulture, "TEST {0}   opened in {1:0.0} s   {2:0} pictures a second   slowest {3:0} ms", Application.version, _open, _frames / _since, _slowest * 1000f);
            _frames = 0; _since = 0f; _slowest = 0f;
        }
    }
}
#endif
