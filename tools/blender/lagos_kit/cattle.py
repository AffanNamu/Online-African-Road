"""The cattle market of a northern town (generic; first used in Mubi, one of the great cattle markets of the north-east): white and red zebu with lyre horns behind rails of poles, a trough. Long side along X, front (the road) at -Y."""
from __future__ import annotations
import math
from kano_kit.geo import Part
from aro_blender import materials as AM
from transport_kit import surface as SB

for _k, _c in {"zebu_white": (0.78, 0.74, 0.66), "zebu_red": (0.36, 0.17, 0.10), "zebu_grey": (0.50, 0.47, 0.43), "horn": (0.52, 0.46, 0.36)}.items():
    AM.LIBRARY.setdefault(_k, (_c, 0.85, 0.0, 0.0, "surface bake only: hide and horn of the cattle")); SB.PATTERN[_k] = lambda X, c: SB._plaster(X, c, 7, 0.05, 0.05, 0.18, 0.12)


def zebu(p, x, y, turn, key, lod, s=1.0, down=False):
    """One zebu 2.3 m long and 1.45 m at the hump; `down` = the head is lowered to eat."""
    ca, sa = math.cos(turn), math.sin(turn); w = lambda a, b, z: (x + s * (a * ca - b * sa), y + s * (a * sa + b * ca), s * z)
    ring = lambda a, hw, z0, z1: [w(a, -hw * 0.6, z0), w(a, hw * 0.6, z0), w(a, hw, (z0 + z1) * 0.5), w(a, hw * 0.45, z1), w(a, -hw * 0.45, z1), w(a, -hw, (z0 + z1) * 0.5)]
    if lod == 2:
        a = [w(-0.8, -0.27, 0.0), w(0.75, -0.27, 0.0), w(0.75, 0.27, 0.0), w(-0.8, 0.27, 0.0)]; t = [w(-0.8, 0.0, 1.25), w(0.8, 0.0, 1.35)]
        p.face([a[0], a[1], t[1], t[0]], key); p.face([a[2], a[3], t[0], t[1]], key); p.face([a[1], a[2], t[1]], key); return
    p.ring_tube([ring(-0.95, 0.20, 0.78, 1.12), ring(-0.70, 0.30, 0.62, 1.24), ring(0.0, 0.34, 0.55, 1.20), ring(0.55, 0.30, 0.60, 1.28), ring(0.85, 0.17, 0.80, 1.22)] if lod == 0 else [ring(-0.9, 0.26, 0.65, 1.2), ring(0.80, 0.26, 0.62, 1.25)], key, smooth=lod == 0)
    hz = 0.62 if down else 1.22; hx = 1.30 if down else 1.28
    p.tube(w(0.78, 0.0, 1.05), w(hx - 0.08, 0.0, hz), 0.17 * s, 0.11 * s, 6 if lod == 0 else 3, key); p.tube(w(hx - 0.12, 0.0, hz + 0.05), w(hx + 0.30, 0.0, hz - 0.20), 0.13 * s, 0.075 * s, 6 if lod == 0 else 3, key)
    if lod == 0:
        p.blob(w(0.52, 0.0, 1.32), (0.24 * s, 0.13 * s, 0.17 * s), key, subdiv=0)
        for q in (-1, 1): p.path_tube([w(hx - 0.06, 0.07 * q, hz + 0.14), w(hx - 0.02, 0.30 * q, hz + 0.32), w(hx + 0.02, 0.36 * q, hz + 0.58), w(hx, 0.27 * q, hz + 0.80)], [0.035 * s, 0.03 * s, 0.022 * s, 0.008 * s], 4, "horn"); p.face([w(hx - 0.1, 0.1 * q, hz + 0.05), w(hx - 0.14, 0.29 * q, hz), w(hx - 0.08, 0.12 * q, hz - 0.08)][::q], key); p.face([w(hx - 0.1, 0.1 * q, hz + 0.05), w(hx - 0.14, 0.29 * q, hz), w(hx - 0.08, 0.12 * q, hz - 0.08)][::-q], key)
        p.tube(w(-0.95, 0.0, 1.10), w(-1.03, 0.0, 0.45), 0.025 * s, 0.03 * s, 3, key)
    for k, (a, b) in enumerate(((-0.72, -0.17), (-0.72, 0.17), (0.58, -0.17), (0.58, 0.17))):
        d = (0.07, -0.06, -0.05, 0.08)[k]
        if lod == 0 or k in (0, 3): p.tube(w(a, b, 0.72), w(a + d, b, 0.0), 0.085 * s, 0.05 * s, 4 if lod == 0 else 3, key, caps=(False, False))


HERD = [(-6.4, -1.5, 0.3, "zebu_white", 1.0, False), (-4.1, 1.4, 1.2, "zebu_white", 0.95, True), (-2.6, -1.2, -0.5, "zebu_red", 1.0, False), (-0.6, 1.6, 2.7, "zebu_white", 1.05, False), (1.1, -1.4, 0.2, "zebu_grey", 0.95, False), (2.9, 1.1, -1.0, "zebu_white", 1.0, True), (4.9, -1.2, 2.4, "zebu_red", 0.9, False), (6.4, 1.5, 0.9, "zebu_white", 1.0, False)]


def cattle_a(lod):
    """A pen 17 x 7 m with eight animals and a trough."""
    p = Part("cattle"); W = "timber_pole"
    for k, (x, y, a, key, s, down) in enumerate(HERD):
        if lod < 2 or k % 2 == 0: zebu(p, x, y, a, key, lod, s, down)
    if lod == 0:
        for sy in (-3.4, 3.4):
            for k in range(8): x = -8.4 + 2.4 * k; p.tube((x, sy, 0.0), (x + 0.04 * (k % 3 - 1), sy, 1.45), 0.06, 0.05, 4, W, caps=(False, True))
        for sx in (-8.4, 8.4):
            for k in (-1, 0, 1): p.tube((sx, 1.15 * k, 0.0), (sx, 1.15 * k, 1.4), 0.06, 0.05, 4, W, caps=(False, True))
    for z in ((0.62, 1.18) if lod == 0 else (0.95,)):
        for sy in (-3.4, 3.4): p.tube((-8.4, sy, z), (8.4, sy, z + 0.05), 0.045, 0.04, 4 if lod == 0 else 3, W, caps=(False, False))
        if lod < 2:
            for sx in (-8.4, 8.4): p.tube((sx, -3.4, z), (sx, 3.4, z - 0.04), 0.045, 0.04, 4 if lod == 0 else 3, W, caps=(False, False))
    if lod < 2: p.box(-3.6, 2.55, 0.0, 1.4, 3.05, 0.42, "concrete", skip=("bottom",))
    if lod == 0: p.box(-3.5, 2.63, 0.40, 1.3, 2.97, 0.43, "water_brown", skip=("bottom",))
    return p
