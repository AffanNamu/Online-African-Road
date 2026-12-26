"""Yola: the double-arched welcome gate over the road, interpreted from a photograph (Wikimedia Commons, Yola-main-entrance, CC BY-SA 2.0, used only to look at), the Central Mosque from its published description (one main dome,
four tall minarets; its colours are ASSUMED) and a northern emir's palace gatehouse in the region's plastered style (docs/YOLA_CITY.md, references); dimensions are estimated. The palace front is generic and serves every later emirate town.
Front (the road) at -Y, origin on the ground at the lot's centre, real metres. The gate stands ACROSS its road: the road runs along Y through both arches."""
from __future__ import annotations
import math
import numpy as np
from kano_kit.geo import Part
from transport_kit.common import prism_y
from transport_kit.city import pane
from transport_kit import blocks as B
from transport_kit import surface as SB
from aro_blender import materials as AM
from . import patterns as PT
from .abuja import dome

REF = ["YOL-01", "YOL-02"]; SB.FLOOD.update({"lmk_yola_gate_a": 0.7, "lmk_yola_central_mosque_a": 0.7, "yola_palace_gate_a": 0.6})
for _k, _c in {"yola_sand": (0.76, 0.64, 0.43), "yola_ochre": (0.60, 0.41, 0.19), "yola_cream": (0.82, 0.77, 0.65), "yola_earth": (0.66, 0.47, 0.31)}.items():
    AM.LIBRARY.setdefault(_k, (_c, 0.85, 0.0, 0.0, "surface bake only: weathered render, " + _k)); SB.PATTERN[_k] = lambda X, c: SB._plaster(X, c, 17, 0.11, 0.06, 0.4, 0.35)
AM.LIBRARY.setdefault("dome_yola", ((0.10, 0.36, 0.24), 0.4, 0.0, 0.0, "surface bake only: green tiled dome")); SB.PATTERN["dome_yola"] = lambda X, c: SB._dome(X, c, 83)
for _k, _w in {"arch_cream": (0.82, 0.77, 0.65), "arch_earth": (0.66, 0.47, 0.31)}.items():
    AM.LIBRARY.setdefault(_k, (_w, 0.5, 0.0, 0.0, "surface bake only: a round-headed opening in a rendered wall")); SB.PATTERN[_k] = lambda X, c, _w=_w: PT._round_arch(X, c, _w); SB.WINDOWS.add(_k)


def _relief(X, c):
    """Moulded plaster of the northern towns: interlaced lozenges and a border standing out in white from an earth-coloured panel."""
    u, v, fw, fh = X["u"], X["v"], np.maximum(X["fw"], 1e-6), np.maximum(X["fh"], 1e-6); n = np.maximum(1.0, np.round(fw / 1.5)); m = np.maximum(1.0, np.round(fh / 1.5)); a, b = np.abs((u / fw * n) % 1.0 - 0.5), np.abs((v / fh * m) % 1.0 - 0.5); r = a + b
    k = (np.abs(r - 0.42) < 0.055) | (np.abs(r - 0.20) < 0.04) | (np.minimum(np.minimum(u, fw - u), np.minimum(v, fh - v)) < 0.14); rgb, h, s = SB._plaster(X, c, 19, 0.1, 0.05, 0.3, 0.3); return np.where(k[:, None], np.array([0.80, 0.76, 0.66])[None, :], rgb), np.where(k, 0.03, h), s


AM.LIBRARY.setdefault("relief_earth", ((0.60, 0.41, 0.26), 0.85, 0.0, 0.0, "surface bake only: moulded plaster lozenges on an earth panel")); SB.PATTERN["relief_earth"] = _relief; SB.WINDOWS.add("relief_earth")
_sg = lambda k, t: SB.sign_key("sign_yola_" + k, (0.56, 0.38, 0.17), (0.97, 0.95, 0.88), [t]); S_WEL, S_TO, S_YOLA, S_SAFE, S_JOURNEY = _sg("welcome", "WELCOME"), _sg("to", "TO"), _sg("yola", "YOLA"), _sg("safe", "SAFE"), _sg("journey", "JOURNEY")


