"""The bodies behind the heads of tractor.py: a long frame on three axles with its king pin, support legs and lamps, and on it a container, a fuel tank, a flat board or the high open body of the northern roads.
`build(spec)` reads spec["trailer"]["kind"]: "box", "tank", "flat", "open". The place x = 0, y = 0 is the king pin, so the game hangs the file on the coupling plate as it is. What can be loaded and unloaded is a node of its
own ("load_<name>"), and so are the support legs ("legs"), which the game winds up. Blender axes: metres, front at -Y."""
from __future__ import annotations
import json, math, time
from pathlib import Path
import bpy, numpy as np
from . import core as K, pack, shapes as S
from .shapes import box, soft, cyl, tube, lathe, prism, ring, round_poly, place, smooth_path
from .tractor import BOLD, HEAVY, PLATE_Z, R, game, mirror, text, two

FRONT, END, DECK, W = -1.20, 11.20, 1.47, 1.245
AXLES, LEGS = (6.90, 8.21, 9.52), 2.45
LEG_LIFT = 0.42                                                                                      # how far the support legs are wound up for the road


def running_gear(c, end=END, deck=True):
    """The frame: two deep beams with a slim neck over the head, cross pieces, springs and axles, side guards, lamps, the plate."""
    b, brake, left, right, rev = [], [], [], [], []; z1 = DECK - 0.09
    for sg in (1, -1):
        o = [(FRONT + 0.02, z1), (end - 0.05, z1), (end - 0.05, z1 - 0.20), (9.95, z1 - 0.43), (3.05, z1 - 0.43), (2.02, z1 - 0.155), (FRONT + 0.02, z1 - 0.155)]; b.append(prism(o, "x", sg * 0.50 - 0.010, sg * 0.50 + 0.010, c.get("frame", "frame")))
        for a, e in zip(o, o[1:] + o[:1]): L = math.dist(a, e); b.append(tube([(sg * 0.50, a[0] + (e[0] - a[0]) * t, a[1] + (e[1] - a[1]) * t) for t in (0, 1)], 0.0125, c.get("frame", "frame"), 4)) if L < 0.3 else b.append(prism([(a[0], a[1]), (e[0], e[1]), (e[0], e[1] - 0.018), (a[0], a[1] - 0.018)] if abs(e[0] - a[0]) > 0.3 else [(a[0], a[1]), (e[0], e[1]), (e[0] + 0.02, e[1]), (a[0] + 0.02, a[1])], "x", sg * 0.50 - 0.075, sg * 0.50 + 0.075, c.get("frame", "frame")))
        if deck: b.append(box((sg * W - 0.035, FRONT, DECK - 0.13), (sg * W + 0.005, end, DECK), c.get("rave", "paint2"), 0.008)); b += [box((sg * W + 0.004, y, DECK - 0.095), (sg * W + 0.0075, y + 0.24, DECK - 0.045), "red" if i % 2 else "white", 0) for i, y in enumerate(np.arange(FRONT + 0.15, end - 0.3, 0.62))]; b += [soft((sg * W - 0.002, y - 0.035, DECK - 0.125), (sg * W + 0.018, y + 0.035, DECK - 0.100), "lamp_amber", 0.01, levels=1) for y in np.arange(0.2, end, 1.9)]
        for y in AXLES: b += S.leaf_spring(sg * 0.60, y, 0.66, 1.05); b += [box((sg * 0.60 - 0.035, y + q - 0.05, 0.72), (sg * 0.60 + 0.035, y + q + 0.05, z1 - 0.42), "frame", 0.01) for q in (-0.60, 0.60)]
        for z in (0.50, 0.74): b.append(box((sg * 1.20 - 0.014, 3.10, z), (sg * 1.20 + 0.014, 6.10, z + 0.11), "aluminium", 0.008))
        for y in (3.35, 4.65, 5.85): b.append(box((sg * 1.17 - 0.02, y, 0.48), (sg * 1.17 + 0.02, y + 0.05, z1 - 0.02), "frame", 0.005))
        for y in (AXLES[0] - 0.66, AXLES[-1] + 0.70): b.append(box((sg * 0.98 - 0.26, y - 0.007, 0.22), (sg * 0.98 + 0.26, y + 0.007, 0.98), "rubber", 0))
        b.append(text("ARO", "white", 0.15, (sg * 0.98, AXLES[-1] + 0.711, 0.46), (90, 0, 180), 0.002, HEAVY)); v = []; arc = [(y, 1.16) for y in np.linspace(AXLES[0] - 0.62, AXLES[-1] + 0.66, 14)]
        for y, z in arc: v += [(sg * 0.72, y, z), (sg * 1.24, y, z), (sg * 1.245, y, z - 0.05)]
        b.append(S.obj("wing", v, [q for i in range(len(arc) - 1) for q in ((3 * i, 3 * i + 1, 3 * i + 4, 3 * i + 3), (3 * i + 1, 3 * i + 2, 3 * i + 5, 3 * i + 4))], "plastic", 50))
        # legs: the outer tubes and their braces stay, the inner tubes with the feet are the node "legs"
        b.append(box((sg * 0.80 - 0.062, LEGS - 0.062, 0.62), (sg * 0.80 + 0.062, LEGS + 0.062, z1), "frame", 0.01)); b.append(tube([(sg * 0.80, LEGS + 0.05, 0.74), (sg * 0.55, LEGS + 0.72, z1 - 0.30)], 0.022, "frame", 6))
        # rear lamps
        x = sg * 0.88; z = 0.93; e = end - 0.02; b.append(box((x - 0.30, e - 0.09, z - 0.085), (x + 0.30, e, z + 0.085), "black", 0.014)); f0, f1 = e - 0.012, e + 0.014
        brake.append(box((x + sg * 0.03 - 0.125, f0, z - 0.06), (x + sg * 0.03 + 0.125, f1, z + 0.06), "lamp_red", 0.01)); (left if sg > 0 else right).append(box((x + sg * 0.225 - 0.055, f0, z - 0.06), (x + sg * 0.225 + 0.055, f1, z + 0.06), "lamp_amber", 0.01)); rev.append(box((x - sg * 0.20 - 0.055, f0, z - 0.06), (x - sg * 0.20 + 0.055, f1, z + 0.06), "lamp_white", 0.01)); b.append(box((x - 0.05, e - 0.12, z), (x + 0.05, e - 0.06, z1 + 0.02), "frame", 0.005))
        brake.append(box((sg * 1.13 - 0.05, e - 0.01, DECK - 0.105), (sg * 1.13 + 0.05, e + 0.012, DECK - 0.04), "lamp_red", 0.006))
    n = int((end - FRONT) / 0.56)
    for i in range(n + 1): y = FRONT + 0.03 + (end - FRONT - 0.12) * i / n; b.append(box((-W + 0.03, y - 0.03, z1), (W - 0.03, y + 0.03, DECK - 0.02), "frame", 0.004)) if deck else b.append(box((-0.50, y - 0.03, z1 - 0.10), (0.50, y + 0.03, z1 - 0.03), "frame", 0.004))
    b.append(box((-0.50, FRONT + 0.03, PLATE_Z + 0.004), (0.50, 0.95, PLATE_Z + 0.022), "grease", 0.004)); b.append(lathe([(-0.085, 0.0), (-0.085, 0.036), (-0.062, 0.036), (-0.056, 0.026), (-0.028, 0.026), (-0.022, 0.044), (0.0, 0.044)], "steel", 20, "z", closed=False)); place(b[-1], (0, 0, PLATE_Z + 0.004))
    b.append(box((-0.80, LEGS - 0.03, 0.80), (0.80, LEGS + 0.03, 0.87), "frame", 0.006)); b.append(tube(smooth_path([(-0.80, LEGS, 1.02), (-1.12, LEGS, 1.02), (-1.14, LEGS, 0.98), (-1.14, LEGS, 0.80), (-1.22, LEGS, 0.79)], 4), 0.012, "satin", 8))
    for y in AXLES: b.append(cyl((-0.90, y, R), (0.90, y, R), 0.075, "frame", 16)); b += [cyl((sg * 0.40, y - 0.26, 0.60), (sg * 0.40, y - 0.12, 0.60), 0.085, "frame", 16) for sg in (1, -1)]
    # air bottles, tool box, the spare wheel in its basket
    b += [cyl((x, 5.35, 0.90), (x, 6.05, 0.90), 0.12, "satin", 24, 0.03) for x in (-0.22, 0.10)]; b.append(box((-1.18, 3.35, 0.55), (-0.62, 4.15, 0.98), "plastic", 0.02)); b += [box((-1.186, 3.43, 0.60), (-1.176, 4.07, 0.93), "black", 0.004), box((-1.195, 3.72, 0.80), (-1.182, 3.79, 0.85), "satin", 0.003)]
    for q in S.truck_wheel(R, 0.28, 1, face="rim_dark")[:3]: place(q, (0, 0, 0), (0, 90, 0)); place(q, (0.36, 4.55, 0.72)); b.append(q)
    b += [tube([(x, 3.95, 1.0), (x, 4.0, 0.55), (x, 5.1, 0.55), (x, 5.15, 1.0)], 0.016, "frame", 6) for x in (0.05, 0.67)]
    # the bar at the back, the plate, a pair of clearance lamps
    b.append(box((-1.18, end - 0.16, 0.50), (1.18, end - 0.08, 0.63), "aluminium", 0.012)); b += [box((-1.18 + i * 0.236, end - 0.083, 0.505), (-1.18 + i * 0.236 + 0.118, end - 0.076, 0.625), "red", 0) for i in range(10)]; b += [box((x - 0.035, end - 0.24, 0.55), (x + 0.035, end - 0.15, 1.12), "frame", 0.005) for x in (-0.45, 0.45)]
    b.append(box((-W, end - 0.10, DECK - 0.15), (W, end - 0.02, DECK), c.get("rave", "paint2"), 0.01)); b += [box((-0.27, end - 0.022, 0.87), (0.27, end - 0.010, 0.985), "white", 0.004), text(c.get("plate", "ARO-214 XA"), "green", 0.074, (0, end - 0.0075, 0.927), (90, 0, 180), 0.002, BOLD), box((-0.03, end - 0.10, 0.90), (0.03, end - 0.03, DECK - 0.1), "frame", 0.004)]
    # the plugs of the air lines at the front
    b.append(box((-0.32, FRONT - 0.012, DECK - 0.115), (0.32, FRONT + 0.03, DECK - 0.015), "black", 0.006)); b += [cyl((x, FRONT - 0.055, DECK - 0.065), (x, FRONT, DECK - 0.065), 0.024, m, 14) for x, m in ((-0.22, "red"), (0.0, "black"), (0.22, "yellow"))]
    legs = []
    for sg in (1, -1): legs += [box((sg * 0.80 - 0.047, LEGS - 0.047, 0.05), (sg * 0.80 + 0.047, LEGS + 0.047, 0.95), "satin", 0.006), box((sg * 0.80 - 0.17, LEGS - 0.15, 0.0), (sg * 0.80 + 0.17, LEGS + 0.15, 0.030), "frame", 0.006), prism([(LEGS - 0.12, 0.030), (LEGS + 0.12, 0.030), (LEGS + 0.05, 0.13), (LEGS - 0.05, 0.13)], "x", sg * 0.80 - 0.06, sg * 0.80 + 0.06, "frame")]
    return b, legs, brake, left, right, rev


