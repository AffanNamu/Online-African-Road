"""Abuja: the capital's landmarks and its office types, interpreted from photographs and a free satellite picture (docs/ABUJA_CITY.md, references); dimensions are estimated from them. lmk_abuja_* interpret one named building's
outside; abuja_* are generic and serve every later city with government offices (Kaduna, Lokoja, Yola). No names, emblems or texts. Front (the road) at -Y, origin on the ground at the lot's centre, real metres."""
from __future__ import annotations
import math
from kano_kit.geo import Part
from transport_kit.common import prism_x, prism_y, circle_pts
from transport_kit.city import pane
from transport_kit import blocks as B
from transport_kit import surface as SB
from aro_blender import materials as AM
from . import patterns as PT
from .towers import slab, ledges, fins, roofscape, podium
from .worship import cross

SB.FLOOD.update({"lmk_abuja_national_mosque_a": 0.75, "lmk_abuja_christian_centre_a": 0.55, "lmk_abuja_national_assembly_a": 0.55, "lmk_abuja_city_gate_a": 0.8, "lmk_abuja_millennium_tower_a": 0.6, "abuja_stadium_bay_a": 0.4, "lmk_lagos_cathedral_marina_a": 0.45, "lmk_lagos_central_mosque_a": 0.6, "lmk_lagos_link_tower_a": 0.8})      # what the city lights up at night
REF = ["ABJ-01", "ABJ-02", "ABJ-03"]
for _k, _c in {"abuja_cream": (0.76, 0.68, 0.52), "abuja_white": (0.84, 0.83, 0.79), "abuja_stone": (0.70, 0.62, 0.50), "abuja_grey": (0.60, 0.59, 0.56)}.items():
    AM.LIBRARY.setdefault(_k, (_c, 0.85, 0.0, 0.0, "surface bake only: clean render or stone facing, " + _k)); SB.PATTERN[_k] = lambda X, c: SB._plaster(X, c, 5, 0.05, 0.03, 0.2, 0.2)
AM.LIBRARY.setdefault("roof_abuja_salmon", ((0.66, 0.40, 0.29), 0.6, 0.0, 0.0, "surface bake only: salmon sheet roofing of the Christian Centre")); SB.PATTERN["roof_abuja_salmon"] = lambda X, c: SB._sheet(X, c, 23, 0.25, 0.08)
AM.LIBRARY.setdefault("dome_assembly", ((0.10, 0.36, 0.22), 0.45, 0.0, 0.0, "surface bake only: green-sheeted dome")); SB.PATTERN["dome_assembly"] = lambda X, c: SB._dome(X, c, 61)
MIN = PT.style("fac_ministry", z0=4.4, sh=3.4, bay=3.6, win=(0.04, 0.96, 0.40, 0.86), panes=3, wall=(0.70, 0.60, 0.45), slab_col=(0.76, 0.67, 0.52), glass_dark=(0.05, 0.05, 0.05), glass_light=(0.28, 0.33, 0.36), ac=0.10, seed=43)
COURT = PT.style("fac_court", z0=4.4, sh=3.6, bay=3.0, win=(0.22, 0.78, 0.16, 0.86), panes=2, wall=(0.80, 0.78, 0.72), spandrel=(0.58, 0.56, 0.50), glass_dark=(0.05, 0.08, 0.10), glass_light=(0.32, 0.42, 0.48), seed=47)
QUAD = PT.style("fac_quad", z0=6.0, sh=3.6, bay=1.8, win=(0.06, 0.94, 0.10, 0.92), panes=1, wall=(0.46, 0.35, 0.25), slab_col=(0.58, 0.47, 0.35), slab=0.05, frame=(0.24, 0.17, 0.11), glass_dark=(0.10, 0.06, 0.03), glass_light=(0.52, 0.40, 0.28), margin=0.05, seed=53)
ASM = PT.style("fac_assembly", z0=1.6, sh=4.2, bay=3.2, win=(0.24, 0.76, 0.12, 0.88), panes=2, wall=(0.85, 0.84, 0.80), glass_dark=(0.05, 0.08, 0.09), glass_light=(0.30, 0.40, 0.44), seed=59)


def dome(p, cx, cy, z, r, rise, key, seg, rows, finial=True):
    q = [(math.cos(i * math.pi / 2 / rows), math.sin(i * math.pi / 2 / rows)) for i in range(rows + 1)]
    for a, b in zip(q, q[1:]): p.tube((cx, cy, z + a[1] * rise), (cx, cy, z + b[1] * rise), r * a[0], max(0.05, r * b[0]), seg, key, caps=(False, False), smooth=True)
    if finial: p.tube((cx, cy, z + rise - 0.1), (cx, cy, z + rise + r * 0.35), max(0.1, r * 0.03), 0.04, 6, "trim_gold", caps=(False, True))