def _column(p, x, y, r, h, lod):
    """A fluted column on a drum with a spreading head."""
    S = "yola_sand"; n = (16, 8, 4)[lod]
    if lod == 2: p.tube((x, y, 0), (x, y, h), r, r, n, S, caps=(False, False)); return
    p.tube((x, y, 0.0), (x, y, 0.5), r * 1.35, r * 1.35, n, S, caps=(False, True)); p.tube((x, y, 0.5), (x, y, h - 0.7), r, r * 0.96, n, S, caps=(False, False)); p.tube((x, y, h - 0.7), (x, y, h), r * 0.96, r * 1.35, n, S, caps=(False, False))
    if lod == 0:
        for k in range(10): a = 2 * math.pi * k / 10; c, s = math.cos(a), math.sin(a); p.tube((x + r * c, y + r * s, 0.5), (x + r * 0.97 * c, y + r * 0.97 * s, h - 0.7), 0.09, 0.09, 4, "yola_ochre", caps=(False, False))


def gate_a(lod):
    """35 x 4 m, 11 m high: two wide low arches, one over each carriageway, on pairs of fluted columns, in sand-coloured render with ochre bands; a notched crown over the middle, little horns at the ends, a small arch over each footpath.
    Made for a road of 3 m median and 9.4 m from its middle to the kerb (kano_arterial)."""
    p = Part("yolagate"); S, O = "yola_sand", "yola_ochre"; h = 5.4; a, b = 1.4, 10.9; e = 13.7; top = 8.9; m = (14, 6, 4)[lod]; y = 1.15; r = 0.5
    for s in (-1, 1):
        arc = [((a + b) / 2 - (b - a) / 2 * math.cos(math.pi * k / m), h + 2.15 * math.sin(math.pi * k / m)) for k in range(m + 1)]; crown = [(e, h), (e, 10.7), (13.1, 10.7), (12.8, 9.7), (11.7, 9.4), (9.6, top + 0.1), (3.7, top), (2.8, 11.0), (1.7, 11.0), (1.45, 10.2), (0.0, 9.9)]
        q = [(0.0, h)] + arc + crown; q = q if s > 0 else [(-u, v) for u, v in q][::-1]; prism_y(p, q, -y, y, S); _column(p, s * 0.68, 0.0, r, h, lod)
        for u in (11.65, 12.95): _column(p, s * u, 0.0, r, h, lod)
        for u, z in ((15.6, 4.0), (16.9, 4.0)) if lod < 2 else (): _column(p, s * u, 0.0, 0.36, z, lod); p.tube((s * u, 0, z), (s * u, 0, z + 1.4), 0.45, 0.05, (10, 6, 4)[lod], S, caps=(True, False)) if lod < 2 else None
        w = [(e, 3.7), (14.1, 4.4), (14.7, 4.6), (15.3, 4.3), (15.6, 3.7), (15.6, 5.1), (e, 5.7)]; w = w if s > 0 else [(-u, v) for u, v in w][::-1]
        if lod == 2: continue
        prism_y(p, w, -0.45, 0.45, S)
        for f in (-1, 1):                                                                                                    # ochre bands on both faces, the words between them
            for u0, u1, z0, z1 in ((3.9, 9.6, 8.68, 8.84), (10.1, 13.0, 8.0, 9.0)): p.box(min(s * u0, s * u1), min(f * y, f * (y + 0.06)), z0, max(s * u0, s * u1), max(f * y, f * (y + 0.06)), z1, O, skip=())
    if lod == 2: return p
    B.sign(p, "-y", -6.4, -y, 7.65, 6.4, 0.95, S_WEL, 0.08); B.sign(p, "-y", 6.4, -y, 7.65, 5.0, 0.95, S_YOLA, 0.08); B.sign(p, "-y", 0.0, -y, 7.1, 2.4, 0.95, S_TO, 0.08); B.sign(p, "+y", 6.4, y, 7.65, 5.0, 0.95, S_SAFE, 0.08); B.sign(p, "+y", -6.4, y, 7.65, 6.4, 0.95, S_JOURNEY, 0.08)
    return p


