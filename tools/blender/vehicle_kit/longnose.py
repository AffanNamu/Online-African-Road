"""The long-nose heads of the Aro Titan family: the engine stands in front of the driver under a long bonnet, as on the great trucks of the American plains. Two characters, both our own drawing, no maker's:
"classic" (upright bright grille shaped like a drum, open wings, round lamps, tall stacks) and "aero" (one flowing skin over engine and wheels, lines of light, closed sides).
tractor.py builds cab, inside, frame and back as for the others; here is all that stands in front of the windscreen, and the stacks. Blender axes: metres, front at -Y."""
from __future__ import annotations
import math
import bmesh
import numpy as np
from . import core as K, shapes as S
from .shapes import box, soft, cyl, tube, lathe, prism, ring, round_poly, cut, slices, place, smooth_path

R, COWL = 0.55, -3.70                                                                                # the radius of the tyres, and where the bonnet meets the cab


def outward(o):
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free(); return o


def lay(o, out): return K.laid_on(o, out)


def solid(rows, m, name, angle=40): return K_shade(outward(slices(rows, m, name)), angle)


def K_shade(o, a): K.shade(o, a); return o


def hood_loop(y, w, top, low, r, crown, n=7):
    """A section of the bonnet: flat sides, a rounded shoulder, a slightly arched top."""
    p = round_poly([(-w, low), (w, low), (w, top), (-w, top)], [0.02, 0.02, r, r], n); q = []
    a, b = np.array(p[2 * (n + 1) + n]), None
    a, b = np.array(p[2 * (n + 1) + n]) * 0 + np.array(p[3 * (n + 1) - 1]), np.array(p[3 * (n + 1)]); p = p[:3 * (n + 1)] + [a + (b - a) * t for t in np.linspace(0, 1, 9)[1:-1]] + p[3 * (n + 1):]
    for x, z in p: q.append((x, y, z + (crown * (1 - (x / w) ** 2) if z > top - r else 0)))
    return q


class Nose:
    """The bonnet by numbers: half its width, its top and its lower edge from the grille (0) to the cab (1)."""
    def __init__(self, front, stations): self.front = front; self.t, self.w, self.top, self.low, self.r = zip(*stations)
    def y(self, t): return self.front + (COWL + 0.03 - self.front) * t
    def of(self, y): return (y - self.front) / (COWL + 0.03 - self.front)
    def at(self, t, col): return float(np.interp(t, self.t, col))
    def side(self, y): return self.at(self.of(y), self.w)
    def height(self, y): return self.at(self.of(y), self.top)
    def loop(self, t, inset=0.0): return hood_loop(self.y(t), self.at(t, self.w) - inset, self.at(t, self.top) - inset, self.at(t, self.low), self.at(t, self.r), 0.035)
    def body(self, m="paint"): return solid([self.loop(t) for t in sorted(set(list(np.linspace(0, 1, 22)) + list(self.t)))], m, "bonnet", 36)


def on_side(o, sg, wide):
    """Lays something drawn at x = 0 on a side that is not flat: `wide(y, z)` is how far out the side is there."""
    for v in o.data.vertices: v.co.x += sg * wide(v.co.y, v.co.z)
    return o


def round_lamp(x, y, z, r, rim="chrome", pod=None):
    """A lamp that stands by itself: a bowl, a bright ring, the light."""
    b = [K_shade(lathe([(0.0, r * 0.90), (-0.012, r * 1.10), (0.014, r * 1.17), (0.05, r * 1.10), (0.14, r * 0.86), (0.20, r * 0.45), (0.215, 0.0)], pod or rim, 34, "y", closed=False), 50), lathe([(-0.016, r * 0.93), (-0.026, r * 1.05), (-0.008, r * 1.19), (0.012, r * 1.17), (0.006, r * 0.92)], rim, 34, "y")]
    [place(q, (x, y, z)) for q in b]; return b, [K_shade(lathe([(-0.030, 0.0), (-0.026, r * 0.5), (-0.012, r * 0.93), (0.010, r * 0.93), (0.010, 0.0)], "lamp_white", 30, "y", closed=False), 60)][0:1]


