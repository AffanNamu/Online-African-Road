"""Cab-over trucks modelled by our own code: a painted steel cab cut open for its windows and doors, a full cabin, chassis with everything that hangs on it, and a box body. An own design, no maker's.
`build(spec)` reads spec["truck"]; the two trucks of the game differ there (face, body, axles, cabin colours)."""
from __future__ import annotations
import math
from pathlib import Path
import numpy as np
from . import cabin50, core as K, shapes as S
from .shapes import box, soft, cyl, tube, lathe, prism, ring, round_poly, cut, slices, both, copy, place, text, smooth_path

FONT = Path(__file__).resolve().parents[3] / "Assets/_Project/Resources/UI/Fonts"
Z = [0.95, 1.05, 1.25, 1.55, 1.85, 1.95, 2.10, 2.30, 2.50, 2.72, 2.84, 2.92, 2.975, 3.0]
FRONT = [-3.40, -3.415, -3.42, -3.425, -3.42, -3.41, -3.365, -3.30, -3.235, -3.16, -3.11, -3.05, -2.94, -2.80]
WIDE = [1.15, 1.165, 1.175, 1.18, 1.18, 1.178, 1.17, 1.16, 1.15, 1.135, 1.115, 1.08, 1.0, 0.86]
BACK = -1.42


def at(z, col): return float(np.interp(z, Z, col))
def front(x, z): w = at(z, WIDE); return at(z, FRONT) - 0.055 * (1 - min(abs(x) / w, 1) ** 2)


def loop(z, inset=0.0):
    w, f = at(z, WIDE) - inset, at(z, FRONT) + inset; b = BACK - inset; k = max(0.0, (z - 2.84) / 0.16) * 0.25
    p = round_poly([(-w, f), (w, f), (w, b - k), (-w, b - k)], [0.20, 0.20, 0.07, 0.07], 7); out = []
    # the long front edge gets points of its own so that it can be crowned
    a, c = np.array(p[7]), np.array(p[8]); mid = [a + (c - a) * t for t in np.linspace(0, 1, 11)[1:-1]]; q = p[:8] + mid + p[8:]
    for x, y in q: out.append((x, y - 0.055 * (1 - (x / w) ** 2) * (1 if y < f + 0.21 else 0) * max(0.0, 1 - (y - f) / 0.21), z))
    return out


def shell(inset, z0=None, z1=None, m="paint", top=0.0):
    zs = [z for z in np.unique(np.concatenate([Z, np.linspace(0.95, 3.0, 26)])) if (z0 is None or z > z0 + 1e-4) and (z1 is None or z < z1 - 1e-4)]
    zs = ([z0] if z0 is not None else []) + zs + ([z1] if z1 is not None else []); return slices([[(x, y, z - top) for x, y, _ in loop(z, inset)] for z in zs], m)


def patch(x0, x1, z0, z1, off, m, thick=0.02, r=0.03, nx=14, nz=8, name="patch", bottom=None):
    """A panel that follows the front of the cab, `off` in front of it. `bottom` narrows it towards its lower edge."""
    rows = []
    v, f = [], []
    for t in (0, 1):
        for j in range(nz + 1):
            for i in range(nx + 1):
                u, w = i / nx, j / nz; z = z0 + (z1 - z0) * w; k = 1 if bottom is None else bottom + (1 - bottom) * w; mid = (x0 + x1) / 2; x = mid + ((x0 + (x1 - x0) * u) - mid) * k; v.append((x, front(x, z) - off + t * thick, z))
    n = nx + 1; m0 = n * (nz + 1)
    for j in range(nz):
        for i in range(nx): a = j * n + i; f += [(a, a + 1, a + n + 1, a + n), (m0 + a, m0 + a + n, m0 + a + n + 1, m0 + a + 1)]
    edge = [i for i in range(n)] + [j * n + nx for j in range(1, nz + 1)] + [nz * n + i for i in range(nx - 1, -1, -1)] + [j * n for j in range(nz - 1, 0, -1)]
    for a, b in zip(edge, edge[1:] + edge[:1]): f.append((a, m0 + a, m0 + b, b))
    o = S.obj(name, v, f, m, 0); S.apply(o, "BEVEL", width=0.006, segments=2, limit_method="ANGLE"); K.shade(o, 40); return o


WS = lambda: round_poly([(-1.0, 1.985), (1.0, 1.985), (0.965, 2.73), (-0.965, 2.73)], 0.09, 6)
DOOR = lambda: round_poly([(-3.13, 1.10), (-1.72, 1.10), (-1.72, 2.83), (-2.93, 2.83), (-3.13, 2.02)], [0.05, 0.05, 0.10, 0.12, 0.1], 5)
WIN = lambda: round_poly([(-3.05, 1.99), (-1.82, 1.99), (-1.82, 2.71), (-2.86, 2.71)], [0.05, 0.05, 0.07, 0.09], 5)