def _minaret(p, x, y, h, w, lod):
    """A square shaft with stepped ledges, a balcony, an eight-sided lantern and a small green dome."""
    C, W = "yola_cream", "lag_white"; p.box(x - w, y - w, 0.0, x + w, y + w, h * 0.70, C, skip=("bottom",)); n = (12, 8, 5)[lod]
    p.tube((x, y, h * 0.73), (x, y, h * 0.90), w * 0.82, w * 0.78, 8 if lod < 2 else 4, C, caps=(False, False)); dome(p, x, y, h * 0.90, w * 0.95, h * 0.07, "dome_yola", n, (5, 3, 1)[lod], lod == 0)
    p.box(x - w * 1.35, y - w * 1.35, h * 0.70, x + w * 1.35, y + w * 1.35, h * 0.73, W, skip=())
    if lod == 2: return
    for z in (0.24, 0.47): p.box(x - w - 0.14, y - w - 0.14, h * z, x + w + 0.14, y + w + 0.14, h * z + 0.45, W, skip=())
    for z, H in ((0.08, 5.2), (0.31, 5.2), (0.54, 5.2)):
        for f, c, at in (("-y", x, y - w), ("+y", x, y + w), ("-x", y, x - w), ("+x", y, x + w)):
            if lod == 0 or f == "-y": pane(p, f, c, at, h * z, w * 1.1, H, "arch_cream", 0.07)
    if lod == 0:
        for f, c, at in (("-y", x, y - w * 1.35), ("+y", x, y + w * 1.35), ("-x", y, x - w * 1.35), ("+x", y, x + w * 1.35)):
            u0, u1 = c - w * 1.35, c + w * 1.35
            if f in ("-y", "+y"): p.box(u0, min(at, at + (0.1 if f == "-y" else -0.1)), h * 0.73, u1, max(at, at + (0.1 if f == "-y" else -0.1)), h * 0.73 + 1.0, W, skip=("bottom",))
            else: p.box(min(at, at + (0.1 if f == "-x" else -0.1)), u0, h * 0.73, max(at, at + (0.1 if f == "-x" else -0.1)), u1, h * 0.73 + 1.0, W, skip=("bottom",))
        for k in range(8): a = math.pi / 4 * k + math.pi / 8; r = w * 0.75; nx, ny = math.cos(a), math.sin(a); p.face_n([(x + nx * (r + 0.05) - ny * u, y + ny * (r + 0.05) + nx * u, z) for u, z in ((-0.36, h * 0.75), (0.36, h * 0.75), (0.36, h * 0.86), (-0.36, h * 0.86))], "interior_dark", (nx, ny, 0))


