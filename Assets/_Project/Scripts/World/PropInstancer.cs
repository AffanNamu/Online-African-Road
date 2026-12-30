using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.World
{
    /// <summary>
    /// RB-15, the engine batching the owner approved on 2026-11-16 (docs/ENGINE_BATCHING_PROPOSAL_RB15.md, option E): the real building models of the loaded chunks are drawn with GPU
    /// instancing instead of one GameObject per building. For each production prefab a plan is read once from its LODGroup (each LOD's meshes, sub-meshes, materials, their transform
    /// inside the prefab, shadow flags) and the LODGroup's size, reference point and transition heights. Every frame each building picks its LOD with Unity's own rule
    /// (NetCore.InstancedLod: the same choice the LODGroup would make), is culled by its catalogue cull distance and by the camera's view, and the buildings that share a (mesh, sub-mesh,
    /// material) are drawn together, up to 511 per draw call.
    /// What does not change: where buildings stand (the same deterministic placement for every client), their meshes, materials and LODs, their shadows, and their colliders (the chunk
    /// streamer keeps collider-only objects near the vehicle). A prefab with anything the instancer does not draw (a light, a particle system, a skinned mesh, a renderer outside its LODs)
    /// is instantiated as before. ?instancing=0 on a test page turns the whole path off for comparison.
    /// </summary>
    public class PropInstancer : MonoBehaviour
    {
        public static bool Enabled = true;
        public QualityTier tier = QualityTiers.Medium;
        public static int LastDrawCalls { get; private set; }
        public static long LastTriangles { get; private set; }
        public static int LastInstances { get; private set; }

        public sealed class Part { public Mesh Mesh; public int Sub; public Material Mat; public Matrix4x4 Local; public ShadowCastingMode Shadow; public bool Receive; public int Tris; }
        public sealed class Plan { public Part[][] Lods; public float[] Heights; public float Size; public Vector3 RefPoint; public string Id; }
        struct Inst { public Plan P; public Matrix4x4 World; public Vector3 Ref; public float Size; public float Cull; }
        sealed class Batch { public Part Part; public Matrix4x4[] M = new Matrix4x4[64]; public int N; }

        static readonly Dictionary<GameObject, Plan> _plans = new Dictionary<GameObject, Plan>();
        static readonly HashSet<GameObject> _refused = new HashSet<GameObject>();
        readonly Dictionary<Vector2Int, List<Inst>> _chunks = new Dictionary<Vector2Int, List<Inst>>();
        readonly Dictionary<(Mesh, int, Material, ShadowCastingMode), Batch> _batches = new Dictionary<(Mesh, int, Material, ShadowCastingMode), Batch>();
        readonly Plane[] _planes = new Plane[6];
        float _nextLog; bool _drawFailed;

        /// <summary>The instancing plan of a prefab, or null when it must be instantiated (it carries something the instancer does not draw, or has no valid LODGroup).</summary>
        public static Plan PlanFor(GameObject prefab, string id)
        {
            if (prefab == null || _refused.Contains(prefab)) return null;
            if (_plans.TryGetValue(prefab, out var p)) return p;
            p = BuildPlan(prefab, id, out string why); if (p == null) { _refused.Add(prefab); Debug.Log($"[Instancing] '{id}' is drawn as a prefab: {why}"); return null; }
            return _plans[prefab] = p;
        }

        static Plan BuildPlan(GameObject prefab, string id, out string why)
        {
            why = null;
            if (prefab.GetComponentInChildren<Light>(true) != null) { why = "it holds a light"; return null; }
            if (prefab.GetComponentInChildren<ParticleSystem>(true) != null) { why = "it holds a particle system"; return null; }
            if (prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) { why = "it holds a skinned mesh"; return null; }
            var lg = prefab.GetComponent<LODGroup>(); var root = prefab.transform; var toRoot = root.worldToLocalMatrix;
            var inLods = new HashSet<Renderer>(); Part[][] lods; float[] heights; float size; Vector3 refPoint;
            if (lg != null)
            {
                var src = lg.GetLODs(); if (src.Length == 0) { why = "its LODGroup is empty"; return null; }
                lods = new Part[src.Length][]; heights = new float[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    heights[i] = src[i].screenRelativeTransitionHeight; var parts = new List<Part>();
                    foreach (var r in src[i].renderers) { if (r == null) continue; inLods.Add(r); if (!AddParts(r, toRoot, parts)) { why = "LOD " + i + " has a renderer that is not a MeshRenderer (" + r.GetType().Name + ")"; return null; } }
                    lods[i] = parts.ToArray();
                }
                size = lg.size; refPoint = lg.localReferencePoint;
            }
            else
            {   // a prefab without LODs: one level, culled by the catalogue distance only
                var parts = new List<Part>();
                foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true)) { inLods.Add(r); if (!AddParts(r, toRoot, parts)) { why = "a renderer is not a MeshRenderer"; return null; } }
                if (parts.Count == 0) { why = "no mesh to draw"; return null; }
                lods = new[] { parts.ToArray() }; heights = new[] { 1e-6f }; var b = new Bounds(); bool first = true;
                foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true)) { var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue; var wb = mf.sharedMesh.bounds; if (first) { b = wb; first = false; } else b.Encapsulate(wb); }
                size = Mathf.Max(b.size.x, b.size.y, b.size.z); refPoint = b.center;
            }
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true)) if (!inLods.Contains(r)) { why = "renderer '" + r.name + "' is outside its LODs"; return null; }      // keep the prefab
            if (!InstancedLod.ValidThresholds(heights)) { why = "its LOD thresholds are not a valid descending set (" + string.Join(", ", heights) + ")"; return null; }
            return new Plan { Lods = lods, Heights = heights, Size = size, RefPoint = refPoint, Id = id };
        }

        static bool AddParts(Renderer r, Matrix4x4 toRoot, List<Part> parts)
        {
            if (!(r is MeshRenderer)) return false;
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) return true;
            var mesh = mf.sharedMesh; var mats = r.sharedMaterials; var local = toRoot * r.transform.localToWorldMatrix;
            for (int s = 0; s < Mathf.Min(mats.Length, mesh.subMeshCount); s++)
            {
                var mat = mats[s]; if (mat == null) continue;
                if (!mat.enableInstancing) mat.enableInstancing = true;                       // the kit's materials already have it on; a shared material is only ever drawn instanced or by its prefab
                parts.Add(new Part { Mesh = mesh, Sub = s, Mat = mat, Local = local, Shadow = r.shadowCastingMode, Receive = r.receiveShadows, Tris = (int)(mesh.GetIndexCount(s) / 3) });
            }
            return true;
        }

        /// <summary>Hands a chunk's instanceable buildings to the renderer (replacing what it held for that chunk). `root` is the chunk's root transform; positions are local to it.</summary>
        public void Register(Vector2Int chunk, Transform root, List<(Plan plan, Vector3 localPos, float yawDeg, float scale, float cull)> items)
        {
            var list = new List<Inst>(items.Count); var w = root.localToWorldMatrix;
            foreach (var it in items)
            {
                var m = w * Matrix4x4.TRS(it.localPos, Quaternion.Euler(0f, it.yawDeg, 0f), Vector3.one * it.scale);
                list.Add(new Inst { P = it.plan, World = m, Ref = m.MultiplyPoint3x4(it.plan.RefPoint), Size = it.plan.Size * it.scale, Cull = it.cull });
            }
            _chunks[chunk] = list;
        }

        /// <summary>Asked for every instance that would be drawn: somebody else draws it here (ParkedCars, near the player).</summary>
        public System.Func<Plan, Matrix4x4, bool> TakenOver;

        /// <summary>Where the instances of prop `id` stand within `reach` metres of `eye`.</summary>
        public void Find(string id, Vector3 eye, float reach, List<Matrix4x4> found)
        { foreach (var list in _chunks.Values) foreach (var it in list) if (it.P.Id == id && (it.Ref - eye).sqrMagnitude < reach * reach) found.Add(it.World); }

        public void Unregister(Vector2Int chunk) => _chunks.Remove(chunk);

        // ---- the far skyline (RouteSpec.skyline): tall buildings of chunks that are not loaded, in their simplest shape; beyond the far plane they are drawn in front of it, shrunk by the same factor (NetCore.FarShell)
        struct Far { public Part[] Parts; public Vector3 Pos, Ref; public Quaternion Rot; public float Size, Scale; public Vector2Int Chunk; public bool Beyond; }
        readonly List<Far> _far = new List<Far>();
        public int FarCount => _far.Count; public static int LastFar { get; private set; }

        /// <summary>Hands over the route's tall buildings. A kind whose prefab is not staged (a development build) is left out. `chunkSize`: the streamer's, to know which are drawn by their own chunk.
        /// `maxKinds`: every kind costs a draw call or more, so a phone shows the commonest few and gives the others the shape nearest in size, scaled to their own.</summary>
        public void SetSkyline(SkylineSet[] sets, float chunkSize, int maxKinds = int.MaxValue)
        {
            _far.Clear(); if (sets == null) return; var plans = new Dictionary<string, Plan>();
            foreach (var s in sets) if (!plans.ContainsKey(s.prop)) { var pl = PlanFor(PropLibrary.ProductionPrefab(s.prop), s.prop); if (pl != null) plans[s.prop] = pl; }
            var kinds = new List<string>(plans.Keys); var count = new Dictionary<string, int>(); foreach (var s in sets) { count.TryGetValue(s.prop, out int n); count[s.prop] = n + s.at.Length / 4; }
            kinds.Sort((a, b) => count[a] != count[b] ? count[b].CompareTo(count[a]) : string.CompareOrdinal(a, b)); if (kinds.Count > maxKinds) kinds.RemoveRange(maxKinds, kinds.Count - maxKinds);
            foreach (var s in sets)
            {
                if (!plans.TryGetValue(s.prop, out var own)) continue; var plan = own;
                if (!kinds.Contains(s.prop)) { float best = float.MaxValue; foreach (var k in kinds) { float d = Mathf.Abs(plans[k].Size - own.Size); if (d < best) { best = d; plan = plans[k]; } } }
                float scale = own.Size / Mathf.Max(1f, plan.Size); var parts = plan.Lods[plan.Lods.Length - 1];
                for (int i = 0; i + 3 < s.at.Length; i += 4)
                {
                    var pos = new Vector3(s.at[i], s.at[i + 1], s.at[i + 2]); var rot = Quaternion.Euler(0f, s.at[i + 3], 0f);
                    _far.Add(new Far { Parts = parts, Pos = pos, Rot = rot, Ref = pos + rot * (plan.RefPoint * scale), Size = own.Size, Scale = scale, Beyond = s.beyond, Chunk = new Vector2Int(Mathf.FloorToInt(pos.x / chunkSize), Mathf.FloorToInt(pos.z / chunkSize)) });
                }
            }
            Debug.Log($"[Skyline] {_far.Count} far buildings in {kinds.Count} of {plans.Count} shapes");
        }

        void AddFar(Vector3 cp, float farClip)
        {
            int n = 0;
            foreach (var f in _far)
            {
                if (!f.Beyond && _chunks.ContainsKey(f.Chunk)) continue;             // its own chunk draws it
                if (!Visible(f, cp, farClip, out float k)) continue;
                n++; var m = Matrix4x4.TRS(cp + (f.Pos - cp) * k, f.Rot, Vector3.one * (k * f.Scale));
                foreach (var part in f.Parts)
                {
                    var key = (part.Mesh, part.Sub, part.Mat, ShadowCastingMode.Off);
                    if (!_batches.TryGetValue(key, out var b)) _batches[key] = b = new Batch { Part = new Part { Mesh = part.Mesh, Sub = part.Sub, Mat = part.Mat, Local = part.Local, Shadow = ShadowCastingMode.Off, Receive = false, Tris = part.Tris } };
                    if (b.N == b.M.Length) System.Array.Resize(ref b.M, b.M.Length * 2);
                    b.M[b.N++] = m * part.Local;
                }
            }
            LastFar = n;
        }

        bool Visible(in Far f, Vector3 cp, float farClip, out float k)
        {
            k = FarShell.Scale(Vector3.Distance(cp, f.Ref), farClip);
            return GeometryUtility.TestPlanesAABB(_planes, new Bounds(cp + (f.Ref - cp) * k, Vector3.one * (f.Size * k * 1.2f)));
        }
        public int ChunkCount => _chunks.Count;

        // ---- ships, boats and trains (RouteSpec.fleets): the same instanced drawing, each piece where the shared clock says it is; nothing of it collides with anything
        readonly List<(Fleet Fleet, Plan[] Plans, float Cull)> _fleets = new List<(Fleet, Plan[], float)>(); readonly List<Fleet.Piece> _pieces = new List<Fleet.Piece>();
        public int FleetCount => _fleets.Count; public static int LastMoving { get; private set; }

        /// <summary>`reach`: the share of a fleet's own viewing distance this device draws. A fleet with a model that is not staged (a development build) is left out.</summary>
        public void SetFleets(FleetSpec[] fleets, float reach = 1f)
        {
            _fleets.Clear();
            foreach (var f in fleets ?? new FleetSpec[0])
            {
                var plans = new Plan[f.props.Length]; bool all = true;
                for (int i = 0; i < plans.Length; i++) { plans[i] = PlanFor(PropLibrary.ProductionPrefab(f.props[i]), f.props[i]); all &= plans[i] != null; }
                if (all) _fleets.Add((new Fleet(f), plans, f.cull * reach));
            }
            if (fleets != null && fleets.Length > 0) Debug.Log($"[Fleet] {_fleets.Count} of {fleets.Length} ships, boats and trains");
        }

        void AddFleets(Vector3 cp, float fov, float bias, float farClip)
        {
            int n = 0; double t = CrowdRenderer.Clock;
            foreach (var (fleet, plans, cull) in _fleets)
            {
                _pieces.Clear(); fleet.At(t, _pieces);
                for (int i = 0; i < _pieces.Count; i++)
                {
                    var q = _pieces[i]; var plan = plans[i % plans.Length]; var pos = new Vector3(q.Pos.X, q.Pos.Y, q.Pos.Z); float d = Vector3.Distance(cp, pos); if (d > cull) continue;
                    var rot = Quaternion.Euler(q.Pitch, q.Yaw, q.Roll); var mid = pos + rot * plan.RefPoint; int lod = InstancedLod.Choose(plan.Size, d, fov, bias, plan.Heights, cull); if (lod < 0) lod = plan.Lods.Length - 1;
                    float k = FarShell.Scale(d, farClip); if (!GeometryUtility.TestPlanesAABB(_planes, new Bounds(cp + (mid - cp) * k, Vector3.one * (plan.Size * k * 1.1f)))) continue;
                    n++; var m = Matrix4x4.TRS(cp + (pos - cp) * k, rot, Vector3.one * k);
                    foreach (var part in plan.Lods[lod])
                    {
                        var shadow = d < 160f ? part.Shadow : ShadowCastingMode.Off; var key = (part.Mesh, part.Sub, part.Mat, shadow);
                        if (!_batches.TryGetValue(key, out var b)) _batches[key] = b = new Batch { Part = new Part { Mesh = part.Mesh, Sub = part.Sub, Mat = part.Mat, Local = part.Local, Shadow = shadow, Receive = part.Receive, Tris = part.Tris } };
                        if (b.N == b.M.Length) System.Array.Resize(ref b.M, b.M.Length * 2);
                        b.M[b.N++] = m * part.Local;
                    }
                }
            }
            LastMoving = n;
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null) return;
            foreach (var b in _batches.Values) b.N = 0;
            var cp = cam.transform.position; float fov = cam.fieldOfView, bias = QualitySettings.lodBias; GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            int instances = 0, registered = 0, beyond = 0, outOfView = 0;
            foreach (var list in _chunks.Values)
                foreach (var it in list)
                {
                    registered++;
                    float d = Vector3.Distance(cp, it.Ref);
                    int lod = InstancedLod.Choose(it.Size, d, fov, bias, it.P.Heights, it.Cull); if (lod < 0) { beyond++; continue; }
                    if (!GeometryUtility.TestPlanesAABB(_planes, new Bounds(it.Ref, Vector3.one * it.Size))) { outOfView++; continue; }
                    if (TakenOver != null && it.P.Id == ParkedCars.Row && TakenOver(it.P, it.World)) continue;
                    instances++;
                    foreach (var part in it.P.Lods[lod])
                    {
                        var key = (part.Mesh, part.Sub, part.Mat, part.Shadow);
                        if (!_batches.TryGetValue(key, out var b)) _batches[key] = b = new Batch { Part = part };
                        if (b.N == b.M.Length) System.Array.Resize(ref b.M, b.M.Length * 2);
                        b.M[b.N++] = it.World * part.Local;
                    }
                }
            if (_far.Count > 0) AddFar(cp, cam.farClipPlane);
            if (_fleets.Count > 0) AddFleets(cp, fov, bias, cam.farClipPlane);
            int draws = 0; long tris = 0; var bounds = new Bounds(cp, Vector3.one * 8000f);
            foreach (var b in _batches.Values)
            {
                if (b.N == 0) continue;
                var rp = new RenderParams(b.Part.Mat) { shadowCastingMode = b.Part.Shadow, receiveShadows = b.Part.Receive, worldBounds = bounds, layer = 0 };
                for (int start = 0; start < b.N; start += InstancedLod.MaxPerDraw)
                {
                    int n = Mathf.Min(InstancedLod.MaxPerDraw, b.N - start);
                    try { Graphics.RenderMeshInstanced(rp, b.Part.Mesh, b.Part.Sub, b.M, n, start); draws++; }
                    catch (System.Exception e) { if (!_drawFailed) { _drawFailed = true; Debug.LogError($"[Instancing] draw failed for '{b.Part.Mesh.name}' / '{b.Part.Mat.name}': {e.GetType().Name}: {e.Message}"); } }
                }
                tris += (long)b.Part.Tris * b.N;
            }
            LastDrawCalls = draws; LastTriangles = tris; LastInstances = instances;
            if (Time.unscaledTime >= _nextLog) { _nextLog = Time.unscaledTime + 10f; Debug.Log($"[Instancing] buildings={instances} draws={draws} tris={tris} registered={registered} beyondLodOrCull={beyond} far={LastFar} moving={LastMoving} outOfView={outOfView} chunks={_chunks.Count} plans={_plans.Count} prefabFallback={_refused.Count} lodBias={bias:0.##} fov={fov:0}"); }
        }
    }
}
