using System.Collections;
using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ARO.World
{
    /// <summary>
    /// Streams the world in square chunks around a tracked target. Work is split into small stages (collision, road, terrain, props) that run
    /// under a per-frame time budget, nearest chunk first; far chunks unload, and chunks refresh their level of detail as the player moves.
    ///
    /// With route data (RouteDefinition.Model) every chunk gets conforming terrain, the generated road, roadside props merged into one mesh and,
    /// near the player only, physics colliders. Without route data the old flat-ground/ribbon/cube behaviour is used (LEGACY fallback).
    /// Hierarchy mapping: World > Region > Country > Zone > Sector > Chunk (this class owns the Chunk level; higher levels are backend data).
    /// </summary>
    public class ChunkStreamer : MonoBehaviour
    {
        public RouteDefinition route;
        public Transform target;
        public float chunkSize = 200f;
        public int loadRadius = 3;        // chunks (legacy path; the model path uses the quality tier)
        public int unloadRadius = 5;
        public float frameBudgetMs = 3f;
        public Material roadGood, roadWorn, roadDamaged, groundMat;   // legacy materials
        /// <summary>RB-15: draws the real buildings of the loaded chunks with GPU instancing (null: every building is a prefab instance, as before).</summary>
        public PropInstancer instancer;
        public Material[] buildingMats;
        public WorldMaterials materials;
        public QualityTier tier = QualityTiers.Medium;
        /// <summary>The night lighting: every chunk hands it the lamps (and cosmetic puddles) of its props once, and takes them back when it unloads. Null = no lamp layers (everything else is unchanged).</summary>
        public StreetLightSystem lamps;

        public int LoadedChunkCount => _chunks.Count;
        public int PooledProps => _pool.Count;
        public int PendingWork => _ground.Count + _work.Count + _loadQueue.Count;
        public bool UsesRouteModel => route != null && route.Model != null && materials != null;

        public struct StreamStats { public int ChunksBuilt, StagesRun, Hitches; public float BuildMsTotal, WorstStageMs; }
        public StreamStats Stats;
        public int TerrainTriangles { get { int n = 0; foreach (var c in _chunks.Values) n += c.terrainTris; return n; } }
        public int RoadTriangles { get { int n = 0; foreach (var c in _chunks.Values) n += c.roadTris; return n; } }
        public int PropTriangles { get { int n = 0; foreach (var c in _chunks.Values) n += c.propTris; return n; } }
        public int PropCount { get { int n = 0; foreach (var c in _chunks.Values) n += c.instances != null ? c.instances.Count : 0; return n; } }

        enum Stage { Collision, Road, Terrain, Props }
        struct Work : System.IEquatable<Work>
        {
            public Vector2Int c; public Stage s;
            public bool Equals(Work o) => c == o.c && s == o.s;
            public override bool Equals(object o) => o is Work w && Equals(w);
            public override int GetHashCode() => c.GetHashCode() * 31 + (int)s;
        }

        class Chunk
        {
            public GameObject root; public Vector2Int id;
            public GameObject terrain, terrainCollision, props, propColliders, labels;
            public readonly List<GameObject> roads = new List<GameObject>();
            public readonly List<GameObject> productionProps = new List<GameObject>();
            public readonly List<Object> owned = new List<Object>();
            public List<PropInstance> instances;
            public List<ServicePoint> services;          // the sockets of the chunk's props (pumps, entries, exits): P1 refuel at a pump
            public List<CrowdAgent> crowd;               // the people anchored in the chunk (P2): deterministic, from the props and the walkways
            public int terrainCells, propLod = -1, terrainTris, roadTris, propTris;
            public Mesh roadMesh; public MeshRenderer roadRenderer; public int[] roadSlots; public int[][] roadIndices; public bool roadSimple, roadDetailSet;   // the chunk's one road mesh, its material slots and their triangles (to switch the Low tier's distant detail)
            public bool hasCollision, lampsRegistered, facesReported;
            public readonly List<GameObject> props_legacy = new List<GameObject>();   // legacy cubes
        }

        readonly Dictionary<Vector2Int, Chunk> _chunks = new Dictionary<Vector2Int, Chunk>();
        readonly Queue<Work> _work = new Queue<Work>();
        readonly Queue<Work> _ground = new Queue<Work>();      // what a vehicle stands on, near the player: done before everything else (a fast car once reached a chunk whose road still waited behind trees and houses, and fell)
        readonly HashSet<Work> _pending = new HashSet<Work>();
        // legacy path
        readonly HashSet<Vector2Int> _queued = new HashSet<Vector2Int>();
        readonly Queue<Vector2Int> _loadQueue = new Queue<Vector2Int>();
        readonly Stack<GameObject> _pool = new Stack<GameObject>();
        Vector2Int _lastCentre = new Vector2Int(int.MinValue, 0);

        /// <summary>Advertising faces of the props placed in a chunk (the chunk, the faces) and the chunk unloading. Raised only for chunks that hold billboards; nothing is raised when nobody listens (the ad service is optional).</summary>
        public System.Action<Vector2Int, List<AdFace>> FacesLoaded; public System.Action<Vector2Int> FacesUnloaded;
        void Start() { StartCoroutine(Pump()); }

        /// <summary>
        /// The pump a vehicle at `pos` moving at `kmh` can refuel at (P1, see ServicePoints): searched in the loaded chunk under the vehicle and its neighbours. False when moving, when no pump is near,
        /// or before the chunk's props are placed.
        /// </summary>
        public bool PumpAt(Vector3 pos, float kmh, out ServicePoint pump)
        {
            pump = default; if (!UsesRouteModel) return false;
            int cx = Mathf.FloorToInt(pos.x / chunkSize), cz = Mathf.FloorToInt(pos.z / chunkSize); var near = _pumpScratch; near.Clear();
            for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
                    if (_chunks.TryGetValue(new Vector2Int(cx + dx, cz + dz), out var ch) && ch.services != null) foreach (var p in ch.services) if (p.IsFuel) near.Add(p);
            int i = ServicePoints.PumpAt(near, new V3(pos.x, pos.y, pos.z), kmh); if (i < 0) return false;
            pump = near[i]; return true;
        }
        readonly List<ServicePoint> _pumpScratch = new List<ServicePoint>();

        /// <summary>The people of every loaded chunk (P2; drawn by CrowdRenderer).</summary>
        public void CollectCrowd(List<CrowdAgent> into) { foreach (var ch in _chunks.Values) if (ch.crowd != null) into.AddRange(ch.crowd); }

        /// <summary>True when something solid (other than `ignore`'s own colliders) lies under p; y receives the highest such surface.</summary>
        public bool GroundBelow(Vector3 p, Transform ignore, out float y, float maxY = float.MaxValue)
        {
            y = 0f; bool found = false;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 300f, Vector3.down, 600f, ARO.Vehicles.VehicleLayers.NotOthers, QueryTriggerInteraction.Ignore))
            {
                if (ignore != null && h.collider.transform.IsChildOf(ignore)) continue;
                if (h.point.y > maxY) continue;           // E5: on a route with decks, only surfaces at or below the vehicle count (the road under a flyover, not the deck above it)
                if (!found || h.point.y > y) { y = h.point.y; found = true; }
            }
            return found;
        }

        Vector2Int ToChunk(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / chunkSize), Mathf.FloorToInt(p.z / chunkSize));
        Vector3 Origin(Vector2Int c) => new Vector3(c.x * chunkSize, 0, c.y * chunkSize);
        int RingOf(Vector2Int c) => LodPolicy.Ring(c.x, c.y, _lastCentre.x, _lastCentre.y);

        void Update()
        {
            if (target == null || route == null || route.nodes.Length < 2) return;
            var centre = ToChunk(target.position);
            if (centre != _lastCentre) { _lastCentre = centre; if (UsesRouteModel) { UpdateModel(centre); RoadsFirst(); } else UpdateLegacy(centre); }
            if (UsesRouteModel) GroundAhead();
        }

        // ============================================================================================= route-model path
        void UpdateModel(Vector2Int centre)
        {
            int load = Mathf.Max(1, tier.LoadRadiusChunks), unload = Mathf.Max(load + 1, tier.UnloadRadiusChunks);
            var wanted = new List<Vector2Int>();
            for (int x = -load; x <= load; x++)
                for (int z = -load; z <= load; z++) { var c = centre + new Vector2Int(x, z); if (!_chunks.ContainsKey(c)) wanted.Add(c); }
            wanted.Sort((a, b) => (a - centre).sqrMagnitude.CompareTo((b - centre).sqrMagnitude));
            foreach (var c in wanted) CreateChunk(c);

            var existing = new List<KeyValuePair<Vector2Int, Chunk>>(_chunks);
            var toUnload = new List<Vector2Int>();
            foreach (var kv in existing)
            {
                int ring = LodPolicy.Ring(kv.Key.x, kv.Key.y, centre.x, centre.y);
                if (ring > unload) { toUnload.Add(kv.Key); continue; }
                RefreshLod(kv.Value, ring);
            }
            foreach (var c in toUnload) Unload(c);
        }

        void CreateChunk(Vector2Int c)
        {
            var root = new GameObject($"Chunk_{c.x}_{c.y}"); root.transform.SetParent(transform, false); root.transform.position = Origin(c);
            var ch = new Chunk { root = root, id = c }; _chunks[c] = ch;
            int ring = RingOf(c);
            if (ring <= 2) Enqueue(c, Stage.Collision);      // ground first: the vehicle waits for it
            if (ChunkHasRoad(c) || ShoreGeometry.Touches(route.Model, c.x * chunkSize, c.y * chunkSize, (c.x + 1) * chunkSize, (c.y + 1) * chunkSize)) Enqueue(c, Stage.Road);
            Enqueue(c, Stage.Terrain);
            Enqueue(c, Stage.Props);
            Stats.ChunksBuilt++;
        }

        void Enqueue(Vector2Int c, Stage s) { var w = new Work { c = c, s = s }; if (_pending.Add(w)) (Solid(w) ? _ground : _work).Enqueue(w); }
        bool Solid(Work w) => w.s == Stage.Collision || (w.s == Stage.Road && RingOf(w.c) <= 2);

        /// <summary>The road of a chunk that has come near moves to the front of the queue (its old place there is passed over: the work is no longer pending when its turn comes).</summary>
        void RoadsFirst() { foreach (var w in new List<Work>(_pending)) if (w.s == Stage.Road && Solid(w)) _ground.Enqueue(w); }

        Vector3 _before; float _beforeAt = -1f;
        /// <summary>Whatever the frame budget says, the ground a moving vehicle reaches within a second is built now: a short wait is better than a car falling out of the world.</summary>
        void GroundAhead()
        {
            var p = target.position; float dt = Time.time - _beforeAt; if (dt < 0.1f) return; var v = _beforeAt < 0f || dt > 3f ? Vector3.zero : (p - _before) / dt; _before = p; _beforeAt = Time.time; v.y = 0f; if (v.sqrMagnitude < 25f || v.sqrMagnitude > 40000f) return;
            for (int i = 0; i <= 2; i++)
            {
                var c = ToChunk(p + v * (0.5f * i)); if (!_chunks.TryGetValue(c, out var ch)) continue;
                foreach (var s in new[] { Stage.Collision, Stage.Road })
                    if (_pending.Remove(new Work { c = c, s = s })) { try { RunStage(ch, s); Stats.StagesRun++; } catch (System.Exception e) { Debug.LogError($"[World] {s} stage of chunk {c} failed: {e}"); } }
            }
        }

        /// <summary>Does any road (main or side) pass within 20 m of the chunk? Uses the global ring tables, so it is cheap and exact enough.</summary>
        bool ChunkHasRoad(Vector2Int c)
        {
            float x0 = c.x * chunkSize - 20f, x1 = (c.x + 1) * chunkSize + 20f, z0 = c.y * chunkSize - 20f, z1 = (c.y + 1) * chunkSize + 20f;
            foreach (var cor in route.Model.AllCorridors)
                for (int i = 0; i < cor.RingX.Length; i++)
                    if (cor.RingX[i] >= x0 && cor.RingX[i] < x1 && cor.RingZ[i] >= z0 && cor.RingZ[i] < z1) return true;
            foreach (var r in route.Model.Rings)         // E5: the island and the splitters of a roundabout are built with the roads, whatever chunk the circulating road leaves out
                if (r.Cx >= x0 && r.Cx < x1 && r.Cz >= z0 && r.Cz < z1) return true;
            foreach (var p in route.Model.Sites)         // a site plate (E2) is built with the roads; one of its cells may lie in a chunk no road passes through
            {
                int nu = Mathf.Max(1, Mathf.CeilToInt(p.HalfW * 2f / 40f)), nv = Mathf.Max(1, Mathf.CeilToInt(p.HalfD * 2f / 40f));       // a point every 40 m or less: a chunk is 200 m
                for (int i = 0; i <= nu; i++)
                    for (int j = 0; j <= nv; j++) { var w = p.ToWorld(-p.HalfW + 2f * p.HalfW * i / nu, -p.HalfD + 2f * p.HalfD * j / nv); if (w.X >= x0 && w.X < x1 && w.Z >= z0 && w.Z < z1) return true; }
            }
            return false;
        }

        void RefreshLod(Chunk ch, int ring)
        {
            if (ch.terrain != null)
            {
                int cells = LodPolicy.TerrainCells(ring, tier);
                if (ch.terrainCells != cells) Enqueue(ch.id, Stage.Terrain);
                ch.terrain.GetComponent<MeshRenderer>().shadowCastingMode = LodPolicy.ShadowsEnabled(ring, tier) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            if (ring <= 2 && !ch.hasCollision) Enqueue(ch.id, Stage.Collision);
            else if (ring >= 4 && ch.hasCollision) DropCollision(ch);
            foreach (var r in ch.roads) { if (r == null) continue; var mc = r.GetComponent<MeshCollider>(); if (mc != null) mc.enabled = ring <= 3; var mr = r.GetComponent<MeshRenderer>(); if (mr != null) mr.shadowCastingMode = ring <= 1 ? ShadowCastingMode.On : ShadowCastingMode.Off; }     // the chunk's one road renderer and its collider-only objects
            ApplyRoadDetail(ch, LodPolicy.SimpleRoadMaterials(ring, tier));
            if (ch.instances != null)
            {
                int lod = ring <= 1 ? 0 : ring == 2 ? 1 : 2;
                if (ch.propLod != lod) Enqueue(ch.id, Stage.Props);
            }
        }

        void DropCollision(Chunk ch)
        {
            if (ch.terrainCollision != null) { var mc = ch.terrainCollision.GetComponent<MeshCollider>(); if (mc != null && mc.sharedMesh != null) { ch.owned.Remove(mc.sharedMesh); Destroy(mc.sharedMesh); } Destroy(ch.terrainCollision); ch.terrainCollision = null; }
            ch.hasCollision = false;
        }

        IEnumerator Pump()
        {
            var sw = new System.Diagnostics.Stopwatch();
            while (true)
            {
                sw.Restart();
                while ((_ground.Count > 0 || _work.Count > 0 || _loadQueue.Count > 0) && sw.Elapsed.TotalMilliseconds < frameBudgetMs)
                {
                    if (_ground.Count > 0 || _work.Count > 0)
                    {
                        var w = (_ground.Count > 0 ? _ground : _work).Dequeue(); if (!_pending.Remove(w)) continue;      // done already, or asked for twice
                        if (!_chunks.TryGetValue(w.c, out var ch)) continue;
                        double t0 = sw.Elapsed.TotalMilliseconds;
                        // One bad stage must never kill the pump: the world would silently stop loading (the truck then falls through nothing).
                        try { RunStage(ch, w.s); } catch (System.Exception e) { Debug.LogError($"[World] {w.s} stage of chunk {w.c} failed: {e}"); }
                        float ms = (float)(sw.Elapsed.TotalMilliseconds - t0);
                        Stats.StagesRun++; Stats.BuildMsTotal += ms; if (ms > Stats.WorstStageMs) Stats.WorstStageMs = ms;
                        if (ms > 60f) { Stats.Hitches++; if (Stats.Hitches <= 5) Debug.LogWarning($"[World] slow stage: {w.s} of chunk {w.c} took {ms:0} ms"); }
                    }
                    else
                    {
                        var c = _loadQueue.Dequeue(); _queued.Remove(c);
                        if (!_chunks.ContainsKey(c)) { try { BuildLegacy(c); } catch (System.Exception e) { Debug.LogError($"[World] chunk {c} failed to build: {e}"); } }
                    }
                }
                yield return null;
            }
        }

        void RunStage(Chunk ch, Stage s)
        {
            switch (s)
            {
                case Stage.Collision: StageCollision(ch); break;
                case Stage.Road: StageRoad(ch); break;
                case Stage.Terrain: StageTerrain(ch); break;
                case Stage.Props: StageProps(ch); break;
            }
        }

        void StageCollision(Chunk ch)
        {
            if (ch.hasCollision || RingOf(ch.id) > 3) return;
            var m = route.Model; var o = Origin(ch.id);
            var mb = TerrainGeometry.BuildCollision(m.Terrain, o.x, o.z, chunkSize, LodPolicy.CollisionCells, new V3(o.x, 0, o.z));
            var mesh = MeshUtil.ToCollisionMesh(mb, "TerrainCollision", TerrainSub.Ground);
            var go = new GameObject("TerrainCollision"); go.transform.SetParent(ch.root.transform, false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            ch.owned.Add(mesh); ch.terrainCollision = go; ch.hasCollision = true;
        }

        void StageRoad(Chunk ch)
        {
            if (ch.roads.Count > 0) return;
            var m = route.Model; var o = Origin(ch.id); var org = new V3(o.x, 0, o.z); int ring = RingOf(ch.id);
            // RB-15 (batching): every road surface of the chunk (corridors, roundabout islands and splitters, site plates) is appended into ONE mesh drawn by one renderer, one draw per material,
            // instead of a renderer per corridor (a chunk of the Kano city's street grid holds six to eight corridors, each with five to eight materials: the draw calls of a neighbourhood
            // street doubled when the grid was built). The geometry and materials are exactly those of the separate meshes. Collision is unchanged: each corridor, island and plate keeps its
            // own collision mesh on a collider-only object.
            var parts = new List<MeshBuffers>();
            void Collision(string name, MeshBuffers mb, params int[] subs)
            {
                var cm = MeshUtil.ToCollisionMesh(mb, name, subs);
                var go = new GameObject(name); go.transform.SetParent(ch.root.transform, false);
                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = cm; mc.enabled = ring <= 3;
                go.isStatic = true; ch.roads.Add(go); ch.owned.Add(cm);
            }
            void Surface(MeshBuffers mb) => parts.Add(mb);
            foreach (var cor in m.AllCorridors)
            {
                var mb = RoadGeometry.BuildChunk(cor, o.x, o.z, o.x + chunkSize, o.z + chunkSize, org, (x, z) => m.Terrain.HeightAt(x, z));
                if (mb.IsEmpty) continue;
                // E1 strips (kerb, walkway, planter, gutter) exist only in the mesh of a corridor that uses them; they are driveable/solid like the rest of the road surface
                if (mb.Triangles.Length > RoadSub.Kerb) Collision("RoadCollision_" + cor.Id, mb, RoadSub.Asphalt, RoadSub.Shoulder, RoadSub.Verge, RoadSub.Concrete, RoadSub.Metal, RoadSub.Kerb, RoadSub.KerbPainted, RoadSub.Sidewalk, RoadSub.Planter, RoadSub.Drain);
                else Collision("RoadCollision_" + cor.Id, mb, RoadSub.Asphalt, RoadSub.Shoulder, RoadSub.Verge, RoadSub.Concrete, RoadSub.Metal);
                Surface(mb);
            }
            foreach (var rb in m.Rings)          // E5: the central island (core and apron) and the splitter islands of every roundabout. Same materials and collision slots as the E1 strips.
            {
                var mb = RingGeometry.BuildChunk(rb, o.x, o.z, o.x + chunkSize, o.z + chunkSize, org, id => m.CorridorById(id));
                if (mb.IsEmpty) continue;
                Collision("RingCollision_" + rb.Id, mb, RoadSub.Verge, RoadSub.Kerb, RoadSub.KerbPainted, RoadSub.Sidewalk, RoadSub.Planter);
                Surface(mb);
            }
            foreach (var plate in m.Sites)       // E2 site plates: paved yards, terminals, forecourts. Same materials, same collision slots as the roads.
            {
                var mb = SiteGeometry.BuildChunk(plate, o.x, o.z, o.x + chunkSize, o.z + chunkSize, org);
                if (mb.IsEmpty) continue;
                Collision("SiteCollision_" + plate.Id, mb, RoadSub.Asphalt, RoadSub.Shoulder, RoadSub.Concrete, RoadSub.Kerb, RoadSub.KerbPainted, RoadSub.Sidewalk, RoadSub.Drain);
                Surface(mb);
            }
            if (m.Water != null)                 // the sea wall and the quay of this piece of shore; solid, so nobody drives into the lagoon
            {
                var mb = ShoreGeometry.BuildChunk(m, o.x, o.z, o.x + chunkSize, o.z + chunkSize, org);
                if (!mb.IsEmpty) { Collision("ShoreCollision", mb, RoadSub.Concrete, RoadSub.Sidewalk, RoadSub.Verge); Surface(mb); }
                var fence = ShoreGeometry.Fence(m, o.x, o.z, o.x + chunkSize, o.z + chunkSize, org); if (!fence.IsEmpty) Collision("ShoreFence", fence, RoadSub.Concrete);
            }
            var all = MeshBuffers.Merge(parts, RoadSub.CountE1);         // as many slots as the richest part: plain roads (7), kerbed roads, islands and plates (12) in any order
            if (all == null || all.IsEmpty) return;
            var mesh = MeshUtil.ToMesh(all, "Roads", out var used);
            var r = new GameObject("Roads", typeof(MeshFilter), typeof(MeshRenderer)); r.transform.SetParent(ch.root.transform, false);
            r.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = r.GetComponent<MeshRenderer>(); mr.sharedMaterials = MeshUtil.Pick(materials.Road, used);
            mr.shadowCastingMode = ring <= 1 ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.isStatic = true; ch.roads.Add(r); ch.owned.Add(mesh); ch.roadTris += MeshUtil.Triangles(mesh);
            if (!LodPolicy.SimplifiesDistantRoads(tier)) return;           // only the Low tier keeps the triangle lists (memory) to switch the distant detail
            ch.roadMesh = mesh; ch.roadRenderer = mr; ch.roadSlots = used; ch.roadIndices = new int[used.Length][];
            for (int i = 0; i < used.Length; i++) ch.roadIndices[i] = all.Triangles[used[i]].ToArray();
            ch.roadDetailSet = false; ch.roadSimple = false; ApplyRoadDetail(ch, LodPolicy.SimpleRoadMaterials(ring, tier));
        }

        /// <summary>
        /// The Low tier's distant road detail (owner approval of 2026-11-22): a chunk two or more rings away draws its road with three materials (asphalt, verge, concrete: RoadSub.FarSlot) instead
        /// of up to twelve; when it comes nearer, its own materials come back from the stored triangle lists (but for the three strips NearSlot joins to their neighbours on this tier). Only the grouping of the triangles changes, never the vertices or the collision.
        /// </summary>
        void ApplyRoadDetail(Chunk ch, bool simple)
        {
            if (ch.roadMesh == null || ch.roadSlots == null || (ch.roadDetailSet && ch.roadSimple == simple)) return;
            ch.roadDetailSet = true; ch.roadSimple = simple;
            var slots = new List<int>(); int Slot(int s) => simple ? RoadSub.FarSlot(s) : RoadSub.NearSlot(s);
            foreach (int sl in ch.roadSlots) { int f = Slot(sl); if (!slots.Contains(f)) slots.Add(f); }
            slots.Sort(); ch.roadMesh.subMeshCount = slots.Count;
            for (int k = 0; k < slots.Count; k++)
            {
                var tris = new List<int>();
                for (int i = 0; i < ch.roadSlots.Length; i++) if (Slot(ch.roadSlots[i]) == slots[k]) tris.AddRange(ch.roadIndices[i]);
                ch.roadMesh.SetTriangles(tris, k, false);
            }
            ch.roadRenderer.sharedMaterials = MeshUtil.Pick(materials.Road, slots.ToArray());
        }

        Material TerrainMaterial(Chunk ch)
        {
            var o = Origin(ch.id); float cx = o.x + chunkSize * 0.5f, cz = o.z + chunkSize * 0.5f;
            if (route.Model.Main.Spline.Nearest(cx, cz, 4000f, out float s, out _, out _))
            {
                var z = route.Model.Main.ZoneAt(s);
                if (z == Zone.Urban || z == Zone.Commercial || z == Zone.Industrial) return materials.TerrainDry;
            }
            return materials.TerrainLush;
        }

        void StageTerrain(Chunk ch)
        {
            var m = route.Model; var o = Origin(ch.id); int ring = RingOf(ch.id); int cells = LodPolicy.TerrainCells(ring, tier);
            if (ch.terrain != null && ch.terrainCells == cells) return;
            var mb = TerrainGeometry.BuildTile(m.Terrain, o.x, o.z, chunkSize, cells, new V3(o.x, 0, o.z), true, true);
            var mesh = MeshUtil.ToMesh(mb, "Terrain", out _);
            if (ch.terrain == null)
            {
                ch.terrain = new GameObject("Terrain", typeof(MeshFilter), typeof(MeshRenderer)); ch.terrain.transform.SetParent(ch.root.transform, false);
                ch.terrain.GetComponent<MeshRenderer>().sharedMaterial = TerrainMaterial(ch); ch.terrain.isStatic = true;
            }
            var mf = ch.terrain.GetComponent<MeshFilter>();
            if (mf.sharedMesh != null) { ch.owned.Remove(mf.sharedMesh); Destroy(mf.sharedMesh); }
            mf.sharedMesh = mesh; ch.owned.Add(mesh);
            ch.terrain.GetComponent<MeshRenderer>().shadowCastingMode = LodPolicy.ShadowsEnabled(ring, tier) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            ch.terrainCells = cells; ch.terrainTris = MeshUtil.Triangles(mesh);
        }

        // ------------------------------------------------------------------ preparing an area ahead (the loading map, AreaLoader)
        sealed class Plan { public List<PropInstance> Instances; public List<ServicePoint> Services; public List<CrowdAgent> Crowd; }
        readonly Dictionary<Vector2Int, Plan> _plans = new Dictionary<Vector2Int, Plan>();
        public int PlannedChunks => _plans.Count; float _drivingBudgetMs;     // the frame budget to go back to, also when one preparation cuts another short

        /// <summary>What stands in a chunk: worked out when the area was prepared, or now (as always before). Pure placement data: the same for every client, whenever it is asked.</summary>
        Plan Planned(Vector2Int c)
        {
            if (_plans.TryGetValue(c, out var p)) return p;
            var m = route.Model; var o = Origin(c); p = new Plan { Instances = PropScatter.PlaceChunk(m, o.x, o.z, o.x + chunkSize, o.z + chunkSize, tier.PropDensity) };
            p.Services = ServicePoints.FromInstances(p.Instances, PropLibrary.Def); p.Crowd = CrowdPlanner.PlaceChunk(m, p.Instances, PropLibrary.Def, o.x, o.z, o.x + chunkSize, o.z + chunkSize);
            return p;
        }

        /// <summary>
        /// Gets the area round `centre` ready while the loading map is up: plans every chunk within `radius` metres, loads the building models they use, then builds the near chunks with `budgetMs` of every frame. Afterwards,
        /// driving through the area only has to put finished pieces in place. `progress` is told 0..1. Yields at least once per `budgetMs`, so the screen keeps moving.
        /// </summary>
        public IEnumerator Prepare(Vector3 centre, float radius, float budgetMs, System.Action<float> progress)
        {
            if (!UsesRouteModel) { progress?.Invoke(1f); yield break; }
            float t0 = Time.realtimeSinceStartup; var sw = System.Diagnostics.Stopwatch.StartNew(); var c0 = ToChunk(centre); int r = Mathf.CeilToInt(radius / chunkSize);
            var drop = new List<Vector2Int>(); foreach (var k in _plans.Keys) if (LodPolicy.Ring(k.x, k.y, c0.x, c0.y) > r + 2) drop.Add(k); foreach (var k in drop) _plans.Remove(k);
            var todo = new List<Vector2Int>(); for (int x = -r; x <= r; x++) for (int z = -r; z <= r; z++) { var c = c0 + new Vector2Int(x, z); if (x * x + z * z <= (r + 0.5f) * (r + 0.5f) && !_plans.ContainsKey(c)) todo.Add(c); }
            todo.Sort((a, b) => (a - c0).sqrMagnitude.CompareTo((b - c0).sqrMagnitude)); var kinds = new HashSet<string>();
            for (int i = 0; i < todo.Count; i++)
            {
                try { _plans[todo[i]] = _chunks.TryGetValue(todo[i], out var ch) && ch.instances != null ? new Plan { Instances = ch.instances, Services = ch.services, Crowd = ch.crowd } : Planned(todo[i]); }
                catch (System.Exception e) { Debug.LogError($"[World] planning chunk {todo[i]} failed: {e}"); }
                if (sw.Elapsed.TotalMilliseconds > budgetMs) { progress?.Invoke(0.5f * (i + 1) / todo.Count); yield return null; sw.Restart(); }
            }
            float tPlan = Time.realtimeSinceStartup - t0; foreach (var p in _plans.Values) foreach (var inst in p.Instances) kinds.Add(inst.Prop); int n = 0;
            foreach (var id in kinds)
            {
                var prefab = PropLibrary.ProductionPrefab(id); if (prefab != null && PropInstancer.Enabled) PropInstancer.PlanFor(prefab, id); n++;
                if (sw.Elapsed.TotalMilliseconds > budgetMs) { progress?.Invoke(0.5f + 0.2f * n / kinds.Count); yield return null; sw.Restart(); }
            }
            float tKinds = Time.realtimeSinceStartup - t0 - tPlan; if (_drivingBudgetMs <= 0f) _drivingBudgetMs = frameBudgetMs; frameBudgetMs = budgetMs; yield return null; int most = Mathf.Max(1, PendingWork);
            while (PendingWork > 0) { most = Mathf.Max(most, PendingWork); progress?.Invoke(0.7f + 0.3f * (1f - PendingWork / (float)most)); yield return null; }
            frameBudgetMs = _drivingBudgetMs; progress?.Invoke(1f);
            Debug.Log($"[Area] prepared {todo.Count} new chunks ({_plans.Count} planned) within {radius:0} m in {Time.realtimeSinceStartup - t0:0.0} s: planning {tPlan:0.0} s, {kinds.Count} models {tKinds:0.0} s, building {Time.realtimeSinceStartup - t0 - tPlan - tKinds:0.0} s");
        }

        void StageProps(Chunk ch)
        {
            var m = route.Model; var o = Origin(ch.id); var org = new V3(o.x, 0, o.z); int ring = RingOf(ch.id);
            if (ch.instances == null) { var pl = Planned(ch.id); ch.instances = pl.Instances; ch.services = pl.Services; ch.crowd = pl.Crowd; }
            if (lamps != null && !ch.lampsRegistered)
            {
                ch.lampsRegistered = true;      // all lamps of the chunk, whatever the prop LOD or cull distance: the glow layer is what makes far lamps readable at night
                lamps.RegisterChunk(ch.id, o, LampField.FromInstances(m, ch.instances, PropLibrary.Def), lamps.WantsPuddles ? PuddleField.PlaceChunk(m, o.x, o.z, o.x + chunkSize, o.z + chunkSize) : null);
            }
            if (FacesLoaded != null && !ch.facesReported) { ch.facesReported = true; var faces = new List<AdFace>(AdFaces.Place(m.Spec.routeId, ch.instances, PropLibrary.Def)); if (faces.Count > 0) FacesLoaded(ch.id, faces); }
            int lod = ring <= 1 ? 0 : ring == 2 ? 1 : 2;
            if (ch.propLod == lod) return;
            ClearProps(ch);

            float minDist = Mathf.Max(0, ring - 1) * chunkSize;
            var dev = new List<PropInstance>(); var prod = new List<PropInstance>();
            foreach (var inst in ch.instances) { if (PropLibrary.ProductionPrefab(inst.Prop) != null) prod.Add(inst); else dev.Add(inst); }
            System.Func<PropInstance, bool> inRange = inst => { var d = PropLibrary.Def(inst.Prop); return d != null && LodPolicy.PropCullDistance(d, tier) >= minDist; };

            var mb = PropBatcher.Merge(dev, PropLibrary.Geometry, lod, org, inRange);
            if (!mb.IsEmpty)
            {
                var mesh = MeshUtil.ToMesh(mb, "Props", out var used);
                ch.props = new GameObject("Props", typeof(MeshFilter), typeof(MeshRenderer)); ch.props.transform.SetParent(ch.root.transform, false);
                ch.props.GetComponent<MeshFilter>().sharedMesh = mesh;
                var mr = ch.props.GetComponent<MeshRenderer>(); mr.sharedMaterials = MeshUtil.Pick(materials.Prop, used);
                mr.shadowCastingMode = ring <= 1 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                ch.props.isStatic = true; ch.owned.Add(mesh); ch.propTris = MeshUtil.Triangles(mesh);
            }
            else ch.propTris = 0;

            if (ring <= 1)
            {
                var boxes = PropBatcher.BoxColliders(dev, PropLibrary.Def, inRange);
                if (boxes.Count > 0)
                {
                    ch.propColliders = new GameObject("PropColliders"); ch.propColliders.transform.SetParent(ch.root.transform, false);
                    foreach (var b in boxes)
                    {
                        var g = new GameObject("Box_" + b.Prop); g.transform.SetParent(ch.propColliders.transform, false);
                        g.transform.localPosition = new Vector3(b.Centre.X - o.x, b.Centre.Y, b.Centre.Z - o.z); g.transform.localRotation = Quaternion.Euler(0f, b.YawDeg, 0f);
                        g.AddComponent<BoxCollider>().size = new Vector3(b.Size.X, b.Size.Y, b.Size.Z);
                    }
                }
            }
            // RB-15: real buildings that can be instanced go to the instancer at every distance (it culls by the catalogue distance and picks LODs like their LODGroup); near the vehicle
            // they get collider-only objects, so physics is as before. Anything else is instantiated as before (within two rings).
            var instanced = new List<(PropInstancer.Plan, Vector3, float, float, float)>(); var asPrefab = new List<PropInstance>();
            foreach (var inst in prod)
            {
                var prefab = PropLibrary.ProductionPrefab(inst.Prop); var def = PropLibrary.Def(inst.Prop);
                var plan = instancer != null && PropInstancer.Enabled ? PropInstancer.PlanFor(prefab, inst.Prop) : null;
                if (plan == null) { asPrefab.Add(inst); continue; }
                var lp = new Vector3(inst.Pos.X - o.x, inst.Pos.Y, inst.Pos.Z - o.z);
                instanced.Add((plan, lp, inst.YawDeg, inst.Scale, def != null ? LodPolicy.PropCullDistance(def, tier) : 600f));
                if (ring <= 1) ColliderOnly(ch, inst, prefab, def, lp);
                if (ring <= 2 && !string.IsNullOrEmpty(inst.Text)) MakeLabel(ch, inst, o);
            }
            if (instancer != null) { if (instanced.Count > 0) instancer.Register(ch.id, ch.root.transform, instanced); else instancer.Unregister(ch.id); }
            if (ring <= 2)
            {
                foreach (var inst in dev) if (!string.IsNullOrEmpty(inst.Text) && inRange(inst)) MakeLabel(ch, inst, o);
                foreach (var inst in asPrefab)
                {
                    var go = Instantiate(PropLibrary.ProductionPrefab(inst.Prop), ch.root.transform);
                    go.transform.localPosition = new Vector3(inst.Pos.X - o.x, inst.Pos.Y, inst.Pos.Z - o.z); go.transform.localRotation = Quaternion.Euler(0f, inst.YawDeg, 0f); go.transform.localScale *= inst.Scale;
                    var def = PropLibrary.Def(inst.Prop);
                    if (def != null && def.collider == "box" && ring <= 1 && go.GetComponentInChildren<Collider>() == null)      // E2 (RB-10): a catalogued solid prefab without a collider of its own gets the box of its catalogue size
                    {
                        if (def.HasBoxes)       // a drive-in place (P1): its model's boxes, so the forecourt stays open
                            foreach (var b in def.boxes) { var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(b.x1 - b.x0, b.y1 - b.y0, b.z1 - b.z0); bc.center = new Vector3((b.x0 + b.x1) * 0.5f, (b.y0 + b.y1) * 0.5f, (b.z0 + b.z1) * 0.5f); }
                        else { var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(def.widthM, def.heightM, def.depthM); bc.center = new Vector3(0f, def.heightM * 0.5f, 0f); }
                    }
                    if (!string.IsNullOrEmpty(inst.Text)) MakeLabel(ch, inst, o);          // a production sign or board that declares a text face
                    ch.productionProps.Add(go);
                }
            }
            ch.propLod = lod;
        }

        /// <summary>RB-15: the colliders of an instanced building without its renderers: the prefab's own box colliders, or (for a catalogued solid without any) its catalogue boxes or size.</summary>
        void ColliderOnly(Chunk ch, PropInstance inst, GameObject prefab, PropDef def, Vector3 localPos)
        {
            var src = prefab.GetComponentsInChildren<BoxCollider>(true);
            if (src.Length == 0 && (def == null || def.collider != "box")) return;
            var go = new GameObject("Solid_" + inst.Prop); go.transform.SetParent(ch.root.transform, false);
            go.transform.localPosition = localPos; go.transform.localRotation = Quaternion.Euler(0f, inst.YawDeg, 0f); go.transform.localScale = prefab.transform.localScale * inst.Scale;
            if (src.Length > 0)
            {
                var toRoot = prefab.transform.worldToLocalMatrix;
                foreach (var c in src)
                {
                    var m = toRoot * c.transform.localToWorldMatrix; var child = new GameObject("Box"); child.transform.SetParent(go.transform, false);
                    child.transform.localPosition = m.GetColumn(3); child.transform.localRotation = m.rotation; child.transform.localScale = m.lossyScale;
                    var bc = child.AddComponent<BoxCollider>(); bc.center = c.center; bc.size = c.size; bc.isTrigger = c.isTrigger; bc.sharedMaterial = c.sharedMaterial;
                }
            }
            else if (def.HasBoxes) foreach (var b in def.boxes) { var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(b.x1 - b.x0, b.y1 - b.y0, b.z1 - b.z0); bc.center = new Vector3((b.x0 + b.x1) * 0.5f, (b.y0 + b.y1) * 0.5f, (b.z0 + b.z1) * 0.5f); }
            else { var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(def.widthM, def.heightM, def.depthM); bc.center = new Vector3(0f, def.heightM * 0.5f, 0f); }
            ch.productionProps.Add(go);
        }

        void ClearProps(Chunk ch)
        {
            if (instancer != null) instancer.Unregister(ch.id);
            if (ch.props != null) { var mf = ch.props.GetComponent<MeshFilter>(); if (mf.sharedMesh != null) { ch.owned.Remove(mf.sharedMesh); Destroy(mf.sharedMesh); } Destroy(ch.props); ch.props = null; }
            if (ch.propColliders != null) { Destroy(ch.propColliders); ch.propColliders = null; }
            if (ch.labels != null) { Destroy(ch.labels); ch.labels = null; }
            foreach (var g in ch.productionProps) if (g != null) Destroy(g);
            ch.productionProps.Clear();
        }

        /// <summary>Text on a sign face (a world-space UI canvas, only for the few hand-placed signs, billboards and fuel stations).</summary>
        void MakeLabel(Chunk ch, PropInstance inst, Vector3 o)
        {
            var d = PropLibrary.Def(inst.Prop); if (!PropLabelLayout.Resolve(d, out var face)) return;
            V3 local = face.Local; float w = face.Width, h = face.Height;
            if (ch.labels == null) { ch.labels = new GameObject("Labels"); ch.labels.transform.SetParent(ch.root.transform, false); }
            var wp = PropBatcher.Place(local, inst.Pos, inst.YawDeg, inst.Scale);
            var go = new GameObject("Label_" + inst.Prop, typeof(RectTransform), typeof(Canvas)); go.transform.SetParent(ch.labels.transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(w * 100f, h * 100f); rt.localScale = Vector3.one * 0.01f * inst.Scale;
            go.transform.localPosition = new Vector3(wp.X - o.x, wp.Y, wp.Z - o.z);
            go.transform.localRotation = Quaternion.Euler(0f, inst.YawDeg + face.YawDeg + 180f, 0f);        // a world canvas reads from its -z side; the sign face looks along +z
            var tgo = new GameObject("Text", typeof(RectTransform), typeof(Text)); tgo.transform.SetParent(go.transform, false);
            var trt = (RectTransform)tgo.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            var t = tgo.GetComponent<Text>(); t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.text = inst.Text; t.color = LabelColour(face.Colour); t.raycastTarget = false;
            t.alignment = TextAnchor.MiddleCenter; t.resizeTextForBestFit = true; t.resizeTextMinSize = 8; t.resizeTextMaxSize = face.FontMax > 0 ? face.FontMax : Mathf.Max(10, (int)(h * 100f * 0.5f)); t.fontStyle = FontStyle.Bold;
        }

        static Color LabelColour(string name)
        {
            switch (name) { case "black": return new Color(0.04f, 0.04f, 0.04f); case "yellow": return new Color(0.96f, 0.80f, 0.15f); case "red": return new Color(0.80f, 0.10f, 0.08f); case "green": return new Color(0.10f, 0.55f, 0.25f); default: return Color.white; }
        }

        void Unload(Vector2Int c)
        {
            if (!_chunks.TryGetValue(c, out var ch)) return;
            _chunks.Remove(c);
            if (ch.facesReported && FacesUnloaded != null) FacesUnloaded(c);
            if (lamps != null && ch.lampsRegistered) lamps.UnregisterChunk(c);
            if (instancer != null) instancer.Unregister(c);
            if (UsesRouteModel)
            {
                foreach (var o in ch.owned) if (o != null) Destroy(o);
                foreach (var g in ch.productionProps) if (g != null) Destroy(g);
                Destroy(ch.root); return;
            }
            UnloadLegacy(ch);
        }

        // ============================================================================================= LEGACY (no route data)
        void UpdateLegacy(Vector2Int centre)
        {
            // Queue nearest-first so the road under the player appears first.
            var wanted = new List<Vector2Int>();
            for (int x = -loadRadius; x <= loadRadius; x++)
                for (int z = -loadRadius; z <= loadRadius; z++)
                {
                    var c = centre + new Vector2Int(x, z);
                    if (!_chunks.ContainsKey(c) && !_queued.Contains(c) && ChunkTouchesRoute(c)) wanted.Add(c);
                }
            wanted.Sort((a, b) => (a - centre).sqrMagnitude.CompareTo((b - centre).sqrMagnitude));
            foreach (var c in wanted) { _queued.Add(c); _loadQueue.Enqueue(c); }

            var toUnload = new List<Vector2Int>();
            foreach (var kv in _chunks)
                if (Mathf.Max(Mathf.Abs(kv.Key.x - centre.x), Mathf.Abs(kv.Key.y - centre.y)) > unloadRadius) toUnload.Add(kv.Key);
            foreach (var c in toUnload) Unload(c);
        }

        bool ChunkTouchesRoute(Vector2Int c)
        {
            // Keep a margin so roadside content (60 m) is included.
            var min = new Vector3(c.x * chunkSize - 60f, 0, c.y * chunkSize - 60f);
            var max = new Vector3((c.x + 1) * chunkSize + 60f, 0, (c.y + 1) * chunkSize + 60f);
            for (int i = 1; i < route.nodes.Length; i++)
                if (SegmentIntersectsBox(route.nodes[i - 1].position, route.nodes[i].position, min, max)) return true;
            return false;
        }

        static bool SegmentIntersectsBox(Vector3 a, Vector3 b, Vector3 min, Vector3 max)
        {
            float t0 = 0f, t1 = 1f;
            return Clip(a.x, b.x - a.x, min.x, max.x, ref t0, ref t1) && Clip(a.z, b.z - a.z, min.z, max.z, ref t0, ref t1);
        }
        static bool Clip(float p0, float d, float lo, float hi, ref float t0, ref float t1)
        {
            if (Mathf.Abs(d) < 1e-6f) return p0 >= lo && p0 <= hi;
            float ta = (lo - p0) / d, tb = (hi - p0) / d;
            if (ta > tb) { var s = ta; ta = tb; tb = s; }
            t0 = Mathf.Max(t0, ta); t1 = Mathf.Min(t1, tb);
            return t0 <= t1;
        }

        void BuildLegacy(Vector2Int c)
        {
            var origin = new Vector3(c.x * chunkSize, 0, c.y * chunkSize);
            var root = new GameObject($"Chunk_{c.x}_{c.y}");
            root.transform.SetParent(transform, false); root.transform.position = origin;
            var chunk = new Chunk { root = root, id = c };

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.SetParent(root.transform, false);
            ground.transform.localPosition = new Vector3(chunkSize / 2f, -0.05f, chunkSize / 2f);
            ground.transform.localScale = new Vector3(chunkSize / 10f, 1f, chunkSize / 10f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;
            ground.isStatic = true;
            // The plane's own mesh collider is a zero-thickness sheet; a heavy vehicle landing on it can tunnel through. Use a thick box.
            Destroy(ground.GetComponent<MeshCollider>());
            var box = ground.AddComponent<BoxCollider>(); box.center = new Vector3(0f, -1f, 0f); box.size = new Vector3(10f, 2f, 10f);

            var rng = new System.Random(route.seed ^ (c.x * 73856093) ^ (c.y * 19349663));
            for (int i = 1; i < route.nodes.Length; i++)
            {
                var a = route.nodes[i - 1]; var b = route.nodes[i];
                if (!SegmentIntersectsBox(a.position, b.position, origin, origin + new Vector3(chunkSize, 0, chunkSize))) continue;
                var mesh = RoadMeshBuilder.BuildSegment(a, b, origin);
                if (mesh == null) continue;
                var go = new GameObject("Road_" + i, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                go.transform.SetParent(root.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshCollider>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial =
                    a.surface == RoadSurface.Good ? roadGood : a.surface == RoadSurface.Worn ? roadWorn : roadDamaged;
                go.isStatic = true;
                chunk.props_legacy.Add(go);   // road meshes are not pooled (unique geometry); destroyed on unload
                PlaceRoadside(chunk, a, b, origin, rng);
            }
            _chunks[c] = chunk; Stats.ChunksBuilt++;
        }

        void PlaceRoadside(Chunk chunk, RouteNode a, RouteNode b, Vector3 origin, System.Random rng)
        {
            float len = Vector3.Distance(a.position, b.position);
            Vector3 dir = (b.position - a.position).normalized, right = Vector3.Cross(Vector3.up, dir);
            float density = a.zone switch { ZoneType.Urban => 22f, ZoneType.Commercial => 28f, ZoneType.Industrial => 40f, ZoneType.Rural => 45f, _ => 90f };
            for (float d = 0f; d < len; d += density * (0.7f + (float)rng.NextDouble() * 0.6f))
            {
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 p = a.position + dir * d + right * side * (a.width * 0.5f + 6f + (float)rng.NextDouble() * 14f);
                    var local = p - origin;
                    if (local.x < 0 || local.z < 0 || local.x >= chunkSize || local.z >= chunkSize) continue; // owned by neighbour
                    var go = RentProp();
                    go.transform.SetParent(chunk.root.transform, false);
                    go.transform.localPosition = new Vector3(local.x, 0f, local.z);
                    go.transform.localRotation = Quaternion.LookRotation(-right * side);
                    ShapeProp(go, a.zone, rng);
                    chunk.props_legacy.Add(go);
                }
            }
        }

        // LEGACY props are pooled cubes reshaped per zone. Replaced by catalog props when route data is present.
        void ShapeProp(GameObject go, ZoneType zone, System.Random rng)
        {
            float h, w, dpt;
            switch (zone)
            {
                case ZoneType.Urban: h = 6f + (float)rng.NextDouble() * 18f; w = 8f + (float)rng.NextDouble() * 8f; dpt = 10f; break;
                case ZoneType.Commercial: h = 4f + (float)rng.NextDouble() * 6f; w = 10f + (float)rng.NextDouble() * 8f; dpt = 12f; break;
                case ZoneType.Industrial: h = 8f + (float)rng.NextDouble() * 6f; w = 20f + (float)rng.NextDouble() * 20f; dpt = 25f; break;
                case ZoneType.Rural: h = 2.5f + (float)rng.NextDouble() * 2f; w = 5f + (float)rng.NextDouble() * 3f; dpt = 5f; break;
                default: h = 0.4f; w = 0.4f; dpt = 0.4f; break; // highway: markers only
            }
            go.transform.localScale = new Vector3(w, h, dpt);
            go.transform.localPosition += Vector3.up * (h / 2f);
            if (buildingMats != null && buildingMats.Length > 0)
                go.GetComponent<Renderer>().sharedMaterial = buildingMats[rng.Next(buildingMats.Length)];
        }

        GameObject RentProp()
        {
            if (_pool.Count > 0) { var p = _pool.Pop(); p.SetActive(true); return p; }
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.isStatic = true; go.name = "Prop";
            return go;
        }

        void UnloadLegacy(Chunk chunk)
        {
            foreach (var p in chunk.props_legacy)
            {
                if (p == null) continue;
                if (p.name == "Prop") { p.SetActive(false); p.transform.SetParent(transform, false); _pool.Push(p); }
                else
                {
                    var mf = p.GetComponent<MeshFilter>(); if (mf != null) Destroy(mf.sharedMesh);
                    Destroy(p);
                }
            }
            Destroy(chunk.root);
        }
    }
}
