using ARO.NetCore;
using UnityEngine;

namespace ARO.Vehicles
{
    /// <summary>
    /// The two layers of online play. Another player's car meets nothing in the physics engine: not the ground, the houses, the local computer traffic or a third player's car, all of which its own driver's game takes care
    /// of, and not the local player's car either: the crash of the two is worked out by the game itself (CarCrash, PlayerBumper). The numbers have no names in the project settings and need none (30 is the showroom's).
    /// </summary>
    public static class VehicleLayers
    {
        public const int Mine = 28, Others = 29;
        /// <summary>For looking at the world (rays of the camera and of the ground search): everything but the other players' cars.</summary>
        public const int NotOthers = ~(1 << Others);
        static bool _set;
        public static void Set() { if (_set) return; _set = true; for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(Others, i, true); }
        /// <summary>The boxes under `root` go onto the layer; wheels stay where they are (they look for ground, and must not climb onto another car).</summary>
        public static void Put(GameObject root, int layer) { Set(); foreach (var c in root.GetComponentsInChildren<Collider>(true)) if (!(c is WheelCollider)) c.gameObject.layer = layer; }

        /// <summary>
        /// Another player's car is one upright box over all of its ground, for whoever looks for it with a ray. Returns the ground it covers.
        /// </summary>
        public static Bounds Wall(GameObject root)
        {
            var b = BoxOf(root); foreach (var o in root.GetComponentsInChildren<Collider>(true)) o.enabled = false;
            float low = -0.4f, high = Mathf.Max(b.center.y + b.extents.y, 1.5f) + 0.5f; var c = root.AddComponent<BoxCollider>(); c.center = new Vector3(b.center.x, (low + high) * 0.5f, b.center.z); c.size = new Vector3(b.size.x, high - low, b.size.z); root.layer = Others; Set(); return b;
        }

        /// <summary>A body as a crash sees it (ARO.NetCore.CarCrash): its box on the road and how the middle of that box moves.</summary>
        public static Slab SlabOf(Rigidbody rb, in Bounds box, float kg)
        {
            var c = rb.position + rb.rotation * box.center; var r = c - rb.worldCenterOfMass; var v = rb.linearVelocity; float w = rb.angularVelocity.y;
            return new Slab { X = c.x, Z = c.z, Yaw = rb.rotation.eulerAngles.y, HalfW = box.extents.x, HalfL = box.extents.z, Kg = kg, Turn = w, Vx = v.x + w * r.z, Vz = v.z - w * r.x };
        }
        /// <summary>Gives the body what the crash changed, and lets it nod: a car that is stopped dips its nose, one that is pushed on lifts it a little.</summary>
        public static void Give(Rigidbody rb, in Bounds box, in Slab was, in Slab now)
        {
            var r = rb.worldCenterOfMass - (rb.position + rb.rotation * box.center); float w = now.Turn - was.Turn; var dv = new Vector3(now.Vx - was.Vx + w * r.z, 0f, now.Vz - was.Vz - w * r.x);
            rb.linearVelocity += dv; rb.angularVelocity += new Vector3(0f, w, 0f) + Vector3.ClampMagnitude(Vector3.Cross(Vector3.up, dv) * -0.05f, 0.45f);
        }

        /// <summary>The ground that the boxes of a vehicle cover, in its own space.</summary>
        public static Bounds BoxOf(GameObject root)
        {
            var b = new Bounds(); bool any = false; var t = root.transform;
            foreach (var c in root.GetComponentsInChildren<BoxCollider>(true)) { var at = t.InverseTransformPoint(c.transform.TransformPoint(c.center)); var one = new Bounds(at, c.size); if (any) b.Encapsulate(one); else { b = one; any = true; } }
            return any ? b : new Bounds(new Vector3(0f, 1f, 0f), new Vector3(2f, 2f, 4.6f));
        }
    }
}
