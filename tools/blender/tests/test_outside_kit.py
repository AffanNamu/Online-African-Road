"""Models from outside the game: the list is checked before anything is built (no Blender needed here)."""
import hashlib, json
import pytest
from outside_kit import specs

GOOD = {"id": "ext_shop_corner_a", "kind": "buildings", "file": "shop.glb", "sha256": "0" * 64, "licence": "own", "heightM": 8.5}


def test_the_committed_list_is_valid(): specs.load()


def test_a_good_entry_passes(): assert specs.problems(GOOD) == []


@pytest.mark.parametrize("change", [{"id": "shop"}, {"kind": "cars"}, {"file": "../shop.glb"}, {"file": "shop.exe"}, {"sha256": ""}, {"licence": "unknown"}, {"licence": "CC0-1.0"}, {"heightM": 0}, {"heightM": 120}, {"url": "http://x/y.glb"}])
def test_a_bad_entry_is_refused(change): assert specs.problems({**GOOD, **change})


def test_the_same_id_twice_is_refused(tmp_path):
    p = tmp_path / "m.json"; p.write_text(json.dumps({"models": [GOOD, GOOD]}))
    with pytest.raises(SystemExit): specs.load(p)


def test_a_changed_file_is_refused(tmp_path, monkeypatch):
    monkeypatch.setattr(specs, "FILES", tmp_path); (tmp_path / "shop.glb").write_bytes(b"model"); good = {**GOOD, "sha256": hashlib.sha256(b"model").hexdigest()}
    assert specs.fetch(good) == tmp_path / "shop.glb"
    with pytest.raises(SystemExit): specs.fetch(GOOD)