def cab(c):
    body, glass = [], []
    o = shell(0.0); arch = cyl((-1.4, -2.2, 0.55), (1.4, -2.2, 0.55), 0.67, "seal", 40)
    inner = shell(0.055, 1.235, 2.94, "lining"); wins = [prism(WS(), "y", -4.0, -2.75, "seal"), prism(WIN(), "x", 0.9, 1.5, "seal"), prism([(y, z) for y, z in WIN()][::-1], "x", -1.5, -0.9, "seal")]
    gaps = [ring(DOOR(), 0.008, "x", 1.128, 1.5), ring(DOOR(), 0.008, "x", -1.5, -1.128)]
    g = shell(0.016, 1.8, 2.95, "glass"); cut(g, shell(0.022, 1.7, 2.99, "glass")); keep = [S.copy(w) for w in wins]; j = K.join(keep, "w"); cut(g, j, "INTERSECT"); S.outside_only(g, (0, -2.3, 2.3)); K.shade(g, 70); glass.append(g)
    cut(o, arch); cut(o, inner); cut(o, wins); cut(o, gaps); K.shade(o, 32); body.append(o)
    # window rubbers
    body.append(ring_front(WS(), 0.026)); 
    for sg in (1, -1): r = ring(WIN(), 0.020, "x", 1.075, 1.185, "seal"); bend_side(r); body.append(r if sg > 0 else mirror(r))
    # face
    st = c.get("face", "bars")
    body.append(patch(-1.02, 1.02, 1.74, 1.945, 0.012, "paint2" if c.get("two_tone") else "paint", 0.03))
    if st == "bars":
        body.append(patch(-0.86, 0.86, 1.02, 1.70, 0.006, "black", 0.02, bottom=0.93))
        for i in range(5): z = 1.10 + i * 0.125; body.append(tube([(x, front(x, z) - 0.030, z) for x in np.linspace(-0.82 + 0.03 * (4 - i) / 2, 0.82 - 0.03 * (4 - i) / 2, 13)], 0.030, "chrome" if i == 4 else "gloss_black", 10, flat=0.45, up=(0, 0, 1)))
        body.append(ring_front(round_poly([(-0.89, 1.0), (0.89, 1.0), (0.93, 1.72), (-0.93, 1.72)], 0.05), 0.022, 0.020, "gloss_black"))
    else:
        body.append(patch(-0.92, 0.92, 1.02, 1.70, 0.006, "black", 0.02, bottom=0.88)); 
        for i in range(9): z = 1.08 + i * 0.066; body.append(tube([(x, front(x, z) - 0.018, z) for x in np.linspace(-0.80, 0.80, 11)], 0.010, "plastic_grey", 8))
        for x in np.linspace(-0.64, 0.64, 5): body.append(tube([(x, front(x, z) - 0.024, z) for z in np.linspace(1.05, 1.67, 6)], 0.012, "plastic_grey", 8, up=(1, 0, 0)))
        body.append(ring_front(round_poly([(-0.84, 0.995), (0.84, 0.995), (0.97, 1.72), (-0.97, 1.72)], 0.07), 0.034, 0.026, "chrome"))
    t = text(c["badge"], "chrome", 0.115, (0, front(0, 1.84) - 0.020, 1.845), (90, 0, 0), 0.012, FONT / "Montserrat-ExtraBold.ttf"); body.append(t)
    # sun visor, roof lamps, horns, wipers
    v = []; f = []; n = 14
    for k, (zz, out) in enumerate(((2.80, 0.03), (2.79, 0.17), (2.64, 0.21), (2.64, 0.20), (2.775, 0.155), (2.785, 0.03))):
        for i in range(n + 1): x = -1.03 + 2.06 * i / n; v.append((x, front(x, min(zz, 2.8)) - out, zz))
    for k in range(5): f += [(k * (n + 1) + i, k * (n + 1) + i + 1, (k + 1) * (n + 1) + i + 1, (k + 1) * (n + 1) + i) for i in range(n)]
    body.append(S.obj("visor", v, f, "gloss_black"))
    for x in (-0.80, -0.27, 0.27, 0.80): body.append(soft((x - 0.06, front(x, 2.92) - 0.012, 2.905), (x + 0.06, front(x, 2.92) + 0.10, 2.955), "lamp_amber", 0.02, levels=1))
    for x in (0.12, -0.12) if c.get("horns", True) else ():
        body.append(lathe([(0.0, 0.0), (0.0, 0.026), (0.42, 0.034), (0.55, 0.075), (0.555, 0.070), (0.44, 0.022), (0.02, 0.018)], "chrome", 24)); place(body[-1], (x + 0.0, -2.52, 3.075), (0, 0, -90)); body.append(cyl((x, -2.62, 2.98), (x, -2.62, 3.06), 0.012, "chrome", 8)); body.append(cyl((x, -2.85, 2.95), (x, -2.85, 3.05), 0.012, "chrome", 8))
    for x0, x1 in ((-0.80, -0.12), (-0.05, 0.62)):
        z0 = 1.965; body.append(cyl((x0, front(x0, z0) - 0.005, z0), (x0, front(x0, z0) - 0.045, z0), 0.018, "black", 10)); P = [(x0 + (x1 - x0) * t, front(x0 + (x1 - x0) * t, z0 + 0.05 + 0.03 * t) - 0.032, z0 + 0.012 + 0.055 * t) for t in np.linspace(0, 1, 7)]; body.append(tube(P[:5], 0.008, "black", 6)); body.append(tube([(p[0], p[1] + 0.012, p[2] + 0.012) for p in P], 0.007, "rubber", 6))
    # door handles, mirrors, steps
    for sg in (1, -1):
        m = (lambda q: q) if sg > 0 else mirror
        body.append(m(soft((1.178, -1.95, 1.60), (1.205, -1.78, 1.645), "black", 0.012, levels=1))); body.append(m(soft((1.17, -1.98, 1.575), (1.186, -1.75, 1.67), "seal", 0.02, levels=1)))
        body.append(m(tube(smooth_path([(1.09, -3.12, 2.76), (1.28, -3.30, 2.80), (1.36, -3.33, 2.74), (1.37, -3.33, 1.98), (1.30, -3.30, 1.90), (1.13, -3.18, 1.92)], 6), 0.014, "black", 8)))
        body.append(m(soft((1.255, -3.40, 2.17), (1.50, -3.29, 2.66), c.get("mirror", "paint"), 0.045))); body.extend(S.mirror_glass((sg * 1.3775, -3.274, 2.415), 0.212, 0.445, sg, 0.03, t=0.03))
        body.append(m(soft((1.26, -3.39, 1.95), (1.48, -3.29, 2.13), c.get("mirror", "paint"), 0.04))); body.extend(S.mirror_glass((sg * 1.37, -3.274, 2.04), 0.19, 0.145, sg, 0.03, 0.45, t=0.03))
        body.append(m(tube(smooth_path([(1.185, -3.20, 1.30), (1.215, -3.21, 1.40), (1.215, -3.21, 1.85), (1.185, -3.20, 1.93)], 5), 0.013, "black", 8)))
    return body, glass


def mirror(o): S.place(o, scale=(-1, 1, 1)); return o


def bend_side(o):
    """Lays a flat side frame on the cab's side, which leans in towards the roof."""
    for v in o.data.vertices: v.co.x += at(v.co.z, WIDE) - 1.18


def ring_front(outline, w, off=0.004, m="seal"):
    r = ring(outline, w, "y", 0.0, 0.034, m); [setattr(v.co, "y", front(v.co.x, v.co.z) - off + v.co.y) for v in r.data.vertices]; K.shade(r, 30); return r


