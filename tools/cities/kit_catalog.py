#!/usr/bin/env python3
"""Puts a city kit's buildings into the game's prop catalogue as development placeholders (a box of the real size until the build stages the model), the way tools/kano/make_city_routes.py does for Kano's.
  python3 tools/cities/kit_catalog.py [--kit lagos_kit|outside] <kit catalogue json written by the kit's build --catalog> ...   writes tools/cities/data/<kit>_catalog.json and Resources/Props/prop_catalog.json"""
import json, sys
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]; CATALOG = ROOT / "Assets" / "_Project" / "Resources" / "Props" / "prop_catalog.json"


def cull(p):
    """How far a building is drawn at all: by its height, so a skyline stays standing while a kiosk is let go."""
    h = p["heightM"]; return 2000.0 if h > 60 else 1500.0 if h > 40 else 1000.0 if h > 25 else 700.0 if h > 15 else 500.0


def main():
    files = sys.argv[1:]; kit = "lagos_kit"
    if files[:1] == ["--kit"]: kit, files = files[1], files[2:]
    props, col = [], {}
    for f in files: j = json.loads(Path(f).read_text()); props += j["props"]; col.update(j["collision"])
    props.sort(key=lambda p: p["id"]); slim = [{k: p[k] for k in ("id", "category", "collider", "heightM", "widthM", "depthM", "lodTriangles", "tags")} for p in props]
    (Path(__file__).parent / "data" / (kit + "_catalog.json")).write_text(json.dumps(dict(schemaVersion=1, props=slim, collision={k: col[k] for k in sorted(col)}), indent=1) + "\n")
    cat = json.loads(CATALOG.read_text()); have = {p["id"]: p for p in cat["props"]}; order = [p["id"] for p in cat["props"]]
    for p in slim:
        e = dict(id=p["id"], category=p["category"], status="dev", description="DEVELOPMENT PLACEHOLDER until the model of tools/blender/" + ("lagos_kit" if kit == "lagos_kit" else "outside_kit") + " is staged.",
                 source="dev:" + p["id"], collider=p["collider"], heightM=round(p["heightM"], 2), widthM=round(p["widthM"], 2), depthM=round(p["depthM"], 2), cullDistance=cull(p) if p["category"] == "buildings" else 350.0 if p["category"] == "vegetation" else 260.0 if p["heightM"] > 6 else 130.0, lodTriangles=p["lodTriangles"], castShadow=True, tags=sorted(set(p["tags"] + (["lagos_city"] if kit == "lagos_kit" else []))))
        if p["id"] not in have: order.append(p["id"])
        have[p["id"]] = e
    text = lambda v: json.dumps(v, ensure_ascii=False, separators=(",", ":")); cat.pop("props"); head = text(cat)[:-1]           # one entry a line: small to download, still easy to compare
    CATALOG.write_text(head + "," + '"props":[\n' + ",\n".join(text(have[k]) for k in order) + "\n]}\n"); print(len(slim), "kit buildings;", len(order), "catalogue entries")


main()