def boards(y0, y1, m="plank"):
    """A floor of long planks, each a little different."""
    b = [box((-W + 0.04, y0, DECK - 0.022), (W - 0.04, y1, DECK - 0.012), "frame", 0)]; n = 9; w = (2 * W - 0.09) / n
    for i in range(n): x = -W + 0.045 + i * w; b.append(box((x + 0.004, y0 + 0.01, DECK - 0.012), (x + w - 0.004, y1 - 0.01, DECK + 0.004 + 0.002 * (i % 3)), m if i % 2 else m + "2", 0.003, 1))
    return b


def headboard(c, h, m="paint"):
    b = [box((-W, FRONT - 0.01, DECK - 0.02), (W, FRONT + 0.05, DECK + h), m, 0.012)]; b += [box((x - 0.035, FRONT + 0.05, DECK), (x + 0.035, FRONT + 0.12, DECK + h), "frame", 0.008) for x in np.linspace(-W + 0.05, W - 0.05, 5)]
    b.append(text("ARO", "paint2", 0.42, (0, FRONT - 0.012, DECK + h * 0.5), (90, 0, 0), 0.006, HEAVY)); return b


def straps(y, x, z, m="belt", low=DECK - 0.06):
    """A lashing belt over a load `x` wide and `z` high, with its ratchet."""
    r = 0.10; p = smooth_path([(-W - 0.012, y, low), (-x - 0.015, y, DECK + 0.25), (-x - 0.012, y, z - r), (-x + r, y, z + 0.004), (0, y, z + 0.012), (x - r, y, z + 0.004), (x + 0.012, y, z - r), (x + 0.015, y, DECK + 0.25), (W + 0.012, y, low)], 5); return [tube(p, 0.030, m, 6, flat=0.10, up=(0, 1, 0)), box((W - 0.01, y - 0.035, DECK + 0.02), (W + 0.035, y + 0.035, DECK + 0.13), "satin", 0.008)]


