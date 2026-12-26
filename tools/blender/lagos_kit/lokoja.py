"""Lokoja: the prefabricated wooden residence of the first colonial governor on its iron stilts, interpreted from descriptions and photographs, two kinds of town house under rust-brown zinc roofs, and river canoes
(docs/LOKOJA_CITY.md, references); dimensions are estimated. lmk_lokoja_* interprets one named building's outside; lokoja_* are generic and serve every later town. No names, emblems or texts.
Front (the road) at -Y, origin on the ground at the lot's centre, real metres."""
from __future__ import annotations
import math
from kano_kit.geo import Part
from transport_kit.city import pane
from transport_kit import blocks as B
from transport_kit import surface as SB
from transport_kit.family_k import prism_y
from aro_blender import materials as AM

REF = ["LOK-01", "LOK-02"]; SB.FLOOD.update({"lmk_lokoja_lugard_house_a": 0.7})
for _k, _c in {"lok_board_white": (0.80, 0.79, 0.73), "lok_cream": (0.74, 0.62, 0.44), "lok_ochre": (0.60, 0.46, 0.33), "lok_plinth": (0.42, 0.33, 0.27)}.items():
    AM.LIBRARY.setdefault(_k, (_c, 0.85, 0.0, 0.0, "surface bake only: weathered wall, " + _k)); SB.PATTERN[_k] = lambda X, c: SB._plaster(X, c, 11, 0.12, 0.08, 0.45, 0.4)
RUST, ZINC, WHITE, GAL = "roof_zinc_rust", "roof_zinc", "lok_board_white", "metal_galvanised"


def hip(p, x0, y0, x1, y1, z, rise, key, over=0.7, lod=0):
    """A hipped roof with its eaves, the ridge along the longer side."""
    a, b, c, d = x0 - over, y0 - over, x1 + over, y1 + over; w = min(c - a, d - b) / 2
    r = [((a + w), (b + d) / 2), ((c - w), (b + d) / 2)] if c - a >= d - b else [((a + c) / 2, b + w), ((a + c) / 2, d - w)]; q = [(a, b, z), (c, b, z), (c, d, z), (a, d, z)]; R = [(u, v, z + rise) for u, v in r]
    if c - a >= d - b: fs = [[q[0], q[1], R[1], R[0]], [q[1], q[2], R[1]], [q[2], q[3], R[0], R[1]], [q[3], q[0], R[0]]]
    else: fs = [[q[0], q[1], R[0]], [q[1], q[2], R[1], R[0]], [q[2], q[3], R[1]], [q[3], q[0], R[0], R[1]]]
    for f in fs: p.face(f, key)
    if lod < 2: p.face(q[::-1], "timber_weathered")
    if lod == 0:
        for (u, v) in ((q[0], q[1]), (q[1], q[2]), (q[2], q[3]), (q[3], q[0])):
            x, X = sorted((u[0], v[0])); y, Y = sorted((u[1], v[1])); p.box(x - 0.04, y - 0.04, z - 0.18, X + 0.04, Y + 0.04, z + 0.03, "timber_weathered", skip=())


