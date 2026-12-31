"""The vehicle kit: the file it writes is the file it reads, the specs are complete, and a model that is not the recorded one is refused."""
import json, struct
from pathlib import Path
import numpy as np
import pytest

from vehicle_kit import intake, pack, preview

SPECS = sorted(p.stem for p in intake.SPECS.glob("*.json"))


def _mesh(n=4, skinned=False):
    d = dict(pos=np.array([[0, 0, 0], [1.5, 0, 0], [0, -1, 0], [0, 0, 0.25]], np.float32)[:n], nrm=np.full((n, 3), 100, np.int8), col=np.full((n, 4), 9, np.uint8), par=np.full((n, 4), 7, np.uint8), uv=np.full((n, 2), 0.5, np.float32), idx=np.array([0, 1, 2, 0, 2, 3], np.uint32))
    if skinned: d.update(bone=np.zeros((n, 4), np.uint8), weight=np.tile(np.array([255, 0, 0, 0], np.uint8), (n, 1)))
    return d


def test_the_file_reads_back(tmp_path):
    v = dict(id="x_1", name="X", credit="c", points=[("eye", (1, 2, 3), (4, 5))], wheels=[dict(left=True, steer=True, drive=False, hub=(-1, 0.3, 1), radius=0.3, width=0.2)], bones=[("body", (0, 0, 0))], images=[("dash", b"png")],
             meshes=[dict(node="body", role="body", lod=0, data=_mesh()), dict(node="driver", role="driver", lod=0, data=_mesh(skinned=True)), dict(node="screen", role="screen", lod=0, data=_mesh())])
    p = tmp_path / "x.bytes"; assert pack.write(p, v) == p.stat().st_size
    r = preview.read(p); assert r["id"] == "x_1" and r["points"]["eye"] == ((1, 2, 3), (4, 5)) and r["images"]["dash"] == b"png" and [m["role"] for m in r["meshes"]] == ["body", "driver", "screen"]
    np.testing.assert_allclose(r["meshes"][0]["pos"], _mesh()["pos"], atol=1e-4); assert r["meshes"][2]["uv"][0][0] == 0.5 and "bone" in r["meshes"][1]


@pytest.mark.parametrize("vid", SPECS)
def test_every_spec_is_complete(vid):
    s = intake.read_spec(vid); assert ("source" in s) != ("builder" in s), "a spec says where its model comes from, once"
    if "source" in s:
        assert s["source"]["url"].startswith("https://") and len(s["source"]["sha256"]) == 64 and s["source"]["licence"] and s["credit"]
        reg = (Path(__file__).parents[3] / "docs" / "ASSET_LICENSES.md").read_text(); assert vid in reg and s["source"]["sha256"] in reg, "record the model in docs/ASSET_LICENSES.md first"
        assert s["credit"] in (Path(__file__).parents[3] / "Assets/_Project/Scripts/NetCore/Credits.cs").read_text(), "the game must show the credit"
    if s.get("stand"):                                                                             # what stands beside the road: no riders, and the game itself must place it
        assert s["only_traffic"] and len(s["lods"]) == 3 and all(len(s[k]) == 3 for k in ("paint1", "paint2", "accent")) and f'"{vid}"' in (Path(__file__).parents[3] / "Assets/_Project/Scripts/NetCore/RoadsideStands.cs").read_text(); return
    if s.get("only_traffic"):
        assert len(s["lods"]) == 3 and s["riders"] and all(len(s[k]) == 3 for k in ("paint1", "paint2", "accent")); fleet = (Path(__file__).parents[3] / "Assets/_Project/Scripts/NetCore/TrafficFleet.cs").read_text(); assert f'"{vid}"' in fleet, "nothing in the traffic uses it"; return
    if "trailer" in s:                                                                                 # the body of a long truck: no engine, no driver, its figures in NetCore/Trailers.cs
        assert len(s["lods"]) == 4 and all(len(s[k]) == 3 for k in ("paint1", "paint2", "accent")); cat = (Path(__file__).parents[3] / "Assets/_Project/Scripts/NetCore/Trailers.cs").read_text(); assert f'Id = "{vid}"' in cat, "give it its figures in TrailerCatalog"; return
    assert s["lods"][0] == 1.0 and len(s["lods"]) == 4 and all(len(s[k]) == 3 for k in ("paint1", "paint2", "accent")); assert s["dial_kmh"] % 20 == 0 and s["dial_rpm"] % 1000 == 0
    assert s.get("cabin_look") == "2050" or 0.2 <= s["tablet"]["w"] <= 0.45 and len(s["tablet"]["at"]) == 3, "every cabin has the screen for the map"
    if s.get("cabin_look") == "2050": assert (s.get("builder") in ("car", "truck", "van", "bus", "tractor") or s.get("extras")) and len(s["glow"]) == 3, "a 2050 cabin has its colour of light"
    cat = (Path(__file__).parents[3] / "Assets/_Project/Scripts/NetCore/VehicleCatalog.cs").read_text()
    if s.get("service"):                                                                          # nobody drives it: the game itself must send it, and no player can own it
        assert f'"{vid}"' in (Path(__file__).parents[3] / "Assets/_Project/Scripts/Game/RoadsideHelp.cs").read_text(), "nothing in the game uses this service vehicle"; assert f'Id = "{vid}"' not in cat; return
    assert f'Id = "{vid}"' in cat, "give it its figures in VehicleCatalog"


