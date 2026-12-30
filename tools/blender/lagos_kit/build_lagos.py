"""Builds the Lagos kit from the code: python -m lagos_kit.build_lagos [--only ids] [--report file] [--catalog file] [--render DIR] [--no-export] (run with tools/blender on PYTHONPATH and ARO_WORKSPACE set, as the other kits)."""
from __future__ import annotations
import argparse, json, sys
from pathlib import Path
from aro_blender import workspace as ws
from transport_kit import build_transport as BT
from .specs import IDS, _R as SPECS


def render(sp, out: Path, samples=20, w=760, h=560):
    import bpy
    from kano_kit import geo, render_ref as R
    from kano_kit.render_assets import bounds
    a = BT.build_scene(sp)
    for lv, o in a.lods.items(): o.hide_render = lv > 0
    for ob in bpy.data.objects:
        if ob.name.startswith("col_"): ob.hide_render = True
    lo, hi = bounds([a.lods[0]]); c = (lo + hi) / 2; s = hi - lo; d = max(s.x, s.y, s.z); g = geo.Part("ground"); r = d * 3; g.face_n([(-r, -r, -0.02), (r, -r, -0.02), (r, r, -0.02), (-r, r, -0.02)], "concrete_dark", (0, 0, 1)); g.to_object("preview_ground")
    R.world(40, 215, clouds=True); k = 1.35 if s.z < 1.5 * max(s.x, s.y) else 1.15
    R.camera((c.x - 0.95 * d * k, c.y - 1.25 * d * k, max(2.0, c.z * 0.55)), (c.x, c.y, c.z), 34, "cam"); out.mkdir(parents=True, exist_ok=True); R.render(str(out / (sp["id"] + ".png")), w, h, samples, exposure=-3.5); print("rendered", sp["id"])


def main() -> int:
    ap = argparse.ArgumentParser(); ap.add_argument("--only", default=""); ap.add_argument("--report", default=""); ap.add_argument("--catalog", default=""); ap.add_argument("--render", default=""); ap.add_argument("--no-export", action="store_true"); a = ap.parse_args()
    ids = [i for i in IDS if not a.only or i in a.only.split(",")]
    if a.render:
        for i in ids: render(SPECS[i], Path(a.render))
        return 0
    root = ws.ensure(ws.default_root()); report = []
    for i in ids:
        r = BT.produce(root, SPECS[i], not a.no_export); report.append(r); s = r["stats"]
        print(f"{'PASS' if r['passed'] else 'FAIL'} {i}: tris {s.get('lod_triangles')} size {s.get('size_m')} materials {len(s.get('materials', []))} errors {[e['message'] for e in r['errors']]} inside-out {r['inside_out_shells']} warnings {[w['message'] for w in r['warnings']]}")
    if a.report: Path(a.report).write_text(json.dumps(report, indent=1))
    if a.catalog: Path(a.catalog).write_text(json.dumps({"schemaVersion": 1, "props": [r["catalog_entry"] for r in report if r["passed"]], "collision": BT.collision_section({r["id"] for r in report if r["passed"]}, SPECS)}, indent=1))
    return 0 if report and all(r["passed"] for r in report) else 1


if __name__ == "__main__":
    sys.exit(main())
