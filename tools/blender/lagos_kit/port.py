"""A working sea port, from parts that any harbour city can use (docs/LAGOS_PORT_AND_RAIL.md; references LAG-10 to LAG-12): ships in sections, small boats, a harbour crane, a yard gantry, container stacks, a transit shed with a blue awning, a
gate, tanks and silos. Generic: no company, no brand, no ship's name. Front (the road or the quay) at -Y; boats and ships look towards +X. Everything afloat has its origin DRAFT metres below the water line, so its hull goes into the water."""
from __future__ import annotations
import math
import numpy as np
from mathutils import Matrix
from kano_kit.geo import Part
from transport_kit.city import pane
from transport_kit import blocks as B
from transport_kit import surface as SB
from transport_kit.family_k import prism_y
from aro_blender import materials as AM

REF = ["LAG-10", "LAG-11", "LAG-12"]; DRAFT = 1.0
for _k, _c in {"ship_blue": (0.07, 0.13, 0.27), "ship_red": (0.44, 0.13, 0.08), "ship_boot": (0.36, 0.07, 0.06), "ship_deck": (0.40, 0.20, 0.15), "ship_white": (0.78, 0.78, 0.75), "crane_yellow": (0.86, 0.56, 0.05), "crane_blue": (0.08, 0.27, 0.52), "crane_orange": (0.84, 0.31, 0.06),
               "vest_orange": (0.90, 0.33, 0.05), "boat_blue": (0.10, 0.34, 0.60), "awning_blue": (0.04, 0.24, 0.66), "tank_white": (0.76, 0.76, 0.73), "tug_black": (0.07, 0.07, 0.08), "tug_red": (0.62, 0.12, 0.09), "works_orange": (0.90, 0.34, 0.06)}.items():
    AM.LIBRARY.setdefault(_k, (_c, 0.5, 0.0, 0.0, "surface bake only: painted steel of the port, " + _k)); SB.PATTERN[_k] = SB._painted_metal
for _k, _c in {"skin_dark": (0.16, 0.09, 0.06), "shirt_white": (0.72, 0.71, 0.68), "shirt_teal": (0.08, 0.36, 0.38), "shirt_yellow": (0.80, 0.62, 0.12)}.items(): AM.LIBRARY.setdefault(_k, (_c, 0.85, 0.0, 0.0, "surface bake only: a passenger")); SB.PATTERN[_k] = SB._cloth
WHITE, GAL, GLS, CON, CDK, BLK, BOOT, DECK = "ship_white", "metal_galvanised", "glass_dark", "concrete", "concrete_dark", "tug_black", "ship_boot", "ship_deck"

# ------------------------------------------------------------------------------------------------------------------------------------------------ stacked containers, painted on plain boxes
CARGO = np.array([[0.46, 0.13, 0.08], [0.44, 0.17, 0.09], [0.07, 0.17, 0.36], [0.09, 0.23, 0.42], [0.56, 0.57, 0.56], [0.70, 0.70, 0.67], [0.74, 0.29, 0.07], [0.08, 0.30, 0.22], [0.10, 0.38, 0.40], [0.62, 0.48, 0.12], [0.40, 0.11, 0.10], [0.30, 0.31, 0.33]])
CL, CW, CH = 12.19, 2.5, 2.6


def _cargo(X, c, w, seed=71):
    """Containers in rows and tiers on one large face: each its own colour, ribs, a dark joint round it, rust and dust; on a face of ends (w = CW) the two doors with their bars; `w` is the width of one container along the face."""
    top = np.abs(X["nz"]) > 0.5; P = X["P"]; a = X["u"]; hh = np.where(top, CW, CH); row = np.floor(X["v"] / hh); f = (X["v"] / hh) % 1.0; ww = np.where(top, CL, w)
    k = np.floor(a / ww + 1000.0); u = (a / ww) % 1.0; tag = X["fid"] * 13 + top * 5
    half = ((SB.cell_hash(k, row, tag, seed) < 0.35) | (X["fw"] < 7.0)) & (ww > 6.0); sub = np.where(half, np.floor(u * 2.0), 0.0); uu = np.where(half, (u * 2.0) % 1.0, u); wl = np.where(half, ww / 2, ww)      # some places hold two short boxes
    col = CARGO[(SB.cell_hash(k * 2 + sub, row, tag, seed + 3) * 11.999).astype(int)] * (0.86 + 0.26 * SB.cell_hash(k * 2 + sub, row, tag, seed + 5))[:, None]
    d = np.minimum(np.minimum(uu, 1 - uu) * wl, np.minimum(f, 1 - f) * hh); joint = 1.0 - SB.smooth(0.03, 0.06, d); frame = 1.0 - SB.smooth(0.12, 0.15, d)
    rib = 0.5 + 0.5 * np.cos(2 * np.pi * uu * wl / 0.28); doors = (ww < 3.0) & ~top; bars = doors & ((np.abs(np.abs(uu - 0.5) - 0.14) < 0.012) | (np.abs(np.abs(uu - 0.5) - 0.32) < 0.012) | (np.abs(uu - 0.5) < 0.008)); rib = np.where(doors, 0.6, rib)
    m = SB.fbm(P, 0.6, 3, seed) - 0.5; rust = SB.smooth(0.60, 0.80, SB.fbm(P, 1.7, 3, seed + 9)); rgb = col * (0.80 + 0.22 * rib * (1 - frame) + 0.14 * frame + 0.22 * m)[:, None]
    rgb = np.where(bars[:, None], rgb * 0.55 + 0.18, rgb); rgb = rgb * (1 - 0.45 * rust[:, None]) + np.array([0.30, 0.15, 0.08]) * (0.45 * rust)[:, None]; rgb = rgb * (1.0 - 0.80 * joint)[:, None]
    dust = top * 0.28; rgb = rgb * (1 - dust[:, None]) + SB.DUST * (dust * 0.8)[:, None]
    return rgb, 0.012 * rib - 0.03 * joint, np.full(len(a), 0.38)


for _k, _w in (("cargo_side", CL), ("cargo_end", CW)): AM.LIBRARY.setdefault(_k, ((0.35, 0.26, 0.22), 0.6, 0.0, 0.0, "surface bake only: stacked containers of many colours")); SB.PATTERN[_k] = lambda X, c, _w=_w: _cargo(X, c, _w)


def cargo(p, x0, y0, z0, nx, ny, nz):
    """A block of containers lying along X: nx long, ny wide, nz high, drawn as one box."""
    x1, y1, z1 = x0 + nx * CL, y0 + ny * CW, z0 + nz * CH
    p.box(x0, y0, z0, x1, y1, z1, "cargo_side", skip=("bottom", "left", "right")); p.box(x0, y0, z0, x1, y1, z1, "cargo_end", skip=("bottom", "top", "front", "back"))


def stack(lod, plan):
    """A block of the container yard: `plan` gives the tiers of each of its six rows."""
    p = Part("stack")
    run = []                                                                                           # neighbouring rows of one height are one box
    for r, t in enumerate(plan):
        if run and run[-1][2] == t: run[-1][1] = r + 1
        else: run.append([r, r + 1, t])
    if lod == 2: cargo(p, -CL / 2, -7.5, 0.0, 1, 6, max(set(plan), key=lambda t: (list(plan).count(t), t))); return p
    for a, b, t in run: cargo(p, -CL / 2, -7.5 + a * CW, 0.0, 1, b - a, t)
    if lod == 0:                                                                                       # the locking bars of the doors at both ends
        for r, t in enumerate(plan):
            for k in range(t):
                for q in (-0.35, 0.35): s = 1 if (r * 3 + k) % 2 else -1; x = s * CL / 2; y = -7.5 + CW * (r + 0.5) + q; z = k * CH; p.box(x, y - 0.03, z + 0.2, x + s * 0.06, y + 0.03, z + 2.4, GAL, skip=("bottom", "top", "left" if s > 0 else "right"))
    return p


def stack_a(lod): return stack(lod, (3, 4, 4, 4, 3, 2))
def stack_b(lod): return stack(lod, (4, 5, 5, 4, 4, 3))
def stack_c(lod): return stack(lod, (2, 3, 3, 1, 2, 2))


# ------------------------------------------------------------------------------------------------------------------------------------------------ ships, in sections that join end to end
HB, FREE = 14.5, 10.5                                                                                  # half beam; the deck above the origin


def _hull(p, sect, key, lod, close=(False, False)):
    """The skin of a hull from cross-sections (x, half width at the water, half width at the deck, deck height): red below the water line, the ship's colour above it."""
    for (xa, wa, da, ha), (xb, wb, db, hb) in zip(sect, sect[1:]):
        for s in (-1, 1):
            for z0, z1, k in ((0.0, 2.1, BOOT), (2.1, None, key)):
                za, zb = (ha if z1 is None else z1), (hb if z1 is None else z1); f = lambda w, d, h, z: w + (d - w) * (z / h) ** 1.5
                q = [(xa, s * f(wa, da, ha, z0), z0), (xb, s * f(wb, db, hb, z0), z0), (xb, s * f(wb, db, hb, zb), zb), (xa, s * f(wa, da, ha, za), za)]; p.face(q if s < 0 else q[::-1], k)
        p.face([(xa, -da, ha - 0.9), (xb, -db, hb - 0.9), (xb, db, hb - 0.9), (xa, da, ha - 0.9)], DECK)
        if lod < 2:
            for s in (-1, 1): q = [(xa, s * (da - 0.12), ha - 0.9), (xb, s * (db - 0.12), hb - 0.9), (xb, s * db, hb), (xa, s * da, ha)]; p.face(q[::-1] if s < 0 else q, key)
    for (x, w, d, h), on, sx in ((sect[0], close[0], -1), (sect[-1], close[1], 1)):
        if on: q = [(x, -w, 0.0), (x, w, 0.0), (x, d, h), (x, -d, h)]; p.face(q if sx > 0 else q[::-1], key)


