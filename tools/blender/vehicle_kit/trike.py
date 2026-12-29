"""Three vehicles for the streets only: the keke (three wheels, open sides, canvas roof), the okada (a small motorcycle with its rider) and the small electric motorcycle that runs inside Yola. Blender axes: x left, y backwards, z up."""
from __future__ import annotations
import math
import bpy, numpy as np
from . import core as K, shapes as S
from .shapes import box, soft, cyl, tube, lathe, prism, ring, round_poly, cut, place, text, smooth_path, Hull, grid_panel
from .truck import FONT, mirror


def small_wheel(r, w, rim, face="rim_white", spokes=0):
    t = S.tyre(r, w, rim, n=36); t = t if isinstance(t, list) else [t]; k = rim
    if not spokes: return t + [lathe([(-w * 0.30, k), (-w * 0.34, k * 0.92), (0.0, k * 0.86), (w * 0.10, k * 0.55), (w * 0.22, k * 0.35), (w * 0.22, 0.02), (-w * 0.2, 0.02), (-w * 0.1, k * 0.5), (-w * 0.12, k * 0.86)], face, 28), cyl((w * 0.1, 0, 0), (w * 0.36, 0, 0), k * 0.24, "steel", 14, 0.004)]
    q = [lathe([(-w * 0.36, k * 1.02), (-w * 0.36, k * 0.95), (0, k * 0.90), (w * 0.36, k * 0.95), (w * 0.36, k * 1.02)], "chrome", 36), cyl((-0.055, 0, 0), (0.055, 0, 0), 0.045, "alloy", 18, 0.006), cyl((-0.03, 0, 0), (0.03, 0, 0), 0.07, "steel", 18, 0.004)]
    for i in range(spokes): a = 2 * math.pi * i / spokes; b = a + (0.32 if i % 2 else -0.32); sx = 0.035 * (1 if i % 4 < 2 else -1); q.append(tube([(sx, 0.05 * math.cos(b), 0.05 * math.sin(b)), (0, k * 0.93 * math.cos(a), k * 0.93 * math.sin(a))], 0.0022, "steel", 4))
    return t + q