def test_a_changed_model_is_refused(tmp_path, monkeypatch):
    src = dict(url="https://example.invalid/x.glb", sha256="0" * 64); (tmp_path / ("0" * 16 + ".glb")).write_bytes(b"other"); 
    with pytest.raises(SystemExit): intake.fetch(src, tmp_path)


def test_the_traffic_uses_only_models_that_exist():
    import re
    fleet = (Path(__file__).parents[3] / "Assets/_Project/Scripts/NetCore/TrafficFleet.cs").read_text(); used = set(re.findall(r'"(\w+_\d\d)"', fleet)); assert used
    for vid in used: s = intake.read_spec(vid); assert s.get("traffic") or s.get("only_traffic"), f"{vid} writes no traffic file"


def test_a_small_copy_keeps_the_shape():
    from vehicle_kit import build as B
    g = np.stack(np.meshgrid(np.linspace(0, 1, 30), np.linspace(0, 1, 30), indexing="ij"), -1).reshape(-1, 2); n = 30; q = [(i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j) for i in range(n - 1) for j in range(n - 1)]; t = np.array([x for a, b, c, d in q for x in ((a, b, c), (a, c, d))], np.uint32)
    d = dict(pos=np.column_stack([g, np.zeros(len(g))]).astype(np.float32), nrm=np.tile(np.array([0, 0, 127], np.int8), (len(g), 1)), col=np.full((len(g), 4), 200, np.uint8), par=np.full((len(g), 4), 9, np.uint8), uv=np.zeros((len(g), 2), np.float32), idx=t.ravel())
    s = B.clustered(d, 0.1); assert len(s["pos"]) < 140 and len(s["idx"]) < len(d["idx"]) / 5 and s["idx"].max() < len(s["pos"]); np.testing.assert_allclose(s["pos"].max(0)[:2], 1, atol=0.06); assert (s["nrm"][:, 2] == 127).all() and (s["col"] == 200).all()


