"""The Lagos kit (tools/blender/lagos_kit): every asset is registered once with its place in the game's catalogue, towers are declared as towers, and the catalogue the game reads matches what the code builds. Two assets are built
for real here (the whole kit is built and validated by tools/blender/build_content.sh on every Unity run)."""
import json
from pathlib import Path
import pytest

ROOT = Path(__file__).resolve().parents[3]; DATA = ROOT / "tools" / "cities" / "data" / "lagos_kit_catalog.json"; CATALOG = ROOT / "Assets" / "_Project" / "Resources" / "Props" / "prop_catalog.json"


@pytest.fixture(scope="module")
def kit():
    from lagos_kit import specs
    return specs


def test_every_asset_is_in_the_game_catalogue(kit):
    data = {p["id"]: p for p in json.loads(DATA.read_text())["props"]}; game = {p["id"]: p for p in json.loads(CATALOG.read_text())["props"]}
    assert sorted(kit.IDS) == sorted(data) and len(kit.IDS) == len(set(kit.IDS)) >= 26
    for i in kit.IDS:
        g, d = game[i], data[i]; assert g["source"] == "dev:" + i and g["lodTriangles"] == d["lodTriangles"] and abs(g["heightM"] - d["heightM"]) < 0.01 and "lagos_city" in g["tags"]
        assert ("tower" in g["tags"]) == bool(kit._R[i].get("tall")) == ("_tower_" in i)
        assert g["heightM"] <= (200 if "tower" in g["tags"] else 80) and g["lodTriangles"][-1] <= 0.10 * g["lodTriangles"][0]


@pytest.mark.parametrize("aid", ["lagos_tower_step_a", "rg_ngs_chapel_a"])
def test_builds_and_passes_validation(kit, aid, tmp_path):
    from transport_kit import build_transport as BT
    r = BT.produce(tmp_path, kit._R[aid], False); assert r["passed"], r["errors"]
    want = {p["id"]: p for p in json.loads(DATA.read_text())["props"]}[aid]; assert r["stats"]["lod_triangles"] == want["lodTriangles"] or list(r["stats"]["lod_triangles"].values()) == want["lodTriangles"]


def test_a_tower_in_the_wrong_unit_is_still_caught(kit, tmp_path):
    from transport_kit import build_transport as BT
    sp = dict(kit._R["lagos_tenement_c"], tall=True); r = BT.produce(tmp_path, sp, False); assert not r["passed"] and any(e["rule"] == "scale" for e in r["errors"])