def bumper(c):
    b, head, ind = [], [], []; m = c.get("bumper", "plastic"); rows = []
    for z, ins in ((0.40, 0.05), (0.43, 0.015), (0.50, 0.0), (0.86, 0.0), (0.925, 0.012), (0.945, 0.04)):
        p = round_poly([(-1.20 + ins, -3.50 + ins), (1.20 - ins, -3.50 + ins), (1.20 - ins, -2.93), (-1.20 + ins, -2.93)], [0.20, 0.20, 0.02, 0.02], 7); a, d = np.array(p[7]), np.array(p[8]); q = p[:8] + [a + (d - a) * t for t in np.linspace(0, 1, 9)[1:-1]] + p[8:]; rows.append([(x, y - 0.045 * (1 - (x / 1.2) ** 2) * max(0.0, 1 - (y + 3.50) / 0.2), z) for x, y in q])
    o = slices(rows, m, "bumper"); cuts = [prism(round_poly([(-0.52, 0.52), (0.52, 0.52), (0.56, 0.72), (-0.56, 0.72)], 0.03), "y", -3.7, -3.36, "seal")]
    for sg in (1, -1):
        cuts.append(prism(round_poly([(sg * 0.66, 0.55), (sg * 1.13, 0.57), (sg * 1.13, 0.83), (sg * 0.66, 0.83)], 0.05), "y", -3.8, -3.30, "gloss_black")); cuts += [box((sg * 1.02 - 0.0 if sg > 0 else -1.3, -3.23, z), (1.3 if sg > 0 else -1.02, -2.96, z + 0.17), "seal", 0) for z in (0.50, 0.73)]
    cut(o, cuts); S.apply(o, "BEVEL", width=0.006, segments=1, limit_method="ANGLE", angle_limit=0.9); K.shade(o, 34); b.append(o)
    b.append(box((-0.50, -3.42, 0.53), (0.50, -3.40, 0.71), "black", 0.003)); b += [tube([(-0.5, -3.45, z), (0, -3.49, z), (0.5, -3.45, z)], 0.012, "plastic_grey", 6) for z in (0.58, 0.64)]
    plate = box((-0.26, -3.572, 0.745), (0.26, -3.560, 0.855), "white", 0.004); b.append(plate); b.append(text(c.get("plate", "ARO-214 KN"), "red" if c.get("red_plate", True) else "green", 0.072, (0, -3.5745, 0.80), (90, 0, 0), 0.002, FONT / "Montserrat-Bold.ttf"))
    for sg in (1, -1):
        for x, r in ((0.775, 0.092), (0.955, 0.082)):
            q = lathe([(0.10, 0.012), (0.09, r * 0.45), (0.05, r * 0.8), (0.0, r), (-0.006, r), (-0.006, r + 0.006), (0.06, r * 0.9), (0.11, 0.03)], "reflector", 28, "y"); place(q, (sg * x, -3.385, 0.69)); b.append(q); head.append(cyl((sg * x, -3.40, 0.69), (sg * x, -3.355, 0.69), r * 0.42, "lamp_white", 20, 0.008))
        ind.append(soft((sg * 1.055 - 0.035, -3.40, 0.61), (sg * 1.055 + 0.035, -3.36, 0.79), "lamp_amber", 0.02, levels=1))
        b.append(cyl((sg * 0.80, -3.50, 0.475), (sg * 0.80, -3.42, 0.475), 0.042, "reflector", 20, 0.004)); b.append(box((sg * 1.09 - 0.09, -3.22, 0.500), (sg * 1.09 + 0.09, -2.97, 0.512), "floor_metal", 0.003)); b.append(box((sg * 1.09 - 0.09, -3.22, 0.730), (sg * 1.09 + 0.09, -2.97, 0.742), "floor_metal", 0.003))
    lens = []
    for sg in (1, -1): L = prism(round_poly([(sg * 0.665, 0.555), (sg * 1.125, 0.575), (sg * 1.125, 0.825), (sg * 0.665, 0.825)], 0.05), "y", -3.462, -3.456, "glass"); [setattr(v.co, "y", v.co.y + 0.22 * max(0, (abs(v.co.x) - 0.98) / 0.2) ** 2 - 0.0) for v in L.data.vertices]; lens.append(L)
    return b, head, ind, lens


def old_cloth(c):
    """The woollen cloth over the dashboard, with its gold fringe."""
    cl = []; nn = 40
    for j in range(5):
        for i in range(nn + 1): x = -0.98 + 1.16 * i / nn; y = [-3.25, -3.05, -2.86, -2.785, -2.782][j]; z = [1.938, 1.972, 1.965, 1.915, 1.845][j]; cl.append((x, y + 0.02 * math.cos(x * 1.4) + (0.006 if j else 0), z + 0.004 + (0.004 * math.sin(i * 2.1) if j == 4 else 0)))
    b = [S.obj("cloth", cl, [(j * (nn + 1) + i, j * (nn + 1) + i + 1, (j + 1) * (nn + 1) + i + 1, (j + 1) * (nn + 1) + i) for j in range(4) for i in range(nn)], c.get("cloth", "fur"), 60)] + [cyl((-0.98 + 1.16 * i / 28, -2.782 + 0.02, 1.848), (-0.98 + 1.16 * i / 28, -2.780 + 0.02, 1.812), 0.004, "gold", 5) for i in range(29)]
    return b


def old_dash(c, b, screen, x0, D, D2):
    """The dashboard of a working truck of today: round dials under a hood, a radio, vents, switches."""
    # the dashboard: one profile across the cab, bent back at both doors
    prof = round_poly([(-3.36, 1.90), (-3.02, 1.965), (-2.86, 1.955), (-2.80, 1.90), (-2.80, 1.70), (-2.86, 1.62), (-2.94, 1.38), (-3.32, 1.38)], [0.01, 0.05, 0.03, 0.03, 0.03, 0.04, 0.03, 0.01], 4); n = 26; rows = []
    for i in range(n + 1): x = -1.115 + 2.23 * i / n; k = 0.10 * max(0, (abs(x) - 0.70) / 0.41) ** 2; rows.append([(x, y + (k if y > -3.0 else 0) + 0.02 * math.cos(x * 1.4), z) for y, z in prof])
    dash_i = len(b); b.append(slices(rows, D, "dash"))
    trim = []; 
    for i in range(n + 1): x = -1.10 + 2.20 * i / n; k = 0.10 * max(0, (abs(x) - 0.70) / 0.41) ** 2; trim.append((x, -2.797 + k + 0.02 * math.cos(x * 1.4), 1.725))
    b.append(tube(trim, 0.032, c.get("trim", "wood"), 8, flat=0.18, up=(0, 1, 0)))
    b.append(soft((x0 - 0.27, -3.06, 1.88), (x0 + 0.27, -2.735, 2.075), D, 0.05, (6, 0, 0), shape=lambda p: (p[0] * (1 - 0.10 * (p[2] + 1) / 2), p[1], p[2] - 0.35 * p[0] ** 2 * (1 if p[2] > 0 else 0)))); hood = b[-1]
    cut(hood, prism(round_poly([(x0 - 0.225, 1.835), (x0 + 0.225, 1.835), (x0 + 0.205, 2.015), (x0 - 0.205, 2.015)], 0.045), "y", -2.815, -2.60, "gloss_black")); cut(b[dash_i], prism(round_poly([(x0 - 0.225, 1.835), (x0 + 0.225, 1.835), (x0 + 0.205, 2.015), (x0 - 0.205, 2.015)], 0.045), "y", -2.815, -2.60, "gloss_black")); K.shade(hood, 40); K.shade(b[dash_i], 40)
    v = [(x0 - 0.205, -2.775, 1.845), (x0 + 0.205, -2.775, 1.845), (x0 + 0.205, -2.808, 1.999), (x0 - 0.205, -2.808, 1.999)]; scr = S.obj("screen", v, [(0, 1, 2, 3)], "screen", 0); S.apply(scr, "SUBSURF", subdivision_type="SIMPLE", levels=2); screen.append(scr)
    # middle: radio, vents, switches, turned to the driver
    b.append(soft((-0.20, -2.90, 1.44), (0.20, -2.755, 1.985), D2 if c.get("bright", True) else D, 0.04))
    def face(x, z, w, h, m, d=0.006, y=-2.757, r=0.006): b.append(box((x - w / 2, y - 0.02, z - h / 2), (x + w / 2, y + d, z + h / 2), m, r))
    face(0.0, 1.905, 0.29, 0.11, "gloss_black", 0.004); face(0.0, 1.905, 0.20, 0.080, "screen", 0.006, r=0.002); [face(sx * 0.122, 1.905 + dz, 0.022, 0.018, "plastic_grey", 0.012, r=0.003) for sx in (-1, 1) for dz in (-0.03, 0, 0.03)]
    for vx in (-0.080, 0.080):
        face(vx, 1.795, 0.135, 0.075, "seal", 0.002); [b.append(box((vx - 0.060, -2.760, 1.765 + i * 0.015), (vx + 0.060, -2.742, 1.768 + i * 0.015), "plastic_grey", 0.001, rot=(18, 0, 0))) for i in range(5)]
    for i in range(6): face(-0.125 + i * 0.05, 1.695, 0.042, 0.050, "black", 0.012, r=0.005)
    face(0.0, 1.640, 0.05, 0.030, "red", 0.014, r=0.004)
    for i in range(3): b.append(cyl((-0.09 + i * 0.09, -2.76, 1.565), (-0.09 + i * 0.09, -2.725, 1.565), 0.024, "black", 20, 0.004)); b.append(cyl((-0.09 + i * 0.09, -2.730, 1.565), (-0.09 + i * 0.09, -2.718, 1.565), 0.019, "chrome", 20, 0.003))
    for vx in (1.0, 0.18 + 0.06, -0.72, -0.95):
        k = 0.10 * max(0, (abs(vx) - 0.70) / 0.41) ** 2; b.append(cyl((vx, -2.82 + k, 1.845), (vx, -2.772 + k, 1.845), 0.052, "black", 24, 0.004)); b.append(lathe([(0, 0.052), (0.008, 0.050), (0.008, 0.043), (0, 0.042)], "chrome", 28, "y")); place(b[-1], (vx, -2.776 + k, 1.845)); [b.append(box((vx - 0.040, -2.790 + k, 1.845 + d - 0.0015), (vx + 0.040, -2.765 + k, 1.845 + d + 0.0015), "plastic_grey", 0)) for d in (-0.024, -0.008, 0.008, 0.024)]
    b.append(soft((-0.98, -2.84, 1.50), (-0.36, -2.775, 1.66), D2 if c.get("bright", True) else D, 0.03, levels=1)); b.append(box((-0.72, -2.777, 1.60), (-0.62, -2.765, 1.625), "chrome", 0.004))