def octagon(r, cx=0.0, cy=0.0): return circle_pts(r, 8, cx, cy, math.pi / 8)


def national_mosque_a(lod):
    """78 x 78 m: an eight-sided prayer hall behind close upright ribs, stepped once, a gold dome of 28 m on a windowed drum, small gold domes over the four porches, four free-standing minarets 76 m high with a gallery and a gold spire."""
    p = Part("nmosque"); C, S = "abuja_cream", "abuja_stone"; seg = (32, 16, 10)[lod]; R1, R2, h1, h2 = 31.0, 23.0, 14.0, 20.0
    p.prism(octagon(R1), 0.0, h1, C); p.prism(octagon(R2), h1, h2, C); p.tube((0, 0, h2), (0, 0, h2 + 3.4), 14.6, 14.6, seg, C, caps=(False, False)); dome(p, 0, 0, h2 + 3.4, 14.2, 14.8, "gold_dome", seg, (9, 5, 3)[lod], lod < 2)
    if lod < 2:
        for R, z0, z1, n, d in ((R1, 0.0, h1 + 1.2, 9, 0.9), (R2, h1, h2 + 0.9, 7, 0.7)):                       # the ribs: they are what the walls are made of when seen from the road
            pts = octagon(R)
            for i in range(8):
                (ax, ay), (bx, by) = pts[i], pts[(i + 1) % 8]; nx, ny = (by - ay), -(bx - ax); l = math.hypot(nx, ny); nx, ny = nx / l, ny / l; tx, ty = (bx - ax) / l, (by - ay) / l
                for k in range(0, n + 1, 1 if lod == 0 else 3):
                    t = k / n; x, y = ax + (bx - ax) * t, ay + (by - ay) * t; w = 0.55
                    q = [(x - tx * w - nx * 0.2, y - ty * w - ny * 0.2), (x + tx * w - nx * 0.2, y + ty * w - ny * 0.2), (x + tx * w + nx * d, y + ty * w + ny * d), (x - tx * w + nx * d, y - ty * w + ny * d)]
                    a = 0.5 * sum(q[j][0] * q[(j + 1) % 4][1] - q[(j + 1) % 4][0] * q[j][1] for j in range(4)); p.prism(q if a > 0 else q[::-1], z0, z1, S)
        ns = 24 if lod == 0 else 12
        for k in range(ns): a = 2 * math.pi * (k + 0.5) / ns; x, y = 14.7 * math.cos(a), 14.7 * math.sin(a); p.box(x - 0.55, y - 0.55, h2 + 0.4, x + 0.55, y + 0.55, h2 + 3.0, "glass_dark", skip=())
        p.tube((0, 0, h2 + 3.2), (0, 0, h2 + 3.8), 15.3, 15.0, seg, S)
    for (px, py) in ((0.0, -31.0), (0.0, 31.0), (-31.0, 0.0), (31.0, 0.0)):                                         # the porches with their own small domes
        p.box(px - 6.0, py - 6.0, 0.0, px + 6.0, py + 6.0, 9.0, C, skip=("bottom",)); dome(p, px, py, 9.0, 3.6, 3.8, "gold_dome", (16, 10, 6)[lod], (5, 3, 2)[lod], lod == 0)
        if lod < 2:
            f, at, c = ("-y", py - 6.0, px) if py < 0 else ("+y", py + 6.0, px) if py > 0 else ("-x", px - 6.0, py) if px < 0 else ("+x", px + 6.0, py)
            for a in (-3.8, 0.0, 3.8): pane(p, f, c + a, at, 0.1, 2.8, 6.8, "arch_abuja", 0.07)
    for sx in (-1, 1):
        for sy in (-1, 1):                                                                                          # the minarets
            x, y = sx * 34.5, sy * 34.5; n = (16, 8, 4)[lod]
            if lod == 2: p.tube((x, y, 0.0), (x, y, 62.0), 2.6, 1.7, n, C, caps=(False, False)); p.tube((x, y, 46.0), (x, y, 49.0), 3.5, 3.5, n, S); p.tube((x, y, 62.0), (x, y, 76.0), 1.9, 0.1, n, "gold_dome", caps=(False, True)); continue
            p.tube((x, y, 0.0), (x, y, 5.0), 3.4, 3.0, n, S, caps=(False, False)); p.tube((x, y, 5.0), (x, y, 46.0), 2.5, 2.1, n, C, caps=(False, False)); p.tube((x, y, 46.0), (x, y, 47.6), 2.1, 3.5, n, S, caps=(False, False)); p.tube((x, y, 47.6), (x, y, 49.0), 3.5, 3.5, n, S, caps=(False, True))
            p.tube((x, y, 49.0), (x, y, 62.0), 1.7, 1.5, n, C, caps=(False, False)); p.tube((x, y, 62.0), (x, y, 63.6), 1.5, 2.3, n, "gold_dome", caps=(False, True)); p.tube((x, y, 63.6), (x, y, 76.0), 1.5, 0.08, n, "gold_dome", caps=(False, True))
            if lod == 0:
                for k in range(8): a = 2 * math.pi * k / 8; p.box(x + 1.75 * math.cos(a) - 0.3, y + 1.75 * math.sin(a) - 0.3, 49.4, x + 1.75 * math.cos(a) + 0.3, y + 1.75 * math.sin(a) + 0.3, 53.0, "interior_dark", skip=())
                for z in (17.0, 31.0): p.tube((x, y, z), (x, y, z + 0.5), 2.62, 2.62, n, S)
    if lod == 0: B.steps(p, -8.0, 8.0, -38.6, 5)
    return p


