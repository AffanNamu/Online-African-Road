"""The street fabric of old Lagos (Isale Eko, Idumota, Ebute Ero, Campos): three- to five-storey tenements in faded render with balconies on every floor and shops below, rusted roofs, Brazilian houses of the returnees
with arches and mouldings, a market building, small office blocks. Types follow the photographs listed in docs/LAGOS_CITY.md (LAG-03, LAG-04, LAG-06). Generic: shop signs carry generic words. Front at -Y."""
from __future__ import annotations
from kano_kit.geo import Part
from transport_kit.city import pane, tank, dish, aircon
from transport_kit import blocks as B
from . import patterns as PT
from .towers import mast

S = B.S
SIGNS = [S("sign_lag_fabrics", (0.62, 0.10, 0.10), B.WHITE_C, ["LACE & FABRICS"]), S("sign_lag_shoes", (0.10, 0.20, 0.50), (0.99, 0.84, 0.20), ["SHOES  BAGS"]), S("sign_lag_electr", (0.95, 0.72, 0.10), (0.10, 0.10, 0.12), ["ELECTRONICS"]),
         S("sign_lag_wears", (0.12, 0.42, 0.26), B.WHITE_C, ["BABY WEARS"]), S("sign_lag_jewel", (0.10, 0.10, 0.12), (0.90, 0.72, 0.30), ["JEWELLERY"]), S("sign_lag_food", (0.80, 0.30, 0.08), B.WHITE_C, ["MAMA PUT", "HOT RICE"]),
         S("sign_lag_print", (0.16, 0.36, 0.62), B.WHITE_C, ["PRINTING"]), S("sign_lag_cosm", (0.60, 0.16, 0.42), B.WHITE_C, ["COSMETICS"]), S("sign_lag_pos", (0.90, 0.90, 0.86), (0.10, 0.36, 0.20), ["POS  CASH"])]


def shops(p, x0, x1, y, h, lod, seed):
    """A row of narrow lock-up shops along the pavement: shutters, open fronts, painted boards, a sagging zinc awning."""
    n = max(2, int(round((x1 - x0) / 3.0))); w = (x1 - x0) / n
    for i in range(n):
        cx = x0 + w * (i + 0.5); pane(p, "-y", cx, y, 0.1, w - 0.4, h - 1.2, ("shutter_steel", "glass_shop", "interior_dark")[(i * 2 + seed) % 3], 0.06)
        if lod == 0: B.sign(p, "-y", cx, y, h - 1.0, w - 0.3, 0.75, SIGNS[(i * 4 + seed) % len(SIGNS)], proud=0.10)
    if lod == 0:
        for i in range(0, n, 2):
            cx = x0 + w * (i + 0.5); p.face_n([(cx - w * 0.48, y - 1.7, h - 1.55), (cx + w * 0.48, y - 1.7, h - 1.45), (cx + w * 0.48, y - 0.08, h - 1.05), (cx - w * 0.48, y - 0.08, h - 1.05)], "roof_lagos_rust", (0, -0.2, 1))
            p.face_n([(cx - w * 0.48, y - 1.7, h - 1.57), (cx + w * 0.48, y - 1.7, h - 1.47), (cx + w * 0.48, y - 0.08, h - 1.07), (cx - w * 0.48, y - 0.08, h - 1.07)], "roof_lagos_rust", (0, 0.2, -1))


