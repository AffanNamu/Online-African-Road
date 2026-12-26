"""City buses modelled by our own code: a one-box body with real window openings, doors, rows of seats, grab rails and the driver's place. `spec["bus"]` holds what differs."""
from __future__ import annotations
import math
import numpy as np
from . import cabin50, core as K, shapes as S
from .shapes import box, soft, cyl, tube, lathe, prism, ring, round_poly, cut, place, text, smooth_path, Hull, grid_panel
from .truck import FONT, mirror

FLOOR = 0.98


def hull(): return Hull([0.32, 0.40, 0.75, 1.30, 1.45, 2.0, 2.60, 2.85, 3.0, 3.08, 3.12], [-5.80, -5.84, -5.85, -5.85, -5.84, -5.77, -5.67, -5.60, -5.50, -5.36, -5.15], [5.70, 5.74, 5.75, 5.75, 5.74, 5.70, 5.64, 5.60, 5.52, 5.40, 5.2], [1.21, 1.245, 1.25, 1.25, 1.25, 1.24, 1.225, 1.20, 1.13, 1.02, 0.86], 0.10, 0.30, 0.14)


def build(spec):
    K.clear(); c = spec["bus"]; c["look50"] = cabin50.wanted(spec); H = hull(); b, glass, head, brake, ind, rev, screen = [], [], [], [], [], [], []; axf, axr = spec["wheels"][0]["at"][0], spec["wheels"][2]["at"][0]; bold, xb = FONT / "Montserrat-Bold.ttf", FONT / "Montserrat-ExtraBold.ttf"
    doors = [(-5.42, -4.98 + 0.06), (0.10, 1.30)]; doors[0] = (-5.48, -4.90)
    # ---- the shell and its openings
    o = H.solid(0.0); inner = H.solid(0.05, FLOOR, 3.0, "lining")
    ws = lambda: round_poly([(-1.07, 1.42), (1.07, 1.42), (1.03, 2.62), (-1.03, 2.62)], 0.11, 6); rw = lambda: round_poly([(-0.95, 1.80), (0.95, 1.80), (0.92, 2.55), (-0.92, 2.55)], 0.10, 5); dest = round_poly([(-0.80, 2.70), (0.80, 2.70), (0.78, 2.92), (-0.78, 2.92)], 0.03, 3)
    lw = [(-5.50, -4.72)] + [(-4.62 + i * 1.22, -4.62 + i * 1.22 + 1.13) for i in range(8)]; right = [(-4.72 + i * 1.18, -4.72 + i * 1.18 + 1.09) for i in range(4)] + [(1.45 + i * 1.22, 1.45 + i * 1.22 + 1.13) for i in range(3)]
    side = lambda y0, y1, z0=1.56, z1=2.54: round_poly([(y0, z0), (y1, z0), (y1, z1), (y0, z1)], 0.07, 4)
    wins = [prism(ws(), "y", -6.3, -5.2, "seal"), prism(rw(), "y", 5.3, 6.0, "seal")] + [prism(side(*w, 1.50 if i == 0 else 1.56), "x", 1.0, 1.5, "seal") for i, w in enumerate(lw)] + [prism(side(*w), "x", -1.5, -1.0, "seal") for w in right]; leaf = []
    for y0, y1 in doors:
        ym = (y0 + y1) / 2; pan = [(y0 + 0.05, ym - 0.02), (ym + 0.02, y1 - 0.05)] if y1 - y0 > 0.9 else [(y0 + 0.06, y1 - 0.06)]
        for p in pan: leaf.append(p); wins += [prism(side(*p, 1.50, 2.52), "x", -1.5, -1.0, "seal"), prism(side(*p, 0.62, 1.36), "x", -1.5, -1.0, "seal")]
    g = H.solid(0.014, 0.5, 2.98, "glass"); cut(g, H.solid(0.020, 0.45, 3.02, "glass")); j = K.join([S.copy(w) for w in wins], "w"); cut(g, j, "INTERSECT"); S.outside_only(g, (0, 0, 1.9)) if False else None
    import bmesh; bm = bmesh.new(); bm.from_mesh(g.data)
    def outward(f): p, n = f.calc_center_median(), f.normal; return (n.x * p.x > 0.5 * abs(p.x)) or (p.y < -5 and n.y < -0.5) or (p.y > 5 and n.y > 0.5)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not outward(f)], context="FACES"); bm.to_mesh(g.data); bm.free(); K.shade(g, 70); glass.append(g)
    arches = [cyl((sg * 0.66, y, 0.55), (sg * 1.5, y, 0.55), 0.67, "seal", 40) for sg in (1, -1) for y in (axf, axr)]
    gaps = [ring(side(y0, y1, 0.42, 2.62), 0.010, "x", -1.5, -1.215) for y0, y1 in doors] + [ring(side(axr + 0.75, axr + 1.55, 0.62, 1.40), 0.006, "x", 1.225, 1.5), ring(side(-1.0, 0.0, 0.60, 1.05), 0.006, "x", 1.225, 1.5), ring(side(-2.3, -1.3, 0.60, 1.05), 0.006, "x", 1.225, 1.5)]
    cut(o, inner); cut(o, wins); cut(o, arches); cut(o, gaps); cut(o, prism(dest, "y", -6.3, -5.52, "gloss_black"))
    engine = [box((-0.70 , 5.70, 0.72 + i * 0.075), (0.70, 5.9, 0.76 + i * 0.075), "seal", 0) for i in range(8)]; cut(o, engine); K.shade(o, 34); b.append(o)
    b.append(box((-1.18, -5.6, 0.34), (1.18, axf - 0.70, 0.40), "frame", 0)); b.append(box((-1.18, axf + 0.70, 0.34), (1.18, axr - 0.70, 0.40), "frame", 0)); b.append(box((-1.18, axr + 0.70, 0.34), (1.18, 5.6, 0.40), "frame", 0)); b.append(box((-0.62, axf - 0.7, 0.5), (0.62, axf + 0.7, 0.95), "frame", 0.02)); b.append(box((-0.45, axr - 0.7, 0.42), (0.45, axr + 0.7, 0.95), "frame", 0.02)); b.append(cyl((-0.9, axr, 0.55), (0.9, axr, 0.55), 0.08, "frame", 14))
    # ---- skin: stripes, bumpers, rubbers, lamps, lettering
    near = lambda y: abs(y - axf) < 0.70 or abs(y - axr) < 0.70; indoor = lambda x, y: x < -1.1 and any(y0 - 0.02 < y < y1 + 0.02 for y0, y1 in doors)
    for z0, z1 in c.get("stripes", [(1.13, 1.23), (1.32, 1.42)]): b.append(H.band(z0, z1, 0.0035, "paint2", 2, lambda x, y: True))
    b.append(H.band(0.33, 0.62, 0.022, "plastic", 4, lambda x, y: (y < -5.05 or y > 5.2) )); b.append(H.band(0.60, 0.635, 0.030, "black", 2, lambda x, y: not near(y) and abs(x) > 1.0 and abs(y) < 5.1 and not indoor(x, y)))
    r = ring(ws(), 0.032, "y", 0, 0.03, "seal"); b.append(H.on_front(r, 0.006)); r = ring(rw(), 0.028, "y", -0.02, 0.006, "seal"); b.append(H.on_back(r))
    for i, w in enumerate(lw): r = ring(side(*w, 1.50 if i == 0 else 1.56), 0.022, "x", -0.03, 0.004, "seal"); b.append(H.on_side(r, 1)); b.append(H.on_side(box((-0.02, w[0] + 0.02, 2.24), (-0.004, w[1] - 0.02, 2.265), "aluminium", 0), 1))
    for w in right: r = ring(side(*w), 0.022, "x", -0.03, 0.004, "seal"); b.append(H.on_side(r, -1)); b.append(H.on_side(box((-0.02, w[0] + 0.02, 2.24), (-0.004, w[1] - 0.02, 2.265), "aluminium", 0), -1))
    for p in leaf: [b.append(H.on_side(ring(side(*p, *z), 0.018, "x", -0.03, 0.004, "seal"), -1)) for z in ((1.50, 2.52), (0.62, 1.36))]
    b.append(H.on_front(grid_panel(-0.76, 0.76, 2.72, 2.90, 0.01, "seal"), -0.075)); b.append(text(c.get("route", "OSHODI  -  LEKKI"), "yellow", 0.125, (0, H.front(0, 2.81) + 0.066, 2.81), (90, 0, 0), 0.004, xb))
    b.append(H.on_front(grid_panel(-0.62, 0.62, 0.72, 0.98, 0.02, "black"), 0.012)); [b.append(tube([(x, H.front(x, z) - 0.022, z) for x in np.linspace(-0.58, 0.58, 9)], 0.012, "chrome" if i == 3 else "plastic_grey", 8, flat=0.6)) for i, z in enumerate((0.76, 0.82, 0.88, 0.94))]
    b.append(text(c.get("badge", "DANFO"), "chrome", 0.115, (0, H.front(0, 1.09) - 0.012, 1.09), (90, 0, 0), 0.012, xb))
    for sg in (1, -1):
        x = sg * 0.90; pod = prism(round_poly([(x - 0.23, 0.72), (x + 0.23, 0.72), (x + 0.23, 0.98), (x - 0.23, 0.98)], 0.08), "y", 0, 0.05, "gloss_black"); b.append(H.on_front(S.apply(pod, "TRIANGULATE") if False else pod, 0.014))
        for dx, rr in ((-0.10, 0.090), (0.10, 0.080)):
            xx = x + sg * dx; y = H.front(xx, 0.85) - 0.016; q = lathe([(0.0, rr * 0.3), (-0.004, rr * 0.75), (-0.012, rr), (-0.020, rr), (-0.020, rr + 0.010), (0.0, rr + 0.012)], "reflector", 28, "y"); place(q, (xx, y, 0.85)); b.append(q); head.append(cyl((xx, y - 0.014, 0.85), (xx, y + 0.005, 0.85), rr * 0.52, "lamp_white", 20, 0.005))
        q = soft((x - 0.13, -0.02, 1.02), (x + 0.13, 0.03, 1.075), "lamp_amber", 0.02); b.append(H.on_front(q, 0.002))
        # behind: a column of round lamps, the reflectors, the plate
        for z, m, lst in ((1.42, "lamp_red", brake), (1.24, "lamp_amber", ind), (1.06, "lamp_red", brake), (0.88, "lamp_white", rev)): xx = sg * 0.97; y = H.back(xx, z); lst.append(cyl((xx, y - 0.01, z), (xx, y + 0.022, z), 0.070, m, 24, 0.008)); b.append(place(lathe([(-0.01, 0.070), (0.026, 0.070), (0.026, 0.082), (-0.01, 0.086)], "black", 28, "y"), (xx, y, z)))
        b.append(box((sg * 0.9 - 0.10, H.back(0.9, 0.5) + 0.018, 0.47), (sg * 0.9 + 0.10, H.back(0.9, 0.5) + 0.034, 0.52), "red", 0.004))
        # mirrors on their long arms
        m = (lambda q: q) if sg > 0 else mirror; b.append(m(tube(smooth_path([(0.98, H.front(0.98, 2.72) + 0.02, 2.72), (1.12, -5.95, 2.76), (1.27, -6.05, 2.70), (1.31, -6.06, 2.48)], 7), 0.020, "black", 10))); b.append(m(soft((1.17, -6.10, 2.02), (1.43, -5.99, 2.48), "black", 0.05))); b += S.mirror_glass((sg * 1.30, -5.968, 2.25), 0.215, 0.39, sg, 0.03, t=0.04)
    for y0, y1 in lw[1:]: b.append(H.on_side(box((0.0, (y0 + y1) / 2 - 0.05, 0.99), (0.010, (y0 + y1) / 2 + 0.05, 1.03), "lamp_amber", 0.003), 1))
    for x0, x1 in ((-0.92, -0.05), (0.02, 0.86)): P = [(x0 + (x1 - x0) * t, H.front(x0 + (x1 - x0) * t, 1.47 + 0.12 * t) - 0.035, 1.45 + 0.12 * t) for t in np.linspace(0, 1, 7)]; b.append(tube(P[:5], 0.010, "black", 6)); b.append(tube([(p[0], p[1] + 0.012, p[2] + 0.012) for p in P], 0.008, "rubber", 6)); b.append(cyl((x0, H.front(x0, 1.44) + 0.01, 1.44), (x0, H.front(x0, 1.44) - 0.045, 1.44), 0.022, "black", 12))
    for y in (H.front(0, 0.47) - 0.030,): b.append(box((-0.26, y - 0.012, 0.42), (0.26, y, 0.53), "white", 0.004)); b.append(text(c.get("plate", "ARO-118 LG"), "red", 0.072, (0, y - 0.0135, 0.475), (90, 0, 0), 0.002, bold))
    y = H.back(0, 0.47) + 0.026; b.append(box((-0.26, y, 0.42), (0.26, y + 0.012, 0.53), "white", 0.004)); b.append(text(c.get("plate", "ARO-118 LG"), "red", 0.072, (0, y + 0.0135, 0.475), (90, 0, 180), 0.002, bold))
    for sg in (1, -1): t = text(c.get("side", "LAGOS CITY TRANSPORT"), "paint2", 0.24, (0.002, 0.0 if sg > 0 else 3.2, 0.80), (90, 0, 90), 0.003, xb) if sg > 0 else text("LCT", "paint2", 0.26, (0.002, 2.45, 0.80), (90, 0, 90), 0.003, xb); place(t, (0, 0, 0)); b.append(_letters(H, t, sg, 2.45 if sg < 0 else 0.0))
    t = text(c.get("slogan", "GOD'S TIME IS THE BEST"), "paint2", 0.125, (0, 0, 1.62), (90, 0, 180), 0.003, xb); [setattr(v.co, "y", H.back(v.co.x, v.co.z) + 0.003 + v.co.y) for v in t.data.vertices]; b.append(t)
    # roof: cooler, hatches
    b.append(soft((-0.78, 0.6, 3.08), (0.78, 2.6, 3.30), "white", 0.08)); [b.append(box((-0.55, 0.9 + i * 0.09, 3.296), (0.55, 0.94 + i * 0.09, 3.306), "plastic_grey", 0)) for i in range(7)]; [b.append(soft((-0.38, y, 3.09), (0.38, y + 0.7, 3.15), "white", 0.03)) for y in (-3.4, -0.9, 3.6)]
    # ---- inside: floor, wheel boxes, lining, lamps, seats, rails
    b.append(box((-1.19, -5.55, FLOOR - 0.01), (1.19, 5.55, FLOOR + 0.004), "floor_metal" if not c.get("floor") else c["floor"], 0))
    for sg in (1, -1):
        for y in (axf, axr): b.append(box((sg * 0.93 - 0.29, y - 0.74, FLOOR), (sg * 0.93 + 0.27, y + 0.74, 1.27), "plastic_grey", 0.03))
        b.append(box((sg * 1.185 - 0.012, -4.6, 1.02), (sg * 1.185 + 0.012, 5.5, 1.50), "plastic_grey", 0) if sg > 0 else box((-1.197, -4.86, 1.02), (-1.173, 0.06, 1.50), "plastic_grey", 0)); b.append(cyl((sg * 0.55, -4.3, 2.72), (sg * 0.55, 5.3, 2.72), 0.016, "yellow", 8)); [b.append(tube([(sg * 0.55, y, 2.72), (sg * 0.62, y, 2.90)], 0.010, "yellow", 6)) for y in np.arange(-4.2, 5.3, 1.9)]
        b.append(box((sg * 0.72 - 0.06, -4.2, 2.955), (sg * 0.72 + 0.06, 5.2, 2.975), "lamp_white", 0.006))
        for y in np.arange(-3.6, 5.2, 0.62): b.append(tube([(sg * 0.55, y, 2.72), (sg * 0.55, y + 0.004, 2.56)], 0.008, "black", 5)); b.append(tube([(sg * 0.55 + 0.045 * math.cos(a), y, 2.52 + 0.045 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 9)[:-1]], 0.008, "yellow", 5, True, up=(0, 1, 0)))
    rows = [y for y in np.arange(-3.02, 5.3, 0.80)]
    for y in rows:
        for x in (0.98, 0.52, -0.52, -0.98):
            if x < 0 and doors[1][0] - 0.25 < y < doors[1][1] + 0.55: continue
            hump = 0.24 if abs(y - 0.25 - axr) < 0.5 or abs(y - 0.25 - axf) < 0.5 else 0.0; z = FLOOR + 0.42 + (hump * 0.4)
            b.append(box((x - 0.215, y - 0.42, z - 0.07), (x + 0.215, y, z), "accent", 0.03, 1)); b.append(box((x - 0.21, -0.035, 0.0), (x + 0.21, 0.035, 0.62), "accent", 0.03, 1)); place(b[-1], rot=(-9, 0, 0)); place(b[-1], (0, y + 0.02, z - 0.03)); b.append(box((x - 0.20, 0.036, 0.02), (x + 0.20, 0.045, 0.60), "plastic_grey", 0.004, 1)); place(b[-1], rot=(-9, 0, 0)); place(b[-1], (0, y + 0.02, z - 0.03))
        for sg in (1, -1):
            if sg < 0 and doors[1][0] - 0.25 < y < doors[1][1] + 0.55: continue
            b.append(tube([(sg * 0.31, y + 0.12, FLOOR + 0.98), (sg * 0.75, y + 0.135, FLOOR + 1.05), (sg * 1.18, y + 0.12, FLOOR + 0.98)], 0.012, "yellow", 6)); b.append(box((sg * 0.75 - 0.03, y - 0.30, FLOOR), (sg * 0.75 + 0.03, y - 0.10, FLOOR + 0.36), "frame", 0.005, 1))
    for x, y in ((-0.40, -4.75), (-0.40, doors[1][0] - 0.05), (-0.40, doors[1][1] + 0.05), (0.30, -4.03), (0.31, -1.4), (0.31, 1.8), (-0.31, 3.4)): b.append(cyl((x, y, FLOOR), (x, y, 2.96), 0.017, "yellow", 10))
    b.append(box((0.30, -4.05, FLOOR), (1.17, -4.01, 1.95), "plastic_grey", 0.01)); b.append(box((0.32, -4.035, 1.95), (1.17, -4.025, 2.70), "lining_dark" if False else "plastic_grey", 0.004) if c.get("screenwall") else cyl((0.32, -4.03, 2.05), (1.17, -4.03, 2.05), 0.015, "yellow", 8))
    # ---- the driver's place: raised seat, wide dash, cash tray, fan, sun blind
    x0 = 0.62; new = c["look50"]; o_ = -0.27 if new else 0.0; MT = c.get("metal", "satin")
    if new: c.setdefault("glass", 1.28); cabin50.big_front(b, screen, c, (-0.62, 1.17), -5.74, -5.29, 1.475, x0, lambda x: -0.10 * max(0.0, (x0 - 0.55 - x) / 0.69) ** 2, 0.47, (0.20, -4.96, 1.36, 0.50))
    else:
        pz = FLOOR + 0.02; prof = round_poly([(-5.76, 1.40), (-5.50, 1.47), (-5.36, 1.47), (-5.30, 1.40), (-5.33, 1.20), (-5.44, 1.00), (-5.76, 1.00)], [0.01, 0.05, 0.03, 0.03, 0.04, 0.03, 0.01], 4); n = 22; R = []
        for i in range(n + 1): x = -0.62 + 1.80 * i / n; k = 0.22 * max(0, (abs(x - x0) - 0.34) / 0.6) ** 1.5 * (1 if x < x0 else 0.5); R.append([(x, min(y + (-k if x < x0 else k) * (1 if y > -5.6 else 0), -5.0), z) for y, z in prof])
        dsh = S.slices(R, "dash", "dash"); hood, scr = S.binnacle(x0, -5.255, 1.50, "dash"); cut(dsh, prism(round_poly([(x0 - 0.225, 1.41), (x0 + 0.225, 1.41), (x0 + 0.205, 1.59), (x0 - 0.205, 1.59)], 0.045), "y", -5.335, -5.0, "gloss_black")); K.shade(dsh, 40); b += [dsh, hood]; screen.append(scr)
        for i in range(7): b.append(box((x0 - 0.62 + i * 0.045, -5.42, 1.466), (x0 - 0.585 + i * 0.045, -5.38, 1.488), ("black", "red", "black", "green", "black", "black", "yellow")[i], 0.005))
    m0 = len(b)
    b.append(box((-0.10, -5.60, 1.46), (0.14, -5.34, 1.52), "wood", 0.01)); b.append(box((-0.085, -5.585, 1.505), (0.125, -5.355, 1.522), "seal", 0.002)); [b.append(cyl((-0.05 + 0.045 * (i % 4), -5.54 + 0.05 * (i // 4), 1.52), (-0.05 + 0.045 * (i % 4), -5.54 + 0.05 * (i // 4), 1.526), 0.013, "gold" if i % 3 else "steel", 10)) for i in range(12)]
    b.append(cyl((-0.30, -5.52, 1.44), (-0.30, -5.52, 1.62), 0.012, "chrome", 8)); f = lathe([(0, 0.0), (0.02, 0.02), (0.05, 0.02), (0.06, 0.0)], "plastic_grey", 14, "y", closed=False); place(f, (-0.30, -5.52, 1.68)); b.append(f); [b.append(tube([(-0.30 + r_ * math.cos(a), -5.46, 1.68 + r_ * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 21)[:-1]], 0.004, "chrome", 5, True, up=(0, 1, 0))) for r_ in (0.10, 0.07, 0.04)]
    for i in range(3): a = i * 2.094; b.append(box((-0.012, -0.004, 0.0), (0.045, 0.004, 0.085), "green", 0.003, 1)); place(b[-1], rot=(0, math.degrees(a), 0)); place(b[-1], (-0.30, -5.48, 1.68))
    if new: [place(o, (o_, -0.035, 0.012)) for o in b[m0:]]                                         # tray and fan make room for the glass
    b += cabin50.seat((x0, -4.38, 1.50), 0.52, 0.62, 9, "seat", "accent", MT, 0.42, c.get("look", {}).get("piping")) if new else S.seat((x0, -4.38, 1.50), 0.50, 0.62, 9, "seat", "accent", base=0.42); b.append(box((x0 - 0.30, -5.30, FLOOR), (1.17, -4.10, FLOOR + 0.10), "carpet", 0.01))
    for x, w in ((x0 + 0.16, 0.035), (x0 + 0.02, 0.045), (x0 - 0.12, 0.032)): b.append(box((x - w, -5.42, 1.12), (x + w, -5.40, 1.24), "rubber", 0.004, rot=(-32, 0, 0)))
    if not new: b.append(tube(smooth_path([(x0 - 0.36, -5.05, FLOOR + 0.1), (x0 - 0.36, -5.03, 1.35), (x0 - 0.33, -4.96, 1.50)], 6), 0.011, "chrome", 8)); b.append(soft((x0 - 0.365, -4.99, 1.49), (x0 - 0.295, -4.92, 1.565), "black", 0.03))
    b.append(grid_panel(-0.98, 0.98, 2.52, 2.65, 0.006, "green" if c.get("blind", True) else "seal")); H.on_front(b[-1], -0.075)
    for i in range(24): x = -0.96 + 1.92 * i / 23; b.append(cyl((x, H.front(x, 2.40) + 0.078, 2.52), (x, H.front(x, 2.40) + 0.078, 2.475), 0.006, "gold", 5))
    b.append(soft((-0.16, -5.42, 2.52), (0.16, -5.38, 2.62), "black", 0.02)); b += S.mirror_glass((0.0, -5.352, 2.57), 0.31, 0.095, 0, 0.03, 2.0, t=0.03)
    for i in range(11): b.append(S.uv_ball((0.0, -5.40, 2.505 - 0.017 * i), 0.008, "wood" if i % 3 else "gold"))
    if new: c.update(wheel_at=[x0, -4.95, 1.615], tilt=50, wheel_r=0.222, wheel_rz=0.200, wheel_p=2.3); rim, rest, col = cabin50.wheel(c, c.get("letter", "D"))
    else: rim, rest, col = S.steering((x0, -4.95, 1.63), c.get("tilt", 52), 0.225, "dash", "plastic", None, 0.0165, pad=0.070); b += col
    spec["tablet"] = c.get("tablet", spec.get("tablet"))
    parts = {("body", "body"): S.painted(b), ("glass", "glass"): S.painted(glass), ("head", "head"): S.painted(head), ("brake", "brake"): S.painted(brake), ("reverse", "reverse"): S.painted(rev), ("indicators", "indicators"): S.painted(ind), ("screen", "screen"): S.painted(screen)}
    if c.get("selector"): parts[("selector", "selector")] = S.painted(c["selector"]["parts"]); spec["selector"] = c["selector"]["at"]
    rim.name = "rim"; parts[("steering", "steering")] = S.painted([rim] + rest)
    for w in spec["wheels"]:
        y, sg = w["at"]; o = S.truck_wheel(0.55, 0.28, 1, dual=not w["steer"], front=w["steer"], face=c.get("rims", "rim_white"))
        for q in o: place(q, scale=(-1, 1, 1)) if sg < 0 else None; place(q, (sg * 1.07, y, 0.55))
        parts[("wheel", w["node"])] = S.painted(o)
    return parts


def _letters(H, t, sg, y):
    """Lays lettering on a side: it was written as if seen from +X."""
    if sg < 0:
        for v in t.data.vertices: v.co.y = 2 * y - v.co.y
    for v in t.data.vertices: v.co.x = sg * (H.side(v.co.z) + 0.002 + v.co.x)
    if sg < 0: pass
    return t
