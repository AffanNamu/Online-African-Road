"""The people of the street (people_kit): the ten designs build on the CC0 MakeHuman base, stand on the ground at believable heights, walk with feet that stay where they are put, wear clothes that hang over
the posed body (nothing pokes through, every hem ends where it should, cloth looks outwards), and the export reads back as the game reads it (tools/blender/people_kit/export.py, ARO.NetCore.PeopleAsset).
Needs the MakeHuman data (tools/blender/people_kit/fetch_makehuman.sh; CI fetches it before the tests)."""
import re
from pathlib import Path
import numpy as np
import pytest
from people_kit import street as ST
from people_kit.cloth import quads

ROOT = Path(__file__).resolve().parents[3]


@pytest.fixture(scope="module")
def people():
    return {n: make() for n, make in ST.DESIGNS.items()}


@pytest.fixture(scope="module")
def poses(people):
    return {n: p.poses() for n, p in people.items()}


def _part(p, name, tr): q = next(q for q in p.fig.parts if q["name"] == name); return p.rig.skin(np.asarray(q["verts"], float), ids=q["ids"], bone=q["bone"], pose=tr)


def test_the_designs_are_the_crowds_designs():
    cs = (ROOT / "Assets/_Project/Scripts/NetCore/People.cs").read_text()
    ids = re.findall(r'new Design \{ Id = "([a-z_]+)"', cs)
    assert len(ids) == 10 and list(ST.DESIGNS) == ids, "people_kit.street.DESIGNS must list PeopleKit.Designs' ids in the same order (the game swaps them one for one)"
    from people_kit.export import COLOURWAYS
    assert set(COLOURWAYS) == set(ids) and all(len(c) == 3 for c in COLOURWAYS.values())


def test_heights_and_feet(people, poses):
    for n, p in people.items():
        child = n.startswith(("boy", "girl")); lo, hi = (1.25, 1.50) if child else (1.52, 1.90); assert lo <= p.fig.h.stature <= hi, (n, p.fig.h.stature)
        for i, tr in enumerate(poses[n]): low = min(_part(p, f"shoe_{k}", tr)[:, 1].min() for k in "lr"); assert abs(low) < 0.002, (n, i, low)          # one foot always carries the person


def test_shoes_are_closed_and_outwards(people):
    """Signed volume of each shoe (divergence theorem): positive only when every face looks out."""
    for n, p in people.items():
        for q in p.fig.parts:
            if not q["name"].startswith("shoe_"): continue
            v = np.asarray(q["verts"]); vol = sum(np.dot(v[f[0]], np.cross(v[f[k]], v[f[k + 1]])) / 6.0 for f in q["faces"] for k in range(1, len(f) - 1)); assert 2e-4 < vol < 3e-3, (n, q["name"], vol)


def test_a_foot_on_the_ground_stays_where_it_is(people):
    """The game moves a walker 1.4 m a cycle (0.95 m for a child): the standing foot must move back by just as much, or it would slide."""
    from people_kit.gait import walking
    for n, p in people.items():
        child = n.startswith(("boy", "girl")); v0 = np.asarray(next(q for q in p.fig.parts if q["name"] == "shoe_l")["verts"], float); mid = np.argsort(np.abs(v0[:, 2] - np.median(v0[:, 2])) + v0[:, 1] * 3)[:6]
        z = [p.rig.skin(v0, bone="foot_l", pose=walking(p.rig, i / 16, p.stride, p.arms).solve())[mid, 2].mean() for i in (2, 6)]; run = (z[0] - z[1]) / 4 * 16; want = 0.95 if child else 1.40
        assert abs(run - want) < 0.07 * want, (n, round(run, 2))


