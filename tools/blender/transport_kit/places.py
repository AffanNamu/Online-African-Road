"""Family S: the places a drive STARTS from (owner directive of 2026-12-27: "If it is a truck, the truck should appear in a warehouse. If it is a normal car, maybe it should park in close to one house, one home").
  aro_depot_hall_a   a drive-in truck hall: steel portal frames, three open bays, racks with goods, lamps, skylights. A truck stands INSIDE and drives out of the open front.
  aro_depot_yard_a   what stands round it on a 60 x 60 m yard: the wall, an open gate with a guard hut and a barrier arm that is up, stacked containers, a diesel tank.
  aro_depot_mast_a   the yard's mast with four floodlights.
  aro_home_a         a walled two-storey family home: a paved drive with room for two cars, a car porch, an open gate, a water tank on its stand, a generator house, flower beds.
Only the game's own name (ARO) is written on them: no brand, no real address. Metres, the road at -Y, origin on the ground at the centre, three LODs. Everything a wheel can touch is left to the plate the pieces stand
on (NetCore/StartPlaces.cs): nothing here has a floor with a height, so no wheel sinks or jumps. The floor markings are painted 5 mm thick."""
from __future__ import annotations
from kano_kit.geo import Part
from .common import prism_y, extra
from .blocks import windows, band, roof_flat, columns, compound, steps, sign, W1, W3, CON, CDK, GAL, BLK, GLOW, WIN, WHITE_C, NAVY_C, S
from .city import dish
from .fuel import wall_run
from .logistics import _container

INK = "kerb_black"
GOLD_C, INK_C = (0.86, 0.68, 0.30), (0.055, 0.055, 0.065)
S_DEPOT = S("sign_aro_logistics", INK_C, GOLD_C, ["ARO LOGISTICS"], accent=GOLD_C)
S_BAY = [S(f"sign_depot_bay_{k}", INK_C, GOLD_C, [f"BAY {k}"]) for k in (1, 2, 3)]
S_GATE = S("sign_aro_depot_gate", INK_C, GOLD_C, ["ARO DEPOT", "TRUCKS ONLY"])
S_SAFE = S("sign_depot_safety", (0.93, 0.92, 0.86), (0.62, 0.10, 0.08), ["SAFETY FIRST", "10 KM/H"])
S_HOME = S("sign_home_number", NAVY_C, WHITE_C, ["12"])

# ------------------------------------------------------------------------------------------------------------------------------------------------ the hall
HW, HD, HE, HR = 15.0, 15.0, 7.6, 10.2          # half width, half depth, eaves, ridge
BAYS = (-9.0, 0.0, 9.0); BAY_W = 7.6; DOOR_TOP = 5.6; POSTS = (-13.5, -4.5, 4.5, 13.5)
WT = 0.24                                       # wall thickness: a wall has an inside


def _z_roof(x): return HE + (HR - HE) * (1.0 - abs(x) / HW)


def _rack(p: Part, x0, x1, y0, y1, lod, seed=0):
    """A pallet rack with three shelves of goods, long along Y."""
    goods = ("burlap", "container_blue", "fabric_white", "timber_light", "container_red", "burlap", "plaster_ochre", "container_green")
    if lod >= 2: p.box(x0, y0, 0.0, x1, y1, 4.2, "burlap", skip=("bottom",)); return
    n = max(1, int(round((y1 - y0) / 2.7))); step = (y1 - y0) / n
    for k in range(n + 1):
        for x in (x0, x1 - 0.1): p.box(x, y0 + step * k - 0.05, 0.0, x + 0.1, y0 + step * k + 0.05, 5.0, "container_blue", skip=("bottom",))
    for lv, z in enumerate((0.0, 1.65, 3.3)):
        if z: 
            for x in (x0, x1 - 0.1): p.box(x, y0, z - 0.12, x + 0.1, y1, z, "paint_orange", skip=())
        for k in range(n):
            for h in range(2 if lod == 0 else 1):
                key = goods[(k * 3 + lv * 5 + h + seed) % len(goods)]; tall = (1.15, 0.95, 1.3, 0.8)[(k + lv * 2 + h + seed) % 4]; w = step / (2 if lod == 0 else 1)
                ya = y0 + step * k + w * h + 0.12
                if lod == 0: p.box(x0 + 0.12, ya, z, x1 - 0.12, ya + w - 0.24, z + 0.13, "timber_light", skip=("bottom",))
                p.box(x0 + 0.17, ya + 0.05, z + 0.13, x1 - 0.17, ya + w - 0.29, z + 0.13 + tall, key, skip=("bottom",))


