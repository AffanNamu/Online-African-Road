using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using ARO.NetCore;
using Xunit;

/// <summary>Oil, brakes and tyres: worn by distance, felt late and slowly, the same lives on the server and in the game.</summary>
public class VehicleWearTests
{
    [Fact]
    public void EachPartWearsOutAfterItsOwnLife()
    {
        foreach (var p in VehicleWear.All) { var w = new VehicleWear(); for (int i = 0; i < 1000; i++) w.Drive(VehicleWear.LifeKm(p) / 2000f); Assert.InRange(w.Of(p), 49.5f, 50.5f); w.Drive(5000f); Assert.Equal(100f, w.Of(p)); }
        var bad = new VehicleWear(double.NaN, -5, 400); Assert.Equal(0f, bad.Oil); Assert.Equal(0f, bad.Brakes); Assert.Equal(100f, bad.Tyres); bad.Drive(float.NaN); bad.Drive(-10f); Assert.Equal(0f, bad.Oil);
    }

    [Fact]
    public void NothingIsFeltUntilAPartIsReallyWorn()
    {
        var w = new VehicleWear(VehicleWear.Feels, VehicleWear.Feels, VehicleWear.Feels); Assert.Equal(1f, w.Power); Assert.Equal(1f, w.Braking); Assert.Equal(1f, w.Grip(1f)); Assert.Equal(1f, w.Grip(0.7f)); Assert.Null(w.DuePart);
        float power = 1f, brake = 1f, grip = 1f;
        for (float x = VehicleWear.Feels; x <= 100f; x += 1f)
        {
            w = new VehicleWear(x, x, x); Assert.InRange(power - w.Power, 0f, 0.011f); Assert.InRange(brake - w.Braking, 0f, 0.011f); Assert.InRange(grip - w.Grip(1f), 0f, 0.011f); power = w.Power; brake = w.Braking; grip = w.Grip(1f);
        }
        Assert.InRange(power, 0.75f, 0.9f); Assert.InRange(brake, 0.55f, 0.75f); Assert.InRange(grip, 0.75f, 0.9f);      // worn out is bad, and still drives to the garage
    }

    [Fact]
    public void WornTyresAreWorseInTheRain()
    {
        var w = new VehicleWear(0, 0, 100); float dry = 1f - w.Grip(1f), wet = 1f - w.Grip(0.7f); Assert.InRange(wet / dry, 1.95f, 2.05f); Assert.InRange(w.Grip(0f), 0.5f, 1f);
        Assert.Equal(1f, new VehicleWear(100, 100, 0).Grip(0.7f));
    }

    [Fact]
    public void TheDriverIsToldOfTheMostWornPart()
    {
        Assert.Equal(WearPart.Tyres, new VehicleWear(86, 0, 95).DuePart); Assert.Equal(WearPart.Oil, new VehicleWear(100, 100, 100).DuePart); Assert.Null(new VehicleWear(84, 84, 84).DuePart);
        foreach (var p in VehicleWear.All) { Assert.Contains("Garage", VehicleWear.Tell(p)); Assert.False(string.IsNullOrEmpty(VehicleWear.Name(p))); }
        Assert.Equal("Service", GarageRules.ServiceLabel(false, true, 5)); Assert.Equal("No service needed", GarageRules.ServiceLabel(true, false, 0)); Assert.Contains("957", GarageRules.ServiceLabel(true, true, 957));
    }

    static string Here([System.Runtime.CompilerServices.CallerFilePath] string f = "") => f;

    [Fact]
    public void TheServerKnowsTheSameLives()
    {
        var d = new DirectoryInfo(Path.GetDirectoryName(Here())); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "supabase", "migrations"))) d = d.Parent; Assert.NotNull(d);
        string sql = File.ReadAllText(Path.Combine(d.FullName, "supabase", "migrations", "20261231000001_vehicle_service.sql"));
        foreach (var p in VehicleWear.All)
        {
            var m = Regex.Match(sql, "'wear_" + VehicleWear.Key(p) + @"_km',\s*(\d+)"); Assert.True(m.Success); Assert.Equal(VehicleWear.LifeKm(p), float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)); Assert.Contains("'" + VehicleWear.Key(p) + "', v." + VehicleWear.Key(p) + "_at_km", sql);
        }
    }
}
