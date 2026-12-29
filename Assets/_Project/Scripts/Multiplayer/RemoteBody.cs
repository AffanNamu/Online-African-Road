using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.Multiplayer
{
    /// <summary>
    /// The body of another player's car in this player's physics. It is led to where the car must be NOW (its driver's last news carried on, CarMotion), softly, so that a late word is a small correction and not a jump. It
    /// is one box as large as the car and has its weight: when the two cars touch, the crash pushes both (PlayerBumper), and the other car is let go for a moment (BumpPair.Follow) until its own driver's game has said what the
    /// hit did to it.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class RemoteBody : MonoBehaviour
    {
        const float Pull = 7f, MaxPullMs = 9f, JumpM = 12f;
        NetworkVehicle _owner; Rigidbody _rb; Renderer[] _shown; Bounds _box; float _hitAt = -99f, _touchAt = -99f; float _kg; bool _placed, _blink; RemoteTrailer _trailer; Bounds _trailerBox;
        public NetworkVehicle Owner => _owner;
        public bool Solid { get; private set; }
        /// <summary>How the car moved before the last physics step, and its weight with what it pulls.</summary>
        public Vector3 Velocity { get; private set; }
        public float MassKg => _rb.mass;
        public RemoteTrailer Trailer => _trailer;
        public Vector3 Position => _rb.position;

        public void Init(NetworkVehicle owner, VehicleController v)
        {
            _owner = owner; _rb = GetComponent<Rigidbody>(); _kg = _rb.mass; _box = VehicleLayers.Wall(gameObject); _rb.interpolation = RigidbodyInterpolation.Interpolate; _rb.constraints = RigidbodyConstraints.None;
            _rb.linearDamping = 0f; _rb.angularDamping = 0.5f; _rb.maxAngularVelocity = 7f; _rb.detectCollisions = false; _shown = GetComponentsInChildren<Renderer>(true); Place(Now());
        }

        CarMotion Now() { var n = _owner.Motion.Value; return n.Motion.After(n.Age); }
        public bool Fresh { get { var n = _owner.Motion.Value; return n.Known && n.Motion.Fresh(n.Age); } }
        public BumpFlags Flags => (BumpFlags)_owner.Motion.Value.Flags;

        void Place(in CarMotion m)
        {
            var p = new Vector3(m.X, m.Y, m.Z); var r = Quaternion.Euler(m.Pitch, m.Yaw, m.Roll); transform.SetPositionAndRotation(p, r); _rb.position = p; _rb.rotation = r; _rb.linearVelocity = new Vector3(m.Vx, m.Vy, m.Vz); _rb.angularVelocity = Vector3.zero; _placed = true;
            _hitAt = -99f; SetSolid(false);                          // whoever was put somewhere else hits nothing before the place is free
        }

        /// <summary>The two cars touched (or its driver's game was told of a hit): it moves freely for a moment.</summary>
        public void Touched(bool hit) { _touchAt = Time.fixedTime; if (hit) _hitAt = Time.fixedTime; }

        /// <summary>Should it be hit? It becomes solid only once the space between the two cars is free (`gap`, metres).</summary>
        public void Want(bool solid, float gap) { if (!solid) SetSolid(false); else if (!Solid && gap > 0.25f) SetSolid(true); }
        void SetSolid(bool on) { Solid = on; _rb.detectCollisions = on; if (_trailer != null) _trailer.Solid = on; }

        /// <summary>The free space between this car (and its body) and another footprint.</summary>
        public float Gap(in Footprint f)
        {
            float g = Footprint.Gap(Of(_rb.position, _rb.rotation, _box), f); if (_trailer != null) g = Mathf.Min(g, Footprint.Gap(Of(_trailer.transform.position, _trailer.transform.rotation, _trailerBox), f)); return g;
        }
        public static Footprint Of(Vector3 pos, Quaternion rot, in Bounds box) { var c = pos + rot * box.center; return new Footprint(c.x, c.z, rot.eulerAngles.y, box.extents.x, box.extents.z); }

        void FixedUpdate()
        {
            if (_owner == null) return; float dt = Time.fixedDeltaTime; var n = _owner.Motion.Value; if (!n.Known) return; float age = n.Age; var m = n.Motion.After(age); Body(n.Body, n.Bend);
            var at = new Vector3(m.X, m.Y, m.Z); var v = new Vector3(m.Vx, m.Vy, m.Vz); if (n.Motion.Moving && age > CarMotion.StaleS) v = Vector3.zero;              // the line is silent: it waits where it was last expected
            var err = at - _rb.position; if (!_placed || err.sqrMagnitude > CarFollow.JumpM * CarFollow.JumpM) { Place(m); return; }
            bool touching = Time.fixedTime - _touchAt < 0.12f; float follow = BumpPair.Follow(Time.fixedTime - _hitAt, touching); var now = _rb.linearVelocity; var w = _rb.angularVelocity; m.Vx = v.x; m.Vy = v.y; m.Vz = v.z;
            var s = new Slab { X = _rb.position.x, Z = _rb.position.z, Yaw = _rb.rotation.eulerAngles.y, Vx = now.x, Vz = now.z, Turn = w.y }; CarFollow.Step(ref s, m, follow, dt); _to = m; _follow = follow;
            _rb.linearVelocity = new Vector3(s.Vx, v.y + Mathf.Clamp(err.y * CarFollow.Pull, -CarFollow.MostPullMs, CarFollow.MostPullMs), s.Vz);

            // how it stands follows the ground at once; which way it points is let go after a hit
            var to = Quaternion.Euler(m.Pitch, m.Yaw, m.Roll); var turn = to * Quaternion.Inverse(_rb.rotation); if (turn.w < 0f) turn = new Quaternion(-turn.x, -turn.y, -turn.z, -turn.w); turn.ToAngleAxis(out float deg, out var axis); if (float.IsNaN(axis.x) || float.IsInfinity(axis.x)) axis = Vector3.zero;
            var spin = Vector3.ClampMagnitude(axis * (deg * Mathf.Deg2Rad * CarFollow.TurnPull), CarFollow.MostTurn); _rb.angularVelocity = new Vector3(spin.x, s.Turn, spin.z);
            Velocity = _rb.linearVelocity;
        }

        CarMotion _to; float _follow = 1f;
        /// <summary>The car, or the body behind it, as a crash sees it. The truck pushes with all it pulls.</summary>
        public Slab AsSlab(bool body)
        {
            if (!body || _trailer == null) return VehicleLayers.SlabOf(_rb, _box, _rb.mass); var f = Of(_trailer.At, _trailer.Turned, _trailerBox); return new Slab { X = f.X, Z = f.Z, Yaw = f.Yaw, HalfW = f.HalfW, HalfL = f.HalfL, Kg = _rb.mass, Vx = _trailer.Velocity.x, Vz = _trailer.Velocity.z };
        }
        /// <summary>Takes out what only leads the car back to its place (CarFollow.Honest); `px`, `pz` is what is left of it.</summary>
        public void Honest(ref Slab s, float nx, float nz, out float px, out float pz) { CarFollow.Honest(ref s, _to, nx, nz); px = (s.Vx - _to.Vx) * _follow; pz = (s.Vz - _to.Vz) * _follow; }
        /// <summary>What the crash did to it. The body behind a truck hangs on the truck: its push goes there.</summary>
        public void Give(bool body, in Slab was, in Slab now)
        {
            if (body) _rb.linearVelocity += new Vector3(now.Vx - was.Vx, 0f, now.Vz - was.Vz); else VehicleLayers.Give(_rb, _box, was, now); Velocity = _rb.linearVelocity;
        }

        /// <summary>The body behind the truck comes, changes and goes with the news.</summary>
        void Body(byte body, sbyte bend)
        {
            if (_trailer != null && !_trailer.Show(body, bend)) { Destroy(_trailer.gameObject); _trailer = null; _shown = null; _rb.mass = _kg; }
            if (_trailer != null) _rb.mass = _kg + _trailer.MassKg;                   // the truck pushes with all it pulls
            if (_trailer != null || TrailerNet.KindOf(body) == TrailerKind.None || _noTrailer == body) return;
            _trailer = RemoteTrailer.Create(GetComponent<VehicleController>(), body, bend); if (_trailer == null) { _noTrailer = body; return; }
            _trailerBox = _trailer.Ground; SetSolid(false); _shown = null; Debug.Log($"[Online] {_owner.PlayerNameText} pulls a {_trailer.Spec.Id}, {_trailer.MassKg:F0} kg");
        }
        byte _noTrailer;

        /// <summary>A car that cannot be hit now blinks slowly when the player drives close to it, so nobody wonders why they drive through it.</summary>
        void Update()
        {
            var me = NetVisualContext.LocalVehicle(); bool blink = !Solid && me != null && me.SpeedKmh > 4f && (me.transform.position - transform.position).sqrMagnitude < 16f * 16f && Mathf.Repeat(Time.unscaledTime, 0.7f) < 0.18f; if (blink == _blink) return; _blink = blink;
            if (_shown == null) { var l = new System.Collections.Generic.List<Renderer>(GetComponentsInChildren<Renderer>(true)); if (_trailer != null) l.AddRange(_trailer.GetComponentsInChildren<Renderer>(true)); _shown = l.ToArray(); }
            foreach (var r in _shown) if (r != null) r.forceRenderingOff = blink;
        }

        void OnDestroy() { if (_trailer != null) Destroy(_trailer.gameObject); }
    }
}
