using ARO.Multiplayer;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ARO.Game
{
    /// <summary>
    /// Test pages only. A browser without a graphics card needs most of a second to draw one picture of the road, and nobody can test a crash at one picture a second. F9: the cameras stop drawing the world (the game itself goes on at
    /// full speed), and again: they draw. F8: a view from beside the road of the player's car and the nearest other player's, for the pictures of a crash.
    /// </summary>
    [DefaultExecutionOrder(1100)]
    public sealed class OnlineTestEyes : MonoBehaviour
    {
        bool _shut, _side; readonly System.Collections.Generic.Dictionary<Camera, int> _was = new System.Collections.Generic.Dictionary<Camera, int>(); int _frames; float _t0; Vector3 _dir;
        void Start() => PlayerBumper.Trace = true;

        void Update()
        {
            var k = Keyboard.current; if (k == null) return; _frames++;
            if (k.f9Key.wasPressedThisFrame)
            {
                _shut = !_shut; if (!_shut) { foreach (var w in _was) if (w.Key != null) w.Key.cullingMask = w.Value; _was.Clear(); }
                Debug.Log($"[Eyes] {(_shut ? "shut" : "open")} frames={_frames / Mathf.Max(0.1f, Time.realtimeSinceStartup - _t0):F1}/s"); _frames = 0; _t0 = Time.realtimeSinceStartup;
            }
            if (k.f8Key.wasPressedThisFrame) { _side = !_side; _dir = Vector3.zero; Debug.Log("[Eyes] side " + _side); }
        }

        void LateUpdate()
        {
            if (_shut) foreach (var c in Camera.allCameras) if (c.cullingMask != 0) { _was[c] = c.cullingMask; c.cullingMask = 0; }
            if (!_side) return; var me = NetVisualContext.LocalVehicle(); var cam = Camera.main; if (me == null || cam == null) return; Transform other = null;
            foreach (var a in NetworkVehicle.Active) if (!a.IsMine && a.Shown != null && (other == null || (a.Shown.transform.position - me.transform.position).sqrMagnitude < (other.position - me.transform.position).sqrMagnitude)) other = a.Shown.transform;
            var at = other != null ? (me.transform.position + other.position) * 0.5f : me.transform.position; if (_dir == Vector3.zero) _dir = (me.transform.right * 0.92f - me.transform.forward * 0.4f).normalized;
            float apart = other != null ? Vector3.Distance(me.transform.position, other.position) : 0f; var from = at + _dir * Mathf.Clamp(6.5f + apart * 0.5f, 8f, 20f) + Vector3.up * 2.6f; cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at + Vector3.up * 0.7f - from, Vector3.up)); cam.fieldOfView = 48f;
        }
    }
}
