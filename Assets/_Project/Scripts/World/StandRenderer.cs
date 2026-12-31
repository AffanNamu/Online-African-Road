using System.Collections.Generic;
using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.World
{
    /// <summary>
    /// The stands of the tyre menders near the player (RoadsideStands says where; the man himself is one of the crowd): one model in the traffic's own file format and with its material (tools/blender/vehicle_kit/stand.py),
    /// loaded with the first stand that comes near, so it costs no download anywhere else. A stand is solid where its things stand, up to a metre and a bit: nobody drives against the shade.
    /// </summary>
    public sealed class StandRenderer : MonoBehaviour
    {
        ChunkStreamer _streamer; TrafficManager _traffic; readonly List<CrowdAgent> _people = new List<CrowdAgent>(); readonly Dictionary<Vector2Int, (RoadsideStand Stand, TrafficModelFactory.Body Body)> _up = new Dictionary<Vector2Int, (RoadsideStand, TrafficModelFactory.Body)>();
        readonly Stack<TrafficModelFactory.Body> _free = new Stack<TrafficModelFactory.Body>(); readonly List<Vector2Int> _gone = new List<Vector2Int>(); readonly HashSet<Vector2Int> _seen = new HashSet<Vector2Int>(); float _next;
        /// <summary>The stands that are drawn now (test pages look for the nearest).</summary>
        public IEnumerable<RoadsideStand> Near { get { foreach (var s in _up.Values) yield return s.Stand; } }

        public void Init(ChunkStreamer streamer, TrafficManager traffic) { _streamer = streamer; _traffic = traffic; }

        void Update()
        {
            if (Time.time < _next || _streamer == null || !_traffic.ModelsReady) return; _next = Time.time + 0.5f; var cam = Camera.main; if (cam == null) return; int q = _traffic.quality; float reach = q == 0 ? 80f : q == 1 ? 130f : 180f; var eye = cam.transform.position;
            _people.Clear(); _streamer.CollectCrowd(_people); _seen.Clear(); RoadsideStand put = null; Vector2Int where = default; float best = 1e9f;
            foreach (var a in _people)
            {
                var s = a.Stand; if (s == null) continue; float dx = s.At.X - eye.x, dz = s.At.Z - eye.z, d = Mathf.Sqrt(dx * dx + dz * dz); var k = new Vector2Int(Mathf.RoundToInt(s.At.X * 2f), Mathf.RoundToInt(s.At.Z * 2f)); if (d > reach + 15f) continue; _seen.Add(k);
                if (d < reach && d < best && !_up.ContainsKey(k)) { best = d; put = s; where = k; }
            }
            _gone.Clear(); foreach (var k in _up.Keys) if (!_seen.Contains(k)) _gone.Add(k); foreach (var k in _gone) { var b = _up[k].Body; b.Go.SetActive(false); _free.Push(b); _up.Remove(k); }
            if (put != null) Put(put, where);      // one at a time
        }

        void Put(RoadsideStand s, Vector2Int key)
        {
            TrafficModelFactory.Body b; if (_free.Count > 0) b = _free.Pop();
            else
            {
                var m = TrafficModelFactory.Load(RoadsideStand.Model); if (m == null) { enabled = false; Debug.LogWarning("[Stands] no model of the tyre mender's stand: none are drawn"); return; }
                b = TrafficModelFactory.Create(m, null, _traffic.quality, transform, true); b.Go.name = "Stand_tyres"; var c = b.Go.GetComponent<BoxCollider>(); if (c != null) { c.center = new Vector3(0.05f, 0.55f, -0.45f); c.size = new Vector3(2.7f, 1.1f, 1.9f); }      // the bench, the tyres and the compressor; the shade and the sign stand over it
            }
            var o = s.Origin; b.Go.transform.SetPositionAndRotation(new Vector3(o.X, _streamer.route != null ? _streamer.route.GroundY(o.X, o.Z, s.At.Y) : s.At.Y, o.Z), Quaternion.Euler(0f, s.YawDeg, 0f)); b.Go.SetActive(true); _up[key] = (s, b);
            Debug.Log($"[Stands] a tyre mender's stand at ({o.X:F0}, {o.Z:F0}), {_up.Count} near");
        }
    }
}
