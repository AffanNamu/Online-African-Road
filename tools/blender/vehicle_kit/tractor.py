"""The heads (tractor units) of the long trucks: the Aro Titan family. A cab of our own design with a flat floor, a black glass mask and a line of light, a long frame with the coupling plate, tanks, steps, air
lines. They drive alone, or with one of the bodies of trailer.py behind them. An own design, no maker's.
`build(spec)` reads spec["tractor"]: "roof" (high, mid, low), "sleeper" (how deep the cab is), "rear" (the driven axles), "king" (where the coupling stands), "end" (the end of the frame). Blender axes: metres, front at -Y."""
from __future__ import annotations
import math
import sys
import numpy as np
from . import cabin50, core as K, longnose, shapes as S
from .shapes import box, soft, cyl, tube, lathe, prism, ring, round_poly, cut, slices, place, smooth_path
from .truck import FONT

BOLD, HEAVY = FONT / "Montserrat-Bold.ttf", FONT / "Montserrat-ExtraBold.ttf"
AXLE, R = -2.38, 0.55                                                                                # the front axle, and the radius of every tyre
PLATE_Z = 1.20                                                                                       # the top of the coupling plate: where the body of a trailer rests (trailer.py uses the same number)
ROOFS = {                                                                                            # height, how far forward the skin reaches there, half the width
    "high": ([1.00, 1.20, 1.50, 1.80, 2.05, 2.30, 2.60, 2.90, 3.06, 3.20, 3.40, 3.58, 3.70, 3.79, 3.84, 3.865], [-3.715, -3.735, -3.745, -3.742, -3.725, -3.675, -3.595, -3.505, -3.450, -3.385, -3.265, -3.130, -3.020, -2.900, -2.780, -2.640], [1.205, 1.225, 1.240, 1.245, 1.245, 1.240, 1.230, 1.218, 1.211, 1.204, 1.193, 1.180, 1.165, 1.130, 1.075, 0.98]),
    "mid": ([1.00, 1.20, 1.50, 1.80, 2.05, 2.30, 2.60, 2.90, 3.06, 3.16, 3.26, 3.34, 3.39], [-3.715, -3.735, -3.745, -3.742, -3.725, -3.675, -3.595, -3.505, -3.450, -3.390, -3.290, -3.140, -2.960], [1.205, 1.225, 1.240, 1.245, 1.245, 1.240, 1.225, 1.205, 1.192, 1.175, 1.140, 1.070, 0.94]),
    "flat": ([1.00, 1.20, 1.50, 1.80, 2.05, 2.30, 2.60, 2.90, 3.04, 3.12, 3.18, 3.215], [-3.700, -3.705, -3.710, -3.710, -3.705, -3.672, -3.615, -3.550, -3.500, -3.440, -3.330, -3.160], [1.215, 1.230, 1.240, 1.245, 1.245, 1.240, 1.230, 1.215, 1.200, 1.175, 1.115, 0.99]),      # behind a long nose: upright, with a flat screen
    "low": ([1.00, 1.20, 1.50, 1.80, 2.05, 2.30, 2.60, 2.90, 3.04, 3.10, 3.15, 3.18], [-3.715, -3.735, -3.745, -3.742, -3.725, -3.675, -3.595, -3.505, -3.440, -3.380, -3.280, -3.140], [1.205, 1.225, 1.240, 1.245, 1.245, 1.240, 1.225, 1.205, 1.185, 1.155, 1.095, 0.98]),
}


def text(t, m, size, loc, rot, depth=0.004, font=None, align="CENTER"):
    """Lettering, marked as lying on what is behind it."""
    x, z = math.radians(rot[0]), math.radians(rot[2]); return K.laid_on(S.text(t, m, size, loc, rot, depth, font, align), (math.sin(x) * math.sin(z), -math.sin(x) * math.cos(z), math.cos(x)))


def mirror(o):
    S.place(o, scale=(-1, 1, 1)); at = o.data.attributes.get("laid_on")
    if at is not None: v = np.empty(len(o.data.vertices) * 3, np.float32); at.data.foreach_get("vector", v); v[0::3] *= -1; at.data.foreach_set("vector", v)
    return o
def two(make):
    """The part and its mirror image: `make(side)` is drawn on the driver's side (+x); lettering takes the side into account itself."""
    a, b = make(1), make(-1); return (a if isinstance(a, list) else [a]) + [mirror(o) for o in (b if isinstance(b, list) else [b])]


class Cab:
    """The painted skin by numbers: everything on it is laid on with the same ones."""
    crown, corner = 0.075, 0.27

    def __init__(self, roof, back): self.z, self.f, self.w = ROOFS[roof]; self.back = back; self.top = self.z[-1]
    def at(self, z, col): return float(np.interp(z, self.z, col))
    def side(self, z): return self.at(z, self.w)
    def front(self, x, z): w = self.side(z); return self.at(z, self.f) - self.crown * (1 - min(abs(x) / w, 1) ** 2)

    def loop(self, z, inset=0.0):
        w, f, b = self.side(z) - inset, self.at(z, self.f) + inset, self.back - inset - 0.30 * max(0.0, (z - (self.top - 0.22)) / 0.22) ** 2; r = self.corner
        p = round_poly([(-w, f), (w, f), (w, b), (-w, b)], [r, r, 0.07, 0.07], 8); a, c = np.array(p[8]), np.array(p[9]); q = p[:9] + [a + (c - a) * t for t in np.linspace(0, 1, 13)[1:-1]] + p[9:]
        return [(x, y - self.crown * (1 - (x / w) ** 2) * max(0.0, 1 - (y - f) / r), z) for x, y in q]

    def solid(self, inset=0.0, z0=None, z1=None, m="paint"):
        lo, hi = self.z[0] if z0 is None else z0, self.top if z1 is None else z1; zs = [z for z in np.unique(np.concatenate([self.z, np.linspace(1.0, self.top, 34)])) if lo + 2e-3 < z < hi - 2e-3]; return slices([self.loop(z, inset) for z in [lo] + zs + [hi]], m)

    def patch(self, x0, x1, z0, z1, off, m, thick=0.02, nx=18, nz=10, shape=None):
        """A panel that follows the front; `shape(u, w)` (0 to 1 both ways) moves a point across or up."""
        v = []
        for t in (0, 1):
            for j in range(nz + 1):
                for i in range(nx + 1):
                    u, w = i / nx, j / nz; x, z = x0 + (x1 - x0) * u, z0 + (z1 - z0) * w
                    if shape: dx, dz = shape(u, w); x += dx; z += dz
                    v.append((x, self.front(x, z) - off + t * thick, z))
        n = nx + 1; m0 = n * (nz + 1); f = []
        for j in range(nz):
            for i in range(nx): a = j * n + i; f += [(a, a + 1, a + n + 1, a + n), (m0 + a, m0 + a + n, m0 + a + n + 1, m0 + a + 1)]
        e = list(range(n)) + [j * n + nx for j in range(1, nz + 1)] + [nz * n + i for i in range(nx - 1, -1, -1)] + [j * n for j in range(nz - 1, 0, -1)]
        for a, b in zip(e, e[1:] + e[:1]): f.append((a, m0 + a, m0 + b, b))
        o = S.obj("patch", v, f, m, 0); S.apply(o, "BEVEL", width=0.006, segments=2, limit_method="ANGLE"); K.shade(o, 40); return K.laid_on(o, (0, -1, 0))

    def on_front(self, o, off=0.0): [setattr(v.co, "y", self.front(v.co.x, v.co.z) - off + v.co.y) for v in o.data.vertices]; K.shade(o, 30); return o
    def band(self, pts, m, off=0.003):
        """A painted band on the side: `pts` = (y, z, half its width there)."""
        P = smooth_path([(y, z, h) for y, z, h in pts], 6); v = []
        for i, (y, z, h) in enumerate(P):
            a, b = P[max(i - 1, 0)], P[min(i + 1, len(P) - 1)]; t = np.array([b[0] - a[0], b[1] - a[1]]); t /= np.linalg.norm(t); n = np.array([-t[1], t[0]])
            for s in (-1, 1): q = np.array([y, z]) + n * h * s; v.append((self.side(q[1]) + off, q[0], q[1]))
        o = S.obj("band", v, [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(len(P) - 1)], m, 60)
        if sum(p.normal.x * p.area for p in o.data.polygons) < 0: o.data.flip_normals()
        return K.laid_on(o, (1, 0, 0))


