#!/usr/bin/env python3
"""IBADAN (Oyo): the great brown city of rust roofs: the Lagos road, Challenge, Molete, the channel road to Dugbe, Mokola, Sango, the university and the Oyo road, with the old town round Mapo hill (docs/IBADAN_CITY.md).
True positions and true scale: the main roads, the expressway, the stadiums, the wooded grounds and the campus are read from a free Sentinel-2 picture (20 December 2024); the smaller streets are SIMPLIFIED (woven quarters, `weave`) and carry no names. The ground is near-flat (the real city rolls over its hills).
Run from the repository root:  python3 tools/cities/ibadan.py [--check] [--plan file.png]"""
import json, math, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import citygen as G                                                    # noqa: E402
import lagos as LG                                                     # noqa: E402
import abuja as AB                                                     # noqa: E402
import kaduna as KD                                                    # noqa: E402
import yola as YL                                                      # noqa: E402
import jos as JO                                                       # noqa: E402
from lagos import L, S                                                 # noqa: E402
from citygen import E, City, Y                                         # noqa: E402

RID = "ng-ibadan-city"; E0, N0 = 5000.0, 11000.0                        # the frame: points are written as metres from E 593000, N 806000 (UTM zone 31 N); the game's middle is E 598000, N 817000
SOURCE = "Main roads, expressway, stadiums, wooded grounds and campus read from Copernicus Sentinel-2 imagery of 20 December 2024 (free and open data; contains modified Copernicus Sentinel data 2024)."
P = lambda e, n: (round(e - E0, 1), round(n - N0, 1)); U = lambda pts: [P(*p) for p in pts]
STADIUM = (3480.0, 8300.0); STADIUM_N = (4790.0, 11560.0)

FAITH = [L("rg_ngn_mosque_small_a", 1.0, "mosque_small"), L("rg_ngn_mosque_small_b", 1.0, "mosque_small"), L("rg_ngn_mosque_medium_a", 0.7, "mosque_medium"), L("rg_ngs_chapel_a", 1.0, "chapel"), L("rg_ngs_church_parish_a", 0.8, "church_parish"), L("rg_ngs_church_hall_a", 0.5, "church_hall")]
OLD = [L("lokoja_storey_rust_a", 1.7, "storey_rust"), L("lokoja_bungalow_rust_a", 1.5, "bungalow_rust"), L("lagos_brazilian_house_a", 0.7, "brazilian_house"), L("rg_ngn_house_mudbrick_a", 0.35, "mudbrick"), L("rg_ngn_house_block_corrugated_a", 0.5, "house_block"), L("rg_ngn_shop_row_roadside_a", 0.35, "shop_row")]
TOWN = [L("lokoja_bungalow_rust_a", 2.4, "bungalow_rust"), L("lokoja_storey_rust_a", 1.6, "storey_rust"), L("rg_ngn_bungalow_a", 0.7, "bungalow"), L("rg_ngn_house_block_corrugated_a", 0.8, "house_block"), L("kano_duplex_a", 0.5, "duplex"), L("lagos_tenement_c", 0.35, "tenement_c"), L("aro_villa_2storey_hip_a", 0.3, "villa"), L("rg_ngn_shop_row_roadside_a", 0.35, "shop_row")]
SHOP = [L("rg_ngn_shop_row_roadside_a", 1.1, "shop_row"), L("rg_ngn_phone_shops_a", 0.9, "phone_shops"), L("rg_ngn_pharmacy_a", 0.4, "pharmacy"), L("lokoja_storey_rust_a", 1.0, "storey_rust"), L("lagos_market_house_a", 0.9, "market_house"), L("lagos_tenement_c", 0.4, "tenement_c"), L("kano_midrise_apartments_a", 0.35, "apartments"), L("lagos_office_mid_a", 0.2, "office_a"), L("kano_bank_a", 0.35, "bank"), L("kano_shopping_parade_a", 0.35, "parade")]
STYLES = dict(YL.STYLES, town=S(TOWN, (3.0, 5.5), (1.2, 4.0), 120.0, 0.96, FAITH, 3, rows=3), old=S(OLD, (2.0, 3.5), (0.5, 2.5), 105.0, 0.98, FAITH, 3, rows=3), shops=S(SHOP, (3.5, 6.0), (0.8, 3.5), 130.0, 0.97, FAITH, 4, rows=2), strip=S(SHOP, (4.0, 7.0), (1.0, 4.0), 140.0, 0.93, FAITH, 6),
              centre=S(JO.OFFICE, (3.0, 5.5), (0.8, 3.0), 150.0, 0.97, FAITH[3:], 6, rows=2), gra=S(KD.GRA, (6.0, 10.0), (5.0, 10.0), 130.0, 0.9, FAITH[3:], 6, rows=2))


