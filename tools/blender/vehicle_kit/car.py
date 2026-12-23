"""Saloons and off-roaders modelled by our own code. The lower body is drawn along the car (width, height of the bonnet line, a rounded nose and tail), the cabin above it is a Hull, both are joined, hollowed and cut
open; everything on the skin is laid on by casting rays at it, so it always fits. `spec["car"]` holds the numbers: one module, very different cars."""
from __future__ import annotations
import math
import bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from . import core as K, shapes as S
from .shapes import box, soft, cyl, tube, lathe, prism, ring, round_poly, cut, place, text, smooth_path, Hull, grid_panel
from .truck import FONT, mirror


def lower(c, inset=0.0, m="paint"):
    """The lower body from stations along the car."""
    y0, y1, w = c["front"], c["rear"], c["width"]; top = np.array(c["bonnet"]); ef, er = c.get("nose", 0.34), c.get("tail", 0.26); st = np.unique(np.concatenate([y0 + ef * (1 - np.cos(np.linspace(0, math.pi / 2, 20))), np.linspace(y0 + ef, y1 - er, 64), y1 - er * (1 - np.cos(np.linspace(0, math.pi / 2, 16)))])); rows = []
    crease = c.get("crease", [0.62, 0.018]); axles, R, lip = c["axles"], c["radius"], c.get("lip", 0.014); rise, sculpt = c.get("rise", 0.022), c.get("sculpt", 1.0); ease = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(min(1.0, max(0.0, (v - a) / (b - a))))
    def press(y, z, zb, zt, s):
        """The lines pressed into the side: a fold below the windows that climbs towards the back, sharp underneath; a softer one above the sill between the wheels; the metal drawn out round the arches."""
        cz = min(crease[0] + rise * (y - axles[0]), zt - 0.045); t = z - cz; near = min(math.hypot(y - a, z - R - 0.01) - R - c.get("arch", 0.055) for a in axles); d = crease[1] * ease(0.0, 0.17, near) * (math.exp(-t / 0.11) if t >= 0 else math.exp(t / 0.028)); mid = ease(axles[0] + R + 0.02, axles[0] + R + 0.42, y) * (1 - ease(axles[1] - R - 0.38, axles[1] - R - 0.02, y))
        lz = c["sill"] + 0.19 + 0.035 * (y - axles[0]); u = z - lz; d += sculpt * mid * 0.017 * (math.exp(u / 0.16) if u < 0 else math.exp(-u / 0.035))
        if lz < z < cz: d -= sculpt * (0.35 + 0.65 * mid) * 0.013 * math.sin(math.pi * (z - lz) / (cz - lz))
        for a in axles:
            e = math.hypot(y - a, z - R - 0.01) - R - c.get("arch", 0.055); d += lip * math.exp(-(max(0.0, e) / 0.055) ** 2) * ease(c["sill"] - 0.02, c["sill"] + 0.12, z)
        return d * s
    for y in st:
        d0, d1 = (y - y0) / ef, (y1 - y) / er; s = min(1.0, math.sqrt(max(0.0, 1 - (1 - min(d0, 1)) ** 2.4)), math.sqrt(max(0.0, 1 - (1 - min(d1, 1)) ** 2.6))); front = d0 < 1
        ww = w * (1 - (c.get("nose_in", 0.20) if front else c.get("tail_in", 0.12)) * (1 - s)) * (1 - c.get("taper", 0.035) * max(0, (abs(y - 0.1) / 2.2) ** 3)) - inset; zt = float(np.interp(y, top[:, 0], top[:, 1])) - (c.get("nose_drop", 0.10) if front else c.get("tail_drop", 0.05)) * (1 - s) - inset; zb = c["sill"] + 0.05 * (1 - s) + inset
        rt, rb = c.get("shoulder", 0.10), 0.05; P = [(0.0, zb), (ww * 0.45, zb)] + [(ww - rb + rb * math.sin(a), zb + rb - rb * math.cos(a)) for a in np.linspace(0, math.pi / 2, 5)]
        n = 26; z0, z1 = zb + rb, zt - rt
        for k in range(1, n): t = k / n; z = z0 + (z1 - z0) * t; P.append((ww + c.get("belly", 0.018) * math.sin(math.pi * t) - 0.012 * t + press(y, z, zb, zt, s), z))
        P += [(ww - 0.012 - rt + rt * math.cos(a), zt - rt + rt * math.sin(a)) for a in np.linspace(0, math.pi / 2, 7)]; cr = c.get("crown", 0.035); iw = ww - 0.012 - rt; dome = c.get("dome", 0.010) * (1 - ease(axles[0] + 0.45, axles[0] + 0.75, y)) * s; P += [(iw * t, zt + cr * (1 - t * t) + dome * (1 if t < 0.55 else 0)) for t in (0.92, 0.8, 0.68, 0.60, 0.54, 0.4, 0.2)] + [(0.0, zt + cr + dome)]
        half = [(x, y, z) for x, z in P]; rows.append(half + [(-x, y, z) for x, _, z in half[-2:0:-1]])
    return S.slices(rows, m, "lower")


