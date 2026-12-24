"""The driver's place of the year 2050, for the cars car.py builds (a spec asks for it with "cabin_look": "2050"). Our own design, used by several cars in their own materials:
one floating sheet of glass carries the instruments and the map tablet; a low, squared wheel leaves the instruments in clear view above its rim; a dark wing over a light body, no vents and hardly a button; one thin line
of light runs from door to door; and a woven brass pattern on the passenger's side, after the cloths of home. Blender axes: x left, y backwards, z up."""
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
    rx, rz = c.get("wheel_r", 0.182), c.get("wheel_rz", 0.142); m, T = c.get("wheel_m", "dash"), c.get("metal", "satin"); path = squircle(rx, rz); rim = tube(path, 0.0168, m, 14, True, "rim", up=(0, 1, 0)); rest = []; n = len(path)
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


def woven(x0, x1, y_at, z, h, m, r=0.0011):
    """A band of the brass pattern: a row of diamonds with a smaller one inside, between two lines, on a surface y_at(x)."""
    out = []; n = max(2, round((x1 - x0) / (h * 1.55))); w = (x1 - x0) / n; P = lambda x, q: (x, y_at(x) + 0.0008, z + q)
    for i in range(n):
        c = x0 + (i + 0.5) * w
        for k in (0.80, 0.40): a, b = w / 2 * k, h / 2 * k; out.append(tube([P(c - a, 0), P(c, b), P(c + a, 0), P(c, -b)], r, m, 5, True, up=(0, 1, 0)))
    for q in (-h / 2, h / 2): out.append(tube([P(x, q) for x in np.linspace(x0, x1, 14)], r, m, 5, up=(0, 1, 0)))
    return out


