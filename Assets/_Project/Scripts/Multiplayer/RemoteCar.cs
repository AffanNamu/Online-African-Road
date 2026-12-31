using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;

namespace ARO.Multiplayer
{
    /// <summary>
    /// Another player's car as this player sees it: the same model they drive, their driver at the wheel in their own clothes, wheels that roll and steer, lamps, and their name above it. RemoteBody
    /// moves it and gives it its weight: it can be hit.
    /// </summary>
    [DefaultExecutionOrder(500)]                       // after VehicleAnimator, which rests the steering wheel of a car it cannot read
    public sealed class RemoteCar : MonoBehaviour
    {
        const float NameVisibleM = 140f;
        public VehicleController Vehicle { get; private set; }
        public string DefinitionId { get; private set; }
        public RemoteBody Body { get; private set; }

        struct Wheel { public Transform T; public bool Steer; public float Radius; public Quaternion Rest; public RemoteWheels Turn; }
        Wheel[] _wheels; VehicleAnimator _anim; float _wheelDeg, _steer; TextMesh _name, _word; float _wordUntil; Vector3 _wordAt; Vector3 _was; bool _hasWas;

        public static RemoteCar Create(NetworkVehicle owner, string id, byte look, string playerName)
        {
            if (!NetVisualContext.Definitions.TryGetValue(id, out var def)) { Debug.LogWarning("[Online] a player drives a model this game does not know: " + id); return null; }
            var v = TruckFactory.Create(def, owner.transform.position, owner.transform.rotation, NetVisualContext.BodyMaterial, NetVisualContext.WheelMaterial, localPlayer: false); if (v == null) return null;
            v.MakeRemote(true); v.name = "Player " + playerName;
            var c = v.gameObject.AddComponent<RemoteCar>(); c.Vehicle = v; c.DefinitionId = id; c._anim = v.GetComponent<VehicleAnimator>();
            var spec = VehicleCatalog.Find(id); c._wheelDeg = spec != null ? spec.SteerWheelDeg : 95f;
            int n = 0; foreach (var a in v.axles) { if (a.leftVisual != null) n++; if (a.rightVisual != null) n++; } c._wheels = new Wheel[n]; n = 0;
            foreach (var a in v.axles) { if (a.leftVisual != null) c._wheels[n++] = Of(a.leftVisual, a.left, a.steer); if (a.rightVisual != null) c._wheels[n++] = Of(a.rightVisual, a.right, a.steer); }
            bool person = DriverDresser.Dress(v.gameObject, look); c.AddName(def, playerName);
            c.Body = v.gameObject.AddComponent<RemoteBody>(); c.Body.Init(owner, v);
            Debug.Log($"[Online] {playerName} is here in {id}, look {look}, driver {(person ? "at the wheel" : "not modelled")}");
            return c;
        }

        static Wheel Of(Transform t, WheelCollider w, bool steer) => new Wheel { T = t, Steer = steer, Radius = w != null ? w.radius : 0.4f, Rest = t.localRotation, Turn = new RemoteWheels() };

        public void Apply(NetVehicleState s)
        {
            _steer = VehicleNetCodec.DequantizeSteer(s.Steer);
            Vehicle.ApplyRemoteState(VehicleNetCodec.Has(s.Flags, VehicleNetCodec.Lights), VehicleNetCodec.IndicatorOf(s.Flags),
                VehicleNetCodec.Has(s.Flags, VehicleNetCodec.Brake), VehicleNetCodec.Has(s.Flags, VehicleNetCodec.Reverse),
                VehicleNetCodec.Has(s.Flags, VehicleNetCodec.Horn), VehicleNetCodec.DequantizeSpeed(s.Speed), VehicleNetCodec.DequantizeDamage(s.Damage),
                VehicleNetCodec.Has(s.Flags, VehicleNetCodec.HighBeam), VehicleNetCodec.Has(s.Flags, VehicleNetCodec.Hazard));
        }

