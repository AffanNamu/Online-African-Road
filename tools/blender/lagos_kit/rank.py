"""What stands along the kerbs of Lagos besides the traders (LAG-03, generic, no names or brands): yellow minibuses with two black stripes waiting for passengers, painted lock-up kiosks, coconut palms.
Long side along the road, front (the road) at -Y."""
from __future__ import annotations
import math
from kano_kit.geo import Part
from aro_blender import materials as AM
from transport_kit import surface as SB
from transport_kit import family_k as FK
from transport_kit.family_k import prism_y

for _k, _c, _p in (("danfo_yellow", (0.86, 0.60, 0.06), SB._painted_metal), ("danfo_black", (0.05, 0.05, 0.05), SB._painted_metal), ("kiosk_blue", (0.12, 0.30, 0.52), SB._painted_metal), ("kiosk_green", (0.10, 0.38, 0.24), SB._painted_metal),
                   ("kiosk_red", (0.60, 0.12, 0.10), SB._painted_metal), ("palm_leaf", (0.17, 0.31, 0.08), SB._foliage), ("palm_leaf_dry", (0.45, 0.37, 0.16), SB._foliage)):
    AM.LIBRARY.setdefault(_k, (_c, 0.75, 0.0, 0.0, "surface bake only: Lagos street furniture")); SB.PATTERN.setdefault(_k, _p)
YEL, BLK, GAL, GLS = "danfo_yellow", "danfo_black", "metal_galvanised", "glass_dark"
L, W, H = 4.55, 1.78, 1.98


def danfo(p, cx, lod, rack):
    """A forward-control minibus, nose towards +x: a rounded box on four wheels, a raked windscreen, side windows, the two black stripes, a roof rack with a load."""
    hl, hw = L / 2, W / 2
    side = [(-hl, 0.34), (hl - 0.06, 0.34), (hl, 0.62), (hl - 0.05, 0.98), (hl - 0.50, 1.72), (hl - 0.72, H - 0.06), (hl - 0.95, H), (-hl + 0.18, H), (-hl + 0.03, H - 0.12), (-hl - 0.03, 1.0)]
    if lod == 2: side = [side[i] for i in (0, 1, 3, 6, 7)]
    prism_y(p, [(cx + x, z) for x, z in side], -hw, hw, YEL)
    if lod == 2: p.box(cx - hl + 0.25, -hw - 0.02, 1.16, cx + hl - 0.7, hw + 0.02, 1.64, GLS, skip=("bottom", "top")); p.box(cx - hl, -hw - 0.02, 0.80, cx + hl - 0.1, hw + 0.02, 0.96, BLK, skip=("bottom", "top")); return
    for z0, z1 in ((0.74, 0.83), (0.90, 0.99)): p.box(cx - hl - 0.01, -hw - 0.012, z0, cx + hl - 0.10, hw + 0.012, z1, BLK, skip=("bottom", "top"))
    for s in (-1, 1):                                                                       # side windows, three a side, and the cab window
        for x0, x1 in ((-2.0, -1.12), (-1.04, -0.12), (-0.04, 0.88)): y = s * (hw + 0.012); q = [(cx + x0, y, 1.14), (cx + x1, y, 1.14), (cx + x1, y, 1.66), (cx + x0, y, 1.66)]; p.face(q if s < 0 else q[::-1], GLS)
        y = s * (hw + 0.012); q = [(cx + 0.98, y, 1.14), (cx + 1.95, y, 1.10), (cx + 1.66, y, 1.66), (cx + 0.98, y, 1.66)]; p.face(q if s < 0 else q[::-1], GLS)
    # windscreen on the raked nose, and the rear window
    f = lambda t: (cx + hl - 0.05 - 0.45 * t + 0.014, 0.98 + 0.74 * t + 0.008)
    (xa, za), (xb, zb) = f(0.10), f(0.92); p.face([(xa, -hw + 0.12, za), (xa, hw - 0.12, za), (xb, hw - 0.17, zb), (xb, -hw + 0.17, zb)], GLS)
    xr = cx - hl - 0.035; p.face([(xr, hw - 0.18, 1.18), (xr, -hw + 0.18, 1.18), (xr + 0.04, -hw + 0.2, 1.68), (xr + 0.04, hw - 0.2, 1.68)], GLS)
    seg = 12 if lod == 0 else 6
    for wx in (cx - 1.42, cx + 1.40):
        for y0, y1 in ((-hw - 0.02, -hw + 0.2), (hw - 0.2, hw + 0.02)): p.tube((wx, y0, 0.31), (wx, y1, 0.31), 0.31, 0.31, seg, "rubber")
        if lod == 0:
            for y0, y1 in ((-hw - 0.035, -hw - 0.02), (hw + 0.02, hw + 0.035)): p.tube((wx, y0, 0.31), (wx, y1, 0.31), 0.17, 0.17, 8, GAL)
    p.box(cx + hl - 0.03, -hw + 0.04, 0.36, cx + hl + 0.09, hw - 0.04, 0.50, GAL); p.box(cx - hl - 0.1, -hw + 0.04, 0.38, cx - hl + 0.02, hw - 0.04, 0.50, GAL)          # bumpers
    if lod == 0:
        for y in (-hw + 0.26, hw - 0.26): p.box(cx + hl - 0.02, y - 0.13, 0.60, cx + hl + 0.02, y + 0.13, 0.80, "umb_white"); p.box(cx - hl - 0.05, y - 0.08, 0.62, cx - hl, y + 0.08, 0.86, "paint_red")
        p.box(cx + hl - 0.02, -0.42, 0.62, cx + hl + 0.015, 0.42, 0.74, BLK)
        for s in (-1, 1): p.box(cx + 1.62, s * (hw + 0.13) - 0.05, 1.18, cx + 1.70, s * (hw + 0.13) + 0.05, 1.42, BLK); p.box(cx + 0.90, s * (hw + 0.006) - 0.008, 0.40, cx + 0.925, s * (hw + 0.006) + 0.008, 1.70, BLK)
    if rack:                                                                                 # a roof rack with sacks, jerrycans and a spare wheel
        for y in (-0.62, 0.62): p.box(cx - 1.7, y - 0.02, H + 0.10, cx + 0.8, y + 0.02, H + 0.14, GAL)
        for x in ((-1.7, -0.9, -0.05, 0.78) if lod == 0 else (-1.7, 0.78)): p.box(cx + x - 0.02, -0.64, H - 0.01, cx + x + 0.02, 0.64, H + 0.12, GAL)
        for k, (x, y, r, key) in enumerate(((-1.25, -0.2, 0.36, "burlap"), (-0.55, 0.22, 0.33, "tarp_olive"), (0.2, -0.05, 0.34, "burlap"))): p.blob((cx + x, y, H + 0.32), (r * 1.1, r, 0.24), key, subdiv=0 if lod else 1, jitter=0.12, seed=k + 3)


