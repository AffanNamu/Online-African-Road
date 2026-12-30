"""The tower and the stays of the Lekki-Ikoyi Link Bridge, interpreted from its builders' published figures (LAG-08, docs/LAGOS_CITY.md): 90 m above the water, two legs that lean together up to 50 m, run side by side past the cable anchorages
and bend outward again at the top, joined by crossbeams; 28 stays, seven to each side of each leg, over about 225 m of deck. One leg is one asset (front = towards the middle of the road, standing on the creek bed 23 m out);
the stays are two assets, because no asset may be longer than 80 m: the half nearer the tower and the far half. Both are placed twice, turned round (tools/cities/lagos_vi.py)."""
from __future__ import annotations
from kano_kit import geo

OUT, BED, REACH = 23.0, 14.1, 56.0                                                                   # the leg's foot from the road's middle; the deck above the creek bed; where the stays are cut in two
LEG = [(0.0, 23.0, 3.2, 3.3), (14.0, 17.9, 2.4, 3.2), (46.0, 5.2, 1.3, 2.3), (51.0, 3.7, 1.2, 2.1), (57.0, 3.3, 1.2, 2.2), (72.0, 3.6, 1.2, 2.9), (84.0, 5.0, 1.25, 3.4), (94.6, 7.6, 1.3, 3.6)]        # height, distance from the middle, half width across, half depth along


def _at(h):
    for a, b in zip(LEG, LEG[1:]):
        if h <= b[0]: t = (h - a[0]) / (b[0] - a[0]); return a[1] + (b[1] - a[1]) * t
    return LEG[-1][1]


def link_leg(lod):
    p = geo.Part("leg"); W = "lag_white"; rings = []; pts = LEG if lod < 2 else [LEG[0], LEG[2], LEG[4], LEG[-1]]
    for h, c, w, d in pts:
        y = OUT - c; k = 0.35 if lod == 0 else 0.0                                                    # y runs outward from the leg's foot; the road's middle is at y = -OUT
        r = [(-d, -y - w), (d, -y - w), (d, -y + w), (-d, -y + w)] if not k else [(-d + k, -y - w), (d - k, -y - w), (d, -y - w + k), (d, -y + w - k), (d - k, -y + w), (-d + k, -y + w), (-d, -y + w - k), (-d, -y - w + k)]
        rings.append([(a, b, h) for a, b in r])
    p.ring_tube(rings, W, smooth=False)
    for h, t in ((76.0, 1.5), (88.0, 1.7)) if lod < 2 else ((88.0, 1.7),): p.box(-1.5, -OUT, h - t / 2, 1.5, -OUT + _at(h) - 0.6, h + t / 2, W)
    if lod == 0:
        for h in range(16, 94, 3): c = OUT - _at(h); p.box(-0.35, -c + 0.9, h, 0.35, -c + 2.7 if h < 40 else -c + 1.5, h + 0.25, "concrete_dark")      # the joints and steps of the climbing formwork on the outer face
        p.box(-5.0, -5.0, 0.0, 5.0, 5.0, 6.6, "concrete_dark")                                        # the pile cap, just out of the water
    elif lod == 1: p.box(-5.0, -5.0, 0.0, 5.0, 5.0, 6.6, "concrete_dark")
    return p


def _stays(lod, a, b, name):
    p = geo.Part(name); seg, r = ((9, 0.11), (4, 0.12), (3, 0.17))[lod]      # far away every second stay is drawn, a little thicker
    for k in range(0, 7, 2 if lod == 2 else 1):
        far, h = 21.0 + 15.2 * k, 60.0 + 4.6 * k
        for side in (-1, 1):
            top, foot = (side * (_at(h) + 0.9), 0.0, h - BED), (side * 13.1, far, 0.2); t0, t1 = max(0.0, a / far), min(1.0, b / far)
            if t1 - t0 < 0.02: continue
            q = [tuple(u + (v - u) * t for u, v in zip(top, foot)) for t in (t0, t1)]; q = [(x, -(y - (a + b) / 2), z) for x, y, z in q]; p.tube(q[0], q[1], r, r, seg, "lag_white", caps=(lod < 2, lod < 2), smooth=False)
            if lod == 0:                                                                             # the thicker sleeve at the lower end of each length
                u = tuple(q[1][i] + (q[0][i] - q[1][i]) * 0.09 for i in range(3)); p.tube(u, q[1], 0.17, 0.17, 7, "lag_white", smooth=False)
            if lod == 0 and t1 == 1.0: x, y, z = q[1]; p.box(x - 0.3, y - 0.45, 0.0, x + 0.3, y + 0.45, 1.1, "concrete_dark")                          # the anchor block at the kerb
    return p


def stays_near(lod): return _stays(lod, 0.0, REACH, "stays")
def stays_far(lod): return _stays(lod, REACH, 2 * REACH + 0.3, "stays")
