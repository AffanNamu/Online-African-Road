"""Towers and slabs of the Lagos Island skyline (generic designs whose types follow the photographs listed in docs/LAGOS_CITY.md: ribbed 1960s slabs, egg-crate sunshade fronts, black and blue curtain walls, white-ribbed
blocks with a coloured crown, a stepped tower with a mast). None is a copy of a named building except where the id begins with lmk_. Front (the road) at -Y, origin on the ground at the lot's centre, real metres."""
from __future__ import annotations
import math
from kano_kit.geo import Part
from transport_kit.common import prism_x, prism_y, extra, circle_pts
from transport_kit.city import pane, tank, dish, aircon
from transport_kit import blocks as B
from . import patterns as PT

CON, CDK, PAV, GAL, BLK, SHOP = "concrete", "concrete_dark", "pavement_grey", "metal_galvanised", "metal_gate_black", "glass_shop"
REF = ["LAG-01", "LAG-02", "LAG-05", "LAG-07"]


def slab(p, x0, y0, x1, y1, z0, z1, key, top="concrete_dark"):
    """One tower volume: four painted walls and a roof."""
    p.box(x0, y0, z0, x1, y1, z1, key, skip=("bottom", "top")); p.box(x0, y0, z1 - 0.02, x1, y1, z1, top, skip=("bottom", "front", "back", "left", "right"))


def ledges(p, x0, y0, x1, y1, z0, sh, n, out, h, key, every=1):
    """A projecting slab edge all round at every storey (each one throws its own shadow line)."""
    for k in range(0, n + 1, every): z = z0 + sh * k; p.box(x0 - out, y0 - out, z - h / 2, x1 + out, y1 + out, z + h / 2, key, skip=())


def fins(p, face, a0, a1, at, z0, z1, pitch, w, d, key):
    n = max(1, int(round((a1 - a0) / pitch)))
    for i in range(n + 1):
        a = a0 + (a1 - a0) * i / n
        if face == "-y": p.box(a - w / 2, at - d, z0, a + w / 2, at, z1, key, skip=("back",))
        elif face == "+y": p.box(a - w / 2, at, z0, a + w / 2, at + d, z1, key, skip=("front",))
        elif face == "-x": p.box(at - d, a - w / 2, z0, at, a + w / 2, z1, key, skip=("right",))
        else: p.box(at, a - w / 2, z0, at + d, a + w / 2, z1, key, skip=("left",))


def mast(p, x, y, z, h, lod, red=True):
    """A lattice aerial (three legs drawn as thin tubes, red and white)."""
    if lod: p.box(x - 0.25, y - 0.25, z, x + 0.25, y + 0.25, z + h, "paint_red", skip=("bottom",)); return
    n = max(3, int(h / 4.0)); r0, r1 = 0.9, 0.25
    for i in range(n):
        za, zb = z + h * i / n, z + h * (i + 1) / n; ra, rb = r0 + (r1 - r0) * i / n, r0 + (r1 - r0) * (i + 1) / n; key = "paint_red" if i % 2 == 0 else "paint_white"
        for k in range(3):
            a = 2 * math.pi * k / 3; b = 2 * math.pi * (k + 1) / 3
            p.tube((x + ra * math.cos(a), y + ra * math.sin(a), za), (x + rb * math.cos(a), y + rb * math.sin(a), zb), 0.07, 0.07, 4, key, caps=(False, False))
            p.tube((x + ra * math.cos(a), y + ra * math.sin(a), za), (x + rb * math.cos(b), y + rb * math.sin(b), zb), 0.04, 0.04, 3, key, caps=(False, False))


