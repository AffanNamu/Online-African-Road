using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>A road that runs on: `metres` of it lie beyond the place where a player leaves the map, so nobody ever sees where it is cut off.</summary>
    [Serializable] public class RunOnSpec { public string corridor = "", end = "start"; public float metres = 600f; }

    /// <summary>
    /// The ends of the roads of a map, and the way back onto a road (owner report 27 December 2026: the drive in Lagos began on the cut end of the Third Mainland Bridge and the car fell into the lagoon).
    /// The drive starts well inside; a run-on end is closed by a wall before the cut; a car in the water is put back on the nearest road.
    /// </summary>
    public static class RoadEnds
    {
        /// <summary>A drive never starts nearer to the end of the road than this, and a car put back on the road stands at least this far from an end.</summary>
        public const float Inside = 60f;
        /// <summary>The wall stands this far before the cut end.</summary>
        public const float WallAt = 24f;

        public static float RunOn(RouteSpec spec, string corridor, bool start)
        {
            foreach (var r in spec.runOn ?? new RunOnSpec[0]) if (r != null && (r.corridor ?? "") == (corridor ?? "") && (r.end != "end") == start) return r.metres;
            return 0f;
        }

        /// <summary>Where a drive starts on the main road when nothing else is asked: inside the map, past the run-on.</summary>
        public static float DriveStart(RouteSpec spec, float length) { float on = RunOn(spec, "", true); return on <= 0f ? 0f : Math.Min(on + 120f, length * 0.5f); }

        public static void Validate(RouteSpec spec, float mainLength, List<string> e)
        {
            foreach (var r in spec.runOn ?? new RunOnSpec[0])
            {
                if (r == null) { e.Add("runOn: an empty entry"); continue; }
                if (r.end != "start" && r.end != "end") e.Add("runOn '" + r.corridor + "': end must be start or end");
                if (!(r.metres >= 100f && r.metres <= 3000f)) e.Add("runOn '" + r.corridor + "': metres must be 100..3000");
                if (string.IsNullOrEmpty(r.corridor)) { if (r.metres > mainLength * 0.4f) e.Add("runOn: longer than 0.4 of the main road"); }
                else if (Array.FindIndex(spec.roads ?? new RoadSpec[0], q => q != null && q.id == r.corridor) < 0) e.Add("runOn: no road '" + r.corridor + "'");
            }
        }

        public struct Wall { public V3 At, Along; public float Half; }
        /// <summary>The walls that close the run-on ends: the middle on the road's surface, the way the wall runs, half its length.</summary>
        public static List<Wall> Walls(RouteModel m)
        {
            var l = new List<Wall>();
            foreach (var r in m.Spec.runOn ?? new RunOnSpec[0])
            {
                var c = string.IsNullOrEmpty(r.corridor) ? m.Main : m.CorridorById(r.corridor); if (c == null) continue;
                c.Spline.FrameAt(r.end == "end" ? c.Length - WallAt : WallAt, out var p, out _, out var right); l.Add(new Wall { At = p, Along = right, Half = c.MaxFormationHalf + 1f });
            }
            return l;
        }

        /// <summary>Is a car at this point in the water? Not on a bridge above it, and not on the bank.</summary>
        public static bool InWater(RouteModel m, V3 at) { var w = m.Terrain.Water; return w != null && at.Y < w.Spec.level - 0.25f && w.Shore(at.X, at.Z) < 0f; }

        /// <summary>
        /// The place on the nearest road for a car that left it: in the lane that leads its way, inside the map. Looks out to `reach` metres; false when no road is that near.
        /// </summary>
        public static bool BackOnRoad(RouteModel m, V3 at, float fx, float fz, float reach, out V3 place, out V3 facing)
        {
            place = at; facing = new V3(fx, 0f, fz); RoadCorridor best = null; float bestD = reach, bestS = 0f;
            foreach (var c in m.AllCorridors)
            {
                if (c.IsRing || c.Length < 2f * Inside + 10f) continue;
                if (!c.Spline.Nearest(at.X, at.Z, bestD, out float s, out _, out float d) || d >= bestD) continue; bestD = d; best = c; bestS = s;
            }
            if (best == null) return false; string id = best.IsMain ? "" : best.Id;
            float lo = RunOn(m.Spec, id, true) + Inside, hi = best.Length - RunOn(m.Spec, id, false) - Inside; if (hi < lo) lo = hi = best.Length * 0.5f; bestS = Mathx.Clamp(bestS, lo, hi);
            best.Spline.FrameAt(bestS, out var p, out var f, out var right); int way = f.X * fx + f.Z * fz >= 0f ? 1 : -1; float lane = 2f;
            for (int turn = 0; turn < 2; turn++, way = -way)                  // a one-way road has lanes for one way only
            {
                float near = float.MaxValue; foreach (var x in best.SectionAt(bestS).LaneCentres) if (x * way > 0.1f && x * way < near) near = x * way;
                if (near < float.MaxValue) { lane = near; break; }
            }
            place = p + right * (lane * way); float l = Math.Max(1e-4f, (float)Math.Sqrt(f.X * f.X + f.Z * f.Z)); facing = new V3(f.X / l * way, 0f, f.Z / l * way); return true;
        }
    }
}
