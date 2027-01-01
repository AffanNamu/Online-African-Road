using ARO.Multiplayer;
using ARO.Vehicles;
using ARO.World;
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
        bool _shut, _side; float _scale = 1f; readonly System.Collections.Generic.List<Canvas> _sheets = new System.Collections.Generic.List<Canvas>(); readonly System.Collections.Generic.Dictionary<Camera, int> _was = new System.Collections.Generic.Dictionary<Camera, int>(); int _frames; float _t0; Vector3 _dir;
        void Start() => PlayerBumper.Trace = true;
        VehicleController _car;
        void Hurt(Vector3 at, Vector3 way, float add) { if (_car == null) return; string near = ""; foreach (var c in Physics.OverlapSphere(_car.transform.TransformPoint(at), 0.6f)) if (!c.transform.IsChildOf(_car.transform)) near += c.name + " "; Debug.Log($"[Bump] damage +{add:F1} now {_car.damagePct:F0} at {at.x:F1},{at.y:F1},{at.z:F1} way {way.x:F1},{way.y:F1},{way.z:F1} speed {_car.SpeedKmh:F0} near: {near}"); }

        void Update()
        {
            var now = NetVisualContext.LocalVehicle(); if (now != _car) { if (_car != null) _car.Hit -= Hurt; _car = now; if (_car != null) _car.Hit += Hurt; }
            var k = Keyboard.current; if (k == null) return; _frames++;
            if (k.f9Key.wasPressedThisFrame)
            {
                _shut = !_shut; if (_shut) { _scale = RenderingRig.Scale; RenderingRig.Scale = 0.1f; }
                else { RenderingRig.Scale = _scale; foreach (var w in _was) if (w.Key != null) w.Key.cullingMask = w.Value; _was.Clear(); foreach (var c in _sheets) if (c != null) c.enabled = true; _sheets.Clear(); }
                Debug.Log($"[Eyes] {(_shut ? "shut" : "open")} frames={_frames / Mathf.Max(0.1f, Time.realtimeSinceStartup - _t0):F1}/s"); _frames = 0; _t0 = Time.realtimeSinceStartup;
            }
            if (k.f10Key.wasPressedThisFrame && SmokeMode.E2E) { var g = FindFirstObjectByType<GateKeeper>(); if (g != null) g.TestLeave(); }
            if (k.f8Key.wasPressedThisFrame) { _side = !_side; _dir = Vector3.zero; Debug.Log("[Eyes] side " + _side); }
        }

        void LateUpdate()
        {
            if (_shut && Time.frameCount % 8 == 0) foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.isRootCanvas && c.enabled) { _sheets.Add(c); c.enabled = false; }
            if (_shut) foreach (var c in Camera.allCameras) if (c.cullingMask != 0) { _was[c] = c.cullingMask; c.cullingMask = 0; }
            if (!_side) return; var me = NetVisualContext.LocalVehicle(); var cam = Camera.main; if (me == null || cam == null) return; Transform other = null;
            foreach (var a in NetworkVehicle.Active) if (!a.IsMine && a.Shown != null && (other == null || (a.Shown.transform.position - me.transform.position).sqrMagnitude < (other.position - me.transform.position).sqrMagnitude)) other = a.Shown.transform;
            var at = other != null ? (me.transform.position + other.position) * 0.5f : me.transform.position; float far = Mathf.Clamp(5.5f + (other != null ? Vector3.Distance(me.transform.position, other.position) : 0f) * 0.6f, 7f, 18f);
            if (_dir == Vector3.zero)      // whichever side has the free view
            {
                float best = -1f; foreach (float s in new[] { 1f, -1f }) foreach (float b in new[] { -0.5f, 0.5f, 0f }) { var d = (me.transform.right * s + me.transform.forward * b).normalized; var up = at + Vector3.up * 1.6f; float free = Physics.Raycast(up, d, out var hit, far + 1f, VehicleLayers.NotOthers & ~(1 << VehicleLayers.Mine), QueryTriggerInteraction.Ignore) ? hit.distance : far + 1f; if (free > best + 0.5f) { best = free; _dir = d; } }
            }
            var from = at + _dir * far + Vector3.up * 2.4f; cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at + Vector3.up * 0.7f - from, Vector3.up)); cam.fieldOfView = 48f;
        }
    }
}
