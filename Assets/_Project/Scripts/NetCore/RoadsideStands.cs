using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ARO.NetCore
{
    /// <summary>The stand of a vulcaniser, the man who mends tyres beside the road: where it is, and which way it looks (degrees, 0 = +z: to the road).</summary>
    public sealed class RoadsideStand
    {
        public const string Model = "stand_tyres_01"; public const float Width = 3.5f, Depth = 2.75f;
        /// <summary>The middle of its ground, at the height of the ground.</summary>
        public V3 At; public float YawDeg; public string Corridor;
        /// <summary>A place of the stand: metres to the right of somebody who stands in it and looks to the road, and metres towards the road.</summary>
        public V3 Place(float right, float ahead) { double r = YawDeg * Math.PI / 180.0; float s = (float)Math.Sin(r), c = (float)Math.Cos(r); return new V3(At.X + right * c + ahead * s, At.Y, At.Z - right * s + ahead * c); }
        /// <summary>Where the model's own middle is: its things reach further to the back than to the front.</summary>
        public V3 Origin => Place(-0.29f, 0.32f);
        /// <summary>Where the man stands: behind his bench.</summary>
        public V3 Man => Place(0.03f, -0.03f);
        public bool Holds(float x, float z, float room) { double r = YawDeg * Math.PI / 180.0; float s = (float)Math.Sin(r), c = (float)Math.Cos(r), dx = x - At.X, dz = z - At.Z; return Math.Abs(dx * c - dz * s) < Width * 0.5f + room && Math.Abs(dx * s + dz * c) < Depth * 0.5f + room; }
    }

    /// <summary>
    /// Where the tyre menders stand (owner's directive of 2026-12-27, section I: life beside the roads): behind the walkway of a town's streets, on the wide roads every few hundred metres and here and there in a small street, on free and level ground, looking to the
    /// road. Follows from the map alone, so every player sees the same ones; a stand belongs to the one piece of the map that holds it. No prop of the map is moved for it.
    /// </summary>
    public static class RoadsideStands
    {
        const float Every = 260f;
        sealed class Wish { public CrowdPlanner.Stretch On; public float A; public float X, Z; }
        static readonly ConditionalWeakTable<RouteModel, List<Wish>> _wishes = new ConditionalWeakTable<RouteModel, List<Wish>>();
        static List<Wish> Wishes(RouteModel m) => _wishes.GetValue(m, model =>
        {
            var l = new List<Wish>(); foreach (var st in CrowdPlanner.Stretches(model))
                for (float a = Every * Mathx.Hash01(model.Spec.seed ^ st.Key, (int)st.S0, 211); a < st.Length; a += Every) { if (st.Length < 40f) break; bool wide = st.C.SectionAt(st.S0 + a).PavedHalfWidth >= 6f; if (Mathx.Hash01(model.Spec.seed ^ st.Key, (int)(st.S0 + a), 223) > (wide ? 0.60f : 0.10f)) continue;      // most of them on the wide roads, where the vehicles are
                    var p = st.Slice(a, a, 4f); if (p.Length > 0) l.Add(new Wish { On = st, A = a, X = p[0].X, Z = p[0].Z }); }
            return l;
        });

        /// <summary>The stands of one piece of the map. `instances` are its placed props.</summary>
        public static List<RoadsideStand> PlaceChunk(RouteModel m, IList<PropInstance> instances, Func<string, PropDef> lookup, float minX, float minZ, float maxX, float maxZ)
        {
            var res = new List<RoadsideStand>(); foreach (var w in Wishes(m))
            {
                if (w.X < minX || w.X >= maxX || w.Z < minZ || w.Z >= maxZ) continue;
                for (int k = 0; k <= 24; k++)
                {   // from the wished place outwards, 3 m at a time, to either side
                    float a = w.A + (k % 2 == 0 ? 1f : -1f) * ((k + 1) / 2) * 3f; if (a < 6f || a > w.On.Length - 6f) continue; RoadsideStand s = null; for (float gap = 1.5f; gap < 4f && s == null; gap += 1.2f) s = Try(m, w.On, a, gap, instances, lookup, minX, minZ, maxX, maxZ); if (s == null) continue;
                    bool close = false; foreach (var o in res) if ((o.At.X - s.At.X) * (o.At.X - s.At.X) + (o.At.Z - s.At.Z) * (o.At.Z - s.At.Z) < 60f * 60f) close = true; if (!close) res.Add(s); break;
                }
            }
            return res;
        }

        static RoadsideStand Try(RouteModel m, CrowdPlanner.Stretch st, float a, float gap, IList<PropInstance> instances, Func<string, PropDef> lookup, float minX, float minZ, float maxX, float maxZ)
        {
            float s = st.S0 + a; st.C.Spline.FrameAt(s, out var p, out _, out var right); float walk = st.C.SectionAt(s).Spec.sidewalkWidth, lat = CrowdPlanner.WalkwayLat(st.C, s, st.Side) + st.Side * (walk * 0.5f + gap + RoadsideStand.Depth * 0.5f), x = p.X + right.X * lat, z = p.Z + right.Z * lat;
            // `gap`: past the shallow ditch behind the walkway
            const float edge = 20f;      // what stands or walks in the next piece of the map is not known here, and may reach over
            if (x < minX + edge || x > maxX - edge || z < minZ + edge || z > maxZ - edge) return null;
            var o = new RoadsideStand { At = new V3(x, m.GroundHeight(x, z, p.Y), z), YawDeg = (float)(Math.Atan2(-st.Side * right.X, -st.Side * right.Z) * 180.0 / Math.PI), Corridor = st.Corridor }; float lo = 1e9f, hi = -1e9f;
            for (int i = 0; i <= 4; i++) for (int j = 0; j <= 4; j++)
            {
                var q = o.Place((i / 4f - 0.5f) * RoadsideStand.Width, (j / 4f - 0.5f) * RoadsideStand.Depth); if (!CrowdPlanner.OffRoad(m, q.X, q.Z, 0.4f)) return null; float y = m.GroundHeight(q.X, q.Z, p.Y); if (y < lo) lo = y; if (y > hi) hi = y; if (hi - lo > 0.30f) return null;
            }
            foreach (var i in instances)
            {
                float dx = i.Pos.X - x, dz = i.Pos.Z - z; if (dx * dx + dz * dz > 60f * 60f) continue; var d = lookup(i.Prop); float w = d == null ? 0.4f : Math.Max(0.4f, d.widthM * i.Scale), dep = d == null ? 0.4f : Math.Max(0.4f, d.depthM * i.Scale);
                if (Meets(o, i.Pos.X, i.Pos.Z, i.YawDeg, w * 0.5f + 0.3f, dep * 0.5f + 0.3f)) return null;
            }
            o.At = new V3(x, (lo + hi) * 0.5f, z); return o;
        }

        /// <summary>Whether the stand's ground meets a turned rectangle (half sizes w and d): two rectangles are apart when one of their four sides' directions separates them.</summary>
        static bool Meets(RoadsideStand s, float x, float z, float yaw, float w, float d)
        {
            double a = s.YawDeg * Math.PI / 180.0, b = yaw * Math.PI / 180.0; float ax = (float)Math.Cos(a), az = (float)-Math.Sin(a), bx = (float)Math.Cos(b), bz = (float)-Math.Sin(b), dx = x - s.At.X, dz = z - s.At.Z, W = RoadsideStand.Width * 0.5f, D = RoadsideStand.Depth * 0.5f;
            bool Apart(float ux, float uz) => Math.Abs(dx * ux + dz * uz) > W * Math.Abs(ax * ux + az * uz) + D * Math.Abs(-az * ux + ax * uz) + w * Math.Abs(bx * ux + bz * uz) + d * Math.Abs(-bz * ux + bx * uz);
            return !(Apart(ax, az) || Apart(-az, ax) || Apart(bx, bz) || Apart(-bz, bx));
        }
    }

    /// <summary>What a tyre mender beside the road can do for a vehicle that stops there (Game: TyreStop). The price and what is worn come from the server.</summary>
    public static class TyreMender
    {
        public const float StopKmh = 3f, Reach = 11f;
        /// <summary>Tyres with less wear than this are as good as new (the server's service_from_pct).</summary>
        public const double FromPct = 5.0;
        public const string Paying = "Tyre repair  ·  Changing the tyres...";
        /// <summary>A vehicle at the kerb, before the stand or a little past it.</summary>
        public static bool Beside(RoadsideStand s, float x, float z) { float dx = x - s.At.X, dz = z - s.At.Z; return dx * dx + dz * dz < Reach * Reach; }
        public static string Prompt(double worn, long cost, string key) => worn < FromPct ? "Tyre repair  ·  Your tyres are good" : $"Tyre repair  ·  {Math.Round(worn).ToString("0", System.Globalization.CultureInfo.InvariantCulture)}% worn  ·  {key}  New tyres {GarageRules.Naira(cost)}";
    }
}
