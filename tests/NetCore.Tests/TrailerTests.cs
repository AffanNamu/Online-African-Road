using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using ARO.NetCore;
using Xunit;

/// <summary>The rules of the long trucks (NetCore/Trailers.cs): which body a cargo needs, when the pin is in the jaw, what the driver is told, how a body follows, what goes over the network and where a body can wait.</summary>
public class TrailerTests
{
    [Fact] public void EveryKindHasOneBodyWithFiguresThatCanBeDriven()
    {
        foreach (TrailerKind k in Enum.GetValues(typeof(TrailerKind))) if (k != TrailerKind.None) Assert.NotNull(TrailerCatalog.Of(k));
        Assert.Equal(TrailerCatalog.All.Count, TrailerCatalog.All.Select(t => t.Id).Distinct().Count());
        foreach (var t in TrailerCatalog.All)
        {
            Assert.Same(t, TrailerCatalog.Find(t.Id)); Assert.InRange(t.TareKg, 5000, 9000); Assert.Equal(t.Loads.Length, t.FullKg.Length); Assert.InRange(t.Loads.Length, 1, 3);
            foreach (var l in t.Loads) Assert.InRange(t.FullOf(l), 10000, t.MaxLoadKg); Assert.Equal(0f, t.FullOf("nothing"));
        }
        Assert.Null(TrailerCatalog.Find("trailer_none")); Assert.Null(TrailerCatalog.Of(TrailerKind.None));
    }

    // the cargo names of the live job board
    [Theory]
    [InlineData("Electronics", TrailerKind.Container, "box")] [InlineData("Containers", TrailerKind.Container, "box")] [InlineData("Textiles", TrailerKind.Container, "box")] [InlineData("Furniture", TrailerKind.Container, "box")]
    [InlineData("Fuel (Diesel)", TrailerKind.Tank, "fuel")] [InlineData("Fuel Drums", TrailerKind.OpenBody, "sacks")] [InlineData("Food & Produce", TrailerKind.OpenBody, "sacks")] [InlineData("Agricultural Goods", TrailerKind.OpenBody, "sacks")] [InlineData("Food Supplies", TrailerKind.OpenBody, "sacks")]
    [InlineData("Cement Bags", TrailerKind.LongBoard, "cement")] [InlineData("Building Materials", TrailerKind.LongBoard, "cement")] [InlineData("Steel Pipes", TrailerKind.LongBoard, "pipes")] [InlineData("Something new", TrailerKind.Container, "box")] [InlineData(null, TrailerKind.Container, "box")]
    public void TheCargoOfAJobPicksTheBody(string cargo, TrailerKind kind, string load)
    {
        var t = TrailerCatalog.ForCargo(cargo, null, out var l); Assert.Equal(kind, t.Kind); Assert.Equal(load, l); Assert.True(t.FullOf(l) > 0f);
    }

    [Fact] public void AJobsOwnWeightCountsOnceItIsWrittenForALongTruck()
    {
        var t = TrailerCatalog.Of(TrailerKind.Container); Assert.Equal(t.FullOf("box"), TrailerCatalog.LoadKg(t, "box", 1800)); Assert.Equal(12000, TrailerCatalog.LoadKg(t, "box", 12000)); Assert.Equal(t.MaxLoadKg, TrailerCatalog.LoadKg(t, "box", 90000)); Assert.Equal(0f, TrailerCatalog.LoadKg(t, "", 9000));
    }

    // ------------------------------------------------------------------ the coupling
    [Theory] [InlineData(0f)] [InlineData(37f)] [InlineData(180f)] [InlineData(-120f)]
    public void TheDistanceTheSideAndTheAngleAreSeenFromTheHeadWhateverWayItFaces(float yaw)
    {
        double a = yaw * Math.PI / 180; float fx = (float)Math.Sin(a), fz = (float)Math.Cos(a), rx = fz, rz = -fx;          // forward and right on the ground
        float px = 100f, pz = -40f, back = 5f, right = 1.2f; var s = Coupling.Measure(px, pz, yaw, px - fx * back + rx * right, pz - fz * back + rz * right, yaw + 12f);
        Assert.Equal(back, s.Back, 3); Assert.Equal(right, s.Side, 3); Assert.Equal(12f, s.AngleDeg, 2); Assert.True(s.Near); Assert.False(s.Ready); Assert.Contains("right", s.Hint); Assert.StartsWith("Reverse 5 m", s.Hint);
    }
    [Fact] public void ThePinIsInTheJawOnlyWhenItIsCloseStraightAndNotFoldedUp()
    {
        CouplingState At(float back, float side, float ang) => Coupling.Measure(0, 0, 0, side, -back, ang);
        Assert.True(At(0.2f, 0.1f, 5f).Ready); Assert.Equal("Stop and connect", At(0.2f, 0.1f, 5f).Hint); Assert.False(At(1.2f, 0f, 0f).Ready); Assert.False(At(0f, 0.6f, 0f).Ready); Assert.False(At(0f, 0f, 50f).Ready);
        Assert.Contains("straighten", At(3f, 0f, 50f).Hint); Assert.Contains("Too far", At(-1f, 0f, 0f).Hint); Assert.Contains("left", At(4f, -1f, 0f).Hint); Assert.Contains("straight", At(4f, 0.1f, 0f).Hint); Assert.Equal("", At(40f, 0f, 0f).Hint); Assert.False(At(5f, 0f, 170f).Near);
    }