def edge(*q):
    """A quarter's side: easting as a function of northing, straight between the points (northing, easting)."""
    q = sorted(q)
    def f(n):
        if n <= q[0][0]: return q[0][1]
        for (a, u), (b, v) in zip(q, q[1:]):
            if n <= b: return u + (v - u) * (n - a) / (b - a)
        return q[-1][1]
    return f


def build():
    c = City(RID, YL.profiles(), (-5000.0, -11200.0, 7200.0, 11200.0))
    M = U([(2700, 0), (2770, 1000), (2870, 1500), (3000, 2000), (3200, 2500), (3280, 3000), (3400, 3350), (3560, 3700), (3610, 4100), (3600, 4500), (3630, 4850), (3750, 5100), (3810, 5400), (3850, 6000), (3950, 6250), (4250, 6700), (4900, 7200), (5180, 7480), (5270, 7620), (5250, 7790), (5140, 7930), (4930, 8160), (4650, 8540), (4380, 8900), (4300, 9250), (4300, 9700), (4450, 10200),
           (4600, 10480), (4600, 10690), (4470, 10860), (4330, 10980), (4290, 11100), (4360, 11270), (4600, 11600), (5000, 11980), (5150, 12100), (5205, 12260), (5180, 12500), (5150, 12900), (5400, 13250), (5700, 13550), (5850, 13950), (5950, 14250), (6200, 14700), (6500, 15150), (6860, 15370), (7010, 15560), (7070, 15900), (7070, 17000), (7080, 18000), (7130, 18400), (7300, 18650), (7600, 19000), (7680, 19700), (7880, 20100), (7930, 20500), (8000, 21000), (8130, 22000)])
    main = c.street(RID, "Lagos road, Challenge, Dugbe, Mokola, Sango and the Oyo road", M, "kano_arterial", [Y] * len(M), main=True); mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]
    A = lambda i, n, p, prof, **k: c.street(i, n, U(p), prof, **k); R, C, D = "kano_arterial", "kano_collector", "kano_local"; both = lambda s: dict(left=s, right=s)
    T, H, B, V, O, X = both("town"), both("gra"), both(["shops"]), both("civic"), both("old"), both("strip")
    q = [at(*p) for p in ((3280, 3000), (3630, 4850), (3950, 6250), (5270, 7620), (4380, 8900), (4600, 10480), (4360, 11270), (5000, 11980), (5205, 12260), (5700, 13550), (6500, 15150), (7070, 15900), (7070, 17000), (7130, 18400), (7880, 20100))]
    seg = lambda names: [(s, a + (50 if a else 0), b - 50) for s, a, b in zip(names, [0.0] + q, q + [1e6])]
    main.left = seg(["strip", "strip", "shops", "shops", "shops", "shops", "shops", "centre", "town", "shops", "town", "civic", "civic", "civic", "strip", "town"]); main.right = seg(["strip", "strip", "shops", "shops", "shops", "shops", "centre", "centre", "shops", "shops", "shops", "shops", "shops", "shops", "shops", "town"])

    # ---- the ring road, the roads out and the expressway
    A("express", "expressway", [(3605, 4430), (3800, 4640), (4100, 4720), (4600, 4710), (5200, 4950), (5850, 5200), (6500, 5330), (7070, 5530), (7550, 5780), (8170, 5950), (8450, 6350), (8850, 7400), (9380, 8500), (9600, 9200), (9720, 9800), (10150, 10300), (10300, 11000), (10600, 11700), (11020, 12350), (11100, 13100), (10970, 14060), (10380, 14700), (10100, 15470), (9900, 16000), (9400, 16360), (9000, 16480), (8680, 16800), (8600, 17360), (8600, 18160), (8200, 19040), (7900, 19420), (7665, 19560)], R, left=["strip", "town"], right=["strip", "town"])
    A("ring_w", "ring road", [(3960, 6265), (3750, 6550), (3450, 7150), (3200, 7550), (2950, 7750), (2600, 7900), (2200, 8200), (2020, 8500), (1900, 8900), (1740, 9350), (1780, 9620), (1980, 9790), (2500, 9950), (3000, 10150), (3400, 10360), (3560, 10620), (3750, 10840), (3980, 10960), (4295, 11060)], R, left=["shops", "strip"], right=["shops", "strip"])
    A("mapo_road", "Mapo road", [(5262, 7720), (5480, 7900), (5650, 8150), (5810, 8500), (5850, 9000), (5900, 9400), (6200, 9850), (6300, 10200), (6260, 10560), (6380, 10720), (6620, 10780), (6750, 10950), (6780, 11200), (7100, 11600), (7350, 11880)], R, left=["old", "shops"], right=["old", "shops"])
    A("bodija_road", "Bodija road", [(7350, 11880), (7400, 12300), (7500, 12700), (7560, 13200), (7420, 13700), (7400, 14200), (7350, 14800), (7560, 15250), (7700, 15600), (7650, 15950), (7430, 16280), (7072, 16500)], R, left=["shops", "gra"], right=["shops", "town"])
    A("secretariat", "Secretariat road", [(5205, 12230), (5500, 12120), (5830, 12160), (6170, 12160), (6600, 12080), (7000, 11970), (7360, 11920)], R, left=["shops", "civic"], right=["shops", "town"])
    A("iwo_road", "Iwo road", [(7352, 11890), (7900, 11880), (8350, 11730), (8720, 12050), (9000, 12380), (9500, 12480), (10300, 12470), (11040, 12420)], R, **B); A("gate_road", "Gate road", [(8352, 11722), (8325, 11590), (8180, 11460), (7760, 11200), (7000, 10640), (6650, 10420), (6295, 10210)], R, left=["old", "shops"], right=["old", "shops"])
    A("ife_road", "Ife road", [(11030, 12380), (11350, 12150), (11600, 11900), (11900, 11700)], R, **X); A("apata", "Abeokuta road", [(2170, 8230), (1790, 8160), (1450, 7950), (1000, 7740), (500, 7500), (200, 7370)], R, **X)
    A("eleyele", "Eleyele road", [(3760, 10850), (3560, 11180), (3280, 11470), (3170, 11800), (3280, 12160), (3070, 12500), (2840, 13040), (2440, 13440), (2040, 13920), (1700, 14200), (1300, 14500), (900, 14750)], R, left=["gra", "town"], right=["gra", "town"])
    A("academy", "Academy road", [(8190, 5970), (7980, 6300), (7690, 6780), (7400, 7300), (7000, 7900), (6600, 8470), (6200, 8620), (5815, 8680)], C, **B)

    def weave(pre, name, w, e, rows, cols, style, lo=None, hi=None, prof=D, wide=(), amp=16.0):
        """The streets of a grown quarter between two sides: rows from the west side to the east side and `cols` (shares of the way) between them, all bent by one soft wave of the ground, so crossings stay true and nothing looks ruled. `wide` names the broader ones; `lo` and `hi` run the columns on to a road."""
        st = lambda k, i: dict(prof=C if (k, i) in wide else prof, **(B if (k, i) in wide else both(style)))
        def pt(f, n):
            x = w(n) + (e(n) - w(n)) * f; m = n + amp * math.sin(x / 187.0 + n / 900.0)
            return (w(m) if f == 0 else e(m) if f == 1 else x + amp * math.sin(n / 163.0 + x / 800.0), m)
        for i, n in enumerate(rows):
            k = max(3, round((e(n) - w(n)) / 160.0)); fs = sorted({*(round(j / k, 4) for j in range(k + 1)), *cols}); fs = [f for f in fs if f in cols or f in (0, 1) or all(abs(f - g) * (e(n) - w(n)) > 70.0 for g in (*cols, 0, 1))]
            q = [pt(f, n) for f in fs]                                          # where a lane closes the side, the row runs a few steps past it, so the corner is a true crossing
            if 0 in cols: q[0] = (q[0][0] - 7.0, q[0][1])
            if 1 in cols: q[-1] = (q[-1][0] + 7.0, q[-1][1])
            s = st("r", i); A("%s_r%d" % (pre, i), name, q, s.pop("prof"), **s)
        for i, f in enumerate(cols):
            ns = sorted({*rows, *((a + b) / 2 for a, b in zip(rows, rows[1:]) if b - a > 240)}); p = [pt(f, n) for n in ns]
            for v, k in ((lo, 0), (hi, 9999)):
                if v is not None: p.insert(k, (p[0 if k == 0 else -1][0] + 3.0, v))
                elif f in (0, 1): j = 0 if k == 0 else -1; p[j] = (p[j][0], p[j][1] + (7.0 if j else -7.0))
            if len(p) > 1: s = st("c", i); A("%s_c%d" % (pre, i), name, p, s.pop("prof"), **s)
    k_main = edge((4850, 3630), (5100, 3750), (5400, 3810), (6000, 3850), (6250, 3950), (6700, 4250), (7200, 4900)); k_chan = edge((8160, 4930), (8540, 4650), (8900, 4380), (9250, 4300), (9700, 4300), (10200, 4450), (10480, 4600), (10690, 4600)); k_mapo = edge((7900, 5480), (8150, 5650), (8500, 5810), (9000, 5850), (9400, 5900), (9850, 6200), (10200, 6300), (10560, 6260))
    k_north = edge((11270, 4360), (11600, 4600), (11980, 5000), (12100, 5150), (12260, 5205), (12500, 5180), (12900, 5150), (13250, 5400), (13550, 5700), (13950, 5850), (14250, 5950), (14700, 6200), (15150, 6500)); k_ring = edge((6550, 3750), (7150, 3450), (7550, 3200), (7750, 2950)); k_ele = edge((11180, 3560), (11470, 3280), (11800, 3170), (12160, 3280), (12500, 3070), (13040, 2840))
    k_exp = edge((5950, 8170), (6350, 8450), (7400, 8850), (8500, 9380), (9200, 9600), (9800, 9720), (10300, 10150), (11000, 10300), (11700, 10600)); k_aca = edge((5970, 8190), (6300, 7980), (6780, 7690), (7300, 7400), (7900, 7000), (8470, 6600)); k_bod = edge((12300, 7400), (12700, 7500), (13200, 7560), (13700, 7420), (14200, 7400), (14800, 7350), (15250, 7560), (15600, 7700))
    k_up = edge((16500, 7072), (18000, 7080), (18400, 7130), (18650, 7300), (19000, 7600)); k_expn = edge((16800, 8680), (17360, 8600), (18160, 8600), (19040, 8200)); k_oyo = edge((19700, 7680), (20100, 7880), (20500, 7930), (21000, 8000), (22000, 8130)); flat = lambda x: edge((0, x))
    # ---- the south: the factories on the Lagos road, Odo Ona, Challenge
    weave("oluyole", "street of the factories", flat(2350), edge((500, 2735), (1000, 2770), (1500, 2870), (2000, 3000), (2500, 3200), (3000, 3280), (3350, 3400), (3700, 3560)), (900, 1500, 2100, 2700, 3300, 3800), (0,), "strip", prof=C)
    A("factory", "road of the factories", [(3275, 2950), (3600, 3050), (4000, 3400), (4400, 3700), (4620, 4100), (4610, 4705)], C, **X); A("odo_ona", "road over the Ona", [(3600, 4470), (3300, 4420), (2700, 4480), (2232, 4470)], C, **B)
    weave("odo", "street of Odo Ona", flat(2250), k_main, (4900, 5250, 5600, 5950), (0, 0.36, 0.68), "town", lo=4475, wide=(("r", 2),)); A("odo_n", "street of Odo Ona", [(2265, 5950), (2300, 6500), (2450, 7000), (2500, 7500), (2480, 7960)], C, **T); A("odo_x", "street of Odo Ona", [(2440, 6950), (2900, 7000), (3510, 7030)], D, **T); A("odo_y", "street of Odo Ona", [(2290, 6420), (2900, 6450), (3300, 6500), (3770, 6520)], D, **T)
    weave("chal", "street of Challenge", k_main, flat(5330), (5300, 5650, 6000, 6350, 6700, 7030), (0.33, 0.66, 1), "town", lo=4960, wide=(("r", 2), ("c", 1)))
    weave("ado", "street of Oke Ado", k_ring, edge((6700, 4250), (7200, 4900), (7480, 5180), (7620, 5270)), (6900, 7200, 7520), (0.33, 0.66), "town", hi=7890, wide=(("r", 1),))
    weave("ado_n", "street of Oke Ado", flat(3760), k_chan, (7900, 8200, 8480), (0, 0.5), "town", hi=8780, wide=(("r", 1),))
    weave("iya", "street of the old villa quarter", edge((8900, 1900), (9350, 1740), (9620, 1780)), k_chan, (8780, 9080, 9380, 9650), (0.2, 0.4, 0.6, 0.8), "gra", hi=9900, wide=(("r", 1),)); A("iya_w", "street by the stadium", [(2560, 7920), (2650, 8300), (2700, 8780)], C, **B)
    weave("iya_n", "street behind Dugbe", flat(3480), k_chan, (9930, 10220), (0, 0.5), "shops", lo=9650)
    # ---- the old town: west and east of the Mapo road, and out to the expressway
    weave("ose", "street of the south-east", edge((7740, 5330), (8150, 5650), (8500, 5810)), k_aca, (6260, 6600, 6930, 7280, 7640, 8000, 8320), (0.22, 0.42, 0.62, 0.82), "town", lo=5990, wide=(("r", 2), ("c", 1)))
    weave("old_w", "street of the old town", k_chan, k_mapo, (8480, 8760, 9040, 9320, 9600, 9880, 10160, 10430), (0.25, 0.5, 0.75), "old", hi=10700, wide=(("r", 2), ("r", 5), ("c", 1)), amp=24.0)
    weave("old_n", "street of the old town", edge((10690, 4600), (10860, 4470), (11100, 4290), (11270, 4360), (11600, 4600), (11980, 5000)), flat(5760), (10700, 10960, 11220, 11480, 11740), (0.4, 0.7, 1), "old", hi=12130, wide=(("r", 0), ("c", 1)), amp=20.0); A("old_l", "street of the old town", [(5760, 10700), (6000, 10690), (6275, 10600)], C, **B)
    weave("agodi", "street of the hill side", flat(6120), edge((10950, 6750), (11200, 6780), (11600, 7100), (11880, 7350)), (11050, 11350, 11650), (0, 0.55), "old", hi=12150, wide=(("r", 1),))
    weave("old_e", "street of the old town", k_mapo, flat(7750), (8880, 9150, 9420, 9690, 9960), (0.2, 0.4, 0.6, 0.8, 1), "old", lo=8560, hi=10240, wide=(("r", 1), ("r", 4), ("c", 2)), amp=24.0)
    weave("gate_n", "street of the old town", edge((10210, 6295), (10420, 6650), (10640, 7000), (11200, 7760)), k_exp, (10240, 10540, 10840, 11140), (0.3, 0.5, 0.7, 0.86), "old", wide=(("r", 1), ("c", 1)))
    weave("east", "street of the east side", flat(7750), k_exp, (8660, 8990, 9270, 9540, 9810, 10070), (0.33, 0.66), "town", hi=10240, wide=(("r", 2), ("c", 1)))
    weave("se", "street of the south-east", k_aca, k_exp, (6650, 6980, 7310, 7640, 7970, 8280), (0.25, 0.5, 0.75), "town", hi=8560, wide=(("r", 2), ("c", 1))); A("se_t", "street of the south-east", [(6560, 8485), (6900, 8560), (7300, 8570), (7750, 8560)], C, **O)
    A("gn_a", "street of the old town", [(6790, 11220), (7200, 11190), (7450, 11170), (7715, 11170)], C, **O); A("gn_b", "street of the old town", [(7230, 11750), (7560, 11640), (7850, 11560), (8175, 11455)], C, **O); A("gn_c", "street of the old town", [(7330, 11180), (7520, 11480), (7580, 11640), (7700, 11885)], D, **O)
    A("ne_a", "street of the east side", [(9000, 11130), (9050, 11700), (9000, 12380)], C, **B); A("ne_b", "street of the east side", [(9000, 11700), (9600, 11720), (10200, 11740), (10610, 11720)], C, **T); A("ne_c", "street of the east side", [(9900, 11140), (9880, 11730), (9900, 12475)], D, **T)
    # ---- the north: Mokola, the secretariat, Bodija
    weave("jeri", "street of the north-west villas", k_ele, flat(3960), (11500, 11850, 12200, 12550, 12900, 13200), (0.5, 1), "gra", wide=(("r", 2),)); A("jeri_l", "street by the railway", [(3960, 11670), (4130, 11570), (4260, 11430), (4375, 11300)], C, **B); A("jeri_n", "street by the barracks", [(3960, 13200), (3990, 13480), (4195, 13690)], C, **T)
    weave("mok", "street of Mokola", flat(4620), k_north, (12000, 12280, 12560, 12840, 13120), (0, 0.55), "shops", hi=13560, wide=(("r", 1),)); weave("sabo", "street of Mokola", k_north, flat(5760), (12450, 12730, 13010), (0.55, 1), "town", lo=12150)
    weave("inal", "street of the north-west", flat(4200), k_north, (13560, 13850, 14150, 14450, 14750, 15030), (0, 0.25, 0.5, 0.75), "town", wide=(("r", 2), ("c", 2)))
    weave("secr", "street of the ministries", flat(6250), k_bod, (12520, 12900), (0, 0.55), "civic", lo=12150, prof=C); weave("bod", "street of the Bodija estate", edge((13350, 6350), (13650, 6200), (13950, 5850), (14250, 5950), (14700, 6200), (15150, 6500)), k_bod, (13350, 13650, 13980, 14280, 14580, 14880), (0.35, 0.68), "gra", hi=15200, wide=(("r", 2), ("c", 1)))
    A("bod_t", "street of the Bodija estate", [(6500, 15150), (6900, 15190), (7300, 15200), (7550, 15240)], C, **B); A("bod_s", "street of the Bodija estate", [(6830, 12900), (6840, 13130), (6830, 13350)], C, **V)
    weave("mkt", "street behind the Bodija market", k_bod, flat(9400), (12800, 13130, 13460, 13800, 14140, 14480, 14820, 15160, 15500), (0.25, 0.5, 0.75, 1), "town", lo=12430, hi=15930, wide=(("r", 2), ("r", 5), ("r", 8), ("c", 1)))
    A("mkt_n", "street behind the Bodija market", [(7670, 15900), (8100, 15890), (8700, 15920), (9400, 15900), (9880, 15960)], C, **B); A("mkt_a", "street of the north-east", [(9400, 13205), (10000, 13190), (10500, 13140), (11090, 13130)], C, **T); A("mkt_b", "street of the north-east", [(9400, 14215), (9900, 14190), (10400, 14140), (10900, 14130)], C, **T)
    A("mkt_e", "street of the north-east", [(9400, 15235), (9750, 15220), (10190, 15200)], C, **T); A("mkt_c", "street of the north-east", [(9950, 12475), (10000, 13150), (9980, 13650), (9900, 14150), (9880, 14650), (9750, 15220)], D, **T); A("mkt_d", "street of the north-east", [(10500, 12460), (10500, 13120), (10460, 13600), (10400, 14120)], D, **T)
    # ---- the polytechnic, the university, Agbowo and Ojoo
    A("poly", "polytechnic road", [(6470, 15110), (6250, 15450), (5800, 15650), (5300, 15700), (4800, 15600), (4350, 15400), (4200, 15030)], C, **V); A("ui_1", "university road", [(7070, 16840), (6700, 16950), (6300, 17080), (6000, 17280), (5650, 17320), (5330, 17050), (5250, 16550), (5500, 16150), (5900, 16000), (6010, 15850), (5985, 15570)], C, **V)
    A("ui_2", "university road", [(6000, 17280), (6050, 17650), (6350, 17900), (6750, 17960), (7080, 17940)], C, **V); A("ui_3", "university road", [(6300, 17080), (6330, 16650), (6200, 16250), (5900, 16000)], C, **V); A("ui_4", "university road", [(5640, 17320), (5560, 17700), (5700, 18000), (6050, 18080), (6350, 17900)], D, **V)
    weave("agb", "street of Agbowo", k_up, k_expn, (16850, 17150, 17450, 17750, 18050, 18350, 18650, 18920), (0.35, 0.68), "town", wide=(("r", 1), ("r", 4), ("c", 1)))
    A("agb_s", "street of Agbowo", [(7620, 16000), (7800, 16350), (7680, 16850)], C, **B); A("agb_t", "street of Agbowo", [(7760, 16290), (8200, 16300), (8700, 16250), (9250, 16080), (9560, 15925)], C, **T)
    weave("ojoo_w", "street of Ojoo", flat(7020), k_oyo, (20150, 20480, 20810, 21140, 21470), (0, 0.5), "town", wide=(("r", 1),)); weave("ojoo_e", "street of Ojoo", k_oyo, flat(9050), (19900, 20200, 20500, 20800, 21100, 21400), (0.5, 1), "town", wide=(("r", 2),))
    c.network(); c.close_roads()
    import numpy as np
    def disc(e, n, r): x, z = P(e, n); t = np.arange(-r, r, 1.5); gx, gz = np.meshgrid(t, t); k = gx ** 2 + gz ** 2 < r * r; c._mark(x + gx[k], z + gz[k], 4)
    disc(*STADIUM, 152.0)
    for e0, n0, e1, n1 in OPEN: c.reserve((*P(e0, n0), *P(e1, n1)))
    lm = lambda prop, street, e, n, side, back, tag, **k: c.landmark(prop, *[L(prop, 1.0, tag)[q] for q in ("widthM", "depthM")], street, P(e, n), side, back, tag, **k)
    for a in LANDMARKS: lm(*a)
    c.fabric(STYLES); c.infill(STYLES, "town"); return c, main