def central_mosque_a(lod):
    """62 x 58 m: a wide cream prayer hall with white cornices and an arcade all round, a big green dome on a windowed drum among four small ones, a domed porch, four minarets of 42 m."""
    p = Part("yolamosque"); C, W = "yola_cream", "lag_white"; seg = (30, 14, 8)[lod]; X, y0, y1, h = 24.0, -15.0, 25.0, 9.6; cy = 6.0
    p.box(-X, y0, 0.0, X, y1, h, C, skip=("bottom",)); p.box(-13.0, cy - 13.0, h, 13.0, cy + 13.0, h + 3.0, C, skip=("bottom",)); zd = h + 3.0
    p.tube((0, cy, zd), (0, cy, zd + 3.4), 9.8, 9.6, seg, C, caps=(False, False)); dome(p, 0, cy, zd + 3.4, 10.1, 9.6, "dome_yola", seg, (9, 5, 3)[lod], lod < 2)
    p.box(-7.0, y0 - 6.0, 0.0, 7.0, y0, 8.0, C, skip=("bottom",)); dome(p, 0, y0 - 3.0, 8.0, 3.2, 3.2, "dome_yola", (16, 10, 4)[lod], (5, 3, 1)[lod], lod == 0)
    for sx in (-1, 1): _minaret(p, sx * 27.6, y0 - 2.6, 42.0, 1.9, lod); _minaret(p, sx * 27.6, y1 + 1.0, 42.0, 1.9, lod)
    if lod == 2: return p
    n = 9 if lod == 0 else 5; bay = lambda a0, a1, k, m: a0 + (a1 - a0) * (k + 0.5) / m
    for f, at in (("-x", -X), ("+x", X)):
        for k in range(n): pane(p, f, bay(y0 + 1, y1 - 1, k, n), at, 0.3, 38.0 / n * 0.66, 7.4, "arch_cream", 0.07)
    for sx in (-1, 1):
        a, b = sorted((sx * 7.6, sx * 23.4))
        for k in range(4 if lod == 0 else 2): pane(p, "-y", bay(a, b, k, 4 if lod == 0 else 2), y0, 0.3, 15.8 / (4 if lod == 0 else 2) * 0.66, 7.4, "arch_cream", 0.07)
        for sy in (-1, 1): dome(p, sx * 18.4, cy + sy * 13.6, h + 0.2, 3.0, 2.9, "dome_yola", 12 if lod == 0 else 8, 4 if lod == 0 else 2, lod == 0)
    for k in range(3): pane(p, "-y", -4.4 + 4.4 * k, y0 - 6.0, 0.2, 3.4, 6.6, "arch_cream", 0.07)
    for k in range(n): pane(p, "+y", bay(-X + 1, X - 1, k, n), y1, 0.3, 46.0 / n * 0.6, 7.4, "arch_cream", 0.07)
    for x0, a, x1, b, z in ((-X, y0, X, y1, h - 0.7), (-13.0, cy - 13.0, 13.0, cy + 13.0, zd - 0.5), (-7.0, y0 - 6.0, 7.0, y0 - 0.2, 7.4)): p.box(x0 - 0.3, a - 0.3, z, x1 + 0.3, b + 0.3, z + 0.5, W, skip=())
    m = 14 if lod == 0 else 0
    for k in range(m): a = 2 * math.pi * k / m; nx, ny = math.cos(a), math.sin(a); r = 9.78; p.face_n([(nx * r - ny * u, cy + ny * r + nx * u, z) for u, z in ((-0.8, zd + 0.5), (0.8, zd + 0.5), (0.8, zd + 2.9), (-0.8, zd + 2.9))], "window_plain", (nx, ny, 0))
    p.tube((0, cy, zd + 3.1), (0, cy, zd + 3.5), 10.3, 10.3, seg, W)
    if lod == 0:
        for k in range(33): x = -X + 0.7 + 1.456 * k; p.box(x - 0.3, y0 - 0.1, h, x + 0.3, y0 + 0.2, h + 0.8, W, skip=("bottom",)) if abs(x) > 7.4 else None
        for sx in (-1, 1):
            for k in range(27): y = y0 + 0.8 + 1.47 * k; p.box(sx * X - 0.15, y - 0.3, h, sx * X + 0.15, y + 0.3, h + 0.8, W, skip=("bottom",))
        B.steps(p, -6.0, 6.0, y0 - 8.4, 4)
    return p


