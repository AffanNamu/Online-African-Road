#!/usr/bin/env python3
"""JALINGO (Taraba): the state capital where the Mayo Gwoi meets the Lamurde: the trunk road from Wukari with its bridge, the new town with the stadium, the old town between the rivers, the government quarter in the south-west and the road on to Numan and Yola (docs/JALINGO_CITY.md).
True positions and true scale: both rivers, the five bridges, the main roads, the stadium and the hills are read from a free Sentinel-2 picture (18 November 2025); the smaller streets are SIMPLIFIED and carry no names. The ground is near-flat.
Buildings: the northern towns' (tools/cities/yola.py). Run from the repository root:  python3 tools/cities/jalingo.py [--check] [--plan file.png]"""
import json, math, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import citygen as G                                                    # noqa: E402
import lagos as LG                                                     # noqa: E402
import abuja as AB                                                     # noqa: E402
import kaduna as KD                                                    # noqa: E402
import yola as YL                                                      # noqa: E402
from lagos import L, S                                                 # noqa: E402
from citygen import City, Curve, Y                                     # noqa: E402

RID = "ng-jalingo-city"; E0, N0 = 8500.0, 6500.0; WATER_Y, DECK = 6.6, 12.4            # points are written as metres from E 750000, N 980000 (UTM zone 32 N); the game's middle is E 758500, N 986500
SOURCE = "Rivers, bridges, main roads, stadium and hills read from Copernicus Sentinel-2 imagery of 18 November 2025 (free and open data; contains modified Copernicus Sentinel data 2025)."
P = lambda e, n: (round(e - E0, 1), round(n - N0, 1)); U = lambda pts: [P(*p) for p in pts]
STADIUM = (8890.0, 10270.0)
# the middle (E, N) and half the width of the two rivers: the Lamurde from the south-east round the old town to the west, the Mayo Gwoi from the east into it
LAMURDE = [((14300, -2200), 58), ((13300, -900), 58), ((12900, -300), 58), ((12200, -150), 56), ((11880, 230), 56), ((11620, 1000), 56), ((11548, 1381), 54), ((11400, 1595), 52), ((11095, 1650), 50), ((10714, 1690), 50), ((10333, 1857), 54), ((10048, 2190), 56), ((9810, 2524), 56), ((9524, 2762), 54), ((9190, 2905), 50), ((8976, 3071), 48), ((8860, 3290), 48), ((8619, 3450), 50),
           ((8286, 3480), 54), ((8000, 3385), 56), ((7714, 3405), 54), ((7450, 3530), 52), ((7220, 3750), 52), ((7024, 3930), 52), ((6930, 4200), 56), ((6907, 4611), 58), ((6885, 4960), 56), ((6830, 5290), 56), ((6685, 5570), 56), ((6480, 5790), 52), ((6204, 5863), 48), ((5970, 5930), 48), ((5815, 6130), 50), ((5759, 6389), 50), ((5735, 6640), 50), ((5610, 6810), 50),
           ((5352, 6870), 50), ((4907, 6870), 52), ((4500, 6910), 54), ((4204, 7074), 54), ((4040, 7270), 52), ((3759, 7300), 52), ((3463, 7210), 54), ((3056, 7200), 58), ((2500, 7260), 60), ((2000, 7700), 60), ((1600, 8200), 60), ((1150, 8750), 60), ((300, 9400), 60), ((-1500, 10600), 60)]
GWOI = [((21500, 700), 30), ((17500, 3000), 30), ((16600, 3500), 28), ((15800, 4200), 28), ((15000, 4570), 28), ((14714, 4880), 28), ((14333, 5140), 28), ((14000, 5240), 28), ((13762, 5660), 28), ((13571, 5905), 26), ((13333, 6286), 24), ((13120, 6560), 24), ((12900, 6690), 24), ((12600, 6715), 24), ((12286, 6643), 24), ((12048, 6500), 24), ((11429, 6476), 22), ((10952, 6500), 22), ((10714, 6690), 22), ((10476, 6881), 24),
        ((10190, 7080), 24), ((9930, 7085), 24), ((9667, 6881), 24), ((9476, 6560), 22), ((9048, 6500), 22), ((8796, 6605), 22), ((8500, 6750), 22), ((8130, 6741), 22), ((7870, 6778), 22), ((7685, 6741), 22), ((7480, 6620), 22), ((7204, 6537), 22), ((6907, 6574), 22), ((6648, 6685), 24), ((6204, 6722), 26), ((5880, 6700), 30)]
BRIDGES = dict(main=((5352, 6870), 100.0), town=((7855, 6778), 48.0), south=((8960, 3095), 78.0), school=((10985, 6490), 46.0), east=((13105, 6575), 50.0))

LOW = [q for q in YL.SHOP if q["prop"] != "kaduna_office_dark_a"]
STYLES = dict(YL.STYLES, shops=S(LOW, (3.5, 6.0), (0.8, 3.5), 130.0, 0.97, YL.WORSHIP, 4, rows=2), strip=S(LOW, (4.0, 7.0), (1.0, 4.0), 140.0, 0.92, YL.WORSHIP, 6))