    [Fact] public void TheWheelsTurnFullyAtAWalkAndLittleAtSpeed()
    {
        Assert.Equal(90f, LongSteer.LimitDeg(3f, 3.9f, LongSteer.Full)); Assert.InRange(LongSteer.LimitDeg(12f, 3.9f, LongSteer.Full), 35f, 45f); Assert.InRange(LongSteer.LimitDeg(30f, 3.9f, LongSteer.Full), 6f, 9f); Assert.InRange(LongSteer.LimitDeg(90f, 3.9f, LongSteer.Full), 2.4f, 3f);
        float last = 91f; for (float v = 0f; v < 120f; v += 2f) { float d = LongSteer.LimitDeg(v, 3.9f, LongSteer.Empty); Assert.True(d <= last); last = d; } Assert.True(LongSteer.Pull(false, 0f) > LongSteer.Pull(true, 0f) && LongSteer.Pull(true, 0f) > LongSteer.Pull(true, 1f)); Assert.Equal(LongSteer.Full, LongSteer.Pull(true, 7f)); Assert.Equal(90f, LongSteer.LimitDeg(float.NaN, 3.9f, 2f));
    }

    [Fact] public void TheEngineFollowsTheNumberInTheName()
    {
        var heads = VehicleCatalog.All.Where(v => v.Head).OrderBy(h => int.Parse(h.Id.Split('_')[2])).ToArray(); for (int i = 1; i < heads.Length; i++) { Assert.True(heads[i].PowerKw > heads[i - 1].PowerKw, heads[i].Id); Assert.True(heads[i].TorqueNm > heads[i - 1].TorqueNm, heads[i].Id); Assert.True(heads[i].CargoKg > heads[i - 1].CargoKg, heads[i].Id); Assert.True(heads[i].TopSpeedKmh >= heads[i - 1].TopSpeedKmh, heads[i].Id); }
        foreach (var h in heads) { int n = int.Parse(h.Id.Split('_')[2]); if (n >= 400) Assert.InRange(h.PowerKw * 1.35962f, n - 3f, n + 3f); }
    }

    [Fact] public void WarehousesAreSortedByDistanceAndTheirJobsByPay()
    {
        WarehouseJob J(int i, string slug, double x, long pay, bool ok = true) => new WarehouseJob { Index = i, Slug = slug, Place = slug, X = x, Reward = pay, Eligible = ok };
        var l = Warehouses.Near(new[] { J(0, "far", 5000, 10), J(1, "near", 900, 100), J(2, "near", 900, 700), J(3, "gone", 90000, 9), J(4, "shut", 10, 9, false), J(5, "near", double.NaN, 9) }, 0, 0);
        Assert.Equal(new[] { "near", "far" }, l.Select(w => w.Name).ToArray()); Assert.Equal(new[] { 2, 1 }, l[0].Jobs.Select(j => j.Index).ToArray()); Assert.Empty(Warehouses.Near(null, 0, 0)); Assert.Equal("900 m", Warehouses.Away(904f)); Assert.Equal("5.0 km", Warehouses.Away(5000f));
        Assert.Equal("ahead", Warehouses.Where(-10f)); Assert.Equal("to the right", Warehouses.Where(90f)); Assert.Equal("to the left", Warehouses.Where(-60f)); Assert.Equal("behind you", Warehouses.Where(-175f));
    }

    [Fact] public void ABodyFollowsItsPinAndSettlesOnTheCurve()
    {
        float yaw = 40f; for (int i = 0; i < 400; i++) yaw = FollowBody.Yaw(yaw, 0f, 0.1f); Assert.InRange(yaw, 0f, 0.6f);                             // forward in a straight line: the bend dies out
        // round a circle of 15 m the body settles at the angle geometry gives: sin(bend) = length / radius
        float r = 15f, h = 0f, body = 0f, step = 0.05f; for (int i = 0; i < 4000; i++) { float mid = h + step / r * 0.5f; body = FollowBody.Yaw(body, (float)Math.Sin(mid) * step, (float)Math.Cos(mid) * step); h += step / r; }
        Assert.Equal(Math.Asin(FollowBody.Length / r) * 180 / Math.PI, Angles.Delta(body, h * 180f / (float)Math.PI), 0);
        float back = 2f; for (int i = 0; i < 60; i++) back = FollowBody.Yaw(back, 0f, -0.1f); Assert.True(back > 3.5f, "reversing makes a small bend grow, as a real body does");
    }

