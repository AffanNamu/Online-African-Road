"""Kaduna: Lugard Hall, the Sultan Bello Mosque, a span of the old steel railway bridge, a covered grandstand and a dark office block with orange panels, interpreted from photographs and a free satellite picture
(docs/KADUNA_CITY.md, references); dimensions are estimated from them. lmk_kaduna_* interpret one named building's outside; kaduna_* are generic and serve every later city. No names, emblems or texts.
Front (the road) at -Y, origin on the ground at the lot's centre, real metres."""
from __future__ import annotations
import math
from kano_kit.geo import Part
from transport_kit.common import circle_pts
from transport_kit.city import pane
from transport_kit import blocks as B
from transport_kit import surface as SB
from aro_blender import materials as AM
from . import patterns as PT
from .towers import slab, roofscape
from .abuja import dome

SB.FLOOD.update({"lmk_kaduna_lugard_hall_a": 0.7, "lmk_kaduna_sultan_bello_mosque_a": 0.7})
REF = ["KAD-01", "KAD-02"]
for _k, _c in {"kaduna_white": (0.83, 0.81, 0.75), "kaduna_sand": (0.80, 0.63, 0.40), "kaduna_sand_dark": (0.62, 0.45, 0.27)}.items():
    AM.LIBRARY.setdefault(_k, (_c, 0.85, 0.0, 0.0, "surface bake only: weathered render, " + _k)); SB.PATTERN[_k] = lambda X, c: SB._plaster(X, c, 7, 0.09, 0.05, 0.35, 0.3)
AM.LIBRARY.setdefault("dome_lugard", ((0.36, 0.52, 0.40), 0.5, 0.0, 0.0, "surface bake only: pale green ribbed copper dome")); SB.PATTERN["dome_lugard"] = lambda X, c: SB._dome(X, c, 67)
AM.LIBRARY.setdefault("arch_lugard", ((0.83, 0.81, 0.75), 0.5, 0.0, 0.0, "surface bake only: a round-headed opening in a white wall")); SB.PATTERN["arch_lugard"] = lambda X, c: PT._round_arch(X, c, (0.83, 0.81, 0.75)); SB.WINDOWS.add("arch_lugard")
AM.LIBRARY.setdefault("arch_sand", ((0.80, 0.63, 0.40), 0.5, 0.0, 0.0, "surface bake only: a round-headed opening in a sand-coloured wall")); SB.PATTERN["arch_sand"] = lambda X, c: PT._round_arch(X, c, (0.80, 0.63, 0.40)); SB.WINDOWS.add("arch_sand")
AM.LIBRARY.setdefault("steel_grey", ((0.55, 0.57, 0.57), 0.55, 0.4, 0.0, "surface bake only: grey painted bridge steel")); SB.PATTERN["steel_grey"] = SB._painted_metal
AM.LIBRARY.setdefault("panel_orange", ((0.86, 0.27, 0.10), 0.5, 0.0, 0.0, "surface bake only: orange facade panel")); SB.PATTERN["panel_orange"] = SB._painted_metal
DARK = PT.style("fac_charcoal", z0=4.2, sh=3.5, bay=3.0, win=(0.10, 0.90, 0.28, 0.84), panes=3, wall=(0.13, 0.14, 0.16), slab_col=(0.17, 0.18, 0.20), glass_dark=(0.05, 0.07, 0.09), glass_light=(0.32, 0.40, 0.46), ac=0.0, lit=0.32, seed=73)


def _arcade(p, x0, x1, y, z, h, key, n, face="-y"):
    for k in range(n): pane(p, face, x0 + (x1 - x0) * (k + 0.5) / n, y, z, (x1 - x0) / n * 0.66, h, key, 0.07)


