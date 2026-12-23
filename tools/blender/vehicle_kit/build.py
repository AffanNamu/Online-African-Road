"""Builds vehicles into files the game loads:  python -m vehicle_kit.build --out Assets/ThirdParty/ARO/Resources/Vehicles [ids...]
Every id has a spec in specs/. A spec with a `source` is an outside model (intake.py); a spec with a `builder` is modelled by our own code (vehicle_kit/<module>.py)."""
from __future__ import annotations
import argparse, importlib, io, json, math, os, sys, time
from pathlib import Path
import bpy, numpy as np
from mathutils import Vector
from . import core as K, intake, pack, driver as D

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


def planar_uv(o, wide=(0.0, 1.0), high=(0.0, 1.0)):
    """Lays the picture flat on a panel (the instrument face): u to the driver's right, v up."""
    v = np.array([lfu(p) for p in verts([o])]); lo, hi = v.min(0), v.max(0); me = o.data; vi = np.zeros(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", vi)
    u = (hi[0] - v[vi, 0]) / max(hi[0] - lo[0], 1e-6); w = (v[vi, 1] - lo[1]) / max(hi[1] - lo[1], 1e-6); me.uv_layers.active.data.foreach_set("uv", np.column_stack([u, w]).astype(np.float32).ravel())


def build(vid, out, cache=CACHE, ao_samples=int(os.environ.get("ARO_AO_SAMPLES", "48"))):
    t0 = time.time(); spec = intake.read_spec(vid)
    if "builder" in spec: parts = importlib.import_module("vehicle_kit." + spec["builder"]).build(spec)
    else: parts = intake.load(spec, cache)
    meshes, points, report = [], [], {}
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
    solid = [o for (r, _), o in ob.items() if r in ("body", "wheel", "hub", "steering", "screen")]
    K.bake_ao(solid, hidden, ao_samples, spec.get("ao_distance", 0.6))
    lods = spec["lods"]; tris = {}
    def add(node, role, o, pivot=(0, 0, 0), axis=(0, 0, 1), levels=(0,), ratios=(1.0,)):
        for l, r in zip(levels, ratios):
            c = o
            if r < 0.999: c = o.copy(); c.data = o.data.copy(); bpy.context.scene.collection.objects.link(c); K.decimate(c, r)
            d = K.buffers(c, pivot, keep_uv=role == "screen"); meshes.append(dict(node=node, role=role, lod=l, pivot=K.to_game(pivot), axis=game(axis), data=d)); tris[l] = tris.get(l, 0) + len(d["idx"]) // 3
    for (role, key), o in ob.items():
        if role == "body": add("body", "body", o, levels=range(len(lods)), ratios=lods)
        elif role == "glass": add("glass", "glass", o, levels=(0, 1, 2), ratios=(1.0, 0.4, 0.12))
        elif role in ("head", "brake", "left", "right", "reverse"): add(role, role, o)
        elif role == "screen": planar_uv(o); add("screen", "screen", o)
        elif role == "steering": add("steering", "steering", o, pivot=(W["c"][0], -W["c"][2], W["c"][1]), axis=W["a"])
    wheels = []
    for w in spec["wheels"]:
        o = ob[("wheel", w["node"])]; v = verts([o]); lo, hi = v.min(0), v.max(0); hub = (lo + hi) / 2; rad = float((hi[2] - lo[2]) / 2); hub[2] = max(hub[2], rad)
        wheels.append(dict(left=hub[0] > 0, steer=w["steer"], drive=w["drive"], hub=K.to_game(hub), radius=rad, width=float(hi[0] - lo[0]))); nd = f"wheel_{len(wheels) - 1}"
        add(nd, "wheel", o, pivot=tuple(hub), levels=range(4), ratios=spec.get("wheel_lods", (1.0, 0.3, 0.1, 0.03)))
        if ("hub", w["node"]) in ob: add(f"hub_{len(wheels) - 1}", "hub", ob[("hub", w["node"])], pivot=tuple(hub))
    dr = spec["driver"]; bm, hm, bones, info = D.build(dr["outfit"], dr["seed"], dr["skin"], dr["hip"], dr["recline_deg"], W, **dr.get("pose", {}))
    for node, role, d in (("driver", "driver", bm), ("driver_head", "driver_head", hm)): meshes.append(dict(node=node, role=role, lod=0, data=d)); tris[0] += len(d["idx"]) // 3
    e = info["eye"]; steer_to_eye = W["c"]
    body = verts([ob[("body", "body")]]); lo, hi = body.min(0), body.max(0); hw = max(abs(lo[0]), hi[0])
    P = lambda name, p, pitch=0.0, yaw=0.0: points.append((name, tuple(float(x) for x in p), (pitch, yaw)))
    cam = spec.get("cameras", {}); eo = cam.get("eye_offset", [0, 0.0, 0.02]); P("cockpit", (e[0] + eo[0], e[1] + eo[1], e[2] + eo[2]), cam.get("eye_pitch", 5.0))
    cb = cam.get("cabin", [0.42, 0.10, 0.78]); cp = np.array([e[0] + cb[0], e[1] + cb[1], e[2] + cb[2]]); look = np.array([e[0], e[1] - cam.get("cabin_drop", 0.20), e[2] + 0.12]) - cp
    P("cabin", cp, -math.degrees(math.atan2(look[1], math.hypot(look[0], look[2]))), math.degrees(math.atan2(look[0], look[2])))
    P("bumper", (0, 0.55, -lo[1] + 0.05), 2.0); P("eye", e)
    for (role, _), o in ob.items():
        if role == "head":
            v = verts([o])
            for sg, nm in ((1, "head_left"), (-1, "head_right")): q = v[v[:, 0] * sg > 0]; c = K.to_game(q.mean(0)); P(nm, (c[0], c[1], -q[:, 1].min() + 0.05))
    P("size", (2 * hw, float(hi[2]), float(hi[1] - lo[1]))); P("box_min", (-float(hi[0]), float(max(lo[2], 0.12)), -float(hi[1]))); P("box_max", (-float(lo[0]), float(hi[2]), -float(lo[1])))
    up = W["up"]; P("wheel_up", game(up)); 
    if ("screen", "screen") in ob:
        v = np.array([lfu(p) for p in verts([ob[("screen", "screen")]])]); c = v.mean(0); P("screen_min", game((v[:, 0].max(), v[:, 1].min(), c[2]))); P("screen_max", game((v[:, 0].min(), v[:, 1].max(), c[2])))
    for nm in ("paint1", "paint2", "accent"): P(nm, spec[nm])
    veh = dict(id=vid, name=spec["name"], credit=spec.get("credit", ""), points=points, wheels=wheels, meshes=meshes, bones=bones, images=[("dash", dash_png(spec))])
    out = Path(out); out.mkdir(parents=True, exist_ok=True); size = pack.write(out / f"{vid}.bytes", veh)
    info = {k: ({a: round(float(b), 3) for a, b in x.items()} if isinstance(x, dict) else [round(float(b), 3) for b in x]) for k, x in info.items()}
    rep = dict(id=vid, bytes=size, triangles={str(k): v for k, v in sorted(tris.items())}, size=[round(2 * hw, 2), round(float(hi[2]), 2), round(float(hi[1] - lo[1]), 2)], driver=info, seconds=round(time.time() - t0, 1))
    print("[vehicle]", json.dumps(rep, default=float)); return veh, rep


def main(argv=None):
    ap = argparse.ArgumentParser(); ap.add_argument("--out", required=True); ap.add_argument("ids", nargs="*"); a = ap.parse_args(argv)
    ids = a.ids or sorted(p.stem for p in intake.SPECS.glob("*.json")); reps = []
    for i in ids: reps.append(build(i, a.out)[1])
    (Path(a.out) / "vehicles_report.json").write_text(json.dumps(reps, indent=1, default=float)); return 0


if __name__ == "__main__":
    sys.exit(main())
