"""The driver's place of the year 2050, for the cars car.py builds (a spec asks for it with "cabin_look": "2050"). Our own design, used by several cars in their own materials:
one floating sheet of glass carries the instruments and the map tablet; a low, squared wheel leaves the instruments in clear view above its rim; a dark wing over a light body, no vents and hardly a button; one thin line
of light runs from door to door; and a brass pattern on the passenger's side, after the cloths of home. "look" in the spec
gives each car its own: "pattern" (PATTERNS below), "pod" (a short glass and a tablet that stands free), "grab" (a handle for rough roads), "piping" (the seam of the seats), "knob". Blender axes: x left, y backwards, z up."""
from __future__ import annotations
import math
import numpy as np
from mathutils import Matrix, Vector
from . import core as K, shapes as S
from .shapes import box, soft, cyl, tube, lathe, prism, round_poly, smooth_path, cut, place, text


def copy_m(o):
    c = S.copy(o, True); return [o, c]


def squircle(rx, rz, n=64, p=3.0, top=1.0):
    out = []
    for i in range(n):
        a = 2 * math.pi * i / n; c, s = math.cos(a), math.sin(a); r = (abs(c) ** p + abs(s) ** p) ** (-1 / p); out.append((rx * r * c, 0.0, rz * r * s * (top if s > 0 else 1.0)))
    return out