def roofscape(p, x0, y0, x1, y1, z, lod, wall, seed=0, plant=True):
    """Parapet, lift head, plant, tanks and dishes: no Lagos roof is empty."""
    p.box(x0, y0, z, x1, y0 + 0.3, z + 1.1, wall, skip=("bottom",)); p.box(x0, y1 - 0.3, z, x1, y1, z + 1.1, wall, skip=("bottom",)); p.box(x0, y0 + 0.3, z, x0 + 0.3, y1 - 0.3, z + 1.1, wall, skip=("bottom",)); p.box(x1 - 0.3, y0 + 0.3, z, x1, y1 - 0.3, z + 1.1, wall, skip=("bottom",))
    if plant: cx, cy = (x0 + x1) / 2, (y0 + y1) / 2; w, d = (x1 - x0) * 0.22, (y1 - y0) * 0.24; p.box(cx - w, cy - d, z, cx + w, cy + d, z + 3.6, wall, skip=("bottom",))
    if lod: return
    for k in range(3): tank(p, x0 + 2.2 + 2.6 * k, y1 - 2.2, z, 0.9, 1.5)
    dish(p, x1 - 2.0, y0 + 2.0, z); dish(p, x1 - 3.6, y0 + 2.4, z)
    for k in range(3): p.box(x1 - 2.8, y1 - 2.4 - 2.2 * k, z, x1 - 1.2, y1 - 1.0 - 2.2 * k, z + 1.2, "paint_white", skip=("bottom",))


def podium(p, x0, y0, x1, y1, h, lod, wall, glass=SHOP, cols=True, over=2.0):
    """A ground floor that belongs to the street: a lit front behind columns, a canopy, steps."""
    p.box(x0, y0, 0.0, x1, y1, h, wall, skip=("bottom",))
    if lod >= 2: return
    n = max(2, int((x1 - x0) / 6.0)); w = (x1 - x0) / n
    for i in range(n): pane(p, "-y", x0 + w * (i + 0.5), y0, 0.25, w - 0.9, h - 1.5, glass, 0.06)
    p.box(x0 - 0.2, y0 - over, h - 0.55, x1 + 0.2, y0, h - 0.15, CON, skip=())
    if lod == 0 and cols:
        for i in range(n + 1): x = min(max(x0 + w * i, x0 + 0.4), x1 - 0.4); p.box(x - 0.3, y0 - over + 0.15, 0.0, x + 0.3, y0 - over + 0.75, h - 0.55, CON, skip=("bottom", "top"))
        for k in range(3): p.box(x0 + 3, y0 - over - 0.9 + 0.3 * k, 0.0, x1 - 3, y0, 0.08 + 0.08 * k, PAV, skip=("bottom",))
    for s, face in ((-1, "-x"), (1, "+x")):
        at = x0 if s < 0 else x1
        for y in range(int((y1 - y0) / 6.0)): pane(p, face, y0 + 3.5 + 6.0 * y, at, 0.8, 3.6, h - 2.2, "glass_dark", 0.05)


