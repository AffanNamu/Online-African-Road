using System.Globalization;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Test pages only (?smoke=drive&amp;hold=1&amp;orbit=35:12:7,145:12:7): shows the player's vehicle from chosen sides, one after the other, for the review pictures. Each shot is yaw : height angle : distance in
    /// metres, yaw 0 looking at the front. The page is told when a shot stands ("[Review] shot 0"). Nothing in the live game adds this component.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class VehicleReviewCam : MonoBehaviour
    {
        public DrivingSession Drive; Vector3[] _shots; int _i = -1; bool _released; float _next, _from = -1f; const float Seconds = 45f;

        public static void Add(DrivingSession drive, string shots)
        {
            var list = new System.Collections.Generic.List<Vector3>();
            foreach (var s in shots.Split(',')) { var p = s.Split(':'); if (p.Length == 3 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var h) && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) list.Add(new Vector3(y, h, Mathf.Clamp(d, 1f, 60f))); }
            if (list.Count == 0) return; var c = new GameObject("VehicleReviewCam").AddComponent<VehicleReviewCam>(); c.Drive = drive; c._shots = list.ToArray();
        }

        void LateUpdate()
        {
            var v = Drive != null ? Drive.Vehicle : null; var cam = Camera.main; if (v == null || cam == null) return;
            if (_from < 0f) { bool held = v.GetComponent<Rigidbody>().constraints == RigidbodyConstraints.FreezeAll; if (!held) _released = true; if (!held || !_released) return; _from = Time.unscaledTime + 4f; }      // once the vehicle has settled and is held
            if (Time.unscaledTime < _from) return;
            if (_i < 0 || Time.unscaledTime > _next) { if (_i == _shots.Length - 1) return; _i++; _next = Time.unscaledTime + Seconds; Debug.Log($"[Review] shot {_i} yaw={_shots[_i].x} height={_shots[_i].y} distance={_shots[_i].z}"); }
            var s = _shots[_i]; var aim = v.transform.position + Vector3.up * (v.definition != null && v.definition.category == ARO.Vehicles.VehicleCategory.Car ? 0.62f : 1.5f);
            var dir = Quaternion.Euler(-s.y, v.transform.eulerAngles.y + s.x, 0f) * Vector3.forward; cam.transform.position = aim + dir * s.z; cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up); cam.fieldOfView = 38f; cam.nearClipPlane = 0.1f;
        }
    }
}
