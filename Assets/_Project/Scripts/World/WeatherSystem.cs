using ARO.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ARO.World
{
    /// <summary>
    /// Rain that actually changes the simulation: particles follow the camera, road materials get wet
    /// (darker, glossier -> reflections), fog/overcast darken the sky, and tyre grip drops on the player vehicle.
    /// Windscreen droplets/wipers (cockpit view) are NOT implemented yet.
    /// </summary>
    public class WeatherSystem : MonoBehaviour
    {
        public TimeOfDay timeOfDay;
        public Transform vehicle;
        public Material[] roadMaterials;
        [Range(0, 1)] public float rain, target;
        /// <summary>Cloud cover without rain (a cloudy night): darkens the sky, moon and ambient through the lighting model's overcast. 0 = unchanged behaviour.</summary>
        [Range(0, 1)] public float cloud;
        public float changeSpeed = 0.05f, dryingSpeed = 0.01f;
        public float Wetness { get; private set; }

        /// <summary>Test pages only (?weather=clear|cloudy|rain|wet, see GameBootstrap): start in a named weather. The wet state keeps its wetness (no drying), so screenshots are reproducible. Grip and physics are not touched.</summary>
        public void ApplyTestState(ARO.NetCore.WeatherLook.Preset p)
        {
            rain = target = p.Rain; cloud = p.Cloud; Wetness = p.Wetness; if (p.Name == "wet") dryingSpeed = 0f;
        }

        /// <summary>The real game: the weather of this route's city by the calendar and the clock (CityWeather). Null = no weather of its own (test pages, the Editor's test scenes).</summary>
        public string city; float _nextLook; bool _looked;
        /// <summary>The low tier draws a third of the drops.</summary>
        public bool light;

        void Look()
        {
            if (city == null || Time.unscaledTime < _nextLook) return; _nextLook = Time.unscaledTime + 1f;
            var w = ARO.NetCore.CityWeather.At(city, System.DateTime.UtcNow); target = w.Rain; cloud = w.Cloud; if (timeOfDay != null) timeOfDay.dust = w.Dust;
            if (!_looked) { _looked = true; rain = w.Rain; Wetness = w.Rain; Debug.Log($"[Weather] {city}: rain={w.Rain:0.00} cloud={w.Cloud:0.00} dust={w.Dust:0.00}"); }
        }

        ParticleSystem _ps; ParticleSystem.EmissionModule _em;
        Color[] _baseColor; float[] _baseSmooth;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Smooth = Shader.PropertyToID("_Smoothness");

        void Start()
        {
            var go = new GameObject("Rain"); go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            var main = _ps.main; main.loop = true; main.startLifetime = 0.9f; main.startSpeed = 0f; main.startSize = 0.03f; main.maxParticles = 6000;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0f; main.startColor = new Color(0.8f, 0.85f, 0.9f, 0.35f);
            var shape = _ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(40, 1, 40);
            var vel = _ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.y = new ParticleSystem.MinMaxCurve(-22f);
            _em = _ps.emission; _em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 6f; r.velocityScale = 0.04f;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            r.sharedMaterial = new Material(sh);
            _baseColor = new Color[roadMaterials.Length]; _baseSmooth = new float[roadMaterials.Length];
            for (int i = 0; i < roadMaterials.Length; i++)
            {
                _baseColor[i] = roadMaterials[i].HasProperty(BaseColor) ? roadMaterials[i].GetColor(BaseColor) : roadMaterials[i].color;
                _baseSmooth[i] = roadMaterials[i].HasProperty(Smooth) ? roadMaterials[i].GetFloat(Smooth) : 0.1f;
            }
        }

        void OnDestroy()
        {   // restore shared materials so rain state never leaks into the asset on disk (Editor)
            if (roadMaterials == null || _baseColor == null) return;
            for (int i = 0; i < roadMaterials.Length; i++) Apply(roadMaterials[i], _baseColor[i], _baseSmooth[i], 0f);
        }

        void Update()
        {
            if (Keyboard.current != null && (Application.isEditor || Debug.isDebugBuild))
            {
                if (Keyboard.current.f2Key.wasPressedThisFrame) target = target > 0.1f ? 0f : 0.9f;       // dev: toggle rain
                if (Keyboard.current.f3Key.wasPressedThisFrame && timeOfDay != null) { timeOfDay.followWestAfricaTime = false; timeOfDay.hour = Mathf.Repeat(timeOfDay.hour + 2f, 24f); }
            }
            Look();
            rain = Mathf.MoveTowards(rain, target, changeSpeed * Time.deltaTime);
            // Surfaces get wet quickly and dry slowly.
            Wetness = rain > Wetness ? Mathf.MoveTowards(Wetness, rain, 0.2f * Time.deltaTime) : Mathf.MoveTowards(Wetness, rain, dryingSpeed * Time.deltaTime);

            var cam = Camera.main;
            if (cam != null) _ps.transform.position = cam.transform.position + Vector3.up * 14f;
            _em.rateOverTime = (light ? 1500f : 4500f) * rain;
            if (timeOfDay != null) timeOfDay.overcast = ARO.NetCore.WeatherLook.Overcast(cloud, rain);

            for (int i = 0; i < roadMaterials.Length; i++) Apply(roadMaterials[i], _baseColor[i], _baseSmooth[i], Wetness);
            if (vehicle != null && vehicle.TryGetComponent(out VehicleController v))
                v.GripMultiplier = 1f - Wetness * (v.definition != null ? v.definition.rainGripPenalty : 0.3f);
        }

        static void Apply(Material m, Color baseCol, float baseSmooth, float wet)
        {
            var c = baseCol * Mathf.Lerp(1f, 0.55f, wet); c.a = baseCol.a;
            if (m.HasProperty(BaseColor)) m.SetColor(BaseColor, c); else m.color = c;
            if (m.HasProperty(Smooth)) m.SetFloat(Smooth, Mathf.Lerp(baseSmooth, 0.9f, wet));
        }
    }
}