def tenement(name, W, D, nf, wall, balc, roof, seed, lod, arch=None, hip=True):
    """A tenement W x D with nf floors over the shops: balconies the whole width on some floors, single ones on others, shuttered windows, pipes, tanks."""
    p = Part(name); x0, x1, y0, y1 = -W / 2, W / 2, -D / 2 + 1.0, D / 2; g, sh = 3.8, 3.05; zt = g + sh * nf
    p.box(x0, y0, 0.0, x1, y1, zt, wall, skip=("bottom",) + (() if not hip else ("top",)))
    if hip: B.hip_roof(p, x0, y0, x1, y1, zt, min(W, D) * 0.20, roof, over=0.7)
    if lod >= 2: return p
    shops(p, x0 + 0.2, x1 - 0.2, y0, g, lod, seed)
    nb = max(2, int(round(W / 3.4))); w = W / nb
    for f in range(nf):
        z = g + sh * f; full = (f + seed) % 3 != 2
        if full:
            p.box(x0 - 0.1, y0 - 1.35, z - 0.16, x1 + 0.1, y0, z + 0.02, "concrete", skip=("back",))
            if lod == 0:
                p.box(x0 - 0.1, y0 - 1.35, z + 0.02, x1 + 0.1, y0 - 1.27, z + 0.95, balc, skip=("bottom",))
                for k in range((nb + 1) if ((f == nf - 1 and hip) or (f < nf - 1 and (f + 1 + seed) % 3 != 2)) else 0): xx = min(max(x0 + w * k, x0), x1 - 0.18); p.box(xx, y0 - 1.33, z + 0.95, xx + 0.18, y0 - 1.15, z + sh - 0.16, wall, skip=("bottom", "top"))
        for k in range(nb):
            cx = x0 + w * (k + 0.5); door = full and (k + f) % 2 == 0
            pane(p, "-y", cx, y0, z + (0.05 if door else 0.95), 1.0 if door else 1.35, 2.15 if door else 1.25, arch if arch and not door else ("wood_door" if door else "window_timber"), 0.05)
            if lod == 0 and (k * 3 + f * 5 + seed) % 7 == 0: p.box(cx - 0.7, y0 - 1.26, z + 0.35, cx + 0.8, y0 - 1.24, z + 1.35, ("fabric_red", "fabric_white", "paint_sky", "lag_yellow")[(k + f + seed) % 4], skip=()) if full else aircon(p, "-y", cx + 1.1, y0, z + 1.0)
        for s, face in ((x0, "-x"), (x1, "+x")):
            for k in range(max(1, int(D / 4.0))): pane(p, face, y0 + 2.0 + 4.0 * k, s, z + 0.95, 1.2, 1.25, "window_timber", 0.05)
        if lod == 0:
            for k in range(nb): pane(p, "+y", x0 + w * (k + 0.5), y1, z + 0.95, 1.2, 1.2, "window_timber", 0.05)
    if lod == 0:
        p.tube((x0 + 0.5, y0 - 0.12, g), (x0 + 0.5, y0 - 0.12, zt), 0.06, 0.06, 5, "metal_galvanised", caps=(False, False)); p.tube((x1 - 0.8, y1 + 0.12, 0.0), (x1 - 0.8, y1 + 0.12, zt), 0.07, 0.07, 5, "metal_galvanised", caps=(False, False))
        if not hip: tank(p, x0 + 1.8, y1 - 1.8, zt, 0.8, 1.4); tank(p, x0 + 3.9, y1 - 1.8, zt, 0.8, 1.4); dish(p, x1 - 1.5, y0 + 1.5, zt); p.box(x1 - 4.0, y1 - 4.0, zt, x1 - 1.0, y1 - 1.0, zt + 2.5, wall, skip=("bottom",))
        else: dish(p, x1 - 1.0, y1 - 0.3, zt + 0.3)
    return p


def tenement_a(lod): return tenement("ten_a", 14.0, 12.0, 3, "lag_green", "lag_mint", "roof_lagos_rust", 0, lod)
def tenement_b(lod): return tenement("ten_b", 16.0, 13.0, 4, "lag_oxblood", "lag_brown", "roof_lagos_rust", 1, lod, hip=False)
def tenement_c(lod): return tenement("ten_c", 12.0, 12.0, 2, "lag_sand", "lag_white", "roof_lagos_blue", 2, lod)
def tenement_d(lod): return tenement("ten_d", 18.0, 14.0, 4, "lag_grey", "lag_grey", "roof_lagos_rust", 3, lod)
def tenement_e(lod): return tenement("ten_e", 13.0, 12.0, 3, "lag_pink", "lag_white", "roof_lagos_green", 4, lod)
def tenement_f(lod): return tenement("ten_f", 15.0, 12.0, 3, "lag_yellow", "lag_brown", "roof_lagos_red", 5, lod, hip=False)


