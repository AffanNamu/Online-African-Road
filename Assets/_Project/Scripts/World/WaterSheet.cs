using ARO.NetCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.World
{
    /// <summary>
    /// The open water of a route (RouteSpec.water): one sheet at the water level that follows the camera, and the flat far land that closes the view beyond the loaded chunks. Two draw calls. The sea wall, the quay and
    /// the bed belong to the chunks (ChunkStreamer, NetCore/Water.cs). Made only for a route with water.
    /// </summary>
    public class WaterSheet : MonoBehaviour
    {
        Material _mat; Transform _sheet; float _level;

        public static WaterSheet Create(RouteDefinition route, WorldMaterials mats)
        {
            var m = route != null ? route.Model : null; if (m == null || m.Water == null || mats == null) return null;
            var go = new GameObject("Water"); var w = go.AddComponent<WaterSheet>(); w._level = m.Water.Spec.level;
            var src = Resources.Load<Material>("Lighting/ARO_Water");
            if (src != null && src.shader != null && src.shader.isSupported) w._mat = new Material(src);
            else
            {   // the shader is missing or this GPU cannot run it: plain glossy water, never a hole in the world
                Debug.LogWarning("[Water] ARO/Water is not available; the lagoon is drawn with a plain material"); w._mat = new Material(mats.Prop[PropSub.Glass]) { color = new Color(0.10f, 0.17f, 0.17f) };
                if (w._mat.HasProperty("_BaseColor")) w._mat.SetColor("_BaseColor", new Color(0.10f, 0.17f, 0.17f));
            }
            if (m.Water.Spec.River) { var mud = new Color(0.41f, 0.375f, 0.28f); if (w._mat.HasProperty("_Deep")) { w._mat.SetColor("_Deep", mud); w._mat.SetFloat("_Ripple", 0.065f); if (w._mat.HasProperty("_Scale")) { w._mat.SetFloat("_Scale", 3f); w._mat.SetFloat("_Swirl", 0.18f); } } else if (w._mat.HasProperty("_BaseColor")) w._mat.SetColor("_BaseColor", mud); }      // a river carries earth
            if (m.Water.Spec.TwoColours && w._mat.HasProperty("_Seam")) { var q = m.Water.Spec.seam; w._mat.SetVector("_Seam", new Vector4(q[0], q[1], q[2], q[3])); w._mat.SetVector("_SeamSpan", new Vector4(q[4], q[5], 1f, 0f)); }
            var quad = new Mesh { name = "WaterSheet" }; float r = 9000f;
            quad.vertices = new[] { new Vector3(-r, 0, -r), new Vector3(-r, 0, r), new Vector3(r, 0, r), new Vector3(r, 0, -r) }; quad.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }; quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            w._sheet = Renderer("Sheet", go.transform, quad, w._mat).transform;
            var far = ShoreGeometry.FarLand(m); if (!far.IsEmpty) Renderer("FarLand", go.transform, MeshUtil.ToMesh(far, "FarLand", out _), mats.TerrainDry);
            Debug.Log($"[Water] level {w._level:F1} m, {m.Water.Spec.land.Length} land outlines, {m.Water.Edges.Count} shore edges, far land {far.TriangleCount} triangles");
            return w;
        }

        static MeshRenderer Renderer(string name, Transform parent, Mesh mesh, Material mat)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return r;
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null || _sheet == null) return;
            var p = cam.transform.position; _sheet.position = new Vector3(p.x, _level, p.z);
            if (!_mat.HasProperty("_Horizon")) return;
            var fog = RenderSettings.fogColor; _mat.SetColor("_Horizon", fog); var up = RenderSettings.ambientSkyColor; float k = Mathf.Max(0.05f, fog.maxColorComponent) / Mathf.Max(0.05f, up.maxColorComponent);
            _mat.SetColor("_SkyUp", new Color(up.r * k * 0.62f, up.g * k * 0.72f, up.b * k * 0.95f));        // the ambient sky's hue at the brightness of the horizon, a little deeper
        }

        void OnDestroy() { if (_mat != null) Destroy(_mat); }
    }
}