def test_the_finest_traffic_level_has_a_file_of_its_own(tmp_path, monkeypatch):
    """A phone never loads <id>_near.bytes: the light file alone must still hold every node, at a level a phone draws, and be the smaller one."""
    monkeypatch.setenv("ARO_AO_SAMPLES", "4"); from vehicle_kit import build as B
    B.build("okada_01", tmp_path, ao_samples=4); a, b = (preview.read(str(tmp_path / f"okada_01_{k}.bytes")) for k in ("traffic", "near"))
    assert {m["node"] for m in b["meshes"]} <= {m["node"] for m in a["meshes"]} and all(m["lod"] == 0 for m in b["meshes"]) and not b["points"] and a["id"] == b["id"] and len(a["wheels"]) == len(b["wheels"]) == 2
    for n in {m["node"] for m in a["meshes"]}: assert min(m["lod"] for m in a["meshes"] if m["node"] == n) <= 1, n
    assert (tmp_path / "okada_01_traffic.bytes").stat().st_size < 0.7 * (tmp_path / "okada_01_near.bytes").stat().st_size


def test_a_generated_model_in_one_skin_with_pictures_becomes_a_traffic_vehicle(tmp_path, monkeypatch):
    """What ARO 3D Studio gives: one mesh, no wheels of its own, its colours in a picture. The wheels are cut out where the spec says, and the near level gets a small picture of its own."""
    import io, json, hashlib
    import bpy, numpy as np
    from PIL import Image
    from vehicle_kit import build as B, core as K, intake, preview
    K.clear(); bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 0.8)); box = bpy.context.object; box.scale = (1.2, 2.4, 0.8); objs = [box]
    for x, y in ((0, -0.9), (0.55, 0.8), (-0.55, 0.8)): bpy.ops.mesh.primitive_cylinder_add(radius=0.22, depth=0.14, vertices=24, location=(x, y, 0.22), rotation=(0, np.pi / 2, 0)); objs.append(bpy.context.object)
    for k, o in enumerate(objs):                                                                      # the picture's left half is yellow (the body), the right half is dark (the tyres)
        uv = o.data.uv_layers[0].data; [setattr(d, "uv", ((0.02 + 0.44 * d.uv[0]) + (0.5 if k else 0.0), d.uv[1])) for d in uv]
    img = bpy.data.images.new("look", 64, 64); a = np.ones((64, 64, 4), np.float32); a[:, :32, :3] = (0.9, 0.6, 0.05); a[:, 32:, :3] = (0.06, 0.06, 0.06); img.pixels.foreach_set(a.ravel()); img.pack()
    m = bpy.data.materials.new("raw_surface"); m.use_nodes = True; t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = img; m.node_tree.links.new(t.outputs["Color"], next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"])
    for o in objs: o.data.materials.clear(); o.data.materials.append(m)
    bpy.ops.object.select_all(action="SELECT"); bpy.context.view_layer.objects.active = box; bpy.ops.object.join(); glb = tmp_path / "one_skin.glb"; bpy.ops.export_scene.gltf(filepath=str(glb), export_format="GLB")
    spec = json.loads((intake.SPECS / "keke_01.json").read_text()); [spec.pop(k) for k in ("builder", "kind", "riders")]
    cut = lambda x, y: dict(at=[x, y, 0.22], radius=0.24, width=0.2)
    spec.update(id="one_skin_01", source=dict(file=str(glb)), skin=dict(side=256), lods=[1.0, 0.5, 0.2], surfaces={".*": dict(smooth=0.4)}, wheels=[dict(node="fl", steer=True, drive=False, cut=cut(0, -0.9)), dict(node="rl", steer=False, drive=True, cut=cut(0.55, 0.8)), dict(node="rr", steer=False, drive=True, cut=cut(-0.55, 0.8))])
    (tmp_path / "one_skin_01.json").write_text(json.dumps(spec)); monkeypatch.setattr(intake, "SPECS", tmp_path); B.build("one_skin_01", tmp_path, ao_samples=8)
    v = preview.read(str(tmp_path / "one_skin_01_traffic.bytes")); assert len(v["wheels"]) == 3 and all(abs(w["radius"] - 0.22) < 0.02 for w in v["wheels"])
    near = preview.read(str(tmp_path / "one_skin_01_near.bytes")); assert "skin" not in v["images"], "a phone does not load the picture"; v["meshes"] += near["meshes"]      # the first level, with its picture
    pic = np.asarray(Image.open(io.BytesIO(near["images"]["skin"])).convert("RGB")).astype(float) / 255; assert pic.shape == (256, 256, 3)
    def seen(node):
        d = next(q for q in v["meshes"] if q["node"] == node and q["lod"] == 0); u = d["uv"]; u = u[u[:, 0] > -0.5]; assert len(u), node; h = 256
        t = u[d["idx"].reshape(-1, 3)].mean(1) if len(u) == len(d["uv"]) else u; return np.median(pic[np.clip(((1 - t[:, 1]) * h).astype(int), 0, h - 1), np.clip((t[:, 0] * h).astype(int), 0, h - 1)], axis=0)
    body, wheel = seen("body"), seen("wheel_0"); assert body[0] > 0.7 and body[2] < 0.3, body; assert wheel.max() < 0.25, wheel
    assert all(q["uv"] is None for q in v["meshes"] if q["lod"] == 1), "the levels further away keep their colours in their corners"


def test_a_wheel_cut_where_nothing_stands_is_refused():
    import bpy
    from mathutils import Matrix
    from vehicle_kit import core as K, intake
    K.clear(); bpy.ops.mesh.primitive_cube_add(size=1)
    with pytest.raises(SystemExit): intake.cut_wheel([bpy.context.object], Matrix.Identity(4), dict(node="fl", cut=dict(at=[9, 9, 9], radius=0.2, width=0.2)))


def test_the_cabin_screen_is_a_tablet_with_exact_picture_places():
    """The game draws one picture for every cabin: 16:10, its left at the driver's left and its top up, however the screen is turned."""
    from vehicle_kit import core as K, shapes as S
    K.clear(); fr, d = S.tablet((0.1, -0.5, 1.0), 0.32, 12, 20); assert len(fr) >= 2
    c = {tuple(round(q) for q in d.data.uv_layers["UVMap"].data[l.index].uv): np.array(d.data.vertices[l.vertex_index].co) for l in d.data.loops}
    assert len(c) == 4; wide, high = np.linalg.norm(c[(1, 0)] - c[(0, 0)]), np.linalg.norm(c[(0, 1)] - c[(0, 0)]); assert abs(wide / high - 1.6) < 1e-3 and abs(wide - 0.32) < 1e-4
    assert c[(0, 0)][0] > c[(1, 0)][0] and c[(0, 1)][2] > c[(0, 0)][2] and c[(0, 1)][1] < c[(0, 0)][1], "left is +x, up is +z, the top leans away from the driver"
    n = np.cross(c[(1, 0)] - c[(0, 0)], c[(0, 1)] - c[(0, 0)]); n *= np.sign(n[1]); assert n[0] > 0, "turned to the driver, who sits at +x"


def test_the_digital_face_has_its_picture_and_its_digits():
    """The game sets the speed from ten digits in a strip under the picture (ARO/VehicleDash, _Style 1): the picture is 1024 x 480, each digit 60 wide."""
    import io
    from PIL import Image
    from vehicle_kit import build as B
    im = Image.open(io.BytesIO(B.dash50_png(dict(name="X", dial_kmh=240, glow=[1, 0.7, 0.3])))).convert("L"); assert im.size == (1024, 480); a = np.asarray(im); strip = a[384:]
    for i in range(10): cell = strip[:, i * 60:(i + 1) * 60]; assert cell.max() > 240 and cell[:, 0].max() < 40 and cell[:, -1].max() < 40, f"digit {i} stands inside its cell"
    for i in range(6): cell = strip[:, 600 + i * 60:660 + i * 60]; assert cell.max() > 240 and cell[:, 0].max() < 40 and cell[:, -1].max() < 40 and cell[0].max() < 40 and cell[-1].max() < 40, f"warning sign {i} stands inside its cell"
    assert strip[:, 960:].max() == 0


def test_a_2050_cabin_has_a_selector_in_reach_and_every_lamp_has_its_place(tmp_path):
    """What the game moves: the selector (its own mesh, turning about its own axis), the right hand's pose on it, and a glow for each lamp at the back."""
    from vehicle_kit import build as B
    from people_kit import human
    try: human.data_dir()
    except FileNotFoundError: pytest.skip("the driver's base data is fetched by the vehicle workflow")
    B.build("car_hatch_01", tmp_path, ao_samples=2); v = preview.read(str(tmp_path / "car_hatch_01.bytes")); pt = {k: np.array(q[0]) for k, q in v["points"].items()}
    knob = [m for m in v["meshes"] if m["role"] == "selector"]; assert knob, "no selector mesh"; at = pt["reach_at"]; eye = pt["cockpit"]; assert 0.3 < np.linalg.norm(at - eye) < 0.95, "within an arm's reach of the driver"
    assert abs(np.linalg.norm(pt["reach_turn"])) < 180
    assert all(abs(pt["lamp_brake_0"][k] - pt["lamp_brake_1"][k]) < 0.05 for k in (1, 2)), "the same lamp left and right"
    for kind, n in (("brake", 2), ("left", 1), ("right", 1), ("reverse", 1), ("head", 2)):
        here = [p for q, p in pt.items() if q.startswith(f"lamp_{kind}_")]; assert len(here) >= n, kind; z = [p[2] for p in here]
        if kind in ("brake", "reverse"): assert max(z) < -1.0, f"{kind} lamps stand at the back"
        if kind == "head": assert min(z) > 1.0
    assert {k for k in preview.read(str(tmp_path / "car_hatch_01_traffic.bytes"))["points"] if k.startswith("lamp_")} == {k for k in pt if k.startswith("lamp_")}, "the same car in the traffic has the same lamps"
    side = lambda k: [p[0] for q, p in pt.items() if q.startswith(f"lamp_{k}_") and p[2] < 0]; assert max(side("left")) < 0 < min(side("right"))


HEADS, BODIES = [v for v in SPECS if intake.read_spec(v).get("builder") == "tractor"], [v for v in SPECS if "trailer" in intake.read_spec(v)]


@pytest.fixture(scope="module")
def long_trucks(tmp_path_factory):
    """One head and one body, built small: enough to see that the two fit."""
    from vehicle_kit import build as B
    d = tmp_path_factory.mktemp("long"); out = {}
    for v in ("aro_titan_440", "trailer_flat_01"): B.build(v, d, ao_samples=1); out[v] = preview.read(str(d / f"{v}.bytes"))
    return out


def test_a_head_and_a_body_fit_together(long_trucks):
    assert len(HEADS) >= 3 and len(BODIES) >= 4; h, b = long_trucks["aro_titan_440"], long_trucks["trailer_flat_01"]; P, Q = h["points"], b["points"]
    assert abs(P["king"][0][1] - Q["king"][0][1]) < 0.02, "the plate and the underside of the body are at one height"
    lo, up = np.array(Q["hit_0_min"][0]), np.array(Q["hit_0_max"][0]); cab, low = np.array(P["hit_0_min"][0]), np.array(P["hit_1_max"][0]); king = P["king"][0][2]
    assert low[1] < lo[1], "the low frame of the head passes under the body"; swing = np.hypot(up[0], up[2]); assert king + swing < cab[2] - 0.05, "the corners of the body pass behind the cab in the tightest turn"
    names = {m["node"] for m in b["meshes"]}; assert {"body", "legs", "load_pipes", "load_cement"} <= names and len(b["wheels"]) == 6; assert "hoses" in {m["node"] for m in h["meshes"]}; assert all(f"hose_{i}" in p for p in (P, Q) for i in range(3)); assert Q["legs"][0][1] > 0.3, "the legs are wound clear of the road"
