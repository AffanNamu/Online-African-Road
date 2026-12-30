"""The city railway of Lagos on its high track, interpreted from photographs of the Blue Line (docs/LAGOS_PORT_AND_RAIL.md; references LAG-13 to LAG-15): a concrete viaduct with two tracks, a train of four cars (sky blue ends in a white frame, dark
blue sides with coloured bands), the Marina station under its long sky-blue vault, a plainer station for the other stops. The track runs along X; the parts stand G metres below the street, so one height serves the whole line: on land the foot of a pier is in the ground,
over the lagoon its pile cap lies at the water. The rail is RAIL - G metres above the street.
No operator's name, badge or text."""
from __future__ import annotations
import math
from kano_kit.geo import Part
from transport_kit.city import pane
from transport_kit import surface as SB
from transport_kit.family_k import prism_y
from aro_blender import materials as AM

REF = ["LAG-13", "LAG-14", "LAG-15"]; G, RAIL, DECK, TRACK = 3.0, 12.6, 12.2, 2.15                              # rail level, top of the deck, half the distance between the two tracks
for _k, _c in {"train_sky": (0.16, 0.47, 0.76), "train_white": (0.80, 0.80, 0.78), "train_navy": (0.07, 0.10, 0.27), "train_red": (0.72, 0.13, 0.11), "train_yellow": (0.88, 0.66, 0.08), "train_green": (0.10, 0.45, 0.22), "vault_blue": (0.13, 0.48, 0.80), "rail_steel": (0.30, 0.25, 0.22), "third_rail": (0.70, 0.52, 0.10), "tactile": (0.62, 0.30, 0.12)}.items():
    AM.LIBRARY.setdefault(_k, (_c, 0.45, 0.0, 0.0, "surface bake only: painted metal of the railway, " + _k)); SB.PATTERN[_k] = SB._painted_metal
SB.PATTERN["vault_blue"] = lambda X, c: SB._sheet(X, c, 23, 0.10, 0.35)
CON, CDK, GAL, GLS = "concrete", "concrete_dark", "metal_galvanised", "glass_dark"


def _deck(p, x0, x1, lod):
    """The box girder with its parapets, two tracks, the live rail beside each."""
    if lod == 2:
        p.face([(x0, -4.7, DECK), (x1, -4.7, DECK), (x1, 4.7, DECK), (x0, 4.7, DECK)], CDK); p.face([(x0, -1.9, DECK - 1.9), (x0, 1.9, DECK - 1.9), (x1, 1.9, DECK - 1.9), (x1, -1.9, DECK - 1.9)], CON)
        for s in (-1, 1): q = [(x0, s * 1.9, DECK - 1.9), (x1, s * 1.9, DECK - 1.9), (x1, s * 4.7, DECK + 1.0), (x0, s * 4.7, DECK + 1.0)]; p.face(q if s < 0 else q[::-1], CON)
        return
    prof = [(-4.7, DECK), (-4.7, DECK - 0.35), (-2.3, DECK - 0.75), (-1.9, DECK - 2.0), (1.9, DECK - 2.0), (2.3, DECK - 0.75), (4.7, DECK - 0.35), (4.7, DECK)]
    for (ya, za), (yb, zb) in zip(prof, prof[1:]): p.face([(x0, ya, za), (x0, yb, zb), (x1, yb, zb), (x1, ya, za)][::-1], CON)
    p.face([(x0, -4.7, DECK), (x1, -4.7, DECK), (x1, 4.7, DECK), (x0, 4.7, DECK)], CDK)
    for s in (-1, 1): p.box(x0, s * 4.6 - 0.11, DECK - 0.30, x1, s * 4.6 + 0.11, DECK + 1.05, CON, skip=("bottom", "left", "right"))
    for t in (-TRACK, TRACK):
        p.box(x0, t - 1.2, DECK, x1, t + 1.2, DECK + 0.18, CON, skip=("bottom", "left", "right"))
        for r in (-0.72, 0.72): p.box(x0, t + r - 0.04, DECK + 0.18, x1, t + r + 0.04, RAIL - 0.02, "rail_steel", skip=("bottom", "left", "right"))
        if lod == 0: s = 1 if t > 0 else -1; p.box(x0, t + s * 1.35 - 0.06, DECK + 0.10, x1, t + s * 1.35 + 0.06, RAIL + 0.02, "third_rail", skip=("bottom", "left", "right"))
        if lod == 0:
            for k in range(14): x = x0 + 0.8 + 1.43 * k; p.box(x - 0.13, t - 1.05, DECK + 0.18, x + 0.13, t + 1.05, DECK + 0.26, CDK, skip=("bottom",))