def _arch_poly(w, h, n=6):
    """A pointed arch as a polygon (x, z), counter-clockwise, standing on z = 0."""
    s = h - w * 1.15; R = (w * w / 4 + (h - s) ** 2) / w; out = [(-w / 2, 0.0), (w / 2, 0.0)]; top = math.asin(min(1.0, (h - s) / R))
    right = [(w / 2 - R + R * math.cos(top * k / n), s + R * math.sin(top * k / n)) for k in range(n + 1)]; return out + right + [(-x, z) for x, z in reversed(right[:-1])]


def christian_centre_a(lod):
    """78 x 52 m: a nave whose salmon roof climbs from the low end to a tall pointed prow, a row of white pointed arches down each side, and beside it a cross-shaped tower of 76 m with a glazed eight-sided head under a cross."""
    p = Part("ncc"); W, D = "abuja_white", "abuja_grey"; cy = 8.0; xs = [-36.0, -14.0, 8.0, 30.0]; half = [13.0, 14.5, 16.0, 17.5]; eave = [7.0, 7.5, 8.0, 8.5]; ridge = [16.0, 20.0, 25.0, 32.0]
    for i in range(3):
        a, b = i, i + 1
        for s in (-1, 1):
            ya, yb = cy + s * half[a], cy + s * half[b]; p.face_n([(xs[a], ya, 0), (xs[b], yb, 0), (xs[b], yb, eave[b]), (xs[a], ya, eave[a])], W, (0, s, 0))
            oa, ob = cy + s * (half[a] + 0.8), cy + s * (half[b] + 0.8); p.face_n([(xs[a], oa, eave[a] - 0.3), (xs[b], ob, eave[b] - 0.3), (xs[b], cy, ridge[b]), (xs[a], cy, ridge[a])], "roof_abuja_salmon", (0, s, 1))
    p.face_n([(xs[0], cy - half[0], 0), (xs[0], cy + half[0], 0), (xs[0], cy + half[0], eave[0]), (xs[0], cy, ridge[0]), (xs[0], cy - half[0], eave[0])], W, (-1, 0, 0))
    e = 3; pr = 37.5                                                                                               # the prow: the roof runs forward to a point over the great window
    for s in (-1, 1): p.face_n([(xs[e], cy + s * (half[e] + 0.8), eave[e] - 0.3), (pr, cy, ridge[e] + 4.5), (xs[e], cy, ridge[e])], "roof_abuja_salmon", (0.2, s, 1)); p.face_n([(xs[e], cy + s * half[e], 0), (xs[e], cy + s * half[e], eave[e]), (xs[e] + 1.2, cy, ridge[e] + 0.6), (xs[e] + 1.2, cy, 0)], W, (1, 0, 0)); p.face_n([(xs[e], cy + s * (half[e] + 0.8), eave[e] - 0.3), (xs[e] + 1.2, cy, ridge[e] + 0.4), (pr, cy, ridge[e] + 4.5)], W, (0.6, s, -0.6))
    tx, ty, th = -6.0, -17.0, 60.0                                                                                 # the tower: two slabs crossing, a head that opens out
    p.box(tx - 4.6, ty - 2.0, 0.0, tx + 4.6, ty + 2.0, th, D, skip=("bottom",)); p.box(tx - 2.0, ty - 4.6, 0.0, tx + 2.0, ty + 4.6, th, D, skip=("bottom",))
    seg = 8; roll = math.pi / 8; p.tube((tx, ty, th - 4.0), (tx, ty, th), 4.7, 6.2, seg, D, caps=(True, False), smooth=False, roll=roll); p.tube((tx, ty, th), (tx, ty, th + 5.0), 6.2, 6.2, seg, "glass_dark", caps=(False, False), smooth=False, roll=roll); p.tube((tx, ty, th + 5.0), (tx, ty, th + 7.0), 6.5, 5.2, seg, D, caps=(True, True), smooth=False, roll=roll)
    if lod >= 2: p.box(tx - 0.2, ty - 0.2, th + 7, tx + 0.2, ty + 0.2, th + 16, "paint_white", skip=("bottom",)); return p
    cross(p, tx, ty, th + 7.0, 9.0, "paint_white", 0.4)
    arch = _arch_poly(6.6, 11.0, 6 if lod == 0 else 3); inner = _arch_poly(5.2, 9.6, 6 if lod == 0 else 3)
    for k in range(8):                                                                                             # the side arches stand out from the wall like a row of small gables
        x = xs[0] + 4.4 + 8.0 * k; t = (x - xs[0]) / (xs[3] - xs[0]); hw = half[0] + (half[3] - half[0]) * t
        for s in (-1, 1):
            y0 = cy + s * (hw + 1.6); ya, yb = min(y0, cy + s * (hw - 4.5)), max(y0, cy + s * (hw - 4.5)); prism_y(p, [(x + a, z) for a, z in arch], ya, yb, W)
            f = [(x + a, y0 + s * 0.06, z + 0.1) for a, z in inner]; p.face_n(f, "glass_ncc", (0, s, 0))
            if lod == 0:
                for a in (-1.3, 1.3): p.box(x + a - 0.09, y0, 0.1, x + a + 0.09, y0 + s * 0.14, 8.0, W, skip=())
                p.box(x - 2.6, y0, 4.4, x + 2.6, y0 + s * 0.14, 4.6, W, skip=())
    for s in (-1, 1):                                                                                              # the great window of the prow and the low end's own arch
        for k in range(4): a = 3.2 * k + 0.5; b = a + 2.7; h = lambda q: eave[3] + (ridge[3] - eave[3]) * (1 - q / half[3]) - 2.4; X = lambda q: xs[3] + 1.2 * (1 - q / half[3]) + 0.08; p.face_n([(X(a), cy + s * a, 1.0), (X(b), cy + s * b, 1.0), (X(b), cy + s * b, h(b)), (X(a), cy + s * a, h(a))], "glass_ncc", (1, 0, 0))
    f = [(xs[0] - 0.07, cy + a, z + 0.1) for a, z in _arch_poly(9.0, 11.5, 6)]; p.face_n(f, "glass_ncc", (-1, 0, 0))
    for z in range(8, 58, 6 if lod == 0 else 24): pane(p, "-y", tx, ty - 4.6, z, 1.0, 3.6, "glass_dark", 0.05); pane(p, "+y", tx, ty + 4.6, z, 1.0, 3.6, "glass_dark", 0.05)
    if lod == 0:
        for k in range(8): a = 2 * math.pi * k / 8 + roll; p.tube((tx + 6.25 * math.cos(a), ty + 6.25 * math.sin(a), th), (tx + 6.25 * math.cos(a), ty + 6.25 * math.sin(a), th + 5.0), 0.22, 0.22, 5, "abuja_white", caps=(False, False))
        B.paving(p, 16.0, -17.5, 37.0, -10.5); B.bays(p, 17.0, -17.0, 7)
    return p