def lugard_hall_a(lod):
    """68 x 34 m: low arcaded wings with higher end rooms, a two-storey centre, a porch under its own small dome, and the great pale green dome on an eight-sided windowed drum."""
    p = Part("lugard"); W = "kaduna_white"; seg = (32, 16, 8)[lod]
    p.box(-33.0, -6.0, 0.0, 33.0, 8.0, 5.4, W, skip=("bottom",)); p.box(-11.5, -9.0, 0.0, 11.5, 14.0, 10.6, W, skip=("bottom",))
    for sx in (-1, 1): p.box(sx * 34.0, -8.0, 0.0, sx * 26.0, 10.0, 7.2, W, skip=("bottom",))
    oct_ = lambda r, n=8: circle_pts(r, n, 0.0, 3.0, math.pi / 8)
    if lod < 2: p.prism(oct_(8.4), 10.6, 12.0, W); p.prism(oct_(7.9), 16.8, 17.4, W)
    p.prism(oct_(7.2), 10.6, 16.8 if lod < 2 else 17.4, W); dome(p, 0, 3.0, 17.4, 7.1, 7.6, "dome_lugard", seg, (9, 5, 3)[lod], lod < 2)
    p.box(-4.6, -13.4, 0.0, 4.6, -9.0, 6.4, W, skip=("bottom",)); dome(p, 0, -10.6, 6.4, 3.6, 3.7, "dome_lugard", (20, 10, 4)[lod], (6, 3, 1)[lod], lod == 0)
    if lod >= 2: return p
    for sx in (-1, 1):
        a, b = sorted((sx * 12.2, sx * 25.6)); _arcade(p, a, b, -6.0, 0.3, 3.9, "arch_lugard", 6 if lod == 0 else 3); _arcade(p, a, b, 8.0, 0.8, 3.2, "arch_lugard", 6 if lod == 0 else 3, "+y")
        c = sx * 30.0; pane(p, "-y", c, -8.0, 0.8, 5.2, 4.6, "arch_lugard", 0.07); pane(p, "+x" if sx > 0 else "-x", 1.0, sx * 34.0, 0.9, 4.0, 4.2, "arch_lugard", 0.07)
        pane(p, "-y", sx * 8.0, -9.0, 0.8, 3.2, 3.8, "arch_lugard", 0.07); pane(p, "-y", sx * 7.4, -9.0, 6.4, 5.2, 2.6, "window_plain", 0.07)
        for y in (0.0, 7.0): pane(p, "+x" if sx > 0 else "-x", y, sx * 11.5, 6.6, 2.4, 2.6, "window_plain", 0.07)
        for (u, v, w, d, z) in ((sx * 34.4, -8.4, sx * 25.6, 10.4, 7.2),): p.box(min(u, w), v, z, max(u, w), d, z + 0.5, W, skip=())
        p.box(min(sx * 12, sx * 26), -6.5, 5.4, max(sx * 12, sx * 26), 8.4, 5.9, W, skip=())
    p.box(-12.0, -9.5, 10.2, 12.0, 14.5, 10.8, W, skip=()); pane(p, "-y", 0.0, -9.0, 7.6, 3.0, 2.4, "window_plain", 0.07); pane(p, "-y", 0.0, -13.4, 0.0, 3.4, 4.8, "arch_lugard", 0.07)
    for k in range(8):
        a = math.pi / 8 * (2 * k); r = 7.2 * math.cos(math.pi / 8) + 0.06; nx, ny = math.cos(a), math.sin(a); t = (-ny, nx); q = [(-1.15, 12.8), (1.15, 12.8), (1.15, 16.2), (-1.15, 16.2)]
        p.face_n([(nx * r + t[0] * u, 3.0 + ny * r + t[1] * u, z) for u, z in q], "arch_lugard", (nx, ny, 0))
    if lod == 0:
        B.steps(p, -3.4, 3.4, -15.2, 4)
        for sx in (-1, 1):
            p.box(sx * 9.4 - 1.6, -10.2, 6.0, sx * 9.4 + 1.6, -9.0, 6.25, W, skip=()); p.box(sx * 9.4 - 1.6, -10.2, 6.25, sx * 9.4 + 1.6, -10.05, 7.1, W, skip=()); B.flagpole(p, sx * 15.0, -14.0, 13.0, lod)
            for k in range(3): x = sx * (14.5 + 4.6 * k); p.box(x - 1.9, -10.6, 0.0, x + 1.9, -9.6, 0.9, "hedge_green", skip=("bottom",))
        for k in range(16): a = 2 * math.pi * k / 16; p.tube((7.15 * math.cos(a), 3 + 7.15 * math.sin(a), 17.4), (5.1 * math.cos(a), 3 + 5.1 * math.sin(a), 22.8), 0.12, 0.10, 4, "dome_lugard", caps=(False, False))
    return p