def ship_bow(lod, key):
    """The first 50 m: a flared bow under a raised forecastle, winches, a foremast, the anchor in its pocket."""
    p = Part("bow"); n = 12 if lod == 0 else 6 if lod == 1 else 2; sect = []
    for i in range(n + 1):
        t = i / n; x = -25.0 + 50.0 * t; w = HB * max(0.0, 1 - max(0.0, (t - 0.08) / 0.84) ** 2.0); d = HB * max(0.03, 1 - max(0.0, (t - 0.30) / 0.70) ** 2.6); h = FREE + (0.0 if t < 0.44 else 3.4 * min(1.0, (t - 0.44) / 0.10) + 1.4 * max(0.0, (t - 0.6) / 0.4)); sect.append((x + (0.0 if t < 0.9 else 3.0 * (t - 0.9) / 0.1), w, d, h))
    _hull(p, sect, key, lod)
    if lod < 2:
        p.box(-3.4, -HB * 0.86, FREE - 0.9, -3.0, HB * 0.86, FREE + 2.6, WHITE, skip=("bottom",)); p.tube((9.0, 0, FREE + 2.4), (9.0, 0, FREE + 14.0), 0.32, 0.16, 6, WHITE); p.box(8.7, -2.2, FREE + 11.0, 9.3, 2.2, FREE + 11.3, WHITE, skip=())
        for s in (-1, 1): p.tube((14.0, s * 3.4, FREE + 3.4), (14.0, s * 5.8, FREE + 3.4), 0.8, 0.8, 8, GAL); p.box(12.8, s * 4.6 - 1.7, FREE + 2.4, 15.2, s * 4.6 + 1.7, FREE + 2.9, DECK, skip=("bottom",))
        cargo(p, -22.5, -5 * CW, FREE + 0.6, 1, 10, 3); p.box(-23.0, -12.8, FREE - 0.9, -9.8, 12.8, FREE + 0.6, GAL, skip=("bottom",))
    else: cargo(p, -22.5, -5 * CW, FREE + 0.6, 1, 10, 3)
    if lod == 0:
        for s in (-1, 1): p.box(15.0, s * 8.9 - 0.35, 7.0, 16.6, s * 8.9 + 0.35, 9.2, BLK, skip=())
        for k in range(9):
            for s in (-1, 1): x = -21.0 + 2.4 * k; p.box(x - 0.05, s * 14.0 - 0.05, FREE - 0.9, x + 0.05, s * 14.0 + 0.05, FREE + 1.0, WHITE, skip=("bottom",))
    return p


def ship_bow_a(lod): return ship_bow(lod, "ship_blue")


def _mid(p, key, lod, L=50.0): _hull(p, [(-L / 2, HB, HB, FREE), (L / 2, HB, HB, FREE)], key, lod)


def ship_mid_box_a(lod):
    """50 m of a container ship: four bays on their hatches, five to six tiers above the deck, lashing bridges between them."""
    p = Part("midbox"); _mid(p, "ship_blue", lod); tiers = ((5, 6, 5), (6, 5, 6), (4, 6, 5), (5, 5, 4))
    if lod == 2: cargo(p, -24.4, -5.5 * CW, FREE + 0.3, 4, 11, 5); return p
    for b, t3 in enumerate(tiers):
        x = -24.6 + 12.35 * b; p.box(x - 0.05, -12.9, FREE - 0.9, x + 12.2, 12.9, FREE + 0.9, GAL, skip=("bottom",)) if lod < 2 else None
        for (a, n), t in zip(((-5.5, 3), (-2.5, 5), (2.5, 3)), t3): cargo(p, x, a * CW, FREE + 0.9, 1, n, t)
    if lod == 0:
        for b in range(1, 4):
            x = -24.6 + 12.35 * b - 0.08
            for s in (-1, 1): p.box(x - 0.12, s * 14.0 - 0.15, FREE - 0.9, x + 0.12, s * 14.0 + 0.15, FREE + 8.6, GAL, skip=("bottom",)); [p.box(x - 0.10, s * 13.4 - 0.5, FREE + z, x + 0.10, s * 13.4 + 0.5, FREE + z + 0.12, GAL, skip=()) for z in (2.0, 4.6, 7.2)]
        for k in range(12):
            for s in (-1, 1): x = -23.6 + 4.3 * k; p.box(x - 0.05, s * 14.2 - 0.05, FREE - 0.9, x + 0.05, s * 14.2 + 0.05, FREE + 0.6, WHITE, skip=("bottom",))
    return p


def ship_mid_bulk_b(lod):
    """50 m of a bulk carrier: two hatches with folded covers, a deck crane with its grab boom laid along the ship."""
    p = Part("midbulk"); _mid(p, "ship_red", lod)
    if lod == 2: p.box(-22.6, -8.6, FREE - 0.9, 22.6, 8.6, FREE + 1.6, DECK, skip=("bottom",)); p.box(-1.6, -1.6, FREE + 1.6, 1.6, 1.6, FREE + 17.0, WHITE, skip=("bottom",)); return p
    for s in (-1, 1): p.box(s * 13.4 - 9.6, -8.4, FREE - 0.9, s * 13.4 + 9.6, 8.4, FREE + 1.1, DECK, skip=("bottom",)); p.box(s * 13.4 - 9.0, -8.9, FREE + 1.1, s * 13.4 + 9.0, 8.9, FREE + 1.7, GAL, skip=()); [p.box(s * 13.4 - 9.0 + 3.6 * k - 0.1, -9.0, FREE + 1.1, s * 13.4 - 9.0 + 3.6 * k + 0.1, 9.0, FREE + 1.82, DECK, skip=("bottom",)) for k in range(1, 5)] if lod == 0 else None
    p.tube((0, 0, FREE - 0.9), (0, 0, FREE + 13.0), 1.5, 1.3, 10 if lod == 0 else 6, WHITE); p.box(-2.0, -1.9, FREE + 13.0, 2.0, 1.9, FREE + 17.0, WHITE, skip=())
    boom = 0.55 if lod < 2 else 0.7
    p.tube((1.6, 0, FREE + 13.8), (23.5, 0, FREE + 20.0), boom, boom * 0.6, 4, "crane_yellow", smooth=False)
    if lod < 2: p.tube((0.0, 0, FREE + 17.0), (23.0, 0, FREE + 20.3), 0.07, 0.07, 4, BLK, smooth=False); pane(p, "+x", 0.0, 2.0, FREE + 14.2, 2.2, 1.8, GLS, 0.06)
    if lod == 0:
        for k in range(12):
            for s in (-1, 1): x = -24.0 + 4.36 * k; p.box(x - 0.05, s * 14.1 - 0.05, FREE - 0.9, x + 0.05, s * 14.1 + 0.05, FREE + 0.7, WHITE, skip=("bottom",))
    return p


def ship_stern(lod, key):
    """The last 40 m: a white deckhouse of seven storeys with its bridge and wings, a funnel, an orange lifeboat on its slide, the flat transom."""
    p = Part("stern"); sect = [(-20.0, 11.6, 13.4, FREE + 0.6), (-13.0, 13.4, 14.3, FREE + 0.6), (-4.0, HB, HB, FREE), (20.0, HB, HB, FREE)] if lod < 2 else [(-20.0, 12.0, 14.0, FREE), (20.0, HB, HB, FREE)]
    _hull(p, sect, key, lod, (True, False)); z0, sh = FREE - 0.9, 2.9; x0, x1 = -4.5, 8.5
    if lod == 2: p.box(x0, -11.0, z0, x1, 11.0, z0 + sh * 8, WHITE, skip=("bottom",)); p.box(-12.8, -3.2, z0, -7.0, 3.2, z0 + 21.5, key, skip=("bottom",)); return p
    p.box(x0, -11.0, z0, x1, 11.0, z0 + sh * 7, WHITE, skip=("bottom",)); p.box(x0 + 1.5, -14.4, z0 + sh * 7, x1 + 0.8, 14.4, z0 + sh * 7 + 0.5, WHITE, skip=()); p.box(x0 + 3.0, -9.5, z0 + sh * 7 + 0.5, x1, 9.5, z0 + sh * 8 + 0.4, WHITE, skip=("bottom",))
    p.box(-13.0, -3.4, z0, -6.4, 3.4, z0 + 17.5, WHITE, skip=("bottom",)); p.box(-12.6, -3.0, z0 + 17.5, -7.0, 3.0, z0 + 21.5, key, skip=("bottom",))
    p.box(x1 - 0.05, -9.4, z0 + sh * 7 + 1.4, x1 + 0.06, 9.4, z0 + sh * 7 + 2.7, GLS, skip=("bottom", "top", "back", "left"))
    for f in range(1, 7):
        z = z0 + sh * f; p.box(x0 - 0.25, -11.3, z - 0.10, x1 + 0.3, 11.3, z + 0.06, GAL, skip=()) if lod == 0 else None
        n = 8 if lod == 0 else 4
        for k in range(n): pane(p, "+x", -9.6 + 19.2 * (k + 0.5) / n, x1, z + 0.95, 1.1 if lod == 0 else 1.6, 1.0, GLS, 0.05)
        for s in (-1, 1):
            for x in ((-2.4, 1.4, 5.2) if lod == 0 else (1.4,)): pane(p, "+y" if s > 0 else "-y", x, s * 11.0, z + 0.95, 1.0, 1.0, GLS, 0.05)
    for s in (-1, 1): p.box(x1 - 2.6, s * 13.0 - 1.3, z0 + sh * 7 + 0.5, x1 + 0.4, s * 13.0 + 1.3, z0 + sh * 7 + 1.7, WHITE, skip=("bottom",))
    p.tube((3.0, 0, z0 + sh * 8 + 0.4), (3.0, 0, z0 + sh * 8 + 9.0), 0.30, 0.14, 6, WHITE); p.box(2.8, -2.4, z0 + sh * 8 + 5.0, 3.2, 2.4, z0 + sh * 8 + 5.3, WHITE, skip=()); p.box(2.3, -1.6, z0 + sh * 8 + 6.4, 2.6, 1.6, z0 + sh * 8 + 6.8, BLK, skip=())
    p.tube((-17.5, 0, FREE + 3.0), (-10.5 - 3.5, 0, FREE + 6.6), 1.25, 1.25, 8, "vest_orange")
    if lod == 0:
        for k in range(6): x = -3.4 + 2.2 * k; [p.box(x - 0.05, s * 11.25 - 0.05, z0 + sh * f + 0.06, x + 0.05, s * 11.25 + 0.05, z0 + sh * f + 1.0, WHITE, skip=("bottom", "top")) for s in (-1, 1) for f in (2, 4, 6)]
    for y in (-1.9, 1.9): p.box(-18.5, y - 0.15, z0, -18.1, y + 0.15, FREE + 3.2, GAL, skip=("bottom",))
    cargo(p, 11.2, -5 * CW, FREE + 0.6, 0.5, 10, 4) if key == "ship_blue" else p.box(10.5, -7.0, z0, 18.5, 7.0, FREE + 1.4, DECK, skip=("bottom",))
    return p


