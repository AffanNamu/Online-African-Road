using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ARO.NetCore;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.Vehicles
{
    /// <summary>
    /// Builds a vehicle from its file (Resources/Vehicles/{id}.bytes, made by tools/blender/vehicle_kit from any 3D model; docs/VEHICLE_KIT.md): the meshes with their levels of detail, wheels that roll
    /// and steer, the steering wheel with the driver's hands on it, lamps, the instrument face, the camera places and a <see cref="VehicleRig"/>. The rest of the game sees an ordinary production model.
    /// Meshes are made once per vehicle and shared by every copy of it.
    /// </summary>
    public static partial class VehicleModelFactory
    {
        [StructLayout(LayoutKind.Sequential)] struct Vertex { public Vector3 pos; public sbyte nx, ny, nz, nw; public Color32 col, par; }

        sealed class Built { public VehicleAsset Asset; public readonly Dictionary<VehicleAsset.MeshData, Mesh> Meshes = new Dictionary<VehicleAsset.MeshData, Mesh>(); public Texture2D Dash, Skin, Display; public bool Digital; }
        static readonly Dictionary<string, Built> _built = new Dictionary<string, Built>();
        static Material _body, _glass, _dash, _screen; static bool _looked;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Paint2 = Shader.PropertyToID("_Paint2"), Accent = Shader.PropertyToID("_Accent"), Lamp = Shader.PropertyToID("_Lamp"), SkinMap = Shader.PropertyToID("_Skin"), SkinOn = Shader.PropertyToID("_SkinOn"), BaseMap = Shader.PropertyToID("_BaseMap");

        /// <summary>The screen height share at which each level of detail gives way to the next (the last value: where the vehicle is no longer drawn).</summary>
        static readonly float[] LodHeights = { 0.26f, 0.10f, 0.035f, 0.004f };

        static Built Load(string id)
        {
            if (_built.TryGetValue(id, out var b)) return b;
            var file = Resources.Load<TextAsset>("Vehicles/" + id);
            if (file != null)
            {
                try
                {
                    b = new Built { Asset = VehicleAsset.Parse(file.bytes) };
                    if (b.Asset.Images.TryGetValue("dash", out var png) || (b.Digital = b.Asset.Images.TryGetValue("dash50", out png))) { b.Dash = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = id + "_dash", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }; if (!b.Dash.LoadImage(png, true)) b.Dash = null; }
                    b.Skin = SkinOf(b.Asset);
                    if (b.Asset.Images.TryGetValue("display", out var rest)) { b.Display = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = id + "_display", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }; if (!b.Display.LoadImage(rest, true)) b.Display = null; }
                    Debug.Log($"[Vehicles] {id} read from its vehicle file: {b.Asset.Meshes.Count} meshes, triangles {b.Asset.TrianglesAt(0)}/{b.Asset.TrianglesAt(1)}/{b.Asset.TrianglesAt(2)}/{b.Asset.TrianglesAt(3)}, {file.bytes.Length / 1024} KB");
                }
                catch (FormatException e) { Debug.LogError($"[Vehicles] {id}: {e.Message}"); b = null; }
                Resources.UnloadAsset(file);
            }
            _built[id] = b; return b;
        }

        public static bool Exists(string id) => Load(id) != null;

        static bool Look()
        {
            if (!_looked)
            {
                _looked = true; _body = Resources.Load<Material>("VehicleLook/ARO_Vehicle"); _glass = Resources.Load<Material>("VehicleLook/ARO_VehicleGlass"); _dash = Resources.Load<Material>("VehicleLook/ARO_VehicleDash"); _screen = Resources.Load<Material>("VehicleLook/ARO_VehicleScreen");
                foreach (var m in new[] { _body, _glass, _dash, _screen }) if (m == null || m.shader == null || !m.shader.isSupported) { Debug.LogError("[Vehicles] a vehicle material is missing or its shader does not run here: vehicle files are not used"); _body = null; break; }
            }
            return _body != null;
        }

        /// <summary>The bodywork and glass materials, shared with the traffic; null when the vehicle shaders do not run here.</summary>
        public static Material BodyMaterial => Look() ? _body : null;
        public static Material GlassMaterial => Look() ? _glass : null;

        static Mesh MeshOf(Built b, VehicleAsset.MeshData d)
        {
            if (b.Meshes.TryGetValue(d, out var m)) return m;
            m = new Mesh { name = $"{b.Asset.Id}_{d.Node}_{d.Lod}" }; int n = d.VertexCount; m.indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;      // a finely modelled body has more points than 16 bits can number
            var tris = new int[d.Tris.Length]; for (int i = 0; i < tris.Length; i += 3) { tris[i] = d.Tris[i]; tris[i + 1] = d.Tris[i + 2]; tris[i + 2] = d.Tris[i + 1]; }       // the file winds its faces the modelling way, the engine the other way
            if (d.Bone == null && (d.Uv == null || d.Role != VehicleMeshRole.Screen && d.Role != VehicleMeshRole.Display))
            {
                var v = new NativeArray<Vertex>(n, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                for (int i = 0; i < n; i++) v[i] = new Vertex { pos = new Vector3(d.Pos[i * 3], d.Pos[i * 3 + 1], d.Pos[i * 3 + 2]), nx = d.Nrm[i * 3], ny = d.Nrm[i * 3 + 1], nz = d.Nrm[i * 3 + 2], col = C(d.Col, i), par = C(d.Par, i) };
                m.SetVertexBufferParams(n, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
                    new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4));
                m.SetVertexBufferData(v, 0, 0, n); v.Dispose();
            }
            else
            {
                var p = new Vector3[n]; var nr = new Vector3[n]; var c = new Color32[n]; for (int i = 0; i < n; i++) { p[i] = new Vector3(d.Pos[i * 3], d.Pos[i * 3 + 1], d.Pos[i * 3 + 2]); nr[i] = new Vector3(d.Nrm[i * 3], d.Nrm[i * 3 + 1], d.Nrm[i * 3 + 2]) / 127f; c[i] = C(d.Col, i); }
                m.vertices = p; m.normals = nr; m.colors32 = c;
                if (d.Uv != null) { var uv = new Vector2[n]; for (int i = 0; i < n; i++) uv[i] = new Vector2(d.Uv[i * 2], d.Uv[i * 2 + 1]); m.uv = uv; }
                else { var par = new List<Vector4>(n); for (int i = 0; i < n; i++) par.Add(new Vector4(d.Par[i * 4], d.Par[i * 4 + 1], d.Par[i * 4 + 2], d.Par[i * 4 + 3]) / 255f); m.SetUVs(0, par); }
                if (d.Bone != null)
                {
                    var w = new BoneWeight[n];
                    for (int i = 0; i < n; i++) w[i] = new BoneWeight { boneIndex0 = d.Bone[i * 4], boneIndex1 = d.Bone[i * 4 + 1], boneIndex2 = d.Bone[i * 4 + 2], boneIndex3 = d.Bone[i * 4 + 3], weight0 = d.Weight[i * 4] / 255f, weight1 = d.Weight[i * 4 + 1] / 255f, weight2 = d.Weight[i * 4 + 2] / 255f, weight3 = d.Weight[i * 4 + 3] / 255f };
                    m.boneWeights = w; var bind = new Matrix4x4[b.Asset.Bones.Count]; for (int i = 0; i < bind.Length; i++) { var j = b.Asset.Bones[i]; bind[i] = Matrix4x4.Translate(new Vector3(-j.X, -j.Y, -j.Z)); }
                    m.bindposes = bind;
                }
            }
            if (d.Role != VehicleMeshRole.Screen && d.Role != VehicleMeshRole.Display) SkinPlaces(m, n, new[] { new List<VehicleAsset.MeshData> { d } });
            m.SetIndices(tris, MeshTopology.Triangles, 0, true); m.RecalculateBounds();
            if (d.Bone == null) m.UploadMeshData(true);
            b.Meshes[d] = m; return m;
        }

        static readonly Built _own = new Built { Asset = new VehicleAsset { Id = "style" } }; static readonly Dictionary<string, Mesh> _styled = new Dictionary<string, Mesh>();
        /// <summary>The mesh of one wheel in a player's style (VehicleDresser): a design of the shop, or the factory wheel, plain or ready to take a colour. Null when the vehicle has no such wheel.</summary>
        internal static Mesh WheelMesh(string id, int wheel, int lod, string design, bool coloured)
        {
            var b = Load(id); if (b == null || wheel < 0 || wheel >= b.Asset.Wheels.Count) return null; var w = b.Asset.Wheels[wheel]; float outward = w.X < 0f ? -1f : 1f; Mesh m;
            if (design != "") { string k = FormattableString.Invariant($"{design} {w.Radius:0.000} {w.Width:0.000} {outward} {lod == 0}"); if (!_styled.TryGetValue(k, out m) || m == null) _styled[k] = m = MeshOf(_own, WheelBuilder.Build(design, w.Radius, w.Width, outward, lod == 0)); return m; }
            foreach (var d in b.Asset.Meshes) if (d.Lod == lod && d.Node == "wheel_" + wheel)
            {
                if (!coloured) return MeshOf(b, d); string k = id + " " + wheel + " " + lod; if (!_styled.TryGetValue(k, out m) || m == null) _styled[k] = m = MeshOf(_own, WheelBuilder.Colourable(d, outward)); return m;
            }
            return null;
        }

        /// <summary>The picture of a model that brought its looks as pictures (ARO 3D Studio, scanners), or null: most vehicles keep their colours in their corners.</summary>
        internal static Texture2D SkinOf(VehicleAsset a)
        {
            if (!a.Images.TryGetValue("skin", out var file)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = a.Id + "_skin", wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 }; return t.LoadImage(file, true) ? t : null;
        }
        internal static void Dress(Material m, Texture2D skin) { if (skin == null) return; m.SetTexture(SkinMap, skin); m.SetFloat(SkinOn, 1f); }

        /// <summary>Where each corner lies on that picture (the second set of places; -1 where the corner keeps its own colour). Does nothing when no part has any.</summary>
        internal static void SkinPlaces(Mesh m, int vertices, List<VehicleAsset.MeshData>[] lists)
        {
            bool any = false; foreach (var l in lists) foreach (var d in l) any |= d.Uv != null; if (!any) return;
            var uv = new Vector2[vertices]; int at = 0; foreach (var l in lists) foreach (var d in l) for (int i = 0; i < d.VertexCount; i++, at++) uv[at] = d.Uv != null ? new Vector2(d.Uv[i * 2], d.Uv[i * 2 + 1]) : new Vector2(-1f, -1f);
            m.SetUVs(1, uv);
        }
        static Color32 C(byte[] a, int i) => new Color32(a[i * 4], a[i * 4 + 1], a[i * 4 + 2], a[i * 4 + 3]);

        static Transform Child(Transform parent, string name, Vector3 pos, Quaternion rot) { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = pos; t.localRotation = rot; return t; }
        static Vector3 V(VehicleAsset.Point p) => new Vector3(p.X, p.Y, p.Z);
        static Transform Anchor(Transform root, VehicleAsset a, string point, string name) { var p = a.Find(point); return p == null ? null : Child(root, name, V(p), Quaternion.Euler(p.Pitch, p.Yaw, 0f)); }
        static Color Paint(VehicleAsset a, string point, Color fallback) { var p = a.Find(point); return p == null ? fallback : new Color(p.X, p.Y, p.Z, 1f); }

        /// <summary>The vehicle at a place, standing with its wheels on `pos`, or null when there is no vehicle file for this definition (or it cannot be drawn here).</summary>
        public static VehicleRig Create(VehicleDefinition def, Vector3 pos, Quaternion rot)
        {
            var b = Load(def.id); if (b == null || !Look()) return null;
            var a = b.Asset; if (a.Wheels.Count < 4 || a.Wheels.Count % 2 != 0) { Debug.LogError($"[Vehicles] {def.id}: {a.Wheels.Count} wheels cannot be driven"); return null; }
            var spec = VehicleCatalog.Find(def.id) ?? new VehicleSpec { MassKg = def.stats.massKg };
            var go = new GameObject(def.displayName); go.transform.SetPositionAndRotation(pos, rot); var root = go.transform; var rig = go.AddComponent<VehicleRig>();
            var paint = new Material(_body) { name = a.Id + "_paint" }; paint.SetColor(BaseColor, Paint(a, "paint1", Color.white)); paint.SetColor(Paint2, Paint(a, "paint2", Color.black)); paint.SetColor(Accent, Paint(a, "accent", Color.grey)); Dress(paint, b.Skin);
            var lamp = new Material(paint) { name = a.Id + "_lamp" }; lamp.SetFloat(Lamp, 1f);
            var inner = new Material(paint) { name = a.Id + "_inner" };                              // the driver, the steering wheel and the road wheels: the dents of a crash belong to the bodywork and its lamps alone (VehicleDamageLook)
            var anim = go.AddComponent<VehicleAnimator>();

            // ---- the pieces, by node; a node has one mesh per level of detail
            var nodes = new Dictionary<string, List<VehicleAsset.MeshData>>(); foreach (var m in a.Meshes) { if (!nodes.TryGetValue(m.Node, out var l)) nodes[m.Node] = l = new List<VehicleAsset.MeshData>(); l.Add(m); }
            var lods = new List<Renderer>[LodHeights.Length]; for (int i = 0; i < lods.Length; i++) lods[i] = new List<Renderer>();
            var head = new List<Renderer>(); var brake = new List<Renderer>(); var rev = new List<Renderer>(); var left = new List<Renderer>(); var right = new List<Renderer>(); var bodies = new List<Renderer>(); var heads = new List<Renderer>(); var panes = new List<Renderer>();
            var wheelHolder = new Transform[a.Wheels.Count]; var hubs = new Transform[a.Wheels.Count]; Transform steering = null, selector = null; Vector3 steerAxis = Vector3.back; Material dash = null; Transform[] bones = null; Transform driverRoot = null;
            foreach (var kv in nodes)
            {
                var list = kv.Value; list.Sort((x, y) => x.Lod.CompareTo(y.Lod)); var first = list[0]; var holder = Child(root, kv.Key, new Vector3(first.Px, first.Py, first.Pz), Quaternion.identity);
                if (first.Role == VehicleMeshRole.Wheel && kv.Key.StartsWith("wheel_") && int.TryParse(kv.Key.Substring(6), out int wi) && wi < wheelHolder.Length) wheelHolder[wi] = holder;
                if (first.Role == VehicleMeshRole.Hub && kv.Key.StartsWith("hub_") && int.TryParse(kv.Key.Substring(4), out int hi) && hi < hubs.Length) hubs[hi] = holder;
                if (first.Role == VehicleMeshRole.Selector) selector = holder;
                if (first.Role == VehicleMeshRole.Steering) { steering = holder; steerAxis = new Vector3(first.Ax, first.Ay, first.Az).normalized; }
                var made = new Renderer[list.Count];
                for (int i = 0; i < list.Count; i++)
                {
                    var d = list[i]; var mesh = MeshOf(b, d); Renderer r;
                    if (d.Bone != null)
                    {
                        if (bones == null) { driverRoot = holder; bones = new Transform[a.Bones.Count]; for (int k = 0; k < bones.Length; k++) bones[k] = Child(holder, a.Bones[k].Name, new Vector3(a.Bones[k].X, a.Bones[k].Y, a.Bones[k].Z), Quaternion.identity); }
                        var s = holder.gameObject.AddComponent<SkinnedMeshRenderer>(); s.sharedMesh = mesh; s.bones = bones; s.rootBone = driverRoot; s.quality = SkinQuality.Bone4; s.updateWhenOffscreen = false; var bb = mesh.bounds; bb.Expand(0.5f); s.localBounds = bb; r = s;
                    }
                    else
                    {
                        var t = i == 0 ? holder : Child(holder, "lod" + d.Lod, Vector3.zero, Quaternion.identity);
                        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; r = t.gameObject.AddComponent<MeshRenderer>();
                    }
                    bool glass = d.Role == VehicleMeshRole.Glass, screen = d.Role == VehicleMeshRole.Screen, display = d.Role == VehicleMeshRole.Display, isLamp = d.Role == VehicleMeshRole.Head || d.Role == VehicleMeshRole.Brake || d.Role == VehicleMeshRole.Reverse || d.Role == VehicleMeshRole.Left || d.Role == VehicleMeshRole.Right;
                    if (screen) { dash = new Material(_dash) { name = a.Id + "_dash" }; if (b.Dash != null) dash.SetTexture(BaseMap, b.Dash); if (b.Digital) { dash.SetFloat("_Style", 1f); var glow = Paint(a, "glow", new Color(0.25f, 0.78f, 0.95f)); dash.SetColor("_Needle", glow); anim.Glow = glow; } }
                    if (display) { r.sharedMaterial = new Material(_screen) { name = a.Id + "_display" }; rig.screen = go.AddComponent<VehicleScreen>(); rig.screen.Bind(r, b.Display); }
                    else r.sharedMaterial = glass ? _glass : screen ? dash : isLamp ? lamp : d.Role == VehicleMeshRole.Body ? paint : inner;
                    r.shadowCastingMode = d.Role == VehicleMeshRole.Body || d.Role == VehicleMeshRole.Wheel ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = !glass && !screen && !display;
                    r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; made[i] = r;
                    switch (d.Role)
                    {
                        case VehicleMeshRole.Glass: panes.Add(r); break;
                        case VehicleMeshRole.Body: bodies.Add(r); break;
                        case VehicleMeshRole.Head: head.Add(r); break;
                        case VehicleMeshRole.Brake: brake.Add(r); break;
                        case VehicleMeshRole.Reverse: rev.Add(r); break;
                        case VehicleMeshRole.Left: left.Add(r); break;
                        case VehicleMeshRole.Right: right.Add(r); break;
                        case VehicleMeshRole.DriverHead: heads.Add(r); break;
                    }
                }
                int until = first.Role == VehicleMeshRole.Hub || first.Role == VehicleMeshRole.Screen || first.Role == VehicleMeshRole.Display || first.Role == VehicleMeshRole.Steering || first.Role == VehicleMeshRole.Selector ? 1 : first.Role == VehicleMeshRole.Driver || first.Role == VehicleMeshRole.DriverHead ? 2 : LodHeights.Length;
                for (int l = 0; l < until; l++) { int best = 0; for (int i = 0; i < list.Count; i++) if (list[i].Lod <= l) best = i; lods[l].Add(made[best]); }
            }
            var group = go.AddComponent<LODGroup>(); var levels = new LOD[lods.Length]; for (int i = 0; i < lods.Length; i++) levels[i] = new LOD(LodHeights[i], lods[i].ToArray()); group.SetLODs(levels); group.fadeMode = LODFadeMode.None; group.RecalculateBounds();

            // ---- wheels: front to back in pairs, left first (the order of the file)
            rig.centerOfMass = Child(root, "CoM", new Vector3(0f, spec.Existing ? 0.625f : spec.CentreOfMassY, 0f), Quaternion.identity);
            var axles = new List<WheelAxle>(); float corner = spec.MassKg / a.Wheels.Count; int behind = 0; foreach (var w in a.Wheels) if (w.Z < 0f) behind++;
            for (int i = 0; i + 1 < a.Wheels.Count; i += 2)
            {
                int li = a.Wheels[i].X < a.Wheels[i + 1].X ? i : i + 1, ri = li == i ? i + 1 : i;
                axles.Add(new WheelAxle { steer = a.Wheels[i].Steer, drive = a.Wheels[i].Drive, left = Collider(root, a.Wheels[li], spec, corner, behind), right = Collider(root, a.Wheels[ri], spec, corner, behind), leftVisual = wheelHolder[li], rightVisual = wheelHolder[ri] });
                anim.AddAxle(axles[axles.Count - 1], hubs[li], hubs[ri]);
            }
            rig.axles = axles.ToArray();

            // ---- what the vehicle hits things with: a low box as long as the vehicle and a shorter one for the roof; both clear of the road, which is the wheels' business
            var lo = a.Find("box_min"); var up = a.Find("box_max");
            if (HitBoxes(go, a, a.Points.Count).Count > 0) { }                                          // a head has boxes of its own: a body reaches over its low frame
            else if (lo != null && up != null)
            {
                float h = up.Y, floor = Mathf.Max(lo.Y, a.Wheels[0].Radius * 0.85f), waist = Mathf.Lerp(floor, h, 0.55f), len = up.Z - lo.Z, wide = Mathf.Min(up.X - lo.X, 2.6f);
                Box(go, new Vector3(0f, (floor + waist) / 2f, (lo.Z + up.Z) / 2f), new Vector3(wide * 0.92f, waist - floor, len * 0.97f));
                bool car = def.category == VehicleCategory.Car; Box(go, new Vector3(0f, (waist + h) / 2f, (lo.Z + up.Z) / 2f - (car ? len * 0.04f : 0f)), new Vector3(wide * (car ? 0.68f : 0.90f), h - waist, len * (car ? 0.44f : 0.95f)));
            }

            // ---- lamps
            var spots = new List<Light>();
            foreach (var n in new[] { "head_left", "head_right" })
            {
                var p = a.Find(n); if (p == null) continue; var t = Child(root, n, V(p), Quaternion.Euler(HeadlightSpec.PitchDownDeg, 0f, 0f)); var l = t.gameObject.AddComponent<Light>();
                l.type = LightType.Spot; l.spotAngle = HeadlightSpec.OuterAngleDeg; l.innerSpotAngle = HeadlightSpec.InnerAngleDeg; l.range = HeadlightSpec.Range; l.intensity = HeadlightSpec.Intensity; l.shadows = LightShadows.None; l.enabled = false; spots.Add(l);
            }
            rig.headlightLights = spots.ToArray(); rig.headlightEmitters = head.ToArray(); rig.brakeEmitters = brake.ToArray(); rig.reverseEmitters = rev.ToArray(); rig.indicatorLeftEmitters = left.ToArray(); rig.indicatorRightEmitters = right.ToArray(); rig.dirtyRenderers = bodies.ToArray();

            // ---- cameras and the driver
            rig.cockpitCameraAnchor = Anchor(root, a, "cockpit", "CockpitCamera"); rig.bumperCameraAnchor = Anchor(root, a, "bumper", "BumperCamera"); rig.hideInCockpit = heads.ToArray();
            if (bones != null && steering != null)
            {
                var dr = go.AddComponent<DriverRig>(); dr.cabinCameraAnchor = Anchor(root, a, "cabin", "CabinCamera"); dr.driverModel = driverRoot; dr.steeringWheel = steering; dr.proceduralHands = true; rig.driverRig = dr;
            }
            if (lo != null && up != null)
            {
                bool bonnet = def.category == VehicleCategory.Car; var from = new Vector3(lo.X, lo.Y, lo.Z); var to = new Vector3(up.X, up.Y, up.Z);
                var marks = go.AddComponent<VehicleDamageLook>(); marks.BindGlass(panes, _glass, PanePoints(a)); marks.Bind(new[] { paint, lamp }, from, to, new Vector3(0f, bonnet ? to.y * 0.62f : to.y * 0.40f, bonnet ? to.z - 0.75f : to.z + 0.02f));
            }
            anim.LightCabin(paint, inner); anim.Bind(steering, steerAxis, spec.SteerWheelDeg, bones, a.Bones, dash, spec.DialKmh, spec.DialRpm);
            var wrist = a.Find("reach_at"); var reach = a.Find("reach_turn"); if (selector != null && wrist != null && reach != null && bones != null) anim.BindSelector(selector, V(wrist), V(reach));
            rig.glow = LampGlow.Add(root, LampGlow.MeshOf(a)); rig.coupling = Anchor(root, a, "king", "CouplingPlate");
            return rig;
        }

        /// <summary>The points of the windows with the way each faces, by turns: where glass can crack.</summary>
        static Vector3[] PanePoints(VehicleAsset a)
        {
            var l = new List<Vector3>(); foreach (var d in a.Meshes) if (d.Role == VehicleMeshRole.Glass && d.Lod == 0) for (int i = 0; i < d.VertexCount; i++) { l.Add(new Vector3(d.Px + d.Pos[i * 3], d.Py + d.Pos[i * 3 + 1], d.Pz + d.Pos[i * 3 + 2])); l.Add(new Vector3(d.Nrm[i * 3], d.Nrm[i * 3 + 1], d.Nrm[i * 3 + 2]) / 127f); }
            return l.ToArray();
        }

        static void Box(GameObject go, Vector3 centre, Vector3 size) { var c = go.AddComponent<BoxCollider>(); c.center = centre; c.size = size; }

        static WheelCollider Collider(Transform root, VehicleAsset.Wheel w, VehicleSpec s, float corner, int behind)
        {
            if (s.Existing) return Unchanged(root, w, s, behind);
            var t = Child(root, "WheelCollider", new Vector3(w.X, w.Y + s.SuspensionTravelM * 0.5f, w.Z), Quaternion.identity); var c = t.gameObject.AddComponent<WheelCollider>();      // at rest the wheel hangs half its travel below: then the drawn wheel stands where it was modelled
            float k = corner * Mathf.Pow(2f * Mathf.PI * s.SuspensionHz, 2f);
            c.radius = w.Radius; c.suspensionDistance = s.SuspensionTravelM; c.mass = Mathf.Max(18f, corner * 0.05f); c.wheelDampingRate = 0.25f;
            c.suspensionSpring = new JointSpring { spring = k, damper = 2f * 0.42f * Mathf.Sqrt(k * corner), targetPosition = 0.5f };
            c.forceAppPointDistance = Mathf.Max(0f, s.CentreOfMassY - 0.12f);                         // the tyres push near the height of the mass, so the body leans a little and does not trip over its own wheels
            c.forwardFriction = new WheelFrictionCurve { extremumSlip = 0.4f, extremumValue = 1f, asymptoteSlip = 0.8f, asymptoteValue = 0.6f, stiffness = s.Grip };
            c.sidewaysFriction = new WheelFrictionCurve { extremumSlip = 0.25f, extremumValue = 1f, asymptoteSlip = 0.5f, asymptoteValue = 0.75f, stiffness = s.SideGrip };
            return c;
        }

        /// <summary>
        /// The three vehicles that existed before keep their driving: the springs, tyres, wheelbase and centre of mass TruckFactory gave the boxes (only the track is 7 cm narrower a side, where the drawn wheels stand). The boxes rode 0.125 m above the road,
        /// the models stand on it, so the heights are written 0.125 m higher. Where a model has two rear axles, they share the load and the spring of the one the box had.
        /// </summary>
        static WheelCollider Unchanged(Transform root, VehicleAsset.Wheel w, VehicleSpec s, int behind)
        {
            const float Travel = 0.35f; var t = Child(root, "WheelCollider", new Vector3(w.X, w.Y + Travel * 0.5f, w.Z), Quaternion.identity); var c = t.gameObject.AddComponent<WheelCollider>();
            float spring = 35000f * s.MassKg / 4200f * (w.Z < 0f && behind > 2 ? 2f / behind : 1f);
            c.radius = w.Radius; c.suspensionDistance = Travel; c.mass = 60f; c.suspensionSpring = new JointSpring { spring = spring, damper = spring * 0.12f, targetPosition = 0.5f };
            c.forwardFriction = new WheelFrictionCurve { extremumSlip = 0.4f, extremumValue = 1f, asymptoteSlip = 0.8f, asymptoteValue = 0.5f, stiffness = 1.6f };
            c.sidewaysFriction = new WheelFrictionCurve { extremumSlip = 0.25f, extremumValue = 1f, asymptoteSlip = 0.5f, asymptoteValue = 0.75f, stiffness = 1.8f };
            return c;
        }
    }
}
