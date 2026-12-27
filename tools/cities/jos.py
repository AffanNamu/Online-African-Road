#!/usr/bin/env python3
"""JOS (Plateau): the city on the high plateau between granite hills: the Bukuru expressway, Terminus and the market streets, the old checkerboard quarter, Farin Gada with the stadium, the university and the Bauchi road (docs/JOS_CITY.md).
True positions and true scale: the main roads, the stadium, the university, the wooded grounds and the hills are read from a free Sentinel-2 picture (11 November 2025); the smaller streets are SIMPLIFIED and carry no names. The ground is near-flat (the real city lies 1,217 m up and rolls).
Buildings: the northern towns' (tools/cities/yola.py), with the churches of the south. Run from the repository root:  python3 tools/cities/jos.py [--check] [--plan file.png]"""
import json, math, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import citygen as G                                                    # noqa: E402
import lagos as LG                                                     # noqa: E402
import abuja as AB                                                     # noqa: E402
import kaduna as KD                                                    # noqa: E402
import yola as YL                                                      # noqa: E402
from lagos import L, S                                                 # noqa: E402
from citygen import E, City, Y                                            # noqa: E402

RID = "ng-jos-city"; E0, N0 = 7500.0, 17000.0                           # the frame: points are written as metres from E 480000, N 1080000 (UTM zone 32 N); the game's middle is E 487500, N 1097000
SOURCE = "Main roads, stadium, university, wooded grounds and hills read from Copernicus Sentinel-2 imagery of 11 November 2025 (free and open data; contains modified Copernicus Sentinel data 2025)."
P = lambda e, n: (round(e - E0, 1), round(n - N0, 1)); U = lambda pts: [P(*p) for p in pts]
STADIUM = (5340.0, 20065.0)

CHURCH = [L("rg_ngs_church_parish_a", 1.0, "church"), L("rg_ngs_chapel_a", 0.8, "chapel"), L("rg_ngs_church_hall_a", 0.6, "church_hall"), L("rg_ngn_mosque_small_a", 0.5, "mosque")]
OFFICE = [L("lagos_office_mid_a", 0.7, "office_a"), L("lagos_office_mid_b", 0.6, "office_b"), L("kaduna_office_dark_a", 0.25, "office_dark"), L("kano_bank_a", 0.8, "bank"), L("kano_shopping_parade_a", 0.9, "parade"), L("kano_midrise_apartments_a", 0.8, "apartments"), L("lagos_market_house_a", 0.8, "market_house"), L("rg_ngn_phone_shops_a", 0.6, "phone_shops")]
STYLES = dict(YL.STYLES, town=dict(YL.STYLES["town"]), centre=S(OFFICE, (3.0, 5.5), (0.8, 3.0), 150.0, 0.97, CHURCH, 6, rows=2), church=S(YL.TOWN, (3.5, 6.0), (1.5, 4.5), 120.0, 0.95, CHURCH, 3, rows=3))