SCREEN = lambda: round_poly([(-1.055, 2.10), (1.055, 2.10), (1.020, 3.00), (-1.020, 3.00)], [0.10, 0.10, 0.13, 0.13], 6)
DOOR = lambda: round_poly([(-3.42, 1.32), (-2.26, 1.32), (-2.26, 3.02), (-3.20, 3.02), (-3.42, 2.20)], [0.06, 0.06, 0.10, 0.14, 0.12], 6)
WINDOW = lambda: round_poly([(-3.355, 2.02), (-2.36, 2.13), (-2.36, 2.90), (-3.165, 2.90)], [0.06, 0.06, 0.08, 0.10], 6)


def shell(c, H):
    """The skin with its openings, the glass, the seals."""
    body, glass = [], []; o = H.solid(); inner = H.solid(0.055, 1.49, 3.02 if H.top < 3.3 else min(H.top - 0.12, 3.40), "lining"); arch = cyl((-1.5, AXLE, R + 0.02), (1.5, AXLE, R + 0.02), 0.70, "seal", 48)
    wins = [prism(SCREEN(), "y", -4.2, -3.05, "seal"), prism(WINDOW(), "x", 0.95, 1.6, "seal"), prism([(y, z) for y, z in WINDOW()][::-1], "x", -1.6, -0.95, "seal")]; gaps = [ring(DOOR(), 0.008, "x", 1.185, 1.6), ring(DOOR(), 0.008, "x", -1.6, -1.185)]
    g = H.solid(0.016, 1.9, 3.05, "glass"); cut(g, H.solid(0.022, 1.8, 3.10, "glass")); j = K.join([S.copy(w) for w in wins], "w"); cut(g, j, "INTERSECT"); S.outside_only(g, (0, -2.5, 2.5)); K.shade(g, 70); glass.append(g)
    cut(o, arch) if not c.get("nose") else None; cut(o, inner); cut(o, wins); cut(o, gaps); K.shade(o, 32); body.append(o)
    r = ring(SCREEN(), 0.030, "y", 0.0, 0.034, "seal"); body.append(H.on_front(r, 0.004))
    for sg in (1, -1):
        r = ring(WINDOW(), 0.022, "x", -0.10, 0.004, "seal"); [setattr(v.co, "x", v.co.x + H.side(v.co.z)) for v in r.data.vertices]; body.append(r if sg > 0 else mirror(r))
        if c.get("nose"): continue
        # the edge of the wheel arch, a dark lip
        a = tube([(1.222, AXLE + 0.705 * math.cos(t), R + 0.02 + 0.705 * math.sin(t)) for t in np.linspace(0.70, math.pi - 0.70, 22)], 0.024, "plastic", 8, up=(1, 0, 0)); body.append(a if sg > 0 else mirror(a))
    return body, glass


def face(c, H):
    """The mask of black glass, the slats that dip to the middle like the neck of a gown, the name, the line of light."""
    b = []; F = H.front; style = c.get("face", "slats")
    if c.get("nose"): return wipers(c, H)
    if style == "classic": return b + face_classic(c, H) + wipers(c, H)
    if style == "shield": return b + face_shield(c, H) + wipers(c, H)
    if style == "wing": return b + face_wing(c, H) + wipers(c, H)
    if style == "twin": return b + face_twin(c, H) + wipers(c, H)
    b.append(H.patch(-1.06, 1.06, 1.03, 2.00, 0.010, "gloss_black", 0.03, 22, 14, lambda u, w: (-(2 * u - 1) * 0.10 * (1 - w) ** 1.5, 0.045 * abs(2 * u - 1) ** 2 * w)))
    b.append(tube([(x, F(x, 2.030 + 0.045 * (x / 1.08) ** 2) - 0.012, 2.030 + 0.045 * (x / 1.08) ** 2) for x in np.linspace(-1.10, 1.10, 29)], 0.0085, "glow", 8, up=(0, 1, 0)))
    n = 7
    for i in range(n):                                                                               # slats: each a V, fine gold on every edge but the last
        z = 1.115 + i * 0.076; e = 0.90 + 0.012 * i; dip = lambda x: z - 0.062 * (1 - abs(x) / e); X = np.concatenate([np.linspace(-e, 0, 12), np.linspace(0, e, 12)[1:]])
        b.append(laid([(x, F(x, dip(x)) - 0.034, dip(x)) for x in X], 0.026, "plastic" if i % 2 else "black", 10, flat=0.42, up=(0, 0, 1)))
        if i % 2 == 0 or i == n - 1: b.append(laid([(x, F(x, dip(x) + 0.013) - 0.050, dip(x) + 0.013) for x in X], 0.0042, c.get("trim_metal", "gold"), 6, up=(0, 0, 1)))
    b.append(text("ARO", "chrome", 0.215, (0, F(0, 1.83) - 0.026, 1.815), (90, 0, 0), 0.022, HEAVY)); [S.apply(o, "BEVEL", width=0.0025, segments=1, limit_method="ANGLE", angle_limit=0.9) for o in b[-1:]]
    m = c.get("name_metal", "gold"); b.append(text(c.get("line", "TITAN"), m, 0.088, (-0.70, F(0.70, 1.80) - 0.024, 1.795), (90, 0, -4), 0.010, HEAVY)); b.append(text(c["model"], m, 0.098, (0.70, F(0.70, 1.80) - 0.024, 1.795), (90, 0, 4), 0.010, HEAVY))
    return b + blades(H) + wipers(c, H)


def laid(*a, **k): return K.laid_on(tube(*a, **k), (0, -1.15, 0))


def blades(H, m="gloss_black", z0=1.05, z1=1.97):
    """Corner blades that lead the air past the doors."""
    def blade(s):
        out = []
        for z in np.linspace(z0, z1, 24):
            w, f, r = H.side(z), H.at(z, H.f), H.corner; T = np.radians(np.linspace(18, 60, 9)); out.append([(w - r + (r + q) * math.sin(t), f + r - (r + q) * math.cos(t) - H.crown * (1 - ((w - r + r * math.sin(t)) / w) ** 2) * math.cos(t), z) for q, TT in ((0.022, T), (-0.03, T[::-1])) for t in TT])
        q = slices(out, m, "blade"); return K.laid_on(q, (0.6, -0.6, 0))
    return two(blade)


def on_mask(H, pts, off, r, m, sides=8, closed=False, flat=1.0, up=(0, 1, 0)):
    """A tube laid on the front along points (x, z)."""
    return laid([(x, H.front(x, z) - off, z) for x, z in pts], r, m, sides, closed, flat=flat, up=up)


def face_classic(c, H):
    """The Titan 40: a painted front with a broad band of the second colour, a wide mouth with thick painted bars and the name in tall letters over it, as the lorries of the long roads always had it."""
    b = []; F = H.front; tm = c.get("trim_metal", "chrome")
    b.append(H.patch(-1.05, 1.05, 1.70, 1.985, 0.006, "paint2", 0.02, 24, 6, lambda u, w: (0, 0.035 * abs(2 * u - 1) ** 2)))
    b.append(H.patch(-0.88, 0.88, 1.06, 1.60, 0.004, "black", 0.02, 22, 10, lambda u, w: (-(2 * u - 1) * 0.10 * (1 - w) ** 2, 0)))
    for x in np.linspace(-0.82, 0.82, 34): b.append(on_mask(H, [(x * (0.90 + 0.10 * t), 1.075 + 0.51 * t) for t in np.linspace(0, 1, 5)], 0.014, 0.0055, "plastic", 6))
    for i in range(4): z = 1.145 + i * 0.125; e = 0.80 + 0.022 * i; P = [(x, z) for x in np.linspace(-e, e, 21)]; b.append(on_mask(H, P, 0.044, 0.034, "paint", 12, flat=0.55, up=(0, 0, 1))); b.append(on_mask(H, [(x, q + 0.020) for x, q in P], 0.060, 0.0050, tm, 6))
    out = round_poly([(-0.80, 1.045), (0.80, 1.045), (0.905, 1.615), (-0.905, 1.615)], [0.09, 0.09, 0.07, 0.07], 6); b.append(on_mask(H, out, 0.022, 0.017, tm, 10, True))
    b.append(text("ARO", c.get("badge", tm), 0.235, (0, F(0, 1.84) - 0.034, 1.842), (90, 0, 0), 0.020, HEAVY)); m = c.get("name_metal", "chrome")
    b.append(text(c.get("line", "TITAN"), m, 0.080, (-0.76, F(0.76, 1.845) - 0.034, 1.845), (90, 0, -5), 0.010, HEAVY)); b.append(text(c["model"], m, 0.115, (0.76, F(0.76, 1.845) - 0.034, 1.845), (90, 0, 5), 0.010, HEAVY))
    return b + blades(H, "paint", 1.05, 1.66)


