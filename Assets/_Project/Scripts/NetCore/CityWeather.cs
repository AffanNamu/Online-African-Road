using System;

namespace ARO.NetCore
{
    // The weather of each city, by the calendar and the clock. No download and no server: every player works the same weather out of the same time (UTC), so two players in one street see the same rain.
    // The seasons are Nigeria's own: the coast is wet from March to November with a short dry break in August, the middle from April to October, the far north only from June to September; from November to
    // March the harmattan brings dust from the desert, strongest in the north. The shares below are design values that follow that calendar, not measurements.
    // Rain comes in spells of 20 minutes with a soft start and end. The south keeps a small chance all year (it does rain there in December); the north's dry season is dry, but dusty.
    public static class CityWeather
    {
        public struct State { public float Rain, Cloud, Dust; }

        public sealed class Climate { public string Name; public float[] Wet = new float[12], Dust = new float[12]; }

        // share of the time with rain, and strength of the harmattan dust, January .. December
        static readonly Climate Coast = new Climate { Name = "coast", Wet = new[] { .06f, .08f, .14f, .20f, .28f, .36f, .30f, .20f, .30f, .26f, .12f, .06f }, Dust = new[] { .25f, .15f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, .20f } };
        static readonly Climate Delta = new Climate { Name = "delta", Wet = new[] { .09f, .12f, .20f, .26f, .32f, .38f, .40f, .36f, .40f, .34f, .18f, .09f }, Dust = new[] { .15f, .10f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, .10f } };
        static readonly Climate Middle = new Climate { Name = "middle", Wet = new[] { .02f, .03f, .08f, .16f, .24f, .26f, .28f, .32f, .32f, .20f, .04f, .02f }, Dust = new[] { .55f, .40f, .15f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, .15f, .45f } };
        static readonly Climate Plateau = new Climate { Name = "plateau", Wet = new[] { 0f, .01f, .06f, .16f, .28f, .30f, .36f, .36f, .28f, .10f, .01f, 0f }, Dust = new[] { .60f, .45f, .20f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, .25f, .55f } };
        static readonly Climate North = new Climate { Name = "north", Wet = new[] { 0f, 0f, .02f, .06f, .14f, .20f, .28f, .32f, .20f, .04f, 0f, 0f }, Dust = new[] { .85f, .75f, .45f, .10f, 0f, 0f, 0f, 0f, 0f, .10f, .45f, .80f } };

        /// <summary>The climate of a route, or null for a road that has none yet: its weather stays clear, as before.</summary>
        public static Climate Of(string routeId)
        {
            if (string.IsNullOrEmpty(routeId)) return null;
            if (routeId.StartsWith("ng-lagos", StringComparison.Ordinal)) return Coast;
            if (routeId.StartsWith("ng-portharcourt", StringComparison.Ordinal)) return Delta;
            if (routeId.StartsWith("ng-abuja", StringComparison.Ordinal) || routeId.StartsWith("ng-ibadan", StringComparison.Ordinal) || routeId.StartsWith("ng-lokoja", StringComparison.Ordinal)) return Middle;
            if (routeId.StartsWith("ng-jos", StringComparison.Ordinal)) return Plateau;
            foreach (var n in new[] { "ng-kano", "ng-kaduna", "ng-yola", "ng-mubi", "ng-jalingo" }) if (routeId.StartsWith(n, StringComparison.Ordinal)) return North;
            return null;
        }

        public const double SpellSeconds = 1200, ChangeSeconds = 240, DustSeconds = 21600;

        /// <summary>The weather over a route at a moment (UTC).</summary>
        public static State At(string routeId, DateTime utc)
        {
            var c = Of(routeId); if (c == null) return default(State);
            double t = (utc - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; int seed = Seed(c.Name);
            int k = (int)Math.Floor(t / SpellSeconds); float w = Ease((float)((t - k * SpellSeconds) / ChangeSeconds));
            var a = Spell(c, seed, k - 1); var b = Spell(c, seed, k);
            int d = (int)Math.Floor(t / DustSeconds); float v = Ease((float)((t - d * DustSeconds) / DustSeconds));
            float dust = Mix(Dust(c, seed, d - 1), Dust(c, seed, d), v), rain = Mix(a.Rain, b.Rain, w);
            return new State { Rain = rain, Cloud = Mix(a.Cloud, b.Cloud, w), Dust = dust * (1f - rain) };      // the rain washes the dust out of the air
        }

        static State Spell(Climate c, int seed, int k)
        {
            float wet = c.Wet[Month(k * SpellSeconds)], u = Mathx.Hash01(seed, k, 11), s = Mathx.Hash01(seed, k, 23);
            if (u < wet) return new State { Rain = 0.35f + 0.6f * s, Cloud = 0.9f };
            return new State { Cloud = u < wet * 2.5f + 0.08f ? 0.45f + 0.4f * s : 0.15f * s };                   // clouds stand round the rainy spells more often than on a dry day
        }

        static float Dust(Climate c, int seed, int d) => c.Dust[Month(d * DustSeconds)] * (0.35f + 0.65f * Mathx.Hash01(seed, d, 37));

        static int Month(double seconds) => new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(seconds).Month - 1;
        static int Seed(string name) { int h = 17; foreach (char ch in name) h = (h * 31 + ch) & 0xffffff; return h; }
        static float Ease(float t) { t = t < 0f ? 0f : t > 1f ? 1f : t; return t * t * (3f - 2f * t); }
        static float Mix(float a, float b, float t) => a + (b - a) * t;

        /// <summary>The colour of the dust in full daylight: the pale tan of the harmattan.</summary>
        public static readonly Rgb DustColour = new Rgb(0.80f, 0.71f, 0.56f);

        /// <summary>The dust's own part of the haze density (exponential squared): at full strength a house 700 m away is just a shape.</summary>
        public static float DustDensity(float dust) => 0.0019f * (dust < 0f ? 0f : dust > 1f ? 1f : dust);

        /// <summary>Puts the dust into the light of the moment: a pale tan haze and a weaker, warmer sun. 0 changes nothing.</summary>
        public static void Tint(LightingState st, float dust)
        {
            if (dust <= 0f) return; if (dust > 1f) dust = 1f;
            var c = DustColour * (0.08f + 0.92f * st.Day);
            st.FogColor = Rgb.Lerp(st.FogColor, c, 0.85f * dust);
            st.SunIntensity *= 1f - 0.28f * dust; st.SunColor = Rgb.Lerp(st.SunColor, new Rgb(1f, 0.90f, 0.72f), 0.5f * dust);
        }
    }
}
