using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>
    /// Which motorcycles run where (owner, 2026-12-27: inside Yola "big ones for security purpose is not allowed", only the small electric ones; past the bridge the normal ones, as in the other cities).
    /// A route names the area as corner points in its file (traffic.smallMotorcycleArea: x, z, x, z ...). For Yola the area is built in: the city's side of the Benue, whose long bridge into Jimeta the main road
    /// crosses; the edge runs along the middle of the river.
    /// </summary>
    public sealed class MotorcycleRule
    {
        public const string Small = "ebike_01";
        static readonly float[] Yola = { -30000f, -30000f, -30000f, 15000f, -6000f, 6500f, 1720f, 5140f, 9500f, -900f, 30000f, -5500f, 30000f, -30000f };
        readonly float[] _p;
        public MotorcycleRule(float[] corners) { _p = corners; }
        public static MotorcycleRule For(RouteSpec spec)
        {
            var a = spec?.traffic?.smallMotorcycleArea; if (a != null && a.Length >= 6 && a.Length % 2 == 0) return new MotorcycleRule(a); return spec != null && spec.routeId == "ng-yola-city" ? new MotorcycleRule(Yola) : null;
        }
        /// <summary>Whether only small electric motorcycles run at a place.</summary>
        public bool SmallOnly(float x, float z)
        {
            bool inside = false; int n = _p.Length / 2; for (int i = 0, j = n - 1; i < n; j = i++) { float xi = _p[i * 2], zi = _p[i * 2 + 1], xj = _p[j * 2], zj = _p[j * 2 + 1]; if (zi > z != zj > z && x < (xj - xi) * (z - zi) / (zj - zi) + xi) inside = !inside; } return inside;
        }
        readonly Dictionary<int, bool> _leads = new Dictionary<int, bool>();
        /// <summary>Whether a lane, driven on from `u`, comes into the area within `far` metres: a big motorcycle is not sent there.</summary>
        public bool LeadsIn(TrafficNet net, NetLane lane, float u, float far)
        {
            float to = lane.IsLoop ? lane.Length : System.Math.Min(lane.Length, u + far); for (float d = lane.IsLoop ? 0f : u; d <= to; d += 40f) { var p = net.CentrePoint(lane, d); if (SmallOnly(p.X, p.Z)) return true; }
            var e = net.CentrePoint(lane, to); return SmallOnly(e.X, e.Z);
        }
        public bool LeadsIn(TrafficNet net, NetLane connector) { if (_leads.TryGetValue(connector.Index, out bool b)) return b; return _leads[connector.Index] = LeadsIn(net, net.Lanes[connector.To], connector.ToU, 900f); }
    }
}