def stacks(c, H, top):
    """Two tall pipes behind the cab with their shields, cut slantwise at the top."""
    b = []; y = H.back + 0.20
    for sg in (1, -1):
        x = sg * 1.06; b.append(cyl((x, y, 0.98), (x, y, 1.62), 0.105, "chrome", 28, 0.02)); b.append(cyl((x, y, 1.60), (x, y, 2.86), 0.098, "satin", 28, 0.01)); b.append(tube([(x, y, 2.84), (x, y, top - 0.36)] + [(x + sg * 0.02 * t, y + 0.16 * t ** 2, top - 0.36 + 0.36 * t) for t in (0.35, 0.7, 1.0)], 0.072, "chrome", 22)); b.append(cyl((x + sg * 0.02, y + 0.150, top - 0.02), (x + sg * 0.021, y + 0.163, top + 0.004), 0.062, "black", 20))
        b += [cyl((x, y, z), (x, y, z + 0.030), 0.108, "chrome", 28, 0.006) for z in (1.60, 2.22, 2.84)]
        for a in np.radians(np.arange(-80, 81, 20)):                                                 # slots of the heat shield, on the side that is seen
            q = a + (0 if sg > 0 else math.pi); b += [box((-0.0016, -0.011, z), (0.0016, 0.011, z + 0.105), "black", 0) for z in ()]; b.append(place(box((0.0965, -0.008, 1.70), (0.0995, 0.008, 2.17), "black", 0), (x, y, 0), (0, 0, math.degrees(q)))); b.append(place(box((0.0965, -0.008, 2.30), (0.0995, 0.008, 2.79), "black", 0), (x, y, 0), (0, 0, math.degrees(q))))
        b += [box((min(sg * 0.62, x), y - 0.03, z), (max(sg * 0.62, x), y + 0.0, z + 0.05), "frame", 0.006) for z in (1.10, 2.30)]
    return b


def wing_classic(axle, m="paint"):
    """An open wing: up over the wheel in one swing and down again to the step below the door."""
    P = smooth_path([(axle - 0.92, 0.80), (axle - 0.80, 1.02), (axle - 0.52, 1.225), (axle - 0.05, 1.305), (axle + 0.42, 1.215), (axle + 0.74, 0.96), (axle + 0.98, 0.72), (COWL + 0.02, 0.665)], 6); X = [(0.50, 0.015), (0.78, 0.045), (1.02, 0.045), (1.15, 0.022), (1.225, -0.030), (1.250, -0.105), (1.250, -0.150), (1.222, -0.150), (1.215, -0.085), (1.13, -0.018), (1.0, 0.010), (0.78, 0.012), (0.50, -0.015)]; rows = []
    for i, (y, z) in enumerate(P):
        a, e = P[max(i - 1, 0)], P[min(i + 1, len(P) - 1)]; n = np.array([-(e[1] - a[1]), e[0] - a[0]]); n /= np.linalg.norm(n); rows.append([(x, y + n[0] * h, z + n[1] * h) for x, h in X])
    return solid(rows, m, "wing", 42)