# ---------------------------------------------------------------------------------------------------------------- styles (storey, bay and opening of each facade)
RIB = PT.style("fac_rib", z0=6.0, sh=3.5, bay=1.6, win=(0.16, 0.84, 0.34, 0.86), panes=1, wall=(0.70, 0.69, 0.65), spandrel=(0.10, 0.17, 0.34), glass_dark=(0.05, 0.08, 0.14), glass_light=(0.36, 0.48, 0.62), seed=5)
BAND = PT.style("fac_band", z0=6.0, sh=3.4, bay=3.2, win=(0.03, 0.97, 0.42, 0.88), panes=3, wall=(0.72, 0.58, 0.44), slab_col=(0.76, 0.66, 0.52), glass_dark=(0.05, 0.06, 0.07), glass_light=(0.30, 0.40, 0.48), ac=0.16, seed=7)
BLACK = PT.style("fac_black", z0=6.0, sh=3.5, bay=1.5, win=(0.05, 0.95, 0.05, 0.95), panes=1, wall=(0.10, 0.10, 0.11), slab_col=(0.12, 0.12, 0.13), slab=0.03, frame=(0.09, 0.09, 0.10), glass_dark=(0.025, 0.028, 0.032), glass_light=(0.20, 0.25, 0.30), margin=0.05, seed=9)
BLUE = PT.style("fac_blue", z0=6.0, sh=3.6, bay=1.8, win=(0.03, 0.97, 0.03, 0.97), panes=1, wall=(0.30, 0.34, 0.38), slab_col=(0.62, 0.66, 0.70), slab=0.045, frame=(0.16, 0.20, 0.25), glass_dark=(0.05, 0.16, 0.30), glass_light=(0.38, 0.62, 0.82), margin=0.05, transom=0.35, seed=11)
WHITE = PT.style("fac_white", z0=6.0, sh=3.4, bay=2.4, win=(0.24, 0.76, 0.20, 0.86), panes=1, wall=(0.82, 0.81, 0.77), spandrel=(0.60, 0.60, 0.58), glass_dark=(0.06, 0.07, 0.08), glass_light=(0.30, 0.38, 0.46), seed=13)
STEP = PT.style("fac_step", z0=6.0, sh=3.7, bay=2.0, win=(0.10, 0.90, 0.36, 0.84), panes=1, wall=(0.62, 0.62, 0.60), slab_col=(0.70, 0.70, 0.67), spandrel=(0.46, 0.47, 0.47), glass_dark=(0.04, 0.05, 0.06), glass_light=(0.26, 0.34, 0.42), seed=17)
BLANK = PT.style("fac_blank", z0=0.0, sh=3.5, bay=6.0, win=(0.42, 0.58, 0.35, 0.65), panes=1, wall=(0.74, 0.72, 0.66), glass_dark=(0.05, 0.06, 0.07), seed=19)
CRATE = PT.style("fac_crate", z0=5.0, sh=3.3, bay=2.2, win=(0.08, 0.92, 0.10, 0.90), panes=2, wall=(0.66, 0.62, 0.54), glass_dark=(0.05, 0.05, 0.05), glass_light=(0.20, 0.24, 0.28), seed=23)
FLAT = PT.style("fac_flat", z0=4.2, sh=3.1, bay=3.4, win=(0.22, 0.74, 0.30, 0.80), panes=3, wall=(0.74, 0.66, 0.52), glass_dark=(0.06, 0.06, 0.06), glass_light=(0.26, 0.30, 0.34), ac=0.45, lit=0.42, seed=29)
LUXE = PT.style("fac_luxe", z0=6.0, sh=3.6, bay=4.0, win=(0.06, 0.94, 0.08, 0.90), panes=3, wall=(0.84, 0.84, 0.82), slab_col=(0.88, 0.88, 0.86), glass_dark=(0.07, 0.12, 0.16), glass_light=(0.42, 0.56, 0.66), lit=0.38, seed=31)
SHELL = PT.style("fac_shell", z0=6.0, sh=3.4, bay=3.0, win=(0.10, 0.90, 0.30, 0.82), panes=2, wall=(0.56, 0.52, 0.46), slab_col=(0.62, 0.58, 0.50), glass_dark=(0.03, 0.03, 0.03), glass_light=(0.12, 0.14, 0.16), ac=0.10, lit=0.14, seed=37)


def tower_rib_a(lod):
    """A 14-storey 1960s slab, 40 x 16 m and 57 m high: close white ribs over dark blue panels, a two-storey banking hall in front, a sign cube frame on the roof (blank)."""
    p = Part("rib"); x0, x1, y0, y1, zt = -20.0, 20.0, -4.0, 12.0, 6.0 + 3.5 * 14; slab(p, x0, y0, x1, y1, 0.0, zt, RIB)
    if lod < 2:
        p.box(x0 - 0.4, y0 - 0.5, 0.0, x0, y1 + 0.5, zt + 1.0, "stone_ivory", skip=("bottom",)); p.box(x1, y0 - 0.5, 0.0, x1 + 0.4, y1 + 0.5, zt + 1.0, "stone_ivory", skip=("bottom",))
        if lod == 0:
            for f, at in (("-y", y0), ("+y", y1)): fins(p, f, x0 + 1.6, x1 - 1.6, at, 6.0, zt + 0.8, 1.6, 0.22, 0.45, "stone_ivory")
        podium(p, x0 + 2, -13.0, x1 - 2, y0, 7.0, lod, "stone_ivory", glass="glass_dark"); roofscape(p, x0, y0, x1, y1, zt, lod, "stone_ivory")
        p.box(-3.0, 1.0, zt + 3.6, 3.0, 7.0, zt + 9.0, "paint_white", skip=("bottom",))
    return p


