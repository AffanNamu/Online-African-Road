"""What stands along Abuja's streets (generic, no names or brands): the city's green taxis with a white band waiting at the kerb, and clipped hedges with flowering bushes in kerbed beds.
Long side along the road, front (the road) at -Y."""
from __future__ import annotations
from kano_kit.geo import Part
from aro_blender import materials as AM
from transport_kit import surface as SB
from transport_kit.family_k import prism_y

for _k, _c, _p in (("taxi_green", (0.03, 0.30, 0.14), SB._painted_metal), ("taxi_white", (0.86, 0.87, 0.85), SB._painted_metal), ("hedge_clipped", (0.13, 0.27, 0.07), SB._foliage), ("hedge_shade", (0.08, 0.18, 0.05), SB._foliage),
                   ("bloom_pink", (0.52, 0.13, 0.28), SB._foliage), ("bloom_orange", (0.62, 0.30, 0.10), SB._foliage)):
    AM.LIBRARY.setdefault(_k, (_c, 0.75, 0.0, 0.0, "surface bake only: Abuja street furniture")); SB.PATTERN.setdefault(_k, _p)
GRN, WHT, GAL, GLS, BLK = "taxi_green", "taxi_white", "metal_galvanised", "glass_dark", "rubber"
L, W, H = 4.45, 1.74, 1.43


def saloon(p, cx, lod, body=GRN, band=WHT, d=1):
    """A generic saloon, nose towards d along x: a shaped body, raked screens, side windows, the band along the doors, a roof lamp."""
    hl, hw = L / 2, W / 2; X = lambda x: cx + d * x
    lower = [(-hl, 0.36), (hl - 0.04, 0.36), (hl, 0.58), (hl - 0.10, 0.76), (hl - 1.05, 0.92), (-hl + 0.72, 0.97), (-hl + 0.05, 0.92), (-hl - 0.02, 0.62)]
    cabin = [(hl - 1.12, 0.90), (hl - 1.78, 1.36), (hl - 2.05, H), (-hl + 1.32, H), (-hl + 1.02, 1.37), (-hl + 0.50, 0.94)]
    if lod == 2: lower = [lower[i] for i in (0, 1, 3, 4, 6)]; cabin = [cabin[i] for i in (0, 1, 4, 5)]
    pr = lambda pts, y0, y1, key: prism_y(p, [(X(x), z) for x, z in (pts if d > 0 else pts[::-1])], y0, y1, key)
    pr(lower, -hw, hw, body); pr(cabin, -hw + 0.13, hw - 0.13, body)
    def quad(q, key, flip):
        q = q[::-1] if flip != (d < 0) else q
        p.face(q, key)
    for s in (-1, 1):                                                                                                    # side windows: two a side, or one from afar
        y = s * (hw - 0.13 + 0.012)
        for x0, x1, t0, t1 in (((-1.52, 1.0, -1.12, 0.40),) if lod == 2 else ((-1.52, -0.34, -1.12, -0.34), (-0.26, 1.0, -0.26, 0.42))):
            quad([(X(x0), y, 0.97), (X(x1), y, 0.95), (X(t1), y, 1.36), (X(t0), y, 1.36)], GLS, s > 0)
    w = hw - 0.24
    quad([(X(hl - 1.17 + 0.014), -w, 0.945), (X(hl - 1.17 + 0.014), w, 0.945), (X(hl - 1.74 + 0.014), w - 0.06, 1.345), (X(hl - 1.74 + 0.014), -w + 0.06, 1.345)], GLS, False)     # windscreen
    quad([(X(-hl + 0.55 - 0.014), w, 0.985), (X(-hl + 0.55 - 0.014), -w, 0.985), (X(-hl + 0.98 - 0.014), -w + 0.06, 1.345), (X(-hl + 0.98 - 0.014), w - 0.06, 1.345)], GLS, False)   # rear window
    a, b = sorted((X(-hl + 0.02), X(hl - 0.16))); p.box(a, -hw - 0.012, 0.64, b, hw + 0.012, 0.80, band, skip=("bottom", "top"))
    if lod == 2: return
    a, b = sorted((X(-0.16), X(0.10))); p.box(a, -0.34, H, b, 0.34, H + 0.14, band, skip=("bottom",))                                                        # the roof lamp
    seg = 14 if lod == 0 else 6
    for wx in (X(-1.36), X(1.36)):
        for y0, y1 in ((-hw - 0.02, -hw + 0.2), (hw - 0.2, hw + 0.02)): p.tube((wx, y0, 0.31), (wx, y1, 0.31), 0.31, 0.31, seg, BLK)
        if lod == 0:
            for y0, y1 in ((-hw - 0.035, -hw - 0.02), (hw + 0.02, hw + 0.035)): p.tube((wx, y0, 0.31), (wx, y1, 0.31), 0.18, 0.18, 8, GAL)
    for x0, x1 in ((hl - 0.10, hl + 0.07), (-hl - 0.08, -hl + 0.10)): a, b = sorted((X(x0), X(x1))); p.box(a, -hw + 0.03, 0.34, b, hw - 0.03, 0.50, BLK)                                  # bumpers
    if lod == 0:
        for y in (-hw + 0.28, hw - 0.28):
            a, b = sorted((X(hl - 0.10), X(hl + 0.012))); p.box(a, y - 0.2, 0.56, b, y + 0.2, 0.70, "umb_white")
            a, b = sorted((X(-hl - 0.035), X(-hl + 0.10))); p.box(a, y - 0.2, 0.66, b, y + 0.2, 0.80, "paint_red")
        a, b = sorted((X(hl - 0.10), X(hl + 0.016))); p.box(a, -0.42, 0.52, b, 0.42, 0.66, "danfo_black")
        for s in (-1, 1): a, b = sorted((X(0.80), X(0.98))); y = s * (hw + 0.03); p.box(a, y - 0.08, 0.94, b, y + 0.08, 1.06, body)