AM.LIBRARY.setdefault("glass_ncc", ((0.20, 0.20, 0.16), 0.3, 0.0, 0.0, "surface bake only: coloured glass in yellow, green and red panes, dark from outside"))


def _stained(X, c, seed=71):
    P = X["P"]; a = np.floor(X["along"] / 0.42); z = np.floor(P[:, 2] / 0.55); r = SB.cell_hash(a, z, X["fid"], seed); pal = np.array([[0.40, 0.30, 0.07], [0.08, 0.20, 0.11], [0.30, 0.07, 0.05], [0.10, 0.12, 0.15]]); g = pal[np.minimum((r * 4).astype(int), 3)]
    lead = (np.abs((X["along"] / 0.42) % 1.0 - 0.5) > 0.45) | (np.abs((P[:, 2] / 0.55) % 1.0 - 0.5) > 0.46); return np.where(lead[:, None], np.array([0.05, 0.05, 0.05])[None, :], g), np.where(lead, 0.0, -0.02), np.where(lead, 0.3, 0.75)


import numpy as np                                                                                                 # noqa: E402
SB.PATTERN["glass_ncc"] = _stained
AM.LIBRARY.setdefault("arch_abuja", ((0.76, 0.68, 0.52), 0.5, 0.0, 0.0, "surface bake only: a round-headed opening in a cream wall")); SB.PATTERN["arch_abuja"] = lambda X, c: PT._round_arch(X, c, (0.76, 0.68, 0.52)); SB.WINDOWS.add("arch_abuja")