def _minaret(p, x, y, h, r, lod, seg):
    S, D = "kaduna_sand", "kaduna_sand_dark"
    if lod == 2: p.tube((x, y, 0), (x, y, h * 0.93), r * 1.05, r, 5, S, caps=(False, False)); p.tube((x, y, h * 0.93), (x, y, h), r * 1.05, 0.2, 5, D, caps=(False, True)); return
    p.tube((x, y, 0), (x, y, h * 0.64), r * 1.12, r, seg, S, caps=(False, False)); p.tube((x, y, h * 0.64), (x, y, h * 0.67), r, r * 1.34, seg, D, caps=(False, False)); p.tube((x, y, h * 0.67), (x, y, h * 0.70), r * 1.34, r * 1.34, seg, S, caps=(False, True))
    p.tube((x, y, h * 0.70), (x, y, h * 0.90), r * 0.86, r * 0.86, seg, S, caps=(False, False)); p.tube((x, y, h * 0.90), (x, y, h * 0.92), r * 0.9, r * 1.2, seg, D, caps=(False, False)); p.tube((x, y, h * 0.92), (x, y, h * 0.935), r * 1.2, r * 1.2, seg, S, caps=(False, True)); dome(p, x, y, h * 0.935, r * 0.95, h * 0.065, "kaduna_sand", seg, 4 if lod == 0 else 2, lod == 0)
    if lod == 0:
        for z0, z1, rr in ((0.50, 0.61, r * 1.035), (0.73, 0.87, r * 0.87)):                                 # tall blind arches round the shaft and round the lantern
            for k in range(10):
                a = 2 * math.pi * k / 10; w = rr * 0.20; nx, ny = math.cos(a), math.sin(a); d = rr + 0.05; p.face_n([(x + nx * d - ny * u, y + ny * d + nx * u, z) for u, z in ((-w, h * z0), (w, h * z0), (w, h * z1), (-w, h * z1))], "interior_dark", (nx, ny, 0))
        for z in (0.22, 0.42): p.tube((x, y, h * z), (x, y, h * z + 0.5), r * 1.17, r * 1.17, seg, D)


def sultan_bello_mosque_a(lod):
    """58 x 56 m: a broad sand-coloured prayer hall with a low wide dome, an arcaded porch and a boundary arcade, two great round minarets of 48 m at the front and two of 33 m behind."""
    p = Part("sbmosque"); S, D = "kaduna_sand", "kaduna_sand_dark"; seg = (28, 14, 8)[lod]; cy = 5.0
    p.box(-21.0, cy - 17.0, 0.0, 21.0, cy + 19.0, 9.0, S, skip=("bottom",)); p.box(-12.5, cy - 11.5, 9.0, 12.5, cy + 13.5, 11.2, S, skip=("bottom",)); p.tube((0, cy + 1, 11.2), (0, cy + 1, 13.0), 10.6, 10.4, seg, S, caps=(False, False)); dome(p, 0, cy + 1, 13.0, 10.2, 7.6, S, seg, (8, 5, 3)[lod], lod < 2)
    p.box(-9.0, cy - 22.0, 0.0, 9.0, cy - 17.0, 7.4, S, skip=("bottom",))
    for sx in (-1, 1): _minaret(p, sx * 25.0, -20.0, 48.0, 2.7, lod, (18, 10, 5)[lod]); _minaret(p, sx * 22.6, 27.0, 33.0, 1.8, lod, (14, 8, 5)[lod])
    if lod >= 2: return p
    _arcade(p, -8.4, 8.4, cy - 22.0, 0.3, 6.0, "arch_sand", 3); n = 9 if lod == 0 else 5
    for f, at in (("-x", -21.0), ("+x", 21.0)):
        for k in range(n): pane(p, f, cy - 15.0 + 32.0 * (k + 0.5) / n, at, 0.8, 32.0 / n * 0.6, 6.0, "arch_sand", 0.07)
    for sx in (-1, 1): a, b = sorted((sx * 9.6, sx * 20.4)); _arcade(p, a, b, cy - 17.0, 0.8, 6.0, "arch_sand", 3)
    _arcade(p, -20.0, 20.0, cy + 19.0, 0.8, 6.0, "arch_sand", n, "+y"); p.box(-21.6, cy - 17.6, 8.6, 21.6, cy + 19.6, 9.3, D, skip=()); p.box(-9.5, cy - 22.5, 7.0, 9.5, cy - 16.8, 7.8, D, skip=()); p.box(-13.0, cy - 12.0, 10.8, 13.0, cy + 14.0, 11.4, D, skip=())
    if lod == 0:
        for sx in (-1, 1):
            for sy in (-1, 1): dome(p, sx * 16.5, cy + 1 + sy * 14.5, 9.3, 2.3, 2.2, S, 14, 4)
        for k in range(12): a = 2 * math.pi * k / 12; x, y = 10.65 * math.cos(a), cy + 1 + 10.65 * math.sin(a); p.box(x - 0.6, y - 0.6, 11.5, x + 0.6, y + 0.6, 12.6, "interior_dark", skip=())
        for x in range(-20, 21, 4): p.box(x - 0.3, cy - 17.5, 9.3, x + 0.3, cy - 17.0, 10.1, S, skip=()); p.box(x - 0.3, cy + 19.0, 9.3, x + 0.3, cy + 19.5, 10.1, S, skip=())
        B.steps(p, -8.0, 8.0, cy - 24.4, 4)
    return p


