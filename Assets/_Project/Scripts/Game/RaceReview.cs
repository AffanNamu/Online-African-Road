using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>
    /// Test pages only (?smoke=drive&amp;race=street): stops the race at the moments worth a picture (the grid, the lights, the start, on the way, from the driver's seat, the finish, the result), tells the page
    /// which one stands ("[Race] shot grid") and goes on when the page presses N. Between the pictures the world is not drawn, so that a page without a graphics card gets through a race. The live game never adds this.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class RaceReview : MonoBehaviour
    {
        /// <summary>A picture is being taken: the clock stands still.</summary>
        public static bool Busy { get; private set; }
        static readonly string[] Names = { "grid", "lights", "go", "mid", "cockpit", "finish", "result" };
        RaceSession _race; DrivingSession _drive; RaceHud _hud; Hud _main; int _i, _mask; float _since; bool _cockpit; Camera _cam;

        public void Init(RaceSession race, DrivingSession drive, RaceHud hud, Hud main) { _race = race; _drive = drive; _hud = hud; _main = main; _cam = Camera.main; _mask = _cam.cullingMask; Busy = false; }

        bool Due(string n)
        {
            var sim = _race.Sim; if (sim == null || _race.State == RaceSession.Phase.Loading || _race.Waiting) return false; var me = sim.Player;
            switch (n)
            {
                case "grid": return true;
                case "lights": return sim.Clock > -0.55f;
                case "go": return sim.Clock > 2.2f;
                case "mid": return sim.Clock > 13f;
                case "cockpit": return sim.Clock > 19f;
                case "finish": return me.Finished || me.S > sim.Track.FinishS - 7f;
                default: return _race.State == RaceSession.Phase.Over && _race.Result != null && me.V < 25f;
            }
        }

        void Update()
        {
            if (_race == null || _cam == null || _race.Sim == null) return;
            if (Busy)
            {
                Time.timeScale = 0f; if (!UnityEngine.Input.GetKeyDown(KeyCode.N) && Time.unscaledTime - _since < 90f) return;
                Debug.Log("[Race] shot " + Names[_i] + " done"); Busy = false; _i++; Time.timeScale = 1f; if (_i == 6) _drive.Cam.Select(CameraView.RearChase); if (_i < Names.Length) _cam.cullingMask = 0; else { _race.enabled = false; enabled = false; Debug.Log("[Race] review over"); } return;
            }
            if (_i >= Names.Length) return; if (_i > 0) _cam.cullingMask = 0;
            if (!_cockpit && _i == 4 && _race.Sim.Clock > 16f) { _cockpit = true; _drive.Cam.Select(CameraView.Cockpit); }
            if (!Due(Names[_i])) return;
            Busy = true; _since = Time.unscaledTime; Time.timeScale = 0f; _cam.cullingMask = _mask; string n = Names[_i]; bool screen = n != "grid" && n != "finish"; _main.SetVisible(screen && n != "result"); _hud.Hide(!screen); if (screen) _hud.Refresh(); if (n == "result") _hud.ShowResult(_race.Result);
            Debug.Log("[Race] shot " + n + " at " + _race.Sim.Clock.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
        }

        void LateUpdate()
        {
            if (!Busy || _race.Sim == null) return; var sim = _race.Sim; string n = Names[_i]; var road = _race.Corridor; Vector3 at, look; float fov = 46f;
            Vector3 P(float s, float lat, float up) { road.Spline.FrameAt(s, out var p, out _, out var r); return new Vector3(p.X + r.X * lat, road.SurfaceY(s, lat) + up, p.Z + r.Z * lat); }
            if (n == "grid") { at = P(sim.Track.StartS + 5.4f, -6.2f, 1.75f); look = P(sim.Track.StartS - 7f, 2.6f, 1.15f); fov = 62f; }
            else if (n == "go") { float s = 0f; foreach (var x in sim.Racers) s = Mathf.Max(s, x.S); at = P(s + 11f, -9.6f, 1.15f); look = P(s - 9f, 0.6f, 0.9f); fov = 50f; }
            else if (n == "finish") { at = P(sim.Track.FinishS - 24f, 7.4f, 1.5f); look = P(sim.Track.FinishS + 6f, -0.6f, 3.4f); fov = 60f; }
            else return;
            _cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at)); _cam.fieldOfView = fov; _cam.nearClipPlane = 0.1f;
        }
    }
}