# prop, street, near (easting, northing), side (1 right, -1 left), metres behind the walkway, tag. Which building stands where is my reading of the picture and of the city's known quarters
LANDMARKS = [("lmk_ibadan_cream_tower_a", RID, 4640, 10580, 1, 8.0, "cream_tower"), ("lmk_ibadan_hill_hall_a", "mapo_road", 5860, 9150, 1, 9.0, "hill_hall"), ("lagos_tower_flats_a", RID, 4480, 11440, 1, 8.0, "dugbe_flats"), ("lagos_tower_old_a", RID, 4440, 10150, -1, 8.0, "dugbe_offices"), ("lmk_lagos_central_mosque_a", "mapo_road", 6300, 10250, -1, 8.0, "central_mosque"), ("rg_ngs_church_parish_a", "mapo_road", 5490, 7930, 1, 8.0, "molete_church"), ("lmk_lagos_cathedral_marina_a", "secretariat", 6900, 12000, -1, 9.0, "cathedral"),
             ("kano_market_neighbourhood_a", "mapo_road", 5860, 9200, -1, 5.0, "oja_oba_a"), ("kano_market_neighbourhood_a", "mapo_road", 5960, 9480, 1, 5.0, "oja_oba_b"), ("kano_market_neighbourhood_a", RID, 4420, 11300, -1, 5.0, "dugbe_market"), ("kano_market_neighbourhood_a", "bodija_road", 7690, 15640, 1, 5.0, "bodija_market_a"), ("kano_market_neighbourhood_a", "mkt_n", 8000, 15890, 1, 5.0, "bodija_market_b"), ("kano_market_neighbourhood_a", "mkt_n", 8330, 15900, 1, 5.0, "bodija_market_c"),
             ("kano_motor_park_a", RID, 3835, 5850, -1, 7.0, "challenge_park"), ("kano_motor_park_a", "iwo_road", 10700, 12450, 1, 7.0, "iwo_road_park"), ("kano_motor_park_a", RID, 7900, 20300, -1, 7.0, "ojoo_park"), ("lagos_rail_station_a", "ring_w", 3650, 10740, 1, 9.0, "old_station"), ("kano_hospital_general_a", "bodija_road", 7550, 13100, -1, 10.0, "teaching_hospital"), ("kano_hotel_a", "eleyele", 3180, 11800, 1, 9.0, "hotel"),
             ("abuja_ministry_a", "secretariat", 6400, 12120, -1, 12.0, "secretariat_a"), ("abuja_ministry_b", "secr_r0", 6600, 12520, -1, 9.0, "secretariat_b"), *(("kano_university_faculty_a", s, e, n, d, 9.0, "university_%d" % i) for i, (s, e, n, d) in enumerate((("ui_1", 6500, 17010, -1), ("ui_1", 5850, 17310, 1), ("ui_1", 5270, 16700, 1), ("ui_3", 6310, 16700, 1), ("ui_2", 6500, 17930, 1), ("poly", 5550, 15690, 1), ("poly", 4900, 15630, -1)))), ("lagos_tower_crate_a", "ui_3", 6250, 16400, -1, 9.0, "university_library")]
