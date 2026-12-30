namespace ARO.NetCore
{
    /// <summary>
    /// Where big motorcycles are not allowed (owner, 27 December 2026: "The only electric motorcycle are in Yola, because big ones for security purpose is not allowed", and past the bridge there are many, as in other cities).
    /// A route names the land outlines that are closed to them (RouteSpec.electricOnlyLand); on the bridge and beyond it every motorcycle may drive.
    /// </summary>
    public static class MotorcycleRules
    {
        /// <summary>True where only small electric motorcycles may drive or stand.</summary>
        public static bool ElectricOnly(RouteSpec spec, float x, float z)
        {
            var closed = spec != null ? spec.electricOnlyLand : null; if (closed == null || closed.Length == 0 || spec.water == null || spec.water.land == null) return false;
            foreach (int i in closed) if (i >= 0 && i < spec.water.land.Length && spec.water.land[i] != null && Inside(spec.water.land[i].xz, x, z)) return true;
            return false;
        }

        static bool Inside(float[] p, float x, float z)
        {
            bool hit = false; if (p == null) return false; int n = p.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++) { float ax = p[i * 2], az = p[i * 2 + 1], bx = p[j * 2], bz = p[j * 2 + 1]; if ((az > z) != (bz > z) && x < (bx - ax) * (z - az) / (bz - az) + ax) hit = !hit; }
            return hit;
        }
    }
}