def _pier(p, x, lod):
    if lod == 2: p.box(x - 1.0, -1.0, 0.0, x + 1.0, 1.0, DECK - 1.9, CON, skip=("bottom", "top")); return
    n = 14 if lod == 0 else 8; p.tube((x, 0, 0.0), (x, 0, DECK - 3.2), 1.05, 1.05, n, CON, caps=(False, False)); p.frustum(x - 2.3 * 0.6, -2.5, DECK - 2.0 - 1.35, x + 2.3 * 0.6, 2.5, DECK - 2.0, CON, 0.0, skip=("top",)) if lod < 2 else p.box(x - 1.2, -2.4, DECK - 3.2, x + 1.2, 2.4, DECK - 2.0, CON, skip=("top",))
    if lod == 0: p.box(x - 2.4, -2.4, 0.2, x + 2.4, 2.4, 1.7, CDK, skip=("bottom",))


def rail_span_a(lod):
    """20 m of viaduct on one round pier in its middle."""
    p = Part("viaduct"); _deck(p, -10.12, 10.12, lod); _pier(p, 0.0, lod); return p


def rail_span_b(lod):
    """20 m of viaduct without a pier: the length over a road. Two short stubs under its ends keep its foot on the ground plane of the kit."""
    p = Part("viaduct"); _deck(p, -10.12, 10.12, lod); p.face([(-0.02, -0.02, 0.0), (0.02, -0.02, 0.0), (0.02, 0.02, 0.0), (-0.02, 0.02, 0.0)], CDK); return p


L2, W2 = 9.75, 1.42
def _car(p, lod, cab):
    """One car, 19.5 m, its floor on two bogies; `cab` = the car has the driver's end at +X. The origin is on the rails."""
    x0, x1 = -L2 + 0.12, L2 - 0.12; nose = x1 - (1.5 if cab else 0.0); side = [(-W2, 0.95), (-W2 - 0.04, 1.9), (-W2, 3.05), (-W2 + 0.32, 3.52), (-0.55, 3.72), (0.55, 3.72), (W2 - 0.32, 3.52), (W2, 3.05), (W2 + 0.04, 1.9), (W2, 0.95)]
    if lod == 2: side = [(-W2, 0.95), (-W2, 3.2), (0.0, 3.72), (W2, 3.2), (W2, 0.95)]
    for i, ((ya, za), (yb, zb)) in enumerate(zip(side, side[1:])):
        k = "train_navy" if max(za, zb) <= 3.06 or (lod == 2 and max(za, zb) < 3.3) else "train_white"; p.face([(x0, ya, za), (x0, yb, zb), (nose, yb, zb), (nose, ya, za)], k)
    p.face([(x0, y, z) for y, z in side], "train_navy" if cab else "train_white"); p.face([(x0, -W2, 0.95), (nose, -W2, 0.95), (nose, W2, 0.95), (x0, W2, 0.95)], CDK)
    if cab:                                                                                               # the sloped front: a white frame round a sky-blue face with one large dark window
        tip = [(y * 0.86, 0.80 + (z - 0.95) * (0.93 if z < 3.0 else 0.88)) for y, z in side]; sx = lambda z: x1 - 0.95 * max(0.0, (z - 1.7) / 2.0) ** 1.5
        for (a, b), (c, d) in zip(zip(side, side[1:]), zip(tip, tip[1:])): p.face([(nose, *a), (nose, *b), (sx(d[1]), *d), (sx(c[1]), *c)], "train_white")
        p.face([(sx(z), y, z) for y, z in tip][::-1], "train_sky"); q = [(1.0, 1.85), (1.02, 2.95), (0.9, 3.12), (-0.9, 3.12), (-1.02, 2.95), (-1.0, 1.85)]; p.face([(sx(z) + 0.03, y, z) for y, z in q][::-1], GLS) if lod < 2 else p.face([(sx(z) + 0.04, y, z) for y, z in ((1.0, 1.9), (1.0, 3.1), (-1.0, 3.1), (-1.0, 1.9))][::-1], GLS)
        if lod < 2: p.box(nose - 0.3, -W2 * 0.8, 0.45, x1 + 0.15, W2 * 0.8, 0.85, "rubber", skip=())
        if lod < 2:
            for s in (-1, 1): q = [(1.08 * s, 1.55), (1.12 * s, 1.95), (0.72 * s, 1.5), (0.62 * s, 1.18), (1.0 * s, 1.18)]; f = [(sx(z) + 0.035, y, z) for y, z in q]; p.face(f if s > 0 else f[::-1], "tug_black" if "tug_black" in AM.LIBRARY else "rubber")
    end = nose - (1.7 if cab else 0.4)
    for s in (-1, 1):                                                                                     # the window band, the doors, the coloured bands beside each door
        y = s * (W2 + 0.045); f = lambda a, b, c, d, k, o=0.0: p.face([(a, y + s * o, c), (b, y + s * o, c), (b, y + s * o * 0 + s * o, d), (a, y + s * o, d)][::(1 if s < 0 else -1)], k)
        if lod == 2: f(x0 + 0.5, end, 2.0, 2.85, GLS); continue
        n = 4; w = (end - x0 - 0.3) / n
        for k in range(n):
            c = x0 + 0.3 + w * (k + 0.5); f(c - 0.68, c + 0.68, 1.05, 2.98, "train_sky", 0.006)
            f(c - 0.58, c - 0.06, 1.85, 2.80, GLS, 0.012); f(c + 0.06, c + 0.58, 1.85, 2.80, GLS, 0.012); f(c + 0.86, c + w - 0.86, 1.95, 2.85, GLS, 0.008) if k < n - 1 else None
            if lod == 0:
                for j, key in enumerate(("train_red", "train_yellow", "train_green")): a = c + 0.72 + 0.17 * j; f(a, a + 0.13, 1.05, 1.86, key, 0.006); f(-a + 2 * c - 0.13, -a + 2 * c, 1.05, 1.86, key, 0.006)
    if lod == 2: p.box(-7.8, -1.0, 0.1, 7.8, 1.0, 0.95, "rubber", skip=("top",)); p.box(-0.02, -0.02, 0.0, 0.02, 0.02, 0.1, CDK, skip=("top", "left", "right", "back")); return p
    for x in (-6.3, 6.3):
        p.box(x - 1.5, -1.05, 0.22, x + 1.5, 1.05, 0.80, "rubber", skip=())
        if lod == 0: [p.tube((x + d, s * 0.68, 0.42), (x + d, s * 0.80, 0.42), 0.42, 0.42, 12, "rail_steel") for d in (-1.05, 1.05) for s in (-1, 1)]
        else: p.box(x - 1.35, -0.75, 0.0, x + 1.35, 0.75, 0.24, "rail_steel", skip=("top",))
    if lod < 2:
        p.box(-3.6, -1.15, 0.35, 3.6, 1.15, 0.95, CDK, skip=("top",))
        for x in (-4.6, 3.2): p.box(x - 1.5, -0.75, 3.70, x + 1.5, 0.75, 3.95, GAL, skip=("bottom",))
    if not cab and lod < 2: p.box(L2 - 0.14, -0.9, 0.9, L2 + 0.0, 0.9, 3.2, "rubber", skip=("left",))
    p.box(-L2, -0.9, 0.9, -L2 + 0.14, 0.9, 3.2, "rubber", skip=("right",)); p.box(-0.02, -0.02, 0.0, 0.02, 0.02, 0.35, CDK, skip=()); return p