def brazilian_a(lod):
    """A Brazilian house of the returnee quarter: two storeys in ochre and white, round arches with mouldings on both floors, a cornice, a scrolled pediment, a balcony over the door."""
    p = Part("braz"); W, D = 16.0, 14.0; x0, x1, y0, y1 = -W / 2, W / 2, -D / 2 + 0.6, D / 2; h1, h2 = 4.4, 8.6
    p.box(x0, y0, 0.0, x1, y1, h2, "lag_yellow", skip=("bottom", "top")); B.hip_roof(p, x0, y0 + 0.6, x1, y1, h2, 2.8, "roof_lagos_rust", over=0.3)
    if lod >= 2: return p
    n = 5; w = W / n
    for f, z in ((0, 0.1), (1, h1 + 0.35)):
        for k in range(n): pane(p, "-y", x0 + w * (k + 0.5), y0, z, 1.9, 3.3, "arch_yellow", 0.07)
    for s, face in ((x0, "-x"), (x1, "+x")):
        for z in (0.8, h1 + 0.8):
            for k in range(3): pane(p, face, y0 + 2.5 + 4.2 * k, s, z, 1.5, 2.5, "arch_yellow", 0.06)
    for z, o, hh in ((h1, 0.18, 0.28), (h2 - 0.35, 0.35, 0.40), (0.45, 0.10, 0.12)): p.box(x0 - o, y0 - o, z, x1 + o, y1 + o, z + hh, "lag_white", skip=())
    if lod == 0:
        for k in range(n + 1): x = min(max(x0 + w * k, x0 + 0.2), x1 - 0.2); p.box(x - 0.2, y0 - 0.14, 0.0, x + 0.2, y0, h2 - 0.35, "lag_white", skip=("bottom", "back"))
        p.box(-2.0, y0 - 1.1, h1 + 0.05, 2.0, y0, h1 + 0.25, "lag_white", skip=("back",)); 
        for k in range(9): p.tube((-1.9 + 0.475 * k, y0 - 1.0, h1 + 0.25), (-1.9 + 0.475 * k, y0 - 1.0, h1 + 1.1), 0.09, 0.05, 6, "lag_white", caps=(False, False))
        p.box(-2.0, y0 - 1.1, h1 + 1.1, 2.0, y0 - 0.9, h1 + 1.22, "lag_white", skip=())
        from transport_kit.common import prism_y
        prism_y(p, [(-4.0, h2 + 0.05), (4.0, h2 + 0.05), (3.2, h2 + 0.7), (1.9, h2 + 0.9), (1.2, h2 + 1.8), (0.0, h2 + 2.3), (-1.2, h2 + 1.8), (-1.9, h2 + 0.9), (-3.2, h2 + 0.7)], y0 - 0.1, y0 + 0.35, "lag_white")
        p.tube((0.0, y0 - 0.14, h2 + 1.15), (0.0, y0 - 0.1, h2 + 1.15), 0.42, 0.42, 14, "lag_yellow", caps=(True, False))
    return p