def depot_hall(lod):
    """30 x 30 m drive-in hall: three 7.6 m bays open to the yard, 5.6 m clear."""
    p = Part("depot_hall"); x0, x1, y0, y1 = -HW, HW, -HD, HD
    # roof: two sheets with an underside, a ridge and gutters
    ov = 0.7
    for s in (-1, 1):
        a, b = 0.0, s * (HW + ov); za, zb = HR, HE - (HR - HE) * ov / HW
        pts = [(a, za), (b, zb), (b, zb + 0.12), (a, za + 0.12)]; prism_y(p, pts, y0 - 1.6, y1 + 0.4, "roof_zinc")
        if lod <= 1:                                                                                                       # skylight strips: pale sheets a hand above the roof and just under it
            for yc in (-9.0, -1.0, 7.0):
                xa, xb = s * 3.0, s * 11.5; prism_y(p, [(xa, _z_roof(xa) + 0.12), (xb, _z_roof(xb) + 0.12), (xb, _z_roof(xb) + 0.16), (xa, _z_roof(xa) + 0.16)], yc - 0.6, yc + 0.6, "fabric_white")
                prism_y(p, [(xa, _z_roof(xa) - 0.03), (xb, _z_roof(xb) - 0.03), (xb, _z_roof(xb)), (xa, _z_roof(xa))], yc - 0.6, yc + 0.6, GLOW)
    if lod == 0:
        p.box(-0.25, y0 - 1.6, HR + 0.1, 0.25, y1 + 0.4, HR + 0.24, GAL, skip=("bottom",))
        for s in (-1, 1): p.box(s * (HW + ov) - 0.1, y0 - 1.6, HE - 0.32, s * (HW + ov) + 0.1, y1 + 0.4, HE - 0.12, GAL)
    # walls with an inside: a concrete foot, sheet above it
    for bx in ((x0, y0, x0 + WT, y1), (x1 - WT, y0, x1, y1), (x0 + WT, y1 - WT, x1 - WT, y1)):
        p.box(bx[0] - 0.03, bx[1], 0.0, bx[2] + 0.03, bx[3], 1.3, CON, skip=("bottom",)); p.box(bx[0], bx[1], 1.3, bx[2], bx[3], HE, "sheet_cream", skip=("bottom",))
    for ya, yb in ((y1 - WT, y1), (y0, y0 + WT)): prism_y(p, [(x0, HE), (x1, HE), (0.0, HR - 0.02)], ya, yb, "sheet_cream")                    # gables
    p.box(x0, y0, DOOR_TOP, x1, y0 + WT, HE, "sheet_cream", skip=("top",))                                                                     # the panel over the open bays
    for x in POSTS: p.box(x - 0.35, y0 - 0.06, 0.0, x + 0.35, y0 + 0.5, DOOR_TOP, CON, skip=("bottom",))
    for s in (-1, 1): p.box(s * 14.05 - 0.75, y0, 0.0, s * 14.05 + 0.75, y0 + WT, DOOR_TOP, "sheet_cream", skip=("bottom", "top"))
    if lod >= 2: return p
    sign(p, "-y", 0.0, y0, 7.7, 11.0, 1.35, S_DEPOT, proud=0.14)
    for k, cx in enumerate(BAYS):
        sign(p, "-y", cx, y0, DOOR_TOP + 0.75, 2.4, 0.8, S_BAY[k], proud=0.1)
        p.box(cx - BAY_W / 2 - 0.25, y0 - 0.28, DOOR_TOP - 0.02, cx + BAY_W / 2 + 0.25, y0, DOOR_TOP + 0.5, "shutter_steel", skip=("back",))      # the rolled-up door in its box
        for s in (-1, 1): p.box(cx + s * 3.9 - 0.07, y0 + 0.5, 0.0, cx + s * 3.9 + 0.07, y1 - 3.0, 0.005, "road_yellow", skip=("bottom",))      # painted lanes on the floor
    for x in POSTS:                                                                                                                           # yellow and black feet: what a mirror would hit
        for k in range(4 if lod == 0 else 1): p.box(x - 0.38, y0 - 0.09, 0.3 * k, x + 0.38, y0 + 0.53, 0.3 * (k + 1) if lod == 0 else 1.2, "warning_yellow" if k % 2 == 0 else "kerb_black", skip=("bottom", "top"))
    # portal frames: columns on the side walls, rafters under the roof
    for yf in (-9.0, -3.0, 3.0, 9.0) if lod == 0 else (-6.0, 6.0):
        for s in (-1, 1):
            p.box(s * (HW - WT) - (0.35 if s > 0 else 0.0), yf - 0.12, 0.0, s * (HW - WT) + (0.0 if s > 0 else 0.35), yf + 0.12, HE - 0.35, "metal_gate_blue", skip=("bottom",))
            prism_y(p, [(s * (HW - WT), HE - 0.62), (s * (HW - WT), HE - 0.06), (0.0, HR - 0.1), (0.0, HR - 0.6)], yf - 0.1, yf + 0.1, "metal_gate_blue")
    if lod == 0:
        for s in (-1, 1):
            for x in (4.0, 8.0, 12.0): p.box(s * x - 0.06, y0 + WT, _z_roof(x) - 0.16, s * x + 0.06, y1 - WT, _z_roof(x) - 0.04, GAL, skip=())            # purlins
    for cx in BAYS:                                                                                                                            # lamps over each bay
        for yl in (-9.5, -1.0, 7.5):
            zl = _z_roof(cx) - 1.15; p.box(cx - 0.75, yl - 0.13, zl, cx + 0.75, yl + 0.13, zl + 0.06, GLOW, skip=())
            if lod == 0: p.box(cx - 0.8, yl - 0.18, zl + 0.06, cx + 0.8, yl + 0.18, zl + 0.16, GAL, skip=()); [p.tube((cx + d, yl, zl + 0.16), (cx + d, yl, _z_roof(cx + d) - 0.05), 0.015, 0.015, 4, BLK, caps=(False, False)) for d in (-0.6, 0.6)]
    # goods along both sides and the back
    _rack(p, x0 + WT + 0.05, x0 + WT + 1.05, -7.5, 8.7, lod, seed=1); _rack(p, x1 - WT - 1.05, x1 - WT - 0.05, -7.5, 8.7, lod, seed=4)
    for k, (cx, key, h) in enumerate(((-11.6, "burlap", 1.5), (-9.4, "fabric_white", 1.2), (-6.9, "container_blue", 1.4), (-2.4, "timber_light", 1.1), (0.0, "burlap", 1.7), (2.3, "fabric_white", 1.3))):
        p.box(cx - 0.6, 13.0, 0.0, cx + 0.6, 14.2, 0.15, "timber_light", skip=("bottom",)); p.box(cx - 0.55, 13.05, 0.15, cx + 0.55, 14.15, 0.15 + h, key, skip=("bottom",))
    # the office in the back corner: glazed, a stair, a board with the rules
    p.box(6.4, 11.4, 0.0, 13.6, y1 - WT, 2.9, W1, skip=("bottom", "back")); p.box(6.3, 11.3, 2.9, 13.7, y1 - WT, 3.05, CDK, skip=("back",))
    p.box(8.0, 11.36, 1.0, 12.8, 11.4, 2.4, WIN, skip=("back",)); p.box(6.7, 11.36, 0.0, 7.6, 11.4, 2.1, "wood_door", skip=("back", "bottom")); sign(p, "-y", 3.4, y1 - WT, 2.6, 2.6, 1.3, S_SAFE, proud=0.05)
    if lod == 0:
        for cx in (-14.2, 14.2): p.tube((cx, -10.4, 0.55), (cx, -10.4, 1.15), 0.1, 0.1, 8, "paint_red", caps=(True, True))                       # fire extinguishers
        for k in range(4):                                                                                                                     # a stack of truck tyres
            p.tube((-13.6, -12.2, 0.27 * k), (-13.6, -12.2, 0.27 * k + 0.25), 0.5, 0.5, 14, "rubber", caps=(True, True), smooth=False)
    return p