def classic(c, H, T):
    """Titan 560."""
    ax = c["axle"]; fy = ax - 1.02; N = Nose(fy, [(0.0, 0.545, 1.985, 1.02, 0.17), (0.5, 0.640, 2.020, 1.02, 0.17), (1.0, 0.800, 2.060, 1.02, 0.17)]); b, head, ind, lens = [], [], [], []
    b.append(N.body()); b.append(box((-0.40, fy + 0.12, 0.62), (0.40, COWL, 1.06), "frame", 0.02))                        # the bonnet, and the engine that shows under it
    # the grille: a tall drum of bright steel, slats that dip to the middle as on every Titan
    o = round_poly([(-0.500, 0.90), (0.500, 0.90), (0.560, 1.20), (0.560, 2.035), (-0.560, 2.035), (-0.560, 1.20)], [0.10, 0.10, 0.2, 0.22, 0.22, 0.2], 8); b.append(outward(prism(o, "y", fy - 0.115, fy + 0.10, "chrome"))); S.apply(b[-1], "BEVEL", width=0.028, segments=3, limit_method="ANGLE", angle_limit=0.9); K.shade(b[-1], 40)
    q = [(x * 0.86, 1.4675 + (z - 1.4675) * 0.90) for x, z in o]; cut(b[-1], outward(prism(q, "y", fy - 0.3, fy - 0.045, "black"))); half = lambda z: 0.86 * float(np.interp(z, [0.93, 1.02, 1.2, 1.88, 1.99], [0.44, 0.52, 0.555, 0.555, 0.42]))
    for i in range(12):
        z = 1.045 + i * 0.064; e = half(z) - 0.004; P = [(x, fy - 0.075, z - 0.060 * (1 - abs(x) / e)) for x in np.linspace(-e, e, 13)]; b.append(lay(tube(P, 0.0195, "chrome" if i % 2 == 0 else "satin", 8, flat=0.55, up=(0, 0, 1)), (0, -0.4, 0)))
    b.append(lay(box((-0.013, fy - 0.108, 0.965), (0.013, fy - 0.080, 1.800), "chrome", 0.006), (0, -0.4, 0))); b.append(box((-0.30, fy - 0.100, 1.800), (0.30, fy - 0.050, 1.955), "gloss_black", 0.018)); b.append(T.text("ARO", "chrome", 0.150, (0, fy - 0.104, 1.876), (90, 0, 0), 0.014, T.HEAVY)); b.append(tube([(x, fy - 0.103, 1.795) for x in np.linspace(-0.30, 0.30, 5)], 0.005, "gold", 6))
    # a bird made of three feathers on the nose, and the seam along the bonnet
    for i in range(3): b.append(tube(smooth_path([(0, fy + 0.02 + i * 0.05, 2.045), (0, fy + 0.03 + i * 0.05, 2.095 + 0.012 * i), (0, fy + 0.14 + i * 0.055, 2.128 + 0.020 * i)], 5), [0.013 - 0.0006 * k for k in range(11)], "chrome", 10, flat=0.6, up=(1, 0, 0)))
    b.append(tube([(0, y, N.height(y) + 0.036) for y in np.linspace(fy + 0.28, COWL + 0.01, 8)], 0.007, "chrome", 8))
    # sides of the bonnet: louvres, a bright strip, the name; the sweep of the second colour
    for sg in (1, -1):
        sx = lambda y, d=0.0: sg * (N.side(y) + d); yaw = math.degrees(math.atan((0.80 - 0.545) / (COWL - fy))); L = np.linspace(fy + 1.02, fy + 1.62, 11)
        b += [lay(place(box((-0.009, -0.014, 1.38), (0.009, 0.014, 1.66), "satin", 0.005), (sx(y, 0.004), y, 0), (0, 0, -sg * yaw)), (sg, 0, 0)) for y in L]
        b.append(lay(tube([(sx(y, 0.004), y, 1.785) for y in np.linspace(fy + 0.10, COWL + 0.0, 9)], 0.011, "chrome", 8, flat=0.5, up=(sg, 0, 0)), (sg, 0, 0)))
        v = []; Y = np.linspace(fy + 0.10, COWL + 0.01, 12)
        for y in Y: v += [(sx(y, 0.003), y, 1.700), (sx(y, 0.003), y, 1.765)]
        w = S.obj("sweep", v, [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(len(Y) - 1)], "paint2", 60)
        if sum(p.normal.x * p.area for p in w.data.polygons) * sg < 0: w.data.flip_normals()
        b.append(lay(w, (sg, 0, 0))); y = fy + 0.60; b.append(on_side(T.text(f"TITAN {c['model']}", "chrome", 0.125, (0, y, 1.515), (90, 0, 90 * sg), 0.016, T.HEAVY), sg, lambda y, z: N.side(y) + 0.009))
        # air cleaner: a bright drum between bonnet and cab
        x, y = sg * 1.015, COWL - 0.27; b.append(K_shade(lathe([(1.10, 0.0), (1.10, 0.10), (1.13, 0.165), (1.18, 0.187), (1.86, 0.187), (1.90, 0.170), (1.915, 0.200), (1.985, 0.205), (2.02, 0.17), (2.035, 0.0)], "chrome", 36, "z", closed=False), 40)); place(b[-1], (x, y, 0), scale=(1, 1, -1)); outward(b[-1]); K.shade(b[-1], 40); b += [place(lathe([(z, 0.186), (z, 0.193), (z + 0.022, 0.193), (z + 0.022, 0.186)], "satin", 36, "z"), (x, y, 0), scale=(1, 1, -1)) for z in (1.27, 1.74)]; [outward(q) for q in b[-2:]]; b.append(tube(smooth_path([(x, y, 1.12), (x * 0.92, y, 1.03), (sg * 0.66, y, 1.00)], 5), 0.062, "black", 14))
        o = wing_classic(ax); b.append(o if sg > 0 else T.mirror(o)); b.append(tube([(sg * 1.252, y, z) for y, z in smooth_path([(ax - 0.80, 0.835), (ax - 0.66, 1.00), (ax - 0.42, 1.120), (ax - 0.04, 1.165), (ax + 0.35, 1.090), (ax + 0.60, 0.90), (ax + 0.86, 0.62)], 5)], 0.011, "chrome", 8))
        # lamps: two round ones side by side in one bright bridge, a drop of amber on the wing
        ly, lz = ax - 1.03, 1.135; b.append(tube([(sg * 0.52, ly + 0.07, 1.09), (sg * 0.74, ly + 0.09, 1.02), (sg * 1.05, ly + 0.14, 1.00)], 0.030, "chrome", 12))
        for i, (x, r) in enumerate(((0.735, 0.100), (0.985, 0.100))): p, l = round_lamp(sg * x, ly, lz, r); b += p; [place(z, (sg * x, ly, lz)) for z in l]; head += l; b.append(cyl((sg * x, ly + 0.09, lz - 0.14), (sg * x, ly + 0.09, lz - 0.06), 0.030, "chrome", 12))
        head.append(tube([(sg * (0.860 + 0.243 * math.copysign(abs(math.cos(t)) ** 0.75, math.cos(t))), ly - 0.012, lz + 0.128 * math.copysign(abs(math.sin(t)) ** 0.75, math.sin(t))) for t in np.linspace(0, 2 * math.pi, 37)[:-1]], 0.0075, "lamp_white", 8, True, up=(0, 1, 0)))
        ind.append(soft((sg * 1.10 - 0.035, ax - 0.46, 1.262), (sg * 1.10 + 0.035, ax - 0.30, 1.330), "lamp_amber", 0.03))
    # bumper: one deep sheet of bright steel, bent back at the ends, the plate and two lamps in it
    by = fy - 0.255; W = 1.235; X = np.linspace(-W, W, 25); fr = lambda x: by + 0.30 * max(0.0, (abs(x) - 0.80) / 0.435) ** 2
    prof = [(0.30, 0.035), (0.33, 0.0), (0.54, -0.012), (0.75, 0.0), (0.785, 0.030), (0.785, 0.065), (0.30, 0.065)]; o = solid([[(x, fr(x) + d, z) for z, d in prof] for x in X], "chrome", "bumper", 34)
    cut(o, [outward(prism(round_poly([(s * x0, z0), (s * x1, z0), (s * x1, z1), (s * x0, z1)][::s], 0.03, 4), "y", by - 0.2, by + 0.2, "black")) for s in (1, -1) for x0, x1, z0, z1 in ((0.56, 0.86, 0.46, 0.60),)]); K.shade(o, 34); b.append(o)
    for sg in (1, -1): head.append(soft((sg * 0.71 - 0.135, by + 0.018, 0.475), (sg * 0.71 + 0.135, by + 0.05, 0.585), "lamp_white", 0.018, levels=1)); ind.append(soft((sg * 1.02 - 0.05, fr(1.02) - 0.030, 0.505), (sg * 1.02 + 0.05, fr(1.02) + 0.03, 0.565), "lamp_amber", 0.02, levels=1)); b.append(box((sg * 0.42 - 0.05, by + 0.05, 0.50), (sg * 0.42 + 0.05, ax - 0.6, 0.78), "frame", 0.01)); b.append(cyl((sg * 0.36, by + 0.03, 0.36), (sg * 0.36, by - 0.03, 0.36), 0.028, "black", 14))
    b += plate(c, T, by - 0.020, 0.655); b += steps(c, H, T, "polished"); b += bell(H, T, c); return b, head, ind, lens


