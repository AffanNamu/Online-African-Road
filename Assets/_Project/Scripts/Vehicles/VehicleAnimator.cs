using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Vehicles
{
    /// <summary>
    /// The moving parts of a vehicle built from a vehicle file: the steering wheel turns with the road wheels, the driver's hands stay on it while shoulders and elbows follow, the brake calipers steer but do not
    /// roll, the instruments, the gear selector and the hand that turns it follow the driving (CabinMotion). Presentation only; it reads the VehicleController and changes nothing in it. Without one (the Garage) everything rests.
    /// </summary>
    public class VehicleAnimator : MonoBehaviour
    {
        struct Hub { public WheelAxle Axle; public bool Left; public Transform T; }
        struct Arm { public Transform Upper, Fore, Hand; public Vector3 Shoulder, Elbow, Wrist, Pole; public float A, B; }

        readonly List<Hub> _hubs = new List<Hub>(); readonly List<WheelAxle> _axles = new List<WheelAxle>(); readonly Arm[] _arms = new Arm[2]; bool _hands;
        Transform _wheel; Vector3 _axis = Vector3.back, _centre; float _turnDeg, _turn, _dialKmh = 200f, _dialRpm = 6000f; Material _dash; Material[] _cabin; VehicleController _vc; LODGroup _lod; DriverRig _driver; bool _cabinLit;
        static readonly int Speed = Shader.PropertyToID("_Speed"), Rpm = Shader.PropertyToID("_Rpm"), Kmh = Shader.PropertyToID("_Kmh"), Gear = Shader.PropertyToID("_Gear"), SignsA = Shader.PropertyToID("_SignsA"), SignsB = Shader.PropertyToID("_SignsB"), Fuel = Shader.PropertyToID("_Fuel"), CabinAt = Shader.PropertyToID("_CabinAt"), CabinFwd = Shader.PropertyToID("_CabinFwd"), CabinTint = Shader.PropertyToID("_CabinTint");
        static readonly Vector4 Day = new Vector4(0.115f, 0.108f, 0.100f), Night = new Vector4(0.42f, 0.31f, 0.21f);      // linear light: grey daylight off seats and roof, the warm glow of the dials

        /// <summary>How the cabin moves; the sounds listen to it.</summary>
        public CabinMotion Motion { get; } = new CabinMotion();
        Transform _knob; Vector3 _reachAt; Quaternion _reachTurn = Quaternion.identity; bool _reaches; float _hand;
        /// <summary>The gear selector and where the driver's right hand lies on it: the wrist, and how the hand turns from the wheel to there.</summary>
        public void BindSelector(Transform knob, Vector3 wrist, Vector3 turn) { _knob = knob; _reachAt = wrist; float a = turn.magnitude; _reachTurn = a > 0.01f ? Quaternion.AngleAxis(a, turn / a) : Quaternion.identity; _reaches = true; }

        public void AddAxle(WheelAxle a, Transform leftHub, Transform rightHub)
        {
            _axles.Add(a); if (leftHub != null) _hubs.Add(new Hub { Axle = a, Left = true, T = leftHub }); if (rightHub != null) _hubs.Add(new Hub { Axle = a, Left = false, T = rightHub });
        }

        public void Bind(Transform wheel, Vector3 axis, float turnDeg, Transform[] bones, List<VehicleAsset.Bone> rest, Material dash, float dialKmh, float dialRpm)
        {
            _wheel = wheel; _axis = axis; _turnDeg = turnDeg; _dash = dash; _dialKmh = dialKmh; _dialRpm = dialRpm; if (wheel != null) _centre = wheel.localPosition;
            if (bones == null || wheel == null) return;
            Vector3 At(int i) => new Vector3(rest[i].X, rest[i].Y, rest[i].Z);
            int Find(string n) { for (int i = 0; i < rest.Count; i++) if (rest[i].Name == n) return i; return -1; }
            for (int s = 0; s < 2; s++)
            {
                string k = s == 0 ? "_l" : "_r"; int u = Find("upper" + k), f = Find("fore" + k), h = Find("hand" + k); if (u < 0 || f < 0 || h < 0) return;
                _arms[s] = new Arm { Upper = bones[u], Fore = bones[f], Hand = bones[h], Shoulder = At(u), Elbow = At(f), Wrist = At(h), Pole = new Vector3(s == 0 ? -0.55f : 0.55f, -1f, -0.25f), A = Vector3.Distance(At(u), At(f)), B = Vector3.Distance(At(f), At(h)) };
            }
            _hands = true;
        }

        void Start() { _vc = GetComponent<VehicleController>(); _lod = GetComponent<LODGroup>(); _driver = GetComponent<DriverRig>(); }

        /// <summary>The colour of the lines of light in a 2050 cabin; it tints what the cabin looks like at night. Black: an ordinary cabin.</summary>
        public Color Glow { get; set; } = Color.black;

        /// <summary>The materials of this vehicle that are seen from the driver's seat; they carry the light of its own cabin.</summary>
        public void LightCabin(params Material[] seen) => _cabin = seen;

        void LateUpdate()
        {
            VehicleSky.Refresh(); Cabin();
            if (_vc == null) return;
            float dt = Time.deltaTime, steer = 0f, max = _vc.definition != null ? Mathf.Max(1f, _vc.definition.stats.maxSteerDeg) : 30f;
            foreach (var a in _axles) if (a.steer && a.left != null) { steer = a.left.steerAngle / max; break; }
            var st = _vc.definition; Motion.Weight = st != null && st.stats.massKg > 3500f ? 1.6f : 1f;
            Motion.Step(dt, new CabinMotion.Input { SpeedKmh = _vc.SpeedKmh, Rpm = _vc.Rpm, IdleRpm = st != null ? st.idleRpm : 800f, MaxRpm = st != null ? st.maxRpm : 6000f, Gear = _vc.CurrentGear, Throttle = _vc.Pedal, Brake = _vc.BrakePedal, Handbrake = _vc.HandbrakeOn, Steer = steer,
                FuelShare = st != null && st.fuelCapacityL > 0f ? _vc.fuelL / st.fuelCapacityL : 1f, DamagePct = _vc.damagePct, ServiceDue = _vc.Wear.DuePart != null, OutOfFuel = _vc.EngineOff, Lights = _vc.LightsOn, HighBeam = _vc.HighBeam, Hazard = _vc.Hazard, Indicator = _vc.Indicator, BlinkOn = VehicleLights.Blink });
            _hand = _reaches ? Motion.Hand : 0f; if (_knob != null) _knob.localRotation = Quaternion.Euler(0f, (Motion.LeverTurn - 1.5f) * 34f, 0f);
            if (_driver != null) { _driver.nod = Motion.Nod; _driver.glance = _hand; }
            _turn = Mathf.Lerp(_turn, Mathf.Clamp(steer, -1f, 1f), 1f - Mathf.Exp(-9f * dt)); Pose(_turn * _turnDeg);
            foreach (var h in _hubs)
            {
                var vis = h.Left ? h.Axle.leftVisual : h.Axle.rightVisual; if (vis == null) continue; var col = h.Left ? h.Axle.left : h.Axle.right;
                h.T.SetPositionAndRotation(vis.position, transform.rotation * Quaternion.Euler(0f, h.Axle.steer && col != null ? col.steerAngle : 0f, 0f));
            }
            if (_dash != null)
            {
                float run = Motion.Check; bool check = run >= 0f; var g = Motion.Signs; float On(DashSigns x) => (g & x) != 0 ? 1f : 0f;
                _dash.SetFloat(Speed, Mathf.Max(run, _vc.MeterKmh / _dialKmh)); _dash.SetFloat(Rpm, Mathf.Max(run, Motion.Rpm / _dialRpm)); _dash.SetFloat(Kmh, Mathf.RoundToInt(_vc.MeterKmh)); _dash.SetFloat(Gear, (int)Motion.Lever);
                _dash.SetVector(SignsA, new Vector4(On(DashSigns.Left), On(DashSigns.Right), On(DashSigns.LowBeam), On(DashSigns.HighBeam))); _dash.SetVector(SignsB, new Vector4(On(DashSigns.Handbrake), On(DashSigns.LowFuel), On(DashSigns.Damage), 0f));
                _dash.SetFloat(Fuel, check ? run : st != null && st.fuelCapacityL > 0f ? Mathf.Clamp01(_vc.fuelL / st.fuelCapacityL) : 1f);
            }
        }

        void Cabin()
        {
            bool on = _driver != null && _driver.seenFromInside && _wheel != null; if (_cabin == null || !on && !_cabinLit) return;
            _cabinLit = on; if (!on) { foreach (var m in _cabin) m.SetVector(CabinTint, Vector4.zero); return; }
            var at = _wheel.parent.TransformPoint(_centre - _axis * 0.15f + Vector3.up * 0.14f);        // between the wheel and the dials; the axis points at the driver
            var tint = Vector4.Lerp(Glow == Color.black ? Night : new Vector4(0.12f + 0.30f * Glow.r, 0.12f + 0.30f * Glow.g, 0.12f + 0.30f * Glow.b), Day, Mathf.InverseLerp(0.15f, 0.45f, VehicleSky.Light));
            foreach (var m in _cabin) { m.SetVector(CabinAt, new Vector4(at.x, at.y, at.z, 1.9f)); m.SetVector(CabinFwd, transform.forward); m.SetVector(CabinTint, tint); }
        }

        /// <summary>For tests and pictures: the hand on its way to the selector (0 to 1).</summary>
        public void PoseHand(float share, float degrees) { _hand = _reaches ? share : 0f; Pose(degrees); }

        /// <summary>The steering wheel at an angle (degrees, positive to the right as the driver sees it), with the arms following it. Public so that a test can look at the pose.</summary>
        public void Pose(float degrees)
        {
            if (_wheel == null) return;
            var q = Quaternion.AngleAxis(degrees, _axis); _wheel.localRotation = q;                     // the axis points at the driver; seen from there a turn to the right runs clockwise
            if (!_hands) return;
            for (int s = 0; s < 2; s++)
            {
                var m = _arms[s]; var hq = q; var w = _centre + q * (m.Wrist - _centre);
                if (s == 1 && _hand > 0f) { w = Vector3.Lerp(w, _reachAt, _hand) + Vector3.up * (0.05f * Mathf.Sin(Mathf.PI * _hand)); hq = Quaternion.Slerp(q, _reachTurn, _hand); }      // over the edge of the tray, not through it
                var e3 = ArmSolve.Elbow(N(m.Shoulder), N(w), m.A, m.B, N(m.Pole)); var e = new Vector3(e3.X, e3.Y, e3.Z);
                var up = Quaternion.FromToRotation(m.Elbow - m.Shoulder, e - m.Shoulder); m.Upper.localPosition = m.Shoulder; m.Upper.localRotation = up;
                var fore = Quaternion.FromToRotation(m.Wrist - m.Elbow, w - e); fore = Twist(fore, hq, (w - e).normalized, 0.5f);
                m.Fore.localPosition = e; m.Fore.localRotation = fore; m.Hand.localPosition = w; m.Hand.localRotation = hq;
            }
        }

        static V3 N(Vector3 v) => new V3(v.x, v.y, v.z);
        /// <summary>The forearm takes a share of the hand's roll about its own length, as a real forearm does; without it the wrist would wring.</summary>
        static Quaternion Twist(Quaternion fore, Quaternion hand, Vector3 axis, float share)
        {
            var side = Vector3.Cross(axis, Vector3.up); if (side.sqrMagnitude < 1e-4f) side = Vector3.right; side.Normalize();
            var there = Vector3.ProjectOnPlane(hand * (Quaternion.Inverse(fore) * side), axis); if (there.sqrMagnitude < 1e-4f) return fore;
            return Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(side, there, axis), -120f, 120f) * share, axis) * fore;
        }
    }

    /// <summary>Tells the vehicle shaders what sky there is to reflect: the colours TimeOfDay gave the sky material, or the ambient light where there is none (once per frame, whoever asks first).</summary>
    public static class VehicleSky
    {
        static readonly int Z = Shader.PropertyToID("_AroSkyZenith"), M = Shader.PropertyToID("_AroSkyMid"), H = Shader.PropertyToID("_AroSkyHorizon"), G = Shader.PropertyToID("_AroGround");
        static readonly int SZ = Shader.PropertyToID("_Zenith"), SM = Shader.PropertyToID("_Mid"), SH = Shader.PropertyToID("_Horizon"); static int _frame = -1;
        /// <summary>How light it is outside: about 0.07 at night, 0.4 under cloud or at dusk, 0.8 at noon.</summary>
        public static float Light { get; private set; } = 1f;
        public static void Refresh()
        {
            if (_frame == Time.frameCount) return; _frame = Time.frameCount;
            var sky = RenderSettings.skybox; Color z, m, h;
            if (sky != null && sky.HasProperty(SZ) && sky.HasProperty(SH)) { z = sky.GetColor(SZ); m = sky.HasProperty(SM) ? sky.GetColor(SM) : z; h = sky.GetColor(SH); }
            else { z = RenderSettings.ambientSkyColor * 1.3f; m = Color.Lerp(z, RenderSettings.ambientEquatorColor * 1.3f, 0.5f); h = RenderSettings.fog ? RenderSettings.fogColor : RenderSettings.ambientEquatorColor * 1.4f; }
            var sun = RenderSettings.sun; float light = RenderSettings.ambientSkyColor.grayscale + (sun != null && sun.isActiveAndEnabled ? sun.intensity * Mathf.Clamp01(-sun.transform.forward.y) * 0.55f : 0.3f);
            Light = RenderSettings.ambientSkyColor.grayscale + (sun == null ? 0.3f : sun.isActiveAndEnabled ? sun.intensity * Mathf.Clamp01(-sun.transform.forward.y) * 0.55f : 0f);
            var g = new Color(0.30f, 0.285f, 0.265f) * Mathf.Clamp(light, 0.05f, 1.2f); g.a = 1f;
            Shader.SetGlobalColor(Z, z); Shader.SetGlobalColor(M, m); Shader.SetGlobalColor(H, h); Shader.SetGlobalColor(G, g);
        }
    }
}