def interior(c):
    """Everything the driver sees. The driver sits on the left (+X)."""
    b, screen = [], []; D, D2, A, ST, SM = c.get("dash", "dash"), c.get("dash2", "dash_light"), "accent", c.get("seat", "seat"), c.get("seat_mid", "accent_cloth"); L = c.get("lining", "lining")
    b.append(box((-1.10, -3.30, 1.235), (1.10, -1.50, 1.25), "carpet", 0)); b.append(soft((-0.26, -3.05, 1.20), (0.26, -1.55, 1.47), "carpet", 0.06, levels=1))
    x0 = 0.52                                                                                       # the driver's middle
    if c.get("look50"): c.setdefault("glass", 1.22); cabin50.big_front(b, screen, c, (-1.10, 1.10), -3.34, -2.80, 1.955, x0, lambda x: 0.10 * max(0, (abs(x) - 0.70) / 0.41) ** 2, 0.55, (0.02, -2.40, 1.70, 0.44))
    else: old_dash(c, b, screen, x0, D, D2)
    # doors
    for sg in (1, -1):
        m = (lambda q: q) if sg > 0 else mirror; w = 1.118
        b.append(m(soft((w - 0.035, -3.08, 1.30), (w + 0.004, -1.76, 1.965), D, 0.03, levels=1))); b.append(m(soft((w - 0.050, -2.90, 1.60), (w - 0.02, -1.80, 1.90), A, 0.03, levels=1))); b.append(m(soft((w - 0.115, -2.72, 1.665), (w - 0.02, -2.0, 1.725), D, 0.022))); b.append(m(soft((w - 0.075, -2.95, 1.31), (w - 0.02, -1.95, 1.44), D, 0.025, levels=1)))
        b.append(m(tube(smooth_path([(w - 0.03, -2.62, 1.80), (w - 0.072, -2.58, 1.80), (w - 0.072, -2.40, 1.80), (w - 0.03, -2.36, 1.80)], 5), 0.009, "chrome", 8))); b.append(m(lathe([(0, 0.0), (0.008, 0.075), (0, 0.085), (-0.01, 0.085)], "plastic_grey", 28, closed=False))); place(b[-1], (sg * (w - 0.040), -2.86, 1.52), (0, 180 if sg > 0 else 0, 0))
        b.append(m(box((w - 0.128, -2.60, 1.722), (w - 0.06, -2.42, 1.732), "black", 0.004))); [b.append(m(box((w - 0.118, -2.585 + i * 0.045, 1.730), (w - 0.072, -2.555 + i * 0.045, 1.740), "plastic_grey", 0.003))) for i in range(3)]
        b.append(m(tube(smooth_path([(1.06, -3.10, 2.14), (1.015, -3.09, 2.20), (0.995, -3.04, 2.50), (1.03, -3.03, 2.58)], 5), 0.014, "black", 8)))
    # roof: lining, visors, shelf, a lamp
    b.append(soft((-1.0, -3.05, 2.80), (1.0, -2.72, 2.925), L, 0.04, levels=1)); 
    for x in (0.52, -0.52): b.append(soft((x - 0.29, -3.02, 2.68), (x + 0.29, -2.995, 2.85), L, 0.012, (-52, 0, 0), levels=1))
    b.append(soft((-0.09, -2.68, 2.905), (0.09, -2.50, 2.935), "white", 0.02, levels=1))
    # bunk wall with curtains, seats, belts
    b.append(box((-1.10, -1.52, 1.25), (1.10, -1.49, 2.93), L, 0)); cur = []
    for i in range(61): x = -1.05 + 2.10 * i / 60; cur.append((x, -1.565 + 0.022 * math.sin(i * 1.15)))
    vv = [(x, y, 2.78) for x, y in cur] + [(x * 1.0, y - 0.01, 1.70) for x, y in cur]; b.append(S.obj("curtain", vv, [(i, i + 1, 62 + i, 61 + i) for i in range(60)], c.get("curtain", "accent_cloth"), 60)); b.append(tube([(-1.08, -1.565, 2.795), (1.08, -1.565, 2.795)], 0.012, "chrome", 8))
    if c.get("look50"):
        for x in (0.52, -0.55): b += cabin50.seat((x, -1.98 if x > 0 else -1.88, 1.655), 0.54, 0.62, 10, ST, SM, c.get("metal", "satin"), 0.36, c.get("look", {}).get("piping"))
        for sg in (1, -1): q = [tube([(1.070, y, 1.915) for y in np.linspace(-2.66, -1.82, 8)], 0.0034, "glow", 6, up=(1, 0, 0)), tube([(1.070, y, 1.906) for y in np.linspace(-2.66, -1.82, 8)], 0.0040, c.get("metal", "satin"), 6, up=(1, 0, 0))]; b += q if sg > 0 else [mirror(o) for o in q]
    else:
      for x in (0.52, -0.55): b += S.seat((x, -1.98 if x > 0 else -1.88, 1.655), 0.54, 0.62, 10, ST, SM, c.get("seat_trim"), base=0.36)
    b += S.seat((-0.02, -1.80, 1.62), 0.34, 0.45, 8, ST, SM, head=False, base=0.22, depth=0.42)
    b.append(tube([(1.075, -1.66, 2.62), (1.078, -1.66, 1.90), (1.07, -1.68, 1.35)], 0.024, "belt", 6, flat=0.12, up=(0, 1, 0))); b.append(box((1.055, -1.70, 1.86), (1.085, -1.63, 1.93), "chrome", 0.006))
    # gear lever, pedals, hand brake
    if not c.get("look50"): b.append(soft((0.12, -2.62, 1.44), (0.24, -2.48, 1.52), "seal", 0.03)); b.append(tube(smooth_path([(0.18, -2.55, 1.48), (0.18, -2.53, 1.66), (0.20, -2.47, 1.80)], 6), 0.010, "chrome", 8)); b.append(soft((0.170, -2.505, 1.79), (0.232, -2.44, 1.865), c.get("trim", "wood"), 0.03))
    for x, w in ((0.68, 0.035), (0.54, 0.045), (0.40, 0.032)): b.append(box((x - w, -3.02, 1.34), (x + w, -3.00, 1.46), "rubber", 0.004, rot=(-32, 0, 0))); b.append(tube([(x, -3.02, 1.42), (x, -3.12, 1.60)], 0.010, "frame", 6))
    # what makes it a Nigerian driver's own cab: a woollen dash cloth, a row of pennants, beads, a small flag
    if c.get("decor", True):
        if c.get("look50"): b += cabin50.cloth(-1.0, x0 - 0.78, -3.30, -2.80, 1.955, c.get("cloth", "fur"), lambda x: 0.10 * max(0, (abs(x) - 0.70) / 0.41) ** 2)
        else: b += old_cloth(c)
        for i in range(17):
            x = -0.92 + 1.84 * i / 16; y = front(x, 2.70) + 0.085; m = ("accent_cloth", "gold", "green")[i % 3]; b.append(S.obj("pennant", [(x - 0.05, y, 2.735), (x + 0.05, y, 2.735), (x, y + 0.004, 2.635)], [(0, 1, 2)], m, 0)); b.append(S.uv_ball((x, y + 0.004, 2.628), 0.008, "gold"))
        b.append(tube([(-0.98, front(-0.98, 2.7) + 0.085, 2.738), (0, front(0, 2.7) + 0.085, 2.734), (0.98, front(0.98, 2.7) + 0.085, 2.738)], 0.004, "gold", 6))
        for i in range(10): b.append(S.uv_ball((0.0, front(0, 2.6) + 0.10, 2.60 - 0.017 * i), 0.008, "wood" if i % 3 else "gold"))
        if not c.get("look50"): b.append(cyl((-0.26, -2.98, 1.965), (-0.26, -2.98, 2.13), 0.003, "chrome", 6)); [b.append(box((-0.26 + a, -2.981, 2.055), (-0.26 + a + 0.04, -2.979, 2.13), q, 0)) for a, q in ((0.003, "green"), (0.043, "white"), (0.083, "green"))]
    if c.get("look50"): c.update(wheel_at=[x0, -2.49, 1.935], tilt=44, wheel_r=0.222, wheel_rz=0.200, wheel_p=2.3); rim, rest, col = cabin50.wheel(c, c.get("letter", c["badge"][0]))
    else: rim, rest, col = S.steering((x0, -2.49, 1.96), 44, 0.222, "dash", "plastic", c.get("wheel_inlay"), 0.0165, pad=0.072); b += col
    b.append(tube(smooth_path([(x0 + 0.05, -2.62, 1.88), (x0 + 0.16, -2.60, 1.91), (x0 + 0.21, -2.585, 1.935)], 5), 0.008, "black", 8)); b.append(tube(smooth_path([(x0 - 0.05, -2.62, 1.88), (x0 - 0.16, -2.60, 1.91), (x0 - 0.21, -2.585, 1.935)], 5), 0.008, "black", 8))
    return b, screen, rim, rest