def build():
    c = City(RID, YL.profiles(), (-6600.0, -9100.0, 4600.0, 10200.0))
    M = U([(5350, 8300), (5370, 8450), (5440, 8900), (5420, 9200), (5350, 9600), (5400, 9950), (5620, 10300), (5821, 10786), (5964, 11214), (6107, 11643), (6178, 12036), (6214, 12500), (6268, 12857), (6428, 13107), (6640, 13320), (6980, 13420), (7357, 13500), (7680, 13660), (7893, 13893), (8036, 14250), (8179, 14643), (8310, 14933),
           (8430, 15160), (8420, 15367), (8300, 15767), (8167, 16033), (8010, 16300), (7970, 16533), (8000, 16750), (8060, 17000), (8150, 17400), (8230, 17800), (8330, 18200), (8400, 18530), (8370, 18767), (8325, 18980), (8235, 19170), (8160, 19350), (8117, 19667), (8130, 19900), (8167, 20167), (8155, 20433), (8175, 20660), (8060, 20880),
           (7880, 21060), (7840, 21290), (7940, 21480), (8167, 21667), (8320, 21900), (8383, 22167), (8483, 22433), (8550, 22667), (8610, 22860), (8683, 23100), (8780, 23400), (8933, 23680), (9100, 23867), (9267, 24030), (9480, 24320), (9650, 24750), (9880, 25180), (9960, 25500), (10080, 25810), (10500, 26110), (11000, 26450), (11300, 26800)])
    main = c.street(RID, "Bukuru expressway, Terminus and the Bauchi road", M, "kano_arterial", [Y] * len(M), main=True); mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]
    A = lambda i, n, p, prof, **k: c.street(i, n, U(p), prof, **k); R, C, D = "kano_arterial", "kano_collector", "kano_local"; both = lambda s: dict(left=s, right=s)
    T, H, B, V, O, X, N = both("town"), both("gra"), both(["shops"]), both("civic"), both("old"), both("church"), both(["centre"])
    s0, s1, s2, s3, s4, s5, s6, s7, s8 = (at(*q) for q in ((5350, 9600), (6107, 11643), (6640, 13320), (8310, 14933), (8010, 16300), (8330, 18200), (8130, 19900), (8060, 20880), (8383, 22167)))
    main.left = [("strip", 0.0, s0), ("church", s0 + 60, s1), ("shops", s1 + 60, s2 - 60), ("gra", s2 + 60, s3), ("civic", s3 + 60, s4 - 80), ("centre", s4, at(8150, 17400)), ("shops", at(8150, 17400) + 60, s5), ("town", s5 + 60, s6 - 700), ("civic", s6 - 650, s6 + 120), ("shops", s6 + 200, s7), ("civic", s7 + 100, s8), ("town", s8 + 60, 1e6)]
    main.right = [("town", 0.0, s0), ("shops", s0 + 60, s1), ("strip", s1 + 60, s2 - 60), ("church", s2 + 60, s3), ("shops", s3 + 60, s4 - 80), ("centre", s4, at(8150, 17400)), ("shops", at(8150, 17400) + 60, s5), ("gra", s5 + 60, s6 - 200), ("town", s6 - 140, s7), ("town", s7 + 100, s8), ("town", s8 + 60, 1e6)]

    def grid(pre, name, e, n, turn, us, vs, prof=D, wide=(), **k):
        """A checkerboard quarter: streets along its own axes; `turn` in degrees clockwise, us and vs the distances of the streets from the corner."""
        a = math.radians(turn); q = lambda u, v: (round(e + u * math.cos(a) + v * math.sin(a), 1), round(n - u * math.sin(a) + v * math.cos(a), 1))
        for i, u in enumerate(us): A("%s_ns%d" % (pre, i), name, [q(u, vs[0] - 6)] + [q(u + 0.4 * (-1) ** j, v) for j, v in enumerate(vs[1:-1])] + [q(u, vs[-1] + 6)], C if ("u", i) in wide else prof, **k)
        for i, v in enumerate(vs): A("%s_ew%d" % (pre, i), name, [q(us[0] - 60 * (0 < i < len(vs) - 1) - 7, v)] + [q(u, v + 0.4 * (-1) ** j) for j, u in enumerate(us[1:-1])] + [q(us[-1] + 60 * (0 < i < len(vs) - 1) + 7, v)], C if ("v", i) in wide else prof, **k)
    # ---- the western way: the expressway's old arm, the museum, the roundabout, Farin Gada and the stadium, out to the north-west
    A("west_road", "Farin Gada road", [(6700, 13340), (6890, 13590), (7030, 13780), (7085, 13990), (7080, 14464), (7060, 15000), (7040, 15400), (6933, 15800), (6833, 16133), (6800, 16500), (6783, 16733), (6667, 17033), (6533, 17267), (6410, 17460), (6340, 17560), (6200, 17600), (6000, 17600), (5867, 17633), (5760, 17767), (5700, 18067),
       (5633, 18400), (5533, 18767), (5467, 19067), (5367, 19367), (5240, 19600), (5133, 19933), (5033, 20267), (4867, 20533), (4700, 20680), (4350, 20790), (4000, 20800), (3300, 20880), (2780, 20960), (2540, 21330), (2450, 22000), (2500, 22700), (2600, 23500), (2720, 24300), (3100, 25000)], R, left=["gra", "civic", "shops", "town"], right=["gra", "civic", "shops", "town"])
    A("rukuba", "Rukuba road", [(5975, 17600), (5333, 17567), (5067, 17533), (4783, 17490), (4350, 17500), (3900, 17530), (3300, 17530), (2600, 17430), (1900, 17240), (1350, 17060), (950, 16960)], R, left=["shops", "town"], right=["shops", "town"])
    A("ring_n", "ring road below the university", [(8040, 20900), (7700, 20967), (7433, 20900), (7100, 20833), (6800, 20890), (6500, 20967), (6300, 21017), (5900, 21000), (5500, 20900), (5200, 20810), (4880, 20700), (4690, 20685)], R, left=["town"], right=["town"])
    A("lamingo", "road to the Lamingo dam", [(8085, 14380), (8200, 14270), (8393, 14252), (8560, 14400), (8714, 14571), (8960, 14690), (9214, 14732), (9571, 14607), (9929, 14535), (10300, 14560), (10700, 14420), (11100, 14000), (11450, 13620)], R, left=["church", "town"], right=["church", "town"]); A("ring_e", "eastern ring road", [(8130, 20760), (8400, 20683), (8833, 20567), (9200, 20450), (9467, 20267), (9633, 20033), (9775, 19767), (9810, 19500), (9850, 19000), (9860, 18633), (9967, 18200), (10200, 17500), (10444, 16778), (10540, 16000), (10540, 15333), (10400, 14850), (10300, 14560)], R, left=["town"], right=["town", "church"])
    A("airport_road", "old airport road", [(6095, 11780), (6380, 11680), (6643, 11571), (7071, 11429), (7536, 11214), (7680, 11000), (7857, 10650), (8071, 10510), (8500, 10490), (8900, 10480), (9010, 10350), (9071, 9714), (9110, 9143), (9140, 8536), (9057, 7980)], R, left=["shops", "gra"], right=["strip", "gra"])
    # ---- the south-west: the long street under the wooded hill, the estate and the park road
    A("gada", "street under the park hill", [(5925, 11060), (5620, 11480), (5330, 12100), (5230, 12700), (5210, 13400), (5210, 13950), (5240, 14350), (5100, 14850), (5060, 15400), (4990, 15600), (4970, 16300), (5010, 16900), (5000, 17540)], C, **B)
    A("park_road", "road round the park", [(5380, 9790), (5000, 9890), (4500, 10100), (3900, 10500), (3600, 10900), (3545, 11222), (3620, 11600), (3650, 11900), (3580, 12180), (3278, 12500), (2920, 12720), (2611, 12889), (2330, 13250), (2111, 13667), (1930, 14200), (1833, 14556), (1720, 15000), (1580, 15450), (1300, 15850), (1000, 16250), (985, 16960)], C, left=["town"], right=[])
    grid("es", "street of the western estate", 2180, 11240, 2.0, (0, 330, 680, 1000), (0, 260, 520, 800), wide=(("v", 1), ("u", 2)), **T); A("es_link", "street of the western estate", [(3193, 11597), (3400, 11560), (3620, 11560)], C, **T); A("es_link2", "street of the western estate", [(3057, 12005), (3040, 12400), (3010, 12690)], C, **T)
    grid("sw", "street west of the expressway", 3950, 8650, -4.0, (0, 330, 680, 1050), (0, 280, 580, 860), wide=(("v", 2),), **T); A("sw_link", "street west of the expressway", [(4967, 9152), (5250, 9120), (5430, 9080)], C, **B)
    # ---- between the expressway and the old airport road
    A("se_main", "street of the south", [(5400, 9950), (5800, 9800), (6057, 9429), (6307, 8786), (6486, 8321), (6629, 7950)], C, **B); A("se_ew1", "street of the south", [(5390, 8500), (5990, 8500), (6420, 8500), (6900, 8570), (7400, 8640), (8000, 8780), (8600, 8820), (9130, 8740)], C, **X)
    A("se_ew2", "street of the south", [(6170, 9130), (6700, 9160), (7180, 9200), (7700, 9180), (8250, 9180), (9110, 9200)], D, **X); A("se_ew3", "street of the south", [(5850, 9740), (6400, 9720), (6900, 9760), (7360, 9760)], D, **T); A("se_ns1", "street of the south", [(6700, 9760), (6700, 9160), (6680, 8540)], D, **T)
    A("factory_s", "road of the factories", [(6690, 11560), (6640, 11300), (6536, 10964), (6380, 10650), (6600, 10560), (6929, 10429), (7357, 10250), (7330, 9900), (7464, 9500), (7500, 9190), (7480, 8900), (7560, 8640), (7700, 8180)], C, left=["strip", "town"], right=["strip", "town"])
    A("factory_a", "road of the factories", [(7540, 11190), (7300, 10950), (7000, 10900), (6540, 10975)], D, **both("strip")); A("factory_b", "road of the factories", [(7100, 11420), (7040, 11150), (6990, 10900), (6930, 10430)], D, **both("strip")); A("factory_c", "road of the factories", [(5750, 10600), (6060, 10640), (6370, 10650)], D, **both("strip"))
    A("se_ew4", "street of the south", [(7340, 9950), (7800, 9880), (8300, 9860), (8700, 9890), (9050, 9880)], C, **T); A("se_ns2", "street of the south", [(8300, 10500), (8300, 9860), (8260, 9180), (8240, 8800)], D, **T)
    # ---- the middle south, between the expressway and the hills of the east
    A("mid_ns1", "street of the middle south", [(7540, 11215), (7600, 11700), (7580, 12300), (7550, 13000), (7540, 13585)], C, **B); A("mid_ns2", "street of the middle south", [(9360, 12090), (9330, 12600), (9330, 13036), (9350, 13600), (9280, 14100), (9230, 14730)], C, **T); A("mid_ew1", "street of the middle south", [(6250, 12640), (6840, 12640), (7560, 12650), (8200, 12700), (8700, 12680), (9330, 12600)], C, **X)
    A("mid_ew2", "street of the middle south", [(7590, 11980), (7857, 12160), (8143, 12071), (8500, 12036), (9000, 12100), (9340, 12330)], C, **T)
    A("mid_ns3", "track road", [(6850, 13370), (6880, 13000), (6845, 12536), (6464, 12214), (6370, 11690)], C, left=["town"], right=["strip"]); A("mid_ew3", "street of the middle south", [(6878, 13080), (7200, 13090), (7550, 13080), (8000, 13120), (8450, 13150)], D, **X); A("mid_ew4", "street of the middle south", [(6470, 12210), (7000, 12190), (7580, 12200)], D, **T)
    A("mid_ns4", "street of the middle south", [(8180, 12060), (8200, 12700), (8180, 13120), (8130, 13600), (8000, 14160)], D, **T); A("mid_ns5", "street of the middle south", [(8700, 12060), (8700, 12680), (8720, 13250), (8700, 13800), (8740, 14580)], D, **T); A("mid_ew5", "street of the middle south", [(8140, 13600), (8700, 13620), (9350, 13600)], D, **T)
    # ---- the green quarter of villas below the museum
    A("gra_ns1", "avenue of the villa quarter", [(7450, 13530), (7470, 14000), (7490, 14500), (7540, 14900), (7760, 15400), (7940, 15700), (8110, 16110)], C, **H)
    for i, q in enumerate(([(7085, 14090), (7470, 14100), (7980, 14120)], [(7078, 14560), (7490, 14550), (8150, 14560)], [(7060, 15010), (7560, 14990), (8330, 14970)], [(7040, 15410), (7760, 15410), (8420, 15420)], [(6930, 15810), (7400, 15790), (7980, 15770), (8300, 15770)])): A("gra_ew%d" % i, "street of the villa quarter", q, C if i == 4 else D, **(V if i > 2 else H))
    # ---- between the street under the hill and the western way
    A("tw_ew1", "street of the west side", [(5210, 13480), (5700, 13540), (6200, 13480), (6560, 13250)], C, **X); A("tw_ew2", "street of the west side", [(5230, 14370), (5700, 14400), (6300, 14430), (7080, 14450)], C, **X); A("tw_ew3", "street of the west side", [(5060, 15400), (5700, 15390), (6400, 15450), (7030, 15440)], C, **B)
    A("tw_ew4", "street of the west side", [(5700, 16150), (6200, 16180), (6830, 16140)], D, **T); A("tw_ew5", "street of the west side", [(4980, 16750), (5600, 16720), (6200, 16760), (6780, 16740)], C, **T); A("tw_ew6", "street of the west side", [(5240, 12700), (5700, 12720), (6240, 12700)], D, **X); A("tw_ew7", "street of the west side", [(5380, 12020), (5750, 12050), (6170, 12000)], D, **T)
    A("tw_ns1", "street of the west side", [(5700, 12050), (5700, 12720), (5700, 13540), (5690, 14400), (5700, 15390), (5690, 16150), (5600, 16720), (5570, 17570)], C, **T); A("tw_ns2", "street of the west side", [(6300, 13440), (6300, 14430), (6380, 15440), (6340, 16170), (6200, 16760), (6140, 17590)], D, **X)
    A("tw_ew8", "street of the west side", [(5210, 13930), (5690, 13960), (6300, 13940), (7070, 13900)], D, **T); A("tw_ew9", "street of the west side", [(5180, 14830), (5700, 14870), (6330, 14900), (7060, 14860)], D, **T); A("tw_ew10", "street of the west side", [(5015, 17150), (5590, 17150), (6170, 17180), (6570, 17200)], D, **B)
    # ---- the west below the great hill: north and south of the Rukuba road
    A("rk_ns1", "street of the west", [(4683, 17500), (4710, 17767), (4680, 18067), (4567, 18300), (4580, 18833), (4680, 19400), (4760, 19900), (4870, 20530)], C, **T); A("rk_ew1", "street of the west", [(4580, 18900), (5000, 18870), (5510, 18830)], C, **T); A("rk_ew2", "street of the west", [(4700, 17990), (5200, 18010), (5710, 18010)], D, **T)
    A("rk_ew3", "street of the west", [(3300, 19480), (3900, 19440), (4690, 19420), (5330, 19430)], C, **T); A("rk_ns2", "street of the west", [(5120, 17540), (5190, 18010), (5080, 18450), (5000, 18870), (4960, 19430)], D, **T); A("rk_ns3", "street of the west", [(3220, 17530), (3250, 18000), (3260, 18600), (3300, 19480), (3380, 20100), (3500, 20860)], C, **T)
    A("rk_ew4", "street of the west", [(2700, 17800), (3240, 17850), (3600, 17820)], D, **T); A("rk_ew5", "street of the west", [(2750, 18420), (3255, 18430), (3560, 18600)], D, **T); A("rk_ew6", "street of the west", [(3380, 20100), (4000, 20060), (4500, 20080), (4800, 20050)], D, **T); A("rk_ns4", "street of the west", [(4100, 19430), (4050, 20060), (4080, 20790)], D, **T)
    A("rk_s1", "street south of the Rukuba road", [(4400, 17500), (4420, 17150), (4480, 16700), (4460, 16100), (4420, 15500), (4500, 15000), (4850, 14900), (5090, 14870)], C, **T); A("rk_s2", "street south of the Rukuba road", [(4430, 17000), (4980, 16960)], D, **T); A("rk_s3", "street south of the Rukuba road", [(4470, 16350), (4970, 16340)], D, **T); A("rk_s4", "street south of the Rukuba road", [(4425, 15620), (4980, 15640)], D, **T)
    A("rk_s5", "street south of the Rukuba road", [(3500, 17530), (3560, 17150), (3950, 17050), (4430, 17060)], D, **T)
    # ---- Terminus, the market streets, the old checkerboard quarter
    old = "street of the old quarter"; A("old_ew0", old, [(6340, 17610), (6800, 17900), (7200, 17880), (7560, 17760), (8220, 17740), (8640, 17800), (9100, 17720), (9640, 17640), (10160, 17560)], C, **B); A("rail_road", "road along the railway", [(8395, 15500), (8480, 15900), (8480, 16290), (8500, 16633), (8560, 16980), (8620, 17380), (8640, 17800)], C, left=["shops"], right=["shops"])
    A("term_ew1", "Terminus street", [(6790, 16700), (7200, 16760), (7533, 16800), (7990, 16710), (8500, 16633), (8900, 16560), (9500, 16480), (10480, 16460)], C, **N); A("term_ew2", "market street", [(6700, 17010), (7150, 17060), (7540, 17080), (8060, 17000), (8560, 16980), (9000, 16900)], C, **N)
    A("term_ew3", "market street", [(7060, 16370), (7540, 16420), (7985, 16430), (8480, 16290)], D, **N); A("term_ns1", "market street", [(7540, 16400), (7535, 16800), (7540, 17080), (7560, 17420), (7560, 17760)], C, **N); A("term_ns2", "market street", [(7085, 16368), (7170, 16760), (7150, 17060), (7080, 17380), (6760, 17620), (6340, 17570)], C, **N)
    A("old_ew1", old, [(8140, 17380), (7560, 17420), (7080, 17380)], D, **B)
    grid("oq", old, 7000, 18060, 2.0, (0, 230, 460, 690, 920, 1130), (0, 200, 400, 600, 800), wide=(("v", 2), ("u", 3)), **O); A("oq_link", old, [(7475, 18050), (7475, 17900), (7480, 17780)], C, **B); A("oq_link2", old, [(8139, 18321), (8355, 18300)], C, **B); A("oq_link3", old, [(7017, 18560), (6500, 18520), (6100, 18460), (5630, 18410)], C, **B)
    grid("eq", old, 8850, 16960, 14.0, (0, 230, 460, 690, 920), (0, 210, 420, 640), wide=(("v", 2),), **O); A("eq_link", old, [(8605, 17300), (8926, 17266)], C, **B)
    grid("es2", "street of the east side", 8620, 15000, 8.0, (0, 260, 520, 790, 1060, 1330), (0, 240, 480, 730, 980, 1220), wide=(("v", 2), ("u", 3)), **T); A("es2_link", "street of the east side", [(8425, 15300), (8671, 15361)], C, **B); A("es2_link2", "street of the east side", [(10021, 15414), (10300, 15420), (10540, 15400)], C, **T)
    # ---- the north side: the old quarter's upper part, Nasarawa, the hospital hill
    A("nq_ew1", "street of the north side", [(5480, 19020), (5950, 19060), (6500, 19080), (7080, 19050), (7700, 19080), (8300, 19040)], C, **B); A("nq_ew2", "street of the north side", [(5160, 19860), (5700, 19790), (6250, 19740), (6900, 19720), (7500, 19700), (8110, 19700)], C, **O)
    A("nq_ew3", "street of the north side", [(5900, 20400), (6400, 20330), (6950, 20320), (7550, 20330), (8160, 20330)], C, **O); A("nq_ns1", "street of the north side", [(6500, 18470), (6500, 19080), (6480, 19735), (6400, 20330), (6500, 20960)], C, **O); A("nq_ns2", "street of the north side", [(7080, 18880), (7070, 19400), (6980, 19720), (6950, 20320), (7090, 20830)], C, **O)
    A("nq_ns3", "street of the north side", [(7700, 18870), (7690, 19400), (7600, 19700), (7560, 20330), (7560, 20930)], D, **O); A("nq_ns4", "street of the north side", [(5950, 18410), (5950, 19060), (5980, 19770), (5930, 20390), (5900, 20990)], D, **T); A("nq_ew4", "street of the north side", [(5960, 19400), (6490, 19400), (7070, 19400), (7690, 19400), (8130, 19400)], D, **O)
    A("he_ew1", "street of the hospital hill", [(8335, 18960), (8700, 19130), (9100, 19300), (9500, 19420), (9800, 19440)], C, **H); A("he_ew2", "street of the hospital hill", [(8410, 18420), (8800, 18330), (9300, 18180), (9950, 18130)], C, **H); A("he_ns1", "street of the hospital hill", [(9320, 17780), (9320, 18180), (9560, 18500), (9500, 18900), (9480, 19410), (9400, 19800), (9240, 20430)], C, **T)
    A("ne_ew1", "street of the north-east", [(8155, 20270), (8600, 20230), (9000, 20160), (9330, 20120)], D, **O); A("ne_ns1", "street of the north-east", [(8600, 20630), (8600, 20230), (8620, 19880), (8130, 19880)], D, **O)
    A("ne_a", "street under the ridge", [(8400, 20690), (8430, 21100), (8440, 21500), (8420, 21900), (8370, 22100)], C, **O); A("ne_b", "street under the ridge", [(7860, 21180), (8130, 21150), (8430, 21130), (8900, 20900), (9180, 20740), (9280, 20400)], C, **O); A("ne_c", "street under the ridge", [(8200, 21150), (8260, 20890), (8260, 20730)], D, **O)
    # ---- the university and the Naraguta side
    A("uni_3", "university road", [(7850, 21400), (7600, 21360), (7540, 21560), (7620, 21900), (7640, 22280), (7800, 22300), (8050, 22330), (8410, 22280)], C, **V); A("uni_2", "university road", [(6590, 20940), (6600, 21200), (6630, 21560), (6680, 22040), (6920, 22000), (7150, 21940), (7450, 21900), (7620, 21900)], C, **V); A("uni_1", "university road", [(7100, 20840), (7080, 21100), (7030, 21500), (7150, 21940)], C, **V)
    A("uni_4", "university road", [(7030, 21470), (7300, 21440), (7550, 21460)], D, **V); A("ng_1", "street of Naraguta", [(8050, 22330), (8180, 22560), (8300, 22900), (8260, 23250), (8650, 23230)], C, **O); A("ng_2", "street of Naraguta", [(8150, 22500), (8490, 22490)], D, **O); A("ng_3", "street of Naraguta", [(8290, 22900), (8610, 22900)], D, **O)
    A("old_bauchi", "road to the north villages", [(8760, 23350), (8750, 23700), (8720, 23990), (8583, 24333), (8267, 24200), (7833, 24060), (7333, 24070), (6850, 24290), (6500, 24330), (6100, 24600), (5700, 24750)], C, left=["old", "town"], right=["old", "town"]); A("ng_4", "street of the north villages", [(8595, 24330), (8520, 24700), (8540, 25100), (8660, 25400), (9000, 25580), (9500, 25680), (9950, 25640)], C, **T)
    A("nw_1", "street of the north-west", [(2470, 21700), (3000, 21680), (3600, 21700), (4200, 21660), (4500, 21300), (4680, 20690)], C, **T); A("nw_6", "street of the north-west", [(4200, 21660), (4260, 22100), (4300, 22540), (4396, 23163)], D, **T); A("nw_5", "street of the north-west", [(2570, 23250), (3050, 23150), (3700, 23200), (4400, 23150)], D, **T); A("nw_2", "street of the north-west", [(2490, 22500), (3000, 22520), (3600, 22560), (4300, 22540)], C, **T); A("nw_3", "street of the north-west", [(3000, 20930), (3000, 21680), (3000, 22520), (3050, 23000)], D, **T)
    A("nw_4", "street of the north-west", [(3600, 20850), (3600, 21700), (3600, 22560), (3700, 23200)], C, **T)
    c.network(); c.close_roads()
    import numpy as np
    def disc(e, n, r): x, z = P(e, n); t = np.arange(-r, r, 1.5); gx, gz = np.meshgrid(t, t); k = gx ** 2 + gz ** 2 < r * r; c._mark(x + gx[k], z + gz[k], 4)
    disc(*STADIUM, 150.0)
    for e0, n0, e1, n1 in OPEN: c.reserve((*P(e0, n0), *P(e1, n1)))
    lm = lambda prop, street, e, n, side, back, tag, **k: c.landmark(prop, *[L(prop, 1.0, tag)[q] for q in ("widthM", "depthM")], street, P(e, n), side, back, tag, **k)
    lm("kano_mosque_grand_a", "term_ew2", 7330, 17070, 1, 7.0, "central_mosque"); lm("lmk_lagos_cathedral_marina_a", "west_road", 6800, 16480, 1, 9.0, "cathedral")
    for i, (street, e, n, side) in enumerate((("term_ew1", 8230, 16670, 1), ("term_ew1", 8370, 16650, -1), ("term_ew1", 7760, 16755, 1))): lm("kano_market_neighbourhood_a", street, e, n, side, 5.0, "main_market_%d" % i)
    lm("kaduna_office_dark_a", RID, 8020, 16870, -1, 7.0, "secretariat"); lm("kano_motor_park_a", RID, 8200, 21710, -1, 7.0, "motor_park"); lm("kano_motor_park_a", RID, 5440, 8900, -1, 7.0, "motor_park_s"); lm("kano_hospital_general_a", RID, 8120, 19620, -1, 10.0, "teaching_hospital"); lm("kano_hotel_a", RID, 7893, 13893, -1, 9.0, "hotel")
    for i, (street, e, n, side) in enumerate((("uni_1", 7070, 21250, 1), ("uni_2", 6640, 21700, 1), ("uni_2", 7300, 21920, 1), ("uni_3", 7630, 22100, -1))): lm("kano_university_faculty_a", street, e, n, side, 9.0, "university_%d" % i)
    lm("abuja_ministry_b", "gra_ew4", 7600, 15785, 1, 12.0, "ministry"); lm("rg_ngs_church_hall_a", RID, 6200, 12350, 1, 8.0, "church_hall_s")
    c.fabric(STYLES); return c, main


