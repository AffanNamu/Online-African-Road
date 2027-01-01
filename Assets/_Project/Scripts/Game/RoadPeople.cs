using System;
using System.Collections.Generic;
using ARO.Backend;
using ARO.Multiplayer;
using ARO.NetCore;
using ARO.World;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// Talking, meeting and making friends on the road (docs/MULTIPLAYER.md, "Talking and meeting on the road"). It carries what the players on the same road, in a convoy or in a race tell each other: a word, a place to meet, the
    /// question to be friends. Questions stand on a small card at the top with two large buttons, so that nobody has to look for a page while driving. The People page of the car's screen (CarScreenBigPeople) is where the player speaks.
    /// </summary>
    public sealed partial class RoadPeople : MonoBehaviour
    {
        public static readonly Color Blue = new Color(0.36f, 0.82f, 0.95f); static readonly Color Back = new Color(0.035f, 0.043f, 0.059f, 0.96f), Mild = new Color(0.67f, 0.71f, 0.78f), Faint = new Color(1f, 1f, 1f, 0.12f);
        public static RoadPeople Now { get; private set; }
        /// <summary>Test pages without a sign-in: a number made from the test driver's name. No server ever sees it.</summary>
        public static string TestId { get { var n = SmokeMode.NetName; if (n == null) return null; using (var h = System.Security.Cryptography.MD5.Create()) return new Guid(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(n))).ToString(); } }

        GameServices _svc; DrivingSession _drive; RouteDefinition _route; CarNav _nav; public Action OpenConvoys; public Action<Gate, string> Follow; public Action StayBehind;
        // the meeting place
        NetworkVehicle _who; MeetPlace _place; string _name = ""; readonly Dictionary<ulong, float> _seen = new Dictionary<ulong, float>(); readonly HashSet<ulong> _there = new HashSet<ulong>(); static float _number; float _nextScan; bool _allSaid;
        // the card with a question
        sealed class Ask { public string Icon, Text, More, Yes, No; public Action Do, Leave; public Func<bool> Holds; public float Until; /** true: no answer is a yes */ public bool Else; }
        readonly List<Ask> _asks = new List<Ask>(); Ask _shown; GameObject _card; Text _text, _more, _yes, _no; Image _icon;
        // the sign in the world
        GameObject _sign; TextMesh _signText; Transform _pin;
        // convoy invitations
        int _unread; float _nextInvites; bool _loading; static readonly HashSet<string> _shownInvites = new HashSet<string>();

        public void Init(GameServices svc, DrivingSession drive, RouteDefinition route, CarNav nav)
        {
            Now = this; _svc = svc; _drive = drive; _route = route; _nav = nav; NetworkVehicle.Heard += Heard; NetworkVehicle.FriendNews += News; NetworkVehicle.Journey += Journey;
        }
        void OnDestroy() { if (Now == this) Now = null; NetworkVehicle.Heard -= Heard; NetworkVehicle.FriendNews -= News; NetworkVehicle.Journey -= Journey; if (_sign != null) Destroy(_sign); }

        static double Clock => Time.unscaledTimeAsDouble;
        public static string NameOf(NetworkVehicle a) => a == null ? "A driver" : a.PlayerNameText.Replace('<', ' ');
        void Say(string s, Severity level = Severity.Info, float secs = 5f) { _drive.Say(s, secs, level); Debug.Log("[People] says: " + s); }

        // ------------------------------------------------------------------ words
        /// <summary>The player says a word to everybody here.</summary>
        public void Speak(RoadTalk.Word w)
        {
            var me = NetworkVehicle.Mine; if (me == null) { Say("There is nobody here to talk to."); return; } if (!me.Say(w.Id)) Say("One moment, please.", Severity.Info, 2f);
        }
        void Heard(NetworkVehicle a, RoadTalk.Word w)
        {
            Say((a.IsMine ? "You" : NameOf(a)) + ": " + w.Text, a.IsMine ? Severity.Info : Severity.Success, RoadTalk.ShownS); if (a.IsMine || _nav == null) return;
            // two of the words want something: the way to who said them
            if (w.Id == 2) Put(new Ask { Icon = "ic_road", Text = NameOf(a) + " says: follow me", More = Far(a.transform.position) + " away", Yes = "Follow", No = "Not now", Do = () => _nav.Meet(a), Holds = () => a != null && a.IsSpawned && _nav.CanChoose });
            else if (w.Id == 8) Put(new Ask { Icon = "ic_wrench", Text = NameOf(a) + " needs help", More = Far(a.transform.position) + " away", Yes = "Go", No = "Not now", Do = () => _nav.Meet(a), Holds = () => a != null && a.IsSpawned && _nav.CanChoose });
        }
        string Far(Vector3 p) { var v = _drive.Vehicle; return v == null ? "" : NavWords.Metres(new Vector2(p.x - v.transform.position.x, p.z - v.transform.position.z).magnitude); }

        // ------------------------------------------------------------------ the meeting place
        /// <summary>The meeting place of this road, for the maps.</summary>
        public static bool Meeting(out float x, out float z, out string name) { x = z = 0f; name = ""; if (Now == null) return false; if (Now._who == null) { if (!Now._meetHere) return false; x = Now._meetAt.x; z = Now._meetAt.z; name = "Car meet"; return true; } x = Now._place.X; z = Now._place.Z; name = Now._name; return true; }
        public bool Mine => _who != null && _who.IsMine; public NetworkVehicle Who => _who; public string PlaceName => _name; public MeetPlace Place => _place;
        public int There => _there.Count; public static int All { get { int n = 0; foreach (var a in NetworkVehicle.Active) if (a.IsMine || a.Shown != null) n++; return n; } }
        string Named(float x, float z)
        {
            if (_nav == null) return "the meeting place"; string best = null; float d0 = 45f * 45f; foreach (var p in _nav.Map.Places) { float d = (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z); if (d < d0) { d0 = d; best = p.Name; } } return best ?? _nav.RoadAt(x, z, "the meeting place");
        }
        /// <summary>The player asks everybody to come to this place.</summary>
        public void MeetAt(float x, float z) { var me = NetworkVehicle.Mine; if (me == null || !MeetPlace.Sane(x, z)) return; me.Meet.Value = new Vector3(x, ++_number, z); _nextScan = 0f; }
        public void EndMeeting() { var me = NetworkVehicle.Mine; if (me != null && me.Meet.Value.y > 0f) me.Meet.Value = Vector3.zero; _nextScan = 0f; }
        public void GoThere() { if (_who != null && _nav != null && _nav.CanChoose) _nav.GoTo(_place.X, _place.Z, _name); }

        void Scan()
        {
            var all = NetworkVehicle.Active; if (all.Count == 0) { _seen.Clear(); if (!ReferenceEquals(_who, null)) Over(null); return; }
            foreach (var a in all)
            {
                if (!a.IsSpawned) continue; var m = a.Meet.Value; _seen.TryGetValue(a.OwnerClientId, out float was); if (was == m.y) continue; _seen[a.OwnerClientId] = m.y;
                if (m.y > 0f) { if (!a.Muted && MeetPlace.Sane(m.x, m.z)) { Begin(a, m.x, m.z); return; } } else if (a == _who) { Over(a.IsMine ? "The meeting is over" : NameOf(a) + " has ended the meeting"); return; }
            }
            if (ReferenceEquals(_who, null)) return; if (_who == null || !all.Contains(_who) || _who.Muted) { Over("The meeting is over"); return; }
            if (_place.Over(Clock)) { if (Mine) EndMeeting(); Over("The meeting is over"); return; }
            foreach (var a in all)
            {
                if (!a.IsMine && a.Shown == null) continue; var p = a.IsMine && _drive.Vehicle != null ? _drive.Vehicle.transform.position : a.transform.position; ulong id = a.OwnerClientId; bool at = _place.At(p.x, p.z);
                if (at && _there.Add(id)) { if (a.IsMine) { if (!Mine) Say("You are at the meeting place", Severity.Success); } else Say(NameOf(a) + " is at the meeting place", Severity.Success); Debug.Log($"[People] there={_there.Count} of {All}"); }
                else if (!at && !_place.Stays(p.x, p.z)) _there.Remove(id);
            }
            _there.RemoveWhere(id => { foreach (var a in all) if (a.OwnerClientId == id) return false; return true; });
            if (!_allSaid && All > 1 && _there.Count >= All) { _allSaid = true; Say(MeetPlace.Count(_there.Count, All), Severity.Success); }
        }

        void Begin(NetworkVehicle a, float x, float z)
        {
            var me = NetworkVehicle.Mine; if (!a.IsMine && me != null && me.Meet.Value.y > 0f) { me.Meet.Value = Vector3.zero; _seen[me.OwnerClientId] = 0f; }      // one meeting place on a road: the newest
            _who = a; _place = new MeetPlace { X = x, Z = z, Since = Clock }; _name = Named(x, z); _there.Clear(); _allSaid = false; ShowSign(); Debug.Log($"[People] meeting by {NameOf(a)} at {_name} ({x:0},{z:0})");
            if (a.IsMine) { Say("You ask everybody to come to " + _name); return; } var v = _drive.Vehicle; bool near = v != null && _place.At(v.transform.position.x, v.transform.position.z); string far = Far(new Vector3(x, 0f, z)) + " away";
            if (near) Say(NameOf(a) + " wants to meet right here"); else if (_nav != null && !_nav.CanChoose) Say(NameOf(a) + " wants to meet at " + _name + ". It is on your map", Severity.Info, 7f);
            else { ulong id = a.OwnerClientId; Put(new Ask { Icon = "ic_pin", Text = NameOf(a) + " wants to meet you", More = _name + "  \u00b7  " + far, Yes = "Go", No = "Not now", Do = GoThere, Holds = () => _who != null && _who.OwnerClientId == id }); }
        }
        void Over(string why) { _who = null; _place = default; _name = ""; _there.Clear(); if (_sign != null) _sign.SetActive(false); _meetSign = false; if (why != null) Say(why); }

        void ShowSign() { _meetSign = false; SignAt(_place.X, (_route != null ? _route.GroundY(_place.X, _place.Z) : 0f) + 5.5f, _place.Z); }
        void SignAt(float x, float y, float z)
        {
            if (_sign == null)
            {
                _sign = new GameObject("MeetingSign"); var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); var pin = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(pin.GetComponent<Collider>()); pin.transform.SetParent(_sign.transform, false); _pin = pin.transform; _pin.localPosition = new Vector3(0f, 1.1f, 0f); _pin.localScale = Vector3.one * 2f;
                var r = pin.GetComponent<MeshRenderer>(); r.sharedMaterial = new Material(font.material) { mainTexture = CarIcons.Get("pin").texture, color = Blue }; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                var go = new GameObject("Text"); go.transform.SetParent(_sign.transform, false); go.transform.localPosition = new Vector3(0f, -0.15f, 0f); _signText = go.AddComponent<TextMesh>(); _signText.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; _signText.fontSize = 48; _signText.characterSize = 0.075f; _signText.anchor = TextAnchor.UpperCenter; _signText.alignment = TextAlignment.Center; _signText.color = Color.white;
            }
            _sign.transform.position = new Vector3(x, y, z); _sign.SetActive(true);
        }
        void LateUpdate()
        {
            if (_sign == null || !_sign.activeSelf) return; var cam = Camera.main; if (cam == null) return; var to = _sign.transform.position - cam.transform.position; float far = to.magnitude; if (far < 0.5f) return; _sign.transform.rotation = Quaternion.LookRotation(to); _sign.transform.localScale = Vector3.one * Mathf.Clamp(far / 22f, 0.8f, 30f);      // as large on the screen from a street away as from a kilometre
            string s = _meetSign ? "Car meet\n" + (far > 45f ? NavWords.Metres(far) : MeetDrivers()) : "Meet here\n" + (far > 45f ? NavWords.Metres(far) : _there.Count + " of " + All); if (_signText.text != s) _signText.text = s;
        }

        // ------------------------------------------------------------------ friends
        public void AskFriend(NetworkVehicle a)
        {
            var me = NetworkVehicle.Mine; string id = NetVisualContext.LocalId(); if (me == null || a == null || id == null) return; if (a.Friend.Look(Clock) == FriendAsk.State.AskedMe) { AnswerFriend(a, true); return; }
            if (!a.Friend.Ask(Clock)) { Say("Please wait a little before you ask again."); return; } me.TellFriend(a, FriendWord.Ask, id); Say("You ask " + NameOf(a) + " to be friends");
        }
        public void AnswerFriend(NetworkVehicle a, bool yes) { if (a == null || !a.Friend.Answer(yes, Clock)) return; if (yes) GiveYes(a); else { var me = NetworkVehicle.Mine; if (me != null) me.TellFriend(a, FriendWord.No, null); } }

        void News(NetworkVehicle a, FriendWord w)
        {
            string n = NameOf(a); Debug.Log($"[People] {n}: friend {w}, now {a.Friend.Now}");
            if (w == FriendWord.Ask)
            {
                if (a.Friend.Now == FriendAsk.State.Yes) { var me = NetworkVehicle.Mine; if (me != null && me.OwnerClientId < a.OwnerClientId) GiveYes(a); return; }      // both asked at the same moment: one of the two begins
                Put(new Ask { Icon = "ic_people", Text = n + " wants to be your friend", More = "Friends see each other online and drive in convoys", Yes = "Yes", No = "No", Do = () => AnswerFriend(a, true), Leave = () => AnswerFriend(a, false), Holds = () => a != null && a.Friend.Look(Clock) == FriendAsk.State.AskedMe, Until = Time.unscaledTime + (float)FriendAsk.AnswerS });
            }
            else if (w == FriendWord.Yes) Finish(a); else if (w == FriendWord.No) Say(n + " does not want to add friends now"); else if (w == FriendWord.Done) Say("You and " + n + " are friends now", Severity.Success, 7f);
        }
        /// <summary>The player has said yes: the game asks the server for the friendship first, and only then the other one's game does the same. The second of the two requests makes it (send_friend_request).</summary>
        async void GiveYes(NetworkVehicle a)
        {
            var (ok, friends) = await Request(a.Friend.TheirId); if (a == null) return; var me = NetworkVehicle.Mine; if (me != null) me.TellFriend(a, ok ? FriendWord.Yes : FriendWord.No, ok ? NetVisualContext.LocalId() : null); if (!ok) a.Friend.Done(false); else if (friends && a.Friend.Now != FriendAsk.State.Friends) { a.Friend.Done(true); Say("You and " + NameOf(a) + " are friends now", Severity.Success, 7f); }
        }
        async void Finish(NetworkVehicle a)
        {
            string n = NameOf(a); var (ok, friends) = await Request(a.Friend.TheirId); if (a == null) return; bool test = !_svc.Api.IsSignedIn; a.Friend.Done(ok && (friends || test)); if (!ok) return; if (friends || test) { var me = NetworkVehicle.Mine; if (me != null) me.TellFriend(a, FriendWord.Done, null); Say("You and " + n + " are friends now", Severity.Success, 7f); } else Say("Your friend request is on its way to " + n);
        }
        async System.Threading.Tasks.Task<(bool ok, bool friends)> Request(string id)
        {
            if (!_svc.Api.IsSignedIn) { Debug.Log("[People] a test page: no server is asked"); return (SmokeMode.NetName != null, false); }
            var r = await _svc.Friends.Send(id); bool had = !r.Ok && r.ErrorCode == "already_friends"; Debug.Log($"[People] friend request ok={r.Ok} {(r.Ok ? r.Value.status : r.ErrorCode)}"); if (!r.Ok && !had && r.ErrorCode != "request_pending") { Say(r.UserMessage, Severity.Warning); return (false, false); } return (true, had || r.Ok && r.Value.status == "accepted");
        }

        // ------------------------------------------------------------------ the convoy drives on to another city
        /// <summary>The leader has driven out of this map. Who says nothing comes along: that is what a convoy is.</summary>
        void Journey(NetworkVehicle leader, string link)
        {
            if (_route == null || _route.Model == null) return; Gate gate = null; foreach (var g in GateKeeper.Network.GatesOf(_route.Model.Spec.routeId)) if (g.Link.id == link) gate = g; if (gate == null) { Debug.LogWarning("[People] the convoy leaves by a road this map does not have: " + link); return; }
            string id = _svc.Convoys.CurrentConvoyId; _asks.Clear(); Put(new Ask { Icon = "ic_road", Text = "The convoy drives on to " + gate.There.name, More = Mathf.RoundToInt(gate.Link.km) + " km  \u00b7  you come along in a few seconds", Yes = "Come", No = "Stay", Do = () => { if (Follow != null) Follow(gate, id); }, Leave = () => { if (StayBehind != null) StayBehind(); }, Until = Time.unscaledTime + 10f, Else = true });
        }

        // ------------------------------------------------------------------ where players drive now
        static Dictionary<string, int> _cities = new Dictionary<string, int>(); static float _citiesAt = -99f; bool _citiesLoading; public static int CitiesVersion { get; private set; }
        /// <summary>Players who drive in this world now, as far as the last look says.</summary>
        public static int PlayersIn(string route) => route != null && _cities.TryGetValue(route, out int n) ? n : 0;
        /// <summary>Asks the online service where players drive; at most every 30 seconds and only for a page that shows it.</summary>
        public async void LoadCities()
        {
            if (_citiesLoading || Time.unscaledTime - _citiesAt < 30f || !(SignedIn && !BackendOverride.PageIsLoopback(Application.absoluteURL) || SmokeMode.NetRoom != null)) return; _citiesLoading = true; _citiesAt = Time.unscaledTime;
            try { var l = await _svc.Session.StreetsAsync(); if (l == null) return; var d = StreetRules.Where(l, SmokeMode.NetRoom); bool same = d.Count == _cities.Count; if (same) foreach (var kv in d) if (PlayersIn(kv.Key) != kv.Value) same = false; _cities = d; if (!same) CitiesVersion++; var sb = new System.Text.StringBuilder("[People] players drive in"); foreach (var kv in d) sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value); Debug.Log(sb.ToString()); }
            finally { _citiesLoading = false; }
        }
        /// <summary>The other worlds with players in them, the fullest first, and the road there (null: no road leads there).</summary>
        public List<(DriveRegion where, int players, CarNav.CityGoal? way)> Busy()
        {
            var l = new List<(DriveRegion, int, CarNav.CityGoal?)>(); string here = _route != null ? _route.routeId : null; var ways = _nav != null ? _nav.Cities() : new List<CarNav.CityGoal>();
            foreach (var kv in _cities) { if (kv.Key == here || !DriveRegions.Known(kv.Key)) continue; CarNav.CityGoal? way = null; foreach (var c in ways) if (c.Route == kv.Key) way = c; l.Add((DriveRegions.Get(kv.Key), kv.Value, way)); }
            l.Sort((a, b) => b.Item2.CompareTo(a.Item2)); return l;
        }
        public static string Drivers(int n) => n == 1 ? "1 player drives there" : n + " players drive there";

        // ------------------------------------------------------------------ the friends, wherever they are
        PersonDto[] _friends = new PersonDto[0]; float _friendsAt = -99f; string _friendsText = ""; bool _friendsLoading; public int FriendsVersion { get; private set; } public bool FriendsKnown { get; private set; } public PersonDto[] Friends => _friends; public bool SignedIn => _svc.Api.IsSignedIn; public bool InConvoy => _svc.Convoys.CurrentConvoyId != null;
        readonly HashSet<string> _invited = new HashSet<string>(); public bool Invited(string id) => _invited.Contains(id);
        /// <summary>The page is open: the friends who are online, first of all those who drive. Asked for at most every 20 seconds, and never while the page is shut.</summary>
        public async void LoadFriends()
        {
            if (_friendsLoading || !SignedIn || Time.unscaledTime - _friendsAt < 20f) return; _friendsLoading = true; _friendsAt = Time.unscaledTime;
            try { var r = await _svc.Friends.LoadFriends(); if (r.Ok) { var l = new List<PersonDto>(); foreach (var f in r.Value.items ?? new PersonDto[0]) if (f.presence != null && f.presence.online) l.Add(f); l.Sort((a, b) => (a.presence.activity == "driving" ? 0 : 1) - (b.presence.activity == "driving" ? 0 : 1)); _friends = l.ToArray(); var sb = new System.Text.StringBuilder(); foreach (var f in l) sb.Append(f.display_name).Append(": ").Append(DoingOf(f)).Append("; "); string now = sb.ToString(); if (!FriendsKnown || now != _friendsText) { _friendsText = now; FriendsKnown = true; FriendsVersion++; Debug.Log($"[People] friends online={l.Count} {now}"); } } }
            finally { _friendsLoading = false; }
        }
        public string DoingOf(PersonDto f) => FriendsRules.ActivityText(new PersonCard { HasPresence = true, Online = true, Activity = f.presence.activity ?? "", Route = f.presence.route_code ?? "", City = f.presence.city_slug ?? "" }, DateTimeOffset.UtcNow);
        /// <summary>A friend is in another city and a road leads there: that road's goal.</summary>
        public CarNav.CityGoal? WayTo(PersonDto f)
        {
            string city = f.presence.city_slug; if (_nav == null || string.IsNullOrEmpty(city) || f.presence.activity == "menu" || _route != null && DriveRegions.Get(_route.routeId).CityId == city) return null; foreach (var c in _nav.Cities()) if (DriveRegions.Known(c.Route) && DriveRegions.Get(c.Route).CityId == city) return c; return null;
        }
        public async void Invite(PersonDto f)
        {
            string n = (f.display_name ?? "").Replace('<', ' '); if (!_invited.Add(f.player_id)) return; FriendsVersion++; var r = await _svc.Convoys.InviteFriend(f.player_id); if (r.Ok) Say(n + " is invited to your convoy", Severity.Success); else { if (r.ErrorCode != "already_invited") { _invited.Remove(f.player_id); FriendsVersion++; } Say(r.UserMessage, Severity.Warning); }
        }

        // ------------------------------------------------------------------ convoy invitations
        /// <summary>The bell's count is asked for anyway (NotificationService); only when it has grown the invitations are read.</summary>
        async void Invites()
        {
            if (_loading || Time.unscaledTime < _nextInvites || !_svc.Api.IsSignedIn || _svc.Profile == null || _svc.Convoys.CurrentConvoyId != null) return; int n = _svc.Notifications.UnreadCount; if (n <= _unread) { _unread = n; return; } _unread = n; _nextInvites = Time.unscaledTime + 20f; _loading = true;
            try
            {
                var r = await _svc.Convoys.Invites(); if (!r.Ok || r.Value.items == null) return;
                foreach (var i in r.Value.items) if (_shownInvites.Add(i.invite_id)) { string id = i.invite_id; Put(new Ask { Icon = "ic_people", Text = (i.from != null && !string.IsNullOrEmpty(i.from.display_name) ? i.from.display_name.Replace('<', ' ') : "A friend") + " invites you to a convoy", More = (i.convoy_name ?? "").Replace('<', ' '), Yes = "Open", No = "Later", Do = () => { if (OpenConvoys != null) OpenConvoys(); }, Until = Time.unscaledTime + 30f }); }
            }
            finally { _loading = false; }
        }

        // ------------------------------------------------------------------ the card
        void Put(Ask a) { if (a.Until <= 0f) a.Until = Time.unscaledTime + 25f; if (_asks.Count > 5) _asks.RemoveAt(1); _asks.Add(a); Debug.Log("[People] asks: " + a.Text); }

        void Update()
        {
            if (Time.unscaledTime >= _nextScan) { _nextScan = Time.unscaledTime + 0.25f; Scan(); if (_drive.Active) { Invites(); Meets(); } }
            for (int i = _asks.Count - 1; i >= 0; i--) if (_asks[i].Else && Time.unscaledTime > _asks[i].Until) { var e = _asks[i]; _asks.RemoveAt(i); if (_shown == e) { _shown = null; if (_card != null) _card.SetActive(false); } e.Do(); return; } else if (Time.unscaledTime > _asks[i].Until || _asks[i].Holds != null && !_asks[i].Holds()) _asks.RemoveAt(i);
            var a = _drive.Active && _asks.Count > 0 ? _asks[0] : null; if (a != _shown) { _shown = a; if (a != null && _card == null) Build(); if (_card != null) _card.SetActive(a != null); if (a != null) Write(a); }
            if (a == null) return; if (UnityEngine.Input.GetKeyDown(KeyCode.Y)) Close(true); else if (UnityEngine.Input.GetKeyDown(KeyCode.N)) Close(false);
        }
        void Close(bool yes) { var a = _shown; if (a == null) return; _asks.Remove(a); _shown = null; _card.SetActive(false); Debug.Log($"[People] card: {(yes ? a.Yes : a.No)}"); if (yes) a.Do?.Invoke(); else a.Leave?.Invoke(); }
        void Write(Ask a) { _icon.sprite = Brand.Icon(a.Icon); Words(_text, a.Text, 32); Words(_more, a.More ?? "", 26); _yes.text = a.Yes; _no.text = a.No; }

        const float Room = 560f;
        /// <summary>A long name makes the words a little smaller before anything is cut.</summary>
        static void Words(Text t, string s, int size) { t.fontSize = size; t.text = s; while (t.fontSize > size - 8 && t.preferredWidth > Room) t.fontSize--; t.name = ""; CarGlance.Fit(t, s, Room); }

        void Build()
        {
            var canvas = UIKit.CreateCanvas("RoadPeople", 22); _card = canvas.gameObject; var stage = UIKit.Box(canvas.transform, "Stage", Color.clear, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-960, -540), new Vector2(960, 540)); stage.GetComponent<Image>().raycastTarget = false; stage.gameObject.AddComponent<StageFitter>();
            const float w = 1040f, h = 132f; var c = Ui.Rounded(stage, "Ask", Back, 1410f - w, 226, w, h, 34); c.raycastTarget = true; _icon = Ui.Icon(c.transform, "ic_people", Brand.Gold, 30, 36, 60); _text = Ui.Label(c.transform, "", "Bold", 32, Color.white, 112, 20, Room, 46, TextAnchor.MiddleLeft); _more = Ui.Label(c.transform, "", "Regular", 26, Mild, 112, 68, Room, 38, TextAnchor.MiddleLeft);
            var y = Ui.Rounded(c.transform, "Yes", Brand.Gold, w - 340, 20, 156, 92, 26); _yes = Ui.Label(y.transform, "", "ExtraBold", 32, Brand.Ink, 0, 0, 156, 92, TextAnchor.MiddleCenter); Ui.Click(y.transform, "Btn_PeopleYes", 0, 0, 156, 92, () => Close(true));
            var n = Ui.Rounded(c.transform, "No", Faint, w - 172, 20, 152, 92, 26); _no = Ui.Label(n.transform, "", "SemiBold", 29, Color.white, 0, 0, 152, 92, TextAnchor.MiddleCenter); Ui.Click(n.transform, "Btn_PeopleNo", 0, 0, 152, 92, () => Close(false));
        }
    }
}
