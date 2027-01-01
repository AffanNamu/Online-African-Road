using System.Collections.Generic;
using System.Text;
using ARO.Multiplayer;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>The People page of the car's screen: who drives on this road, the way to them, making friends, the words a driver can say, and one meeting place for all (docs/MULTIPLAYER.md, "Talking and meeting on the road").</summary>
    public sealed partial class CarScreenBig
    {
        const int PeopleRows = 5; string _peopleSig; int _peoplePage, _friendsPage; bool _friendsShown; float _peopleNext; readonly List<(NetworkVehicle who, Text more)> _peopleFar = new List<(NetworkVehicle, Text)>(); Text _meetMore;

        static List<NetworkVehicle> Drivers() { var l = new List<NetworkVehicle>(); foreach (var a in NetworkVehicle.Active) if (!a.IsMine && a.IsSpawned && a.Shown != null) l.Add(a); return l; }
        string FarOf(NetworkVehicle a) { var p = a.transform.position; string road = _s.Nav.RoadAt(p.x, p.z); return NavWords.Metres(Straight(new Vector2(p.x, p.z))) + " away" + (road.Length > 0 ? "  \u00b7  " + road : ""); }
        /// <summary>What the page shows besides the distances: when it changes the page is built again.</summary>
        string PeopleSig(List<NetworkVehicle> l)
        {
            var sb = new StringBuilder(); double now = Time.unscaledTimeAsDouble; foreach (var a in l) sb.Append(a.OwnerClientId).Append(a.PlayerNameText).Append((int)a.Friend.Look(now)).Append(a.Muted ? 'm' : '-').Append('|');
            var r = RoadPeople.Now; if (r != null && r.Who != null) sb.Append(r.Who.OwnerClientId).Append(r.PlaceName).Append(r.There).Append('/').Append(RoadPeople.All); if (r != null) sb.Append(r.MeetWhen).Append(r.FriendsVersion).Append(',').Append(RoadPeople.CitiesVersion).Append(_friendsShown); return sb.Append((int)_s.Nav.For).Append(_s.Nav.Goal).ToString();
        }

        void BuildPeople()
        {
            var people = Drivers(); var road = RoadPeople.Now; _peopleSig = PeopleSig(people); _peopleFar.Clear(); _meetMore = null; bool free = _s.Nav.CanChoose; bool convoy = NetVisualContext.InConvoy() && NetworkVehicle.Mine != null;
            if (road != null) { road.LoadFriends(); if (people.Count == 0 || _friendsShown) road.LoadCities(); PeopleTabs(road, people.Count); if (people.Count == 0 ? road.Friends.Length > 0 || road.Busy().Count > 0 : _friendsShown) { BuildFriends(road, people.Count == 0); if (people.Count == 0) return; } }
            if (!_friendsShown || people.Count == 0) Title("People", people.Count == 0 ? "Real players who drive near you" : (people.Count == 1 ? "1 other player" : people.Count + " other players") + (convoy ? " in your convoy" : " on this road"));
            if (people.Count == 0 || road == null)
            {
                Ui.Icon(_page, "ic_people", new Color(1f, 1f, 1f, 0.16f), PW / 2f - 80, 210, 160); Ui.Label(_page, "Nobody else is on this road now", "Bold", 38, Color.white, 0, 396, PW, 54, TextAnchor.MiddleCenter); Ui.Paragraph(_page, "When another player drives here, they show up on this page by themselves. To drive with your friends, invite them to a convoy.", "Regular", 29, Mild, PW / 2f - 420, 458, 840, 90, TextAnchor.UpperCenter);
                if (road != null && road.OpenConvoys != null) { var c = Ui.Rounded(_page, "Convoys", Brand.Gold, PW / 2f - 170, 580, 340, 96, 28); Ui.Label(c.transform, "Open convoys", "ExtraBold", 32, Brand.Ink, 0, 0, 340, 96, TextAnchor.MiddleCenter); Ui.Click(c.transform, "Btn_CarConvoys", 0, 0, 340, 96, () => { Close(); road.OpenConvoys(); }); }
                if (road != null) MeetRow(road, 40, 696, PW - 80, free); return;
            }

            // who is here
            const float lx = 40, lw = 830; if (!_friendsShown) { int pages = (people.Count + PeopleRows - 1) / PeopleRows; if (_peoplePage >= pages) _peoplePage = 0;
            for (int i = 0; i < PeopleRows && _peoplePage * PeopleRows + i < people.Count; i++)
            {
                var a = people[_peoplePage * PeopleRows + i]; string n = RoadPeople.NameOf(a); var r = Ui.Rounded(_page, "Driver", Row, lx, 146 + i * 116, lw, 104, 26); float room = lw - 28 - 498;
                CarGlance.Fit(Ui.Label(r.transform, "", "Bold", 32, a.Muted ? Mild : Color.white, 28, 10, room, 44, TextAnchor.MiddleLeft), n, room); var far = Ui.Label(r.transform, "", "Regular", 26, Mild, 28, 54, room, 36, TextAnchor.MiddleLeft); CarGlance.Fit(far, FarOf(a), room); _peopleFar.Add((a, far));
                if (free) Small(r.transform, "Btn_PeopleGo_" + i, "Go", lw - 484, 116, Brand.Gold, Brand.Ink, () => { _s.Nav.Meet(a); Turn("map"); _s.Mode = CarScreen.Look.Whole; });
                var f = a.Friend.Look(Time.unscaledTimeAsDouble); string word = f == FriendAsk.State.Asked ? "Asked" : f == FriendAsk.State.AskedMe ? "Say yes" : f == FriendAsk.State.Yes ? "One moment" : f == FriendAsk.State.No ? "Not now" : f == FriendAsk.State.Friends ? "Friends" : "Add friend"; bool can = f == FriendAsk.State.None || f == FriendAsk.State.AskedMe;
                Small(r.transform, "Btn_PeopleFriend_" + i, word, lw - 358, 210, f == FriendAsk.State.AskedMe ? Brand.Gold : f == FriendAsk.State.Friends ? new Color(0.13f, 0.42f, 0.24f) : Faint, f == FriendAsk.State.AskedMe ? Brand.Ink : can || f == FriendAsk.State.Friends ? Color.white : Mild, () => { if (can) road.AskFriend(a); });
                Small(r.transform, "Btn_PeopleMute_" + i, a.Muted ? "Muted" : "Mute", lw - 138, 130, a.Muted ? Red : Faint, a.Muted ? new Color(1f, 0.66f, 0.62f) : Mild, () => a.Muted = !a.Muted);
            }
            if (pages > 1) { var m = Ui.Rounded(_page, "More", Row, lx, 726, lw, 70, 22); Ui.Label(m.transform, "More players", "SemiBold", 27, Brand.Gold, 0, 0, lw, 70, TextAnchor.MiddleCenter); Ui.Click(m.transform, "Btn_PeopleMore", 0, 0, lw, 70, () => { _peoplePage++; Turn("people"); }); } }

            // the meeting place
            const float rx = 900, rw = PW - rx - 40; var c2 = Ui.Rounded(_page, "Meeting", Card, rx, 34, rw, 220, 30); bool on = road.Who != null; Sign(c2.transform, "pin", RoadPeople.Blue, 24, 22, 52);
            if (on)
            {
                CarGlance.Fit(Ui.Label(c2.transform, "", "Bold", 31, Color.white, 92, 12, rw - 116, 42, TextAnchor.MiddleLeft), road.PlaceName, rw - 116); _meetMore = Ui.Label(c2.transform, "", "Regular", 26, Mild, 92, 54, rw - 116, 36, TextAnchor.MiddleLeft); Say(_meetMore, MeetLine(road));
                float bw = road.Mine && free ? (rw - 60) / 2f : rw - 48, bx = 24; if (free) { Wide(c2.transform, "Btn_MeetGo", "Go there", bx, 110, bw, Brand.Gold, Brand.Ink, () => { road.GoThere(); Turn("map"); _s.Mode = CarScreen.Look.Whole; }); bx += bw + 12; } if (road.Mine) Wide(c2.transform, "Btn_MeetEnd", "End it", bx, 110, bw, Red, new Color(1f, 0.66f, 0.62f), road.EndMeeting);
            }
            else
            {
                bool other = _s.Nav.For == NavFor.Player && !_s.Nav.Meeting && _s.Nav.City == null && _s.Nav.Plan != null; Ui.Label(c2.transform, "Meet up", "Bold", 31, Color.white, 92, 12, rw - 116, 42, TextAnchor.MiddleLeft); CarGlance.Fit(Ui.Label(c2.transform, "", "Regular", 26, Mild, 92, 54, rw - 116, 36, TextAnchor.MiddleLeft), other ? "Or at " + _s.Nav.Goal : "Everybody gets the way", rw - 116);
                float bw = other ? (rw - 60) / 2f : rw - 48; Wide(c2.transform, "Btn_MeetHere", "Meet here", 24, 110, bw, Brand.Gold, Brand.Ink, () => { var v = _s.Drive.Vehicle; if (v != null) road.MeetAt(v.transform.position.x, v.transform.position.z); });
                if (other) Wide(c2.transform, "Btn_MeetGoal", "At my goal", 24 + bw + 12, 110, bw, Faint, Color.white, () => { var p = _s.Nav.Plan; if (p != null) road.MeetAt(p.DestX, p.DestZ); });
            }

            // the words
            float ww = (rw - 12) / 2f; for (int i = 0; i < RoadTalk.Words.Length; i++)
            {
                var w = RoadTalk.Words[i]; float x = rx + i % 2 * (ww + 12), y = 270 + i / 2 * 132; var b = Ui.Rounded(_page, "Word", Row, x, y, ww, 120, 26); Ui.Icon(b.transform, w.Icon, Brand.Gold, 18, 39, 42); var t = Ui.Label(b.transform, w.Text, "Bold", 29, Color.white, 74, 0, ww - 84, 120, TextAnchor.MiddleLeft); if (t.preferredWidth > ww - 86) t.fontSize = 26; Ui.Click(b.transform, "Btn_Word_" + w.Id, 0, 0, ww, 120, () => road.Speak(w));
            }
        }
        /// <summary>Who is on this road, or the friends wherever they drive.</summary>
        void PeopleTabs(RoadPeople road, int here)
        {
            if (!road.SignedIn || here == 0) return; for (int k = 0; k < 2; k++) { bool on = _friendsShown == (k == 1), want = k == 1; var b = Ui.Rounded(_page, "Which", on ? new Color(1f, 1f, 1f, 0.92f) : Row, 520 + k * 176, 30, 168, 90, 26); Ui.Label(b.transform, k == 0 ? "Here" : "Friends", "Bold", 28, on ? Brand.Ink : Color.white, 0, 0, 168, 90, TextAnchor.MiddleCenter); Ui.Click(b.transform, k == 0 ? "Btn_PeopleHere" : "Btn_PeopleFriends", 0, 0, 168, 90, () => { _friendsShown = want; Turn("people"); }); }
        }
        /// <summary>The friends who are online: where they drive, the road to their city, an invitation to the convoy.</summary>
        void BuildFriends(RoadPeople road, bool wide)
        {
            const float lx = 40; float lw = wide ? PW - 80 : 830; var l = road.Friends; var busy = road.Busy(); int all = 1 + l.Length + busy.Count; Title(l.Length == 0 && busy.Count > 0 ? "Players" : "Friends", l.Length == 0 && busy.Count > 0 ? "Where other players drive now" : l.Length == 0 ? (road.FriendsKnown ? "None of your friends is online now" : "Looking for your friends") : l.Length == 1 ? "1 friend is online" : l.Length + " friends are online"); int pages = Mathf.Max(1, (all + PeopleRows - 1) / PeopleRows); if (_friendsPage >= pages) _friendsPage = 0; bool free = _s.Nav.CanChoose;
            for (int i = 0; i < PeopleRows && _friendsPage * PeopleRows + i < all; i++)
            {
                int k = _friendsPage * PeopleRows + i - 1; if (k < 0) { MeetRow(road, lx, 146, lw, free); continue; } if (k >= l.Length)
                {   // after the friends: the cities where anybody drives
                    var (where, players, road2) = busy[k - l.Length]; bool can = road2.HasValue && free; float space = lw - 40 - (can ? 210 : 0) - 76; var b = Ui.Rounded(_page, "City", Row, lx, 146 + i * 116, lw, 104, 26); Ui.Icon(b.transform, "ic_people", Brand.Gold, 26, 28, 48);
                    CarGlance.Fit(Ui.Label(b.transform, "", "Bold", 32, Color.white, 96, 10, space, 44, TextAnchor.MiddleLeft), where.Name, space); CarGlance.Fit(Ui.Label(b.transform, "", "Regular", 26, Mild, 96, 54, space, 36, TextAnchor.MiddleLeft), RoadPeople.Drivers(players) + (road2.HasValue ? "  \u00b7  " + Mathf.RoundToInt(road2.Value.Km) + " km by road" : ""), space);
                    if (can) { string there = road2.Value.Route; Small(b.transform, "Btn_CityWay_" + i, "Drive there", lw - 206, 194, Brand.Gold, Brand.Ink, () => { if (!_s.Nav.GoToCity(there)) return; Turn("map"); _s.Mode = CarScreen.Look.Whole; }); } continue;
                }
                var f = l[k]; var way = road.WayTo(f); bool invite = road.InConvoy && f.presence.activity != "convoy", sent = road.Invited(f.player_id); float room = lw - 28 - (way.HasValue && free ? 210 : 0) - (invite ? 200 : 0) - 12; var r = Ui.Rounded(_page, "Friend", Row, lx, 146 + i * 116, lw, 104, 26);
                CarGlance.Fit(Ui.Label(r.transform, "", "Bold", 32, Color.white, 28, 10, room, 44, TextAnchor.MiddleLeft), (f.display_name ?? "").Replace('<', ' '), room); CarGlance.Fit(Ui.Label(r.transform, "", "Regular", 26, Mild, 28, 54, room, 36, TextAnchor.MiddleLeft), road.DoingOf(f) + (way.HasValue ? "  \u00b7  " + Mathf.RoundToInt(way.Value.Km) + " km by road" : ""), room); float x = lw - 6;
                if (way.HasValue && free) { string to = way.Value.Route; x -= 200; Small(r.transform, "Btn_FriendWay_" + i, "Drive there", x, 194, Brand.Gold, Brand.Ink, () => { if (!_s.Nav.GoToCity(to)) return; Turn("map"); _s.Mode = CarScreen.Look.Whole; }); }
                if (invite) { x -= 190; Small(r.transform, "Btn_FriendInvite_" + i, sent ? "Invited" : "Invite", x, 184, Faint, sent ? Mild : Color.white, () => { if (!sent) road.Invite(f); }); }
            }
            if (pages > 1) { var m = Ui.Rounded(_page, "More", Row, lx, 726, lw, 70, 22); Ui.Label(m.transform, "More", "SemiBold", 27, Brand.Gold, 0, 0, lw, 70, TextAnchor.MiddleCenter); Ui.Click(m.transform, "Btn_FriendsMore", 0, 0, lw, 70, () => { _friendsPage++; Turn("people"); }); }
        }
        /// <summary>The next car meet: when, where, and the way there.</summary>
        void MeetRow(RoadPeople road, float x, float y, float w, bool free)
        {
            var r = Ui.Rounded(_page, "CarMeet", Row, x, y, w, 104, 26); Sign(r.transform, "pin", RoadPeople.Blue, 26, 26, 52); bool can = free && road.MeetWay; float room = w - 120 - (can ? 214 : 0);
            CarGlance.Fit(Ui.Label(r.transform, "", "Bold", 32, Color.white, 100, 10, room, 44, TextAnchor.MiddleLeft), "Car meet in " + road.MeetCity, room); CarGlance.Fit(Ui.Label(r.transform, "", "Regular", 26, Mild, 100, 54, room, 36, TextAnchor.MiddleLeft), road.MeetWhen + "  \u00b7  " + road.MeetFar, room);
            if (can) Small(r.transform, "Btn_CarMeet", road.MeetIsHere ? "Go" : "Drive there", w - 206, 194, Brand.Gold, Brand.Ink, () => { road.GoToMeet(); Turn("map"); _s.Mode = CarScreen.Look.Whole; });
        }
        string MeetLine(RoadPeople r) => MeetPlace.Count(r.There, RoadPeople.All) + "  \u00b7  " + NavWords.Metres(Straight(new Vector2(r.Place.X, r.Place.Z)));
        static void Small(Transform p, string name, string word, float x, float w, Color back, Color ink, System.Action act) => Wide(p, name, word, x, 6, w, back, ink, act);
        static void Wide(Transform p, string name, string word, float x, float y, float w, Color back, Color ink, System.Action act) { var g = Ui.Rounded(p, "Key", back, x, y, w, 92, 24); Ui.Label(g.transform, word, "Bold", 28, ink, 0, 0, w, 92, TextAnchor.MiddleCenter); Ui.Click(g.transform, name, 0, 0, w, 92, act); }

        void TellPeople()
        {
            if (Time.unscaledTime < _peopleNext) return; _peopleNext = Time.unscaledTime + 0.4f; if (RoadPeople.Now != null) { RoadPeople.Now.LoadFriends(); if (_friendsShown || _peopleFar.Count == 0) RoadPeople.Now.LoadCities(); } var l = Drivers(); if (PeopleSig(l) != _peopleSig) { Turn("people"); return; }
            float room = 830 - 28 - 498; foreach (var (who, more) in _peopleFar) if (who != null && more != null) CarGlance.Fit(more, FarOf(who), room); var r = RoadPeople.Now; if (_meetMore != null && r != null && r.Who != null) Say(_meetMore, MeetLine(r));
        }
    }
}