def ship_stern_a(lod): return ship_stern(lod, "ship_blue")
def ship_stern_b(lod): return ship_stern(lod, "ship_red")


def ship_bow_b(lod):
    """The bow of the bulk carrier: the same hull in rust red, a clear deck."""
    p = Part("bow"); n = 12 if lod == 0 else 6 if lod == 1 else 2; sect = []
    for i in range(n + 1):
        t = i / n; w = HB * max(0.0, 1 - max(0.0, (t - 0.08) / 0.84) ** 2.0); d = HB * max(0.03, 1 - max(0.0, (t - 0.30) / 0.70) ** 2.6); h = FREE + (0.0 if t < 0.44 else 3.4 * min(1.0, (t - 0.44) / 0.10) + 1.4 * max(0.0, (t - 0.6) / 0.4)); sect.append((-25.0 + 50.0 * t + (0.0 if t < 0.9 else 3.0 * (t - 0.9) / 0.1), w, d, h))
    _hull(p, sect, "ship_red", lod); p.box(-22.0, -8.4, FREE - 0.9, -6.0, 8.4, FREE + 1.7, GAL, skip=("bottom",))
    if lod < 2: p.tube((9.0, 0, FREE + 2.4), (9.0, 0, FREE + 14.0), 0.32, 0.16, 6, WHITE); p.box(8.7, -2.2, FREE + 11.0, 9.3, 2.2, FREE + 11.3, WHITE, skip=())
    if lod == 0:
        for s in (-1, 1): p.tube((14.0, s * 3.4, FREE + 3.4), (14.0, s * 5.8, FREE + 3.4), 0.8, 0.8, 8, GAL); p.box(15.0, s * 8.9 - 0.35, 7.0, 16.6, s * 8.9 + 0.35, 9.2, BLK, skip=())
        for k in range(9):
            for s in (-1, 1): x = -21.0 + 2.4 * k; p.box(x - 0.05, s * 14.0 - 0.05, FREE - 0.9, x + 0.05, s * 14.0 + 0.05, FREE + 1.0, WHITE, skip=("bottom",))
    return p


# ------------------------------------------------------------------------------------------------------------------------------------------------ boats
def person(p, x, y, z, lod, shirt="vest_orange", stand=False, yaw=0.0):
    """A seated (or standing) figure of a few shapes, for a boat that is seen from the road."""
    h = 0.85 if stand else 0.0
    if lod == 0: p.tube((x, y, z + h * 0.95), (x, y, z + h + 0.62), 0.20, 0.17, 7, shirt); p.blob((x, y, z + h + 0.80), (0.115, 0.115, 0.14), "skin_dark", subdiv=1)
    else: p.box(x - 0.18, y - 0.18, z + h * 0.95, x + 0.18, y + 0.18, z + h + 0.62, shirt, skip=("bottom",)); p.box(x - 0.1, y - 0.1, z + h + 0.62, x + 0.1, y + 0.1, z + h + 0.92, "skin_dark", skip=("bottom",)) if lod == 1 else None
    if stand:
        for s in (-1, 1): p.box(x - 0.08, y + s * 0.1 - 0.07, z, x + 0.08, y + s * 0.1 + 0.07, z + 0.85, "ship_blue", skip=("bottom", "top"))


def _boat(p, L, w, z0, h, key, lod, inner=None, bow=0.9, band=None):
    """An open hull of planks or fibreglass: flat bottom, flared sides, a raised pointed bow, a square stern."""
    n = 10 if lod == 0 else 6 if lod == 1 else 3; s = []
    for i in range(n + 1): t = i / n; f = 1 - max(0.0, (t - 0.45) / 0.55) ** 2.2; s.append((-L / 2 + L * t, max(0.03, w * f), z0 + h + bow * max(0.0, (t - 0.5) / 0.5) ** 2))
    for (xa, wa, za), (xb, wb, zb) in zip(s, s[1:]):
        for q in (-1, 1):
            f = [(xa, q * wa * 0.62, 0.0), (xb, q * wb * 0.62, 0.0), (xb, q * wb, zb), (xa, q * wa, za)]; p.face(f if q < 0 else f[::-1], key)
            if band and lod < 2: f = [(xa, q * (wa + 0.015), za - 0.30), (xb, q * (wb + 0.015), zb - 0.30), (xb, q * (wb + 0.02), zb - 0.05), (xa, q * (wa + 0.02), za - 0.05)]; p.face(f if q < 0 else f[::-1], band)
            if inner and lod < 2: f = [(xa, q * wa * 0.60, z0), (xb, q * wb * 0.60, z0), (xb, q * (wb - 0.05), zb), (xa, q * (wa - 0.05), za)]; p.face(f[::-1] if q < 0 else f, inner)
        z = z0 if inner else za; p.face([(xa, -wa * (0.8 if inner else 1), z), (xb, -wb * (0.8 if inner else 1), z if inner else zb), (xb, wb * (0.8 if inner else 1), z if inner else zb), (xa, wa * (0.8 if inner else 1), z)], inner or key)
    x, wa, za = s[0]; p.face([(x, wa * 0.62, 0.0), (x, -wa * 0.62, 0.0), (x, -wa, za), (x, wa, za)], key)
    return s


def _flat(p, L, w, h, key):
    """A boat seen from very far: a pointed block."""
    q = [(-L / 2, -w), (L * 0.28, -w), (L / 2, 0.0), (L * 0.28, w), (-L / 2, w)]; p.prism(q, 0.0, h, key)


def boat_banana_a(lod):
    """The open passenger boat of the lagoon, 13 m: two rows of people in orange life vests, a steersman at the outboard."""
    p = Part("banana"); _boat(p, 13.0, 1.05, 0.95, 0.75, "boat_blue", lod, "timber_weathered", 0.7, "danfo_yellow"); rows = 8 if lod == 0 else 5 if lod == 1 else 0
    for k in range(rows):
        x = -4.2 + 7.2 * k / max(1, rows - 1); p.box(x - 0.16, -0.85, 1.25, x + 0.16, 0.85, 1.32, "timber_weathered", skip=())
        for s in (-1, 1): person(p, x, s * 0.42, 1.30, lod)
    if lod == 2: p.box(-4.4, -0.7, 1.2, 3.2, 0.7, 2.05, "vest_orange", skip=("bottom",))
    person(p, -5.6, 0.0, 1.0, lod, "shirt_white", True); p.box(-6.95, -0.22, 0.5, -6.45, 0.22, 1.95, BLK, skip=())
    return p


def boat_ferry_a(lod):
    """A small passenger ferry, 17 m: white fibreglass hull with a blue band, a roof on posts over the benches, a cabin at the front, two outboards."""
    p = Part("ferry"); _boat(p, 17.0, 1.9, 1.35, 0.55, WHITE, lod, None, 0.8, "boat_blue"); z = 1.9
    p.box(-7.4, -1.75, z + 2.05, 4.2, 1.75, z + 2.2, WHITE, skip=()); p.box(2.4, -1.35, z, 5.0, 1.35, z + 2.05, WHITE, skip=("bottom",)); p.box(-7.5, -1.8, z + 1.95, 4.3, 1.8, z + 2.06, "boat_blue", skip=("bottom", "top"))
    if lod < 2:
        for x in (-7.2, -4.0, -0.8, 2.3):
            for s in (-1, 1): p.box(x - 0.04, s * 1.66 - 0.04, z, x + 0.04, s * 1.66 + 0.04, z + 2.05, GAL, skip=("bottom", "top"))
        pane(p, "+x", 0.0, 5.0, z + 0.9, 2.2, 0.95, GLS, 0.05); [pane(p, "+y" if s > 0 else "-y", 3.7, s * 1.35, z + 0.9, 1.9, 0.9, GLS, 0.05) for s in (-1, 1)]
        for k in range(7 if lod == 0 else 4):
            x = -6.4 + 7.8 * k / (6 if lod == 0 else 3)
            for y in ((-1.2, -0.5, 0.5, 1.2) if lod == 0 else (-0.9, 0.9)): person(p, x, y, z + 0.35, lod, ("vest_orange", "vest_orange", "shirt_teal", "vest_orange")[(k + int(y * 2)) % 4])
        for s in (-1, 1): p.box(-9.1, s * 0.7 - 0.24, 0.6, -8.5, s * 0.7 + 0.24, 2.4, BLK, skip=())
        p.box(-7.4, -1.88, z + 0.35, 2.3, -1.80, z + 0.85, "boat_blue", skip=()); p.box(-7.4, 1.80, z + 0.35, 2.3, 1.88, z + 0.85, "boat_blue", skip=())
    else: p.box(-7.0, -1.4, z, 2.2, 1.4, z + 1.2, "vest_orange", skip=("bottom",))
    return p


def boat_canoe_a(lod):
    """A fisherman's plank canoe, 8 m: one man standing with his pole, one seated by a heap of net."""
    p = Part("canoe")
    if lod == 2: _flat(p, 8.0, 0.55, 1.5, "timber_weathered"); p.box(-2.8, -0.2, 0.0, -2.4, 0.2, 2.9, "shirt_yellow", skip=("bottom",)); return p
    _boat(p, 8.0, 0.62, 0.9, 0.55, "timber_weathered", lod, "timber_weathered", 0.45, "paint_green_dark")
    person(p, -2.6, 0.0, 0.95, lod, "shirt_yellow", True); person(p, 0.9, 0.0, 1.1, lod, "shirt_teal")
    if lod < 2: p.blob((-0.6, 0.0, 1.2), (0.75, 0.42, 0.32), "tarp_olive", subdiv=2 if lod == 0 else 1, jitter=0.15, seed=3); p.tube((-2.35, 0.25, 4.3), (-3.1, 0.75, 0.2), 0.025, 0.03, 4, "timber_weathered", smooth=False)
    return p


