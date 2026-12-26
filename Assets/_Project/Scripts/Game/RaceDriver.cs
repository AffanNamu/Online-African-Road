using ARO.Input;
using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// The player's controls while racing: the ordinary ones, with three additions. The car is held until the start signal and brakes by itself after the finish; while the player is not steering, the steering
    /// help keeps the car in its lane (press left or right to change lane), because the engine is what a race is about; and the on-screen pedals of a phone work here. Only a race adds this component.
    /// </summary>
    public sealed class RaceDriver : MonoBehaviour, IVehicleInput
    {
        /// <summary>The on-screen pedals (RaceHud), 0..1 and -1..1.</summary>
        public static float PadGas, PadBrake, PadSteer;
        RaceSession _race; IVehicleInput _base; VehicleController _v; Rigidbody _rb; float _wheelbase = 2.7f, _help, _pad, _steer;
        /// <summary>Test pages: the pedal is down from the signal on and the car goes round slower ones by itself.</summary>
        public bool Auto;
        const float TestMs = 15f;       // the pages of the convoy test draw two or three frames a second: steering at racing speed needs more

        public void Init(RaceSession race, IVehicleInput normal, VehicleController v)
        {
            _race = race; _base = normal; _v = v; _rb = v.GetComponent<Rigidbody>(); PadGas = PadBrake = PadSteer = 0f;
            if (v.axles != null && v.axles.Length > 1 && v.axles[0].left != null) _wheelbase = Mathf.Max(1.5f, Mathf.Abs(transform.InverseTransformPoint(v.axles[0].left.transform.position).z - transform.InverseTransformPoint(v.axles[v.axles.Length - 1].left.transform.position).z));
        }

        /// <summary>What the car was last told.</summary>
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public VehicleInputState Read() { var s = Controls(); Throttle = s.Throttle; Brake = s.Handbrake ? 1f : s.Brake; return s; }

        VehicleInputState Controls()
        {
            var s = _base != null ? _base.Read() : new VehicleInputState(); if (_race == null || _race.Sim == null) return s;
            var me = _race.Sim.Player; if (me == null) return s;
            _pad = Mathf.MoveTowards(_pad, PadSteer, 6f * Time.deltaTime); if (Mathf.Abs(_pad) > Mathf.Abs(s.Steer)) s.Steer = _pad;
            s.Throttle = Mathf.Max(s.Throttle, PadGas); s.Brake = Mathf.Max(s.Brake, PadBrake); s.RefuelPressed = false;
            if (!_race.Sim.Started) { s.Throttle = 0f; s.Brake = 0f; s.Steer = 0f; s.Handbrake = true; return s; }       // the handbrake, not the pedal: the pedal at a standstill would engage reverse
            float speed = Vector3.Dot(_rb.linearVelocity, transform.forward);
            if (me.Finished) { s.Throttle = 0f; s.Steer = 0f; s.Brake = speed > 3f ? 0.62f : 0f; s.Handbrake = speed <= 3f; }
            else if (Auto) { s.Throttle = 1f; s.Brake = 0f; if (SmokeMode.RoomRaceAuto) { s.Throttle = Mathf.Clamp01((TestMs - speed) * 0.5f); s.Brake = Mathf.Clamp01((speed - TestMs - 3f) * 0.2f); } }

            bool hands = Mathf.Abs(s.Steer) > 0.04f; _help = Mathf.MoveTowards(_help, hands ? 0f : 1f, Time.deltaTime * (hands ? 10f : 2f));
            if (hands) me.Lane = _race.Sim.NearestLane(me.Lat); else if (Auto && !me.Finished) _race.Sim.ChooseLane(me);
            float max = _v.definition.stats.maxSteerDeg * Mathf.Deg2Rad, authority = Mathf.Lerp(1f, 0.25f, _v.SpeedKmh / _v.definition.maxSpeedKmh);      // the controller turns the wheels less at speed
            float want = LaneKeeper.Steer(me.Lat - _race.Sim.Lanes[me.Lane], _race.HeadingError(transform.forward), _race.Corridor.Spline.CurvatureAt(me.S + speed * 0.15f), speed, _wheelbase, max, authority);
            _steer = Mathf.MoveTowards(_steer, hands ? 0f : want * _help, 5f * Time.deltaTime); if (!hands) s.Steer = _steer;
            return s;
        }
    }
}
