using ARO.NetCore;
using ARO.Vehicles;
using ARO.World;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Test pages only (?smoke=drive&amp;people=1&amp;peoplecam=1): parks the camera in front of the people so the review pictures show them (the chase camera looks at the truck and rarely
    /// frames anyone). Once people are drawn it picks, among the 20 nearest, a standing person with the most others within 6 m, stops the follow camera, and takes two views: a close one
    /// (4.5 m in front of that person at eye height) and a group one (11 m away, a little higher). Each view is logged as "[PeopleCam] shot N ..." for the browser check to photograph.
    /// With the player's vehicle known it first puts all ten of the street's people on the walkway ahead of it, five by five, and takes them from the front, then from behind.
    /// Four more shots follow: other people nearby, one after another, from the side and from behind, the camera going along with those who walk (so the pictures show the walk and the back of the clothes).
    /// It changes nothing else: the truck, the crowd and the world run as usual.
    /// </summary>
    public class PeopleCam : MonoBehaviour
    {
        public CrowdRenderer crowd; public DrivingSession drive;
        float _seen = -1f, _next; int _shot; Vector3 _subject, _front, _centre; readonly System.Collections.Generic.List<Vector3> _done = new System.Collections.Generic.List<Vector3>();
        const int Shots = 6;

        void LateUpdate()
        {
            if (crowd == null || crowd.Shown.Count == 0) return;
            if (_seen < 0f) { _seen = Time.unscaledTime; _next = _seen + 4f; return; }                  // let the chunks and the crowd settle first
            if (Time.unscaledTime < _next || _shot >= Shots) { if (_shot > 0) Hold(); return; }
            if (_shot < 4 && Group()) return; if (_shot == 0) Pick(); else if (_shot >= 2 && !PickOther()) return;
            if (_posing) { _posing = false; crowd.Extra.Clear(); } _shot++; _next = Time.unscaledTime + 5f; Hold();
            Debug.Log($"[PeopleCam] shot {_shot} {(_shot == 1 ? "close" : _shot == 2 ? "group" : "along")}: subject at ({_subject.x:F1}, {_subject.z:F1}), {crowd.Shown.Count} people drawn, people={(crowd.Real ? "real" : "code-built")}");
        }

        Vector3 _stand, _look, _side; bool _posed;
        /// <summary>The ten people of the streets on the walkway ahead of the vehicle, looking at the camera: the first five, the other five, all from behind, then one from close by.</summary>
        bool Group()
        {
            var v = drive != null ? drive.Vehicle : null; if (v == null || !crowd.Real) return false; if (drive.Holding) return true; var cam = Camera.main; if (cam == null) return false;
            if (!_posed)
            {
                _posed = true; _look = v.transform.forward; _look.y = 0f; _look.Normalize(); _side = Vector3.Cross(Vector3.up, _look); _stand = v.transform.position + _side * 2.75f + _look * 13f; var follow = FindFirstObjectByType<FollowCamera>(); if (follow != null) follow.enabled = false;
                for (int i = 0; i < 10; i++) { int row = i / 5, k = i % 5; var p = _stand + _look * (row * 9f + (k - 2) * 1.15f) + _side * (k % 2 == 0 ? 0.42f : -0.42f); float turn = (i * 37 % 61) - 30f; crowd.Extra.Add(new CrowdAgent { Design = i, Colourway = i % 3, Skin = i % 3, Rank = 0.05f * i, Offset = 0.7f * i, Source = "test", Spot = new V3(p.x, crowd.streamer.route != null ? crowd.streamer.route.GroundY(p.x, p.z, p.y) : p.y, p.z), Yaw = Quaternion.LookRotation(-_look).eulerAngles.y + turn }); }
                _next = Time.unscaledTime + 3f; return true;
            }
            _shot++; _next = Time.unscaledTime + 5f; var at = _stand + _look * (_shot == 2 ? 9f : 0f); at.y = crowd.streamer.route != null ? crowd.streamer.route.GroundY(at.x, at.z, at.y) : at.y; _subject = at; if (_shot < 3) _done.Add(at);
            cam.transform.position = _shot < 3 ? at - _look * 4.3f - _side * 3.1f + Vector3.up * 1.6f : _shot == 3 ? at + _look * 15f - _side * 2.4f + Vector3.up * 1.9f : at - _look * 4.6f - _side * 1.5f + Vector3.up * 1.6f; cam.transform.LookAt(at + (_shot == 3 ? _look * 6f : _shot == 4 ? -_look * 2.3f + _side * 0.3f : Vector3.zero) + Vector3.up * (_shot == 4 ? 1.35f : 0.9f)); _hold = (cam.transform.position, cam.transform.rotation); _posing = true;
            Debug.Log($"[PeopleCam] shot {_shot} {(_shot < 3 ? "five of the ten" : _shot == 3 ? "all from behind" : "a face")}: people=real"); return true;
        }
        (Vector3 at, Quaternion rot) _hold; bool _posing;

        void Pick()
        {
            int best = 0, bestN = -1, n = Mathf.Min(20, crowd.Shown.Count);
            for (int i = 0; i < n; i++)
            {
                var (p, _, standing) = crowd.Shown[i]; int k = 0;
                for (int j = 0; j < crowd.Shown.Count; j++) if (j != i && (crowd.Shown[j].pos - p).sqrMagnitude < 36f) k++;
                int score = k * 2 + (standing ? 1 : 0);
                if (score > bestN) { bestN = score; best = i; }
            }
            var s = crowd.Shown[best]; _subject = s.pos; _done.Add(_subject); float r = s.yaw * Mathf.Deg2Rad; _front = new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
            _centre = Vector3.zero; int c = 0;
            foreach (var o in crowd.Shown) if ((o.pos - _subject).sqrMagnitude < 36f) { _centre += o.pos; c++; }
            _centre /= Mathf.Max(1, c);
            var follow = FindFirstObjectByType<FollowCamera>(); if (follow != null) follow.enabled = false;
        }

        /// <summary>The nearest person not yet shown (walkers first).</summary>
        bool PickOther()
        {
            int best = -1; float bd = 1e9f;
            for (int i = 0; i < crowd.Shown.Count; i++)
            {
                var o = crowd.Shown[i]; bool seen = false; foreach (var d in _done) seen |= (d - o.pos).sqrMagnitude < 9f; if (seen) continue;
                float q = (o.pos - _done[0]).magnitude + (o.standing ? 25f : 0f); if (q < bd) { bd = q; best = i; }
            }
            if (best < 0) return false; _subject = crowd.Shown[best].pos; _done.Add(_subject); return true;
        }

        void Hold()
        {
            var cam = Camera.main; if (cam == null) return; if (_posing) { cam.transform.SetPositionAndRotation(_hold.at, _hold.rot); return; }
            if (_shot > 2)
            {   // go along with the person: the one drawn nearest to where they just were
                float bd = 4f; foreach (var o in crowd.Shown) { float q = (o.pos - _subject).sqrMagnitude; if (q < bd) { bd = q; _subject = o.pos; float r = o.yaw * Mathf.Deg2Rad; _front = new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)); } }
                _done[_done.Count - 1] = _subject; float turn = new[] { 40f, 90f, 150f, -30f }[(_shot - 3) % 4]; var side = Quaternion.Euler(0f, turn, 0f) * _front;
                cam.transform.position = _subject + side * 3.4f + Vector3.up * 1.35f; cam.transform.LookAt(_subject + Vector3.up * 0.95f); return;
            }
            if (_shot <= 1) { cam.transform.position = _subject + _front * 4.5f + Vector3.up * 1.55f; cam.transform.LookAt(_subject + Vector3.up * 1.2f); }
            else { cam.transform.position = _centre + _front * 11f + Vector3.up * 3.2f; cam.transform.LookAt(_centre + Vector3.up * 1.0f); }
        }
    }
}
