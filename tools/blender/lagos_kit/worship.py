"""Churches and the Central Mosque of the Lagos kit. `lmk_lagos_cathedral_marina_a` interprets the photographed outside of the Cathedral Church of Christ on the Marina (grey render with white mouldings, a square clock
tower with pinnacles, lancet windows, buttresses, a crossing lantern); `lmk_lagos_central_mosque_a` the Central Mosque on Nnamdi Azikiwe Street (four tall minarets with arcaded drums and gold caps, a gold ribbed dome, a
long arcaded hall). Both are simplified and their dimensions are estimated from the photographs. The parish church, the big assembly hall and the small chapel are generic. No service times, names or emblems but a cross."""
from __future__ import annotations
import math
from kano_kit.geo import Part
from transport_kit.common import prism_x, prism_y, circle_pts
from transport_kit.city import pane, aircon
from transport_kit import blocks as B
from . import patterns as PT                                          # noqa: F401  (registers the colours)

G, T = "cathedral_grey", "cathedral_trim"


def cross(p, x, y, z, h, key="paint_white", t=0.16):
    p.box(x - t / 2, y - t / 2, z, x + t / 2, y + t / 2, z + h, key, skip=("bottom",)); p.box(x - h * 0.3, y - t / 2, z + h * 0.58, x + h * 0.3, y + t / 2, z + h * 0.58 + t, key, skip=())


def pinnacle(p, x, y, z, h, r, key, lod):
    p.box(x - r, y - r, z, x + r, y + r, z + h * 0.45, key, skip=("bottom",))
    if lod < 2: p.tube((x, y, z + h * 0.45), (x, y, z + h), r * 1.15, 0.03, 4 if lod else 8, key, caps=(True, False))


def merlons(p, x0, y0, x1, y1, z, key, pitch=1.0, w=0.5, h=0.6, t=0.3):
    """A battlement round a flat roof."""
    p.box(x0, y0, z, x1, y0 + t, z + h * 0.6, key, skip=("bottom",)); p.box(x0, y1 - t, z, x1, y1, z + h * 0.6, key, skip=("bottom",)); p.box(x0, y0 + t, z, x0 + t, y1 - t, z + h * 0.6, key, skip=("bottom",)); p.box(x1 - t, y0 + t, z, x1, y1 - t, z + h * 0.6, key, skip=("bottom",))
    for a in range(int((x1 - x0) / pitch)):
        x = x0 + pitch * (a + 0.5)
        for y in (y0, y1 - t): p.box(x - w / 2, y, z + h * 0.6, x + w / 2, y + t, z + h, key, skip=("bottom",))
    for a in range(int((y1 - y0) / pitch)):
        y = y0 + pitch * (a + 0.5)
        for x in (x0, x1 - t): p.box(x, y - w / 2, z + h * 0.6, x + t, y + w / 2, z + h, key, skip=("bottom",))