def tower_band_a(lod):
    """An 18-storey office tower, 30 x 24 m, 67 m: deep ochre concrete bands on every floor, ribbon windows, chamfer-like corner piers, aerials on the roof."""
    p = Part("band"); x0, x1, y0, y1, n = -15.0, 15.0, -9.0, 12.0, 18; zt = 6.0 + 3.4 * n; slab(p, x0, y0, x1, y1, 0.0, zt, BAND)
    if lod < 2:
        ledges(p, x0, y0, x1, y1, 6.0, 3.4, n, 0.75, 1.0, "lag_sand", every=1 if lod == 0 else 3)
        for sx in (x0, x1):
            for sy in (y0, y1): p.box(sx - 1.0, sy - 1.0, 0.0, sx + 1.0, sy + 1.0, zt + 1.4, "lag_sand", skip=("bottom",))
        podium(p, x0 + 1.2, y0 - 3.0, x1 - 1.2, y0, 6.0, lod, "lag_sand"); roofscape(p, x0, y0, x1, y1, zt, lod, "lag_sand"); mast(p, 5.0, 4.0, zt + 3.6, 12.0, lod)
    return p


def tower_black_a(lod):
    """A 22-storey black curtain-wall tower, 34 x 26 m, 83 m, with a pale blank service core up one side."""
    p = Part("black"); x0, x1, y0, y1, n = -17.0, 17.0, -10.0, 13.0, 22; zt = 6.0 + 3.5 * n; slab(p, x0, y0, x1, y1, 0.0, zt, BLACK)
    p.box(x1 - 7.0, y1 - 0.1, 0.0, x1 + 2.0, y1 + 5.0, zt + 5.0, "fac_blank", skip=("bottom",))
    if lod < 2:
        if lod == 0:
            for f, at, a0, a1 in (("-y", y0, x0, x1), ("-x", x0, y0, y1), ("+x", x1, y0, y1)): fins(p, f, a0, a1, at, 6.0, zt + 1.2, 6.0, 0.35, 0.3, "frame_aluminium_dark")
        podium(p, x0 - 1.0, y0 - 2.5, x1 + 1.0, y0, 6.0, lod, "concrete_dark", glass="glass_dark"); roofscape(p, x0, y0, x1, y1, zt, lod, "concrete_dark")
    return p


def tower_blue_a(lod):
    """A 16-storey blue glass tower, 36 x 24 m, 64 m: two glazed wings either side of a dark stone shaft, a tilted crown."""
    p = Part("blue"); x0, x1, y0, y1, n = -18.0, 18.0, -9.0, 12.0, 16; zt = 6.0 + 3.6 * n; slab(p, x0, y0, x1, y1, 0.0, zt, BLUE)
    p.box(-3.2, y0 - 1.2, 0.0, 3.2, y0 + 1.0, zt + 4.0, "board_stone", skip=("bottom",)); p.box(x0, y0 + 4.0, zt, x1, y1, zt + 3.4, BLUE, skip=("bottom",))
    if lod < 2:
        ledges(p, x0, y0, x1, y1, 6.0, 3.6, n, 0.12, 0.22, "paint_grey_light", every=1 if lod == 0 else 4)
        podium(p, x0 - 1.5, y0 - 3.0, x1 + 1.5, y0, 5.6, lod, "paint_grey_light", glass="glass"); roofscape(p, x0, y0 + 4, x1, y1, zt + 3.4, lod, "paint_grey_light", plant=False)
    return p


def tower_white_a(lod):
    """A 20-storey white-ribbed block, 34 x 20 m, 77 m, with a red crown band (blank: no name)."""
    p = Part("white"); x0, x1, y0, y1, n = -17.0, 17.0, -7.0, 11.0, 20; zt = 6.0 + 3.4 * n; slab(p, x0, y0, x1, y1, 0.0, zt, WHITE); p.box(x0 - 0.5, y0 - 0.5, zt, x1 + 0.5, y1 + 0.5, zt + 3.2, "crown_red", skip=("bottom",))
    if lod < 2:
        if lod == 0:
            for f, at, a0, a1 in (("-y", y0, x0, x1), ("+y", y1, x0, x1), ("-x", x0, y0, y1), ("+x", x1, y0, y1)): fins(p, f, a0, a1, at, 6.0, zt, 2.4 * (1 if f[1] == "y" else 1.25), 0.4, 0.5, "plaster_white")
        podium(p, x0 - 1.0, y0 - 4.0, x1 + 1.0, y0, 6.4, lod, "plaster_white"); p.box(-5.0, 0.0, zt + 3.2, 5.0, 7.0, zt + 6.5, "plaster_white", skip=("bottom",)); mast(p, 0.0, 3.0, zt + 6.5, 14.0, lod)
    return p