OPEN = [(3040, 7960, 3340, 8640), (3340, 8000, 3700, 8110), (4100, 12050, 4500, 13350), (5840, 10820, 6060, 12060), (5840, 12240, 6180, 13050)]             # the stadium's grounds, the railway yard and the barracks, the green valley under the hill
ZONES = [("east", (4500, -7500, 7200, -5300), 84.0, 0.45, ["lokoja_bungalow_rust_a", "lokoja_storey_rust_a", "rg_ngn_bungalow_a"]), ("south-east", (400, -9500, 3000, -6200), 84.0, 0.4, ["lokoja_bungalow_rust_a", "rg_ngn_bungalow_a"]), ("south-west", (-5000, -10800, -2900, -4000), 84.0, 0.42, ["lokoja_bungalow_rust_a", "rg_ngn_bungalow_a"]), ("west", (-7200, -3000, -3700, 2500), 84.0, 0.42, ["lokoja_bungalow_rust_a", "lokoja_storey_rust_a", "rg_ngn_bungalow_a"]), ("north-west", (-6500, 6200, -2500, 10500), 84.0, 0.42, ["lokoja_bungalow_rust_a", "rg_ngn_bungalow_a"]), ("far east", (6200, 2600, 9000, 9500), 84.0, 0.42, ["lokoja_bungalow_rust_a", "rg_ngn_bungalow_a"])]
HILLS = [("hills_e", (15500, 9000), 90.0, 2600.0, 3600.0, 12.0, 0.05, 6.0, 411, 0.3), ("hills_ne", (13500, 19500), 110.0, 2300.0, 2600.0, -18.0, 0.08, 6.0, 419, 0.3), ("hills_nw", (-1500, 19500), 100.0, 2400.0, 2000.0, 22.0, 0.08, 6.0, 421, 0.3), ("hills_w", (-3200, 9500), 85.0, 1900.0, 3400.0, -6.0, 0.05, 6.0, 431, 0.3), ("hills_s", (8800, 800), 75.0, 2200.0, 1500.0, 15.0, 0.05, 6.0, 433, 0.3)]


