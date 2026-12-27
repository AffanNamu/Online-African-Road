using System.Globalization;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Test pages only (?smoke=drive&amp;hold=1&amp;orbit=35:12:7,145:12:7): shows the player's vehicle from chosen sides, one after the other, for the review pictures. Each shot is yaw : height angle : distance in
    /// metres, yaw 0 looking at the front. With &amp;watch=van_danfo_01,keke_01 each shot goes to the nearest moving vehicle of that model instead and rides beside it. The page is told when a shot stands ("[Review] shot 0"). Nothing in the live game adds this component.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class VehicleReviewCam : MonoBehaviour
    {
        public DrivingSession Drive; Vector3[] _shots; int _i = -1; bool _released; float _next, _from = -1f; string[] _watch; ARO.World.TrafficManager _traffic; Transform _who; float Seconds => _watch != null ? 70f : 45f; bool _asked;

        public static void Add(DrivingSession drive, string shots, string watch = null)
        {
            var list = new System.Collections.Generic.List<Vector3>();
            foreach (var s in shots.Split(',')) { var p = s.Split(':'); if (p.Length == 3 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var h) && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) list.Add(new Vector3(y, h, Mathf.Clamp(d, 1f, 60f))); }
            if (list.Count == 0) return; var c = new GameObject("VehicleReviewCam").AddComponent<VehicleReviewCam>(); c.Drive = drive; c._shots = list.ToArray(); if (!string.IsNullOrEmpty(watch)) c._watch = watch.Split(',');
        }

        void LateUpdate()
        {
            var v = Drive != null ? Drive.Vehicle : null; var cam = Camera.main; if (v == null || cam == null) return;
            if (_from < 0f) { bool held = v.GetComponent<Rigidbody>().constraints == RigidbodyConstraints.FreezeAll; if (!held) _released = true; if (!held || !_released) return; _from = Time.unscaledTime + 4f; }      // once the vehicle has settled and is held
            if (Time.unscaledTime < _from) return;
            if (_i < 0 || Time.unscaledTime > _next) { if (_i == (_watch ?? (System.Array)_shots).Length - 1) return; _i++; _who = null; _asked = false; _next = Time.unscaledTime + Seconds; var q = _shots[_i % _shots.Length]; Debug.Log($"[Review] shot {_i} yaw={q.x} height={q.y} distance={q.z}"); }
            if (_watch != null)
            {
                if (_traffic == null) _traffic = FindFirstObjectByType<ARO.World.TrafficManager>(); if (_traffic == null) return;
                // only where the ground around the player is built: further out the traffic drives over ground that is not there yet
                if (_who == null || !_who.gameObject.activeInHierarchy || !ARO.World.TrafficManager.Grounded(_who)) { _who = _traffic.Nearest(v.transform.position, _watch[_i], 260f, out var id); if (_who == null && !_asked) { _asked = true; _traffic.Prefer = _watch[_i]; _traffic.ClearAgents(); }      // none about: the next ones that drive up are of this model
                    if (_who == null && Time.unscaledTime > _next - Seconds + 38f) _who = _traffic.Nearest(v.transform.position, null, 260f, out id); if (_who == null) return; Debug.Log($"[Review] watching {id} (asked for {_watch[_i]})"); }
                var w = _shots[_i % _shots.Length]; var at = _who.position + Vector3.up * 0.9f; var from = Quaternion.Euler(-w.y, _who.eulerAngles.y + w.x, 0f) * Vector3.forward;
                cam.transform.position = at + from * w.z; cam.transform.rotation = Quaternion.LookRotation(-from, Vector3.up); cam.fieldOfView = 42f; cam.nearClipPlane = 0.1f; return;
            }
            var s = _shots[_i]; var aim = v.transform.position + Vector3.up * (v.definition != null && v.definition.category == ARO.Vehicles.VehicleCategory.Car ? 0.62f : 1.5f);
            if (TrailerYard.Current != null && TrailerYard.Current.On != null) aim -= v.transform.forward * 5.5f;      // a long truck with its body on: the middle of the whole
            var dir = Quaternion.Euler(-s.y, v.transform.eulerAngles.y + s.x, 0f) * Vector3.forward; cam.transform.position = aim + dir * s.z; cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up); cam.fieldOfView = 38f; cam.nearClipPlane = 0.1f;
        }
    }
}
