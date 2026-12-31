using System;

namespace ARO.NetCore
{
    /// <summary>
    /// Where the drops of a roundabout's fountain leave the stone, how fast, and how long they fall (metres and seconds, y up, from the middle of the piece at its foot). The heights are those of the models in
    /// tools/blender/lagos_kit/roundabout.py: a pool 8 m in radius with three bowls and eight nozzles; three calabashes over a pool of 7.4 m.
    /// </summary>
    public static class FountainJets
    {
        public const float Gravity = 9.81f, MeanLife = 0.95f, Pool = 0.72f, PoolRadius = 8f, CalabashPool = 0.61f, CalabashRadius = 7.4f;
        const float Tau = (float)(2.0 * Math.PI);

        /// <summary>Drop number n: the same n always gives the same drop.</summary>
        public static void Drop(bool calabash, uint n, out V3 from, out V3 speed, out float life)
        {
            float a = Mathx.Hash01(71, (int)n, 1), b = Mathx.Hash01(71, (int)n, 2), c = Mathx.Hash01(71, (int)n, 3);
            if (calabash)
            {   // out of the three mouths and down into the pool, a stream as wide as the mouth. The models face the other way round from the plan (their front is -z), so the mouths lie half a turn on
                float q = Tau * (n % 3) / 3f + 0.5f + (float)Math.PI, cx = (float)Math.Cos(q), cz = (float)Math.Sin(q), side = (a - 0.5f) * 0.9f, v = 0.9f + 0.5f * b;
                from = new V3(cx * 3.75f - cz * side, 3.55f + 0.18f * c, cz * 3.75f + cx * side); speed = new V3(cx * v, -0.2f, cz * v); life = Fall(from.Y, speed.Y, CalabashPool); return;
            }
            int kind = (int)(n % 10);
            if (kind < 3)
            {   // the jet at the top: up and a little outwards, falling round the highest bowl
                float q = Tau * a, v = 0.25f + 0.75f * b; from = new V3(0f, 7.7f, 0f); speed = new V3((float)Math.Cos(q) * v, 3.4f + 0.9f * c, (float)Math.Sin(q) * v); life = Fall(from.Y, speed.Y, v > 0.55f ? 5.1f : 6.7f); return;
            }
            if (kind < 7)
            {   // over the rims of the three bowls, each into the one below
                int bowl = kind == 3 ? 0 : kind == 4 ? 1 : 2; float r = bowl == 0 ? 1.12f : bowl == 1 ? 2.02f : 3.12f, y = bowl == 0 ? 6.78f : bowl == 1 ? 5.28f : 3.48f, to = bowl == 0 ? 5.2f : bowl == 1 ? 3.4f : Pool, q = Tau * a, v = 0.25f + 0.25f * b;
                from = new V3((float)Math.Cos(q) * r, y, (float)Math.Sin(q) * r); speed = new V3((float)Math.Cos(q) * v, 0f, (float)Math.Sin(q) * v); life = Fall(y, 0f, to); return;
            }
            {   // the eight nozzles in the pool throw an arch inwards
                float q = Tau * (n / 10 % 8) / 8f, cx = (float)Math.Cos(q), cz = (float)Math.Sin(q), up = 5.4f + 0.3f * b, v = 2.0f + 0.25f * c; from = new V3(cx * 6.1f, 1.3f, cz * 6.1f); speed = new V3(-cx * v, up, -cz * v); life = Fall(from.Y, up, Pool);
            }
        }

        /// <summary>Seconds until something thrown up with speed v at height y is down at height `to`.</summary>
        static float Fall(float y, float v, float to) => (v + (float)Math.Sqrt(Math.Max(0f, v * v + 2f * Gravity * (y - to)))) / Gravity;
    }
}