def chassis(c, rear, end):
    b, brake, ind, rev = [], [], [], []
    for sg in (1, -1):
        b.append(box((sg * 0.42 - 0.035, -3.20, 0.76), (sg * 0.42 + 0.035, end - 0.12, 1.0), "frame", 0.012)); b += S.leaf_spring(sg * 0.56, -2.2, 0.66, 1.2); 
        for y in rear: b += S.leaf_spring(sg * 0.56, y, 0.66, 1.3)
    for y in np.arange(-1.3, end - 0.3, 0.75): b.append(box((-0.42, y, 0.82), (0.42, y + 0.07, 0.95), "frame", 0.01))
    b.append(cyl((-0.95, -2.2, 0.55), (0.95, -2.2, 0.55), 0.045, "frame", 14)); b.append(soft((-0.30, -3.0, 0.55), (0.30, -1.5, 1.05), "frame", 0.08, levels=1)); b.append(cyl((0, -1.5, 0.72), (0, rear[0], 0.60), 0.045, "frame", 14))
    for y in rear: b.append(cyl((-0.85, y, 0.55), (0.85, y, 0.55), 0.075, "frame", 16)); b.append(soft((-0.20, y - 0.20, 0.36), (0.20, y + 0.20, 0.76), "frame", 0.12))
    # tank, air bottles, battery box, spare wheel, side guards
    y0, y1 = -1.22, -0.32; t = cyl((0.86, y0, 0.70), (0.86, y1, 0.70), 0.27, "aluminium", 36, 0.03); b.append(t); [b.append(place(lathe([(-0.02, 0.272), (0.02, 0.272), (0.02, 0.279), (-0.02, 0.279)], "frame", 36, "y"), (0.86, y, 0.70))) for y in (y0 + 0.2, y1 - 0.2)]; b.append(cyl((1.02, y0 + 0.14, 0.92), (1.06, y0 + 0.14, 0.965), 0.045, "frame", 16, 0.005))
    b.append(box((-1.12, -1.20, 0.48), (-0.62, -0.70, 0.95), "plastic", 0.02)); [b.append(cyl((-0.98 + i * 0.22, -0.62, 0.80), (-0.98 + i * 0.22, 0.05, 0.80), 0.095, "frame", 20, 0.03)) for i in range(2)]
    y2 = rear[0] - 0.68
    for sg in (1, -1):
        for z in (0.52, 0.72): b.append(box((sg * 1.17 - 0.012, y1 + 0.12 if sg > 0 else 0.12, z), (sg * 1.17 + 0.012, y2, z + 0.10), "aluminium", 0.01))
        for y in (y1 + 0.3 if sg > 0 else 0.25, y2 - 0.12): b.append(box((sg * 1.14 - 0.015, y, 0.50), (sg * 1.14 + 0.015, y + 0.05, 1.05), "frame", 0.005))
        for y in rear:                                                                              # mudguards and flaps
            P = [(sg * 1.05, y + 0.66 * math.cos(a), 0.55 + 0.66 * math.sin(a)) for a in np.linspace(0.12, math.pi - 0.12, 15)] if len(rear) == 1 or True else []; vv, ff = [], []
            for p in P: r = np.array([0, p[1] - y, p[2] - 0.55]); r /= np.linalg.norm(r); vv += [(sg * 0.74, p[1], p[2]), (sg * 1.24, p[1], p[2]), (sg * 1.255, p[1] - r[1] * 0.05, p[2] - r[2] * 0.05)]
            for i in range(len(P) - 1): ff += [(3 * i, 3 * i + 1, 3 * i + 4, 3 * i + 3), (3 * i + 1, 3 * i + 2, 3 * i + 5, 3 * i + 4)]
            b.append(S.obj("guard", vv, ff, "plastic", 50))
        b.append(box((sg * 0.98 - 0.25, rear[-1] + 0.72, 0.22), (sg * 0.98 + 0.25, rear[-1] + 0.728, 0.80), "rubber", 0)); b.append(text(c.get("flap", "ARO"), "white", 0.13, (sg * 0.98, rear[-1] + 0.732, 0.42), (90, 0, 180), 0.002, FONT / "Montserrat-ExtraBold.ttf"))
        # rear lamps
        x = sg * 0.86; b.append(box((x - 0.24, end - 0.10, 0.74), (x + 0.24, end - 0.02, 0.92), "black", 0.012)); brake.append(box((x + sg * 0.02 - 0.09, end - 0.03, 0.76), (x + sg * 0.02 + 0.09, end - 0.008, 0.90), "lamp_red", 0.008)); ind.append(box((x + sg * 0.17 - 0.05, end - 0.03, 0.76), (x + sg * 0.17 + 0.05, end - 0.008, 0.90), "lamp_amber", 0.008)); rev.append(box((x - sg * 0.16 - 0.06, end - 0.03, 0.76), (x - sg * 0.16 + 0.06, end - 0.008, 0.90), "lamp_white", 0.008))
    b.append(box((-1.18, end - 0.10, 0.48), (1.18, end - 0.03, 0.60), "aluminium", 0.015)); [b.append(box((-1.18 + i * 0.236, end - 0.033, 0.485), (-1.18 + i * 0.236 + 0.118, end - 0.026, 0.595), "red", 0)) for i in range(10)]; [b.append(box((x - 0.03, end - 0.2, 0.55), (x + 0.03, end - 0.10, 0.85), "frame", 0.005)) for x in (-0.42, 0.42)]
    b.append(box((-0.26, end - 0.028, 0.62), (0.26, end - 0.018, 0.73), "white", 0.004)); b.append(text(c.get("plate", "ARO-214 KN"), "red" if c.get("red_plate", True) else "green", 0.072, (0, end - 0.016, 0.675), (90, 0, 180), 0.002, FONT / "Montserrat-Bold.ttf"))
    return b, brake, ind, rev


