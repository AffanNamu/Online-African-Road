using System.Collections.Generic;
using ARO.NetCore;
using Unity.Profiling;
using UnityEngine;

namespace ARO.World
{
    /// <summary>
    /// Measures what the world actually costs and logs it as [Perf] lines (browser console / CI). Triangles and draw-call estimates come from the
    /// renderers the camera really saw; texture and heap memory from the engine. Frame time is only judged against the budget when the player asks
    /// for it (?judge=1), because CI renders in software at a few frames per second and that number says nothing about a real GPU.
    /// </summary>
    public sealed class PerfProbe : MonoBehaviour
    {
        public ChunkStreamer streamer; public QualityTier tier = QualityTiers.Medium;
        public float intervalSeconds = 4f; public bool alwaysLog;
        public PerfSample Last { get; private set; }
        float _next = 6f, _frameMs; int _frames; ProfilerRecorder _draws, _tris, _setPass;
        readonly Dictionary<Mesh, int> _triCache = new Dictionary<Mesh, int>();

        void OnEnable()
        {
            try { _draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"); _tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"); _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"); }
            catch (System.Exception) { /* counters not available on this platform */ }
        }
        void OnDisable() { if (_draws.Valid) _draws.Dispose(); if (_tris.Valid) _tris.Dispose(); if (_setPass.Valid) _setPass.Dispose(); }

        void Update()
        {
            _frameMs += Time.unscaledDeltaTime * 1000f; _frames++;
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + intervalSeconds;
            if (!alwaysLog && !ARO.World.PerfProbeSettings.Enabled) return;
            Sample();
        }

        int TrisOf(Mesh m)
        {
            if (m == null) return 0;
            if (_triCache.TryGetValue(m, out int t)) return t;
            long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i);
            return _triCache[m] = (int)(n / 3);
        }

        readonly Dictionary<string, int> _who = new Dictionary<string, int>(); int _told;
        /// <summary>What a renderer belongs to, for the breakdown of an overrun: a part of a chunk by its own name (Roads, Terrain, Props), anything else by its top object. Numbers are left out, so equal things add up.</summary>
        static string Owner(Transform t)
        {
            string own = t.name; while (t.parent != null && !t.parent.name.StartsWith("Chunk_")) t = t.parent; string top = t.parent != null ? own : t.name + (own == t.name ? "" : "/" + own); return System.Text.RegularExpressions.Regex.Replace(top, @"[\s_\-]*\(?\d+\)?", "");
        }

        public PerfSample Sample()
        {
            long tris = 0; int draws = 0, visible = 0; _who.Clear();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || !r.isVisible) continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                visible++; tris += TrisOf(mf.sharedMesh); int d = Mathf.Min(r.sharedMaterials.Length, mf.sharedMesh.subMeshCount); draws += d;
                string who = Owner(r.transform); _who.TryGetValue(who, out int had); _who[who] = had + d;
            }
            // RB-15: the instanced buildings have no renderer of their own; their draws and triangles are counted from the instancer, so the budget gate still sees them
            draws += PropInstancer.LastDrawCalls; tris += PropInstancer.LastTriangles;
            long texBytes = 0; int texCount = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture>()) { texBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t); texCount++; }
            var s = new PerfSample
            {
                Triangles = tris, DrawCalls = draws, ActiveRenderers = visible, LoadedChunks = streamer != null ? streamer.LoadedChunkCount : 0,
                TextureMb = texBytes / 1048576f, HeapMb = System.GC.GetTotalMemory(false) / 1048576f, FrameMs = _frames > 0 ? _frameMs / _frames : 0f
            };
            _frameMs = 0f; _frames = 0; Last = s;
            string rec = (_draws.Valid && _draws.LastValue > 0 ? $"engineDraws={_draws.LastValue} engineTris={_tris.LastValue} setPass={_setPass.LastValue}" : "engineCounters=unavailable") + $" instancedBuildings={PropInstancer.LastInstances} instancedDraws={PropInstancer.LastDrawCalls}";
            string world = streamer != null ? $" terrainTris={streamer.TerrainTriangles} roadTris={streamer.RoadTriangles} propTris={streamer.PropTriangles} props={streamer.PropCount} pending={streamer.PendingWork} buildMs={streamer.Stats.BuildMsTotal:0} worstStageMs={streamer.Stats.WorstStageMs:0}" : "";
            Debug.Log($"[Perf] tier={tier.Name} visibleTris={s.Triangles} drawEstimate={s.DrawCalls} visibleRenderers={s.ActiveRenderers} chunks={s.LoadedChunks} textures={texCount} textureMB={s.TextureMb:0.0} heapMB={s.HeapMb:0.0} avgFrameMs={s.FrameMs:0.0} {rec}{world}");
            var judged = s; if (!PerfProbeSettings.JudgeFrameTime) judged.FrameMs = 0f;
            var over = PerfCheck.Evaluate(judged, PerfBudget.For(tier)); if (over.Count > 0 && ++_told <= 6) { var l = new List<KeyValuePair<string, int>>(_who); l.Sort((a, b) => b.Value.CompareTo(a.Value)); var sb = new System.Text.StringBuilder("[Perf] draws by owner: instanced buildings " + PropInstancer.LastDrawCalls); for (int i = 0; i < l.Count && i < 14; i++) sb.Append(", " + l[i].Key + " " + l[i].Value); Debug.Log(sb.ToString()); }
            foreach (var v in over) Debug.LogWarning("[Perf] BUDGET EXCEEDED: " + v + " (budget " + PerfBudget.For(tier).Name + ")");
            return s;
        }
    }

    public static class PerfProbeSettings
    {
        public static bool Enabled => Url("perf=1") || Url("smoke=");
        public static bool JudgeFrameTime => Url("judge=1");
        static bool Url(string s) { var u = Application.absoluteURL; return u != null && u.Contains(s); }
    }
}
