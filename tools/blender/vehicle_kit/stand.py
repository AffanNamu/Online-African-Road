"""What stands beside a road and is no vehicle, in the vehicles' own file format so that the game draws it with the same small shader and no new download format: the stand of a vulcaniser, the man who mends tyres
(stand_tyres_01). It looks to the road (front at -Y). The two wheels every file must have are those of its air compressor. Our own design, after the stands of every Nigerian street."""
from __future__ import annotations
import math
from . import core as K, shapes as S
from .shapes import box, soft, cyl, tube, lathe, place, text, smooth_path
from .truck import FONT
from .trike import small_wheel

COMP = (0.95, 0.55)                                                                                 # where the compressor stands


def old_tyre(r, w, rim, at, rot=(0, 0, 0), tread="road", n=30, m=None):
    t = S.tyre(r, w, rim, tread, n); t = t if isinstance(t, list) else [t]
    if m:                                                                                           # painted white, as the sign that is seen from far
        for o in t: o.data.materials.clear(); o.data.materials.append(S.mat(m))
    for o in t: place(o, (0, 0, 0), rot); place(o, at)
    return t


def tyres(spec):
    b = []; bold = FONT / "Montserrat-ExtraBold.ttf"
    # the sign: a pole with a white painted tyre and a board under it
    b += [cyl((-1.55, -0.25, 0.0), (-1.55, -0.25, 2.62), 0.030, "wood", 10), cyl((-1.55, -0.25, 0.0), (-1.55, -0.25, 0.05), 0.12, "frame", 14)]
    b += old_tyre(0.33, 0.19, 0.20, (-1.55, -0.34, 2.36), (0, 0, 90), n=36, m="white")
    b += [box((-1.98, -0.335, 1.56), (-1.12, -0.305, 1.98), "wood", 0.004), box((-1.955, -0.342, 1.585), (-1.145, -0.334, 1.955), "white", 0.002)]
    words = [text("VULCANIZER", "red", 0.115, (-1.55, -0.344, 1.865), (90, 0, 0), 0.003, bold), text("TYRE REPAIR", "black", 0.075, (-1.55, -0.344, 1.752), (90, 0, 0), 0.003, bold), text("AIR  -  PATCH  -  GAUGE", "black", 0.044, (-1.55, -0.344, 1.655), (90, 0, 0), 0.003, bold)]
    # the shade: a big umbrella in two colours, eight ribs, its foot in an old rim full of cement
    cx, cy, top, R, drop = 0.10, 0.25, 2.46, 1.32, 0.46; n = 16
    for q in range(8):
        v, f = [], []; a0 = 2 * math.pi * q / 8
        for i in range(5):
            r = R * i / 4
            for j in range(3): a = a0 + 2 * math.pi / 8 * j / 2; sag = 0.035 * math.sin(math.pi * j / 2) * (i / 4) ** 2; v.append((cx + r * math.cos(a), cy + r * math.sin(a), top - drop * (i / 4) ** 1.7 - sag))
        for j in range(3): a = a0 + 2 * math.pi / 8 * j / 2; v.append((cx + R * math.cos(a), cy + R * math.sin(a), top - drop - 0.17 + 0.03 * (j == 1)))
        f = [(3 * i + j, 3 * i + j + 1, 3 * i + 4 + j, 3 * i + 3 + j) for i in range(5) for j in range(2)]; up = S.obj("shade", v, f, "paint" if q % 2 else "paint2", 40); lo = S.obj("shadeb", [(x, y, z - 0.006) for x, y, z in v], [k[::-1] for k in f], "paint" if q % 2 else "paint2", 40); b += [up, lo]
        b.append(tube([(cx, cy, top - 0.02), (cx + R * 0.5 * math.cos(a0), cy + R * 0.5 * math.sin(a0), top - drop * 0.5 ** 1.7 - 0.022), (cx + R * math.cos(a0), cy + R * math.sin(a0), top - drop - 0.012)], 0.007, "steel", 5))
    b += [cyl((cx, cy, 0.05), (cx, cy, top + 0.06), 0.022, "steel", 10), lathe([(0.0, 0.05), (0.0, 0.24), (-0.07, 0.25), (-0.12, 0.19), (-0.12, 0.03)], "rust", 24, "z", closed=False)]; place(b[-1], (cx, cy, 0.0))
    # old tyres: a stack, a second one of truck tyres, and three that lean on a rail
    for i, (r, w) in enumerate(((0.33, 0.20), (0.31, 0.19), (0.325, 0.20), (0.30, 0.18))): b += old_tyre(r, w, r * 0.60, (-0.98 + 0.03 * math.sin(i * 2.1), 0.62 + 0.03 * math.cos(i * 1.7), w / 2 + sum(x for _, x in ((0.33, 0.20), (0.31, 0.19), (0.325, 0.20), (0.30, 0.18))[:i])), (0, 90, 23 * i))
    for i in range(2): b += old_tyre(0.52, 0.28, 0.30, (-0.16 + 0.04 * i, 1.13, 0.14 + 0.28 * i), (0, 90, 11 * i), "truck", 40)
    b += [cyl((-1.52, 1.02, 0.44), (-0.72, 1.12, 0.44), 0.020, "wood", 8)] + [cyl((x, y, 0), (x, y, 0.46), 0.022, "wood", 8) for x, y in ((-1.50, 1.02), (-0.74, 1.12))]
    for i, x in enumerate((0.56, 0.84)): b += old_tyre(0.315, 0.19, 0.19, (x + 0.02, -0.42 - 0.03 * i, 0.312), (14, 0, 84 + 10 * i))
    # the bench with his tools, a basin of water that finds the hole, a stool
    b += [box((-0.72, -0.30, 0.40), (0.16, 0.04, 0.44), "wood", 0.006)] + [box((x - 0.03, y - 0.03, 0), (x + 0.03, y + 0.03, 0.40), "wood", 0.004) for x in (-0.66, 0.10) for y in (-0.25, -0.01)]
    b += [box((-0.64, -0.24, 0.44), (-0.34, -0.06, 0.56), "red", 0.012), tube([(-0.60, -0.15, 0.56), (-0.58, -0.15, 0.62), (-0.40, -0.15, 0.62), (-0.38, -0.15, 0.56)], 0.009, "steel", 6)]
    b += [tube([(-0.26 + 0.07 * i, -0.24, 0.447), (-0.23 + 0.07 * i, -0.02, 0.447)], 0.009, "steel", 6) for i in range(3)] + [cyl((0.02, -0.14, 0.44), (0.02, -0.14, 0.56), 0.035, "yellow", 14)]
    b.append(lathe([(-0.02, 0.0), (0.0, 0.19), (-0.17, 0.30), (-0.185, 0.315), (-0.175, 0.292), (-0.035, 0.19), (-0.035, 0.0)], "ivory", 30, "z", closed=False)); place(b[-1], (-0.98, -0.52, 0.0)); b.append(cyl((-0.98, -0.52, 0.115), (-0.98, -0.52, 0.120), 0.240, "map_ground", 30))
    # the compressor: a red tank on two wheels, the pump and its engine on top, the belt under a guard, and the long hose
    x, y = COMP; b += [cyl((x - 0.42, y, 0.44), (x + 0.42, y, 0.44), 0.185, "red", 28, 0.05), box((x - 0.34, y - 0.13, 0.62), (x + 0.36, y + 0.13, 0.645), "frame", 0.004), cyl((x - 0.24, y - 0.21, 0.165), (x - 0.24, y + 0.21, 0.165), 0.014, "steel", 8)]
    b += [box((x + 0.28, y - 0.02, 0.0), (x + 0.32, y + 0.02, 0.30), "frame", 0.004), tube(smooth_path([(x - 0.40, y - 0.12, 0.52), (x - 0.66, y - 0.12, 0.72), (x - 0.72, y, 0.74), (x - 0.66, y + 0.12, 0.72), (x - 0.40, y + 0.12, 0.52)], 5), 0.013, "black", 6)]
    b += [soft((x - 0.28, y - 0.10, 0.645), (x - 0.02, y + 0.10, 0.80), "plastic_grey", 0.03), cyl((x - 0.15, y, 0.80), (x - 0.15, y, 0.94), 0.058, "alloy", 16)] + [cyl((x - 0.15, y, 0.82 + 0.025 * i), (x - 0.15, y, 0.832 + 0.025 * i), 0.078, "alloy", 16) for i in range(5)]
    b += [soft((x + 0.06, y - 0.12, 0.645), (x + 0.32, y + 0.12, 0.84), "black", 0.03), soft((x + 0.08, y - 0.10, 0.84), (x + 0.30, y + 0.10, 0.94), "yellow", 0.03), cyl((x + 0.19, y - 0.175, 0.74), (x + 0.19, y - 0.145, 0.74), 0.060, "steel", 18), cyl((x - 0.15, y - 0.175, 0.74), (x - 0.15, y - 0.145, 0.74), 0.125, "frame", 24)]
    b += [tube([(x - 0.15, y - 0.16, 0.865), (x + 0.19, y - 0.16, 0.80)], 0.007, "rubber", 4), tube([(x - 0.15, y - 0.16, 0.615), (x + 0.19, y - 0.16, 0.68)], 0.007, "rubber", 4), cyl((x + 0.40, y - 0.02, 0.62), (x + 0.40, y - 0.04, 0.62), 0.035, "white", 16)]
    coil = [(x - 0.10 + (0.20 + 0.012 * i / 6) * math.cos(i * math.pi / 6), y - 0.60 + (0.20 + 0.012 * i / 6) * math.sin(i * math.pi / 6), 0.018 + 0.010 * (i // 12)) for i in range(38)]
    b.append(tube(smooth_path([(x + 0.40, y - 0.03, 0.55), (x + 0.44, y - 0.22, 0.22), (x + 0.30, y - 0.46, 0.03)] + coil[4:], 2), 0.012, "yellow", 5))
    parts = {("body", "body"): S.painted(b), ("sign", "sign"): S.painted(words)}
    for nd, sy in (("fl", -0.215), ("fr", 0.215)): q = small_wheel(0.165, 0.055, 0.085); [place(o, (0, 0, 0), (0, 0, 90)) for o in q]; [place(o, (x - 0.24, y + sy, 0.165)) for o in q]; parts[("wheel", nd)] = S.painted(q)
    return parts


def build(spec): K.clear(); return {"tyres": tyres}[spec["kind"]](spec)
