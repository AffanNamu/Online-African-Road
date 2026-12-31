using System;
using System.Collections.Generic;
using System.Linq;
using ARO.NetCore;
using Xunit;

public class TrafficFleetTests
{
    static readonly TrafficKind[] Kinds = (TrafficKind[])Enum.GetValues(typeof(TrafficKind));

    [Fact]
    public void TheSameAgentAlwaysLooksTheSameAndEveryModelIsLoaded()
    {
        foreach (var k in Kinds) for (int id = 0; id < 2000; id++)
        {
            var a = TrafficFleet.For(k, id, true); var b = TrafficFleet.For(k, id, true); Assert.Equal(a.Model, b.Model); Assert.Equal(a.R, b.R); Assert.Contains(a.Model, TrafficFleet.Models);
            Assert.InRange(a.R, 0f, 1f); Assert.InRange(a.G, 0f, 1f); Assert.InRange(a.B, 0f, 1f);
        }
    }

    [Fact]
    public void EveryModelIsSeenAndAStreetIsMixed()
    {
        var seen = new HashSet<string>(); foreach (var k in Kinds) for (int id = 0; id < 400; id++) { seen.Add(TrafficFleet.For(k, id, true).Model); Assert.NotEqual("ebike_01", TrafficFleet.For(k, id, true).Model); seen.Add(TrafficFleet.For(k, id, true, true).Model); Assert.Equal(k == TrafficKind.Motorcycle, TrafficFleet.For(k, id, true, true).Model == "ebike_01"); }
        Assert.Equal(TrafficFleet.Models.OrderBy(x => x), seen.OrderBy(x => x));
        var ten = Enumerable.Range(1, 10).Select(i => TrafficFleet.For(TrafficKind.Car, i, true)).ToList(); Assert.True(ten.Select(l => (l.R, l.G, l.B)).Distinct().Count() >= 4, "ten cars in a row show at least four paints");
    }

    [Fact]
    public void KekesStayInTown()
    {
        for (int id = 0; id < 1000; id++) Assert.NotEqual("keke_01", TrafficFleet.For(TrafficKind.Taxi, id, false).Model);
        int n = Enumerable.Range(0, 1000).Count(id => TrafficFleet.For(TrafficKind.Taxi, id, true).Model == "keke_01"); Assert.InRange(n, 650, 850);
    }
}
