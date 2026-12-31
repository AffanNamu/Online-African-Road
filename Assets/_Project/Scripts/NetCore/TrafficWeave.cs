using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>
    /// The part of the network traffic that a driving style adds (DrivingStyle, docs/DRIVING_STYLES.md): where a vehicle is across the road, passing and squeezing through, danfos that stop for passengers, and
    /// what drivers do when they are held up. With a style that does not weave, one lane is one queue, as it always was.
    /// Across the road a vehicle is at Y: metres to the right of the road's centre line in its own direction of travel. Two vehicles are in each other's way when the bands they use (from where they are to where
    /// they are going) overlap; a band is only taken when nobody is in it, so two vehicles never share a place.
    /// </summary>
    public sealed partial class NetTrafficSim
    {
        public DrivingStyle Style { get; private set; } = DrivingStyle.Calm;
        public readonly Queue<Reaction> Reactions = new Queue<Reaction>();          // read and emptied by the game; never more than 32 wait
        public int CutIns, Squeezes, PassengerStops, Horns;                        // counted for the tests and the smoke pages
        Random _mood = new Random(1);
        const float Side = 0.2f;                                                    // the air between two vehicles side by side, metres

        void SetStyle(DrivingStyle s) { Style = s ?? DrivingStyle.Calm; GapSeconds = Style.GapSeconds; MinGapSeconds = Style.MinGapSeconds; ReleaseRate = Style.ReleaseRate; _mood = new Random(Cfg.Seed * 31 + 5); }

        static bool Open(NetLane l) => l.Kind == NetLaneKind.Road;                  // only between junctions: in a junction box and on a roundabout everybody keeps in line

        /// <summary>The place of a lane across the road, as if the road were as wide as everywhere else. Before a roundabout it opens like a fan and the lanes with it: vehicles side by side there follow lines that
        /// never cross, and measured in plain metres one that is further on would seem to stand in the way of the line beside it (a jam that never cleared, found 2026-12-31).</summary>
        static float LaneY(NetLane l, float u, int seed) { float s = l.S(Mathx.Clamp(u, 0f, l.Length)); return l.Dir * TrafficNet.LateralOf(l.Corridor, l.Dir, s, seed) / Fan(l, s); }
        static float Fan(NetLane l, float s) => Math.Max(0.5f, l.Corridor.ScaleAt(s));
        float FanAt(NetLane l, float u)
        {
            if (l.Kind == NetLaneKind.Connector) { float k = l.Length > 0.1f ? Mathx.Clamp(u / l.Length, 0f, 1f) : 1f; return FanAt(Net.Lanes[l.From], l.FromU) * (1f - k) + FanAt(Net.Lanes[l.To], l.ToU) * k; }
            return Open(l) ? Fan(l, l.S(Mathx.Clamp(u, 0f, l.Length))) : 1f;
        }
        /// <summary>How far the road has opened where the middle of the vehicle is: what is aside of its lane is that much further aside in metres.</summary>
        float FanOf(NetAgent a)
        {
            float back = a.Len * 0.5f - a.Run; if (back <= 0f || a.Prev < 0) return FanAt(Net.Lanes[a.Lane], a.U - a.Len * 0.5f);
            return back > a.PrevRun && a.Prev2 >= 0 ? FanAt(Net.Lanes[a.Prev2], a.Prev2U - (back - a.PrevRun)) : FanAt(Net.Lanes[a.Prev], a.PrevU - back);
        }

        void Across(NetAgent a)
        {
            var l = Net.Lanes[a.Lane]; if (!Open(l)) return;
            if (a.External) { a.Y = a.BandLow = a.BandHigh = _playerY; return; }
            float y = LaneY(l, a.U - a.Len * 0.5f, a.Seed); a.Y = y + a.Aside; float t = y + a.Wanted; a.BandLow = Math.Min(a.Y, t); a.BandHigh = Math.Max(a.Y, t);
        }

        static bool Overlap(float lo, float hi, NetAgent b, float width) { float r = (width + b.Width) * 0.5f + Side; return b.BandHigh > lo - r && b.BandLow < hi + r; }

        /// <summary>Whether b, ahead on the same lane, is in a's way.</summary>
        bool InTheWay(NetAgent a, NetAgent b)
        {
            if (!Style.Weaves || !Open(Net.Lanes[a.Lane])) return true;
            return Overlap(a.BandLow, a.BandHigh, b, a.Width) || TurnsAcross(b);
        }

        /// <summary>The vehicle in a's way whose tail is nearest: with several lines beside each other that is not always the one whose nose comes next (a long truck beside a short car). `at`: a's place in the list, sorted by the nose.</summary>
        NetAgent Nearest(NetAgent a, List<NetAgent> list, int at)
        {
            NetAgent l = null; bool lines = Style.Weaves && Open(Net.Lanes[a.Lane]);
            for (int k = at + 1; k < list.Count; k++) if (InTheWay(a, list[k])) { if (!lines) return list[k]; if (l == null || list[k].U - list[k].LenOnLane < l.U - l.LenOnLane) l = list[k]; }
            return l;
        }

        /// <summary>About to turn off from the wrong side of the road: it will cross whoever comes up beside it.</summary>
        bool TurnsAcross(NetAgent b)
        {
            if (b.External || b.Next < 0 || b.ToGo > 25f) return false; var l = Net.Lanes[b.Lane]; var cn = Net.Lanes[b.Next]; if (l.Kind != NetLaneKind.Road || cn.FromU >= l.Length - 1e-3f) return false;
            int n = TrafficNet.LaneCount(l.Corridor, l.Dir, l.S(b.U)); return cn.Move == NetMove.Right ? b.Y < LaneY(l, b.U, n - 1) - 0.5f : b.Y > LaneY(l, b.U, 0) + 0.5f;
        }

        /// <summary>Whether a may use the band from where it is to y: nobody beside it there, enough room ahead, and enough behind for those who come up.</summary>
        bool Room(NetAgent a, float y, NetAgent leader, float ahead, float behind)
        {
            float lo = Math.Min(a.Y, y), hi = Math.Max(a.Y, y); var on = On(a.Lane); if (on == null) return true;
            foreach (var o in on)
            {
                if (o == a || !Overlap(lo, hi, o, a.Width)) continue; float d = o.U - a.U;
                if (d > 0f) { float g = d - o.Len; if (g < (o == leader ? 0.6f : ahead)) return false; }
                else { if (Overlap(a.BandLow, a.BandHigh, o, a.Width)) { if (-d - a.Len < 0.2f) return false; continue; }      // it already follows a
                       if (-d - a.Len < behind + Math.Max(0f, o.Speed - a.Speed) * 1.0f) return false; }
            }
            return true;
        }

        /// <summary>The free road at y ahead of a, metres, and how fast the first vehicle there goes.</summary>
        float FreeAt(NetAgent a, float y, out float speed)
        {
            float best = 200f; speed = 99f; foreach (var o in On(a.Lane)) if (o != a && o.U > a.U && Overlap(y, y, o, a.Width)) { float g = o.U - o.Len - a.U; if (g < best) { best = g; speed = o.Speed; } } return best;
        }

        void Decide(NetAgent a, float dt)
        {
            var l = Net.Lanes[a.Lane]; if (!Open(l)) { a.Wanted = 0f; return; }
            if ((a.Think -= dt) > 0f) return; a.Think = 0.3f + 0.2f * (float)_mood.NextDouble();
            if (a.Run < a.Len + 3f || a.Halt > 0f) return;
            float mid = a.U - a.Len * 0.5f, home = LaneY(l, mid, a.Seed); int n = TrafficNet.LaneCount(l.Corridor, l.Dir, l.S(mid)); float inner = LaneY(l, mid, 0), outer = LaneY(l, mid, n - 1);
            var cn = a.Next >= 0 ? Net.Lanes[a.Next] : null; bool turning = cn != null && a.ToGo < 90f && cn.FromU < l.Length - 1e-3f;
            if (turning && n > 1)
            {   // get over in time for the turn
                int want = cn.Move == NetMove.Right ? n - 1 : 0; float y = LaneY(l, mid, want); if (Math.Abs(home - y) > 0.5f && Room(a, y, a.Lead, 2f, Style.CutInGap)) Take(a, want, home, y); return;
            }
            var b = a.Lead; float desired = Math.Min(a.P.DesiredSpeed * a.DesiredFactor, Net.LimitAt(l, a.U)); bool held = b != null && b.Speed < desired * 0.6f && a.Gap < 6f + 2f * a.Speed && (cn == null || a.ToGo > a.Gap + 12f);
            bool small = a.Width < 1.5f;
            if (held && small)
            {
                float off = (a.Width + b.Width) * 0.5f + Side + 0.12f, low = inner - 1.65f + a.Width * 0.5f, high = outer + 2.1f - a.Width * 0.5f; bool between = n > 1;
                for (int i = 0; i < 2; i++)
                {
                    float y = (i == 0) == between ? b.Y - off : b.Y + off; if (y < low || y > high) continue;
                    float free = FreeAt(a, y, out float v); if (free < a.Gap + b.Len + 1f && v < b.Speed + 3f) continue;
                    if (!Room(a, y, b, a.Gap, 0.8f)) continue; a.Wanted = y - home; Squeezes++; if (_mood.NextDouble() < Style.BeepWhenPassing) React(a, 0f); return;
                }
            }
            else if (held && n > 1)
            {
                int at = 0; float near = 9f; for (int i = 0; i < n; i++) { float d = Math.Abs(LaneY(l, mid, i) - home); if (d < near) { near = d; at = i; } }
                foreach (int i in new[] { at - 1, at + 1 })
                {
                    if (i < 0 || i >= n) continue; float y = LaneY(l, mid, i), free = FreeAt(a, y, out float v); if (free < a.Gap + 6f && v < b.Speed + 3f) continue;
                    if (!Room(a, y, b, 3f, Style.CutInGap)) continue; Take(a, i, home, y); CutIns++; if (_mood.NextDouble() < Style.BeepWhenPassing * 0.6) React(a, 0f);
                    NetAgent f = null; foreach (var o in On(a.Lane)) if (!o.External && o != a && o.U < a.U && a.U - a.Len - o.U < 12f && Overlap(y, y, o, a.Width) && (f == null || o.U > f.U)) f = o;
                    if (f != null && _mood.NextDouble() < 0.6) React(f, 0.5f); return;
                }
            }
            else if (small && Math.Abs(a.Wanted) > 0.1f && Room(a, home, null, 6f, 1.5f)) a.Wanted = 0f;
        }

        void Take(NetAgent a, int seed, float home, float y) { a.Seed = seed; a.Aside += home - y; a.Wanted = 0f; }

        /// <summary>Moves a vehicle across the road towards where it wants to be, as fast as it can steer; it waits when somebody is beside it.</summary>
        void Steer(NetAgent a, float dt)
        {
            float d = a.Wanted - a.Aside; if (Math.Abs(d) < 1e-3f) { a.Drift += (0f - a.Drift) * Math.Min(1f, dt * 6f); return; }
            bool open = Open(Net.Lanes[a.Lane]); float top = Math.Min(a.Width < 1.5f ? 2.4f : 1.8f, 0.45f + 0.28f * a.Speed); top = Math.Min(top, 0.25f + 1.6f * Math.Abs(d));
            float want = Math.Sign(d) * top; a.Drift += Mathx.Clamp(want - a.Drift, -5f * dt, 5f * dt); float step = a.Drift * dt; if (Math.Abs(step) > Math.Abs(d)) step = d;
            if (open)
                foreach (var o in On(a.Lane) ?? new List<NetAgent>())
                {
                    if (o == a) continue; float g = o.U > a.U ? o.U - o.Len - a.U : a.U - a.Len - o.U; if (g > 0.3f) continue; float now = Math.Abs(o.Y - a.Y), then = Math.Abs(o.Y - a.Y - step);
                    if (then < now && then < (a.Width + o.Width) * 0.5f + 0.1f) { a.Drift = 0f; return; }
                }
            a.Aside += step; a.Y += step;
        }

        // ------------------------------------------------------------------ passengers

        /// <summary>A danfo that is going to stop for passengers (Standing false: the place is chosen, some way ahead) and the moment it stands there (Standing true). The game shows the people.</summary>
        public struct PassengerCall { public int Agent, On, Off; public bool Standing; public V3 Door, Forward; /** <summary>Metres from the door to where people wait beside the road.</summary> */ public float ToKerb; }
        public readonly Queue<PassengerCall> Calls = new Queue<PassengerCall>();   // read and emptied by the game; never more than 32 wait
        /// <summary>Whether people can stand at this place beside the road (the game knows the ground: not on a bridge, not in a ditch). Null: everywhere.</summary>
        public Func<V3, bool> Kerbside;
        /// <summary>Test pages: danfos stop this many times as often.</summary>
        public float StopOften = 1f;
        /// <summary>How long a stop takes until the last is out and the last is in, seconds.</summary>
        public static float StopSeconds(int on, int off, float toKerb) => 0.4f + 0.7f * off + (on > 0 ? 0.3f + 0.65f * (on - 1) + toKerb / 1.35f : 0.8f);

        /// <summary>A danfo sees passengers some way ahead: it brakes there at the last moment, pulls to the kerb as far as there is room, stands until the people are out and in, and rushes off. Returns the braking it needs (0: none).</summary>
        float Passengers(NetAgent a, float dt)
        {
            if (a.Kind != TrafficKind.Minibus || Style.PassengerStopsPerMinute <= 0f) return 0f; var l = Net.Lanes[a.Lane];
            if (a.Halt > 0f)
            {
                float left = a.HaltAt - a.U; if (left < -6f) { a.Halt = 0f; a.Wanted = 0f; a.Called = false; return 0f; }
                if (a.Speed < 0.3f && left < 3f)
                {
                    if (a.Called) { a.Called = false; Call(a, true); }
                    a.Halt -= dt; if (a.Halt <= 0f) { a.Halt = 0f; a.Rush = 4f; a.Wanted = 0f; if (Near(a) && _mood.NextDouble() < 0.5) Say(new Reaction(a.Id, ReactionKind.Shout, "Go, driver, go!")); }
                }
                float need = a.Speed * a.Speed / (2f * Math.Max(0.25f, left)); if (need < Style.StopBrake * 0.85f && left > 3f) return 0f;      // not yet: it comes up at full speed
                if (a.Wanted == 0f && Style.Weaves && left > 1f) { float kerb = a.Y + 0.6f; if (Room(a, kerb, null, 3f, 1f)) a.Wanted += 0.6f; }
                return a.Speed < 0.1f && left < 1f ? 9f : need;
            }
            if (a.Rush > 0f) { a.Rush -= dt; return 0f; }
            if (!Open(l) || a.Speed < 4f || a.Run < 40f || _mood.NextDouble() >= Style.PassengerStopsPerMinute * StopOften / 60f * dt) return 0f;
            int n = TrafficNet.LaneCount(l.Corridor, l.Dir, l.S(a.U)); if (a.Y < LaneY(l, a.U, n - 1) - 0.6f) return 0f;                  // only from the lane at the kerb
            float brakes = a.Speed * a.Speed / (2f * Style.StopBrake) + 1f, at = a.U + brakes + 30f + 35f * (float)_mood.NextDouble(); if (!MayHalt(a, l, at) && !MayHalt(a, l, at = a.U + brakes)) return 0f;
            a.On = _mood.Next(0, 4); a.Off = _mood.Next(a.On == 0 ? 1 : 0, 3); a.HaltAt = at; if (Kerbside != null) { var c = CallOf(a); if (!Kerbside(new V3(c.Door.X + c.Forward.Z * c.ToKerb, c.Door.Y, c.Door.Z - c.Forward.X * c.ToKerb))) return 0f; }
            a.Halt = Math.Max(Style.StopShort + (Style.StopLong - Style.StopShort) * (float)_mood.NextDouble(), StopSeconds(a.On, a.Off, 3f)); PassengerStops++; a.Called = true; Call(a, false);
            if (Near(a)) Say(new Reaction(a.Id, ReactionKind.Passengers, Style.Calls[_mood.Next(Style.Calls.Length)]));
            return 0f;
        }

        bool MayHalt(NetAgent a, NetLane l, float at)
        {
            if (at > l.Length - 30f || (a.Next >= 0 && a.ToGo < at - a.U + 25f)) return false;
            foreach (int c in l.Out) if (Net.Lanes[c].FromU > at - a.Len - 14f && Net.Lanes[c].FromU < at + 14f) return false;            // not in the mouth of a junction
            foreach (int c in l.In) if (Net.Lanes[c].ToU > at - a.Len - 14f && Net.Lanes[c].ToU < at + 14f) return false;
            return true;
        }

        /// <summary>The door of a danfo when it stands at its stop: on its right side, a little before the middle.</summary>
        PassengerCall CallOf(NetAgent a)
        {
            var l = Net.Lanes[a.Lane]; float u = a.HaltAt - a.Len * 0.42f; Net.PoseOn(l, Math.Max(0f, u), a.Seed, out var p, out var f); float aside = a.Aside + (Style.Weaves && a.Wanted <= a.Aside ? 0.6f : 0f), out0 = aside + a.Width * 0.5f + 0.05f;
            int n = TrafficNet.LaneCount(l.Corridor, l.Dir, l.S(u)); float edge = LaneY(l, u, n - 1) - LaneY(l, u, a.Seed) + 2.4f;      // where the walkway begins, seen from the middle of its lane
            return new PassengerCall { Agent = a.Id, On = a.On, Off = a.Off, Door = new V3(p.X + f.Z * out0, p.Y, p.Z - f.X * out0), Forward = f, ToKerb = Mathx.Clamp(edge - out0, 1.2f, 4f) };
        }

        void Call(NetAgent a, bool standing) { if (!Near(a)) return; var c = CallOf(a); c.Standing = standing; if (standing) { Pose(a, out var p, out var f); float x = a.Width * 0.5f + 0.05f, z = a.Len * 0.08f; c.Forward = f; c.Door = new V3(p.X + f.Z * x + f.X * z, p.Y, p.Z - f.X * x + f.Z * z); } if (Calls.Count >= 32) Calls.Dequeue(); Calls.Enqueue(c); }

        // ------------------------------------------------------------------ horns, hands and words

        void Mood(NetAgent a, float dt)
        {
            a.Cross -= dt; var b = a.Lead; float slow = Style.HornsInQueues ? 4f : 1.5f; if (a.Speed > slow || b == null || a.Gap > 7f + a.Speed || b.Speed > slow - 0.5f) { a.Held = 0f; return; }
            bool free = b.External ? FreeAhead(b) > 12f : b.Gap > 10f || b.Halt > 0f; if (!free && !Style.HornsInQueues) { a.Held = 0f; return; }
            a.Held += free ? dt : dt * 0.35f; if (a.Held > Style.Patience) React(a, 1f);
        }

        float FreeAhead(NetAgent b) { float g = 200f; foreach (var o in On(b.Lane) ?? new List<NetAgent>()) if (o != b && o.U > b.U) g = Math.Min(g, o.U - o.Len - b.U); return g; }

        void React(NetAgent a, float much)
        {
            if (a.Cross > 0f || !Near(a)) return; a.Cross = Style.HornEvery * (0.6f + 0.9f * (float)_mood.NextDouble()); Horns++; Say(new Reaction(a.Id, ReactionKind.Horn));
            if (_mood.NextDouble() < Style.HandChance * much) Say(new Reaction(a.Id, ReactionKind.Hand));
            if (_mood.NextDouble() < Style.ShoutChance * much) Say(new Reaction(a.Id, ReactionKind.Shout, Style.Blocked[_mood.Next(Style.Blocked.Length)]));
        }

        bool Near(NetAgent a) => Dist(a) < 140f;
        void Say(Reaction r) { if (Reactions.Count >= 32) Reactions.Dequeue(); Reactions.Enqueue(r); }
    }
}