def box_body(c, y0, y1, top):
    """A box body: panels with rivets, alloy corners, doors with their bars, lettering."""
    b = []; w, z0 = 1.23, 1.10; P = c.get("box_colour", "white"); b.append(box((-w, y0, z0), (w, y1, top), P, 0.012)); b.append(box((-w + 0.02, y0, z0 - 0.09), (w - 0.02, y1 - 0.02, z0 + 0.002), "frame", 0.008))
    for sg in (1, -1):
        for y in (y0, y1): b.append(box((sg * w - 0.035, y - 0.035, z0 - 0.01), (sg * w + 0.012, y + 0.035, top + 0.012), "aluminium", 0.012))
        for z in (z0 + 0.04, top - 0.03): b.append(box((sg * w - 0.02, y0, z - 0.05), (sg * w + 0.012, y1, z + 0.045), "aluminium", 0.010))
        n = int((y1 - y0) / 0.60)
        for i in range(1, n): y = y0 + (y1 - y0) * i / n; b.append(box((sg * w - 0.01, y - 0.028, z0 + 0.09), (sg * w + 0.006, y + 0.028, top - 0.08), P, 0.004)); [b.append(cyl((sg * (w + 0.004), y, z), (sg * (w + 0.009), y, z), 0.006, "aluminium", 6)) for z in np.arange(z0 + 0.15, top - 0.1, 0.16)]
        for y in np.arange(y0 + 0.35, y1, 0.95): b.append(box((sg * w + 0.008, y - 0.05, z0 + 0.02), (sg * w + 0.018, y + 0.05, z0 + 0.055), "lamp_amber", 0.004))
        zz = c.get("stripe", (1.55, 1.78)); b.append(box((sg * w + 0.0055, y0 + 0.04, zz[0]), (sg * w + 0.0085, y1 - 0.04, zz[1]), "paint", 0)); b.append(box((sg * w + 0.0055, y0 + 0.04, zz[1] + 0.04), (sg * w + 0.0085, y1 - 0.04, zz[1] + 0.075), "paint2", 0))
        t = text(c.get("company", "SAVANNA HAULAGE"), "paint2", c.get("letters", 0.36), (sg * (w + 0.0095), (y0 + y1) / 2, 2.42), (90, 0, 90 if sg > 0 else -90), 0.003, FONT / "Montserrat-ExtraBold.ttf"); b.append(t); b.append(text(c.get("motto", "LAGOS  KANO  ABUJA  PORT HARCOURT"), "paint", 0.125, (sg * (w + 0.0095), (y0 + y1) / 2, 2.10), (90, 0, 90 if sg > 0 else -90), 0.003, FONT / "Montserrat-Bold.ttf"))
    b.append(box((-w, y0 - 0.02, top - 0.08), (w, y0 + 0.03, top + 0.012), "aluminium", 0.01)); b.append(box((-w, y1 - 0.03, top - 0.10), (w, y1 + 0.02, top + 0.012), "aluminium", 0.01))
    for sg in (1, -1):
        b.append(box((sg * 0.60 - 0.585, y1, z0 + 0.03), (sg * 0.60 + 0.585, y1 + 0.022, top - 0.10), P, 0.006))
        for x in (0.20, 0.78): b.append(cyl((sg * x, y1 + 0.045, z0 - 0.02), (sg * x, y1 + 0.045, top - 0.06), 0.013, "steel", 10)); [b.append(box((sg * x - 0.03, y1 + 0.018, z - 0.03), (sg * x + 0.03, y1 + 0.058, z + 0.03), "steel", 0.006)) for z in (z0 + 0.08, 1.75, 2.45, top - 0.2)]; b.append(tube([(sg * x, y1 + 0.055, 1.45), (sg * (x + 0.05), y1 + 0.06, 1.44), (sg * (x + 0.27), y1 + 0.05, 1.40)], 0.012, "steel", 8, flat=0.6))
        for z in (1.35, 1.9, 2.5, top - 0.35): b.append(box((sg * w - 0.10, y1 + 0.018, z - 0.03), (sg * w - 0.0, y1 + 0.03, z + 0.03), "steel", 0.005))
    for sg, t in zip((1, -1), c.get("rear_text", ["NO CONDITION", "IS PERMANENT"])): b.append(text(t, "paint2", 0.066, (sg * 0.49, y1 + 0.026, 2.78), (90, 0, 180), 0.003, FONT / "Montserrat-ExtraBold.ttf"))
    return b


