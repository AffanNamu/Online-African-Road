using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ARO.NetCore;
using ARO.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ARO.Tests
{
    /// <summary>
    /// Runs the world-generation stack inside Unity: JsonUtility (not System.Text.Json) must read the shipped route/prop data, the generated
    /// geometry must convert to valid Unity meshes, and the materials/procedural textures must build. Pure maths is covered by the .NET tests.
    /// </summary>
    public class WorldGenerationTests
    {
        const string RouteResource = "Routes/ng-lagos-ibadan.route";

        static RouteSpec LoadSpec() { var ta = Resources.Load<TextAsset>(RouteResource); Assert.NotNull(ta, "Resources/" + RouteResource + ".json is missing"); return JsonUtility.FromJson<RouteSpec>(ta.text); }

        [Test] public void RouteDataParsesWithJsonUtilityAndBuilds()
        {
            var spec = LoadSpec();
            Assert.AreEqual("ng-lagos-ibadan", spec.routeId); Assert.AreEqual(13, spec.controlPoints.Length); Assert.AreEqual(6, spec.profiles.Length);
            Assert.AreEqual(2, spec.bridges.Length); Assert.AreEqual(3, spec.junctions.Length); Assert.Greater(spec.propRules.Length, 10); Assert.AreEqual("lagos-ibadan", spec.meta.worldMapRouteId);
            var errors = RouteSpecValidator.Validate(spec, PropLibrary.KnownIds());
            Assert.IsEmpty(errors, string.Join("\n", errors));
            var model = RouteModel.Build(spec);
            Assert.AreEqual(spec.meta.gameLengthKm, model.Length / 1000f, spec.meta.gameLengthKm * 0.01f);
            Assert.AreEqual(2, model.Main.Bridges.Length); Assert.AreEqual(3, model.Sides.Count);
        }

        [Test] public void PropCatalogParsesAndEveryPropIsMarkedAsAPlaceholder()
        {
            PropLibrary.EnsureLoaded();
            Assert.AreEqual(197, PropLibrary.All.Count());      // 197 since 2026-12-31: a forklift and pallets of the depot (195 with the cities of 2026-12-30); 191 since 2026-12-29: a row of tricycle taxis; 190 since 2026-12-28: five centrepieces of roundabouts; 185 since 2026-12-27: a truck being loaded in the port; 184 since 2026-12-27: a pen of cattle (Mubi); 183 since 2026-12-27: the flags before the National Assembly; 182 since 2026-12-27: a lawn and a railing for public buildings (Kaduna); 180 since 2026-12-26: the port of Lagos and its railway (34); 146 since 2026-12-26: Yola (three); 143 since 2026-12-25: Lokoja (four); 139 since 2026-12-25: Abuja's green taxis and hedge beds; 137 since 2026-12-24: Kaduna (five); 132 since 2026-12-24: Abuja's five landmarks, stadium ring, ministries and tower (nine, same kit and tag); 123 since 2026-12-23: the 26 buildings of the Lagos kit, the three pieces of the Link Bridge, two rows of street traders, a power pole, a row of danfo minibuses, kiosks and two coconut palms (tag lagos_city); 87 since 2026-11-16: the keke rank (family K, a city building lot); 86: the transport kit's bus shelter (aro_bus_shelter_a) on the Kano city's collectors and arterials; 85: the roadside stalls and container shops (family K); 83: the transport kit's three street lights (arm, twin median arm, ornamental) in the Kano city; 80: family K (university faculty, neighbourhood market, parked cars) and the three street trees of the environment kit (rg_ngn_tree_street_broadleaf_a/b, rg_ngn_tree_large_shade_a) for the Kano city; before: 16 original placeholders + 3 luminaires (street_light_village, highway_light, junction_mast) + 55 Kano city test-route buildings (tag kano_city_test, used only by ng-kano-city-e1 and ng-kano-city-f1; 25 until the city construction of 2026-11-14 added the fuel stations, commercial, public and residential families: CI run 43580000500 failed on the old count, nothing else failed)
            Assert.AreEqual(60, PropLibrary.All.Count(d => d.tags != null && d.tags.Contains("kano_city_test")));     // 60 since 2026-11-16 (+ the keke rank); 59: + roadside stalls, container shops; 57: + the university faculty and the neighbourhood market (family K); the street trees and the parked cars carry kano_city, not this building tag
            Assert.IsNull(PropLibrary.All.FirstOrDefault(d => d.tags != null && d.tags.Contains("kano_city_test") && d.category != "buildings"), "the city entries are buildings");
            Assert.AreEqual(104, PropLibrary.All.Count(d => d.tags != null && d.tags.Contains("lagos_city")));
            foreach (var d in PropLibrary.All) { Assert.AreEqual("dev", d.status, d.id); Assert.IsNotEmpty(d.lodTriangles, d.id); }
            Assert.IsNull(PropLibrary.Def("not_a_prop")); Assert.IsNull(PropLibrary.Geometry("not_a_prop", 0));
        }

        [Test] public void RouteDefinitionPreparesFromDataAndResamplesTheSpline()
        {
            var r = ScriptableObject.CreateInstance<RouteDefinition>();
            try
            {
                r.routeId = "ng-lagos-ibadan"; Assert.IsTrue(r.Prepare(), r.PrepareError); Assert.IsTrue(r.Prepare(), "idempotent");
                Assert.IsNotNull(r.Model); Assert.Greater(r.nodes.Length, 1800); Assert.AreEqual(r.Model.Length, r.TotalLength, r.Model.Length * 0.01f);
                Assert.AreEqual(ZoneType.Industrial, r.nodes[0].zone); Assert.AreEqual(RoadSurface.Good, r.nodes[0].surface);
                Assert.AreEqual(r.Model.Spec.controlPoints[0].elevation, r.nodes[0].position.y, 0.05f);
                var mid = r.PositionAt(r.TotalLength * 0.5f); r.Project(mid, out float lateral); Assert.AreEqual(0f, lateral, 1f);
                Assert.Greater(r.LaneOffset(100f, 0), 1f); Assert.Less(r.LaneOffset(100f, 0), 6f);
                Assert.Greater(r.GroundY(mid.x, mid.z), r.Model.Terrain.HeightAt(mid.x, mid.z) - 0.01f);
            }
            finally { Object.DestroyImmediate(r); }
        }

        [Test] public void MissingRouteDataFallsBackToTheLegacyPolylineInsteadOfFailing()
        {
            var r = ScriptableObject.CreateInstance<RouteDefinition>();
            try
            {
                r.routeId = "no-such-route";
                r.nodes = new[] { new RouteNode { position = Vector3.zero, width = 10 }, new RouteNode { position = new Vector3(100, 0, 0), width = 10 } };
                LogAssert.Expect(LogType.Warning, new Regex("no route data"));
                Assert.IsFalse(r.Prepare()); Assert.IsNull(r.Model); Assert.AreEqual(2, r.nodes.Length); Assert.AreEqual(100f, r.TotalLength, 0.01f);
                Assert.AreEqual(0f, r.GroundY(5, 5)); Assert.AreEqual(3.2f, r.LaneOffset(10f, 0));
            }
            finally { Object.DestroyImmediate(r); }
        }

        [Test] public void GeneratedRoadAndTerrainConvertToValidUnityMeshes()
        {
            var model = RouteModel.Build(LoadSpec()); var p = model.Main.Spline.PositionAt(5000f);
            float x0 = Mathf.Floor(p.X / 200f) * 200f, z0 = Mathf.Floor(p.Z / 200f) * 200f; var org = new V3(x0, 0, z0);
            var road = RoadGeometry.BuildChunk(model.Main, x0, z0, x0 + 200f, z0 + 200f, org, (x, z) => model.Terrain.HeightAt(x, z));
            Assert.IsFalse(road.IsEmpty); Assert.IsTrue(road.Validate(out var err), err);
            Mesh m = null, cm = null, t = null, slab = null;
            try
            {
                m = MeshUtil.ToMesh(road, "road", out var used);
                Assert.AreEqual(used.Length, m.subMeshCount); Assert.AreEqual(road.VertexCount, m.vertexCount); Assert.AreEqual(road.TriangleCount, MeshUtil.Triangles(m));
                Assert.Contains(RoadSub.Asphalt, used); Assert.IsFalse(float.IsNaN(m.bounds.size.x));
                cm = MeshUtil.ToCollisionMesh(road, "roadCol", RoadSub.Asphalt, RoadSub.Shoulder, RoadSub.Verge, RoadSub.Concrete, RoadSub.Metal);
                Assert.AreEqual(1, cm.subMeshCount); Assert.Less(MeshUtil.Triangles(cm), road.TriangleCount, "markings are paint, not collision geometry");
                var tile = TerrainGeometry.BuildTile(model.Terrain, x0, z0, 200f, 40, org); t = MeshUtil.ToMesh(tile, "terrain", out _);
                Assert.AreEqual(tile.TriangleCount, MeshUtil.Triangles(t)); Assert.Greater(t.normals.Length, 0);
                slab = MeshUtil.ToCollisionMesh(TerrainGeometry.BuildCollision(model.Terrain, x0, z0, 200f, LodPolicy.CollisionCells, org), "slab", TerrainSub.Ground);
                Assert.Greater(MeshUtil.Triangles(slab), 0);
                var mats = new Material[RoadSub.Count]; Assert.AreEqual(used.Length, MeshUtil.Pick(mats, used).Length);
            }
            finally { foreach (var o in new Object[] { m, cm, t, slab }) if (o != null) Object.DestroyImmediate(o); }
        }

        [Test] public void AnUrbanRoadWithKerbsAndAPlanterMedianConvertsToUnityMeshesWithItsExtraSlots()
        {
            var spec = new RouteSpec
            {
                schemaVersion = 1, routeId = "e1-test", name = "E1", seed = 5,
                meta = new RouteMeta { country = "NG", from = "A", to = "B", status = "prototype", worldMapRouteId = "x", realRoadKm = 1f, gameLengthKm = 0.6f, gameCoverage = "test only", elevationSource = "design" },
                terrain = new TerrainSpec { baseElevation = 10f, hillAmplitude = 0f, detailAmplitude = 0f },
                profiles = new[] { RoadClasses.Make(RoadClasses.Arterial, "art") },
                controlPoints = new[]
                {
                    new ControlPoint { id = "a", name = "A", x = 0, z = 0, elevation = 10, zone = "urban", surface = "good", profile = "art" },
                    new ControlPoint { id = "b", name = "B", x = 600, z = 0, elevation = 10, zone = "urban", surface = "good", profile = "art" },
                },
                bridges = new BridgeSpec[0], junctions = new JunctionSpec[0], propRules = new PropRule[0], props = new PropPlacementSpec[0], traffic = new TrafficSpec(), waypoints = new WaypointSpec[0],
                symbols = new[] { new MarkingSymbolSpec { id = "z", kind = "zebra", s = 300f, side = "both" } }
            };
            var model = RouteModel.Build(spec);
            var road = RoadGeometry.BuildChunk(model.Main, 200f, -100f, 400f, 100f, new V3(200f, 0, -100f), (x, z) => model.Terrain.HeightAt(x, z));
            Assert.AreEqual(RoadSub.CountE1, road.Triangles.Length); Assert.IsTrue(road.Validate(out var err), err);
            Mesh m = null, cm = null;
            try
            {
                m = MeshUtil.ToMesh(road, "e1", out var used);
                foreach (int sub in new[] { RoadSub.Asphalt, RoadSub.Sidewalk, RoadSub.KerbPainted, RoadSub.Planter, RoadSub.Drain, RoadSub.MarkWhite }) Assert.Contains(sub, used);
                Assert.AreEqual(used.Length, m.subMeshCount);
                cm = MeshUtil.ToCollisionMesh(road, "e1col", RoadSub.Asphalt, RoadSub.Shoulder, RoadSub.Verge, RoadSub.Concrete, RoadSub.Metal, RoadSub.Kerb, RoadSub.KerbPainted, RoadSub.Sidewalk, RoadSub.Planter, RoadSub.Drain);
                int walk = road.Triangles[RoadSub.Sidewalk].Count / 3, kerb = road.Triangles[RoadSub.KerbPainted].Count / 3, planter = road.Triangles[RoadSub.Planter].Count / 3;
                Assert.Greater(walk, 0); Assert.GreaterOrEqual(MeshUtil.Triangles(cm), walk + kerb + planter, "the walkway, kerb and planter are solid");
                // a route without E1 elements still builds seven submeshes (so its mesh, and every hash of it, is what it was)
                var shipped = RouteModel.Build(LoadSpec()); var p = shipped.Main.Spline.PositionAt(5000f);
                float x0 = Mathf.Floor(p.X / 200f) * 200f, z0 = Mathf.Floor(p.Z / 200f) * 200f;
                var old = RoadGeometry.BuildChunk(shipped.Main, x0, z0, x0 + 200f, z0 + 200f, new V3(x0, 0, z0), (x, z) => shipped.Terrain.HeightAt(x, z));
                Assert.AreEqual(RoadSub.Count, old.Triangles.Length);
            }
            finally { foreach (var o in new Object[] { m, cm }) if (o != null) Object.DestroyImmediate(o); }
        }

        [Test] public void LargeMeshesSwitchToThirtyTwoBitIndices()
        {
            var mb = new MeshBuffers(1); for (int i = 0; i < 70000; i++) mb.Add(new V3(i, 0, 0), new V2(0, 0));
            mb.Tri(0, 0, 1, 2);
            var m = MeshUtil.ToMesh(mb, "big", out _);
            try { Assert.AreEqual(UnityEngine.Rendering.IndexFormat.UInt32, m.indexFormat); } finally { Object.DestroyImmediate(m); }
        }

        [Test] public void EveryCataloguedPropBuildsAMeshAtEveryLodWithinItsBudget()
        {
            foreach (var d in PropLibrary.All)
                for (int lod = 0; lod < d.lodTriangles.Length; lod++)
                {
                    var mb = PropLibrary.Geometry(d.id, lod); Assert.IsNotNull(mb, d.id);
                    var m = MeshUtil.ToMesh(mb, d.id, out var used);
                    try { Assert.LessOrEqual(MeshUtil.Triangles(m), d.lodTriangles[lod], d.id + " lod" + lod); Assert.LessOrEqual(used.Length, PropSub.Count); }
                    finally { Object.DestroyImmediate(m); }
                }
        }

        [Test] public void MaterialsBuildForEverySlotWithTexturesWhereIntended()
        {
            var w = WorldMaterials.Create(null);
            try
            {
                for (int i = 0; i < RoadSub.CountE1; i++) Assert.IsNotNull(w.Road[i], "road slot " + i);      // the original seven strips and the five E1 strips (kerb, painted kerb, walkway, planter, gutter)
                for (int i = 0; i < PropSub.Count; i++) Assert.IsNotNull(w.Prop[i], "prop slot " + i);
                Assert.IsNotNull(w.TerrainLush); Assert.IsNotNull(w.TerrainDry); Assert.AreEqual(2, w.WeatherSet.Length);
                Assert.IsNotNull(w.Road[RoadSub.Asphalt].GetTexture("_BaseMap")); Assert.IsNull(w.Road[RoadSub.MarkWhite].GetTexture("_BaseMap"));
                Assert.AreEqual(256, w.Road[RoadSub.Asphalt].GetTexture("_BaseMap").width);
            }
            finally { w.DestroyAll(); }
        }

        [Test] public void ProceduralTexturesTileSeamlesslyAndStayInsideTheMemoryBudget()
        {
            var t = ProcTex.Grain(64, new Color(0.1f, 0.1f, 0.1f), new Color(0.3f, 0.3f, 0.3f), 3, 5, 0f, keepReadable: true);   // no speckle: pure periodic noise
            var lean = ProcTex.Grain(64, new Color(0.1f, 0.1f, 0.1f), new Color(0.3f, 0.3f, 0.3f), 3, 5, 0f);                       // the form the game uses
            try
            {
                var px = t.GetPixels32(); float seam = 0f, interior = 0f;
                for (int y = 0; y < 64; y++) { seam += Mathf.Abs(px[y * 64].r - px[y * 64 + 63].r); interior += Mathf.Abs(px[y * 64 + 31].r - px[y * 64 + 32].r); }
                Assert.LessOrEqual(seam, interior * 2f + 64f, "left and right edges must continue into each other");
                Assert.AreEqual(TextureWrapMode.Repeat, t.wrapMode);
                Assert.IsTrue(t.isReadable); Assert.IsFalse(lean.isReadable, "game textures drop their CPU copy after upload");
                long readable = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t), gpuOnly = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(lean);
                Assert.LessOrEqual(gpuOnly, readable, "dropping the CPU copy never costs memory");
                // The editor keeps its own CPU copy of every texture even after Apply(makeNoLongerReadable), so an absolute byte bound is only meaningful in a player build (PerfProbe reports it there).
            }
            finally { Object.DestroyImmediate(t); Object.DestroyImmediate(lean); }
        }

        [Test] public void TheGroundIsOneSeamlessSavannaTextureOver64Metres()
        {
            // the realistic ground (2026-11-16): seamless at its edges like the other procedural textures, and tiled once per 64 m on both terrain materials
            var t = ProcTex.Ground(64, new Color(0.44f, 0.38f, 0.21f), new Color(0.21f, 0.30f, 0.10f), new Color(0.44f, 0.29f, 0.18f), new Color(0.33f, 0.22f, 0.14f), 0.10f, 21, keepReadable: true);
            var w = WorldMaterials.Create(null);
            try
            {
                var px = t.GetPixels32(); float seam = 0f, interior = 0f;
                for (int y = 0; y < 64; y++) { seam += Mathf.Abs(px[y * 64].g - px[y * 64 + 63].g); interior += Mathf.Abs(px[y * 64 + 31].g - px[y * 64 + 32].g); }
                Assert.LessOrEqual(seam, interior * 2f + 64f * 8f, "left and right edges must continue into each other (per-pixel grain and pebbles aside)");
                foreach (var m in new[] { w.TerrainLush, w.TerrainDry })
                {
                    Assert.AreEqual(768, m.GetTexture("_BaseMap").width, m.name);
                    Assert.AreEqual(WorldMaterials.GroundTiling, m.GetTextureScale("_BaseMap").x, 1e-6f, m.name); Assert.AreEqual(0.25f, WorldMaterials.GroundTiling, 1e-6f);
                }
            }
            finally { Object.DestroyImmediate(t); w.DestroyAll(); }
        }

        [Test] public void ProductionPrefabsOverrideThePlaceholderForThatPropOnly()
        {
            PropLibrary.EnsureLoaded(); var stand = new GameObject("stand-in");
            try
            {
                Assert.IsNull(PropLibrary.ProductionPrefab("palm_tree"));
                PropLibrary.OverrideProduction("palm_tree", stand);
                Assert.AreSame(stand, PropLibrary.ProductionPrefab("palm_tree")); Assert.IsNull(PropLibrary.ProductionPrefab("bush"));
            }
            finally { PropLibrary.ClearOverrides(); Object.DestroyImmediate(stand); }
        }

        [Test] public void QualitySelectionHonoursTheUrlAndTheDevice()
        {
            Assert.AreEqual("low", RenderingRig.Select("http://x/index.html?quality=low", false, 16000, 8000).Name);
            Assert.AreEqual("high", RenderingRig.Select("http://x/index.html?smoke=drive&quality=HIGH#frag", true, 1000, 100).Name);
            Assert.AreEqual("low", RenderingRig.Select("http://x/index.html", true, 8000, 4000).Name);
            Assert.AreEqual("medium", RenderingRig.Select(null, false, 0, 0).Name);
            Assert.AreEqual("medium", RenderingRig.Select("http://x/?quality=ultra", false, 4000, 1000).Name);
        }

        [Test] public void TonemapChoiceDefaultsToNeutralAndHonoursTheUrl()
        {   // ACES crushed the dark range in this Gamma-space project, so Neutral is the default; aces / none exist for the CI tonemap study
            Assert.AreEqual("neutral", RenderingRig.TonemapChoice(null));
            Assert.AreEqual("neutral", RenderingRig.TonemapChoice("http://x/index.html"));
            Assert.AreEqual("aces", RenderingRig.TonemapChoice("http://x/index.html?smoke=drive&tonemap=ACES&quality=low"));
            Assert.AreEqual("none", RenderingRig.TonemapChoice("http://x/?tonemap=none#frag"));
            Assert.AreEqual("neutral", RenderingRig.TonemapChoice("http://x/?tonemap=filmic"));
        }

        [Test] public void ResourcesStayInsideTheDownloadBudget()
        {
            long total = 0;
            foreach (var f in Directory.GetFiles("Assets/_Project/Resources", "*", SearchOption.AllDirectories))
            {
                if (f.EndsWith(".meta")) continue; if (f.Replace('\\', '/').Contains("/Fonts/")) continue;
                long len = new FileInfo(f).Length; total += len;
                Assert.LessOrEqual(len, 1_500_000, f + " is " + len / 1024 + " KB (limit 1.5 MB per file)");
            }
            Assert.LessOrEqual(total, 6_000_000, "Resources total " + total / 1024 + " KB (limit 6 MB, excluding fonts)");
        }

        [Test] public void StreamerFallsBackToTheLegacyPathWithoutRouteData()
        {
            var go = new GameObject("streamer"); var s = go.AddComponent<ChunkStreamer>();
            try { Assert.IsFalse(s.UsesRouteModel); s.route = ScriptableObject.CreateInstance<RouteDefinition>(); Assert.IsFalse(s.UsesRouteModel); Assert.AreEqual(0, s.PropCount); }
            finally { if (s.route != null) Object.DestroyImmediate(s.route); Object.DestroyImmediate(go); }
        }
    }
}