def market_house_a(lod):
    """A four-storey market building (Balogun type), 30 x 20 m: open galleries stacked with goods on every floor behind rails, a stair tower, a red roof."""
    p = Part("mkt"); x0, x1, y0, y1 = -15.0, 15.0, -8.0, 10.0; sh = 3.6; nf = 4; zt = sh * nf
    p.box(x0, y0 + 2.4, 0.0, x1, y1, zt, "lag_sand", skip=("bottom", "top")); B.hip_roof(p, x0, y0, x1, y1, zt, 3.2, "roof_lagos_red", over=0.6)
    if lod >= 2: p.box(x0, y0, sh, x1, y0 + 2.4, zt, "lag_sand", skip=("back", "top")); return p
    n = 10; w = 30.0 / n
    for f in range(nf):
        z = sh * f
        if f: p.box(x0, y0, z - 0.22, x1, y0 + 2.4, z, "concrete", skip=("back",)); p.box(x0, y0, z, x1, y0 + 0.1, z + 0.95, "lag_brown" if f % 2 else "lag_white", skip=("bottom",))
        for k in range(n):
            pane(p, "-y", x0 + w * (k + 0.5), y0 + 2.4, z + 0.05, w - 0.3, 2.6, ("glass_shop", "interior_dark", "shutter_steel", "glass_shop")[(k * 3 + f) % 4], 0.05)
            if lod == 0 and (k + f) % 2 == 0: B.sign(p, "-y", x0 + w * (k + 0.5), y0 + 2.4, z + 2.72, w - 0.4, 0.6, SIGNS[(k * 5 + f) % len(SIGNS)], proud=0.08)
            if lod == 0 and f and (k * 7 + f) % 3 == 0: p.box(x0 + w * k + 0.3, y0 + 0.12, z + 0.4, x0 + w * k + 2.4, y0 + 0.5, z + 1.7, ("fabric_red", "paint_sky", "lag_yellow", "fabric_white")[(k + f) % 4], skip=("bottom",))
    if lod == 0:
        for k in range(n + 1): x = min(max(x0 + w * k, x0 + 0.2), x1 - 0.2); p.box(x - 0.18, y0 + 0.02, 0.0, x + 0.18, y0 + 0.38, zt, "lag_sand", skip=("bottom", "top"))
        for f in range(nf):
            for s, face in ((x0, "-x"), (x1, "+x")):
                for k in range(3): pane(p, face, y0 + 5.0 + 4.5 * k, s, sh * f + 0.9, 1.8, 1.5, "window_plain", 0.05)
    return p


OFF = PT.style("fac_off", z0=4.2, sh=3.4, bay=3.0, win=(0.12, 0.88, 0.32, 0.82), panes=2, wall=(0.66, 0.64, 0.58), ac=0.35, glass_dark=(0.05, 0.06, 0.07), seed=41)
OFF2 = PT.style("fac_off2", z0=4.2, sh=3.4, bay=2.6, win=(0.06, 0.94, 0.38, 0.84), panes=2, wall=(0.44, 0.26, 0.20), slab_col=(0.76, 0.74, 0.68), ac=0.25, seed=43)


def office(name, W, D, nf, key, trim, lod, m=0.0):
    p = Part(name); x0, x1, y0, y1 = -W / 2, W / 2, -D / 2 + 1.5, D / 2; zt = 4.2 + 3.4 * nf
    p.box(x0, y0, 0.0, x1, y1, zt, key, skip=("bottom", "top")); p.box(x0, y0, zt - 0.02, x1, y1, zt, "concrete_dark", skip=("bottom", "front", "back", "left", "right"))
    if lod >= 2: return p
    from .towers import podium, roofscape, ledges
    podium(p, x0 + 0.1, y0 - 0.15, x1 - 0.1, y0, 4.2, lod, trim, cols=False, over=1.6); ledges(p, x0, y0, x1, y1, 4.2, 3.4, nf, 0.35, 0.3, trim, every=1 if lod == 0 else 3); roofscape(p, x0, y0, x1, y1, zt, lod, trim)
    if m: mast(p, x1 - 5, y1 - 5, zt, m, lod)
    return p


def office_mid_a(lod): return office("off_a", 22.0, 18.0, 6, OFF, "lag_white", lod, 8.0)
def office_mid_b(lod): return office("off_b", 26.0, 18.0, 8, OFF2, "lag_white", lod)
