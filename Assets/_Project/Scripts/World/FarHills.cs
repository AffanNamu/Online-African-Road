using ARO.NetCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.World
{
    /// <summary>
    /// The great rocks and hills round a city (RouteSpec.hills, NetCore/FarHills.cs) and the flat land between them and the loaded chunks. All rocks are one mesh with two materials (bare rock, scrub), the land is one draw: three draw
    /// calls however many there are. Made only for a route with hills.
    /// </summary>
    public class FarHills : MonoBehaviour
    {
        Material _rock; Texture2D _tex;

        public static FarHills Create(RouteDefinition route, WorldMaterials mats)
        {
            var m = route != null ? route.Model : null; if (m == null || mats == null || !HillGeometry.Any(m.Spec)) return null;
            var go = new GameObject("FarHills"); var f = go.AddComponent<FarHills>(); f._tex = ProcTex.Rock(512, 31); float y0 = m.Spec.terrain.baseElevation - Mathf.Abs(m.Spec.terrain.hillAmplitude) - ShoreGeometry.FarLandDrop; int tris = 0;
            f._rock = new Material(mats.TerrainDry) { name = "ARO_FarRock" }; f._rock.mainTexture = f._tex; f._rock.mainTextureScale = Vector2.one; if (f._rock.HasProperty("_BaseMap")) { f._rock.SetTexture("_BaseMap", f._tex); f._rock.SetTextureScale("_BaseMap", Vector2.one); }
            foreach (var h in m.Spec.hills)
            {
                var mb = HillGeometry.Build(h); var mesh = MeshUtil.ToMesh(mb, "Hill_" + h.id, out var used); tris += mb.TriangleCount; Smooth(mesh); var r = Add(go.transform, "Hill_" + h.id, mesh); r.transform.localPosition = new Vector3(h.x, y0, h.z);
                var list = new Material[used.Length]; for (int i = 0; i < used.Length; i++) list[i] = used[i] == HillSub.Rock ? f._rock : mats.TerrainLush; r.sharedMaterials = list;
            }
            var land = HillGeometry.FarGround(m); Add(go.transform, "FarGround", MeshUtil.ToMesh(land, "FarGround", out _)).sharedMaterial = mats.TerrainLush;
            Debug.Log($"[Hills] {m.Spec.hills.Length} hills, {tris} triangles; far ground {land.TriangleCount} triangles"); return f;
        }

        /// <summary>One normal for all corners at the same place, so neither the change from rock to scrub nor the texture's seam shows as a crease.</summary>
        static void Smooth(Mesh mesh)
        {
            var v = mesh.vertices; var n = mesh.normals; var sum = new System.Collections.Generic.Dictionary<Vector3, Vector3>(); for (int i = 0; i < v.Length; i++) { sum.TryGetValue(v[i], out var s); sum[v[i]] = s + n[i]; }
            for (int i = 0; i < v.Length; i++) n[i] = sum[v[i]].normalized; mesh.normals = n;
        }

        static MeshRenderer Add(Transform parent, string name, Mesh mesh)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return r;
        }

        void OnDestroy() { if (_rock != null) Destroy(_rock); if (_tex != null) Destroy(_tex); }
    }
}