def flat(c):
    """The long board: planks, a head board, stakes at the sides. It takes pipes, bags of cement, or a sea container set down by a crane."""
    b = boards(FRONT + 0.05, END - 0.09) + headboard(c, 1.25)
    for sg in (1, -1): b += [box((sg * W + 0.002, y - 0.05, DECK - 0.125), (sg * W + 0.030, y + 0.05, DECK - 0.012), "frame", 0.006) for y in np.arange(-0.6, END, 0.95)]; b.append(tube([(sg * (W + 0.034), y, DECK - 0.115) for y in np.linspace(FRONT + 0.1, END - 0.15, 14)], 0.009, "satin", 6))
    pipes, r = [], 0.285
    for row, n in enumerate((4, 3, 2)):
        for i in range(n): x = (i - (n - 1) / 2) * (2 * r + 0.012); z = DECK + 0.10 + r + row * (r * 1.752); d = 0.04 * ((i * 7 + row * 3) % 5 - 2); o = lathe([(0.0, r - 0.022), (0.0, r), (11.55, r), (11.55, r - 0.022)], "steel_pipe" if (i + row) % 3 else "steel_pipe2", 36, "y"); place(o, (x, -0.80 + d, z)); pipes.append(o); pipes.append(place(lathe([(-0.004, r + 0.002), (0.10, r + 0.002)], "blue", 36, "y", closed=False), (x, -0.80 + d, z)))
    for y in np.linspace(0.2, 10.0, 5): pipes.append(box((-W + 0.05, y - 0.05, DECK), (W - 0.05, y + 0.05, DECK + 0.10), "plank", 0.006)); pipes += [prism([(sg * 1.185, DECK + 0.10), (sg * 1.215, DECK + 0.10), (sg * 1.215, DECK + 0.95), (sg * 1.185, DECK + 0.95)][::sg], "y", y + 0.25, y + 0.33, "frame") for sg in (1, -1)]
    top = DECK + 0.10 + 2 * r + 2 * r * 1.752
    for y in (1.0, 3.8, 6.6, 9.4): pipes.append(tube(smooth_path([(-W - 0.012, y, DECK - 0.06), (-1.16, y, DECK + 0.40), (-0.92, y, DECK + 0.92), (-0.60, y, top - 0.12), (-0.25, y, top + 0.01), (0.25, y, top + 0.01), (0.60, y, top - 0.12), (0.92, y, DECK + 0.92), (1.16, y, DECK + 0.40), (W + 0.012, y, DECK - 0.06)], 5), 0.030, "yellow", 6, flat=0.10, up=(0, 1, 0)))
    bags = []; rng = np.random.default_rng(5)
    for k, y in enumerate(np.arange(-0.95, 9.7, 1.32)):                                              # pallets of cement, two abreast
        for sg in (1, -1):
            x = sg * 0.60; bags += [box((x - 0.56, y + q, DECK + 0.005), (x + 0.56, y + q + 0.10, DECK + 0.10), "plank", 0.004, 1) for q in (0.02, 0.53, 1.04)]; bags.append(box((x - 0.57, y, DECK + 0.10), (x + 0.57, y + 1.18, DECK + 0.125), "plank2", 0.003, 1))
            for lay in range(6):
                z = DECK + 0.125 + lay * 0.132; cells = [(-0.28, 0.20), (0.28, 0.20), (-0.28, 0.59), (0.28, 0.59), (-0.28, 0.98), (0.28, 0.98)] if lay % 2 == 0 else [(-0.375, 0.30), (0.0, 0.30), (0.375, 0.30), (-0.375, 0.88), (0.0, 0.88), (0.375, 0.88)]; h = (0.275, 0.19) if lay % 2 == 0 else (0.182, 0.285)
                for cx, cy in cells: d = rng.uniform(-0.012, 0.012, 2); bags.append(box((x + cx - h[0] + d[0], y + cy - h[1] + d[1], z), (x + cx + h[0] + d[0], y + cy + h[1] + d[1], z + 0.128), "cement" if rng.random() < 0.7 else "cement2", 0.040, 1))
    for y in np.arange(-0.36, 9.9, 1.32): bags += straps(y, 1.17, DECK + 0.93, "blue")
    grey = sea_box(dict(c, company="ARO LINE", motto="LAGOS   PORT HARCOURT   THE WORLD", code="AROU 560620 4"), "box_grey", 0.16, DECK + 0.03)      # what a crane sets down here in a port
    grey += [box((sg * 1.14 - 0.07, y - 0.075, DECK), (sg * 1.14 + 0.07, y + 0.075, DECK + 0.03), "satin", 0.008) for sg in (1, -1) for y in (FRONT + 0.30, END - 0.30)]
    return b, {"load_pipes": pipes, "load_cement": bags, "load_container": grey}


