using ARO.NetCore;
using ARO.Vehicles;
using ARO.World;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// Help on the road (owner, 2026-12-26: a car may crash or get stuck "until they have called emergency so that they will come ... or take the car to start moving. Then maybe the car will transfer to garage").
    /// It sees when the player's vehicle cannot go on (TroubleWatch), offers the call, lets the ARO Assist recovery truck drive up along the road, and does what the driver picks: a quick fix to drive on slowly, or
    /// the ride to the garage on the truck. The rules and times are HelpCall's, the way is HelpPath's; the server's own damage figure and repair price stay what they are: nothing is paid here.
    /// </summary>
    public class RoadsideHelp : MonoBehaviour
    {
        DrivingSession _s; PumpStop _pump; RouteDefinition _route; readonly TroubleWatch _watch = new TroubleWatch(); readonly HelpCall _call = new HelpCall(); VehicleController _v; Rigidbody _rb; float _serverDamage, _length = 4.6f, _rest = 0.05f;
        HelpPath _path; TrafficModelFactory.Body _truck; Vector3 _truckAt; float _ahead, _away, _back, _black, _blackTo; Vector3 _from; Quaternion _fromRot; bool _landed, _towed; HelpStage _was;
        GameObject _root, _panel; RectTransform _box; Text _title, _sub; Image _bar, _shade; GameObject _track; Button _one, _two; Text _oneT, _oneS, _twoT, _twoS; Text _shadeT;
        /// <summary>The game's Garage takes over (GameFlow opens it on the repair page). Null, or false as its answer: there is no garage to open here (a test page), and the vehicle comes back to the road by itself.</summary>
        public System.Func<bool> OpenGarage;
        /// <summary>Where nobody should be towed away (a race on the raceway): no offer and no truck.</summary>
        public bool Off;
        public HelpStage Stage => _call.Stage; public TroubleKind Trouble => _call.Kind;

        public void Init(DrivingSession s) { _s = s; _route = s.Route; s.VehicleSpawned += Hook; Build(); }

        void Hook(VehicleController v)
        {
            if (_pump == null) _pump = FindAnyObjectByType<PumpStop>(); if (OpenGarage == null) { var flow = FindAnyObjectByType<GameFlow>(); if (flow != null) OpenGarage = flow.OpenGarageFromRoad; }
            EndScene(); _call.Reset(); _watch.Reset(); _v = v; _rb = v != null ? v.GetComponent<Rigidbody>() : null; _serverDamage = v != null ? v.damagePct : 0f; if (v == null) return;
            float lo = 0f, hi = 0f; foreach (var b in v.GetComponents<BoxCollider>()) { lo = Mathf.Min(lo, b.center.z - b.size.z / 2f); hi = Mathf.Max(hi, b.center.z + b.size.z / 2f); } if (hi - lo > 1f) _length = hi - lo; v.Held = false;
        }

        // ---------------------------------------------------------------- the driver's word
        public void Call()
        {
            if (_v == null || !_call.Call()) return; _word = null; var t = _v.transform; _path = HelpPath.Find(_route != null ? _route.Model : null, t.position.x, t.position.z, t.forward.x, t.forward.z, t.position.y);
            var m = TrafficModelFactory.Load("recovery_01"); _truck = m != null ? TrafficModelFactory.Create(m, null, 2, null) : null; _ahead = -HelpPath.StartBehind; _away = _back = 0f; _landed = false; _towed = m == null || _length > m.DeckLength; if (_truck != null) { var c = _truck.Go.GetComponent<Collider>(); if (c != null) c.enabled = false; }
            Debug.Log($"[Help] called for {_call.Kind} on road '{_path.RoadId}' lane={_path.Lane:F1} truck={(m != null ? "ready" : "MISSING")}"); PlaceTruck(0f);
        }
        public void Choose(HelpChoice c)
        {
            if (_v == null || !_call.Choose(c)) return; var t = _v.transform; _from = t.position; _fromRot = t.rotation; _v.Held = true; if (_rb != null) { _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; _rb.isKinematic = true; }
            Debug.Log($"[Help] choice {c}");
        }

        // ---------------------------------------------------------------- every frame
        void Update()
        {
            if (_s == null || _v == null) { Show(false); return; }
            if (!_s.Active) { Show(false); if (_black > 0f) { _black = _blackTo = 0f; Shade(); } return; }
            if (Off) { if (_call.Stage != HelpStage.None) { EndScene(); _call.Reset(); _was = HelpStage.None; } Show(false); return; }
            float dt = Time.deltaTime; var t = _v.transform; bool ready = !_s.Holding; if (SmokeMode.Trouble != null && ready && _hurt >= 0f && (_hurt += dt) > 3f) { _hurt = -1f; Hurt(SmokeMode.Trouble); }
            if (_rolled > 0f && (_rolled -= dt) <= 0f) Debug.Log($"[Help] turned over: up={t.up.y:0.00} height={t.position.y:0.00}");
            var trouble = ready && _call.Stage <= HelpStage.Offered ? _watch.Step(dt, t.position.x, t.position.z, _v.SpeedKmh, _v.Pedal, _v.HandbrakeOn, t.up.y, _v.fuelL, _v.damagePct, _pump != null && _pump.AtPump) : TroubleKind.None;
            bool finished = _call.Step(dt, trouble);
            if (_call.Stage != _was)
            {
                if (_was == HelpStage.Done && _call.Stage == HelpStage.None) EndScene(); _was = _call.Stage; Debug.Log($"[Help] stage={_call.Stage} trouble={_call.Kind} damage={_v.damagePct:F0} fuel={_v.fuelL:F0}"); Draw();
                if (_call.Stage == HelpStage.Here) { _v.Held = true; if (SmokeMode.Help != null) _auto = Time.unscaledTime + 3f; } if (_call.Stage == HelpStage.Offered && SmokeMode.Help != null) _auto = Time.unscaledTime + 3f;
            }
            if (_auto > 0f && Time.unscaledTime > _auto) { _auto = -1f; if (_call.Stage == HelpStage.Offered) Call(); else if (_call.Stage == HelpStage.Here) Choose(SmokeMode.Help == "garage" ? HelpChoice.Garage : HelpChoice.GetMoving); }
            if (_call.Stage == HelpStage.Offered && UnityEngine.Input.GetKeyDown(KeyCode.G)) Call(); else if (_call.Stage == HelpStage.Here) { if (UnityEngine.Input.GetKeyDown(KeyCode.G)) Choose(HelpChoice.GetMoving); else if (UnityEngine.Input.GetKeyDown(KeyCode.B)) Choose(HelpChoice.Garage); }
            if (_call.Stage == HelpStage.Coming) PlaceTruck(_call.Share); else if (_call.Stage == HelpStage.Here) BackUp(dt);
            else if (_call.Stage == HelpStage.Working) { BackUp(dt); Work(_call.Share); }
            else if (_call.Stage == HelpStage.Done) Leave(dt);
            if (finished) Finish(); Beacons(); Shade(); Show(_call.Stage != HelpStage.None || Time.unscaledTime < _noteTo); if (_call.Stage == HelpStage.Coming || _call.Stage == HelpStage.Working) Progress();
        }
        float _auto = -1f, _hurt;

        /// <summary>Test pages only: brings the trouble about, so that pictures of it can be taken.</summary>
        float _rolled;
        void Hurt(string how)
        {
            var look = _v.GetComponent<VehicleDamageLook>(); float w = 0.9f, l = _length / 2f; Debug.Log("[Help] test trouble: " + how);
            if (look != null && (how == "dead" || how == "crash")) { look.Dent(new Vector3(0.5f, 0.65f, l), new Vector3(-0.1f, 0f, -1f), 38f); look.Dent(new Vector3(w, 0.6f, 0.5f), Vector3.left, 16f); look.Dent(new Vector3(-0.6f, 0.6f, -l), Vector3.forward, 9f); }
            if (how == "dead") _v.damagePct = 100f; else if (how == "crash") _v.damagePct = 82f; else if (how == "fuel") _v.fuelL = 0f; else if (how == "stuck" && _rb != null) _rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;
            else if (how == "roll") { var to = _v.transform.position + Vector3.up * 2.3f; var on = _v.transform.rotation * Quaternion.Euler(0f, 0f, 178f); if (_rb != null) { _rb.linearVelocity = _rb.angularVelocity = Vector3.zero; _rb.position = to; _rb.rotation = on; _rb.WakeUp(); } _v.transform.SetPositionAndRotation(to, on); Physics.SyncTransforms(); _rolled = 3f; if (look != null) look.Dent(new Vector3(w, 0.8f, 0.3f), Vector3.left, 22f); }
        }

        void PlaceTruck(float share)
        {
            if (_truck == null) return; MoveTruck(HelpPath.Ahead(share, Long, _truck.Model.Size.z));
        }
        /// <summary>It stopped a little ahead; now it backs up until its tail is near the vehicle.</summary>
        void BackUp(float dt)
        {
            if (_truck == null) return; bool moves = _back < 1f; if (_beep == null) { _beep = _truck.Go.AddComponent<AudioSource>(); var d = EngineTones.Beep(); var c = AudioClip.Create("beep", d.Length, 1, EngineTones.Rate, false); c.SetData(d, 0); _beep.clip = c; _beep.loop = true; _beep.playOnAwake = false; _beep.spatialBlend = 0f; _beep.volume = 0.16f * ARO.Core.RuntimeSettings.EngineVolume; }
            if (moves != _beep.isPlaying) { if (moves) _beep.Play(); else _beep.Stop(); }
            _back = Mathf.Min(1f, _back + dt / 3.2f); float l = _truck.Model.Size.z; MoveTruck(Mathf.Lerp(HelpPath.StopAhead(Long, l), HelpPath.BackedUp(Long, l), Mathf.SmoothStep(0f, 1f, _back)), true);
        }
        AudioSource _beep;
        float Long => _towed ? Mathf.Min(_length, 9f) : _length;
        void MoveTruck(float ahead, bool straight = false)
        {
            const float axle = 2.4f; Vector3 G(float d) { _path.At(ahead + d, straight ? _path.Lane : _path.Right(ahead + d, Long, _truck.Model.Size.z), out var p, out _); return new Vector3(p.X, Ground(p.X, p.Z, p.Y), p.Z); }
            var b = G(-axle); var f = G(axle); var mid = (b + f) / 2f; if ((f - b).sqrMagnitude < 0.01f) return; if (_truckAt != Vector3.zero) _truck.Roll(Vector3.Distance(mid, _truckAt) * (ahead < _ahead ? -1f : 1f)); _truckAt = mid; _ahead = ahead; _truck.Go.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(f - b, Vector3.up));
        }
        float Ground(float x, float z, float near) => _route != null && _route.Model != null ? _route.GroundY(x, z, near) : _s.Streamer != null && _s.Streamer.GroundBelow(new Vector3(x, near + 2f, z), _v.transform, out float g, near + 2f) ? g : near;

        /// <summary>Where the vehicle stands on the road again, upright, `ahead` metres along it.</summary>
        void Standing(float ahead, out Vector3 at, out Quaternion rot)
        {
            Vector3 G(float d) { _path.At(ahead + d, _path.Lane, out var p, out _); return new Vector3(p.X, Ground(p.X, p.Z, p.Y), p.Z); }
            var b = G(-1.3f); var f = G(1.3f); at = (b + f) / 2f + Vector3.up * _rest; rot = Quaternion.LookRotation(f - b, Vector3.up);
        }

        void Work(float share)
        {
            Standing(0f, out var at, out var rot); var t = _v.transform; float first = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(share / 0.45f));
            var p = Vector3.Lerp(_from, at, first); p.y += Mathf.Sin(Mathf.PI * first) * (Vector3.Angle(_fromRot * Vector3.up, Vector3.up) > 35f ? 1.1f : 0.12f); var q = Quaternion.Slerp(_fromRot, rot, first);      // set upright and back on the road, as with a crane
            if (_call.Choice == HelpChoice.Garage && share > 0.45f && _truck != null && !_towed)
            {   // the winch pulls it up over the tail onto the deck
                float up = Mathf.SmoothStep(0f, 1f, (share - 0.45f) / 0.55f); OnDeck(out var deck, out var deckRot); var tail = _truck.Go.transform; var flat = Vector3.Lerp(at, deck, up); 
                float back = _truck.Model.Centre.z - _truck.Model.Size.z / 2f, climb = Mathf.InverseLerp(back - _length * 0.5f + 0.5f, back + _length * 0.30f, tail.InverseTransformPoint(flat).z);      // from where its front wheels meet the tail to where its rear wheels are up
                flat.y = Mathf.Lerp(at.y, deck.y, Mathf.SmoothStep(0f, 1f, climb)); float lean = Mathf.Sin(Mathf.PI * climb) * -10f; p = flat; q = Quaternion.Slerp(rot, deckRot, up) * Quaternion.Euler(lean, 0f, 0f);
            }
            t.SetPositionAndRotation(p, q);
        }
        void OnDeck(out Vector3 at, out Quaternion rot) { var g = _truck.Go.transform; at = g.TransformPoint(_truck.Model.Deck) + g.up * _rest; rot = g.rotation; }

        void Finish()
        {
            HelpCall.After(_call.Choice, _v.damagePct, _serverDamage, _v.fuelL, _v.definition != null ? _v.definition.fuelCapacityL : 60f, out float d, out float f); _v.fuelL = f;
            if (_call.Choice == HelpChoice.GetMoving) { _v.damagePct = d; Release(); _word = _call.Kind == TroubleKind.NoFuel ? "Fuel for the next station. Drive safely." : _v.damagePct >= EngineHealth.Trouble ? "Not at full strength: drive to a garage soon." : "Drive safely."; }
            _blackTo = _call.Choice == HelpChoice.Garage ? 1f : 0f; Draw();
        }

        /// <summary>The last seconds of the scene: the truck drives off, with the vehicle on it when it goes to the garage; the picture goes dark, and the garage opens.</summary>
        void Leave(float dt)
        {
            _away = Mathf.Min(_away + dt * 3.2f, 13f); if (_truck != null) MoveTruck(_ahead + _away * dt, true);
            if (_call.Choice != HelpChoice.Garage || _landed) return; var t = _v.transform;
            if (_truck != null && !_towed) { OnDeck(out var at, out var rot); t.SetPositionAndRotation(at, rot); }
            else if (_truck != null) { Standing(_ahead - HelpPath.BackedUp(Long, _truck.Model.Size.z), out var at, out var rot); t.SetPositionAndRotation(at, rot); }      // too long for the deck: it follows on the bar
            if (_black < 0.98f && _call.Time < HelpCall.DoneSeconds - 0.15f) return;
            _landed = true; _call.Arrive(); HelpCall.After(HelpChoice.Garage, _v.damagePct, _serverDamage, _v.fuelL, _v.fuelL, out float d, out _); float before = _v.damagePct; _v.damagePct = d; Standing(0f, out var p, out var q); t.SetPositionAndRotation(p, q); Release(); _black = 1f; _blackTo = 0f;
            Debug.Log($"[Help] garage: damage {before:F0} -> {d:F0} (what the server knows)"); bool opened = OpenGarage != null && OpenGarage(); if (!opened) { _word = null; Note("Your " + Kind + " is repaired", "Back on the road. Drive safely."); }
        }

        void Release() { _v.Held = false; if (_rb != null) { if (SmokeMode.Trouble == "stuck") _rb.constraints = RigidbodyConstraints.None; _rb.isKinematic = false; _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; } _watch.Reset(); }
        void EndScene() { if (_truck != null && _truck.Go != null) Destroy(_truck.Go); _truck = null; _truckAt = Vector3.zero; if (_v != null && _rb != null && (_v.Held || _rb.isKinematic) && !_v.IsRemote) Release(); _blackTo = 0f; }

        void Beacons()
        {
            if (_truck == null) return; float p = Mathf.Repeat(Time.time * 1.7f, 1f); bool a = p < 0.12f || p > 0.20f && p < 0.32f, b = p > 0.5f && (p < 0.62f || p > 0.70f && p < 0.82f); bool dark = VehicleSky.Light < 0.35f;
            _truck.Beacon(a, b, _call.Stage != HelpStage.Done && _call.Stage != HelpStage.Coming || _call.Stage == HelpStage.Coming && _call.Share > 0.6f, dark ? 1f : 0f);
        }

        // ---------------------------------------------------------------- the panel: near-black glass, gold and white, one thing to decide at a time
        void Build()
        {
            var canvas = UIKit.CreateCanvas("RoadsideHelp", 6); _root = canvas.gameObject; transform.SetParent(_root.transform, false); var t = canvas.transform;
            _shade = UIKit.Box(t, "Dark", new Color(0f, 0f, 0f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).GetComponent<Image>(); _shade.raycastTarget = false; _shadeT = UIKit.Label(_shade.transform, "", 34, Brand.Gold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var go = new GameObject("Panel", typeof(RectTransform)); go.transform.SetParent(t, false); _panel = go; _box = (RectTransform)go.transform; _box.anchorMin = _box.anchorMax = _box.pivot = new Vector2(0.5f, 1f); _box.sizeDelta = new Vector2(W, H); _box.anchoredPosition = new Vector2(0f, -22f);      // over the sky: the car and the road stay in view, on a phone too
            Image Back(string name, float h) { var b = Ui.Outlined(_box, name, new Color(0.035f, 0.037f, 0.042f, 0.90f), new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, 0.55f), 0, 0, W, h, 22f); b.raycastTarget = false; return b; } _tall = Back("BackTall", H).gameObject; _low = Back("Back", Low).gameObject;
            Ui.Disc(_box, "IconBack", new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, 0.16f), 20, 16, 52); Ui.Icon(_box, "ic_wrench", Brand.Gold, 33, 29, 26);
            _title = Ui.Label(_box, "", "Bold", 24, Color.white, 88, 13, W - 104, 32); _sub = Ui.Label(_box, "", "Medium", 17, Brand.Muted, 88, 44, W - 104, 24);
            _track = Ui.Rounded(_box, "Track", new Color(1f, 1f, 1f, 0.12f), 88, 75, W - 116, 6, 3f).gameObject; _bar = Ui.Rounded(_track.transform, "Fill", Brand.Gold, 0, 0, W - 116, 6, 3f);
            (_one, _oneT, _oneS) = Choice("Btn_HelpOne", 20, true, () => { if (_call.Stage == HelpStage.Offered) Call(); else Choose(HelpChoice.GetMoving); }); (_two, _twoT, _twoS) = Choice("Btn_HelpTwo", 20 + (W - 40 + 14) / 2f, false, () => Choose(HelpChoice.Garage));
            _panel.SetActive(false);
        }
        const float W = 600f, H = 168f, Low = 94f; GameObject _tall, _low; float _noteTo = -1f;

        (Button, Text, Text) Choice(string name, float x, bool gold, System.Action act)
        {
            float w = (W - 40 - 14) / 2f, h = 68f; var back = gold ? Ui.Rounded(_box, name + "Back", Brand.Gold, x, 86, w, h, 16f) : Ui.Outlined(_box, name + "Back", new Color(1f, 1f, 1f, 0.07f), new Color(1f, 1f, 1f, 0.35f), x, 86, w, h, 16f);
            var ink = gold ? Brand.Ink : Color.white; var a = Ui.Label(back.transform, "", "Bold", 20, ink, 0, 10, w, 26, TextAnchor.MiddleCenter); var b = Ui.Label(back.transform, "", "Medium", 14, gold ? new Color(ink.r, ink.g, ink.b, 0.75f) : Brand.Muted, 0, 36, w, 22, TextAnchor.MiddleCenter);
            var click = Ui.Click(back.transform, name, 0, 0, w, h, () => { Debug.Log("[Help] button " + name); act(); }); return (click, a, b);
        }

        string _word; string Kind => _v != null && _v.definition != null && _v.definition.category != VehicleCategory.Car ? "vehicle" : "car";
        void Draw()
        {
            var k = _call.Stage; if (k == HelpStage.None) return; bool offered = k == HelpStage.Offered, here = k == HelpStage.Here, bar = k == HelpStage.Coming || k == HelpStage.Working; string veh = Kind;
            _one.transform.parent.gameObject.SetActive(offered || here); _two.transform.parent.gameObject.SetActive(here); _track.SetActive(bar); _tall.SetActive(offered || here); _low.SetActive(!(offered || here)); _noteTo = -1f;
            _title.text = offered ? TroubleWatch.Title(_call.Kind) : k == HelpStage.Coming ? "Help is on the way" : here ? "How can we help?" : k == HelpStage.Working ? (_call.Choice == HelpChoice.Garage ? "Loading your " + veh : "Working on your " + veh) : _call.Choice == HelpChoice.Garage ? "On the way to the garage" : "You can drive on";
            _sub.text = offered ? "Call for help, and our truck comes to you." : k == HelpStage.Coming ? "Stay with your " + veh + "." : here ? "Pick one. Help on the road is free." : k == HelpStage.Working ? "This takes a moment." : _call.Choice == HelpChoice.Garage ? "Sit back." : _word ?? "Drive safely.";
            if (offered) { _oneT.text = "Call for help"; _oneS.text = "or press G"; }
            if (here) { _oneT.text = "Get me moving"; _oneS.text = _call.Kind == TroubleKind.NoFuel ? "Fuel for the next station  (G)" : "A quick fix, then drive slowly  (G)"; _twoT.text = "Take me to the garage"; _twoS.text = "On the truck, for a full repair  (B)"; }
            LogPlace();
        }
        /// <summary>A last word on the same panel, readable over any sky: what was done, for a few seconds.</summary>
        void Note(string title, string sub) { _one.transform.parent.gameObject.SetActive(false); _two.transform.parent.gameObject.SetActive(false); _track.SetActive(false); _tall.SetActive(false); _low.SetActive(true); _title.text = title; _sub.text = sub; _noteTo = Time.unscaledTime + 5.5f; }
        void Progress()
        {
            _bar.rectTransform.sizeDelta = new Vector2(Mathf.Max(8f, (W - 116f) * _call.Share), 6f); if (_call.Stage == HelpStage.Coming && _truck != null) { int m = Mathf.Max(0, Mathf.RoundToInt(Vector3.Distance(_truck.Go.transform.position, _v.transform.position) / 5f) * 5); _sub.text = m > 14 ? "Our truck is " + m + " m away." : "Our truck is here."; }
        }
        void Show(bool on)
        {
            if (_panel == null) return; on &= !CarScreen.Covers; if (on) TouchControls.Quiet(); if (_panel.activeSelf != on) _panel.SetActive(on);
            if (on && _up != CarScreen.Inside) { _up = CarScreen.Inside; _box.anchorMin = _box.anchorMax = _box.pivot = new Vector2(0.5f, _up ? 1f : 0f); _box.anchoredPosition = new Vector2(0f, _up ? -170f : 150f); LogPlace(); }      // from the driver's seat it hangs above the road, clear of the speed meter and the map
        }
        bool _up;
        void Shade()
        {
            if (_blackTo > 0f && _call.Stage == HelpStage.Done && _call.Time < HelpCall.DoneSeconds - 1.1f) return; _black = Mathf.MoveTowards(_black, _blackTo, Time.unscaledDeltaTime * 1.1f); var c = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, _black)); if (_shade.color != c) { _shade.color = c; _shadeT.color = new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, c.a); _shadeT.text = _black > 0.01f ? "To the garage" : ""; }
        }
        /// <summary>Where the buttons are, for the browser test (fractions of the screen, origin top-left).</summary>
        void LogPlace()
        {
            foreach (var b in new[] { _one, _two }) if (b.gameObject.activeInHierarchy || b.transform.parent.gameObject.activeSelf) { var k = new Vector3[4]; ((RectTransform)b.transform).GetWorldCorners(k); Debug.Log($"[Help] {b.name} x={(k[0].x + k[2].x) * 0.5f / Screen.width:0.000} y={1f - (k[0].y + k[2].y) * 0.5f / Screen.height:0.000}"); }
        }
    }
}