def plate(c, T, y, z): return [box((-0.27, y, z - 0.055), (0.27, y + 0.014, z + 0.055), "white", 0.004), T.text(c["plate"], "green", 0.074, (0, y - 0.0025, z), (90, 0, 0), 0.002, T.BOLD)]


def steps(c, H, T, m):
    """Round tanks below the doors with two treads each: the way up into the cab."""
    b = []; a, e = COWL + 0.36, min(H.back - 0.10, -1.30)
    for sg in (1, -1):
        x = sg * 0.905; b.append(cyl((x, a, 0.695), (x, e, 0.695), 0.305, m, 44, 0.035)); b += [cyl((x, y, 0.695), (x, y + 0.045, 0.695), 0.311, "satin", 44, 0.004) for y in (a + 0.24, (a + e) / 2 - 0.02, e - 0.28)]
        b += [box((min(sg * 1.02, sg * 1.245), a + 0.10, z), (max(sg * 1.02, sg * 1.245), a + 0.88, z + 0.018), "floor_metal", 0.004) for z in (0.50, 0.86)]; b += [box((sg * 1.235 - 0.006, a + y, 0.50), (sg * 1.235 + 0.006, a + y + 0.03, 0.87), "satin", 0.003) for y in (0.10, 0.85)]; b.append(cyl((sg * 1.03, e - 0.42, 0.965), (sg * 1.06, e - 0.42, 1.015), 0.050, "chrome", 18, 0.008))
    return b


