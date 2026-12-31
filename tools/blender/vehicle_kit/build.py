"""Builds vehicles into files the game loads:  python -m vehicle_kit.build --out Assets/ThirdParty/ARO/Resources/Vehicles [ids...]
Every id has a spec in specs/. A spec with a `source` is an outside model (intake.py); a spec with a `builder` is modelled by our own code (vehicle_kit/<module>.py)."""
from __future__ import annotations
import argparse, importlib, io, json, math, os, sys, time
from pathlib import Path
import bpy, numpy as np
from mathutils import Vector
from . import core as K, intake, pack, skin, driver as D

CACHE = Path(os.environ.get("ARO_VEHICLE_CACHE", Path.home() / ".aro" / "vehicle_cache"))


def lfu(v): return np.array([v[0], v[2], -v[1]], float)                                             # Blender axes to (left, up, forward)
def game(v): return (-float(v[0]), float(v[1]), float(v[2]))                                        # (left, up, forward) to the game's axes


def verts(objs):
    out = []
    for o in objs:
        n = len(o.data.vertices); c = np.zeros(n * 3, np.float32); o.data.vertices.foreach_get("co", c); m = np.array(o.matrix_world); out.append(c.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3])
    return np.concatenate(out)


def wheel_info(rim_objs):
    """The steering wheel's plane from its rim: centre, axis towards the driver, in-plane up, and the rim point in a direction."""
    v = np.array([lfu(p) for p in verts(rim_objs)]); lo, hi = v.min(0), v.max(0); c0 = v.mean(0); u, s, vt = np.linalg.svd(v - c0, full_matrices=False); a = vt[2]
    if a[2] > 0: a = -a                                                                             # towards the driver: backwards
    up = np.array([0, 1.0, 0]) - a * a[1]; up /= np.linalg.norm(up); left = np.cross(up, a); left = left if left[0] > 0 else -left
    q = np.column_stack([(v - c0) @ left, (v - c0) @ up, (v - c0) @ a]); c = c0 + left * (q[:, 0].min() + q[:, 0].max()) / 2 + up * (q[:, 1].min() + q[:, 1].max()) / 2

    def point(o):
        w = v - c; r = w - np.outer(w @ a, a); rn = np.linalg.norm(r, axis=1); on = (r @ o) / np.maximum(rn, 1e-6) > math.cos(math.radians(9)); r_ = rn[on]; k = w[on] @ a
        r0, r1 = np.percentile(r_, 12), r_.max(); return c + o * (r0 + r1) / 2 + a * (k.min() + k.max()) / 2, float(max(min((r1 - r0) / 2, 0.024), 0.011))
    return dict(c=c, a=a, up=up, left=left, point=point)