def lugard_house_a(lod):
    """24 x 15 m: boarded white rooms behind a veranda on all sides, all of it on iron posts a man's height above the ground, a double flight of steps, a wide zinc roof with a second little roof on its ridge."""
    p = Part("lugard_house"); z0 = 2.1; hx, hy = 12.0, 7.5
    p.box(-hx, -hy, z0, hx, hy, z0 + 0.28, "timber_weathered", skip=()); p.box(-8.8, -4.4, z0 + 0.28, 8.8, 4.4, z0 + 4.1, WHITE, skip=("bottom",))
    hip(p, -hx, -hy, hx, hy, z0 + 3.9, 3.7, ZINC, 0.8, lod)
    nx, ny = (9, 6) if lod == 0 else (5, 3) if lod == 1 else (0, 0)
    pts = [(-hx + 0.25 + (2 * hx - 0.5) * k / (nx - 1), s * (hy - 0.25)) for k in range(nx) for s in (-1, 1)] + [(s * (hx - 0.25), -hy + 0.25 + (2 * hy - 0.5) * k / (ny - 1)) for k in range(1, ny - 1) for s in (-1, 1)] if nx else [(s * 11.7, t * 7.2) for s in (-1, 1) for t in (-1, 1)]
    for x, y in pts: p.box(x - 0.09, y - 0.09, 0.0, x + 0.09, y + 0.09, z0, "metal_gate_black", skip=("bottom", "top")); p.box(x - 0.08, y - 0.08, z0 + 0.28, x + 0.08, y + 0.08, z0 + 3.9, WHITE, skip=("bottom", "top"))
    if lod == 2: return p
    p.box(-4.0, -1.6, z0 + 6.6, 4.0, 1.6, z0 + 7.5, WHITE, skip=("bottom",)); hip(p, -4.0, -1.6, 4.0, 1.6, z0 + 7.5, 0.9, ZINC, 0.4, 1)
    for k in range(5): x = -7.2 + 3.6 * k; pane(p, "-y", x, -4.4, z0 + (0.3 if k == 2 else 1.0), 1.5, 2.6 if k == 2 else 1.7, "wood_door" if k == 2 else "window_plain", 0.05); pane(p, "+y", x, 4.4, z0 + 1.0, 1.5, 1.7, "window_plain", 0.05)
    for s in (-1, 1):
        for y in (-2.2, 2.2): pane(p, "+x" if s > 0 else "-x", y, s * 8.8, z0 + 1.0, 1.5, 1.7, "window_plain", 0.05)
    def rail(x0, y0, x1, y1): p.box(min(x0, x1) - 0.04, min(y0, y1) - 0.04, z0 + 1.15, max(x0, x1) + 0.04, max(y0, y1) + 0.04, z0 + 1.24, WHITE, skip=()); p.box(min(x0, x1) - 0.03, min(y0, y1) - 0.03, z0 + 0.62, max(x0, x1) + 0.03, max(y0, y1) + 0.03, z0 + 0.68, WHITE, skip=())
    rail(-hx + 0.25, -hy + 0.25, -1.9, -hy + 0.25); rail(1.9, -hy + 0.25, hx - 0.25, -hy + 0.25); rail(-hx + 0.25, hy - 0.25, hx - 0.25, hy - 0.25)
    for s in (-1, 1): rail(s * (hx - 0.25), -hy + 0.25, s * (hx - 0.25), hy - 0.25)
    n = 11 if lod == 0 else 5
    for k in range(n): z = (z0 + 0.28) * (k + 1) / n; y = -hy - 3.6 + 3.6 * k / n; p.box(-1.8, y, z - 0.10 if lod == 0 else 0.0, 1.8, y + 3.6 / n + 0.05, z, "timber_weathered", skip=())
    for s in (-1, 1): prism_y(p, [(s * 1.86 - 0.05, 0.0), (s * 1.86 + 0.05, 0.0), (s * 1.86 + 0.05, 0.12), (s * 1.86 - 0.05, 0.12)], -hy - 3.6, -hy, "timber_weathered")
    if lod == 0:
        for k in range(26): x = -hx + 0.6 + (2 * hx - 1.2) * k / 25; (abs(x) > 1.9) and p.box(x - 0.025, -hy + 0.225, z0 + 0.28, x + 0.025, -hy + 0.275, z0 + 1.15, WHITE, skip=("bottom", "top"))
        p.tube((-7.5, 0.5, z0 + 3.9), (-7.5, 0.5, z0 + 7.2), 0.32, 0.32, 8, "lok_plinth"); B.flagpole(p, 14.0, -9.5, 10.0, lod)
    return p


def _front(p, x0, x1, y, z, n, lod, door=None):
    for k in range(n):
        x = x0 + (x1 - x0) * (k + 0.5) / n
        if k == door: pane(p, "-y", x, y, z, 1.1, 2.15, "wood_door", 0.05)
        else: pane(p, "-y", x, y, z + 0.95, 1.3, 1.2, "window_plain", 0.05)


