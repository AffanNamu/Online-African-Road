"""Ibadan: the white hall with its great columns on the hill of the old town, and the tall cream office tower at Dugbe, interpreted from their published descriptions (docs/IBADAN_CITY.md, IBA-02); shapes and dimensions are my own estimate, no photograph is copied and no names stand on them.
Front (the road) at -Y, origin on the ground at the lot's centre, real metres."""
from __future__ import annotations
import math
from kano_kit.geo import Part
from transport_kit.city import pane
from transport_kit import blocks as B
from transport_kit import surface as SB
from aro_blender import materials as AM
from . import patterns as PT
from .towers import slab, fins, podium, mast
from .lokoja import hip, prism_y, RUST

REF = ["IBA-02"]
AM.LIBRARY.setdefault("ibadan_white", ((0.86, 0.84, 0.78), 0.85, 0.0, 0.0, "surface bake only: weathered white render of the hall")); SB.PATTERN["ibadan_white"] = lambda X, c: SB._plaster(X, c, 7, 0.09, 0.05, 0.35, 0.3)
AM.LIBRARY.setdefault("ibadan_stone", ((0.55, 0.47, 0.38), 0.9, 0.0, 0.0, "surface bake only: brown stone of the hall's terrace")); SB.PATTERN["ibadan_stone"] = lambda X, c: SB._plaster(X, c, 11, 0.12, 0.08, 0.5, 0.5)
AM.LIBRARY.setdefault("ibadan_grass", ((0.30, 0.38, 0.16), 0.95, 0.0, 0.0, "surface bake only: the grass of the terrace")); SB.PATTERN["ibadan_grass"] = lambda X, c: SB._plaster(X, c, 13, 0.16, 0.10, 0.0, 0.0)
CREAM = PT.style("fac_ibadan_cream", z0=6.4, sh=3.7, bay=2.6, win=(0.16, 0.84, 0.24, 0.80), panes=2, wall=(0.84, 0.78, 0.64), spandrel=(0.58, 0.47, 0.34), glass_dark=(0.07, 0.09, 0.09), glass_light=(0.36, 0.44, 0.44), seed=79)
W, ST, GR = "ibadan_white", "ibadan_stone", "ibadan_grass"