def route(c, main):
    mc = main.curve; r = E.fix_meta(E.base_route(RID, "Ibadan: Challenge, Dugbe, Mokola, the university and the old town round Mapo hill",
        "IBADAN. The Lagos road, Challenge, Molete, the channel road to Dugbe, Mokola, Sango, the university and the Oyo road, the ring road, the Mapo road through the old town, Bodija, the secretariat, Iwo road and the expressway, true to scale and position (read from a free Sentinel-2 picture); smaller streets are simplified, the ground is near-flat. Landmarks are interpretations. Not a survey.",
        7377, dict(E.TERRAIN, hillAmplitude=0.5, materialByZone="garden")))
    r["meta"].update({"from": "Lagos road", "to": "Oyo road", "status": "planned", "worldMapRouteId": "lagos-abuja", "realRoadKm": round(mc.length / 1000, 1), "gameLengthKm": round(mc.length / 1000, 2), "networkKm": round(sum(s.curve.length for s in c.streets) / 1000, 1),
                      "elevationSource": "design (near-flat ground; the hills are estimated)", "notes": "docs/IBADAN_CITY.md. " + SOURCE})
    r["profiles"] = list(c.prof.values()); r["controlPoints"] = [dict(id="m_%d" % i, x=x, z=z, elevation=Y, zone="urban", surface="good", profile="kano_arterial") for i, (x, z) in enumerate(main.pts)]
    r["roads"] = c.roads(); r["rings"] = c.ring_specs(); r["frontage"] = c.rules
    keep = {p["id"]: p for p in json.loads((G.MASTER / "ng-yola-city.route.json").read_text())["propRules"]}; r["propRules"] = [dict(p, profiles=p["profiles"].replace(",yola_bridge", "")) for p in keep.values()]; tree, shade = "rg_ngn_tree_street_broadleaf_a", "rg_ngn_tree_large_shade_a"
    r["traffic"] = dict(densityScale=0.95, speedLimitScale=1.0, vehicleMix=["saloon_car", "minibus", "motorcycle", "tricycle_taxi", "truck"], network=True)
    way = lambda i, n, e, nn: dict(id=i, name=n, kind="district", s=round(mc.nearest(P(e, nn))[0], 1))
    r["waypoints"] = [dict(id="wp_lagos_road", name="Lagos road", kind="district", s=0.0), way("wp_challenge", "Challenge", 3950, 6250), way("wp_molete", "Molete", 5270, 7620), way("wp_dugbe", "Dugbe", 4330, 10980), way("wp_mokola", "Mokola", 5205, 12260), way("wp_sango", "Sango", 6500, 15150), way("wp_ui", "University of Ibadan", 7070, 16840), way("wp_ojoo", "Ojoo", 7880, 20100)]
    sx, sz = P(*STADIUM); r["props"] = [AB.free(c, "stadium_%d" % k, "abuja_stadium_bay_a", (sx + 102.0 * math.sin(a), sz + 102.0 * math.cos(a)), math.degrees(a)) for k in range(9) for a in (2 * math.pi * k / 9,)]
    r["sites"] = [AB.plate(c, "stadium_pitch", "Oke Ado stadium", P(*STADIUM), 0.0, 68.0, 105.0, "gravel")]
    poly = lambda p: [v for q in U(p) for v in q]
    r["woods"] = [dict(id="agala_forest", xz=poly([(1250, 10650), (1700, 10450), (2150, 10700), (2300, 11300), (2250, 11800), (1700, 11850), (1300, 11600)]), trees=9.0, size=5.0, seed=51), dict(id="green_valley", xz=poly([(5850, 10830), (6050, 10830), (6050, 12050), (5850, 12050)]), trees=12.0, size=4.5, seed=52), dict(id="green_valley_n", xz=poly([(5850, 12250), (6170, 12250), (6150, 13040), (5850, 13040)]), trees=11.0, size=4.5, seed=53),
                  dict(id="campus_farm", xz=poly([(5000, 18800), (6850, 18900), (6850, 20300), (5000, 20200)]), trees=2.5, size=4.5, seed=54), dict(id="institute_forest", xz=poly([(4500, 21050), (6700, 21100), (6700, 21900), (4500, 21900)]), trees=5.0, size=5.0, seed=55), dict(id="campus_trees", xz=poly([(6420, 17150), (6950, 17000), (6950, 17820), (6500, 17800)]), trees=9.0, size=4.5, seed=56)]
    r["greenery"] = dict(kinds=[dict(prop=shade, weight=1.2, room=5.0), dict(prop=tree, weight=1.0, room=3.5), dict(prop="rg_ngn_tree_street_broadleaf_b", weight=1.0, room=3.0)], perHectare=12.0, patch=130.0, bare=0.3, margin=3.5, keepOff=[*(round(v, 1) for v in (sx, sz)), 150.0])
    r["hills"] = [dict(id=i, x=P(*xz)[0], z=P(*xz)[1], height=h, radiusX=u, radiusZ=v, yawDeg=w, bald=d, flat=q, trees=t, seed=k) for i, xz, h, u, v, w, d, t, k, q in HILLS]
    sky = Path(__file__).parent / "data" / "ibadan_skyline.json"; r["skyline"] = (json.loads(sky.read_text()) if sky.is_file() else []) + backdrop(c, r["hills"])
    return r


def backdrop(c, hills):
    zones, AB.ZONES = AB.ZONES, ZONES
    try: return AB.backdrop(c, hills)
    finally: AB.ZONES = zones


if __name__ == "__main__":
    sys.exit(LG.save(*build(), route))
