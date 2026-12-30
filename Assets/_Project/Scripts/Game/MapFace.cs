using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>The picture of the map with everything that stands upright on it: the player's arrow, the others with their names, the pin of the destination. The same piece serves the tablet in the cabin, the small card outside and the big screen.</summary>
    public sealed class MapFace
    {
        sealed class Mark { public RectTransform Rt; public Image Arrow; public Text Name; public Image Back; }
        readonly RectTransform _area; readonly RawImage _pic; readonly RectTransform _you, _goal, _pick, _meet; readonly Text _goalName, _meetName; readonly Image _goalBack, _meetBack; readonly List<Mark> _others = new List<Mark>(); readonly float _w, _h, _k; readonly int _layer; readonly bool _names;
        public RectTransform Area => _area; public float Aspect => _w / _h;

        /// <summary>`k`: how large the signs are (1 = the tablet's own size). `names`: write who the others are and what the place is called.</summary>
        public MapFace(Transform parent, float x, float y, float w, float h, float k, bool names)
        {
            _w = w; _h = h; _k = k; _names = names; _layer = parent.gameObject.layer; _area = Ui.Box(parent, "Map", x, y, w, h); _area.gameObject.AddComponent<RectMask2D>();
            var go = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)); Ui.Place(go, _area, Ui.Anchor.TopLeft, 0, 0, w, h); _pic = go.GetComponent<RawImage>(); _pic.raycastTarget = false; _pic.color = new Color(0.039f, 0.051f, 0.071f);
            _goal = Sign("Goal", 46f * k, CarIcons.Get("pin"), Brand.Gold, new Vector2(0.5f, 0.06f)); _goalBack = NamePlate(_goal, out _goalName, 60f * k);
            _pick = Sign("Pick", 46f * k, CarIcons.Get("pin"), Color.white, new Vector2(0.5f, 0.06f)); _pick.gameObject.SetActive(false); _meet = Sign("Meet", 46f * k, CarIcons.Get("pin"), RoadPeople.Blue, new Vector2(0.5f, 0.06f)); _meetBack = NamePlate(_meet, out _meetName, 60f * k); _meet.gameObject.SetActive(false);
            _you = Ui.Box(_area, "You", 0, 0, 10, 10); _you.pivot = new Vector2(0.5f, 0.5f); _you.anchorMin = _you.anchorMax = Vector2.zero; UIGfx.Shape(_you, "Halo", UIGfx.Disc, new Color(Brand.Gold.r, Brand.Gold.g, Brand.Gold.b, 0.24f), Vector2.zero, 74f * k); UIGfx.Shape(_you, "Edge", CarIcons.Get("car"), new Color(0.03f, 0.035f, 0.05f), Vector2.zero, 60f * k); UIGfx.Shape(_you, "Arrow", CarIcons.Get("car"), Color.white, Vector2.zero, 48f * k);
        }

        RectTransform Sign(string name, float size, Sprite s, Color c, Vector2 pivot)
        {
            var rt = Ui.Box(_area, name, 0, 0, size, size); rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = pivot; UIGfx.Shape(rt, "Edge", s, new Color(0.02f, 0.025f, 0.035f), Vector2.zero, size * 1.22f); UIGfx.Shape(rt, "Sign", s, c, Vector2.zero, size); return rt;
        }

        Image NamePlate(RectTransform on, out Text t, float up)
        {
            var b = UIGfx.Shape(on, "Plate", UIGfx.Pill, new Color(0.035f, 0.043f, 0.059f, 0.88f), new Vector2(0f, up), 10f); b.type = Image.Type.Sliced; b.pixelsPerUnitMultiplier = 31f / Mathf.Max(1f, 17f * _k); t = UIKit.Label(b.transform, "", Mathf.RoundToInt(22f * _k), Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); t.font = Brand.FontOf("SemiBold"); t.horizontalOverflow = HorizontalWrapMode.Overflow; return b;
        }
        void Write(Image plate, Text t, string s)
        {
            bool on = _names && !string.IsNullOrEmpty(s); if (plate.gameObject.activeSelf != on) plate.gameObject.SetActive(on); if (!on || t.text == s) return; t.text = s; plate.rectTransform.sizeDelta = new Vector2(t.preferredWidth + 26f * _k, 34f * _k);
        }

        bool At(MapPainter p, float x, float z, float out_, out Vector2 at) { if (!p.Project(x, z, out at)) return false; bool seen = at.x > -out_ && at.x < 1f + out_ && at.y > -out_ && at.y < 1f + out_; at = new Vector2(at.x * _w, at.y * _h); return seen; }

        /// <summary>Takes over what the painter has just drawn. `pick`: a place the player has touched but not yet chosen.</summary>
        public void Put(MapPainter p, CarNav nav, float carX, float carZ, float carHeading, Vector2? pick = null)
        {
            if (p.Picture != null) { _pic.texture = p.Picture; _pic.color = Color.white; } float up = p.View.HeadingDeg;
            bool on = At(p, carX, carZ, 0.1f, out var at); var me = on ? at : new Vector2(-9999f, 0f); if (_you.gameObject.activeSelf != on) _you.gameObject.SetActive(on); if (on) { _you.anchoredPosition = at; _you.localRotation = Quaternion.Euler(0f, 0f, up - carHeading); float lean = Mathf.Cos(p.View.TiltDeg * Mathf.Deg2Rad * 0.55f); _you.localScale = new Vector3(1f, lean, 1f); }
            on = nav.Going && nav.Plan != null && At(p, nav.Plan.DestX, nav.Plan.DestZ, 0.05f, out at); if (_goal.gameObject.activeSelf != on) _goal.gameObject.SetActive(on); if (on) { _goal.anchoredPosition = at; Write(_goalBack, _goalName, nav.Meeting ? "" : nav.Goal); }
            on = pick.HasValue && At(p, pick.Value.x, pick.Value.y, 0.05f, out at); if (_pick.gameObject.activeSelf != on) _pick.gameObject.SetActive(on); if (on) _pick.anchoredPosition = at;
            on = RoadPeople.Meeting(out float mx, out float mz, out string where) && !(nav.Going && nav.Plan != null && (new Vector2(nav.Plan.DestX - mx, nav.Plan.DestZ - mz)).sqrMagnitude < 900f) && At(p, mx, mz, 0.05f, out at); if (_meet.gameObject.activeSelf != on) _meet.gameObject.SetActive(on); if (on) { _meet.anchoredPosition = at; Write(_meetBack, _meetName, where); }
            var dots = nav.Others(); while (_others.Count < dots.Count) _others.Add(Another());
            for (int i = 0; i < _others.Count; i++)
            {
                var m = _others[i]; on = false; at = default; if (i < dots.Count) on = At(p, dots[i].X, dots[i].Z, 0.05f, out at); if (m.Rt.gameObject.activeSelf != on) m.Rt.gameObject.SetActive(on); if (!on) continue;
                m.Rt.anchoredPosition = at; m.Arrow.color = dots[i].Tint; ((RectTransform)m.Arrow.transform.parent).localRotation = Quaternion.Euler(0f, 0f, up - dots[i].Heading); Write(m.Back, m.Name, (at - me).magnitude < 76f * _k ? "" : dots[i].Name);
            }
            _you.SetAsLastSibling();
        }

        Mark Another()
        {
            var rt = Ui.Box(_area, "Other", 0, 0, 10, 10); rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f); var turn = Ui.Box(rt, "Turn", 0, 0, 0, 0); turn.anchorMin = turn.anchorMax = turn.pivot = new Vector2(0.5f, 0.5f); turn.anchoredPosition = Vector2.zero;
            UIGfx.Shape(turn, "Edge", CarIcons.Get("car"), new Color(0.03f, 0.035f, 0.05f), Vector2.zero, 48f * _k); var a = UIGfx.Shape(turn, "Arrow", CarIcons.Get("car"), Color.white, Vector2.zero, 38f * _k); var back = NamePlate(rt, out var t, 40f * _k); CarScreen.Layer(rt, _layer); return new Mark { Rt = rt, Arrow = a, Back = back, Name = t };
        }
    }
}
