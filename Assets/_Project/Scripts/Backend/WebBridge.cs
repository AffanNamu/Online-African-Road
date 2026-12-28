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
        [DllImport("__Internal")] static extern void ARO_KeepPlace(string text);
        [DllImport("__Internal")] static extern string ARO_KeptPlace();
        [DllImport("__Internal")] static extern int ARO_File(string url);
        [DllImport("__Internal")] static extern void ARO_FileTake(byte[] into, int size);
        public static void KeepPlace(string text) { try { ARO_KeepPlace(text); } catch (System.Exception) { } }
        public static string KeptPlace() { try { return ARO_KeptPlace() ?? ""; } catch (System.Exception) { return ""; } }
        /// <summary>A file of the page's own folder, or null when it is not there.</summary>
        public static byte[] File(string url) { int n = ARO_File(url); if (n <= 0) return null; var b = new byte[n]; ARO_FileTake(b, n); return b; }
        public const bool IsWeb = true;
        public static bool ScreenInfo(float[] six) { try { ARO_Screen(six); return six[0] > 0f; } catch (System.Exception) { return false; } }
        public static void Redirect(string url) => ARO_Redirect(url);
        public static void ClearUrlHash() => ARO_ClearUrlHash();
        public static string BrowserLocale() { try { return ARO_BrowserLocale() ?? ""; } catch (System.Exception) { return ""; } }
#else
        public const bool IsWeb = false;
        public static void KeepPlace(string text) { }
        public static string KeptPlace() => "";
        public static byte[] File(string url) => null;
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