def IN(c, b, screen, skin, H):
    W, fl, belt = c["width"], c["floor"], c["belt"]; y0, y1 = c["inside"]; dx = c["wheel_at"][0]; x1 = c.get("in_x", W - 0.09); dy, dz = c["dash_at"]
    UP, LOW, T, MT, ST, SM = c.get("dash", "suede"), c.get("dash2", "ivory"), c.get("trim", "wood"), c.get("metal", "satin"), c.get("seat", "ivory"), c.get("seat_mid", "ivory")
    bow = lambda x: 0.10 * max(0.0, (abs(x) - 0.38) / 0.42) ** 2                                       # the wing comes round to the doors
    b.append(box((-x1, y0, fl), (x1, y1, fl + 0.012), "carpet", 0)); b.append(soft((-0.12, y0 + 0.3, fl), (0.12, y1 - 0.5, fl + 0.17), "carpet", 0.04)); n = 34; X = np.linspace(-x1, x1, n + 1)
    wing = round_poly([(y0 - 0.02, dz - 0.06), (y0 - 0.02, dz - 0.015), (dy - 0.30, dz + 0.010), (dy - 0.045, dz - 0.004), (dy - 0.020, dz - 0.030), (dy - 0.040, dz - 0.062), (dy - 0.16, dz - 0.080)], [0.01, 0.01, 0.10, 0.02, 0.016, 0.02, 0.03], 5)
    low = round_poly([(y0 - 0.02, dz - 0.07), (dy - 0.13, dz - 0.072), (dy - 0.066, dz - 0.120), (dy - 0.062, dz - 0.215), (dy - 0.125, dz - 0.330), (dy - 0.24, dz - 0.42), (y0 - 0.02, dz - 0.42)], [0.01, 0.03, 0.05, 0.08, 0.08, 0.04, 0.01], 5)
    b.append(S.slices([[(x, y + (bow(x) if y > y0 + 0.1 else 0), z) for y, z in wing] for x in X], UP, "wing")); b.append(S.slices([[(x, y + (bow(x) if y > y0 + 0.1 else 0), z) for y, z in low] for x in X], LOW, "low"))
    nose = lambda x: dy - 0.0195 + bow(x); b.append(tube([(x, nose(x) - 0.0010, dz - 0.030) for x in X[1:-1]], 0.0032, "glow", 6, up=(0, 1, 0))); b.append(tube([(x, nose(x) - 0.0035, dz - 0.0385) for x in X[1:-1]], 0.0040, MT, 6, up=(0, 1, 0)))
    # the band of wood with the brass pattern, on the passenger's side
    face = lambda x: dy - 0.0585 + bow(x); bx = np.linspace(-x1 + 0.02, -0.20, 20); b.append(S.slices([[(x, face(x) + q, dz + z) for q, z in ((-0.02, -0.200), (0.004, -0.196), (0.0065, -0.165), (0.004, -0.134), (-0.02, -0.130))] for x in bx], T, "band")); b += woven(-x1 + 0.05, -0.225, lambda x: face(x) + 0.0058, dz - 0.165, 0.042, c.get("inlay", "gold"))
    # one sheet of glass: the instruments in front of the driver, the map beside them, bent round the driver's eyes
    lean, zb, zt = math.radians(11), dz - 0.022, dz + 0.176; ys = dy - 0.105; gy = lambda x: ys + 0.46 * max(0.0, dx - 0.205 - x) ** 2; xa, xb = -0.225, dx + 0.222; rows = []
    for x in np.linspace(xa, xb, 30):
        e = min(1.0, min(x - xa, xb - x) / 0.018); q = 0.016 * (1 - math.sqrt(max(0.0, 1 - (1 - e) ** 2))); z0, z1 = zb + q, zt - q; rows.append([(x, gy(x) - (z - zb) * math.tan(lean) + d, z) for d, z in ((0, z0), (0, z1), (-0.009, z1), (-0.009, z0))])
    b.append(S.slices(rows, "glass_black", "glass_bridge")); edge = [(r[1][0], r[1][1] - 0.004, r[1][2]) for r in rows] + [(r[0][0], r[0][1] - 0.004, r[0][2]) for r in rows[::-1]]; b.append(tube(edge, 0.0021, MT, 6, True, up=(0, 1, 0)))
    b.append(tube([(r[0][0], r[0][1] - 0.004, zb - 0.006) for r in rows[2:-2]], 0.0022, "glow", 6, up=(0, 1, 0)))
    for x in (dx, -0.06): b.append(soft((x - 0.05, gy(x) - 0.055, dz - 0.03), (x + 0.05, gy(x) - 0.018, dz + 0.06), "black", 0.015))
    w, h, zc = 0.420, 0.1575, (zb + zt) / 2; q = [(sx * w / 2, 0.0, sz * h / 2) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; scr = S.obj("screen", q, [(0, 1, 2, 3)], "screen", 0); place(scr, (dx, gy(dx) - (zc - zb) * math.tan(lean) + 0.0045, zc), (math.degrees(lean), 0, 0)); screen.append(scr)
    tx = -0.068; c["tablet"] = dict(at=(tx, gy(tx) - (zc - zb) * math.tan(lean) + 0.0150, zc), w=0.296, tilt=math.degrees(lean), yaw=math.degrees(math.atan(0.92 * (dx - 0.205 - tx))), edge="black", frame="glass_black")
    # the bridge between the seats: it floats over the tunnel, one sheet of glass on top, one turning crystal, nothing else
    cy0, cy1, top = dy - 0.05, dy + 0.98, fl + c.get("console", 0.33); K0 = lambda t: 0.100 - 0.012 * math.sin(t * math.pi)
    con = [[(sg_x * K0(t), y, z) for sg_x, z in ((-1, top - 0.050), (-1.06, top - 0.022), (-1, top), (1, top), (1.06, top - 0.022), (1, top - 0.050))] for t, y in [(t, cy0 + t * (cy1 - 0.44 - cy0)) for t in np.linspace(0, 1, 16)]]
    con = [[(x, y, z + 0.10 * max(0, 1 - t / 0.30) ** 2) for x, y, z in r] for t, r in zip(np.linspace(0, 1, 16), con)]; b.append(S.slices(con, LOW, "bridge")); lift = lambda y: 0.10 * max(0, 1 - ((y - cy0) / (cy1 - 0.44 - cy0)) / 0.30) ** 2
    b.append(S.slices([[(x, y, top + lift(y) + z) for x, z in ((-0.078, -0.004), (-0.078, 0.003), (0.078, 0.003), (0.078, -0.004))] for y in np.linspace(cy0 + 0.06, cy1 - 0.47, 14)], "glass_black", "bridge_glass")); ym = cy0 + 0.30
    for sg in (1, -1): b.append(tube([(sg * K0((y - cy0) / (cy1 - 0.44 - cy0)) * 1.055, y, top + lift(y) - 0.022) for y in np.linspace(cy0 + 0.08, cy1 - 0.46, 14)], 0.0022, "glow", 6))
    b.append(place(lathe([(0.0, 0.0), (0.0, 0.034), (0.006, 0.034), (0.008, 0.030)], MT, 32, "z", closed=False), (0.0, ym, top + 0.003))); b.append(place(lathe([(0.006, 0.0285), (0.022, 0.0265), (0.027, 0.021), (0.028, 0.0)], "crystal", 12, "z", closed=False), (0.0, ym, top + 0.003))); b.append(place(lathe([(0.0286, 0.0), (0.0286, 0.007)], "glow", 16, "z", closed=False), (0.0, ym, top + 0.003)))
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
    for x in (dx, -dx): b += seat((x, s["front"][0], s["front"][1]), s.get("w", 0.52), s.get("back", 0.62), s.get("recline", 19), ST, SM, MT, s["front"][1] - fl - 0.02)
    ry, rz = s["rear"]; hw = x1 - 0.06; b.append(soft((-hw, ry - 0.50, rz - 0.15), (hw, ry + 0.02, rz), ST, 0.05, (3, 0, 0))); q = [soft((-hw, -0.07, 0), (hw, 0.07, s.get("rback", 0.56)), ST, 0.05)] + [soft((x - 0.21, -0.088, 0.05), (x + 0.21, 0.0, 0.48), SM, 0.03) for x in (-hw * 0.53, hw * 0.53)] + [soft((x - 0.13, -0.05, s.get("rback", 0.56) - 0.02), (x + 0.13, 0.05, s.get("rback", 0.56) + 0.12), ST, 0.04) for x in (-hw * 0.53, hw * 0.53)]
    for p in q: place(p, rot=(-s.get("rrecline", 24), 0, 0)); place(p, (0, ry, rz - 0.03)); b.append(p)
    if c["style"] in ("saloon", "coupe"): b.append(box((-x1, ry + 0.10, belt - 0.05), (x1, y1 + 0.02, belt - 0.02), "lining", 0.005))
    my, mz = c["glass_mirror"]; o = round_poly([(-0.118, -0.024), (0.118, -0.024), (0.118, 0.024), (-0.118, 0.024)], 0.022, 6); b.append(place(prism(o, "y", -0.010, 0.0, "gloss_black"), (0, my, mz))); b.append(place(prism([(x * 0.965, z * 0.86) for x, z in o], "y", 0.0, 0.0008, "mirror"), (0, my, mz), (2.2, 0, 0))); b.append(tube([(0, my - 0.008, mz + 0.015), (0, my - 0.05, mz + 0.075)], 0.007, "black", 6))
    if c.get("charm") == "beads": b += [S.uv_ball((0.0, my - 0.005, mz - 0.034 - 0.011 * i), 0.0048, "wood" if i % 3 else "gold") for i in range(7)]
    for x, w in ((dx + 0.04, 0.034), (dx - 0.12, 0.026)): b.append(box((x - w, y0 + 0.16, fl + 0.10), (x + w, y0 + 0.175, fl + 0.18), "steel", 0.003, rot=(-35, 0, 0)))


def seat(centre, w, back, recline, m, mid, metal, base):
    """A shell with the cushions let in, the head rest grown out of the back, fine channels across it."""
    c = np.array(centre, float); h = w / 2; out = []
    def cushion(p): x, y, z = p; e = max(0, abs(x) - 0.6) / 0.4; return (x, y, z + (0.40 * e * e if z > 0 else 0))
    out.append(soft((c[0] - h, c[1] - 0.51, c[2] - 0.13), (c[0] + h, c[1] + 0.03, c[2]), m, 0.05, (4, 0, 0), shape=cushion))
    for i in range(5): y = c[1] - 0.455 + i * 0.085; out.append(soft((c[0] - h * 0.58, y - 0.043, c[2] - 0.045), (c[0] + h * 0.58, y + 0.041, c[2] + 0.013), mid, 0.02, (4, 0, 0)))
    def rest(p):
        x, y, z = p; e = max(0, abs(x) - 0.6) / 0.4; t = (1 + z) / 2; nar = 1 - 0.10 * t - 0.36 * max(0.0, (t - 0.72) / 0.28) ** 1.4; return (x * nar, y - (0.65 * e * e * (1 - 0.7 * t) if y < 0 else 0) + 0.16 * math.sin(min(t, 0.8) * math.pi) * (-1 if y < 0 else 0), z)
    bk = [soft((-h, -0.055, 0.0), (h, 0.070, back + 0.20), m, 0.05, shape=rest, levels=2)]
    for i in range(6): z = 0.075 + i * 0.082; bk.append(soft((-h * 0.55, -0.079, z - 0.040), (h * 0.55, -0.02, z + 0.040), mid, 0.02))
    bk.append(soft((-0.100, -0.068, back + 0.02), (0.100, -0.01, back + 0.165), mid, 0.03)); bk.append(tube([(-0.05, -0.0665, back - 0.055), (0.05, -0.0665, back - 0.055)], 0.0022, metal, 6))
    for o in bk: place(o, (0, 0, 0), (-recline, 0, 0)); place(o, (c[0], c[1] + 0.02, c[2] - 0.02))
    return out + bk + [box((c[0] - h * 0.8, c[1] - 0.43, c[2] - base), (c[0] + h * 0.8, c[1] - 0.05, c[2] - 0.12), "black", 0.02)]