def keke(spec):
    b, glass, head, brake = [], [], [], []; bold = FONT / "Montserrat-ExtraBold.ttf"
    H = Hull([0.30, 0.38, 0.62, 0.86, 1.10, 1.40, 1.54, 1.64, 1.69], [-1.02, -1.09, -1.14, -1.08, -0.96, -0.78, -0.70, -0.58, -0.35], [1.24, 1.27, 1.29, 1.29, 1.28, 1.26, 1.24, 1.18, 1.0], [0.56, 0.62, 0.645, 0.645, 0.64, 0.625, 0.605, 0.56, 0.46], 0.34, 0.40, 0.10)
    screen = round_poly([(-0.44, 0.98), (0.44, 0.98), (0.40, 1.42), (-0.40, 1.42)], 0.07, 5); side = [round_poly([(-0.62, 0.42), (0.02, 0.42), (0.02, 1.42), (-0.50, 1.42), (-0.66, 0.92)], 0.07, 5), round_poly([(0.10, 0.60), (0.78, 0.60), (0.78, 1.42), (0.10, 1.42)], 0.08, 5)]; rear = round_poly([(-0.36, 1.08), (0.36, 1.08), (0.36, 1.36), (-0.36, 1.36)], 0.05, 4)
    holes = lambda: [prism(screen, "y", -3, -0.2, "seal"), prism(rear, "y", 0.9, 3, "seal")] + [prism(q, "x", -2, 2, "seal") for q in side]
    arch = lambda: [cyl((-2, 0.86, 0.22), (-0.44, 0.86, 0.22), 0.27, "seal", 28), cyl((2, 0.86, 0.22), (0.44, 0.86, 0.22), 0.27, "seal", 28), cyl((-0.16, -1.02, 0.20), (0.16, -1.02, 0.20), 0.27, "seal", 24)]
    low = H.solid(0.0, 0.30, 1.40, "paint", 0.06); cut(low, H.solid(0.028, 0.36, 1.5, "lining_dark", 0.06)); cut(low, holes()); cut(low, arch()); K.shade(low, 34)
    top = H.solid(0.006, 1.385, 1.69, "canvas", 0.05); cut(top, H.solid(0.030, 1.30, 1.66, "lining_dark", 0.05)); cut(top, holes()); K.shade(top, 40); b += [low, top]
    for q, f in ((screen, H.on_front),): b.append(f(ring(q, 0.016, "y", -0.004, 0.02, "seal")))
    g = grid_panel(-0.435, 0.435, 0.985, 1.415, 0.004, "glass", nx=14, nz=5); glass.append(H.on_front(g, -0.012))
    for q in side: [b.append(H.on_side(ring([p for p in q], 0.012, "x", -0.014, 0.006, "black"), sg)) for sg in (1, -1)]
    b.append(box((-0.60, -0.90, 0.30), (0.60, 1.20, 0.335), "floor_metal", 0.005)); b.append(box((-0.60, 0.30, 0.33), (0.60, 0.36, 0.62), "paint", 0.01))
    b += [soft((-0.56, 0.30, 0.60), (0.56, 0.78, 0.72), "seat", 0.04), soft((-0.56, 0.74, 0.70), (0.56, 0.86, 1.18), "seat", 0.04, (-8, 0, 0)), soft((-0.27, -0.28, 0.62), (0.27, 0.10, 0.72), "seat", 0.04), box((-0.24, -0.24, 0.33), (0.24, 0.08, 0.62), "black", 0.02)]
    b += [box((-0.60, 0.12, 0.74), (0.60, 0.15, 0.77), "steel", 0.006), box((-0.60, 0.12, 1.10), (0.60, 0.15, 1.13), "steel", 0.006)]
    # the face: one round lamp each side, the mudguard over the front wheel, plate, mirrors, handlebar
    for sg in (1, -1):
        x = sg * 0.34; y = H.front(x, 0.70) - 0.02; b.append(place(lathe([(0.0, 0.0), (0.03, 0.070), (0.055, 0.085), (0.060, 0.080), (0.040, 0.070)], "chrome", 24, "y", closed=False), (x, y + 0.03, 0.70), (0, 0, 180))); head.append(cyl((x, y - 0.022, 0.70), (x, y - 0.010, 0.70), 0.072, "lamp_white", 22, 0.005)); b.append(H.on_front(soft((sg * 0.46 - 0.035, -0.018, 0.82), (sg * 0.46 + 0.035, 0.02, 0.88), "lamp_amber", 0.012)))
        q = grid_panel(sg * 0.50 - 0.05, sg * 0.50 + 0.05, 0.56, 0.72, 0.016, "lamp_red", nx=4, nz=3); brake.append(H.on_back(q)); q = grid_panel(sg * 0.50 - 0.05, sg * 0.50 + 0.05, 0.725, 0.79, 0.016, "lamp_amber", nx=4, nz=2); b.append(H.on_back(q))
        m = (lambda o: o) if sg > 0 else mirror; b.append(m(tube([(0.60, -0.72, 1.06), (0.74, -0.80, 1.10)], 0.008, "black", 6))); b.append(m(soft((0.70, -0.83, 1.04), (0.84, -0.79, 1.17), "black", 0.02))); b.append(m(box((0.715, -0.792, 1.055), (0.825, -0.786, 1.155), "mirror", 0.004)))
    b.append(soft((-0.10, -1.32, 0.40), (0.10, -0.78, 0.47), "paint", 0.05, (6, 0, 0))); b.append(tube([(0, -1.02, 0.20), (0, -0.90, 0.62), (0, -0.72, 0.92)], 0.03, "black", 10)); b.append(tube([(-0.07, -1.02, 0.20), (-0.07, -0.95, 0.46)], 0.02, "steel", 8)); b.append(tube([(0.07, -1.02, 0.20), (0.07, -0.95, 0.46)], 0.02, "steel", 8))
    b.append(tube(smooth_path([(-0.33, -0.55, 0.985), (-0.18, -0.64, 0.99), (0.18, -0.64, 0.99), (0.33, -0.55, 0.985)], 6), 0.014, "black", 8)); b.append(soft((-0.13, -0.76, 0.92), (0.13, -0.62, 1.05), "black", 0.03)); b.append(box((-0.60, -0.86, 0.86), (0.60, -0.66, 0.90), "black", 0.01))
    b.append(H.on_front(grid_panel(-0.17, 0.17, 0.43, 0.52, -0.012, "white", nx=8, nz=1))); b.append(H.on_front(text("KN-482 KK", "green", 0.055, (0, -0.014, 0.475), (90, 0, 0), 0.002, bold))); b.append(H.on_back(grid_panel(-0.17, 0.17, 0.44, 0.53, 0.012, "white", nx=8, nz=1))); b.append(H.on_back(text("KN-482 KK", "green", 0.055, (0, 0.014, 0.485), (90, 0, 180), 0.002, bold)))
    b.append(H.on_back(text("NO SHAKING", "black", 0.085, (0, 0.004, 0.90), (90, 0, 180), 0.003, bold))); b.append(H.on_front(grid_panel(-0.40, 0.40, 1.44, 1.52, -0.004, "white", nx=12, nz=1), 0.006)); b.append(H.on_front(text("KEKE", "green", 0.062, (0, -0.012, 1.48), (90, 0, 0), 0.002, bold)))
    b.append(H.on_back(grid_panel(-0.40, 0.40, 0.33, 0.42, 0.02, "black", nx=10, nz=1))); b.append(cyl((-0.5, 0.86, 0.22), (0.5, 0.86, 0.22), 0.035, "frame", 10)); b.append(cyl((0.30, 1.0, 0.27), (0.30, 1.34, 0.25), 0.022, "steel", 10))
    parts = {("body", "body"): S.painted(b), ("glass", "glass"): S.painted(glass), ("head", "head"): S.painted(head), ("brake", "brake"): S.painted(brake)}
    for n, x, y in (("fl", 0.0, -1.02), ("rl", 0.52, 0.86), ("rr", -0.52, 0.86)):
        q = small_wheel(0.21, 0.105, 0.118); [place(o, scale=(-1, 1, 1)) for o in q if x < 0]; [place(o, (x, y, 0.21)) for o in q]; parts[("wheel", n)] = S.painted(q)
    return parts


