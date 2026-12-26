using UnityEngine;

namespace ARO.Vehicles
{
    /// <summary>
    /// The two physics layers of online play. Another player's car meets only the local player's car and the body behind it: never the ground, the houses, the local computer traffic or a third player's car, all of which
    /// its own driver's game takes care of. The numbers have no names in the project settings and need none (30 is the showroom's).
    /// </summary>
    public static class VehicleLayers
    {
        public const int Mine = 28, Others = 29;
        /// <summary>For looking at the world (rays of the camera and of the ground search): everything but the other players' cars.</summary>
        public const int NotOthers = ~(1 << Others);
        static bool _set;
        public static void Set() { if (_set) return; _set = true; for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(Others, i, i != Mine); }
        /// <summary>The boxes under `root` go onto the layer; wheels stay where they are (they look for ground, and must not climb onto another car).</summary>
        public static void Put(GameObject root, int layer) { Set(); foreach (var c in root.GetComponentsInChildren<Collider>(true)) if (!(c is WheelCollider)) c.gameObject.layer = layer; }

        /// <summary>The ground that the boxes of a vehicle cover, in its own space.</summary>
        public static Bounds BoxOf(GameObject root)
        {
            var b = new Bounds(); bool any = false; var t = root.transform;
            foreach (var c in root.GetComponentsInChildren<BoxCollider>(true)) { var at = t.InverseTransformPoint(c.transform.TransformPoint(c.center)); var one = new Bounds(at, c.size); if (any) b.Encapsulate(one); else { b = one; any = true; } }
            return any ? b : new Bounds(new Vector3(0f, 1f, 0f), new Vector3(2f, 2f, 4.6f));
        }
    }
}
