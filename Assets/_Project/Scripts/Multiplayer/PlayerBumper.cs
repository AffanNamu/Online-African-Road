using System;
using System.Collections.Generic;
using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.Multiplayer
{
    /// <summary>A hit between the local player's car and another player's.</summary>
    public struct PlayerHit
    {
        public ulong Other; public string OtherName; public float ClosingKmh;
        /// <summary>The local player's part of the blame, 0 to 1 (BumpRules.Blame).</summary>
        public float Blame;
        public Vector3 Point;
        /// <summary>False when only the other player's game saw it and told this one.</summary>
        public bool SeenHere;
    }

    /// <summary>
    /// Hits between the local player's car (and the body behind it) and the cars of the others: decides who can be hit, plays each hit (CarCrash: found before it happens, and never more than what the two weights
    /// do to each other; the physics engine takes no part in it), tells the other player's game, and counts whoever rams on purpose. It sits on the player's own network avatar. Rules: ARO.NetCore.BumpRules; the text: docs/MULTIPLAYER.md. Damage, rescue and repair listen to <see cref="Hit"/>.
    /// </summary>
    [DefaultExecutionOrder(70)]                  // after the other cars and the bodies behind them have been led to their places (RemoteBody, RemoteTrailer)
    public sealed class PlayerBumper : MonoBehaviour
    {
        sealed class Pair
        {
            public readonly StuckWatch Stuck = new StuckWatch(); public readonly RamWatch Rams = new RamWatch(); public float Felt = -99f, Touch = -99f, Gap = 99f, Deep; public bool Solid;
            public float ToldAt = -1f, Told; public Vector3 ToldDir, ToldPoint; bool _open;
            /// <summary>True on the first step of an opening only.</summary>
            public bool Opens() { bool o = Stuck.Open && !_open; _open = Stuck.Open; return o; }
        }
        /// <summary>Another player's car and the local one hit each other. For damage, sound and rescue.</summary>
        public static event Action<PlayerHit> Hit;
        public static PlayerBumper Mine { get; private set; }

        NetworkVehicle _me; VehicleController _v; Rigidbody _rb; Bounds _box, _trailerBox; Trailer _trailer; Rigidbody _trailerRb; Vector3 _vWas, _posWas; bool _hasPos; float _arrived, _busyAt; readonly Dictionary<ulong, Pair> _pairs = new Dictionary<ulong, Pair>(); readonly RamWatch _rams = new RamWatch();
        public BumpFlags Flags { get; private set; } = BumpFlags.Arriving;
        /// <summary>The player whose car this one may pass through now because it bars the road (0 with none).</summary>
        public ulong Passing { get; private set; }

        /// <summary>Test pages: for a few seconds after a hit both games write down where they have the two cars, ten times a second by the shared clock (tools/webgl-online.js compares them).</summary>
        public static bool Trace; float _traceUntil, _nextTrace;
        void Update()
        {
            if (!Trace || _rb == null || Time.time > _traceUntil || Time.time < _nextTrace) return; _nextTrace = Time.time + 0.1f;
            foreach (var a in NetworkVehicle.Active) if (!a.IsMine && a.Body != null) Debug.Log(FormattableString.Invariant($"[Bump] t={NetClock.LastStep:F3} me={_rb.position.x:F2},{_rb.position.y:F2},{_rb.position.z:F2} v={_rb.linearVelocity.magnitude:F2} other={a.Body.Position.x:F2},{a.Body.Position.y:F2},{a.Body.Position.z:F2} v={a.Body.Velocity.magnitude:F2} gap={Of(a.OwnerClientId).Gap:F2} solid={(a.Body.Solid ? 1 : 0)} age={a.Motion.Value.Age:F2}"));
        }

        public void Init(NetworkVehicle me) { _me = me; Mine = this; VehicleLayers.Set(); }
        void OnDestroy() { if (Mine == this) Mine = null; }

        void Take(VehicleController v)
        {
            _v = v; _hasPos = false; _arrived = Time.time; _busyAt = Time.time; _pairs.Clear(); _trailer = null; if (v == null) { _rb = null; return; }
            _rb = v.GetComponent<Rigidbody>(); _box = VehicleLayers.BoxOf(v.gameObject); VehicleLayers.Put(v.gameObject, VehicleLayers.Mine);
        }

        void TakeTrailer(Trailer t)
        {
            if (_trailer != null) VehicleLayers.Put(_trailer.gameObject, 0); _trailer = t; _trailerRb = null; if (t == null) return;
            _trailerRb = t.GetComponent<Rigidbody>(); _trailerBox = VehicleLayers.BoxOf(t.gameObject); VehicleLayers.Put(t.gameObject, VehicleLayers.Mine); _arrived = Mathf.Max(_arrived, Time.time - BumpRules.ArrivalS + 1f);
        }

        /// <summary>Every frame, also while the game stands still in a menu: what this car says about hits.</summary>
        public BumpFlags Say()
        {
            var v = NetVisualContext.LocalVehicle(); if (v != _v) Take(v); if (_v == null) return Flags = BumpFlags.Arriving; var t = NetVisualContext.LocalTrailer(); if (t != null && t.Now != Trailer.State.Coupled) t = null; if (t != _trailer) TakeTrailer(t);
            if (_rb.constraints != RigidbodyConstraints.None) _arrived = Time.time;                                         // it waits for its ground
            if (_v.SpeedKmh > BumpRules.AwayKmh || _v.Pedal > 0.05f || _v.BrakePedal || Mathf.Abs(_v.SteerInput) > 0.1f) _busyAt = Time.time;
            var f = BumpFlags.None; if (Time.time - _arrived < BumpRules.ArrivalS) f |= BumpFlags.Arriving; if (Time.timeScale == 0f || Time.time - _busyAt > BumpRules.AwayS) f |= BumpFlags.Away;
            if (_rams.Out(Time.timeAsDouble)) f |= BumpFlags.OutForRamming; if (NetVisualContext.OffTheRace()) f |= BumpFlags.OffTheRace; return Flags = f;
        }

        Pair Of(ulong id) { if (!_pairs.TryGetValue(id, out var p)) _pairs[id] = p = new Pair(); return p; }
        float MyKg => _rb.mass + (_trailer != null ? _trailer.TotalKg : 0f);

        void FixedUpdate()
        {
            if (_v == null || _rb == null) return; var pos = _rb.position; float dt = Time.fixedDeltaTime;
            if (_hasPos && (pos - _posWas).magnitude > _rb.linearVelocity.magnitude * dt * 2f + 3f) _arrived = Time.time; _posWas = pos; _hasPos = true;                 // it was put somewhere else (back on the road, onto a grid)
            _vWas = _rb.linearVelocity;
            var mine = RemoteBody.Of(pos, _rb.rotation, _box); ulong passing = 0; float now = Time.fixedTime;
            foreach (var a in NetworkVehicle.Active)
            {
                var b = a.Body; if (a.IsMine || b == null) continue; var p = Of(a.OwnerClientId); p.Gap = b.Gap(mine); if (_trailerRb != null) p.Gap = Mathf.Min(p.Gap, b.Gap(RemoteBody.Of(_trailerRb.position, _trailerRb.rotation, _trailerBox)));
                bool open = p.Stuck.Step(dt, now - p.Touch < 0.15f, _v.SpeedKmh, _v.Pedal > 0.2f, p.Gap); if (open) passing = a.OwnerClientId + 1; bool theyPass = a.Passing.Value == _me.OwnerClientId + 1;
                p.Deep = p.Solid && p.Gap < -BumpRules.DeepM ? p.Deep + dt : 0f; bool solid = BumpPair.Solid(Flags, b.Flags, b.Fresh, open || theyPass || p.Deep > BumpRules.DeepS, p.Rams.Out(Time.timeAsDouble)); b.Want(solid, p.Gap); p.Solid = b.Solid;
                if (p.Opens()) { Debug.Log($"[Bump] {a.PlayerNameText} bars the road: passing through"); NetVisualContext.Say(a.PlayerNameText + "'s car is in the way: you can drive through it now."); } if (p.ToldAt >= 0f && now >= p.ToldAt) Feel(a, b, p);
                if (b.Solid) Crash(a, b, p, dt);
            }
            Passing = passing;
        }

        /// <summary>
        /// The two cars, and the bodies behind them, may meet in this step: each pair of boxes that would touch before the next one is stopped at the touch and pushed as their weights say. My car really gets the push; the
        /// other one is only moved as it is seen here, and its own driver's game does the same with its own car.
        /// </summary>
        void Crash(NetworkVehicle a, RemoteBody b, Pair p, float dt)
        {
            if (p.Gap > 0.5f + (_rb.linearVelocity.magnitude + b.Velocity.magnitude + 4f) * dt) return;
            for (int i = 0; i < 4; i++)
            {
                bool myBody = (i & 1) != 0, theirBody = (i & 2) != 0; var rb = myBody ? _trailerRb : _rb; if (rb == null || theirBody && b.Trailer == null) continue; var box = myBody ? _trailerBox : _box; if (Mathf.Abs(rb.position.y - b.Position.y) > 2.5f) continue;      // one is on a bridge above the other
                var me = VehicleLayers.SlabOf(rb, box, MyKg); var other = b.AsSlab(theirBody); if (!CarCrash.Meet(me, other, dt, out var m)) continue;
                var theirWas = other; b.Honest(ref other, m.Nx, m.Nz, out float px, out float pz); float mine = me.Vx * m.Nx + me.Vz * m.Nz, theirs = -(other.Vx * m.Nx + other.Vz * m.Nz), closing = BumpRules.Closing(mine, theirs); var was = me;
                bool touch = CarCrash.Solve(ref me, ref other, m, dt, px, pz) > 0f; b.Give(theirBody, theirWas, other); if (!touch) continue; VehicleLayers.Give(rb, box, was, me); var dv = new Vector3(me.Vx - was.Vx, 0f, me.Vz - was.Vz);
                if (_trailerRb != null) (myBody ? _rb : _trailerRb).linearVelocity += dv;                                    // truck and trailer hang together: the push goes through both
                Touch(a, b, p, m, dv.magnitude, closing, BumpRules.Blame(mine, theirs), myBody, theirBody);
            }
        }

        void Touch(NetworkVehicle a, RemoteBody b, Pair p, in Meeting m, float dv, float closing, float blame, bool myBody, bool theirBody)
        {
            float now = Time.fixedTime; bool enter = now - p.Touch > 0.15f; p.Touch = now; b.Touched(enter && closing > 0.4f); if (!enter || closing <= 0.4f) return; if (Trace) _traceUntil = Time.time + 4f; if (closing < 1f || now - p.Felt < 0.3f) return; p.Felt = now; p.ToldAt = -1f;
            var n = new Vector3(m.Nx, 0f, m.Nz); var at = new Vector3(m.Px, _rb.position.y + 0.55f, m.Pz); if (Trace) Debug.Log(FormattableString.Invariant($"[Bump] edge gap={m.Gap:F2} n={m.Nx:F2},{m.Nz:F2} dv={dv:F1} step={Time.fixedDeltaTime:F3} mine={(myBody ? "body" : "car")} theirs={(theirBody ? "body" : "car")}"));
            a.TellHitRpc(_me.OwnerClientId, closing, n, at); float pays = blame < 0.3f ? 0f : blame; if (!myBody) { if (pays > 0f) _v.Struck(CarCrash.Damage(dv) * pays, at, -n); else Dent(_v, at, -n, closing, MyKg, b.MassKg); }
            if (!theirBody) Dent(b.GetComponent<VehicleController>(), at, n, closing, b.MassKg, MyKg); Count(a, p, closing, blame, at, true);
        }

        /// <summary>The metal gives way on both cars, whoever pays for it (the car of whoever drove into the other gets its mark with its damage, VehicleController.Hit).</summary>
        static void Dent(VehicleController v, Vector3 at, Vector3 way, float closing, float kg, float otherKg)
        {
            if (v == null || !v.TryGetComponent(out VehicleDamageLook look)) return; float percent = (closing * otherKg / Mathf.Max(1f, kg + otherKg) - 1.5f) * 5f; if (percent > 0f) look.Dent(v.transform.InverseTransformPoint(at), v.transform.InverseTransformDirection(way), percent);
        }

        void Count(NetworkVehicle other, Pair p, float closing, float blame, Vector3 at, bool seen)
        {
            double now = Time.timeAsDouble; float kmh = closing * 3.6f; Debug.Log(FormattableString.Invariant($"[Bump] hit with {other.PlayerNameText} closing={kmh:F0} km/h blame={blame:F2} seen={(seen ? "here" : "there")} speed {_vWas.magnitude * 3.6f:F0} to {_rb.linearVelocity.magnitude * 3.6f:F0} km/h lift={_rb.linearVelocity.y:F1}"));
            if (_rams.Hit(now, kmh, blame)) { Debug.Log("[Bump] out for ramming"); NetVisualContext.Say("You hit other players too often. Your car passes through them for " + (int)RamWatch.OutS + " seconds."); }
            if (p.Rams.Hit(now, kmh, 1f - blame)) Debug.Log($"[Bump] {other.PlayerNameText} rams: no more hits from them for a while");
            Hit?.Invoke(new PlayerHit { Other = other.OwnerClientId, OtherName = other.PlayerNameText, ClosingKmh = kmh, Blame = blame, Point = at, SeenHere = seen });
        }

        /// <summary>Another player's game saw its car hit this one. If this game sees it too within a moment, that is the hit; if not, the car feels it now.</summary>
        internal void ToldOf(ulong from, float closing, Vector3 dir, Vector3 at)
        {
            if (Trace) _traceUntil = Time.time + 4f; if (_v == null || float.IsNaN(dir.x + dir.y + dir.z + at.x + at.y + at.z)) return; var p = Of(from); if (!p.Solid || p.ToldAt >= 0f || Time.fixedTime - p.Felt < 0.6f) return; dir.y = 0f; if (dir.sqrMagnitude < 0.01f) return;
            p.Told = closing; p.ToldDir = dir.normalized; p.ToldPoint = at; p.ToldAt = Time.fixedTime + 0.2f;
        }

        void Feel(NetworkVehicle a, RemoteBody b, Pair p)
        {
            p.ToldAt = -1f; if (Time.fixedTime - p.Felt < 0.6f || !p.Solid) return; float mine = -Vector3.Dot(_vWas, p.ToldDir), theirs = Vector3.Dot(b.Velocity, p.ToldDir); float dv = BumpRules.Told(p.Told, BumpRules.Closing(mine, theirs), Mathf.Max(0f, p.Gap), 0f, MyKg, b.MassKg); if (dv <= 0.05f) return;
            var at = _rb.worldCenterOfMass + Vector3.ClampMagnitude(p.ToldPoint - _rb.worldCenterOfMass, _box.extents.z); at.y = _rb.worldCenterOfMass.y; Dent(_v, at, p.ToldDir, p.Told, MyKg, b.MassKg); _rb.AddForceAtPosition(p.ToldDir * (dv * _rb.mass), at, ForceMode.Impulse); p.Felt = Time.fixedTime; b.Touched(true); Count(a, p, p.Told, BumpRules.Blame(mine, theirs), at, false);
        }
    }
}