def bell(H, T, c):
    """The post in the middle of a split windscreen, and bullets of amber along the roof."""
    b = []; F = H.front
    if c.get("split", True): b.append(tube([(0, F(0, z) - 0.012, z) for z in np.linspace(2.09, 3.0, 7)], 0.020, "seal", 10, flat=0.7, up=(1, 0, 0)))
    return b


def aero(c, H, T):
    """Titan 620."""
    ax = c["axle"]; fy = ax - 0.98; b, head, ind, lens = [], [], [], []
    t_, top, w = [0.0, 0.05, 0.14, 0.30, 0.50, 0.75, 1.0], [1.30, 1.42, 1.555, 1.72, 1.87, 1.995, 2.075], [0.98, 1.10, 1.185, 1.225, 1.235, 1.238, 1.240]; y_ = lambda t: fy + (COWL + 0.05 - fy) * t; tm = c.get("trim_metal", "gold")
    def loop(t, k=26):
        """Low and wide in front, a raised spine for the engine, the wheels under one skin."""
        W, Z = float(np.interp(t, t_, w)), float(np.interp(t, t_, top)); y = y_(t); sh = Z - 0.02 - 0.42 * math.sin(math.pi * min(1, 0.18 + t * 0.92)) ** 1.0 * (1 - 0.62 * t); sh = min(sh, Z - 0.03); pts = [(-W + 0.03, 0.66), (W - 0.03, 0.66), (W, 0.76), (W, sh - 0.16)]
        up = []
        for u in np.linspace(0, 1, k):
            a = u * math.pi; x = W * math.cos(a); s = abs(x) / W; g = 1 / (1 + math.exp((s - 0.62) * 13)); g0 = 1 / (1 + math.exp(-0.62 * 13)); z = sh + (Z - sh) * g / g0 - 0.155 * s ** 9 + 0.03 * (1 - s ** 2); up.append((x, z))
        pts += up[1:-1] + [(-W, sh - 0.16), (-W, 0.76)]; bow = lambda x: 0.30 * (1 - t) ** 3 * (abs(x) / W) ** 2.6; return [(x, y + bow(x), z) for x, z in pts]
    ts = sorted(set([0, 0.02, 0.05, 0.09, 0.14] + list(np.linspace(0.2, 1, 20)))); o = solid([loop(t) for t in ts], "paint", "nose", 48); fr = lambda x: fy + 0.30 * (abs(x) / 0.98) ** 2.6
    cut(o, cyl((-1.5, ax, R + 0.02), (1.5, ax, R + 0.02), 0.690, "seal", 48)); mouth = round_poly([(-0.52, 0.70), (0.52, 0.70), (0.66, 1.235), (-0.66, 1.235)], [0.08, 0.08, 0.06, 0.06], 6); lamp = lambda s: round_poly([(s * 0.735, 1.085), (s * 0.985, 0.985), (s * 1.02, 1.115), (s * 0.745, 1.215)][::s], 0.028, 5)
    cut(o, [outward(prism(mouth, "y", fy - 0.3, fy + 0.16, "black"))] + [outward(prism(lamp(s), "y", fy - 0.3, fy + 0.36, "gloss_black")) for s in (1, -1)]); S.apply(o, "BEVEL", width=0.007, segments=1, limit_method="ANGLE", angle_limit=1.0); K.shade(o, 40); b.append(o)
    # mouth: slats that dip to the middle, with gold on the edge
    for i in range(7):
        z = 0.785 + i * 0.066; e = 0.545 + 0.105 * (z - 0.72) / 0.5; P = [(x, fr(x) + 0.045, z - 0.055 * (1 - abs(x) / e)) for x in np.linspace(-e, e, 15)]; b.append(lay(tube(P, 0.023, "satin" if i % 2 == 0 else "plastic", 8, flat=0.5, up=(0, 0, 1)), (0, -0.4, 0)))
        if i % 2 == 0: b.append(lay(tube([(x, y - 0.024, q + 0.004) for x, y, q in P], 0.0042, tm, 6), (0, -0.6, 0)))
    b.append(lay(tube([(x, fr(x) - 0.004, z) for x, z in mouth], 0.013, "chrome", 10, True, up=(0, 1, 0)), (0, -0.6, 0)))
    b.append(T.text("ARO", "chrome", 0.175, (0, fy - 0.004, 1.325), (72, 0, 0), 0.020, T.HEAVY))
    for s in (1, -1):
        for i, x in enumerate((0.795, 0.875, 0.955)): y, z = fr(x) + 0.09, 1.120 - 0.045 * i; q = lathe([(0.055, 0.008), (0.040, 0.026), (0.0, 0.040), (-0.008, 0.041), (-0.008, 0.046), (0.05, 0.036)], "reflector", 6, "y"); place(q, (0, 0, 0), (0, 30, 0)); place(q, (s * x, y, z)); b.append(q); head.append(soft((s * x - 0.026, y - 0.012, z - 0.024), (s * x + 0.026, y + 0.015, z + 0.024), "lamp_white", 0.010, levels=1))
        head.append(tube(smooth_path([(s * 0.700, fr(0.70) - 0.006, 0.80), (s * 0.735, fr(0.735) - 0.004, 1.02), (s * 0.755, fr(0.755) + 0.012, 1.215), (s * 0.90, fr(0.90) + 0.026, 1.175), (s * 1.02, fr(1.02) + 0.050, 1.130)], 5), 0.0115, "lamp_white", 8, up=(0, 1, 0))); ind.append(tube([(s * x, fr(x) + 0.020 + 0.03 * (abs(x) - 0.75), z) for x, z in ((0.765, 1.060), (0.87, 1.012), (0.985, 0.958))], 0.012, "lamp_amber", 8, up=(0, 1, 0)))
        L = outward(prism(lamp(s), "y", 0.0, 0.006, "glass")); [setattr(v.co, "y", v.co.y + fr(v.co.x) + 0.022 + 0.05 * max(0, abs(v.co.x) - 0.75)) for v in L.data.vertices]; lens.append(L)
        def skin(y):                                                                                  # how wide the skin is at y, its corners being swept back
            Y = [y_(t) + 0.30 * (1 - t) ** 3 for t in np.linspace(0, 1, 60)]; return float(np.interp(y, Y, [np.interp(t, t_, w) for t in np.linspace(0, 1, 60)]))
        arch = tube([(s * (skin(ax + 0.697 * math.cos(t)) - 0.002), ax + 0.697 * math.cos(t), R + 0.02 + 0.697 * math.sin(t)) for t in np.linspace(0.12, math.pi - 0.30, 30)], 0.022, "plastic", 8, up=(1, 0, 0)); b.append(arch)
        # a gill behind the wheel with the name, a line of gold to the door
        gy = COWL - 0.52; b += [lay(place(box((-0.008, -0.013, 1.12), (0.008, 0.013, 1.40 - 0.03 * i), "gloss_black", 0.004), (s * 1.241, gy + i * 0.062, 0)), (s, 0, 0)) for i in range(5)]; 
        def wide(y, z):                                                                               # the skin at (y, z), read off its own sections
            p = [(abs(x), q) for x, _, q in loop((y - fy) / (COWL + 0.05 - fy)) if x > 0.5 and q > 0.70]; p.sort(key=lambda a: a[1]); return float(np.interp(z, [q for _, q in p], [x for x, _ in p])) + 0.007
        b.append(on_side(T.text(f"TITAN {c['model']}", tm, 0.090, (0, COWL - 0.36, 1.495), (90, 0, 90 * s), 0.010, T.HEAVY), s, wide)); b.append(lay(tube([(s * wide(y, 1.435), y, 1.435) for y in np.linspace(COWL - 0.66, COWL - 0.02, 8)], 0.006, tm, 6), (s, 0, 0)))
        # closed sides between the wheels: a skirt with a step let into it
        a, e = COWL + 0.05, H.back + 0.02; q = soft((s * 1.10, a, 0.36), (s * 1.245, e, 1.015), "paint", 0.035, levels=1) if s > 0 else soft((-1.245, a, 0.36), (-1.10, e, 1.015), "paint", 0.035, levels=1)
        cut(q, [box((min(s * 1.12, s * 1.4), a + 0.40, z), (max(s * 1.12, s * 1.4), a + 1.12, z + 0.19), "seal", 0) for z in (0.47, 0.76)]); K.shade(q, 34); b.append(q); b += [box((min(s * 1.12, s * 1.238), a + 0.41, z), (max(s * 1.12, s * 1.238), a + 1.11, z + 0.012), "floor_metal", 0.003) for z in (0.472, 0.762)]; b.append(tube([(s * 1.247, y, 0.415) for y in np.linspace(a + 0.05, e - 0.05, 7)], 0.0065, "glow", 6))
    # chin
    X = np.linspace(-1.17, 1.17, 27); b.append(solid([[(x, fy - 0.045 + 0.42 * (abs(x) / 1.17) ** 2.8 + d, z) for d, z in ((0.05, 0.27), (0.0, 0.31), (0.0, 0.50), (0.035, 0.655), (0.20, 0.655), (0.20, 0.27))] for x in X], c.get("bumper", "plastic"), "chin", 34)); b += plate(c, T, fy - 0.062, 0.415)
    b.append(box((-0.40, fy + 0.25, 0.62), (0.40, COWL, 1.0), "frame", 0.02)); b += bell(H, T, c); return b, head, ind, lens