def boat_tug_a(lod):
    """A harbour tug, 26 m: black hull hung with tyres, red bulwark line, a white wheelhouse with glass all round, two funnels, a mast."""
    p = Part("tug")
    if lod == 2: _flat(p, 26.0, 4.4, 3.3, BLK); p.box(-3.5, -2.9, 3.3, 7.0, 2.9, 5.0, WHITE, skip=("bottom",)); p.box(0.4, -2.3, 5.0, 5.4, 2.3, 7.7, WHITE, skip=("bottom",)); p.box(-2.7, -2.2, 5.0, -1.7, 2.2, 8.2, "tug_red", skip=("bottom",)); return p
    n = 9 if lod == 0 else 6 if lod == 1 else 3; s = []
    for i in range(n + 1): t = i / n; s.append((-13.0 + 26.0 * t, 4.0 * max(0.05, 1 - max(0.0, (t - 0.42) / 0.58) ** 2.6), 4.5 * max(0.08, 1 - max(0.0, (t - 0.5) / 0.5) ** 3.0), 2.9 + 1.9 * max(0.0, (t - 0.45) / 0.55) ** 1.4))
    _hull(p, s, BLK, lod, (True, False)); p.box(-3.5, -2.9, 2.0, 7.0, 2.9, 4.9, WHITE, skip=("bottom",)); p.box(0.4, -2.2, 4.9, 5.4, 2.2, 7.6, WHITE, skip=("bottom",)); p.box(0.0, -2.6, 7.6, 5.9, 2.6, 7.8, "tug_red", skip=())
    for s_ in (-1, 1): p.tube((-2.2, s_ * 1.7, 4.9), (-2.2, s_ * 1.7, 8.2), 0.5, 0.45, 8 if lod == 0 else 5, "tug_red")
    if lod < 2:
        p.box(0.36, -2.24, 6.2, 5.44, 2.24, 7.2, GLS, skip=("bottom", "top")); p.tube((2.8, 0, 7.8), (2.8, 0, 12.6), 0.14, 0.07, 6, WHITE); p.box(2.7, -1.2, 10.6, 2.9, 1.2, 10.8, WHITE, skip=()); p.box(-9.6, -0.8, 2.0, -7.6, 0.8, 3.4, "crane_yellow", skip=("bottom",))
        for k in range(8 if lod == 0 else 4):
            x = -11.5 + 14.0 * k / (7 if lod == 0 else 3)
            for q in (-1, 1): p.tube((x, q * 4.42, 2.2), (x, q * 4.78, 2.2), 0.62, 0.62, 9 if lod == 0 else 6, "rubber")
    return p


def boat_barge_a(lod):
    """An inland barge, 42 m, pushed by a small tug: 18 containers in two tiers, the way boxes leave the port by water."""
    p = Part("barge")
    if lod == 2: p.box(-26.5, -4.8, 0.0, 29.0, 4.8, 2.4, "ship_red", skip=("bottom",)); cargo(p, -11.5, -1.5 * CW, 2.4, 3, 3, 2); p.box(-22.0, -2.0, 2.4, -17.2, 2.0, 7.2, WHITE, skip=("bottom",)); return p
    p.box(-13.0, -5.2, 0.0, 29.0, 5.2, 2.5, "ship_red", skip=("bottom",)); cargo(p, -11.5, -1.5 * CW, 2.5, 3, 3, 2)
    p.box(-26.5, -3.2, 0.0, -13.4, 3.2, 2.4, BLK, skip=("bottom",)); p.box(-22.5, -2.1, 2.4, -17.0, 2.1, 4.8, WHITE, skip=("bottom",)); p.box(-20.8, -1.7, 4.8, -17.4, 1.7, 7.2, WHITE, skip=("bottom",))
    if lod < 2:
        p.box(-20.84, -1.74, 5.7, -17.36, 1.74, 6.8, GLS, skip=("bottom", "top")); p.tube((-23.6, 0, 2.4), (-23.6, 0, 6.4), 0.35, 0.35, 7, "tug_red")
        for k in range(6): [p.tube((-10.0 + 7.4 * k, q * 5.15, 1.8), (-10.0 + 7.4 * k, q * 5.5, 1.8), 0.6, 0.6, 7, "rubber") for q in (-1, 1)] if lod == 0 else None
    return p


# ------------------------------------------------------------------------------------------------------------------------------------------------ cranes and yard machines
def _lattice(p, a, b, w0, w1, key, n, lod, r=0.13):
    """A four-chord lattice boom from a to b."""
    a, b = np.array(a, float), np.array(b, float); d = b - a; L = float(np.linalg.norm(d)); d /= L; up = np.array([0.0, 1.0, 0.0]); side = np.cross(d, up); side /= np.linalg.norm(side)
    q = lambda t, i, j: tuple(a + d * L * t + (up * i + side * j) * (w0 + (w1 - w0) * t) / 2)
    if lod == 2: p.tube(tuple(a), tuple(b), w0 * 0.42, w1 * 0.42, 4, key, smooth=False); return
    for i in (-1, 1):
        for j in (-1, 1): p.tube(q(0, i, j), q(1, i, j), r, r * 0.8, 4, key, caps=(False, False), smooth=False)
    m = n if lod == 0 else n // 2
    for k in range(m):
        t0, t1 = k / m, (k + 1) / m
        for i in (-1, 1): p.tube(q(t0, i, -1 if k % 2 else 1), q(t1, i, 1 if k % 2 else -1), r * 0.55, r * 0.55, 3, key, caps=(False, False), smooth=False)
        if lod == 0:
            for j in (-1, 1): p.tube(q(t0, -1 if k % 2 else 1, j), q(t1, 1 if k % 2 else -1, j), r * 0.55, r * 0.55, 3, key, caps=(False, False), smooth=False)


def crane_harbour_a(lod):
    """A mobile harbour crane reaching over the quay (-Y): an eight-axle chassis on its outriggers, a slewing house, a tall tower with the driver's cab half way up, a long lattice boom, ropes, a container on the spreader."""
    p = Part("harbourcrane"); Y, G = "crane_yellow", "crane_blue"
    if lod == 2:                                                                                       # far away: chassis, house, tower, boom, the two lines of rope, the box
        p.box(-4.2, -9.5, 0.0, 4.2, 9.5, 2.5, Y, skip=("bottom",)); p.box(-3.6, -3.4, 2.5, 3.6, 8.6, 7.6, Y, skip=("bottom",)); p.box(-1.4, -2.2, 7.6, 1.4, 0.6, 37.0, Y, skip=("bottom",)); p.tube((0, -2.8, 16.0), (0, -38.0, 47.0), 1.0, 0.5, 4, Y, smooth=False)
        p.tube((0, -0.9, 37.0), (0, -38.0, 47.0), 0.14, 0.14, 3, BLK, caps=(False, False), smooth=False); p.tube((0, -38.0, 47.0), (0, -38.0, 21.6), 0.12, 0.12, 3, BLK, caps=(False, False), smooth=False); p.box(-CL / 2, -39.25, 19.1, CL / 2, -36.75, 21.7, "container_red", skip=()); return p
    p.box(-4.2, -9.5, 1.1, 4.2, 9.5, 2.5, Y, skip=())
    for s in (-1, 1):
        p.box(-8.6, s * 7.6 - 0.7, 1.5, 8.6, s * 7.6 + 0.7, 2.4, Y, skip=())
        for t in (-1, 1): p.box(t * 8.3 - 1.2, s * 7.6 - 1.2, 0.0, t * 8.3 + 1.2, s * 7.6 + 1.2, 0.35, GAL, skip=("bottom",)); p.box(t * 8.3 - 0.3, s * 7.6 - 0.3, 0.35, t * 8.3 + 0.3, s * 7.6 + 0.3, 1.6, GAL, skip=("bottom", "top"))
        if lod < 2:
            for k in range(6 if lod == 0 else 3): y = -6.0 + 12.0 * k / (5 if lod == 0 else 2); p.tube((s * 3.0, y, 0.85), (s * 4.3, y, 0.85), 0.85, 0.85, 12 if lod == 0 else 7, "rubber")
    p.tube((0, 0, 2.5), (0, 0, 4.0), 2.6, 2.6, 14 if lod == 0 else 8, GAL); p.box(-3.6, -3.4, 4.0, 3.6, 8.6, 7.6, Y, skip=()); p.box(-3.2, 6.0, 7.6, 3.2, 8.4, 9.0, GAL, skip=("bottom",))
    if lod < 2: p.frustum(-1.7, -2.6, 7.6, 1.7, 1.0, 34.0, Y, 0.55, skip=("bottom",))
    else: p.box(-1.4, -2.2, 7.6, 1.4, 0.6, 34.0, Y, skip=("bottom",))
    base, tip = (0.0, -2.8, 16.0), (0.0, -38.0, 47.0); _lattice2(p, base, tip, 2.6, 1.0, Y, 14, lod)
    p.tube((0, -0.6, 34.0), (0, -0.9, 38.0), 0.45, 0.3, 5, Y); head = (0.0, -0.9, 38.0)
    for x in ((-0.5, 0.5) if lod < 2 else (0.0,)): p.tube((x, head[1], head[2]), (x, tip[1], tip[2]), 0.07 if lod < 2 else 0.12, 0.07 if lod < 2 else 0.12, 4 if lod < 2 else 3, BLK, smooth=False); p.tube((x, head[1], head[2]), (x, 7.0, 9.0), 0.08, 0.08, 4 if lod < 2 else 3, BLK, smooth=False)
    zc = 19.0
    for x in ((-1.0, 1.0) if lod < 2 else (0.0,)): p.tube((x * 0.6, -38.0, 47.0), (x, -38.0, zc + 3.4), 0.05 if lod < 2 else 0.1, 0.05 if lod < 2 else 0.1, 3, BLK, smooth=False)
    p.box(-6.1, -39.2, zc + 2.7, 6.1, -36.8, zc + 3.1, "crane_orange", skip=()); p.box(-1.6, -38.7, zc + 3.1, 1.6, -37.3, zc + 3.7, "crane_orange", skip=("bottom",)); k = zc + 0.1; cargo(p, -CL / 2, -38.0 - CW / 2, k, 1, 1, 1); p.face_n([(-CL / 2, -39.25, k), (CL / 2, -39.25, k), (CL / 2, -36.75, k), (-CL / 2, -36.75, k)], CDK, (0, 0, -1))
    if lod < 2: p.box(1.7, -3.4, 24.0, 3.6, -1.0, 26.6, WHITE, skip=()); pane(p, "-y", 2.65, -3.4, 24.4, 1.7, 1.9, GLS, 0.05); p.box(1.4, -1.5, 23.6, 3.8, 0.2, 23.8, GAL, skip=())
    if lod == 0:
        for z in range(9, 33, 4): p.box(-1.9, 0.6, z, 1.9, 1.9, z + 0.12, GAL, skip=()); p.box(-1.9, 1.84, z + 0.12, 1.9, 1.9, z + 1.1, GAL, skip=())
        p.box(-3.66, -1.0, 5.0, 3.66, 7.0, 6.6, "shutter_steel", skip=("bottom", "top", "front", "back"))
    return p


