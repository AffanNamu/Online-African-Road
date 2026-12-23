using System.Collections.Generic;
using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.World
{
    /// <summary>
    /// The cars at the kerb, near the player: where a route has a row of parked cars (the prop aro_car_parked_set_a, drawn by the PropInstancer), the row is taken over by the traffic's own vehicle models,
    /// with nobody at the wheel. Which cars stand in a row follows from its place, so everybody sees the same ones. Farther off the simple row is drawn as before, and its colliders stay in use.
    /// </summary>
    public sealed class ParkedCars : MonoBehaviour
    {
        public const string Row = "aro_car_parked_set_a"; const float Pitch = 5.6f;
        sealed class Set { public Matrix4x4 At; public readonly List<TrafficModelFactory.Body> Cars = new List<TrafficModelFactory.Body>(); public int Next; public bool Seen; public float D; }

        PropInstancer _rows; TrafficManager _traffic; readonly Dictionary<Vector3Int, Set> _sets = new Dictionary<Vector3Int, Set>(); readonly Dictionary<string, Stack<TrafficModelFactory.Body>> _pool = new Dictionary<string, Stack<TrafficModelFactory.Body>>();
        readonly List<Matrix4x4> _found = new List<Matrix4x4>(); readonly List<Vector3Int> _gone = new List<Vector3Int>(); static readonly RaycastHit[] Hits = new RaycastHit[8]; float _next; int _standing;

        public void Init(PropInstancer rows, TrafficManager traffic) { _rows = rows; _traffic = traffic; rows.TakenOver = Covers; }
        void OnDestroy() { if (_rows != null) _rows.TakenOver = null; }

        static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 2f);
        /// <summary>Whether a row is complete here, so the simple one is not drawn.</summary>
        bool Covers(PropInstancer.Plan plan, Matrix4x4 at) => plan.Id == Row && _sets.TryGetValue(Key(at.GetColumn(3)), out var s) && s.Next >= 3;

        void Update()
        {
            var cam = Camera.main; if (_rows == null || cam == null || !_traffic.ModelsReady) return; int q = _traffic.quality; float reach = q == 0 ? 55f : q == 1 ? 90f : 140f; int most = q == 0 ? 9 : q == 1 ? 21 : 42;
            if (Time.time >= _next)
            {
                _next = Time.time + 0.4f; var eye = cam.transform.position; _found.Clear(); _rows.Find(Row, eye, reach + 15f, _found); foreach (var s in _sets.Values) s.Seen = false;
                foreach (var m in _found)
                {
                    float d = Vector3.Distance(eye, m.GetColumn(3)); var k = Key(m.GetColumn(3)); if (_sets.TryGetValue(k, out var s)) { s.Seen = true; s.D = d; }
                    else if (d < reach && (_sets.Count + 1) * 3 <= most) _sets[k] = new Set { At = m, Seen = true, D = d };
                }
                _gone.Clear(); foreach (var kv in _sets) if (!kv.Value.Seen) _gone.Add(kv.Key); foreach (var k in _gone) { foreach (var c in _sets[k].Cars) Return(c); _sets.Remove(k); }
            }
            Set near = null; foreach (var s in _sets.Values) if (s.Next < 3 && (near == null || s.D < near.D)) near = s; if (near != null) Park(near);      // one car a frame
        }

        void Park(Set s)
        {
            int slot = s.Next++; var p = (Vector3)s.At.GetColumn(3); int h = Mix(Mathf.RoundToInt(p.x * 2f) * 73856093 ^ Mathf.RoundToInt(p.z * 2f) * 19349663 ^ slot * 83492791); if (h % 100 < 14) return;      // here and there a free place
            var look = h % 100 < 22 ? new TrafficFleet.Look("keke_01") : h % 100 < 28 ? new TrafficFleet.Look("van_danfo_01") : TrafficFleet.For(TrafficKind.Car, h / 100, true); var model = TrafficModelFactory.Load(look.Model); if (model == null) return;
            Color? paint = look.OwnPaint ? (Color?)null : new Color(look.R, look.G, look.B); TrafficModelFactory.Body b = null; if (_pool.TryGetValue(look.Model, out var free) && free.Count > 0) { b = free.Pop(); TrafficModelFactory.Repaint(b, paint); }
            if (b == null) { b = TrafficModelFactory.Create(model, paint, _traffic.quality, transform, true); b.Go.name = "Parked_" + look.Model; foreach (var c in b.Go.GetComponents<Collider>()) c.enabled = false; }
            var along = (Vector3)s.At.GetColumn(0); along.y = 0f; along.Normalize(); var road = (Vector3)s.At.GetColumn(2); road.y = 0f; road.Normalize(); bool turned = h / 7 % 100 < 12;                       // along the row is the way the traffic beside it goes
            var at = p + along * ((slot - 1) * Pitch + ((h / 11 % 100) / 100f - 0.5f) * 0.3f) + road * ((h / 13 % 100) / 100f - 0.5f) * 0.16f; var rot = Quaternion.LookRotation(turned ? -along : along, Vector3.up) * Quaternion.Euler(0f, ((h / 17 % 100) / 100f - 0.5f) * 3f, 0f);
            float half = Mathf.Max(0.4f, model.Size.z * 0.3f), f = Ground(at + rot * Vector3.forward * half, p.y), r = Ground(at - rot * Vector3.forward * half, p.y); at.y = (f + r) * 0.5f; rot *= Quaternion.Euler(-Mathf.Atan2(f - r, 2f * half) * Mathf.Rad2Deg, 0f, 0f);
            b.Go.transform.SetPositionAndRotation(at, rot); b.Go.SetActive(true); s.Cars.Add(b); if (++_standing % 12 == 1) Debug.Log($"[Parked] {_standing} cars parked so far, {_sets.Count} rows near");
        }

        /// <summary>The ground under a wheel: the surface nearest to where the row stands (a row's own collider is taller, and not the ground).</summary>
        static float Ground(Vector3 at, float y)
        {
            int n = Physics.RaycastNonAlloc(new Ray(new Vector3(at.x, y + 0.45f, at.z), Vector3.down), Hits, 1.1f, ~0, QueryTriggerInteraction.Ignore); float best = y, off = 0.45f;
            for (int i = 0; i < n; i++) if (Hits[i].rigidbody == null && Hits[i].normal.y > 0.7f && Mathf.Abs(Hits[i].point.y - y) < off) { off = Mathf.Abs(Hits[i].point.y - y); best = Hits[i].point.y; } return best;
        }

        void Return(TrafficModelFactory.Body b) { b.Go.SetActive(false); if (!_pool.TryGetValue(b.Model.Id, out var s)) _pool[b.Model.Id] = s = new Stack<TrafficModelFactory.Body>(); s.Push(b); }
        static int Mix(int v) { unchecked { uint x = (uint)v * 2654435761u; x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; return (int)(x & 0x7fffffff); } }
    }
}