HALL_COLS = [(-HW, -HD, 0, -HW + 1.35, HD, HE), (HW - 1.35, -HD, 0, HW, HD, HE), (-HW, HD - 2.1, 0, HW, HD, HE), (6.3, 11.3, 0, 13.7, HD, 3.0)] + \
            [(x - 0.38, -HD - 0.09, 0, x + 0.38, -HD + 0.53, DOOR_TOP) for x in POSTS[1:3]] + [(-HW, -HD, DOOR_TOP, HW, -HD + 0.5, HE)]

# ------------------------------------------------------------------------------------------------------------------------------------------------ the yard round it (60 x 60 m; the hall stands at x = -5, y = +13)
YW = 29.6; GATE = (-11.0, 1.0)                  # half the walled square; the gate opening along x


def depot_yard(lod):
    """The wall, the open gate, the guard hut and the containers of the 60 x 60 m depot."""
    p = Part("depot_yard"); h = 2.6; g0, g1 = GATE
    wall_run(p, -YW, -YW, g0 - 0.3, -YW, h, lod, key=W1, pier=6.0); wall_run(p, g1 + 0.3, -YW, YW, -YW, h, lod, key=W1, pier=6.0)
    wall_run(p, -YW, -YW, -YW, YW, h, lod, key=W1, pier=6.0); wall_run(p, YW, -YW, YW, YW, h, lod, key=W1, pier=6.0); wall_run(p, -YW, YW, YW, YW, h, lod, key=W1, pier=6.0)
    # containers along the left wall: stacks end to end
    for k, (cy, c1, c2) in enumerate(((-18.5, "container_blue", "container_red"), (-5.8, "container_green", None), (6.9, "container_red", "container_grey"))):
        for lv, key in enumerate((c1, c2)):
            if key: p.box(-28.4, cy - 6.1, 2.6 * lv, -25.96, cy + 6.1, 2.6 * lv + 2.59, key, skip=("bottom",)) if lod else _box_container(p, -27.18, cy, 2.6 * lv, key)
    if lod >= 2: return p
    for gx in (g0 - 0.3, g1 + 0.3):
        p.box(gx - 0.4, -YW - 0.4, 0.0, gx + 0.4, -YW + 0.4, 3.6, INK, skip=("bottom",)); p.box(gx - 0.46, -YW - 0.46, 3.6, gx + 0.46, -YW + 0.46, 3.72, "trim_gold", skip=())
        if lod == 0: p.box(gx - 0.14, -YW - 0.44, 2.9, gx + 0.14, -YW - 0.4, 3.3, GLOW, skip=("back",))
    for s, gx in ((-1, g0 - 0.7), (1, g1 + 0.7)):                                                                                              # the two leaves slid back behind the wall
        xa, xb = sorted((gx, gx + s * 6.0)); p.box(xa, -YW + 0.35, 0.12, xb, -YW + 0.43, 2.4, BLK, skip=())
        if lod == 0:
            for k in range(1, 6): p.box(xa + k - 0.03, -YW + 0.43, 0.12, xa + k + 0.03, -YW + 0.47, 2.4, GAL, skip=("front",))
    sign(p, "-y", g1 + 4.4, -YW - 0.1, 0.75, 5.0, 1.5, S_GATE, proud=0.06)
    # the guard hut beside the way out, the barrier arm up
    hx = g1 + 1.0; hy = -YW + 2.0
    p.box(hx, hy, 0.0, hx + 2.6, hy + 2.6, 2.7, W1, skip=("bottom",)); p.box(hx - 0.35, hy - 0.35, 2.7, hx + 2.95, hy + 2.95, 2.88, INK, skip=())
    p.box(hx - 0.03, hy + 0.4, 1.0, hx, hy + 2.2, 2.1, WIN, skip=("right",)); p.box(hx + 0.5, hy - 0.03, 1.0, hx + 2.1, hy, 2.1, WIN, skip=("back",)); p.box(hx + 2.6, hy + 0.8, 0.0, hx + 2.63, hy + 1.7, 2.1, "wood_door", skip=("left", "bottom"))
    p.box(hx - 0.62, hy + 3.0, 0.0, hx - 0.28, hy + 3.4, 1.05, "warning_yellow", skip=("bottom",))
    for k in range(6): p.box(hx - 0.5, hy + 3.16, 1.0 + 0.8 * k, hx - 0.4, hy + 3.24, 1.0 + 0.8 * (k + 1), "paint_red" if k % 2 else "paint_white", skip=("bottom",))
    # diesel tank with its pump, beside the front wall
    p.tube((11.5, -26.9, 1.7), (17.0, -26.9, 1.7), 1.15, 1.15, 14 if lod == 0 else 8, W1, caps=(True, True))
    for x in (12.6, 15.9): p.box(x - 0.2, -27.8, 0.0, x + 0.2, -26.0, 0.75, CON, skip=("bottom",))
    p.box(18.0, -27.3, 0.0, 18.7, -26.5, 1.7, "paint_red", skip=("bottom",)); p.box(18.1, -27.33, 1.0, 18.6, -27.3, 1.5, "board_dark", skip=("back",))
    return p


