using UnityEngine;

namespace ARO.Vehicles
{
    /// <summary>
    /// The contract between a production vehicle model and the driving code. An artist builds a prefab
    /// (body, cab, glass, trailer, mirrors, interior) with WheelColliders and wheel meshes assigned here;
    /// no gameplay code changes. Trucks, buses and vans all use this same rig.
    /// </summary>
    public class VehicleRig : MonoBehaviour
    {
        public WheelAxle[] axles;
        public Transform centerOfMass, cockpitCameraAnchor, exhaust;
        [Header("Cameras (all optional: a vehicle without them uses the per-category placeholder positions)")]
        [Tooltip("Front bumper / low front camera position, looking forward.")]
        public Transform bumperCameraAnchor;
        [Tooltip("The driver at the wheel. Without a complete DriverRig the Driver cabin view is unavailable.")]
        public DriverRig driverRig;
        [Tooltip("Hidden while the camera looks through the driver's own eyes (the driver's head).")]
        public Renderer[] hideInCockpit;
        [Tooltip("The tablet in the cabin, which the game draws the map on. Null when the model has none.")]
        public VehicleScreen screen;
        [Header("Lights (emissive renderers use _EmissionColor; Lights are optional real lights)")]
        public Light[] headlightLights;
        public Renderer[] headlightEmitters, brakeEmitters, reverseEmitters, indicatorLeftEmitters, indicatorRightEmitters;
        [System.NonSerialized] public Transform coupling;  // the plate a trailer rests on, for the head of a long truck; null for every other vehicle
        [System.NonSerialized] public LampGlow glow;      // the light around the lamps, when the model names its lamps
        [Header("Surface")]
        public Renderer[] dirtyRenderers;   // body panels that receive road-grime tint
    }
}