def rail_span_a(lod):
    """One 48 m span of the old single-track railway bridge along X: two riveted trusses, cross beams, sleepers and rails, on a masonry pier at each end (it stands on the river bed). Rail level is 11.5 m."""
    p = Part("railspan"); G = "steel_grey"; L, h, z, w = 24.0, 8.4, 10.6, 2.7; n = 8 if lod < 2 else 4; t = 0.24
    for x in (-L, L): p.box(x - 1.7, -4.2, 0.0, x + 1.7, 4.2, 9.4, "concrete_dark", skip=("bottom",)); p.box(x - 2.0, -4.6, 9.4, x + 2.0, 4.6, 10.3, "concrete", skip=()) if lod < 2 else None
    def bar(a, b, s=t):
        p.tube(a, b, s, s, 4, G, caps=(False, False), smooth=False, roll=math.pi / 4)
    if lod == 2:                                                                                                    # far away: two thin trapezoids of steel and the deck
        for sy in (-1, 1):
            y = sy * w
            for a, b in (((-L, z), (L, z)), ((-L + 6, z + h), (L - 6, z + h)), ((-L, z), (-L + 6, z + h)), ((L - 6, z + h), (L, z)), ((-L + 6, z + h), (0, z)), ((0, z), (L - 6, z + h))):
                q = [(a[0], y, a[1] - 0.25), (b[0], y, b[1] - 0.25), (b[0], y, b[1] + 0.25), (a[0], y, a[1] + 0.25)]; p.face_n(q, G, (0, sy, 0)); p.face_n(q, G, (0, -sy, 0))
        p.box(-L, -1.5, z + 0.5, L, 1.5, z + 0.9, "timber_weathered", skip=()); return p
    for sy in (-1, 1):
        y = sy * w; dx = 2 * L / n; bar((-L, y, z), (L, y, z), 0.34); bar((-L + dx, y, z + h), (L - dx, y, z + h), 0.34); bar((-L, y, z), (-L + dx, y, z + h), 0.32); bar((L, y, z), (L - dx, y, z + h), 0.32)
        for k in range(1, n):
            x = -L + dx * k
            if lod < 2: bar((x, y, z), (x, y, z + h), 0.17)
            if k < n - 1: bar((x, y, z + (h if k < n / 2 else 0)), (x + dx, y, z + (0 if k < n / 2 else h)), 0.2)
    p.box(-L, -1.5, z + 0.5, L, 1.5, z + 0.9, "timber_weathered", skip=())
    if lod < 2:
        for k in range(0, n + 1): x = -L + 2 * L * k / n; p.box(x - 0.18, -w, z - 0.1, x + 0.18, w, z + 0.5, G, skip=())
        for k in range(1, n): x = -L + 2 * L * k / n; p.box(x - 0.14, -w, z + h - 0.14, x + 0.14, w, z + h + 0.14, G, skip=())
    if lod == 0:
        for y in (-0.55, 0.55): p.box(-L, y - 0.05, z + 0.9, L, y + 0.05, z + 1.05, G, skip=())
        for k in range(1, n - 1): x = -L + 2 * L * k / n; bar((x, -w, z + h), (x + 2 * L / n, w, z + h), 0.09); bar((x, w, z + h), (x + 2 * L / n, -w, z + h), 0.09)
        for k in range(32): x = -L + 0.75 + 1.5 * k; p.box(x - 0.13, -1.75, z + 0.84, x + 0.13, 1.75, z + 0.96, "timber_weathered", skip=())
    return p