def cathedral_a(lod):
    """36 x 62 m: the clock tower stands at the front right corner (37 m to the pinnacles); nave 13 m wide with aisles, buttresses with gabled caps between lancets, a crossing lantern, a transept, a low apse."""
    p = Part("cathedral"); X = 13.5; y0, y1 = -27.0, 28.0; aisle, nave = 9.5, 17.0
    p.box(-X, y0, 0.0, X, y1, aisle, G, skip=("bottom",)); p.box(-6.8, y0, aisle, 6.8, y1, nave, G, skip=("bottom",))
    prism_y(p, [(-7.0, nave), (7.0, nave), (0.0, nave + 4.2)], y0 + 0.6, y1 - 0.6, "roof_tile_charcoal_l")
    p.box(-17.5, 6.0, 0.0, 17.5, 18.0, 15.0, G, skip=("bottom",)); prism_x(p, [(5.8, 15.0), (18.2, 15.0), (12.0, 19.0)], -17.2, 17.2, "roof_tile_charcoal_l")           # transept
    p.box(-6.2, 5.8, 17.0, 6.2, 18.2, 24.5, G, skip=("bottom",))                                                                                                            # lantern
    tx, ty, tw, th = 9.5, -28.5, 4.4, 33.0; p.box(tx - tw, ty - tw, 0.0, tx + tw, ty + tw, th, G, skip=("bottom",))                                                          # the clock tower
    if lod >= 2: return p
    def lancets(face, cs, at, z, w, h):
        for a in cs: pane(p, face, a, at, z, w, h, "lancet_grey", 0.06)
    bays = [y0 + 3.9 + 6.1 * k for k in range(9)]
    for s, face in ((-X, "-x"), (X, "+x")):
        lancets(face, [y for y in bays if not 4.5 < y < 19.5], s, 1.4, 2.6, 6.0)
        for y in bays:
            if 4.5 < y < 19.5: continue
            yb = y + 3.05; sg = -1 if s < 0 else 1
            p.box(min(s, s + sg * 1.1), yb - 0.55, 0.0, max(s, s + sg * 1.1), yb + 0.55, aisle + 0.6, G, skip=("bottom",)); pinnacle(p, s + sg * 0.55, yb, aisle + 0.6, 3.0, 0.62, G, lod)
    for s, face in ((-6.8, "-x"), (6.8, "+x")): lancets(face, [y for y in bays if not 4.5 < y < 19.5], s, aisle + 1.8, 2.4, 4.6)
    for z in ((3.0, 11.0) if lod == 0 else ()): pass
    for sx in (-1, 1):
        lancets("-x" if sx < 0 else "+x", [9.0, 12.0, 15.0], sx * 17.5, 2.0, 2.2, 9.5)
        for y in (6.0, 18.0): p.box(sx * 17.5 - 0.9, y - 0.9, 0.0, sx * 17.5 + 0.9, y + 0.9, 16.2, G, skip=("bottom",)); pinnacle(p, sx * 17.5, y, 16.2, 3.4, 0.8, G, lod)
        for x in (10.0, 14.0): pane(p, "-y", sx * x, 6.0, 9.8, 1.6, 3.6, "lancet_grey", 0.06); pane(p, "+y", sx * x, 18.0, 2.0, 1.8, 6.0, "lancet_grey", 0.06)
    lancets("-y", [-1.2 - 3.0, -1.2], y0, 9.8, 2.4, 6.2); lancets("-y", [-10.0], y0, 1.6, 2.6, 6.0)                                                                           # west front
    p.box(-5.6, y0 - 2.0, 0.0, 0.4, y0, 6.0, G, skip=("bottom",)); prism_y(p, [(-6.0, 6.0), (0.8, 6.0), (-2.6, 9.4)], y0 - 2.2, y0 + 0.1, T); pane(p, "-y", -2.6, y0 - 2.0, 0.1, 3.6, 5.4, "lancet_grey", 0.06)
    for sx, face in ((-6.2, "-x"), (6.2, "+x")): lancets(face, [8.4, 12.0, 15.6], sx, 18.6, 1.7, 4.4)
    for f, at in (("-y", 5.8), ("+y", 18.2)): lancets(f, [-3.6, 0.0, 3.6], at, 21.0 if f == "-y" else 18.6, 1.7, 2.8 if f == "-y" else 4.4)
    # string courses in white, everywhere the photographs show them
    for z in (0.9, aisle - 0.35, aisle + 0.25): p.box(-X - 0.14, y0 - 0.14, z, X + 0.14, y1 + 0.14, z + 0.22, T, skip=())
    p.box(-6.95, y0 - 0.12, nave - 0.5, 6.95, y1 + 0.12, nave - 0.1, T, skip=()); p.box(-17.65, 5.85, 14.5, 17.65, 18.15, 14.9, T, skip=()); p.box(-6.35, 5.65, 23.9, 6.35, 18.35, 24.3, T, skip=())
    for lv, z in enumerate((6.4, 11.6, 16.8, 22.0, 27.6, 31.8)): p.box(tx - tw - 0.2, ty - tw - 0.2, z, tx + tw + 0.2, ty + tw + 0.2, z + 0.35, T, skip=())
    for z in (7.4, 12.6, 17.8):
        for a in (-1.7, 1.7):
            for f, at in (("-y", ty - tw), ("+y", ty + tw)): pane(p, f, tx + a, at, z, 1.7, 3.6, "lancet_grey", 0.07)
            for f, at in (("-x", tx - tw), ("+x", tx + tw)): pane(p, f, ty + a, at, z, 1.7, 3.6, "lancet_grey", 0.07)
    for f, c, at in (("-y", tx, ty - tw), ("+y", tx, ty + tw), ("-x", ty, tx - tw), ("+x", ty, tx + tw)): pane(p, f, c, at, 23.2, 3.6, 3.6, "clock_face", 0.08)
    for a in (-2.4, 0.0, 2.4):
        for f, at in (("-y", ty - tw), ("+y", ty + tw)): pane(p, f, tx + a, at, 28.6, 1.2, 2.7, "lancet_grey", 0.07)
        for f, at in (("-x", tx - tw), ("+x", tx + tw)): pane(p, f, ty + a, at, 28.6, 1.2, 2.7, "lancet_grey", 0.07)
    pane(p, "-y", tx, ty - tw, 0.1, 3.4, 5.6, "lancet_grey", 0.08)
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.box(tx + sx * tw - 0.6, ty + sy * tw - 0.6, 0.0, tx + sx * tw + 0.6, ty + sy * tw + 0.6, th + 0.6, G, skip=("bottom",)); pinnacle(p, tx + sx * tw, ty + sy * tw, th + 0.6, 4.0, 0.7, G, lod)
            pinnacle(p, sx * 6.0, 12.0 + sy * 6.0, 24.3, 3.6, 0.7, G, lod)
    if lod == 0:
        merlons(p, tx - tw, ty - tw, tx + tw, ty + tw, th, T); merlons(p, -6.2, 5.8, 6.2, 18.2, 24.5, T, 1.2); merlons(p, -X, y0, X, y1, aisle + 0.4, T, 1.5, 0.75)
        cross(p, tx, ty, th + 0.3, 5.0); cross(p, 0.0, y0 + 0.8, nave + 4.0, 1.8)
        for k in range(3): B.palm(p, -17.5, -20.0 + 13.0 * k, 9.0, lod, seed=k)
    return p