def wheel_dress(style, front, dual):
    """What makes the wheels of a long nose its own: a bright cap and nut covers, or a smooth cover with slots."""
    h = 0.15; d = h * 0.55 if front else -h * 0.25; out = d + (0.055 if front else 0.13)
    if style == "bright": return [K_shade(lathe([(d + 0.004, 0.135), (out * 0.6 + d * 0.4, 0.128), (out + 0.03, 0.100), (out + 0.075, 0.052), (out + 0.092, 0.0)], "chrome", 30, closed=False), 50)] + [cyl((d + 0.012, 0.168 * math.cos(a), 0.168 * math.sin(a)), (d + 0.062, 0.168 * math.cos(a), 0.168 * math.sin(a)), 0.0165, "chrome", 10, 0.004, r1=0.010) for a in [2 * math.pi * (i + 0.5) / 10 for i in range(10)]]
    e = h * 0.80; o = K_shade(lathe([(e - 0.030, 0.268), (e, 0.262), (e + 0.012, 0.20), (e + 0.026, 0.09), (e + 0.030, 0.0)], "satin", 48, closed=False), 40); b = [o]
    for i in range(12): a = 2 * math.pi * i / 12; q = box((e + 0.004, 0.120, -0.011), (e + 0.021, 0.235, 0.011), "gloss_black", 0.004); place(q, (0, 0, 0), (math.degrees(a) + 0, 0, 0)); b.append(q)
    b.append(lathe([(e + 0.020, 0.080), (e + 0.036, 0.070), (e + 0.036, 0.0)], "gold", 28, closed=False)); b.append(lathe([(e - 0.006, 0.246), (e + 0.009, 0.246), (e + 0.009, 0.252), (e - 0.004, 0.252)], "gold", 48)); return b