class Skin:
    def __init__(self, o): self.t = BVHTree.FromPolygons([v.co.copy() for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons])
    def hit(self, o, d): h = self.t.ray_cast(Vector(o), Vector(d)); return h[0]
    def fy(self, x, z): h = self.hit((x, -6, z), (0, 1, 0)); return h.y if h else None
    def by(self, x, z): h = self.hit((x, 6, z), (0, -1, 0)); return h.y if h else None
    def sx(self, y, z): h = self.hit((4, y, z), (-1, 0, 0)); return h.x if h else None
    def tz(self, x, y): h = self.hit((x, y, 5), (0, 0, -1)); return h.z if h else None

    def lay(self, o, side, off=0.0, sg=1, near=False):
        """Lays an object made near zero on the skin: `front` and `back` (depth in y, outwards is -y / +y), `side` (+x outwards, mirrored for sg = -1), `top` (z)."""
        vs = o.data.vertices; Q = [(self.fy(v.co.x, v.co.z) if side == "front" else self.by(v.co.x, v.co.z)) if side in ("front", "back") else None for v in vs]; ok = sorted(q for q in Q if q is not None)
        if ok and near: ref = ok[len(ok) // 4] if side == "front" else ok[-1 - len(ok) // 4]; Q = [ref if q is None else min(q, ref + 0.22) if side == "front" else max(q, ref - 0.22) for q in Q]  # a ray that slips past the edge of the body lands far away: pull it back
        for v, q in zip(vs, Q):
            c = v.co
            if side == "front": c.y = (q if q is not None else c.y) - off + c.y
            elif side == "back": c.y = (q if q is not None else c.y) + off + c.y
            elif side == "top": q = self.tz(c.x, c.y); c.z = (q if q is not None else 0) + off + c.z
            else: q = self.sx(c.y, c.z); c.x = (q if q is not None else 0) + off + c.x
        if sg < 0: place(o, scale=(-1, 1, 1))
        K.shade(o, 34); return o


def dense(outline, step=0.04):
    out = []
    for a, b in zip(outline, outline[1:] + outline[:1]):
        a, b = np.array(a), np.array(b); n = max(1, int(np.linalg.norm(b - a) / step)); out += [a + (b - a) * k / n for k in range(n)]
    return out


def build(spec):
    K.clear(); c = spec["car"]; h = c["cabin"]; H = Hull(h["z"], h["front"], h["back"], h["wide"], h.get("crown", 0.12), h.get("rf", 0.25), h.get("rb", 0.2)); b, glass, head, brake, ind, rev, screen = [], [], [], [], [], [], []; bold, xb = FONT / "Montserrat-Bold.ttf", FONT / "Montserrat-ExtraBold.ttf"
    axf, axr = spec["wheels"][0]["at"][0], spec["wheels"][2]["at"][0]; R, belt, floor, roof = c["radius"], c["belt"], c["floor"], h["z"][-1]; suv = c.get("style") == "suv"; W = c["width"]
    c["axles"] = (axf, axr); o = lower(c); up = H.solid(0.0, step=0.05); cut(o, up, "UNION"); skin = Skin(o); K.shade(o, 34)
    y0i, y1i = c["inside"]; iw = c.get("in_x", W - 0.09) + 0.005; low = box((-iw, y0i, floor), (iw, y1i, belt + c.get("low_top", 0.02)), c.get("lining2", "lining_dark"), 0.03); hi = H.solid(0.035, belt - 0.06, roof - 0.035, c.get("lining", "lining"), 0.05)
    oy = lambda P: [(p[0], p[1]) for p in P]; ws = lambda: round_poly(oy(h["screen"]), 0.07, 6); rw = lambda: round_poly(oy(h["rear_screen"]), 0.07, 6); sw = [(lambda q=q: round_poly(oy(q), 0.045, 5)) for q in h["windows"]]
    wins = [prism(ws(), "y", -4, 0.1, "seal"), prism(rw(), "y", c.get("rear_from", 0.6 if not suv else 1.6), 4, "seal")] + [prism(f(), "x", a, z, "seal") for f in sw for a, z in ((0.40, 1.3), (-1.3, -0.40))]
    g = H.solid(0.008, belt - 0.05, roof - 0.02, "glass", 0.05); cut(g, H.solid(0.012, belt - 0.08, roof - 0.005, "glass", 0.05)); j = K.join([S.copy(w) for w in wins], "w"); cut(g, j, "INTERSECT")
    import bmesh; bm = bmesh.new(); bm.from_mesh(g.data); tree = Skin(up_copy := H.solid(0.010, belt - 0.05, roof - 0.01, "glass", 0.05))
    def outward(f):
        p, n = f.calc_center_median(), f.normal; q = tree.t.find_nearest(p); return q[1] is not None and n.dot(q[1]) > 0.5
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not outward(f)], context="FACES"); bm.to_mesh(g.data); bm.free(); bpy.data.objects.remove(up_copy, do_unlink=True); K.shade(g, 70); glass.append(g)
    arches = [cyl((sg * (W - 0.36), y, R + 0.01), (sg * (W + 0.3), y, R + 0.01), R + c.get("arch", 0.055), "seal", 44) for sg in (1, -1) for y in (axf, axr)]
    def gap(P, side, sg=1, w=0.006): return skin.lay(ring(dense(round_poly(oy(P), 0.05, 4)), w, "y" if side in ("front", "back") else "x" if side == "side" else "z", -0.013, 0.05, "seal"), side, 0, sg)
    gaps = [lambda w, d=d, sg=sg: gap(d, "side", sg, w) for d in c["doors"] for sg in (1, -1)] + [lambda w: gap(c["bonnet_line"], "top", 1, w), lambda w: gap(c["boot_line"], "back", 1, w)]
    cut(o, [low, hi]); cut(o, wins); cut(o, arches)
    def proud():                                                                                       # a joint that was not cut but added stands out of the skin
        out = 0
        for v in o.data.vertices:
            q, n, _, _ = skin.t.find_nearest(v.co)
            if q is not None and (v.co - q).dot(n) > 0.006: out += 1
        return out
    for i, make in enumerate(gaps):
        before, was = o.data.copy(), proud()
        for t in range(5):
            cut(o, make(0.006 + 0.0004 * t))
            if proud() <= was: break
            bad = o.data; o.data = before.copy(); bpy.data.meshes.remove(bad)
        else: print("[car] joint", i, "left out: it could not be cut")
    if c.get("bed"):
        by0, by1, bz = c["bed"]; bw = W - 0.075; cut(o, box((-bw, by0, bz), (bw, by1, 3), "black", 0.02)); b.append(box((-bw + 0.002, by0, bz - 0.01), (bw - 0.002, by1, bz + 0.012), "black", 0.004)); b += [box((x - 0.022, by0 + 0.02, bz + 0.010), (x + 0.022, by1 - 0.02, bz + 0.024), "plastic", 0.005) for x in np.linspace(-bw + 0.10, bw - 0.10, 9)]
        for y in (axr,): b += [soft((sg * bw - (0.22 if sg > 0 else 0), y - R - 0.05, bz), (sg * bw + (0 if sg > 0 else 0.22), y + R + 0.05, bz + 0.20), "black", 0.04) for sg in (1, -1)]
        yb = by0 + 0.13; zb = h["z"][-1] + 0.02; b += [tube(smooth_path([(-bw + 0.05, yb + 0.05, bz), (-bw + 0.07, yb, belt + 0.18), (-0.62, yb - 0.02, zb - 0.06), (-0.50, yb - 0.02, zb), (0.50, yb - 0.02, zb), (0.62, yb - 0.02, zb - 0.06), (bw - 0.07, yb, belt + 0.18), (bw - 0.05, yb + 0.05, bz)], 6), 0.030, "chrome", 12)] + [tube([(sg * 0.63, yb, zb - 0.10), (sg * (bw - 0.03), by0 + 0.75, belt + 0.02)], 0.024, "chrome", 10) for sg in (1, -1)]
    S.fine(o, c.get("fine", 0.16)); K.shade(o, 34); b.append(o)          # small enough faces, so the baked shadows do not smear across a door
    # ---- wheel housings, so no arch looks into the cabin
    for y in (axf, axr):
        r, n = R + c.get("arch", 0.055) + 0.004, 30; v = [(x, y + r * math.cos(a), R + 0.01 + r * math.sin(a)) for a in np.linspace(math.radians(-8), math.radians(188), n + 1) for x in (W - 0.37, min(W - 0.015, (skin.sx(y + (r + 0.02) * math.cos(a), max(R + 0.01 + (r + 0.02) * math.sin(a), c["sill"] + 0.09)) or W) - 0.014))]; f = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n)] + [tuple(2 * i for i in range(n, -1, -1))]
        for m in (lambda q: q, mirror): h_ = S.obj("housing", v, f + [q[::-1] for q in f], "black", 60); b.append(m(h_))
    # ---- a darker lower edge front and rear, and the groove where the bumper starts
    if c.get("valance"):
        z0, z1, x_ = c["valance"]; w_ = W * 0.875; b.append(skin.lay(grid_panel(-w_, w_, z1 + 0.012, z1 + 0.235, 0.026, "paint", nx=40, nz=6), "back", 0.0, near=True)); b.append(skin.lay(grid_panel(-w_, w_, z1 + 0.236, z1 + 0.246, 0.010, "seal", nx=40, nz=1), "back", 0.0, near=True)); b.append(skin.lay(grid_panel(-x_, x_, z0, z1, 0.010, "black", nx=22, nz=3), "back", 0.0, near=True)); [b.append(skin.lay(grid_panel(sg * 0.60 - 0.09, sg * 0.60 + 0.09, z1 + 0.05, z1 + 0.085, 0.034, "lamp_red", nx=6, nz=1), "back", 0.0, near=True)) for sg in (1, -1)]
    # ---- floor pan
    b.append(box((-W + 0.06, c["front"] + 0.35, c["sill"] + 0.01), (W - 0.06, axf - R - 0.08, c["sill"] + 0.06), "frame", 0)); b.append(box((-W + 0.38, axf - R - 0.1, c["sill"]), (W - 0.38, axr + R + 0.1, floor), "frame", 0.01)); [b.append(cyl((-0.7, y, R * 0.9), (0.7, y, R * 0.9), 0.045, "frame", 12)) for y in (axf, axr)]; b.append(cyl((0.45, c["rear"] - 0.4, c["sill"] + 0.03), (0.45, c["rear"] + 0.02, c["sill"] + 0.03), 0.030, "chrome", 16))
    # ---- window rubbers, trim
    b.append(skin.lay(ring(dense(ws()), 0.020, "y", 0, 0.02, "seal"), "front", 0.003)); b.append(skin.lay(ring(dense(rw()), 0.018, "y", -0.02, 0.0, "seal"), "back", 0.004))
    for f in sw: [b.append(skin.lay(ring(dense(f()), 0.013, "x", -0.016, 0.004, "seal"), "side", 0, sg)) for sg in (1, -1)]
    for q0, q1 in zip(h["windows"], h["windows"][1:]):                                              # the posts between the side windows, blacked out
        a0, a1 = max(p[0] for p in q0), min(p[0] for p in q1); z0, z1 = max(min(p[1] for p in q0), min(p[1] for p in q1)), min(max(p[1] for p in q0 if p[0] > a0 - 0.02), max(p[1] for p in q1 if p[0] < a1 + 0.02))
        if a1 - a0 < 0.16 and z1 - z0 > 0.12 and c.get("posts", "gloss_black"): b += [skin.lay(grid_panel(a0 + 0.004, a1 - 0.004, z0 + 0.004, z1 - 0.004, 0.003, c.get("posts", "gloss_black"), nx=3, nz=12, axis="x"), "side", 0.001, sg) for sg in (1, -1)]
    if c.get("belt_trim"): [b.append(skin.lay(grid_panel(c["belt_trim"][0], c["belt_trim"][1], belt + 0.012, belt + 0.026, 0.006, c["belt_trim"][2], nx=24, nz=1, axis="x"), "side", 0.001, sg)) for sg in (1, -1)]
    # ---- face
    f = c["face"]; gx, gz0, gz1 = f["grille"]; gp = round_poly([(-gx * f.get("grille_in", 0.9), gz0), (gx * f.get("grille_in", 0.9), gz0), (gx, gz1), (-gx, gz1)], 0.035, 5); b.append(skin.lay(grid_panel(-gx * 0.93, gx * 0.93, gz0 + 0.008, gz1 - 0.008, 0.01, "black", nx=16, nz=6), "front", 0.002)); b.append(skin.lay(ring(dense(gp), 0.014, "y", -0.016, 0.01, f.get("frame", "chrome")), "front", 0.0))
    if f.get("bars") == "vertical": [b.append(tube([(x, skin.fy(x, z) - 0.010, z) for z in np.linspace(gz0 + 0.015, gz1 - 0.015, 6)], 0.010, f.get("bar", "chrome"), 8, up=(1, 0, 0))) for x in np.linspace(-gx * 0.80, gx * 0.80, 7)]
    else: [b.append(tube([(x, skin.fy(x, z) - 0.008, z) for x in np.linspace(-gx * 0.88, gx * 0.88, 13)], 0.007, f.get("bar", "chrome"), 8)) for z in np.linspace(gz0 + 0.025, gz1 - 0.025, f.get("n", 4))]
    b.append(lathe([(0, 0.0), (0.005, 0.030), (0.0, 0.048), (-0.012, 0.050)], "chrome", 28, "y", closed=False)); place(b[-1], (0, skin.fy(0, (gz0 + gz1) / 2) - 0.022, (gz0 + gz1) / 2), (0, 0, 180)); b.append(text(c.get("letter", "A"), "gloss_black", 0.055, (0, skin.fy(0, (gz0 + gz1) / 2) - 0.0285, (gz0 + gz1) / 2), (90, 0, 0), 0.003, xb))
    for sg in (1, -1):
        L = [(sg * x, z) for x, z in f["lamp"]]; lp = round_poly(L, f.get("lamp_r", 0.04), 5); xs, zs = [p[0] for p in L], [p[1] for p in L]; cx, cz = sum(xs) / len(xs), sum(zs) / len(zs)
        pod = grid_panel(min(xs) - 0.01, max(xs) + 0.01, min(zs) - 0.01, max(zs) + 0.01, 0.02, f.get("pod", "gloss_black"), nx=26, nz=14); cut(pod, prism(lp, "y", -1, 1, "gloss_black"), "INTERSECT"); b.append(skin.lay(pod, "front", 0.004)); fr = ring(dense(lp), 0.010, "y", -0.008, 0.02, f.get("lamp_frame", "chrome")); b.append(skin.lay(fr, "front", 0.0))
        for dx, r in f["bulbs"]:
            x = sg * dx; q = skin.fy(x, cz); b.append(place(lathe([(-0.004, r * 0.55), (-0.010, r * 0.80), (-0.013, r), (-0.018, r), (-0.018, r + 0.007), (0.0, r + 0.008)], "reflector", 28, "y"), (x, q, cz))); head.append(cyl((x, q - 0.013, cz), (x, q, cz), r * 0.62, "lamp_white", 20, 0.004))
        if f.get("strip"): head.append(skin.lay(grid_panel(sg * f["strip"][0] if sg > 0 else -f["strip"][1], sg * f["strip"][1] if sg > 0 else -f["strip"][0], f["strip"][2], f["strip"][2] + 0.014, -0.006, "lamp_white", nx=10, nz=1), "front", 0.003))
        if f.get("lamp_blinker", True): p1, p2 = f["lamp"][1:3]; f["blinker"] = [(p1[0] + p2[0]) / 2 - 0.036, (p1[1] + p2[1]) / 2, 0.016]      # the indicator sits in the outer end of the lamp
        fp = f.get("pocket")                                                                          # a dark recess in the corner of the bumper, the fog lamp in it
        if fp:
            q = round_poly([(sg * x, z) for x, z in fp], 0.02, 4); x_, z_ = [v[0] for v in fp], [v[1] for v in fp]; pan = grid_panel(min(sg * min(x_), sg * max(x_)) - 0.01, max(sg * min(x_), sg * max(x_)) + 0.01, min(z_) - 0.01, max(z_) + 0.01, 0.02, "black", nx=16, nz=10); cut(pan, prism(q, "y", -1, 1, "black"), "INTERSECT"); b.append(skin.lay(pan, "front", 0.002)); b.append(skin.lay(ring(dense(q), 0.007, "y", -0.007, 0.012, f.get("pocket_trim", "gloss_black")), "front", 0.0))
        ix, iz, iw = f["blinker"]; b.append(skin.lay(soft((sg * ix - iw, -0.010, iz - 0.022), (sg * ix + iw, 0.02, iz + 0.022), "lamp_amber", 0.01), "front", 0.0))
        fx, fz, fr_ = f["fog"]; q = skin.fy(sg * fx, fz) or c["front"]; b.append(place(lathe([(-0.004, fr_ * 0.4), (-0.010, fr_), (-0.014, fr_), (-0.014, fr_ + 0.012), (0.004, fr_ + 0.014)], "reflector", 24, "y"), (sg * fx, q, fz))); b.append(cyl((sg * fx, q - 0.012, fz), (sg * fx, q, fz), fr_ * 0.6, "lamp_white", 16, 0.003))
    ax, az0, az1 = f["intake"]; b.append(skin.lay(grid_panel(-ax, ax, az0, az1, -0.006, "black", nx=18, nz=3), "front", 0.001)); [b.append(tube([(x, (skin.fy(x, z) or 0) - 0.010, z) for x in np.linspace(-ax * 0.95, ax * 0.95, 11)], 0.005, "plastic_grey", 6)) for z in np.linspace(az0 + 0.02, az1 - 0.02, 3)]
    if f.get("seam"):                                                                                # where the bumper meets the wings and the bonnet
        zs, C = f["seam"], Vector((0.0, c["front"] + 0.95, f["seam"]))
        for sg in (1, -1):
            line = []
            for a in np.linspace(0.12, 1.75, 60):
                d = Vector((sg * math.sin(a), -math.cos(a), 0)); q = skin.hit(C + d * 4, -d)
                if q and abs(q.x) > gx + 0.02 and q.y < axf - R - c.get("arch", 0.055) - 0.004: line.append((q.x + d.x * 0.0005, q.y + d.y * 0.0005, zs))
            if len(line) > 4: b.append(tube(line, 0.0042, "seal", 6))
    pz = c.get("plate_z", [0.44, 0.60]); q = min(skin.fy(-0.24, pz[0]), skin.fy(0, pz[0])) - 0.012; b.append(box((-0.24, q - 0.008, pz[0] - 0.052), (0.24, q, pz[0] + 0.052), "white", 0.003)); b.append(text(c.get("plate", "ARO-777 AB"), "red" if c.get("red_plate") else "paint2" if False else "green", 0.066, (0, q - 0.0095, pz[0]), (90, 0, 0), 0.002, bold))
    q = max(skin.by(0, pz[1]), skin.by(-0.24, pz[1])) + 0.004; b.append(box((-0.24, q, pz[1] - 0.052), (0.24, q + 0.008, pz[1] + 0.052), "white", 0.003)); b.append(text(c.get("plate", "ARO-777 AB"), "green", 0.066, (0, q + 0.0095, pz[1]), (90, 0, 180), 0.002, bold))
    # ---- tail
    t = c["tail_lamps"]
    for sg in (1, -1):
        for (x0, x1, z0, z1), mm, lst in zip(t, ("lamp_red", "lamp_amber", "lamp_white"), (brake, ind, rev)):
            a, d = sorted((sg * x0, sg * x1)); lst.append(skin.lay(grid_panel(a, d, z0, z1, 0.012, mm, nx=10, nz=6), "back", 0.001, near=True))
        x0, x1, z0, z1 = min(q[0] for q in t), max(q[1] for q in t), min(q[2] for q in t), max(q[3] for q in t); a, d = sorted((sg * x0, sg * x1)); b.append(skin.lay(ring(dense(round_poly([(a - 0.006, z0 - 0.006), (d + 0.006, z0 - 0.006), (d + 0.006, z1 + 0.006), (a - 0.006, z1 + 0.006)], 0.015, 3)), 0.008, "y", -0.004, 0.012, "gloss_black"), "back", 0.0, near=True))
    b.append(skin.lay(text(c["badge"], "chrome", 0.052, (-0.48 if not suv else 0.45, 0, c.get("badge_z", 0.84)), (90, 0, 180), 0.004, bold), "back", 0.004)); 
    if c.get("bumper"):
        for side, y0, y1 in (("front", c["front"] - 0.04, c["front"] + 0.42), ("back", c["rear"] - 0.36, c["rear"] + 0.05)):
            z0, z1 = c["bumper"][:2]; yy = [y0, y1] if side == "front" else [y0, y1]; B = Hull([z0, z0 + 0.02, z1 - 0.02, z1], [y0 + 0.02, y0, y0, y0 + 0.02] if side == "front" else [y0] * 4, [y1] * 4 if side == "front" else [y1 - 0.02, y1, y1, y1 - 0.02], [W + 0.005, W + 0.015, W + 0.015, W + 0.005], 0.05, 0.16 if side == "front" else 0.03, 0.03 if side == "front" else 0.14); q = B.solid(0.0, m=c["bumper"][2]); K.shade(q, 40); cut(q, [cyl((sg * (W - 0.36), y, R + 0.01), (sg * (W + 0.3), y, R + 0.01), R + c.get("arch", 0.055), "seal", 44) for sg in (1, -1) for y in (axf, axr)]); K.shade(q, 40); b.append(q)
    # ---- sides: handles, mirrors, flares, sills, wipers, aerial
    for sg in (1, -1):
        m = (lambda q: q) if sg > 0 else mirror
        for y, z in c["handles"]: b.append(skin.lay(soft((-0.006, y - 0.085, z - 0.014), (0.022, y + 0.085, z + 0.014), c.get("handle", "paint"), 0.008), "side", 0.0, sg)); b.append(skin.lay(grid_panel(y - 0.06, y + 0.06, z - 0.022, z + 0.022, 0.002, "seal", nx=4, nz=2, axis="x"), "side", 0.0, sg))
        my, mz = c["mirror"]; mx = skin.sx(my, mz) or W - 0.1; b.append(m(soft((mx + 0.045, my - 0.085, mz - 0.02), (mx + 0.235, my + 0.035, mz + 0.125), c.get("mirror_col", "paint"), 0.05, levels=2, shape=None if c.get("style") == "suv" else (lambda p: (p[0] * (1 - 0.20 * max(0, -p[1])), p[1], p[2] * (0.90 - 0.16 * p[0] - 0.30 * max(0, -p[1]))))))); b.append(m(box((mx + 0.09, my - 0.088, mz + 0.030), (mx + 0.20, my - 0.074, mz + 0.040), "lamp_amber", 0.003))); b.append(m(box((mx + 0.065, my + 0.036, mz - 0.002), (mx + 0.215, my + 0.042, mz + 0.108), "mirror", 0.003))); b.append(m(tube([(mx - 0.03, my, mz + 0.01), (mx + 0.09, my - 0.01, mz + 0.03)], 0.022, "black", 10)))
        for y in (axf, axr):
            r = R + c.get("arch", 0.055)
            if c.get("flares"):
                v, fc = [], []; n = 26
                for i in range(n + 1): a = math.radians(-14 + 208 * i / n); yy, zz = y + r * math.cos(a), R + 0.01 + r * math.sin(a); x = skin.sx(y + (r + 0.05) * math.cos(a), max(R + 0.01 + (r + 0.05) * math.sin(a), c["sill"] + 0.08)) or W; o2 = (math.cos(a), math.sin(a)); v += [(x - 0.05, yy, zz), (x + 0.035, yy, zz), (x + 0.040, yy + o2[0] * 0.02, zz + o2[1] * 0.02), (x + 0.016, yy + o2[0] * 0.075, zz + o2[1] * 0.075), (x - 0.02, yy + o2[0] * 0.085, zz + o2[1] * 0.085)]
                for i in range(n): fc += [(5 * i + k, 5 * i + k + 1, 5 * i + 6 + k, 5 * i + 5 + k) for k in range(4)]
                b.append(m(S.obj("flare", v, fc, c["flares"], 50)))
        if c.get("steps"): b.append(m(soft((W - 0.05, axf + R + 0.12, c["sill"] + 0.02), (W + 0.12, axr - R - 0.12, c["sill"] + 0.07), "black", 0.02))); b.append(m(box((W + 0.0, axf + R + 0.18, c["sill"] + 0.068), (W + 0.10, axr - R - 0.18, c["sill"] + 0.076), "aluminium", 0.003)))
        else: b.append(skin.lay(grid_panel(axf + R + 0.10, axr - R - 0.10, c["sill"] + 0.055, c["sill"] + 0.085, 0.008, "black", nx=20, nz=1, axis="x"), "side", 0.0, sg))
    sz = h["screen"][0][1]
    for x0, x1 in ((-0.60, 0.02), (0.06, 0.62)):
        P = []
        for t_ in np.linspace(0, 1, 7): x = x0 + (x1 - x0) * t_; z = sz + 0.015 + 0.06 * t_; P.append((x, skin.fy(x, z) - 0.018, z + 0.012))
        b.append(tube(P[:5], 0.0065, "black", 6)); b.append(tube([(p[0], p[1] + 0.006, p[2] - 0.006) for p in P], 0.0055, "rubber", 6))
    if c.get("rails"): [b.append(tube(smooth_path([(sg * c["rails"][0], c["rails"][1], skin.tz(c["rails"][0], c["rails"][1])), (sg * c["rails"][0], c["rails"][1] + 0.12, skin.tz(c["rails"][0], c["rails"][1] + 0.12) + 0.06), (sg * c["rails"][0], c["rails"][2] - 0.12, skin.tz(c["rails"][0], c["rails"][2] - 0.12) + 0.06), (sg * c["rails"][0], c["rails"][2], skin.tz(c["rails"][0], c["rails"][2]))], 7), 0.015, "aluminium", 8)) for sg in (1, -1)]
    if c.get("spare"):
        y, z = c["rear"] + 0.13, c["spare"]; q = S.car_wheel(R * 0.95, 0.23, R * 0.58, 1, 6, "alloy"); [place(p, rot=(0, 0, 90)) for p in q]; [place(p, (0.10, y, z)) for p in q]; b += q
    if c.get("spoiler"):
        y, z, w_ = c["spoiler"]; b.append(tube(smooth_path([(-w_, y, (skin.tz(w_, y) or z) + 0.02), (-w_ * 0.6, y + 0.05, z + 0.06), (0, y + 0.06, z + 0.065), (w_ * 0.6, y + 0.05, z + 0.06), (w_, y, (skin.tz(w_, y) or z) + 0.02)], 8), 0.075, "gloss_black", 12, flat=0.16, up=(0, 0, 1))); [b.append(box((sg * w_ * 0.5 - 0.012, y - 0.02, z - 0.05), (sg * w_ * 0.5 + 0.012, y + 0.07, z + 0.06), "gloss_black", 0.004)) for sg in (1, -1)]
    if c.get("snorkel"): b.append(tube(smooth_path([(-W - 0.03, -1.05, belt - 0.12), (-W - 0.035, -0.98, belt + 0.06), (-0.90, -0.80, belt + 0.35), (-0.84, -0.62, roof - 0.12), (-0.82, -0.58, roof + 0.04)], 7), 0.034, "black", 12)); b.append(soft((-0.87, -0.68, roof + 0.0), (-0.76, -0.52, roof + 0.13), "black", 0.03))
    if c.get("bar"):
        y = c["front"] - 0.13; b.append(tube(smooth_path([(-0.52, y + 0.10, 0.42), (-0.50, y, 0.56), (-0.42, y - 0.01, 0.90), (0.42, y - 0.01, 0.90), (0.50, y, 0.56), (0.52, y + 0.10, 0.42)], 8), 0.030, "black", 12)); b.append(tube([(-0.50, y - 0.005, 0.64), (0.50, y - 0.005, 0.64)], 0.022, "black", 10)); [b.append(place(lathe([(0.0, 0.0), (0.05, 0.06), (0.08, 0.085), (0.085, 0.085), (0.088, 0.075), (0.088, 0.0)], "black", 24, "y"), (x, y + 0.02, 0.985), (0, 0, 180))) for x in (-0.25, 0.25)]; [b.append(cyl((x, y - 0.074, 0.985), (x, y - 0.068, 0.985), 0.072, "reflector", 24)) for x in (-0.25, 0.25)]
    # ---- inside
    IN(c, b, screen, skin, H); rim, rest_, col = S.steering(tuple(c["wheel_at"]), c.get("tilt", 24), c.get("wheel_r", 0.185), "dash", c.get("spoke", "plastic_grey"), c.get("wheel_inlay"), 0.0155, spokes=((-1, 0.05), (1, 0.05), (0, -1)), pad=0.064); b += col
    parts = {("body", "body"): S.painted(b), ("glass", "glass"): S.painted(glass), ("head", "head"): S.painted(head), ("brake", "brake"): S.painted(brake), ("reverse", "reverse"): S.painted(rev), ("indicators", "indicators"): S.painted(ind), ("screen", "screen"): S.painted(screen)}
    rim.name = "rim"; parts[("steering", "steering")] = S.painted([rim] + rest_)
    for w in spec["wheels"]:
        y, sg = w["at"]; q = S.car_wheel(R, c.get("tyre", 0.215), R * c.get("rim", 0.66), 1, c.get("spokes", 5), c.get("rim_look", "alloy"), c.get("twin", True))
        for p in q: place(p, scale=(-1, 1, 1)) if sg < 0 else None; place(p, (sg * c["track"], y, R))
        parts[("wheel", w["node"])] = S.painted(q)
    return parts


