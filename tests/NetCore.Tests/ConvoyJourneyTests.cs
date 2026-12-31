using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ARO.NetCore;
using Xunit;

/// <summary>A convoy goes from city to city by road (GameFlowJourney): it comes into the next map as a row, and every road has room for the longest one.</summary>
public class ConvoyJourneyTests
{
    [Fact]
    public void AConvoyOfEightComesInByEveryRoadAsARow()
    {
        var net = new RoadNetwork(JsonSerializer.Deserialize<RoadNetworkData>(File.ReadAllText(Fx.Path("road_network.json")), Fx.Opt)); var maps = new HashSet<string>(); foreach (var l in net.Data.links) { maps.Add(l.a.route); maps.Add(l.b.route); }
        foreach (var id in maps)
        {
            Assert.True(DriveRegions.Known(id) && RoomPlan.World(RoomPlan.Drive, id) != null, id + ": a convoy cannot choose it"); var m = RouteModel.Build(JsonSerializer.Deserialize<RouteSpec>(File.ReadAllText(Fx.Path(id + ".route.json")), Fx.Opt));
            foreach (var g in net.GatesOf(id))
            {
                V3 was = default; for (int slot = 0; slot < 8; slot++)
                {
                    var p = GatePlace.Of(m, g, slot * RoomPlan.SlotGapM); Assert.True(p != null, g.Link.id); var at = p.ArriveAt; Assert.True((at.X - p.At.X) * p.Out.X + (at.Z - p.At.Z) * p.Out.Z < 0f, g.Link.id + ": outside the map");
                    if (slot > 0) { float d = (float)Math.Sqrt((at.X - was.X) * (at.X - was.X) + (at.Z - was.Z) * (at.Z - was.Z)); Assert.True(d > RoomPlan.SlotGapM * 0.7f && d < RoomPlan.SlotGapM * 1.4f, $"{g.Link.id} into {id}, car {slot + 1}: {d:0.0} m behind the next"); }
                    was = at;
                }
            }
        }
    }
}