def depot_mast(lod):
    """An 11.6 m yard mast with four floodlights on a concrete foot."""
    p = Part("depot_mast"); seg = 12 if lod == 0 else 6
    if lod >= 2: p.box(-0.1, -0.1, 0.0, 0.1, 0.1, 11.4, GAL, skip=("bottom", "top")); p.box(-1.1, -0.2, 11.25, 1.1, 0.2, 11.4, GLOW, skip=("bottom", "back")); return p
    p.box(-0.45, -0.45, 0.0, 0.45, 0.45, 0.7, CON, skip=("bottom",)); p.tube((0, 0, 0.7), (0, 0, 11.6), 0.14, 0.08, seg, GAL, caps=(False, True))
    for dx, dy in ((-0.9, 0.0), (0.9, 0.0), (0.0, -0.9), (0.0, 0.9)):
        p.box(min(0, dx) - 0.06, min(0, dy) - 0.06, 11.34, max(0, dx) + 0.06, max(0, dy) + 0.06, 11.44, GAL, skip=())
        p.box(dx - 0.24, dy - 0.24, 11.22, dx + 0.24, dy + 0.24, 11.34, GLOW, skip=())
        if lod == 0: p.box(dx - 0.28, dy - 0.28, 11.3, dx + 0.28, dy + 0.28, 11.42, GAL, skip=())
    if lod == 0: p.box(-0.18, -0.2, 0.9, 0.18, -0.12, 1.6, BLK)
    return p