def test_they_run_and_go_down_on_hands_and_knees(people):
    """Getting out of the way of a car: the foot that carries a runner moves back as far as the game moves them on (NetCore/CrowdMotion.cs RunCycle), the knees come up, the body leans into it; and the figure
    that goes down has its hands and knees on the ground once the game leans it over (TipDown)."""
    from people_kit.gait import TIP, grounded, running, stumbling
    cs = (ROOT / "Assets/_Project/Scripts/NetCore/CrowdMotion.cs").read_text(); num = lambda k: float(re.search(k + r" = ([0-9.]+)f", cs).group(1)); assert num("TipDown") == TIP
    for n, p in people.items():
        child = n.startswith(("boy", "girl")); v0 = np.asarray(next(q for q in p.fig.parts if q["name"] == "shoe_l")["verts"], float); mid = np.argsort(np.abs(v0[:, 2] - np.median(v0[:, 2])) + v0[:, 1] * 3)[:6]
        z = [p.rig.skin(v0, bone="foot_l", pose=running(p.rig, i / 24, p.stride).solve())[mid, 2].mean() for i in (2, 7)]; assert abs((z[0] - z[1]) / 5 * 24 - num("RunCycleChild" if child else "RunCycle")) < 0.12, n
        at = lambda tr, b: tr[0][p.rig.index[b]] @ p.rig.head[p.rig.index[b]] + tr[1][p.rig.index[b]]
        up = grounded(running(p.rig, 0.76, p.stride), [(v0, "foot_l")]); assert at(up, "calf_l")[1] > at(up, "calf_r")[1] + 0.11 * p.fig.k, n; assert at(up, "neck_01")[2] > at(up, "pelvis")[2] + 0.05, n
        low = stumbling(p.rig, low=True).solve(); a = np.radians(TIP); y = {b: at(low, b)[1] * np.cos(a) - at(low, b)[2] * np.sin(a) for b in ("hand_l", "hand_r", "calf_l", "calf_r", "pelvis", "neck_01", "head")}
        ground = min(y["hand_l"], y["hand_r"]); assert abs(y["hand_l"] - y["hand_r"]) < 0.13 and abs(min(y["calf_l"], y["calf_r"]) - ground) < 0.17, (n, y); assert y["neck_01"] - ground > 0.3 * p.fig.k and y["pelvis"] - ground > 0.2 * p.fig.k, (n, y)