    // ------------------------------------------------------------------ the network
    [Fact] public void WhatOthersNeedFitsInTwoBytesAndGarbageDrawsNothing()
    {
        foreach (var t in TrailerCatalog.All) for (int l = 0; l <= t.Loads.Length; l++) foreach (var legs in new[] { false, true })
        {
            byte b = TrailerNet.Pack(t.Kind, l, legs); Assert.Equal(t.Kind, TrailerNet.KindOf(b)); Assert.Equal(l == 0 ? null : t.Loads[l - 1], TrailerNet.LoadOf(b)); Assert.Equal(legs, TrailerNet.LegsDown(b)); Assert.Equal(l, TrailerNet.LoadIndex(t, TrailerNet.LoadOf(b)));
        }
        for (int b = 0; b < 256; b++) { var k = TrailerNet.KindOf((byte)b); Assert.True(k == TrailerKind.None || TrailerCatalog.Of(k) != null); TrailerNet.LoadOf((byte)b); }
        for (float d = -110f; d <= 110f; d += 7f) Assert.InRange(TrailerNet.AngleOf(TrailerNet.PackAngle(d)) - d, -0.5f, 0.5f); Assert.Equal(0, TrailerNet.PackAngle(float.NaN)); Assert.InRange(TrailerNet.AngleOf(sbyte.MinValue), -110f, -109f);
    }

    [Fact] public void TheCamerasStandClearOfTheBodysEnd()
    {
        var p = CameraProfiles.Build("truck", 1.15f, 1.15f, true); foreach (var v in new[] { CameraView.RearChase, CameraView.FarChase }) { var e = TowedView.For(v); Assert.True(-(p[v].Z + e.Z) > 11.2f + 2.4f + 5f, v + " stands inside the body"); }
        foreach (var v in new[] { CameraView.Cockpit, CameraView.DriverCabin, CameraView.FrontBumper }) { var e = TowedView.For(v); Assert.Equal(0f, e.X + e.Y + e.Z + e.LookY + e.LookZ); } Assert.Equal(-TowedView.For(CameraView.Left).X, TowedView.For(CameraView.Right).X);
    }

    // ------------------------------------------------------------------ where a body waits
    static RouteModel Route(string id) => RouteModel.Build(JsonSerializer.Deserialize<RouteSpec>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, id + ".route.json")), Fx.Opt));
    [Theory] [InlineData("ng-lagos-ibadan")] [InlineData("ng-kano-city")] [InlineData("ng-kano-e1-streets")]
    public void ABodyWaitsBesideTheRoadOnItsPavedPartWithRoomForTheHead(string id)
    {
        var m = Route(id); int found = 0, asked = 0; for (float s = 60f; s < m.Length - 60f; s += Math.Max(90f, m.Length / 60f))
        {
            m.Main.Spline.FrameAt(s, out var p, out var f, out _); float yaw = (float)(Math.Atan2(f.X, f.Z) * 180 / Math.PI);
            foreach (float hint in new[] { yaw, yaw + 180f })
            {
                asked++; var q = TrailerSpots.Beside(m, p.X, p.Z, hint); if (!q.Found) continue; found++; Assert.InRange(Math.Abs(Angles.Delta(q.YawDeg, hint)), 0f, 95f); double a = q.YawDeg * Math.PI / 180;
                foreach (float along in new[] { 0f, -11f }) { float x = q.X + (float)Math.Sin(a) * along, z = q.Z + (float)Math.Cos(a) * along; Assert.InRange(m.GroundHeight(x, z, q.Y) - q.Y, -1.2f, 1.2f); }
                Assert.True(m.CorridorsNear(q.X, q.Z).Any(c => c.Spline.Nearest(q.X, q.Z, 60f, out float cs, out float lat, out _) && Math.Abs(lat) <= c.HalfPavedAt(cs) + 0.1f), $"{id} at {s}: the pin stands off the pavement");
            }
        }
        Assert.True(found > asked * 0.7, $"{id}: only {found} of {asked} places");
    }
    [Fact] public void NoRoadNoPlace() { Assert.False(TrailerSpots.Beside(null, 0, 0).Found); Assert.False(TrailerSpots.Beside(Route("ng-kano-e1-streets"), 1e6f, 1e6f).Found); }

    [Fact] public void TheHeadsOfTheLongTrucksAreInTheCatalogAndPullTheirLoad()
    {
        var heads = VehicleCatalog.All.Where(v => v.Head).ToArray(); Assert.Equal(new[] { "aro_titan_40", "aro_titan_60", "aro_titan_440", "aro_titan_460", "aro_titan_480", "aro_titan_560", "aro_titan_620" }, heads.Select(h => h.Id).ToArray());
        foreach (var h in heads) { Assert.InRange(h.MassKg, 6500, 10000); Assert.True(h.TorqueNm * h.Gears[0] * h.FinalDrive / 0.55f > (h.MassKg + 38000f) * 9.81f * 0.10f, h.Id + " cannot pull a full body up a slope of ten in a hundred"); }
    }
}
