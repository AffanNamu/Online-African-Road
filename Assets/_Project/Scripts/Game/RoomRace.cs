using System.Collections.Generic;
using System.Linq;
using ARO.Backend;
using ARO.Multiplayer;
using ARO.NetCore;
using Unity.Netcode;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// A race between the players of a room. RaceSession runs the race on each player's own device as always; this tells it who else is on the grid, when the signal comes (the same moment for all: the host sets it on
    /// the shared clock once everybody's car stands), where the others are and when they were home. Their cars are the ones everybody sees anyway (RemoteCar). No computer drivers: a room races against each other.
    /// </summary>
    public sealed class RoomRace : MonoBehaviour
    {
        GameServices _svc; double _readyAt = -1, _firstReady = -1, _startAt; NetRaceState _mine; readonly Dictionary<ulong, Racer> _racers = new Dictionary<ulong, Racer>(); float _nextLog;

        public void Init(GameServices svc) { _svc = svc; }

        ConvoyInfo Room { get { var m = _svc.Convoys.Mine.Value; return m != null && m.convoy != null && m.convoy.Exists ? m.convoy : null; } }
        /// <summary>The player is in a room on the road whose plan is a race.</summary>
        public bool On { get { var r = Room; return r != null && r.Driving && r.activity == RoomPlan.Race && _svc.Session.State == SessionState.InSession && !_svc.Session.IsStreet; } }
        public RaceEvent Event => Room != null ? RaceEvents.Find(Room.race) : null;
        public int Slot { get { var r = Room; return RoomPlan.Slot(r != null && r.members != null ? System.Array.ConvertAll(r.members, m => (m.player_id, m.is_leader)) : null, _svc.Profile != null ? _svc.Profile.id : null); } }
        static NetworkVehicle Me => NetworkVehicle.Active.FirstOrDefault(a => a.IsMine);
        /// <summary>The shared clock. On a guest the network's server time runs behind the host's and its local time ahead by the same amount: the truth lies in the middle.</summary>
        static double Now { get { var nm = NetworkManager.Singleton; return nm != null ? (nm.ServerTime.Time + nm.LocalTime.Time) * 0.5 : 0; } }
        void Publish() { var me = Me; if (me != null && me.IsSpawned && !me.Race.Value.Equals(_mine)) me.Race.Value = _mine; }

        /// <summary>A race is being set up: nobody has started yet and the player's car is not on the grid.</summary>
        public void Reset() { _racers.Clear(); _readyAt = -1; _startAt = 0; _mine.Phase = NetRaceState.None; _mine.Finish = 0f; Publish(); }
        /// <summary>The player's car stands on the grid and their world is built.</summary>
        public void Ready(int stage) { _readyAt = Now; _mine.Phase = NetRaceState.OnGrid; _mine.Slot = (byte)Slot; _mine.Stage = (byte)stage; _mine.Finish = 0f; Publish(); Debug.Log($"[RoomRace] on the grid, place {_mine.Slot}"); }
        public void Home(float time) { _mine.Phase = NetRaceState.Home; _mine.Finish = time; Publish(); Debug.Log($"[RoomRace] home after {time:F2}"); }

        /// <summary>The race clock; null while the grid is still filling.</summary>
        public float? Clock => _readyAt < 0 ? null : RoomRaceRules.Clock(Now, _startAt, _readyAt);
        public int OnGrid => NetworkVehicle.Active.Count(a => a.Race.Value.Phase == NetRaceState.OnGrid);
        public int Members => Room != null ? Room.member_count : 1;

        void Update()
        {
            if (_svc == null || !On) { _firstReady = -1; return; }
            Publish();
            foreach (var a in NetworkVehicle.Active) if (a.Race.Value.StartAt > _startAt && _readyAt >= 0 && a.Race.Value.StartAt > _readyAt) { _startAt = a.Race.Value.StartAt; if (_mine.Phase == NetRaceState.OnGrid) { _mine.Phase = NetRaceState.Racing; } Debug.Log($"[RoomRace] the signal comes in {_startAt - Now:F1} s"); }
            if (!_svc.Session.IsHost) return;
            int grid = OnGrid; if (grid == 0) { _firstReady = -1; return; } if (_firstReady < 0) _firstReady = Now;
            if (_mine.StartAt > Now) return;                                // one is already set
            if (RoomRaceRules.Start(Members, grid, Now - _firstReady)) { _mine.StartAt = Now + RoomRaceRules.LeadS; _firstReady = -1; Publish(); Debug.Log($"[RoomRace] start for {grid} of {Members} players"); }
        }

        /// <summary>Puts the others into the race and moves them to where their cars really are.</summary>
        public void Follow(RaceSim sim, RoadCorridor road, bool counting)
        {
            foreach (var a in NetworkVehicle.Active)
            {
                if (a.IsMine) continue; var st = a.Race.Value; bool there = st.Phase != NetRaceState.None && VehicleCatalog.Find(a.DefinitionText) != null; _racers.TryGetValue(a.OwnerClientId, out var r);
                if (r == null)
                {
                    if (!there || counting) continue;                       // the field is closed once the clock runs
                    r = RaceSim.Make(a.PlayerNameText, a.DefinitionText, st.Stage, 0.34f, false); r.Driver = RaceDriverKind.Online; r.TimeIsTold = true; var c = Color.HSVToRGB(Mathf.Repeat(0.55f + st.Slot * 0.23f, 1f), 0.7f, 0.85f); r.R = c.r; r.G = c.g; r.B = c.b;
                    sim.Join(r, st.Slot); _racers[a.OwnerClientId] = r; Debug.Log($"[RoomRace] {r.Name} is in the race: {r.VehicleId} stage {r.Stage} {r.Hp} hp");
                }
                if (st.Phase == NetRaceState.Home && st.Finish > 0f && !r.Finished) { r.FinishTime = st.Finish; Debug.Log($"[RoomRace] {r.Name} is home after {st.Finish:F2}"); }
                var p = a.transform.position; if (sim.Started && road.Spline.Nearest(p.x, p.z, 80f, out float s, out float lat, out _)) sim.Place(r, s, a.SpeedKmh / 3.6f, lat);
            }
            if (Time.unscaledTime > _nextLog && sim.Started) { _nextLog = Time.unscaledTime + 2f; Debug.Log($"[RoomRace] t={sim.Clock:F1} " + string.Join(" ", sim.Order().Select((x, i) => $"{i + 1}:{(x.IsPlayer ? "YOU" : x.Name)}:{x.S - sim.Track.StartS:F0}m"))); }
        }
    }
}