def national_assembly_a(lod):
    """78 x 46 m: a white five-storey block behind tall columns on a stepped base, a taller centre with a green dome of 24 m on a ring of columns, two end pavilions."""
    p = Part("assembly"); W = "abuja_white"; h = 1.6 + 4.2 * 5; slab(p, -36.0, -10.0, 36.0, 16.0, 0.0, h, ASM); slab(p, -14.0, -14.0, 14.0, 18.0, 0.0, h + 4.2, ASM); seg = (32, 16, 10)[lod]; zd = h + 4.2
    p.tube((0, 2, zd), (0, 2, zd + 5.4), 11.4, 11.4, seg, "glass_dark" if lod == 0 else W, caps=(False, False)); dome(p, 0, 2, zd + 6.2, 12.2, 11.5, "dome_assembly", seg, (9, 5, 3)[lod], lod < 2); p.tube((0, 2, zd + 5.4), (0, 2, zd + 6.4), 13.2, 12.8, seg, W)
    for sx in (-1, 1): p.box(sx * 36.0, -13.0, 0.0, sx * 28.0, 18.0, h + 2.0, ASM, skip=("bottom",))
    if lod >= 2: return p
    p.box(-37.0, -14.6, 0.0, 37.0, -10.0, 1.5, "pavement_grey", skip=("bottom",)); n = 14 if lod == 0 else 6
    p.box(-28.0, -13.4, h - 1.0, 28.0, -9.8, h + 0.6, W, skip=()); p.box(-14.6, -17.6, h + 2.6, 14.6, -13.8, h + 4.8, W, skip=())
    for sx in (-1, 1):
        for k in range(4 if lod == 0 else 2): x = sx * (15.8 + (12.0 / (4 if lod == 0 else 2)) * (k + 0.5)); p.tube((x, -12.8, 1.5), (x, -12.8, h - 1.0), 0.62, 0.55, 12 if lod == 0 else 6, W, caps=(False, False))
        p.box(sx * 36.6, -13.6, h + 2.0, sx * 27.4, 18.6, h + 2.7, W, skip=())
    for k in range(6): x = -12.5 + 5.0 * k; p.tube((x, -16.6, 1.0), (x, -16.6, h + 2.6), 0.85, 0.75, 14 if lod == 0 else 6, W, caps=(False, False))
    p.box(-14.6, -19.0, 0.0, 14.6, -14.0, 1.0, "pavement_grey", skip=("bottom",))
    for k in range(seg // 2): a = 2 * math.pi * k / (seg // 2); p.tube((12.1 * math.cos(a), 2 + 12.1 * math.sin(a), zd), (12.1 * math.cos(a), 2 + 12.1 * math.sin(a), zd + 5.4), 0.45, 0.45, 8 if lod == 0 else 4, W, caps=(False, False))
    if lod == 0:
        B.steps(p, -11.0, 11.0, -21.6, 6); roofscape(p, -28.0, -10.0, -14.0, 16.0, h, 1, W, plant=False); roofscape(p, 14.0, -10.0, 28.0, 16.0, h, 1, W, plant=False)
        for sx in (-1, 1): B.flagpole(p, sx * 20.0, -20.0, 12.0, lod)
    return p


def city_gate_a(lod):
    """33 x 9 m, 25 m high: two white pylons whose outer edges sweep up from a broad foot, a beam between them with a small arch under it, and a flag held on crossed stays above."""
    p = Part("gate"); W = "paint_white"; n = (22, 6, 2)[lod]; g = 6.3; top = 25.0
    edge = [(16.3 - 8.2 * (1 - (1 - t) ** 2.6), 15.0 * t) for t in [k / n for k in range(n + 1)]]                    # the swept outer edge up to 15 m
    for s in (-1, 1):
        prof = [(s * g, 0.0)] + [(s * x, z) for x, z in edge] + [(s * 8.0, top), (s * g, top)]
        if s < 0: prof = prof[::-1]
        prism_y(p, prof, -3.0, 3.0, W)
    if lod == 2: p.box(-g, -2.2, 11.0, g, 2.2, 14.4, W, skip=("left", "right")); return p
    m = 16 if lod == 0 else 4; prism_y(p, [(-g - 0.2, 11.0)] + [(-3.0 * math.cos(math.pi * k / m), 11.0 + 1.5 * math.sin(math.pi * k / m)) for k in range(m + 1)] + [(g + 0.2, 11.0), (g + 0.2, 14.4), (-g - 0.2, 14.4)], -2.2, 2.2, W)
    if lod == 0:
        for k in range(13): p.box(-6.0 + k - 0.12, -2.35, 13.0, -6.0 + k + 0.12, -2.2, 14.0, "trim_gold", skip=("back",))
        for s in (-1, 1): p.box(s * g, -3.15, 0.0, s * (g + 0.5), 3.15, 11.0, W, skip=("bottom",)); p.box(s * 8.05, -2.4, 15.5, s * 8.2, 2.4, 24.5, "abuja_grey", skip=())
        for x in (-19.0, -13.5, 13.5, 19.0): B.flagpole(p, x * 0.85, -4.7, 9.0, lod)
    if lod < 2:
        for s in (-1, 1):
            p.tube((s * g, 0.0, 14.4), (-s * 0.0, 0.0, 19.4), 0.07, 0.07, 4, "metal_galvanised", caps=(False, False)); p.tube((s * g, 0.0, 24.4), (0.0, 0.0, 19.4), 0.07, 0.07, 4, "metal_galvanised", caps=(False, False))
            for y in (-1, 1): p.box(s * g - s * 0.02, y * 3.02, 0.0, s * 14.0, y * 3.06, 0.6, "concrete_dark", skip=())
        for k, key in ((-1, "flag_green"), (0, "paint_white"), (1, "flag_green")): p.box(k * 0.9 - 0.45, -0.05, 18.4, k * 0.9 + 0.45, 0.05, 20.4, key, skip=())
        prism_x(p, [(-5.4, 0.0), (5.4, 0.0), (4.4, 0.5), (-4.4, 0.5)], -17.4, 17.4, "pavement_grey")
    return p


AM.LIBRARY.setdefault("flag_green", ((0.02, 0.36, 0.17), 0.8, 0.0, 0.0, "surface bake only: the green of the flag"))
SB.PATTERN["flag_green"] = lambda X, c: SB._plaster(X, c, 5, 0.03, 0.02, 0.1, 0.1)


def millennium_tower_a(lod):
    """44 x 40 m foot, 168 m high: three slender concrete columns that lean together, a round observation deck two thirds up, steel sails between them, a low glazed pyramid beside the foot."""
    p = Part("millennium"); C = "abuja_grey"; n = 20 if lod == 0 else 6 if lod == 1 else 2; H = (168.0, 150.0, 138.0)
    for k in range(3):
        a = math.pi / 2 + 2 * math.pi * k / 3; rings = []
        for i in range(n + 1):
            t = i / n; z = H[k] * t; r = 4.0 + 11.0 * (1 - t) ** 2.4; w = 3.0 * (1 - t) + 1.0 * t; u, v = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a)); c = (r * u[0], r * u[1])
            rings.append([(c[0] + w * (du * u[0] + dv * v[0]), c[1] + w * (du * u[1] + dv * v[1]), z) for du, dv in ((1.0, -0.55), (1.0, 0.55), (-1.0, 0.55), (-1.0, -0.55))])
        p.ring_tube(rings, C, smooth=False)
        if lod < 2:
            b = a + 2 * math.pi / 3                                                                                # a steel sail between two columns above the deck
            for i in range(12 if lod == 0 else 3): z = 114.0 + 2.2 * i * (1 if lod == 0 else 4); r = 4.5 - 0.03 * i; p.tube((r * math.cos(a), r * math.sin(a), z), (r * math.cos(b), r * math.sin(b), z), 0.28, 0.28, 5, "metal_galvanised", caps=(False, False))
    seg = (32, 14, 6)[lod]; p.tube((0, 0, 100.0), (0, 0, 103.0), 5.0, 12.5, seg, C, caps=(True, False)); p.tube((0, 0, 103.0), (0, 0, 106.5), 12.5, 12.5, seg, "glass_dark", caps=(False, False)); p.tube((0, 0, 106.5), (0, 0, 108.5), 13.2, 10.0, seg, "abuja_white", caps=(True, True))
    if lod == 2: return p
    p.tube((0, 0, 0.0), (0, 0, 100.0), 1.7, 1.5, 12 if lod == 0 else 5, C, caps=(False, False))
    B.paving(p, -21.0, -19.0, 21.0, 19.0, h=0.12)
    if lod < 2:
        q = [(11.0, -17.0), (20.0, -17.0), (20.0, -8.0), (11.0, -8.0)]; ap = (15.5, -12.5, 8.5)
        for i in range(4): (x0, y0), (x1, y1) = q[i], q[(i + 1) % 4]; m = ((x0 + x1) / 2 - 15.5, (y0 + y1) / 2 + 12.5, 1.0); p.face_n([(x0, y0, 0.1), (x1, y1, 0.1), ap], "glass", m)
    return p