def palace_gate_a(lod):
    """44 x 20 m: the gatehouse of a northern palace: earth-coloured render, two swelling towers beside a tall arch, pinnacles on every corner, moulded plaster panels, a wall on each side, an audience room with a green zinc roof behind."""
    p = Part("palace"); E, W = "yola_earth", "lag_white"; n = (14, 8, 5)[lod]
    pin = lambda x, y, z, s=1.0: p.tube((x, y, z), (x, y, z + 1.5 * s), 0.42 * s, 0.05, 6 if lod == 0 else 4, E, caps=(False, False)) if lod < 2 else None
    p.box(-6.6, -5.0, 0.0, 6.6, 6.0, 9.0, E, skip=("bottom",)); p.box(-3.6, -6.0, 0.0, 3.6, -5.0, 10.0, E, skip=("bottom",))
    for s in (-1, 1):
        p.tube((s * 8.4, -3.6, 0.0), (s * 8.4, -3.6, 9.6), 2.7, 2.1, n, E, caps=(False, True)); a, b = sorted((s * 10.4, s * 21.6)); p.box(a, -3.4, 0.0, b, -2.7, 4.6, E, skip=("bottom",))
        a, b = sorted((s * 8.0, s * 20.0)); p.box(a, 1.0, 0.0, b, 8.0, 4.2, E, skip=("bottom",))
    p.box(-10.0, 6.0, 0.0, 10.0, 9.0, 6.4, E, skip=("bottom",))
    if lod == 2: return p
    pane(p, "-y", 0.0, -6.0, 0.05, 4.4, 6.4, "arch_earth", 0.08); pane(p, "+y", 0.0, 9.0, 0.05, 3.4, 4.6, "arch_earth", 0.07); B.sign(p, "-y", 0.0, -6.0, 7.0, 6.6, 2.4, "relief_earth", 0.08)
    for s in (-1, 1):
        B.sign(p, "-y", s * 5.1, -5.0, 1.2, 2.5, 6.6, "relief_earth", 0.08); B.sign(p, "-y", s * 16.0, -3.4, 1.0, 9.0, 2.6, "relief_earth", 0.06)
        for x in (10.8, 14.4, 18.0, 21.2): pin(s * x, -3.05, 4.6, 0.75)
        for x in (3.3, 6.2): pin(s * x, -5.6 if x < 4 else -4.6, 10.0 if x < 4 else 9.0)
        pin(s * 6.2, 5.6, 9.0); m = 6 if lod == 0 else 3
        for k in range(m): a = 2 * math.pi * k / m; pin(s * 8.4 + 1.75 * math.cos(a), -3.6 + 1.75 * math.sin(a), 9.6, 0.9)
        for k in range(3): pane(p, "-y", s * (11.0 + 3.4 * k), 1.0, 1.2, 1.3, 1.5, "window_plain", 0.06)
        a, b = sorted((s * 8.0, s * 20.0)); p.box(a - 0.3, 0.7, 4.2, b + 0.3, 8.3, 4.45, W, skip=())
        for z in (3.0, 6.2): p.tube((s * 8.4, -3.6, z), (s * 8.4, -3.6, z + 0.3), 2.78 - 0.6 * z / 9.6, 2.78 - 0.6 * z / 9.6, n, W)
    p.box(-6.75, -5.15, 8.4, 6.75, 6.15, 8.7, W, skip=()); pin(0.0, -5.6, 10.0, 1.2)
    if lod == 0:
        B.flagpole(p, -12.5, -7.0, 10.0, lod); B.flagpole(p, 12.5, -7.0, 10.0, lod); p.box(-10.3, 5.7, 6.4, 10.3, 9.3, 6.65, W, skip=())
        for s in (-1, 1):
            for k in range(5): p.box(s * (11.8 + 2.1 * k) - 0.9, -5.4, 0.0, s * (11.8 + 2.1 * k) + 0.9, -4.5, 0.7, "hedge_green", skip=("bottom",))
            for z in (4.4, 5.6): p.tube((s * 8.4, -5.9, z), (s * 8.4, -6.5, z), 0.07, 0.07, 5, "timber_weathered", caps=(False, True))
    return p
