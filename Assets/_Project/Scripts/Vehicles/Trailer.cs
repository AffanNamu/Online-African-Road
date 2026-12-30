using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.Vehicles
{
    /// <summary>
    /// The body of a long truck in the player's own world: parked on its legs, or pulled by a head. The two are joined by one joint at the king pin, so it cuts corners, swings out when reversing, pushes when braking and can fold up.
    /// How the weight goes: the body's own mass sits over its axles (the wheels of a body cannot hold a mass that lies in front of all of them), and what the pin carries in truth is handed over as a force, up on the body and down on the
    /// head's plate. The head sinks a little, its driven wheels grip, and hills and brakes feel the full weight. Rules and figures: ARO.NetCore.TrailerCatalog; docs/LONG_TRUCKS.md.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class Trailer : MonoBehaviour
    {
        public enum State { Parked, Coupling, Coupled, Dropping }
        public TrailerSpec Spec { get; private set; }
        public State Now { get; private set; } = State.Parked;
        public VehicleController Head { get; private set; }
        /// <summary>The load that lies on it ("" for none).</summary>
        public string Load { get; private set; } = "";
        public float LoadKg { get; private set; }
        /// <summary>0 with the legs on the ground, 1 when they are wound up.</summary>
        public float LegsUp { get; private set; }
        public Transform Pin => _p.Pin;
        /// <summary>How far the body is turned against the head, degrees; positive when its tail stands to the left.</summary>
        public float Bend => Head == null ? 0f : Angles.Delta(Head.transform.eulerAngles.y, transform.eulerAngles.y);
        public float TotalKg => Spec.TareKg + LoadKg;
        public event System.Action<Trailer> Coupled, Dropped;

        const float SlideSeconds = 0.9f, LegSeconds = 2.6f, Balance = 5.7f, Over = 8.21f, WheelR = 0.52f, YawStop = 78f;
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        VehicleModelFactory.TrailerParts _p; Rigidbody _rb, _headRb; Transform _plate; ConfigurableJoint _joint; MaterialPropertyBlock _mpb; Vector3 _legHome, _from; Quaternion _fromRot; float _t, _grip = 1f, _brake, _left, _right, _back; WheelCollider[] _rear; JointSpring[] _rearWas; GameObject _headLines; AirLines _lines;

        /// <summary>A parked body whose pin stands over `pos` on the ground, facing `rot`; null when its file is not in this build.</summary>
        public static Trailer Create(TrailerSpec spec, Vector3 pos, Quaternion rot)
        {
            var parts = VehicleModelFactory.BuildTrailer(spec, pos, rot, true); if (parts == null) { Debug.LogWarning("[Trailer] " + spec.Id + " has no file in this build"); return null; }
            var t = parts.Root.AddComponent<Trailer>(); t._p = parts; t.Spec = spec; t._mpb = new MaterialPropertyBlock(); t._legHome = parts.Legs != null ? parts.Legs.localPosition : Vector3.zero;
            t._rb = parts.Root.AddComponent<Rigidbody>(); t._rb.isKinematic = true; t._rb.interpolation = RigidbodyInterpolation.Interpolate; t._rb.solverIterations = 24; t._rb.solverVelocityIterations = 8; t._rb.maxAngularVelocity = 7f;
            foreach (var w in parts.Wheels) w.ConfigureVehicleSubsteps(5f, 12, 15); t.SetLoad("", 0f); t.Lamps(0f, false, false, false); return t;
        }

        // ---------------------------------------------------------------- the load
        public void SetLoad(string load, float kg)
        {
            Load = load ?? ""; LoadKg = Load == "" ? 0f : Mathf.Clamp(kg, 0f, Spec.MaxLoadKg); if (Hanging) { Hanging = false; _hungDone = null; if (_hook != null) _hook.localPosition = _hookHome; } foreach (var l in _p.Loads) if (l.Value.activeSelf != (l.Key == Load)) l.Value.SetActive(l.Key == Load); Weigh();
            if (Head != null && Now == State.Coupled) Springs(true);
        }

        // ---------------------------------------------------------------- a crane brings the load or takes it away
        /// <summary>A load hangs over the deck on somebody's hook.</summary>
        public bool Hanging { get; private set; }
        string _hung; Transform _hook; Vector3 _hookHome; float _hungKg, _high, _hungT, _hungSeconds, _dip; bool _up; System.Action<Trailer> _hungDone;
        /// <summary>The part of this body that is a load ("container" on the long board), for a crane that wants its cable to end on it; null when this body has no such load.</summary>
        public Transform LoadPart(string load) => _p.Loads.TryGetValue(load ?? "", out var g) ? g.transform : null;
        /// <summary>Where the middle of a load's underside comes to rest, in the world; the load lies along the body (forward = to the head).</summary>
        public Vector3 LoadSpot => transform.TransformPoint(new Vector3(0f, 1.50f, -5.0f));

        /// <summary>
        /// A crane sets `load` down on this empty body: it appears `height` metres over the deck and comes down in `seconds`, slower at the end; then its weight is on the wheels and `landed` is called. It waits while the truck rolls.
        /// False when the body is not free or has no such load. The crane itself, and the container on its way from the ship to that point, are not here (docs/LONG_TRUCKS.md).
        /// </summary>
        public bool Receive(string load, float kg, float height = 7f, float seconds = 9f, System.Action<Trailer> landed = null) => Hang(load, kg, height, seconds, false, landed);

        /// <summary>A crane lifts the load off again: the weight is gone at once, the load rises `height` metres and disappears there (the crane carries its own from that point on).</summary>
        public bool GiveUp(float height = 7f, float seconds = 7f, System.Action<Trailer> gone = null) { string l = Load; if (l == "") return false; SetLoad("", 0f); return Hang(l, 0f, height, seconds, true, gone); }

        bool Hang(string load, float kg, float height, float seconds, bool up, System.Action<Trailer> done)
        {
            var t = LoadPart(load); if (t == null || Hanging || Load != "" || Now == State.Coupling || Now == State.Dropping) return false; if (_hook != t) { _hook = t; _hookHome = t.localPosition; }
            _hung = load; _hungKg = kg; _high = Mathf.Max(0.1f, height); _hungSeconds = Mathf.Max(0.5f, seconds); _hungT = 0f; _up = up; _hungDone = done; Hanging = true; t.localPosition = _hookHome + Vector3.up * (up ? 0f : _high); t.gameObject.SetActive(true); return true;
        }

        void Swing()
        {
            if (_dip > 0f) { _dip = 0f; if (!_rb.isKinematic) _rb.AddForceAtPosition(Vector3.down * LoadKg * 0.5f, LoadSpot, ForceMode.Impulse); }
            if (!Hanging || _hook == null) return; if (_rb.isKinematic || _rb.linearVelocity.sqrMagnitude < 0.25f) _hungT += Time.deltaTime / _hungSeconds; float s = Mathf.Clamp01(_hungT), h = _high * Mathf.Pow(_up ? s : 1f - s, 1.5f), sway = Mathf.Min(1f, h) * 0.05f;
            _hook.localPosition = _hookHome + new Vector3(Mathf.Sin(Time.time * 1.1f) * sway, h, Mathf.Sin(Time.time * 0.8f) * sway); if (s < 1f) return;
            Hanging = false; _hook.localPosition = _hookHome; if (_up) _hook.gameObject.SetActive(false); else { SetLoad(_hung, _hungKg); _dip = 1f; Debug.Log($"[Trailer] {_hung} set down on {Spec.Id}, total {TotalKg:F0} kg"); } var d = _hungDone; _hungDone = null; d?.Invoke(this);
        }

        void Weigh()
        {
            float m = TotalKg, full = Mathf.Clamp01(LoadKg / Spec.MaxLoadKg); _rb.mass = m; _rb.centerOfMass = new Vector3(0f, Mathf.Lerp(1.0f, 1.55f, full), -Over);
            float w = 2.45f, h = Mathf.Lerp(1.4f, 2.6f, full), l = 11.5f; _rb.inertiaTensor = new Vector3(m / 12f * (h * h + l * l) * 0.5f, m / 12f * (w * w + l * l) * 0.5f, m / 12f * (w * w + h * h)); _rb.inertiaTensorRotation = Quaternion.identity;
            float corner = m / _p.Wheels.Length, k = corner * Mathf.Pow(2f * Mathf.PI * Spec.SuspensionHz, 2f); foreach (var c in _p.Wheels) c.suspensionSpring = new JointSpring { spring = k, damper = 2f * 0.45f * Mathf.Sqrt(k * corner), targetPosition = 0.5f };
        }

        /// <summary>What the king pin carries, newtons: the part of the weight that lies in front of the axles.</summary>
        float PinLoad => TotalKg * (1f - Balance / Over) * -Physics.gravity.y;

        // ---------------------------------------------------------------- connecting
        /// <summary>How the head stands to the pin (see Coupling.Measure).</summary>
        public CouplingState Measure(VehicleController head)
        {
            var plate = PlateOf(head); if (plate == null || Now != State.Parked) return default; var a = plate.position; var b = _p.Pin.position;
            return Coupling.Measure(a.x, a.z, head.transform.eulerAngles.y, b.x, b.z, transform.eulerAngles.y);
        }

        public static Transform PlateOf(VehicleController head) { var r = head != null ? head.GetComponent<VehicleRig>() : null; return r != null ? r.coupling : null; }

        /// <summary>The jaw closes: the body comes the last hand's breadth onto the plate, then the joint holds it and the legs are wound up. `atOnce` skips the slide (a truck that enters the world with its body on).</summary>
        public bool Couple(VehicleController head, bool atOnce = false)
        {
            var plate = PlateOf(head); if (plate == null || Now != State.Parked) return false; Head = head; _plate = plate; _headRb = head.GetComponent<Rigidbody>(); _from = transform.position; _fromRot = transform.rotation; _t = 0f; Now = State.Coupling;
            var frame = head.GetComponentsInChildren<Collider>(); foreach (var a in GetComponentsInChildren<Collider>()) foreach (var b in frame) if (!(a is WheelCollider) && !(b is WheelCollider)) Physics.IgnoreCollision(a, b, true);
            if (atOnce) { Seat(1f, true); Join(); LegsUp = 1f; Legs(); }
            return true;
        }

        /// <summary>The place of the body with its pin on the plate, keeping its own heading.</summary>
        void OnPlate(Quaternion rot, out Vector3 pos) => pos = _plate.position - rot * _p.Pin.localPosition;

        void Seat(float share, bool jump)
        {
            var flat = Quaternion.Euler(0f, _fromRot.eulerAngles.y, 0f); var rot = Quaternion.Slerp(_fromRot, flat, share); OnPlate(rot, out var to); var p = Vector3.Lerp(_from, to, share);
            if (jump) { transform.SetPositionAndRotation(p, rot); _rb.position = p; _rb.rotation = rot; } else { _rb.MovePosition(p); _rb.MoveRotation(rot); }
        }

        void Join()
        {
            // the joint measures its angles from how the two stand when it is made: it is made with the body straight behind the head, and the body is turned back afterwards
            var rot = _rb.rotation; var straight = _headRb.rotation; OnPlate(straight, out var sp); transform.SetPositionAndRotation(sp, straight); _rb.position = sp; _rb.rotation = straight; Physics.SyncTransforms();
            _rb.isKinematic = false; var j = gameObject.AddComponent<ConfigurableJoint>(); j.autoConfigureConnectedAnchor = false; j.connectedBody = _headRb; j.anchor = _p.Pin.localPosition; j.connectedAnchor = _headRb.transform.InverseTransformPoint(_plate.position); j.axis = Vector3.up; j.secondaryAxis = Vector3.right;
            j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked; j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
            j.lowAngularXLimit = new SoftJointLimit { limit = -YawStop }; j.highAngularXLimit = new SoftJointLimit { limit = YawStop }; j.angularYLimit = new SoftJointLimit { limit = 14f }; j.angularZLimit = new SoftJointLimit { limit = 7f };      // turn, nod, lean
            j.angularXDrive = new JointDrive { positionSpring = 0f, positionDamper = 45000f, maximumForce = 160000f };                     // the plate rubs: the body does not whip round
            j.enableCollision = false; j.enablePreprocessing = false; j.projectionMode = JointProjectionMode.PositionAndRotation; j.projectionDistance = 0.04f; j.projectionAngle = 8f; _joint = j;
            OnPlate(rot, out var p); transform.SetPositionAndRotation(p, rot); _rb.position = p; _rb.rotation = rot; Physics.SyncTransforms(); _rb.linearVelocity = _headRb.GetPointVelocity(_plate.position); _rb.angularVelocity = Vector3.zero;
            _headRb.solverIterations = Mathf.Max(_headRb.solverIterations, 24); _headRb.solverVelocityIterations = Mathf.Max(_headRb.solverVelocityIterations, 8); if (_p.LegBox != null) _p.LegBox.enabled = false; foreach (var w in _p.Wheels) { w.brakeTorque = 0f; w.motorTorque = 0.0001f; }
            Now = State.Coupled; Springs(true); Lines(true); Debug.Log($"[Trailer] coupled {Spec.Id} to {Head.definition.id} total={TotalKg:F0} kg pin={PinLoad / 9.81f:F0} kg bend={Bend:F1}"); Coupled?.Invoke(this);
        }

        /// <summary>Legs down, air lines off, jaw open. The driver must stand still.</summary>
        public bool Drop() { if (Now != State.Coupled) return false; Now = State.Dropping; Debug.Log("[Trailer] dropping " + Spec.Id); return true; }

        /// <summary>The body stands where it is, whatever the legs do (the head was taken out of the world).</summary>
        public void LetGo()
        {
            if (_joint != null) { Destroy(_joint); _joint = null; } if (Now == State.Coupled || Now == State.Dropping) Springs(false); Lines(false); if (!_rb.isKinematic) { _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; _rb.isKinematic = true; }
            if (_p.LegBox != null) _p.LegBox.enabled = true; LegsUp = 0f; Legs(); Lamps(0f, false, false, false); var was = Head; Head = null; _headRb = null; _plate = null; Now = State.Parked;
            if (was != null) foreach (var a in GetComponentsInChildren<Collider>()) foreach (var b in was.GetComponentsInChildren<Collider>()) if (!(a is WheelCollider) && !(b is WheelCollider)) Physics.IgnoreCollision(a, b, false);      // solid for each other again: the deck stands clear above the low frame
            Debug.Log("[Trailer] parked " + Spec.Id); Dropped?.Invoke(this);
        }

        /// <summary>The head's rear springs carry the pin as well while the body is on: stiffer by the share they take, so the frame sinks by a few centimetres and not to the stops.</summary>
        void Springs(bool on)
        {
            if (Head == null) return; if (_rear == null) { var l = new List<WheelCollider>(); foreach (var a in Head.axles) if (a.left.transform.localPosition.z < 0f) { l.Add(a.left); l.Add(a.right); } _rear = l.ToArray(); _rearWas = new JointSpring[_rear.Length]; for (int i = 0; i < _rear.Length; i++) _rearWas[i] = _rear[i].suspensionSpring; }
            if (!on) { for (int i = 0; i < _rear.Length; i++) if (_rear[i] != null) _rear[i].suspensionSpring = _rearWas[i]; _rear = null; _rearWas = null; return; }
            float each = PinLoad / 9.81f * 0.92f / Mathf.Max(1, _rear.Length); for (int i = 0; i < _rear.Length; i++) { var s = _rearWas[i]; float k = s.spring + each * Mathf.Pow(2f * Mathf.PI * 2.1f, 2f); s.spring = k; s.damper += 2f * 0.45f * Mathf.Sqrt(k * each); _rear[i].suspensionSpring = s; }
        }

        // ---------------------------------------------------------------- every step
        void FixedUpdate()
        {
            if (Now == State.Parked) return; if (Head == null || _headRb == null || _plate == null) { LetGo(); return; }
            if (Now == State.Coupling) { _t += Time.fixedDeltaTime / SlideSeconds; Seat(Mathf.SmoothStep(0f, 1f, _t), false); if (_t >= 1f) { Seat(1f, true); Join(); } return; }
            var gap = _p.Pin.position - _plate.position; if (gap.sqrMagnitude > 1f) { var r = Quaternion.Euler(0f, _headRb.rotation.eulerAngles.y, 0f); OnPlate(r, out var p); transform.SetPositionAndRotation(p, r); _rb.position = p; _rb.rotation = r; _rb.linearVelocity = _headRb.linearVelocity; _rb.angularVelocity = Vector3.zero; Debug.Log("[Trailer] the head was moved: the body stands behind it again"); return; }
            if (Now == State.Dropping) { if (Head.SpeedKmh > 3f && LegsUp > 0.4f) { Now = State.Coupled; return; } LegsUp = Mathf.MoveTowards(LegsUp, 0f, Time.fixedDeltaTime / LegSeconds); if (LegsUp <= 0f) { LetGo(); return; } }
            else if (LegsUp < 1f) LegsUp = Mathf.MoveTowards(LegsUp, 1f, Time.fixedDeltaTime / LegSeconds);

            // the weight on the pin, faded in and out with the legs: they carry it while they stand
            float share = LegsUp * PinLoad; _rb.AddForce(Vector3.up * share); _headRb.AddForceAtPosition(Vector3.down * share, _plate.position);
            // the brakes of the body: the pedal's pressure, more on a heavy body than on an empty one; full with the handbrake
            var st = Head.definition.stats; float pedal = Mathf.Clamp01(Head.axles[0].left.brakeTorque / Mathf.Max(1f, st.brakeTorqueNm * 0.5f)); if (Head.HandbrakeOn || Now == State.Dropping) pedal = 1f; float torque = pedal * TotalKg / _p.Wheels.Length * 9.81f * WheelR * 0.62f;
            bool grip = !Mathf.Approximately(_grip, Head.GripMultiplier); if (grip) _grip = Head.GripMultiplier;
            foreach (var w in _p.Wheels) { w.brakeTorque = torque; w.motorTorque = pedal > 0f ? 0f : 0.0001f; if (grip) { var f = w.forwardFriction; f.stiffness = Spec.Grip * _grip; w.forwardFriction = f; var s = w.sidewaysFriction; s.stiffness = Spec.SideGrip * _grip; w.sidewaysFriction = s; } }
            // the driven wheels of the head do not spin: with the weight of a body behind them they would only dig in and shift up
            foreach (var a in Head.axles) if (a.drive) { Hold(a.left); Hold(a.right); }
            // a loaded truck drinks more
            Head.fuelL = Mathf.Max(0f, Head.fuelL - Head.SpeedKmh / 3.6f * Time.fixedDeltaTime / 1000f * st.fuelBurnLPerKm * 0.7f * TotalKg / 30000f * (0.3f + Head.Pedal * 0.7f));
        }

        static void Hold(WheelCollider w) { if (w.motorTorque != 0f && w.GetGroundHit(out var h)) { float slip = Mathf.Abs(h.forwardSlip); if (slip > 0.22f) w.motorTorque *= Mathf.Clamp01(1f - (slip - 0.22f) * 3.2f); } }

        void Update()
        {
            Swing(); if (Now == State.Parked) return; Legs(); if (Now == State.Coupling || Head == null) return;
            for (int i = 0; i < _p.Wheels.Length; i++) if (_p.WheelVisuals[i] != null) { _p.Wheels[i].GetWorldPose(out var pos, out var rot); _p.WheelVisuals[i].SetPositionAndRotation(pos, rot); }
            VehicleLightPolicy.Indicators(Head.Indicator, Head.Hazard, VehicleLights.Blink, out bool l, out bool r); Lamps(VehicleLightPolicy.TailLevel(Head.LightsOn, Head.BrakeLit), l, r, Head.Reversing);
        }

        void LateUpdate() { if (_lines != null && Head != null) _lines.Draw(Head.transform, transform, Bend); }

        void Legs() { if (_p.Legs != null) _p.Legs.localPosition = _legHome + Vector3.up * (_p.LegLift * Mathf.SmoothStep(0f, 1f, LegsUp)); }

        void Lamps(float tail, bool left, bool right, bool reverse)
        {
            Set(_p.Brake, tail >= 1f ? new Color(4f, 0f, 0f) : tail > 0f ? new Color(0.8f, 0f, 0f) : Color.black); Set(_p.Left, left ? new Color(4f, 2f, 0f) : Color.black); Set(_p.Right, right ? new Color(4f, 2f, 0f) : Color.black); Set(_p.Reverse, reverse ? new Color(3f, 3f, 3f) : Color.black);
            if (_p.Glow == null) return; float dt = Time.deltaTime, up = 1f - Mathf.Exp(-22f * dt), down = 1f - Mathf.Exp(-14f * dt); float Go(float now, float to) => Mathf.Abs(to - now) < 0.01f ? to : Mathf.Lerp(now, to, to > now ? up : down);
            _brake = Go(_brake, tail >= 1f ? 1f : tail > 0f ? 0.30f : 0f); _left = Go(_left, left ? 0.95f : 0f); _right = Go(_right, right ? 0.95f : 0f); _back = Go(_back, reverse ? 0.75f : 0f); _p.Glow.Set(_brake, _left, _right, _back, 0f);
        }
        void Set(Renderer[] rs, Color c) { _mpb.SetColor(Emission, c); foreach (var r in rs) r.SetPropertyBlock(_mpb); }

        // ---------------------------------------------------------------- the air lines
        void Lines(bool on)
        {
            if (Head != null && _headLines == null) { var t = Head.transform.Find("hoses"); _headLines = t != null ? t.gameObject : null; }
            if (_headLines != null) _headLines.SetActive(!on); if (!on) { _headLines = null; if (_lines != null) { _lines.Clear(); _lines = null; } return; }
            var at = VehicleModelFactory.HosesOf(Head.definition.id); if (at != null) _lines = new AirLines(at, _p.Hoses, Head.gameObject.layer);
        }

        void OnDestroy() { if (_lines != null) _lines.Clear(); if (_headLines != null) _headLines.SetActive(true); if (Head != null && _rear != null) Springs(false); }
    }

    /// <summary>The three lines between cab and body (red, black, yellow): thin tubes that hang through and follow the bend. One small mesh, written anew each frame; the longest move only as far as the bend moves them.</summary>
    sealed class AirLines
    {
        const int Steps = 14, Sides = 6; const float Radius = 0.011f; static readonly Color32[] Colours = { new Color32(168, 26, 22, 255), new Color32(18, 18, 20, 255), new Color32(214, 160, 20, 255) };
        readonly Vector3[] _head, _body, _v = new Vector3[3 * Steps * Sides], _n = new Vector3[3 * Steps * Sides]; readonly Mesh _mesh; readonly GameObject _go;

        public AirLines(Vector3[] head, Vector3[] body, int layer)
        {
            _head = head; _body = body; _mesh = new Mesh { name = "air_lines" }; _mesh.MarkDynamic(); var c = new Color32[_v.Length]; var par = new List<Vector4>(_v.Length); var t = new List<int>();
            for (int l = 0; l < 3; l++) for (int i = 0; i < Steps; i++) for (int k = 0; k < Sides; k++)
            {
                int a = (l * Steps + i) * Sides + k, b = (l * Steps + i) * Sides + (k + 1) % Sides; c[a] = Colours[l]; par.Add(new Vector4(0f, 0.55f, 0f, 0f)); if (i < Steps - 1) { t.Add(a); t.Add(a + Sides); t.Add(b); t.Add(b); t.Add(a + Sides); t.Add(b + Sides); }
            }
            _mesh.vertices = _v; _mesh.normals = _n; _mesh.colors32 = c; _mesh.SetUVs(0, par); _mesh.SetTriangles(t, 0, false); _mesh.bounds = new Bounds(new Vector3(0f, 1.6f, -1f), new Vector3(6f, 4f, 6f));
            _go = new GameObject("AirLines") { layer = layer }; _go.AddComponent<MeshFilter>().sharedMesh = _mesh; var r = _go.AddComponent<MeshRenderer>(); r.sharedMaterial = VehicleModelFactory.BodyMaterial; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public void Draw(Transform head, Transform body, float bend)
        {
            _go.transform.SetPositionAndRotation(head.position, head.rotation);
            for (int l = 0; l < 3; l++)
            {
                Vector3 a = _head[l], b = head.InverseTransformPoint(body.TransformPoint(_body[l])), out0 = Vector3.back, out1 = head.InverseTransformDirection(body.forward); float len = Vector3.Distance(a, b), bow = 0.35f + len * 0.45f, sag = Mathf.Max(0.12f, 0.75f - len * 0.32f);
                Vector3 h0 = a + out0 * bow + Vector3.down * sag, h1 = b + out1 * bow + Vector3.down * sag; Vector3 At(float u) { float w = 1f - u; return w * w * w * a + 3f * w * w * u * h0 + 3f * w * u * u * h1 + u * u * u * b; }
                for (int i = 0; i < Steps; i++)
                {
                    float u = i / (Steps - 1f); var p = At(u); var d = (At(Mathf.Min(1f, u + 0.02f)) - At(Mathf.Max(0f, u - 0.02f))).normalized; var x = Vector3.Cross(d, Mathf.Abs(d.y) > 0.95f ? Vector3.right : Vector3.up).normalized; var y = Vector3.Cross(x, d);
                    for (int k = 0; k < Sides; k++) { float g = k * Mathf.PI * 2f / Sides; var n = x * Mathf.Cos(g) + y * Mathf.Sin(g); int v = (l * Steps + i) * Sides + k; _n[v] = n; _v[v] = p + n * Radius; }
                }
            }
            _mesh.vertices = _v; _mesh.normals = _n;
        }

        public void Clear() { if (_go != null) Object.Destroy(_go); if (_mesh != null) Object.Destroy(_mesh); }
    }
}
