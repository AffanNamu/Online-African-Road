using System;
using System.Globalization;
using ARO.Backend;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Test pages that remember (?remember=1): a phone may close a page that takes much memory and load it again by itself; the drive then goes on in the same vehicle, at the same place, facing the same way, instead of at the start.
    /// Kept by the browser (WebBridge.KeepPlace) while the player drives, and forgotten when the page is left on purpose.
    /// </summary>
    public static class LastPlace
    {
        const double Minutes = 60; static string[] _kept; static bool _read; static float _next;
        static bool On => WebBridge.IsWeb && SmokeMode.Drive && (Application.absoluteURL ?? "").Contains("remember=1");
        static double Now => (DateTime.UtcNow - new DateTime(2020, 1, 1)).TotalMinutes;

        static string[] Kept
        {
            get
            {
                if (_read) return _kept; _read = true; if (!On) return null; var p = WebBridge.KeptPlace().Split('|');
                if (p.Length == 7 && double.TryParse(p[6], NumberStyles.Float, CultureInfo.InvariantCulture, out double at) && Now - at < Minutes && Now >= at) { _kept = p; Debug.Log("[Place] the page was loaded again " + (Now - at).ToString("F1") + " minutes after " + p[0] + " (" + p[2] + ", " + p[4] + ") in " + p[1]); }
                return _kept;
            }
        }
        /// <summary>The map to go on in, until the vehicle stands there (Take then tells SmokeMode).</summary>
        public static string Route => Kept?[0];
        /// <summary>The page was loaded again in the middle of a drive.</summary>
        public static bool Going => Kept != null;

        /// <summary>Where the drive goes on in this map; false when there is nothing to go on with. Only once: the next start is an ordinary one.</summary>
        public static bool Take(string route, string vehicle, out Vector3 at, out Quaternion facing)
        {
            at = Vector3.zero; facing = Quaternion.identity; var p = Kept; _kept = null; if (p == null || p[0] != route) return false; SmokeMode.Travelled = route; if (p[1] != vehicle) return false; var n = new float[4];
            for (int i = 0; i < 4; i++) if (!float.TryParse(p[i + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i])) return false;
            at = new Vector3(n[0], n[1], n[2]); facing = Quaternion.Euler(0f, n[3], 0f); return true;
        }

        /// <summary>Called about once a second with a place where the vehicle stands well on the road.</summary>
        public static void Keep(string route, string vehicle, Vector3 p, float yaw)
        {
            if (!On || Time.unscaledTime < _next) return; _next = Time.unscaledTime + 2f; string F(float v) => v.ToString("F2", CultureInfo.InvariantCulture);
            WebBridge.KeepPlace(string.Join("|", route, vehicle, F(p.x), F(p.y), F(p.z), F(yaw), Now.ToString("F2", CultureInfo.InvariantCulture)));
        }
    }
}
