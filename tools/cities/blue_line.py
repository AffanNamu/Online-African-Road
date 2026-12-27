"""The city railway of Lagos between Iganmu and the Marina: one viaduct, two stations, two trains, the same in every district that sees it (docs/LAGOS_PORT_AND_RAIL.md). The line follows the real one as read from a free Sentinel-2 picture:
from Iganmu past the National Theatre, beside Eko Bridge over the water, round the west end of Lagos Island just off its Ring Road, to the Marina. Frame: Lagos Island's (metres from 543500 E, 714000 N, UTM 31 N)."""
import math
from citygen import Curve, Y

PITCH, BASE, TRACK, RAIL, HALF = 20.0, 7.0, 2.15, 12.6, 9.75                                            # length of a span, height of the pieces' origin, half the distance of the tracks, rail above the origin, half a car
P = lambda e, n: (e - 543500.0, n - 714000.0)
WAY = [P(e, n) for e, n in ((539900, 716020), (540300, 715880), (540600, 715760), (540780, 715700), (541000, 715640), (541250, 715590), (541390, 715545), (541470, 715450), (541505, 715320), (541575, 715170), (541690, 714990), (541800, 714820), (541900, 714680), (541990, 714540), (542030, 714390), (542010, 714250), (541985, 714080), (541979, 713890),
                                (542030, 713690), (542140, 713500), (542290, 713340), (542455, 713210), (542600, 713130), (542965, 712895), (543285, 712684), (543605, 712467), (543665, 712425))]
STATIONS = [("theatre", "National Theatre", "lagos_rail_station_a", (540780, 715700), 30.0), ("marina", "Marina", "lmk_lagos_marina_station_a", (543560, 712497), 38.0)]


