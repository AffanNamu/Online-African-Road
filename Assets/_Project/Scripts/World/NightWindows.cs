using System.Collections.Generic;
using UnityEngine;

namespace ARO.World
{
    /// <summary>
    /// The lit rooms, shop fronts and floodlit walls of the painted buildings at night. Their materials carry a small night image (`_EmissionMap`, painted with the building: tools/blender/transport_kit/surface.py) whose strength is one
    /// colour per material; StreetLightSystem fades it with the street lamps. No extra draw call and no light: a city's windows cost a material write each time the evening moves on a step.
    /// </summary>
    public static class NightWindows
    {
        const float Strength = 1.15f, Step = 0.02f;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), MapId = Shader.PropertyToID("_EmissionMap");
        static readonly HashSet<Material> Mats = new HashSet<Material>(); static float _level;
        public static int Count => Mats.Count;

        /// <summary>Takes in the materials of a building the game has just loaded; those without a night image are ignored.</summary>
        public static void Add(GameObject prefab)
        {
            if (prefab == null) return;
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m != null && m.HasProperty(MapId) && m.IsKeywordEnabled("_EMISSION") && m.GetTexture(MapId) != null && Mats.Add(m)) Write(m);
        }

        /// <summary>0 = day, 1 = full night (the lamp factor).</summary>
        public static void Set(float level) { level = Mathf.Round(Mathf.Clamp01(level) / Step) * Step; if (Mathf.Approximately(level, _level)) return; _level = level; foreach (var m in Mats) if (m != null) Write(m); }

        static void Write(Material m) => m.SetColor(EmissionId, new Color(_level * Strength, _level * Strength, _level * Strength));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Mats.Clear(); _level = 0f; }
    }
}
