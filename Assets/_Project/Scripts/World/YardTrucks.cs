using System.Collections.Generic;
using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.World
{
    /// <summary>
    /// The trucks that stand in a depot with nobody in them (NetCore.StartPlaces.Parked): the street versions of the game's own trucks, a long one with its container among them, about 1 MB of files for all worlds together.
    /// They are made one a frame when the player is near the depot, before the first picture of a drive that starts there (Game/AreaLoader waits for Done), and are not drawn from far away.
    /// </summary>
    public sealed class YardTrucks : MonoBehaviour
    {
        const float Near = 260f, Far = 330f;
        SitePlate _plate; TrafficManager _traffic; int _next; readonly List<GameObject> _all = new List<GameObject>(); bool _shown = true;
        /// <summary>They all stand, or there is nothing to wait for.</summary>
        public bool Done => _plate == null || _next >= StartPlaces.Parked.Length;

        public void Init(RouteModel m, TrafficManager traffic) { _plate = StartPlaces.PlateOf(m, StartPlaces.Depot); _traffic = traffic; if (_plate == null) enabled = false; }

        /// <summary>Whether a drive from here has to wait for them.</summary>
        public bool ReadyAt(Vector3 at) => Done || Away(at) > Near;
        float Away(Vector3 p) => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(_plate.Cx, _plate.Cz));

        void Update()
        {
            var cam = Camera.main; if (cam == null) return; float d = Away(_traffic.player != null ? _traffic.player.position : cam.transform.position);
            if (d < Near) { if (!_shown) Show(true); if (!Done && VehicleModelFactory.BodyMaterial != null) Stand(StartPlaces.Parked[_next++]); } else if (d > Far && _shown && _all.Count > 0) Show(false);
        }

        void Show(bool on) { _shown = on; foreach (var g in _all) if (g != null) g.SetActive(on); }

        void Stand(StartPlaces.ParkedTruck t)
        {
            var model = TrafficModelFactory.Load(t.Model); if (model == null) return; var w = _plate.ToWorld(t.U, t.V); var rot = Quaternion.Euler(0f, _plate.HeadingDeg + t.YawDeg, 0f); var at = new Vector3(w.X, w.Y, w.Z) - rot * new Vector3(model.Centre.x, 0f, model.Centre.z);
            Put(model, new Color(t.R, t.G, t.B), at, rot); var body = string.IsNullOrEmpty(t.Body) ? null : TrafficModelFactory.Load(t.Body); if (body != null) Put(body, null, at + rot * new Vector3(model.King.x - body.King.x, 0f, model.King.z - body.King.z), rot);
            if (Done) Debug.Log($"[Yard] {_all.Count} vehicles stand in the depot");
        }

        void Put(TrafficModelFactory.Model m, Color? paint, Vector3 at, Quaternion rot)
        {
            var b = TrafficModelFactory.Create(m, paint, _traffic.quality, transform, true); b.Go.name = "Yard_" + m.Id; b.Go.transform.SetPositionAndRotation(at, rot); b.Lights(false, 0, false, 0f, 0f); _all.Add(b.Go);
        }
    }
}
