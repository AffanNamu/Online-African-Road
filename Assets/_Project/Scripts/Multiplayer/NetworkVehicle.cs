using System.Collections.Generic;
using ARO.NetCore;
using ARO.Vehicles;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace ARO.Multiplayer
{
    /// <summary>
    /// Networked avatar of a player's vehicle. The OWNER's avatar follows the local physics vehicle and publishes its state;
    /// everyone else sees that player's car with that player's driver at the wheel (RemoteCar). Transform is synced by OwnerNetworkTransform (interpolated).
    /// Until the owner sits in a vehicle nothing is shown. Not a trust boundary: money/rewards never depend on anything replicated here.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkVehicle : NetworkBehaviour
    {
        public static readonly List<NetworkVehicle> Active = new List<NetworkVehicle>();
        /// <summary>The members of a CONVOY's live session. Players met on the street are in <see cref="Active"/> only.</summary>
        public static readonly Roster Players = new Roster(8);
        const float StateHz = 10f;

        public readonly NetworkVariable<NetVehicleState> State = new NetworkVariable<NetVehicleState>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<FixedString32Bytes> PlayerName = new NetworkVariable<FixedString32Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>The model the player drives; empty while they sit in no vehicle.</summary>
        public readonly NetworkVariable<FixedString32Bytes> DefinitionId = new NetworkVariable<FixedString32Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>What the player's driver looks like (ARO.NetCore.DriverLook).</summary>
        public readonly NetworkVariable<byte> Look = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>The player's part in a race of the room (NetRaceState).</summary>
        public readonly NetworkVariable<NetRaceState> Race = new NetworkVariable<NetRaceState>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        RemoteCar _car; float _nextSend; OwnerNetworkTransform _sync; VehicleController _followed;

        public string Key => OwnerClientId.ToString();
        /// <summary>The player's name as a plain string (callers outside this assembly do not reference Unity.Collections).</summary>
        public string PlayerNameText => PlayerName.Value.ToString();
        public string DefinitionText => DefinitionId.Value.ToString();
        public bool IsMine => IsOwner;
        /// <summary>The other player's car as drawn here; null for one's own and while they sit in none.</summary>
        public VehicleController Shown => _car != null ? _car.Vehicle : null;
        public float SpeedKmh => VehicleNetCodec.DequantizeSpeed(State.Value.Speed);

        public override void OnNetworkSpawn()
        {
            Active.Add(this); _sync = GetComponent<OwnerNetworkTransform>();
            if (IsOwner)
            {
                PlayerName.Value = new FixedString32Bytes(Truncate(NetVisualContext.LocalName(), 28));
                Look.Value = NetVisualContext.LocalLook();
            }
            PlayerName.OnValueChanged += OnName;
            RefreshRoster();
        }

        public override void OnNetworkDespawn()
        {
            PlayerName.OnValueChanged -= OnName;
            Active.Remove(this);
            Players.Leave(Key);
            Hide();
        }

        /// <summary>At most 28 characters and 29 bytes: the network string holds 29, and a name in another alphabet needs two or three bytes a letter.</summary>
        static string Truncate(string s, int n)
        {
            if (string.IsNullOrEmpty(s)) return "Driver"; if (s.Length > n) s = s.Substring(0, n);
            while (s.Length > 1 && System.Text.Encoding.UTF8.GetByteCount(s) > 29) s = s.Substring(0, s.Length - 1);
            return char.IsHighSurrogate(s[s.Length - 1]) ? s.Substring(0, s.Length - 1) : s;
        }
        void OnName(FixedString32Bytes was, FixedString32Bytes now) { RefreshRoster(); if (_car != null) _car.SetName(now.ToString()); }
        void RefreshRoster() { if (NetVisualContext.InConvoy()) Players.Join(Key, PlayerName.Value.ToString()); }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner) OwnerTick(); else RemoteTick();
        }

        void OwnerTick()
        {
            var v = NetVisualContext.LocalVehicle(); string id = v != null && v.definition != null ? v.definition.id : "";
            if (v != null)
            {
                // Follow the physics vehicle; OwnerNetworkTransform replicates this transform. The first place in a vehicle is a jump, not a journey from the middle of the map.
                if (v != _followed && _sync != null && _sync.CanCommitToTransform) _sync.Teleport(v.transform.position, v.transform.rotation, Vector3.one);
                transform.SetPositionAndRotation(v.transform.position, v.transform.rotation);
            }
            _followed = v;
            if (DefinitionId.Value.ToString() != id) DefinitionId.Value = new FixedString32Bytes(id);
            if (v == null || Time.unscaledTime < _nextSend) return;
            _nextSend = Time.unscaledTime + 1f / StateHz;
            var st = NetVehicleState.From(v.LightsOn, v.Indicator, v.HornActive, v.BrakeLit, v.Reversing, SteerOf(v), v.SpeedKmh, v.damagePct, v.HighBeam, v.Hazard);
            if (!st.Equals(State.Value)) State.Value = st;
        }

        /// <summary>-1..1: how far the front wheels are turned.</summary>
        static float SteerOf(VehicleController v)
        {
            if (v.axles != null && v.definition != null) foreach (var a in v.axles) if (a.steer && a.left != null) return a.left.steerAngle / Mathf.Max(1f, v.definition.stats.maxSteerDeg);
            return 0f;
        }

        void RemoteTick()
        {
            string id = DefinitionId.Value.ToString();
            if (_car != null && (_car.DefinitionId != id || _car.Vehicle == null)) Hide();
            if (_car == null) { if (id.Length == 0) return; _car = RemoteCar.Create(this, id, Look.Value, PlayerNameText); if (_car == null) return; }
            _car.Apply(State.Value);
        }

        void Hide() { if (_car != null) Destroy(_car.gameObject); _car = null; }
    }
}
