"""Street trade and street furniture of Lagos Island (generic, no names or brands; LAG-03): the umbrellas, tables, basins and clothes rails that line the kerbs of the market streets, and the concrete power poles above them.
Long side along the road, front (the road) at -Y. Narrow on purpose: they stand on the 2 to 3 m between the kerb and the shopfronts."""
from __future__ import annotations
import math
from kano_kit.geo import Part
from aro_blender import materials as AM
from transport_kit import surface as SB

CLOTH = {"umb_yellow": (0.80, 0.62, 0.12), "umb_red": (0.62, 0.13, 0.11), "umb_blue": (0.13, 0.27, 0.52), "umb_green": (0.12, 0.38, 0.22), "umb_white": (0.80, 0.78, 0.72), "umb_pink": (0.72, 0.36, 0.42)}
for _k, _c in CLOTH.items(): AM.LIBRARY.setdefault(_k, (_c, 0.85, 0.0, 0.0, "surface bake only: umbrella cloth and hung clothes")); SB.PATTERN[_k] = SB._cloth
CON, GAL, WOOD = "concrete", "metal_galvanised", "wood_door"
GOODS = ["flower_red", "plaster_ochre", "leaf_green", "paint_orange", "burlap", "umb_white"]


def umbrella(p, x, y, r, h, a, b, lod, turn=0.0):
    """A trader's umbrella: panels of two colours in turn, a drooping rim, a steel pole."""
    n = 8 if lod == 0 else 6 if lod == 1 else 4; top = (x, y, h + 0.42); P = [(x + r * math.cos(2 * math.pi * k / n + turn), y + r * math.sin(2 * math.pi * k / n + turn), h) for k in range(n)]
    for k in range(n):
        q0, q1 = P[k], P[(k + 1) % n]; key = a if k % 2 == 0 else b; p.face([q0, q1, top], key); p.face([q1, q0, (x, y, h + 0.36)], key)
        if lod == 0: d = lambda q: (q[0] + (q[0] - x) * 0.02, q[1] + (q[1] - y) * 0.02, h - 0.16); i = lambda q, z: (x + (q[0] - x) * 0.97, y + (q[1] - y) * 0.97, z); p.face([d(q0), d(q1), q1, q0], key); p.face([i(q0, h), i(q1, h), i(q1, h - 0.16), i(q0, h - 0.16)], key)
    if lod < 2: p.tube((x, y, 0.0), (x, y, h + 0.4), 0.025, 0.025, 5 if lod == 0 else 3, GAL)


def table(p, x, y, w, d, h, lod, seed, heaps=4):
    p.box(x - w / 2, y - d / 2, h - 0.06, x + w / 2, y + d / 2, h, WOOD)
    if lod == 0:
        for sx in (-1, 1):
            for sy in (-1, 1): p.box(x + sx * (w / 2 - 0.05) - 0.03, y + sy * (d / 2 - 0.05) - 0.03, 0.0, x + sx * (w / 2 - 0.05) + 0.03, y + sy * (d / 2 - 0.05) + 0.03, h - 0.06, WOOD)
        for k in range(heaps):
            gx = x - w / 2 + w * (k + 0.5) / heaps
            for m, gy in enumerate((y - d * 0.22, y + d * 0.24)): p.blob((gx, gy, h + 0.07), (w / heaps * 0.42, d * 0.2, 0.13), GOODS[(seed + k * 2 + m * 3) % len(GOODS)], subdiv=0, jitter=0.15, seed=seed * 7 + k * 3 + m)
    else: p.box(x - w / 2 + 0.05, y - d / 2 + 0.05, h, x + w / 2 - 0.05, y + d / 2 - 0.05, h + 0.14, GOODS[seed % len(GOODS)])


def basin(p, x, y, r, key, lod, seed):
    if lod: return
    p.tube((x, y, 0.0), (x, y, 0.26), r * 0.75, r, 8, "umb_blue" if seed % 2 else GAL); p.blob((x, y, 0.27), (r * 0.85, r * 0.85, 0.12), key, subdiv=0, jitter=0.2, seed=seed)