def _box_container(p: Part, cx, cy, z0, key):
    """A 40 ft container that stands along Y: ribbed sides, a frame, a door end towards the road."""
    x0, x1, y0, y1, z1 = cx - 1.22, cx + 1.22, cy - 6.1, cy + 6.1, z0 + 2.59
    p.box(x0 + 0.04, y0 + 0.04, z0, x1 - 0.04, y1 - 0.04, z1 - 0.03, key, skip=("bottom",))
    for k in range(20):
        y = y0 + 0.45 + 0.6 * k; p.box(x1 - 0.04, y - 0.12, z0 + 0.16, x1, y + 0.12, z1 - 0.12, key, skip=("left", "bottom"))
    for xa in (x0, x1 - 0.12):
        for ya in (y0, y1 - 0.12): p.box(xa, ya, z0, xa + 0.12, ya + 0.12, z1, key, skip=("bottom",))
        p.box(xa, y0, z1 - 0.12, xa + 0.12, y1, z1, key, skip=()); p.box(xa, y0, z0, xa + 0.12, y1, z0 + 0.14, key, skip=("bottom",))
    for k in range(4): p.tube((x0 + 0.42 + 0.53 * k, y0 + 0.0, z0 + 0.15), (x0 + 0.42 + 0.53 * k, y0 + 0.0, z1 - 0.15), 0.025, 0.025, 5, GAL, caps=(False, False))


