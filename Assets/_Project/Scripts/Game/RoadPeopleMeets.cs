using System;
using ARO.Multiplayer;
using ARO.NetCore;
using UnityEngine;

namespace ARO.Game
{
    /// <summary>The car meet of the evening (ARO.NetCore.CarMeet) on the road: a pin on the map and a sign over the yard while it is near, one question "Go?" for who drives in that city, and the next one on the People page.</summary>
    public sealed partial class RoadPeople
    {
        CarMeet.Meet _meet; bool _meetHere, _meetSign, _meetIn; Vector3 _meetAt; float _meetNext; string _meetWhen = ""; static string _meetAsked; static DateTime _testMeet;

        static CarMeet.Meet NextMeet()
        {
            if (SmokeMode.MeetNow) { if (_testMeet == default) _testMeet = DateTime.UtcNow.AddMinutes(-1); return new CarMeet.Meet { Route = Now != null && Now._route != null ? Now._route.routeId : CarMeet.Cities[0], StartUtc = _testMeet }; }      // a test page does not wait for the evening
            return CarMeet.Next(DateTime.UtcNow);
        }
        static string WhenOf(CarMeet.Meet m) => CarMeet.When(m, DateTime.UtcNow, TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow));
        /// <summary>For the list of cities on the world map; empty for every other city.</summary>
        public static string MeetNote(string route) { var m = NextMeet(); return m.Route == route ? "  \u00b7  Car meet: " + WhenOf(m).ToLowerInvariant() : ""; }

        public string MeetWhen { get { if (_meetWhen.Length == 0) { _meet = NextMeet(); _meetWhen = WhenOf(_meet); } return _meetWhen; } }
        public string MeetCity => DriveRegions.Get(_meet.Route).Name;
        public bool MeetIsHere => _route != null && _meet.Route == _route.routeId;
        CarNav.CityGoal? MeetRoad() { if (_nav == null || MeetIsHere) return null; foreach (var c in _nav.Cities()) if (c.Route == _meet.Route) return c; return null; }
        public bool MeetWay => _nav != null && (MeetIsHere ? MeetPlaceHere(out _) : MeetRoad().HasValue);
        public string MeetFar { get { if (MeetIsHere) return MeetPlaceHere(out var p) ? "the warehouse yard, " + Far(p) + " away" : "the warehouse yard"; var r = MeetRoad(); return r.HasValue ? Mathf.RoundToInt(r.Value.Km) + " km by road" : "the warehouse yard"; } }
        bool MeetPlaceHere(out Vector3 p) { p = default; if (_route == null || _route.Model == null || !CarMeet.PlaceIn(_route.Model, out float x, out float y, out float z)) return false; p = new Vector3(x, y, z); return true; }
        public void GoToMeet() { if (_nav == null || !_nav.CanChoose) return; if (MeetIsHere) { if (MeetPlaceHere(out var p)) _nav.GoTo(p.x, p.z, "Car meet"); } else _nav.GoToCity(_meet.Route); Debug.Log("[People] goes to the car meet"); }

        int MeetCount() { int n = 0; foreach (var a in NetworkVehicle.Active) { if (!a.IsMine && a.Shown == null) continue; var p = a.transform.position; if (new Vector2(p.x - _meetAt.x, p.z - _meetAt.z).sqrMagnitude < 35f * 35f) n++; } return n; }
        string MeetDrivers() { int n = MeetCount(); return n == 0 ? "Nobody yet" : n == 1 ? "1 driver" : n + " drivers"; }

        void Meets()
        {
            if (Time.unscaledTime < _meetNext || (SmokeMode.Drive || SmokeMode.E2E) && !SmokeMode.MeetNow) return; bool first = _meetNext <= 0f; _meetNext = Time.unscaledTime + (first ? 12f : 2f); if (first) return; _meet = NextMeet(); _meetWhen = WhenOf(_meet); var utc = DateTime.UtcNow; bool near = _meet.Near(utc); Vector3 at = default; _meetHere = near && MeetIsHere && MeetPlaceHere(out at);
            if (!_meetHere) { if (_meetSign) { _meetSign = false; if (_sign != null) _sign.SetActive(false); } _meetIn = false; }
            else
            {
                _meetAt = at; if (ReferenceEquals(_who, null) && !_meetSign) { SignAt(at.x, at.y + 7f, at.z); _meetSign = true; }
                var v = _drive.Vehicle; bool inside = v != null && new Vector2(v.transform.position.x - at.x, v.transform.position.z - at.z).magnitude < 32f; if (inside && !_meetIn) { int n = MeetCount(); Say("Welcome to the car meet" + (n > 1 ? ". " + n + " drivers are here" : ". You are the first one here"), Severity.Success, 7f); Debug.Log($"[People] at the car meet, {n} here"); } _meetIn = inside;
            }
            string key = _meet.Route + _meet.StartUtc.Ticks; if (!near || _meetAsked == key || _meetIn || _drive.Vehicle == null || _nav == null || !_nav.CanChoose || InConvoy || !MeetWay) return; _meetAsked = key;      // asked once; a convoy goes where its leader goes
            Put(new Ask { Icon = "ic_car", Text = "Car meet in " + MeetCity, More = _meetWhen + "  \u00b7  " + MeetFar, Yes = MeetIsHere ? "Go" : "Drive there", No = "Not now", Do = GoToMeet, Holds = () => _nav.CanChoose });
        }
    }
}
