using System;

namespace ARO.NetCore
{
    /// <summary>
    /// What makes two people of the street with the same dress look different, and what makes them move smoothly: a shade of cloth and a height of their own, and the place between two of the stored poses.
    /// It only changes how a person is drawn; who stands or walks where stays with CrowdPlanner. Everything follows from the person, so every player sees the same people.
    /// </summary>
    public static class CrowdLook
    {
        /// <summary>Shades a cloth can be dyed or washed to (multiplied with its painted colours, so white cloth takes the shade and dark cloth hardly changes).</summary>
        public static readonly float[][] Shades =
        {
            new[] { 1f, 1f, 1f }, new[] { 1f, 0.96f, 0.86f }, new[] { 0.86f, 0.94f, 1f }, new[] { 0.88f, 1f, 0.90f }, new[] { 1f, 0.89f, 0.88f }, new[] { 0.94f, 0.88f, 0.78f }, new[] { 0.86f, 0.86f, 0.88f }, new[] { 0.94f, 0.88f, 1f },
        };

        /// <summary>A number that stays with the person: from where they are planned, not from where they are now.</summary>
        public static int Of(CrowdAgent a) { var p = a.Anchor; unchecked { return (int)Math.Round(p.X * 10f) * 73856093 ^ (int)Math.Round(p.Z * 10f) * 19349663 ^ a.Design * 83492791 ^ (int)Math.Round(a.Offset * 100f) * 2654435; } }

        static float Pick(int who, int salt) { unchecked { uint h = (uint)(who * 374761393 + salt * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f; } }

        /// <summary>The person's shade of cloth: one of Shades, a little lighter or darker.</summary>
        public static void Cloth(int who, out float r, out float g, out float b)
        {
            var s = Shades[Math.Min(Shades.Length - 1, (int)(Pick(who, 1) * Shades.Length))]; float k = 0.84f + 0.16f * Pick(who, 2); r = s[0] * k; g = s[1] * k; b = s[2] * k;
        }

        /// <summary>The person's height against the figure's: grown-ups within 4 percent, children (of several ages) within 9.</summary>
        public static float Height(int who, bool child) { float span = child ? 0.09f : 0.04f; return 1f + (Pick(who, 3) * 2f - 1f) * span; }

        /// <summary>How far (0..1) the person is from the stored pose `frame` (CrowdAgent.At) to the one after it, `next`.</summary>
        public static float Between(CrowdAgent a, double t, int frame, out int next)
        {
            if (frame >= PeopleKit.WalkFrames)
            {
                int i = frame - PeopleKit.WalkFrames; next = PeopleKit.WalkFrames + (i + 1) % PeopleKit.IdleFrames; if (a.Walks) { next = frame; return 0f; }        // waiting to go: still
                double u = (t * 0.22 + a.Offset) % 1.0; if (u < 0) u += 1.0; u = u * PeopleKit.IdleFrames - i; return u <= 0 ? 0f : (u >= 1 ? 1f : (float)u);
            }
            next = (frame + 1) % PeopleKit.WalkFrames; double d; float L = a.Length; if (a.Once) d = (t - a.T0) * a.Speed; else { d = (t * a.Speed + a.Offset) % (2.0 * L); if (d < 0) d += 2.0 * L; }
            double ph = (d / (a.Child ? 0.95 : 1.4)) % 1.0 * PeopleKit.WalkFrames - frame; return ph <= 0 ? 0f : (ph >= 1 ? 1f : (float)ph);
        }
    }
}