def tower_step_a(lod):
    """The skyline's tallest type: a 32-storey telecommunications tower, 118 m of offices stepping in twice under a 40 m aerial (generic; the real one it is modelled on is a landmark asset of its own, later)."""
    p = Part("step"); a, b, c = 6.0 + 3.7 * 16, 6.0 + 3.7 * 25, 6.0 + 3.7 * 31
    slab(p, -16.0, -12.0, 16.0, 14.0, 0.0, a, STEP); slab(p, -12.5, -9.0, 12.5, 11.0, a, b, STEP); slab(p, -8.0, -5.0, 8.0, 7.0, b, c, STEP)
    p.box(-17.2, -4.0, 0.0, -16.0, 6.0, a + 8.0, "fac_blank", skip=("bottom",)); p.box(16.0, -4.0, 0.0, 17.2, 6.0, a + 8.0, "fac_blank", skip=("bottom",))
    if lod < 2:
        e = 1 if lod == 0 else 5
        ledges(p, -16.0, -12.0, 16.0, 14.0, 6.0, 3.7, 16, 0.35, 0.5, "concrete", e); ledges(p, -12.5, -9.0, 12.5, 11.0, a, 3.7, 9, 0.35, 0.5, "concrete", e); ledges(p, -8.0, -5.0, 8.0, 7.0, b, 3.7, 6, 0.35, 0.5, "concrete", e)
        podium(p, -20.0, -16.0, 20.0, -12.0, 6.0, lod, "concrete"); mast(p, 0.0, 1.0, c, 38.0, lod)
        for sx in (-1, 1): p.box(sx * 14.5 - 1.0, -10.0, a, sx * 14.5 + 1.0, 12.0, a + 1.2, "concrete", skip=("bottom",))
    else: p.box(-0.5, 0.5, c, 0.5, 1.5, c + 38.0, "paint_red", skip=("bottom",))
    return p


def tower_crate_a(lod):
    """A 10-storey government slab, 44 x 15 m, 39 m, behind an egg-crate sunshade of concrete fins and shelves."""
    p = Part("crate"); x0, x1, y0, y1, n = -22.0, 22.0, -5.0, 9.0, 10; zt = 5.0 + 3.3 * n; slab(p, x0, y0, x1, y1, 0.0, zt, CRATE)
    if lod < 2:
        if lod == 0:
            for f, at in (("-y", y0), ("+y", y1)): fins(p, f, x0, x1, at, 5.0, zt, 2.2, 0.16, 0.95, "concrete")
            for k in range(n + 1): z = 5.0 + 3.3 * k; p.box(x0 - 0.1, y0 - 1.0, z - 0.1, x1 + 0.1, y0 + 0.05, z + 0.1, "concrete", skip=("back",)); p.box(x0 - 0.1, y1 - 0.05, z - 0.1, x1 + 0.1, y1 + 1.0, z + 0.1, "concrete", skip=("front",))
        p.box(x0 - 0.5, y0 - 1.1, 0.0, x0, y1 + 1.1, zt + 1.2, "lag_oxblood", skip=("bottom",)); p.box(x1, y0 - 1.1, 0.0, x1 + 0.5, y1 + 1.1, zt + 1.2, "lag_oxblood", skip=("bottom",))
        podium(p, x0 + 6, y0 - 4.5, x1 - 6, y0, 5.0, lod, "lag_sand"); roofscape(p, x0, y0, x1, y1, zt, lod, "lag_sand")
    return p


def tower_glass_twin_a(lod):
    """Two 13-storey glass office towers on one podium, 56 x 30 m, 53 m (Victoria Island and Ikoyi type)."""
    p = Part("twin"); n = 13; zt = 6.0 + 3.6 * n
    for sx in (-1, 1):
        x0, x1 = (sx * 16.0 - 10.0, sx * 16.0 + 10.0); slab(p, x0, -8.0, x1, 12.0, 0.0, zt - (3.6 * 2 if sx > 0 else 0), BLUE)
        if lod < 2: ledges(p, x0, -8.0, x1, 12.0, 6.0, 3.6, n - (2 if sx > 0 else 0), 0.12, 0.25, "paint_grey_light", every=1 if lod == 0 else 4); roofscape(p, x0, -8.0, x1, 12.0, zt - (7.2 if sx > 0 else 0), lod, "paint_grey_light")
    podium(p, -28.0, -13.0, 28.0, 12.5, 6.0, lod, "paint_grey_light", glass="glass", over=3.0)
    return p


