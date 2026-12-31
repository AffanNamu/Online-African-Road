using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>A vehicle as the people of the street see it: where it is, which way and how fast it goes, and the box it fills.</summary>
    public struct CrowdThreat
    {
        /// <summary>The middle of the box on the ground, the direction it looks in (unit), its speed along it (m/s, negative backwards) and how fast it turns (radians a second, positive to the right).</summary>
        public float X, Y, Z, Fx, Fz, Speed, Turn;
        /// <summary>Half the width, and from the middle to the front and to the rear (metres).</summary>
        public float Half, Front, Rear;
        public bool Player;
        /// <summary>A place in the vehicle's own terms: `along` forward, `across` to its right.</summary>
        public void Local(float x, float z, out float along, out float across) { float dx = x - X, dz = z - Z; along = dx * Fx + dz * Fz; across = dx * Fz - dz * Fx; }
        public void World(float along, float across, out float x, out float z) { x = X + Fx * along + Fz * across; z = Z + Fz * along - Fx * across; }
    }

    /// <summary>How a person is drawn: place, facing, two frames of the figure (PeopleAsset's numbering) and the share of the second, and how far the figure leans over forwards (degrees).</summary>
    public struct CrowdPose { public float X, Y, Z, Yaw, Mix, Tip; public int Frame, Next; public bool Moving; }

    /// <summary>A vehicle touched a person (the sound, and the little speed it costs).</summary>
    public struct CrowdTouch { public float X, Y, Z, Speed; public bool Player; }

    /// <summary>
    /// People who see a car (owner, 2026-12-27: "if the man have see car is coming toward him ... the man will run to give the car its way to pass", and a car must never go through a man but push him aside).
    /// CrowdAgent says where a person would be; this lays on top what a car makes of it, for the few people near one: they see it come at them, run out of its way, look after it and walk back to what they were
    /// doing. If it touches them all the same they are pushed aside like a body with weight, stumble or go down on their hands, get up and walk on. Nobody is hurt. It is what this player sees; the plan of the
    /// crowd, shared by all players, is not changed. No memory is taken while playing beyond the people who react.
    /// </summary>
    public sealed class CrowdMotion
    {
        public enum Doing { Startled, Running, Looking, Returning, Joining, Pushed, Down, Rising }

        public const float Radius = 0.27f, SeeAhead = 2.3f, Beside = 0.55f, HardKmh = 16f, Reach = 60f;
        /// <summary>Metres a running figure covers in one cycle of its legs (tools/blender/people_kit/gait.py), and a walking one.</summary>
        public const float RunCycle = 2.15f, RunCycleChild = 1.48f, WalkCycle = 1.4f, WalkCycleChild = 0.95f;
        /// <summary>How far the figure that goes down is leaned over: then it is on its hands and knees (gait.py TIP).</summary>
        public const float TipDown = 50f;

        public sealed class Person
        {
            public CrowdAgent Agent; public Doing Doing; public float X, Y, Z, Yaw, VX, VZ, Time, Phase, Quick, Side, Impact, Tip; internal float Wait, DirX, DirZ, FromX, FromZ, FromYaw; internal int Seen; internal bool Walks, Over;
        }

        readonly Dictionary<CrowdAgent, Person> _by = new Dictionary<CrowdAgent, Person>(); readonly Stack<Person> _free = new Stack<Person>(); readonly List<CrowdAgent> _drop = new List<CrowdAgent>(); int _turn;
        /// <summary>The height of the ground (x, z, near this height). Null: people stay at the height of their plan.</summary>
        public Func<float, float, float, float> Ground;
        /// <summary>How far it is free to go from a place in a direction (unit), up to a length: walls, fences, parked cars. Null: everywhere.</summary>
        public Func<float, float, float, float, float, float, float> Free;
        /// <summary>Whether a place is off the road. Null: unknown.</summary>
        public Func<float, float, bool> OffRoad;
        public readonly List<CrowdTouch> Touches = new List<CrowdTouch>();
        public int Reacting => _by.Count; public int Ran { get; private set; } public int Pushes { get; private set; }
        public Person Of(CrowdAgent a) => _by.TryGetValue(a, out var p) ? p : null;
        public void Clear() { _by.Clear(); Touches.Clear(); }

        /// <summary>One moment later. `people` are those in view with the place, facing and frame of their plan; `cars` the vehicles near them.</summary>
        public void Step(float dt, List<(CrowdAgent agent, V3 pos, float yaw, int frame, float dist)> people, List<CrowdThreat> cars)
        {
            Touches.Clear(); if (!(dt > 0f)) return; if (dt > 0.5f) dt = 0.5f; int n = Math.Max(1, (int)Math.Ceiling(dt / 0.05f)); float part = dt / n;
            if (n == 1) { Moment(dt, people, cars); return; }
            for (int k = 1; k <= n; k++)
            {   // a slow phone draws few pictures a second: a car goes metres in between, so the way there is gone in small steps
                float back = dt - part * k; _then.Clear(); foreach (var c in cars) { var q = c; q.X -= c.Fx * c.Speed * back; q.Z -= c.Fz * c.Speed * back; _then.Add(q); } Moment(part, people, _then);
            }
        }
        readonly List<CrowdThreat> _then = new List<CrowdThreat>();

        void Moment(float dt, List<(CrowdAgent agent, V3 pos, float yaw, int frame, float dist)> people, List<CrowdThreat> cars)
        {
            _turn++;
            for (int i = 0; i < people.Count; i++)
            {
                var (a, pos, yaw, frame, dist) = people[i]; _by.TryGetValue(a, out var p); if (p == null && (a.Once && !a.Wary || dist > Reach || cars.Count == 0)) continue;
                if (p == null)
                {
                    if (!Notice(pos.X, pos.Y, pos.Z, cars, out int c, out float side, out float t, out bool touch)) continue;
                    p = _free.Count > 0 ? _free.Pop() : new Person(); p.Agent = a; p.X = pos.X; p.Y = pos.Y; p.Z = pos.Z; p.Yaw = yaw; p.VX = p.VZ = p.Phase = p.Tip = p.Impact = 0f; p.Quick = 0.5f + 0.5f * Rank(a); _by[a] = p; Start(p, cars[c], side, t, touch, cars);
                }
                p.Seen = _turn; p.Walks = frame < PeopleKit.WalkFrames; Move(p, dt, pos, yaw, cars);
            }
            foreach (var kv in _by) if (kv.Value.Seen != _turn || kv.Value.Doing == Doing.Joining && kv.Value.Time >= JoinSeconds) _drop.Add(kv.Key);
            for (int i = 0; i < _drop.Count; i++) { _free.Push(_by[_drop[i]]); _by.Remove(_drop[i]); } _drop.Clear();
        }
        const float JoinSeconds = 0.45f;
        static float Rank(CrowdAgent a) { float r = a.Offset * 0.37f + a.Rank; return r - (float)Math.Floor(r); }

        /// <summary>Whether a car is about to run a person over: how soon, on which side of its path they stand (1 right of it), and whether it touches them already.</summary>
        static bool Danger(in CrowdThreat c, float x, float y, float z, float margin, out float side, out float time, out bool touch)
        {
            side = 1f; time = 99f; touch = false; if (Math.Abs(y - c.Y) > 2.2f) return false; c.Local(x, z, out float al, out float ac); float v = Math.Abs(c.Speed);
            if (al < c.Front + Radius && al > -c.Rear - Radius && Math.Abs(ac) < c.Half + Radius) { side = ac < 0f ? -1f : 1f; time = 0f; touch = true; return true; }
            if (v < 1.2f) return false; float d = c.Speed > 0f ? al - c.Front : -al - c.Rear, reach = v * SeeAhead + 1f; if (d > reach || d < -(c.Front + c.Rear) - 0.3f) return false;
            float way = Math.Max(0f, d), bend = Math.Max(-0.12f, Math.Min(0.12f, c.Turn / v)); float path = 0.5f * bend * way * way * (c.Speed > 0f ? 1f : -1f), miss = ac - path;      // where it will be when it gets here, if it goes on turning as it does now
            if (Math.Abs(miss) > c.Half + margin) return false; side = miss < 0f ? -1f : 1f; time = way / v; if (d < 0f) return Math.Abs(ac) < c.Half + 0.30f;      // already beside it: only when it comes closer still
            return true;
        }

        bool Notice(float x, float y, float z, List<CrowdThreat> cars, out int which, out float side, out float time, out bool touch)
        {
            which = -1; side = 1f; time = 99f; touch = false;
            for (int i = 0; i < cars.Count; i++) { float dx = cars[i].X - x, dz = cars[i].Z - z; if (dx * dx + dz * dz > 90f * 90f) continue; if (Danger(cars[i], x, y, z, Beside, out float s, out float t, out bool h) && (t < time || h && !touch)) { which = i; side = s; time = t; touch = h; } }
            return which >= 0;
        }

        void Start(Person p, in CrowdThreat c, float side, float time, bool touch, List<CrowdThreat> cars)
        {
            if (touch) { Touch(p, c); return; }
            Choose(p, c, side, time, cars); To(p, Doing.Startled); p.Wait = Math.Min(0.10f + 0.28f * p.Quick, time * 0.25f);
        }
        static void To(Person p, Doing d) { p.Doing = d; p.Time = 0f; }

        /// <summary>Which way to run: off the car's path on the nearer side, a little along with it; the other side when a wall is there, or when they stand in its middle and only the other side is off the road.</summary>
        void Choose(Person p, in CrowdThreat c, float side, float time, List<CrowdThreat> cars)
        {
            float s = c.Speed < 0f ? -1f : 1f; c.Local(p.X, p.Z, out _, out float ac); bool middle = Math.Abs(ac) < 0.35f * c.Half;
            if (OffRoad != null && middle) { c.World(0f, ac + side * 4f, out float ax, out float az); c.World(0f, ac - side * 4f, out float bx, out float bz); float ox = p.X - c.X, oz = p.Z - c.Z, al = ox * c.Fx + oz * c.Fz; if (!OffRoad(ax + c.Fx * al, az + c.Fz * al) && OffRoad(bx + c.Fx * al, bz + c.Fz * al)) side = -side; }
            Way(c, side, s, out float dx, out float dz);
            if (Free != null) { float here = Free(p.X, p.Y, p.Z, dx, dz, 4f); if (here < 1.8f) { Way(c, -side, s, out float ex, out float ez); if (middle && Free(p.X, p.Y, p.Z, ex, ez, 4f) > here + 0.5f) { side = -side; dx = ex; dz = ez; } else { dx = c.Fx * s * 0.9f + dx * 0.3f; dz = c.Fz * s * 0.9f + dz * 0.3f; float l = (float)Math.Sqrt(dx * dx + dz * dz); dx /= l; dz /= l; } } }
            p.Over = false;
            if (cars.Count > 1 && Meets(p, cars, c, dx, dz))
            {   // they look both ways: not in front of a danfo in the other lane (seen in the game's own pictures, 2026-12-28). The other side, if there is time to get across and nothing comes there
                Way(c, -side, s, out float ex, out float ez); if ((Math.Abs(ac) + c.Half + Radius + 0.2f) / Pace + 0.45f < time && (Free == null || Free(p.X, p.Y, p.Z, ex, ez, 4f) > 3f) && !Meets(p, cars, c, ex, ez)) { side = -side; dx = ex; dz = ez; p.Over = true; }
            }
            p.Side = side; p.DirX = dx; p.DirZ = dz;
        }
        const float Pace = 4.2f;
        /// <summary>Whether somebody who runs this way comes in front of another vehicle in the next two seconds: they run about three metres and stop to look.</summary>
        static bool Meets(Person p, List<CrowdThreat> cars, in CrowdThreat from, float dx, float dz)
        {
            for (int i = 0; i < cars.Count; i++)
            {
                var k = cars[i]; if (k.X == from.X && k.Z == from.Z || Math.Abs(k.Speed) < 1.2f || Math.Abs(p.Y - k.Y) > 2.2f) continue; float ex = k.X - p.X, ez = k.Z - p.Z; if (ex * ex + ez * ez > 60f * 60f) continue;
                for (float t = 0.25f; t <= 2f; t += 0.25f) { float go = Math.Min(3.4f, Math.Max(0f, t - 0.2f) * Pace); k.Local(p.X + dx * go, p.Z + dz * go, out float al, out float ac); al -= k.Speed * t; if (Math.Abs(ac) < k.Half + 0.5f && al < k.Front + 1.2f && al > -k.Rear - 0.6f) return true; }
            }
            return false;
        }
        static void Way(in CrowdThreat c, float side, float s, out float dx, out float dz) { const float along = 0.32f; float n = (float)Math.Sqrt(1f + along * along); dx = (c.Fz * side + c.Fx * s * along) / n; dz = (-c.Fx * side + c.Fz * s * along) / n; }

        /// <summary>The car has them: it gives them some of its speed and shoves them to its side.</summary>
        void Touch(Person p, in CrowdThreat c)
        {
            c.Local(p.X, p.Z, out float al, out float ac); float v = Math.Abs(c.Speed), s = c.Speed < 0f ? -1f : 1f; if (Math.Abs(ac) > 0.12f || p.Side == 0f) p.Side = ac < 0f ? -1f : 1f;
            if (v < 0.7f) { Clear(p, c, false); if (p.Doing != Doing.Returning) To(p, Doing.Returning); return; }                  // a car that stands is an obstacle to walk round
            bool ahead = c.Speed > 0f ? al > c.Front - 0.9f : al < -c.Rear + 0.9f; float along = ahead ? Math.Min(v, 9f) * 0.75f : Math.Min(v, 9f) * 0.25f, across = Math.Min(6.5f, Math.Max(2.4f, v * 0.36f));
            bool fresh = p.Doing != Doing.Pushed; p.VX = c.Fx * s * along + c.Fz * p.Side * across; p.VZ = c.Fz * s * along - c.Fx * p.Side * across; p.Impact = fresh ? v : Math.Max(p.Impact, v); Clear(p, c, ahead);
            if (fresh) { Pushes++; Touches.Add(new CrowdTouch { X = p.X, Y = p.Y + 0.9f, Z = p.Z, Speed = v, Player = c.Player }); To(p, Doing.Pushed); }
        }

        /// <summary>Out of the car's box: in front of it (the bumper carries them along until they are past its side), or at its side.</summary>
        void Clear(Person p, in CrowdThreat c, bool ahead)
        {
            c.Local(p.X, p.Z, out float al, out float ac); if (al >= c.Front + Radius || al <= -c.Rear - Radius || Math.Abs(ac) >= c.Half + Radius) return;
            if (ahead) al = c.Speed < 0f ? -c.Rear - Radius : c.Front + Radius;
            else { float f = c.Front + Radius - al, r = al + c.Rear + Radius, q = c.Half + Radius - Math.Abs(ac); if (q <= f && q <= r) ac = (ac < 0f ? -1f : 1f) * (c.Half + Radius); else if (f < r) al = c.Front + Radius; else al = -c.Rear - Radius; }
            c.World(al, ac, out p.X, out p.Z);
        }

        void Move(Person p, float dt, V3 plan, float planYaw, List<CrowdThreat> cars)
        {
            p.Time += dt; bool child = p.Agent.Child; float top = (child ? 3.9f : 4.4f) + 1.1f * (1f - p.Quick);
            bool danger = Notice(p.X, p.Y, p.Z, cars, out int c, out float side, out float time, out bool touch);
            if (danger && touch && p.Doing != Doing.Down && p.Doing != Doing.Rising) Touch(p, cars[c]);
            else if (danger && touch) Clear(p, cars[c], false);
            float walk = Math.Max(1.0f, p.Agent.Speed);
            switch (p.Doing)
            {
                case Doing.Startled:
                    if (danger) Face(p, cars[c].X - p.X, cars[c].Z - p.Z, dt, 420f); Slow(p, dt, 9f); if (p.Time >= p.Wait) { To(p, Doing.Running); p.Phase = p.Side > 0f ? 0f : 0.5f; Ran++; }
                    break;
                case Doing.Running:
                    if (danger && time < SeeAhead && p.Time > 0.5f && side != p.Side && !p.Over) { cars[c].Local(p.X, p.Z, out _, out float ac); if (Math.Abs(ac) > 0.5f) Choose(p, cars[c], side, time, cars); }      // the car has turned after them
                    if (!danger && p.Time > 0.75f || p.Time > 4.5f) { To(p, Doing.Looking); p.Wait = 1.1f + 1.6f * p.Quick; break; }
                    p.VX += (p.DirX * top - p.VX) * Math.Min(1f, dt * 5.5f); p.VZ += (p.DirZ * top - p.VZ) * Math.Min(1f, dt * 5.5f); Face(p, p.VX, p.VZ, dt, 620f);
                    if (Free != null && ((_turn + (int)(p.Quick * 97f)) & 3) == 0 && Free(p.X, p.Y, p.Z, p.DirX, p.DirZ, 1.2f) < 0.6f) { p.VX = p.VZ = 0f; if (danger) { float x = p.DirX; p.DirX = p.DirZ; p.DirZ = -x; } else { To(p, Doing.Looking); p.Wait = 1.5f; } }
                    break;
                case Doing.Looking:
                    Slow(p, dt, 6f); if (danger) { Choose(p, cars[c], side, time, cars); To(p, Doing.Startled); p.Wait = 0.06f; break; }
                    if (p.Time > 0.25f && Nearest(p, cars, out float nx, out float nz)) Face(p, nx - p.X, nz - p.Z, dt, 260f); if (p.Time > p.Wait) To(p, Doing.Returning);
                    break;
                case Doing.Returning:
                {
                    if (danger && !touch) { Choose(p, cars[c], side, time, cars); To(p, Doing.Startled); p.Wait = 0.1f + 0.2f * p.Quick; break; }
                    float tx = plan.X, tz = plan.Z; bool blocked = Beyond(cars, plan.Y, ref tx, ref tz); if (blocked) { float wx = tx - p.X, wz = tz - p.Z; if (wx * wx + wz * wz < 0.09f) { Slow(p, dt, 6f); break; } }      // a car stands where they were: they wait beside it
                    Round(p, cars, ref tx, ref tz); float dx = tx - p.X, dz = tz - p.Z, d = (float)Math.Sqrt(dx * dx + dz * dz), gx = plan.X - p.X, gz = plan.Z - p.Z, gap = (float)Math.Sqrt(gx * gx + gz * gz);
                    if (!blocked && (gap < 0.35f || gap < 0.9f && p.Time > 20f)) { To(p, Doing.Joining); p.FromX = p.X - plan.X; p.FromZ = p.Z - plan.Z; p.FromYaw = Turn(planYaw, p.Yaw); break; }
                    float want = Math.Min(p.Agent.Walks ? walk + 0.75f : 1.45f, 0.5f + gap * 1.6f + (p.Walks ? walk : 0f)); if (gap > 9f) want = Math.Max(want, 2.3f); float ux = dx / Math.Max(d, 0.01f), uz = dz / Math.Max(d, 0.01f); p.VX += (ux * want - p.VX) * Math.Min(1f, dt * 4f); p.VZ += (uz * want - p.VZ) * Math.Min(1f, dt * 4f); Face(p, p.VX, p.VZ, dt, 300f);
                    break;
                }
                case Doing.Joining:
                {   // the last bit back into the plan, without a step in place or facing
                    float k = Math.Min(1f, p.Time / JoinSeconds); k = 1f - k * k * (3f - 2f * k); p.X = plan.X + p.FromX * k; p.Y = plan.Y; p.Z = plan.Z + p.FromZ * k; p.Yaw = planYaw + p.FromYaw * k; p.VX = p.VZ = 0f; return;
                }
                case Doing.Pushed:
                {
                    float v0 = (float)Math.Sqrt(p.VX * p.VX + p.VZ * p.VZ); if (v0 > 0.6f) Face(p, p.VX, p.VZ, dt, 500f); Slow(p, dt, 7.5f); bool hard = p.Impact * 3.6f > HardKmh; p.Tip += ((hard ? 30f : 10f) - p.Tip) * Math.Min(1f, dt * 7f);
                    if (v0 < 0.7f && p.Time > 0.35f) { p.VX = p.VZ = 0f; To(p, hard ? Doing.Down : Doing.Rising); p.Wait = 0.7f + 0.8f * p.Quick; }
                    if (Free != null && v0 > 1f && Free(p.X, p.Y, p.Z, p.VX / v0, p.VZ / v0, 1f) < 0.45f) { p.VX *= -0.15f; p.VZ *= -0.15f; }
                    break;
                }
                case Doing.Down: p.Tip += (TipDown - p.Tip) * Math.Min(1f, dt * 9f); if (p.Time > p.Wait) To(p, Doing.Rising); break;
                case Doing.Rising: p.Tip += (0f - p.Tip) * Math.Min(1f, dt * 5f); if (p.Time > RiseSeconds) { p.Tip = 0f; To(p, Doing.Looking); p.Wait = 1.2f + 1.2f * p.Quick; } break;
            }
            p.X += p.VX * dt; p.Z += p.VZ * dt; float speed = (float)Math.Sqrt(p.VX * p.VX + p.VZ * p.VZ); float cycle = p.Doing == Doing.Running ? (child ? RunCycleChild : RunCycle) : child ? WalkCycleChild : WalkCycle; p.Phase = (p.Phase + speed * dt / cycle) % 1f;
            for (int i = 0; i < cars.Count; i++) { if (Math.Abs(cars[i].Speed) < 0.7f || p.Doing != Doing.Pushed) { if (Math.Abs(p.Y - cars[i].Y) < 2.2f) Clear(p, cars[i], false); } }      // nobody ends a step inside a car
            if (Ground != null) { float y = Ground(p.X, p.Z, p.Y); p.Y += Math.Max(-3f * dt, Math.Min(3f * dt, y - p.Y)); }
        }
        const float RiseSeconds = 0.75f;

        static void Slow(Person p, float dt, float by) { float v = (float)Math.Sqrt(p.VX * p.VX + p.VZ * p.VZ), n = Math.Max(0f, v - by * dt), k = v > 1e-4f ? n / v : 0f; p.VX *= k; p.VZ *= k; }
        static float Turn(float from, float to) { float d = (to - from) % 360f; return d > 180f ? d - 360f : d < -180f ? d + 360f : d; }
        static void Face(Person p, float dx, float dz, float dt, float perSecond) { if (dx * dx + dz * dz < 1e-4f) return; float d = Turn(p.Yaw, (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI)), m = perSecond * dt; p.Yaw += Math.Max(-m, Math.Min(m, d)); }
        static bool Nearest(Person p, List<CrowdThreat> cars, out float x, out float z) { float b = 40f * 40f; x = z = 0f; bool any = false; foreach (var c in cars) { float dx = c.X - p.X, dz = c.Z - p.Z, q = dx * dx + dz * dz; if (q < b) { b = q; x = c.X; z = c.Z; any = true; } } return any; }

        /// <summary>A place inside a standing car becomes the nearest one beside it.</summary>
        static bool Beyond(List<CrowdThreat> cars, float y, ref float x, ref float z)
        {
            foreach (var c in cars) { if (Math.Abs(y - c.Y) > 2.2f) continue; c.Local(x, z, out float al, out float ac); if (al >= c.Front + Radius || al <= -c.Rear - Radius || Math.Abs(ac) >= c.Half + Radius) continue; c.World(al, (ac < 0f ? -1f : 1f) * (c.Half + Radius + 0.1f), out x, out z); return true; }
            return false;
        }

        /// <summary>A standing car on the way back: the next corner to walk to instead of through it.</summary>
        static void Round(Person p, List<CrowdThreat> cars, ref float tx, ref float tz)
        {
            foreach (var c in cars)
            {
                if (Math.Abs(c.Speed) > 1.2f || Math.Abs(p.Y - c.Y) > 2.2f) continue; c.Local(p.X, p.Z, out float a, out float b); c.Local(tx, tz, out float e, out float f); float h = c.Half + Radius + 0.12f, front = c.Front + Radius + 0.12f, rear = -c.Rear - Radius - 0.12f;
                if (!Crosses(a, b, e, f, rear, front, h)) continue; float side = Math.Abs(b) > 0.3f ? Math.Sign(b) : f < 0f ? -1f : 1f, out_ = side * (h + 0.25f); bool past = Math.Abs(b) >= h - 0.02f;
                float goal = past ? (e > a ? front + 0.25f : rear - 0.25f) : a > front - 0.02f || a < rear + 0.02f ? a : (a > (front + rear) * 0.5f ? front + 0.2f : rear - 0.2f); c.World(goal, out_, out tx, out tz); return;
            }
        }
        /// <summary>Whether the way from (a, b) to (e, f) goes through the box [rear, front] x [-h, h].</summary>
        static bool Crosses(float a, float b, float e, float f, float rear, float front, float h)
        {
            float t0 = 0f, t1 = 1f, da = e - a, db = f - b; if (!Cut(a, da, rear + 0.03f, front - 0.03f, ref t0, ref t1) || !Cut(b, db, -h + 0.03f, h - 0.03f, ref t0, ref t1)) return false; return t1 > t0 + 1e-4f;
        }
        static bool Cut(float p, float d, float lo, float hi, ref float t0, ref float t1) { if (Math.Abs(d) < 1e-6f) return p > lo && p < hi; float a = (lo - p) / d, b = (hi - p) / d; if (a > b) { float q = a; a = b; b = q; } if (a > t0) t0 = a; if (b < t1) t1 = b; return t1 > t0; }

        /// <summary>What to draw of a person who reacts. `run`, `fall`: where the figure's running and stumbling frames begin; without them (`run` below 0) the walk is played instead.</summary>
        public static CrowdPose Pose(Person p, int run, int runFrames, int fall, double time)
        {
            var o = new CrowdPose { X = p.X, Y = p.Y, Z = p.Z, Yaw = p.Yaw, Tip = fall >= 0 ? p.Tip : p.Tip * 0.5f }; float v = (float)Math.Sqrt(p.VX * p.VX + p.VZ * p.VZ); int still = PeopleKit.WalkFrames;
            void Cycle(int from, int n) { float f = p.Phase * n; int i = Math.Min(n - 1, (int)f); o.Frame = from + i; o.Next = from + (i + 1) % n; o.Mix = f - i; o.Moving = true; }
            switch (p.Doing)
            {
                case Doing.Running: if (run >= 0) Cycle(run, runFrames); else Cycle(0, PeopleKit.WalkFrames); break;
                case Doing.Pushed: if (fall >= 0) { o.Frame = fall; o.Next = fall + 1; o.Mix = p.Impact * 3.6f > HardKmh ? Smooth((p.Time - 0.15f) / 0.4f) : 0f; } else o.Frame = o.Next = still; o.Moving = true; break;
                case Doing.Down: o.Frame = o.Next = fall >= 0 ? fall + 1 : still; break;
                case Doing.Rising: o.Frame = fall >= 0 ? (p.Impact * 3.6f > HardKmh ? fall + 1 : fall) : still; o.Next = still; o.Mix = Smooth(p.Time / RiseSeconds); break;
                default: if (v > 0.35f) Cycle(0, PeopleKit.WalkFrames); else { double u = (time * 0.22 + p.Agent.Offset) % 1.0; if (u < 0) u += 1.0; u *= PeopleKit.IdleFrames; int i = Math.Min(PeopleKit.IdleFrames - 1, (int)u); o.Frame = still + i; o.Next = still + (i + 1) % PeopleKit.IdleFrames; o.Mix = (float)(u - i); } break;
            }
            return o;
        }
        static float Smooth(float x) { x = x < 0f ? 0f : x > 1f ? 1f : x; return x * x * (3f - 2f * x); }
    }
}