def banks():
    """The land outlines (clockwise): south-west of the Lamurde, the tongue between the two rivers with the old town, and the land north of both."""
    import numpy as np
    def sides(river):
        c = Curve(U([p for p, _ in river])); w = np.interp(c.s, c.knots, [h for _, h in river]); left, right = [], []
        for s in np.arange(0.0, c.length, 14.0):
            if not (-6600.0 < c.at(s)[1] < 9200.0 and -7900.0 < c.at(s)[0] < 7600.0) and int(s / 14.0) % 30 and s < c.length - 14.0: continue
            (x, z), (dx, dz) = c.at(s), c.dir(s); h = float(np.interp(s, c.s, w)); a, b = h + 4.0 * math.sin(s / 41.0) + 2.0 * math.sin(s / 15.0 + 1.0), h + 4.0 * math.sin(s / 47.0 + 2.0) + 2.0 * math.sin(s / 17.0)
            left.append((round(x - dz * a, 1), round(z + dx * a, 1))); right.append((round(x + dz * b, 1), round(z - dx * b, 1)))
        return left, right
    south, tongue_l = sides(LAMURDE); tongue_g, north = sides(GWOI)                                  # looking downstream: the Lamurde runs north-west, the Mayo Gwoi west
    m = P(5735, 6640); k = min(range(len(tongue_l)), key=lambda i: math.hypot(tongue_l[i][0] - m[0], tongue_l[i][1] - m[1])); far = 17000.0
    return dict(south=south, right=tongue_l, gl=tongue_g, gr=north, k=k, far=far)


def rings(b):
    """Which side is which is read from the outlines themselves: the two rivers cut the plane into three pieces of land."""
    lam_sw, lam_ne, gwoi_s, gwoi_n, k, far = b["south"], b["right"], b["gl"], b["gr"], b["k"], b["far"]
    sw = lam_sw + [(-far, lam_sw[-1][1]), (-far, -far), (lam_sw[0][0], -far)]
    tongue = lam_ne[:k - 3] + [q for q in gwoi_s[::-1] if True] + [(far, gwoi_s[0][1]), (far, -far), (lam_ne[0][0], -far)]
    north = gwoi_n + lam_ne[k + 9:] + [(-far, lam_ne[-1][1]), (-far, far), (far, far), (far, gwoi_n[0][1])]
    return [r if LG.area(r) < 0 else r[::-1] for r in (sw, tongue, north)]


