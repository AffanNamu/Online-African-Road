using System;

namespace ARO.NetCore
{
    /// <summary>
    /// When the loading map comes up (owner direction of 2026-12-23: "if user have start driving based on some meters, it will now show loading map, so that it will be sharp and it will be render with speed").
    /// A city is driven area by area: everything within `Radius` of the area's centre is made ready behind the loading map, the player drives freely inside it, and when they have come `Metres` from the centre the next area is
    /// loaded round them. The centre lies ahead of the vehicle, so a straight drive goes about Metres + Ahead before the next loading map. Pure arithmetic; tested in AreaPlanTests.
    /// </summary>
    public static class AreaPlan
    {
        /// <summary>A route is driven in areas when its file says so, or when it is a whole city network; a single road never is.</summary>
        public const int CityRoads = 60; public const float DefaultMetres = 1500f, MinMetres = 600f, MaxMetres = 5000f;
        public static float MetresOf(RouteSpec s) => s == null ? 0f : s.areaMetres > 0f ? Mathx.Clamp(s.areaMetres, MinMetres, MaxMetres) : (s.roads != null && s.roads.Length >= CityRoads) ? DefaultMetres : 0f;

        /// <summary>What must be ready round the centre: the drive to the edge of the area and the chunks the streamer keeps ahead of the vehicle there.</summary>
        public static float Radius(float metres, int loadRadiusChunks, float chunkSize) => metres + (loadRadiusChunks + 0.5f) * chunkSize;

        /// <summary>The centre of the next area: ahead of the vehicle along its heading, by a third of the area.</summary>
        public static V3 Centre(V3 pos, float headingX, float headingZ, float metres)
        {
            float l = (float)Math.Sqrt(headingX * headingX + headingZ * headingZ); if (l < 1e-3f) return pos; float k = metres * 0.33f / l; return new V3(pos.X + headingX * k, pos.Y, pos.Z + headingZ * k);
        }

        public static bool Leaves(V3 pos, V3 centre, float metres) { float dx = pos.X - centre.X, dz = pos.Z - centre.Z; return dx * dx + dz * dz > metres * metres; }
    }
}
