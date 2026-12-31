using ARO.NetCore;
using ARO.Vehicles;
using ARO.World;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Test pages only (?smoke=drive&amp;people=1&amp;react=run|push): people are put on the road before the player's car, which drives at them at a steady speed, and the camera stands beside the road. `run`: they
    /// see it from far and run; `push`: somebody steps out so close before it that it touches them. The game goes on in steps of a twentieth of a second and stands still at every picture, however slowly the test
    /// computer draws: "[ReactCam] shot N at T: what they are doing". The people, their reactions, the car and its speed loss are the game's own.
    /// </summary>
    public class ReactCam : MonoBehaviour
    {
        public CrowdRenderer crowd; public DrivingSession drive;
        const float StepS = 0.05f; float _ready = -1f, _t = -1f, _hold; int _shot; Vector3 _at, _fwd, _right; float _speed; bool _push, _off; readonly System.Collections.Generic.List<CrowdAgent> _who = new System.Collections.Generic.List<CrowdAgent>();
        static readonly float[] RunAt = { 0.2f, 1.0f, 1.5f, 1.9f, 2.4f, 3.0f, 4.6f, 7.5f }, PushAt = { 0.1f, 0.35f, 0.5f, 0.7f, 1.0f, 1.6f, 2.6f, 3.6f, 7.5f };

        void Update()
        {
            var v = drive != null ? drive.Vehicle : null; if (v == null || crowd == null || !crowd.Real || drive.Holding) return; if (_ready < 0f) { _ready = Time.unscaledTime + 9f; return; } if (Time.unscaledTime < _ready) return;
            if (_t < 0f) Begin(v); if (_hold > 0f) { if (Time.unscaledTime < _hold) return; _hold = -1f; Time.timeScale = 1f; Time.captureDeltaTime = StepS; }
        }

        void Begin(VehicleController v)
        {
            _t = 0f; _push = SmokeMode.React == "push"; var tr = v.transform; _fwd = tr.forward; _fwd.y = 0f; _fwd.Normalize(); _right = Vector3.Cross(Vector3.up, _fwd); _speed = _push ? 9.5f : 12f; float far = _push ? 4.9f : 27f; _at = tr.position + _fwd * far;
            int[] looks = _push ? new[] { 2 } : new[] { 0, 7, 8 }; float[] side = _push ? new[] { 0.35f } : new[] { 0.5f, -0.7f, 0.1f }, ahead = _push ? new[] { 0f } : new[] { 0f, 1.6f, 3.2f };
            for (int i = 0; i < looks.Length; i++) { var p = _at + _right * side[i] + _fwd * ahead[i]; var a = new CrowdAgent { Design = looks[i], Colourway = i, Skin = i % 3, Rank = 0.1f * i, Offset = 0.3f * i, Source = "test", Spot = new V3(p.x, Ground(p), p.z), Yaw = Quaternion.LookRotation(i % 2 == 0 ? _right : -_right).eulerAngles.y }; crowd.Extra.Add(a); _who.Add(a); }
            var follow = FindFirstObjectByType<FollowCamera>(); if (follow != null) follow.enabled = false; Time.captureDeltaTime = StepS; Debug.Log($"[ReactCam] {(_push ? "push" : "run")}: {looks.Length} people {far:0} m before the car, {_speed * 3.6f:0} km/h");
        }
        float Ground(Vector3 p) => crowd.streamer.route != null ? crowd.streamer.route.GroundY(p.x, p.z, p.y) : p.y;

        void FixedUpdate()
        {   // a steady speed straight on until it is past them, then it stops as a driver would
            if (_t < 0f || drive.Vehicle == null) return; var rb = drive.Vehicle.GetComponent<Rigidbody>(); if (rb == null || rb.isKinematic) return; float past = Vector3.Dot(drive.Vehicle.transform.position - _at, _fwd); var u = rb.linearVelocity; float now = Vector3.Dot(u, _fwd);
            if (past < 1.5f && !_off) { float want = Mathf.Max(now, _speed - (crowd.Motion.Pushes > 0 ? 0.6f : 0f)); rb.linearVelocity = _fwd * want + Vector3.up * u.y; rb.angularVelocity = Vector3.zero; } else { _off = true; rb.linearVelocity = _fwd * Mathf.Max(0f, now - 5.5f * Time.fixedDeltaTime) + Vector3.up * u.y; rb.angularVelocity = Vector3.zero; }
        }

        void LateUpdate()
        {
            if (_t < 0f) return; var cam = Camera.main; if (cam == null) return; if (_hold <= 0f) _t += Time.deltaTime; var times = _push ? PushAt : RunAt;
            var look = _at; if (_who.Count > 0) { var p = crowd.Motion.Of(_who[0]); if (p != null) look = new Vector3(p.X, p.Y, p.Z); } look = Vector3.Lerp(_at, look, 0.75f);
            cam.transform.position = _at + _fwd * (_push ? 5.2f : 8.5f) - _right * (_push ? 4.4f : 4.6f) + Vector3.up * 1.9f; cam.transform.LookAt(look + Vector3.up * 0.85f);
            if (_hold > 0f || _shot >= times.Length || _t < times[_shot]) return; _shot++; string doing = ""; foreach (var a in _who) { var p = crowd.Motion.Of(a); doing += (p != null ? p.Doing.ToString() : "calm") + " "; }
            Debug.Log($"[ReactCam] shot {_shot} at {_t:0.00}: {doing}ran={crowd.Motion.Ran} pushed={crowd.Motion.Pushes} speed={drive.Vehicle.SpeedKmh:0}"); Time.captureDeltaTime = 0f; Time.timeScale = 0f; _hold = Time.unscaledTime + 9f;
        }
    }
}
