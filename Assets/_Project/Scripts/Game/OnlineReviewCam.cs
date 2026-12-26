using ARO.Multiplayer;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>Test pages only (&amp;netcam=1): the camera shows the first OTHER player's car from its front corner, then their driver through the side window, for the review pictures ("[Online] shot 0").</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class OnlineReviewCam : MonoBehaviour
    {
        const float Seconds = 90f; int _shot = -1; float _next = -1f;

        void LateUpdate()
        {
            NetworkVehicle other = null; foreach (var a in NetworkVehicle.Active) if (!a.IsMine && a.Shown != null) { other = a; break; }
            var cam = Camera.main; if (other == null || cam == null) return;
            if (_next < 0f) { _next = Time.unscaledTime + 3f; foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.renderMode != RenderMode.WorldSpace) c.enabled = false; }      // the picture is of the car, not of the instruments
            if (Time.unscaledTime > _next && _shot < 1) { _shot++; _next = Time.unscaledTime + Seconds; Debug.Log("[Online] shot " + _shot); }
            var t = other.Shown.transform; var head = t.position + Vector3.up * 1.2f; var rig = other.Shown.GetComponentInChildren<DriverRig>(true); if (rig != null && rig.cabinCameraAnchor != null && rig.steeringWheel != null) { var w = rig.steeringWheel.position; head = w - t.forward * 0.55f + Vector3.up * 0.28f; }
            var side = t.InverseTransformPoint(head).x <= 0f ? -1f : 1f; Vector3 aim, from;      // the side the driver sits on
            if (_shot <= 0) { aim = t.position + Vector3.up * 0.8f; from = aim + t.rotation * new Vector3(side * 3.6f, 1.0f, 5.6f); }
            else { aim = head; from = head + t.rotation * new Vector3(side * 1.75f, 0.12f, 0.75f); }
            cam.transform.position = from; cam.transform.rotation = Quaternion.LookRotation(aim - from, Vector3.up); cam.fieldOfView = 38f; cam.nearClipPlane = 0.1f;
        }
    }
}
