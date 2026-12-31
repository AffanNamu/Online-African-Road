using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ARO.Backend;
using ARO.NetCore;
using ARO.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// A head without a job may drive to any warehouse near it and take a job there. While the player drives a head alone a gold line names the nearest warehouse with open work and how far it is; a tap (or GO) puts the marker on it, another tap names the next one.
    /// Standing there, the list opens: three jobs, what they pay and which body each needs. ACCEPT is the same request to the server as on the Jobs page, with the head the player sits in. Then the body waits beside the road there (TrailerYard).
    /// Nothing is invented here: no server, no list. Silent for every vehicle that is not a head, during a job, and where the road has no jobs yet. docs/LONG_TRUCKS.md.
    /// </summary>
    public sealed class WarehouseStop : MonoBehaviour
    {
        DrivingSession _s; GameServices _svc; Func<JobDto, Task<bool>> _accept; VehicleController _v; bool _head, _loading, _busy, _test; float _next, _nextLoad; string _shown = "?"; int _pick, _choice; bool _guide, _wasJob, _loggedAt, _later, _phone; TouchLayout _around; Text _close;
        JobDto[] _jobs = new JobDto[0]; readonly List<WarehouseJob> _list = new List<WarehouseJob>(); List<Warehouse> _near = new List<Warehouse>(); Warehouse _at;
        /// <summary>The warehouse the head stands at, with its jobs, or null.</summary>
        public Warehouse At => _at;

        public void Init(DrivingSession s, GameServices svc, Func<JobDto, Task<bool>> accept) { _s = s; _svc = svc; _accept = accept; s.VehicleSpawned += Spawned; Build(); }

        void Spawned(VehicleController v)
        {
            if (_v != null) _v.HitchRequested -= Pressed; _v = v; var spec = v != null && v.definition != null ? VehicleCatalog.Find(v.definition.id) : null; _head = spec != null && spec.Head; _nextLoad = 0f; _jobs = new JobDto[0]; _near.Clear(); _at = null; _choice = 0; _guide = false; if (_head) v.HitchRequested += Pressed;
        }

        bool Online => _svc != null && _svc.Config != null && _svc.Config.IsConfigured && _svc.Api.IsSignedIn && !string.IsNullOrEmpty(_s.VehicleId) && _s.VehicleId != "smoke-truck";

        async Task Load()
        {
            if (_loading) return; _nextLoad = Time.unscaledTime + 60f;
            if (SmokeMode.Warehouse && _v != null) { if (_jobs.Length == 0) { _test = true; _jobs = TestJobs(); Fill(); } return; }
            var desk = ContractDesk.Current; if (desk != null && ContractDesk.Run == null)
            {   // loads for other cities wait in the depot of every map
                _loading = true; var offers = await desk.Offers(); _loading = false; if (this == null) return; if (offers.Length > 0) { _jobs = offers; Fill(); return; }
            }
            if (!Online || DriveRegions.Blocked(DriveRegionStore.Current, "job") != null) { _jobs = new JobDto[0]; Fill(); return; }
            _loading = true; var r = await _svc.Jobs.Page(50, 0, null, null); _loading = false; if (this == null) return; if (!r.Ok) return; _jobs = r.Value.Jobs; Fill();      // a failed load leaves the last list; the Jobs page is where errors are told
        }

        void Fill()
        {
            _list.Clear(); for (int i = 0; i < _jobs.Length; i++) { var j = _jobs[i]; if (j.origin == null || j.destination == null || j.required_category != "truck") continue; _list.Add(new WarehouseJob { Index = i, Note = ContractDesk.Current != null && ContractDesk.Current.IsOffer(j) ? j.cargo_description : null, Place = j.origin.name, Slug = j.origin.slug, Cargo = j.cargo_type, Image = j.cargo_image, To = j.destination.name, X = j.origin.world_x, Z = j.origin.world_z, Km = j.distance_km, Reward = j.reward, Eligible = j.eligible }); }
        }

        /// <summary>Test pages only ("&amp;warehouse=1"): one warehouse 160 m up the road with three jobs that exist on this page alone.</summary>
        JobDto[] TestJobs()
        {
            var t = _v.transform; var at = t.position + t.forward * 160f; var far = at + t.forward * 3000f; JobDto J(string id, string cargo, long pay, string to) => new JobDto { id = id, code = id.ToUpperInvariant(), cargo_type = cargo, cargo_weight_kg = 20000, required_category = "truck", reward = pay, distance_km = 3.0, eligible = true, origin = new LocationDto { slug = "test-depot", name = "Second depot", world_x = at.x, world_z = at.z }, destination = new LocationDto { slug = "test-far", name = to, world_x = far.x, world_z = far.z } };
            return new[] { J("test-a", "Cement Bags", 900, "North yard"), J("test-b", "Electronics", 2400, "City market"), J("test-c", "Fuel (Diesel)", 1800, "Fuel station") };
        }

        void Update()
        {
            bool live = _head && _v != null && _s.Active && !_s.Holding && SmokeMode.Orbit == null; if (_wasJob && _s.Job == null) _nextLoad = 0f; _wasJob = _s.Job != null; if (!live || _s.Job != null || SmokeMode.Drive && !SmokeMode.Warehouse && !SmokeMode.Contracts) { if (_guide && _s.Job != null) _guide = false; _at = null; Fade(_row, false); Fade(_card, false); return; }
            if (!_loading && Time.unscaledTime >= _nextLoad) _ = Load();
            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.25f; var p = _v.transform.position; _near = Warehouses.Near(_list, p.x, p.z); var was = _at; _at = _near.Count > 0 && _near[0].AwayM < Warehouses.StopM && _v.SpeedKmh < Warehouses.StopKmh ? _near[0] : was != null && _near.Count > 0 && _near[0].Name == was.Name && _near[0].AwayM < Warehouses.StopM * 1.4f && _v.SpeedKmh < 12f ? _near[0] : null;
                if (_at != null && was == null) { _pick = 0; if (_guide) { _guide = false; _s.ClearMarker(); } if (!_loggedAt) { _loggedAt = true; Debug.Log($"[Warehouse] at {_at.Name}: {_at.Jobs.Count} jobs"); } } if (_at == null) _loggedAt = false; Write();
            }
            if (_at == null) _later = false; Fit(); bool list = _at != null && !_later, line = !list && _near.Count > 0 && !TouchControls.PanelOpen; Fade(_row, line); Fade(_card, list); if (list || line) TouchControls.Quiet();
        }

        /// <summary>G at a warehouse takes the marked job, as long as no body stands behind or is on (then G is the body's).</summary>
        void Pressed() { if (_at == null || _later || _busy || TrailerYard.HelpAsks || TrailerYard.Current != null && (TrailerYard.Current.On != null || TrailerYard.Current.Beside)) return; _ = Take(); }

        async Task Take()
        {
            if (_busy || _at == null || _pick >= _at.Jobs.Count) return; var w = _at.Jobs[_pick]; if (w.Index >= _jobs.Length) return; var job = _jobs[w.Index]; _busy = true; Write(); bool ok;
            if (_test) { _s.BeginJob(job, job.id); ok = true; } else if (ContractDesk.Current != null && ContractDesk.Current.IsOffer(job)) ok = await ContractDesk.Current.Take(job); else ok = _accept != null && await _accept(job);      // the server decides; a refusal is told by GameFlow
            if (this == null) return; _busy = false; Debug.Log($"[Warehouse] took {job.code} ok={ok}"); if (!ok) _nextLoad = 0f; Write();
        }

        void Guide()
        {
            if (_later) { _later = false; Write(); return; } if (_near.Count == 0) return; if (_guide) _choice = (_choice + 1) % Mathf.Min(_near.Count, 3); _guide = true; var w = _near[Mathf.Min(_choice, _near.Count - 1)]; _s.SetMarker(new Vector3((float)w.X, 0f, (float)w.Z)); _s.Say($"{w.Name}: {Warehouses.Away(w.AwayM)}, {w.Jobs.Count} open {(w.Jobs.Count == 1 ? "job" : "jobs")}.", 5f); Write();
        }

        // ---------------------------------------------------------------- what the driver sees: a line on the left, and the list when standing there
        sealed class Box { public CanvasGroup Group; public float At; public int Hold; }
        sealed class Row { public Image Back, Edge; public Text Cargo, Needs, Pay; }
        Canvas _canvas; Box _row, _card; Text _rowTitle, _rowName, _go, _title, _sub, _take; Image _takeBack; readonly Row[] _rows = new Row[Warehouses.ShownJobs];
        static readonly Color Dark = new Color(0.035f, 0.035f, 0.04f, 0.92f), Soft = new Color(1f, 1f, 1f, 0.62f);

        Box Make(string name, float top, float bottom, out Transform t)
        {
            var img = UIGfx.Panel(_canvas.transform, name, Dark, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -bottom), new Vector2(520f, -top)); t = img.transform; var g = img.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0f; g.blocksRaycasts = g.interactable = false; UIGfx.Panel(t, "Edge", Brand.Gold, Vector2.zero, new Vector2(0f, 1f), new Vector2(12f, 16f), new Vector2(16f, -16f), true); return new Box { Group = g };
        }

        static Image Hit(Transform p, string name, Vector2 oMin, Vector2 oMax, Color c, Action click, bool pill = false)
        {
            var i = UIGfx.Panel(p, name, c, new Vector2(0f, 1f), new Vector2(0f, 1f), oMin, oMax, pill); i.raycastTarget = true; var b = i.gameObject.AddComponent<Button>(); b.targetGraphic = i;      // (born in a closed panel a button takes the grey of a switched-off one and would keep it: white again)
             b.transition = Selectable.Transition.None; i.canvasRenderer.SetColor(Color.white); b.onClick.AddListener(() => click()); return i;
        }

        void Build()
        {
            _canvas = UIKit.CreateCanvas("WarehouseHud", 10); _canvas.transform.SetParent(transform, false); Vector2 a = new Vector2(0f, 1f);
            _row = Make("NextWarehouse", 232f, 324f, out var r); _rowTitle = UIKit.Label(r, "WAREHOUSE NEARBY", 15, Brand.Gold, TextAnchor.UpperLeft, a, a, new Vector2(30f, -36f), new Vector2(370f, -14f)); _rowName = UIKit.Label(r, "", 21, Color.white, TextAnchor.UpperLeft, a, a, new Vector2(30f, -76f), new Vector2(376f, -38f)); _rowName.horizontalOverflow = HorizontalWrapMode.Wrap; _rowName.resizeTextForBestFit = true; _rowName.resizeTextMinSize = 14; _rowName.resizeTextMaxSize = 21;
            var go = Hit(r, "Btn_WarehouseGo", new Vector2(384f, -74f), new Vector2(476f, -18f), Brand.Gold, Guide, true); _go = UIKit.Label(go.transform, "GO", 22, Brand.Ink, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); _go.fontStyle = FontStyle.Bold;
            var line = Hit(r, "Btn_WarehouseLine", new Vector2(0f, -92f), new Vector2(492f, 0f), new Color(1f, 1f, 1f, 0f), () => { if (_phone || _later) Guide(); }); line.transform.SetAsFirstSibling();
            _card = Make("Warehouse", 232f, 778f, out var c); Hit(c, "Back", new Vector2(0f, -546f), new Vector2(492f, 0f), new Color(1f, 1f, 1f, 0f), () => { });      // a finger between two lines of the list presses nothing beneath it
            _title = UIKit.Label(c, "", 26, Color.white, TextAnchor.UpperLeft, a, a, new Vector2(30f, -50f), new Vector2(360f, -14f)); _title.horizontalOverflow = HorizontalWrapMode.Wrap; _title.resizeTextForBestFit = true; _title.resizeTextMinSize = 16; _title.resizeTextMaxSize = 26; _title.fontStyle = FontStyle.Bold; _sub = UIKit.Label(c, "", 17, Brand.Gold, TextAnchor.UpperLeft, a, a, new Vector2(30f, -78f), new Vector2(476f, -52f));
            for (int i = 0; i < _rows.Length; i++)
            {
                int k = i; float y = -90f - i * 116f; var back = Hit(c, "Btn_WarehouseJob" + (i + 1), new Vector2(28f, y - 106f), new Vector2(476f, y), new Color(1f, 1f, 1f, 0.06f), () => { _pick = k; Write(); }); var t = back.transform;
                _rows[i] = new Row { Back = back, Edge = UIGfx.Panel(t, "Mark", Brand.Gold, Vector2.zero, new Vector2(0f, 1f), new Vector2(8f, 14f), new Vector2(12f, -14f), true), Cargo = UIKit.Label(t, "", 23, Color.white, TextAnchor.UpperLeft, a, a, new Vector2(26f, -44f), new Vector2(262f, -12f)), Needs = UIKit.Label(t, "", 17, Soft, TextAnchor.UpperLeft, a, a, new Vector2(26f, -98f), new Vector2(330f, -46f)), Pay = UIKit.Label(t, "", 23, Brand.Gold, TextAnchor.UpperRight, a, a, new Vector2(250f, -44f), new Vector2(434f, -12f)) }; _rows[i].Pay.fontStyle = FontStyle.Bold;
            }
            var close = Hit(c, "Btn_WarehouseLater", new Vector2(372f, -80f), new Vector2(476f, -10f), new Color(1f, 1f, 1f, 0.10f), () => { _later = true; Write(); }); _close = UIKit.Label(close.transform, "LATER", 19, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _takeBack = Hit(c, "Btn_WarehouseTake", new Vector2(28f, -528f), new Vector2(476f, -446f), Brand.Gold, () => _ = Take(), true); _take = UIKit.Label(_takeBack.transform, "", 24, Brand.Ink, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); _take.fontStyle = FontStyle.Bold; _canvas.enabled = false;
        }

        void Fade(Box b, bool on)
        {
            if (b == null) return; b.At = Mathf.MoveTowards(b.At, on ? 1f : 0f, Time.unscaledDeltaTime * 5f); b.Group.alpha = b.At; b.Group.interactable = on; if (on) b.Hold = 4; else if (b.Hold > 0) b.Hold--; b.Group.blocksRaycasts = on || b.Hold > 0 || b.At > 0f;      // a panel that has just been closed still takes the end of that touch: what lies under it is not pressed as well
            bool any = _row.At > 0f || _card.At > 0f; if (_canvas.enabled != any) _canvas.enabled = any;
        }

        /// <summary>On a phone the list stands in the middle and as large as a finger needs, the line clear of the controls (NetCore/HitchPanel.cs, WarehousePanel); with keys both stand on the left.</summary>
        void Fit()
        {
            var l = TouchControls.Around; if (l == _around) return; _around = l; _phone = l != null; var a = (RectTransform)_row.Group.transform; var b = (RectTransform)_card.Group.transform; a.pivot = b.pivot = new Vector2(0f, 1f);
            if (l == null) { a.anchoredPosition = b.anchoredPosition = new Vector2(28f, -232f); a.localScale = b.localScale = Vector3.one; return; }
            float u = TouchControls.PixelsPerPoint / Hud.PixelsPerUnit; var (r, c) = WarehousePanel.Place(l); void At(RectTransform t, TouchRect q, float w) { t.anchoredPosition = new Vector2(q.Left * u, (q.Top - l.Screen.H) * u); t.localScale = Vector3.one * (q.W * u / w); } At(a, r, WarehousePanel.RowW); At(b, c, WarehousePanel.CardW);
            Debug.Log(System.FormattableString.Invariant($"[Touch] warehouse row={r.Left:0},{l.Screen.H - r.Top:0},{r.W:0},{r.H:0} card={c.Left:0},{l.Screen.H - c.Top:0},{c.W:0},{c.H:0}"));
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>Texts are only written when they say something new.</summary>
        void Write()
        {
            string now; if (_at != null && _later) now = "later|" + _at.Name; else if (_at != null) now = $"{_at.Name}|{_at.Jobs.Count}|{_pick}|{_busy}|{_at.Jobs[0].Index}"; else if (_near.Count > 0) { var w = _near[Mathf.Min(_guide ? _choice : 0, _near.Count - 1)]; now = $"{w.Name}|{Warehouses.Away(w.AwayM)}|{Side(w)}|{_guide}"; } else now = ""; if (now == _shown) return; _shown = now;
            if (_at != null && _later) { _rowTitle.text = "LOADS WAIT HERE"; _rowName.text = Cap(_at.Name); _go.text = "OPEN"; return; }
            if (_at == null)
            {
                if (_near.Count == 0) return; var w = _near[Mathf.Min(_guide ? _choice : 0, _near.Count - 1)]; _rowTitle.text = (_guide ? "GOING TO   " : "WAREHOUSE NEARBY   ") + w.Jobs.Count + (w.Jobs.Count == 1 ? " JOB" : " JOBS"); _rowName.text = $"{Cap(w.Name)}, {Warehouses.Away(w.AwayM)} {Side(w)}"; _go.text = _guide && _near.Count > 1 ? "NEXT" : "GO"; return;
            }
            _title.text = Cap(_at.Name); _sub.text = _at.Jobs.Count == 1 ? "1 JOB WAITS HERE" : _at.Jobs.Count + " JOBS WAIT HERE"; if (_pick >= _at.Jobs.Count) _pick = 0;
            for (int i = 0; i < _rows.Length; i++)
            {
                bool on = i < _at.Jobs.Count; var r = _rows[i]; if (r.Back.gameObject.activeSelf != on) r.Back.gameObject.SetActive(on); if (!on) continue; var j = _at.Jobs[i]; var body = TrailerCatalog.ForCargo(j.Cargo, j.Image, out _); r.Back.color = new Color(1f, 1f, 1f, i == _pick ? 0.14f : 0.06f); r.Edge.enabled = i == _pick;
                r.Cargo.text = j.Cargo; r.Pay.text = j.Reward.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " coins"; r.Needs.text = $"To {j.To}, {j.Km.ToString(j.Km >= 20 ? "0" : "0.0", System.Globalization.CultureInfo.InvariantCulture)} km\nNeeds: {body.Name.ToLowerInvariant()}" + (j.Note != null ? ", " + j.Note : "");
            }
            _take.text = _busy ? "ASKING" : Application.isMobilePlatform ? "TAKE THIS JOB" : "TAKE THIS JOB   G"; _takeBack.color = _busy ? new Color(1f, 1f, 1f, 0.35f) : Brand.Gold;
        }

        string Side(Warehouse w) { var to = new Vector3((float)w.X, 0f, (float)w.Z) - _v.transform.position; to.y = 0f; return Warehouses.Where(Vector3.SignedAngle(_v.transform.forward, to, Vector3.up)); }

        void OnDestroy() { if (_v != null) _v.HitchRequested -= Pressed; if (_s != null) _s.VehicleSpawned -= Spawned; }
    }
}