def danfo_rank_a(lod):
    p = Part("rank")
    for k, (x, rack) in enumerate(((-5.3, False), (0.05, True), (5.4, False))): danfo(p, x, lod, rack)
    return p


def keke_row_a(lod):
    """Three tricycle taxis waiting nose to tail along the kerb (the tricycle of family K): 1.4 m deep, so the walkway stays free, where the 12 x 9 m rank with its canopy needs a lot of its own."""
    p = Part("keke_row")
    for y in (-3.5, 0.0, 3.5): FK._keke(p, 0.0, y, max(lod, 1) if y else lod)                 # the one in the middle in full detail, the budget of a kerbside prop
    for v in p.bm.verts: v.co.x, v.co.y = -v.co.y, v.co.x                                   # they are built facing the road (-Y); in a row they face along it (+X)
    p.bm.normal_update(); return p


def kiosks_a(lod):
    """Three lock-up kiosks of painted sheet steel side by side, one with its flap open over a counter of goods, a bench and a bucket in front."""
    p = Part("kiosks")
    for k, (x0, x1, h, key, open_) in enumerate(((-4.6, -2.2, 2.35, "kiosk_blue", True), (-1.9, 0.9, 2.55, "danfo_yellow", False), (1.2, 4.4, 2.4, "kiosk_green", True))):
        p.box(x0, -0.75, 0.12, x1, 0.95, h, key, skip=("bottom",)); prism_y(p, [(x0 - 0.12, h), (x1 + 0.12, h), (x1 + 0.12, h + 0.05), (x0 - 0.12, h + 0.05)], -1.0, 1.05, "roof_zinc_rust")
        if lod == 2: continue
        for x in (x0 + 0.1, x1 - 0.1): p.box(x - 0.1, -0.7, 0.0, x + 0.1, 0.9, 0.12, "concrete")
        a, b = x0 + 0.25, x1 - 0.25; p.box(a, -0.80, 1.0, b, -0.752, 1.9, "interior_dark" if open_ else "shutter_steel")
        if open_:
            for q in ([(a, -0.78, 1.95), (b, -0.78, 1.95), (b, -1.55, 2.12), (a, -1.55, 2.12)],): p.face(q, key); p.face([(x, y, z - 0.02) for x, y, z in q[::-1]], GAL)
            p.box(a, -1.05, 0.94, b, -0.75, 1.0, "wood_door")
            if lod == 0:
                n = 6
                for i in range(n): gx = a + (b - a) * (i + 0.5) / n; p.box(gx - 0.13, -1.0, 1.0, gx + 0.13, -0.80, 1.0 + 0.16 + 0.10 * ((i * 3 + k) % 3), ("umb_red", "umb_white", "umb_yellow", "umb_blue", "umb_green")[(i * 2 + k) % 5])
                for r in range(2):
                    for i in range(n): gx = a + (b - a) * (i + 0.5) / n; p.box(gx - 0.12, -0.835, 1.30 + 0.28 * r, gx + 0.12, -0.80, 1.50 + 0.28 * r, ("umb_pink", "umb_yellow", "umb_green", "umb_white", "umb_red")[(i + r * 2 + k) % 5])
                for x in (a + 0.02, b - 0.02): p.tube((x, -0.80, 1.35), (x, -1.52, 2.10), 0.012, 0.012, 3, GAL)
        elif lod == 0: p.box((a + b) / 2 - 0.06, -0.84, 1.40, (a + b) / 2 + 0.06, -0.80, 1.52, BLK)
    if lod < 2: p.box(-1.7, -1.35, 0.40, 0.2, -1.05, 0.46, "wood_door"); p.box(-1.6, -1.3, 0.0, -1.5, -1.1, 0.40, "wood_door"); p.box(0.0, -1.3, 0.0, 0.1, -1.1, 0.40, "wood_door")
    if lod == 0: p.tube((0.6, -1.2, 0.0), (0.6, -1.2, 0.34), 0.14, 0.17, 8, "umb_blue"); p.tube((1.02, -1.15, 0.0), (1.02, -1.15, 0.34), 0.14, 0.17, 8, "umb_white")
    return p