def ministry_a(lod):
    """A ten-storey federal office slab, 72 x 18 m, 41 m: brown and cream bands from end to end, stair shafts standing out, a deep ground-floor porch. The type that lines Shehu Shagari Way."""
    p = Part("ministry"); x0, x1, y0, y1, n = -36.0, 36.0, -6.0, 9.0, 10; zt = 4.4 + 3.4 * n; slab(p, x0, y0, x1, y1, 0.0, zt, MIN)
    for x in (-24.0, 0.0, 24.0): p.box(x - 2.6, y0 - 1.6, 0.0, x + 2.6, (y0 + 0.5) if lod < 2 else y1 + 1.6, zt + 2.6, "abuja_stone", skip=("bottom",))
    if lod >= 2: return p
    for x in (-24.0, 0.0, 24.0): p.box(x - 2.6, y1 - 0.5, 0.0, x + 2.6, y1 + 1.6, zt + 2.6, "abuja_stone", skip=("bottom",))
    ledges(p, x0, y0, x1, y1, 4.4, 3.4, n, 0.7, 0.34, "abuja_cream", every=1 if lod == 0 else 3)
    for x in (x0, x1): p.box(x - 0.5, y0 - 0.9, 0.0, x + 0.5, y1 + 0.9, zt + 1.2, "abuja_stone", skip=("bottom",))
    podium(p, -20.0, y0 - 5.5, 20.0, y0 - 1.0, 4.4, lod, "abuja_cream", glass="glass_dark"); roofscape(p, x0, y0, x1, y1, zt, lod, "abuja_cream")
    if lod == 0:
        for x in (-24.0, 0.0, 24.0):
            for k in range(n): pane(p, "-y", x, y0 - 1.6, 5.4 + 3.4 * k, 1.5, 1.7, "glass_dark", 0.05)
        for k in range(11):                                                                                        # upright sun blades between the shafts
            for x in (-35.0 + 0.8 * k, -20.5 + 1.75 * k, 3.4 + 1.75 * k, 27.4 + 0.8 * k): p.box(x - 0.09, y0 - 0.62, 4.4, x + 0.09, y0, zt, "abuja_cream", skip=("back", "bottom", "top"))
    return p


