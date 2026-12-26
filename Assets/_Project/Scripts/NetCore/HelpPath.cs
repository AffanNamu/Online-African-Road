using System;

namespace ARO.NetCore
{
    /// <summary>
    /// The way a recovery truck takes to a vehicle in trouble: along the road the vehicle is on, up from behind, past it on the free side, and to a stop in front of it with its tail towards it; afterwards on along
    /// the road. Distances are metres along the road from the vehicle, positive the way it faces. Off every road the "road" is a straight line through the vehicle.
    /// </summary>
    public sealed class HelpPath
    {
        public const float StartBehind = 78f, PassAside = 3.4f, Gap = 13f;
        RoadCorridor _c; float _s; int _dir = 1; float _x, _z, _fx = 0f, _fz = 1f, _y;
        /// <summary>Where the vehicle belongs on this road, metres right of the middle line as the vehicle sees it.</summary>
        public float Lane { get; private set; }
        public bool OnRoad => _c != null; public string RoadId => _c != null ? _c.Id : "";

        /// <summary>`fx`, `fz`: the way the vehicle faces (flat). `reach`: how far from a road it may stand and still be brought back to it.</summary>
        public static HelpPath Find(RouteModel m, float x, float z, float fx, float fz, float y = 0f, float reach = 45f)
        {
            float l = (float)Math.Sqrt(fx * fx + fz * fz); if (l < 1e-4f) { fx = 0f; fz = 1f; l = 1f; }
            var p = new HelpPath { _x = x, _z = z, _fx = fx / l, _fz = fz / l, _y = y }; if (m == null) return p;
            float best = float.MaxValue, lat = 0f;
            foreach (var c in m.CorridorsNear(x, z)) if (c.Spline.Nearest(x, z, reach, out float s, out float la, out float d) && d < best) { c.Spline.FrameAt(s, out var at, out _, out _); if (Math.Abs(at.Y - y) > 6f) continue; best = d; p._c = c; p._s = s; lat = la; }      // not the road on the bridge above
            if (p._c == null) return p;
            p._c.Spline.FrameAt(p._s, out _, out var f, out _); p._dir = f.X * p._fx + f.Z * p._fz >= 0f ? 1 : -1; float half = p._c.RunAt(p._s).Section.CarriagewayHalfWidth; lat *= p._dir;
            p.Lane = lat > 0.8f && lat < half - 1.0f ? lat : Math.Max(0.4f, half * 0.55f);                                                                            // where it stands, if that is on its own side of the road; otherwise the middle of that side
            return p;
        }

        /// <summary>A place on the way: `ahead` metres from the vehicle along the road, `right` metres right of the middle line. The height is the road's own; without a road it is the vehicle's.</summary>
        public void At(float ahead, float right, out V3 pos, out V3 forward)
        {
            if (_c == null) { pos = new V3(_x + _fx * ahead + _fz * right, _y, _z + _fz * ahead - _fx * right); forward = new V3(_fx, 0f, _fz); return; }
            float s = _s + ahead * _dir, over = 0f; if (_c.IsRing) { s %= _c.Length; if (s < 0f) s += _c.Length; } else if (s < 0f) { over = s; s = 0f; } else if (s > _c.Length) { over = s - _c.Length; s = _c.Length; }
            _c.Spline.FrameAt(s, out var at, out var f, out var r); float fl = (float)Math.Sqrt(f.X * f.X + f.Z * f.Z), rl = (float)Math.Sqrt(r.X * r.X + r.Z * r.Z);
            pos = new V3(at.X + f.X * over + r.X / rl * right * _dir, at.Y, at.Z + f.Z * over + r.Z / rl * right * _dir); forward = new V3(f.X / fl * _dir, 0f, f.Z / fl * _dir);
        }

        /// <summary>How far along the truck is at `share` (0 to 1) of its drive: metres ahead of the vehicle, negative while it is still behind. It slows down gently and stands still at 1.</summary>
        public static float Ahead(float share, float vehicleLength, float truckLength) { share = Math.Max(0f, Math.Min(1f, share)); return -StartBehind + (StartBehind + StopAhead(vehicleLength, truckLength)) * (1f - (float)Math.Pow(1f - share, 2.2)); }
        /// <summary>How far right of the middle line the truck's way lies at a place: out to the free side before it reaches the vehicle, back in once it is clear. Its axles follow this line one after the other, so it steers.</summary>
        public float Right(float ahead, float vehicleLength, float truckLength) { float clear = (vehicleLength + truckLength) / 2f; return Lane - PassAside * Smooth(-clear - 17f, -clear - 2.5f, ahead) * (1f - Smooth(clear + 1.5f, clear + 11f, ahead)); }
        /// <summary>From where it stopped it backs up to the vehicle, its tail this near (metres ahead of the vehicle's middle).</summary>
        public static float BackedUp(float vehicleLength, float truckLength) => (vehicleLength + truckLength) / 2f + 1.8f;
        public static float StopAhead(float vehicleLength, float truckLength) => (vehicleLength + truckLength) / 2f + Gap;
        static float Smooth(float a, float b, float x) { float t = Math.Max(0f, Math.Min(1f, (x - a) / (b - a))); return t * t * (3f - 2f * t); }
    }
}
