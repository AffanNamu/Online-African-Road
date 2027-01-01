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
    /// The vehicles of the traffic, from the same models as the player's (Resources/Vehicles/{id}_traffic.bytes, the smaller copy vehicle_kit writes beside each vehicle file). Each level of detail is one
    /// mesh of up to four parts (bodywork, head lamps, tail lamps, glass), shared by every copy, and copies in the same paint share their material: a whole street of them stays a few draw calls each.
    /// Only the nearest level has wheels of its own, which roll.
    /// </summary>
    public static class TrafficModelFactory
    {
        [StructLayout(LayoutKind.Sequential)] struct Vertex { public Vector3 pos; public sbyte nx, ny, nz, nw; public Color32 col, par; }

        public sealed class Model
        {
            public string Id; public Vector3 Size, Centre;
            /// <summary>The middle of a recovery truck's deck, and how long a vehicle fits on it (0: no deck).</summary>
            public Vector3 Deck; public float DeckLength;
            /// <summary>Where a head and its body join: the coupling plate of the one, the pin of the other.</summary>
            public Vector3 King;
            internal Mesh HandBody; internal LampGlow.Lamp[] Lamps; internal Texture2D Skin; public Color Paint1, Paint2, Accent;
            public readonly Mesh[] Levels = new Mesh[3]; public readonly int[][] Parts = new int[3][];        // which materials the parts of a level use, in order: 0 bodywork, 1 head, 2 tail, 3 glass, 4 the driver (always last)
            public Mesh NearBody; public int[] NearParts;                                                        // the nearest level without wheels
            public Mesh MidBody; public int[] MidParts;                                                          // the second one without wheels: the nearest level of the lighter quality settings
            public readonly List<(Mesh near, Mesh mid, Vector3 at, float radius)> Wheels = new List<(Mesh, Mesh, Vector3, float)>();
            public int Triangles(int l) { var q = l == 0 ? NearBody : l == 1 ? MidBody : Levels[2]; long n = 0; if (q != null) for (int i = 0; i < q.subMeshCount; i++) n += q.GetIndexCount(i); return (int)(n / 3); }
        }

        /// <summary>A vehicle of the traffic in the scene. Its root stands on the road.</summary>
        public sealed class Body
        {
            public GameObject Go; public Model Model; public Transform[] Wheels; public Renderer[] Bodies; public int Lamps; float _turn;
            internal Renderer Hand; internal Material[] Seated; bool _stops; /// <summary>How the lamps burn: brake and tail, left, right; and the head lamps. TrafficGlow draws the light around them.</summary>
            internal Vector4 Burn;
            /// <summary>What the lamps show: the brake lights of this one vehicle, its indicators (`turn` -1 left, 1 right) and the shared head and tail lights.</summary>
            public void Lights(bool brake, int turn, bool blink, float head, float tail)
            {
                Burn = new Vector4(brake ? 1f : tail * 0.30f, turn < 0 && blink ? 0.95f : 0f, turn > 0 && blink ? 0.95f : 0f, head * 0.7f);
                if (brake == _stops) return; _stops = brake; var from = brake ? _tail : _stop; var to = brake ? LampOf(ref _stop, "ARO_TrafficBrakeLamps") : _tail; if (from == null || to == null) return; if (brake) to.SetColor(Emission, new Color(4f, 0f, 0f));
                foreach (var r in Tails) { if (r == null) continue; var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] == from) ms[i] = to; r.sharedMaterials = ms; } if (Seated != null) for (int i = 0; i < Seated.Length; i++) if (Seated[i] == from) Seated[i] = to;
            }
            /// <summary>The beacons on the roof of a service vehicle flash with its indicators, left and right by themselves; `brake` its brake lights, `head` its head lamps.</summary>
            public void Beacon(bool left, bool right, bool brake, float head) { Lights(brake, 0, false, head, head); Burn = new Vector4(brake ? 1f : head * 0.30f, left ? 1f : 0f, right ? 1f : 0f, head * 0.7f); }
            internal readonly List<Renderer> Tails = new List<Renderer>();
            /// <summary>The driver takes a hand off the wheel and holds it out of the window, or puts it back.</summary>
            public void Wave(bool on)
            {
                if (Hand == null || Hand.enabled == on) return; var ms = Bodies[0].sharedMaterials; Hand.enabled = on;
                if (on) { Seated = ms; Array.Resize(ref ms, ms.Length - 1); Bodies[0].sharedMaterials = ms; } else if (Seated != null) { Bodies[0].sharedMaterials = Seated; Seated = null; }
            }
            public void Roll(float metres)
            {
                if (Wheels.Length == 0 || Mathf.Abs(metres) > 5f) return;
                _turn += metres; for (int i = 0; i < Wheels.Length; i++) Wheels[i].localRotation = Quaternion.Euler(Mathf.Repeat(_turn / Model.Wheels[i].radius * Mathf.Rad2Deg, 360f), 0f, 0f);
            }
        }

        static readonly Dictionary<string, Model> _models = new Dictionary<string, Model>(); static readonly Dictionary<(string, Color32), Material> _paints = new Dictionary<(string, Color32), Material>();
        static Material _head, _tail, _stop;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Paint2 = Shader.PropertyToID("_Paint2"), Accent = Shader.PropertyToID("_Accent"), Lamp = Shader.PropertyToID("_Lamp"), Emission = Shader.PropertyToID("_EmissionColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Clear() { _models.Clear(); _paints.Clear(); _head = _tail = _stop = null; }

        /// <summary>Reads a model and makes its meshes, once. Null (said once in the log) when there is no such file or the vehicle shader does not run here: the caller then draws what it drew before.</summary>
        public static Model Load(string id)
        {
            if (_models.TryGetValue(id, out var m)) return m;
            if (VehicleModelFactory.BodyMaterial != null)
            {
                var file = VehicleFiles.Read(id + "_traffic");
                if (file != null)
                {
                    try
                    {
                        var a = VehicleAsset.Parse(file); var near = Quality >= 2 ? VehicleFiles.Read(id + "_near") : null; if (near != null) a.Add(VehicleAsset.Parse(near));
                        m = Make(a); Debug.Log($"[Traffic] model {id}: triangles {m.Triangles(0)}/{m.Triangles(1)}/{m.Triangles(2)}, {(file.Length + (near != null ? near.Length : 0)) / 1024} KB");
                    }
                    catch (FormatException e) { Debug.LogError($"[Traffic] model {id}: {e.Message}"); m = null; }
                }
                else Debug.LogWarning($"[Traffic] no model file for {id}");
            }
            _models[id] = m; return m;
        }

        /// <summary>The setting the models are read for (set before the first is read): only the highest one, 2, loads and keeps the finest level, which lies in a file of its own.</summary>
        public static int Quality = 2;

        static Model Make(VehicleAsset a)
        {
            bool light = true; foreach (var d in a.Meshes) light &= d.Lod != 0 || d.Node != "body";      // without its finest level
            Color P(string n) { var p = a.Find(n); return p == null ? Color.grey : new Color(p.X, p.Y, p.Z, 1f); }
            var lo = a.Find("box_min"); var hi = a.Find("box_max"); if (lo == null || hi == null) throw new FormatException("no size");
            var m = new Model { Id = a.Id, Size = new Vector3(hi.X - lo.X, hi.Y - lo.Y, hi.Z - lo.Z), Centre = new Vector3((lo.X + hi.X) / 2f, (lo.Y + hi.Y) / 2f, (lo.Z + hi.Z) / 2f), Paint1 = P("paint1"), Paint2 = P("paint2"), Accent = P("accent"), Skin = VehicleModelFactory.SkinOf(a), Lamps = LampGlow.LampsOf(a) };
            var king = a.Find("king"); if (king != null) m.King = new Vector3(king.X, king.Y, king.Z); var deck = a.Find("deck"); if (deck != null) { m.Deck = new Vector3(deck.X, deck.Y, deck.Z); m.DeckLength = 6.3f; }
            var nodes = new Dictionary<string, List<VehicleAsset.MeshData>>(); foreach (var d in a.Meshes) { if (!nodes.TryGetValue(d.Node, out var l)) nodes[d.Node] = l = new List<VehicleAsset.MeshData>(); l.Add(d); }
            VehicleAsset.MeshData At(string node, int lod) { VehicleAsset.MeshData best = null; if (nodes.TryGetValue(node, out var l)) foreach (var d in l) if (d.Lod <= lod && (best == null || d.Lod > best.Lod)) best = d; return best; }
            for (int l = 0; l < 3; l++)
            {
                var parts = new List<VehicleAsset.MeshData>[] { new List<VehicleAsset.MeshData>(), new List<VehicleAsset.MeshData>(), new List<VehicleAsset.MeshData>(), new List<VehicleAsset.MeshData>(), new List<VehicleAsset.MeshData>() };
                void Add(int k, string node) { var d = At(node, l); if (d != null) parts[k].Add(d); }
                Add(0, "body"); Add(1, "head"); Add(2, "brake"); if (l < 2) Add(3, "glass"); if (l < 2 || At("driver", 2)?.Lod == 2) Add(4, "driver");      // behind glass and far away nobody sees the driver
                if (l == 0) { if (!light) m.NearBody = Join(a.Id + "_near", parts, Vector3.zero, out m.NearParts); continue; } if (l == 1) m.MidBody = Join(a.Id + "_mid", parts, Vector3.zero, out m.MidParts);
                for (int i = 0; i < a.Wheels.Count; i++) Add(0, "wheel_" + i);
                if (l == 1 && light) continue; if (l == 2) for (int k = 1; k < 3; k++) { parts[0].AddRange(parts[k]); parts[k].Clear(); }      // far away everything is one piece and costs one drawing (a rider or keke driver one more, since a parked one has nobody); its light comes from TrafficGlow
                m.Levels[l] = Join(a.Id + "_" + l, parts, Vector3.zero, out m.Parts[l]);
            }
            if (Quality > 0 && nodes.TryGetValue("driver_hand", out var dh)) m.HandBody = Join(a.Id + "_hand", new[] { dh }, Vector3.zero, out _);
            for (int i = 0; i < a.Wheels.Count; i++)
            {
                Mesh W(int lod) { var d = At("wheel_" + i, lod); return Join($"{a.Id}_wheel_{i}_{lod}", new[] { new List<VehicleAsset.MeshData> { d } }, new Vector3(d.Px, d.Py, d.Pz), out _); }
                var w0 = At("wheel_" + i, 0) ?? At("wheel_" + i, 1); m.Wheels.Add((light ? null : W(0), W(1), new Vector3(w0.Px, w0.Py, w0.Pz), Mathf.Max(0.1f, a.Wheels[i].Radius)));
            }
            return m;
        }

        /// <summary>One mesh out of several, a part for each list that holds anything; `from` is the point that becomes its middle.</summary>
        static Mesh Join(string name, List<VehicleAsset.MeshData>[] lists, Vector3 from, out int[] used)
        {
            int nv = 0, ni = 0, np = 0; foreach (var l in lists) { if (l.Count > 0) np++; foreach (var d in l) { nv += d.VertexCount; ni += d.Tris.Length; } }
            var v = new NativeArray<Vertex>(nv, Allocator.Temp, NativeArrayOptions.UninitializedMemory); var idx = new int[ni]; var subs = new List<SubMeshDescriptor>(np); var parts = new List<int>(np); int bv = 0, bi = 0;
            for (int k = 0; k < lists.Length; k++)
            {
                if (lists[k].Count == 0) continue; int start = bi;
                foreach (var d in lists[k])
                {
                    var off = new Vector3(d.Px, d.Py, d.Pz) - from;
                    for (int i = 0; i < d.VertexCount; i++) v[bv + i] = new Vertex { pos = new Vector3(d.Pos[i * 3], d.Pos[i * 3 + 1], d.Pos[i * 3 + 2]) + off, nx = d.Nrm[i * 3], ny = d.Nrm[i * 3 + 1], nz = d.Nrm[i * 3 + 2], col = C(d.Col, i), par = C(d.Par, i) };
                    for (int i = 0; i < d.Tris.Length; i += 3) { idx[bi++] = bv + d.Tris[i]; idx[bi++] = bv + d.Tris[i + 2]; idx[bi++] = bv + d.Tris[i + 1]; }      // the engine winds its faces the other way
                    bv += d.VertexCount;
                }
                subs.Add(new SubMeshDescriptor(start, bi - start)); parts.Add(k);
            }
            var m = new Mesh { name = name };
            m.SetVertexBufferParams(nv, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4));
            m.SetVertexBufferData(v, 0, 0, nv); v.Dispose();
            if (nv > 65535) { m.SetIndexBufferParams(ni, IndexFormat.UInt32); m.SetIndexBufferData(idx, 0, 0, ni); }
            else { var s = new ushort[ni]; for (int i = 0; i < ni; i++) s[i] = (ushort)idx[i]; m.SetIndexBufferParams(ni, IndexFormat.UInt16); m.SetIndexBufferData(s, 0, 0, ni); }
            m.subMeshCount = subs.Count; for (int i = 0; i < subs.Count; i++) m.SetSubMesh(i, subs[i]);
            VehicleModelFactory.SkinPlaces(m, nv, lists);
            m.RecalculateBounds(); m.UploadMeshData(true); used = parts.ToArray(); return m;
        }
        static Color32 C(byte[] a, int i) => new Color32(a[i * 4], a[i * 4 + 1], a[i * 4 + 2], a[i * 4 + 3]);

        static Material PaintOf(Model m, Color c)
        {
            var key = (m.Id, (Color32)c); if (_paints.TryGetValue(key, out var p) && p != null) return p;
            p = new Material(VehicleModelFactory.BodyMaterial) { name = m.Id + "_traffic" }; p.SetColor(BaseColor, c); p.SetColor(Paint2, m.Paint2); p.SetColor(Accent, m.Accent); VehicleModelFactory.Dress(p, m.Skin); _paints[key] = p; return p;
        }

        static Material LampOf(ref Material m, string name) { if (m == null) { m = new Material(VehicleModelFactory.BodyMaterial) { name = name }; m.SetFloat(Lamp, 1f); } return m; }

        /// <summary>The light of every head and tail lamp in the traffic (they share two materials).</summary>
        public static void SetLamps(Color head, Color tail) { if (_head != null) _head.SetColor(Emission, head); if (_tail != null) _tail.SetColor(Emission, tail); }

        static Renderer Draw(Transform parent, string name, Vector3 at, Mesh mesh, int[] parts, Material paint, bool shadow, bool empty = false)
        {
            if (empty && parts[parts.Length - 1] == 4) Array.Resize(ref parts, parts.Length - 1);      // a part without a material is not drawn: nobody at the wheel
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = at; g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); var ms = new Material[parts.Length];
            for (int i = 0; i < ms.Length; i++) ms[i] = parts[i] == 0 || parts[i] == 4 ? paint : parts[i] == 1 ? LampOf(ref _head, "ARO_TrafficHeadLamps") : parts[i] == 2 ? LampOf(ref _tail, "ARO_TrafficTailLamps") : VehicleModelFactory.GlassMaterial;
            r.sharedMaterials = ms; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = true; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return r;
        }

        /// <summary>`quality` 0 low, 1 medium, 2 high: the lighter settings start at the second level of detail and change to the last one sooner. `empty` leaves the driver out: a parked car, and on the low setting only the one right beside the player is drawn fine (a depot holds fourteen of them).</summary>
        public static Body Create(Model m, Color? paint, int quality, Transform parent, bool empty = false)
        {
            var go = new GameObject("Traffic_" + m.Id); go.transform.SetParent(parent, false); var mat = PaintOf(m, paint ?? m.Paint1); bool fine = quality >= 2 && m.NearBody != null; var wheels = new Transform[m.Wheels.Count]; bool hand = m.HandBody != null && !empty; var near = new Renderer[1 + wheels.Length + (hand ? 1 : 0)];
            near[0] = Draw(go.transform, "near", Vector3.zero, fine ? m.NearBody : m.MidBody, fine ? m.NearParts : m.MidParts, mat, true, empty); var one = new[] { 0 };
            for (int i = 0; i < wheels.Length; i++) { near[i + 1] = Draw(go.transform, "wheel", m.Wheels[i].at, fine ? m.Wheels[i].near : m.Wheels[i].mid, one, mat, false); wheels[i] = near[i + 1].transform; }
            if (hand) { near[near.Length - 1] = Draw(go.transform, "hand", Vector3.zero, m.HandBody, one, mat, false); near[near.Length - 1].enabled = false; }
            var far = Draw(go.transform, "far", Vector3.zero, m.Levels[2], m.Parts[2], mat, quality > 0, empty); LOD[] levels;
            if (fine) { var mid = Draw(go.transform, "mid", Vector3.zero, m.Levels[1], m.Parts[1], mat, true, empty); levels = new[] { new LOD(0.20f, near), new LOD(0.07f, new[] { mid }), new LOD(0.005f, new[] { far }) }; }
            else levels = new[] { new LOD(quality == 0 ? empty ? 0.45f : 0.12f : 0.08f, near), new LOD(0.006f, new[] { far }) };
            var g = go.AddComponent<LODGroup>(); g.SetLODs(levels); g.fadeMode = LODFadeMode.None; g.RecalculateBounds();
            var b = new Body { Go = go, Model = m, Wheels = wheels, Bodies = near, Lamps = 4, Hand = hand ? near[near.Length - 1] : null };
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (Array.IndexOf(r.sharedMaterials, _tail) >= 0) b.Tails.Add(r);
            TrafficGlow.Join(b); var c = go.AddComponent<BoxCollider>(); c.center = m.Centre; c.size = new Vector3(Mathf.Min(m.Size.x, 2.6f), m.Size.y, m.Size.z); return b;
        }

        public static void Repaint(Body b, Color? paint)
        {
            b.Lights(false, 0, false, 0f, 0f); b.Wave(false); var mat = PaintOf(b.Model, paint ?? b.Model.Paint1);
            foreach (var r in b.Go.GetComponentsInChildren<Renderer>(true)) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] != _head && ms[i] != _tail && ms[i] != _stop && ms[i] != VehicleModelFactory.GlassMaterial) ms[i] = mat; r.sharedMaterials = ms; }
        }
    }
}