def container(c, y0, y1, top):
    """A twenty foot sea container on a skeletal frame: the ribbed steel box of every port road."""
    b = []; w, z0 = 1.219, 1.16; P = c.get("box_colour", "paint2"); T = "white"
    def wall(n, L, depth): return [(i, k) for i in range(n) for k in ((0.0, 0.0), (0.18, 0.0), (0.38, depth), (0.80, depth))]
    n = 21; L = y1 - y0 - 0.24
    for sg in (1, -1):
        v = []; pts = [(y0 + 0.12 + L * (i + t) / n, d) for i, (t, d) in wall(n, L, 0.036)] + [(y1 - 0.12, 0.0)]
        for y, d in pts: v += [(sg * (w - 0.045 + d), y, z0 + 0.13), (sg * (w - 0.045 + d), y, (z0 + top) / 2), (sg * (w - 0.045 + d), y, top - 0.08)]
        b.append(S.obj("ribs", v, [(3 * i + j, 3 * i + 3 + j, 3 * i + 4 + j, 3 * i + 1 + j) for i in range(len(pts) - 1) for j in (0, 1)], P, 25))
        b.append(box((sg * (w - 0.025) - 0.025, y0, z0), (sg * (w - 0.025) + 0.025, y1, z0 + 0.15), P, 0.006)); b.append(box((sg * (w - 0.025) - 0.025, y0, top - 0.09), (sg * (w - 0.025) + 0.025, y1, top), P, 0.006))
        for y in (y0, y1): b.append(box((sg * (w - 0.065) - 0.065, min(y, y - math.copysign(0.13, y)), z0), (sg * (w - 0.065) + 0.065, max(y, y - math.copysign(0.13, y)), top), P, 0.008)); [b.append(box((sg * (w - 0.0795) - 0.0855, min(y, y - math.copysign(0.18, y)) - (0.004 if y < 0 else -0.004), z - 0.06), (sg * (w - 0.0795) + 0.0855, max(y, y - math.copysign(0.18, y)) + (0.004 if y > 0 else -0.004), z + 0.06), "steel", 0.012)) for z in (z0 + 0.055, top - 0.05)]
        t = text(c.get("company", "HARMATTAN LINE"), T, c.get("letters", 0.42), (sg * (w - 0.002), (y0 + y1) / 2, 2.72), (90, 0, 90 if sg > 0 else -90), 0.006, FONT / "Montserrat-ExtraBold.ttf"); b.append(t); b.append(text(c.get("code", "AROU 214907 5"), T, 0.12, (sg * (w - 0.002), (y1 - 0.85), top - 0.24), (90, 0, 90 if sg > 0 else -90), 0.004, FONT / "Montserrat-Bold.ttf"))
    b.append(box((-w + 0.05, y0 + 0.02, z0 + 0.10), (w - 0.05, y0 + 0.05, top - 0.03), P, 0)); b.append(box((-w + 0.05, y0 + 0.05, top - 0.05), (w - 0.05, y1 - 0.05, top - 0.02), P, 0)); b.append(box((-w + 0.05, y0 + 0.05, z0 + 0.02), (w - 0.05, y1 - 0.05, z0 + 0.06), "frame", 0))
    for i in range(16): x = -1.05 + 2.1 * i / 15; b.append(box((x - 0.035, y0 - 0.006, z0 + 0.16), (x + 0.035, y0 + 0.03, top - 0.10), P, 0.012))
    for sg in (1, -1):
        b.append(box((sg * 0.55 - 0.53, y1 - 0.03, z0 + 0.10), (sg * 0.55 + 0.53, y1 + 0.004, top - 0.09), P, 0.006))
        for x in (0.28, 0.80): b.append(cyl((sg * x, y1 + 0.035, z0 + 0.04), (sg * x, y1 + 0.035, top - 0.03), 0.017, "steel", 10)); [b.append(box((sg * x - 0.045, y1, z - 0.04), (sg * x + 0.045, y1 + 0.052, z + 0.04), "steel", 0.008)) for z in (z0 + 0.10, 1.7, 2.6, top - 0.09)]; b.append(tube([(sg * x, y1 + 0.05, 1.52), (sg * (x - 0.05), y1 + 0.055, 1.52), (sg * (x - 0.24), y1 + 0.045, 1.50)], 0.013, "steel", 8, flat=0.6))
    b.append(text(c.get("code", "AROU 214907 5"), T, 0.105, (-0.55, y1 + 0.008, top - 0.36), (90, 0, 180), 0.004, FONT / "Montserrat-Bold.ttf"))
    for y in (y0 + 0.4, y1 - 0.4, (y0 + y1) / 2): b.append(box((-1.18, y - 0.06, 1.0), (1.18, y + 0.06, 1.17), "frame", 0.01))
    return b


