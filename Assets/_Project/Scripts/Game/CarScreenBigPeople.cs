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
        const int PeopleRows = 5; string _peopleSig; int _peoplePage; float _peopleNext; readonly List<(NetworkVehicle who, Text more)> _peopleFar = new List<(NetworkVehicle, Text)>(); Text _meetMore;

        static List<NetworkVehicle> Drivers() { var l = new List<NetworkVehicle>(); foreach (var a in NetworkVehicle.Active) if (!a.IsMine && a.IsSpawned && a.Shown != null) l.Add(a); return l; }
        string FarOf(NetworkVehicle a) { var p = a.transform.position; string road = _s.Nav.RoadAt(p.x, p.z); return NavWords.Metres(Straight(new Vector2(p.x, p.z))) + " away" + (road.Length > 0 ? "  \u00b7  " + road : ""); }
        /// <summary>What the page shows besides the distances: when it changes the page is built again.</summary>
        string PeopleSig(List<NetworkVehicle> l)
        {
            var sb = new StringBuilder(); double now = Time.unscaledTimeAsDouble; foreach (var a in l) sb.Append(a.OwnerClientId).Append(a.PlayerNameText).Append((int)a.Friend.Look(now)).Append(a.Muted ? 'm' : '-').Append('|');
            var r = RoadPeople.Now; if (r != null && r.Who != null) sb.Append(r.Who.OwnerClientId).Append(r.PlaceName).Append(r.There).Append('/').Append(RoadPeople.All); return sb.Append((int)_s.Nav.For).Append(_s.Nav.Goal).ToString();
        }

        void BuildPeople()
        {
            var people = Drivers(); var road = RoadPeople.Now; _peopleSig = PeopleSig(people); _peopleFar.Clear(); _meetMore = null; bool free = _s.Nav.CanChoose; bool convoy = NetVisualContext.InConvoy() && NetworkVehicle.Mine != null;
            Title("People", people.Count == 0 ? "Real players who drive near you" : (people.Count == 1 ? "1 other player" : people.Count + " other players") + (convoy ? " in your convoy" : " on this road"));
            if (people.Count == 0 || road == null)
            {
                Ui.Icon(_page, "ic_people", new Color(1f, 1f, 1f, 0.16f), PW / 2f - 80, 210, 160); Ui.Label(_page, "Nobody else is on this road now", "Bold", 38, Color.white, 0, 396, PW, 54, TextAnchor.MiddleCenter); Ui.Paragraph(_page, "When another player drives here, they show up on this page by themselves. To drive with your friends, invite them to a convoy.", "Regular", 29, Mild, PW / 2f - 420, 458, 840, 90, TextAnchor.UpperCenter);
                if (road != null && road.OpenConvoys != null) { var c = Ui.Rounded(_page, "Convoys", Brand.Gold, PW / 2f - 170, 580, 340, 96, 28); Ui.Label(c.transform, "Open convoys", "ExtraBold", 32, Brand.Ink, 0, 0, 340, 96, TextAnchor.MiddleCenter); Ui.Click(c.transform, "Btn_CarConvoys", 0, 0, 340, 96, () => { Close(); road.OpenConvoys(); }); }
                return;
            }

            // who is here
            const float lx = 40, lw = 830; int pages = (people.Count + PeopleRows - 1) / PeopleRows; if (_peoplePage >= pages) _peoplePage = 0;
            for (int i = 0; i < PeopleRows && _peoplePage * PeopleRows + i < people.Count; i++)
            {
                var a = people[_peoplePage * PeopleRows + i]; string n = RoadPeople.NameOf(a); var r = Ui.Rounded(_page, "Driver", Row, lx, 146 + i * 116, lw, 104, 26); float room = lw - 28 - 498;
                CarGlance.Fit(Ui.Label(r.transform, "", "Bold", 32, a.Muted ? Mild : Color.white, 28, 10, room, 44, TextAnchor.MiddleLeft), n, room); var far = Ui.Label(r.transform, "", "Regular", 26, Mild, 28, 54, room, 36, TextAnchor.MiddleLeft); CarGlance.Fit(far, FarOf(a), room); _peopleFar.Add((a, far));
                if (free) Small(r.transform, "Btn_PeopleGo_" + i, "Go", lw - 484, 116, Brand.Gold, Brand.Ink, () => { _s.Nav.Meet(a); Turn("map"); _s.Mode = CarScreen.Look.Whole; });
                var f = a.Friend.Look(Time.unscaledTimeAsDouble); string word = f == FriendAsk.State.Asked ? "Asked" : f == FriendAsk.State.AskedMe ? "Say yes" : f == FriendAsk.State.Yes ? "One moment" : f == FriendAsk.State.No ? "Not now" : f == FriendAsk.State.Friends ? "Friends" : "Add friend"; bool can = f == FriendAsk.State.None || f == FriendAsk.State.AskedMe;
                Small(r.transform, "Btn_PeopleFriend_" + i, word, lw - 358, 210, f == FriendAsk.State.AskedMe ? Brand.Gold : f == FriendAsk.State.Friends ? new Color(0.13f, 0.42f, 0.24f) : Faint, f == FriendAsk.State.AskedMe ? Brand.Ink : can || f == FriendAsk.State.Friends ? Color.white : Mild, () => { if (can) road.AskFriend(a); });
                Small(r.transform, "Btn_PeopleMute_" + i, a.Muted ? "Muted" : "Mute", lw - 138, 130, a.Muted ? Red : Faint, a.Muted ? new Color(1f, 0.66f, 0.62f) : Mild, () => a.Muted = !a.Muted);
            }
            if (pages > 1) { var m = Ui.Rounded(_page, "More", Row, lx, 726, lw, 70, 22); Ui.Label(m.transform, "More players", "SemiBold", 27, Brand.Gold, 0, 0, lw, 70, TextAnchor.MiddleCenter); Ui.Click(m.transform, "Btn_PeopleMore", 0, 0, lw, 70, () => { _peoplePage++; Turn("people"); }); }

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
        string MeetLine(RoadPeople r) => MeetPlace.Count(r.There, RoadPeople.All) + "  \u00b7  " + NavWords.Metres(Straight(new Vector2(r.Place.X, r.Place.Z)));
        static void Small(Transform p, string name, string word, float x, float w, Color back, Color ink, System.Action act) => Wide(p, name, word, x, 6, w, back, ink, act);
        static void Wide(Transform p, string name, string word, float x, float y, float w, Color back, Color ink, System.Action act) { var g = Ui.Rounded(p, "Key", back, x, y, w, 92, 24); Ui.Label(g.transform, word, "Bold", 28, ink, 0, 0, w, 92, TextAnchor.MiddleCenter); Ui.Click(g.transform, name, 0, 0, w, 92, act); }

        void TellPeople()
        {
            if (Time.unscaledTime < _peopleNext) return; _peopleNext = Time.unscaledTime + 0.4f; var l = Drivers(); if (PeopleSig(l) != _peopleSig) { Turn("people"); return; }
            float room = 830 - 28 - 498; foreach (var (who, more) in _peopleFar) if (who != null && more != null) CarGlance.Fit(more, FarOf(who), room); var r = RoadPeople.Now; if (_meetMore != null && r != null && r.Who != null) Say(_meetMore, MeetLine(r));
        }
    }
}
