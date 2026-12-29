"""Centrepieces for roundabouts (owner, 27 December 2026: "some of them with a flower, some of them water is flowing in the roundabout, some of them maybe bold design"). All are designs of this game, not copies of real monuments.
Every piece is round and stands in the middle of an island; its front is anywhere. The moving water of the fountain and of the calabashes is drawn by the game (World/FountainWater.cs); here stand the pools and bowls."""
from __future__ import annotations
import math
import numpy as np
from kano_kit.geo import Part
from aro_blender import materials as AM
from transport_kit import surface as SB
from . import abuja as _AB, abuja_street as _AS, patterns as _PT                     # noqa: F401  (register the hedge, bloom and gold colours)


def _pool(X, c, seed=17):
    """Clear water in a tiled pool: pale tiles under blue green, bright ripple lines."""
    P = X["P"]; f = SB.fbm(P, 0.9, 3, seed) - 0.5; r = np.abs(SB.fbm(P, 2.2, 2, seed + 5) - 0.5); line = 1 - SB.smooth(0.0, 0.05, r)
    return c[None, :] * (1 + 0.3 * f)[:, None] + 0.16 * line[:, None], 0.01 * line, np.full(len(P), 0.85)


def _render(X, c, seed=23):
    """Smooth painted render with a little dust at the foot."""
    P = X["P"]; f = SB.fbm(P, 1.4, 3, seed) - 0.5; low = 1 - SB.smooth(0.1, 0.9, P[:, 2]); return c[None, :] * (1 + 0.10 * f)[:, None] * (1 - 0.16 * low)[:, None], 0.008 * f, np.full(len(P), 0.45)


for _k, _c, _p in (("pool_water", (0.10, 0.33, 0.38), _pool), ("rbt_white", (0.80, 0.78, 0.72), _render), ("rbt_gold", (0.78, 0.50, 0.09), _render), ("rbt_black", (0.035, 0.035, 0.042), _render), ("rbt_clay", (0.42, 0.17, 0.08), _render), ("rbt_teal", (0.03, 0.27, 0.27), _render),
                   ("bloom_red", (0.58, 0.05, 0.05), SB._foliage), ("bloom_yellow", (0.75, 0.52, 0.06), SB._foliage), ("bloom_white", (0.78, 0.76, 0.70), SB._foliage)):
    AM.LIBRARY.setdefault(_k, (_c, 0.6, 0.0, 0.0, "surface bake only: roundabout centrepieces")); SB.PATTERN.setdefault(_k, _p)

TAU = 2 * math.pi


def _at(r, a, z=0.0): return (r * math.cos(a), r * math.sin(a), z)


def _lathe(p, prof, seg, key, x=0.0, y=0.0, caps=(False, True)):
    """A round body from (radius, height) pairs."""
    from mathutils import Vector
    p.ring_tube([[Vector((x + r * math.cos(TAU * k / seg), y + r * math.sin(TAU * k / seg), z)) for k in range(seg)] for r, z in prof], key, caps=caps)


def _wreath(p, r, z, n, size, keys, lod, seed):
    """A ring of flowering clumps."""
    for k in range(n): a = TAU * (k + 0.5) / n; p.blob(_at(r, a, max(z, size * 0.99)), (size * 1.25, size * 1.25, size * 0.8), keys[k % len(keys)], subdiv=0, jitter=0.22, seed=seed + k)


def _basin(p, r, h, seg, lod, key="rbt_white"):
    """A round pool with a broad rim, its floor of water."""
    _lathe(p, [(r + 0.45, 0.0), (r + 0.45, h * 0.55), (r + 0.62, h * 0.72), (r + 0.62, h), (r + 0.02, h), (r, h - 0.22)], seg, key, caps=(False, False)); _lathe(p, [(r, h - 0.24), (0.02, h - 0.24)], seg, "pool_water", caps=(False, False))