def tower_flats_a(lod):
    """A 12-storey block of flats, 30 x 18 m, 42 m: balconies with railings and washing, air conditioners on every wall, a rusty water tower."""
    p = Part("flats"); x0, x1, y0, y1, n = -15.0, 15.0, -7.0, 9.0, 12; zt = 4.2 + 3.1 * n; slab(p, x0, y0, x1, y1, 0.0, zt, FLAT)
    if lod < 2:
        podium(p, x0 + 0.05, y0 - 0.2, x1 - 0.05, y0, 4.2, lod, "lag_sand", cols=False, over=1.4)
        for k in range(n):
            z = 4.2 + 3.1 * k + 0.1
            for i, x in enumerate((-11.6, -4.0, 4.0, 11.6)):
                if lod and i % 3: continue
                p.box(x - 2.3, y0 - 1.5, z - 0.12, x + 2.3, y0, z + 0.06, "concrete", skip=("back",))
                if lod == 0:
                    p.box(x - 2.3, y0 - 1.5, z + 0.06, x + 2.3, y0 - 1.42, z + 1.0, "metal_gate_black" if (i + k) % 3 else "lag_white", skip=("bottom", "back")); p.box(x - 0.6, y0 - 0.06, z, x + 0.6, y0, z + 2.2, "interior_dark", skip=("back",))
                    if (i * 5 + k) % 4 == 0: p.box(x - 1.6, y0 - 1.40, z + 0.5, x + 0.2, y0 - 1.37, z + 1.5, ("fabric_red", "fabric_white", "paint_sky")[(i + k) % 3], skip=())
        roofscape(p, x0, y0, x1, y1, zt, lod, "lag_sand")
    return p


def tower_luxe_a(lod):
    """A 24-storey residential tower, 28 x 24 m, 93 m: white slabs with glass balconies all round (Eko Atlantic, Bourdillon type)."""
    p = Part("luxe"); x0, x1, y0, y1, n = -13.0, 13.0, -10.0, 12.0, 24; zt = 6.0 + 3.6 * n; slab(p, x0, y0, x1, y1, 0.0, zt, LUXE)
    if lod < 2:
        ledges(p, x0, y0, x1, y1, 6.0, 3.6, n, 1.4, 0.28, "paint_white", every=1 if lod == 0 else 3)
        podium(p, x0 - 1.0, y0 - 4.0, x1 + 1.0, y0, 6.0, lod, "paint_white", glass="glass"); p.box(x0 + 3, y0 + 3, zt, x1 - 3, y1 - 3, zt + 4.5, LUXE, skip=("bottom",)); roofscape(p, x0 + 3, y0 + 3, x1 - 3, y1 - 3, zt + 4.5, lod, "paint_white", plant=False)
    return p


def tower_old_a(lod):
    """A 15-storey tower of the 1980s that has seen better days, 26 x 22 m, 57 m: stained brown concrete, a stair tower, half the roof covered in aerials."""
    p = Part("old"); x0, x1, y0, y1, n = -13.0, 13.0, -8.0, 11.0, 15; zt = 6.0 + 3.4 * n; slab(p, x0, y0, x1, y1, 0.0, zt, SHELL); p.box(x0 - 3.5, 0.0, 0.0, x0, 7.0, zt + 4.0, "lag_grey", skip=("bottom",))
    if lod < 2:
        ledges(p, x0, y0, x1, y1, 6.0, 3.4, n, 0.55, 0.45, "lag_grey", every=1 if lod == 0 else 3); podium(p, x0, y0 - 2.0, x1, y0, 6.0, lod, "lag_grey"); roofscape(p, x0, y0, x1, y1, zt, lod, "lag_grey")
        mast(p, -6.0, 6.0, zt, 14.0, lod); mast(p, 7.0, 7.0, zt, 9.0, lod)
    return p
