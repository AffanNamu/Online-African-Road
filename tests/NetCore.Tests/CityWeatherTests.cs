using System;
using System.Linq;
using ARO.NetCore;
using Xunit;

public class CityWeatherTests
{
    static DateTime T(int month, double hours) => new DateTime(2027, month, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(hours);
    static float RainShare(string route, int month) => Enumerable.Range(0, 28 * 72).Count(i => CityWeather.At(route, T(month, i / 3.0 + 0.2)).Rain > 0.3f) / (28f * 72f);
    static float DustMean(string route, int month) => Enumerable.Range(0, 28 * 8).Average(i => CityWeather.At(route, T(month, i * 3)).Dust);

    [Fact] public void EveryCityHasAClimateAndAnUnknownRoadStaysClear()
    {
        foreach (var id in new[] { "ng-lagos-island", "ng-lagos-victoria", "ng-lagos-apapa", "ng-abuja-central", "ng-kaduna-city", "ng-lokoja-city", "ng-yola-city", "ng-mubi-city", "ng-jos-city", "ng-ibadan-city", "ng-jalingo-city", "ng-portharcourt-city", "ng-kano-city" })
            Assert.NotNull(CityWeather.Of(id));
        var s = CityWeather.At("some-other-road", T(7, 5)); Assert.True(s.Rain == 0f && s.Cloud == 0f && s.Dust == 0f); Assert.Null(CityWeather.Of(null));
    }

    [Fact] public void TheSeasonsAreNigerias()
    {
        Assert.True(RainShare("ng-lagos-island", 6) > 0.25f && RainShare("ng-lagos-island", 12) > 0.01f);      // the coast: heavy in June, a shower now and then in December
        Assert.True(RainShare("ng-kano-city", 8) > 0.2f); Assert.Equal(0f, RainShare("ng-kano-city", 12));       // the north: rain in August, none in December
        Assert.True(DustMean("ng-kano-city", 12) > 0.4f && DustMean("ng-kano-city", 12) > 2f * DustMean("ng-lagos-island", 12)); Assert.Equal(0f, DustMean("ng-kano-city", 8));
    }

    [Fact] public void ItChangesSoftlyAndIsTheSameForEveryPlayer()
    {
        CityWeather.State last = CityWeather.At("ng-portharcourt-city", T(9, 0)); float most = 0f;
        for (int i = 1; i < 6 * 24 * 60; i++)
        {
            var s = CityWeather.At("ng-portharcourt-city", T(9, i / 360.0)); most = Math.Max(most, Math.Max(Math.Abs(s.Rain - last.Rain), Math.Abs(s.Cloud - last.Cloud))); last = s;
            Assert.InRange(s.Rain, 0f, 1f); Assert.InRange(s.Cloud, 0f, 1f); Assert.InRange(s.Dust, 0f, 1f);
        }
        Assert.True(most < 0.08f, $"the weather jumps by {most} in ten seconds");
        Assert.Equal(CityWeather.At("ng-lagos-island", T(6, 7.3)).Rain, CityWeather.At("ng-lagos-apapa", T(6, 7.3)).Rain);     // one Lagos, one weather
    }

    [Fact] public void NoDustLeavesTheLightAlone()
    {
        var a = LightingModel.Evaluate(13f, 0.2f); var b = LightingModel.Evaluate(13f, 0.2f); CityWeather.Tint(b, 0f);
        Assert.Equal(a.FogColor.R, b.FogColor.R); Assert.Equal(a.SunIntensity, b.SunIntensity); Assert.Equal(0f, CityWeather.DustDensity(0f));
        CityWeather.Tint(b, 1f); Assert.True(b.FogColor.R > b.FogColor.B + 0.1f && b.SunIntensity < a.SunIntensity && b.SunIntensity > 0.6f * a.SunIntensity);
    }
}