def face_shield(c, H):
    """The Titan 60, the heaviest of the family: a tall shield of upright blades in a bright frame, lines of light that run from its shoulders to the lamps, and a guard of steel tube in front."""
    b = []; F = H.front; tm = c.get("trim_metal", "gold")
    b.append(H.patch(-1.06, 1.06, 1.03, 2.00, 0.010, "gloss_black", 0.03, 22, 14, lambda u, w: (-(2 * u - 1) * 0.10 * (1 - w) ** 1.5, 0.045 * abs(2 * u - 1) ** 2 * w)))
    half = lambda z: float(np.interp(z, [1.06, 1.12, 1.30, 1.62, 1.72], [0.40, 0.53, 0.66, 0.735, 0.70])); X = np.linspace(-0.69, 0.69, 19)
    for i, x in enumerate(X):
        zs = [z for z in np.linspace(1.075, 1.705, 30) if half(z) > abs(x) + 0.018]
        if len(zs) > 3: b.append(on_mask(H, [(x, z) for z in zs[:: max(1, len(zs) // 8)] + [zs[-1]]], 0.040, 0.021, "satin" if i % 2 else "black", 8, flat=0.5, up=(1, 0, 0)))
    out = round_poly([(-0.40, 1.045), (0.40, 1.045), (0.675, 1.285), (0.755, 1.735), (-0.755, 1.735), (-0.675, 1.285)], [0.05, 0.05, 0.16, 0.05, 0.05, 0.16], 6); b.append(on_mask(H, out, 0.030, 0.024, "chrome", 12, True)); b.append(on_mask(H, [(x * 0.955, 1.39 + (z - 1.39) * 0.945) for x, z in out], 0.052, 0.0065, tm, 6, True))
    b.append(text("ARO", "chrome", 0.205, (0, F(0, 1.86) - 0.026, 1.865), (90, 0, 0), 0.022, HEAVY)); m = c.get("name_metal", "gold")
    b.append(text(c.get("line", "TITAN"), m, 0.088, (-0.70, F(0.70, 1.865) - 0.024, 1.860), (90, 0, -4), 0.010, HEAVY)); b.append(text(c["model"], m, 0.110, (0.70, F(0.70, 1.865) - 0.024, 1.860), (90, 0, 4), 0.010, HEAVY))
    for sg in (1, -1):
        for d, q in ((0.0, 0.0095), (0.075, 0.0055)): b.append(on_mask(H, [(sg * (x + d), z - d * 0.5) for x, z in smooth_path([(0.80, 1.74), (0.875, 1.66), (0.90, 1.46), (0.885, 1.26), (0.94, 1.10)], 6)], 0.016, q, "glow", 8))
    # the guard: two hoops and their feet, clear of the lamps
    Y = lambda x: -3.965 + 0.10 * (abs(x) / 0.72) ** 2
    for z, e in ((0.60, 0.70), (1.03, 0.62), (1.22, 0.50)): b.append(tube([(x, Y(x), z) for x in np.linspace(-e, e, 17)], 0.030, "chrome", 14))
    for x in (-0.44, 0.44): b.append(tube(smooth_path([(x * 1.35, -3.80, 0.50), (x * 1.30, Y(x) - 0.004, 0.60), (x * 1.18, Y(x), 0.95), (x * 1.0, Y(x), 1.20), (x * 0.92, F(x, 1.27) - 0.05, 1.27)], 6), 0.034, "chrome", 14))
    return b + blades(H)


def names(c, H, z, m, x=0.72, zs=0.0):
    """The family on one side, the number on the other."""
    F = H.front; return [text(c.get("line", "TITAN"), m, 0.088, (-x, F(x, z) - 0.024, z), (90, 0, -4), 0.010, HEAVY), text(c["model"], m, 0.104, (x, F(x, z) - 0.024, z), (90, 0, 4), 0.010, HEAVY)]


def face_wing(c, H):
    """The Titan 440, the light one of the long roads: a painted front, one bright wing across it that carries the name, and under it a wide mouth of honeycomb."""
    b = []; F = H.front; tm = c.get("trim_metal", "chrome")
    b.append(H.patch(-0.93, 0.93, 1.05, 1.60, 0.004, "black", 0.02, 22, 10, lambda u, w: (-(2 * u - 1) * 0.12 * (1 - w) ** 2, 0)))
    r = 0.047; half = lambda z: float(np.interp(z, [1.05, 1.30, 1.60], [0.80, 0.90, 0.92]))
    for j in range(7):
        z = 1.105 + j * r * 1.56
        for i in range(-12, 13):
            x = (i + 0.5 * (j % 2)) * r * 1.80
            if abs(x) < half(z) - 0.05: b.append(on_mask(H, [(x + r * math.sin(t), z + r * math.cos(t)) for t in np.linspace(0, 2 * math.pi, 7)[:-1]], 0.020, 0.0075, "plastic_grey", 4, True))
    b.append(on_mask(H, round_poly([(-0.83, 1.045), (0.83, 1.045), (0.945, 1.615), (-0.945, 1.615)], [0.10, 0.10, 0.06, 0.06], 6), 0.020, 0.015, "gloss_black", 10, True))
    X = np.linspace(-1.09, 1.09, 33); b.append(on_mask(H, [(x, 1.735 + 0.085 * (abs(x) / 1.09) ** 1.6) for x in X], 0.032, 0.052, tm, 12, flat=0.50, up=(0, 0, 1)))
    b.append(H.patch(-0.36, 0.36, 1.655, 1.845, 0.092, "gloss_black", 0.03, 10, 5, lambda u, w: ((2 * u - 1) * 0.035 * w, 0))); b.append(text("ARO", tm, 0.165, (0, F(0, 1.75) - 0.128, 1.750), (90, 0, 0), 0.016, HEAVY)); b.append(on_mask(H, [(x, 1.850) for x in np.linspace(-0.385, 0.385, 9)], 0.112, 0.0065, "glow", 8))
    return b + names(c, H, 1.925, c.get("name_metal", "gloss_black"), 0.78) + blades(H, "gloss_black", 1.05, 1.66)


def face_twin(c, H):
    """The Titan 460: two mouths one over the other with a painted bar between them, both framed in steel, and upright lines of light beside them."""
    b = []; F = H.front; tm = c.get("trim_metal", "satin")
    b.append(H.patch(-1.06, 1.06, 1.03, 2.00, 0.010, "gloss_black", 0.03, 22, 14, lambda u, w: (-(2 * u - 1) * 0.10 * (1 - w) ** 1.5, 0.045 * abs(2 * u - 1) ** 2 * w)))
    for z0, z1, e0, e1, n in ((1.075, 1.315, 0.60, 0.70, 4), (1.445, 1.690, 0.72, 0.76, 4)):
        for i in range(n): z = z0 + 0.045 + i * (z1 - z0 - 0.09) / (n - 1); e = e0 + (e1 - e0) * (z - z0) / (z1 - z0) - 0.02; b.append(on_mask(H, [(x, z) for x in np.linspace(-e, e, 17)], 0.032, 0.021, "black" if i % 2 else "plastic_grey", 8, flat=0.45, up=(0, 0, 1)))
        b.append(on_mask(H, round_poly([(-e0, z0), (e0, z0), (e1, z1), (-e1, z1)], 0.055, 6), 0.036, 0.0165, tm, 12, True))
    b.append(on_mask(H, [(x, 1.380 - 0.012 * (1 - (x / 0.75) ** 2)) for x in np.linspace(-0.75, 0.75, 23)], 0.040, 0.046, "paint", 12, flat=0.55, up=(0, 0, 1)))
    for sg in (1, -1):
        for i, (x, a, e) in enumerate(((0.835, 1.11, 1.70), (0.900, 1.17, 1.66), (0.965, 1.24, 1.60))): b.append(on_mask(H, [(sg * (x + 0.03 * t), a + (e - a) * t) for t in np.linspace(0, 1, 6)], 0.018, 0.0085 - 0.0018 * i, "glow", 8, up=(1, 0, 0)))
    b.append(text("ARO", "chrome", 0.205, (0, F(0, 1.86) - 0.026, 1.855), (90, 0, 0), 0.022, HEAVY)); return b + names(c, H, 1.855, c.get("name_metal", "satin"), 0.70) + blades(H, "paint", 1.05, 1.97)


def wipers(c, H):
    """Wipers, and the sun visor with the owner's words on it where a head carries some."""
    b = []; F = H.front
    for x0, x1 in ((-0.86, -0.10), (0.00, 0.76)):
        b.append(cyl((x0, F(x0, 2.075) - 0.005, 2.075), (x0, F(x0, 2.075) - 0.042, 2.080), 0.020, "black", 14)); b.append(tube([(x0, F(x0, 2.09) - 0.038, 2.085), ((x0 + x1) / 2, F((x0 + x1) / 2, 2.13) - 0.036, 2.125), (x1, F(x1, 2.16) - 0.030, 2.155)], 0.009, "black", 8)); b.append(tube([(x, F(x, 2.13 + (x - x0) * 0.045) - 0.020, 2.128 + (x - x0) * 0.045) for x in np.linspace(x0 + 0.10, x1 + 0.12, 8)], 0.0085, "rubber", 6))
    v, f, k = [], [], 18; row = ((3.05, 0.020), (3.035, 0.150), (2.905, 0.205), (2.898, 0.196), (3.020, 0.135), (3.035, 0.020))
    for zz, out in row:
        for i in range(k + 1): x = -1.09 + 2.18 * i / k; v.append((x, F(x, min(zz, 3.05)) - out * (1 - 0.30 * abs(x / 1.09) ** 4), zz + 0.012 * (1 - (x / 1.09) ** 2)))
    for q in range(len(row) - 1): f += [(q * (k + 1) + i, q * (k + 1) + i + 1, (q + 1) * (k + 1) + i + 1, (q + 1) * (k + 1) + i) for i in range(k)]
    b.append(S.obj("visor", v, f, c.get("visor", "gloss_black")))
    if c.get("words"):                                                                               # painted on the visor, as every lorry on the long roads has its own words
        o = text(c["words"], c.get("words_paint", "white"), 0.090, (0, 0, 2.972), (90, 0, 0), 0.003, HEAVY); out = lambda x, z: F(x, z) - (float(np.interp(z, [2.905, 3.035], [0.205, 0.150])) + 0.012) * (1 - 0.30 * abs(x / 1.09) ** 4); [setattr(p.co, "y", p.co.y + out(p.co.x, p.co.z)) for p in o.data.vertices]; b.append(o)
    return b


def roof(c, H):
    """Marker lamps, and on the long distance heads the bar with its four lamps and the horns."""
    b, head = [], []; F = H.front; zt = 3.14 if H.top > 3.3 else 3.075
    for x in (-0.86, -0.30, 0.30, 0.86): b.append(soft((x - 0.065, F(x, zt) - 0.020, zt - 0.018), (x + 0.065, F(x, zt) + 0.06, zt + 0.024), "lamp_amber", 0.018, levels=1))
    if c.get("lamp_bar"):
        z = c["lamp_bar"]; P = [(x, F(x, z) - 0.105, z + 0.02 * (1 - (x / 0.95) ** 2)) for x in np.linspace(-0.92, 0.92, 15)]; b.append(tube(P, 0.024, "chrome", 12)); b += [cyl((x, F(x, z) - 0.10, z), (x, F(x, z) + 0.05, z), 0.017, "chrome", 10) for x in (-0.80, 0.0, 0.80)]
        for x in (-0.66, -0.23, 0.23, 0.66):
            y = F(x, z) - 0.150; q = lathe([(0.075, 0.012), (0.066, 0.060), (0.036, 0.098), (0.0, 0.112), (-0.010, 0.112), (-0.010, 0.120), (0.030, 0.112), (0.090, 0.060), (0.110, 0.020)], "chrome", 30, "y"); place(q, (x, y, z + 0.150)); b.append(q)
            b.append(cyl((x, y + 0.012, z + 0.150), (x, y + 0.004, z + 0.150), 0.098, "lamp_white", 26)); b.append(cyl((x, y + 0.045, z), (x, y + 0.045, z + 0.045), 0.012, "chrome", 8))
    if c.get("horns"):
        for sg in (1, -1): x = sg * 0.42; z = H.top + 0.055; b.append(lathe([(0.0, 0.0), (0.0, 0.028), (0.46, 0.036), (0.60, 0.082), (0.606, 0.076), (0.47, 0.022), (0.02, 0.018)], "chrome", 24)); place(b[-1], (x, H.back - 0.62, z), (0, 0, -90)); b += [cyl((x, H.back - y, H.top - 0.04), (x, H.back - y, z), 0.013, "chrome", 8) for y in (0.74, 1.02)]
    return b, head


def sides(c, H):
    """Handles, mirrors, steps up to the door, the gold sweep, the name on the sleeping cabin, the air guides behind."""
    b = []; bk = H.back; deep = bk > -1.70
    b += two(lambda s: [soft((1.243, -2.47, 1.72), (1.272, -2.29, 1.765), "black", 0.012, levels=1), soft((1.236, -2.50, 1.695), (1.250, -2.26, 1.79), "seal", 0.02, levels=1)])
    m = c.get("mirror", "paint")
    b += two(lambda s: [tube(smooth_path([(1.13, -3.43, 3.00), (1.30, -3.60, 3.05), (1.415, -3.625, 2.99), (1.425, -3.625, 2.16), (1.35, -3.60, 2.08), (1.20, -3.50, 2.10)], 6), 0.017, "black", 10), soft((1.300, -3.700, 2.36), (1.560, -3.585, 2.90), m, 0.05), soft((1.306, -3.690, 2.11), (1.545, -3.585, 2.315), m, 0.045), soft((1.302, -3.704, 2.335), (1.555, -3.62, 2.375), "gloss_black", 0.02, levels=1)])
    for sg in (1, -1): b += S.mirror_glass((sg * 1.430, -3.572, 2.63), 0.222, 0.475, sg, 0.03, t=0.03); b += S.mirror_glass((sg * 1.425, -3.572, 2.213), 0.205, 0.160, sg, 0.03, 0.45, t=0.03)
    # grab rails in the door frame, steps
    b += two(lambda s: [tube(smooth_path([(1.245, -3.49, 1.36), (1.275, -3.50, 1.48), (1.275, -3.50, 2.02), (1.240, -3.49, 2.12)], 5), 0.014, "satin", 8)])
    if deep:
        b += two(lambda s: [H.band([(-3.36, 1.52, 0.004), (-2.95, 1.555, 0.022), (-2.45, 1.66, 0.034), (-2.00, 1.86, 0.030), (-1.66, 2.16, 0.010)], "paint2"), H.band([(-3.20, 1.455, 0.003), (-2.80, 1.475, 0.010), (-2.35, 1.545, 0.016), (-1.92, 1.70, 0.013), (-1.64, 1.88, 0.004)], "paint2")])
        L = [(-2.14, 1.10), (bk - 0.10, 1.10), (bk - 0.10, 1.40), (-2.02, 1.40)]; W2 = round_poly([(-2.10, 2.78), (bk - 0.16, 2.78), (bk - 0.16, 2.98), (-2.10, 2.98)], 0.05, 5)
        def panel(ol, m, off, w=None):
            o = prism(ol, "x", 0.0, 0.004, m) if w is None else ring(ol, w, "x", 0.0, 0.003, m); [setattr(v.co, "x", H.side(v.co.z) + off + v.co.x) for v in o.data.vertices]; return o if sum(p.normal.x * p.area for p in o.data.polygons if p.normal.x > 0) else o
        b += two(lambda s: [panel(round_poly(L, 0.03, 4), "seal", 0.0005, 0.007), panel(W2, "gloss_black", 0.002), panel(W2, "satin", 0.004, 0.008), cyl((1.232, bk - 0.30, 1.25), (1.243, bk - 0.30, 1.25), 0.016, "black", 12)])
        z = 2.53; b.append(text("ARO", c.get("side_name", "gold"), 0.30, (H.side(z) + 0.001, (bk - 2.20) / 2, z), (90, 0, 90), 0.012, HEAVY)); b.append(text("ARO", c.get("side_name", "gold"), 0.30, (-H.side(z) - 0.001, (bk - 2.20) / 2, z), (90, 0, -90), 0.012, HEAVY))
        for sg in (1, -1): b.append(text(f"{c.get('line', 'TITAN')} {c['model']}", c.get("small_name", "gloss_black"), 0.085, (sg * (H.side(2.33) + 0.001), (bk - 2.20) / 2, 2.345), (90, 0, 90 * sg), 0.006, HEAVY))
    else: b += two(lambda s: [H.band([(-3.36, 1.50, 0.004), (-2.90, 1.52, 0.020), (-2.40, 1.60, 0.026), (bk - 0.08, 1.74, 0.012)], "paint2")]); b += [text(f"{c.get('line', 'TITAN')} {c['model']}", c.get("side_name", "gold"), 0.105, (sg * (H.side(1.90) + 0.001), -2.84, 1.885), (90, 0, 90 * sg), 0.008, HEAVY) for sg in (1, -1)]
    # guides that close the gap to the body behind: thin wings, a little inwards
    zt = H.top - 0.16
    if c.get("guides", deep): b += two(lambda s: [slices([[(H.side(min(z, 3.3)) - 0.012 - 0.05 * t ** 2 - q, bk - 0.02 + t * 0.44 - 0.10 * t * max(0, (z - 2.6) / 1.2), z) for q in (0.0, 0.018) for t in ((0, 0.33, 0.66, 1) if q == 0 else (1, 0.66, 0.33, 0))] for z in np.linspace(1.12, zt, 12)], "paint", "guide")])
    return b


def rear_wall(c, H, end):
    """What the driver of the car behind sees when the head runs alone: ribs, the name, the air intake, the exhaust, the coiled air lines on their hook."""
    b, hoses = [], []; y = H.back; zt = min(H.top - 0.35, 3.25)
    b += [box((x - 0.018, y - 0.004, 1.30), (x + 0.018, y + 0.014, zt), "paint", 0.006) for x in (-0.66, -0.33, 0.33, 0.66)]; b.append(box((-0.80, y - 0.004, 1.86), (0.80, y + 0.018, 1.90), "paint", 0.006)); b.append(text("ARO", "gloss_black", 0.30, (0, y + 0.012, 2.42), (90, 0, 180), 0.010, HEAVY))
    # snorkel on the left, exhaust with its heat shield on the right; a long nose has its pipes at the corners instead
    if c.get("stacks"): b += longnose.stacks(c, H, c["stacks"])
    else: b.append(soft((0.86, y + 0.02, 1.15), (1.13, y + 0.26, zt + 0.10), "plastic", 0.05, levels=1)); b += [box((0.89, y + 0.255, zt - 0.62 + i * 0.075), (1.10, y + 0.272, zt - 0.590 + i * 0.075), "black", 0.004) for i in range(8)]
    if not c.get("stacks"): b.append(cyl((-0.98, y + 0.16, 1.10), (-0.98, y + 0.16, zt + 0.12), 0.085, "satin", 28, 0.01)); b.append(tube(smooth_path([(-0.98, y + 0.16, zt + 0.08), (-0.98, y + 0.16, zt + 0.24), (-1.00, y + 0.24, zt + 0.36)], 6), 0.060, "chrome", 20)); b += [cyl((-0.98, y + 0.16, z), (-0.98, y + 0.16, z + 0.018), 0.092, "black", 28) for z in (1.4, 1.9, 2.4, 2.9) if z < zt]
    b.append(box((-0.72, y + 0.03, 1.035), (0.72, y + 0.72, 1.060), "floor_metal", 0.004)); b += [box((-0.72, y + 0.06 + i * 0.095, 1.060), (0.72, y + 0.078 + i * 0.095, 1.067), "aluminium", 0.002) for i in range(7)]      # the walkway over the gearbox
    b.append(box((-0.34, y + 0.004, 1.60), (0.34, y + 0.05, 1.72), "black", 0.010))
    for i, (x, m) in enumerate(((-0.22, "red"), (0.0, "black"), (0.22, "yellow"))):
        b.append(cyl((x, y + 0.03, 1.66), (x, y + 0.085, 1.66), 0.028, "satin", 14)); t = np.linspace(0, 1, 150); q = [(x + 0.055 * math.cos(2 * math.pi * 13 * s) + 0.02 * i, y + 0.115 + 0.05 * math.sin(2 * math.pi * 13 * s) + 0.05 * math.sin(math.pi * s), 1.64 - 0.46 * math.sin(math.pi * s)) for s in t]
        hoses.append(tube([(x + (0.02 * i + 0.055) * s, y + 0.09 + 0.02 * s, 1.655 - 0.01 * s) for s in np.linspace(0, 1, 4)] + q[4:-4] + [(x + 0.10, y + 0.10, 1.655)], 0.0095, m, 6))
    return b, hoses


def bumper(c):
    """The lower face: two upright blades of lamps, a deep mouth, the plate, steps in its corners."""
    b, head, ind, lens = [], [], [], []; W, Y = 1.250, -3.835; rows = []
    for z, ins in ((0.36, 0.055), (0.39, 0.018), (0.46, 0.0), (0.86, 0.0), (0.975, 0.010), (1.005, 0.035)):
        p = round_poly([(-W + ins, Y + ins), (W - ins, Y + ins), (W - ins, -3.10), (-W + ins, -3.10)], [0.27, 0.27, 0.02, 0.02], 8); a, d = np.array(p[8]), np.array(p[9]); q = p[:9] + [a + (d - a) * t for t in np.linspace(0, 1, 11)[1:-1]] + p[9:]; rows.append([(x, y - 0.070 * (1 - (x / W) ** 2) * max(0.0, 1 - (y - Y) / 0.27), z) for x, y in q])
    fr = lambda x: Y - 0.070 * (1 - (x / W) ** 2); o = slices(rows, c.get("bumper", "paint"), "bumper"); mouth = round_poly([(-0.60, 0.46), (0.60, 0.46), (0.68, 0.80), (0.0, 0.735), (-0.68, 0.80)], [0.03, 0.03, 0.05, 0.02, 0.05], 5); cuts = [prism(mouth, "y", -4.1, -3.70, "seal")]
    blade = lambda sg: round_poly([(sg * 0.780, 0.50), (sg * 1.165, 0.50), (sg * 1.200, 0.965), (sg * 0.900, 0.965)], 0.045, 6)
    for sg in (1, -1): cuts.append(prism(blade(sg)[::sg], "y", -4.1, -3.60, "gloss_black")); cuts += [box((sg * 1.18 if sg > 0 else -1.4, -3.50, z), (1.4 if sg > 0 else -1.18 * 1.0, -3.13, z + 0.19), "seal", 0) for z in (0.44, 0.72)]
    cut(o, cuts); S.apply(o, "BEVEL", width=0.006, segments=1, limit_method="ANGLE", angle_limit=0.9); K.shade(o, 34); b.append(o)
    low = tube([(x, fr(x) + 0.012, 0.385) for x in np.linspace(-1.02, 1.02, 21)], 0.030, "plastic", 10, flat=0.6); b.append(low)
    b.append(box((-0.62, -3.74, 0.47), (0.62, -3.72, 0.80), "black", 0.003)); b += [tube([(x, fr(x) + 0.055, z - 0.045 * (1 - abs(x) / 0.62)) for x in np.concatenate([np.linspace(-0.62, 0, 8), np.linspace(0, 0.62, 8)[1:]])], 0.013, "plastic_grey", 8, flat=0.6) for z in (0.565, 0.635, 0.705)]
    b += [box((-0.27, fr(0) - 0.020, 0.835), (0.27, fr(0) - 0.006, 0.945), "white", 0.004), text(c.get("plate", "ARO-480 KN"), "green", 0.074, (0, fr(0) - 0.0225, 0.890), (90, 0, 0), 0.002, BOLD)]
    for sg in (1, -1):
        for z, x, h in ((0.600, 0.975, 0.074), (0.765, 1.010, 0.068)):                               # two cells of light, one over the other
            q = lathe([(0.10, 0.010), (0.085, h * 0.55), (0.04, h * 0.95), (0.0, h * 1.12), (-0.008, h * 1.12), (-0.008, h * 1.20), (0.05, h * 1.05), (0.11, 0.02)], "reflector", 28 if c.get("lamps") == "round" else 6, "y"); place(q, (0, 0, 0), (0, 30, 0)); place(q, (sg * x, -3.705, z), scale=(1.0 if c.get("lamps") == "round" else 1.30, 1, 1)); b.append(q); head.append(soft((sg * x - h * 0.62, -3.715, z - h * 0.46), (sg * x + h * 0.62, -3.675, z + h * 0.46), "lamp_white", 0.012, levels=1))
        if c.get("lamps") == "round": [head.append(tube([(sg * x + (h * 1.16) * math.cos(t), -3.738, z + (h * 1.16) * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 29)[:-1]], 0.0085, "lamp_white", 8, True, up=(0, 1, 0))) for z, x, h in ((0.600, 0.975, 0.074), (0.765, 1.010, 0.068))]      # a ring of light round each
        else: head.append(tube([(sg * 0.835, -3.745, 0.530), (sg * 0.872, -3.742, 0.700), (sg * 0.922, -3.735, 0.905), (sg * 1.150, -3.690, 0.915)], 0.0115, "lamp_white", 8, up=(0, 1, 0)))
        ind.append(tube([(sg * 1.140, -3.680, 0.530), (sg * 1.150, -3.678, 0.700), (sg * 1.163, -3.676, 0.860)], 0.0165, "lamp_amber", 8, up=(0, 1, 0)))
        L = prism(blade(sg)[::sg], "y", 0.0, 0.006, "glass"); [setattr(v.co, "y", fr(v.co.x) + 0.018 + v.co.y + 0.27 * max(0, (abs(v.co.x) - 1.00) / 0.25) ** 2) for v in L.data.vertices]; lens.append(L)
        b.append(cyl((sg * 0.34, fr(0.34) + 0.03, 0.43), (sg * 0.34, fr(0.34) - 0.004, 0.43), 0.026, "black", 14)); b += [box((sg * 1.135 - 0.10, -3.49, z), (sg * 1.135 + 0.10, -3.14, z + 0.014), "floor_metal", 0.003) for z in (0.445, 0.725)]
    b += two(lambda s: [box((1.02, -3.12, 0.46), (1.235, -3.085, 1.02), "plastic", 0.01)])
    return b, head, ind, lens


def fifth_wheel(y, z):
    """The coupling: a greased plate with its throat open to the back, tilted a little, on two stands."""
    o = [(-0.30, -0.44), (0.30, -0.44), (0.47, -0.22), (0.47, 0.14), (0.31, 0.50), (0.145, 0.52), (0.050, 0.09), (-0.050, 0.09), (-0.145, 0.52), (-0.31, 0.50), (-0.47, 0.14), (-0.47, -0.22)]; p = prism(round_poly(o, [0.10, 0.10, 0.12, 0.12, 0.05, 0.03, 0.04, 0.04, 0.03, 0.05, 0.12, 0.12], 4), "z", -0.045, 0.0, "grease"); S.apply(p, "BEVEL", width=0.008, segments=1, limit_method="ANGLE", angle_limit=0.9); K.shade(p, 35)
    parts = [p, lathe([(-0.050, 0.075), (-0.050, 0.115), (-0.012, 0.115), (-0.012, 0.075)], "steel", 24, "z")] + [box((-0.40, q - 0.012, -0.095), (0.40, q + 0.012, -0.040), "frame", 0.004) for q in (-0.28, -0.08)]; [place(q, (0, y, z), (-3.0, 0, 0)) for q in parts]
    for sg in (1, -1): parts += [prism([(y - 0.20, 1.005), (y + 0.20, 1.005), (y + 0.075, z - 0.050), (y - 0.075, z - 0.050)], "x", sg * 0.33 - 0.03, sg * 0.33 + 0.03, "frame"), cyl((sg * 0.28, y, z - 0.075), (sg * 0.40, y, z - 0.075), 0.034, "steel", 16)]
    parts.append(box((-0.47, y - 0.34, 0.985), (0.47, y + 0.34, 1.010), "frame", 0.006)); parts.append(tube([(0.10, y - 0.06, z - 0.075), (0.60, y - 0.08, z - 0.085), (0.68, y - 0.08, z - 0.085)], 0.013, "red", 8)); return parts


def frame(c, H):
    """The rails with everything that hangs on them."""
    b, brake, ind, rev = [], [], [], []; rear, king, end = c["rear"], c["king"], c["end"]; y0 = H.back + 0.14; ax = c.get("axle", AXLE)
    for sg in (1, -1):
        b.append(box((sg * 0.42 - 0.04, ax - {"classic": 1.22, "aero": 0.66}[c["nose"]] if c.get("nose") else -3.60, 0.74), (sg * 0.42 + 0.04, end - 0.04, 0.985), "frame", 0.012)); b += S.leaf_spring(sg * 0.56, ax, 0.66, 1.25)
        for y in rear: b.append(soft((sg * 0.54 - 0.11, y + 0.22, 0.52), (sg * 0.54 + 0.11, y + 0.46, 0.78), "rubber", 0.06, levels=1)); b.append(box((sg * 0.54 - 0.045, y - 0.42, 0.50), (sg * 0.54 + 0.045, y + 0.46, 0.545), "frame", 0.008))
    b += [box((-0.42, y, 0.80), (0.42, y + 0.08, 0.93), "frame", 0.01) for y in np.arange(-1.6, end - 0.3, 0.62)]; b.append(cyl((-0.95, ax, R), (0.95, ax, R), 0.05, "frame", 14)); b.append(soft((-0.36, -3.30, 0.55), (0.36, -1.70, 1.10), "frame", 0.08, levels=1)); b.append(soft((-0.22, -1.72, 0.56), (0.22, -0.95, 0.98), "frame", 0.07, levels=1))
    b.append(cyl((0, -0.98, 0.70), (0, rear[0], 0.60), 0.05, "frame", 16)); b += [cyl((0, a, 0.60), (0, e, 0.60), 0.045, "frame", 14) for a, e in zip(rear, rear[1:])]
    for y in rear: b.append(cyl((-0.85, y, R), (0.85, y, R), 0.085, "frame", 16)); b.append(soft((-0.22, y - 0.22, 0.34), (0.22, y + 0.22, 0.78), "frame", 0.13))
    # left: the polished tank; right: battery and air; a step in front of both
    y1 = rear[0] - 0.80
    def tank(x, a, e):
        o = [soft((x - 0.31, a, 0.42), (x + 0.31, e, 0.985), "polished", 0.13, levels=2)]; o += [tube([(x + dx, q, z) for dx, z in [(0.318 * np.sign(math.cos(t)) * abs(math.cos(t)) ** 0.45, 0.702 + 0.290 * np.sign(math.sin(t)) * abs(math.sin(t)) ** 0.45) for t in np.linspace(0, 2 * math.pi, 33)[:-1]]], 0.013, "satin", 6, True, up=(0, 1, 0)) for q in (a + 0.17, e - 0.17)]; o += [cyl((x + 0.16, a + 0.24, 0.965), (x + 0.20, a + 0.24, 1.035), 0.050, "black", 18, 0.006)]
        return o
    b += tank(0.90, y0 + 0.02, y1); b.append(box((0.62, y0 - 0.02, 0.985), (1.20, y0 + 0.50, 1.005), "floor_metal", 0.004))
    m = (y0 + y1) / 2; b.append(box((-1.21, y0 + 0.02, 0.42), (-0.60, m - 0.04, 0.985), "plastic", 0.025)); b += [box((-1.216, y0 + 0.07, 0.52 + i * 0.13), (-1.205, m - 0.09, 0.545 + i * 0.13), "black", 0.003) for i in range(3)]; b += [cyl((-0.98 + i * 0.24, m + 0.02, 0.74), (-0.98 + i * 0.24, y1, 0.74), 0.112, "satin", 24, 0.03) for i in range(2)]
    # wings over the driven wheels, in one sweep where there are two axles
    for sg in (1, -1):
        arc = [(rear[0] + 0.675 * math.cos(a), R + 0.675 * math.sin(a)) for a in np.linspace(math.pi - 0.10, math.pi / 2, 9)] + [(rear[-1] + 0.675 * math.cos(a), R + 0.675 * math.sin(a)) for a in np.linspace(math.pi / 2, 0.06, 9)]; arc = [p for i, p in enumerate(arc) if i == 0 or math.dist(p, arc[i - 1]) > 1e-3]; v, f = [], []
        for i, (y, z) in enumerate(arc): a, e = arc[max(i - 1, 0)], arc[min(i + 1, len(arc) - 1)]; n = np.array([e[1] - a[1], -(e[0] - a[0])]); n /= np.linalg.norm(n); v += [(sg * 0.72, y, z), (sg * 1.235, y, z), (sg * 1.255, y + n[0] * 0.055, z + n[1] * 0.055), (sg * 1.238, y + n[0] * 0.050, z + n[1] * 0.050)]
        for i in range(len(arc) - 1): f += [(4 * i + j, 4 * i + j + 1, 4 * i + j + 5, 4 * i + j + 4) for j in range(3)]
        b.append(S.obj("wing", v, f, "plastic", 50)); x = sg * 0.98; y = rear[-1] + 0.70; b += [box((x - 0.25, y - 0.006, 0.20), (x + 0.25, y + 0.006, 0.66), "rubber", 0), text("ARO", "white", 0.145, (x, y + 0.009, 0.40), (90, 0, 180), 0.002, HEAVY)]
        # rear lamps: one flat box, three lights in it
        x = sg * 0.90; z = 0.80; b.append(box((x - 0.27, end - 0.10, z - 0.07), (x + 0.27, end - 0.01, z + 0.10), "black", 0.014)); f0, f1 = end - 0.022, end + 0.004
        brake.append(box((x + sg * 0.03 - 0.115, f0, z - 0.045), (x + sg * 0.03 + 0.115, f1, z + 0.075), "lamp_red", 0.010)); ind.append(box((x + sg * 0.200 - 0.045, f0, z - 0.045), (x + sg * 0.200 + 0.045, f1, z + 0.075), "lamp_amber", 0.010)); rev.append(box((x - sg * 0.180 - 0.055, f0, z - 0.045), (x - sg * 0.180 + 0.055, f1, z + 0.075), "lamp_white", 0.010))
        b.append(box((sg * 0.42 - 0.02, end - 0.09, 0.70), (sg * 0.66, end - 0.05, 0.90), "frame", 0.006))
    b.append(box((-0.62, end - 0.05, 0.72), (0.62, end, 0.96), "frame", 0.012)); b += [box((-0.27, end + 0.002, 0.765), (0.27, end + 0.012, 0.875), "white", 0.004), text(c.get("plate", "ARO-480 KN"), "green", 0.074, (0, end + 0.0145, 0.820), (90, 0, 180), 0.002, BOLD)]
    b += fifth_wheel(king, PLATE_Z); return b, brake, ind, rev


def interior(c, H):
    """The driver's place: the 2050 dash of cabin50 across a wide flat floor, an armchair for the driver and one for the mate, a made bed behind, lines of light, woven cloth, pennants from home."""
    b, screen = [], []; look = c.get("look", {}); D, D2, ST, SM, L, MT = c.get("dash", "suede"), c.get("dash2", "beige"), c.get("seat", "beige"), c.get("seat_mid", "accent"), c.get("lining", "beige"), c.get("metal", "satin"); bk = H.back - 0.06; roof_z = 3.02 if H.top < 3.3 else min(H.top - 0.12, 3.40); bed = bk > -1.75
    fl, wi, x0, dz = 1.50, 1.185, 0.56, 2.235; bow = lambda x: 0.10 * max(0, (abs(x) - 0.74) / 0.43) ** 2
    b.append(box((-wi, -3.62, fl - 0.012), (wi, bk + 0.004, fl + 0.004), "carpet", 0)); b.append(soft((-0.30, -3.30, fl - 0.05), (0.30, -1.95, fl + 0.16), "carpet", 0.05, levels=1))
    c.setdefault("glass", 1.26); cabin50.big_front(b, screen, c, (-wi + 0.02, wi - 0.02), -3.62, -3.055, dz, x0, bow, 0.55, (0.04, -2.64, dz - 0.255, 0.44))
    for sg in (1, -1):                                                                                # doors
        w = wi + 0.004; q = [soft((w - 0.035, -3.36, 1.55), (w + 0.004, -2.29, 2.135), D2, 0.03, levels=1), soft((w - 0.055, -3.30, 1.96), (w - 0.012, -2.33, 2.08), D, 0.025, levels=1), soft((w - 0.130, -3.02, 1.880), (w - 0.02, -2.34, 1.940), D, 0.024), soft((w - 0.080, -3.24, 1.56), (w - 0.02, -2.40, 1.70), D, 0.025, levels=1)]
        q += [tube([(w - 0.057, y, 1.952) for y in np.linspace(-3.27, -2.36, 10)], 0.0034, "glow", 6, up=(1, 0, 0)), tube(smooth_path([(w - 0.03, -2.98, 2.02), (w - 0.078, -2.94, 2.02), (w - 0.078, -2.74, 2.02), (w - 0.03, -2.70, 2.02)], 5), 0.0095, MT, 8), box((w - 0.140, -2.86, 1.938), (w - 0.062, -2.64, 1.948), "glass_black", 0.004)] + [tube([(w - 0.036, y, 1.80) for y in np.linspace(-3.20, -2.42, 6)], 0.012, c.get("trim", "wood"), 8, flat=0.35, up=(0, 0, 1))]
        q.append(tube(smooth_path([(1.125, -3.34, 2.40), (1.075, -3.32, 2.46), (1.055, -3.25, 2.78), (1.085, -3.22, 2.87)], 5), 0.015, MT, 8)); b += q if sg > 0 else [mirror(o) for o in q]
    # roof: a console with lockers and a line of light, two sun visors
    b.append(soft((-0.98, -3.12, roof_z - 0.02 - (0.24 if roof_z > 3.2 else 0.10)), (0.98, -2.86, roof_z - 0.01), L, 0.05, levels=1)); b.append(tube([(x, -2.862, roof_z - 0.05) for x in np.linspace(-0.93, 0.93, 12)], 0.0034, "glow", 6, up=(0, 1, 0)))
    if roof_z > 3.2: b += [box((x - 0.16, -2.868, roof_z - 0.215), (x + 0.16, -2.850, roof_z - 0.075), D, 0.008) for x in (-0.72, -0.36, 0.0, 0.36, 0.72)]
    b += [soft((x - 0.31, -3.335, 2.93), (x + 0.31, -3.310, 3.08), L, 0.012, (-58, 0, 0), levels=1) for x in (0.54, -0.54)]
    # chairs
    for x, y in ((x0, -2.24), (-0.60, -2.12)): b += cabin50.seat((x, y, 1.935), 0.56, 0.64, 10, ST, SM, MT, 0.42, look.get("piping"))
    b.append(box((-wi, bk - 0.03, fl), (wi, bk, roof_z), L, 0)); b.append(tube([(1.140, -2.28, 2.88), (1.143, -2.28, 2.15), (1.13, -2.30, 1.62)], 0.024, "belt", 6, flat=0.12, up=(0, 1, 0)))
    if bed:
        b.append(soft((-wi + 0.03, bk - 0.62, fl + 0.02), (wi - 0.03, bk - 0.03, fl + 0.40), D2, 0.04, levels=1)); b.append(soft((-wi + 0.04, bk - 0.64, fl + 0.38), (wi - 0.04, bk - 0.03, fl + 0.55), "wool", 0.05)); b.append(soft((-wi + 0.03, bk - 0.655, fl + 0.44), (0.42, bk - 0.02, fl + 0.575), c.get("blanket", "accent_cloth"), 0.045)); b.append(soft((0.70, bk - 0.55, fl + 0.53), (1.10, bk - 0.12, fl + 0.66), "white", 0.06))
        b += [o for i, m in enumerate(("gold", "green", "gold")) for o in [tube([(-wi + 0.08 + 0.0, bk - 0.659, fl + 0.470 + i * 0.03), (0.40, bk - 0.659, fl + 0.470 + i * 0.03)], 0.006, m, 6)]]; b.append(tube([(x, bk - 0.045, fl + 0.88) for x in np.linspace(-1.05, 1.05, 10)], 0.0034, "glow", 6, up=(0, 1, 0)))
        b += cabin50.pattern(look.get("pattern", "diamonds"), -0.95, 0.95, lambda x: bk - 0.034, fl + 1.02, 0.10, c.get("inlay", "gold"), 0.0016)
        for sg in (1, -1):                                                                            # curtains drawn aside
            v = [(sg * (wi - 0.02 - 0.012 * i - 0.018 * math.sin(i * 1.5)), bk - 0.66 + 0.018 * i, z) for z in (roof_z - 0.06, fl + 0.60) for i in range(15)]; b.append(S.obj("curtain", v, [(i, i + 1, 16 + i, 15 + i) for i in range(14)], c.get("curtain", "accent_cloth"), 60))
    if c.get("nose"): b += longnose.home(c, H, sys.modules[__name__], wi, roof_z, fl, bk)
    b += [box((x - w, -3.34, 1.60), (x + w, -3.32, 1.72), "rubber", 0.004, rot=(-32, 0, 0)) for x, w in ((x0 + 0.17, 0.036), (x0 + 0.02, 0.046))]
    # from home: cloth with a fringe, pennants, beads
    b += cabin50.cloth(-1.06, x0 - 0.86, -3.58, -3.055, dz, c.get("cloth", "wool"), bow); F = H.front
    for i in range(19):
        x = -0.99 + 1.98 * i / 18; y = F(x, 2.96) + 0.090; b.append(S.obj("pennant", [(x - 0.050, y, 2.975), (x + 0.050, y, 2.975), (x, y + 0.004, 2.880)], [(0, 1, 2)], c.get("pennants", ["green", "white", "gold"])[i % 3], 0)); b.append(S.uv_ball((x, y + 0.004, 2.873), 0.007, "gold"))
    b.append(tube([(x, F(x, 2.96) + 0.090, 2.978) for x in np.linspace(-1.04, 1.04, 9)], 0.004, "gold", 6)); b += [S.uv_ball((0.0, F(0, 2.86) + 0.12, 2.86 - 0.017 * i), 0.008, "wood" if i % 3 else "gold") for i in range(11)]
    c.update(wheel_at=[x0, -2.745, dz - 0.020], tilt=44, wheel_r=0.226, wheel_rz=0.204, wheel_p=2.3); rim, rest, _ = cabin50.wheel(c, "ARO")
    b += [tube(smooth_path([(x0 + sg * 0.05, -2.875, dz - 0.075), (x0 + sg * 0.16, -2.855, dz - 0.045), (x0 + sg * 0.21, -2.840, dz - 0.020)], 5), 0.008, "black", 8) for sg in (1, -1)]; b.append(tube([(x0, -2.80, dz - 0.06), (x0, -3.05, dz - 0.30)], 0.042, "black", 14)); return b, screen, rim, rest


def game(p): return (-float(p[0]), float(p[2]), -float(p[1]))


def build(spec):
    K.clear(); c = spec["tractor"]; assert cabin50.wanted(spec), "a Titan has the cabin of 2050"; S.SURF.update(grease=S.s((0.16, 0.16, 0.165), 0.75, 0.50), polished=S.s((0.80, 0.81, 0.83), 1.0, 0.80)); H = Cab(c.get("roof", "high"), c.get("back", -1.50)); end, king = c["end"], c["king"]
    b, glass = shell(c, H); b += face(c, H); br, head = roof(c, H); b += br; b += sides(c, H); bw, hoses = rear_wall(c, H, end); b += bw; bb, h2, ind, lens = longnose.build(c, H, sys.modules[__name__]) if c.get("nose") else bumper(c); b += bb; head += h2; glass += lens; bi, screen, rim, rest = interior(c, H); b += bi; spec["tablet"] = c["tablet"]; bf, brake, i2, rev = frame(c, H); b += bf
    if c.get("deflector"):
        t = c["deflector"]; rows = [[(x, y, z) for x, y in round_poly([(-w, y0), (w, y0), (w, H.back + 0.02), (-w, H.back + 0.02)], [0.26, 0.26, 0.03, 0.03], 7)] for z, w, y0 in ((H.top - 0.07, 1.04, -2.98), (H.top + 0.10, 1.04, -2.72), (H.top + 0.32, 1.02, -2.36), (t - 0.04, 0.99, -2.06), (t, 0.94, -1.94))]; b.append(slices(rows, "paint", "deflector")); b += [text("ARO", c.get("side_name", "gold"), 0.17, (sg * 1.018, (-2.10 + H.back) / 2, (H.top + t) / 2 + 0.02), (90, 0, 90 * sg), 0.008, HEAVY) for sg in (1, -1)] if t - H.top > 0.3 else []
    P = S.painted; parts = {("body", "body"): P(b), ("body", "hoses"): P(hoses), ("glass", "glass"): P(glass), ("head", "head"): P(head), ("brake", "brake"): P(brake), ("reverse", "reverse"): P(rev), ("indicators", "indicators"): P(ind + i2), ("screen", "screen"): P(screen), ("selector", "selector"): P(c["selector"]["parts"])}; spec["selector"] = c["selector"]["at"]
    rim.name = "rim"; parts[("steering", "steering")] = P([rim] + rest); spec["wheels"] = []
    for i, (y, fr) in enumerate([(c.get("axle", AXLE), True)] + [(y, False) for y in c["rear"]]):
        for sg, n in ((1, "l"), (-1, "r")):
            node = f"{'frmt'[i]}{n}"; spec["wheels"].append(dict(node=node, at=[y, sg], steer=fr, drive=not fr)); o = S.truck_wheel(R, 0.30, 1, dual=not fr, front=fr, face=c.get("rims", "alloy")) + (longnose.wheel_dress(c["caps"], fr, not fr) if c.get("caps") else [])
            for q in o: place(q, scale=(-1, 1, 1)) if sg < 0 else None; place(q, (sg * 1.075, y, R))
            parts[("wheel", node)] = P(o)
    # what the game needs to couple a trailer, and the boxes the head hits things with (a cab and a low frame: a trailer reaches over the frame)
    top = max(H.top, c.get("deflector") or 0); spec["extra_points"] = [("king", game((0, king, PLATE_Z)), (0, 0))] + [(f"hose_{i}", game((x, H.back + 0.085, 1.66)), (0, 0)) for i, x in enumerate((-0.22, 0.0, 0.22))]
    nose = [((-1.20, c["axle"] - 1.26, 0.50), (1.20, -3.70, 1.95))] if c.get("nose") else []
    for i, (lo, hi) in enumerate([((-1.20, -3.70 if nose else -3.86, 0.50), (1.20, H.back + 0.10, top)), ((-1.15, H.back + 0.10, 0.50), (1.15, end, 1.02))] + nose): spec["extra_points"] += [(f"hit_{i}_min", game((hi[0], hi[1], lo[2])), (0, 0)), (f"hit_{i}_max", game((lo[0], lo[1], hi[2])), (0, 0))]
    return parts
