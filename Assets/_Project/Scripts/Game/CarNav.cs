using System.Collections.Generic;
using ARO.Multiplayer;
using ARO.NetCore;
using ARO.World;
using UnityEngine;

namespace ARO.Game
{
    public enum NavFor { None, Job, Bus, Race, Player }

    /// <summary>Somebody else on the map: a friend, another player, a car in the same race.</summary>
    public struct MapDot { public float X, Z, Heading; public string Name; public Color Tint; public bool Racer; }

    /// <summary>
    /// Where the player is going and how to get there, for every part of the game (docs/CAR_SCREEN.md): the job's pick-up and delivery, the next stop of a bus route, the finish of a race, or a place the player chose on the map. It asks
    /// the parts of the game where they want the player to be, works the way out (NetCore.Navigator), follows the drive along it and works out a new one when the driver leaves it. It changes nothing in them.
    /// </summary>
    public sealed class CarNav : MonoBehaviour
    {
        DrivingSession _drive; Hud _hud; RouteDefinition _route; Navigator _nav; float _nextLook, _nextPlan, _since; bool _said; NetworkVehicle _after; Vector2 _own; string _ownName; bool _hasOwn; float _tx, _tz;
        public CityMap Map { get; private set; } public readonly NavGuide Guide = new NavGuide(); public NavPlan Plan => Guide.Plan;
        /// <summary>Counts up with every new way, so that the painter knows when to take it.</summary>
        public int Version { get; private set; }
        public NavFor For { get; private set; } public string Goal { get; private set; } = ""; public bool Going => For != NavFor.None; public bool NoWay { get; private set; }
        public NavNames Names => _nav != null ? _nav.Names : null; public bool MapDone { get; private set; }

        public static CarNav Create(DrivingSession drive, Hud hud, RouteDefinition route)
        {
            if (route == null || route.Model == null) return null; var n = new GameObject("CarNav").AddComponent<CarNav>(); n._drive = drive; n._hud = hud; n._route = route; float t = Time.realtimeSinceStartup; n._nav = new Navigator(route.Model); n.Map = new CityMap(route.Model, n._nav.Names);
            Debug.Log($"[CarNav] {route.Model.Spec.routeId}: {n.Map.Strips.Count} roads, {n._nav.Net.Lanes.Count} lanes in {(Time.realtimeSinceStartup - t) * 1000f:0} ms"); return n;
        }

        /// <summary>The player picks a place. In a job, on a bus route and in a race the game's own destination stays.</summary>
        public void GoTo(float x, float z, string name) { _own = new Vector2(x, z); _ownName = string.IsNullOrEmpty(name) ? RoadAt(x, z, "the place you marked") : name; _hasOwn = true; _after = null; _nextLook = 0f; Debug.Log($"[CarNav] the player goes to {_ownName}"); }
        /// <summary>Drives after another player: the goal goes with their car.</summary>
        public void Meet(NetworkVehicle who) { if (who == null) return; var p = who.transform.position; GoTo(p.x, p.z, who.PlayerNameText.Replace('<', ' ')); _after = who; }
        public void Stop() { _hasOwn = false; _after = null; _nextLook = 0f; }
        /// <summary>The goal is another player, who has an arrow and a name on the map already.</summary>
        public bool Meeting => _after != null && For == NavFor.Player; public bool CanChoose => For == NavFor.None || For == NavFor.Player;

        /// <summary>The road at a point as a driver would call it.</summary>
        public string RoadAt(float x, float z, string otherwise = "") { if (_nav == null || !_nav.Snap(x, z, float.NaN, out var c, out float s, out float d) || d > 80f) return otherwise; var n = _nav.Names.Of(c, s); return n.Length > 0 ? n : otherwise; }

        /// <summary>The buildings and places come rule by rule, for a few milliseconds of every frame (more on a page that runs slowly, so that it is done in seconds there too).</summary>
        void Finish()
        {
            float until = Time.realtimeSinceStartup + Mathf.Clamp(Time.unscaledDeltaTime * 0.12f, 0.003f, 0.25f); do { if (!Map.Step(PropLibrary.Def, 1)) continue; MapDone = true; Debug.Log($"[CarNav] map complete: {Map.Blocks.Count} buildings, {Map.Places.Count} places"); return; } while (Time.realtimeSinceStartup < until);
        }