def mapo_hall_a(lod):
    """54 x 42 m: a white hall under a low tiled roof on two green terraces, with a portico of six great round columns and a triangular gable, and a broad flight of steps up from the street."""
    p = Part("mapo"); a, b = 1.9, 3.8
    p.box(-27.0, -14.0, 0.0, 27.0, 20.0, a, ST, skip=("bottom", "top")); p.face([(-27.0, -14.0, a), (27.0, -14.0, a), (27.0, 20.0, a), (-27.0, 20.0, a)], GR)
    p.box(-23.0, -11.0, a, 23.0, 17.5, b, ST, skip=("bottom", "top")); p.face([(-23.0, -11.0, b), (23.0, -11.0, b), (23.0, 17.5, b), (-23.0, 17.5, b)], "concrete")
    p.box(-19.0, -3.5, b, 19.0, 15.0, b + 9.2, W, skip=("bottom",)); hip(p, -19.0, -3.5, 19.0, 15.0, b + 9.2, 4.4, RUST, 0.7, max(lod, 1))
    n = 24 if lod == 0 else 8 if lod == 1 else 0
    if n:
        for k in range(n): y = -20.6 + 9.6 * k / n; p.box(-7.5, y, 0.0 if lod else max(0.0, b * (k + 1) / n - 0.5), 7.5, y + 9.6 / n + 0.02, b * (k + 1) / n, "concrete", skip=("bottom",))
    else: p.face([(-7.5, -20.6, 0.0), (7.5, -20.6, 0.0), (7.5, -11.0, b), (-7.5, -11.0, b)], "concrete")
    c, top = b + 0.35, b + 8.9; xs = [-8.5 + 3.4 * k for k in range(6)]                                         # the portico: a floor, columns, a beam and the gable
    p.box(-10.2, -9.6, b, 10.2, -3.5, c, "concrete", skip=("bottom",)); p.box(-10.2, -9.6, top, 10.2, -3.4, top + 1.5, W, skip=()); prism_y(p, [(-10.9, top + 1.5), (10.9, top + 1.5), (0.0, top + 5.0)], -9.9, 2.0, W)
    for x in xs:
        if lod == 2: abs(x) > 2 and p.box(x - 0.5, -9.2, c, x + 0.5, -8.2, top, W, skip=("bottom", "top")); continue
        s = 16 if lod == 0 else 8; p.tube((x, -8.7, c), (x, -8.7, top - 0.5), 0.62, 0.52, s, W, caps=(False, False)); p.box(x - 0.8, -9.5, top - 0.5, x + 0.8, -7.9, top, W, skip=()); p.box(x - 0.8, -9.5, c, x + 0.8, -7.9, c + 0.4, W, skip=("bottom",))
    if lod == 2: return p
    p.box(-19.5, -4.0, b + 8.6, 19.5, 15.5, b + 9.35, W, skip=()); pane(p, "-y", 0.0, -3.5, c, 2.6, 4.6, "wood_door", 0.06)
    for sx in (-1, 1):
        pane(p, "-y", sx * 4.6, -3.5, c + 0.2, 1.7, 3.8, "window_plain", 0.06); f = "+x" if sx > 0 else "-x"
        for k in range(3): pane(p, "-y", sx * (11.8 + 2.7 * k), -3.5, b + 1.4, 1.5, 4.6, "window_plain", 0.06)
        for k in range(5): pane(p, f, -1.0 + 3.5 * k, sx * 19.0, b + 1.4, 1.6, 4.6, "window_plain", 0.06)
        if lod == 0:
            for k in range(6): y = -2.9 + 3.5 * k; p.box(sx * 19.0 - (0.0 if sx > 0 else 0.35), y - 0.3, b, sx * 19.0 + (0.35 if sx > 0 else 0.0), y + 0.3, b + 8.6, W, skip=("bottom", "top"))
            p.box(sx * 7.5 - 0.35, -20.6, 0.0, sx * 7.5 + 0.35, -19.6, 1.5, ST, skip=("bottom",)); prism_x = [(-19.6, 0.0), (-11.0, 0.0), (-11.0, b + 0.7), (-19.6, 1.0)]
            q = [[(sx * 7.5 + d, y, z) for y, z in prism_x] for d in (-0.3, 0.3)]; p.face_n(q[0], ST, (-1, 0, 0)); p.face_n(q[1], ST, (1, 0, 0)); p.face_n([q[0][2], q[1][2], q[1][3], q[0][3]], ST, (0, -0.4, 0.9))
            for k in range(5): x = sx * (10.5 + 3.6 * k); p.box(x - 1.3, -13.4, a, x + 1.3, -12.4, a + 0.8, "hedge_green", skip=("bottom",))
            B.flagpole(p, sx * 21.0, -9.5, b + 11.0, lod)
    for k in range(9 if lod == 0 else 5): pane(p, "+y", -16.0 + 32.0 * k / (8 if lod == 0 else 4), 15.0, b + 1.4, 1.6, 4.6, "window_plain", 0.06)
    if lod == 0:
        pane(p, "-y", 0.0, -9.9, top + 2.2, 1.8, 1.5, "window_plain", 0.05)
        for k in range(15): x = -9.8 + 1.4 * k; p.box(x - 0.18, -10.0, top + 1.18, x + 0.18, -9.6, top + 1.5, W, skip=())
    return p


def cream_tower_a(lod):
    """A 26-storey cream office slab, 30 x 17 m and 103 m to the roof, close upright ribs, brown bands, a shop floor round its foot, a round room and a mast on the roof."""
    p = Part("creamtower"); x0, x1, y0, y1, n = -15.0, 15.0, -6.0, 11.0, 26; zt = 6.4 + 3.7 * n; slab(p, x0, y0, x1, y1, 0.0, zt, CREAM); p.box(x0 - 0.5, y0 - 0.5, zt, x1 + 0.5, y1 + 0.5, zt + 1.6, W, skip=("bottom",))
    p.tube((0, 2.5, zt + 1.6), (0, 2.5, zt + 5.6), 6.6, 6.6, (24, 12, 6)[lod], W, caps=(False, False)); p.tube((0, 2.5, zt + 5.6), (0, 2.5, zt + 6.2), 7.4, 7.4, (24, 12, 6)[lod], "concrete", caps=(True, True))
    if lod < 2:
        if lod == 0:
            for f, at, u0, u1 in (("-y", y0, x0, x1), ("+y", y1, x0, x1)): fins(p, f, u0, u1, at, 6.4, zt, 2.6, 0.35, 0.55, W)
            for k in range(16): t = 2 * math.pi * k / 16; r = 6.62; nx, ny = math.cos(t), math.sin(t); p.face_n([(nx * r - ny * u, 2.5 + ny * r + nx * u, z) for u, z in ((-0.9, zt + 2.6), (0.9, zt + 2.6), (0.9, zt + 4.9), (-0.9, zt + 4.9))], "window_plain", (nx, ny, 0))
        for x in (x0, x1): p.box(x - 0.5, -1.0, 0.0, x + 0.5, 6.0, zt + 0.6, W, skip=("bottom",))
        podium(p, x0 - 3.0, y0 - 6.0, x1 + 3.0, y0, 6.4, lod, W); mast(p, 0.0, 2.5, zt + 6.2, 12.0, lod)
    return p
