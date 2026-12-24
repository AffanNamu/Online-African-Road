using Unity.Netcode;

namespace ARO.Multiplayer
{
    /// <summary>What a player's car is doing in a race of the room. Where the car is comes from its transform. StartAt is the host's word for everybody, on the shared clock (NetworkManager.ServerTime).</summary>
    public struct NetRaceState : INetworkSerializable, System.IEquatable<NetRaceState>
    {
        public const byte None = 0, OnGrid = 1, Racing = 2, Home = 3;
        public byte Phase, Slot, Stage; public float Finish; public double StartAt;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        { s.SerializeValue(ref Phase); s.SerializeValue(ref Slot); s.SerializeValue(ref Stage); s.SerializeValue(ref Finish); s.SerializeValue(ref StartAt); }

        public bool Equals(NetRaceState o) => Phase == o.Phase && Slot == o.Slot && Stage == o.Stage && Finish == o.Finish && StartAt == o.StartAt;
        public override bool Equals(object o) => o is NetRaceState s && Equals(s);
        public override int GetHashCode() => (Phase | Slot << 8 | Stage << 16) ^ Finish.GetHashCode() ^ StartAt.GetHashCode();
    }
}
