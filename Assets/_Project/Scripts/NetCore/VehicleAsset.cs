using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ARO.NetCore
{
    /// <summary>What a mesh of a vehicle file is for. The order is the file format (tools/blender/vehicle_kit/pack.py): only ever add at the end.</summary>
    public enum VehicleMeshRole { Body, Glass, Wheel, Steering, Head, Brake, Reverse, Left, Right, Driver, DriverHead, Screen, Hub, NeedleSpeed, NeedleRpm, Display, Selector }

    /// <summary>
    /// A vehicle of the game as one file, made by tools/blender/vehicle_kit from any 3D model (our own Blender code, a GLB of ARO 3D Studio, an openly licensed GLB): the one way a model comes into the
    /// game (docs/VEHICLE_KIT.md). Metres, x right, y up, z forward, the ground at y = 0. The look travels in the vertices (colour and baked occlusion; metal, smoothness, paint mask, surface kind), so a
    /// whole vehicle is a few draw calls. The reader checks everything it reads: a bad file is refused with the reason, never half loaded.
    /// </summary>
    public sealed class VehicleAsset
    {
        public const int Version = 2;
        public const int MaxVertices = 400000;

        public sealed class Point { public string Name; public float X, Y, Z, Pitch, Yaw; }
        public sealed class Wheel { public bool Left, Steer, Drive; public float X, Y, Z, Radius, Width; }
        public sealed class MeshData
        {
            public string Node; public VehicleMeshRole Role; public int Lod;
            public float Px, Py, Pz, Ax, Ay, Az;            // pivot (the vertices are relative to it) and turning axis (steering wheel: towards the driver)
            public float[] Pos;                              // 3 per vertex
            public sbyte[] Nrm;                              // 3 per vertex
            public byte[] Col, Par;                          // 4 per vertex: rgb + occlusion; metal, smoothness, paint mask, surface kind
            public float[] Uv;                               // 2 per vertex, null when the mesh has none (only the instrument face does)
            public byte[] Bone, Weight;                      // 4 per vertex, null for a rigid mesh
            public int[] Tris;
            public int VertexCount => Pos.Length / 3;
            public int TriangleCount => Tris.Length / 3;
        }
        public sealed class Bone { public string Name; public float X, Y, Z; }

        public string Id, Name, Credit;
        public readonly List<Point> Points = new List<Point>();
        public readonly List<Wheel> Wheels = new List<Wheel>();
        public readonly List<MeshData> Meshes = new List<MeshData>();
        public readonly List<Bone> Bones = new List<Bone>();
        public readonly Dictionary<string, byte[]> Images = new Dictionary<string, byte[]>();

        public Point Find(string name) { foreach (var p in Points) if (p.Name == name) return p; return null; }
        public IEnumerable<MeshData> OfNode(string node) { foreach (var m in Meshes) if (m.Node == node) yield return m; }
        /// <summary>Triangles drawn at a level of detail: each node's own mesh at that level, or its coarsest one above it.</summary>
        public int TrianglesAt(int lod)
        {
            var best = new Dictionary<string, MeshData>();
            foreach (var m in Meshes) if (m.Lod <= lod && (!best.TryGetValue(m.Node, out var b) || m.Lod > b.Lod)) best[m.Node] = m;
            int n = 0; foreach (var m in best.Values) n += m.TriangleCount; return n;
        }

        static string Str(BinaryReader r) { int n = r.ReadByte(); var b = r.ReadBytes(n); if (b.Length != n) throw new EndOfStreamException(); return Encoding.UTF8.GetString(b); }
        static byte[] Bytes(BinaryReader r, int n) { var b = r.ReadBytes(n); if (b.Length != n) throw new EndOfStreamException(); return b; }
        static float F(BinaryReader r, string what) { float f = r.ReadSingle(); if (float.IsNaN(f) || Math.Abs(f) > 1000f) throw new FormatException("vehicle asset: bad number in " + what); return f; }

        /// <summary>A half-precision float (UVs are stored in 16 bits).</summary>
        public static float Half(ushort h)
        {
            int s = h >> 15, e = (h >> 10) & 31, m = h & 1023; float v;
            if (e == 0) v = m * (float)Math.Pow(2, -24); else if (e == 31) v = 0f; else v = (1f + m / 1024f) * (float)Math.Pow(2, e - 15);
            return s == 1 ? -v : v;
        }

        public static VehicleAsset Parse(byte[] data)
        {
            if (data == null || data.Length < 16) throw new FormatException("vehicle asset: empty or too short");
            var r = new BinaryReader(new MemoryStream(data, false));
            try
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "AROV") throw new FormatException("vehicle asset: not a vehicle file (magic)");
                int ver = r.ReadUInt16(); if (ver != Version) throw new FormatException($"vehicle asset: version {ver}, this game reads {Version}");
                var a = new VehicleAsset { Id = Str(r), Name = Str(r), Credit = Str(r) };
                for (int i = 0, n = r.ReadUInt16(); i < n; i++) a.Points.Add(new Point { Name = Str(r), X = F(r, "points"), Y = F(r, "points"), Z = F(r, "points"), Pitch = F(r, "points"), Yaw = F(r, "points") });
                for (int i = 0, n = r.ReadUInt16(); i < n; i++)
                {
                    var w = new Wheel { Left = r.ReadByte() != 0, Steer = r.ReadByte() != 0, Drive = r.ReadByte() != 0, X = F(r, "wheels"), Y = F(r, "wheels"), Z = F(r, "wheels"), Radius = F(r, "wheels"), Width = F(r, "wheels") };
                    if (w.Radius < 0.1f || w.Radius > 1.2f) throw new FormatException($"vehicle asset: wheel {i} has radius {w.Radius}");
                    a.Wheels.Add(w);
                }
                int nm = r.ReadUInt16();
                for (int i = 0; i < nm; i++) a.Meshes.Add(ReadMesh(r));
                for (int i = 0, n = r.ReadUInt16(); i < n; i++) a.Bones.Add(new Bone { Name = Str(r), X = F(r, "bones"), Y = F(r, "bones"), Z = F(r, "bones") });
                foreach (var m in a.Meshes) if (m.Bone != null) foreach (var b in m.Bone) if (b >= a.Bones.Count) throw new FormatException($"vehicle asset: {m.Node} uses bone {b} of {a.Bones.Count}");
                for (int i = 0, n = r.ReadUInt16(); i < n; i++) { var name = Str(r); int len = checked((int)r.ReadUInt32()); if (len > data.Length) throw new EndOfStreamException(); a.Images[name] = Bytes(r, len); }
                if (r.BaseStream.Position != data.Length) throw new FormatException("vehicle asset: trailing bytes");
                if (a.Wheels.Count < 2) throw new FormatException($"vehicle asset: {a.Wheels.Count} wheels");
                for (int i = 0; i < a.Wheels.Count; i++) { bool found = false; foreach (var m in a.Meshes) if (m.Node == "wheel_" + i) found = true; if (!found) throw new FormatException("vehicle asset: no mesh for wheel " + i); }
                return a;
            }
            catch (EndOfStreamException) { throw new FormatException("vehicle asset: the file is cut short"); }
            catch (OverflowException) { throw new FormatException("vehicle asset: a count is out of range"); }
        }

        /// <summary>Adds the meshes of a second file of the same vehicle (the finest level of a traffic model, which only the highest setting loads).</summary>
        public void Add(VehicleAsset more)
        {
            if (more == null) return; if (more.Id != Id) throw new FormatException($"vehicle asset: {more.Id} is no part of {Id}"); Meshes.AddRange(more.Meshes); foreach (var i in more.Images) Images[i.Key] = i.Value;
        }

        static MeshData ReadMesh(BinaryReader r)
        {
            var m = new MeshData { Node = Str(r) }; int role = r.ReadByte(); if (role > (int)VehicleMeshRole.Selector) throw new FormatException($"vehicle asset: {m.Node} has unknown role {role}");
            m.Role = (VehicleMeshRole)role; m.Lod = r.ReadByte(); if (m.Lod > 5) throw new FormatException($"vehicle asset: {m.Node} has level of detail {m.Lod}");
            m.Px = F(r, m.Node); m.Py = F(r, m.Node); m.Pz = F(r, m.Node); m.Ax = F(r, m.Node); m.Ay = F(r, m.Node); m.Az = F(r, m.Node);
            int nv = checked((int)r.ReadUInt32()), ni = checked((int)r.ReadUInt32()); bool skinned = r.ReadByte() != 0;
            if (nv <= 0 || nv > MaxVertices || ni <= 0 || ni % 3 != 0 || ni > MaxVertices * 12) throw new FormatException($"vehicle asset: {m.Node} has {nv} vertices and {ni} indices");
            float ext = F(r, m.Node); if (ext <= 0f || ext > 50f) throw new FormatException($"vehicle asset: {m.Node} has size {ext}");
            var p16 = Planes(r, nv, 3, 2); m.Pos = new float[nv * 3]; for (int i = 0; i < m.Pos.Length; i++) m.Pos[i] = (short)p16[i] * ext / 16383f;
            var n8 = Planes(r, nv, 3, 1); m.Nrm = new sbyte[nv * 3]; for (int i = 0; i < m.Nrm.Length; i++) m.Nrm[i] = (sbyte)(byte)n8[i];
            m.Col = Narrow(Planes(r, nv, 4, 1)); m.Par = Narrow(Planes(r, nv, 4, 1));
            if (r.ReadByte() != 0) { m.Uv = new float[nv * 2]; for (int i = 0; i < m.Uv.Length; i++) m.Uv[i] = Half(r.ReadUInt16()); }
            if (skinned) { m.Bone = Narrow(Planes(r, nv, 4, 1)); m.Weight = Narrow(Planes(r, nv, 4, 1)); }
            // triangles: three columns of three byte planes; each number is how far back from the next unused vertex, 0 for that vertex itself
            var tb = Bytes(r, checked(ni * 3)); m.Tris = new int[ni]; int next = 0, nt = ni / 3;
            for (int t = 0, k = 0; t < nt; t++) for (int c = 0; c < 3; c++, k++)
            {
                int at = c * nt + t, back = tb[at] | tb[ni + at] << 8 | tb[2 * ni + at] << 16, v = next - back; if (v < 0 || v >= nv) throw new FormatException($"vehicle asset: {m.Node} index {v} beyond {nv} vertices");
                m.Tris[k] = v; if (back == 0) next++;
            }
            return m;
        }

        static byte[] Narrow(ushort[] a) { var b = new byte[a.Length]; for (int i = 0; i < b.Length; i++) b[i] = (byte)a[i]; return b; }

        /// <summary>Undoes pack.py's planes(): differences to the vertex before with the sign folded in, column by column, low bytes first. The answer is vertex by vertex.</summary>
        static ushort[] Planes(BinaryReader r, int n, int columns, int bytes)
        {
            int k = checked(n * columns); var b = Bytes(r, checked(k * bytes)); var a = new ushort[k];
            for (int c = 0; c < columns; c++)
            {
                int v = 0;
                for (int i = 0, at = c * n; i < n; i++, at++) { int z = bytes == 2 ? b[at] | b[k + at] << 8 : b[at]; v += (z >> 1) ^ -(z & 1); a[i * columns + c] = (ushort)v; }
            }
            return a;
        }
    }

    /// <summary>The two-bone arm solve of the driver (the same as vehicle_kit/driver.py): where the elbow goes for a shoulder, a wrist, the two lengths and the side the elbow points to.</summary>
    public static class ArmSolve
    {
        public static V3 Elbow(V3 shoulder, V3 wrist, float upper, float fore, V3 pole)
        {
            float dx = wrist.X - shoulder.X, dy = wrist.Y - shoulder.Y, dz = wrist.Z - shoulder.Z; float len = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-5f) return new V3(shoulder.X, shoulder.Y - upper, shoulder.Z);
            float x = dx / len, y = dy / len, z = dz / len, l = Math.Min(len, (upper + fore) * 0.999f), pd = pole.X * x + pole.Y * y + pole.Z * z;
            float px = pole.X - x * pd, py = pole.Y - y * pd, pz = pole.Z - z * pd, pl = (float)Math.Sqrt(px * px + py * py + pz * pz); if (pl < 1e-5f) { px = 0; py = -1; pz = 0; pl = 1; }
            float c = (upper * upper + l * l - fore * fore) / (2f * upper * l); c = c < -1f ? -1f : c > 1f ? 1f : c; float s = (float)Math.Sqrt(1f - c * c);
            return new V3(shoulder.X + (x * c + px / pl * s) * upper, shoulder.Y + (y * c + py / pl * s) * upper, shoulder.Z + (z * c + pz / pl * s) * upper);
        }
    }
}