def okada(spec):
    b, head, brake = [], [], []; R = 0.295; yf, yr = -0.63, 0.62; bold = FONT / "Montserrat-ExtraBold.ttf"; pair = lambda f: [b.append(f(sg)) for sg in (1, -1)]
    # frame, engine, tank, seat
    b += [tube(smooth_path([(0, -0.34, 0.80), (0, -0.12, 0.72), (0, 0.20, 0.66), (0, 0.62, 0.72)], 5), 0.022, "black", 8), tube(smooth_path([(0, -0.34, 0.76), (0, -0.26, 0.50), (0, -0.20, 0.28), (0, 0.10, 0.25), (0, 0.24, 0.32), (0, 0.22, 0.62)], 5), 0.019, "black", 8)]
    b += [soft((-0.095, -0.14, 0.24), (0.095, 0.16, 0.42), "alloy", 0.05), cyl((-0.125, 0.06, 0.33), (0.125, 0.06, 0.33), 0.085, "alloy", 24, 0.02), cyl((-0.12, -0.08, 0.33), (0.12, -0.08, 0.33), 0.07, "steel", 24, 0.02)]
    for i in range(7): z = 0.42 + i * 0.024; b.append(box((-0.075, -0.13 - i * 0.004, z), (0.075, 0.02 - i * 0.004, z + 0.012), "steel", 0.003))
    b.append(soft((-0.06, -0.12, 0.42), (0.06, 0.0, 0.60), "black", 0.02)); b.append(soft((-0.125, -0.32, 0.66), (0.125, 0.10, 0.87), "paint", 0.085, shape=lambda p: (p[0] * (0.72 + 0.20 * (1 - (p[1] + 1) / 2)), p[1], p[2] - 0.22 * (p[1] + 1) / 2 * (1 if p[2] > 0 else 0)), levels=2)); b.append(cyl((0, -0.13, 0.835), (0, -0.13, 0.862), 0.034, "chrome", 18, 0.004))
    pair(lambda sg: soft((sg * 0.10 - 0.006, -0.22, 0.715), (sg * 0.10 + 0.012 * sg + 0.006, 0.0, 0.76), "white", 0.012)); b.append(soft((-0.12, 0.04, 0.715), (0.12, 0.66, 0.805), "seat", 0.045, shape=lambda p: (p[0] * (0.80 + 0.12 * (p[1] + 1) / 2), p[1], p[2] + 0.30 * max(0, p[1]) ** 2))); pair(lambda sg: soft((sg * 0.085 - 0.02, 0.10, 0.54), (sg * 0.085 + 0.02, 0.40, 0.71), "paint", 0.03))
    b.append(soft((-0.075, 0.42, 0.63), (0.075, 0.78, 0.74), "paint", 0.03)); b.append(tube(smooth_path([(-0.10, 0.52, 0.76), (-0.12, 0.74, 0.86), (0, 0.80, 0.875), (0.12, 0.74, 0.86), (0.10, 0.52, 0.76)], 5), 0.011, "chrome", 8))
    # mudguards, forks, swing arm, shocks, chain case, exhaust, stand, rests
    for y, a0, a1, r, w, m in ((yf, 20, 150, R + 0.035, 0.060, "chrome"), (yr, 5, 120, R + 0.045, 0.075, "black")):
        v, f = [], []; n = 18
        for i in range(n + 1): a = math.radians(a0 + (a1 - a0) * i / n); c, s = math.cos(a), math.sin(a); v += [(x, y + (r - d) * c, R + (r - d) * s) for x, d in ((-w, 0.03), (-w * 0.7, 0.006), (0, 0.0), (w * 0.7, 0.006), (w, 0.03))]
        for i in range(n): f += [(5 * i + k, 5 * i + k + 1, 5 * i + 6 + k, 5 * i + 5 + k) for k in range(4)]
        b.append(S.obj("guard", v, f, m, 60))
    pair(lambda sg: tube([(sg * 0.075, yf, R), (sg * 0.075, yf + 0.16, 0.62)], 0.019, "steel", 10)); pair(lambda sg: tube([(sg * 0.075, yf + 0.15, 0.60), (sg * 0.075, yf + 0.27, 0.90)], 0.025, "black", 10)); b.append(box((-0.10, yf + 0.20, 0.86), (0.10, yf + 0.30, 0.885), "black", 0.01))
    pair(lambda sg: tube([(sg * 0.075, 0.18, 0.31), (sg * 0.080, yr, R)], 0.018, "black", 8)); pair(lambda sg: tube([(sg * 0.105, yr - 0.02, R + 0.03), (sg * 0.10, yr - 0.14, 0.68)], 0.012, "chrome", 8))
    for sg in (1, -1): [b.append(place(lathe([(-0.004, 0.024), (0.004, 0.030), (0.012, 0.024)], "red", 14, "z", closed=False), (sg * (0.105 - 0.0008 * i), yr - 0.045 - i * 0.0085, R + 0.13 + i * 0.026))) for i in range(9)]
    b.append(soft((0.075, 0.10, 0.27), (0.105, 0.62, 0.36), "black", 0.03)); b.append(tube(smooth_path([(-0.04, -0.12, 0.52), (-0.07, -0.24, 0.44), (-0.09, -0.20, 0.22), (-0.115, 0.05, 0.19), (-0.13, 0.25, 0.21)], 6), 0.018, "chrome", 10)); b.append(cyl((-0.13, 0.22, 0.205), (-0.145, 0.78, 0.30), 0.036, "chrome", 16, 0.008))
    b.append(cyl((-0.24, 0.02, 0.255), (0.24, 0.02, 0.255), 0.010, "steel", 8)); pair(lambda sg: soft((sg * 0.19 - 0.045, 0.0, 0.25), (sg * 0.19 + 0.045, 0.04, 0.275), "rubber", 0.008))
    # handlebar, lamp, dials, mirrors, plate, blinkers
    g = spec["riders"][0]["grips"]; hx, hz, hy = g[0], g[1], -g[2]; b.append(tube(smooth_path([(-hx - 0.07, hy + 0.02, hz - 0.004), (-hx + 0.08, hy - 0.02, hz + 0.004), (-0.12, hy - 0.10, hz - 0.02), (0, yf + 0.27, 0.90), (0.12, hy - 0.10, hz - 0.02), (hx - 0.08, hy - 0.02, hz + 0.004), (hx + 0.07, hy + 0.02, hz - 0.004)], 6), 0.011, "chrome", 8)); pair(lambda sg: tube([(sg * (hx - 0.055), hy - 0.012, hz + 0.002), (sg * (hx + 0.075), hy + 0.022, hz - 0.005)], 0.0165, "rubber", 10)); pair(lambda sg: tube([(sg * (hx - 0.07), hy - 0.035, hz), (sg * (hx + 0.05), hy - 0.065, hz - 0.005)], 0.005, "steel", 6))
    ly = yf + 0.14; b.append(place(lathe([(0.0, 0.0), (0.03, 0.055), (0.09, 0.088), (0.115, 0.092), (0.120, 0.084), (0.10, 0.075)], "chrome", 26, "y", closed=False), (0, ly + 0.10, 0.845), (0, 0, 180))); head.append(cyl((0, ly - 0.016, 0.845), (0, ly - 0.004, 0.845), 0.080, "lamp_white", 24, 0.006)); [b.append(cyl((x, yf + 0.22, 0.94), (x, yf + 0.24, 0.965), 0.038, "black", 18, 0.004)) for x in (-0.045, 0.045)]
    pair(lambda sg: tube([(sg * (hx - 0.10), hy - 0.03, hz), (sg * (hx - 0.03), hy - 0.06, hz + 0.17)], 0.005, "black", 6)); pair(lambda sg: soft((sg * (hx - 0.03) - 0.05, hy - 0.075, hz + 0.155), (sg * (hx - 0.03) + 0.05, hy - 0.052, hz + 0.225), "black", 0.02)); pair(lambda sg: soft((sg * 0.135 - 0.03, ly + 0.03, 0.80), (sg * 0.135 + 0.03, ly + 0.07, 0.84), "lamp_amber", 0.014)); pair(lambda sg: soft((sg * 0.125 - 0.03, 0.78, 0.66), (sg * 0.125 + 0.03, 0.82, 0.70), "lamp_amber", 0.014))
    brake.append(soft((-0.055, 0.77, 0.70), (0.055, 0.815, 0.77), "lamp_red", 0.014)); b.append(box((-0.10, 0.83, 0.50), (0.10, 0.836, 0.62), "white", 0.002, rot=(-12, 0, 0))); b.append(text("KN 77", "green", 0.052, (0, 0.846, 0.555), (78, 0, 180), 0.002, bold)); b.append(tube([(0, 0.76, 0.70), (0, 0.83, 0.62)], 0.012, "black", 6))
    parts = {("body", "body"): S.painted(b), ("head", "head"): S.painted(head), ("brake", "brake"): S.painted(brake)}
    for n, y in (("fl", yf), ("rl", yr)): q = small_wheel(R, 0.082, 0.232, spokes=32); [place(o, (0, y, R)) for o in q]; parts[("wheel", n)] = S.painted(q)
    return parts


