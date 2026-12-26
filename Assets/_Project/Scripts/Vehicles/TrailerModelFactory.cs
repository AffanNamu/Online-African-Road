using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.Vehicles
{
    /// <summary>The body of a long truck from its file (Resources/Vehicles/trailer_*.bytes): the same meshes, materials and lamps as a vehicle, with loads that can be shown one at a time and legs that move.</summary>
    public static partial class VehicleModelFactory
    {
        static PhysicsMaterial Slide;                  // a barrier turns a long truck away along its side; it does not hold on to it
        /// <summary>The boxes a file names itself ("hit_0_min", "hit_0_max", ...), at most `count`; an empty list when it names none.</summary>
        static List<BoxCollider> HitBoxes(GameObject go, VehicleAsset a, int count)
        {
            var l = new List<BoxCollider>();
            for (int i = 0; i < count; i++)
            {
                var lo = a.Find("hit_" + i + "_min"); var up = a.Find("hit_" + i + "_max"); if (lo == null || up == null) break;
                var c = go.AddComponent<BoxCollider>(); c.center = (V(lo) + V(up)) * 0.5f; c.size = new Vector3(Mathf.Abs(up.X - lo.X), Mathf.Abs(up.Y - lo.Y), Mathf.Abs(up.Z - lo.Z)); if (Slide == null) Slide = new PhysicsMaterial("steel side") { dynamicFriction = 0.12f, staticFriction = 0.12f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum }; c.sharedMaterial = Slide; l.Add(c);
            }
            return l;
        }

        /// <summary>What Trailer needs to know about the object that was built.</summary>
        internal sealed class TrailerParts
        {
            public GameObject Root; public Transform Pin, Legs; public float LegLift; public WheelCollider[] Wheels; public Transform[] WheelVisuals; public BoxCollider LegBox; public LampGlow Glow;
            public Renderer[] Brake, Left, Right, Reverse; public readonly Dictionary<string, GameObject> Loads = new Dictionary<string, GameObject>(); public Vector3[] Hoses; public Vector3 BoxMin, BoxMax;
        }

        /// <summary>A body standing with its wheels on `pos` (the place under its pin), or null when its file is not in this build. `physics` false: only to look at (other players, the garage).</summary>
        internal static TrailerParts BuildTrailer(TrailerSpec spec, Vector3 pos, Quaternion rot, bool physics)
        {
            var b = Load(spec.Id); if (b == null || !Look()) return null; var a = b.Asset; var o = new TrailerParts();
            var go = new GameObject(spec.Name); go.transform.SetPositionAndRotation(pos, rot); var root = go.transform; o.Root = go;
            var paint = new Material(_body) { name = a.Id + "_paint" }; paint.SetColor(BaseColor, Paint(a, "paint1", Color.white)); paint.SetColor(Paint2, Paint(a, "paint2", Color.black)); paint.SetColor(Accent, Paint(a, "accent", Color.grey)); var lamp = new Material(paint) { name = a.Id + "_lamp" }; lamp.SetFloat(Lamp, 1f);
            var nodes = new Dictionary<string, List<VehicleAsset.MeshData>>(); foreach (var m in a.Meshes) { if (!nodes.TryGetValue(m.Node, out var l)) nodes[m.Node] = l = new List<VehicleAsset.MeshData>(); l.Add(m); }
            var lods = new List<Renderer>[LodHeights.Length]; for (int i = 0; i < lods.Length; i++) lods[i] = new List<Renderer>();
            var brake = new List<Renderer>(); var left = new List<Renderer>(); var right = new List<Renderer>(); var rev = new List<Renderer>(); var wheels = new Transform[a.Wheels.Count];
            foreach (var kv in nodes)
            {
                var list = kv.Value; list.Sort((x, y) => x.Lod.CompareTo(y.Lod)); var first = list[0]; var holder = Child(root, kv.Key, new Vector3(first.Px, first.Py, first.Pz), Quaternion.identity);
                if (first.Role == VehicleMeshRole.Wheel && int.TryParse(kv.Key.Substring(6), out int wi) && wi < wheels.Length) wheels[wi] = holder;
                if (kv.Key == "legs") o.Legs = holder; if (kv.Key.StartsWith("load_")) o.Loads[kv.Key.Substring(5)] = holder.gameObject;
                bool isLamp = first.Role == VehicleMeshRole.Brake || first.Role == VehicleMeshRole.Left || first.Role == VehicleMeshRole.Right || first.Role == VehicleMeshRole.Reverse; var made = new Renderer[list.Count];
                for (int i = 0; i < list.Count; i++)
                {
                    var t = i == 0 ? holder : Child(holder, "lod" + list[i].Lod, Vector3.zero, Quaternion.identity); t.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshOf(b, list[i]); var r = t.gameObject.AddComponent<MeshRenderer>(); made[i] = r;
                    r.sharedMaterial = isLamp ? lamp : paint; r.shadowCastingMode = isLamp ? ShadowCastingMode.Off : ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    (first.Role == VehicleMeshRole.Brake ? brake : first.Role == VehicleMeshRole.Left ? left : first.Role == VehicleMeshRole.Right ? right : first.Role == VehicleMeshRole.Reverse ? rev : null)?.Add(r);
                }
                for (int l = 0; l < LodHeights.Length; l++) { int best = 0; for (int i = 0; i < list.Count; i++) if (list[i].Lod <= l) best = i; lods[l].Add(made[best]); }
            }
            var group = go.AddComponent<LODGroup>(); var levels = new LOD[lods.Length]; for (int i = 0; i < lods.Length; i++) levels[i] = new LOD(LodHeights[i] * (i == 0 ? 1.5f : 1f), lods[i].ToArray()); group.SetLODs(levels); group.fadeMode = LODFadeMode.None; group.RecalculateBounds();
            o.Brake = brake.ToArray(); o.Left = left.ToArray(); o.Right = right.ToArray(); o.Reverse = rev.ToArray(); o.WheelVisuals = wheels; o.Pin = Anchor(root, a, "king", "KingPin"); var lift = a.Find("legs"); o.LegLift = lift != null ? lift.Y : 0f;
            o.Hoses = new Vector3[3]; for (int i = 0; i < 3; i++) { var h = a.Find("hose_" + i); if (h != null) o.Hoses[i] = V(h); } o.Glow = LampGlow.Add(root, LampGlow.MeshOf(a)); var lo = a.Find("box_min"); var up = a.Find("box_max"); if (lo != null && up != null) { o.BoxMin = V(lo); o.BoxMax = V(up); }
            if (!physics) return o;
            var boxes = HitBoxes(go, a, 3); if (boxes.Count == 3) o.LegBox = boxes[2];
            o.Wheels = new WheelCollider[a.Wheels.Count]; for (int i = 0; i < a.Wheels.Count; i++) o.Wheels[i] = TrailerWheel(root, a.Wheels[i], spec); return o;
        }

        static WheelCollider TrailerWheel(Transform root, VehicleAsset.Wheel w, TrailerSpec s)
        {
            var t = Child(root, "WheelCollider", new Vector3(w.X, w.Y + s.SuspensionTravelM * 0.5f, w.Z), Quaternion.identity); var c = t.gameObject.AddComponent<WheelCollider>(); c.radius = w.Radius; c.suspensionDistance = s.SuspensionTravelM; c.wheelDampingRate = 0.25f; c.mass = 90f; c.forceAppPointDistance = 0.55f;
            c.forwardFriction = new WheelFrictionCurve { extremumSlip = 0.4f, extremumValue = 1f, asymptoteSlip = 0.8f, asymptoteValue = 0.6f, stiffness = s.Grip };
            c.sidewaysFriction = new WheelFrictionCurve { extremumSlip = 0.25f, extremumValue = 1f, asymptoteSlip = 0.5f, asymptoteValue = 0.75f, stiffness = s.SideGrip }; return c;
        }

        /// <summary>Whether this build carries the file of a body.</summary>
        public static bool HasTrailer(string id) => Load(id) != null;
        /// <summary>The three air line places of a head, in its own space; null when it has none.</summary>
        internal static Vector3[] HosesOf(string vehicleId)
        {
            var b = Load(vehicleId); if (b == null || b.Asset.Find("hose_0") == null) return null; var h = new Vector3[3]; for (int i = 0; i < 3; i++) h[i] = V(b.Asset.Find("hose_" + i)); return h;
        }
    }
}