def _lattice2(p, a, b, w0, w1, key, n, lod):
    """As _lattice, for a boom in the YZ plane: its width runs along X."""
    a, b = np.array(a, float), np.array(b, float); d = b - a; L = float(np.linalg.norm(d)); d /= L; side = np.array([1.0, 0.0, 0.0]); up = np.cross(side, d); r = 0.15
    q = lambda t, i, j: tuple(a + d * L * t + (up * i + side * j) * (w0 + (w1 - w0) * t) / 2)
    if lod == 2: p.tube(tuple(a), tuple(b), w0 * 0.40, w1 * 0.45, 4, key, smooth=False); return
    for i in (-1, 1):
        for j in (-1, 1): p.tube(q(0, i, j), q(1, i, j), r, r * 0.8, 4, key, caps=(False, False), smooth=False)
    m = n if lod == 0 else n // 2
    for k in range(m):
        t0, t1, f = k / m, (k + 1) / m, -1 if k % 2 else 1
        for j in (-1, 1): p.tube(q(t0, f, j), q(t1, -f, j), r * 0.55, r * 0.55, 3, key, caps=(False, False), smooth=False)
        if lod == 0:
            for i in (-1, 1): p.tube(q(t0, i, f), q(t1, i, -f), r * 0.55, r * 0.55, 3, key, caps=(False, False), smooth=False)


def crane_rtg_a(lod, low=12.6):
    """A yard gantry on rubber tyres straddling six rows of containers and a truck lane: two frames, a trolley with its cab, a container on the ropes. Containers lie along X, the gantry spans Y."""
    p = Part("rtg"); O = "crane_orange"; hw, hx, H = 11.8, 3.4, 21.0
    if lod == 2:
        for s in (-1, 1): p.box(-3.8, s * hw - 0.4, 0.0, 3.8, s * hw + 0.4, H, O, skip=("bottom", "top"))
        p.box(-3.8, -hw - 1.2, H, 3.8, hw + 1.2, H + 1.5, O, skip=()); p.box(-CL / 2, -4.65, low + 0.1, CL / 2, -2.15, low + 2.7, "container_red", skip=()); return p
    for s in (-1, 1):
        p.box(-6.4, s * hw - 0.55, 1.5, 6.4, s * hw + 0.55, 2.5, O, skip=())
        for t in (-1, 1):
            p.box(t * hx - 0.45, s * hw - 0.42, 2.5, t * hx + 0.45, s * hw + 0.42, H, O, skip=("bottom", "top"))
            if lod < 2: [p.tube((t * 4.9 + d, s * hw - 0.42, 0.8), (t * 4.9 + d, s * hw + 0.42, 0.8), 0.8, 0.8, 12 if lod == 0 else 7, "rubber") for d in ((-0.9, 0.9) if lod == 0 else (0.0,))]
        if lod < 2: p.box(-2.9, s * (hw + 0.6) - 0.6, 2.5, 2.9, s * (hw + 0.6) + 0.6, 5.0, WHITE, skip=("bottom",)) if s > 0 else p.box(-hx, s * hw - 0.25, 11.0, hx, s * hw + 0.25, 11.6, O, skip=("left", "right"))
    for t in (-1, 1): p.box(t * hx - 0.5, -hw - 1.2, H, t * hx + 0.5, hw + 1.2, H + 1.5, O, skip=())
    y = -3.4; p.box(-hx - 0.4, y - 2.2, H + 1.5, hx + 0.4, y + 2.2, H + 2.6, GAL, skip=()); zc = low
    for a in ((-1.2, 1.2) if lod < 2 else (0.0,)): p.tube((a, y, H + 1.5), (a, y, zc + 3.2), 0.05 if lod < 2 else 0.1, 0.05 if lod < 2 else 0.1, 3, BLK, smooth=False)
    p.box(-6.1, y - 1.2, zc + 2.7, 6.1, y + 1.2, zc + 3.1, "crane_yellow", skip=()); cargo(p, -CL / 2, y - CW / 2, zc + 0.1, 1, 1, 1); k = zc + 0.1; p.face_n([(-CL / 2, y - 1.25, k), (CL / 2, y - 1.25, k), (CL / 2, y + 1.25, k), (-CL / 2, y + 1.25, k)], CDK, (0, 0, -1))
    if lod < 2: p.box(1.6, y + 2.2, H - 2.4, 3.2, y + 4.0, H, WHITE, skip=()); pane(p, "+y", 2.4, y + 4.0, H - 2.1, 1.4, 1.5, GLS, 0.05)
    if lod == 0:
        for t in (-1, 1): p.box(t * (hx + 0.55) - 0.03, -hw - 1.1, H + 1.5, t * (hx + 0.55) + 0.03, hw + 1.1, H + 2.5, GAL, skip=())
        for z in range(4, 20, 2): p.box(hx + 0.45, hw - 0.3, z, hx + 0.65, hw + 0.3, z + 0.08, GAL, skip=())
        for k in range(9): y = -hw + 2.6 * k + 0.9; [p.box(t * (hx + 0.52) - 0.04, y - 0.04, H + 1.5, t * (hx + 0.52) + 0.04, y + 0.04, H + 2.5, GAL, skip=("bottom", "top")) for t in (-1, 1)]
    return p


def reach_stacker_a(lod):
    """A reach stacker carrying a container across its front (+X): six wheels, a cab, a telescopic boom."""
    p = Part("stacker"); O = "crane_orange"
    if lod == 2: p.box(-4.2, -1.7, 0.0, 3.4, 1.7, 3.0, O, skip=("bottom",)); p.tube((-3.6, 0, 3.3), (5.4, 0, 6.5), 0.55, 0.42, 3, O, smooth=False); p.box(4.5, -CL / 2, 3.4, 6.94, CL / 2, 6.0, "container_blue", skip=()); return p
    p.box(-4.2, -1.6, 0.9, 3.4, 1.6, 2.2, O, skip=()); p.box(-4.2, -1.5, 2.2, -2.6, 1.5, 3.0, O, skip=("bottom",)); p.box(-1.6, -0.75, 2.2, 0.0, 0.75, 4.1, WHITE, skip=("bottom",))
    for x, r in ((2.5, 0.92), (-3.0, 0.8)):
        for s in (-1, 1): p.tube((x, s * 0.95, r), (x, s * 1.95, r), r, r, 12 if lod == 0 else 7 if lod == 1 else 5, "rubber")
    p.tube((-3.6, 0, 3.3), (5.4, 0, 6.7), 0.55, 0.42, 4, O, smooth=False); p.box(5.0, -5.0, 6.0, 6.2, 5.0, 6.5, "crane_yellow", skip=())
    x0, y0, z0 = 4.5, -CL / 2, 3.4; p.box(x0, y0, z0, x0 + 2.44, -y0, z0 + 2.6, "container_blue", skip=())
    if lod < 2:
        p.box(-1.64, -0.79, 3.0, 0.04, 0.79, 3.9, GLS, skip=("bottom", "top"))
        for s in (-1, 1): p.tube((0.6, s * 0.8, 2.2), (2.6, s * 0.35, 5.5), 0.14, 0.12, 6, GAL)
        for k in range(20 if lod == 0 else 0): y = y0 + 0.6 + 0.58 * k; [p.box(x - 0.03, y - 0.09, z0 + 0.15, x + 0.03, y + 0.09, z0 + 2.45, "container_blue", skip=()) for x in (x0, x0 + 2.44)]
    return p


def _truck(q, lod, y, cab, load):
    """One container truck, 16 m long, nose towards +X, its middle line at y (generic, no make, no plate)."""
    p, x0, x1 = q, -8.1, 8.1
    if lod == 2: p.box(5.7, y - 1.2, 0.5, x1, y + 1.2, 3.4, cab, skip=("bottom",)); p.box(x0, y - 1.2, 0.35, 5.2, y + 1.2, 1.35, BLK, skip=("bottom",)); (cargo(p, x0 + 0.3, y - CW / 2, 1.4, 1, 1, 1) if load else None); return
    p.box(5.75, y - 1.22, 0.65, x1, y + 1.22, 2.3, cab, skip=("bottom",)); p.box(5.75, y - 1.22, 2.3, x1 - 0.12, y + 1.22, 3.45, cab, skip=("bottom",))                         # the cab, its windscreen, side windows, bumper, lamps
    p.face([(x1 - 0.10, y - 1.08, 2.32), (x1 - 0.10, y + 1.08, 2.32), (x1 - 0.10, y + 1.08, 3.22), (x1 - 0.10, y - 1.08, 3.22)], GLS); p.box(x1 - 0.05, y - 1.25, 0.45, x1 + 0.12, y + 1.25, 0.95, BLK, skip=("left",))
    for s in (-1, 1): q = [(6.35, y + s * 1.235, 2.35), (7.55, y + s * 1.235, 2.35), (7.55, y + s * 1.235, 3.15), (6.35, y + s * 1.235, 3.15)]; p.face(q if s < 0 else q[::-1], GLS)
    p.box(x0, y - 0.5, 0.85, 5.75, y + 0.5, 1.2, BLK, skip=("bottom",)); p.box(x0, y - 1.2, 1.2, 4.7, y + 1.2, 1.38, GAL if load else "tug_wood" if "tug_wood" in AM.LIBRARY else GAL, skip=())
    if load: cargo(p, x0 + 0.3, y - CW / 2, 1.4, 1, 1, 1)
    for x in (6.9, 3.6, 2.3, -4.9, -6.2, -7.45)[: 6 if lod == 0 else 6]:
        for s in (-1, 1): p.tube((x, y + s * 0.78, 0.5), (x, y + s * 1.22, 0.5), 0.5, 0.5, 11 if lod == 0 else 6, "rubber") if lod == 0 or x != 2.3 and x != -6.2 else None
    if lod == 0:
        for s in (-1, 1): p.box(x1 - 0.02, y + s * 0.92 - 0.2, 1.05, x1 + 0.06, y + s * 0.92 + 0.2, 1.35, WHITE, skip=("left",)); p.box(7.7, y + s * 1.36 - 0.1, 2.5, 7.85, y + s * 1.36 + 0.1, 3.05, BLK, skip=()); p.box(-3.8, y + s * 1.12 - 0.03, 0.5, 1.4, y + s * 1.12 + 0.03, 0.95, GAL, skip=())
        p.box(x1 - 0.02, y - 0.7, 1.25, x1 + 0.05, y + 0.7, 2.0, BLK, skip=("left",)); p.box(5.2, y - 1.0, 1.2, 5.7, y + 1.0, 2.9, GAL, skip=())