def palm(lod, height, lean, seed, fronds):
    """A coconut palm: a ringed trunk that leans and swells at the foot, long arching fronds of leaflets, a few dead ones hanging, nuts."""
    p = Part("palm"); n = (9, 5, 3)[lod]; c = lambda t: (lean * t * t, 0.12 * lean * math.sin(3 * t), height * t)
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n; r = lambda t: 0.13 + 0.17 * (1 - t) ** 6 + 0.03 * (1 - t); p.tube(c(t0), c(t1), r(t0) * 1.0, r(t1) * (1.06 if lod == 0 else 1.0), (9, 6, 4)[lod], "bark", caps=(i == 0, False))
    top = c(1.0); m = fronds if lod == 0 else fronds * 2 // 3 if lod == 1 else 7; k = (7, 4, 3)[lod]
    for f in range(m):
        h = (f * 0.618034 + seed * 0.13) % 1.0; ring = f / max(1, m - 1); az = 2 * math.pi * ((f * 0.381966 + seed * 0.21) % 1.0); up = 1.05 - 1.55 * ring; ln = height * 0.09 + 3.0 + 0.6 * h; dead = ring > 0.9 and lod < 2; key = "palm_leaf_dry" if dead else "palm_leaf"
        pts = []
        for j in range(k + 1):                                                               # the rib: rises, then bends over under its own weight
            t = j / k; a = up - (1.75 - 0.35 * ring) * t; prev = pts[-1] if pts else (0.12, 0.0); st = ln / k if j else 0.0; pts.append((prev[0] + math.cos(a) * st, prev[1] + math.sin(a) * st))
        ux, uy = math.cos(az), math.sin(az); P = lambda q, s, d: (top[0] + ux * q[0] - uy * s, top[1] + uy * q[0] + ux * s, top[2] + q[1] - d)
        wide = lambda t: (0.08 + 0.50 * math.sin(math.pi * min(1.0, 0.12 + 0.88 * t)) ** 0.7) * (1.0 if not dead else 0.6)
        for j in range(k):
            t0, t1 = j / k, (j + 1) / k; w0, w1 = wide(t0), wide(t1) if j < k - 1 else 0.04
            for s in (-1, 1):                                                                # leaflets on each side hang from the rib: a saw edge close by, a plain strip far off
                if lod == 0:
                    mid = [(pts[j][0] + pts[j + 1][0]) / 2, (pts[j][1] + pts[j + 1][1]) / 2]; wm = (w0 + w1) / 2
                    quads = [[P(pts[j], 0, 0), P(mid, 0, 0), P([mid[0] + 0.10, mid[1] - 0.04], s * wm, wm * 0.62), P([pts[j][0] + 0.16, pts[j][1] - 0.02], s * w0 * 0.72, w0 * 0.42)], [P(mid, 0, 0), P(pts[j + 1], 0, 0), P([pts[j + 1][0] + 0.10, pts[j + 1][1] - 0.04], s * w1, w1 * 0.62), P([mid[0] + 0.16, mid[1] - 0.02], s * wm * 0.72, wm * 0.42)]]
                else: quads = [[P(pts[j], 0, 0), P(pts[j + 1], 0, 0), P(pts[j + 1], s * w1, w1 * 0.6), P(pts[j], s * w0, w0 * 0.6)]]
                for q in quads: p.face(q, key); p.face([(x, y, z - 0.012) for x, y, z in q[::-1]], key)
    if lod == 0:
        for i in range(6): a = i * 1.05 + seed; p.blob((top[0] + 0.24 * math.cos(a), top[1] + 0.24 * math.sin(a), top[2] - 0.22), (0.13, 0.13, 0.16), "plaster_ochre" if i % 3 == 0 else "palm_leaf", subdiv=0, seed=i)
    return p


def palm_a(lod): return palm(lod, 9.6, 1.5, 1, 22)
def palm_b(lod): return palm(lod, 7.2, -0.7, 4, 20)
