"""Minibuses modelled by our own code. The first is the yellow Lagos danfo: a high one-box van with a sliding door, benches inside and everything its owner has written on it."""
from __future__ import annotations
import math
import numpy as np
from . import cabin50, core as K, shapes as S
from .shapes import box, soft, cyl, tube, lathe, prism, ring, round_poly, cut, place, text, smooth_path, Hull, grid_panel
from .truck import FONT, mirror
from .bus import _letters

FLOOR = 0.52


def hull(): return Hull([0.26, 0.32, 0.55, 0.80, 1.00, 1.12, 1.35, 1.60, 1.80, 1.90, 1.97, 2.02, 2.05], [-2.26, -2.30, -2.325, -2.31, -2.27, -2.21, -2.04, -1.85, -1.68, -1.58, -1.46, -1.28, -1.02], [2.24, 2.27, 2.285, 2.285, 2.28, 2.27, 2.23, 2.18, 2.13, 2.10, 2.05, 1.97, 1.80],
                             [0.865, 0.895, 0.915, 0.922, 0.918, 0.910, 0.885, 0.850, 0.815, 0.79, 0.755, 0.69, 0.58], 0.07, 0.20, 0.11)


def build(spec):
    K.clear(); c = spec["van"]; c["look50"] = cabin50.wanted(spec); H = hull(); b, glass, head, brake, ind, rev, screen = [], [], [], [], [], [], []; axf, axr = spec["wheels"][0]["at"][0], spec["wheels"][2]["at"][0]; R = c.get("radius", 0.335); bold, xb = FONT / "Montserrat-Bold.ttf", FONT / "Montserrat-ExtraBold.ttf"
    o = H.solid(0.0, step=0.07); inner = H.solid(0.035, FLOOR, 1.985, c.get("lining", "lining"), 0.07)
    ws = lambda: round_poly([(-0.79, 1.15), (0.79, 1.15), (0.70, 1.80), (-0.70, 1.80)], 0.09, 6); rw = lambda: round_poly([(-0.70, 1.22), (0.70, 1.22), (0.64, 1.76), (-0.64, 1.76)], 0.09, 6)
    fw = lambda: round_poly([(-1.93, 1.15), (-0.98, 1.15), (-0.98, 1.76), (-1.44, 1.76)], [0.05, 0.05, 0.06, 0.09], 5); qs = lambda y0, y1: round_poly([(y0, 1.18), (y1, 1.18), (y1, 1.76), (y0, 1.76)], 0.07, 5); rest = [(-0.80, 0.30), (0.42, 1.12), (1.22, 1.98)]
    sides = [fw] + [(lambda w=w: qs(*w)) for w in rest]
    wins = [prism(ws(), "y", -3.0, -1.2, "seal"), prism(rw(), "y", 1.8, 2.6, "seal")] + [prism(f(), "x", a, z, "seal") for f in sides for a, z in ((0.6, 1.2), (-1.2, -0.6))]
    g = H.solid(0.010, 0.9, 1.96, "glass", 0.07); cut(g, H.solid(0.015, 0.85, 1.98, "glass", 0.07)); j = K.join([S.copy(w) for w in wins], "w"); cut(g, j, "INTERSECT")
    import bmesh; bm = bmesh.new(); bm.from_mesh(g.data)
    def outward(f): p, n = f.calc_center_median(), f.normal; return (n.x * p.x > 0.5 * abs(p.x)) or (p.y < -1.2 and n.y < -0.4 and abs(p.x) < 0.81) or (p.y > 1.8 and n.y > 0.5)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not outward(f)], context="FACES"); bm.to_mesh(g.data); bm.free(); K.shade(g, 70); glass.append(g)
    fd = lambda: round_poly([(-2.0, 1.10), (-1.88, 0.40), (-0.88, 0.40), (-0.88, 1.86), (-1.42, 1.86)], [0.10, 0.06, 0.06, 0.08, 0.10], 5); sd = lambda: round_poly([(-0.84, 0.42), (0.36, 0.42), (0.36, 1.86), (-0.84, 1.86)], 0.07, 5); td = lambda: round_poly([(-0.78, 0.66), (0.78, 0.66), (0.72, 1.88), (-0.72, 1.88)], 0.08, 5)
    def gap(outline, sg): r = ring(outline, 0.007, "x", -0.014, 0.05, "seal"); return H.on_side(r, sg)
    arches = [cyl((sg * 0.50, y, R), (sg * 1.2, y, R), R + 0.065, "seal", 36) for sg in (1, -1) for y in (axf, axr)]; td_ = ring(td(), 0.007, "y", -0.014, 0.05, "seal"); H.on_back(td_)
    cut(o, inner); cut(o, wins); cut(o, arches); cut(o, [gap(fd(), 1), gap(fd(), -1), gap(sd(), -1), td_]); cut(o, [prism(round_poly([(-0.42, 0.40), (0.42, 0.40), (0.42, 0.50), (-0.42, 0.50)], 0.02), "y", -2.6, -2.30, "seal")]); K.shade(o, 34); b.append(o)
    b.append(box((-0.84, -2.15, 0.24), (0.84, axf - R - 0.07, 0.30), "frame", 0)); b.append(box((-0.84, axf + R + 0.07, 0.24), (0.84, axr - R - 0.07, 0.30), "frame", 0)); b.append(box((-0.84, axr + R + 0.07, 0.24), (0.84, 2.15, 0.30), "frame", 0)); [b.append(box((-0.50, y - R - 0.08, 0.26), (0.50, y + R + 0.08, 0.50), "frame", 0.02)) for y in (axf, axr)]; b.append(cyl((-0.7, axr, R), (0.7, axr, R), 0.05, "frame", 12)); b.append(cyl((-0.45, 1.75, 0.24), (-0.45, 2.36, 0.24), 0.026, "rust", 12))
    # ---- skin
    door = lambda x, y: False
    for z0, z1 in c.get("stripes", [(0.905, 0.965), (1.005, 1.065)]): b.append(H.band(z0, z1, 0.0025, "paint2", 2))
    b.append(H.band(0.30, 0.47, 0.030, c.get("bumper", "black"), 4, lambda x, y: y < -1.93 or y > 2.0)); b.append(H.band(0.55, 0.585, 0.012, "black", 2, lambda x, y: abs(x) > 0.86 and abs(y) < 1.95 and abs(y - axf) > R + 0.09 and abs(y - axr) > R + 0.09))
    b.append(H.on_front(ring(ws(), 0.026, "y", 0, 0.03, "seal"), 0.004)); b.append(H.on_back(ring(rw(), 0.024, "y", -0.02, 0.005, "seal")))
    for sg in (1, -1):
        for f in sides: b.append(H.on_side(ring(f(), 0.017, "x", -0.022, 0.004, "seal"), sg))
        for w in rest[1:2]: b.append(H.on_side(box((-0.012, (w[0] + w[1]) / 2 - 0.008, 1.19), (0.002, (w[0] + w[1]) / 2 + 0.008, 1.75), "seal", 0), sg))
        b.append(H.on_side(soft((0.0, -1.06, 0.875 + 0.02), (0.022, -0.93, 0.93), "black", 0.01), sg))
        m = (lambda q: q) if sg > 0 else mirror; b.append(m(soft((0.90, -1.98, 1.14), (1.06, -1.88, 1.34), "black", 0.035))); b += S.mirror_glass((sg * 0.98, -1.868, 1.24), 0.136, 0.175, sg, 0.025, t=0.03); b.append(m(tube([(0.86, -1.86, 1.16), (0.95, -1.90, 1.18)], 0.018, "black", 8)))
        # lamps
        x = sg * 0.63; pod = prism(round_poly([(x - 0.15, 0.66), (x + 0.15, 0.66), (x + 0.15, 0.86), (x - 0.15, 0.86)], 0.05), "y", 0, 0.05, "gloss_black"); b.append(H.on_front(pod, 0.010)); y = H.front(x, 0.76) - 0.012; q = lathe([(0.0, 0.03), (-0.004, 0.060), (-0.010, 0.084), (-0.018, 0.084), (-0.018, 0.094), (0.0, 0.096)], "reflector", 28, "y"); place(q, (x, y, 0.76)); b.append(q); head.append(cyl((x, y - 0.012, 0.76), (x, y + 0.004, 0.76), 0.046, "lamp_white", 20, 0.005))
        q = soft((sg * 0.835 - 0.035, -0.012, 0.67), (sg * 0.835 + 0.035, 0.06, 0.85), "lamp_amber", 0.02); b.append(H.on_front(q, -0.035))
        for z0, z1, mm, lst in ((0.98, 1.12, "lamp_amber", ind), (0.80, 0.97, "lamp_red", brake), (0.70, 0.79, "lamp_white", rev)): q = grid_panel(sg * 0.805 - 0.045, sg * 0.805 + 0.045, z0, z1, 0.016, mm, nx=8, nz=5); lst.append(H.on_back(q, 0.0))
    b.append(H.on_front(grid_panel(-0.46, 0.46, 0.67, 0.85, 0.02, "black"), 0.008)); [b.append(tube([(x, H.front(x, z) - 0.014, z) for x in np.linspace(-0.44, 0.44, 9)], 0.008, "plastic_grey", 6)) for z in (0.70, 0.74, 0.78, 0.82)]; b.append(lathe([(0, 0.0), (0.006, 0.030), (0.0, 0.050), (-0.01, 0.050)], "chrome", 24, "y", closed=False)); place(b[-1], (0, H.front(0, 0.76) - 0.022, 0.76), (0, 0, 180))
    for x0, x1 in ((-0.66, -0.02), (0.02, 0.62)): P = [(x0 + (x1 - x0) * t, H.front(x0 + (x1 - x0) * t, 1.16 + 0.09 * t) - 0.022, 1.15 + 0.09 * t) for t in np.linspace(0, 1, 7)]; b.append(tube(P[:5], 0.007, "black", 6)); b.append(tube([(p[0], p[1] + 0.008, p[2] + 0.008) for p in P], 0.006, "rubber", 6))
    y = H.front(0, 0.39) - 0.034; b.append(box((-0.23, y - 0.010, 0.345), (0.23, y, 0.445), "white", 0.003)); b.append(text(c.get("plate", "ARO-552 XY"), "red", 0.064, (0, y - 0.0115, 0.395), (90, 0, 0), 0.002, bold)); y = H.back(0, 0.60) + 0.002; b.append(box((-0.23, y, 0.545), (0.23, y + 0.010, 0.645), "white", 0.003)); b.append(text(c.get("plate", "ARO-552 XY"), "red", 0.064, (0, y + 0.0115, 0.595), (90, 0, 180), 0.002, bold))
    for sg in (1, -1): t = text(c.get("side", "OBALENDE   CMS"), "paint2", 0.155, (0.0015, 0.35, 0.755), (90, 0, 90), 0.002, xb); b.append(_letters(H, t, sg, 0.35))
    for z, sz, tx in c.get("rear", [(1.135, 0.085, "NO FOOD FOR LAZY MAN"), (0.78, 0.10, "RELAX")]): t = text(tx, "paint2", sz, (0, 0, z), (90, 0, 180), 0.002, xb); [setattr(v.co, "y", H.back(v.co.x, v.co.z) + 0.003 + v.co.y) for v in t.data.vertices]; b.append(t)
    t = text(c.get("front", "GOD IS ABLE"), "red", 0.085, (0, 0, 1.045), (90, 0, 0), 0.002, xb) if not c.get("front_off") else None
    if t: t = place(t, (0, 0, -0.10 + 0.0)); [setattr(v.co, "y", H.front(v.co.x, v.co.z) - 0.005 + v.co.y) for v in t.data.vertices]; b.append(t) if c.get("front_text") else None
    # roof rack
    if c.get("rack", True):
        for sg in (1, -1): b.append(tube([(sg * 0.60, -0.9, 2.12), (sg * 0.60, 1.8, 2.12)], 0.014, "steel", 8)); [b.append(cyl((sg * 0.60, y, 2.03), (sg * 0.60, y, 2.12), 0.010, "steel", 6)) for y in (-0.85, 0.0, 0.9, 1.75)]
        [b.append(tube([(-0.60, y, 2.12), (0.60, y, 2.12)], 0.010, "steel", 6)) for y in np.arange(-0.85, 1.85, 0.37)]
    # ---- inside
    b.append(box((-0.86, -2.0, FLOOR - 0.01), (0.86, 2.18, FLOOR + 0.004), c.get("floor", "floor_metal"), 0)); A, seatm = "accent", c.get("seat", "seat")
    for sg in (1, -1):
        for y in (axf, axr): b.append(box((sg * 0.68 - 0.19, y - R - 0.10, FLOOR), (sg * 0.68 + 0.185, y + R + 0.10, R * 2 + 0.10), "carpet", 0.03))
        m = (lambda q: q) if sg > 0 else mirror; b.append(m(soft((0.855, -1.86, 0.60), (0.882, -0.94, 1.12), "dash", 0.012))); b.append(m(soft((0.835, -1.72, 0.84), (0.862, -1.0, 1.06), A, 0.015))); b.append(m(soft((0.79, -1.55, 0.86), (0.862, -1.10, 0.91), "dash", 0.018))); b.append(m(cyl((0.80, -1.62, 0.80), (0.865, -1.62, 0.80), 0.012, "chrome", 8))); b.append(m(tube([(0.80, -1.62, 0.80), (0.795, -1.70, 0.86)], 0.009, "black", 6)))
    for y in (0.02, 0.80, 1.62):                                                                    # the benches: wood and foam under a cover, as in every danfo
        x0, x1 = (-0.42, 0.84) if y < 1.2 else (-0.84, 0.84); z = FLOOR + 0.40; b.append(soft((x0, y - 0.40, z - 0.09), (x1, y, z), A, 0.03)); q = soft((x0, -0.045, 0.0), (x1, 0.04, 0.46), A, 0.03); place(q, rot=(-10, 0, 0)); place(q, (0, y + 0.02, z - 0.03)); b.append(q); b.append(tube([(x0 + 0.05, y + 0.14, z + 0.48), (x1 - 0.05, y + 0.14, z + 0.48)], 0.012, "chrome", 8))
        for x in np.linspace(x0 + 0.08, x1 - 0.08, 3): b.append(tube([(x, y - 0.33, FLOOR), (x, y - 0.33, z - 0.07)], 0.012, "frame", 6)); b.append(tube([(x, y - 0.03, FLOOR), (x, y + 0.02, z), (x, y + 0.13, z + 0.46)], 0.012, "frame", 6))
    b.append(tube([(-0.60, -0.85, 1.90), (-0.60, 1.9, 1.90)], 0.012, "chrome", 8))
    dx = 0.42; new = c["look50"]; MT = c.get("metal", "satin")
    if new: bow = lambda x: 0.05 * max(0, (abs(x) - 0.55) / 0.3) ** 2; c.setdefault("glass", 1.12); cabin50.big_front(b, screen, c, (-0.850, 0.850), -2.14, -1.50, 1.105, dx, bow, 0.38, (-0.03, -1.20, 0.90, 0.56)); b += cabin50.cloth(-0.78, dx - 0.72, -2.12, -1.50, 1.105, c.get("cloth", "fur"), bow)
    else:
        prof = round_poly([(-2.16, 1.10), (-1.72, 1.13), (-1.56, 1.12), (-1.51, 1.05), (-1.53, 0.90), (-1.66, 0.74), (-2.16, 0.74)], [0.01, 0.05, 0.03, 0.03, 0.04, 0.04, 0.01], 4); n = 20; rows = []
        for i in range(n + 1): x = -0.855 + 1.71 * i / n; k = 0.05 * max(0, (abs(x) - 0.55) / 0.3) ** 2; rows.append([(x, y + (k if y > -1.8 else 0), z) for y, z in prof])
        d = S.slices(rows, "dash", "dash"); hood, scr = S.binnacle(dx, -1.475, 1.10, "dash", 0.28); cut(d, prism(round_poly([(dx - 0.225, 1.01), (dx + 0.225, 1.01), (dx + 0.205, 1.19), (dx - 0.205, 1.19)], 0.045), "y", -1.555, -1.3, "gloss_black")); K.shade(d, 40); b += [d, hood]; screen.append(scr)
        b.append(soft((-0.16, -1.62, 0.70), (0.13, -1.47, 1.10), "plastic_grey", 0.03)); b.append(box((-0.12, -1.475, 1.00), (0.09, -1.462, 1.06), "gloss_black", 0.003)); b.append(box((-0.085, -1.464, 1.012), (0.055, -1.459, 1.048), "screen", 0)); [b.append(cyl((-0.08 + i * 0.065, -1.472, 0.90), (-0.08 + i * 0.065, -1.448, 0.90), 0.018, "black", 16, 0.003)) for i in range(3)]; [b.append(box((-0.115, -1.474, 0.945 + i * 0.012), (0.085, -1.460, 0.948 + i * 0.012), "seal", 0)) for i in range(3)]
        b.append(soft((-0.74, -1.56, 0.80), (-0.26, -1.50, 0.95), "plastic", 0.02)); b.append(tube([(-0.70, -1.498, 1.02), (-0.30, -1.498, 1.02)], 0.010, "chrome", 8))
        # carpet on the dash, a sticker row, the fan of notes a conductor keeps
        cl = []; nn = 34
        for j in range(4):
            for i in range(nn + 1): x = -0.80 + 0.90 * i / nn; cl.append((x, [-2.02, -1.75, -1.55, -1.478][j], [1.114, 1.150, 1.146, 1.03][j] + 0.004 * math.sin(i * 1.9) * (j == 3)))
        b.append(S.obj("cloth", cl, [(j * (nn + 1) + i, j * (nn + 1) + i + 1, (j + 1) * (nn + 1) + i + 1, (j + 1) * (nn + 1) + i) for j in range(3) for i in range(nn)], c.get("cloth", "fur"), 60)); b += [cyl((-0.80 + 0.90 * i / 24, -1.493, 1.032), (-0.80 + 0.90 * i / 24, -1.491, 1.000), 0.004, "gold", 5) for i in range(25)]
        b.append(cyl((-0.12, -1.80, 1.14), (-0.12, -1.80, 1.27), 0.003, "chrome", 6)); [b.append(box((-0.12 + a, -1.801, 1.20), (-0.12 + a + 0.036, -1.799, 1.265), q, 0)) for a, q in ((0.003, "green"), (0.039, "white"), (0.075, "green"))]
    for i in range(18): x = -0.66 + 1.32 * i / 17; y = H.front(x, 1.79) + 0.055; b.append(S.obj("pennant", [(x - 0.036, y, 1.80), (x + 0.036, y, 1.80), (x, y + 0.004, 1.725)], [(0, 1, 2)], ("accent_cloth", "gold", "green")[i % 3], 0))
    b.append(soft((-0.13, -1.62, 1.715), (0.13, -1.585, 1.785), "black", 0.015)); b += S.mirror_glass((0.0, -1.560, 1.750), 0.25, 0.068, 0, 0.025, 2.0, t=0.028); [b.append(S.uv_ball((0.0, -1.60, 1.700 - 0.013 * i), 0.0062, "wood" if i % 3 else "gold")) for i in range(9)]
    for x in (dx, -0.42): b += cabin50.seat((x, -0.86, FLOOR + 0.31), 0.48, 0.56, 13, seatm, A, MT, 0.27, c.get("look", {}).get("piping")) if new else S.seat((x, -0.86, FLOOR + 0.42), 0.46, 0.56, 13, seatm, A, base=0.34, depth=0.46)
    for sg in (1, -1) if new else (): q = [tube([(0.834, y, 1.068) for y in np.linspace(-1.42, -1.0, 6)], 0.0032, "glow", 6, up=(1, 0, 0)), tube([(0.834, y, 1.060) for y in np.linspace(-1.42, -1.0, 6)], 0.0038, MT, 6, up=(1, 0, 0))]; b += q if sg > 0 else [mirror(o) for o in q]
    for x, w in ((dx + 0.13, 0.030), (dx + 0.0, 0.036), (dx - 0.13, 0.030)): b.append(box((x - w, -1.76, 0.62), (x + w, -1.745, 0.70), "rubber", 0.003, rot=(-34, 0, 0)))
    if not new: b.append(tube(smooth_path([(0.12, -1.34, FLOOR), (0.12, -1.33, 0.80), (0.14, -1.27, 0.97)], 6), 0.009, "chrome", 8)); b.append(S.uv_ball((0.14, -1.265, 0.985), 0.026, "wood", 12)); b.append(soft((0.07, -1.40, FLOOR), (0.17, -1.28, FLOOR + 0.08), "seal", 0.02))
    if new: c.update(wheel_at=[dx, -1.225, 1.085], tilt=44, wheel_r=0.196, wheel_rz=0.172, wheel_p=2.4); rim, rest_, col = cabin50.wheel(c, c.get("letter", "L"))
    else: rim, rest_, col = S.steering((dx, -1.235, 1.10), c.get("tilt", 44), 0.198, "dash", "plastic", None, 0.0145, spokes=((-1, 0.0), (1, 0.0), (0, -1)), pad=0.062); b += col
    spec["tablet"] = c.get("tablet", spec.get("tablet"))
    parts = {("body", "body"): S.painted(b), ("glass", "glass"): S.painted(glass), ("head", "head"): S.painted(head), ("brake", "brake"): S.painted(brake), ("reverse", "reverse"): S.painted(rev), ("indicators", "indicators"): S.painted(ind), ("screen", "screen"): S.painted(screen)}
    if c.get("selector"): parts[("selector", "selector")] = S.painted(c["selector"]["parts"]); spec["selector"] = c["selector"]["at"]
    rim.name = "rim"; parts[("steering", "steering")] = S.painted([rim] + rest_)
    for w in spec["wheels"]:
        y, sg = w["at"]; h = 0.205; r0 = 0.205; o = [S.tyre(R, h, r0, "road")]; d_ = 0.035
        o.append(lathe([(-h * 0.40, r0 + 0.004), (-h * 0.36, r0 - 0.012), (h * 0.36, r0 - 0.012), (h * 0.42, r0 + 0.010), (h * 0.45, r0 + 0.004), (h * 0.38, r0 - 0.02), (-h * 0.3, r0 - 0.024)], "rim_white", 44)); disc = lathe([(d_ - 0.02, r0 - 0.015), (d_ - 0.005, r0 * 0.80), (d_ + 0.022, r0 * 0.62), (d_ + 0.004, r0 * 0.40), (d_ + 0.004, 0.0), (d_ - 0.01, 0.0), (d_ - 0.01, r0 * 0.4), (d_ + 0.008, r0 * 0.62), (d_ - 0.02, r0 * 0.80), (d_ - 0.035, r0 - 0.015)], "rim_white", 44); cut(disc, [cyl((-0.3, r0 * 0.80 * math.cos(a), r0 * 0.80 * math.sin(a)), (0.3, r0 * 0.80 * math.cos(a), r0 * 0.80 * math.sin(a)), 0.014, "rim_dark", 10) for a in np.arange(10) * math.pi / 5]); K.shade(disc, 35); o.append(disc); o.append(lathe([(d_, 0.040), (d_ + 0.030, 0.036), (d_ + 0.034, 0.0)], "chrome", 20, closed=False)); [o.append(cyl((d_, 0.057 * math.cos(a), 0.057 * math.sin(a)), (d_ + 0.018, 0.057 * math.cos(a), 0.057 * math.sin(a)), 0.009, "steel", 6)) for a in np.arange(5) * math.pi / 2.5]
        for q in o: place(q, scale=(-1, 1, 1)) if sg < 0 else None; place(q, (sg * c.get("track", 0.79), y, R))
        parts[("wheel", w["node"])] = S.painted(o)
    return parts