def build():
    c = City(RID, YL.profiles(), (-7400.0, -6300.0, 6300.0, 9800.0)); KD.DECK = DECK; decks = []

    def over(pts, key, ramp=105.0):
        (e, n), reach = BRIDGES[key]; q, y, _ = KD.bridge(pts, P(e, n), reach, ramp, 35.0); return q, y
    M = U([(1300, 3980), (1800, 4120), (2500, 4389), (3056, 4574), (3722, 4815), (4130, 5056), (4389, 5315), (4574, 5574), (4796, 5944), (5019, 6315), (5241, 6685), (5426, 6981), (5574, 7278), (5759, 7593), (5944, 7833), (6204, 8093), (6500, 8278), (6905, 8548), (7381, 8833), (7952, 9190), (8476, 9500), (9000, 9857), (9476, 10190), (9857, 10524), (10238, 10905), (10667, 11262),
           (11190, 11595), (11667, 11833), (12143, 12071), (12714, 12414), (13000, 12619), (13190, 12905), (13310, 13262), (13400, 14000), (13650, 14750), (14250, 15400), (15400, 15760)])
    pts, ys = over(M, "main"); main = c.street(RID, "Wukari road, the Lamurde bridge and the Numan road", pts, "kano_arterial", ys, main=True); mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]; main.deck = KD.on_deck(mc); a, b = main.deck
    s1, s2, s3, s4, s5, s6 = at(3722, 4815), at(4574, 5574), at(6204, 8093), at(6905, 8548), at(9476, 10190), at(10667, 11262)
    main.left = [("town", at(2700, 4450), s1), ("strip", s1, s2), ("town", s2 + 40, a - 330), ("strip", b + 60, s3), ("shops", s3, s4 - 40), ("strip", s4 + 40, at(8650, 9620)), ("civic", at(9130, 9950), s5), ("strip", s5 + 40, s6), ("town", s6 + 40, 1e6)]
    main.right = [("civic", at(2500, 4389), at(3100, 4590)), ("town", at(3200, 4620), s1), ("strip", s1, s2), ("town", s2 + 40, a - 330), ("strip", b + 60, s3), ("shops", s3, s4 - 40), ("strip", s4 + 40, s5), ("shops", s5 + 40, s6), ("town", s6 + 40, 1e6)]
    A = lambda i, n, p, prof, **k: c.street(i, n, U(p), prof, **k); R, C, D = "kano_arterial", "kano_collector", "kano_local"; both = lambda s: dict(left=s, right=s); T, B, V, O, H, K = both("town"), both(["shops"]), both("civic"), both("old"), both("gra"), both("strip")

    def cross(i, n, p, key, prof, **k):                                                                 # a street with a bridge of its own
        q, y = over(U(p), key); st = c.street(i, n, q, prof, y, **k); st.decks = [KD.on_deck(st.curve)]; return st

    def grid(pre, name, e, n, turn, us, vs, prof=D, wide=(), **k):
        for kind, i, p in G.checker(e, n, turn, us, vs): A("%s_%s%d" % (pre, kind, i), name, p, C if ("uv"[kind == "ew"], i) in wide else prof, **k)
    # ---- the way through the old town: over the Mayo Gwoi, down the market street and over the Lamurde
    cross("town_road", "road through the old town", [(6950, 8575), (7110, 8430), (7333, 8167), (7476, 7833), (7540, 7452), (7667, 7071), (7800, 6848), (7907, 6640), (8056, 6389), (8278, 6093), (8611, 5833), (8981, 5537), (9110, 5390), (9286, 5119), (9430, 4900), (9500, 4700), (9545, 4476), (9590, 4048), (9690, 3700), (9730, 3520)], "town", R, left=["shops", "strip"], right=["shops", "strip"])
    q, y = over(U([(9720, 3600), (9400, 3420), (9180, 3280), (8960, 3095), (8740, 2990), (8450, 2925), (8143, 2857), (7750, 2850), (7300, 3000), (6950, 3250), (6600, 3650), (6330, 3960), (6100, 4350), (5930, 4650), (5700, 4880), (5350, 5150), (5000, 5380), (4640, 5560)]), "south"); st = c.street("south_road", "road over the south bridge", q, C, y, **T); st.decks = [KD.on_deck(st.curve)]
    A("loop", "road east of the old town", [(9720, 3590), (10000, 3619), (10333, 3690), (10700, 3690), (11048, 3690), (11524, 3810), (11800, 4000), (11905, 4300), (11760, 4550), (11524, 4810), (11330, 5080), (11150, 5330), (10960, 5480)], C, left=["shops", "town"], right=["shops", "town"])
    A("diag", "road to the south-east", [(9470, 4800), (9700, 4550), (9952, 4286), (10200, 4000), (10429, 3762), (10667, 3333), (10810, 2857), (11048, 2524), (11500, 2230), (12200, 2000), (13000, 1950), (13700, 1820), (14400, 1650)], C, left=["shops", "town"], right=["shops", "town"])
    cross("school_road", "road over the school bridge", [(10400, 11040), (10480, 10900), (10700, 10640), (10800, 10400), (10833, 10071), (10833, 9500), (10800, 9119), (10800, 8780), (10900, 8580), (11048, 8430), (11190, 8000), (11238, 7643), (11160, 7310), (11080, 7030), (11020, 6790), (10985, 6490), (10950, 6190), (10910, 5900), (10950, 5600), (10930, 5350), (10880, 5000)], "school", C, left=["shops", "town"], right=["shops", "town"])
    A("mid_ew", "road across the old town", [(9230, 5190), (9500, 5170), (9900, 5230), (10300, 5350), (10570, 5430), (10930, 5520), (11400, 5470), (11900, 5400), (12500, 5380), (13200, 5350)], C, **B)
    cross("east_road", "road past the university", [(12640, 12380), (12800, 12100), (12960, 11830), (13160, 11440), (13140, 11000), (13070, 10800), (12905, 10450), (12860, 10000), (12860, 9500), (12930, 9000), (12980, 8500), (13010, 8000), (13040, 7500), (13060, 7050), (13105, 6575), (13160, 6200), (13220, 5714), (13280, 5250), (13300, 4900), (13320, 4560), (13400, 4200)], "east", C, left=["civic", "town"], right=["town"])
    A("lau_road", "road to Lau", [(6880, 8510), (6700, 8850), (6524, 9310), (6381, 9786), (6200, 10180), (6270, 10620), (6333, 10976), (6214, 11595), (6167, 12310), (6095, 13024), (5980, 13700), (5700, 14130), (5000, 14620), (4320, 15080), (4060, 15600)], C, left=["shops", "town"], right=["shops", "town"])
    A("east_out", "road to the east", [(11905, 4330), (12300, 4440), (12800, 4400), (13330, 4380), (13900, 4430), (14500, 4500), (14900, 4520)], C, left=["town"], right=["town"])
    # ---- the government quarter in the south-west
    A("gov_main", "road of the government quarter", [(4480, 5440), (4444, 5130), (4352, 4796), (4204, 4426), (4111, 4130), (4030, 3850), (3722, 3463), (3426, 3167), (3230, 2850), (3130, 2300)], C, **V); A("gov_b", "road of the government quarter", [(4430, 5080), (4700, 5010), (4640, 4740), (4460, 4600), (4290, 4640)], D, **V); A("gov_c", "road of the government quarter", [(4660, 5000), (5000, 4900), (5330, 4760), (5800, 4790)], D, **H)
    A("gov_d", "road of the government quarter", [(4200, 4420), (4600, 4350), (4900, 4100)], D, **V); A("gov_e", "street of the south-west", [(3250, 4640), (3300, 4250), (3380, 3850), (3560, 3590), (3700, 3450)], C, **H); A("gov_f", "street of the south-west", [(3310, 4180), (3750, 4180), (4120, 4170)], D, **H); A("gov_g", "street of the south-west", [(3385, 3840), (3700, 3850), (4030, 3860)], D, **H); A("gov_h", "street of the south-west", [(3730, 4810), (3740, 4500), (3750, 4180), (3730, 3850)], D, **H)
    A("w_a", "street of the west side", [(4580, 5590), (4300, 5760), (4000, 6100), (3900, 6350), (3400, 6420), (3000, 6700), (2500, 6850)], C, **T); A("w_b", "street of the west side", [(3990, 6110), (4350, 6090), (4850, 6040)], D, **T); A("w_c", "street of the west side", [(3560, 4760), (3480, 5200), (3450, 5700), (3420, 6410)], C, **T); A("w_d", "street of the west side", [(3480, 5250), (3900, 5270), (4350, 5290)], D, **T); A("w_e", "street of the west side", [(3450, 5720), (3850, 5730), (4310, 5750)], D, **T)
    A("s_a", "street of the south bank", [(4610, 5520), (4900, 5600), (5250, 5540), (5650, 5400), (5870, 5200), (5930, 4660)], C, **T); A("s_b", "street of the south bank", [(5250, 5550), (5230, 5240)], D, **T); A("s_c", "street of the south bank", [(6100, 4360), (6450, 4500), (6700, 4350), (6720, 4050), (6620, 3640)], D, **T)
    grid("sb", "street of the south bank", 6250, 1650, 4.0, (0, 300, 610, 920, 1220, 1530), (0, 280, 560, 850), wide=(("v", 2), ("u", 2)), **T); A("sb_l1", "street of the south bank", [(6920, 2470), (7050, 2800), (7170, 3080)], C, **T); A("sb_l2", "street of the south bank", [(6299, 2348), (6200, 2430), (6170, 2800), (6250, 3300), (6440, 3820)], C, **T)
    # ---- the old town between the rivers
    old = "street of the old town"; grid("od", old, 8480, 3800, -2.0, (0, 220, 440, 660, 870), (0, 200, 400, 600, 800, 1000), wide=(("v", 3), ("u", 2)), **O); A("od_l1", old, [(9340, 4310), (9570, 4320)], C, **B); A("od_l2", old, [(9365, 3930), (9630, 3920)], D, **B); A("od_l3", old, [(8960, 4810), (8980, 5150), (9000, 5510)], C, **O)
    A("ow_1", old, [(7180, 6200), (7300, 5800), (7600, 5400), (7900, 5050), (8180, 4760), (8470, 4640)], C, **O); A("ow_2", old, [(7180, 6190), (7560, 6230), (8160, 6230)], C, **B); A("ow_3", old, [(7600, 6230), (7680, 5800), (7610, 5400)], D, **O); A("ow_4", old, [(7680, 5800), (8150, 5760), (8590, 5840)], C, **O); A("ow_5", old, [(7920, 5040), (8250, 5250), (8630, 5320), (9000, 5350)], C, **O); A("ow_6", old, [(8150, 5760), (8180, 5480), (8250, 5250), (8200, 4770)], D, **O)
    A("on_1", "street north of the old town", [(8180, 6210), (8500, 6330), (8950, 6330), (9330, 6250), (9700, 6290), (10200, 6370), (10650, 6330), (10930, 6100)], C, **T); A("on_2", "street north of the old town", [(8950, 6330), (8900, 5950), (8830, 5670)], C, **T); A("on_3", "street north of the old town", [(9330, 6250), (9300, 5800), (9200, 5270)], C, **T); A("on_4", "street north of the old town", [(8890, 5930), (9300, 5880), (9700, 5930)], D, **T); A("on_5", "street north of the old town", [(9900, 6890), (9850, 6600), (9830, 6310)], D, **T)
    A("cv_1", "road of the schools", [(9960, 4280), (10250, 4480), (10500, 4680), (10880, 4760), (11300, 4740), (11560, 4780)], C, **V); A("cv_2", "road of the schools", [(9880, 5220), (9960, 4900), (10220, 4460)], D, **V); A("cv_3", "road of the schools", [(10890, 5000), (10880, 4760), (10850, 4300), (10830, 3700)], C, **T)
    # ---- the east side
    grid("e1", "street of the east side", 11150, 5680, 0.0, (0, 240, 480, 720, 960), (0, 190, 380, 600), wide=(("u", 2),), **O); A("e1_l", "street of the east side", [(11750, 5680), (11750, 5440)], C, **B); A("e1_l2", "street of the east side", [(11160, 5970), (10915, 5960)], C, **B)
    A("e_ns1", "street of the east side", [(12300, 5390), (12310, 4900), (12300, 4440), (12280, 3900), (12200, 3500), (12200, 3000), (12230, 2500), (12200, 2010)], C, **T); A("e_ns2", "street of the east side", [(12800, 5370), (12800, 4900), (12800, 4400), (12830, 3850), (12850, 3300), (12850, 2700), (12900, 1960)], C, **T)
    A("e_ns3", "street of the east side", [(13400, 4390), (13430, 3850), (13480, 3300), (13480, 2700), (13500, 1880)], D, **T); A("e_ew0", "street of the east side", [(11920, 4900), (12310, 4900), (12800, 4900), (13290, 4900)], D, **T); A("e_ew1", "street of the east side", [(11770, 3960), (12280, 3900), (12830, 3850), (13430, 3850), (13900, 3870)], C, **T)
    A("e_ew2", "street of the east side", [(10660, 3340), (11150, 3330), (11650, 3420), (12200, 3480), (12850, 3300), (13480, 3300), (13950, 3330)], C, **T); A("e_ew3", "street of the east side", [(10820, 2850), (11300, 2930), (11750, 2980), (12200, 2990), (12850, 2700), (13480, 2700), (13980, 2720)], C, **T); A("e_ew4", "street of the east side", [(11780, 2540), (12230, 2500), (12860, 2340), (13490, 2300)], D, **T)
    A("e_ns4", "street of the east side", [(11300, 3740), (11150, 3330), (11300, 2930), (11330, 2340)], D, **T); A("e_ns5", "street of the east side", [(11770, 3960), (11650, 3420), (11750, 2980), (11780, 2540), (11770, 2140)], D, **T); A("c_s1", "street above the river", [(9700, 3480), (9950, 3150), (10200, 2750), (10500, 2400), (10730, 2270), (10920, 2360), (11010, 2570)], C, **O)
    A("c_s2", "street above the river", [(9960, 3130), (10300, 3180), (10700, 3230)], D, **O); A("c_s3", "street above the river", [(10240, 2700), (10500, 2780), (10820, 2830)], D, **O); A("c_s4", "street above the river", [(10250, 3670), (10300, 3180), (10500, 2780), (10500, 2400)], D, **O)
    # ---- the new town, north of the Mayo Gwoi and west of the school road
    new = "street of the new town"; A("n_a", new, [(5830, 7690), (6100, 7500), (6400, 7300), (6750, 7560), (7080, 7770), (7480, 7770)], C, **T); A("n_b", new, [(6260, 8120), (6480, 7870), (6750, 7560)], C, **T); A("n_c", new, [(6480, 7870), (6850, 8060), (7330, 8160)], D, **T); A("n_d", new, [(5800, 7650), (5550, 7750), (5420, 8000)], D, **T)
    A("n_e", new, [(7350, 8150), (7600, 8020), (8000, 7950), (8550, 7950), (9050, 7980), (9500, 8030), (10200, 8060), (10800, 8050), (11180, 8030)], C, **T); A("n_f", new, [(7540, 7430), (8000, 7480), (8550, 7480), (9050, 7480), (9560, 7500)], C, **T); A("n_g", new, [(7700, 7030), (8050, 7120), (8550, 7130), (9050, 7100), (9350, 7120)], D, **T)
    A("n_h", new, [(8030, 7960), (8000, 7480), (8050, 7120)], D, **V); A("n_i", new, [(8560, 8350), (8550, 7950), (8550, 7480), (8550, 7130)], C, **T); A("n_j", new, [(9050, 8330), (9050, 7980), (9050, 7480), (9050, 7100)], D, **T)
    A("n_l", new, [(7340, 8800), (7500, 8560), (7800, 8330), (8100, 8290), (8560, 8350), (9050, 8330), (9420, 8340), (10000, 8390), (10500, 8440), (10950, 8500)], C, left=["shops", "town"], right=["shops", "town"]); A("n_k", new, [(9560, 7490), (9500, 8030), (9490, 8330)], D, **T); A("n_m", new, [(7820, 8320), (7600, 8020)], D, **H); A("n_n", new, [(8330, 9410), (8600, 9200), (8870, 8950), (9150, 8700), (9400, 8330)], C, **T)
    A("n_o", new, [(8800, 9720), (8970, 9550), (9100, 9200), (9250, 8950), (9120, 8730)], D, **T); A("n_p", new, [(9180, 9970), (9400, 9700), (9650, 9350), (9750, 9000), (9800, 8700), (10000, 8390)], C, **T); A("n_q", new, [(8600, 9200), (9100, 9200), (9700, 9200)], D, **T); A("n_r", new, [(8960, 9550), (9500, 9550), (9820, 9540)], D, **T); A("n_s", new, [(9860, 10510), (10130, 10250), (10250, 9900), (10200, 9600), (9960, 9530), (9660, 9340)], C, **T)
    A("n_t", new, [(10250, 9900), (10500, 9980), (10830, 10000)], D, **T); A("n_u", new, [(10300, 8420), (10250, 8060), (10250, 7650), (10300, 7350)], D, **T); A("n_v", new, [(9900, 7540), (10250, 7650), (10700, 7600), (11230, 7620)], D, **T); A("n_w", new, [(10700, 8060), (10700, 7600), (10760, 7250), (11130, 7180)], D, **T)
    A("nn_a", "street of the northern town", [(6720, 8800), (7080, 9130), (7560, 9360), (7900, 9200)], C, **T); A("nn_b", "street of the northern town", [(6440, 9560), (6900, 9560), (7380, 9690), (7850, 9850), (8250, 9950), (8620, 9620)], C, **T); A("nn_c", "street of the northern town", [(7560, 9350), (7380, 9690), (7300, 10100), (7280, 10480)], D, **T); A("nn_d", "street of the northern town", [(6240, 10440), (6800, 10380), (7290, 10400), (7750, 10350), (8230, 10380)], C, **T)
    A("nn_e", "street of the northern town", [(7850, 9850), (7750, 10350), (7760, 10900)], D, **T); A("nn_f", "street of the northern town", [(7800, 9830), (8040, 9430), (8120, 9300)], C, **T); A("nn_g", "road to the stadium", [(8650, 9640), (8560, 10000), (8400, 10400), (8280, 10780), (8110, 11140), (8000, 11360)], C, left=["town"], right=["town"]); A("nn_h", "road to the housing estates", [(9500, 10220), (9330, 10560), (9100, 10900), (8900, 11200), (8800, 11380)], C, **T)
    A("nn_s", "stadium road", [(9060, 9895), (9030, 10120), (9010, 10400), (8800, 10520), (8370, 10500)], C, left=["civic"], right=["civic"]); A("on_6", "field road", [(10300, 5350), (10330, 5800), (10300, 6360)], D); A("nn_i", "street of the northern town", [(8110, 11140), (8500, 11200), (8890, 11210), (9300, 11250), (9800, 11290), (10300, 11380), (10800, 11380)], C, **T); A("nn_j", "street of the northern town", [(9850, 11300), (9900, 10950), (10080, 10760)], D, **T); A("nn_k", "street of the northern town", [(9210, 10740), (9550, 10850), (9900, 10950)], D, **T)
    grid("es", "street of the estate", 10860, 11560, -32.0, (0, 230, 460), (0, 210, 420, 620), wide=(("u", 2),), **H); A("es_l", "street of the estate", [(10957, 11621), (11030, 11495)], C, **T)
    A("ne_a", "street of the north-east", [(10820, 9800), (11300, 9800), (11800, 9770), (12250, 9750)], C, **T); A("ne_b", "street of the north-east", [(10720, 10600), (11300, 10560), (11800, 10500), (12200, 10480)], C, **T); A("ne_c", "street of the north-east", [(11400, 11700), (11350, 11200), (11300, 10560), (11300, 9800), (11290, 9150), (11330, 8650)], C, **T); A("ne_d", "street of the north-east", [(11830, 11200), (11800, 10500), (11800, 9770), (11750, 9130), (11720, 8620)], D, **T)
    A("ne_e", "street of the north-east", [(11350, 11200), (11830, 11200), (12280, 11250)], D, **T); A("ne_f", "street of the north-east", [(10800, 9150), (11290, 9150), (11750, 9130), (12200, 9130)], D, **T); A("ne_g", "street of the north-east", [(11000, 8480), (11330, 8620), (11720, 8600), (12000, 8590)], C, **T); A("ne_h", "street of the north-east", [(11200, 7950), (11600, 7950), (11900, 7930)], D, **T); A("ne_i", "street of the north-east", [(11600, 8610), (11600, 7950), (11570, 7400), (11150, 7280)], D, **T)
    A("uni_1", "university road", [(13035, 7600), (12700, 7600), (12480, 7780), (12600, 8150), (13000, 8180)], C, **V); A("far_1", "street of the east bank", [(12975, 8600), (13500, 8620), (14000, 8600)], C, **T); A("far_2", "street of the east bank", [(12870, 9750), (13400, 9760), (13900, 9740)], C, **T); A("far_3", "street of the east bank", [(13500, 8620), (13420, 9200), (13400, 9760)], D, **T)
    A("lw_1", "street of the Lau road", [(6340, 11000), (5900, 10900), (5450, 10950), (5000, 11050)], C, **T); A("lw_2", "street of the Lau road", [(6200, 11750), (5800, 11800), (5400, 11800)], D, **T); A("lw_3", "street of the Lau road", [(5800, 11800), (5830, 11350), (5850, 10900), (5900, 10450), (6200, 10220)], C, **T); A("lw_4", "street of the Lau road", [(6190, 11900), (6650, 11900), (6950, 11830)], D, **T); A("lw_5", "street of the Lau road", [(6300, 11200), (6700, 11180), (6980, 11220)], D, **T); A("lw_6", "street of the Lau road", [(6650, 11890), (6700, 11180), (6780, 10700)], D, **T)
    c.network(); shore = rings(banks()); c.water(shore); c.close_roads()
    import numpy as np
    def disc(e, n, r): x, z = P(e, n); t = np.arange(-r, r, 1.5); gx, gz = np.meshgrid(t, t); k = gx ** 2 + gz ** 2 < r * r; c._mark(x + gx[k], z + gz[k], 4)
    disc(*STADIUM, 125.0)
    for e0, n0, e1, n1 in OPEN: c.reserve((*P(e0, n0), *P(e1, n1)))
    lm = lambda prop, street, e, n, side, back, tag, **k: c.landmark(prop, *[L(prop, 1.0, tag)[q] for q in ("widthM", "depthM")], street, P(e, n), side, back, tag, **k)
    lm("kano_mosque_grand_a", "town_road", 8780, 5700, -1, 7.0, "central_mosque"); lm("yola_palace_gate_a", "town_road", 9360, 5010, 1, 10.0, "emir_palace"); lm("kano_market_neighbourhood_a", "town_road", 9560, 4300, -1, 5.0, "main_market"); lm("kano_market_neighbourhood_a", "town_road", 7390, 8050, 1, 5.0, "new_market")
    lm("kano_motor_park_a", RID, 5650, 7410, 1, 6.0, "motor_park"); lm("kano_motor_park_a", RID, 11190, 11595, -1, 7.0, "motor_park_n"); lm("abuja_ministry_a", "gov_main", 4160, 4280, 1, 12.0, "government_house"); lm("kano_government_offices_a", "gov_main", 4400, 4960, -1, 10.0, "secretariat"); lm("kano_hospital_general_a", "cv_1", 10400, 4600, -1, 9.0, "hospital")
    lm("kano_university_faculty_a", "uni_1", 12560, 8020, 1, 9.0, "university"); lm("kano_university_faculty_a", "east_road", 13020, 7850, -1, 9.0, "university_b"); lm("kano_hotel_a", RID, 9850, 10520, 1, 8.0, "hotel"); lm("rg_ngs_church_hall_a", RID, 7381, 8833, -1, 8.0, "church_hall")
    c.fabric(STYLES); c.infill(STYLES, "town"); c.shore = shore; return c, main


