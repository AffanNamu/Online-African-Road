using System.Collections;
using System.Collections.Generic;
using ARO.NetCore;
using ARO.World;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// The roads that lead out of a map (NetCore.RoadNetwork): a sign comes up as the car nears the end of such a road, and at its end the next map is loaded and the car goes on there, on the other side of the same road.
    /// Changing the map is the world reload the world map already uses (GameFlow.TravelTo); a cover stays on the screen until the new map stands.
    /// </summary>
    public class GateKeeper : MonoBehaviour
    {
        /// <summary>Why the player cannot leave this map now (a job, a bus route, a convoy), or null; and the way through a gate. Set by GameFlow.</summary>
        public System.Func<string> Blocked; public System.Action<Gate> Go;
        DrivingSession _drive; readonly List<GatePlace> _places = new List<GatePlace>(); GatePlace _near; CanvasGroup _card; Text _to, _by, _hint; bool _leaving;

        static Gate _coming; static string _with; static RoadNetwork _net;
        public static RoadNetwork Network
        {
            get { if (_net != null) return _net; var ta = Resources.Load<TextAsset>("WorldMap/road_network"); _net = new RoadNetwork(ta != null ? JsonUtility.FromJson<RoadNetworkData>(ta.text) : null); return _net; }
        }

        /// <summary>Null for a map no road leads out of.</summary>
        public static GateKeeper Create(DrivingSession drive, RouteDefinition route)
        {
            var g = new GameObject("GateKeeper").AddComponent<GateKeeper>(); g._drive = drive;
            foreach (var q in Network.GatesOf(route.Model.Spec.routeId)) { var p = GatePlace.Of(route.Model, q); if (p != null) g._places.Add(p); else Debug.LogWarning("[Gate] " + q.Link.id + ": this map has no road " + q.Here.corridor); }
            if (g._places.Count == 0) { Destroy(g.gameObject); return null; }
            Debug.Log("[Gate] " + g._places.Count + " roads lead out: " + string.Join(", ", g._places.ConvertAll(p => p.Gate.There.name + " at (" + p.At.X.ToString("F0") + ", " + p.At.Z.ToString("F0") + ")"))); return g;
        }

        // ------------------------------------------------------------------ coming in
        /// <summary>The next drive starts at the far side of this gate, in this vehicle.</summary>
        public static void ComeThrough(Gate g, string vehicleId) { _coming = g; _with = vehicleId; }
        /// <summary>The vehicle the player came through the gate in, or null.</summary>
        public static string ComingVehicle => _coming != null ? _with : null;
        /// <summary>Where a car that came through a gate starts in this map; false (and forgotten) when it did not, or the map is another one.</summary>
        public static bool TakeArrival(RouteModel m, out Vector3 at, out Quaternion facing, float further = 0f)
        {
            at = Vector3.zero; facing = Quaternion.identity; var g = _coming; _coming = null; if (g == null || m == null || g.There.route != m.Spec.routeId) return false;
            var p = GatePlace.Of(m, new Gate { Link = g.Link, Here = g.There, There = g.Here }, further); if (p == null) return false;
            at = new Vector3(p.ArriveAt.X, p.ArriveAt.Y, p.ArriveAt.Z); facing = Quaternion.LookRotation(new Vector3(p.ArriveFacing.X, 0f, p.ArriveFacing.Z)); Debug.Log("[Gate] arrived from " + g.Here.name + " in " + g.There.name + " at (" + at.x.ToString("F0") + ", " + at.z.ToString("F0") + ")"); return true;
        }

        // ------------------------------------------------------------------ going out
        void Update()
        {
            if (_leaving) return; float left = -1f; GatePlace near = null;
            if (_drive.Active && _drive.Vehicle != null) { var t = _drive.Vehicle.transform; var p = t.position; var f = t.forward; foreach (var g in _places) { float m = g.MetresLeft(new V3(p.x, p.y, p.z), f.x, f.z); if (m >= 0f && (near == null || m < left)) { near = g; left = m; } } }
            if (near != null) { if (_card == null) Build(); if (near != _near) { _near = near; _to.text = near.Gate.There.name; _by.text = By(near.Gate); } string no = Blocked?.Invoke(); _hint.text = no ?? "Keep driving to go on to " + near.Gate.There.name; _hint.color = no != null ? Brand.Bad : Brand.Muted; if (no != null) left = float.MaxValue; }
            if (_card != null) { _card.alpha = CarScreen.Covers ? 0f : Mathf.MoveTowards(_card.alpha, near != null ? 1f : 0f, Time.unscaledDeltaTime * 4f); if (_card.gameObject.activeSelf != _card.alpha > 0f) _card.gameObject.SetActive(_card.alpha > 0f); }
            if (near == null || left > GatePlace.LeaveMetres || Go == null) return;
            _leaving = true; Pass(near.Gate, _drive); StartCoroutine(Leave(near.Gate));
        }

        /// <summary>The car goes through: the cover comes up, and what the player has with them (load, body, vehicle) is remembered for the other side.</summary>
        public static void Pass(Gate g, DrivingSession drive) { Debug.Log("[Gate] leaving by " + g.Link.id + " for " + g.There.route); TravelCover.Show(g); ContractDesk.Leave(g, drive.Vehicle); TrailerYard.TakeAlong(); ComeThrough(g, drive.VehicleId); }
        /// <summary>The way on did not open after all (the server could not be asked): the player stays in this map.</summary>
        public void Stay() { _leaving = false; _coming = null; TravelCover.Release(); TravelCover.Hide(); }
        /// <summary>Test pages with a convoy: as if the car had come to the end of this road out of the map.</summary>
        public void TestLeave() { if (_leaving || _places.Count == 0 || _drive.Vehicle == null) return; var no = Blocked?.Invoke(); if (no != null) { Debug.Log("[Gate] cannot leave: " + no); return; } _leaving = true; var g = _places[0].Gate; Pass(g, _drive); StartCoroutine(Leave(g)); }

        IEnumerator Leave(Gate g) { yield return null; yield return null; Go(g); }                 // the cover is on the screen before the world goes

        static string By(Gate g) => g.Link.km >= 5f ? Mathf.RoundToInt(g.Link.km) + " km  ·  " + g.Link.road : g.Link.road;

        void Build()
        {
            var c = UIKit.CreateCanvas("RoadSign", 40); c.transform.SetParent(transform, false); var root = new GameObject("Card", typeof(RectTransform), typeof(CanvasGroup)); var rt = Ui.Place(root, c.transform, Ui.Anchor.TopLeft, 0, 150, 560, 150); rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, -150f); _card = root.GetComponent<CanvasGroup>(); _card.alpha = 0f; _card.blocksRaycasts = false;
            Ui.Outlined(root.transform, "Plate", new Color(0.035f, 0.045f, 0.06f, 0.94f), new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, 0.9f), 0, 0, 560, 150, 22, 2f); Ui.Rounded(root.transform, "Edge", Brand.Gold, 26, 28, 6, 94, 3);
            _to = Ui.Label(root.transform, "", "ExtraBold", 40, Color.white, 54, 18, 480, 52); _by = Ui.Label(root.transform, "", "SemiBold", 22, Brand.Gold, 54, 72, 480, 30); _hint = Ui.Label(root.transform, "", "Regular", 20, Brand.Muted, 54, 104, 480, 28);
        }

        /// <summary>Covers the screen while one map goes and the next one comes. It outlives the world reload, and goes when the car stands in the new map (or after a minute, or when the player has to sign in).</summary>
        public class TravelCover : MonoBehaviour
        {
            static TravelCover _up; CanvasGroup _group; RectTransform _bar; Text _what; float _t0, _gone = -1f; bool _hold;
            public static bool Up => _up != null;
            public static void Show(Gate g)
            {
                if (_up != null) Destroy(_up.gameObject); var c = UIKit.CreateCanvas("TravelCover", 950); DontDestroyOnLoad(c.gameObject); _up = c.gameObject.AddComponent<TravelCover>(); _up._group = c.gameObject.AddComponent<CanvasGroup>(); _up._t0 = Time.unscaledTime;
                UIKit.Box(c.transform, "Back", new Color(0.035f, 0.045f, 0.06f, 1f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var s = new GameObject("Stage", typeof(RectTransform)).GetComponent<RectTransform>(); s.SetParent(c.transform, false); s.anchorMin = s.anchorMax = s.pivot = new Vector2(0.5f, 0.5f); s.sizeDelta = new Vector2(1920, 1080);
                Ui.Label(s, g.Here.name, "SemiBold", 34, Brand.Muted, 260, 440, 500, 46, TextAnchor.MiddleRight); Ui.Label(s, g.There.name, "ExtraBold", 54, Color.white, 1160, 432, 560, 62, TextAnchor.MiddleLeft);
                Ui.Rounded(s, "Track", new Color(1f, 1f, 1f, 0.14f), 800, 459, 320, 8, 4); _up._bar = Ui.Disc(s, "Car", Brand.Gold, 800, 451, 24).rectTransform; Ui.Label(s, By(g), "SemiBold", 24, Brand.Gold, 660, 500, 600, 36, TextAnchor.MiddleCenter); _up._what = Ui.Label(s, "Loading map", "Regular", 24, Brand.Muted, 660, 552, 600, 36, TextAnchor.MiddleCenter);
            }
            /// <summary>The new map is there (or there is nothing to wait for).</summary>
            public static void Hide() { if (_up != null && _up._gone < 0f && !_up._hold) _up._gone = Time.unscaledTime; }
            /// <summary>A convoy travels: the cover stays, with a word on what it waits for, until everybody can go on together.</summary>
            public static void Hold(string what) { if (_up == null) return; _up._hold = true; if (what != null) _up._what.text = what; }
            public static void Release() { if (_up != null) _up._hold = false; }
            void Update()
            {
                float t = Time.unscaledTime - _t0; _bar.anchoredPosition = new Vector2(800f + 296f * (1f - Mathf.Exp(-t / 7f)), _bar.anchoredPosition.y); if (_gone < 0f && t > (_hold ? 200f : 60f)) _gone = Time.unscaledTime; if (_gone < 0f) return;
                _group.alpha = 1f - (Time.unscaledTime - _gone) * 3f; if (_group.alpha <= 0f) { _up = null; Destroy(gameObject); }
            }
        }
    }
}