def bungalow_rust_a(lod):
    """16 x 12 m: a long plastered bungalow with a corner porch, a dark splash band at the foot of the walls and a low rust-brown hipped roof, and a small kitchen behind."""
    p = Part("bungalow"); C = "lok_cream"
    p.box(-7.5, -3.6, 0.0, 7.5, 3.4, 3.0, C, skip=("bottom", "top")); hip(p, -7.5, -5.2 if lod < 2 else -4.6, 7.5, 3.4, 3.0, 2.5, RUST, 0.6, lod); p.box(2.4, 4.6, 0.0, 7.2, 7.2, 2.3, C, skip=("bottom",))
    if lod == 2: return p
    p.box(-7.56, -3.66, 0.0, 7.56, 3.46, 0.55, "lok_plinth", skip=("bottom",)); p.box(-7.6, -5.4, 0.0, 7.6, -3.6, 0.22, "concrete", skip=("bottom",)); p.box(2.1, 4.3, 2.3, 7.5, 7.5, 2.42, RUST, skip=())
    for x in ((-7.2, -3.6, 0.0, 3.6, 7.2) if lod == 0 else (-7.2, 0.0, 7.2)): p.box(x - 0.11, -5.25, 0.22, x + 0.11, -5.03, 3.0, C, skip=("bottom", "top"))
    _front(p, -7.2, 7.2, -3.6, 0.25, 5 if lod == 0 else 3, lod, 2 if lod == 0 else 1)
    for s in (-1, 1): pane(p, "+x" if s > 0 else "-x", 0.0, s * 7.5, 1.2, 1.3, 1.2, "window_plain", 0.05)
    for x in (-4.5, 0.0): pane(p, "+y", x, 3.4, 1.2, 1.3, 1.1, "window_plain", 0.05)
    if lod == 0:
        pane(p, "-y", 4.8, 4.6, 0.0, 1.0, 2.0, "wood_door", 0.05); p.tube((-6.8, 5.6, 0.0), (-6.8, 5.6, 1.5), 0.75, 0.75, 10, "lok_plinth"); p.tube((-6.8, 5.6, 1.5), (-6.8, 5.6, 1.62), 0.8, 0.8, 10, RUST)         # a water drum
        p.box(-1.9, -1.02, 5.44, 1.9, -0.78, 5.52, RUST, skip=()); p.box(-7.0, 3.46, 0.0, -5.6, 4.1, 1.9, "lok_plinth", skip=("bottom",))                 # the ridge cap, a store box
        for x in (-5.6, 5.4): p.box(x - 0.7, -5.0, 0.22, x + 0.7, -4.6, 0.62, "timber_weathered", skip=("bottom",))
    return p


def storey_rust_a(lod):
    """14 x 13 m: an old two-storey town house: shops or rooms below, a balcony on square posts along the front, a rust-brown hipped roof."""
    p = Part("storey_house"); C = "lok_ochre"
    p.box(-6.6, -3.8, 0.0, 6.6, 5.6, 6.6, C, skip=("bottom", "top")); hip(p, -6.6, -5.6, 6.6, 5.6, 6.6, 2.9, RUST, 0.6, lod); p.box(-6.6, -5.6, 3.15, 6.6, -3.8, 3.4, "concrete", skip=())
    if lod == 2: return p
    p.box(-6.66, -3.86, 0.0, 6.66, 5.66, 0.5, "lok_plinth", skip=("bottom",)); p.box(-6.6, -5.6, 0.0, 6.6, -3.8, 0.2, "concrete", skip=("bottom",))
    for x in ((-6.4, -3.2, 0.0, 3.2, 6.4) if lod == 0 else (-6.4, 0.0, 6.4)): p.box(x - 0.14, -5.55, 0.2, x + 0.14, -5.27, 6.6, C, skip=("bottom", "top"))
    n = 4 if lod == 0 else 2
    for k in range(n): x = -6.4 + 12.8 * (k + 0.5) / n; pane(p, "-y", x, -3.8, 0.2, 2.1, 2.5, ("shutter_steel", "wood_door", "shutter_steel", "shutter_steel")[k], 0.05)
    _front(p, -6.4, 6.4, -3.8, 3.4, 4 if lod == 0 else 2, lod, 1 if lod == 0 else None)
    if lod == 0:
        p.box(-6.6, -5.6, 4.3, 6.6, -5.5, 4.4, C, skip=())
        for k in range(33): x = -6.4 + 0.4 * k; p.box(x - 0.05, -5.58, 3.4, x + 0.05, -5.52, 4.3, C, skip=("bottom", "top"))
    else: p.box(-6.6, -5.58, 3.4, 6.6, -5.52, 4.4, C, skip=("bottom",))
    for s in (-1, 1):
        for z in (1.1, 4.4):
            for y in ((-1.8, 3.0) if lod == 0 else (0.6,)): pane(p, "+x" if s > 0 else "-x", y, s * 6.6, z, 1.2, 1.2, "window_plain", 0.05)
    for x in (-3.6, 0.0, 3.6): pane(p, "+y", x, 5.6, 4.4, 1.2, 1.2, "window_plain", 0.05)
    return p


