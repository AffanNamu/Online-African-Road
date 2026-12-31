using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.World
{
    /// <summary>
    /// The moving water of the roundabouts' fountains and calabashes (tools/blender/lagos_kit/roundabout.py makes the bowls, FountainJets says where the drops leave them). One small particle system for the whole route:
    /// it stands at the nearest piece within sight and rests when there is none. One draw call, at most a few hundred drops, no texture and nothing to download.
    /// </summary>
    public class FountainWater : MonoBehaviour
    {
        struct Piece { public Vector3 At; public bool Calabash; }

        readonly List<Piece> _pieces = new List<Piece>(); ParticleSystem _ps; ParticleSystemRenderer _renderer; int _near = -1; float _look, _owed, _reach; int _drops; uint _n;

        public static FountainWater Create(RouteDefinition route, int drops, float reach)
        {
            var m = route != null ? route.Model : null; if (m == null || m.Rings == null || drops <= 0) return null;
            var found = new List<Piece>();
            foreach (var g in m.Rings)
                foreach (var p in g.Spec.props ?? new SitePropSpec[0])
                    if (p != null && (p.prop == "rbt_fountain_a" || p.prop == "rbt_calabash_a")) found.Add(new Piece { At = new Vector3(g.Cx + p.x, g.Island.TopY, g.Cz + p.z), Calabash = p.prop == "rbt_calabash_a" });
            if (found.Count == 0) return null;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"); if (shader == null) return null;
            var go = new GameObject("FountainWater"); var w = go.AddComponent<FountainWater>(); w._pieces.AddRange(found); w._drops = drops; w._reach = reach;
            w._ps = go.AddComponent<ParticleSystem>(); w._ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = w._ps.main; main.loop = true; main.playOnAwake = false; main.maxParticles = drops; main.gravityModifier = 1f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startSpeed = 0f;
            var em = w._ps.emission; em.enabled = false; var shape = w._ps.shape; shape.enabled = false;
            w._renderer = go.GetComponent<ParticleSystemRenderer>(); w._renderer.renderMode = ParticleSystemRenderMode.Stretch; w._renderer.lengthScale = 1.6f; w._renderer.velocityScale = 0.06f; w._renderer.shadowCastingMode = ShadowCastingMode.Off; w._renderer.receiveShadows = false;
            var mat = new Material(shader) { name = "FountainWater" };
            if (mat.HasProperty("_Surface")) { mat.SetFloat("_Surface", 1f); mat.SetFloat("_ZWrite", 0f); mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); mat.renderQueue = (int)RenderQueue.Transparent; }
            w._renderer.sharedMaterial = mat; w._renderer.enabled = false; Debug.Log($"[Fountains] {found.Count} with moving water"); return w;
        }

        void Update()
        {
            _look -= Time.deltaTime;
            if (_look <= 0f)
            {
                _look = 0.5f; var cam = Camera.main; int best = -1;
                if (cam != null) { float d2 = _reach * _reach; var c = cam.transform.position; for (int i = 0; i < _pieces.Count; i++) { float q = (_pieces[i].At - c).sqrMagnitude; if (q < d2) { d2 = q; best = i; } } }
                if (best != _near) { _near = best; _ps.Clear(); _renderer.enabled = best >= 0; if (best >= 0) _ps.Play(); else _ps.Stop(); }
            }
            if (_near < 0) return;
            var piece = _pieces[_near]; var sky = RenderSettings.ambientSkyColor; float light = Mathf.Clamp(sky.maxColorComponent * 1.4f, 0.10f, 0.95f); var colour = new Color(0.86f * light, 0.94f * light, light, 0.5f);
            _owed = Mathf.Min(_owed + Time.deltaTime * _drops / FountainJets.MeanLife, 24f);
            for (; _owed >= 1f; _owed -= 1f)
            {
                FountainJets.Drop(piece.Calabash, _n++, out var from, out var speed, out float life);
                var e = new ParticleSystem.EmitParams { position = piece.At + new Vector3(from.X, from.Y, from.Z), velocity = new Vector3(speed.X, speed.Y, speed.Z), startLifetime = life, startSize = 0.09f + 0.05f * (_n % 3), startColor = colour };
                _ps.Emit(e, 1);
            }
        }

        void OnDestroy() { if (_renderer != null && _renderer.sharedMaterial != null) Destroy(_renderer.sharedMaterial); }
    }
}
