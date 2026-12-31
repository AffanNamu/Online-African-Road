using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;
using Xunit.Abstractions;

/// <summary>Street sellers beside the waiting traffic: they keep to the side of the road, come to the window of a vehicle that stands, never into one, and go back.</summary>
public class HawkerTests
{
    readonly ITestOutputHelper _out; public HawkerTests(ITestOutputHelper o) { _out = o; }
    static readonly Lazy<TrafficNet> _net = new Lazy<TrafficNet>(() => TrafficNet.Build(RouteModel.Build(TrafficNetworkTests.Load("ng-kano-city")))); static TrafficNet Net => _net.Value;
    static Hawkers New(int seed = 5) => new Hawkers(Net, seed, null, q => CrowdPlanner.OffRoad(Net.Model, q.X, q.Z, 0.15f, plates: false));
    static float Dist(V3 a, V3 b) { float x = a.X - b.X, z = a.Z - b.Z; return (float)Math.Sqrt(x * x + z * z); }

    [Fact]
    public void TheyStandWhereARealRoadWaits()
    {
        var h = New(); _out.WriteLine($"{h.Places.Count} places"); Assert.InRange(h.Places.Count, 4, 400);
        foreach (var p in h.Places) { Assert.InRange(p.Length, 12f, 50f); foreach (var q in p.Way) Assert.True(CrowdPlanner.OffRoad(Net.Model, q.X, q.Z, 0.1f, plates: false)); }
        Assert.Equal(h.Places.Select(p => p.Way[0].X), New().Places.Select(p => p.Way[0].X));
    }

    /// <summary>A car on the lane at the kerb beside a place, `along` metres from its start.</summary>
    static CrowdThreat Car(Hawkers.Place p, int i, float speed)
    {   // the way beside the line leads back from the junction, so the cars look the other way; the kerb is on their right
        var a = p.Way[i]; var b = p.Way[i + 1]; float d = Dist(a, b), fx = (a.X - b.X) / d, fz = (a.Z - b.Z) / d, off = 2.2f; return new CrowdThreat { X = a.X - fz * off, Y = a.Y, Z = a.Z + fx * off, Fx = fx, Fz = fz, Speed = speed, Half = 0.9f, Front = 2.2f, Rear = 2.2f };
    }

    [Fact]
    public void OneComesToTheWindowOfAStandingCarAndGoesBack()
    {
        var h = New(); var place = h.Places.First(p => p.Way.Length >= 10); var eye = place.Way[5]; var cars = new List<CrowdThreat>(); double t = 100; for (; t < 104; t += 0.05) h.Step(t, eye, cars, 1f); Assert.NotEmpty(h.Sellers); Assert.InRange(h.Sellers.Count, 1, Hawkers.MostSellers);
        cars.Add(Car(place, 3, 0f)); cars.Add(Car(place, 6, 0f)); float nearest = 99f; var last = new Dictionary<Hawkers.Seller, V3>(); bool offered = false; int words = 0;
        for (; t < 150; t += 0.05)
        {
            h.Step(t, eye, cars, 1f); words += h.Words.Count; h.Words.Clear();
            foreach (var s in h.Sellers)
            {
                s.Agent.At(t, out var q, out _, out _); if (last.TryGetValue(s, out var was)) Assert.True(Dist(q, was) < 0.12f, $"jumped {Dist(q, was):0.00} m"); last[s] = q;
                foreach (var c in cars) { c.Local(q.X, q.Z, out float al, out float ac); Assert.False(Math.Abs(al) < 2.2f && Math.Abs(ac) < 0.95f + 0.2f, "in the car"); if (s.Offers) { offered = true; nearest = Math.Min(nearest, Math.Abs(ac)); } }
            }
        }
        Assert.True(offered); Assert.True(h.Offers >= 2, $"{h.Offers} offers"); Assert.Equal(h.Offers, words); Assert.InRange(nearest, 1.1f, 1.6f);
        cars.Clear(); for (double end = t + 25; t < end; t += 0.05) h.Step(t, eye, cars, 1f); foreach (var s in h.Sellers) { s.Agent.At(t, out var q, out _, out _); Assert.False(s.Offers); Assert.True(h.Places.Any(p => p.Way.Any(w => Dist(w, q) < 2.6f)), "back beside the road"); }
    }

    [Fact]
    public void NobodyComesToACarThatDrivesOrFarFromTheKerb()
    {
        var h = New(); var place = h.Places.First(p => p.Way.Length >= 10); var eye = place.Way[5]; var c = Car(place, 4, 6f); var far = Car(place, 7, 0f); far.X -= far.Fz * 4.5f; far.Z += far.Fx * 4.5f; for (double t = 100; t < 140; t += 0.05) h.Step(t, eye, new List<CrowdThreat> { c, far }, 1f); Assert.Equal(0, h.Offers);
        var night = New(); for (double t = 100; t < 110; t += 0.05) night.Step(t, eye, new List<CrowdThreat>(), 0.12f); Assert.Empty(night.Sellers);
    }

    [Fact]
    public void ASellerRunsFromACarToo()
    {
        var h = New(); var place = h.Places.First(p => p.Way.Length >= 10); var eye = place.Way[5]; for (double t0 = 100; t0 < 102; t0 += 0.05) h.Step(t0, eye, new List<CrowdThreat>(), 1f); var s = h.Sellers[0]; double t = 102; s.Agent.At(t, out var p, out float yaw, out int f);
        var m = new CrowdMotion(); var car = new CrowdThreat { X = p.X - 14f, Y = p.Y, Z = p.Z, Fx = 1f, Fz = 0f, Speed = 10f, Half = 0.9f, Front = 2.2f, Rear = 2.2f }; m.Step(0.05f, new List<(CrowdAgent, V3, float, int, float)> { (s.Agent, p, yaw, f, 10f) }, new List<CrowdThreat> { car }); Assert.NotNull(m.Of(s.Agent));
    }
}