def smooth(pts, step=20.0):
    """A line a train can run on: Chaikin's corners cut three times, then a point every `step` metres."""
    q = pts
    for _ in range(4): q = [q[0]] + [w for (ax, az), (bx, bz) in zip(q, q[1:]) for w in ((ax * .75 + bx * .25, az * .75 + bz * .25), (ax * .25 + bx * .75, az * .25 + bz * .75))] + [q[-1]]
    s = [0.0]
    for a, b in zip(q, q[1:]): s.append(s[-1] + math.dist(a, b))
    n = int(s[-1] // step); out, i = [], 0
    for k in range(n + 1):
        t = k * step
        while i < len(s) - 2 and s[i + 1] < t: i += 1
        f = (t - s[i]) / (s[i + 1] - s[i]); out.append((round(q[i][0] + (q[i + 1][0] - q[i][0]) * f, 2), round(q[i][1] + (q[i + 1][1] - q[i][1]) * f, 2)))
    return out


LINE = smooth(WAY)
_S = [0.0]
for _a, _b in zip(LINE, LINE[1:]): _S.append(_S[-1] + math.dist(_a, _b))


def near(p): return min(((math.dist(q, p), s) for q, s in zip(LINE, _S)))


def spots(): return [(i, n, prop, near(P(*xy))[1], half) for i, n, prop, xy, half in STATIONS]


def keep_free(c, reach=7.5):
    """No building under or beside the line; a station keeps its whole ground."""
    import numpy as np
    for (ax, az), (bx, bz) in zip(LINE, LINE[1:]):
        l = math.dist((ax, az), (bx, bz)); dx, dz = (bx - ax) / l, (bz - az) / l; o = np.arange(-reach, reach + 0.1, 1.4)
        for t in np.arange(0.0, l, 1.5): c._mark(ax + dx * t + dz * o, az + dz * t - dx * o, 4)
    for i, n, prop, s, half in spots():
        k = min(range(len(_S)), key=lambda q: abs(_S[q] - s)); (ax, az), (bx, bz) = LINE[max(0, k - 1)], LINE[min(len(LINE) - 1, k + 1)]; l = math.dist((ax, az), (bx, bz)); dx, dz = (bx - ax) / l, (bz - az) / l; o = np.arange(-22.0, 22.1, 1.4)
        for t in np.arange(-half - 4.0, half + 4.0, 1.5): c._mark(LINE[k][0] + dx * t + dz * o, LINE[k][1] + dz * t - dx * o, 4)


def add(r, water, clear=(), flip=()):
    """The viaduct and its trains for a route. `clear` = the spans that stand over a road and have no pier (named by the test of the route: Railway.Conflicts)."""
    L = _S[-1]; st = [dict(id="st_" + i, name=n, prop=prop, s=round(s, 1), half=h, flip=i in flip) for i, n, prop, s, h in spots()]
    r["rails"] = [dict(id="blue", span="lagos_rail_span_a", spanClear="lagos_rail_span_b", pitch=PITCH, y=BASE, under=10.2, path=[v for p in LINE for v in p], clear=list(clear), stations=st)]
    side = lambda q: [round(v, 2) for i, (x, z) in enumerate(LINE) for v in _off(i, x, z, q)]; cars = ["lagos_train_cab_a", "lagos_train_mid_a", "lagos_train_mid_a", "lagos_train_cab_a"]; back = [HALF + 2 * HALF * k + 0.15 * k for k in range(4)]; length = 8 * HALF + 0.5
    halt = lambda s: round(s + length / 2, 1); stops = [halt(q["s"]) for q in st]
    r.setdefault("fleets", []); base = dict(kind="train", props=cars, at=[round(b, 2) for b in back], turn=[0.0, 0.0, 0.0, 180.0], y=round(BASE + RAIL, 2), yaw=0.0, speed=16.0, loop=False, count=1, dwell=28.0, cull=2600.0)
    r["fleets"] += [dict(base, id="train_out", path=side(-TRACK), phase=0.0, stops=stops), dict(base, id="train_in", path=side(TRACK), phase=0.45, stops=stops)]


def _off(i, x, z, q):
    (ax, az), (bx, bz) = LINE[max(0, i - 1)], LINE[min(len(LINE) - 1, i + 1)]; l = math.dist((ax, az), (bx, bz)); return x + (bz - az) / l * q, z - (bx - ax) / l * q


def grounds(c, station, reach=170.0, wide=78.0):
    """The ground round a station of the line, seen by everyone who drives past: mown lawns in rows beside the viaduct, shade trees and palms between them, buses at the street. Only where the map is still free."""
    import numpy as np
    from lagos import SIZE
    i, n, prop, s, half = next(q for q in spots() if q[0] == station); k = min(range(len(_S)), key=lambda q: abs(_S[q] - s)); (ax, az), (bx, bz) = LINE[k - 1], LINE[k + 1]; l = math.dist((ax, az), (bx, bz)); dx, dz = (bx - ax) / l, (bz - az) / l; x0, z0 = LINE[k]; yaw = math.degrees(math.atan2(dx, dz)) + 90.0
    w, d = SIZE["kaduna_lawn_a"]; at = lambda u, v: (x0 + dx * u + dz * v, z0 + dz * u - dx * v); out = []

    def room(u, v, w, d):
        a, b = np.meshgrid(np.arange(-w / 2 - 1, w / 2 + 1.1, 1.4), np.arange(-d / 2 - 1, d / 2 + 1.1, 1.4)); a, b = a + u, b + v; return bool(c._free(x0 + dx * a + dz * b, z0 + dz * a - dx * b).all())
    for side in (-1, 1):
        for row in range(int((wide - 26.0) / (d + 5.0)) + 1):
            v = side * (26.0 + d / 2 + row * (d + 5.0)); u = -reach
            while u < reach:
                if room(u, v, w, d): out.append(("kaduna_lawn_a", *at(u, v), yaw))
                t = (u + w / 2 + 2.0, v + side * (d / 2 + 2.5))
                if room(*t, 2.0, 2.0): out.append((("rg_ngn_tree_large_shade_a", "lagos_palm_coconut_a", "rg_ngn_tree_street_broadleaf_a", "lagos_palm_coconut_b")[(len(out) + row) % 4], *at(*t), (len(out) * 67) % 360))
                u += w + 4.0
    return out