FLOAT = 2.85
def canoes_a(lod):
    """Three long wooden canoes with painted bands tied to poles, one with a cloth awning. They float `FLOAT` m above the origin, which stands on the river bed."""
    p = Part("canoes")
    for k, (y, x0, L, band) in enumerate(((-2.6, -0.6, 9.5, "paint_blue_bus"), (0.0, 0.5, 11.0, "paint_red"), (2.7, -0.2, 8.6, "paint_green_dark"))):
        n = 10 if lod == 0 else 5 if lod == 1 else 2; pts = []
        for i in range(n + 1):
            t = 2.0 * i / n - 1.0; w = 0.62 * (1 - abs(t) ** 2.6) + 0.05; lift = 0.42 * abs(t) ** 3; pts.append((x0 + L / 2 * t, w, FLOAT + lift))
        for (xa, wa, za), (xb, wb, zb) in zip(pts, pts[1:]):
            for s in (-1, 1):
                q = [(xa, y + s * wa * 0.55, za - 0.25), (xb, y + s * wb * 0.55, zb - 0.25), (xb, y + s * wb, zb + 0.34), (xa, y + s * wa, za + 0.34)]; p.face(q if s < 0 else q[::-1], "timber_weathered")
                if lod < 2:
                    q = [(xa, y + s * (wa + 0.012), za + 0.18), (xb, y + s * (wb + 0.012), zb + 0.18), (xb, y + s * (wb + 0.02), zb + 0.32), (xa, y + s * (wa + 0.02), za + 0.32)]; p.face(q if s < 0 else q[::-1], band)
                    q = [(xa, y + s * wa * 0.50, za - 0.1), (xb, y + s * wb * 0.50, zb - 0.1), (xb, y + s * (wb - 0.03), zb + 0.34), (xa, y + s * (wa - 0.03), za + 0.34)]; p.face(q[::-1] if s < 0 else q, "timber_weathered")
            p.face([(xa, y - wa * 0.55, za - 0.05), (xb, y - wb * 0.55, zb - 0.05), (xb, y + wb * 0.55, zb - 0.05), (xa, y + wa * 0.55, za - 0.05)], "timber_weathered")
        if lod < 2:
            for i in range(3): x = x0 - L * 0.22 + L * 0.22 * i; p.box(x - 0.13, y - 0.55, FLOAT + 0.16, x + 0.13, y + 0.55, FLOAT + 0.21, "timber_weathered", skip=())
    for x, y in ((-5.9, -1.3), (6.3, 1.4)): p.tube((x, y, 0.0), (x + 0.1, y, FLOAT + 1.7), 0.07, 0.05, 6 if lod == 0 else 4, "timber_weathered", caps=(False, True))
    if lod < 2:
        for x in (-1.2, 1.9):
            for s in (-1, 1): p.tube((x, 0.5 * s, FLOAT + 0.2), (x, 0.5 * s, FLOAT + 1.55), 0.03, 0.03, 4, GAL, caps=(False, False))
    if lod < 2: p.frustum(-1.5, -0.75, FLOAT + 1.5, 2.2, 0.75, FLOAT + 1.72, "fabric_white", inset=0.3, skip=())
    return p
