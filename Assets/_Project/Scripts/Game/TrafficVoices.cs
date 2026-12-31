using System.Collections.Generic;
using ARO.NetCore;
using ARO.Vehicles;
using ARO.World;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// What the player hears and sees of the computer drivers' moods (DrivingStyle, NetTrafficSim.Reactions): the horn of the vehicle, a driver's hand out of the window, a few friendly words above the
    /// roof. The horns are made here from their notes, once each, as ordinary clips (the browser plays those; it does not run a sound that is computed while it plays). At most five horns and three
    /// lines at a time, and only near the player. The Traffic Horns slider in Settings sets how loud.
    /// </summary>
    public sealed class TrafficVoices : MonoBehaviour
    {
        const int Horns = 5, Lines = 3; const float Heard = 90f, Read = 55f, Shown = 2.4f;
        sealed class Line { public RectTransform Rect; public CanvasGroup Group; public Text Text; public Transform At; public float Height, Until; }
        readonly AudioSource[] _horns = new AudioSource[Horns]; readonly Transform[] _from = new Transform[Horns]; readonly Line[] _lines = new Line[Lines];
        readonly List<(TrafficModelFactory.Body body, float until)> _hands = new List<(TrafficModelFactory.Body, float)>(); static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        TrafficManager _traffic; Canvas _canvas; float _next; int _count;

        public void Init(TrafficManager traffic)
        {
            _traffic = traffic; traffic.Reacted += React; traffic.Gone += Gone;
            for (int i = 0; i < Horns; i++)
            {
                var g = new GameObject("Horn"); g.transform.SetParent(transform, false); var a = _horns[i] = g.AddComponent<AudioSource>();
                a.playOnAwake = false; a.spatialBlend = 1f; a.dopplerLevel = 0.6f; a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = 7f; a.maxDistance = Heard;
            }
            var c = new GameObject("TrafficWords", typeof(Canvas), typeof(CanvasScaler)); c.transform.SetParent(transform, false); _canvas = c.GetComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = -5;      // under the HUD
            var sc = c.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1280f, 720f); sc.matchWidthOrHeight = 1f;
            for (int i = 0; i < Lines; i++)
            {
                var box = Ui.Rounded(c.transform, "Words", new Color(0.98f, 0.98f, 0.96f, 0.94f), 0f, 0f, 200f, 34f, 12f); var r = box.rectTransform; r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = new Vector2(0.5f, 0f);
                var t = Ui.Label(box.transform, "", "Bold", 16, new Color(0.10f, 0.12f, 0.15f, 1f), 0f, 0f, 200f, 34f, TextAnchor.MiddleCenter); var tr = t.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
                _lines[i] = new Line { Rect = r, Group = box.gameObject.AddComponent<CanvasGroup>(), Text = t }; box.gameObject.SetActive(false);
            }
        }

        void OnDestroy() { if (_traffic != null) { _traffic.Reacted -= React; _traffic.Gone -= Gone; } }

        void React(Reaction r, Transform at, TrafficModelFactory.Body body)
        {
            var cam = Camera.main; if (cam == null || at == null) return; float d = Vector3.Distance(cam.transform.position, at.position); string model = body != null ? body.Model.Id : "";
            switch (r.Kind)
            {
                case ReactionKind.Horn: if (d < Heard && Time.time >= _next) { _next = Time.time + 0.18f; Blow(at, model); } break;
                case ReactionKind.Hand: if (body != null && d < 70f) { _hands.RemoveAll(h => h.body == body); _hands.Add((body, Time.time + 1.7f)); body.Wave(true); } break;
                default: if (d < Read && !string.IsNullOrEmpty(r.Line)) Say(at, body != null ? body.Model.Size.y : 1.8f, r.Line); break;
            }
        }

        void Blow(Transform at, string model)
        {
            int best = 0; for (int i = 0; i < Horns; i++) { if (!_horns[i].isPlaying) { best = i; break; } if ((_horns[i].transform.position - transform.position).sqrMagnitude > (_horns[best].transform.position - transform.position).sqrMagnitude) best = i; }
            var a = _horns[best]; _from[best] = at; a.transform.position = at.position + Vector3.up; a.clip = Clip(model, _count++ % 3); a.volume = 0.55f * ARO.Core.RuntimeSettings.TrafficVolume; a.pitch = Random.Range(0.96f, 1.05f); a.Play();
        }

        void Say(Transform at, float height, string words)
        {
            Line l = null; foreach (var x in _lines) if (x.At == at) l = x; if (l == null) foreach (var x in _lines) if (x.At == null) { l = x; break; } if (l == null) return;
            l.At = at; l.Height = height; l.Until = Time.time + Shown; l.Text.text = words; l.Rect.sizeDelta = new Vector2(Mathf.Clamp(l.Text.preferredWidth + 26f, 60f, 420f), 34f); l.Rect.gameObject.SetActive(true); Place(l);
        }

        /// <summary>Somebody beside the road says a few words (the street sellers).</summary>
        public void SayAt(Vector3 p, string words)
        {
            var cam = Camera.main; if (cam == null || Vector3.Distance(cam.transform.position, p) > Read * 0.6f) return; for (int i = 0; i < Lines; i++) if (_lines[i].At == null) { if (_spots[i] == null) { _spots[i] = new GameObject("Spot").transform; _spots[i].SetParent(transform, false); } _spots[i].position = p; Say(_spots[i], 1.95f, words); return; }
        }
        readonly Transform[] _spots = new Transform[Lines];

        void Gone(Transform at) { foreach (var l in _lines) if (l != null && l.At == at) { l.At = null; l.Rect.gameObject.SetActive(false); } for (int i = 0; i < Horns; i++) if (_from[i] == at) _from[i] = null; for (int i = _hands.Count - 1; i >= 0; i--) if (_hands[i].body.Go.transform == at) { _hands[i].body.Wave(false); _hands.RemoveAt(i); } }

        void Place(Line l)
        {
            var cam = Camera.main; if (cam == null) return; var p = cam.WorldToScreenPoint(l.At.position + Vector3.up * (l.Height + 0.35f)); bool seen = p.z > 1f && p.x > 0f && p.x < Screen.width && p.y > 0f && p.y < Screen.height;
            float left = l.Until - Time.time, k = Mathf.Clamp01((Shown - left) * 8f); l.Group.alpha = seen ? Mathf.Clamp01(left * 3f) : 0f; l.Rect.anchoredPosition = new Vector2(p.x, p.y) / Mathf.Max(0.01f, _canvas.scaleFactor);
            float s = Mathf.Lerp(1.05f, 0.7f, Mathf.InverseLerp(8f, Read, p.z)) * Mathf.Lerp(0.6f, 1f, k); l.Rect.localScale = new Vector3(s, s, 1f);
        }

        void LateUpdate()
        {
            for (int i = 0; i < Horns; i++) if (_from[i] != null && _horns[i] != null && _horns[i].isPlaying) _horns[i].transform.position = _from[i].position + Vector3.up;
            foreach (var l in _lines) if (l != null && l.At != null) { if (Time.time > l.Until) { l.At = null; l.Rect.gameObject.SetActive(false); } else Place(l); }
            for (int i = _hands.Count - 1; i >= 0; i--) if (Time.time > _hands[i].until) { _hands[i].body.Wave(false); _hands.RemoveAt(i); }
        }

        // ------------------------------------------------------------------ the horns

        static AudioClip Clip(string model, int turn)
        {
            string kind = model == "okada_01" || model == "ebike_01" ? "bike" : model == "keke_01" ? "keke" : model == "van_danfo_01" ? "danfo" : model.StartsWith("truck") || model.StartsWith("bus") ? "truck" : "car", key = kind + turn;
            if (Clips.TryGetValue(key, out var c) && c != null) return c;
            HornTones.Horn(kind, turn, out var data); c = AudioClip.Create("horn_" + key, data.Length, 1, HornTones.Rate, false); c.SetData(data, 0); Clips[key] = c; return c;
        }
    }
}