def taxi_rank_a(lod):
    p = Part("abuja_taxis")
    for cx, d in ((-5.4, 1), (0.05, 1), (5.45, 1)): saloon(p, cx, lod, d=d)
    return p


def hedge_beds_a(lod):
    """Two kerbed beds in a line, 13 m: a clipped hedge at the back, round bushes in flower before it."""
    p = Part("abuja_hedge")
    for x0, x1 in ((-6.5, -0.45), (0.45, 6.5)):
        p.box(x0, -0.8, 0.0, x1, 0.8, 0.16, "concrete", skip=("bottom",))
        if lod < 2: p.box(x0 + 0.14, -0.66, 0.16, x1 - 0.14, 0.66, 0.19, "dry_earth", skip=("bottom",))
        p.box(x0 + 0.2, 0.05, 0.16, x1 - 0.2, 0.62, 0.92, "hedge_clipped", skip=("bottom",))
        if lod == 0: p.box(x0 + 0.26, 0.0, 0.18, x1 - 0.26, 0.05, 0.44, "hedge_shade", skip=("bottom",))
        n = 7 if lod == 0 else 4 if lod == 1 else 0
        for k in range(n):
            x = x0 + 0.5 + (x1 - x0 - 1.0) * k / (n - 1); r = 0.27 + 0.05 * ((k * 5 + 1) % 3)
            p.blob((x, -0.30, 0.17 + r * 0.75), (r * 1.25, r * 1.05, r * 0.9), "hedge_shade", subdiv=1 if lod == 0 else 0, jitter=0.14, seed=11 * k + int(x0))
            if lod: continue
            key = ("bloom_pink", "bloom_orange")[(k + (x0 > 0)) % 2]
            for j, (dx, dy, dz) in enumerate(((-0.55, -0.45, 0.45), (0.35, -0.75, 0.30), (0.60, 0.05, 0.62), (-0.10, -0.15, 0.95))):                       # blooms over the bush
                p.blob((x + r * dx * 1.1, -0.30 + r * dy, 0.17 + r * (0.75 + dz * 0.85)), (0.085, 0.08, 0.06), key, subdiv=0, jitter=0.2, seed=31 * k + j)
        if lod == 2: p.box(x0 + 0.3, -0.55, 0.16, x1 - 0.3, -0.05, 0.50, "hedge_shade", skip=("bottom",))
    return p