OPEN = [(7130, 15880, 7860, 16290), (5080, 15760, 5420, 16260), (5150, 19930, 5230, 20190), (6380, 19420, 6460, 19690), (8000, 10580, 9600, 11020)]                 # the museum's ground, the wooded ground, the stadium's side, the school ground, the old airfield
ZONES = [("rayfield", (400, -11500, 5200, -9200), 82.0, 0.5, ["kano_duplex_a", "aro_villa_2storey_hip_a", "rg_ngn_bungalow_a"]), ("bukuru way", (-4800, -11500, 100, -9100), 82.0, 0.5, ["rg_ngn_bungalow_a", "lokoja_bungalow_rust_a", "kano_duplex_a"]), ("abattoir", (2300, -6400, 5200, -3600), 84.0, 0.42, ["rg_ngn_bungalow_a", "lokoja_bungalow_rust_a"]), ("miango side", (-8800, -5200, -5600, -600), 84.0, 0.4, ["rg_ngn_bungalow_a", "lokoja_bungalow_rust_a"]), ("gangare north", (-4600, 5900, -1700, 8600), 84.0, 0.4, ["rg_ngn_bungalow_a", "lokoja_bungalow_rust_a"])]
HILLS = [  # name, middle, height, half widths, turn, bald, trees, seed; `flat` rounds the top. Heights are estimates
    ("park_hill", (2900, 15350), 150.0, 1000.0, 1500.0, -20.0, 0.55, 2.5, 311, 0.25), ("park_hill_s", (3950, 12900), 70.0, 520.0, 800.0, -25.0, 0.3, 5.0, 313, 0.2), ("west_hill", (1600, 19700), 190.0, 950.0, 1650.0, 8.0, 0.7, 0.0, 317, 0.25), ("west_hill_n", (-700, 22100), 170.0, 1300.0, 1900.0, 14.0, 0.6, 0.0, 331, 0.3), ("rukuba_hill", (-1900, 15800), 150.0, 900.0, 1100.0, 0.0, 0.6, 0.0, 337, 0.3),
    ("town_rock", (4030, 18330), 62.0, 260.0, 380.0, 10.0, 0.8, 0.0, 347, 0.2), ("small_rock", (4880, 17790), 26.0, 100.0, 170.0, 5.0, 0.85, 0.0, 349, 0.2), ("hospital_rock", (9130, 18760), 48.0, 330.0, 200.0, 80.0, 0.9, 0.0, 353, 0.3), ("ridge_s", (11700, 19700), 230.0, 1050.0, 2300.0, 18.0, 0.55, 0.0, 359, 0.25), ("ridge_m", (11300, 22900), 270.0, 1000.0, 2500.0, 28.0, 0.5, 0.0, 367, 0.2), ("ridge_n", (13300, 25200), 290.0, 2300.0, 950.0, -28.0, 0.45, 0.0, 373, 0.2),
    ("shere", (19500, 19500), 520.0, 3300.0, 4600.0, 12.0, 0.6, 0.0, 379, 0.15), ("shere_s", (18000, 11500), 330.0, 2600.0, 3000.0, -10.0, 0.55, 0.0, 383, 0.2), ("south_hills", (3000, 2500), 170.0, 2600.0, 1500.0, 12.0, 0.4, 0.0, 389, 0.3), ("sw_hills", (-6500, 9500), 210.0, 2200.0, 3300.0, -8.0, 0.45, 0.0, 397, 0.3)]


