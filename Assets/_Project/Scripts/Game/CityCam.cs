using System.Globalization;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Test pages only (?smoke=drive&amp;hold=1&amp;cams=x,y,z,yaw,pitch~x,y,z,yaw,pitch): once the vehicle is held, parks the camera at the next place every time N is pressed and logs "[CityCam] shot N of M" when it has stood there long enough
    /// for the picture, so a city can be compared with photographs taken from the same spots. It changes nothing else.
    /// </summary>
    public class CityCam : MonoBehaviour
    {
        public DrivingSession Drive; public AreaLoader Loader; public Vector3[] At; public Vector2[] Look; int _i = -1, _frames; float _next = -1f; bool _said;

        public static bool TryParse(string s, out Vector3[] at, out Vector2[] look)
        {
            at = null; look = null; if (string.IsNullOrEmpty(s)) return false; var parts = s.Split('~'); if (parts.Length > 12) return false; at = new Vector3[parts.Length]; look = new Vector2[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var v = parts[i].Split(','); if (v.Length != 5) return false; var f = new float[5]; for (int k = 0; k < 5; k++) if (!float.TryParse(v[k], NumberStyles.Float, CultureInfo.InvariantCulture, out f[k])) return false;
                at[i] = new Vector3(f[0], f[1], f[2]); look[i] = new Vector2(f[4], f[3]);
            }
            return true;
        }

        void LateUpdate()
        {
            if (Drive == null || Drive.Vehicle == null || (Loader != null && Loader.Busy) || Time.unscaledTime < 8f) return;
            if (_i < 0) { var k = UnityEngine.InputSystem.Keyboard.current; if (k == null || !k.nKey.wasPressedThisFrame) return; var follow = FindFirstObjectByType<FollowCamera>(); if (follow != null) follow.enabled = false; Step(); }
            else if (_said && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.nKey.wasPressedThisFrame) Step();
            var cam = Camera.main; if (cam == null || _i >= At.Length) return; cam.transform.SetPositionAndRotation(At[_i], Quaternion.Euler(Look[_i].x, Look[_i].y, 0f)); _frames++;
            if (!_said && _frames > 4 && Time.unscaledTime > _next) { _said = true; Debug.Log($"[CityCam] shot {_i + 1} of {At.Length}"); }
        }
        void Step() { if (_i + 1 >= At.Length) return; _i++; _frames = 0; _said = false; _next = Time.unscaledTime + 3f; }
    }
}
