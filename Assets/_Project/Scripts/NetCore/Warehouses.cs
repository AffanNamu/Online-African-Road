using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>One open job as the driver of an empty head sees it: where its cargo lies and what it asks for. `Index` is its place in the list it came from.</summary>
    public struct WarehouseJob { public int Index; public string Place, Slug, Cargo, Image, To, Note; public double X, Z, Km; public long Reward; public bool Eligible; }

    /// <summary>A place where cargo waits, with the jobs that start there, the best paid first.</summary>
    public sealed class Warehouse { public string Slug, Name; public double X, Z; public float AwayM; public readonly List<WarehouseJob> Jobs = new List<WarehouseJob>(); }

    /// <summary>
    /// A head alone may go to any warehouse near it and pick a job on the spot (WarehouseStop shows it). The jobs, their rewards and whether this player may take one are the server's, as on the Jobs page; here they are only sorted by place and distance.
    /// </summary>
    public static class Warehouses
    {
        /// <summary>How near the truck has to stand for the job list to open, how slow, and how far away a warehouse is still "nearby".</summary>
        public const float StopM = 45f, StopKmh = 6f, NearbyM = 12000f;
        public const int ShownJobs = 3;

        /// <summary>The warehouses within `mostM` of (x, z), nearest first. Jobs the player may not take are left out, and so is a warehouse that has no other.</summary>
        public static List<Warehouse> Near(IEnumerable<WarehouseJob> jobs, double x, double z, float mostM = NearbyM)
        {
            var by = new Dictionary<string, Warehouse>(StringComparer.Ordinal); var l = new List<Warehouse>(); if (jobs == null) return l;
            foreach (var j in jobs)
            {
                if (!j.Eligible || double.IsNaN(j.X) || double.IsNaN(j.Z)) continue; double d = Math.Sqrt((j.X - x) * (j.X - x) + (j.Z - z) * (j.Z - z)); if (d > mostM) continue; string key = string.IsNullOrEmpty(j.Slug) ? (j.Place ?? "") + "@" + Math.Round(j.X) + "," + Math.Round(j.Z) : j.Slug;
                if (!by.TryGetValue(key, out var w)) { by[key] = w = new Warehouse { Slug = j.Slug, Name = string.IsNullOrEmpty(j.Place) ? "Warehouse" : j.Place, X = j.X, Z = j.Z, AwayM = (float)d }; l.Add(w); }
                w.Jobs.Add(j);
            }
            foreach (var w in l) w.Jobs.Sort((a, b) => a.Reward != b.Reward ? b.Reward.CompareTo(a.Reward) : a.Index.CompareTo(b.Index));
            l.Sort((a, b) => a.AwayM != b.AwayM ? a.AwayM.CompareTo(b.AwayM) : string.CompareOrdinal(a.Name, b.Name)); return l;
        }

        /// <summary>"850 m", "2.4 km".</summary>
        public static string Away(float m) => m < 950f ? (Math.Max(0, (int)Math.Round(m / 10f)) * 10) + " m" : (m / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km";

        /// <summary>In words where it lies, from the bearing to it (degrees against the truck's nose, right positive).</summary>
        public static string Where(float bearingDeg) { float a = Math.Abs(bearingDeg); return a < 25f ? "ahead" : a > 150f ? "behind you" : bearingDeg > 0f ? "to the right" : "to the left"; }
    }
}