def cast_wheel(r, w, rim, hub):
    """A small wheel of cast alloy with five spokes; `hub`: the electric motor sits in it."""
    t = S.tyre(r, w, rim, n=32); t = t if isinstance(t, list) else [t]; k = rim; q = [lathe([(-w * 0.38, k * 1.03), (-w * 0.40, k * 0.93), (-w * 0.10, k * 0.86), (w * 0.10, k * 0.86), (w * 0.40, k * 0.93), (w * 0.38, k * 1.03)], "alloy", 32)]
    h = k * (0.62 if hub else 0.24); q.append(lathe([(-w * 0.52, 0.018), (-w * 0.52, h * 0.55), (-w * 0.38, h), (w * 0.38, h), (w * 0.52, h * 0.55), (w * 0.52, 0.018)], "black" if hub else "alloy", 26))
    if hub: q += [cyl((sx * w * 0.50, 0, 0), (sx * w * 0.56, 0, 0), h * 0.42, "steel", 18, 0.003) for sx in (1, -1)]
    for i in range(5): a = 2 * math.pi * i / 5; q.append(tube([(0, h * 0.9 * math.cos(a), h * 0.9 * math.sin(a)), (0, k * 0.90 * math.cos(a + 0.12), k * 0.90 * math.sin(a + 0.12))], 0.013, "alloy", 6))
    q.append(cyl((w * 0.42, 0, 0), (w * 0.47, 0, 0), k * (0.50 if not hub else 0.30), "steel", 24, 0.002)); return t + q