def dash_png(spec, w=512, h=192):
    """The instrument face: two dials with ticks and small lamps (the needles are drawn by the game)."""
    from PIL import Image, ImageDraw, ImageFont
    s = 3; im = Image.new("RGB", (w * s, h * s), (6, 7, 9)); d = ImageDraw.Draw(im); acc = tuple(int(255 * x) for x in spec.get("dash_colour", (0.95, 0.52, 0.16))); f = ImageFont.load_default(17 * s); g = ImageFont.load_default(13 * s)
    for cx, n, lab, step in ((0.27, spec["dial_kmh"] // 20, "km/h", 20), (0.73, spec["dial_rpm"] // 1000, "x1000", 1)):
        x0, y0, r = cx * w * s, 0.53 * h * s, 0.44 * h * s; d.ellipse([x0 - r, y0 - r, x0 + r, y0 + r], outline=(90, 94, 100), width=2 * s)
        for i in range(n * 5 + 1):
            a = math.radians(225 - 270 * i / (n * 5)); big = i % 5 == 0; r0 = r * (0.80 if big else 0.88); red = lab == "x1000" and i / 5 >= spec["dial_rpm"] / 1000 - 1.2
            d.line([x0 + r0 * math.cos(a), y0 - r0 * math.sin(a), x0 + r * 0.95 * math.cos(a), y0 - r * 0.95 * math.sin(a)], fill=(230, 40, 30) if red else (235, 236, 238), width=(3 if big else 1) * s)
            if big and (n <= 9 or (i // 5) % 2 == 0): t = str(i // 5 * step); d.text((x0 + r * 0.63 * math.cos(a), y0 - r * 0.63 * math.sin(a)), t, font=f if n <= 9 else g, fill=(235, 236, 238), anchor="mm")
        d.text((x0, y0 + r * 0.45), lab, font=g, fill=acc, anchor="mm")
    for i, c in enumerate(((60, 170, 80), (60, 120, 230), acc)): d.ellipse([(w * 0.5 - 14 + i * 14 - 3) * s, 20 * s, (w * 0.5 - 14 + i * 14 + 3) * s, 26 * s], fill=c)
    im = im.resize((w, h), Image.LANCZOS); b = io.BytesIO(); im.save(b, "PNG", optimize=True); return b.getvalue()


def _sign(d, i, x, y, s):
    """The warning signs of a dashboard, white on black, 52 wide: 0 an arrow, 1 dipped lights, 2 full lights, 3 the handbrake, 4 fuel, 5 the engine. The game gives each its colour."""
    P = lambda *q: [(x + a * s, y + b * s) for a, b in q]; W = (255, 255, 255); w = int(4.5 * s)
    if i == 0: d.polygon(P((25, 0), (2, -23), (2, -10), (-24, -10), (-24, 10), (2, 10), (2, 23)), fill=W)
    elif i in (1, 2):
        d.pieslice([x - 13 * s, y - 20 * s, x + 26 * s, y + 20 * s], -90, 90, fill=W); d.rectangle([x + 1 * s, y - 20 * s, x + 7 * s, y + 20 * s], fill=W)
        for k in range(4 if i == 1 else 4): q = -15 + 10 * k; d.line(P((-4, q), (-25, q + (8 if i == 1 else 0))), fill=W, width=w)
    elif i == 3:
        d.ellipse([x - 16 * s, y - 16 * s, x + 16 * s, y + 16 * s], outline=W, width=w); d.line(P((0, -9), (0, 2)), fill=W, width=int(5 * s)); d.ellipse([x - 3 * s, y + 5 * s, x + 3 * s, y + 11 * s], fill=W)
        for a, b in ((130, 230), (-50, 50)): d.arc([x - 25 * s, y - 25 * s, x + 25 * s, y + 25 * s], a, b, fill=W, width=w)
    elif i == 4:
        d.rounded_rectangle([x - 19 * s, y - 22 * s, x + 7 * s, y + 22 * s], 3 * s, fill=W); d.rectangle([x - 14 * s, y - 16 * s, x + 2 * s, y - 4 * s], fill=(0, 0, 0)); d.line(P((7, 2), (13, 2), (13, 13), (19, 13), (19, -8), (11, -17)), fill=W, width=w, joint="curve")
    elif i == 5:
        d.polygon(P((-16, -10), (-8, -10), (-8, -14), (8, -14), (8, -10), (14, -4), (20, -4), (20, -10), (25, -10), (25, 14), (20, 14), (20, 8), (14, 8), (10, 16), (-8, 16), (-13, 10), (-16, 10)), fill=W); d.rectangle([x - 9 * s, y - 21 * s, x + 9 * s, y - 17 * s], fill=W); d.rectangle([x - 25 * s, y - 8 * s, x - 21 * s, y + 9 * s], fill=W); d.rectangle([x - 22 * s, y - 2 * s, x - 15 * s, y + 3 * s], fill=W)


def dash50_png(spec, w=1024, h=384, strip=96):
    """The instrument face of a 2050 cabin: what stands still on it (a ring with its figures, the gear letters, the power scale); under it a strip with the ten digits, from which the game sets the speed. The game
    also lights the ring, the letter and the bars (ARO/VehicleDash, _Style 1)."""
    from PIL import Image, ImageDraw, ImageFont
    from .truck import FONT
    s = 2; im = Image.new("RGB", (w * s, (h + strip) * s), (5, 7, 10)); d = ImageDraw.Draw(im); font = lambda n, k: ImageFont.truetype(str(FONT / f"Montserrat-{n}.ttf"), k * s); H = h * s; A = w / h; acc = tuple(int(255 * x) for x in spec.get("glow", (0.25, 0.78, 0.95)))
    for y in range(H): v = y / H; d.line([(0, y), (w * s, y)], fill=tuple(int(a + (b - a) * v) for a, b in zip((8, 11, 15), (4, 5, 8))))
    cx, cy = w * s / 2, H / 2; at = lambda r, a: (cx + r * H * math.cos(a), cy - r * H * math.sin(a)); top = spec["dial_kmh"]; d.arc([cx - 0.43 * H, cy - 0.43 * H, cx + 0.43 * H, cy + 0.43 * H], 135, 405, fill=(38, 46, 56), width=int(0.030 * H))
    for k in range(0, top + 1, 20):
        a = math.radians(225 - 270 * k / top); d.line([at(0.385, a), at(0.362 if k % 40 else 0.345, a)], fill=(132, 142, 154), width=3 * s)
    d.text((cx, cy + 0.245 * H), "km/h", font=font("SemiBold", 34), fill=(172, 182, 194), anchor="mm")          # few words, all of them large: a phone shows this face four times smaller
    for f, a in ((0, 225), (1, -45)): d.text(at(0.455, math.radians(a + (14 if f else -14))), str(int(top * f)), font=font("SemiBold", 24), fill=(120, 130, 142), anchor="mm")
    for i, t in enumerate("PRND"): d.text((w * s * (0.070 + 0.067 * i), 0.50 * H), t, font=font("Bold", 58), fill=(66, 74, 86), anchor="mm")
    d.rectangle([0, H, w * s, (h + strip) * s], fill=(0, 0, 0))
    for i in range(6): _sign(d, i, (600 + (i + 0.5) * 60) * s, H + strip * s / 2, s)
    for i in range(10): d.text(((i + 0.5) * 60 * s, H + strip * s / 2), str(i), font=font("SemiBold", 88), fill=(255, 255, 255), anchor="mm")
    im = im.resize((w, h + strip), Image.LANCZOS); b = io.BytesIO(); im.save(b, "PNG", optimize=True); return b.getvalue()


def display_png(spec, w=640, h=400):
    """What the cabin screen shows until the game draws the live map on it: a quiet map with the way ahead."""
    from PIL import Image, ImageDraw
    s = 2; im = Image.new("RGB", (w * s, h * s), (13, 20, 28)); d = ImageDraw.Draw(im); acc = tuple(int(255 * x) for x in spec.get("glow", (0.25, 0.78, 0.95)))
    line = lambda pts, c, t: d.line([(x * w * s, y * h * s) for x, y in pts], fill=c, width=int(t * s), joint="curve")
    for k in range(9): line([(0, 0.02 + k * 0.14), (1, 0.10 + k * 0.13)], (30, 42, 54), 4); line([(0.04 + k * 0.13, 0), (0.10 + k * 0.12, 1)], (30, 42, 54), 4)
    line([(0, 0.62), (0.32, 0.60), (0.55, 0.52), (1, 0.44)], (54, 72, 88), 13); line([(0.58, 0), (0.55, 0.52), (0.50, 1)], (54, 72, 88), 13)
    way = [(0.505, 0.96), (0.55, 0.52), (0.74, 0.485), (0.80, 0.12)]; line(way, tuple(c // 3 for c in acc), 17); line(way, acc, 8); x, y = 0.522 * w * s, 0.80 * h * s; d.ellipse([x - 13 * s, y - 13 * s, x + 13 * s, y + 13 * s], fill=(245, 248, 250)); d.ellipse([x - 8 * s, y - 8 * s, x + 8 * s, y + 8 * s], fill=acc)
    im = im.resize((w, h), Image.LANCZOS); b = io.BytesIO(); im.save(b, "JPEG", quality=86); return b.getvalue()


def planar_uv(o, wide=(0.0, 1.0), high=(0.0, 1.0)):
    """Lays the picture flat on a panel (the instrument face): u to the driver's right, v up."""
    v = np.array([lfu(p) for p in verts([o])]); lo, hi = v.min(0), v.max(0); me = o.data; vi = np.zeros(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", vi)
    u = (hi[0] - v[vi, 0]) / max(hi[0] - lo[0], 1e-6); w = (v[vi, 1] - lo[1]) / max(hi[1] - lo[1], 1e-6); me.uv_layers.active.data.foreach_set("uv", np.column_stack([u, w]).astype(np.float32).ravel())


def clustered(d, cell):
    """A far smaller copy of a soft shape (the driver) for traffic: every point of a small cube becomes one."""
    k = np.round(d["pos"] / cell).astype(np.int64); _, inv = np.unique(k, axis=0, return_inverse=True); inv = inv.ravel(); n = inv.max() + 1; c = np.bincount(inv, minlength=n)[:, None]
    mean = lambda a: np.column_stack([np.bincount(inv, weights=a[:, i].astype(float), minlength=n) for i in range(a.shape[1])]) / c
    nr = mean(d["nrm"]); nr /= np.maximum(np.linalg.norm(nr, axis=1, keepdims=True), 1e-6); t = inv[d["idx"].reshape(-1, 3).astype(np.int64)]; t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    u, first = np.unique(np.sort(t, 1), axis=0, return_index=True); t = t[first]; return dict(pos=mean(d["pos"]).astype(np.float32), nrm=np.round(nr * 127).astype(np.int8), col=np.round(mean(d["col"])).astype(np.uint8), par=np.round(mean(d["par"])).astype(np.uint8), uv=np.zeros((n, 2), np.float32), idx=t.astype(np.uint32).ravel())


def stacked(parts):
    base, I = 0, []
    for d in parts: I.append(d["idx"].astype(np.uint32) + base); base += len(d["pos"])
    return dict({k: np.concatenate([d[k] for d in parts]) for k in ("pos", "nrm", "col", "par", "uv")}, idx=np.concatenate(I))


def lamp_points(ob):
    """Where each lamp is and how large, for the light it throws around itself in the game: points "lamp_<brake|left|right|reverse|head>_<n>", their two angles carrying half the width and half the height."""
    out = []
    for (role, _), o in ob.items():
        if role not in ("brake", "left", "right", "reverse", "head"): continue
        me = o.data; v = np.array([K.to_game(o.matrix_world @ p.co) for p in me.vertices]); up = np.arange(len(v))
        def root(i):
            while up[i] != i: up[i] = up[up[i]]; i = up[i]
            return i
        for e in me.edges: up[root(e.vertices[0])] = root(e.vertices[1])
        near = lambda a, b: all(a[0][k] - 0.03 < b[1][k] and b[0][k] - 0.03 < a[1][k] for k in (0, 1)) and (a[0][2] > 0) == (b[0][2] > 0) and not (a[1][0] < 0 < b[0][0] or b[1][0] < 0 < a[0][0])      # pieces of one lamp touch or nearly do, on one side of the car
        lamps = []; r = np.array([root(i) for i in range(len(v))])
        for k in np.unique(r):
            q = v[r == k]; one = [q.min(0), q.max(0)]
            while True:
                hit = next((x for x in lamps if near(x, one)), None)
                if hit is None: break
                lamps = [x for x in lamps if x is not hit]; one = [np.minimum(hit[0], one[0]), np.maximum(hit[1], one[1])]
            lamps.append(one)
        n = 0
        for a, b in sorted(lamps, key=lambda x: (-x[0][2], x[0][0], x[0][1])):
            front = a[2] > 0
            if (role in ("brake", "reverse") and front) or (role == "head" and not front) or max(b[0] - a[0], b[1] - a[1]) < 0.02: continue
            out.append((f"lamp_{role}_{n}", tuple(float(x) for x in ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, b[2] + 0.015 if front else a[2] - 0.015)), (float(max(0.02, (b[0] - a[0]) / 2)), float(max(0.015, (b[1] - a[1]) / 2))))); n += 1
    return out


def yard_file(path, veh):
    """The same vehicle standing in a yard with nobody in it (the trucks and bodies of a depot, Game: World/YardTrucks.cs): the traffic's file, begun one level of detail farther down, so that it costs a third of the download."""
    veh = dict(veh, meshes=[m for m in veh["meshes"] if m["node"] not in ("driver", "driver_head", "driver_hand", "steering")]); veh.pop("wave", None); return traffic_file(path, veh, first=2, whole=True)


def traffic_file(path, veh, first=1, whole=False):
    """The same vehicle for the traffic of the streets (<id>_traffic.bytes): three levels of detail from level `first` on, without what only the player's own vehicle needs. Nodes: body (with everything that
    does not move), glass, head, brake and the wheels. The first level, which only the highest setting draws and which is two thirds of the weight, goes into a file of its own (<id>_near.bytes), so a phone
    never loads it; `whole` keeps all in one."""
    by = {}
    for m in veh["meshes"]: by.setdefault(m["node"], {})[m["lod"]] = m
    at = lambda n, l: by[n][max(k for k in by[n] if k <= l)] if n in by else None
    moved = lambda m: dict(m["data"], pos=m["data"]["pos"] + np.array(m.get("pivot", (0, 0, 0)), np.float32)); out = []
    for l in range(3):
        src = l + first; near = [moved(at("body", src))]; skinned = at("body", src).get("skin", False)
        if skinned: bare = lambda d: dict(d, uv=np.full((len(d["pos"]), 2), -1, np.float32))
        else: bare = lambda d: d
        if "driver" in by and (l < 2 or first == 0): out.append(dict(node="driver", role="driver", lod=l, data=clustered(stacked([at(n, 0)["data"] for n in ("driver", "driver_head") if n in by]), (0.018, 0.055, 0.10)[l])))      # apart, so a parked car can stand empty; a rider out in the open is seen from afar too
        if l == 0 and "wave" in veh: out.append(dict(node="driver_hand", role="driver", lod=0, data=clustered(stacked(veh["wave"]), 0.02)))      # the same driver with a hand out of the window: shown in place of the other for a moment
        if l < 2: near += [bare(moved(at(n, 0))) for n in ("left", "right", "reverse", "sign") if n in by]
        if l == 0 and "steering" in by: near += [bare(clustered(moved(at("steering", 0)), 0.02))]
        out.append(dict(node="body", role="body", lod=l, data=stacked(near), skin=skinned))
    for l in range(2):
        if "glass" in by: m = at("glass", l + first); out.append(dict(node="glass", role="glass", lod=l, data=moved(m)))
    for n in ("head", "brake"):
        if n in by: m = moved(at(n, 0)); out += [dict(node=n, role=n, lod=0, data=m), dict(node=n, role=n, lod=2, data=clustered(m, 0.05))]
    for i in range(len(veh["wheels"])):
        for l in range(3): m = at(f"wheel_{i}", l + first); out.append(dict(m, lod=l))
    out = [m for m in out if len(m["data"]["idx"])]; keep = ("size", "box_min", "box_max", "paint1", "paint2", "accent")
    skin = [i for i in veh.get("images", []) if i[0] == "skin"]      # only the first level is drawn with the picture
    level1 = {m["node"] for m in out if m["lod"] == 1}; near = [] if whole else [m for m in out if m["lod"] == 0 and m["node"] in level1]; base = [m for m in out if not any(m is n for n in near)]
    size = pack.write(path, dict(veh, points=[p for p in veh["points"] if p[0] in keep or p[0].startswith("lamp_") or p[0] in ("deck", "king")], meshes=base, bones=[], images=[] if near else skin)); tri = [0, 0, 0]
    for m in out:
        for l in range(3):
            if m["lod"] == max(q["lod"] for q in out if q["node"] == m["node"] and q["lod"] <= l): tri[l] += len(m["data"]["idx"]) // 3
    more = pack.write(Path(path).with_name(veh["id"] + "_near.bytes"), dict(veh, points=[], meshes=near, bones=[], images=skin)) if near else 0
    print("[traffic]", json.dumps(dict(id=veh["id"], bytes=size, near=more, triangles=tri))); return size


def waving(dr, W):
    """The driver with one hand off the wheel, for the traffic."""
    a, b, _, _ = D.build(dr["outfit"], dr["seed"], dr["skin"], dr["hip"], dr["recline_deg"], W, top=dr.get("top"), folds=False, wave=True, **dr.get("pose", {})); return [a, b]


def build(vid, out, cache=CACHE, ao_samples=int(os.environ.get("ARO_AO_SAMPLES", "48"))):
    t0 = time.time(); spec = intake.read_spec(vid)
    if "driver" in spec: from . import shapes as S0; h = spec["driver"]["hip"]; S0.EYE[:] = [h[0], 0.03 - h[2], h[1] + 0.70]
    if "builder" in spec: parts = importlib.import_module("vehicle_kit." + spec["builder"]).build(spec)
    else: parts = intake.load(spec, cache)
    if "tablet" in spec: from . import shapes as S; fr, di = S.tablet(**spec["tablet"]); parts[("body", "body")] += S.painted(fr); parts[("display", "display")] = S.painted([di])
    meshes, points, report = [], [], {}
    if spec.get("only_traffic"): return build_traffic_only(vid, spec, parts, out, ao_samples)
    if "trailer" in spec: from . import trailer; return trailer.write(vid, spec, parts, out, ao_samples)      # the body behind the head of a long truck: no engine, no driver
    rim = [o for o in parts[("steering", "steering")] if o.name.split(".")[0] == spec["steering"]["rim"]] or parts[("steering", "steering")]; W = wheel_info(rim)
    # one object per piece that moves or has its own look
    ob = {}
    for (role, key), objs in parts.items():
        if role == "indicators":                                                                     # left and right by side (the driver's left is +x in Blender)
            for side, sg in (("left", 1), ("right", -1)):
                cp = []
                for o in objs:
                    c = o.copy(); c.data = o.data.copy(); bpy.context.scene.collection.objects.link(c); me = c.data; mw = c.matrix_world
                    bad = [p.index for p in me.polygons if (mw @ p.center).x * sg < 0]; import bmesh; bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.faces[i] for i in bad], context="FACES"); bm.to_mesh(me); bm.free(); cp.append(c)
                j = K.join(cp, side)
                if j: ob[(side, side)] = j
            for o in objs: bpy.data.objects.remove(o, do_unlink=True)
        else: ob[(role, key)] = K.join(objs, f"{role}_{key}")
    hidden = [o for (r, _), o in ob.items() if r in ("glass", "head", "brake", "left", "right")]
    solid = [o for (r, _), o in ob.items() if r in ("body", "wheel", "hub", "steering", "screen", "display", "selector")]
    if ("display", "display") not in ob: raise SystemExit(f"{vid}: the cabin has no screen for the map (give the spec a \"tablet\")")
    if ("body", "body") in ob and "source" not in spec: report["turned"] = K.face_out(ob[("body", "body")])
    K.bake_ao(solid, hidden, ao_samples, spec.get("ao_distance", 0.6))
    lods = spec["lods"]; tris = {}
    def add(node, role, o, pivot=(0, 0, 0), axis=(0, 0, 1), levels=(0,), ratios=(1.0,)):
        for l, r in zip(levels, ratios):
            c = o
            if r < 0.999: c = o.copy(); c.data = o.data.copy(); bpy.context.scene.collection.objects.link(c); K.decimate(c, r, inward=(0.03 if r > 0.2 else 0.10) if role == "body" else 0.0)
            d = K.buffers(c, pivot, keep_uv=role in ("screen", "display")); meshes.append(dict(node=node, role=role, lod=l, pivot=K.to_game(pivot), axis=game(axis), data=d)); tris[l] = tris.get(l, 0) + len(d["idx"]) // 3
    for (role, key), o in ob.items():
        if role == "body": add(key, "body", o, levels=range(len(lods)), ratios=lods)
        elif role == "glass": add("glass", "glass", o, levels=(0, 1, 2), ratios=(1.0, 0.4, 0.12))
        elif role in ("head", "brake", "left", "right", "reverse"): add(role, role, o)
        elif role == "screen": planar_uv(o); add("screen", "screen", o)
        elif role == "display": add("display", "display", o)
        elif role == "selector": add("selector", "selector", o, pivot=tuple(spec["selector"]), axis=(0, 0, 1))
        elif role == "steering": add("steering", "steering", o, pivot=(W["c"][0], -W["c"][2], W["c"][1]), axis=W["a"])
    wheels = []
    for w in spec["wheels"]:
        o = ob[("wheel", w["node"])]; v = verts([o]); lo, hi = v.min(0), v.max(0); hub = (lo + hi) / 2; rad = float((hi[2] - lo[2]) / 2); hub[2] = max(hub[2], rad)
        wheels.append(dict(left=hub[0] > 0, steer=w["steer"], drive=w["drive"], hub=K.to_game(hub), radius=rad, width=float(hi[0] - lo[0]))); nd = f"wheel_{len(wheels) - 1}"
        add(nd, "wheel", o, pivot=tuple(hub), levels=range(4), ratios=spec.get("wheel_lods", (1.0, 0.3, 0.1, 0.03)))
        if ("hub", w["node"]) in ob: add(f"hub_{len(wheels) - 1}", "hub", ob[("hub", w["node"])], pivot=tuple(hub))
    dr = spec["driver"]; bm, hm, bones, info = D.build(dr["outfit"], dr["seed"], dr["skin"], dr["hip"], dr["recline_deg"], W, top=dr.get("top"), reach=(lfu(spec["selector"]) + np.array([0, 0.018, 0])) if "selector" in spec else None, **dr.get("pose", {}))
    for node, role, d in (("driver", "driver", bm), ("driver_head", "driver_head", hm)): meshes.append(dict(node=node, role=role, lod=0, data=d)); tris[0] += len(d["idx"]) // 3
    e = info["eye"]; steer_to_eye = W["c"]
    body = verts([ob[("body", "body")]]); lo, hi = body.min(0), body.max(0); hw = max(abs(lo[0]), hi[0])
    P = lambda name, p, pitch=0.0, yaw=0.0: points.append((name, tuple(float(x) for x in p), (pitch, yaw)))
    cam = spec.get("cameras", {}); eo = cam.get("eye_offset", [0, 0.0, 0.02]); P("cockpit", (e[0] + eo[0], e[1] + eo[1], e[2] + eo[2]), cam.get("eye_pitch", 5.0))
    cb = cam.get("cabin", [0.42, 0.10, 0.78]); cp = np.array([e[0] + cb[0], e[1] + cb[1], e[2] + cb[2]]); look = np.array([e[0], e[1] - cam.get("cabin_drop", 0.20), e[2] + 0.12]) - cp
    P("cabin", cp, -math.degrees(math.atan2(look[1], math.hypot(look[0], look[2]))), math.degrees(math.atan2(look[0], look[2])))
    P("bumper", (0, 0.55, -lo[1] + 0.05), 2.0); P("eye", e)
    if "reach" in info:                                                                              # the right hand on the selector: its wrist, and how far the hand turns from the wheel to there (axis times degrees)
        w_, R_ = info.pop("reach"); F_ = np.diag([-1.0, 1.0, 1.0]); R_ = F_ @ R_ @ F_; an = math.acos(max(-1.0, min(1.0, (np.trace(R_) - 1) / 2))); ax_ = np.array([R_[2, 1] - R_[1, 2], R_[0, 2] - R_[2, 0], R_[1, 0] - R_[0, 1]]) / max(2 * math.sin(an), 1e-6)
        P("reach_at", w_ * np.array([-1.0, 1.0, 1.0])); P("reach_turn", ax_ * math.degrees(an))
    points += lamp_points(ob) + [(n, tuple(p), tuple(r)) for n, p, r in spec.get("extra_points", [])]
    for (role, _), o in ob.items():
        if role == "head":
            v = verts([o])
            for sg, nm in ((1, "head_left"), (-1, "head_right")): q = v[v[:, 0] * sg > 0]; c = K.to_game(q.mean(0)); P(nm, (c[0], c[1], -q[:, 1].min() + 0.05))
    P("size", (2 * hw, float(hi[2]), float(hi[1] - lo[1]))); P("box_min", (-float(hi[0]), float(max(lo[2], 0.12)), -float(hi[1]))); P("box_max", (-float(lo[0]), float(hi[2]), -float(lo[1])))
    up = W["up"]; P("wheel_up", game(up)); 
    if ("screen", "screen") in ob:
        v = np.array([lfu(p) for p in verts([ob[("screen", "screen")]])]); c = v.mean(0); P("screen_min", game((v[:, 0].max(), v[:, 1].min(), c[2]))); P("screen_max", game((v[:, 0].min(), v[:, 1].max(), c[2])))
    for nm in ("paint1", "paint2", "accent", "glow"): P(nm, spec[nm]) if nm in spec else None
    veh = dict(id=vid, name=spec["name"], credit=spec.get("credit", ""), points=points, wheels=wheels, meshes=meshes, bones=bones, images=[("dash50", dash50_png(spec)) if spec.get("cabin_look") == "2050" else ("dash", dash_png(spec)), ("display", display_png(spec))])
    out = Path(out); out.mkdir(parents=True, exist_ok=True); size = pack.write(out / f"{vid}.bytes", veh) if not spec.get("service") else 0      # a service vehicle is only ever seen from outside: no file for a player's own
    if spec.get("yard"): yard_file(out / f"{vid}_traffic.bytes", veh)
    if spec.get("traffic") or spec.get("service"): traffic_file(out / f"{vid}_traffic.bytes", dict(veh, wave=waving(dr, W)), whole=bool(spec.get("service")))
    info = {k: ({a: round(float(b), 3) for a, b in x.items()} if isinstance(x, dict) else [round(float(b), 3) for b in x]) for k, x in info.items()}
    rep = dict(id=vid, bytes=size, triangles={str(k): v for k, v in sorted(tris.items())}, size=[round(2 * hw, 2), round(float(hi[2]), 2), round(float(hi[1] - lo[1]), 2)], driver=info, seconds=round(time.time() - t0, 1))
    print("[vehicle]", json.dumps(rep, default=float)); return veh, rep


def build_traffic_only(vid, spec, parts, out, ao_samples):
    """A vehicle only the traffic uses (the keke, the okada with its rider): no cabin to look into, no instruments. `spec["grips"]` holds the ends of the handlebar (left, up, forward)."""
    t0 = time.time(); source = parts.pop("source", None); near = []; ob = {k: K.join(v, f"{k[0]}_{k[1]}") for k, v in parts.items() if v}; hidden = [o for (r, _), o in ob.items() if r in ("glass", "head", "brake")]; K.bake_ao([o for (r, _), o in ob.items() if r in ("body", "wheel")], hidden, ao_samples, spec.get("ao_distance", 0.4))
    meshes, wheels, points = [], [], []
    if source:
        for (r, _), o in ob.items():
            if r in ("body", "wheel"): skin.tidy(o); K.shade(o, 50)
    def add(node, role, o, pivot=(0, 0, 0), ratios=(1.0,)):
        for l, r in enumerate(ratios):
            c = o
            if r < 0.999: c = o.copy(); c.data = o.data.copy(); bpy.context.scene.collection.objects.link(c); K.decimate(c, r, inward=(0.03 if r > 0.2 else 0.10) if role == "body" and not source else 0.0, normals=not source)
            if source and r < 0.999 and role in ("body", "wheel"): K.shade(c, 50)
            if source and l == 0 and role in ("body", "wheel"): near.append((node, role, c, pivot)); continue                  # waits for its picture
            meshes.append(dict(node=node, role=role, lod=l, pivot=K.to_game(pivot), data=K.buffers(c, pivot)))
    for (role, key), o in ob.items():
        if role == "body": add("body", "body", o, ratios=spec["lods"])
        elif role in ("glass", "head", "brake", "sign"): add(role, role, o)      # "sign": painted words, which stay readable: no level of them is thinned out
    for i, w in enumerate(spec["wheels"]):
        o = ob[("wheel", w["node"])]; v = verts([o]); lo, hi = v.min(0), v.max(0); hub = (lo + hi) / 2; wheels.append(dict(left=hub[0] > 0, steer=w["steer"], drive=w["drive"], hub=K.to_game(hub), radius=float(hi[2] - lo[2]) / 2, width=float(hi[0] - lo[0]))); add(f"wheel_{i}", "wheel", o, tuple(hub), spec.get("wheel_lods", (1.0, 0.35, 0.12)))
    images = []
    if near:
        images.append(("skin", skin.bake([c for _, _, c, _ in near], source, spec["skin"].get("side", 1024))))
        for node, role, c, pivot in near: meshes.append(dict(node=node, role=role, lod=0, pivot=K.to_game(pivot), data=K.buffers(c, pivot, keep_uv=True), skin=True))
    wave, info = None, {}
    for dr in spec.get("riders", []):
        W = dict(a=(0, 0.5, -1), up=(0, 1, 0), c=np.zeros(3), grips={k: (np.array([s * g[0], g[1], g[2]]), g[3], np.array(dr.get("fingers", [0, -0.45, 0.9])), np.array(dr.get("palm", [0, -0.9, -0.45]))) for s, k in ((1, "l"), (-1, "r")) for g in [dr["grips"]]})
        bm, hm, _, info = D.build(dr["outfit"], dr["seed"], dr["skin"], dr["hip"], dr["recline_deg"], W, top=dr.get("top"), **dr.get("pose", {})); meshes += [dict(node="driver", role="driver", lod=0, data=bm), dict(node="driver_head", role="driver_head", lod=0, data=hm)]
        wave = waving(dr, W)
    body = verts([ob[("body", "body")]]); lo, hi = body.min(0), body.max(0); P = lambda n, p: points.append((n, tuple(float(x) for x in p), (0.0, 0.0)))
    P("size", (hi[0] - lo[0], spec.get("height", hi[2]), hi[1] - lo[1])); P("box_min", (-hi[0], 0.12, -hi[1])); P("box_max", (-lo[0], spec.get("height", hi[2]), -lo[1])); [P(n, spec[n]) for n in ("paint1", "paint2", "accent")]; points += lamp_points(ob)
    out = Path(out); out.mkdir(parents=True, exist_ok=True); size = traffic_file(out / f"{vid}_traffic.bytes", dict(id=vid, name=spec["name"], credit=spec.get("credit", ""), points=points, wheels=wheels, meshes=meshes, images=images, **(dict(wave=wave) if wave else {})), first=0)
    rep = dict(id=vid, traffic_bytes=size, size=[round(float(x), 2) for x in points[0][1]], riders=[{k: round(v["reach"], 3) for k, v in info.items() if k in ("l", "r")}], seconds=round(time.time() - t0, 1)); print("[vehicle]", json.dumps(rep)); return None, rep


def main(argv=None):
    ap = argparse.ArgumentParser(); ap.add_argument("--out", required=True); ap.add_argument("ids", nargs="*"); a = ap.parse_args(argv)
    ids = a.ids or sorted(p.stem for p in intake.SPECS.glob("*.json")); reps = []
    for i in ids: reps.append(build(i, a.out)[1])
    (Path(a.out) / "vehicles_report.json").write_text(json.dumps(reps, indent=1, default=float)); return 0


if __name__ == "__main__":
    sys.exit(main())
