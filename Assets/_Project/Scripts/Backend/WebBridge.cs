using System.Runtime.InteropServices;
using UnityEngine;

namespace ARO.Backend
{
    /// <summary>Thin bridge to the browser (WebGL only; harmless elsewhere). Implemented in Plugins/WebGL/ARO_Web.jslib.</summary>
    public static class WebBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void ARO_Redirect(string url);
        [DllImport("__Internal")] static extern void ARO_ClearUrlHash();
        [DllImport("__Internal")] static extern string ARO_BrowserLocale();
        [DllImport("__Internal")] static extern void ARO_Screen(float[] six);
        public const bool IsWeb = true;
        public static bool ScreenInfo(float[] six) { try { ARO_Screen(six); return six[0] > 0f; } catch (System.Exception) { return false; } }
        public static void Redirect(string url) => ARO_Redirect(url);
        public static void ClearUrlHash() => ARO_ClearUrlHash();
        public static string BrowserLocale() { try { return ARO_BrowserLocale() ?? ""; } catch (System.Exception) { return ""; } }
#else
        public const bool IsWeb = false;
        public static void Redirect(string url) => Application.OpenURL(url);
        public static void ClearUrlHash() { }
        public static string BrowserLocale() => "";
        /// <summary>The page in CSS pixels and its safe area (width, height, left, right, top, bottom). False outside a browser.</summary>
        public static bool ScreenInfo(float[] six) => false;
#endif
        /// <summary>The page address without query or fragment: where OAuth providers should send the player back to.</summary>
        public static string PageBase
        {
            get { string u = Application.absoluteURL ?? ""; int i = u.IndexOfAny(new[] { '#', '?' }); return i >= 0 ? u.Substring(0, i) : u; }
        }
    }
}