def train_cab_a(lod): return _car(Part("traincab"), lod, True)
def train_mid_a(lod): return _car(Part("trainmid"), lod, False)


def _stair(p, x, y0, y1, z0, z1, w, lod, key=CON):
    """A straight stair along Y from (y0, z0) up to (y1, z1), w wide, with side walls."""
    n = 16 if lod == 0 else 6; dy = (y1 - y0) / n
    for k in range(n): a, b = y0 + dy * k, y0 + dy * (k + 1); p.box(x - w / 2, min(a, b), z0 + (z1 - z0) * k / n, x + w / 2, max(a, b), z0 + (z1 - z0) * (k + 1) / n, key, skip=("bottom",) if k else ())
    for s in (-1, 1): q = [(x + s * w / 2, y0, z0 + 1.0), (x + s * w / 2, y1, z1 + 1.0), (x + s * w / 2, y1, z1 - 0.5), (x + s * w / 2, y0, max(0.0, z0 - 0.5))]; p.face(q, "train_white"); p.face(q[::-1], "train_white")


def _station(name, lod, roof, half, walls):
    """A station over the street, 2 x `half` long: a ground hall with its ticket openings, the tracks in the middle, a platform on each side, stairs at both ends of the road side, a vault from edge to edge on slim ribs, a footbridge stub over the road (-Y)."""
    p = Part(name); PL = RAIL + 1.05; W = 11.0; m = 5 if lod < 2 else 3
    for k in range(m):                                                                                    # the frames
        x = -half + 3.0 + (2 * half - 6.0) * k / (m - 1)
        for y in (-9.6, -4.6, 4.6, 9.6): p.box(x - 0.55, y - 0.45, 0.0, x + 0.55, y + 0.45, PL - 1.3, CON, skip=("bottom", "top"))
        p.box(x - 0.6, -10.4, PL - 2.1, x + 0.6, 10.4, PL - 1.2, CON, skip=()) if lod < 2 else None
    for s in (-1, 1): p.box(-half, s * 3.75 if s > 0 else -W, PL - 1.2, half, W if s > 0 else -3.75, PL, CON, skip=()); p.box(-half + 0.5, s * 4.35 - 0.2, PL, half - 0.5, s * 4.35 + 0.2, PL + 0.02, "tactile", skip=("bottom",)) if lod < 2 else None
    p.box(-half, -3.75, DECK - 0.8, half, 3.75, DECK, CDK, skip=("left", "right"))
    if lod < 2:
        for t in (-TRACK, TRACK):
            for r in (-0.72, 0.72): p.box(-half, t + r - 0.04, DECK, half, t + r + 0.04, RAIL - 0.02, "rail_steel", skip=("bottom", "left", "right"))
    p.box(-half - 1.0, -19.0, G - 0.5, half + 1.0, 11.5, G + 0.12, CON, skip=("bottom",)); p.box(-half * 0.55, -9.0, G, half * 0.55, 9.0, G + 5.6, walls, skip=("bottom",))                      # the hall below
    n = 24 if lod == 0 else 12 if lod == 1 else 6; H, RW = 7.4, W + 1.6; arc = [(-RW * math.cos(math.pi * k / n), PL + 2.6 + H * math.sin(math.pi * k / n)) for k in range(n + 1)]
    for (ya, za), (yb, zb) in zip(arc, arc[1:]): q = [(-half - 1.2, ya, za), (half + 1.2, ya, za), (half + 1.2, yb, zb), (-half - 1.2, yb, zb)]; p.face(q, roof, smooth=True); p.face([(x, y * 0.985, PL + 2.6 + (z - PL - 2.6) * 0.975) for x, y, z in q][::-1], "train_white")
    ribs = 9 if lod == 0 else 5 if lod == 1 else 2
    for k in range(ribs):
        x = -half + 0.2 + (2 * half - 0.4) * k / (ribs - 1)
        for s in (-1, 1): p.box(x - 0.16, s * (W - 0.35) - 0.16, PL, x + 0.16, s * (W - 0.35) + 0.16, PL + 4.3, "train_white", skip=("bottom", "top")) if lod < 2 else p.box(x - 0.3, s * (W - 0.4) - 0.3, PL, x + 0.3, s * (W - 0.4) + 0.3, PL + 4.0, "train_white", skip=("bottom", "top"))
        if lod == 0:
            for (ya, za), (yb, zb) in zip(arc[1:-1:2], arc[3::2]): p.tube((x, ya * 0.985, za - 0.12), (x, yb * 0.985, zb - 0.12), 0.09, 0.09, 4, "train_white", caps=(False, False), smooth=False)
    for s in (-1, 1): p.box(-half, s * (W - 0.08) - 0.06, PL, half, s * (W - 0.08) + 0.06, PL + 1.15, "train_sky" if lod == 2 else GLS, skip=("bottom",))
    if lod == 2: return p
    for f in ("-y", "+y"):
        s = -1 if f == "-y" else 1; w = half * 1.1; c = 6 if lod == 0 else 4
        for k in range(c): pane(p, f, -w / 2 + w * (k + 0.5) / c, s * 9.0, G + 0.17, w / c - 1.4, 3.6, "interior_dark" if k % 3 == 1 else GLS, 0.06)
        p.box(-w / 2, s * 9.0 - (0.9 if s < 0 else 0.0), G + 4.0, w / 2, s * 9.0 + (0.9 if s > 0 else 0.0), G + 4.2, "train_white", skip=())
    for t in (-1, 1): x = t * (half * 0.55 + 6.0); _stair(p, x, -17.5, -11.0, G, G + 5.2, 3.0, lod); p.box(x - 1.6, -11.0, G + 4.9, x + 1.6, -8.8, G + 5.2, CON, skip=()); _stair(p, x, -8.8, -7.0 + 0.0, G + 5.2, PL - 1.2, 3.0, lod); p.box(x - 1.9, -18.0, G + 7.6, x + 1.9, -10.9, G + 7.8, roof if roof != "vault_blue" else "vault_blue", skip=()); [p.box(x + u - 0.07, v - 0.07, G if v < -15 else G + 5.0, x + u + 0.07, v + 0.07, G + 7.6, GAL, skip=("bottom", "top")) for u in (-1.75, 1.75) for v in (-17.8, -11.2)]
    if lod == 0:
        for s in (-1, 1):
            for k in range(6): x = -half + 8.0 + (2 * half - 16.0) * k / 5; p.box(x - 1.1, s * 9.0 - 0.25, PL, x + 1.1, s * 9.0 + 0.25, PL + 0.45, "train_sky", skip=("bottom",)); p.box(x + 1.9, s * 7.4 - 0.06, PL + 2.7, x + 3.7, s * 7.4 + 0.06, PL + 3.2, "train_navy", skip=())
    return p


def marina_station_a(lod): return _station("marinastation", lod, "vault_blue", 38.0, "train_white")
def rail_station_a(lod): return _station("railstation", lod, "roof_zinc", 30.0, "plaster_cream_light")
