using ARO.NetCore;
using UnityEngine;

namespace ARO.Vehicles
{
    /// <summary>
    /// The body behind another player's long truck: drawn from the three bytes its driver sends (TrailerNet) and hung onto the plate of the truck as it is shown here. It can be hit; it is so heavy that it does not give way
    /// (its own driver's game moves it when it is pushed).
    /// </summary>
    [DefaultExecutionOrder(60)]                 // after the truck it hangs on
    public sealed class RemoteTrailer : MonoBehaviour
    {
        VehicleModelFactory.TrailerParts _p; Rigidbody _rb; VehicleController _head; Transform _plate; byte _body; float _bend, _wantBend, _pitch; bool _placed; Vector3 _was; float _roll; MaterialPropertyBlock _mpb;
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        public TrailerSpec Spec { get; private set; }
        public Bounds Ground { get; private set; }
        public float MassKg { get; private set; }
        public Vector3 Velocity { get; private set; }
        /// <summary>Where it is in the physics now.</summary>
        public Vector3 At => _rb.position; public Quaternion Turned => _rb.rotation;

        /// <summary>null when there is none, or this build has no file of it.</summary>
        public static RemoteTrailer Create(VehicleController head, byte body, sbyte bend)
        {
            var spec = TrailerCatalog.Of(TrailerNet.KindOf(body)); var plate = Trailer.PlateOf(head); if (spec == null || plate == null) return null;
            var p = VehicleModelFactory.BuildTrailer(spec, plate.position, head.transform.rotation, true); if (p == null) return null;
            foreach (var w in p.Wheels) w.enabled = false; if (p.LegBox != null) p.LegBox.enabled = false; var t = p.Root.AddComponent<RemoteTrailer>(); t._p = p; t._head = head; t._plate = plate; t.Spec = spec; t._mpb = new MaterialPropertyBlock();
            t._rb = p.Root.AddComponent<Rigidbody>(); t._rb.isKinematic = true; t._rb.useGravity = false; t._rb.interpolation = RigidbodyInterpolation.Interpolate; t.Ground = VehicleLayers.Wall(p.Root); t.Show(body, bend); return t;
        }

        /// <summary>The newest news. False when it is another body now (or none): the caller makes it anew.</summary>
        public bool Show(byte body, sbyte bend)
        {
            if (TrailerNet.KindOf(body) != Spec.Kind) return false; _wantBend = TrailerNet.AngleOf(bend); if (body == _body && _placed) return true; _body = body;
            string load = TrailerNet.LoadOf(body) ?? ""; foreach (var l in _p.Loads) if (l.Value.activeSelf != (l.Key == load)) l.Value.SetActive(l.Key == load); MassKg = Spec.TareKg + (load == "" ? 0f : Spec.FullOf(load));
            if (_p.Legs != null && !_legsKnown) { _legsKnown = true; _legHome = _p.Legs.localPosition; } if (_p.Legs != null) _p.Legs.localPosition = _legHome + Vector3.up * (TrailerNet.LegsDown(body) ? 0f : _p.LegLift); return true;
        }
        Vector3 _legHome; bool _legsKnown;

        public bool Solid { set { if (_rb != null) _rb.detectCollisions = value; } }

        void FixedUpdate()
        {
            if (_head == null || _plate == null) { Destroy(gameObject); return; }
            var hr = _head.GetComponent<Rigidbody>(); var h = hr.rotation.eulerAngles; float dt = Time.fixedDeltaTime; _bend = _placed ? Mathf.LerpAngle(_bend, _wantBend, 1f - Mathf.Exp(-8f * dt)) : _wantBend;
            float pitch = Mathf.DeltaAngle(0f, h.x); _pitch = _placed ? Mathf.Lerp(_pitch, pitch, 1f - Mathf.Exp(-1.5f * dt)) : pitch; var rot = Quaternion.Euler(_pitch, h.y + _bend, 0f);
            // the plate where the truck's body is in the physics, not where it is drawn between two steps
            var plate = hr.position + hr.rotation * _head.transform.InverseTransformPoint(_plate.position); var pos = plate - rot * _p.Pin.localPosition;
            if (!_placed || (pos - _rb.position).sqrMagnitude > 36f) { transform.SetPositionAndRotation(pos, rot); _rb.position = pos; _rb.rotation = rot; Velocity = Vector3.zero; _placed = true; _was = pos; return; }
            Velocity = (pos - _rb.position) / Mathf.Max(0.001f, dt); _rb.MovePosition(pos); _rb.MoveRotation(rot);
        }

        void LateUpdate()
        {
            if (_head == null) return; float moved = Vector3.Dot(transform.position - _was, transform.forward); _was = transform.position; _roll = Mathf.Repeat(_roll + moved / 0.52f * Mathf.Rad2Deg, 360f);
            foreach (var w in _p.WheelVisuals) if (w != null) w.localRotation = Quaternion.Euler(_roll, 0f, 0f);
            VehicleLightPolicy.Indicators(_head.Indicator, _head.Hazard, VehicleLights.Blink, out bool l, out bool r); float tail = VehicleLightPolicy.TailLevel(_head.LightsOn, _head.BrakeLit);
            Set(_p.Brake, tail >= 1f ? new Color(4f, 0f, 0f) : tail > 0f ? new Color(0.8f, 0f, 0f) : Color.black); Set(_p.Left, l ? new Color(4f, 2f, 0f) : Color.black); Set(_p.Right, r ? new Color(4f, 2f, 0f) : Color.black); Set(_p.Reverse, _head.Reversing ? new Color(2f, 2f, 2f) : Color.black);
            if (_p.Glow != null) _p.Glow.Set(tail >= 1f ? 1f : tail > 0f ? 0.3f : 0f, l ? 0.95f : 0f, r ? 0.95f : 0f, _head.Reversing ? 0.75f : 0f, 0f);
        }
        void Set(Renderer[] rs, Color c) { _mpb.SetColor(Emission, c); foreach (var r in rs) r.SetPropertyBlock(_mpb); }
    }
}