def ministry_b(lod):
    """A six-storey office round a courtyard, 46 x 42 m, 26 m: white piers and set-back windows, a tall porch, planting."""
    p = Part("court"); x0, x1, y0, y1, n = -23.0, 23.0, -16.0, 20.0, 6; zt = 4.4 + 3.6 * n; w = 12.0
    slab(p, x0, y0, x1, y0 + w, 0.0, zt, COURT); slab(p, x0, y1 - w, x1, y1, 0.0, zt, COURT); slab(p, x0, y0 + w - 0.1, x0 + w, y1 - w + 0.1, 0.0, zt - 0.05, COURT); slab(p, x1 - w, y0 + w - 0.1, x1, y1 - w + 0.1, 0.0, zt - 0.05, COURT)
    if lod >= 2: return p
    for f, at, a0, a1 in (("-y", y0, x0, x1), ("+y", y1, x0, x1), ("-x", x0, y0, y1), ("+x", x1, y0, y1)): fins(p, f, a0, a1, at, 0.0 if f != "-y" else 4.4, zt + 0.6, 6.0 if lod == 0 else 12.0, 0.9, 0.8, "abuja_white")
    for (a, b, c, d) in ((x0 - 1.0, y0 - 1.0, x1 + 1.0, y0 + 0.4), (x0 - 1.0, y1 - 0.4, x1 + 1.0, y1 + 1.0), (x0 - 1.0, y0 + 0.4, x0 + 0.4, y1 - 0.4), (x1 - 0.4, y0 + 0.4, x1 + 1.0, y1 - 0.4)): p.box(a, b, zt, c, d, zt + 1.3, "abuja_white", skip=())
    podium(p, -8.0, y0 - 4.5, 8.0, y0, 8.0, lod, "abuja_white", glass="glass")
    if lod == 0:
        roofscape(p, x0 + 2, y1 - w + 1, x1 - 2, y1 - 1, zt, lod, "abuja_white")
        for sx in (-1, 1): B.planter(p, *( (10.0, y0 - 4.5, 22.0, y0 - 3.0) if sx > 0 else (-22.0, y0 - 4.5, -10.0, y0 - 3.0) ), lod, seed=3 + sx, lights=2)
    return p


def tower_quad_a(lod):
    """Four fourteen-storey towers of brown glass joined at a glazed core, 66 x 46 m, 58 m: the oil company's type on Herbert Macaulay Way (generic)."""
    p = Part("quad"); n = 14; zt = 6.0 + 3.6 * n
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = sorted((sx * 9.0, sx * 31.0)); y0, y1 = sorted((sy * 5.0 + 3.0, sy * 20.0 + 3.0)); slab(p, x0, y0, x1, y1, 0.0, zt, QUAD)
            if lod < 2:
                ledges(p, x0, y0, x1, y1, 6.0, 3.6, n, 0.3, 0.5, "abuja_stone", every=1 if lod == 0 else 4)
                for x in (x0, x1):
                    for y in (y0, y1): p.box(x - 0.9, y - 0.9, 0.0, x + 0.9, y + 0.9, zt + 1.2, "abuja_stone", skip=("bottom",))
                roofscape(p, x0, y0, x1, y1, zt, 1, "abuja_stone")
    p.box(-9.0, -7.0, 0.0, 9.0, 13.0, zt - 7.0, "fac_blue" if lod < 2 else QUAD, skip=("bottom",)); p.box(-31.0, -2.0, 6.0, 31.0, 8.0, 24.0, QUAD, skip=())
    if lod < 2: podium(p, -18.0, -23.0, 18.0, -17.0, 6.0, lod, "abuja_stone", glass="glass"); p.tube((0, -6.9, zt - 7.0), (0, 12.9, zt - 7.0), 9.0, 9.0, 24 if lod == 0 else 12, "glass_dark", caps=(True, True))
    return p