def rail(p, x0, x1, y, h, lod, seed):
    """A clothes rail: a bar on two feet, shirts and dresses side by side."""
    keys = list(CLOTH); n = 9 if lod == 0 else 3 if lod == 1 else 1
    if lod < 2:
        for x in (x0, x1): p.tube((x, y, 0.0), (x, y, h), 0.02, 0.02, 4, GAL)
        p.tube((x0, y, h), (x1, y, h), 0.02, 0.02, 4, GAL)
    for k in range(n): a = x0 + 0.06 + (x1 - x0 - 0.12) * k / n; w = (x1 - x0 - 0.12) / n; low = h - (0.75 + 0.35 * ((k * 5 + seed) % 3) / 2 if lod == 0 else 0.95); p.box(a + 0.01, y - 0.14, low, a + w - 0.01, y + 0.14, h - 0.04, keys[(k * 2 + seed) % len(keys)])


def traders_a(lod):
    p = Part("traders")
    for k, (x, a, b) in enumerate(((-3.3, "umb_yellow", "umb_yellow"), (-1.1, "umb_red", "umb_white"), (1.2, "umb_blue", "umb_white"), (3.4, "umb_green", "umb_yellow"))):
        umbrella(p, x, -0.05, 1.08, 2.05 + 0.07 * ((k * 3) % 4), a, b, lod, 0.2 + 0.3 * k)
        if lod < 2 or k % 2 == 0: table(p, x + 0.1, 0.1, 1.5, 0.75, 0.74, lod, k, 4)
    for k, x in enumerate((-4.4, -2.2, 0.05, 2.3, 4.45)): basin(p, x, -0.55, 0.27, GOODS[(k * 2 + 1) % len(GOODS)], lod, k)
    if lod == 0: p.box(-0.35, 0.62, 0.0, 0.05, 0.98, 0.42, "umb_blue"); p.box(2.1, 0.6, 0.0, 2.5, 0.95, 0.4, "umb_red")
    return p


def traders_b(lod):
    p = Part("traders")
    umbrella(p, -2.6, 0.0, 1.1, 2.12, "umb_red", "umb_yellow", lod, 0.3); table(p, -2.6, 0.1, 1.6, 0.8, 0.74, lod, 2, 5)
    umbrella(p, 2.7, 0.0, 1.1, 2.05, "umb_blue", "umb_blue", lod, 0.1); table(p, 2.7, 0.05, 1.6, 0.8, 0.5, lod, 4, 5)
    rail(p, -1.2, 1.3, 0.35, 1.75, lod, 1)
    if lod < 2: rail(p, -1.0, 1.0, -0.45, 1.3, lod, 4)
    if lod == 0:
        for k in range(8): p.box(1.75 - 0.24 * k - 0.09, -0.95, 0.0, 1.75 - 0.24 * k + 0.09, -0.66, 0.09, ("wood_door", "umb_red", "umb_white", "umb_blue")[k % 4])                   # shoes in a row on the kerb
    return p


def power_pole_a(lod):
    """A concrete low-voltage pole, 9.6 m, with its two crossarms, insulators, a fuse box and the coils of wire that hang on every pole of the old town."""
    p = Part("pole"); p.tube((0, 0, 0), (0, 0, 9.6), 0.17, 0.10, (8, 5, 3)[lod], CON)
    for z in (9.1, 8.3) if lod < 2 else (9.1,): p.box(-1.1, -0.05, z - 0.05, 1.1, 0.05, z + 0.05, GAL)
    if lod < 2:
        p.box(-0.22, -0.36, 5.6, 0.22, -0.12, 6.3, "metal_gate_black")
        for z in (9.15, 8.35):
            for x in (-1.0, -0.5, 0.5, 1.0): p.tube((x, 0, z), (x, 0, z + 0.2), 0.05, 0.03, 5 if lod == 0 else 3, "umb_white")
    if lod == 0:
        for k in range(4):
            c, r = (0.05 * (k % 2), -0.02, 7.6 - 0.22 * k), 0.30 + 0.05 * k; q = [(c[0] + r * math.cos(t * math.pi / 5), c[1] - 0.12 + 0.05 * math.sin(3 * t), c[2] + r * 0.8 * math.sin(t * math.pi / 5)) for t in range(10)]
            for i in range(10): p.tube(q[i], q[(i + 1) % 10], 0.018, 0.018, 3, "metal_gate_black", caps=(True, True))
    return p
