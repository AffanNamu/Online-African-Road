"""The grounds of a public building in northern Nigeria (generic; first used round Lugard Hall in Kaduna, KAD-02): a mown lawn with a border of flowering shrubs, and a low white wall with railings and pillars.
Long side along X, front (the street) at -Y."""
from __future__ import annotations
import numpy as np
from kano_kit.geo import Part
from aro_blender import materials as AM
from transport_kit import surface as SB
from . import abuja as _AB, abuja_street as _AS                                      # noqa: F401  (registers the hedge and bloom colours)

REF = ["KAD-02"]


def _lawn(X, c, seed=91):
    """Mown grass: pale and dark mowing bands, a few dry patches."""
    P = X["P"]; m = SB.fbm(P, 0.7, 3, seed) - 0.5; f = SB.fbm(P, 9.0, 2, seed + 4) - 0.5; band = (np.floor(P[:, 0] / 1.75) % 2) * 0.12; dry = SB.smooth(0.62, 0.82, SB.fbm(P, 0.35, 3, seed + 8))
    rgb = c[None, :] * (0.94 + band + 0.35 * m + 0.35 * f)[:, None]; return rgb * (1 - 0.45 * dry[:, None]) + np.array([0.33, 0.28, 0.12]) * (0.45 * dry)[:, None], 0.015 * f, np.full(len(P), 0.1)


AM.LIBRARY.setdefault("lawn_mown", ((0.15, 0.27, 0.07), 0.95, 0.0, 0.0, "surface bake only: mown lawn")); SB.PATTERN["lawn_mown"] = _lawn


def lawn_a(lod):
    """20 x 14 m of mown grass in a stone edge, a border of clipped hedge and flowering bushes along its front and back, a round bed in the middle."""
    p = Part("lawn"); hx, hy = 9.85, 7.0; p.box(-hx, -hy, 0.0, hx, hy, 0.12, "lawn_mown", skip=("bottom",))
    if lod == 2: p.box(-hx + 0.6, hy - 1.3, 0.12, hx - 0.6, hy - 0.6, 0.75, "hedge_clipped", skip=("bottom",)); return p
    for s in (-1, 1):
        p.box(-hx, s * hy - 0.1, 0.0, hx, s * hy + 0.1, 0.20, "concrete", skip=("bottom",)); p.box(s * hx - 0.1, -hy, 0.0, s * hx + 0.1, hy, 0.20, "concrete", skip=("bottom",))
        for a, b in ((-hx + 0.6, -1.2), (1.2, hx - 0.6)): p.box(a, s * (hy - 0.9) - 0.32, 0.12, b, s * (hy - 0.9) + 0.32, 0.78, "hedge_clipped", skip=("bottom",))
    n = 12 if lod == 0 else 8; p.tube((0, 0, 0.12), (0, 0, 0.34), 2.1, 2.0, n, "concrete"); p.blob((0, 0, 0.62), (1.5, 1.5, 0.55), "hedge_shade", subdiv=1 if lod == 0 else 0, jitter=0.12, seed=3)
    for k in range(10 if lod == 0 else 4):
        x = -hx + 2.0 + (2 * hx - 4.0) * k / (9 if lod == 0 else 3); key = ("bloom_pink", "bloom_orange", "bloom_pink")[k % 3]
        for s in (-1, 1): p.blob((x, s * (hy - 1.75), 0.38), (0.42, 0.38, 0.32), key if (k + (s > 0)) % 2 else "hedge_shade", subdiv=0, jitter=0.16, seed=7 * k + s + 5)
    if lod == 0:
        for k in range(9): a = 2 * np.pi * k / 9; p.blob((1.45 * float(np.cos(a)), 1.45 * float(np.sin(a)), 0.55), (0.26, 0.26, 0.22), ("bloom_pink", "bloom_orange")[k % 2], subdiv=0, jitter=0.2, seed=50 + k)
    return p


def railing_a(lod):
    """12 m of a government compound's front: a low white wall, dark railings between white pillars with caps."""
    p = Part("railing"); W, D = "plaster_cream_light", "metal_dark" if "metal_dark" in AM.LIBRARY else "rubber"
    if lod == 2: p.box(-6.0, -0.12, 0.0, 6.0, 0.12, 0.6, W, skip=("bottom",)); return p
    p.box(-6.0, -0.13, 0.0, 6.0, 0.13, 0.55, W, skip=("bottom",))
    for k in range(4 if lod == 0 else 2):
        x = -5.75 + 11.5 * k / (3 if lod == 0 else 1); p.box(x - 0.24, -0.24, 0.0, x + 0.24, 0.24, 1.85, W, skip=("bottom",))
        if lod == 0: p.box(x - 0.31, -0.31, 1.85, x + 0.31, 0.31, 1.98, W, skip=())
    for z in (0.72, 1.55): p.box(-5.7, -0.025, z, 5.7, 0.025, z + 0.05, D, skip=("left", "right"))
    if lod == 0:
        for k in range(46): x = -5.45 + 0.2422 * k; p.box(x - 0.012, -0.012, 0.55, x + 0.012, 0.012, 1.72, D, skip=("bottom", "top"))
    return p


def flags_a(lod):
    """Five white poles in a row, 18 m long and 11 m high, on a low stone kerb with flowers, each with the green, white and green flag waving to +X."""
    p = Part("flags"); H = 11.0; p.box(-9.6, -0.7, 0.0, 9.6, 0.7, 0.28, "concrete", skip=("bottom",))
    if lod < 2: p.box(-9.4, -0.5, 0.28, 9.4, 0.5, 0.62 if lod == 0 else 0.5, "hedge_clipped", skip=("bottom",))
    for k in range(5):
        x = -8.9 + 3.9 * k; h = H - 0.35 * abs(k - 2); p.tube((x, 0, 0.28), (x, 0, h), 0.075, 0.045, 8 if lod == 0 else 4 if lod == 1 else 3, "paint_white", caps=(False, lod == 0))
        if lod == 2:
            p.face([(x + 0.05, 0, h - 1.7), (x + 2.7, 0, h - 1.7), (x + 2.7, 0, h - 0.15), (x + 0.05, 0, h - 0.15)], "flag_green"); p.face([(x + 0.05, 0, h - 0.15), (x + 2.7, 0, h - 0.15), (x + 2.7, 0, h - 1.7), (x + 0.05, 0, h - 1.7)], "flag_green"); continue
        if lod == 0:
            p.blob((x, 0, h + 0.08), (0.12, 0.12, 0.12), "paint_white", subdiv=0)
            for s in (-1, 1): p.blob((x + 1.4, 0.32 * s, 0.68), (0.36, 0.2, 0.2), ("bloom_pink", "bloom_orange")[(k + (s > 0)) % 2], subdiv=0, jitter=0.2, seed=k * 3 + s + 4)
        n = 15 if lod == 0 else 3; wave = lambda t: (x + 0.05 + 2.65 * t, 0.34 * t * float(np.sin(2.2 * np.pi * t + k * 1.3)), -0.30 * t * t)
        for i in range(n):
            (xa, ya, da), (xb, yb, db) = wave(i / n), wave((i + 1) / n); key = "paint_white" if i // (n // 3) == 1 else "flag_green"; q = [(xa, ya, h - 1.7 + da), (xb, yb, h - 1.7 + db), (xb, yb, h - 0.15 + db), (xa, ya, h - 0.15 + da)]; p.face(q, key); p.face(q[::-1], key)
    return p