def central_mosque_a(lod):
    """56 x 48 m: a long two-level arcaded hall in ochre render, a gold ribbed dome of 13 m on a windowed drum, four minarets 46 m high."""
    p = Part("cmosque"); W, D, h = 25.0, 19.0, 11.0; O, WH = "mosque_ochre", "lag_white"
    p.box(-W, -D, 0.0, W, D, h, O, skip=("bottom",)); p.box(-W + 5, -D + 6, h, W - 5, D - 4, h + 3.2, O, skip=("bottom",)); cx, cy, r = 0.0, 3.0, 6.6; zd = h + 3.2
    if lod >= 2:
        p.tube((cx, cy, zd), (cx, cy, zd + 3.0), r, r, 8, O, caps=(False, False)); p.tube((cx, cy, zd + 3.0), (cx, cy, zd + 8.5), r, 1.0, 8, "gold_dome", caps=(False, True))
        for sx in (-1, 1):
            for sy in (-1, 1): x, y = sx * 20.0, -13.0 + (sy + 1) * 13.0; p.box(x - 1.2, y - 1.2, 0, x + 1.2, y + 1.2, 43.0, O, skip=("bottom",)); p.box(x - 2.2, y - 2.2, 27.0, x + 2.2, y + 2.2, 32.0, WH, skip=())
        return p
    seg = 24 if lod == 0 else 12
    p.tube((cx, cy, zd), (cx, cy, zd + 3.0), r + 0.3, r + 0.3, seg, O, caps=(False, False)); rings = [(math.cos(t), math.sin(t)) for t in [i * math.pi / 2 / (7 if lod == 0 else 4) for i in range((7 if lod == 0 else 4) + 1)]]
    for i in range(len(rings) - 1): a, b = rings[i], rings[i + 1]; p.tube((cx, cy, zd + 3.0 + a[1] * r * 1.12), (cx, cy, zd + 3.0 + b[1] * r * 1.12), r * a[0], max(0.05, r * b[0]), seg, "gold_dome", caps=(False, False), smooth=True)
    p.tube((cx, cy, zd + 3.0 + r * 1.1), (cx, cy, zd + 3.0 + r * 1.1 + 2.6), 0.22, 0.05, 6, "trim_gold", caps=(False, True))
    for f, at, a0, a1 in (("-y", -D, -W, W), ("+y", D, -W, W), ("-x", -W, -D, D), ("+x", W, -D, D)):
        n = int((a1 - a0) / 2.8); w = (a1 - a0) / n
        for k in range(n): pane(p, f, a0 + w * (k + 0.5), at, 0.1, 2.1, 4.6, "arch_ochre", 0.07); pane(p, f, a0 + w * (k + 0.5), at, 5.8, 1.7, 3.6, "arch_ochre", 0.07) if lod == 0 or k % 2 else None
    for z in (5.1, h - 0.6): p.box(-W - 0.25, -D - 0.25, z, W + 0.25, D + 0.25, z + 0.4, WH, skip=())
    if lod == 0:
        for k in range(12): a = 2 * math.pi * k / 12; p.box(cx + (r + 0.3) * math.cos(a) - 0.4, cy + (r + 0.3) * math.sin(a) - 0.4, zd + 0.4, cx + (r + 0.3) * math.cos(a) + 0.4, cy + (r + 0.3) * math.sin(a) + 0.4, zd + 2.6, WH, skip=())
        for sx in (-1, 1):
            for k in range(6): p.blob((sx * 17.5, -9.0 + 4.0 * k, h + 0.4), (1.5, 1.5, 1.2), "concrete_dark", subdiv=1, jitter=0.0, seed=1)
        for k in range(34): x = -W + 0.75 + 1.47 * k; p.box(x - 0.3, -D - 0.2, h, x + 0.3, -D + 0.1, h + 0.9, WH, skip=("bottom",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * 20.0, -13.0 + (sy + 1) * 13.0; ns = 12 if lod == 0 else 8
            p.tube((x, y, 0.0), (x, y, 27.0), 1.55, 1.35, ns, O, caps=(False, False)); p.tube((x, y, 26.2), (x, y, 27.0), 1.4, 2.35, ns, WH, caps=(False, False)); p.tube((x, y, 27.0), (x, y, 32.0), 2.35, 2.35, ns, WH, caps=(True, True))
            p.tube((x, y, 32.0), (x, y, 41.5), 1.25, 1.2, ns, O, caps=(False, False)); p.tube((x, y, 41.5), (x, y, 43.2), 1.5, 1.35, ns, "gold_dome", caps=(True, False), smooth=True); p.tube((x, y, 43.2), (x, y, 45.0), 1.35, 0.15, ns, "gold_dome", caps=(False, True), smooth=True)
            if lod == 0:
                p.tube((x, y, 45.0), (x, y, 46.6), 0.10, 0.03, 5, "trim_gold", caps=(False, True))
                for k in range(10): a = 2 * math.pi * k / 10; p.box(x + 2.3 * math.cos(a) - 0.26, y + 2.3 * math.sin(a) - 0.26, 28.0, x + 2.3 * math.cos(a) + 0.26, y + 2.3 * math.sin(a) + 0.26, 31.0, "interior_dark", skip=())
    return p


def church_parish_a(lod):
    """A parish church, 20 x 34 m: cream render, a steep blue roof, a square bell tower with a spire over the door, lancet windows and buttresses, a low wall."""
    p = Part("parish"); X, y0, y1, h = 6.5, -9.0, 15.0, 7.5; C = "church_cream"
    p.box(-X, y0, 0.0, X, y1, h, C, skip=("bottom", "top")); prism_y(p, [(-X - 0.6, h - 0.1), (X + 0.6, h - 0.1), (0.0, h + 6.0)], y0 - 0.3, y1 + 0.4, "roof_lagos_blue"); p.box(-2.6, y0 - 4.6, 0.0, 2.6, y0 + 0.4, 17.0, C, skip=("bottom",))
    if lod >= 2: p.tube((0, y0 - 2.1, 17.0), (0, y0 - 2.1, 25.0), 3.2, 0.1, 4, "roof_lagos_blue", caps=(True, False)); return p
    from mathutils import Matrix
    s = p.mark(); p.tube((0, 0, 17.0), (0, 0, 26.0), 3.9, 0.08, 4, "roof_lagos_blue", caps=(True, False)); p.xform(s, Matrix.Translation((0, y0 - 2.1, 0)) @ Matrix.Rotation(math.pi / 4, 4, "Z"))
    for f, at in (("-x", -X), ("+x", X)):
        for k in range(5): pane(p, f, y0 + 2.6 + 4.6 * k, at, 1.6, 1.7, 4.6, "lancet_cream", 0.06)
    if lod == 0:
        for sx in (-1, 1):
            p.box(min(sx * X, sx * (X + 0.2)), y0, 5.8, max(sx * X, sx * (X + 0.2)), y1, 6.05, "lag_white", skip=())
            for k in range(6): y = y0 + 0.4 + 4.6 * k; p.box(sx * X - 0.55, y - 0.35, 0.0, sx * X + 0.55, y + 0.35, 5.6, C, skip=("bottom",))
    pane(p, "-y", 0.0, y0 - 4.6, 0.1, 2.4, 4.4, "lancet_cream", 0.08); pane(p, "-y", 0.0, y0 - 4.6, 6.0, 1.8, 3.8, "lancet_cream", 0.07)
    for f, c, at in (("-y", 0.0, y0 - 4.6), ("-x", y0 - 2.1, -2.6), ("+x", y0 - 2.1, 2.6)): pane(p, f, c, at, 11.6, 2.6, 3.8, "lancet_cream", 0.07)
    for z in (5.2, 10.6, 16.6): p.box(-2.85, y0 - 4.85, z, 2.85, y0 + 0.5, z + 0.3, "lag_white", skip=())
    cross(p, 0.0, y0 - 2.1, 25.6, 2.2)
    for x in (-3.4, 0.0, 3.4): pane(p, "+y", x, y1, 1.8, 1.7, 4.8 if x == 0.0 else 4.0, "lancet_cream", 0.06)
    if lod == 0: B.wall_run(p, -10.0, -16.5, -2.6, -16.5, 1.2, lod); B.wall_run(p, 2.6, -16.5, 10.0, -16.5, 1.2, lod); B.palm(p, -8.6, -12.0, 7.0, lod, 1); B.palm(p, 8.6, -12.0, 7.0, lod, 2)
    return p


S_CHURCH = B.S("sign_church_assembly", (0.10, 0.14, 0.38), (0.98, 0.98, 0.95), ["ALL ARE WELCOME"], accent=(0.86, 0.70, 0.30))


def church_hall_a(lod):
    """A modern assembly church, 34 x 40 m: a wide hall with a tall glazed gable and white fins, a big cross, a porch, parking, loudspeakers and generators at the back."""
    p = Part("assembly"); X, y0, y1, h = 14.0, -8.0, 18.0, 10.0
    p.box(-X, y0, 0.0, X, y1, h, "lag_white", skip=("bottom", "top")); prism_y(p, [(-X - 0.8, h - 0.1), (X + 0.8, h - 0.1), (0.0, h + 6.4)], y0 - 1.6, y1 + 0.5, "roof_lagos_red"); B.paving(p, -17.0, -20.0, 17.0, y0, "pavement_grey")
    if lod >= 2: return p
    n = 7
    for k in range(n): x = -X + 2.0 + 4.0 * k; pane(p, "-y", x, y0, 0.2, 3.3, 8.8, "glass", 0.07); p.box(x + 1.75, y0 - 0.9, 0.0, x + 2.25, y0, 9.8, "paint_white", skip=("bottom", "back")) if k < n - 1 else None
    p.box(-6.5, y0 - 5.0, 4.0, 6.5, y0, 4.5, "paint_white", skip=()); B.sign(p, "-y", 0.0, y0 - 5.0, 3.95, 9.0, 0.6, S_CHURCH, proud=0.12)
    for f, at in (("-x", -X), ("+x", X)):
        for k in range(6): pane(p, f, y0 + 2.4 + 4.2 * k, at, 1.4, 2.2, 5.8, "window_plain", 0.06)
        if lod == 0:
            for k in range(5): aircon(p, f, y0 + 4.5 + 4.2 * k, at, 0.6)
    cross(p, 0.0, y0 - 1.9, h + 0.4, 4.6, "paint_white", 0.34)
    if lod == 0:
        for x in (-6.0, -2.0, 2.0, 6.0): p.tube((x, y0 - 4.6, 0.0), (x, y0 - 4.6, 4.0), 0.22, 0.22, 10, "paint_white", caps=(False, False))
        B.bays(p, -16.5, -19.6, 4); B.bays(p, 6.0, -19.6, 4); B.planter(p, -16.5, -13.0, -8.0, -12.0, lod, seed=3, lights=2)
        for k in range(2): p.box(-X + 2 + 4 * k, y1, 0.0, -X + 5 + 4 * k, y1 + 1.4, 1.8, "sheet_green", skip=("bottom",))
    return p


def chapel_a(lod):
    """A small street church on a narrow lot, 12 x 16 m: a painted front with a stepped gable, a cross, a board, a zinc roof."""
    p = Part("chapel"); X, y0, y1, h = 5.0, -5.0, 7.5, 4.6
    p.box(-X, y0, 0.0, X, y1, h, "lag_blue", skip=("bottom", "top")); prism_y(p, [(-X - 0.5, h - 0.1), (X + 0.5, h - 0.1), (0.0, h + 2.4)], y0 + 0.2, y1 + 0.4, "roof_lagos_rust")
    if lod >= 2: return p
    prism_y(p, [(-X, 0.0), (X, 0.0), (X, h + 0.4), (2.8, h + 1.4), (2.8, h + 2.4), (-2.8, h + 2.4), (-2.8, h + 1.4), (-X, h + 0.4)], y0 - 0.25, y0 + 0.2, "lag_white")
    pane(p, "-y", 0.0, y0 - 0.25, 0.1, 2.0, 2.8, "wood_door", 0.06); B.sign(p, "-y", 0.0, y0 - 0.25, 3.4, 6.0, 0.9, S_CHURCH, proud=0.1)
    for x in (-3.4, 3.4): pane(p, "-y", x, y0 - 0.25, 1.0, 1.3, 2.2, "lancet_white", 0.06)
    for f, at in (("-x", -X), ("+x", X)):
        for k in range(3): pane(p, f, y0 + 2.4 + 3.8 * k, at, 1.0, 1.4, 1.6, "window_plain", 0.05)
        if lod == 0:
            for k in range(4): y = y0 + 0.6 + 3.8 * k; p.box(min(at, at * 1.09), y - 0.2, 0.0, max(at, at * 1.09), y + 0.2, 3.6, "lag_white", skip=("bottom",))
    if lod == 0:                                                                                      # steps, a small porch on two posts, a loudspeaker on a pole
        for k in range(3): p.box(-1.8 - 0.3 * (2 - k), y0 - 0.25 - 0.35 * (3 - k), 0.0, 1.8 + 0.3 * (2 - k), y0 - 0.25, 0.06 * (k + 1), "concrete", skip=("bottom", "back"))
        p.box(-2.0, y0 - 1.7, 3.05, 2.0, y0 - 0.25, 3.2, "lag_white", skip=("back",))
        for x in (-1.8, 1.8): p.tube((x, y0 - 1.55, 0.0), (x, y0 - 1.55, 3.05), 0.09, 0.09, 6, "paint_white", caps=(False, False))
        p.tube((X - 0.3, y1 - 0.4, h - 0.5), (X - 0.3, y1 - 0.4, h + 2.6), 0.05, 0.05, 5, "metal_galvanised", caps=(False, False)); p.tube((X - 0.3, y1 - 0.6, h + 2.4), (X - 0.3, y1 - 1.1, h + 2.4), 0.08, 0.32, 8, "metal_galvanised", caps=(True, True))
        for x in (-3.4, 3.4): p.box(x - 0.85, y0 - 0.42, 3.2, x + 0.85, y0 - 0.25, 3.32, "lag_white", skip=("back",))
    cross(p, 0.0, y0 - 0.02, h + 2.3, 1.8, "paint_red", 0.18)
    return p