def trucks_parked_a(lod):
    """Three container trucks waiting side by side in their bays, noses towards +X: a red, a white and a blue cab, two loaded, one with an empty bed."""
    p = Part("trucks")
    for k, (cab, load) in enumerate((("ship_red", True), (WHITE, True), ("container_blue", False))): _truck(p, lod, (k - 1) * 4.2, cab, load)
    return p


def loading_a(lod):
    """A truck being loaded: the yard gantry stands over it and lowers a container on to its empty bed."""
    p = crane_rtg_a(lod, 2.35); n = p.mark(); _truck(p, lod, -3.4, WHITE, False); p.xform(n, Matrix.Translation((1.7, 0.0, 0.0))); return p


# ------------------------------------------------------------------------------------------------------------------------------------------------ buildings of the port
GATE = SB.sign_key("sign_port_gate", (0.05, 0.16, 0.34), (0.95, 0.95, 0.92), ["SEA PORT  -  GATE 1"]); GATE2 = SB.sign_key("sign_port_note", (0.92, 0.80, 0.15), (0.08, 0.08, 0.09), ["TRUCKS KEEP LEFT", "20 KM/H"]); BAY = SB.sign_key("sign_port_shed", (0.94, 0.94, 0.92), (0.05, 0.20, 0.45), ["TRANSIT SHED"])


def shed_a(lod):
    """A transit shed, 64 x 30 m: white sheet walls, a low grey roof, a blue awning over a row of loading doors, yellow posts between the bays."""
    p = Part("shed"); x0, x1, y0, y1, h = -32.0, 32.0, -11.0, 15.0, 9.0
    p.box(x0, y0, 0.0, x1, y1, h, "ship_white", skip=("bottom", "top")); ym = (y0 + y1) / 2
    for s in (-1, 1): e = y0 - 0.6 if s < 0 else y1 + 0.6; q = [(x0 - 0.5, e, h), (x1 + 0.5, e, h), (x1 + 0.5, ym, h + 3.2), (x0 - 0.5, ym, h + 3.2)]; p.face(q if s < 0 else q[::-1], "roof_zinc")
    for x, s in ((x0, -1), (x1, 1)): q = [(x, y0, h), (x, y1, h), (x, ym, h + 3.2)]; p.face(q if s > 0 else q[::-1], "ship_white")
    q = [(x0, y0 - 5.2, 4.7), (x1, y0 - 5.2, 4.7), (x1, y0, 6.2), (x0, y0, 6.2)]; p.face(q, "awning_blue"); p.box(x0, y0 - 5.25, 4.25, x1, y0 - 5.15, 4.75, "awning_blue", skip=())
    n = 10 if lod < 2 else 5
    for k in range(n): x = x0 + 64.0 * (k + 0.5) / n; pane(p, "-y", x, y0, 0.05 if lod == 0 else 0.0, 4.2 if lod < 2 else 9.0, 4.2, "shutter_steel" if k % 4 != 2 else "interior_dark", 0.07)
    if lod == 2: return p
    p.face([(x0, y0 - 5.2, 4.68), (x0, y0, 6.18), (x1, y0, 6.18), (x1, y0 - 5.2, 4.68)], GAL)
    for k in range(n + 1):
        x = x0 + 64.0 * k / n; x = min(max(x, x0 + 0.2), x1 - 0.2); p.box(x - 0.09, y0 - 5.1, 0.0, x + 0.09, y0 - 4.92, 4.4, GAL, skip=("bottom", "top"))
        if lod == 0: p.tube((x, y0 - 1.2, 0.0), (x, y0 - 1.2, 1.15), 0.13, 0.13, 7, "danfo_yellow")
    B.sign(p, "-y", 0.0, y0, 6.6, 15.0, 1.7, BAY, proud=0.12); m = 12 if lod == 0 else 6
    for k in range(m):
        x = x0 + 64.0 * (k + 0.5) / m
        if abs(x) > 8.5: pane(p, "-y", x, y0, 6.9, 2.6, 0.9, GLS, 0.05)
        pane(p, "+y", x, y1, 6.4, 3.0, 1.0, GLS, 0.05)
    if lod == 0:
        for k in range(8): x = x0 + 4.0 + 8.0 * k; p.box(x - 0.5, ym - 0.5, h + 3.1, x + 0.5, ym + 0.5, h + 3.9, GAL, skip=("bottom",))
        for k, x in enumerate((-20.0, -6.5, 13.0, 26.0)): p.box(x - 0.6, y0 - 3.6, 0.0, x + 0.6, y0 - 2.4, 0.14, "timber_weathered", skip=("bottom",)); p.box(x - 0.52, y0 - 3.5, 0.14, x + 0.52, y0 - 2.5, 1.2 + 0.3 * (k % 2), "burlap", skip=("bottom",))
    return p


def gate_a(lod):
    """The port gate, 34 m wide over the road (which runs along Y): four lanes under a flat canopy on five islands with booths, drop arms, a blue sign over the middle."""
    p = Part("gate")
    if lod == 2:
        p.box(-17.0, -5.0, 6.0, 17.0, 5.0, 6.9, "ship_white", skip=())
        for x in (-15.8, 15.8): p.box(x - 0.8, -3.6, 0.0, x + 0.8, 3.6, 6.0, "ship_white", skip=("bottom", "top", "back"))
        p.face([(-8.5, -5.1, 6.9), (8.5, -5.1, 6.9), (8.5, -5.1, 8.85), (-8.5, -5.1, 8.85)], "awning_blue"); return p
    p.box(-17.0, -5.0, 6.0, 17.0, 5.0, 6.9, "ship_white", skip=()); p.box(-17.05, -5.06, 6.05, 17.05, 5.06, 6.45, "awning_blue", skip=("bottom", "top"))
    for k, x in enumerate((-15.8, 15.8)):
        p.box(x - 0.9, -7.0, 0.0, x + 0.9, 7.0, 0.2, CON, skip=("bottom",))
        for y in (-3.6, 3.6): p.box(x - 0.28, y - 0.28, 0.2, x + 0.28, y + 0.28, 6.0, "ship_white", skip=("bottom", "top"))
        p.box(x - 0.8, -1.7, 0.2, x + 0.8, 1.7, 2.9, "ship_white", skip=("bottom",))
        if lod < 2: pane(p, "-y", x, -1.7, 1.1, 1.2, 1.1, GLS, 0.05); pane(p, "+y", x, 1.7, 1.1, 1.2, 1.1, GLS, 0.05); s = 1 if k == 0 else -1; pane(p, "+x" if s > 0 else "-x", 0.0, x + s * 0.8, 1.1, 2.2, 1.1, GLS, 0.05); p.box(x - 0.95, -1.9, 2.9, x + 0.95, 1.9, 3.05, "awning_blue", skip=())
        if lod == 0: s = 1 if k == 0 else -1; p.box(x + s * 1.2 - 0.18, -4.6, 0.0, x + s * 1.2 + 0.18, -4.25, 1.1, "tug_red", skip=("bottom",)); p.tube((x + s * 1.2, -4.45, 0.95), (x + s * 1.2, -4.45, 5.4), 0.06, 0.05, 6, "danfo_yellow")
    B.sign(p, "-y", 0.0, -5.0, 6.95, 17.0, 1.9, GATE, proud=0.2) if lod < 2 else p.box(-8.5, -5.2, 6.95, 8.5, -5.0, 8.85, "awning_blue", skip=())
    B.sign(p, "+y", 0.0, 5.0, 6.95, 17.0, 1.9, GATE, proud=0.2) if lod < 2 else None
    if lod == 0: B.sign(p, "-y", -11.6, -5.0, 6.9, 4.4, 1.5, GATE2, proud=0.15); [p.box(x - 0.6, y - 0.15, 5.9, x + 0.6, y + 0.15, 6.0, "ship_white", skip=("top",)) for x in (-10.5, -5.2, 5.2, 10.5) for y in (-3.0, 0.0, 3.0)]; [p.tube((x + t * 1.25, y, 0.0), (x + t * 1.25, y, 1.1), 0.12, 0.12, 6, "danfo_yellow", caps=(False, True)) for x, t in ((-15.8, 1), (15.8, -1)) for y in (-6.4, 6.4)]
    return p


def light_mast_a(lod):
    """A 30 m lighting mast of a container yard: a tapered steel pole, a ring of eight floodlights."""
    p = Part("mast")
    if lod == 2: p.tube((0, 0, 0.0), (0, 0, 28.6), 0.34, 0.18, 3, GAL, caps=(False, False)); p.box(-1.7, -1.7, 28.5, 1.7, 1.7, 29.0, GAL, skip=("top",)); return p
    p.box(-0.8, -0.8, 0.0, 0.8, 0.8, 0.7, CON, skip=("bottom",)); p.tube((0, 0, 0.7), (0, 0, 29.4), 0.36, 0.16, 8 if lod == 0 else 5 if lod == 1 else 4, GAL); n = 12 if lod == 0 else 4
    if lod < 2: p.tube((0, 0, 29.0), (0, 0, 29.25), 1.5, 1.5, 10, GAL)
    for k in range(n): a = 2 * math.pi * k / n; x, y = 1.6 * math.cos(a), 1.6 * math.sin(a); p.box(x - 0.32, y - 0.32, 28.5, x + 0.32, y + 0.32, 29.0, "ship_white" if lod < 2 else GAL, skip=())
    return p


