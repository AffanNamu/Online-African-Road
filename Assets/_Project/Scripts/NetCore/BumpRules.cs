using System;
using System.Collections.Generic;

namespace ARO.NetCore
{
    /// <summary>
    /// When players' cars hit each other and what a hit may do (docs/MULTIPLAYER.md, "Players' cars hit each other"). Each player's own game moves their own car; it feels the others' cars as real bodies with their
    /// real weight, and the other game does the same for its own car. These are the limits that keep a hit a hit: no car is thrown, nobody can bar a road, and ramming others does not pay. Pure rules.
    /// </summary>
    public static class BumpRules
    {
        /// <summary>A car that has just come into the world, or was put somewhere else, hits nothing for a moment: nobody appears inside another car.</summary>
        public const float ArrivalS = 5f;
        /// <summary>Whoever has not touched their car for this long is away: nobody can push the car about, and it bars no road.</summary>
        public const float AwayS = 30f, AwayKmh = 2f;
        /// <summary>How long the other car moves freely after a hit before it goes back to where its driver's game says it is, and how long that takes.</summary>
        public const float FreeS = 0.25f, ReturnS = 0.6f;
        /// <summary>How much two cars bounce, and the little more that a hit may add to a car's speed than two bodies of these weights could do to each other (m/s).</summary>
        public const float Bounce = 0.25f, SlackMs = 0.8f;
        public const float MaxLiftMs = 0.6f;
        /// <summary>Deeper in each other than this (metres) for longer than that (seconds): something went wrong, the two pass through each other until they are apart.</summary>
        public const float DeepM = 0.9f, DeepS = 0.4f;

        /// <summary>How fast the two came together along the line of the hit, m/s: `mine` is my speed towards the other, `theirs` the other's towards me. Never below zero.</summary>
        public static float Closing(float mine, float theirs) => Math.Max(0f, mine + theirs);

        /// <summary>My part of the blame, 0 to 1: who drove into whom. Hit from behind while driving away, or while standing: 0. Two that meet head on share it by their speeds.</summary>
        public static float Blame(float mine, float theirs)
        {
            float a = Math.Max(0f, mine), b = Math.Max(0f, theirs); if (a + b < 0.01f) return 0.5f;
            return a / (a + b);
        }

        /// <summary>The most that a hit may change my car's speed, m/s: what two bodies of these weights do to each other, with the little bounce of metal.</summary>
        public static float MaxPush(float myKg, float theirKg, float closing) => Math.Max(0f, closing) * (1f + Bounce) * theirKg / Math.Max(1f, myKg + theirKg) + SlackMs;

        /// <summary>
        /// My speed the way I am pushed, m/s, after one step of touching: never more than the push of MaxPush, and never (much) more than the other car's own speed that way. Touching lasts many steps, and without the
        /// second limit a little too much in each of them adds up to a throw.
        /// </summary>
        public static float Along(float was, float now, float theirs, float closing, float myKg, float theirKg) => Math.Min(now, Math.Max(was, Math.Min(was + MaxPush(myKg, theirKg, closing), theirs + Bounce * Math.Max(0f, closing) + 0.6f)));

        /// <summary>The most that a hit may turn my car, degrees a second.</summary>
        public static float MaxSpin(float closing) => Math.Min(150f, 35f + 5f * Math.Max(0f, closing));

        /// <summary>
        /// A hit that only the other player's game saw (a car that just missed you here, there it did not). Your car feels it too, but never harder than what your own game thinks possible: a game that lies
        /// cannot throw you. Returns the change of your car's speed along the hit, m/s; 0 when it cannot have been.
        /// </summary>
        public static float Told(float told, float seenHere, float distance, float reach, float myKg, float theirKg)
        {
            if (float.IsNaN(told) || told <= 0f || distance > reach + 6f) return 0f;
            float closing = Math.Min(told, Math.Max(0f, seenHere) + 5f); return Math.Min(MaxPush(myKg, theirKg, closing) - SlackMs, 12f);
        }
    }

