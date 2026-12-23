using System;
using System.IO;
using System.Linq;
using System.Text;
using ARO.NetCore;
using Xunit;

/// <summary>The vehicle file, the catalog of figures and the driver's arms (docs/VEHICLE_KIT.md).</summary>
public class VehicleFileTests
{
    static void S(BinaryWriter w, string t) { var b = Encoding.UTF8.GetBytes(t); w.Write((byte)b.Length); w.Write(b); }
    static void Mesh(BinaryWriter w, string node, VehicleMeshRole role, int lod, int tris = 1, bool uv = false, bool skin = false, ushort index = 2, float ext = 2f)
    {
        S(w, node); w.Write((byte)role); w.Write((byte)lod); foreach (var f in new[] { 0.5f, 0f, 0f, 0f, 0f, 1f }) w.Write(f);
        w.Write(3u); w.Write((uint)(tris * 3)); w.Write((byte)(skin ? 1 : 0)); w.Write(ext);
        foreach (short p in new short[] { 0, 0, 0, 32767, 0, 0, 0, -32767, 0 }) w.Write(p);
        for (int i = 0; i < 3; i++) { w.Write((sbyte)0); w.Write((sbyte)127); w.Write((sbyte)-127); }
        for (int i = 0; i < 24; i++) w.Write((byte)i);
        w.Write((byte)(uv ? 1 : 0)); if (uv) for (int i = 0; i < 6; i++) w.Write((ushort)0x3C00);
        if (skin) { for (int i = 0; i < 12; i++) w.Write((byte)0); for (int i = 0; i < 3; i++) { w.Write((byte)255); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); } }
        for (int i = 0; i < tris; i++) { w.Write((ushort)0); w.Write((ushort)1); w.Write(index); }
    }
    static byte[] File(Action<BinaryWriter> meshes = null, int meshCount = 7, float radius = 0.34f, int wheels = 4, ushort version = 1)
    {
        var ms = new MemoryStream(); var w = new BinaryWriter(ms); w.Write(Encoding.ASCII.GetBytes("AROV")); w.Write(version); S(w, "car_x"); S(w, "Tëst car"); S(w, "nobody");
        w.Write((ushort)1); S(w, "eye"); foreach (var f in new[] { 0.1f, 1.1f, 0.5f, 5f, -3f }) w.Write(f);
        w.Write((ushort)wheels); for (int i = 0; i < wheels; i++) { w.Write((byte)(i % 2 == 0 ? 1 : 0)); w.Write((byte)(i < 2 ? 1 : 0)); w.Write((byte)(i < 2 ? 0 : 1)); w.Write(i % 2 == 0 ? -0.8f : 0.8f); w.Write(radius); w.Write(i < 2 ? 1.3f : -1.3f); w.Write(radius); w.Write(0.2f); }
        w.Write((ushort)meshCount);
        if (meshes != null) meshes(w);
        else { for (int i = 0; i < 4; i++) Mesh(w, "wheel_" + i, VehicleMeshRole.Wheel, 0); Mesh(w, "body", VehicleMeshRole.Body, 0, 4); Mesh(w, "body", VehicleMeshRole.Body, 2, 2); Mesh(w, "screen", VehicleMeshRole.Screen, 0, 1, uv: true); }
        w.Write((ushort)1); S(w, "body"); w.Write(0f); w.Write(0f); w.Write(0f);
        w.Write((ushort)1); S(w, "dash"); w.Write(3u); w.Write(new byte[] { 1, 2, 3 }); return ms.ToArray();
    }

    [Fact] public void A_file_reads_back_as_written()
    {
        var a = VehicleAsset.Parse(File()); Assert.Equal("car_x", a.Id); Assert.Equal("Tëst car", a.Name); Assert.Equal(4, a.Wheels.Count); Assert.True(a.Wheels[0].Left && a.Wheels[0].Steer && !a.Wheels[0].Drive);
        Assert.Equal(5f, a.Find("eye").Pitch); Assert.Null(a.Find("nothing")); var m = a.OfNode("body").First();
        Assert.Equal(2f, m.Pos[3], 4); Assert.Equal(-2f, m.Pos[7], 4); Assert.Equal(-127, m.Nrm[2]); Assert.Null(m.Uv); Assert.Null(m.Bone); Assert.Equal(new[] { 0, 1, 2 }, m.Tris.Take(3)); Assert.Equal(12, m.Par[0]);
        Assert.Equal(1f, a.OfNode("screen").First().Uv[0]); Assert.Equal(new byte[] { 1, 2, 3 }, a.Images["dash"]);
    }
    [Fact] public void The_level_of_detail_falls_back_to_the_nearest_finer_mesh()
    {
        var a = VehicleAsset.Parse(File()); Assert.Equal(4 + 4 + 1, a.TrianglesAt(0)); Assert.Equal(4 + 4 + 1, a.TrianglesAt(1)); Assert.Equal(4 + 2 + 1, a.TrianglesAt(2)); Assert.Equal(4 + 2 + 1, a.TrianglesAt(5));
    }
    [Fact] public void Every_truncation_is_refused_and_never_crashes()
    {
        var f = File(); for (int n = 0; n < f.Length; n += 3) Assert.Throws<FormatException>(() => VehicleAsset.Parse(f.Take(n).ToArray()));
        Assert.Throws<FormatException>(() => VehicleAsset.Parse(f.Concat(new byte[] { 0 }).ToArray())); Assert.Throws<FormatException>(() => VehicleAsset.Parse(null));
    }
    [Fact] public void Bad_content_is_refused_with_a_reason()
    {
        string Why(byte[] f) => Assert.Throws<FormatException>(() => VehicleAsset.Parse(f)).Message;
        Assert.Contains("version", Why(File(version: 9))); Assert.Contains("radius", Why(File(radius: 9f))); Assert.Contains("wheels", Why(File(wheels: 2)));
        Assert.Contains("no mesh for wheel", Why(File(w => { for (int i = 0; i < 3; i++) Mesh(w, "wheel_" + i, VehicleMeshRole.Wheel, 0); }, 3)));
        Assert.Contains("beyond", Why(File(w => Mesh(w, "body", VehicleMeshRole.Body, 0, index: 3), 1))); Assert.Contains("role", Why(File(w => Mesh(w, "body", (VehicleMeshRole)77, 0), 1)));
        Assert.Contains("size", Why(File(w => Mesh(w, "body", VehicleMeshRole.Body, 0, ext: 900f), 1))); Assert.Contains("detail", Why(File(w => Mesh(w, "body", VehicleMeshRole.Body, 9), 1)));
        var g = File(); g[0] = (byte)'X'; Assert.Contains("magic", Why(g));
    }

    // -------------------------------------------------------------------------------------------- the driver's arms
    [Fact] public void The_elbow_keeps_both_bone_lengths_and_points_where_it_is_told()
    {
        var s = new V3(-0.2f, 1.2f, 0.4f); var w = new V3(-0.18f, 0.95f, 0.75f); var e = ArmSolve.Elbow(s, w, 0.29f, 0.26f, new V3(-0.55f, -1f, -0.25f));
        float D(V3 a, V3 b) => (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
        Assert.Equal(0.29f, D(s, e), 3); Assert.Equal(0.26f, D(e, w), 3); Assert.True(e.Y < (s.Y + w.Y) / 2f, "the elbow hangs"); Assert.True(e.X < s.X, "and points outwards");
        foreach (var far in new[] { new V3(0f, 1.2f, 3f), s }) { var q = ArmSolve.Elbow(s, far, 0.29f, 0.26f, new V3(-0.55f, -1f, -0.25f)); Assert.False(float.IsNaN(q.X + q.Y + q.Z)); }
    }

    // -------------------------------------------------------------------------------------------- the catalog
    [Fact] public void Every_vehicle_has_usable_figures()
    {
        Assert.Equal(VehicleCatalog.All.Count, VehicleCatalog.All.Select(v => v.Id).Distinct().Count());
        foreach (var v in VehicleCatalog.All)
        {
            Assert.Matches("^[a-z0-9_]{3,40}$", v.Id); Assert.Contains(v.Class, new[] { "car", "truck", "bus", "van" }); Assert.True(v.PowerKw > 0 && v.TorqueNm > 0 && v.MassKg > 500 && v.FuelL > 0);
            for (int i = 1; i < v.Gears.Length; i++) Assert.True(v.Gears[i] < v.Gears[i - 1], v.Id + " gears fall"); Assert.True(v.IdleRpm < v.DownshiftRpm && v.DownshiftRpm < v.UpshiftRpm && v.UpshiftRpm <= v.MaxRpm, v.Id);
            for (int i = 1; i < v.Gears.Length; i++) Assert.True(v.UpshiftRpm * v.Gears[i] / v.Gears[i - 1] > v.DownshiftRpm, $"{v.Id} would hunt between gears {i} and {i + 1}");
            Assert.True(v.DialKmh >= v.TopSpeedKmh && v.DialRpm >= v.MaxRpm, v.Id + " needle leaves the dial");
        }
    }
    [Theory]
    [InlineData("truck_light_01", 4200, 900, 110, 4.1f, 3.6f, 4500, 32)]
    [InlineData("truck_medium_01", 8500, 1400, 100, 4.6f, 4f, 7500, 28)]
    [InlineData("bus_city_01", 9500, 1100, 90, 4.4f, 3.8f, 6500, 30)]
    public void The_first_three_vehicles_keep_the_figures_they_had(string id, float mass, float torque, float top, float final, float rev, float brake, float steer)
    {
        var v = VehicleCatalog.Find(id); Assert.True(v.Existing); Assert.Equal((mass, torque, top, final, rev, brake, steer), (v.MassKg, v.TorqueNm, v.TopSpeedKmh, v.FinalDrive, v.ReverseRatio, v.BrakeTorqueNm, v.MaxSteerDeg)); Assert.Equal(3200f, v.MaxRpm); Assert.Equal(2700f, v.UpshiftRpm);
    }
    [Fact] public void A_stronger_engine_wins()
    {
        var car = VehicleCatalog.Find("car_sport_01"); float t = VehicleCatalog.SecondsTo(car, 100f, 0.36f); Assert.InRange(t, 2.8f, 6.0f);                                  // a car of this power and weight needs about four seconds
        Assert.True(VehicleCatalog.SecondsTo(VehicleCatalog.Find("truck_light_01"), 80f, 0.55f) > VehicleCatalog.SecondsTo(car, 80f, 0.36f) * 2f);
        Assert.Equal(float.PositiveInfinity, VehicleCatalog.SecondsTo(car, 999f, 0.36f)); Assert.Null(VehicleCatalog.Find("no_such"));
    }

    [Fact] public void A_car_has_its_own_closer_camera()
    {
        var car = CameraProfiles.Build("Car", 1f, 1f, true); var truck = CameraProfiles.Build("truck"); Assert.Equal("car", car.Category); Assert.Empty(CameraProfiles.Validate(car)); Assert.Equal(8, car.AvailableCount);
        Assert.True(car[CameraView.RearChase].Distance < truck[CameraView.RearChase].Distance * 0.6f); foreach (var k in new[] { 0.75f, 2f }) Assert.Empty(CameraProfiles.Validate(CameraProfiles.Build("car", k, k, true)));
    }
}
