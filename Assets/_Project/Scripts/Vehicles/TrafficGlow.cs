using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.Vehicles
{
    /// <summary>
    /// The light around the lamps of ALL the vehicles of the traffic, in one mesh and one drawing (a mesh for every vehicle cost a phone one more drawing for each of them, all night long). Written anew every
    /// frame from the lamps that burn: a few hundred points. The player's own vehicle keeps its LampGlow, with its broken lamps and reversing light.
    /// </summary>
    public sealed class TrafficGlow : MonoBehaviour
    {
        [StructLayout(LayoutKind.Sequential)] struct Point { public Vector3 At; public Vector4 Sheet, Kind; public Vector2 Way; }
        static readonly VertexAttributeDescriptor[] Layout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 2) };
        const MeshUpdateFlags Plain = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers; const int Most = 1000; const float Far = 230f;
        static TrafficGlow _one; readonly List<TrafficModelFactory.Body> _all = new List<TrafficModelFactory.Body>(); readonly Point[] _p = new Point[Most * 4]; Mesh _mesh; MeshRenderer _r;
        /// <summary>Lamps drawn in the last picture (the test log).</summary>
        public static int Burning { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Clear() { _one = null; Burning = 0; }

        internal static void Join(TrafficModelFactory.Body b)
        {
            if (b.Model.Lamps == null || b.Model.Lamps.Length == 0 || LampGlow.Look == null) return; if (_one == null) { var g = new GameObject("TrafficGlow"); _one = g.AddComponent<TrafficGlow>(); _one.Begin(); } _one._all.Add(b);
        }

        void Begin()
        {
            _mesh = new Mesh { name = "TrafficGlow" }; _mesh.MarkDynamic(); _mesh.SetVertexBufferParams(Most * 4, Layout); var t = new ushort[Most * 6]; for (int i = 0; i < Most; i++) { int n = i * 4, k = i * 6; t[k] = (ushort)n; t[k + 1] = (ushort)(n + 1); t[k + 2] = (ushort)(n + 2); t[k + 3] = (ushort)n; t[k + 4] = (ushort)(n + 2); t[k + 5] = (ushort)(n + 3); }
            _mesh.SetIndexBufferParams(t.Length, IndexFormat.UInt16); _mesh.SetIndexBufferData(t, 0, 0, t.Length, Plain); gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh; _r = gameObject.AddComponent<MeshRenderer>(); var m = new Material(LampGlow.Look) { name = "TrafficGlow" }; m.SetFloat("_Many", 1f); _r.sharedMaterial = m;
            _r.shadowCastingMode = ShadowCastingMode.Off; _r.receiveShadows = false; _r.lightProbeUsage = LightProbeUsage.Off; _r.reflectionProbeUsage = ReflectionProbeUsage.Off; _r.enabled = false;
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null) return; var eye = cam.transform.position; var org = new Vector3(Mathf.Floor(eye.x / 200f) * 200f, 0f, Mathf.Floor(eye.z / 200f) * 200f); int n = 0;
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var b = _all[i]; if (b.Go == null) { _all[i] = _all[_all.Count - 1]; _all.RemoveAt(_all.Count - 1); continue; } var u = b.Burn; if (u.x + u.y + u.z + u.w < 0.004f || !b.Go.activeSelf) continue;
                var t = b.Go.transform; var at = t.position; if ((at - eye).sqrMagnitude > Far * Far) continue; var f = t.forward; float l = Mathf.Sqrt(f.x * f.x + f.z * f.z); var way = l > 0.01f ? new Vector2(f.x / l, f.z / l) : Vector2.up;
                foreach (var q in b.Model.Lamps)
                {
                    float s = q.Kind == 0 ? u.x : q.Kind == 1 ? u.y : q.Kind == 2 ? u.z : q.Kind == 4 ? u.w : 0f; if (s < 0.004f || n >= Most) continue; var p = t.TransformPoint(q.At) - org; var kind = new Vector4(q.Kind, q.Way, q.Round, s); int v = n * 4;
                    for (int c = 0; c < 4; c++) _p[v + c] = new Point { At = p, Sheet = new Vector4(c == 0 || c == 3 ? -1f : 1f, c < 2 ? -1f : 1f, q.Half.x, q.Half.y), Kind = kind, Way = way }; n++;
                }
            }
            Burning = n; if (_r.enabled != n > 0) _r.enabled = n > 0; if (n == 0) return; transform.position = org; _mesh.SetVertexBufferData(_p, 0, 0, n * 4, 0, Plain); var all = new Bounds(eye - org, new Vector3(2f * Far, 80f, 2f * Far));
            _mesh.subMeshCount = 1; _mesh.SetSubMesh(0, new SubMeshDescriptor(0, n * 6) { firstVertex = 0, vertexCount = n * 4, bounds = all }, Plain); _mesh.bounds = all;
        }
        void OnDestroy() { if (_mesh != null) Destroy(_mesh); if (_one == this) _one = null; }
    }
}
