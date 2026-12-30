using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Vehicles
{
    /// <summary>
    /// What the driver hears of the own vehicle: the engine by its real speed and the pedal, tyres and wind, a gear taking hold, the click of the selector, the relay of the indicators, the air of a lorry's
    /// brakes. The sounds are made once by <see cref="EngineTones"/> as ordinary clips: a browser plays those, while it stays silent for a sound that is computed as it plays (which is what this
    /// component did before). The Engine Sound slider in Settings sets how loud.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class EngineAudio : MonoBehaviour
    {
        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        VehicleController _v; VehicleAnimator _anim; CabinMotion _own; AudioSource _easy, _pull, _road, _short; EngineTones.Voice _voice; float _base = 2400f, _pedal, _air; int _shifts, _levers; bool _braked, _blink, _missed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Clear() => Clips.Clear();

        static AudioClip Clip(string name, System.Func<float[]> make)
        {
            if (Clips.TryGetValue(name, out var c) && c != null) return c;
            var d = make(); c = AudioClip.Create(name, d.Length, 1, EngineTones.Rate, false); c.SetData(d, 0); Clips[name] = c; return c;
        }

        AudioSource Source(AudioClip loop)
        {
            var s = gameObject.AddComponent<AudioSource>(); s.spatialBlend = 0f; s.playOnAwake = false; s.loop = loop != null; s.volume = 0f; if (loop != null) { s.clip = loop; s.Play(); } return s;
        }

        void Start()
        {
            _v = GetComponent<VehicleController>(); _anim = GetComponent<VehicleAnimator>(); if (_anim == null) _own = new CabinMotion();
            _voice = EngineTones.VoiceOf(_v.definition != null ? VehicleCatalog.Find(_v.definition.id) : null); _base = EngineTones.BaseRpm(_voice);
            _easy = Source(Clip("engine_easy_" + _voice, () => EngineTones.Engine(_voice, false))); _pull = Source(Clip("engine_pull_" + _voice, () => EngineTones.Engine(_voice, true))); _road = Source(Clip("road", EngineTones.Road)); _short = Source(null); _short.volume = 1f;
            _v.Damaged += Crash;
            Debug.Log($"[Sound] engine {_voice} for {(_v.definition != null ? _v.definition.id : "?")}: loops ready");
        }

        void OnDestroy() { if (_v != null) _v.Damaged -= Crash; }
        /// <summary>The blow of a crash, by how much it hurt.</summary>
        void Crash(float percent) { int k = percent < 6f ? 0 : percent < 22f ? 1 : 2; if (_short != null) _short.PlayOneShot(Clip("crash_" + k, () => EngineTones.Crash(k * 0.5f)), Mathf.Lerp(0.45f, 1f, percent / 30f) * Mathf.Clamp01(ARO.Core.RuntimeSettings.EngineVolume * 1.4f)); }

        /// <summary>Somebody was pushed aside (CrowdRenderer): `k` 0 to 1.</summary>
        public void Thud(float k) { if (_short != null) _short.PlayOneShot(Clip("thud", EngineTones.Thud), Mathf.Lerp(0.35f, 0.9f, k) * Mathf.Clamp01(ARO.Core.RuntimeSettings.EngineVolume * 1.4f)); }

        void Update()
        {
            if (_easy == null || _v.definition == null) return; var d = _v.definition; float dt = Time.deltaTime, loud = ARO.Core.RuntimeSettings.EngineVolume;
            var m = _anim != null ? _anim.Motion : _own; if (_own != null) _own.Step(dt, new CabinMotion.Input { SpeedKmh = _v.SpeedKmh, Rpm = _v.Rpm, IdleRpm = d.idleRpm, MaxRpm = d.maxRpm, Gear = _v.CurrentGear, Throttle = _v.Pedal, Handbrake = _v.HandbrakeOn, FuelShare = 1f, OutOfFuel = _v.EngineOff });
            bool miss = EngineHealth.Misfires(_v.damagePct, Time.timeAsDouble); if (miss && !_missed) _short.PlayOneShot(Clip("pop", EngineTones.Pop), 0.7f * loud); _missed = miss;
            _pedal = Mathf.Lerp(_pedal, _v.EngineOff || miss ? 0f : _v.Pedal, 1f - Mathf.Exp((miss ? -22f : -7f) * dt));
            EngineTones.Mix(m.Rpm / Mathf.Max(1f, d.maxRpm), _pedal, Mathf.Clamp01(_v.SpeedKmh / Mathf.Max(1f, d.maxSpeedKmh)), _v.SuspensionJolt, out float easy, out float pull, out float road);
            float pitch = Mathf.Clamp(m.Rpm / _base, 0.12f, 3.6f), runs = Mathf.Clamp01(m.Rpm / Mathf.Max(1f, d.idleRpm) * 1.5f - 0.5f); _easy.pitch = _pull.pitch = pitch;
            _easy.volume = easy * runs * 0.75f * loud; _pull.volume = pull * runs * 0.75f * loud; _road.pitch = 0.8f + 0.5f * Mathf.Clamp01(_v.SpeedKmh / 160f); _road.volume = road * loud;
            if (miss) { _easy.volume *= 0.35f; _pull.volume *= 0.2f; }
            // the short sounds
            if (m.Shifts != _shifts) { _shifts = m.Shifts; _short.PlayOneShot(Clip("shift_" + (_voice == EngineTones.Voice.Lorry), () => EngineTones.Shift(_voice)), 0.45f * loud); }
            if (m.LeverMoves != _levers) { _levers = m.LeverMoves; _short.PlayOneShot(Clip("lever", EngineTones.Click), 0.6f * loud); }
            bool blinks = _v.Hazard || _v.Indicator != 0, on = blinks && VehicleLights.Blink; if (on != _blink) { _blink = on; if (blinks) _short.PlayOneShot(on ? Clip("tick", () => EngineTones.Tick(true)) : Clip("tock", () => EngineTones.Tick(false)), 0.5f * loud); }
            bool brake = _v.BrakePedal || _v.HandbrakeOn; if (_voice == EngineTones.Voice.Lorry && _braked && !brake && Time.time > _air) { _air = Time.time + 2.5f; _short.PlayOneShot(Clip("air", EngineTones.Air), 0.5f * loud); }
            _braked = brake;
        }
    }
}