def sea_box(c, P="paint", shift=0.0, z0=DECK + 0.01):
    """A forty foot sea container in the colour `P`; its doors are at the back."""
    q = []; w, y0, y1, top = 1.219, FRONT - 0.01 + shift, FRONT + 12.182 + shift, z0 + 2.70; n = 43; L = y1 - y0 - 0.26; T = c.get("letters", "white")
    for sg in (1, -1):
        v = []; pts = [(y0 + 0.13 + L * (i + t) / n, d) for i in range(n) for t, d in ((0.0, 0.0), (0.20, 0.0), (0.40, 0.036), (0.80, 0.036))] + [(y1 - 0.13, 0.0)]
        for y, d in pts: v += [(sg * (w - 0.046 + d), y, z) for z in (z0 + 0.15, (z0 + top) / 2, top - 0.09)]
        q.append(S.obj("ribs", v, [(3 * i + j, 3 * i + 3 + j, 3 * i + 4 + j, 3 * i + 1 + j) for i in range(len(pts) - 1) for j in (0, 1)], P, 25)); X = sg * (w - 0.025); q += [box((X - 0.025, y0, z0), (X + 0.025, y1, z0 + 0.155), P, 0.006), box((X - 0.025, y0, top - 0.095), (X + 0.025, y1, top), P, 0.006)]
        for y, s in ((y0, 1), (y1, -1)): a, e = sorted((y, y + s * 0.14)); X = sg * (w - 0.065); q.append(box((X - 0.065, a, z0), (X + 0.065, e, top), P, 0.008)); a, e = sorted((y - s * 0.004, y + s * 0.178)); q += [box((sg * (w - 0.079) - 0.086, a, z - 0.06), (sg * (w - 0.079) + 0.086, e, z + 0.06), "steel", 0.012) for z in (z0 + 0.056, top - 0.052)]
        rz = (90, 0, 90 if sg > 0 else -90); X = sg * (w - 0.004); q.append(text(c.get("company", "ARO LINE"), T, 1.02, (X, (y0 + y1) / 2 + 0.2, z0 + 1.48), rz, 0.008, HEAVY)); q.append(text(c.get("motto", "ELECTRONICS   KEEP DRY   HANDLE WITH CARE"), T, 0.235, (X, (y0 + y1) / 2 + 0.2, z0 + 0.62), rz, 0.006, BOLD)); q.append(text(c.get("code", "AROU 440460 8"), T, 0.17, (X, y1 - 1.25 if sg > 0 else y1 - 1.25, top - 0.30), rz, 0.005, BOLD))
        g = "gold"; q += [box((X - 0.004, (y0 + y1) / 2 - 3.0, z0 + z), (X + 0.004, (y0 + y1) / 2 + 3.4, z0 + z + 0.035), g, 0) for z in (0.88, 2.10)]
    q += [box((-w + 0.05, y0 + 0.03, z0 + 0.10), (w - 0.05, y0 + 0.06, top - 0.03), P, 0), box((-w + 0.05, y0 + 0.05, z0 + 0.02), (w - 0.05, y1 - 0.05, z0 + 0.06), "frame", 0)]; v = []; pts = [(y0 + 0.13 + L * (i + t) / 40, d) for i in range(40) for t, d in ((0.0, 0.0), (0.25, 0.0), (0.5, 0.020), (0.75, 0.020))] + [(y1 - 0.13, 0.0)]
    for y, d in pts: v += [(-w + 0.05, y, top - 0.028 + d), (w - 0.05, y, top - 0.028 + d)]
    q.append(S.obj("roof", v, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(pts) - 1)], P, 25)); q += [box((x - 0.038, y0 - 0.002, z0 + 0.17), (x + 0.038, y0 + 0.04, top - 0.11), P, 0.012) for x in np.linspace(-1.04, 1.04, 13)]
    for sg in (1, -1):
        q.append(box((sg * 0.55 - 0.53, y1 - 0.035, z0 + 0.10), (sg * 0.55 + 0.53, y1, top - 0.10), P, 0.006)); q += [box((sg * 0.55 - 0.47, y1 - 0.002, z), (sg * 0.55 + 0.47, y1 + 0.016, z + 0.16), P, 0.012) for z in np.arange(z0 + 0.26, top - 0.35, 0.36)]
        for x in (0.28, 0.80): q.append(cyl((sg * x, y1 + 0.040, z0 + 0.04), (sg * x, y1 + 0.040, top - 0.03), 0.018, "steel", 10)); q += [box((sg * x - 0.045, y1, z - 0.04), (sg * x + 0.045, y1 + 0.056, z + 0.04), "steel", 0.008) for z in (z0 + 0.10, z0 + 0.75, z0 + 1.65, top - 0.10)]; q.append(tube([(sg * x, y1 + 0.055, z0 + 0.98), (sg * (x - 0.05), y1 + 0.060, z0 + 0.98), (sg * (x - 0.24), y1 + 0.050, z0 + 0.96)], 0.013, "steel", 8, flat=0.6))
    q.append(text(c.get("code", "AROU 440460 8"), T, 0.125, (-0.55, y1 + 0.019, top - 0.42), (90, 0, 180), 0.004, BOLD)); q.append(text("ARO", T, 0.34, (0.55, y1 + 0.019, top - 0.62), (90, 0, 180), 0.004, HEAVY)); return q


def container(c):
    """A bare frame with its locks, and a forty foot sea container on it."""
    b = []
    for y in (FRONT + 0.06, 2.6, 5.0, END - 0.28): b.append(box((-1.21, y - 0.09, DECK - 0.155), (1.21, y + 0.09, DECK - 0.01), "paint2", 0.012)); b += [box((sg * 1.14 - 0.07, y - 0.075, DECK - 0.01), (sg * 1.14 + 0.07, y + 0.075, DECK + 0.028), "satin", 0.012) for sg in (1, -1)]
    return b, {"load_box": sea_box(c)}


