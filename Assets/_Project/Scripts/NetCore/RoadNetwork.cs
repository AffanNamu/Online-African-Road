using System;
using System.Collections.Generic;
using System.Linq;

namespace ARO.NetCore
{
    // The maps of the game joined into one road network (docs/NATIONAL_ROADS.md, 2026-12-25). Data: Resources/WorldMap/road_network.json. Pure: the game (GateKeeper) watches the gates and changes the map.

    /// <summary>One end of a link: the road of a map that leads out of it. `corridor` empty = the main drive; `end` = start | end of that road; `name` = the place the sign on the other side names.</summary>
    [Serializable] public class LinkEnd { public string route, corridor = "", end = "end", name; }

    /// <summary>A road between two maps. `road` is what the sign calls it, `km` the real distance.</summary>
    [Serializable] public class RoadLink { public string id, road; public float km; public LinkEnd a, b; }

    [Serializable] public class RoadNetworkData { public int schemaVersion = 1; public string notes; public RoadLink[] links = new RoadLink[0]; }

    /// <summary>A gate of one map: the road out of it here, and where it comes in on the other side.</summary>
    public sealed class Gate { public RoadLink Link; public LinkEnd Here, There; }

    public sealed class RoadNetwork
    {
        public readonly RoadNetworkData Data; public RoadNetwork(RoadNetworkData d) { Data = d ?? new RoadNetworkData(); }

        /// <summary>The gates of a map, in the order of the file.</summary>
        public List<Gate> GatesOf(string route)
        {
            var res = new List<Gate>();
            foreach (var l in Data.links ?? new RoadLink[0]) { if (l.a.route == route) res.Add(new Gate { Link = l, Here = l.a, There = l.b }); if (l.b.route == route) res.Add(new Gate { Link = l, Here = l.b, There = l.a }); }
            return res;
        }

        /// <summary>What driving through one map counts for when two ways are compared: a map is a town, not a point.</summary>
        public const float KmThroughAMap = 15f;

        /// <summary>The shortest chain of gates from one map to another (each gate as it is met on the way); empty when it is the same map, null when no road leads there.</summary>
        public List<Gate> Way(string from, string to)
        {
            var best = new Dictionary<string, float> { [from] = 0f }; var came = new Dictionary<string, Gate>(); var open = new HashSet<string> { from };
            while (open.Count > 0)
            {
                var at = open.OrderBy(r => best[r]).ThenBy(r => r, StringComparer.Ordinal).First(); open.Remove(at); if (at == to) break;
                foreach (var g in GatesOf(at)) { float k = best[at] + g.Link.km + KmThroughAMap; if (best.TryGetValue(g.There.route, out float b) && b <= k) continue; best[g.There.route] = k; came[g.There.route] = g; open.Add(g.There.route); }
            }
            if (!best.ContainsKey(to)) return null; var way = new List<Gate>(); for (var r = to; r != from; r = came[r].Here.route) way.Add(came[r]); way.Reverse(); return way;
        }

        public static List<string> Validate(RoadNetworkData d, ISet<string> routes)
        {
            var e = new List<string>(); if (d == null || d.links == null) { e.Add("road network: no links"); return e; } var ids = new HashSet<string>(); var ends = new HashSet<string>();
            foreach (var l in d.links)
            {
                if (l == null || string.IsNullOrEmpty(l.id) || l.a == null || l.b == null) { e.Add("road network: a link needs an id and two ends"); continue; }
                if (!ids.Add(l.id)) e.Add("link '" + l.id + "' is there twice"); if (string.IsNullOrEmpty(l.road)) e.Add("link '" + l.id + "' has no road name"); if (!(l.km >= 0f && l.km <= 3000f)) e.Add("link '" + l.id + "': km must be 0..3000"); if (l.a.route == l.b.route) e.Add("link '" + l.id + "' leads back into its own map");
                foreach (var q in new[] { l.a, l.b })
                {
                    if (routes != null && !routes.Contains(q.route)) e.Add("link '" + l.id + "': unknown map '" + q.route + "'"); if (q.end != "start" && q.end != "end") e.Add("link '" + l.id + "': end must be start or end"); if (string.IsNullOrEmpty(q.name)) e.Add("link '" + l.id + "': an end has no name");
                    if (!ends.Add(q.route + "/" + q.corridor + "/" + q.end)) e.Add("link '" + l.id + "': another link already leaves by the same road end");
                }
            }
            return e;
        }
    }

    /// <summary>Where a gate stands in its map, and how a car meets it.</summary>
    public sealed class GatePlace
    {
        /// <summary>A sign is shown from here on; the map changes here; a car that comes in starts this far inside.</summary>
        public const float SignMetres = 320f, LeaveMetres = 38f, ArriveMetres = 110f;
        public Gate Gate; public V3 At, Out; public float Half;             // where the road leaves the map (its end, or before it where the road runs on: RoadEnds), the way out of the map (level, length 1), half the width of the road's formation
        public V3 ArriveAt, ArriveFacing;

        /// <summary>Null when the map does not have that road (a test map, an older layout). `further`: this many metres deeper into the map is the place to arrive (a convoy comes in as a row).</summary>
        public static GatePlace Of(RouteModel m, Gate g, float further = 0f)
        {
            var c = string.IsNullOrEmpty(g.Here.corridor) ? m.Main : m.CorridorById(g.Here.corridor); if (c == null || c.Length < ArriveMetres + 20f) return null; bool start = g.Here.end == "start"; float on = Math.Min(RoadEnds.RunOn(m.Spec, g.Here.corridor, start), c.Length - ArriveMetres - 20f);
            c.Spline.FrameAt(start ? on : c.Length - on, out var p, out var f, out _); var o = Level(start ? f * -1f : f); float deep = Math.Min(ArriveMetres + Math.Max(0f, further), c.Length - on - 20f), s = start ? on + deep : c.Length - on - deep;
            c.Spline.FrameAt(s, out var q, out var h, out _); var into = Level(start ? h : h * -1f); var sec = c.SectionAt(s); float lane = 2f; foreach (var x in sec.LaneCentres.OrderBy(v => v)) if (x > 0.1f) { lane = x; break; }
            var right = new V3(into.Z, 0f, -into.X); return new GatePlace { Gate = g, At = p, Out = o, Half = c.MaxFormationHalf, ArriveAt = q + right * lane, ArriveFacing = into };
        }
        static V3 Level(V3 v) { float l = Math.Max(1e-4f, (float)Math.Sqrt(v.X * v.X + v.Z * v.Z)); return new V3(v.X / l, 0f, v.Z / l); }

        /// <summary>Metres left to the end of the road for a car on this road that drives out of the map; -1 for every other car (beside the road, far away, driving in).</summary>
        public float MetresLeft(V3 at, float fx, float fz)
        {
            float dx = At.X - at.X, dz = At.Z - at.Z, along = dx * Out.X + dz * Out.Z, side = Math.Abs(dx * Out.Z - dz * Out.X); if (Math.Abs(At.Y - at.Y) > 12f) return -1f;
            if (along > SignMetres || along < -60f || side > Half + 6f + Math.Max(0f, along) * 0.35f || fx * Out.X + fz * Out.Z < 0.35f) return -1f; return Math.Max(0f, along);
        }
    }
}