def recovery(c, y0, y1):
    """The bed of a recovery truck: a flat alloy deck low enough to drive a car onto, two grip tracks, a winch and a headboard at the front, side boards with the name, tool lockers under it, a tail that slopes
    to the road, and a bar of amber lamps over the cab. Returns the body, the lamps and the middle of the deck."""
    b, amber = [], []; z = 1.245; w = 1.20
    b.append(box((-w, y0, z - 0.10), (w, y1 - 0.55, z), "aluminium", 0.012)); v = [(-w, y1 - 0.55, z), (w, y1 - 0.55, z), (w, y1 + 0.02, z - 0.16), (-w, y1 + 0.02, z - 0.16), (-w, y1 - 0.55, z - 0.10), (w, y1 - 0.55, z - 0.10), (w, y1 + 0.02, z - 0.21), (-w, y1 + 0.02, z - 0.21)]
    b.append(S.obj("tail", v, [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "aluminium", 20))
    for sg in (1, -1):
        for i in range(34): y = y0 + 0.30 + i * (y1 - 0.75 - y0 - 0.30) / 33; b.append(box((sg * 0.70 - 0.24, y - 0.016, z - 0.002), (sg * 0.70 + 0.24, y + 0.016, z + 0.010), "steel", 0.003))      # grip tracks
        b.append(box((sg * 0.70 - 0.26, y0 + 0.2, z - 0.004), (sg * 0.70 + 0.26, y1 - 0.62, z + 0.004), "frame", 0))
        b.append(box((sg * w - 0.02, y0, z - 0.24), (sg * w + 0.022, y1 - 0.45, z + 0.045), "paint", 0.012)); b.append(box((sg * w + 0.0215, y0 + 0.02, z - 0.225), (sg * w + 0.0235, y1 - 0.47, z - 0.195), "paint2", 0))
        b.append(tube([(sg * (w + 0.004), y0 + 0.02, z + 0.052), (sg * (w + 0.004), y1 - 0.46, z + 0.052)], 0.016, "chrome", 10))
        t = text(c.get("company", "ARO ASSIST"), "paint2", 0.185, (sg * (w + 0.0235), (y0 + y1) / 2 - 0.35, z - 0.095), (90, 0, 90 if sg > 0 else -90), 0.003, FONT / "Montserrat-ExtraBold.ttf"); b.append(t)
        for y in np.arange(y0 + 0.35, y1 - 0.6, 0.92): b.append(box((sg * w + 0.018, y - 0.05, z - 0.02), (sg * w + 0.028, y + 0.05, z + 0.015), "lamp_amber", 0.004)); b.append(cyl((sg * 1.05, y + 0.4, z + 0.004), (sg * 1.05, y + 0.4, z + 0.022), 0.045, "steel", 16, 0.004))
        # locker under the deck, behind the cab on the free side and before the rear wheels
        b.append(box((sg * 1.165 - 0.30 * (sg > 0), 0.10, 0.52), (sg * 1.165 + 0.30 * (sg < 0), 1.45, 0.86), "paint2", 0.02)); b.append(box((sg * 1.170 - 0.004, 0.14, 0.555), (sg * 1.170 + 0.004, 1.41, 0.825), "aluminium", 0.012)); b.append(soft((sg * 1.178 - 0.012, 0.70, 0.68), (sg * 1.178 + 0.012, 0.86, 0.72), "black", 0.008, levels=1))
        # straps for the wheels, rolled up on the headboard
        b.append(cyl((sg * 0.86 - 0.05, y0 + 0.12, z + 0.72), (sg * 0.86 + 0.05, y0 + 0.12, z + 0.72), 0.085, "red", 20, 0.012))
    # the doors: a black band with the name of the service
    for sg in (1, -1):
        def on_side(o):
            for v in o.data.vertices: v.co.x += sg * (at(v.co.z, WIDE) - 1.18)
            return o
        band = box((sg * 1.1805 - 0.0015, -3.08, 1.22), (sg * 1.1805 + 0.0015, -1.76, 1.50), "paint2", 0); b.append(on_side(band)); b.append(on_side(text("24H ROAD HELP", "paint", 0.118, (sg * 1.183, -2.42, 1.36), (90, 0, 90 if sg > 0 else -90), 0.002, FONT / "Montserrat-ExtraBold.ttf")))
    # headboard: posts, a mesh to look through, the winch at its foot
    for x in (-1.12, 1.12): b.append(box((x - 0.045, y0 - 0.02, z), (x + 0.045, y0 + 0.07, 2.62), "paint2", 0.015))
    for zz in (z + 0.04, 1.86, 2.58): b.append(box((-1.12, y0 - 0.01, zz - 0.04), (1.12, y0 + 0.055, zz + 0.04), "paint2", 0.012))
    for x in np.linspace(-1.02, 1.02, 18): b.append(cyl((x, y0 + 0.02, z + 0.06), (x, y0 + 0.02, 1.83), 0.008, "steel", 6))
    b.append(box((-0.92, y0 + 0.056, 1.98), (0.92, y0 + 0.064, 2.44), "paint", 0.004)); b.append(text(c.get("company", "ARO ASSIST"), "paint2", 0.24, (0, y0 + 0.066, 2.21), (90, 0, 180), 0.003, FONT / "Montserrat-ExtraBold.ttf"))
    b.append(cyl((-0.26, y0 + 0.24, z + 0.14), (0.26, y0 + 0.24, z + 0.14), 0.085, "steel", 28)); [b.append(cyl((x - 0.012, y0 + 0.24, z + 0.14), (x + 0.012, y0 + 0.24, z + 0.14), 0.135, "frame", 28, 0.004)) for x in (-0.27, 0.27)]; b.append(soft((0.28, y0 + 0.12, z + 0.02), (0.52, y0 + 0.36, z + 0.26), "paint2", 0.04, levels=1)); b.append(tube([(0.0, y0 + 0.32, z + 0.10), (0.0, y0 + 0.9, z + 0.035), (0.05, y0 + 1.1, z + 0.02)], 0.009, "steel", 6)); b.append(ring(round_poly([(0.02, 0), (0.10, 0), (0.10, 0.06), (0.02, 0.06)], 0.02), 0.014, "y", y0 + 1.08, y0 + 1.10, "red"))
    # black and gold warning stripes across the tail
    for i in range(12): x0 = -1.17 + i * 0.195; b.append(S.obj("warn", [(x0, y1 + 0.022, z - 0.215), (x0 + 0.10, y1 + 0.022, z - 0.215), (x0 + 0.16, y1 + 0.022, z - 0.155), (x0 + 0.06, y1 + 0.022, z - 0.155)], [(0, 1, 2, 3)], "paint" if i % 2 else "black", 0))
    # the bar of amber lamps on the cab roof, and work lamps that shine on the deck
    b.append(soft((-0.78, -2.32, 3.005), (0.78, -2.02, 3.05), "black", 0.02, levels=1)); b.append(soft((-0.20, -2.30, 3.05), (0.20, -2.04, 3.185), "white", 0.03, levels=1))
    for sg in (1, -1): amber.append(soft((sg * 0.49 - 0.27, -2.31, 3.05), (sg * 0.49 + 0.27, -2.03, 3.20), "lamp_amber", 0.05, levels=2)); b.append(soft((sg * 0.70 - 0.09, y0 + 0.07, 2.62), (sg * 0.70 + 0.09, y0 + 0.15, 2.76), "black", 0.02, levels=1)); b.append(box((sg * 0.70 - 0.075, y0 + 0.148, 2.635), (sg * 0.70 + 0.075, y0 + 0.155, 2.745), "lamp_white", 0.004))
    return b, amber, (0.0, (y0 + y1) / 2 - 0.05, z + 0.012)


def deflector(top):
    rows = []
    for z, w, yf in ((2.90, 1.06, -2.95), (3.02, 1.05, -2.80), (3.20, 1.03, -2.45), (top - 0.03, 1.00, -2.10), (top + 0.01, 0.95, -1.95)):
        p = round_poly([(-w, yf), (w, yf), (w, -1.48), (-w, -1.48)], [0.28, 0.28, 0.03, 0.03], 7); rows.append([(x, y, z) for x, y in p])
    return slices(rows, "paint", "deflector")


def build(spec):
    K.clear(); c = spec["truck"]; c["look50"] = cabin50.wanted(spec); rear = c.get("rear", [2.0]); end = c.get("end", 3.25); top = c.get("top", 3.38)
    b, glass = cab(c); bb, head, ind, lens = bumper(c); b += bb; glass += lens; bi, screen, rim, rest = interior(c); b += bi; spec["tablet"] = c.get("tablet", spec.get("tablet")); bc, brake, ind2, rev = chassis(c, rear, end); b += bc; ind_rear = ind2 + ind                                                  # front and rear blink together
    kind = c.get("body", "box")
    if kind == "recovery": bd, amber, deck = recovery(c, -1.24, end); b += bd; ind_rear += amber; spec.setdefault("extra_points", []).append(["deck", list(K.to_game(deck)), [0, 0]])
    else: b += box_body(c, -1.28, end, top) if kind == "box" else container(c, -1.24, end + 0.02, top); b.append(deflector(top))
    parts = {("body", "body"): S.painted(b), ("glass", "glass"): S.painted(glass), ("head", "head"): S.painted(head), ("brake", "brake"): S.painted(brake), ("reverse", "reverse"): S.painted(rev), ("indicators", "indicators"): S.painted(ind_rear), ("screen", "screen"): S.painted(screen)}
    if c.get("selector"): parts[("selector", "selector")] = S.painted(c["selector"]["parts"]); spec["selector"] = c["selector"]["at"]
    rim.name = "rim"; parts[("steering", "steering")] = S.painted([rim] + rest); R, W = c.get("radius", 0.55), c.get("tyre", 0.29)
    for w in spec["wheels"]:
        y, sg = w["at"]; fr = w["steer"]; o = S.truck_wheel(R, W, 1, dual=not fr and w.get("dual", True), front=fr, face=c.get("rims", "rim_white"))
        for q in o: place(q, scale=(-1, 1, 1)) if sg < 0 else None; place(q, (sg * w.get("x", 1.08), y, R))
        parts[("wheel", w["node"])] = S.painted(o)
    return parts