def tank(c):
    """A petrol tank of forty five thousand litres: polished shell, four man holes under a walkway with a rail, valves in the middle, hoses in tubes along the sides, the warnings the law asks for."""
    b = []; a, h, zc = 1.215, 0.90, 2.40; y0, y1 = FRONT + 0.02, END - 0.10; n = 56; ring_ = lambda k, d=0.0: [((a * k + d) * np.sign(math.cos(t)) * abs(math.cos(t)) ** 0.86, zc + (h * k + d) * np.sign(math.sin(t)) * abs(math.sin(t)) ** 0.86) for t in np.linspace(0, 2 * math.pi, n + 1)[:-1]]
    prof = [(0.0, 0.30), (0.012, 0.62), (0.055, 0.86), (0.13, 0.965), (0.22, 1.0)]; Y = [(y0 + d, k) for d, k in prof] + [(y, 1.0) for y in np.linspace(y0 + 0.9, y1 - 0.9, 12)] + [(y1 - d, k) for d, k in prof[::-1]]; v = [(x, y, z) for y, k in Y for x, z in ring_(k)]
    f = [tuple(range(n)), tuple((len(Y) - 1) * n + i for i in range(n))[::-1]] + [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(len(Y) - 1) for i in range(n)]; b.append(S.obj("shell", v, f, c.get("shell", "polished"), 40))
    for y in (y0 + 0.23, *np.linspace(y0 + 1.75, y1 - 1.75, 6), y1 - 0.23): b.append(tube([(x, y, z) for x, z in ring_(1.0, 0.003)], 0.016, "satin", 6, True, flat=1.6, up=(0, 1, 0)))
    def band(z0_, z1_, m, d=0.004, ya=y0 + 0.26, yb=y1 - 0.26):                                       # a painted band along the flank
        o = []
        for sg in (1, -1):
            Q = [((a + d) * abs(math.cos(t)) ** 0.86, zc + (h + d) * np.sign(math.sin(t)) * abs(math.sin(t)) ** 0.86) for t in np.linspace(math.asin(max(-1, (z0_ - zc) / h)) , math.asin(min(1, (z1_ - zc) / h)), 7)]; vv = [(sg * x, y, z) for y in np.linspace(ya, yb, 9) for x, z in Q]; k = len(Q); g = S.obj("band", vv, [(j * k + i, j * k + i + 1, (j + 1) * k + i + 1, (j + 1) * k + i) for j in range(8) for i in range(k - 1)], m, 60)
            if sum(p.normal.x * sg * p.area for p in g.data.polygons) < 0: g.data.flip_normals()
            o.append(g)
        return o
    b += band(2.06, 2.66, "paint"); b += band(2.70, 2.76, "paint2"); b += band(1.96, 2.02, "paint2")
    side = lambda z: a * abs(1 - (abs(z - zc) / h) ** (2 / 0.86)) ** 0.43
    for sg in (1, -1):
        rz = (90, 0, 90 if sg > 0 else -90); X = sg * (a + 0.006); b.append(text("ARO PETROLEUM", "white", 0.44, (X, 4.6, 2.355), rz, 0.004, HEAVY)); b += [box((X - 0.004, y - 0.26, 2.10), (X + 0.006, y + 0.26, 2.62), "orange", 0.004) for y in (9.55, -0.10)]
        for y in (9.55, -0.10): b += [text("DANGER", "black", 0.105, (X + sg * 0.007, y, 2.50), rz, 0.002, HEAVY), text("PETROL", "black", 0.105, (X + sg * 0.007, y, 2.36), rz, 0.002, HEAVY), text("NO SMOKING", "black", 0.066, (X + sg * 0.007, y, 2.22), rz, 0.002, HEAVY)]
        # hose tubes, saddles
        b += [cyl((sg * 1.06, 3.2, 1.30), (sg * 1.06, 9.2, 1.30), 0.095, "aluminium", 18, 0.01), cyl((sg * 1.06, 3.19, 1.30), (sg * 1.06, 3.14, 1.30), 0.100, "red", 18, 0.01)]; b += [box((sg * 0.62 - 0.16, y - 0.05, DECK - 0.10), (sg * 0.62 + 0.16, y + 0.05, 1.80), "paint2", 0.012) for y in (0.1, 2.3, 4.6, 6.9, 9.4)]
        b.append(tube([(sg * 0.43, y, zc + h + 0.13) for y in np.linspace(y0 + 0.7, y1 - 0.7, 10)], 0.020, "satin", 8)); b += [cyl((sg * 0.43, y, zc + h - 0.09), (sg * 0.43, y, zc + h + 0.13), 0.014, "satin", 8) for y in np.linspace(y0 + 0.7, y1 - 0.7, 9)]
    zt = zc + h; b.append(box((-0.40, y0 + 0.5, zt + 0.005), (0.40, y1 - 0.5, zt + 0.030), "floor_metal", 0.004)); b += [box((-0.40, y, zt + 0.030), (0.40, y + 0.020, zt + 0.038), "aluminium", 0) for y in np.arange(y0 + 0.6, y1 - 0.55, 0.20)]
    for y in (1.0, 3.6, 6.2, 8.8): b += [place(lathe([(0, 0.0), (0.0, 0.30), (0.10, 0.30), (0.10, 0.27), (0.125, 0.25), (0.135, 0.0)], "aluminium", 28, "z", closed=False), (0, y, zt)), tube([(-0.12, y, zt + 0.14), (-0.12, y, zt + 0.19), (0.12, y, zt + 0.19), (0.12, y, zt + 0.14)], 0.011, "satin", 6)] + [cyl((0.27 * math.cos(t), y + 0.27 * math.sin(t), zt + 0.09), (0.27 * math.cos(t), y + 0.27 * math.sin(t), zt + 0.135), 0.020, "satin", 8) for t in np.linspace(0, 2 * math.pi, 7)[:-1]]
    # the rail that folds up on one side, the ladder at the back
    b += [cyl((-0.46, y, zt - 0.04), (-0.46, y, zt + 0.86), 0.017, "yellow", 8) for y in np.linspace(y0 + 0.7, y1 - 0.7, 8)]; b += [tube([(-0.46, y0 + 0.7, zt + z), (-0.46, y1 - 0.7, zt + z)], 0.017, "yellow", 8) for z in (0.45, 0.86)]
    for sg in (1, -1): b.append(tube(smooth_path([(-0.55 + sg * 0.19, y1 + 0.10, 1.22), (-0.55 + sg * 0.19, y1 + 0.10, zt - 0.30), (-0.55 + sg * 0.19, y1 + 0.02, zt + 0.02), (-0.55 + sg * 0.19, y1 - 0.40, zt + 0.06)], 6), 0.018, "satin", 8))
    b += [cyl((-0.74, y1 + 0.10, z), (-0.36, y1 + 0.10, z), 0.013, "satin", 8) for z in np.arange(1.32, zt - 0.25, 0.28)]
    # the valves, on the pavement side: a cabinet with four outlets, their caps and levers
    b.append(box((-1.20, 5.00, 0.92), (-0.55, 6.60, 1.36), "paint2", 0.015)); b.append(box((-1.215, 5.06, 0.97), (-1.200, 6.54, 1.31), "black", 0.004))
    for i, y in enumerate((5.25, 5.62, 5.99, 6.36)): b += [cyl((-1.20, y, 1.10), (-1.275, y, 1.10), 0.068, "satin", 20, 0.008), cyl((-1.275, y, 1.10), (-1.295, y, 1.10), 0.076, ("red", "green", "blue", "yellow")[i], 20, 0.006), tube([(-1.24, y, 1.18), (-1.255, y + 0.02, 1.265)], 0.010, "red", 6)]
    b += [box((-0.36, y1 + 0.020, 2.02), (0.40, y1 + 0.032, 2.34), "orange", 0.004), text("DANGER PETROL", "black", 0.080, (0.02, y1 + 0.035, 2.24), (90, 0, 180), 0.002, HEAVY), text("KEEP YOUR DISTANCE", "black", 0.058, (0.02, y1 + 0.035, 2.12), (90, 0, 180), 0.002, HEAVY), text("ARO", "paint", 0.36, (0.02, y1 + 0.012, 2.68), (90, 0, 180), 0.004, HEAVY)]
    b += [cyl((x, 0.15, 1.24), (x, 0.15, 1.46), 0.075, "red", 16, 0.02) for x in (1.10,)]; return b, {}