def fountain_a(lod):
    """A round pool 17 m wide with three bowls on a turned column; flowers stand round it."""
    p = Part("fountain"); seg = (40, 20, 10)[lod]; s2 = (24, 12, 8)[lod]; W = "rbt_white"
    if lod == 2:
        _lathe(p, [(11.0, 0.0), (10.2, 0.55), (8.7, 0.45)], 10, "bloom_red", caps=(False, False)); _lathe(p, [(8.65, 0.0), (8.6, 0.95), (8.0, 0.95)], 10, W, caps=(False, False)); _lathe(p, [(8.0, 0.72), (0.02, 0.72)], 10, "pool_water", caps=(False, False))
        for r, z, foot in ((3.1, 2.75, 1.0), (2.0, 4.55, 0.7), (1.1, 6.05, 0.4)): _lathe(p, [(foot, 0.7 if r > 3 else z - 1.3), (foot, z), (r, z + 0.7), (0.05, z + 0.7)], 6, W, caps=(False, False))
        _lathe(p, [(0.34, 6.7), (0.03, 7.9)], 5, "gold_dome", caps=(False, True)); return p
    _basin(p, 8.0, 0.95, seg, lod); _lathe(p, [(3.3, 0.6), (3.3, 0.98), (1.5, 1.2), (1.05, 1.7), (0.9, 2.4), (1.3, 2.7)], s2, W, caps=(False, False))
    for r, z, foot in ((3.1, 2.75, 1.25), (2.0, 4.55, 0.75), (1.1, 6.05, 0.45)):
        _lathe(p, [(foot, z), (r * 0.72, z + 0.28), (r, z + 0.62), (r, z + 0.74), (r - 0.16, z + 0.74), (r - 0.2, z + 0.62)], s2, W, caps=(False, False)); _lathe(p, [(r - 0.18, z + 0.64), (0.02, z + 0.64)], s2, "pool_water", caps=(False, False))
    _lathe(p, [(0.62, 3.3), (0.5, 3.9), (0.75, 4.6)], s2, W, caps=(False, False)); _lathe(p, [(0.42, 5.1), (0.34, 5.6), (0.45, 6.1)], s2, W, caps=(False, False)); _lathe(p, [(0.26, 6.65), (0.34, 7.0), (0.12, 7.35), (0.2, 7.55), (0.03, 7.9)], s2 if lod < 2 else 6, "gold_dome", caps=(False, True))
    if lod < 2:
        for k in range(8 if lod == 0 else 4): x, y, _ = _at(6.1, TAU * k / (8 if lod == 0 else 4)); _lathe(p, [(0.42, 0.6), (0.36, 1.0), (0.5, 1.15), (0.2, 1.3)], 8, "gold_dome", x, y)      # the nozzles the jets come from
        _lathe(p, [(11.2, 0.0), (11.2, 0.22), (11.0, 0.24), (8.7, 0.24)], seg, "concrete", caps=(False, False)); _wreath(p, 10.0, 0.36, 44 if lod == 0 else 18, 0.5 if lod == 0 else 0.95, ("bloom_red", "bloom_white", "bloom_yellow", "bloom_white"), lod, 5)
    else: _lathe(p, [(11.0, 0.0), (10.6, 0.5), (9.2, 0.5), (9.0, 0.0)], seg, "bloom_red", caps=(False, False))
    return p


