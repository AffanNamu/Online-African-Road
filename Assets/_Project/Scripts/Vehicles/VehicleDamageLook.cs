using System.Collections.Generic;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARO.Vehicles
{
    /// <summary>
    /// A crash is seen on the vehicle: the sheet is pressed in where it was hit and the paint rubbed off (ARO_VehicleDents.hlsl), and a hurt engine smokes (ARO_VehicleSmoke.shader). It reads the VehicleController
    /// and changes nothing in it. The marks stay until the damage is repaired; a vehicle that comes damaged from the server gets marks to match.
    /// </summary>
    public sealed class VehicleDamageLook : MonoBehaviour
    {
        const int Most = 6, Puffs = 22; static readonly int Count = Shader.PropertyToID("_DentCount"), Amount = Shader.PropertyToID("_Amount"), Drift = Shader.PropertyToID("_Drift"), LightId = Shader.PropertyToID("_Light");
        static readonly int[] At = Ids("_DentAt"), Push = Ids("_DentPush"); static Mesh _puffs; static Material _smokeMaterial; static bool _looked;
        static int[] Ids(string n) { var a = new int[Most]; for (int i = 0; i < Most; i++) a[i] = Shader.PropertyToID(n + i); return a; }

        readonly List<(Vector4 at, Vector4 push)> _dents = new List<(Vector4, Vector4)>(); Material[] _sheet; VehicleController _v; Rigidbody _rb; Renderer _smoke; MaterialPropertyBlock _mpb; float _was = -1f, _size = 1f, _shown; Vector3 _lo, _hi, _vent;

        /// <summary>How many dents the bodywork has (for tests and the test pages).</summary>
        public int Dents => _dents.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Clear() { _puffs = null; _smokeMaterial = null; _looked = false; }

        /// <summary>`sheet`: the materials that draw the bodywork and its lamps; `lo`, `hi`: the vehicle's box; `vent`: where smoke comes out.</summary>
        public void Bind(Material[] sheet, Vector3 lo, Vector3 hi, Vector3 vent) { _sheet = sheet; _lo = lo; _hi = hi; _vent = vent; _size = Mathf.Clamp((hi.y - lo.y) / 1.5f, 1f, 1.7f); }

        // ---- glass and lamps
        static readonly int Crack0 = Shader.PropertyToID("_Crack0"), Crack1 = Shader.PropertyToID("_Crack1"), Cull = Shader.PropertyToID("_Cull");
        List<Renderer> _panes; Material _whole, _cracked; Vector3[] _pane; LampGlow _glow; readonly Vector4[] _cracks = new Vector4[2];
        /// <summary>`panes`: what draws the windows, all with the shared `whole` glass; `points`: points of the windows and the way each faces, by turns.</summary>
        public void BindGlass(List<Renderer> panes, Material whole, Vector3[] points) { _panes = panes; _whole = whole; _pane = points; }

        /// <summary>A blow near a window, hard enough, leaves a star of cracks in the pane next to it.</summary>
        void Crack(Vector3 at, float percent)
        {
            if (_panes == null || _pane == null || _pane.Length == 0 || percent < 14f) return; int near = 0; float best = float.MaxValue, low = Mathf.Lerp(_lo.y, _hi.y, 0.42f); at.y += 0.35f;      // lower down glass is the cover of a lamp
            for (int i = 0; i < _pane.Length; i += 2) { float d = _pane[i].y < low ? float.MaxValue : (_pane[i] - at).sqrMagnitude; if (d < best) { best = d; near = i; } }
            if (best > 2.4f * 2.4f * _size * _size) return; var mid = Vector3.zero; int n = 0;
            for (int i = 0; i < _pane.Length; i += 2) if ((_pane[i] - _pane[near]).sqrMagnitude < 0.2f && Vector3.Dot(_pane[i + 1], _pane[near + 1]) > 0.75f) { mid += _pane[i]; n++; }
            mid /= Mathf.Max(1, n); float reach = Mathf.Clamp(0.22f + percent * 0.009f, 0.3f, 0.7f); int slot = _cracks[0].w <= 0f || Vector3.Distance(_cracks[0], mid) < 0.5f ? 0 : 1; if (_cracks[slot].w < reach) _cracks[slot] = new Vector4(mid.x, mid.y, mid.z, reach); ShowGlass();
        }
        void ShowGlass()
        {
            if (_panes == null) return; bool any = _cracks[0].w + _cracks[1].w > 0f; if (any && _cracked == null) { _cracked = new Material(_whole) { name = "glass_cracked" }; _cracked.SetFloat(Cull, 0f); }
            if (any) { _cracked.SetVector(Crack0, _cracks[0]); _cracked.SetVector(Crack1, _cracks[1]); } foreach (var r in _panes) if (r != null) r.sharedMaterial = any ? _cracked : _whole;
        }
        /// <summary>The two hardest dents put out the lamps in the middle of them.</summary>
        void ShowLamps()
        {
            if (_glow == null) _glow = GetComponentInChildren<LampGlow>(true); if (_glow == null) return; Vector4 a = Vector4.zero, b = Vector4.zero; float wa = 0.07f, wb = 0.07f;
            foreach (var d in _dents) { if (d.push.w <= wb) continue; var o = d.at; o.w *= 0.45f; if (d.push.w > wa) { b = a; wb = wa; a = o; wa = d.push.w; } else { b = o; wb = d.push.w; } }
            _glow.Broken(a, b);
        }

        void Start() { _v = GetComponent<VehicleController>(); _rb = GetComponent<Rigidbody>(); if (_v != null) _v.Hit += OnHit; }
        void OnDestroy() { if (_v != null) _v.Hit -= OnHit; if (_cracked != null) Destroy(_cracked); }

        void OnHit(Vector3 at, Vector3 way, float percent)
        {
            if (way.y > 0.75f) return;                                                                                  // it came down hard on the road: that is the springs' business
            Dent(at, way, percent);
        }

        /// <summary>Presses the sheet in at a point, the way the blow went.</summary>
        public void Dent(Vector3 at, Vector3 way, float percent)
        {
            if (way.sqrMagnitude < 1e-4f || percent <= 0.4f) return; way.Normalize(); float depth = Mathf.Clamp(0.03f + percent * 0.0045f, 0.03f, 0.22f) * _size;
            at = new Vector3(Mathf.Clamp(at.x, _lo.x, _hi.x), Mathf.Clamp(at.y, _lo.y + 0.25f, _hi.y), Mathf.Clamp(at.z, _lo.z, _hi.z));
            if (Mathf.Abs(way.z) > 0.6f) at.z = way.z < 0f ? _hi.z : _lo.z; else if (Mathf.Abs(way.x) > 0.6f) at.x = way.x < 0f ? _hi.x : _lo.x;      // the collision box is simpler than the body: the mark belongs on the skin
            int near = -1, least = 0; float best = float.MaxValue;
            for (int i = 0; i < _dents.Count; i++) { float d = Vector3.Distance(_dents[i].at, at); if (d < best && Vector3.Dot(_dents[i].push, way) > 0.5f) { best = d; near = i; } if (_dents[i].push.w < _dents[least].push.w) least = i; }
            if (near >= 0 && best < 0.45f * _size) { var o = _dents[near]; depth = Mathf.Min(0.24f * _size, Mathf.Sqrt(o.push.w * o.push.w + depth * depth)); at = Vector3.Lerp(o.at, at, 0.35f); _dents[near] = Make(at, way, depth); }
            else if (_dents.Count < Most) _dents.Add(Make(at, way, depth)); else if (_dents[least].push.w < depth) _dents[least] = Make(at, way, depth);
            Show(); Crack(at, percent);
        }
        (Vector4, Vector4) Make(Vector3 at, Vector3 way, float depth) => (new Vector4(at.x, at.y, at.z, Mathf.Clamp(0.42f * _size + depth * 2.6f, 0.45f, 1.5f)), new Vector4(way.x, way.y, way.z, depth));

        public void Mend() { if (_dents.Count == 0) return; _dents.Clear(); _cracks[0] = _cracks[1] = Vector4.zero; Show(); ShowGlass(); }

        void Show()
        {
            if (_sheet == null) return; ShowLamps();
            foreach (var m in _sheet) { if (m == null) continue; m.SetFloat(Count, _dents.Count); for (int i = 0; i < _dents.Count; i++) { m.SetVector(At[i], _dents[i].at); m.SetVector(Push[i], _dents[i].push); } }
        }

        void LateUpdate()
        {
            if (_v == null) return; float d = _v.damagePct;
            if (_was < 0f && d > 20f && _dents.Count == 0)
            {   // it was damaged before this drive: the same marks every time for the same damage
                float side = _v.definition != null && (_v.definition.id.Length & 1) == 0 ? 1f : -1f; Dent(new Vector3(side * _hi.x * 0.55f, _lo.y + (_hi.y - _lo.y) * 0.42f, _hi.z), Vector3.back, d * 0.6f); if (d > 45f) Dent(new Vector3(-side * _hi.x, _lo.y + (_hi.y - _lo.y) * 0.4f, _lo.z * 0.35f), Vector3.right * side, d * 0.35f);
            }
            if (_was >= 0f && d < _was - 0.5f && d < 20f) Mend();                                                        // repaired in a garage; help on the road mends the engine, not the sheet
            _was = d; Smoke(EngineHealth.Smoke(d));
        }

        void Smoke(float want)
        {
            _shown = Mathf.MoveTowards(_shown, want, Time.deltaTime * 0.35f); if (_shown < 0.01f) { if (_smoke != null && _smoke.enabled) _smoke.enabled = false; return; }
            if (_smoke == null)
            {
                if (!_looked) { _looked = true; _smokeMaterial = Resources.Load<Material>("VehicleLook/ARO_VehicleSmoke"); if (_smokeMaterial == null || !_smokeMaterial.shader.isSupported) { Debug.LogWarning("[Vehicles] smoke cannot be drawn here"); _smokeMaterial = null; } }
                if (_smokeMaterial == null) return;
                var g = new GameObject("EngineSmoke"); g.transform.SetParent(transform, false); g.transform.localPosition = _vent; g.AddComponent<MeshFilter>().sharedMesh = PuffMesh(); _smoke = g.AddComponent<MeshRenderer>(); _smoke.sharedMaterial = _smokeMaterial;
                _smoke.shadowCastingMode = ShadowCastingMode.Off; _smoke.receiveShadows = false; _smoke.lightProbeUsage = LightProbeUsage.Off; _smoke.reflectionProbeUsage = ReflectionProbeUsage.Off; _mpb = new MaterialPropertyBlock();
            }
            _smoke.enabled = true; var v = _rb != null && !_rb.isKinematic ? _rb.linearVelocity : Vector3.zero;
            _mpb.SetFloat(Amount, _shown); _mpb.SetVector(Drift, Vector3.ClampMagnitude(-v, 14f) + new Vector3(0.35f, 0f, 0.2f)); _mpb.SetFloat(LightId, Mathf.Clamp01(VehicleSky.Light * 1.3f)); _smoke.SetPropertyBlock(_mpb);
        }

        static Mesh PuffMesh()
        {
            if (_puffs != null) return _puffs; var p = new List<Vector3>(); var u = new List<Vector4>(); var t = new List<int>(); uint r = 7;
            float Next() { r = r * 1103515245u + 12345u; return ((r >> 16) & 0x7fff) / 32768f; }
            for (int i = 0; i < Puffs; i++)
            {
                var c = new Vector3((Next() - 0.5f) * 0.9f, 0f, (Next() - 0.5f) * 0.35f); float own = Next(); int n = p.Count;
                for (int k = 0; k < 4; k++) { p.Add(c); u.Add(new Vector4(k == 0 || k == 3 ? -1f : 1f, k < 2 ? -1f : 1f, (i + 0.5f * own) / Puffs, own)); } t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            _puffs = new Mesh { name = "EngineSmoke" }; _puffs.SetVertices(p); _puffs.SetUVs(0, u); _puffs.SetTriangles(t, 0, false); _puffs.bounds = new Bounds(new Vector3(0f, 1.5f, 0f), new Vector3(60f, 8f, 60f)); _puffs.UploadMeshData(true); return _puffs;
        }
    }
}
