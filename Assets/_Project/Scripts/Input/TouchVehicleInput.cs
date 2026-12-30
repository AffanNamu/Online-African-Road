using UnityEngine;

namespace ARO.Input
{
    /// <summary>
    /// Touch driver input. The on-screen controls (Game/TouchControls) call the setters; this turns them into the same VehicleInputState the keyboard produces. While the controls are on the screen
    /// <see cref="Current"/> is set and KeyboardVehicleInput adds this to what it reads, so everything that drives through it (the city, jobs, races, online) works by touch without knowing it.
    /// </summary>
    public sealed class TouchVehicleInput : MonoBehaviour, IVehicleInput
    {
        /// <summary>The controls that are on the screen now; null when there are none.</summary>
        public static TouchVehicleInput Current;

        float _steer, _throttle, _brake;
        bool _horn, _handbrake, _lights, _high, _hazard, _left, _right, _camera, _cameraPrev, _refuel, _hitch; int _cameraSelect;

        public void SetSteer(float v) => _steer = Mathf.Clamp(v, -1f, 1f);
        public void SetThrottle(float v) => _throttle = Mathf.Clamp01(v);
        public void SetBrake(float v) => _brake = Mathf.Clamp01(v);
        public void SetHorn(bool held) => _horn = held;
        public void SetHandbrake(bool held) => _handbrake = held;
        public void PressLights() => _lights = true;
        public void PressHighBeam() => _high = true;
        public void PressHazard() => _hazard = true;
        public void PressIndicatorLeft() => _left = true;
        public void PressIndicatorRight() => _right = true;
        public void PressHitch() => _hitch = true;
        public void PressCamera() => _camera = true;
        public void PressCameraPrevious() => _cameraPrev = true;
        public void PressCameraSelect(int number) => _cameraSelect = number;
        public void PressRefuel() => _refuel = true;

        /// <summary>Hands off everything (the menu opened, another device took over).</summary>
        public void ReleaseAll() { _steer = _throttle = _brake = 0f; _horn = _handbrake = _lights = _high = _hazard = _left = _right = _camera = _cameraPrev = _refuel = false; _cameraSelect = 0; }

        void OnDisable() { ReleaseAll(); if (Current == this) Current = null; }

        public VehicleInputState Read()
        {
            var s = new VehicleInputState
            {
                Steer = _steer, Throttle = _throttle, Brake = _brake,
                Handbrake = _handbrake, HornHeld = _horn,
                LightsToggled = _lights, HighBeamToggled = _high, HazardToggled = _hazard, IndicatorLeftToggled = _left,
                IndicatorRightToggled = _right, CameraToggled = _camera, CameraPrevious = _cameraPrev, CameraSelect = _cameraSelect, RefuelPressed = _refuel, HitchPressed = _hitch
            };
            _lights = _high = _hazard = _left = _right = _camera = _cameraPrev = _refuel = _hitch = false; _cameraSelect = 0; // consume edges
            return s;
        }

        /// <summary>Adds the touch controls to another device's state: the stronger of the two steers and presses the pedals.</summary>
        public static void AddTo(ref VehicleInputState s)
        {
            if (Current == null) return; var t = Current.Read();
            if (Mathf.Abs(t.Steer) > Mathf.Abs(s.Steer)) s.Steer = t.Steer;
            s.Throttle = Mathf.Max(s.Throttle, t.Throttle); s.Brake = Mathf.Max(s.Brake, t.Brake); s.Handbrake |= t.Handbrake; s.HornHeld |= t.HornHeld;
            s.LightsToggled |= t.LightsToggled; s.HighBeamToggled |= t.HighBeamToggled; s.HazardToggled |= t.HazardToggled; s.IndicatorLeftToggled |= t.IndicatorLeftToggled; s.IndicatorRightToggled |= t.IndicatorRightToggled;
            s.CameraToggled |= t.CameraToggled; s.CameraPrevious |= t.CameraPrevious; if (s.CameraSelect == 0) s.CameraSelect = t.CameraSelect; s.RefuelPressed |= t.RefuelPressed; s.HitchPressed |= t.HitchPressed;
        }
    }
}