def flowers_a(lod):
    """A flower hill 24 m wide: rings of red, yellow, white and pink flowers between clipped hedges, rising to a clipped cone."""
    p = Part("flowers"); seg = (40, 20, 10)[lod]
    if lod == 2:
        for r0, z0, r1, z1, key in ((12.25, 0.0, 12.0, 0.34, "concrete"), (12.0, 0.34, 10.4, 0.95, "bloom_red"), (10.4, 0.95, 9.0, 1.05, "bloom_yellow"), (9.0, 1.05, 8.3, 1.24, "hedge_clipped"), (8.3, 1.24, 6.9, 1.4, "bloom_white"), (6.9, 1.4, 5.6, 1.6, "bloom_red"), (5.6, 1.6, 4.9, 1.75, "hedge_clipped"), (4.9, 1.75, 1.9, 1.95, "bloom_yellow")): _lathe(p, [(r0, z0), (r1, z1)], 10, key, caps=(False, False))
        _lathe(p, [(1.9, 1.5), (1.2, 3.3), (0.05, 5.5)], 6, "hedge_clipped", caps=(False, True)); return p
    _lathe(p, [(12.0, 0.0), (12.0, 0.26), (11.7, 0.28), (9.5, 0.62), (6.0, 1.15), (3.0, 1.6), (0.05, 1.75)], seg, "lawn_mown" if "lawn_mown" in AM.LIBRARY else "hedge_shade", caps=(False, False)); _lathe(p, [(12.25, 0.0), (12.25, 0.34), (11.95, 0.34)], seg, "concrete", caps=(False, False))
    rows = ((11.0, 0.52, 56, 0.44, ("bloom_red",)), (9.9, 0.72, 50, 0.44, ("bloom_yellow",)), (7.4, 1.12, 38, 0.44, ("bloom_white", "bloom_pink")), (6.4, 1.28, 32, 0.44, ("bloom_red",)), (4.0, 1.72, 20, 0.42, ("bloom_yellow", "bloom_orange")))
    for i, (r, z, n, s, keys) in enumerate(rows):
        if lod == 2: _lathe(p, [(r + s, z - 0.3), (r + s * 0.5, z + 0.2), (r - s * 0.5, z + 0.2), (r - s, z - 0.3)], seg, keys[0], caps=(False, False))
        else: _wreath(p, r, z, n if lod == 0 else n // 2, s if lod == 0 else s * 1.8, keys, lod, 31 * i)
    for r, z in ((8.65, 0.82), (5.2, 1.36)): _lathe(p, [(r + 0.32, z - 0.25), (r + 0.32, z + 0.42), (r - 0.32, z + 0.42), (r - 0.32, z - 0.25)], seg, "hedge_clipped", caps=(False, False))
    _lathe(p, [(1.9, 1.5), (1.75, 2.0), (1.2, 3.3), (0.6, 4.6), (0.05, 5.5)], (18, 10, 7)[lod], "hedge_clipped", caps=(False, True))
    return p


def crown_a(lod):
    """Bold design: six golden blades rise from a black stone star and lean together into a crown 15 m high, a white globe held in the middle."""
    p = Part("crown"); seg = (32, 16, 8)[lod]; G = "rbt_gold"; n = (12, 6, 2)[lod]
    _lathe(p, [(8.6, 0.0), (6.2, 1.2), (0.05, 1.2)] if lod == 2 else [(8.6, 0.0), (8.6, 0.4), (7.4, 0.4), (7.4, 0.8), (6.2, 0.8), (6.2, 1.2), (0.05, 1.2)], seg, "rbt_black", caps=(False, False))
    for k in range(6):
        a = TAU * k / 6; ca, sa = math.cos(a), math.sin(a); prev = None
        for i in range(n + 1):                                                                       # a blade: wide at its foot, swinging out and in again, ending in a point
            t = i / n; r = 4.6 + 1.9 * math.sin(math.pi * t * 0.95) - 3.0 * t * t; z = 1.15 + 13.8 * t; w = 1.55 * (1 - t) ** 0.8 + 0.06; th = 0.34 * (1 - t) + 0.05; tw = 0.55 * t; o = (r * ca, r * sa); u = (-math.sin(a + tw), math.cos(a + tw)); v = (math.cos(a + tw), math.sin(a + tw))
            q = [(o[0] + u[0] * w * s + v[0] * th * d, o[1] + u[1] * w * s + v[1] * th * d, z) for s, d in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            if prev:
                for j in range(4): p.face([prev[j], prev[(j + 1) % 4], q[(j + 1) % 4], q[j]], G)
            prev = q
        p.face(prev, G)
    p.blob((0, 0, 6.4), (2.0, 2.0, 2.0), "rbt_white", subdiv=(3, 2, 0)[lod]); p.tube((0, 0, 1.2), (0, 0, 4.6), 0.5, 0.32, (14, 8, 3)[lod], "rbt_black", caps=(False, False))
    if lod < 2: _wreath(p, 9.7, 0.3, 40 if lod == 0 else 16, 0.5 if lod == 0 else 1.0, ("bloom_yellow", "bloom_white"), lod, 71)
    else: _lathe(p, [(10.4, 0.0), (10.0, 0.5), (9.2, 0.5), (9.0, 0.0)], seg, "bloom_yellow", caps=(False, False))
    return p


def drums_a(lod):
    """Bold design: three tall hourglass talking drums, 9, 7.5 and 6 m, standing on a round step with bands of colour."""
    p = Part("drums"); seg = (28, 14, 8)[lod]
    if lod == 2:
        _lathe(p, [(9.4, 0.0), (8.6, 0.5), (7.8, 0.4)], 8, "bloom_red", caps=(False, False)); _lathe(p, [(7.6, 0.0), (6.4, 0.9), (0.05, 0.9)], 8, "rbt_white", caps=(False, False))
        for i, (h, r, a) in enumerate(((9.0, 1.75, 0.3), (7.5, 1.5, 0.3 + TAU / 3), (6.0, 1.3, 0.3 + 2 * TAU / 3))): x, y, _ = _at(2.9, a); _lathe(p, [(r, 0.88), (r * 0.52, 0.88 + 0.5 * h), (r, 0.88 + h)], 7, ("rbt_clay", "rbt_teal", "rbt_gold")[i], x, y, caps=(False, True))
        return p
    _lathe(p, [(7.6, 0.0), (7.6, 0.45), (6.4, 0.45), (6.4, 0.9), (0.05, 0.9)], seg, "rbt_white", caps=(False, False))
    for i, (h, r, a) in enumerate(((9.0, 1.75, 0.3), (7.5, 1.5, 0.3 + TAU / 3), (6.0, 1.3, 0.3 + 2 * TAU / 3))):
        x, y, _ = _at(2.9, a); z = 0.88; key = ("rbt_clay", "rbt_teal", "rbt_gold")[i]
        _lathe(p, [(r, z), (r, z + 0.05 * h), (r * 0.98, z + 0.10 * h), (r * 0.55, z + 0.40 * h), (r * 0.5, z + 0.5 * h), (r * 0.55, z + 0.60 * h), (r * 0.98, z + 0.90 * h), (r, z + 0.95 * h), (r, z + h)], seg, key, x, y, caps=(False, False)); _lathe(p, [(r * 0.98, z + h - 0.02), (0.02, z + h + 0.05)], seg, "rbt_white", x, y, caps=(False, False))
        for q in (0.03, 0.5, 0.97): rr = r * (0.52 if q == 0.5 else 1.02); _lathe(p, [(rr, z + q * h - 0.22), (rr + 0.12, z + q * h - 0.12), (rr + 0.12, z + q * h + 0.12), (rr, z + q * h + 0.22)], seg, "rbt_black" if i != 1 else "rbt_gold", x, y, caps=(False, False))
        if lod == 0:                                                                                 # the leather cords from rim to rim
            for k in range(16): b = TAU * k / 16; p.path_tube([(x + rr * math.cos(b), y + rr * math.sin(b), z + q * h) for rr, q in ((r * 1.05, 0.06), (r * 0.62, 0.42), (r * 0.62, 0.58), (r * 1.05, 0.94))], [0.035] * 4, 4, "rbt_white", caps=(False, False))
    if lod < 2: _wreath(p, 8.7, 0.3, 36 if lod == 0 else 15, 0.5 if lod == 0 else 1.0, ("bloom_orange", "bloom_red"), lod, 91)
    else: _lathe(p, [(9.4, 0.0), (9.0, 0.5), (8.2, 0.5), (8.0, 0.0)], seg, "bloom_red", caps=(False, False))
    return p


def calabash_a(lod):
    """Water design: three great clay calabashes on a rock lean over a pool and pour into it."""
    p = Part("calabash"); seg = (40, 20, 10)[lod]; s2 = (20, 12, 7)[lod]; _basin(p, 7.4, 0.85, seg, lod, "rbt_clay"); _lathe(p, [(3.7, 0.3), (3.3, 1.3), (2.3, 2.3), (1.5, 3.0), (0.05, 3.3)], (11, 8, 5)[lod], "concrete_dark", caps=(False, False))
    from mathutils import Matrix, Vector
    if lod == 2:
        for k in range(3): p.blob(_at(2.1, TAU * k / 3 + 0.5, 4.25), (1.7, 1.7, 1.5), "rbt_clay", subdiv=0)
        _lathe(p, [(9.6, 0.0), (9.0, 0.5), (8.2, 0.4)], 8, "bloom_pink", caps=(False, False)); return p
    for k in range(3):
        a = TAU * k / 3 + 0.5; m = p.mark(); r = 1.55; _lathe(p, [(0.5, -1.35), (1.1, -1.1), (r, -0.1), (1.35, 0.75), (0.75, 1.25), (0.62, 1.55), (0.85, 1.8), (0.72, 1.8), (0.5, 1.5)], s2, "rbt_clay", caps=(True, False))
        if lod == 0:
            for z, rr in ((-0.1, r + 0.02), (0.35, 1.52)): _lathe(p, [(rr, z - 0.1), (rr + 0.05, z), (rr, z + 0.1)], s2, "rbt_white", caps=(False, False))
        p.xform(m, Matrix.Translation(Vector(_at(2.1, a, 4.25))) @ Matrix.Rotation(a, 4, "Z") @ Matrix.Rotation(math.radians(108), 4, "Y"))
    if lod < 2: _wreath(p, 8.9, 0.3, 38 if lod == 0 else 16, 0.5 if lod == 0 else 1.0, ("bloom_pink", "bloom_white", "bloom_yellow"), lod, 111)
    else: _lathe(p, [(9.6, 0.0), (9.2, 0.5), (8.4, 0.5), (8.2, 0.0)], seg, "bloom_pink", caps=(False, False))
    return p