def open_body(c):
    """The high open body that carries onions, yam, grain and cattle from the north: steel below, open rails above, painted by hand in strong colours, its load roped under a tarpaulin, a good word at the back."""
    b = boards(FRONT + 0.05, END - 0.09); zs, zt = DECK + 0.98, DECK + 1.98; y0, y1 = FRONT, END - 0.06; n = 18; Y = np.linspace(y0 + 0.05, y1 - 0.05, n + 1); COL = c.get("panels", ["paint", "paint2"]); ORN = c.get("ornament", ["yellow", "red", "white", "green"])
    for sg in (1, -1):
        X = sg * (W - 0.03); q = lambda y_a, y_b, z_a, z_b, m, t0, t1, bev=0.0: box((min(X + sg * t0, X + sg * t1), y_a, z_a), (max(X + sg * t0, X + sg * t1), y_b, z_b), m, bev)
        for i in range(n): b.append(q(Y[i], Y[i + 1], DECK, zs, COL[(i // 3) % len(COL)], -0.012, 0.0))
        for i, y in enumerate(Y): b.append(q(y - 0.038, y + 0.038, DECK - 0.10, zt + 0.02, "paint2" if i % 3 == 0 else "paint", 0.0, 0.058, 0.008))
        for z, h, m in ((DECK + 0.02, 0.07, "paint2"), (zs - 0.04, 0.09, "paint2"), (zs + 0.27, 0.06, "yellow"), (zs + 0.52, 0.06, "white"), (zs + 0.77, 0.06, "yellow"), (zt - 0.04, 0.10, "paint2")): b.append(q(y0, y1, z, z + h, m, -0.022, 0.022, 0.008))
        for i in range(n):                                                                            # ornament in each field: diamonds, triangles, a sun
            ya, yb = Y[i] + 0.055, Y[i + 1] - 0.055; ym, zm = (ya + yb) / 2, DECK + 0.545; rw, rh = (yb - ya) / 2, 0.33; Q = lambda pts, m, d: b.append(prism([(ym + u * rw, zm + w * rh) for u, w in pts][::sg], "x", *sorted((X + sg * 0.0005, X + sg * d)), m))
            k = i % 3
            if k == 1: Q([(-0.95, 0), (0, -0.95), (0.95, 0), (0, 0.95)], ORN[(i // 3) % 4], 0.0035); Q([(-0.62, 0), (0, -0.62), (0.62, 0), (0, 0.62)], COL[(i // 3) % len(COL)], 0.0060); Q([(-0.34, 0), (0, -0.34), (0.34, 0), (0, 0.34)], ORN[(i // 3 + 1) % 4], 0.0085)
            else:
                for j in range(3): e = -0.95 + j * 0.65; Q([(e, -0.90), (e + 0.60, -0.90), (e + 0.30, -0.30)], ORN[(i + j) % 4], 0.0035); Q([(e, 0.90), (e + 0.30, 0.30), (e + 0.60, 0.90)], ORN[(i + j + 1) % 4], 0.0035)
        rz = (90, 0, 90 if sg > 0 else -90); P = X + sg * 0.064; b.append(q(2.75, 7.25, zs + 0.30, zs + 0.80, "board", 0.058, 0.066)); b += [q(2.75, 7.25, z, z + 0.026, "yellow", 0.058, 0.072) for z in (zs + 0.30, zs + 0.774)]; b.append(text(c.get("side_text", "KANO TO LAGOS"), "white", 0.40, (P + sg * 0.003, 5.0, zs + 0.55), rz, 0.006, HEAVY))
        b += [tube(smooth_path([(X + sg * 0.03, y, DECK - 0.04), (X + sg * 0.075, y, DECK - 0.07), (X + sg * 0.075, y, DECK - 0.11), (X + sg * 0.02, y, DECK - 0.115)], 4), 0.009, "satin", 6) for y in np.arange(-0.6, END, 0.95)]
    b.append(box((-W, y0 - 0.01, DECK - 0.02), (W, y0 + 0.05, zt + 0.32), "paint", 0.012)); b += [box((-W, y0 - 0.022, z), (W, y0 - 0.008, z + 0.05), "yellow", 0.004) for z in (DECK + 0.6, zt + 0.02, zt + 0.25)]; b.append(text("ARO", "yellow", 0.50, (0, y0 - 0.014, DECK + 1.30), (90, 0, 0), 0.006, HEAVY))
    # the back: two doors, painted, with their bars and a good word
    for sg in (1, -1):
        b.append(box((sg * 0.61 - 0.595, y1 - 0.02, DECK + 0.02), (sg * 0.61 + 0.595, y1 + 0.02, zt + 0.02), "paint", 0.008)); x = sg * 0.61; b += [box((x - 0.52, y1 + 0.02, DECK + 0.10), (x + 0.52, y1 + 0.0235, DECK + 0.98), "paint2", 0)]
        for k, m in ((0.95, "yellow"), (0.72, "red"), (0.50, "white"), (0.28, "green")): e = 0.0245 + 0.002 * (1 - k); b.append(prism([(x + 0.50 * k * u, DECK + 0.54 + 0.42 * k * w) for u, w in ((-1, 0), (0, -1), (1, 0), (0, 1))], "y", y1 + 0.02, y1 + e, m))
        b += [cyl((sg * x_, y1 + 0.055, DECK + 0.0), (sg * x_, y1 + 0.055, zt), 0.018, "satin", 10) for x_ in (0.10,)]; b += [box((sg * (W - 0.13), y1 + 0.018, z), (sg * (W + 0.0), y1 + 0.040, z + 0.07), "frame", 0.005) if sg > 0 else box((-W, y1 + 0.018, z), (-W + 0.13, y1 + 0.040, z + 0.07), "frame", 0.005) for z in (DECK + 0.2, DECK + 1.05, zt - 0.2)]
    b += [box((-1.17, y1 + 0.02, DECK + 1.12), (1.17, y1 + 0.026, zt - 0.10), "yellow", 0.003), text(c.get("back_text", ["SLOW BUT SURE", ""])[0], "red", 0.235, (0, y1 + 0.028, DECK + 1.63), (90, 0, 180), 0.004, HEAVY), text(c.get("back_text", ["", "SAI HAKURI"])[1], "green", 0.235, (0, y1 + 0.028, DECK + 1.32), (90, 0, 180), 0.004, HEAVY)]
    # sacks behind the rails, the tarpaulin over them, the ropes
    q = []; rng = np.random.default_rng(3)
    for lay, z in enumerate(np.arange(DECK + 0.86, zt - 0.20, 0.255)):
        for i, y in enumerate(np.arange(y0 + 0.36 + 0.17 * (lay % 2), y1 - 0.30, 0.545)):
            for sg in (1, -1): d = rng.uniform(-0.02, 0.02, 3); q.append(soft((sg * 1.00 - 0.185 + d[0], y - 0.285, z + d[1]), (sg * 1.00 + 0.185 + d[0], y + 0.285, z + 0.265 + d[1]), ("sack", "sack2", "sack3")[int(rng.integers(3))], 0.09, (0, d[2] * 200, 0), levels=1))
    nx, ny = 14, 44; v = []; crown = lambda u, t: zt + 0.05 + 0.55 * (1 - abs(u) ** 2.6) * (min(1, min(t, 1 - t) / 0.06)) ** 0.5 + 0.022 * math.sin(t * 61 + u * 3) + 0.028 * math.sin(t * 37 - u * 5)
    for j in range(ny + 1):
        t = j / ny; y = y0 + 0.06 + (y1 - y0 - 0.10) * t
        for i in range(nx + 1): u = -1 + 2 * i / nx; v.append((u * (W + 0.045), y, crown(u, t) if abs(u) < 0.999 else zt - 0.16 - 0.05 * math.sin(j * 1.1)))
    q.append(S.obj("tarp", v, [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i) for j in range(ny) for i in range(nx)], c.get("tarp", "tarp"), 60)); up = q[-1]
    if sum(p.normal.z * p.area for p in up.data.polygons) < 0: up.data.flip_normals()
    for j in range(9):
        t = 0.05 + j * 0.10
        for d in (0.10, -0.10):
            if 0.02 < t + d < 0.98: q.append(tube([(u * (W + 0.052), y0 + 0.06 + (y1 - y0 - 0.10) * (t + d * (u + 1) / 2), crown(u, t + d * (u + 1) / 2) + 0.012) for u in np.linspace(-0.97, 0.97, 13)], 0.010, "wool", 5))
    for sg in (1, -1): q += [tube([(sg * (W + 0.052), y, zt + 0.02), (sg * (W + 0.052), y + 0.10, DECK - 0.09)], 0.009, "wool", 5) for y in np.arange(-0.55, END - 0.4, 0.95) if not 2.5 < y < 7.3]
    return b, {"load_sacks": q}


KINDS = dict(flat=flat, box=container, tank=tank, open=open_body)


def build(spec):
    K.clear(); c = spec["trailer"]; s = S.s
    S.SURF.update(box_grey=s((0.50, 0.52, 0.53), 0.1, 0.45), grease=s((0.16, 0.16, 0.165), 0.75, 0.50), polished=s((0.80, 0.81, 0.83), 1.0, 0.80), plank=s((0.40, 0.29, 0.19), 0, 0.14), plank2=s((0.34, 0.245, 0.165), 0, 0.14), cement=s((0.66, 0.63, 0.57), 0, 0.12), cement2=s((0.60, 0.565, 0.50), 0, 0.12), steel_pipe=s((0.44, 0.45, 0.47), 0.75, 0.52), steel_pipe2=s((0.38, 0.385, 0.40), 0.70, 0.46), blue=s((0.05, 0.22, 0.52), 0, 0.4),
                  board=s((0.03, 0.10, 0.30), 0, 0.35), orange=s((0.95, 0.40, 0.03), 0, 0.5), sack=s((0.80, 0.74, 0.60), 0, 0.08, 0, K.CLOTH), sack2=s((0.74, 0.36, 0.22), 0, 0.08, 0, K.CLOTH), sack3=s((0.88, 0.87, 0.83), 0, 0.10, 0, K.CLOTH), tarp=s((0.12, 0.30, 0.42), 0, 0.22, 0, K.CLOTH), tarp_green=s((0.12, 0.27, 0.15), 0, 0.22, 0, K.CLOTH))
    b, legs, brake, left, right, rev = running_gear(c, deck=c["kind"] != "box"); more, loads = KINDS[c["kind"]](c); P = S.painted
    parts = {("body", "body"): P(b + more), ("body", "legs"): P(legs), ("brake", "brake"): P(brake), ("left", "left"): P(left), ("right", "right"): P(right), ("reverse", "reverse"): P(rev)}
    for n, q in loads.items(): parts[("body", n)] = P(q)
    spec["wheels"] = []
    for i, y in enumerate(AXLES):
        for sg, n in ((1, "l"), (-1, "r")):
            node = f"{'abc'[i]}{n}"; spec["wheels"].append(dict(node=node)); o = S.truck_wheel(R, 0.28, 1, dual=True, face=c.get("rims", "rim_white")); [place(q, scale=(-1, 1, 1)) for q in o if sg < 0]; [place(q, (sg * 1.075, y, R)) for q in o]; parts[("wheel", node)] = P(o)
    return parts


def write(vid, spec, parts, out, ao_samples):
    """The file of a trailer: like a vehicle's, without driver, cabin and engine."""
    from . import build as B
    t0 = time.time(); ob = {k: K.join(v, f"{k[0]}_{k[1]}") for k, v in parts.items() if v}; lamps = [o for (r, _), o in ob.items() if r in ("brake", "left", "right", "reverse")]; loads = [k for k in ob if k[1].startswith("load_")]
    base = [o for (r, n), o in ob.items() if r in ("body", "wheel") and not n.startswith("load_")]; K.bake_ao(base, lamps + [ob[k] for k in loads], ao_samples, spec.get("ao_distance", 0.9))      # an empty trailer is as bright as it is empty; each load is shaded standing on it
    for k in loads: K.bake_ao([ob[k]], lamps + [ob[q] for q in loads if q != k], ao_samples, spec.get("ao_distance", 0.9))
    meshes, wheels, points, tris = [], [], [], {}
    def add(node, role, o, pivot=(0, 0, 0), ratios=(1.0,)):
        for l, r in enumerate(ratios):
            q = o
            if r < 0.999: q = o.copy(); q.data = o.data.copy(); bpy.context.scene.collection.objects.link(q); K.decimate(q, r)
            d = K.buffers(q, pivot); meshes.append(dict(node=node, role=role, lod=l, pivot=K.to_game(pivot), data=d)); tris[l] = tris.get(l, 0) + len(d["idx"]) // 3
    for (role, n), o in ob.items():
        if role == "body": add(n, "body", o, ratios=spec["lods"] if n != "legs" else (1.0, 0.4))
        elif role != "wheel": add(role, role, o)
    for i, w in enumerate(spec["wheels"]):
        o = ob[("wheel", w["node"])]; v = B.verts([o]); lo, hi = v.min(0), v.max(0); hub = (lo + hi) / 2; hub[2] = max(hub[2], (hi[2] - lo[2]) / 2); wheels.append(dict(left=hub[0] > 0, steer=False, drive=False, hub=K.to_game(hub), radius=float(hi[2] - lo[2]) / 2, width=float(hi[0] - lo[0]))); add(f"wheel_{i}", "wheel", o, tuple(hub), spec.get("wheel_lods", (0.6, 0.2, 0.07, 0.03)))
    body = B.verts([ob[("body", "body")]]); lo, hi = body.min(0), body.max(0); full = B.verts([ob[("body", "body")]] + [ob[k] for k in loads]).max(0); Pt = lambda n, p, r=(0.0, 0.0): points.append((n, tuple(float(x) for x in p), r))
    Pt("size", (hi[0] - lo[0], full[2], hi[1] - lo[1])); Pt("box_min", (-hi[0], 0.12, -hi[1])); Pt("box_max", (-lo[0], full[2], -lo[1])); Pt("king", game((0, 0, PLATE_Z))); Pt("legs", (0, LEG_LIFT, -LEGS)); [Pt(f"hose_{i}", game((x, FRONT - 0.055, DECK - 0.065))) for i, x in enumerate((-0.22, 0.0, 0.22))]
    h = spec["trailer"].get("hit_top", full[2])
    for i, (a, e) in enumerate((((-1.22, lo[1], DECK - 0.02), (1.22, hi[1], h)), ((-1.22, 3.0, 0.42), (1.22, END, DECK - 0.02)), ((-0.95, LEGS - 0.12, 0.02), (0.95, LEGS + 0.12, DECK - 0.12)))): Pt(f"hit_{i}_min", game((e[0], e[1], a[2]))); Pt(f"hit_{i}_max", game((a[0], a[1], e[2])))      # the first stands above the ray of the wheels under it; the second is the whole side down to the height of a kerb, so that a barrier stops it; the last one is the support legs: only there while they stand
    [Pt(n, spec[n]) for n in ("paint1", "paint2", "accent")]; points += B.lamp_points(ob)
    out = Path(out); out.mkdir(parents=True, exist_ok=True); size = pack.write(out / f"{vid}.bytes", dict(id=vid, name=spec["name"], credit=spec.get("credit", ""), points=points, wheels=wheels, meshes=meshes, bones=[], images=[]))
    if spec.get("yard"):      # standing in a yard: the body, its load and its legs in one piece
        one = [m for m in meshes if m["node"] in ("body", "legs") or m["node"].startswith("load_")]; pick = lambda n, l: max((m for m in one if m["node"] == n and m["lod"] <= l), key=lambda m: m["lod"])
        still = [dict(node="body", role="body", lod=l, pivot=(0, 0, 0), data=B.stacked([pick(n, l)["data"] for n in dict.fromkeys(m["node"] for m in one)])) for l in range(len(spec["lods"]))]
        B.yard_file(out / f"{vid}_traffic.bytes", dict(id=vid, name=spec["name"], credit=spec.get("credit", ""), points=points, wheels=wheels, meshes=still + [m for m in meshes if m not in one], bones=[], images=[]))
    rep = dict(id=vid, bytes=size, triangles={str(k): v for k, v in sorted(tris.items())}, size=[round(float(x), 2) for x in points[0][1]], loads=[k[1] for k in loads], seconds=round(time.time() - t0, 1)); print("[vehicle]", json.dumps(rep)); return None, rep