def _gate_walls(x0, y0, x1, y1, h, g0, g1, t=0.4):
    return [(x0, y1 - t / 2, 0.0, x1, y1 + t / 2, h), (x0 - t / 2, y0, 0.0, x0 + t / 2, y1, h), (x1 - t / 2, y0, 0.0, x1 + t / 2, y1, h), (x0, y0 - t / 2, 0.0, g0, y0 + t / 2, h), (g1, y0 - t / 2, 0.0, x1, y0 + t / 2, h)]


YARD_COLS = _gate_walls(-YW, -YW, YW, YW, 2.6, GATE[0] - 0.1, GATE[1] + 0.1) + [(-28.4, -24.6, 0.0, -25.96, 13.0, 5.2), (GATE[1] + 1.0, -YW + 2.0, 0.0, GATE[1] + 3.6, -YW + 4.6, 2.7), (11.4, -28.1, 0.0, 18.8, -25.7, 2.9)]

# ------------------------------------------------------------------------------------------------------------------------------------------------ the home (28 x 26 m)
CX, CY = 13.8, 12.8; DRIVE = (3.6, 11.2)        # half the walled lot; the drive's strip along x


def _bed(p: Part, x0, y0, x1, y1, lod, seed=0):
    """A narrow garden bed: a low clipped hedge at the back of a concrete border, tufts of flowers in front of it."""
    p.box(x0, y0, 0.0, x1, y1, 0.16, CON, skip=("bottom",)); p.box(x0 + 0.1, y0 + 0.1, 0.16, x1 - 0.1, y1 - 0.1, 0.19, "dry_earth", skip=("bottom",))
    along = (x1 - x0) >= (y1 - y0); L = (x1 - x0) if along else (y1 - y0); W = (y1 - y0) if along else (x1 - x0)
    if along: p.box(x0 + 0.2, y0 + 0.15, 0.19, x1 - 0.2, y0 + 0.15 + W * 0.42, 0.72, "hedge_green", skip=("bottom",))
    else: p.box(x1 - 0.15 - W * 0.42, y0 + 0.2, 0.19, x1 - 0.15, y1 - 0.2, 0.72, "hedge_green", skip=("bottom",))
    if lod: return
    n = int(L / 0.62)
    for k in range(n):
        t = 0.35 + (L - 0.7) * (k + 0.5) / n; r = 0.17 + 0.05 * ((k * 7 + seed) % 3); o = W * (0.74 + 0.05 * ((k * 5 + seed) % 3 - 1)); key = ("flower_red", "flower_bougainvillea", "leaf_green", "flower_red", "leaf_green")[(k * 3 + seed) % 5]
        x, y = (x0 + t, y0 + o) if along else (x1 - o, y0 + t); p.blob((x, y, 0.19 + r * 0.7), (r, r, r * 0.95), key, subdiv=0, jitter=0.25, seed=seed * 31 + k)


