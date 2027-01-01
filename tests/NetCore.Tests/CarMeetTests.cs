using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using ARO.NetCore;
using Xunit;

public class CarMeetTests
{
    static DateTime U(int d, int h, int m = 0) => new DateTime(2027, 1, d, h, m, 0, DateTimeKind.Utc);

    static string Here([CallerFilePath] string f = null) => Path.GetDirectoryName(f);

    [Fact] public void ItIsEveryEveningForAnHour()
    {
        var m = CarMeet.Next(U(5, 9)); Assert.Equal(U(5, 19), m.StartUtc); Assert.False(m.On(U(5, 9))); Assert.False(m.Near(U(5, 18, 29))); Assert.True(m.Near(U(5, 18, 30))); Assert.False(m.On(U(5, 18, 59)));
        m = CarMeet.Next(U(5, 19, 59)); Assert.Equal(U(5, 19), m.StartUtc); Assert.True(m.On(U(5, 19, 59))); m = CarMeet.Next(U(5, 20)); Assert.Equal(U(6, 19), m.StartUtc);
    }

    [Fact] public void EveryCityHasItsTurn()
    {
        var week = Enumerable.Range(1, 7).Select(d => CarMeet.Next(U(d, 12)).Route).ToArray(); Assert.Equal(7, week.Distinct().Count()); Assert.Equal(week[0], CarMeet.Next(U(8, 12)).Route);
        Assert.True(CarMeet.Cities.Contains(CarMeet.Next(new DateTime(2026, 12, 20, 1, 0, 0, DateTimeKind.Utc)).Route)); Assert.All(CarMeet.Cities, c => Assert.True(DriveRegions.Known(c)));
    }

    [Fact] public void ThePlayerReadsTheirOwnClock()
    {
        var lagos = TimeSpan.FromHours(1); var m = CarMeet.Next(U(5, 9)); Assert.Equal("Today at 20:00", CarMeet.When(m, U(5, 9), lagos)); Assert.Equal("Now, until 21:00", CarMeet.When(m, U(5, 19, 10), lagos));
        Assert.Equal("Tomorrow at 20:00", CarMeet.When(CarMeet.Next(U(5, 21)), U(5, 21), lagos)); Assert.Equal("Tomorrow at 03:00", CarMeet.When(m, U(5, 9), TimeSpan.FromHours(8)));
    }

    [Fact] public void EveryMeetHasAYardAndARoadThere()
    {
        var net = new RoadNetwork(JsonSerializer.Deserialize<RoadNetworkData>(File.ReadAllText(Fx.Path("road_network.json")), Fx.Opt)); string starts = File.ReadAllText(Path.Combine(Here(), "../../Assets/_Project/Resources/Routes/start_places.json"));
        foreach (var c in CarMeet.Cities)
        {
            Assert.True(starts.Contains("\"route\":\"" + c + "\",\"kind\":\"depot\"")); foreach (var d in CarMeet.Cities) if (c != d) Assert.NotEmpty(net.Way(c, d));
        }
    }
}