def route(c, main):
    mc = main.curve; r = E.fix_meta(E.base_route(RID, "Jos: Terminus, Farin Gada and the Bauchi road on the high plateau",
        "JOS. The Bukuru expressway, the villa quarter, Terminus and the market streets, the old checkerboard quarter, Farin Gada with the stadium, the university, the Rukuba road, the old airport road and the Bauchi road, true to scale and position (read from a free Sentinel-2 picture); smaller streets are simplified, the ground is near-flat, the hills are pictures only. Landmarks are interpretations. Not a survey.",
        7336, dict(E.TERRAIN, hillAmplitude=0.5)))
    r["meta"].update({"from": "Bukuru expressway", "to": "Bauchi road", "status": "planned", "worldMapRouteId": "abuja-jos", "realRoadKm": round(mc.length / 1000, 1), "gameLengthKm": round(mc.length / 1000, 2), "networkKm": round(sum(s.curve.length for s in c.streets) / 1000, 1),
                      "elevationSource": "design (near-flat ground; the hills are estimated)", "notes": "docs/JOS_CITY.md. " + SOURCE})
    r["profiles"] = list(c.prof.values()); r["controlPoints"] = [dict(id="m_%d" % i, x=x, z=z, elevation=Y, zone="urban", surface="good", profile="kano_arterial") for i, (x, z) in enumerate(main.pts)]
    r["roads"] = c.roads(); r["rings"] = c.ring_specs(); r["frontage"] = c.rules
    keep = {p["id"]: p for p in json.loads((G.MASTER / "ng-yola-city.route.json").read_text())["propRules"]}; r["propRules"] = [dict(p, profiles=p["profiles"].replace(",yola_bridge", "")) for p in keep.values()]; tree, shade = "rg_ngn_tree_street_broadleaf_a", "rg_ngn_tree_large_shade_a"
    r["traffic"] = dict(densityScale=0.85, speedLimitScale=1.0, vehicleMix=["saloon_car", "minibus", "motorcycle", "tricycle_taxi", "truck"], network=True)
    way = lambda i, n, e, nn: dict(id=i, name=n, kind="district", s=round(mc.nearest(P(e, nn))[0], 1))
    r["waypoints"] = [dict(id="wp_bukuru", name="Bukuru expressway", kind="district", s=0.0), way("wp_villas", "Villa quarter", 7893, 13893), way("wp_terminus", "Terminus", 8000, 16750), way("wp_hospital", "Hospital hill", 8330, 18980), way("wp_university", "University of Jos", 7860, 21070), way("wp_bauchi", "Bauchi road", 9100, 23867)]
    sx, sz = P(*STADIUM); r["props"] = [AB.free(c, "stadium_%d" % k, "abuja_stadium_bay_a", (sx + 102.0 * math.sin(a), sz + 102.0 * math.cos(a)), math.degrees(a)) for k in range(9) for a in (2 * math.pi * k / 9,)]
    r["sites"] = [AB.plate(c, "stadium_pitch", "Jos stadium", P(*STADIUM), 0.0, 68.0, 105.0, "gravel")]
    poly = lambda p: [v for q in U(p) for v in q]
    r["woods"] = [dict(id="wooded_ground", xz=poly([(5090, 15770), (5410, 15770), (5410, 16250), (5090, 16250)]), trees=14.0, size=4.5, seed=41), dict(id="park", xz=poly([(4100, 11560), (4900, 11800), (4950, 12600), (4600, 13100), (3900, 13700), (3000, 13500), (3300, 12700), (3800, 12100)]), trees=9.0, size=4.5, seed=42), dict(id="museum_ground", xz=poly([(7110, 15860), (7880, 15840), (7940, 16200), (7820, 16330), (7600, 16360), (7110, 16320)]), trees=13.0, size=4.5, seed=44), dict(id="hospital_wood", xz=poly([(8230, 19250), (8480, 19330), (8420, 19780), (8200, 19780)]), trees=9.0, size=4.5, seed=43)]
    r["greenery"] = dict(kinds=[dict(prop=shade, weight=1.2, room=5.0), dict(prop=tree, weight=1.0, room=3.5), dict(prop="rg_ngn_tree_street_broadleaf_b", weight=1.0, room=3.0)], perHectare=13.0, patch=160.0, bare=0.45, margin=3.5, keepOff=[*(round(v, 1) for v in (sx, sz)), 150.0, *P(8000, 10780), 230.0, *P(8450, 10780), 230.0, *P(8900, 10780), 230.0, *P(9350, 10780), 230.0])
    r["hills"] = [dict(id=i, x=P(*xz)[0], z=P(*xz)[1], height=h, radiusX=u, radiusZ=v, yawDeg=w, bald=d, flat=q, trees=t, seed=k) for i, xz, h, u, v, w, d, t, k, q in HILLS]
    sky = Path(__file__).parent / "data" / "jos_skyline.json"; r["skyline"] = (json.loads(sky.read_text()) if sky.is_file() else []) + backdrop(c, r["hills"])
    return r


def backdrop(c, hills):
    zones, AB.ZONES = AB.ZONES, ZONES
    try: return AB.backdrop(c, hills)
    finally: AB.ZONES = zones


if __name__ == "__main__":
    sys.exit(LG.save(*build(), route))
