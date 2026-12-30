using System;
using ARO.Input;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Vehicles
{
    [Serializable]
    public class WheelAxle
    {
        public WheelCollider left, right;
        public Transform leftVisual, rightVisual;
        public bool steer, drive;
    }

    /// <summary>
    /// Wheel-collider vehicle with automatic gearbox, fuel and collision damage.
    /// Category-agnostic: behaviour comes from <see cref="VehicleDefinition"/>, not the vehicle type.
    /// Input comes from any <see cref="IVehicleInput"/>; networking can replace it with a remote state.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class VehicleController : MonoBehaviour
    {
        public VehicleDefinition definition;
        public WheelAxle[] axles;
        public Transform centerOfMass;

        [Header("Runtime state (persisted by backend)")]
        public float fuelL = 120f;
        public float damagePct;
        public float odometerKm;
        /// <summary>Oil, brakes and tyres: worn by the distance driven, made new by a service in the Garage.</summary>
        public ARO.NetCore.VehicleWear Wear;

        public int CurrentGear { get; private set; } = 1;   // -1 reverse, 0 neutral, 1.. forward
        public float Rpm { get; private set; }
        public float SpeedKmh { get; private set; }
        /// <summary>What every speed meter of this vehicle shows, in the cabin and on the screen: one reading a frame, the same for all (SpeedReading).</summary>
        public float MeterKmh { get { if (_meterFrame != Time.frameCount) { _meterFrame = Time.frameCount; _meter.Step(Time.deltaTime, SpeedKmh); } return _meter.Shown; } }
        readonly SpeedReading _meter = new SpeedReading(); int _meterFrame = -1;
        public bool LightsOn { get; private set; }
        public int Indicator { get; private set; }          // -1 left, 0 off, 1 right
        public bool HighBeam { get; private set; }          // only works with the lights on (switching the lights off dips the beam)
        public bool Hazard { get; private set; }            // both indicators flash together
        public bool HornActive { get; private set; }
        public bool OutOfFuel => fuelL <= 0f;
        /// <summary>The engine does not run: no fuel, or wrecked.</summary>
        public bool EngineOff => fuelL <= 0f || damagePct >= EngineHealth.Dead;
        public bool BrakeLit { get; private set; }
        public bool Reversing => CurrentGear == -1;
        /// <summary>What the driver does with the pedals and the handbrake right now, for the instruments, the driver's hand and the engine's sound. Read only: it changes nothing.</summary>
        public bool HandbrakeOn => _state.Handbrake;
        public float SteerInput => _state.Steer;
        public float Pedal => CurrentGear == -1 ? _state.Brake : _state.Throttle;
        public bool BrakePedal => (CurrentGear == -1 ? _state.Throttle : _state.Brake) > 0.05f;
        /// <summary>The most the front wheels may turn at this moment, degrees: the head of a long truck lowers it with speed and load (Trailer, TrailerYard). 90 for every other vehicle: nothing changes.</summary>
        public float SteerLimitDeg { get; set; } = 90f;
        /// <summary>1 = dry. WeatherSystem lowers it in rain; applied to tyre friction.</summary>
        public float GripMultiplier { get; set; } = 1f;
        public float SuspensionJolt { get; private set; }   // 0..1 recent vertical impulse, for camera/audio
        public event Action<float> Damaged;                  // impact damage percent added
        /// <summary>Where the vehicle was hit (its own space), which way the blow went, and how hard (damage percent). For dents, smoke and sound; it changes nothing.</summary>
        public event Action<Vector3, Vector3, float> Hit;
        /// <summary>True while people work on the vehicle: the brakes hold and the pedals do nothing (RoadsideHelp).</summary>
        public bool Held { get; set; }
        /// <summary>The driver asked for another camera view (key, gamepad or touch). Local presentation only: nothing here is networked or part of the vehicle state.</summary>
        public event Action<CameraRequest> CameraRequested;
        /// <summary>The driver asked to refuel (F, gamepad east). The game decides whether a pump is there and the server whether it is paid; the vehicle only passes the request on.</summary>
        public event Action RefuelRequested;
        /// <summary>The driver asked to connect or drop a trailer (G, gamepad d-pad right, touch). TrailerHitch answers it.</summary>
        public event Action HitchRequested;

        Rigidbody _rb;
        IVehicleInput _input;
        VehicleInputState _state;
        float _lastKm;
        float[] _baseFwd, _baseSide; float _appliedGrip = 1f;
        float _lastVy;

        public void SetInput(IVehicleInput input) => _input = input;
        public void SetLights(bool on) { LightsOn = on; if (!on) HighBeam = false; }
        /// <summary>High beam on or off (it needs the lights on). The driver uses K; this is for the code and the test pages.</summary>
        public void SetHighBeam(bool on) { HighBeam = on && LightsOn; }
        public void SetHazard(bool on) { Hazard = on; }

        /// <summary>True for a networked puppet: physics and input are disabled, state comes from the owner.</summary>
        public bool IsRemote { get; private set; }

        /// <summary>Turn this vehicle into a puppet that something else moves. `body`: it keeps its boxes and its weight and can be hit (another player's car, RemoteBody); its wheels never touch the ground by themselves.</summary>
        public void MakeRemote(bool body = false)
        {
            IsRemote = true;
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = !body; _rb.useGravity = !body && _rb.useGravity;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = body && !(c is WheelCollider);
        }

        public void ApplyRemoteState(bool lights, int indicator, bool brake, bool reverse, bool horn, float speedKmh, float damage, bool highBeam = false, bool hazard = false)
        {
            LightsOn = lights; Indicator = indicator; BrakeLit = brake; HornActive = horn; HighBeam = lights && highBeam; Hazard = hazard;
            CurrentGear = reverse ? -1 : 1; SpeedKmh = speedKmh; damagePct = damage;
        }

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            if (_input == null) _input = GetComponent<IVehicleInput>();
        }

        /// <summary>Call once after assigning definition/axles/centerOfMass (AddComponent runs Awake before those exist).</summary>
        public void Initialize()
        {
            if (definition != null) _rb.mass = definition.stats.massKg;
            _rb.centerOfMass = centerOfMass != null ? transform.InverseTransformPoint(centerOfMass.position) : new Vector3(0, -0.6f, 0);
            CacheFriction();
        }

        void CacheFriction()
        {
            _baseFwd = new float[axles.Length * 2]; _baseSide = new float[axles.Length * 2];
            for (int i = 0; i < axles.Length; i++)
            {
                _baseFwd[i * 2] = axles[i].left.forwardFriction.stiffness; _baseFwd[i * 2 + 1] = axles[i].right.forwardFriction.stiffness;
                _baseSide[i * 2] = axles[i].left.sidewaysFriction.stiffness; _baseSide[i * 2 + 1] = axles[i].right.sidewaysFriction.stiffness;
            }
        }

        void ApplyGrip(float g)
        {
            _appliedGrip = g;
            for (int i = 0; i < axles.Length; i++)
            {
                SetStiff(axles[i].left, _baseFwd[i * 2] * g, _baseSide[i * 2] * g);
                SetStiff(axles[i].right, _baseFwd[i * 2 + 1] * g, _baseSide[i * 2 + 1] * g);
            }
        }
        static void SetStiff(WheelCollider w, float fwd, float side)
        {
            var f = w.forwardFriction; f.stiffness = fwd; w.forwardFriction = f;
            var sd = w.sidewaysFriction; sd.stiffness = side; w.sidewaysFriction = sd;
        }

        float _prevThrottle; static int _smokeLog = -1;
        /// <summary>True on ?smoke= pages (CI): the throttle press is logged with the game clock, so a test measures from the press and not from the next telemetry sample.</summary>
        static bool SmokeLog { get { if (_smokeLog < 0) { var u = Application.absoluteURL; _smokeLog = !string.IsNullOrEmpty(u) && u.Contains("smoke=") ? 1 : 0; } return _smokeLog == 1; } }

        void Update()
        {
            if (IsRemote) return;
            if (_input == null) return;
            _state = _input.Read();
            if (SmokeLog) { if (_state.Throttle > 0.1f && _prevThrottle <= 0.1f) Debug.Log($"[Drive] throttle on t={Time.time.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}"); _prevThrottle = _state.Throttle; }   // browser tests anchor their game-time windows to the real throttle press
            if (_state.LightsToggled) { LightsOn = !LightsOn; if (!LightsOn) HighBeam = false; }
            if (_state.HighBeamToggled) { if (!LightsOn) { LightsOn = true; HighBeam = true; } else HighBeam = !HighBeam; }
            if (_state.HazardToggled) Hazard = !Hazard;
            if (_state.IndicatorLeftToggled) Indicator = Indicator == -1 ? 0 : -1;
            if (_state.IndicatorRightToggled) Indicator = Indicator == 1 ? 0 : 1;
            HornActive = _state.HornHeld;
            if (_state.CameraToggled) CameraRequested?.Invoke(CameraRequest.Next);
            if (_state.CameraPrevious) CameraRequested?.Invoke(CameraRequest.Previous);
            if (_state.CameraSelect != 0) CameraRequested?.Invoke(CameraRequest.Direct(_state.CameraSelect));
            if (_state.RefuelPressed) RefuelRequested?.Invoke();
            if (_state.HitchPressed) HitchRequested?.Invoke();
            UpdateVisuals();
        }

        void FixedUpdate()
        {
            if (IsRemote || definition == null) return;
            var st = definition.stats;
            float grip = GripMultiplier * Wear.Grip(GripMultiplier); if (Mathf.Abs(_appliedGrip - grip) > 0.002f) ApplyGrip(grip);
            float vy = _rb.linearVelocity.y; SuspensionJolt = Mathf.Lerp(SuspensionJolt, Mathf.Clamp01(Mathf.Abs(vy - _lastVy) * 4f), 0.3f); _lastVy = vy;
            float forwardSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);
            SpeedKmh = Mathf.Abs(forwardSpeed) * 3.6f;

            // Brake at standstill engages reverse; throttle at standstill returns to drive.
            float throttle = _state.Throttle, brake = _state.Brake; if (Held) { throttle = 0f; brake = 1f; }
            if (CurrentGear == -1 && !Held)
            {
                if (_state.Throttle > 0.1f && forwardSpeed > -0.5f && _state.Brake < 0.1f) CurrentGear = 1;
                else { throttle = _state.Brake; brake = _state.Throttle; }
            }
            else if (!Held && _state.Brake > 0.1f && _state.Throttle < 0.1f && forwardSpeed < 0.5f) CurrentGear = -1;
            if (CurrentGear == 0) CurrentGear = 1;

            float gearRatio = CurrentGear == -1 ? -st.reverseRatio
                              : st.gears[Mathf.Clamp(CurrentGear - 1, 0, st.gears.Length - 1)];

            // Engine RPM from driven wheel speed.
            int driven = 0; float wheelRpm = 0f;
            foreach (var a in axles) if (a.drive) { wheelRpm += a.left.rpm + a.right.rpm; driven += 2; }
            wheelRpm = driven > 0 ? Mathf.Abs(wheelRpm / driven) : 0f;
            Rpm = Mathf.Clamp(wheelRpm * Mathf.Abs(gearRatio) * st.finalDrive, definition.idleRpm, definition.maxRpm);

            if (CurrentGear > 0)
            {
                if (Rpm > definition.upshiftRpm && CurrentGear < st.gears.Length && throttle > 0.3f) CurrentGear++;
                else if (Rpm < definition.downshiftRpm && CurrentGear > 1) CurrentGear--;
            }

            // Torque falls off toward redline; hard speed limiter at the model's top speed.
            float rpmFactor = 1f - Mathf.Pow(Mathf.InverseLerp(definition.idleRpm, definition.maxRpm, Rpm), 3f) * 0.8f;
            bool limited = SpeedKmh >= EngineHealth.TopSpeed(damagePct, definition.maxSpeedKmh) && CurrentGear > 0;      // a badly hurt engine will not go fast
            float motor = (EngineOff || limited) ? 0f
                : throttle * st.torqueNm * rpmFactor * gearRatio * st.finalDrive / Mathf.Max(driven, 1) * EngineHealth.Power(damagePct, Time.timeAsDouble) * Wear.Power;
            if (definition.tractionControl) motor *= Traction(throttle);

            // Steering reduces with speed so a truck does not flip at 100 km/h.
            BrakeLit = brake > 0.05f || _state.Handbrake;
            float steerAngle = _state.Steer * st.maxSteerDeg * Mathf.Lerp(1f, 0.25f, SpeedKmh / definition.maxSpeedKmh); if (steerAngle > SteerLimitDeg) steerAngle = SteerLimitDeg; else if (steerAngle < -SteerLimitDeg) steerAngle = -SteerLimitDeg;
            float brakeTorque = brake * st.brakeTorqueNm * 0.5f * Wear.Braking;
            float handbrake = _state.Handbrake ? st.brakeTorqueNm : 0f;

            foreach (var a in axles)
            {
                if (a.steer) { a.left.steerAngle = steerAngle; a.right.steerAngle = steerAngle; }
                float m = a.drive ? motor : 0f;
                a.left.motorTorque = m; a.right.motorTorque = m;
                float bt = brakeTorque + (a.drive ? handbrake : 0f);
                a.left.brakeTorque = bt; a.right.brakeTorque = bt;
            }

            // Fuel and odometer from distance actually travelled.
            float stepKm = Mathf.Abs(forwardSpeed) * Time.fixedDeltaTime / 1000f;
            odometerKm += stepKm; Wear.Drive(stepKm);
            fuelL = Mathf.Max(0f, fuelL - stepKm * st.fuelBurnLPerKm * (0.5f + throttle * 0.5f));
        }

        /// <summary>A hit that the physics engine knows nothing of: by another player's car (PlayerBumper). `add` is the damage in percent; `at` and `way` (the way the metal is pushed) are in the world.</summary>
        public void Struck(float add, Vector3 at, Vector3 way)
        {
            add = Mathf.Min(add, 100f - damagePct); if (IsRemote || !(add > 0.01f)) return; damagePct += add; Damaged?.Invoke(add); Hit?.Invoke(transform.InverseTransformPoint(at), transform.InverseTransformDirection(way), add);
        }

        float _traction = 1f;
        /// <summary>The strong new engines would only spin their tyres: when the driven wheels slip more than a tyre can use, the electronics take power back, as in a real fast car. Never in the vehicles that were there before.</summary>
        float Traction(float throttle)
        {
            float slip = 0f; if (throttle > 0.05f) foreach (var a in axles) if (a.drive) { if (a.left.GetGroundHit(out var l)) slip = Mathf.Max(slip, Mathf.Abs(l.forwardSlip)); if (a.right.GetGroundHit(out var r)) slip = Mathf.Max(slip, Mathf.Abs(r.forwardSlip)); }
            _traction = Mathf.MoveTowards(_traction, slip > 0.42f ? Mathf.Clamp(0.42f / slip, 0.15f, 1f) : 1f, Time.fixedDeltaTime * (slip > 0.42f ? 12f : 2.5f)); return _traction;
        }

        void OnCollisionEnter(Collision c)
        {
            if (IsRemote) return;                           // its own driver's game counts its damage
            float impulse = c.impulse.magnitude;
            float threshold = _rb.mass * 3f;                // ~3 m/s change in velocity is free
            if (impulse <= threshold) return;
            float add = Mathf.Min((impulse - threshold) / (_rb.mass * 20f) * 100f, 100f - damagePct);
            if (add <= 0.01f) return;
            damagePct += add;
            Damaged?.Invoke(add);
            if (Hit != null && c.contactCount > 0) { var p = c.GetContact(0); Hit(transform.InverseTransformPoint(p.point), transform.InverseTransformDirection(p.normal), add); }
        }

        void UpdateVisuals()
        {
            foreach (var a in axles)
            {
                Sync(a.left, a.leftVisual);
                Sync(a.right, a.rightVisual);
            }
        }

        static void Sync(WheelCollider col, Transform vis)
        {
            if (col == null || vis == null) return;
            col.GetWorldPose(out var pos, out var rot);
            vis.SetPositionAndRotation(pos, rot);
        }

        /// <summary>Distance travelled since last call; used for job progress reporting.</summary>
        public float ConsumeDistanceKm()
        {
            float d = odometerKm - _lastKm; _lastKm = odometerKm; return d;
        }
    }
}