def home(c, H, T, wi, roof_z, fl, bk):
    """The room behind the seats, which only a long nose has: lockers over the bed, a fridge beside it; "classic" is buttoned leather and wood with lamps of brass, "aero" a night sky of small lights."""
    b = []; old = c["nose"] == "classic"; wood = c.get("trim", "wood"); mt = "gold" if old else "satin"; z0, z1 = roof_z - 0.36, roof_z - 0.03
    b.append(soft((-wi + 0.02, bk - 0.40, z0), (wi - 0.02, bk - 0.02, z1), wood if old else "ivory", 0.025, levels=1))
    for i in range(4):
        x = -0.87 + i * 0.58; b.append(ring(round_poly([(x - 0.27, z0 + 0.04), (x + 0.27, z0 + 0.04), (x + 0.27, z1 - 0.04), (x - 0.27, z1 - 0.04)], 0.03, 4), 0.012, "y", bk - 0.408, bk - 0.396, mt)); b.append(tube([(x - 0.06, bk - 0.418, z0 + 0.085), (x + 0.06, bk - 0.418, z0 + 0.085)], 0.007, mt, 8))
    b.append(tube([(x, bk - 0.40, z0 - 0.004) for x in np.linspace(-wi + 0.1, wi - 0.1, 9)], 0.0045, "glow", 6, up=(0, 1, 0)))
    x0, x1, y0, y1 = -wi + 0.03, -wi + 0.45, bk - 1.02, bk - 0.68; b.append(soft((x0, y0, fl), (x1, y1, fl + 0.72), wood if old else "ivory", 0.02, levels=1)); b.append(box((x1 - 0.002, y0 + 0.03, fl + 0.06), (x1 + 0.010, y1 - 0.03, fl + 0.60), "steel" if old else "glass_black", 0.006)); b.append(tube([(x1 + 0.022, y0 + 0.07, fl + 0.30), (x1 + 0.022, y0 + 0.07, fl + 0.50)], 0.008, mt, 8)); b.append(box((x0, y0 - 0.01, fl + 0.72), (x1 + 0.02, y1 + 0.01, fl + 0.745), "wood" if old else "satin", 0.008))      # the fridge, a shelf on it
    b += [lathe([(-(fl + 0.745), 0.0), (-(fl + 0.745), 0.030), (-(fl + 0.845), 0.036), (-(fl + 0.845), 0.031), (-(fl + 0.76), 0.026), (-(fl + 0.76), 0.0)], m, 20, "z") for m in ("white", "gold")]; [place(o, (x0 + 0.14 + 0.12 * i, (y0 + y1) / 2, 0)) for i, o in enumerate(b[-2:])]; [outward(o) for o in b[-2:]]
    if old:                                                                                           # buttoned leather on the walls, two reading lamps
        for sg in (1, -1):
            P = soft((sg * wi - 0.03, bk - 0.62, fl + 0.62), (sg * wi + 0.03, bk - 0.05, z0 - 0.06), "glow_trim", 0.02, levels=1); b.append(P); b += [S.uv_ball((sg * (wi - 0.031), bk - 0.55 + 0.11 * i + 0.055 * (j % 2), fl + 0.70 + 0.10 * j), 0.0085, "gold", 5) for j in range(3) for i in range(5 - j % 2)]
            b.append(cyl((sg * (wi - 0.05), bk - 0.60, z0 - 0.12), (sg * (wi - 0.12), bk - 0.60, z0 - 0.16), 0.030, "gold", 16, 0.004, r1=0.045)); b.append(cyl((sg * (wi - 0.121), bk - 0.60, z0 - 0.1605), (sg * (wi - 0.124), bk - 0.60, z0 - 0.162), 0.038, "glow", 16))
    else:
        rnd = np.random.default_rng(620); b += [S.uv_ball((x, y, roof_z - 0.004), 0.0042 if i % 5 else 0.0075, "glow", 4) for i, (x, y) in enumerate(zip(rnd.uniform(-1.02, 1.02, 90), rnd.uniform(-2.75, bk - 0.45, 90)))]
    return b


def build(c, H, T): return (classic if c["nose"] == "classic" else aero)(c, H, T)