        void LateUpdate()
        {
            if (Vehicle == null) return;
            var at = transform.position; float moved = _hasWas ? Vector3.Dot(at - _was, transform.forward) : 0f; _was = at; _hasWas = true;
            float max = Vehicle.definition != null ? Vehicle.definition.stats.maxSteerDeg : 30f, turn = 0f;
            for (int i = 0; i < _wheels.Length; i++)
            {
                var w = _wheels[i]; if (w.T == null) continue; w.Turn.Step(moved, w.Radius, w.Steer ? _steer : 0f, max, Time.unscaledDeltaTime);
                w.T.localRotation = Quaternion.Euler(0f, w.Turn.SteerDeg, 0f) * Quaternion.Euler(w.Turn.RollDeg, 0f, 0f) * w.Rest; if (w.Steer) turn = w.Turn.SteerDeg / Mathf.Max(1f, max);
            }
            if (_anim != null) _anim.Pose(turn * _wheelDeg);              // the player's hands turn the wheel as the player does
            var cam = Camera.main; if (_name == null || cam == null) return;
            if (_word != null)
            {   // a word is as large on the screen from 15 metres as from 80: it is there to be read
                bool said = Time.unscaledTime < _wordUntil; if (_word.gameObject.activeSelf != said) _word.gameObject.SetActive(said);
                if (said)
                {   // right behind a tall car the place over its roof lies above the picture: then the word keeps to the upper edge
                    var over = transform.TransformPoint(_wordAt); var v = cam.WorldToViewportPoint(over); if (v.z > 0.5f && v.y > 0.8f) over = cam.ViewportToWorldPoint(new Vector3(v.x, 0.8f, v.z)); _word.transform.position = over; var to = over - cam.transform.position; _word.transform.rotation = Quaternion.LookRotation(to); _word.transform.localScale = Vector3.one * Mathf.Clamp(to.magnitude / 15f, 0.4f, 5.5f);
                }
            }
            var from = _name.transform.position - cam.transform.position; bool show = ARO.Core.RuntimeSettings.ShowPlayerNames && from.sqrMagnitude < NameVisibleM * NameVisibleM;      // the Show Player Names setting
            if (_name.gameObject.activeSelf != show) _name.gameObject.SetActive(show); if (show) _name.transform.rotation = Quaternion.LookRotation(from);
        }

        public void SetName(string s) { if (_name != null) _name.text = s; }

        /// <summary>What this player just said, in gold over their name.</summary>
        public void Say(string text)
        {
            if (_name == null) return;
            if (_word == null)
            {
                var go = new GameObject("Word"); go.transform.SetParent(transform, false); _wordAt = _name.transform.localPosition + new Vector3(0f, 0.55f, 0f); go.transform.localPosition = _wordAt; _word = go.AddComponent<TextMesh>(); _word.font = _name.font; go.GetComponent<MeshRenderer>().sharedMaterial = _name.font.material;
                _word.fontSize = 64; _word.characterSize = 0.075f; _word.fontStyle = FontStyle.Bold; _word.anchor = TextAnchor.LowerCenter; _word.color = new Color(0.976f, 0.710f, 0.129f);
            }
            _word.text = text; _wordUntil = Time.unscaledTime + RoadTalk.ShownS;
        }

        void AddName(VehicleDefinition def, string playerName)
        {
            float top = 0f; foreach (var b in GetComponents<BoxCollider>()) top = Mathf.Max(top, b.center.y + b.size.y / 2f); if (top < 1f) top = def.category == VehicleCategory.Car ? 1.6f : 3.4f;
            var go = new GameObject("Nameplate"); go.transform.SetParent(transform, false); go.transform.localPosition = new Vector3(0f, top + 0.65f, 0f);
            _name = go.AddComponent<TextMesh>(); var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); _name.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material;      // a text made in code has no material of its own
            _name.text = playerName; _name.fontSize = 48; _name.characterSize = 0.075f; _name.anchor = TextAnchor.MiddleCenter; _name.color = Color.white;
        }
    }
}