def IN(c, b, screen, skin, H):
    """The cabin: carpet, dash with screen and vents, console, doors, seats, mirror, visors. `c` picks the materials."""
    W, fl, belt = c["width"], c["floor"], c["belt"]; y0, y1 = c["inside"]; dx = c["wheel_at"][0]; D, D2, A, T = c.get("dash", "dash"), c.get("dash2", "dash"), "accent", c.get("trim", "gloss_black"); ST, SM = c.get("seat", "seat"), c.get("seat_mid", "accent"); x1 = c.get("in_x", W - 0.09); dy, dz = c["dash_at"]
    b.append(box((-x1, y0, fl), (x1, y1, fl + 0.012), "carpet", 0)); b.append(soft((-0.13, y0 + 0.3, fl), (0.13, y1 - 0.5, fl + 0.20), "carpet", 0.04))
    prof = round_poly([(y0 - 0.02, dz - 0.02), (dy - 0.26, dz + 0.012), (dy - 0.10, dz + 0.005), (dy - 0.03, dz - 0.05), (dy - 0.035, dz - 0.17), (dy - 0.10, dz - 0.27), (dy - 0.20, dz - 0.42), (y0 - 0.02, dz - 0.42)], [0.01, 0.08, 0.05, 0.03, 0.03, 0.04, 0.03, 0.01], 4); n = 26; rows = []
    for i in range(n + 1): x = -x1 + 2 * x1 * i / n; k = 0.07 * max(0, (abs(x) - 0.42) / 0.4) ** 2 - 0.02 * math.exp(-(x / 0.2) ** 2) * 0; rows.append([(x, y + (k if y > y0 + 0.1 else 0), z) for y, z in prof])
    d = S.slices(rows, D, "dash"); hood, scr = S.binnacle(dx, dy + 0.020, dz + 0.005, D, 0.24); cut(d, prism(round_poly([(dx - 0.225, dz - 0.085), (dx + 0.225, dz - 0.085), (dx + 0.205, dz + 0.095), (dx - 0.205, dz + 0.095)], 0.045), "y", dy - 0.06, dy + 0.2, "gloss_black")); K.shade(d, 40); b += [d, hood]; screen.append(scr)
    k_ = lambda x: 0.07 * max(0, (abs(x) - 0.42) / 0.4) ** 2
    b.append(tube([(x, dy - 0.030 + k_(x), dz - 0.125) for x in np.linspace(-x1 + 0.01, dx - 0.25, 20)], 0.024, T, 8, flat=0.2, up=(0, 1, 0))); b.append(soft((-x1 + 0.03, dy - 0.16, dz - 0.33), (-0.20, dy - 0.055, dz - 0.17), D2, 0.03)); b.append(tube([(x, dy - 0.022 + k_(x), dz - 0.095) for x in np.linspace(-x1 + 0.01, dx - 0.25, 20)], 0.003, "chrome", 5))
    # the middle: screen, vents, climate, console
    b.append(soft((-0.155, dy - 0.10, dz - 0.36), (0.145, dy - 0.012, dz - 0.05), D2, 0.03)); b.append(box((-0.135, dy - 0.035, dz - 0.030), (0.125, dy - 0.012, dz + 0.120), "gloss_black", 0.008, rot=(-6, 0, 0))); b.append(box((-0.122, dy - 0.0125, dz - 0.015), (0.112, dy - 0.0095, dz + 0.105), "screen", 0, rot=(-6, 0, 0)))
    onscreen = lambda x0, z0, x1, z1, mm, up=0.0: place(box((x0, 0, z0), (x1, 0.0010 + up, z1), mm, 0), (-0.005, dy - 0.0095, dz + 0.045), (-6, 0, 0))      # a street map with the way ahead, the time bar under it
    b += [onscreen(-0.112, -0.056, 0.112, 0.056, "map_ground")] + [onscreen(*q, "map_street", 0.0003) for q in ((-0.112, 0.020, 0.112, 0.027), (-0.112, -0.022, 0.112, -0.016), (-0.070, -0.036, -0.064, 0.056), (0.012, -0.036, 0.020, 0.056), (0.074, -0.036, 0.080, 0.056))] + [onscreen(*q, "map_way", 0.0006) for q in ((0.0125, -0.036, 0.0195, 0.0235), (0.0125, 0.0205, 0.0770, 0.0265), (0.0745, 0.0205, 0.0795, 0.056))] + [onscreen(-0.112, -0.056, 0.112, -0.037, "gloss_black", 0.0008), onscreen(-0.104, -0.050, -0.070, -0.043, "lamp_white", 0.0011), onscreen(0.060, -0.050, 0.104, -0.043, "plastic_grey", 0.0011), onscreen(0.011, -0.012, 0.021, -0.002, "lamp_white", 0.0011)]
    for vx in (-0.075, 0.065): b.append(box((vx - 0.055, dy - 0.03, dz - 0.105), (vx + 0.055, dy - 0.008, dz - 0.055), "seal", 0.004)); [b.append(box((vx - 0.050, dy - 0.016, dz - 0.098 + i * 0.012), (vx + 0.050, dy - 0.004, dz - 0.095 + i * 0.012), "plastic_grey", 0.001, rot=(16, 0, 0))) for i in range(4)]; b.append(tube(round_poly3(vx, dy - 0.006, dz - 0.080, 0.057, 0.027), 0.003, "chrome", 6, True, up=(0, 1, 0)))
    for i in range(3): x = -0.085 + i * 0.08; b.append(cyl((x, dy - 0.03, dz - 0.165), (x, dy + 0.012, dz - 0.165), 0.024, "black", 22, 0.004)); b.append(cyl((x, dy + 0.004, dz - 0.165), (x, dy + 0.015, dz - 0.165), 0.0195, "chrome", 22, 0.003))
    for i in range(6): b.append(box((-0.125 + i * 0.041, dy - 0.03, dz - 0.225), (-0.090 + i * 0.041, dy - 0.006, dz - 0.205), "black", 0.003))
    for vx in (x1 - 0.085, -x1 + 0.085): q = dy - 0.035 + k_(vx); b.append(cyl((vx, q - 0.02, dz - 0.075), (vx, q + 0.012, dz - 0.075), 0.042, "black", 24, 0.003)); b.append(place(lathe([(0, 0.042), (0.006, 0.041), (0.006, 0.035), (0, 0.034)], "chrome", 26, "y"), (vx, q + 0.010, dz - 0.075))); [b.append(box((vx - 0.033, q + 0.004, dz - 0.075 + e - 0.0012), (vx + 0.033, q + 0.014, dz - 0.075 + e + 0.0012), "plastic_grey", 0)) for e in (-0.018, -0.006, 0.006, 0.018)]
    cy0, cy1 = dy - 0.06, dy + 0.98; top = fl + c.get("console", 0.30); b.append(soft((-0.115, cy0, fl), (0.105, cy1 - 0.42, top), D, 0.03)); b.append(soft((-0.10, cy1 - 0.44, fl + 0.05), (0.09, cy1, top + 0.10), ST, 0.035)); b.append(box((-0.092, cy0 + 0.10, top - 0.004), (0.082, cy1 - 0.46, top + 0.005), T, 0.004))
    b.append(tube(smooth_path([(-0.005, cy0 + 0.24, top), (-0.005, cy0 + 0.23, top + 0.07), (-0.005, cy0 + 0.255, top + 0.13)], 5), 0.010, "chrome", 8)); b.append(soft((-0.032, cy0 + 0.225, top + 0.115), (0.022, cy0 + 0.30, top + 0.165), "dash", 0.02, levels=2)); [b.append(place(lathe([(0.0, 0.040), (0.008, 0.040), (0.008, 0.034), (-0.03, 0.032), (-0.03, 0.0), (0.0, 0.0)], "chrome", 24, "z", closed=False), (x, cy0 + 0.42, top + 0.002))) for x in (-0.048, 0.038)]
    for sg in (1, -1):
        m = (lambda q: q) if sg > 0 else mirror
        for (a, e), arm in zip(c["cards"], (0.55, 0.45)):
            b.append(m(soft((x1 - 0.045, a, fl + 0.05), (x1 + 0.006, e, belt - 0.005), D, 0.03))); b.append(m(soft((x1 - 0.062, a + 0.06, belt - 0.24), (x1 - 0.03, e - 0.05, belt - 0.07), A, 0.03))); b.append(m(soft((x1 - 0.115, a + 0.22, belt - 0.275), (x1 - 0.03, e - 0.06, belt - 0.215), ST, 0.025))); b.append(m(tube([(x1 - 0.056, a + 0.05, belt - 0.05), (x1 - 0.058, (a + e) / 2, belt - 0.045), (x1 - 0.054, e - 0.05, belt - 0.05)], 0.012, T, 8, flat=0.3, up=(1, 0, 0))))
            b.append(m(tube(smooth_path([(x1 - 0.06, a + 0.13, belt - 0.135), (x1 - 0.085, a + 0.16, belt - 0.13), (x1 - 0.085, a + 0.24, belt - 0.13), (x1 - 0.06, a + 0.27, belt - 0.135)], 5), 0.007, "chrome", 8))); [b.append(m(box((x1 - 0.105, a + 0.28 + i * 0.04, belt - 0.217), (x1 - 0.075, a + 0.305 + i * 0.04, belt - 0.208), "plastic_grey", 0.002))) for i in range(3)]; b.append(m(place(lathe([(0, 0.0), (0.005, 0.055), (0, 0.068), (-0.01, 0.068)], "plastic_grey", 24, closed=False), (x1 - 0.043, a + 0.18, fl + 0.17), (0, 180, 0))))
    s = c["seats"]
    for x in (dx, -dx): b += S.seat((x, s["front"][0], s["front"][1]), s.get("w", 0.50), s.get("back", 0.60), s.get("recline", 17), ST, SM, c.get("stitch"), base=s["front"][1] - fl - 0.02, depth=0.50)
    ry, rz = s["rear"]; hw = x1 - 0.06; b.append(soft((-hw, ry - 0.50, rz - 0.15), (hw, ry + 0.02, rz), ST, 0.05, (3, 0, 0))); q = [soft((-hw, -0.07, 0), (hw, 0.07, s.get("rback", 0.56)), ST, 0.05)] + [soft((x - 0.21, -0.088, 0.05), (x + 0.21, 0.0, 0.48), SM, 0.03) for x in (-hw * 0.53, hw * 0.53)] + [soft((x - 0.11, -0.05, s.get("rback", 0.56) + 0.0), (x + 0.11, 0.05, s.get("rback", 0.56) + 0.13), ST, 0.04) for x in (-hw * 0.53, hw * 0.53)]
    for p in q: place(p, rot=(-s.get("rrecline", 20), 0, 0)); place(p, (0, ry, rz - 0.03)); b.append(p)
    [b.append(soft((x - 0.22, ry - 0.47, rz - 0.02), (x + 0.22, ry - 0.06, rz + 0.012), SM, 0.03, (3, 0, 0))) for x in (-hw * 0.53, hw * 0.53)]
    if s.get("third"):
        ty, tz = s["third"]; b += [soft((-hw, ty - 0.46, tz - 0.14), (hw, ty + 0.02, tz), ST, 0.05, (3, 0, 0)), place(soft((-hw, -0.06, 0), (hw, 0.06, 0.50), ST, 0.05), (0, ty, tz - 0.03), (-14, 0, 0))]
    if c["style"] in ("saloon", "coupe"): b.append(box((-x1, ry + 0.10, belt - 0.05), (x1, y1 + 0.02, belt - 0.02), "lining_dark", 0.005))
    my, mz = c["glass_mirror"]; b.append(soft((-0.115, my - 0.03, mz - 0.032), (0.115, my + 0.004, mz + 0.032), "black", 0.014)); b.append(box((-0.104, my + 0.003, mz - 0.024), (0.104, my + 0.008, mz + 0.024), "mirror", 0.002)); b.append(tube([(0, my - 0.01, mz + 0.02), (0, my - 0.05, mz + 0.075)], 0.008, "black", 6)); charm = c.get("charm", "beads")
    if charm == "beads": [b.append(S.uv_ball((0.0, my - 0.005, mz - 0.045 - 0.012 * i), 0.0055, "wood" if i % 3 else "gold")) for i in range(9)]
    elif charm == "tree": b.append(tube([(0, my - 0.005, mz - 0.03), (0, my - 0.005, mz - 0.075)], 0.0012, "white", 5)); b.append(prism([(x_, mz - z_) for x_, z_ in ((0, 0.072), (0.013, 0.092), (0.007, 0.092), (0.020, 0.112), (0.010, 0.112), (0.026, 0.134), (0.005, 0.134), (0.005, 0.146), (-0.005, 0.146), (-0.005, 0.134), (-0.026, 0.134), (-0.010, 0.112), (-0.020, 0.112), (-0.007, 0.092), (-0.013, 0.092))], "y", my - 0.006, my - 0.004, c.get("charm_col", "green")))
    elif charm == "flag": b.append(tube([(0, my - 0.005, mz - 0.03), (0, my - 0.005, mz - 0.06)], 0.0012, "white", 5)); [b.append(box((x_, my - 0.006, mz - 0.095), (x_ + 0.018, my - 0.004, mz - 0.06), mm, 0)) for x_, mm in ((-0.027, "green"), (-0.009, "white"), (0.009, "green"))]
    for x, w in ((dx + 0.04, 0.034), (dx - 0.12, 0.026)): b.append(box((x - w, y0 + 0.16, fl + 0.10), (x + w, y0 + 0.175, fl + 0.18), "steel", 0.003, rot=(-35, 0, 0)))


def round_poly3(x, y, z, w, h): return [(x + p[0], y, z + p[1]) for p in round_poly([(-w, -h), (w, -h), (w, h), (-w, h)], 0.012, 3)]
