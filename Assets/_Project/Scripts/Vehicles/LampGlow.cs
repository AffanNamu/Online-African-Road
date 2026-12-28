using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.Vehicles
{
    /// <summary>
    /// The light around the lamps of one vehicle, so that a brake, an indicator or a reversing lamp is seen from behind by day as well as at night, far off as well as near. The places of the lamps come from
    /// the vehicle file (points "lamp_brake_0" and so on, vehicle_kit/build.py); one small mesh holds them all and every copy of the vehicle shares it. The player's vehicle, other players' and the
    /// traffic use the same one.
    /// </summary>
    public sealed class LampGlow : MonoBehaviour
    {
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>(); static Material _material; static bool _looked;
        static readonly int Levels = Shader.PropertyToID("_Levels"), Head = Shader.PropertyToID("_Head"), Out0 = Shader.PropertyToID("_Out0"), Out1 = Shader.PropertyToID("_Out1"); static readonly string[] Kinds = { "brake", "left", "right", "reverse", "head" };
        Renderer _r; MaterialPropertyBlock _mpb; Vector4 _was = new Vector4(-1f, 0f, 0f, 0f); float _headWas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Clear() { Meshes.Clear(); _material = null; _looked = false; }

        /// <summary>One lamp of a vehicle: its place, half size, which kind it is, and whether it shines ahead, behind or (a beacon) all round.</summary>
        internal struct Lamp { public Vector3 At; public Vector2 Half; public int Kind; public float Way, Round; }
        internal static Lamp[] LampsOf(VehicleAsset a)
        {
            var l = new List<Lamp>(); for (int k = 0; k < Kinds.Length; k++) for (int i = 0; i < 16; i++) { var q = a.Find("lamp_" + Kinds[k] + "_" + i); if (q == null) break; l.Add(new Lamp { At = new Vector3(q.X, q.Y, q.Z), Half = new Vector2(q.Pitch, q.Yaw), Kind = k, Way = q.Z > 0f ? 1f : -1f, Round = q.Y > 2.95f ? 1f : 0f }); }
            return l.ToArray();
        }
        internal static Material Look { get { Find(); return _material; } }
        static void Find()
        {
            if (_looked) return; _looked = true; _material = Resources.Load<Material>("VehicleLook/ARO_VehicleGlow"); if (_material == null || _material.shader == null || !_material.shader.isSupported) { Debug.LogWarning("[Vehicles] the light around the lamps cannot be drawn here"); _material = null; }
        }

        /// <summary>The mesh of a vehicle's lamps, or null when its file names none.</summary>
        internal static Mesh MeshOf(VehicleAsset a)
        {
            if (Meshes.TryGetValue(a.Id, out var m)) return m;
            var p = new List<Vector3>(); var sheet = new List<Vector4>(); var kind = new List<Vector4>(); var t = new List<int>();
            for (int k = 0; k < Kinds.Length; k++)
                for (int i = 0; i < 16; i++)
                {
                    var q = a.Find("lamp_" + Kinds[k] + "_" + i); if (q == null) break; int n = p.Count; bool ahead = q.Z > 0f;                    // higher than any lamp of a car or a truck: a beacon, seen from all sides
                    for (int c = 0; c < 4; c++) { p.Add(new Vector3(q.X, q.Y, q.Z)); sheet.Add(new Vector4(c == 0 || c == 3 ? -1f : 1f, c < 2 ? -1f : 1f, q.Pitch, q.Yaw)); kind.Add(new Vector4(k, ahead ? 1f : -1f, q.Y > 2.95f ? 1f : 0f, 0f)); }
                    t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                }
            if (p.Count > 0) { m = new Mesh { name = a.Id + "_glow" }; m.SetVertices(p); m.SetUVs(0, sheet); m.SetUVs(1, kind); m.SetTriangles(t, 0, false); m.RecalculateBounds(); var b = m.bounds; b.Expand(1.5f); m.bounds = b; m.UploadMeshData(true); }
            if (m != null) Meshes[a.Id] = m; return m;
        }

        /// <summary>Adds the glow to a vehicle in the scene; null when there is nothing to draw it with.</summary>
        internal static LampGlow Add(Transform root, Mesh mesh)
        {
            Find();
            if (mesh == null || _material == null) return null;
            var g = new GameObject("LampGlow"); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = _material;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.enabled = false;
            var l = g.AddComponent<LampGlow>(); l._r = r; l._mpb = new MaterialPropertyBlock(); return l;
        }

        /// <summary>Lamps within these two balls (middle, reach in w) are broken and give no light. Zero: none.</summary>
        public void Broken(Vector4 a, Vector4 b) { if (_r == null) return; _mpb.SetVector(Out0, a); _mpb.SetVector(Out1, b); _was.x = -1f; }

        /// <summary>How strongly each kind of lamp burns, 0 to 1 (the tail lamps are the brake lamps burning low).</summary>
        public void Set(float brake, float left, float right, float reverse, float head)
        {
            if (_r == null) return; var v = new Vector4(brake, left, right, reverse); if (v == _was && Mathf.Approximately(head, _headWas)) return; _was = v; _headWas = head;
            bool any = brake + left + right + reverse + head > 0.004f; if (_r.enabled != any) _r.enabled = any; if (!any) return; _mpb.SetVector(Levels, v); _mpb.SetFloat(Head, head); _r.SetPropertyBlock(_mpb);
        }
    }
}