def test_cloth_looks_outwards_and_nothing_pokes_through(people, poses):

    for n, p in people.items():
        for tr in (poses[n][1], poses[n][4], poses[n][8]):
            arms = np.concatenate([_part(p, q["name"], tr) for q in p.fig.parts if q["name"].startswith("hand")]); assert np.isfinite(arms).all()
            for g in p.grids:
                q = g.make(tr, *g.size[0]); assert np.isfinite(q).all() and np.allclose(q[:, 0], q[:, -1], atol=1e-6) == g.closed, (n, g.name)
                if g.name.startswith(("sleeve", "collar", "hood")): continue
                t = quads(q.shape[0], q.shape[1], g.flip); v = q.reshape(-1, 3); nn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); c = v[t].mean(1); out = c - np.array([0, 0, 0]); ring = q.mean(1)[t[:, 0] // q.shape[1]]; out = (c - ring) * [1, 0, 1]
                area = np.linalg.norm(nn, axis=1); assert (area * ((nn * out).sum(1) > 0)).sum() / area.sum() > 0.93, (n, g.name)
            # the thighs and shins are inside the gown at every height it covers
            gown = next((g for g in p.grids if g.name in ("gown", "riga", "dress", "wrapper")), None)
            if gown is None: continue
            q = gown.make(tr, 48, 30); body = p.fig.body_at(tr); bones = np.array(p.rig.names)[np.argmax(p.rig.W[:len(body)], 1)]; leg = body[np.char.startswith(bones.astype(str), "calf") | np.char.startswith(bones.astype(str), "thigh")]
            for r in q[6:-1]:
                y = r[:, 1].mean(); s = leg[np.abs(leg[:, 1] - y) < 0.01]
                if len(s) < 6: continue
                c = r[:-1, [0, 2]].mean(0); d = s[:, [0, 2]] - c; a = np.arctan2(d[:, 0], d[:, 1]); ra = np.arctan2(r[:-1, 0] - c[0], r[:-1, 2] - c[1]); rr = np.hypot(r[:-1, 0] - c[0], r[:-1, 2] - c[1]); o = np.argsort(ra); lim = np.interp(a, ra[o], rr[o], period=2 * np.pi); assert (np.hypot(d[:, 0], d[:, 1]) - lim).max() < 0.012, (n, round(y, 2), (np.hypot(d[:, 0], d[:, 1]) - lim).max())


def test_hems_end_where_they_should(people, poses):
    for n, name, lo, hi in (("man_babban_riga", "riga", -0.32, -0.10), ("man_kaftan_cap", "gown", -0.28, -0.06), ("man_kaftan_plain", "gown", -0.28, -0.06)):
        p = people[n]; g = next(g for g in p.grids if g.name == name)
        for tr in poses[n]: h = g.make(tr, *g.size[0])[-1, :, 1]; assert np.ptp(h) < 0.02 and lo < h.mean() - p.fig.knee_y < hi, (n, h.mean() - p.fig.knee_y)
    for n in ("woman_hijab_long", "woman_abaya", "woman_hijab_wrapper", "girl_school_hijab"):
        p = people[n]; veil = next(g for g in p.grids if g.name == "veil"); under = next(g for g in p.grids if g.name in ("dress", "blouse"))
        for tr in (poses[n][0], poses[n][8]): assert under.make(tr, *under.size[0])[0, :, 1].min() > veil.make(tr, *veil.size[0])[-1, :, 1].max(), (n, "the dress must reach up under the scarf")


def test_the_face_is_free_and_the_scarf_leaves_no_gap(people, poses):
    for n in ("woman_hijab_long", "woman_abaya", "woman_hijab_wrapper", "girl_school_hijab"):
        p = people[n]; k = p.fig.k
        for tr in (poses[n][2], poses[n][8]):
            hood = next(g for g in p.grids if g.name == "hood").make(tr, 26, 9); veil = next(g for g in p.grids if g.name == "veil").make(tr, 28, 15); edge = hood[0]; assert np.ptp(edge[:, 0]) > 0.10 * k and np.ptp(edge[:, 1]) > 0.15 * k                      # an oval from brow to chin
            assert veil[0, :, 1].min() > hood[:, :, 1].min(), (n, "the scarf starts above the lower edge of the hood")


def test_export_reads_back_as_the_game_reads_it(tmp_path):
    from people_kit import export as EX
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True); d, pics = EX.export_design("boy_school", 0, log=lambda *_: None); assert sorted(pics) == [0, 1, 2, 3, 4, 5]
    size = EX.write([d], tmp_path / "people.bytes"); a = EX.read(tmp_path / "people.bytes")
    assert size == (tmp_path / "people.bytes").stat().st_size and a["version"] == EX.VERSION and a["walk"] == 8 and a["idle"] == 4 and a["run"] == 6 and a["fall"] == 2
    D = a["designs"][0]; assert D["id"] == "boy_school" and D["child"] and D["skin_tiles"] == [0, 1, 2] and D["cloth_tiles"] == [3, 4, 5]
    n0, n1, n2 = (len(l["tris"]) for l in D["lods"]); assert 2400 < n0 <= 4400 and 800 < n1 <= 1300 and 200 < n2 <= 450
    assert [len(l["frames"]) for l in D["lods"]] == [20, 20, 12]
    for L in D["lods"]:
        n = len(L["group"]); assert L["tris"].max() < n and set(np.unique(L["group"])) == {0, 1} and (L["uv"] >= 0).all() and (L["uv"] <= 1).all()
        for i, (p, q) in enumerate(L["frames"]):
            assert np.abs(p).max() < 2.0 and -0.06 < p[:, 1].min() < 0.06, (i, p[:, 1].min()); assert np.allclose(np.linalg.norm(q, axis=1), 1.0, atol=0.03)
            if i == 8: head = p[(L["group"] == 0) & (p[:, 1] > p[:, 1].max() - 0.25)]; assert head[:, 2].max() > 0.05                 # the figure faces +z
    skin, shirt = pics[0].reshape(-1, 3).mean(0), pics[3].reshape(-1, 3).mean(0); assert skin[0] > skin[2] and 0.05 < skin.mean() < 0.5 and shirt.mean() > 0.3
    uv = EX.atlas_uv(a, D["lods"][0]["uv"], D["lods"][0]["group"], D["skin_tiles"][1], D["cloth_tiles"][2]); t = EX.TILE / EX.ATLAS; s0 = D["lods"][0]["group"] == 0
    assert (uv[s0, 0] >= t - 1e-6).all() and (uv[s0, 0] <= 2 * t + 1e-6).all() and (uv[~s0, 0] >= 5 * t - 1e-6).all() and (uv[~s0, 0] <= 6 * t + 1e-6).all() and (uv[:, 1] >= 1 - t - 1e-6).all()