OPEN = [(9640, 5520, 10280, 6140), (10380, 5520, 10680, 6140), (9130, 10180, 9330, 10420), (5180, 4300, 5850, 4700), (9990, 9000, 10540, 9500)]                  # the town's great open field, the ground beside the stadium, the bare ground of the government quarter, the valley between the quarters
ZONES = [("south villages", (-7000, -9600, -1500, -6500), 86.0, 0.4, ["rg_ngn_hausa_compound_a", "rg_ngn_house_mudbrick_a", "lokoja_bungalow_rust_a"]), ("east villages", (6300, 1200, 8500, 4200), 86.0, 0.35, ["rg_ngn_hausa_compound_a", "rg_ngn_house_mudbrick_a"])]
HILLS = [  # name, middle, height, half widths, turn, bald, trees, seed, flat top. Heights are estimates
    ("north_range", (7600, 16100), 260.0, 2300.0, 1500.0, -20.0, 0.25, 2.0, 411, 0.2), ("north_west", (3000, 17000), 230.0, 1700.0, 1000.0, 15.0, 0.25, 0.0, 419, 0.2), ("lau_hill", (3300, 13300), 130.0, 1500.0, 700.0, 12.0, 0.3, 0.0, 421, 0.2), ("gate_hill", (11900, 14300), 120.0, 800.0, 1100.0, 10.0, 0.35, 1.5, 431, 0.2), ("east_hill", (18600, 11800), 330.0, 2100.0, 3400.0, 8.0, 0.35, 0.0, 433, 0.15),
    ("farm_hill", (15200, 11500), 90.0, 700.0, 520.0, 0.0, 0.3, 3.0, 439, 0.2), ("town_hill", (10760, 4095), 26.0, 120.0, 130.0, 0.0, 0.6, 0.0, 443, 0.25), ("south_range", (9000, -9500), 300.0, 5200.0, 2300.0, 6.0, 0.3, 0.0, 449, 0.2), ("adamawa_far", (26000, 1000), 700.0, 4200.0, 5600.0, 10.0, 0.4, 0.0, 457, 0.15)]