def tanks_a(lod):
    """Two white storage tanks 22 m wide inside a low bund wall, with their stairs and pipes (a fuel depot of the port)."""
    p = Part("tanks"); seg = 28 if lod == 0 else 16 if lod == 1 else 8
    if lod == 2:
        for x in (-13.0, 13.0): p.tube((x, 1.0, 0.0), (x, 1.0, 14.6), 11.0, 10.6, seg, "tank_white", caps=(False, True))
        p.box(-26.5, -13.5, 0.0, 26.5, -13.3, 1.3, "block_wall", skip=("bottom", "back")); return p
    for x in (-13.0, 13.0):
        p.tube((x, 1.0, 0.0), (x, 1.0, 14.0), 11.0, 11.0, seg, "tank_white", caps=(False, False)); p.tube((x, 1.0, 14.0), (x, 1.0, 15.6), 11.0, 0.6, seg, "tank_white", caps=(False, True))
        if lod < 2:
            p.tube((x, 1.0, 13.7), (x, 1.0, 14.05), 11.25, 11.25, seg, GAL, caps=(False, False)); m = 14 if lod == 0 else 7
            for k in range(m): a = -1.9 + 1.5 * k / m; r = 11.6; q = (x + r * math.cos(a), 1.0 + r * math.sin(a)); p.box(q[0] - 0.55, q[1] - 0.55, 13.6 * (k + 0.5) / m, q[0] + 0.55, q[1] + 0.55, 13.6 * (k + 0.5) / m + 0.12, GAL, skip=())
    for s in (-1, 1): p.box(-26.5, s * 13.4 - 0.15, 0.0, 26.5, s * 13.4 + 0.15, 1.3, "block_wall", skip=("bottom",)); p.box(s * 26.5 - 0.15, -13.4, 0.0, s * 26.5 + 0.15, 13.4, 1.3, "block_wall", skip=("bottom",))
    if lod == 0:
        for y, r in ((-11.6, 0.22), (-12.3, 0.16)): p.tube((-24.0, y, 0.7), (24.0, y, 0.7), r, r, 7, GAL)
        for x in (-13.0, 13.0): p.tube((x, -11.6, 0.7), (x, -9.8, 0.7), 0.2, 0.2, 7, GAL)
    return p


def silos_a(lod):
    """A flour mill on the quay: eight concrete silos in two rows, 42 m high, a head house with a conveyor bridge, a mill building in front."""
    p = Part("silos"); seg = 20 if lod == 0 else 10
    if lod == 2: p.box(-18.0, -2.6, 0.0, 18.0, 15.6, 43.5, CON, skip=("bottom",)); p.box(-18.5, 1.5, 43.5, -11.5, 11.0, 53.0, "ship_white", skip=("bottom",)); p.box(-14.0, -14.0, 0.0, 18.5, -2.6, 22.8, "ship_white", skip=("bottom", "back")); p.box(31.6, 4.4, 0.0, 33.4, 6.6, 43.0, GAL, skip=("bottom",)); return p
    for i in range(4):
        for j in range(2): p.tube((-13.5 + 9.0 * i, 2.0 + 9.0 * j, 0.0), (-13.5 + 9.0 * i, 2.0 + 9.0 * j, 40.0), 4.6, 4.6, seg, CON, caps=(False, True))
    p.box(-18.5, -1.0, 40.0, 18.5, 14.5, 43.5, "ship_white", skip=()); p.box(-18.5, 1.5, 43.5, -11.5, 11.0, 53.0, "ship_white", skip=("bottom",)); p.box(-14.0, -14.0, 0.0, 18.5, -3.0, 22.0, "ship_white", skip=("bottom",)); p.box(-14.3, -14.3, 22.0, 18.8, -2.7, 22.8, CDK, skip=())
    p.box(18.0, 4.0, 40.6, 34.0, 7.0, 43.2, GAL, skip=()); p.box(31.6, 4.4, 0.0, 33.4, 6.6, 40.6, GAL, skip=("bottom", "top"))
    if lod == 2: return p
    n = 9 if lod == 0 else 5
    for f in range(5):
        for k in range(n): pane(p, "-y", -13.2 + 31.0 * (k + 0.5) / n, -14.0, 1.4 + 4.1 * f, 2.2, 1.7, GLS if f else "shutter_steel", 0.05)
    for k in range(6): pane(p, "-y", -16.0 + 6.4 * k, -1.0, 41.0, 3.0, 1.4, GLS, 0.05)
    return p


# ------------------------------------------------------------------------------------------------------------------------------------------------ road works and spoiled road
for _k, _c, _a in (("works_mud", (0.27, 0.20, 0.15), 0.35), ("works_grit", (0.33, 0.27, 0.22), 0.45), ("works_tar", (0.13, 0.13, 0.13), 0.30)):
    AM.LIBRARY.setdefault(_k, (_c, 0.95, 0.0, 0.0, "surface bake only: broken road, " + _k)); SB.PATTERN[_k] = lambda X, c, _a=_a: SB._earth(X, c)


# the two patches: length, width, seed, and the holes (x, y, radius, height of the crumbled rim) in metres from the middle
BREAKS = {"a": (11.0, 6.4, 5, ((-2.5, 0.8, 1.45, 0.085), (2.2, -1.1, 1.7, 0.095), (3.4, 1.7, 0.85, 0.06), (-0.4, -1.9, 0.65, 0.05))), "b": (7.5, 3.2, 9, ((-0.7, 0.0, 1.05, 0.085), (2.3, 0.25, 0.65, 0.055)))}


def _break_field(x, y, which):
    """What the broken road is at a point: how far inside its ragged outline (0 at the edge, 1 in the middle), the distance to the nearest hole in radii (below 1 inside it) and the height of the ground."""
    W, D, seed, holes = BREAKS[which]; x, y = np.asarray(x, float), np.asarray(y, float); P = np.stack([x, y, np.zeros_like(x)], 1); wob = SB.fbm(P, 0.8, 3, seed) - 0.5
    rim = 1.0 - ((np.abs(x) / (W / 2)) ** 2.6 + (np.abs(y) / (D / 2)) ** 2.6) ** (1 / 2.6); q = np.full(len(x), 9.0); lift = np.zeros(len(x))
    for k, (cx, cy, r, h) in enumerate(holes):
        a = np.arctan2(y - cy, x - cx); rr = r * (1.0 + 0.16 * np.sin(2 * a + k + seed) + 0.10 * np.sin(5 * a + 2 * k)); d = np.hypot(x - cx, y - cy) / rr + 0.22 * wob; q = np.minimum(q, d); lift = np.maximum(lift, h * np.exp(-((d - 1.18) / 0.30) ** 2))
    fade = SB.smooth(0.0, 0.16, rim); z = fade * (0.018 + lift + 0.030 * np.clip(SB.fbm(P, 1.5, 2, seed + 4) - 0.35, 0, 1)); z = np.where(q < 0.86, 0.022 + (z - 0.022) * SB.smooth(0.55, 0.86, q), z); return np.clip(rim + 0.10 * wob, 0, 1), q, np.maximum(z, 0.004)


def _cells(x, y, size, seed):
    """Distance to the nearest edge of a net of irregular cells (the crocodile cracks of old tarmac), in metres."""
    i, j = np.floor(x / size).astype(np.int64), np.floor(y / size).astype(np.int64); a = np.full(len(x), 9e9); b = np.full(len(x), 9e9)
    for di in (-1, 0, 1):
        for dj in (-1, 0, 1): u, v = i + di, j + dj; d = np.hypot((u + 0.1 + 0.8 * SB._hash(u, v, np.zeros_like(u), seed)) * size - x, (v + 0.1 + 0.8 * SB._hash(u, v, np.ones_like(u), seed)) * size - y); b = np.where(d < a, a, np.minimum(b, d)); a = np.minimum(a, d)
    return (b - a) * 0.5


def cell_pick(x, y, size, seed): return SB.cell_hash(np.floor(x / size), np.floor(y / size), 0, seed)


def _broken(X, which):
    """The patch painted from the middle of its holes outwards: brown water with the sky in it, wet mud, dry red earth with gravel, crumbled edges of tarmac, cracks running out into the old road, dust over all."""
    P = X["P"]; x, y = P[:, 0], P[:, 1]; seed = BREAKS[which][2]; rim, q, z = _break_field(x, y, which); G = P * np.array([1.0, 1.0, 0.0]); n = lambda f, o, s: SB.fbm(G, f, o, seed + s) - 0.5; col = lambda *c: np.array(c)[None, :]; mix = lambda a, b, k: a * (1 - k[:, None]) + b * k[:, None]
    tar = col(0.200, 0.198, 0.196) * (1 + 0.35 * n(2.2, 3, 1) + 0.35 * n(22.0, 1, 2))[:, None]; wx, wy = x + 0.10 * n(3.0, 2, 16), y + 0.10 * n(3.0, 2, 17); crack = (1 - SB.smooth(0.004, 0.016, _cells(wx, wy, 0.34, seed))) * SB.smooth(0.42, 0.14, rim + 0.3 * n(1.2, 2, 3)) + 0.7 * (1 - SB.smooth(0.004, 0.020, _cells(wx, wy, 0.95, seed + 2))); crack = np.clip(crack, 0, 1); tar = mix(tar, col(0.075, 0.070, 0.065), crack * 0.85)
    earth = col(0.40, 0.285, 0.195) * (1 + 0.40 * n(1.3, 3, 5) + 0.18 * n(9.0, 2, 6))[:, None]; g1, g2 = _cells(x, y, 0.085, seed + 7), _cells(x, y, 0.17, seed + 8); pick = lambda size, s, share: (cell_pick(x, y, size, s) < share).astype(float)
    stone = np.maximum(SB.smooth(0.004, 0.014, g1) * pick(0.085, seed + 7, 0.42), SB.smooth(0.010, 0.026, g2) * pick(0.17, seed + 8, 0.22)); tone = 0.72 + 0.55 * cell_pick(x, y, 0.085, seed + 9); earth = mix(earth, col(0.46, 0.41, 0.355) * tone[:, None], stone * 0.85)
    gone = SB.smooth(0.12, 0.30, rim + 0.55 * n(1.1, 3, 9)) * SB.smooth(2.05, 1.45, q + 0.9 * n(1.7, 3, 10)); rgb = mix(tar, earth, gone); lip = np.exp(-((gone - 0.5) / 0.22) ** 2); rgb *= (1 - 0.42 * lip)[:, None]        # the shadow at the broken edge of the tarmac
    wet = SB.smooth(1.15, 0.80, q + 0.35 * n(3.0, 2, 11)); rgb = mix(rgb, col(0.185, 0.130, 0.090) * (1 + 0.25 * n(5.0, 2, 12))[:, None], wet * 0.88); water = SB.smooth(0.74, 0.69, q + 0.10 * n(2.6, 2, 13)); rgb = mix(rgb, col(0.33, 0.300, 0.255) * (1 + 0.10 * n(0.8, 2, 14))[:, None], water)
    dust = SB.smooth(0.0, 0.5, n(0.7, 3, 15) + 0.25) * (1 - wet) * 0.30 * SB.smooth(0.02, 0.2, rim); rgb = mix(rgb, col(0.46, 0.36, 0.26), dust); h = 0.010 * stone * gone * (1 - wet) - 0.012 * crack * (1 - gone) - 0.014 * lip; smooth_v = 0.12 + 0.30 * wet * (1 - water) + 0.78 * water
    return np.clip(rgb, 0, 1), h * (1 - water), smooth_v


