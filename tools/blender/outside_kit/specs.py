"""Reads models.json, checks every entry and turns it into the specs the shared builder uses (transport_kit.build_transport.produce)."""
from __future__ import annotations
import hashlib, json, os, re, urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent; ROOT = HERE.parents[2]; FILES = ROOT / "outside_models"
KINDS = {"buildings": (6000, 0.30, 0.09), "props": (2500, 0.35, 0.10)}      # LOD0 triangle budget (NetCore.PropCatalogValidator.Lod0Budget), then the shares of LOD1 and LOD2
FREE = ("own", "CC0-1.0", "CC-BY-4.0", "CC-BY-3.0")                        # licences a sold game may use; anything else needs the owner's decision first
ID = re.compile(r"^ext_[a-z0-9]+(?:_[a-z0-9]+)*$"); TYPES = (".glb", ".gltf", ".fbx", ".obj")


def problems(m: dict) -> list[str]:
    e = []; i = m.get("id", "?")
    if not ID.match(str(i)): e.append(f"{i}: the id must look like ext_shop_corner_a")
    if m.get("kind") not in KINDS: e.append(f"{i}: kind must be one of {', '.join(KINDS)}")
    if not str(m.get("file", "")).lower().endswith(TYPES) or "/" in str(m.get("file", "")) or ".." in str(m.get("file", "")): e.append(f"{i}: file must be a plain file name ending in {', '.join(TYPES)}")
    if not re.fullmatch(r"[0-9a-f]{64}", str(m.get("sha256", ""))): e.append(f"{i}: sha256 of the file is required")
    if m.get("licence") not in FREE: e.append(f"{i}: licence must be one of {', '.join(FREE)}")
    if m.get("licence") != "own" and not (m.get("author") and str(m.get("page", "")).startswith("https://")): e.append(f"{i}: author and page are required for a model somebody else made")
    if not isinstance(m.get("heightM"), (int, float)) or not 0.2 <= m["heightM"] <= (200 if "tower" in m.get("tags", []) else 80): e.append(f"{i}: heightM (the real height in metres) must be 0.2 to 80, or up to 200 with the tag tower")
    if m.get("url") and not str(m["url"]).startswith("https://"): e.append(f"{i}: url must be https")
    return e


def load(path: Path = HERE / "models.json") -> list[dict]:
    d = json.loads(Path(path).read_text()); ms = d["models"]; bad = [p for m in ms for p in problems(m)]; ids = [m.get("id") for m in ms]
    bad += [f"{i}: used twice" for i in sorted({i for i in ids if ids.count(i) > 1})]
    if bad: raise SystemExit("outside models refused:\n  " + "\n  ".join(bad))
    return ms


def fetch(m: dict) -> Path:
    """The model's file: from outside_models/, else downloaded from its url; its checksum must match what was recorded when it was added."""
    p = FILES / m["file"]
    if not p.is_file():
        if not m.get("url"): raise SystemExit(f"{m['id']}: put {m['file']} in outside_models/")
        FILES.mkdir(exist_ok=True); req = urllib.request.Request(m["url"], headers={"User-Agent": "asset-fetch"}); data = urllib.request.urlopen(req, timeout=120).read(200_000_001)
        if len(data) > 200_000_000: raise SystemExit(f"{m['id']}: larger than 200 MB")
        p.write_bytes(data)
    h = hashlib.sha256(p.read_bytes()).hexdigest()
    if h != m["sha256"]: raise SystemExit(f"{m['id']}: {m['file']} is not the file that was recorded (sha256 {h})")
    return p


def spec_of(m: dict) -> dict:
    from .convert import scene
    return dict(id=m["id"], kind=m["kind"], lods={}, cols=[], note=f"outside model: {m.get('name', m['id'])}" + ("" if m["licence"] == "own" else f" by {m['author']} ({m['licence']}, {m['page']})"), target=None, surface=None, ground=True,
                version=int(m.get("version", 1)), tall="tower" in m.get("tags", []), open_shells=True, scene=lambda sp, v, m=m: scene(m, fetch(m), v, sp), extra_tags=list(m.get("tags", [])) + ["outside_model"])