def wheel(c, letter="O"):
    """The steering wheel: wider than high, two blades, a slim glass boss. Returns (rim, what turns with it, column)."""
    rx, rz = c.get("wheel_r", 0.182), c.get("wheel_rz", 0.142); m, T = c.get("wheel_m", "dash"), c.get("metal", "satin"); path = squircle(rx, rz, p=c.get("wheel_p", 3.0), top=c.get("wheel_top", 1.0)); rim = tube(path, 0.0168, m, 14, True, "rim", up=(0, 1, 0)); rest = []; n = len(path)
    for k0 in (n // 4, 3 * n // 4): rest.append(tube([path[(k0 + j) % n] for j in range(-8, 9)], 0.0174, c.get("wheel_inlay") or "gloss_black", 14, name="inlay", up=(0, 1, 0)))
    for k0 in (n // 4, 3 * n // 4):
        for j in (-8, 8): i = (k0 + j) % n; rest.append(tube([tuple(np.array(path[i]) * (1 - e) + np.array(path[(i + 1) % n]) * e) for e in (-0.18, 0.18)], 0.0180, T, 14, name="band", up=(0, 1, 0)))
    rest.append(soft((-0.094, -0.030, -0.036), (0.094, 0.010, 0.036), m, 0.03, name="boss")); rest.append(prism(round_poly([(-0.074, -0.022), (0.074, -0.022), (0.074, 0.022), (-0.074, 0.022)], 0.020, 6), "y", 0.004, 0.0115, "gloss_black"))
    rest.append(tube([(x, 0.0110, -0.026) for x in np.linspace(-0.060, 0.060, 8)], 0.0016, "glow", 6)); rest.append(text(letter, T, 0.026, (0, 0.0118, -0.009), (90, 0, 180), 0.0012))
    for sg in (1, -1):
        rest.append(S.slices([[(sg * x, y + bulge, z) for y, z in ((-0.020, -h), (-0.006, -h * 1.05), (0.001, 0), (-0.006, h * 1.05), (-0.020, h))] for x, h, bulge in ((0.080, 0.024, 0.0), (0.115, 0.018, -0.004), (0.150, 0.015, -0.004), (rx - 0.004, 0.017, 0.002))], T, "blade"))
        for i in range(3): rest.append(cyl((sg * (0.106 + i * 0.016), -0.006, 0.0), (sg * (0.106 + i * 0.016), 0.0005, 0.0), 0.0052, "gloss_black", 14, 0.0008))
    column = [cyl((0, -0.03, 0), (0, -0.30, 0), 0.034, "black", 20, 0.006), soft((-0.052, -0.22, -0.045), (0.052, -0.035, 0.030), "black", 0.03)]
    for sg in (1, -1): rest_stalk = tube(smooth_path([(sg * 0.04, -0.060, 0.0), (sg * 0.10, -0.050, 0.008), (sg * 0.150, -0.042, 0.012)], 4), 0.0055, "black", 8, flat=0.7); column.append(rest_stalk)
    M = Matrix.Translation(Vector(c["wheel_at"])) @ Matrix.Rotation(math.radians(c.get("tilt", 24)), 4, "X")
    for o in [rim] + rest + column: o.data.transform(M)
    return rim, rest, column


def _run(P, q, m, r, closed=False): return tube([P(x, z) for x, z in q], r, m, 5, closed, up=(0, 1, 0))


def pattern(kind, x0, x1, y_at, z, h, m, r=0.0011):
    """One band of ornament between two lines, on a surface y_at(x): woven diamonds, the zigzag of strip cloth, the rings of adire, the crossed waves of the north, arrows, or plain speed lines."""
    if kind == "diamonds": return woven(x0, x1, y_at, z, h, m, r)
    P = lambda x, q: (x, y_at(x) + 0.0008, z + q); out = [_run(P, [(x, q) for x in np.linspace(x0, x1, 14)], m, r) for q in (-h / 2, h / 2)]; L = x1 - x0; g = h * 0.40
    if kind == "zigzag":
        n = max(3, round(L / (h * 0.8))); w = L / n
        for d in (-h * 0.13, h * 0.13): out.append(_run(P, [(x0 + i * w / 2, (g - h * 0.14) * (1 if i % 2 else -1) + d) for i in range(2 * n + 1)], m, r))
    elif kind == "rings":
        n = max(2, round(L / (h * 1.12))); w = L / n
        for i in range(n):
            c = x0 + (i + 0.5) * w
            for k in (1.0, 0.62, 0.26): out.append(_run(P, [(c + g * k * math.cos(a), g * k * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 18, endpoint=False)], m, r, True))
    elif kind == "waves":
        n = max(2, round(L / (h * 1.9)))
        for sg in (1, -1): out.append(_run(P, [(x, sg * g * 0.92 * math.sin((x - x0) / L * n * 2 * math.pi)) for x in np.linspace(x0, x1, n * 12 + 1)], m, r))
        for i in range(2 * n): c = x0 + (i + 0.5) * L / (2 * n); e = h * 0.13; out.append(_run(P, [(c - e, 0), (c, e), (c + e, 0), (c, -e)], m, r, True))
    elif kind == "arrows":
        n = max(3, round(L / (h * 0.62))); w = L / n; out += [_run(P, [(x0 + (i + 0.25) * w, g), (x0 + (i + 0.8) * w, 0), (x0 + (i + 0.25) * w, -g)], m, r) for i in range(n)]
    elif kind == "speed": out = [_run(P, [(x, q) for x in np.linspace(x0 + e * L, x1, 10)], m, r * 1.25) for q, e in ((-0.36 * h, 0.0), (-0.12 * h, 0.22), (0.12 * h, 0.44), (0.36 * h, 0.66))]
    else: raise ValueError(f"no pattern called {kind}")
    return out


PATTERNS = ("diamonds", "zigzag", "rings", "waves", "arrows", "speed")


def woven(x0, x1, y_at, z, h, m, r=0.0011):
    """A band of the brass pattern: a row of diamonds with a smaller one inside, between two lines, on a surface y_at(x)."""
    out = []; n = max(2, round((x1 - x0) / (h * 1.55))); w = (x1 - x0) / n; P = lambda x, q: (x, y_at(x) + 0.0008, z + q)
    for i in range(n):
        c = x0 + (i + 0.5) * w
        for k in (0.80, 0.40): a, b = w / 2 * k, h / 2 * k; out.append(tube([P(c - a, 0), P(c, b), P(c + a, 0), P(c, -b)], r, m, 5, True, up=(0, 1, 0)))
    for q in (-h / 2, h / 2): out.append(tube([P(x, q) for x in np.linspace(x0, x1, 14)], r, m, 5, up=(0, 1, 0)))
    return out


def wanted(spec):
    """Whether this vehicle asks for the look; sets its colour of light."""
    if spec.get("cabin_look") != "2050": return False
    S.SURF["glow"] = S.s(spec.get("glow", (0.25, 0.78, 0.95)), 1.0, 0.0); return True


def cloth(x0, x1, y0, dy, dz, m, bow=lambda x: 0.0, fringe="gold"):
    """The cloth every long-road driver lays on the dashboard: it covers the wing beside the glass and ends in a fringe before the line of light."""
    n = 40; J = ((y0 + 0.04, dz + 0.002), (dy - 0.32, dz + 0.016), (dy - 0.12, dz + 0.009), (dy - 0.058, dz + 0.004)); X = np.linspace(x0, x1, n + 1); cl = [(x, y + (bow(x) if j else 0), z + 0.0016 * math.sin(i * 1.9 + j)) for j, (y, z) in enumerate(J) for i, x in enumerate(X)]
    return [S.obj("cloth", cl, [(j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i + 1, (j + 1) * (n + 1) + i) for j in range(3) for i in range(n)], m, 60)] + [cyl((x, dy - 0.058 + bow(x), dz + 0.006), (x, dy - 0.030 + bow(x), dz - 0.003), 0.0036, fringe, 5) for x in np.linspace(x0 + 0.01, x1 - 0.01, 30)]


def _stuff(c):
    return (c.get(k, d) for k, d in (("dash", "suede"), ("dash2", "ivory"), ("trim", "wood"), ("metal", "satin"), ("seat", "ivory"), ("seat_mid", "ivory")))


def _finer(outline, step):
    out = []
    for a, b in zip(outline, outline[1:] + outline[:1]): n = max(1, math.ceil(math.dist(a, b) / step)); out += [tuple(p + (q - p) * i / n for p, q in zip(a, b)) for i in range(n)]
    return out


def sweep(b, screen, c, span, y0, dy, dz, dx, bow=lambda x: 0.0, drop=0.42):
    """All that lies before the driver, from door to door (`span` in x): the dark wing with the line of light on its nose (`dy`, `dz`), the light body under it, the band with the pattern, the sheet of glass with instruments
    and tablet. `dx` the middle of the driver, `y0` the windscreen, `drop` how far down the body reaches, `bow(x)` how it comes round at the doors. Leaves the tablet's place in c["tablet"]."""
    L = c.get("look", {}); pod = L.get("pod", False); UP, LOW, T, MT, ST, SM = _stuff(c); xl, xr = span; X = np.linspace(xl, xr, 35)
    wing = round_poly([(y0 - 0.02, dz - 0.06), (y0 - 0.02, dz - 0.015), (dy - 0.30, dz + 0.010), (dy - 0.045, dz - 0.004), (dy - 0.020, dz - 0.030), (dy - 0.040, dz - 0.062), (dy - 0.16, dz - 0.080)], [0.01, 0.01, 0.10, 0.02, 0.016, 0.02, 0.03], 5)
    low = round_poly([(y0 - 0.02, dz - 0.07), (dy - 0.13, dz - 0.072), (dy - 0.066, dz - 0.120), (dy - 0.062, dz - 0.215), (dy - 0.125, dz - drop + 0.09), (dy - 0.24, dz - drop), (y0 - 0.02, dz - drop)], [0.01, 0.03, 0.05, 0.08, 0.08, 0.04, 0.01], 5)
    XF = np.unique(np.round(np.concatenate([X, np.linspace(dx - 0.22, dx + 0.22, 23)]), 3)); low = _finer(low, 0.028)
    b.append(S.slices([[(x, y + (bow(x) if y > y0 + 0.1 else 0), z) for y, z in wing] for x in X], UP, "wing")); b.append(S.slices([[(x, y + (bow(x) if y > y0 + 0.1 else 0), z) for y, z in low] for x in XF], LOW, "low"))
    nose = lambda x: dy - 0.0195 + bow(x); b.append(tube([(x, nose(x) - 0.0010, dz - 0.030) for x in X[1:-1]], 0.0032, "glow", 6, up=(0, 1, 0))); b.append(tube([(x, nose(x) - 0.0035, dz - 0.0385) for x in X[1:-1]], 0.0040, MT, 6, up=(0, 1, 0)))
    # the band of wood with the brass pattern, on the passenger's side
    face = lambda x: dy - 0.0585 + bow(x); bx = np.linspace(xl + 0.02, dx - 0.59, 20); b.append(S.slices([[(x, face(x) + q, dz + z) for q, z in ((-0.02, -0.200), (0.004, -0.196), (0.0065, -0.165), (0.004, -0.134), (-0.02, -0.130))] for x in bx], T, "band")); b += pattern(L.get("pattern", "diamonds"), xl + 0.05, dx - 0.615, lambda x: face(x) + 0.0058, dz - 0.165, 0.042, c.get("inlay", "gold"))
    ga, gb = dx - 0.69, max(xl + 0.16, dx - 0.93)
    if L.get("grab"): b.append(tube(smooth_path([(ga, face(ga) - 0.01, dz - 0.085), (ga - 0.02, face(ga - 0.02) + 0.045, dz - 0.085), (gb + 0.02, face(gb + 0.02) + 0.045, dz - 0.085), (gb, face(gb) - 0.01, dz - 0.085)], 6), 0.0125, UP, 12)); b += [cyl((x, face(x) + 0.045, dz - 0.085), (x + 0.012, face(x) + 0.045, dz - 0.085), 0.0145, MT, 16, 0.001) for x in (ga - 0.05, gb + 0.038)]
    # one sheet of glass: the instruments in front of the driver, the map beside them, bent round the driver's eyes
    g = c.get("glass", 1.0)                                                                              # a lorry's or a bus's driver sits further back: a larger sheet reads the same
    lean, zb, zt = math.radians(c.get("lean", 11)), dz - 0.004, dz - 0.004 + 0.198 * g; ys = dy - 0.105; gy = lambda x: ys + 0.46 * max(0.0, dx - 0.205 * g - x) ** 2; xa, xb = (dx - 0.222 if pod else dx - 0.615 * g), dx + 0.222 * g; rows = []
    for x in np.linspace(xa, xb, 20 if pod else 30):
        e = min(1.0, min(x - xa, xb - x) / 0.018); q = 0.016 * (1 - math.sqrt(max(0.0, 1 - (1 - e) ** 2))); z0, z1 = zb + q, zt - q; rows.append([(x, gy(x) - (z - zb) * math.tan(lean) + d, z) for d, z in ((0, z0), (0, z1), (-0.009, z1), (-0.009, z0))])
    b.append(S.slices(rows, "glass_black", "glass_bridge")); edge = [(r[1][0], r[1][1] - 0.004, r[1][2]) for r in rows] + [(r[0][0], r[0][1] - 0.004, r[0][2]) for r in rows[::-1]]; b.append(tube(edge, 0.0021, MT, 6, True, up=(0, 1, 0)))
    b.append(tube([(r[0][0], r[0][1] - 0.004, zb - 0.006) for r in rows[2:-2]], 0.0022, "glow", 6, up=(0, 1, 0)))
    for x in (dx,) if pod else (dx, dx - 0.45 * g): b.append(soft((x - 0.05, gy(x) - 0.055, dz - 0.03), (x + 0.05, gy(x) - 0.018, dz + 0.06), "black", 0.015))
    w, h, zc = 0.420 * g, 0.1575 * g, (zb + zt) / 2; q = [(sx * w / 2, 0.0, sz * h / 2) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; scr = S.obj("screen", q, [(0, 1, 2, 3)], "screen", 0); place(scr, (dx, gy(dx) - (zc - zb) * math.tan(lean) + 0.0045, zc), (math.degrees(lean), 0, 0)); screen.append(scr)
    tx = dx - 0.458 * g; c["tablet"] = dict(at=(tx, gy(tx) - (zc - zb) * math.tan(lean) + 0.0150, zc), w=0.296 * g, tilt=math.degrees(lean), yaw=math.degrees(math.atan(0.92 * (dx - 0.205 * g - tx))), edge="black", frame="glass_black")
    if pod: c["tablet"] = dict(at=(dx - 0.372, dy - 0.060, dz + 0.072), w=0.275, tilt=16, yaw=14, edge=MT, frame="glass_black", stand=(dx - 0.372, dy - 0.135, dz - 0.02))


def IN(c, b, screen, skin, H):
    L = c.get("look", {}); W, fl, belt = c["width"], c["floor"], c["belt"]; y0, y1 = c["inside"]; dx = c["wheel_at"][0]; x1 = c.get("in_x", W - 0.09); dy, dz = c["dash_at"]
    UP, LOW, T, MT, ST, SM = _stuff(c)
    bow = lambda x: 0.10 * max(0.0, (abs(x) - 0.38) / 0.42) ** 2                                       # the wing comes round to the doors
    b.append(box((-x1, y0, fl), (x1, y1, fl + 0.012), "carpet", 0)); b.append(soft((-0.12, y0 + 0.3, fl), (0.12, y1 - 0.5, fl + 0.17), "carpet", 0.04))
    sweep(b, screen, c, (-x1, x1), y0, dy, dz, dx, bow)
    # the bridge between the seats: it floats over the tunnel, one sheet of glass on top, one turning crystal, nothing else
    cy0, cy1, top = dy - 0.05, dy + 0.98, min(fl + c.get("console", 0.33), dz - 0.250); up = min(0.10, max(0.0, dz - 0.225 - top)); K0 = lambda t: 0.100 - 0.012 * math.sin(t * math.pi)
    con = [[(sg_x * K0(t), y, z) for sg_x, z in ((-1, top - 0.050), (-1.06, top - 0.022), (-1, top), (1, top), (1.06, top - 0.022), (1, top - 0.050))] for t, y in [(t, cy0 + t * (cy1 - 0.44 - cy0)) for t in np.linspace(0, 1, 16)]]
    con = [[(x, y, z + up * max(0, 1 - t / 0.30) ** 2) for x, y, z in r] for t, r in zip(np.linspace(0, 1, 16), con)]; b.append(S.slices(con, LOW, "bridge")); lift = lambda y: up * max(0, 1 - ((y - cy0) / (cy1 - 0.44 - cy0)) / 0.30) ** 2
    b.append(S.slices([[(x, y, top + lift(y) + z) for x, z in ((-0.078, -0.004), (-0.078, 0.003), (0.078, 0.003), (0.078, -0.004))] for y in np.linspace(cy0 + 0.06, cy1 - 0.47, 14)], "glass_black", "bridge_glass")); ym = cy0 + 0.30
    for sg in (1, -1): b.append(tube([(sg * K0((y - cy0) / (cy1 - 0.44 - cy0)) * 1.055, y, top + lift(y) - 0.022) for y in np.linspace(cy0 + 0.08, cy1 - 0.46, 14)], 0.0022, "glow", 6))
    tray(b, c, 0.0, dy, dy + 0.100, dz - 0.135, 0.66)                                                  # the selector stands high, just under the glass, where hand and eye find it
    for x in (-0.040, 0.040): b.append(place(lathe([(0.0036, 0.036), (0.0050, 0.0345), (0.0036, 0.033)], MT, 30, "z", closed=False), (x, ym + 0.165, top)))
    b.append(soft((-0.098, cy1 - 0.45, top - 0.09), (0.098, cy1, top + 0.055), ST, 0.035)); b.append(tube([(0, y, top + 0.0555) for y in np.linspace(cy1 - 0.40, cy1 - 0.05, 6)], 0.0012, MT, 5))
    # the doors carry the same lines on: dark wing above, light body, wood, the line of light, a grille of rings
    for sg in (1, -1):
        for (a, e), front in zip(c["cards"], (True, False)):
            D = [soft((x1 - 0.040, a, fl + 0.05), (x1 + 0.006, e, belt - 0.09), LOW, 0.03), soft((x1 - 0.052, a, belt - 0.105), (x1 + 0.006, e, belt - 0.004), UP, 0.025), soft((x1 - 0.118, a + 0.20, belt - 0.300), (x1 - 0.028, e - 0.05, belt - 0.235), UP, 0.028)]
            s0 = dy + 0.02 if front else a + 0.03; ys_ = np.linspace(max(a + 0.02, s0), e - 0.03, 10); D += [tube([(x1 - 0.047, y, belt - 0.112) for y in ys_], 0.0030, "glow", 6, up=(1, 0, 0)), tube([(x1 - 0.047, y, belt - 0.120) for y in ys_], 0.0036, MT, 6, up=(1, 0, 0))]
            D.append(S.slices([[(x1 - 0.034 - q, y, belt - z) for q, z in ((0, 0.206), (0.009, 0.202), (0.011, 0.180), (0.009, 0.158), (0, 0.154))] for y in np.linspace(a + 0.10, e - 0.08, 8)], T, "doorband"))
            D.append(tube(smooth_path([(x1 - 0.045, a + 0.16, belt - 0.180), (x1 - 0.066, a + 0.18, belt - 0.180), (x1 - 0.066, a + 0.29, belt - 0.180), (x1 - 0.045, a + 0.31, belt - 0.180)], 5), 0.0050, MT, 8, flat=0.6, up=(1, 0, 0)))
            for r in (0.020, 0.034, 0.048, 0.062): D.append(place(lathe([(0, r), (0.003, r + 0.002), (0, r + 0.004)], MT if r > 0.06 else "black", 28, closed=False), (x1 - 0.042, a + 0.17, fl + 0.18), (0, 180, 0)))
            for o in D: b.append(o if sg > 0 else S.place(o, scale=(-1, 1, 1)))
    s = c["seats"]
    for x in (dx, -dx): b += seat((x, s["front"][0], s["front"][1]), s.get("w", 0.52), s.get("back", 0.62), s.get("recline", 19), ST, SM, MT, s["front"][1] - fl - 0.02, L.get("piping"))
    ry, rz = s["rear"]; hw = x1 - 0.06; b.append(soft((-hw, ry - 0.50, rz - 0.15), (hw, ry + 0.02, rz), ST, 0.05, (3, 0, 0))); q = [soft((-hw, -0.07, 0), (hw, 0.07, s.get("rback", 0.56)), ST, 0.05)] + [soft((x - 0.21, -0.088, 0.05), (x + 0.21, 0.0, 0.48), SM, 0.03) for x in (-hw * 0.53, hw * 0.53)] + [soft((x - 0.13, -0.05, s.get("rback", 0.56) - 0.02), (x + 0.13, 0.05, s.get("rback", 0.56) + 0.12), ST, 0.04) for x in (-hw * 0.53, hw * 0.53)]
    for p in q: place(p, rot=(-s.get("rrecline", 24), 0, 0)); place(p, (0, ry, rz - 0.03)); b.append(p)
    if c["style"] in ("saloon", "coupe"): b.append(box((-x1, ry + 0.10, belt - 0.05), (x1, y1 + 0.02, belt - 0.02), "lining", 0.005))
    my, mz = c["glass_mirror"]; b += S.mirror_glass((0, my, mz), 0.236, 0.050, 0, 0.023, 1.6); b.append(tube([(0, my - 0.008, mz + 0.015), (0, my - 0.05, mz + 0.075)], 0.007, "black", 6))
    if c.get("charm") in ("beads", "tree", "flag"): from .car import hang; n0 = len(b); hang(c["charm"], c, my, mz + 0.008, b); [place(o, (-0.092, 0, 0)) for o in b[n0:]]      # on the passenger's end of the mirror, clear of the tablet
    for x, w in ((dx + 0.04, 0.034), (dx - 0.12, 0.026)): b.append(box((x - w, y0 + 0.16, fl + 0.10), (x + w, y0 + 0.175, fl + 0.18), "steel", 0.003, rot=(-35, 0, 0)))


def knob(c, b, at):
    """The gear selector: a turning crystal on a ring of light. It is a part of its own (c["selector"]), so that the game can turn it under the driver's hand; the ring stays."""
    L = c.get("look", {}); MT = c.get("metal", "satin"); b += [place(lathe(p, m, k, "z", closed=False), at) for p, m, k in (([(0.0, 0.0), (0.0, 0.034), (0.006, 0.034), (0.008, 0.030)], MT, 32), ([(0.0286, 0.0), (0.0286, 0.007)], "glow", 16))]
    turning = [lathe([(0.006, 0.0285), (0.022, 0.0265), (0.027, 0.021), (0.028, 0.0)], L.get("knob", "crystal"), 12, "z", closed=False), box((-0.0022, -0.0245, 0.0272), (0.0022, -0.004, 0.0292), "glow", 0.0005)]      # a line of light on top shows where it points
    c["selector"] = dict(at=at, parts=[place(o, at) for o in turning])


def tray(b, c, x, dy, ye, z, at):
    """A slim tongue of light body and black glass that floats out from under the dash, with the gear selector on it: `ye` its end, `z` its height, `at` where along it the selector stands (0 to 1)."""
    LOW = _stuff_low(c); ya = dy - 0.10; Y = np.linspace(ya, ye, 12); dip = lambda y: -0.035 * max(0.0, ((y - ya) / (ye - ya) - 0.75) / 0.25) ** 2
    end = lambda y: 1.0 - 0.30 * max(0.0, ((y - ya) / (ye - ya) - 0.80) / 0.20) ** 2
    b.append(S.slices([[(x + sg * k * end(y), y, z + q + dip(y)) for sg, k, q in ((-1, 0.075, -0.052), (-1, 0.094, -0.020), (-1, 0.088, 0.0), (1, 0.088, 0.0), (1, 0.094, -0.020), (1, 0.075, -0.052))] for y in Y], LOW, "tray"))
    b.append(S.slices([[(x + q * end(y), y, z + dip(y) + h) for q, h in ((-0.068, -0.004), (-0.068, 0.003), (0.068, 0.003), (0.068, -0.004))] for y in np.linspace(ya + 0.05, ye - 0.012, 14)], "glass_black", "tray_glass")); b += [tube([(x + sg * 0.0945 * end(y), y, z + dip(y) - 0.020) for y in np.linspace(ya + 0.05, ye - 0.004, 14)], 0.0022, "glow", 6) for sg in (1, -1)]
    ym = ya + at * (ye - ya); knob(c, b, (x, ym, z + dip(ym) + 0.002))


def _stuff_low(c): return c.get("dash2", "ivory")


def big_front(b, screen, c, span, y0, dy, dz, dx, bow, drop, at):
    """The same place in a truck, a van or a bus, with the tray between the seats: `at` = (x, y of its end, height, where the selector stands)."""
    sweep(b, screen, c, span, y0, dy, dz, dx, bow, drop); tray(b, c, at[0], dy, at[1], at[2], at[3])


def seat(centre, w, back, recline, m, mid, metal, base, piping=None):
    """A shell with the cushions let in, the head rest grown out of the back, fine channels across it."""
    c = np.array(centre, float); h = w / 2; out = []
    def cushion(p): x, y, z = p; e = max(0, abs(x) - 0.6) / 0.4; return (x, y, z + (0.40 * e * e if z > 0 else 0))
    out.append(soft((c[0] - h, c[1] - 0.51, c[2] - 0.13), (c[0] + h, c[1] + 0.03, c[2]), m, 0.05, (4, 0, 0), shape=cushion))
    for i in range(5): y = c[1] - 0.455 + i * 0.085; out.append(soft((c[0] - h * 0.58, y - 0.043, c[2] - 0.045), (c[0] + h * 0.58, y + 0.041, c[2] + 0.013), mid, 0.02, (4, 0, 0)))
    def rest(p):
        x, y, z = p; e = max(0, abs(x) - 0.6) / 0.4; t = (1 + z) / 2; nar = 1 - 0.10 * t - 0.36 * max(0.0, (t - 0.72) / 0.28) ** 1.4; return (x * nar, y + min(y, 0.0) * (0.65 * e * e * (1 - 0.7 * t) + 0.16 * math.sin(min(t, 0.8) * math.pi)), z)
    bk = [soft((-h, -0.055, 0.0), (h, 0.070, back + 0.20), m, 0.05, shape=rest, levels=2)]
    for i in range(6): z = 0.075 + i * 0.082; bk.append(soft((-h * 0.55, -0.079, z - 0.040), (h * 0.55, -0.02, z + 0.040), mid, 0.02))
    bk.append(soft((-0.100, -0.068, back + 0.02), (0.100, -0.01, back + 0.165), mid, 0.03)); bk.append(tube([(-0.05, -0.0665, back - 0.055), (0.05, -0.0665, back - 0.055)], 0.0022, metal, 6))
    if piping: bk += [tube([(sg * h * 0.585, -0.083, z) for z in np.linspace(0.045, 0.525, 6)], 0.0036, piping, 6, up=(0, 1, 0)) for sg in (1, -1)]; out += [tube([(c[0] + sg * h * 0.61, y, c[2] + 0.010) for y in np.linspace(c[1] - 0.48, c[1] - 0.08, 6)], 0.0036, piping, 6) for sg in (1, -1)]
    for o in bk: place(o, (0, 0, 0), (-recline, 0, 0)); place(o, (c[0], c[1] + 0.02, c[2] - 0.02))
    return out + bk + [box((c[0] - h * 0.8, c[1] - 0.43, c[2] - base), (c[0] + h * 0.8, c[1] - 0.05, c[2] - 0.12), "black", 0.02)]
