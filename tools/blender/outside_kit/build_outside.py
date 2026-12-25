"""Builds every model of models.json into a game asset: python -m outside_kit.build_outside [--models file] [--only ids] [--report file] [--catalog file] [--render DIR] [--stage Assets/ThirdParty/ARO]   (as the other kits: tools/blender on
PYTHONPATH, ARO_WORKSPACE set). An empty list is fine: nothing is built."""
from __future__ import annotations
import argparse, json, sys
from pathlib import Path
from aro_blender import workspace as ws
from transport_kit import build_transport as BT
from . import specs


def main() -> int:
    ap = argparse.ArgumentParser(); ap.add_argument("--models", default=str(specs.HERE / "models.json")); ap.add_argument("--only", default=""); ap.add_argument("--report", default=""); ap.add_argument("--catalog", default=""); ap.add_argument("--render", default=""); ap.add_argument("--stage", default=""); a = ap.parse_args()
    ms = [m for m in specs.load(Path(a.models)) if not a.only or m["id"] in a.only.split(",")]
    if not ms: print("no outside models listed"); return 0
    if a.render:
        from lagos_kit.build_lagos import render
        for m in ms: render(specs.spec_of(m), Path(a.render))
        return 0
    root = ws.ensure(ws.default_root()); report = []
    for m in ms:
        r = BT.produce(root, specs.spec_of(m), True); r["catalog_entry"]["tags"] = sorted(set(r["catalog_entry"]["tags"]) | set(m.get("tags", [])) | {"outside_model"}); r["catalog_entry"]["description"] = specs.spec_of(m)["note"]; report.append(r); s = r["stats"]
        print(f"{'PASS' if r['passed'] else 'FAIL'} {m['id']}: tris {s.get('lod_triangles')} size {s.get('size_m')} errors {[e['message'] for e in r['errors']]} warnings {[w['message'] for w in r['warnings']]}")
    ok = [r for r in report if r["passed"]]
    if a.report: Path(a.report).write_text(json.dumps(report, indent=1))
    if a.catalog: Path(a.catalog).write_text(json.dumps({"schemaVersion": 1, "props": [r["catalog_entry"] for r in ok], "collision": {}}, indent=1))
    if a.stage and len(ok) == len(report):
        from transport_kit.stage_unity import stage
        stage(root, Path(a.stage), [r["id"] for r in ok], []); print(f"staged {len(ok)} outside models")
    return 0 if len(ok) == len(report) else 1


if __name__ == "__main__":
    sys.exit(main())