        void Update()
        {
            if (_nav == null) return; if (!MapDone) Finish();
            var v = _drive.Vehicle; if (v == null) { For = NavFor.None; return; } var p = v.transform.position; float dt = Mathf.Min(Time.deltaTime, 0.25f);
            if (Going && Plan != null) Guide.Update(p.x, p.z, dt, v.SpeedKmh);
            if (Time.unscaledTime >= _nextLook) { _nextLook = Time.unscaledTime + 0.25f; Look(); }
            if (For == NavFor.Player && Guide.Arrived) { if (!_said) { _said = true; _since = Time.time; _drive.Say(_after != null ? "You have met " + Goal : "You have arrived: " + Goal, 5f, Severity.Success); } else if (Time.time - _since > 5f) Stop(); }
            if (Going && Time.unscaledTime >= _nextPlan && (Plan == null || Guide.Lost)) Work(p, v.transform.forward);
        }

        /// <summary>Asks every part of the game, the most binding first.</summary>
        void Look()
        {
            NavFor f = NavFor.None; Vector2 at = default; string name = ""; var race = RaceSession.Now;
            if (race != null && race.Map != null) { f = NavFor.Race; at = new Vector2(race.Map.Finish.X, race.Map.Finish.Y); name = "Finish line"; }
            else if (_hud.Bus != null && _hud.Bus.Active) { f = NavFor.Bus; var s = _hud.Bus.NextStopPosition; at = new Vector2(s.x, s.z); name = _hud.Bus.NextStop.location.name; }
            else if (_drive.Job != null) { f = NavFor.Job; var l = _drive.Phase == JobPhase.ToDestination ? _drive.Job.destination : _drive.Job.origin; at = new Vector2((float)l.world_x, (float)l.world_z); name = l.name; }
            else if (_hasOwn) { if (_after != null) { var q = _after.transform.position; if (new Vector2(q.x - _own.x, q.z - _own.y).sqrMagnitude > 3600f) _own = new Vector2(q.x, q.z); } f = NavFor.Player; at = _own; name = _ownName; }
            if (f == NavFor.None) { if (For != NavFor.None) { For = f; Goal = ""; NoWay = false; Guide.Follow(null); Version++; } return; }
            Goal = name; if (f == For && Mathf.Abs(at.x - _tx) + Mathf.Abs(at.y - _tz) < 1f) return;
            For = f; _tx = at.x; _tz = at.y; _said = false; NoWay = false; Guide.Follow(null); Version++; _nextPlan = 0f;
        }

        void Work(Vector3 p, Vector3 fwd)
        {
            _nextPlan = Time.unscaledTime + 1.5f; float t = Time.realtimeSinceStartup; var plan = _nav.Plan(p.x, p.z, p.y, fwd.x, fwd.z, _tx, _tz); NoWay = plan == null; if (plan == null) { _nextPlan = Time.unscaledTime + 8f; Debug.LogWarning("[CarNav] no way to " + Goal); return; }
            Guide.Follow(plan); Guide.Update(p.x, p.z, 0f, 0f); Version++; Debug.Log($"[CarNav] way to {Goal} ({For}): {plan.Length:0} m, {plan.Seconds:0} s, {plan.Steps.Length} steps, worked out in {(Time.realtimeSinceStartup - t) * 1000f:0.0} ms");
        }

        static readonly List<MapDot> _dots = new List<MapDot>(); static int _dotsAt = -1; static readonly Color Friend = new Color(0.36f, 0.82f, 0.95f);
        /// <summary>The others: the cars of a race, and every real player who drives in the same world (a room of friends, a convoy, the street).</summary>
        public List<MapDot> Others()
        {
            if (_dotsAt == Time.frameCount) return _dots; _dotsAt = Time.frameCount; _dots.Clear(); var race = RaceSession.Now; if (race != null && race.Map != null) { foreach (var r in race.Map.Racers) if (!r.IsPlayer) _dots.Add(new MapDot { X = r.X, Z = r.Z, Heading = r.HeadingDeg, Name = r.Place + "  " + r.Name, Tint = new Color(Mathf.Max(r.R, 0.25f), Mathf.Max(r.G, 0.25f), Mathf.Max(r.B, 0.25f)), Racer = true }); return _dots; }
            foreach (var a in NetworkVehicle.Active) if (!a.IsMine && a.Shown != null) _dots.Add(new MapDot { X = a.transform.position.x, Z = a.transform.position.z, Heading = a.transform.eulerAngles.y, Name = a.PlayerNameText.Replace('<', ' '), Tint = Friend });
            return _dots;
        }
    }
}