    /// <summary>
    /// Ramming on purpose: three hard hits of one's own making within a minute, and one's car passes through all others for a while. Counted by the player's own game and told to everybody; the games of the players
    /// who were hit count too (one watch for each other player), so a changed game gains nothing.
    /// </summary>
    public sealed class RamWatch
    {
        public const int Hits = 3; public const float WindowS = 60f, OutS = 45f, HardKmh = 25f, Fault = 0.7f, OneHitS = 2f;
        readonly Queue<double> _hits = new Queue<double>(); double _until = double.MinValue, _last = double.MinValue;
        /// <summary>A hit; true when it was the one that counts the car out.</summary>
        public bool Hit(double now, float closingKmh, float blame)
        {
            if (Out(now) || closingKmh < HardKmh || blame < Fault || now - _last < OneHitS) return false; _last = now;      // one crash touches several times
            _hits.Enqueue(now); while (_hits.Count > 0 && now - _hits.Peek() > WindowS) _hits.Dequeue();
            if (_hits.Count < Hits) return false; _hits.Clear(); _until = now + OutS; return true;
        }
        public bool Out(double now) => now < _until;
    }

    /// <summary>
    /// Barring the road: whoever leans against another player's car for three seconds and gets nowhere may pass through it. It stays open until the two are apart again. Told to the other game, so that it opens on both sides.
    /// </summary>
    public sealed class StuckWatch
    {
        public const float AfterS = 3f, SlowKmh = 7f, ApartM = 3f; float _t;
        public bool Open { get; private set; }
        /// <summary>One step. `gap` is the free space between the two cars in metres, `wants` whether the driver is on the pedal.</summary>
        public bool Step(float dt, bool touching, float kmh, bool wants, float gap)
        {
            if (Open) { if (gap > ApartM) { Open = false; _t = 0f; } return Open; }
            if (touching && wants && kmh < SlowKmh) _t += dt; else _t = Math.Max(0f, _t - dt * (touching ? 0.5f : 1f));
            if (_t >= AfterS) { Open = true; _t = 0f; } return Open;
        }
    }

    /// <summary>The ground a car (or the body behind it) covers, seen from above.</summary>
    public struct Footprint
    {
        public float X, Z, Yaw, HalfW, HalfL;
        public Footprint(float x, float z, float yaw, float halfW, float halfL) { X = x; Z = z; Yaw = yaw; HalfW = halfW; HalfL = halfL; }
        /// <summary>The free space between two, metres: exact while a side faces a side, a little too small corner to corner; below zero they overlap.</summary>
        public static float Gap(in Footprint a, in Footprint b) => Math.Max(Along(a, b), Along(b, a));
        static float Along(in Footprint a, in Footprint b)
        {
            double t = a.Yaw * Math.PI / 180.0; double fx = Math.Sin(t), fz = Math.Cos(t), dx = b.X - a.X, dz = b.Z - a.Z, r = (b.Yaw - a.Yaw) * Math.PI / 180.0, c = Math.Abs(Math.Cos(r)), s = Math.Abs(Math.Sin(r));
            double l = Math.Abs(dx * fx + dz * fz) - a.HalfL - b.HalfL * c - b.HalfW * s, w = Math.Abs(dx * fz - dz * fx) - a.HalfW - b.HalfL * s - b.HalfW * c; return (float)Math.Max(l, w);
        }
    }

    /// <summary>What a player's car says about hits, one byte beside its movement.</summary>
    [Flags] public enum BumpFlags : byte { None = 0, Arriving = 1, Away = 2, OutForRamming = 4, OffTheRace = 8 }

    public static class BumpPair
    {
        /// <summary>Do these two cars hit each other? Any reason on either side is enough for no; `open` is a StuckWatch of one of them.</summary>
        public static bool Solid(BumpFlags mine, BumpFlags theirs, bool fresh, bool open, bool rammer) => mine == BumpFlags.None && theirs == BumpFlags.None && fresh && !open && !rammer;
        /// <summary>In a race: whoever is home, creeps along or drives the wrong way round after the start does not stand in the others' way.</summary>
        public static bool OffTheRace(bool racing, bool finished, float sinceGo, float slowForS, bool wrongWay) => finished || racing && sinceGo > 6f && (slowForS > 4f || wrongWay);
        /// <summary>Follow the other's news with this strength (1 = exactly) so long after a hit; while the cars still press on each other it never gets the upper hand, or the other car would stand like a wall.</summary>
        public static float Follow(float sinceHit, bool touching)
        {
            float t = (sinceHit - BumpRules.FreeS) / BumpRules.ReturnS; t = Math.Max(0f, Math.Min(1f, t)); t = t * t * (3f - 2f * t); return touching ? Math.Min(t, 0.35f) : t;
        }
    }
}