def _guard(y, r, a0, a1, w, m, R, n=16):
    v, f = [], []
    for i in range(n + 1): a = math.radians(a0 + (a1 - a0) * i / n); c, s = math.cos(a), math.sin(a); v += [(x, y + (r - d) * c, R + (r - d) * s) for x, d in ((-w, 0.030), (-w * 0.75, 0.006), (0, 0.0), (w * 0.75, 0.006), (w, 0.030))]
    for i in range(n): f += [(5 * i + k, 5 * i + k + 1, 5 * i + 6 + k, 5 * i + 5 + k) for k in range(4)]
    return S.obj("guard", v, f, m, 60)


def ebike(spec):
    """Small, light and quiet: a step-through frame with a flat floor for the feet, the battery in the box under the seat, the motor in the rear wheel. Our own design, after the kind of small electric
    motorcycle that is ridden in the towns of northern Nigeria."""
    b, head, brake = [], [], []; R = 0.215; yf, yr = -0.565, 0.545; bold = FONT / "Montserrat-ExtraBold.ttf"; pair = lambda f: [b.append(f(sg)) for sg in (1, -1)]
    g = spec["riders"][0]["grips"]; hx, hz, hy = g[0], g[1], -g[2]
    # floor, spine under it, battery box and tail
    b += [soft((-0.150, -0.30, 0.225), (0.150, 0.16, 0.268), "paint", 0.018), soft((-0.135, -0.285, 0.262), (0.135, 0.14, 0.275), "rubber", 0.006), tube(smooth_path([(0, -0.42, 0.70), (0, -0.36, 0.40), (0, -0.24, 0.215), (0, 0.12, 0.205), (0, 0.36, 0.26)], 5), 0.024, "black", 8)]
    for i in range(6): b.append(box((-0.125, -0.255 + i * 0.066, 0.274), (0.125, -0.235 + i * 0.066, 0.280), "black", 0.002))
    b.append(soft((-0.130, 0.10, 0.27), (0.130, 0.50, 0.655), "paint", 0.055, shape=lambda p: (p[0] * (1.0 - 0.10 * (p[1] + 1) / 2 - 0.10 * max(0, -p[2])), p[1] + 0.10 * p[2] * (1 if p[1] < 0 else 0.45), p[2] + (0.42 * max(0, p[1]) if p[2] < 0 else 0)), levels=2))
    b.append(soft((-0.095, 0.40, 0.50), (0.095, 0.80, 0.655), "paint", 0.045, shape=lambda p: (p[0] * (1.0 - 0.28 * (p[1] + 1) / 2), p[1], p[2] + (0.55 * (p[1] + 1) / 2 if p[2] < 0 else 0.06 * (p[1] + 1) / 2)), levels=2))
    pair(lambda sg: soft((sg * 0.128 - 0.006, 0.18, 0.40), (sg * 0.128 + 0.006, 0.42, 0.50), "black", 0.012)); pair(lambda sg: soft((sg * 0.134 - 0.003, 0.20, 0.435), (sg * 0.134 + 0.003, 0.40, 0.447), "white", 0.002))
    # the seat for two, a grab rail and a small rest
    b.append(soft((-0.125, 0.08, 0.645), (0.125, 0.70, 0.735), "seat", 0.042, shape=lambda p: (p[0] * (0.74 + 0.24 * min(1, (p[1] + 1) * 0.8)), p[1], p[2] + 0.22 * max(0, p[1] - 0.05)), levels=2)); b.append(tube(smooth_path([(-0.105, 0.50, 0.665), (-0.115, 0.74, 0.735), (0, 0.80, 0.750), (0.115, 0.74, 0.735), (0.105, 0.50, 0.665)], 5), 0.010, "chrome", 8)); b.append(soft((-0.085, 0.715, 0.79), (0.085, 0.755, 0.90), "seat", 0.022, (-8, 0, 0))); pair(lambda sg: tube([(sg * 0.06, 0.745, 0.735), (sg * 0.06, 0.742, 0.83)], 0.008, "chrome", 6))
    # the shield before the knees, with the lamp in its nose
    v, f = [], []; nz, nx = 12, 8
    for i in range(nz + 1):
        t = i / nz; z = 0.255 + 0.53 * t; w = 0.150 + 0.050 * math.sin(math.pi * min(1, t * 1.15)) - 0.075 * max(0, t - 0.72) / 0.28; y = -0.285 - 0.115 * math.sin(math.pi * 0.5 * t) - 0.03 * t
        for j in range(nx + 1): u = -1 + 2 * j / nx; v.append((u * w, y + 0.060 * u * u * (0.6 + 0.4 * t), z))
    for i in range(nz): f += [(i * (nx + 1) + j, i * (nx + 1) + j + 1, (i + 1) * (nx + 1) + j + 1, (i + 1) * (nx + 1) + j) for j in range(nx)]
    front = S.obj("shield", v, f, "paint", 60); back = S.obj("shieldb", [(x, y + 0.018, z) for x, y, z in v], [q[::-1] for q in f], "black", 60); b += [front, back]
    b.append(soft((-0.060, -0.470, 0.55), (0.060, -0.385, 0.83), "black", 0.030)); b.append(soft((-0.105, hy - 0.225, hz - 0.115), (0.105, hy - 0.055, hz + 0.015), "paint", 0.050, (-10, 0, 0), levels=2)); ly = hy - 0.232
    head.append(place(soft((-0.062, -0.010, -0.030), (0.062, 0.012, 0.030), "lamp_white", 0.018), (0, ly + 0.012, hz - 0.052))); b.append(place(soft((-0.074, 0.0, -0.041), (0.074, 0.03, 0.041), "chrome", 0.020), (0, ly + 0.014, hz - 0.052))); b.append(soft((-0.062, hy - 0.095, hz + 0.004), (0.062, hy - 0.030, hz + 0.024), "black", 0.012, (22, 0, 0)))
    # fork, guards, swing arm, shocks, stand
    b.append(tube([(0, yf + 0.175, 0.60), (0, yf + 0.235, 0.86), (0, hy - 0.085, hz - 0.03)], 0.021, "black", 10)); pair(lambda sg: tube([(sg * 0.062, yf, R), (sg * 0.062, yf + 0.115, 0.43)], 0.016, "steel", 8)); pair(lambda sg: tube([(sg * 0.062, yf + 0.095, 0.36), (sg * 0.062, yf + 0.175, 0.62)], 0.022, "black", 8)); b.append(box((-0.080, yf + 0.15, 0.595), (0.080, yf + 0.205, 0.622), "black", 0.008))
    b += [_guard(yf, R + 0.030, 28, 158, 0.052, "paint", R), _guard(yr, R + 0.036, 10, 125, 0.058, "black", R)]; pair(lambda sg: tube([(sg * 0.070, 0.24, 0.27), (sg * 0.074, yr, R)], 0.017, "black", 8)); pair(lambda sg: tube([(sg * 0.092, yr - 0.02, R + 0.03), (sg * 0.088, yr - 0.09, 0.56)], 0.011, "steel", 8))
    for sg in (1, -1): b += [place(lathe([(-0.004, 0.019), (0.004, 0.025), (0.011, 0.019)], "red", 12, "z", closed=False), (sg * (0.092 - 0.0006 * i), yr - 0.030 - i * 0.0058, R + 0.10 + i * 0.024)) for i in range(8)]
    b.append(tube([(0.10, 0.20, 0.225), (0.115, 0.44, 0.185)], 0.009, "steel", 6))
    # handlebar, grips, mirrors, blinkers, plate
    b.append(tube(smooth_path([(-hx - 0.065, hy + 0.02, hz - 0.004), (-hx + 0.07, hy - 0.015, hz), (-0.09, hy - 0.075, hz - 0.028), (0.09, hy - 0.075, hz - 0.028), (hx - 0.07, hy - 0.015, hz), (hx + 0.065, hy + 0.02, hz - 0.004)], 6), 0.0105, "black", 8)); pair(lambda sg: tube([(sg * (hx - 0.05), hy - 0.010, hz), (sg * (hx + 0.062), hy + 0.018, hz - 0.004)], 0.0165, "rubber", 10)); pair(lambda sg: tube([(sg * (hx - 0.075), hy - 0.045, hz - 0.004), (sg * (hx + 0.05), hy - 0.042, hz - 0.014)], 0.005, "steel", 6))
    pair(lambda sg: tube([(sg * (hx - 0.09), hy - 0.02, hz), (sg * (hx - 0.03), hy - 0.05, hz + 0.145)], 0.0045, "black", 6)); pair(lambda sg: soft((sg * (hx - 0.03) - 0.045, hy - 0.064, hz + 0.13), (sg * (hx - 0.03) + 0.045, hy - 0.042, hz + 0.19), "black", 0.02)); pair(lambda sg: soft((sg * 0.115 - 0.022, -0.418, 0.635), (sg * 0.115 + 0.022, -0.385, 0.662), "lamp_amber", 0.010)); pair(lambda sg: soft((sg * 0.075 - 0.02, 0.775, 0.655), (sg * 0.075 + 0.02, 0.808, 0.682), "lamp_amber", 0.010))
    brake.append(soft((-0.045, 0.790, 0.655), (0.045, 0.822, 0.700), "lamp_red", 0.012)); b.append(box((-0.085, 0.795, 0.485), (0.085, 0.800, 0.585), "white", 0.002, rot=(-10, 0, 0))); b.append(text("YL 24", "green", 0.044, (0, 0.812, 0.530), (80, 0, 180), 0.002, bold)); b.append(tube([(0, 0.74, 0.62), (0, 0.795, 0.57)], 0.010, "black", 6)); pair(lambda sg: text("E", "white", 0.05, (sg * 0.1345, 0.30, 0.565), (90, 0, 90 * sg), 0.002, bold))
    parts = {("body", "body"): S.painted(b), ("head", "head"): S.painted(head), ("brake", "brake"): S.painted(brake)}
    for n, y, hub in (("fl", yf, False), ("rl", yr, True)): q = cast_wheel(R, 0.074, 0.140, hub); [place(o, (0, y, R)) for o in q]; parts[("wheel", n)] = S.painted(q)
    return parts


def build(spec): K.clear(); return {"keke": keke, "okada": okada, "ebike": ebike}[spec["kind"]](spec)
