using ARO.NetCore;
using Unity.Netcode;
using UnityEngine;

namespace ARO.Multiplayer
{
    /// <summary>The clock that all players of a session share, in seconds. On a guest the network's server time runs behind the host's and its local time ahead by the same amount: the truth lies in the middle.</summary>
    public static class NetClock
    {
        static double _net, _at; static bool _marked;
        static double Read() { var nm = NetworkManager.Singleton; return nm != null ? (nm.ServerTime.Time + nm.LocalTime.Time) * 0.5 : 0; }
        /// <summary>Once a picture. The clock only goes on from picture to picture, but the physics take several steps between two of them: each step has its own moment.</summary>
        public static void Mark() { _net = Read(); _at = Time.timeAsDouble; _marked = _net > 0; }
        public static double Now => _marked && Time.inFixedTimeStep ? _net + (Time.fixedTimeAsDouble - _at) : Read();
        /// <summary>The moment at which the physics bodies are where they are (the last step, a little before the picture).</summary>
        public static double LastStep => Read() - System.Math.Max(0.0, System.Math.Min(0.05, Time.timeAsDouble - Time.fixedTimeAsDouble));
    }

    /// <summary>Where a player's car is and how it moves, stamped with the shared clock (37 bytes). Written by its driver's game, at most StreetRules.TicksPerSecond times a second; a car that stands sends nothing. The figures live in ARO.NetCore.CarMotion.</summary>
    public struct NetMotion : INetworkSerializable, System.IEquatable<NetMotion>
    {
        public double At; public float X, Y, Z; public short Yaw, Pitch, Roll, Vx, Vy, Vz, YawRate;
        /// <summary>The body behind a long truck (TrailerNet), and what the car says about hits (BumpFlags).</summary>
        public byte Body; public sbyte Bend; public byte Flags;

        public static NetMotion From(in CarMotion m, double at, byte body, sbyte bend, BumpFlags flags) => new NetMotion
        {
            At = at, X = m.X, Y = m.Y, Z = m.Z, Yaw = CarMotion.Angle(m.Yaw), Pitch = CarMotion.Angle(m.Pitch), Roll = CarMotion.Angle(m.Roll), Vx = CarMotion.Rate(m.Vx), Vy = CarMotion.Rate(m.Vy), Vz = CarMotion.Rate(m.Vz),
            YawRate = CarMotion.Rate(m.YawRate), Body = body, Bend = bend, Flags = (byte)flags
        };
        /// <summary>Has its driver's game said anything yet? (It says nothing before the driver sits in a vehicle.)</summary>
        public bool Known => At > 0;
        public float Age => (float)(NetClock.Now - At);
        public CarMotion Motion => new CarMotion
        {
            X = CarMotion.Place(X), Y = CarMotion.Place(Y), Z = CarMotion.Place(Z), Yaw = CarMotion.Angle(Yaw), Pitch = CarMotion.Angle(Pitch), Roll = CarMotion.Angle(Roll), Vx = CarMotion.Rate(Vx), Vy = CarMotion.Rate(Vy), Vz = CarMotion.Rate(Vz), YawRate = CarMotion.Rate(YawRate)
        };

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref At); s.SerializeValue(ref X); s.SerializeValue(ref Y); s.SerializeValue(ref Z); s.SerializeValue(ref Yaw); s.SerializeValue(ref Pitch); s.SerializeValue(ref Roll);
            s.SerializeValue(ref Vx); s.SerializeValue(ref Vy); s.SerializeValue(ref Vz); s.SerializeValue(ref YawRate); s.SerializeValue(ref Body); s.SerializeValue(ref Bend); s.SerializeValue(ref Flags);
        }
        public bool Equals(NetMotion o) => At == o.At && SameAs(o);
        /// <summary>The same but for the clock and a hair's breadth: nothing new to tell.</summary>
        public bool SameAs(in NetMotion o) => System.Math.Abs(X - o.X) < 0.02f && System.Math.Abs(Y - o.Y) < 0.02f && System.Math.Abs(Z - o.Z) < 0.02f && System.Math.Abs(Yaw - o.Yaw) < 20 && System.Math.Abs(Pitch - o.Pitch) < 40 && System.Math.Abs(Roll - o.Roll) < 40
            && System.Math.Abs(Vx - o.Vx) < 5 && System.Math.Abs(Vy - o.Vy) < 10 && System.Math.Abs(Vz - o.Vz) < 5 && System.Math.Abs(YawRate - o.YawRate) < 50 && Body == o.Body && System.Math.Abs(Bend - o.Bend) < 2 && Flags == o.Flags;
    }
}