def home(lod):
    """A family home: white two-storey house with a dark base band and tall windows, a car porch over the drive, red pavers, an open gate."""
    p = Part("home"); x0, x1, y0, y1, sh = -11.0, 3.0, 1.0, 11.0, 3.3
    p.box(x0, y0, 0.0, x1, y1, sh * 2, W1, skip=("bottom",)); roof_flat(p, x0, y0, x1, y1, sh * 2, W1, lod, h=0.8)
    p.box(-4.4, y0 - 1.6, 0.0, 0.2, y0, sh * 2 + 1.5, W3, skip=("bottom", "back"))                                                               # the stair tower that carries the front door
    wall = dict(key=W1, pier=4.6); g0, g1 = DRIVE
    wall_run(p, -CX, -CY, g0 - 0.3, -CY, 2.3, lod, **wall); wall_run(p, g1 + 0.3, -CY, CX, -CY, 2.3, lod, **wall)
    wall_run(p, -CX, -CY, -CX, CY, 2.3, lod, **wall); wall_run(p, CX, -CY, CX, CY, 2.3, lod, **wall); wall_run(p, -CX, CY, CX, CY, 2.3, lod, **wall)
    p.box(x1, 0.4, 3.15, 11.6, 9.0, 3.45, W1, skip=("left",))                                                                                    # the car porch
    if lod >= 2: return p
    columns(p, [(11.2, 0.8), (11.2, 8.6)], 0.0, 3.15, 0.17, key=W1, lod=lod)
    p.box(x1, 0.3, 3.45, 11.7, 9.1, 3.6, INK, skip=("left",)); p.box(x0 - 0.12, y0 - 0.12, sh * 2 + 0.8, x1 + 0.12, y1 + 0.12, sh * 2 + 0.92, INK, skip=())     # dark copings
    p.box(-4.52, y0 - 1.72, sh * 2 + 1.5, 0.32, y0 + 0.1, sh * 2 + 1.62, INK, skip=())
    windows(p, "-y", x0 + 0.3, -4.6, y0, [0, 1], lod, z0=0.7, sh=sh, bay=3.0, w=2.2, h=1.9, shade=True); windows(p, "-y", 0.4, x1 - 0.1, y0, [0, 1], lod, z0=0.9, sh=sh, bay=2.4, w=1.4, h=1.6)
    windows(p, "-x", y0 + 0.4, y1 - 0.4, x0, [0, 1], lod, z0=0.9, sh=sh, bay=3.0, w=1.4, ac=0.5); windows(p, "+x", y0 + 0.4, y1 - 0.4, x1, [1], lod, z0=0.9, sh=sh, bay=3.0, w=1.4, ac=0.5); windows(p, "+y", x0 + 0.4, x1 - 0.4, y1, [0, 1], lod, z0=0.9, sh=sh, bay=3.3, w=1.3)
    yf = y0 - 1.6
    p.box(-2.95, yf - 0.05, 0.32, -1.25, yf, 2.7, "wood_door", skip=("back",)); p.box(-2.95, yf - 0.04, 3.6, -1.25, yf, 6.9, WIN, skip=("back",))                        # the door and the tall stair window
    p.box(-3.5, yf - 1.5, 2.85, -0.7, yf, 3.05, INK, skip=("back",)); steps(p, -3.4, -0.8, yf, 2)
    sign(p, "-y", -0.55, yf, 1.6, 0.5, 0.34, S_HOME, proud=0.04)
    p.box(x1, 3.0, 0.32, x1 + 0.04, 4.0, 2.5, "wood_door", skip=("left",))                                                                       # the side door under the porch
    # paving: painted on the plate, so only borders and beds here
    for (bx0, by0, bx1, by1, sd) in ((-13.2, -12.2, 2.6, -10.9, 21), (-10.8, -0.9, -5.0, 0.6, 22), (11.9, -12.0, 13.2, 6.0, 23)): _bed(p, bx0, by0, bx1, by1, lod, seed=sd)
    for gx in (g0 - 0.3, g1 + 0.3):
        p.box(gx - 0.32, -CY - 0.32, 0.0, gx + 0.32, -CY + 0.32, 2.9, W3, skip=("bottom",)); p.box(gx - 0.38, -CY - 0.38, 2.9, gx + 0.38, -CY + 0.38, 3.02, INK, skip=())
        if lod == 0: p.box(gx - 0.16, -CY - 0.16, 3.02, gx + 0.16, -CY + 0.16, 3.34, GLOW, skip=("bottom",))
    for s, gx in ((1, g0), (-1, g1)):                                                                                                            # the gate stands open: both leaves folded in along the drive
        p.box(gx - 0.05, -CY + 0.35, 0.08, gx + 0.05, -CY + 3.95, 2.2, BLK, skip=())
        if lod == 0:
            for k in range(1, 6): p.box(gx + s * 0.05 - 0.02, -CY + 0.35 + 0.6 * k - 0.03, 0.1, gx + s * 0.05 + 0.02, -CY + 0.35 + 0.6 * k + 0.03, 2.15, "trim_gold", skip=())
    # the water tank on its stand and the generator house, behind the house on the right
    for sx in (6.6, 8.6):
        for sy in (10.0, 11.8): p.box(sx - 0.07, sy - 0.07, 0.0, sx + 0.07, sy + 0.07, 4.2, GAL, skip=("bottom",))
    p.box(6.4, 9.8, 4.2, 8.8, 12.0, 4.32, GAL, skip=()); p.tube((7.6, 10.9, 4.32), (7.6, 10.9, 6.3), 0.95, 0.95, 14 if lod == 0 else 8, INK, caps=(False, True))
    p.box(10.2, 10.0, 0.0, 12.9, 12.0, 1.9, W3, skip=("bottom",)); p.box(10.0, 9.8, 1.9, 13.0, 12.2, 2.0, "roof_zinc", skip=()); p.box(10.7, 9.97, 0.3, 12.3, 10.0, 1.5, "shutter_steel", skip=("back",))
    if lod == 0:
        band(p, x0, y0, x1, y1, 0.0, h=0.45, key=W3, out=0.03); dish(p, x0 + 1.6, y1 - 1.6, sh * 2 + 0.83)
        for (x, y, z) in ((5.4, 4.5, 3.11), (9.2, 4.5, 3.11)): p.box(x - 0.18, y - 0.18, z, x + 0.18, y + 0.18, z + 0.04, GLOW, skip=("top",))
    return p