def grandstand_a(lod):
    """74 x 19 m: a covered grandstand: stepped seats towards the field (+Y), a plain back with stairs to the road, a white cantilever roof on raking frames (generic)."""
    p = Part("grandstand"); n = (14, 5, 1)[lod]; d, h = 13.0, 9.0
    for k in range(n): y1 = 7.0 - d * k / n; y0 = 7.0 - d * (k + 1) / n; p.box(-36.0, y0, 0.0 if k == 0 or lod == 2 else 0.6 + (h - 0.6) * k / n, 36.0, y1, 0.6 + (h - 0.6) * (k + 1) / n, "concrete", skip=("bottom", "front") if k < n - 1 else ("bottom",))
    p.box(-36.0, -7.4, 0.0, 36.0, -6.0, h + 2.4, "kaduna_white", skip=("bottom",)); p.box(-36.8, -9.0, h + 5.4, 36.8, 6.0, h + 5.9, "paint_white", skip=())
    for sx in (-1, 1): p.box(sx * 36.0 - 0.2, -6.0, 0.0, sx * 36.0 + 0.2, 7.0, 1.2, "kaduna_white", skip=("bottom",))
    if lod == 0:
        for k in range(1, 10): x = -36.0 + 7.2 * k; B.flagpole(p, x, -8.0, h + 9.0, 1) if k % 3 == 0 else None
    if lod < 2:
        m = 13 if lod == 0 else 5
        for k in range(m): x = -34.0 + 68.0 * k / (m - 1); p.box(x - 0.25, -8.4, 0.0, x + 0.25, -7.4, h + 5.4, "kaduna_white", skip=("bottom",)); p.tube((x, -7.8, h + 1.0), (x, 3.0, h + 5.4), 0.16, 0.14, 4, "paint_white", caps=(False, False))
        for k in range(m - 1): x = -34.0 + 68.0 * (k + 0.5) / (m - 1); pane(p, "-y", x, -7.4, 0.2, 3.4, 3.2, "interior_dark", 0.06); pane(p, "-y", x, -7.4, 5.4, 3.8, 2.2, "window_plain", 0.06)
    if lod == 0:
        p.box(-36.8, 5.8, h + 4.9, 36.8, 6.1, h + 6.0, "dome_lugard", skip=())
    return p


def office_dark_a(lod):
    """40 x 18 m, six storeys: a charcoal office block with a chequer of orange panels between its windows, as they are being built along the main road now (generic)."""
    p = Part("odark"); h = 4.2 + 3.5 * 5; slab(p, -19.5, -8.0, 19.5, 8.0, 0.0, h, DARK); p.box(-19.8, -8.3, h, 19.8, 8.3, h + 1.0, "concrete_dark", skip=("bottom",)) if lod < 2 else None
    if lod >= 2: return p
    n = 13
    for s, y in ((-1, -8.0), (1, 8.0)):
        for f in range(5):
            for k in range(n):
                if (k * 5 + f * 3 + (1 if s > 0 else 0)) % 4 != 0: continue
                x = -19.5 + 39.0 * k / n; z = 4.2 + 3.5 * f; p.box(x + 0.15, min(y, y + s * 0.12), z - 0.35, x + 2.85, max(y, y + s * 0.12), z + 0.85, "panel_orange", skip=())
    p.box(-19.9, -9.6, 3.5, 19.9, -8.0, 3.9, "panel_orange", skip=()); _arcade(p, -18.6, 18.6, -8.0, 0.1, 3.0, "glass", 8 if lod == 0 else 4)
    if lod == 0: roofscape(p, -18.0, -7.0, 18.0, 7.0, h + 1.0, 1, "concrete_dark"); B.steps(p, -4.0, 4.0, -9.8, 3)
    return p
