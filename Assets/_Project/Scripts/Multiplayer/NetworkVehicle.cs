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
    /// everyone else sees that player's car with that player's driver at the wheel (RemoteCar). Where the car is comes with <see cref="Motion"/>; hits between players: PlayerBumper.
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

        /// <summary>Where the car is and how it moves (NetMotion).</summary>
        public readonly NetworkVariable<NetMotion> Motion = new NetworkVariable<NetMotion>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>The client id + 1 of the player whose car this one may pass through, because it bars the road (StuckWatch); 0 with none.</summary>
        public readonly NetworkVariable<ulong> Passing = new NetworkVariable<ulong>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>Where this player asks the others to come: x, z, and in y the number of the ask, which grows with each new one; y = 0: nowhere.</summary>
        public readonly NetworkVariable<Vector3> Meet = new NetworkVariable<Vector3>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>The local player's own part of the session; null while there is none.</summary>
        public static NetworkVehicle Mine { get { foreach (var a in Active) if (a.IsMine && a.IsSpawned) return a; return null; } }
        /// <summary>Being asked, and asking, to become friends (ARO.NetCore.FriendAsk).</summary>
        public readonly FriendAsk Friend = new FriendAsk();
        /// <summary>The local player does not want to hear from this one: no words, no questions, no meeting places.</summary>
        public bool Muted; readonly TalkGate _said = new TalkGate(), _heard = new TalkGate(), _asked = new TalkGate();
        /// <summary>Somebody on this road said a word (the local player too).</summary>
        public static event System.Action<NetworkVehicle, RoadTalk.Word> Heard;
        /// <summary>Another player asks to be friends, answers, or the server has made the friendship.</summary>
        public static event System.Action<NetworkVehicle, FriendWord> FriendNews;

        /// <summary>Says a word to everybody on this road. False: too soon after the last ones, or nobody to say it to.</summary>
        public bool Say(byte word)
        {
            var w = RoadTalk.Find(word); if (w == null || !IsOwner || !IsSpawned || !_said.Try(Time.unscaledTimeAsDouble)) return false; SayRpc(word); Heard?.Invoke(this, w); return true;
        }
        [Rpc(SendTo.NotOwner, RequireOwnership = true)]
        void SayRpc(byte word)
        {
            var w = RoadTalk.Find(word); if (w == null || IsOwner || Muted || !_heard.Try(Time.unscaledTimeAsDouble)) return; if (_car != null) _car.Say(w.Text); Heard?.Invoke(this, w);
        }

        /// <summary>The convoy's leader drives out of this map by this road: everybody else hears it and comes along (GameFlow.LeadConvoy).</summary>
        public void TellJourney(string link) { if (IsOwner && IsSpawned) JourneyRpc(new FixedString64Bytes(link ?? "")); }
        public static event System.Action<NetworkVehicle, string> Journey;
        [Rpc(SendTo.NotOwner, RequireOwnership = true)]
        void JourneyRpc(FixedString64Bytes link) { if (!IsOwner && NetVisualContext.InConvoy() && OwnerClientId == NetworkManager.ServerClientId) Journey?.Invoke(this, link.ToString()); }      // the leader's game hosts the convoy

        /// <summary>To one player only: the question to be friends or the answer. `id`: the local player's own number, with a question or a yes.</summary>
        public void TellFriend(NetworkVehicle to, FriendWord what, string id)
        {
            if (to == null || !IsOwner || !IsSpawned || !to.IsSpawned) return; FriendRpc((byte)what, new FixedString64Bytes(id ?? ""), RpcTarget.Single(to.OwnerClientId, RpcTargetUse.Temp));
        }
        [Rpc(SendTo.SpecifiedInParams, RequireOwnership = true)]
        void FriendRpc(byte what, FixedString64Bytes id, RpcParams to)
        {
            if (IsOwner || Muted || what == (byte)FriendWord.Ask && !_asked.Try(Time.unscaledTimeAsDouble)) return; double now = Time.unscaledTimeAsDouble; bool news = false; var w = (FriendWord)what;
            if (w == FriendWord.Ask) news = Friend.AskedBy(id.ToString(), now); else if (w == FriendWord.Yes) news = Friend.Answered(true, id.ToString(), now); else if (w == FriendWord.No) news = Friend.Answered(false, null, now);
            else if (w == FriendWord.Done && Friend.Now == FriendAsk.State.Yes) { Friend.Done(true); news = true; }
            if (news) FriendNews?.Invoke(this, w);
        }

        RemoteCar _car; float _nextSend, _nextMove; PlayerBumper _bumper; Rigidbody _rb; VehicleController _followed;

        public string Key => OwnerClientId.ToString();
        /// <summary>The player's name as a plain string (callers outside this assembly do not reference Unity.Collections).</summary>
        public string PlayerNameText => PlayerName.Value.ToString();
        public string DefinitionText => DefinitionId.Value.ToString();
        public bool IsMine => IsOwner;
        /// <summary>The other player's car as drawn here; null for one's own and while they sit in none.</summary>
        public VehicleController Shown => _car != null ? _car.Vehicle : null;
        /// <summary>The other player's car in this player's physics.</summary>
        public RemoteBody Body => _car != null ? _car.Body : null;
        public float SpeedKmh => VehicleNetCodec.DequantizeSpeed(State.Value.Speed);

        public override void OnNetworkSpawn()
        {
            Active.Add(this);
            if (IsOwner)
            {
                PlayerName.Value = new FixedString32Bytes(Truncate(NetVisualContext.LocalName(), 28));
                Look.Value = NetVisualContext.LocalLook(); _bumper = gameObject.AddComponent<PlayerBumper>(); _bumper.Init(this);
            }
            PlayerName.OnValueChanged += OnName;
            RefreshRoster();
        }

        public override void OnNetworkDespawn()
        {
            PlayerName.OnValueChanged -= OnName;
            Active.Remove(this);
            Players.Leave(Key); if (_bumper != null) Destroy(_bumper);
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
            NetClock.Mark(); var v = NetVisualContext.LocalVehicle(); string id = v != null && v.definition != null ? v.definition.id : "";
            if (v != null)
            {
                transform.SetPositionAndRotation(v.transform.position, v.transform.rotation); if (v != _followed) { _rb = v.GetComponent<Rigidbody>(); _nextMove = 0f; }
            }
            _followed = v; var flags = _bumper.Say(); if (_bumper.Passing != Passing.Value) Passing.Value = _bumper.Passing; if (v != null) Tell(flags);
            if (DefinitionId.Value.ToString() != id) DefinitionId.Value = new FixedString32Bytes(id);
            if (v == null || Time.unscaledTime < _nextSend) return;
            _nextSend = Time.unscaledTime + 1f / StateHz;
            var st = NetVehicleState.From(v.LightsOn, v.Indicator, v.HornActive, v.BrakeLit, v.Reversing, SteerOf(v), v.SpeedKmh, v.damagePct, v.HighBeam, v.Hazard);
            if (!st.Equals(State.Value)) State.Value = st;
        }

        /// <summary>Where the car is now and how it moves, StreetRules.TicksPerSecond times a second while there is something new.</summary>
        void Tell(BumpFlags flags)
        {
            bool urgent = (BumpFlags)Motion.Value.Flags != flags; if (!urgent && Time.unscaledTime < _nextMove || _rb == null) return; _nextMove = Time.unscaledTime + 0.95f / StreetRules.TicksPerSecond;
            // a car that is held or carried (put back on the road, on the recovery truck) is where it is drawn: the physics may still have it where it left the road
            var t = _followed.transform; bool carried = _rb.isKinematic || _rb.constraints != RigidbodyConstraints.None || (_rb.position - t.position).sqrMagnitude > 9f; var at = carried ? t.position : _rb.position;
            var e = (carried ? t.rotation : _rb.rotation).eulerAngles; var m = new CarMotion { X = at.x, Y = at.y, Z = at.z, Yaw = e.y, Pitch = e.x, Roll = e.z };
            if (Time.timeScale > 0f && !carried) { var s = _rb.linearVelocity; m.Vx = s.x; m.Vy = s.y; m.Vz = s.z; m.YawRate = _rb.angularVelocity.y * Mathf.Rad2Deg; }      // in the menu the world stands still, and so does the car
            var (body, bend) = NetVisualContext.LocalTrailerNet(); var n = NetMotion.From(m, carried ? NetClock.Now : NetClock.LastStep, body, bend, flags); if (!n.Known || Motion.Value.Known && n.SameAs(Motion.Value) && !m.Moving) return; Motion.Value = n;
        }

        /// <summary>Another player's game: its car hit this one, so fast, in this direction, at this place.</summary>
        [Rpc(SendTo.Owner)]
        public void TellHitRpc(ulong from, float closing, Vector3 direction, Vector3 point) { if (_bumper != null) _bumper.ToldOf(from, closing, direction, point); }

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
            if (_car == null) { if (id.Length == 0 || !Motion.Value.Known) return; _car = RemoteCar.Create(this, id, Look.Value, PlayerNameText); if (_car == null) return; }
            _car.Apply(State.Value); transform.SetPositionAndRotation(_car.transform.position, _car.transform.rotation);
        }

        void Hide() { if (_car != null) Destroy(_car.gameObject); _car = null; }
    }
}