for _k in BREAKS: AM.LIBRARY.setdefault("works_break_" + _k, ((0.30, 0.24, 0.19), 0.9, 0.0, 0.0, "surface bake only: a stretch of broken road, painted by position")); SB.PATTERN["works_break_" + _k] = lambda X, c, _w=_k: _broken(X, _w)


def _crust(p, which, lod):
    """A stretch of broken road lying on the carriageway: a ragged round-cornered patch that runs out to nothing at its edge, crumbled rims up to 10 cm round its holes, water in the holes, loose stones. A wheel climbs it."""
    W, D, seed, holes = BREAKS[which]; nr, ns = ((11, 44) if lod == 0 else (6, 24) if lod == 1 else (2, 12)); key = "works_break_" + which; rows = []
    for i in range(1, nr + 1):
        f = (i / nr) ** 0.8; a = np.arange(ns) * 2 * math.pi / ns; c, s = np.cos(a), np.sin(a); R = 1.0 / ((np.abs(c) / (W / 2)) ** 2.6 + (np.abs(s) / (D / 2)) ** 2.6) ** (1 / 2.6); R = R * (0.90 + 0.05 * np.sin(3 * a + seed) + 0.05 * np.sin(7 * a + 2 * seed)); x, y = c * R * f, s * R * f; z = _break_field(x, y, which)[2]
        rows.append([(float(x[k]), float(y[k]), 0.003 if i == nr else float(z[k])) for k in range(ns)])
    mid = (0.0, 0.0, float(_break_field([0.0], [0.0], which)[2][0]))
    for k in range(ns): p.face([mid, rows[0][k], rows[0][(k + 1) % ns]], key)
    for i in range(nr - 1):
        for k in range(ns): j = (k + 1) % ns; a, b, c, d = rows[i][k], rows[i + 1][k], rows[i + 1][j], rows[i][j]; p.face([a, b, c], key); p.face([a, c, d], key)
    if lod == 0:                                                                                                  # loose lumps of tarmac and stones round the holes
        H = lambda a, b: float(SB._hash(np.array([a]), np.array([b]), np.array([7]), seed)[0])
        for k in range(22): cx, cy, r, h = holes[k % len(holes)]; a = 2 * math.pi * H(k, 1); q = r * (1.15 + 0.7 * H(k, 2)); x, y = cx + q * math.cos(a), cy + q * math.sin(a); s = 0.035 + 0.055 * H(k, 3); z = float(_break_field([x], [y], which)[2][0]); p.blob((x, y, max(z + s * 0.4, s * 0.8)), (s, s * 1.2, s * 0.7), "asphalt_cracked" if k % 3 else "concrete", subdiv=0, jitter=0.25, seed=k) if abs(x) < W * 0.44 and abs(y) < D * 0.42 else None
    return p


def broken_road_a(lod): return _crust(Part("broken"), "a", lod)
def broken_road_b(lod): return _crust(Part("broken"), "b", lod)


WORK = SB.sign_key("sign_works_ahead", (0.88, 0.36, 0.05), (0.06, 0.06, 0.06), ["ROAD WORK", "GO SLOW"])


def works_barriers_a(lod):
    """A closed lane, 12 m along the road: five striped barrels, a striped board on trestles and a sign that says so."""
    p = Part("works")
    if lod == 2:
        for k in range(5): x = -5.4 + 2.7 * k; y = -0.35 if k % 2 else 0.05; p.box(x - 0.27, y - 0.27, 0.0, x + 0.27, y + 0.27, 1.0, "works_orange", skip=("bottom", "back"))
        p.box(1.0, 0.70, 0.62, 4.2, 0.76, 1.26, "ship_white", skip=("bottom", "top", "left", "right")); p.box(-4.25, 0.57, 0.0, -2.75, 0.62, 2.05, "works_orange", skip=("bottom", "top", "left", "right")); return p
    for k in range(5):
        x = -5.4 + 2.7 * k; y = -0.35 if k % 2 else 0.05; n = 10 if lod == 0 else 6
        for z0, z1, key in ((0.0, 0.3, "works_orange"), (0.3, 0.5, "ship_white"), (0.5, 0.72, "works_orange"), (0.72, 0.9, "ship_white"), (0.9, 1.02, "works_orange")) if lod < 2 else ((0.0, 1.02, "works_orange"),): p.tube((x, y, z0), (x, y, z1), 0.30, 0.29, n, key, caps=(False, z1 > 1.0))
    for z in (0.62, 1.02):
        for k in range(8 if lod == 0 else 4): w = 3.2 / (8 if lod == 0 else 4); x = 1.0 + w * k; p.box(x, 0.70, z, x + w, 0.76, z + 0.24, "tug_red" if k % 2 else "ship_white", skip=())
    if lod < 2:
        for x in (1.3, 3.9): p.box(x - 0.05, 0.45, 0.0, x + 0.05, 0.98, 0.08, GAL, skip=("bottom",)); p.box(x - 0.05, 0.68, 0.08, x + 0.05, 0.78, 1.35, GAL, skip=("bottom",))
    p.box(-3.55, 0.62, 0.0, -3.45, 0.72, 1.1, GAL, skip=("bottom",)); B.sign(p, "-y", -3.5, 0.62, 1.05, 1.5, 1.0, WORK, proud=0.05) if lod < 2 else p.box(-4.25, 0.57, 1.05, -2.75, 0.62, 2.05, "works_orange", skip=())
    return p


def works_heaps_a(lod):
    """What lies beside a road under repair: a heap of red earth, a heap of stone, a stack of concrete pipes and two of kerbs."""
    p = Part("heaps")
    for cx, cy, a, b, h, key, sd in ((-4.2, 0.2, 2.7, 1.5, 1.35, "works_grit", 2), (0.6, 0.1, 1.9, 1.3, 1.0, "concrete", 5)):
        n = 14 if lod == 0 else 8 if lod == 1 else 4; m = 4 if lod == 0 else 2 if lod == 1 else 1; R = lambda i, k: 1.0 + 0.16 * (float(SB._hash(np.array([i % n]), np.array([k]), np.array([sd]), 3)[0]) - 0.5)
        ring = lambda k: [(cx + a * (1 - k / m) * R(i, k) * math.cos(2 * math.pi * i / n), cy + b * (1 - k / m) * R(i, k) * math.sin(2 * math.pi * i / n), h * (k / m) ** 0.85) for i in range(n)]
        for k in range(m):
            q = ring(k); w = ring(k + 1)
            for i in range(n):
                j = (i + 1) % n; p.face([q[i], q[j], (cx, cy, h)], key) if k == m - 1 else p.face([q[i], q[j], w[j], w[i]], key)
    if lod == 2: p.box(3.2, -1.2, 0.0, 5.7, 0.65, 1.5, CON, skip=("bottom",)); return p
    for k, (y, z) in enumerate(((-0.75, 0.45), (0.2, 0.45), (-0.28, 1.27))):
        p.tube((3.2, y, z), (5.7, y, z), 0.45, 0.45, 12 if lod == 0 else 6, CON, caps=(False, False)); lod < 2 and p.tube((5.7, y, z), (3.2, y, z), 0.36, 0.36, 10 if lod == 0 else 6, CDK, caps=(False, False))
    return p


def excavator_a(lod):
    """A yellow tracked excavator with its bucket on the ground, looking towards +X."""
    p = Part("excavator"); Y = "crane_yellow"
    if lod == 2: p.box(-2.4, -1.45, 0.0, 2.2, 1.45, 2.4, Y, skip=("bottom",)); p.tube((1.2, -0.35, 1.6), (3.6, -0.35, 4.4), 0.32, 0.32, 3, Y, smooth=False); p.tube((3.6, -0.35, 4.4), (6.4, -0.35, 0.3), 0.32, 0.3, 3, Y, smooth=False); return p
    for s in (-1, 1): prism_y(p, [(-2.0, 0.0), (2.0, 0.0), (2.35, 0.45), (2.0, 0.92), (-2.0, 0.92), (-2.35, 0.45)], s * 1.2 - 0.28, s * 1.2 + 0.28, BLK)
    p.box(-0.9, -0.95, 0.45, 0.9, 0.95, 1.05, GAL, skip=("bottom",)); p.box(-2.5, -1.35, 1.05, 1.5, 1.35, 1.35, Y, skip=()); p.box(-2.5, -1.35, 1.35, -0.6, 1.35, 2.25, Y, skip=("bottom",)); p.box(-0.5, 0.35, 1.35, 1.4, 1.35, 2.95, Y, skip=("bottom",))
    if lod < 2: p.box(-0.35, 0.31, 1.75, 1.44, 1.39, 2.75, GLS, skip=("bottom", "top")); p.box(-2.56, -1.0, 1.5, -2.5, 1.0, 2.0, "interior_dark", skip=())
    if lod == 0:
        for s in (-1, 1):
            for k in range(9): x = -1.9 + 0.475 * k; p.box(x - 0.17, s * 1.2 - 0.33, 0.92, x + 0.17, s * 1.2 + 0.33, 0.99, "rubber", skip=("bottom",))
            for k in range(4): x = -1.5 + 1.0 * k; p.tube((x, s * 1.47, 0.45), (x, s * 1.55, 0.45), 0.26, 0.26, 9, GAL)
        p.box(-0.55, -1.2, 2.25, -0.35, -0.6, 3.2, GAL, skip=("bottom",))
    for a, b, w0, w1 in (((1.2, -0.35, 1.6), (3.6, -0.35, 4.3), 0.30, 0.34), ((3.6, -0.35, 4.3), (5.6, -0.35, 3.6), 0.34, 0.24), ((5.9, -0.35, 4.0), (6.5, -0.35, 1.3), 0.26, 0.18)): p.tube(a, b, w0, w1, 4, Y, smooth=False)
    if lod < 2:
        for a, b in (((1.6, -0.35, 1.5), (3.3, -0.35, 3.2)), ((3.7, -0.35, 4.75), (5.7, -0.35, 4.25))): p.tube(a, b, 0.09, 0.07, 6, GAL)
    prism_y(p, [(6.1, 1.35), (5.7, 0.55), (6.0, 0.05), (6.7, 0.0), (7.0, 0.8), (6.8, 1.3)], -0.85, 0.15, "concrete_dark"); return p
