using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>
    /// Street sellers where the traffic waits (owner's directive, 2026-12-27: pedestrians and roadside activity): market women with a basin on the head go up and down beside the line of vehicles before a junction or a
    /// roundabout. When a vehicle stands on the lane at the kerb, one comes to its window, offers what she has, and goes back when it drives or has had enough time. If a car comes at her she runs like everybody else
    /// (CrowdMotion). They are what this player sees and sell nothing for coins. Pure C#; CrowdRenderer draws them, a computer driver's window and the player's are the same to them.
    /// </summary>
    public sealed class Hawkers
    {
        /// <summary>A line of waiting vehicles: the way beside it, from the junction back.</summary>
        public sealed class Place { public V3[] Way; public float[] Along; public int Seed; public float Length => Along[Along.Length - 1]; }
        internal enum Doing { Strolling, Coming, Offering, Leaving }
        public sealed class Seller
        {
            internal Place At; internal Doing Now; internal double Since, Until; internal float Aim, ServedX, ServedZ; internal double ServedAt = -1e9; internal int Seed, Said;
            public CrowdAgent Agent; public bool Offers => Now == Doing.Offering;
        }
        public struct Word { public Seller Who; public string Line; }

        public const int Design = 7, MostSellers = 6; public const float Near = 110f, Gone = 150f, LineLength = 42f, KerbStep = 0.45f;
        const float StrollSpeed = 0.75f, ComeSpeed = 1.55f, Stands = 0.6f;
        public static readonly string[] Lines = { "Pure water! Cold water!", "Plantain chips!", "Fresh groundnut!", "Buy orange!", "Cold drink dey o!" };

        public readonly List<Place> Places = new List<Place>(); public readonly List<Seller> Sellers = new List<Seller>(); public readonly Queue<Word> Words = new Queue<Word>(); public int Offers { get; private set; }
        readonly Func<float, float, float, float> _ground; readonly Random _r; double _nextLook;

        /// <summary>Finds the places where vehicles wait. `ground`: the height at (x, z) near a height; `free`: whether somebody can walk there (beside the road, no wall, no ditch).</summary>
        public Hawkers(TrafficNet net, int seed, Func<float, float, float, float> ground = null, Func<V3, bool> free = null)
        {
            _ground = ground; _r = new Random(seed * 17 + 3); var done = new HashSet<long>(); if (net == null) return;
            foreach (var cn in net.Connectors)
            {
                if (!cn.Yield) continue; var l = net.Lanes[cn.From]; if (l.Kind != NetLaneKind.Road || cn.FromU < LineLength + 12f || !done.Add(l.Index * 10000L + (long)(cn.FromU / 10f))) continue;
                int lanes = TrafficNet.LaneCount(l.Corridor, l.Dir, l.S(cn.FromU - 25f)); if (lanes < 2 && l.Weight < 2f) continue;      // where a real road waits, not at the end of every lane between houses
                var way = new List<V3>(); bool ok = true;
                for (float back = 9f; back <= 9f + LineLength && ok; back += 3.5f)
                {
                    float u = cn.FromU - back, s = l.S(u); net.PoseOn(l, u, lanes - 1, out var p, out var f); float scale = Math.Max(0.5f, l.Corridor.ScaleAt(s)), edge = l.Corridor.SectionAt(s).PavedHalfWidth * scale - Math.Abs(TrafficNet.LateralOf(l.Corridor, l.Dir, s, lanes - 1)) + KerbStep;
                    var q = new V3(p.X + f.Z * edge, p.Y, p.Z - f.X * edge); if (free != null && !free(q)) { ok = way.Count >= 5; break; } if (ground != null) q = new V3(q.X, ground(q.X, q.Z, p.Y), q.Z); way.Add(q);
                }
                if (!ok || way.Count < 5) continue; var along = new float[way.Count]; for (int i = 1; i < along.Length; i++) along[i] = along[i - 1] + Flat(way[i], way[i - 1]); Places.Add(new Place { Way = way.ToArray(), Along = along, Seed = seed * 31 + Places.Count * 7 });
            }
        }

        static float Flat(V3 a, V3 b) { float x = a.X - b.X, z = a.Z - b.Z; return (float)Math.Sqrt(x * x + z * z); }
        static V3 On(Place p, float d) { d = Mathx.Clamp(d, 0f, p.Length); int i = 0; while (i < p.Along.Length - 2 && p.Along[i + 1] < d) i++; float k = (d - p.Along[i]) / Math.Max(0.01f, p.Along[i + 1] - p.Along[i]); var a = p.Way[i]; var b = p.Way[i + 1]; return new V3(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k, a.Z + (b.Z - a.Z) * k); }
        static float Along(Place p, V3 q) { float best = 1e9f, at = 0f; for (int i = 0; i < p.Way.Length; i++) { float d = Flat(p.Way[i], q); if (d < best) { best = d; at = p.Along[i]; } } return at; }

        /// <summary>One moment later. `t` is the crowd's clock, `eye` the camera, `cars` the vehicles near it, `density` 0 to 1 how many people are out at this hour.</summary>
        public void Step(double t, V3 eye, List<CrowdThreat> cars, float density)
        {
            if (Places.Count == 0) return;
            if (t >= _nextLook)
            {
                _nextLook = t + 1.0; for (int i = Sellers.Count - 1; i >= 0; i--) { Where(Sellers[i], t, out var p); if (Flat(p, eye) > Gone) Sellers.RemoveAt(i); }
                if (Sellers.Count < MostSellers && density > 0.3f)
                    foreach (var pl in Places)
                    {
                        float d = Flat(On(pl, pl.Length * 0.5f), eye); if (d > Near || Sellers.Count >= MostSellers) continue; int here = 0; foreach (var s in Sellers) if (s.At == pl) here++; int want = 1 + (Math.Abs(pl.Seed) % 3 == 0 ? 0 : 1); if (here >= want) continue;
                        float at = pl.Length * (0.2f + 0.6f * (float)_r.NextDouble()); if (Flat(On(pl, at), eye) < 40f && t > 5.0 && _begun) continue;      // nobody appears before the driver's eyes
                        int h = pl.Seed * 13 + here * 101 + 5; var s2 = new Seller { At = pl, Seed = h }; s2.Agent = new CrowdAgent { Design = Design, Colourway = Math.Abs(h) % 3, Skin = Math.Abs(h / 3) % 3, Source = "hawker", Offset = Math.Abs(h) % 7 * 0.4f, Wary = true, Spot = On(pl, at) }; Stroll(s2, On(pl, at), t); Sellers.Add(s2);
                    }
                _begun = true;
            }
            for (int i = 0; i < Sellers.Count; i++) One(Sellers[i], t, cars);
        }
        bool _begun;

        static bool Where(Seller s, double t, out V3 pos) { if (s.Agent.At(t, out pos, out _, out _)) return true; pos = s.Agent.Walks ? s.Agent.Path[s.Agent.Path.Length - 1] : s.Agent.Spot; return false; }
        void Go(Seller s, double t, float speed, params V3[] way) { var w = CrowdAgent.Walker(way, speed, 0f); s.Agent.Path = w.Path; s.Agent.Along = w.Along; s.Agent.Speed = speed; s.Agent.Once = true; s.Agent.T0 = t; s.Agent.Lead = 0f; s.Until = t + w.Length / speed; }
        void Stand(Seller s, V3 at, float yaw) { s.Agent.Path = null; s.Agent.Along = null; s.Agent.Once = false; s.Agent.Spot = at; s.Agent.Yaw = yaw; }
        void Stroll(Seller s, V3 from, double t)
        {
            s.Now = Doing.Strolling; s.Since = t; float d = Along(s.At, from), to = (float)_r.NextDouble() * s.At.Length; if (Math.Abs(to - d) < 6f) to = d > s.At.Length * 0.5f ? d - 9f : d + 9f; to = Mathx.Clamp(to, 0f, s.At.Length);
            var way = new List<V3> { from }; int step = to > d ? 1 : -1; for (int i = step > 0 ? 0 : s.At.Way.Length - 1; i >= 0 && i < s.At.Way.Length; i += step) if ((s.At.Along[i] - d) * step > 0.8f && (to - s.At.Along[i]) * step > 0.8f) way.Add(s.At.Way[i]); way.Add(On(s.At, to)); Go(s, t, StrollSpeed, way.ToArray());
        }

        void One(Seller s, double t, List<CrowdThreat> cars)
        {
            Where(s, t, out var p);
            switch (s.Now)
            {
                case Doing.Strolling:
                    if (t - s.Since > 1.2 && Customer(s, p, t, cars, out var window, out _)) { s.Now = Doing.Coming; s.Since = t; Go(s, t, ComeSpeed, p, window); return; }
                    if (t >= s.Until) Stroll(s, p, t); return;
                case Doing.Coming:
                    if (!Still(s.Agent.Path[s.Agent.Path.Length - 1], cars, 1.2f, out _)) { Leave(s, p, t); return; }      // it drives on before she is there
                    if (t >= s.Until)
                    {
                        Still(p, cars, 3.6f, out var c); float yaw = (float)(Math.Atan2(c.X + c.Fx * 0.3f - p.X, c.Z + c.Fz * 0.3f - p.Z) * 180.0 / Math.PI); Stand(s, p, yaw); s.Now = Doing.Offering; s.Since = t; s.Until = t + 3.5 + 3.0 * _r.NextDouble(); s.ServedX = c.X; s.ServedZ = c.Z; s.ServedAt = t; Offers++;
                        if (Words.Count < 8) Words.Enqueue(new Word { Who = s, Line = Lines[(Math.Abs(s.Seed) + s.Said++) % Lines.Length] });
                    }
                    return;
                case Doing.Offering: if (t >= s.Until || !Still(p, cars, 2.6f, out _)) Leave(s, p, t); return;
                default: if (t >= s.Until) Stroll(s, p, t); return;
            }
        }
        void Leave(Seller s, V3 p, double t) { s.Now = Doing.Leaving; s.Since = t; Go(s, t, ComeSpeed, p, On(s.At, Along(s.At, p))); }

        /// <summary>A vehicle that stands beside her, not further than `reach` from its middle line.</summary>
        static bool Still(V3 p, List<CrowdThreat> cars, float reach, out CrowdThreat car)
        {
            car = default; float best = 1e9f; foreach (var c in cars) { if (Math.Abs(c.Speed) > Stands || Math.Abs(c.Y - p.Y) > 2f) continue; c.Local(p.X, p.Z, out float al, out float ac); if (al > c.Front || al < -c.Rear || Math.Abs(ac) > c.Half + reach) continue; if (Math.Abs(ac) < best) { best = Math.Abs(ac); car = c; } } return best < 1e8f;
        }

        /// <summary>The nearest vehicle that stands on the lane at the kerb and was not asked just now, and the place at its window.</summary>
        bool Customer(Seller s, V3 p, double t, List<CrowdThreat> cars, out V3 window, out CrowdThreat car)
        {
            window = p; car = default; float best = 15f; bool found = false;
            foreach (var c in cars)
            {
                if (Math.Abs(c.Speed) > 0.3f || c.Half < 0.6f) continue; float dx = c.X - p.X, dz = c.Z - p.Z, d = (float)Math.Sqrt(dx * dx + dz * dz); if (d > best || Math.Abs(c.Y - p.Y) > 2f) continue;
                if (t - s.ServedAt < 30.0 && Math.Abs(c.X - s.ServedX) + Math.Abs(c.Z - s.ServedZ) < 5f) continue; var kerb = On(s.At, Along(s.At, new V3(c.X, 0f, c.Z))); c.Local(kerb.X, kerb.Z, out float al, out float ac); if (ac < c.Half || ac > c.Half + 4.2f || Math.Abs(al) > 5f) continue;      // the kerb is on its right, and near
                c.World(Math.Min(0.5f, c.Front - 0.8f), c.Half + 0.42f, out float wx, out float wz); bool free = true; foreach (var o in cars) { o.Local(wx, wz, out float oa, out float oc); if (oa < o.Front + 0.25f && oa > -o.Rear - 0.25f && Math.Abs(oc) < o.Half + 0.25f) { free = false; break; } }
                if (!free) continue; foreach (var o in Sellers) if (o != s && o.Now != Doing.Strolling) { Where(o, t, out var q); if (Math.Abs(q.X - wx) + Math.Abs(q.Z - wz) < 4f || o.Now == Doing.Coming && Flat(o.Agent.Path[o.Agent.Path.Length - 1], new V3(wx, 0f, wz)) < 3f) free = false; } if (!free) continue;
                best = d; car = c; window = new V3(wx, _ground != null ? _ground(wx, wz, c.Y) : c.Y, wz); found = true;
            }
            return found;
        }
    }
}