def route(c, main):
    mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]; way = lambda i, n, e, nn: dict(id=i, name=n, kind="district", s=round(at(e, nn), 1)); a, b = main.deck
    r = LG.finish(c, main, "Jalingo: the two rivers, the old town and the Numan road",
        "JALINGO. The road from Wukari, the bridge over the Lamurde, the new town with the stadium, the old town between the Lamurde and the Mayo Gwoi, the government quarter and the roads to Numan, Lau and the east, true to scale and position (rivers, bridges, main roads and hills from a free Sentinel-2 picture); the smaller streets are simplified. Landmarks are interpretations. Not a survey.", 7337,
        {"from": "Wukari road", "to": "Numan road", "status": "planned", "worldMapRouteId": "abuja-yola", "realRoadKm": round(mc.length / 1000, 1), "gameLengthKm": round(mc.length / 1000, 2), "networkKm": round(sum(s.curve.length for s in c.streets) / 1000, 1), "elevationSource": "design (near-flat ground; the bridge decks and the hills are estimated)", "notes": "docs/JALINGO_CITY.md. " + SOURCE},
        {"rings": c.shore}, "jalingo_skyline.json", lambda s: "yola_bridge" if a - 40 < s < b + 40 else "kano_arterial", lambda s: "urban",
        [dict(id="lamurde_bridge", name="Lamurde bridge", startS=a, endS=b, valleyDepth=0.0, deckThickness=1.2, pierSpacing=18.0, pierGaps=c.gaps, overRoad=True)],
        [dict(id="wp_wukari", name="Wukari road", kind="district", s=0.0), way("wp_government", "Government quarter", 4444, 5400), way("wp_bridge", "Lamurde bridge", 5352, 6870), way("wp_junction", "Old town junction", 6905, 8548), way("wp_stadium", "Jolly Nyame Stadium", 9000, 9857), way("wp_numan", "Numan road", 13190, 12905)], ZONES)
    r["terrain"].update(hillAmplitude=0.5); r["terrain"].pop("materialByZone", None); r["water"].update(level=WATER_Y, bed=WATER_Y - 2.0, bank=14.0, shore="river", seam=[-100000.0, 0.0, 0.0, 0.0, -20.0, 20.0])
    r["hills"] = [dict(id=i, x=P(*xz)[0], z=P(*xz)[1], height=h, radiusX=u, radiusZ=v, yawDeg=w, bald=d, flat=q, trees=t, seed=k) for i, xz, h, u, v, w, d, t, k, q in HILLS]
    keep = {p["id"]: p for p in json.loads((G.MASTER / "ng-yola-city.route.json").read_text())["propRules"]}; r["propRules"] = [dict(p) for p in keep.values()]; tree, shade = "rg_ngn_tree_street_broadleaf_a", "rg_ngn_tree_large_shade_a"
    r["traffic"] = dict(densityScale=0.8, speedLimitScale=1.0, vehicleMix=["saloon_car", "motorcycle", "minibus", "tricycle_taxi", "truck"], network=True); sx, sz = P(*STADIUM)
    r["props"] = [q for q in (AB.free(c, "stand_%s" % k, "kaduna_grandstand_a", (sx + dx, sz), yaw) for k, dx, yaw in (("w", -62.0, 90.0), ("e", 62.0, -90.0))) if q]
    r["sites"] = [AB.plate(c, "stadium_pitch", "Jolly Nyame Stadium", P(*STADIUM), 0.0, 72.0, 108.0, "gravel"), AB.plate(c, "town_field", "Open field", P(10150, 5820), 0.0, 120.0, 90.0, "gravel")]
    poly = lambda p: [v for q in U(p) for v in q]
    r["woods"] = [dict(id="gardens_%d" % k, xz=poly(p), trees=t, size=4.5, seed=51 + k) for k, (p, t) in enumerate((([(7100, 4900), (7500, 4750), (8000, 4350), (8300, 3950), (8330, 3620), (7900, 3560), (7400, 3720), (7120, 4050)], 9.0), ([(6050, 6500), (6450, 6480), (6550, 6050), (6000, 6120)], 7.0), ([(6400, 7150), (6950, 7300), (7000, 6900), (6500, 6880)], 9.0), ([(8700, 2650), (9300, 2650), (9700, 2250), (10100, 1700), (9900, 1300), (9300, 1900)], 9.0), ([(10350, 7150), (10650, 7000), (10900, 6700), (10650, 6880)], 9.0), ([(10400, 1450), (11300, 1450), (11350, 900), (10500, 850)], 9.0)))]
    r["greenery"] = dict(kinds=[dict(prop=shade, weight=1.2, room=5.0), dict(prop=tree, weight=0.8, room=3.5), dict(prop="rg_ngn_tree_street_broadleaf_b", weight=1.0, room=3.0)], perHectare=17.0, patch=130.0, bare=0.30, margin=3.5, keepOff=[*(round(v, 1) for v in (sx, sz)), 125.0, *P(10150, 5820), 260.0, *P(5500, 4500), 260.0])
    return r


if __name__ == "__main__":
    sys.exit(LG.save(*build(), route))