SEG = 12


def stadium_bay_a(lod):
    """One twelfth of a stadium of 60,000 seats (outer radius 136 m): raked tiers, a colonnade outside, a white roof on raking masts. Twelve stand in a ring; the asset's origin is the middle of its outer edge, front outward."""
    p = Part("bay"); a = math.pi / SEG; Ro = 136.0; n = (4, 2, 1)[lod]; ang = [-a + 2 * a * k / n for k in range(n + 1)]
    P = lambda r, t, z: (r * math.sin(t), Ro - r * math.cos(t), z)                                                    # -Y is outward
    def sweep(prof, key, up=None, caps=True):
        """A closed profile (r, z), counter-clockwise with r to the right, swept through the segment."""
        m = len(prof)
        for i in range(n):
            for j in range(m):
                (r0, z0), (r1, z1) = prof[j], prof[(j + 1) % m]; nr, nz = (z1 - z0), -(r1 - r0); t = (ang[i] + ang[i + 1]) / 2
                p.face_n([P(r0, ang[i], z0), P(r0, ang[i + 1], z0), P(r1, ang[i + 1], z1), P(r1, ang[i], z1)], key, (nr * math.sin(t), -nr * math.cos(t), nz))
        if caps:
            for t, s in ((ang[0], -1), (ang[-1], 1)): p.face_n([P(r, t, z) for r, z in prof], key, (s * math.cos(t), s * math.sin(t), 0))
    sweep([(72.0, 0.0), (72.0, 2.2), (98.0, 12.0), (98.0, 0.0)][::-1], "seats_green"); sweep([(101.0, 0.0), (101.0, 14.5), (126.0, 30.0), (128.0, 30.0), (128.0, 0.0)][::-1], "seats_green" if lod < 2 else "abuja_white")
    sweep([(90.0, 40.0), (134.0, 35.0), (136.0, 35.6), (136.0, 36.6), (90.0, 41.0)], "paint_white")
    if lod >= 2: return p
    sweep([(128.0, 0.0), (128.5, 0.0), (128.5, 30.2), (128.0, 30.2)], "abuja_cream", caps=False)
    for z0, z1 in ((7.0, 8.2), (15.0, 16.2), (23.0, 24.2), (29.4, 31.4)): sweep([(128.0, z0), (132.0, z0), (132.0, z1), (128.0, z1)], "abuja_white")
    k = 5 if lod == 0 else 3
    for i in range(k):
        t = -a + 2 * a * (i + 0.5) / k; q = lambda r, z: P(r, t, z); p.tube(q(133.2, 0.0), q(133.2, 35.4), 0.9, 0.7, 8 if lod == 0 else 5, "abuja_white", caps=(False, False)); p.tube(q(127.0, 30.0), q(112.0, 37.6), 0.5, 0.4, 5, "abuja_white", caps=(False, False))
        if lod == 0: p.tube(q(134.0, 35.0), q(129.0, 47.0), 0.45, 0.35, 6, "paint_white", caps=(True, True)); p.tube(q(129.0, 47.0), q(92.0, 41.0), 0.12, 0.12, 4, "metal_galvanised", caps=(False, False)); p.tube(q(129.0, 47.0), q(135.6, 36.2), 0.12, 0.12, 4, "metal_galvanised", caps=(False, False))
    if lod == 0:
        for i in range(4): t = -a + 2 * a * (i + 0.5) / 4; c = P(128.6, t, 0); u = (math.cos(t), math.sin(t)); [p.face_n([(c[0] + u[0] * s, c[1] + u[1] * s, z) for s, z in ((-6.4, a), (6.4, a), (6.4, b), (-6.4, b))], "interior_dark", (math.sin(t), -math.cos(t), 0)) for a, b in ((0.1, 6.0), (10.2, 14.0), (18.2, 22.0), (25.4, 28.4))]
    return p


AM.LIBRARY.setdefault("seats_green", ((0.20, 0.42, 0.30), 0.7, 0.0, 0.0, "surface bake only: rows of green and white seats"))


def _seats(X, c, seed=5):
    P = X["P"]; row = (P[:, 2] / 0.42) % 1.0; block = SB.cell_hash(np.floor(X["along"] / 9.0), np.floor(P[:, 2] / 6.0), 1, seed); g = np.where((block > 0.72)[:, None], np.array([0.72, 0.72, 0.68])[None, :], np.array([0.12, 0.36, 0.23])[None, :])
    step = np.abs((X["along"] / 9.0) % 1.0 - 0.5) > 0.44; g = np.where(step[:, None], np.array([0.50, 0.49, 0.46])[None, :], g); return g * (0.62 + 0.46 * (row > 0.4))[:, None], 0.03 * (row > 0.4), np.full(len(row), 0.3)


SB.PATTERN["seats_green"] = _seats