HOME_COLS = [(-11.0, 1.0, 0.0, 3.0, 11.0, 7.4), (-4.4, -0.6, 0.0, 0.2, 1.0, 7.4)] + _gate_walls(-CX, -CY, CX, CY, 2.3, DRIVE[0] - 0.1, DRIVE[1] + 0.1, 0.36) + \
            [(11.0, 0.6, 0.0, 11.4, 1.0, 3.1), (11.0, 8.4, 0.0, 11.4, 8.8, 3.1), (6.4, 9.8, 0.0, 13.0, 12.2, 2.4)]

extra("aro_depot_hall_a", "S", "GLOBAL", ["R-013", "R-014"], heads=[(cx, yl, _z_roof(cx) - 1.2) for cx in BAYS for yl in (-9.5, 3.0)], preset="glow_door", tags=["industrial", "logistics", "warehouse", "start_place"], intensity=1.0, range=14, poolRadius=5.0)
extra("aro_depot_yard_a", "S", "GLOBAL", ["R-013", "R-014"], tags=["industrial", "logistics", "start_place"])
extra("aro_depot_mast_a", "S", "GLOBAL", ["R-013"], heads=[(-0.9, 0.0, 11.2), (0.9, 0.0, 11.2), (0.0, -0.9, 11.2), (0.0, 0.9, 11.2)], preset="mast", tags=["street_lighting", "industrial"], intensity=1.2, range=28, poolRadius=9.0, realLight=False)
extra("aro_home_a", "S", "GLOBAL", ["R-006", "R-009"], heads=[(5.4, 4.5, 3.0), (9.2, 4.5, 3.0), (-2.1, -1.4, 2.8), (DRIVE[0] - 0.3, -CY, 3.2), (DRIVE[1] + 0.3, -CY, 3.2)], preset="glow_door", tags=["residential", "duplex", "start_place"], intensity=1.0, range=10, poolRadius=3.5)
