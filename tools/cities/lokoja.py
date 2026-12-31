#!/usr/bin/env python3
"""LOKOJA (Kogi): the highway under the hills, the old river town at the foot of Mount Patti, Ganaja, and the place where the Niger and the Benue meet (docs/LOKOJA_CITY.md).
True positions and true scale: both rivers, the islands, the hills' outlines and the main roads are read from a free Sentinel-2 picture (17 December 2025); the smaller streets are SIMPLIFIED and carry no names. The ground is near-flat.
Buildings: the Lokoja, Kaduna and Lagos kits (tools/blender/lagos_kit) with Kano's. Run from the repository root:  python3 tools/cities/lokoja.py [--check] [--plan file.png]"""
import json, math, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import citygen as G                                                    # noqa: E402
import lagos as LG                                                     # noqa: E402
import abuja as AB                                                     # noqa: E402
import kaduna as KD                                                    # noqa: E402
from lagos import L, S                                                 # noqa: E402
from citygen import City, Curve, Y                                     # noqa: E402

RID = "ng-lokoja-city"; E0, N0 = 251000.0, 863000.0; WATER_Y, DECK = 6.6, 12.6                          # the frame: metres from this point of UTM zone 32 N
SOURCE = "Rivers, islands, hills and main roads read from Copernicus Sentinel-2 imagery of 17 December 2025 (free and open data; contains modified Copernicus Sentinel data 2025)."
U = lambda pts: [(round(e - E0, 1), round(n - N0, 1)) for e, n in pts]
P = lambda e, n: (round(e - E0, 1), round(n - N0, 1))
# the west bank from north to south (E, N); the creek between the old town and Ganaja cuts it in two
BANK_N = [(254600, 880000), (254650, 874000), (254550, 872500), (254550, 871000), (254900, 870500), (255100, 870000), (255150, 869000), (255000, 868300), (254800, 867700), (254600, 867000), (254200, 866500), (253700, 866100), (253300, 865500), (253130, 865000), (252850, 864650), (252430, 864420), (252330, 864700), (252400, 865100), (252330, 865500), (252420, 865850), (252260, 866120), (252040, 866080), (251945, 865800),
          (251925, 865500), (251905, 865000), (251895, 864500), (251900, 863900), (251910, 863650), (251970, 863450), (251900, 863250), (251850, 862900), (251740, 862600), (251600, 862350), (251420, 862100), (251300, 861800), (251220, 861500), (251185, 861215)]
CREEK = [((251190, 861130), 26), ((250950, 861105), 24), ((250500, 861085), 24), ((250250, 861120), 23), ((250000, 861165), 23), ((249820, 861215), 22), ((249660, 861262), 22), ((249480, 861345), 22), ((249300, 861440), 22), ((249050, 861490), 22), ((248800, 861440), 22), ((248560, 861330), 22), ((248300, 861210), 22), ((248000, 861190), 22), ((247700, 861290), 22), ((247000, 861330), 22), ((246000, 861300), 22), ((235000, 861300), 22)]
BANK_S = [(251185, 861045), (251195, 860900), (251170, 860600), (251190, 860000), (251185, 859800), (251235, 859600), (251335, 859370), (251470, 859150), (251470, 858900), (251425, 858500), (251375, 858000), (251355, 857500), (251350, 857000), (251400, 856650), (251590, 856330), (251740, 856120), (251770, 855500), (251720, 855000), (251650, 854500), (251560, 854000), (251540, 853600), (251620, 853200), (251750, 852800), (251700, 850000), (251900, 846000)]
ISLAND = [(254930, 864420), (254500, 864480), (254000, 864440), (253300, 864220), (252920, 863900), (252750, 863400), (252640, 863000), (252500, 862500), (252400, 862000), (252340, 861500), (252300, 861000), (252270, 860500), (252180, 860000), (252130, 859500), (252150, 859000), (252210, 858500), (252270, 858460), (252350, 858900), (252450, 859400), (252750, 860000), (253000, 860500), (253250, 861000), (253500, 861600), (253700, 862200), (254000, 862700), (254400, 863500), (254900, 864000), (255050, 864320)]
ISLET = [(251860, 860950), (251800, 860700), (251720, 860300), (251760, 859900), (251840, 859500), (251880, 859480), (251930, 859900), (251960, 860300), (251940, 860650), (251890, 860930)]
TONGUE = [(254000, 865030), (254500, 865420), (255000, 866200), (255700, 866900), (256000, 867300), (256300, 868500), (256100, 870000), (256000, 871200), (256300, 873000), (256300, 880000), (266000, 880000), (266000, 869000), (258000, 866500), (256000, 865600), (255300, 865130), (254800, 864930), (254300, 864900)]
EAST = [(253300, 846000), (253150, 850000), (253000, 853500), (252980, 856000), (253000, 857000), (253120, 857800), (253250, 859000), (253400, 859700), (253600, 860500), (253850, 861200), (254200, 861900), (254500, 862300), (255000, 863000), (256000, 864300), (258000, 865700), (266000, 868000), (266000, 846000)]
SEAM = [(852500, 252650), (854000, 252620), (855000, 252570), (856000, 252450), (857000, 252290), (857800, 252210), (858500, 252230), (859500, 252280), (860500, 252560), (861500, 252950), (862500, 253350), (863500, 253900), (864600, 254950)]           # N, E: the Benue's greener water lies east of it

HOUSE = [L("lokoja_bungalow_rust_a", 2.2, "bungalow_rust"), L("lokoja_storey_rust_a", 1.1, "storey_rust"), L("aro_villa_2storey_hip_a", 0.45, "villa"), L("kano_duplex_a", 0.45, "duplex")]
OLD = [L("lokoja_storey_rust_a", 1.7, "storey_rust"), L("lokoja_bungalow_rust_a", 1.2, "bungalow_rust"), L("lagos_market_house_a", 0.7, "market_house"), L("rg_ngn_shop_row_roadside_a", 0.6, "shop_row"), L("lagos_tenement_c", 0.35, "tenement_c")]
SHOP = [L("rg_ngn_shop_row_roadside_a", 1.1, "shop_row"), L("rg_ngn_phone_shops_a", 0.8, "phone_shops"), L("rg_ngn_pharmacy_a", 0.5, "pharmacy"), L("lokoja_storey_rust_a", 1.0, "storey_rust"), L("lagos_market_house_a", 0.8, "market_house"), L("kano_midrise_apartments_a", 0.45, "apartments"), L("lagos_office_mid_a", 0.35, "office_a"), L("kano_bank_a", 0.3, "bank")]
CIVIC = [L("kano_government_offices_a", 1.0, "government"), L("abuja_ministry_b", 0.5, "ministry_court"), L("kano_school_a", 1.0, "school"), L("kano_hospital_general_a", 0.4, "hospital"), L("lagos_office_mid_b", 0.4, "office_b"), L("kano_duplex_a", 0.7, "duplex"), L("lokoja_bungalow_rust_a", 0.6, "bungalow_rust")]
STYLES = {"town": S(HOUSE, (3.5, 6.0), (1.5, 4.5), 120.0, 0.95, KD.WORSHIP, 3, rows=2), "old": S(OLD, (2.5, 4.5), (0.8, 3.0), 110.0, 0.97, KD.WORSHIP, 3, rows=2), "shops": S(SHOP, (3.5, 6.0), (0.8, 3.5), 130.0, 0.97, KD.WORSHIP, 4, rows=2), "strip": S(SHOP, (4.0, 7.0), (1.0, 4.0), 140.0, 0.92, KD.WORSHIP, 6), "civic": S(CIVIC, (8.0, 14.0), (6.0, 14.0), 190.0, 0.88)}

# the hills: middle, height above the ground, half widths, turn, share that is a level top, trees per hectare, seed. Mount Patti's height is from the published figure (458 m above the sea, the town at about 55 m), the others are estimated
HILLS = [("patti_south", (248150, 864900), 300.0, 760.0, 1480.0, 6.0, 0.30, 9.0, 61), ("patti_east", (249650, 865480), 375.0, 900.0, 700.0, 18.0, 0.16, 9.0, 67), ("patti_ridge", (249350, 865500), 262.0, 1420.0, 900.0, 0.0, 0.42, 8.0, 63), ("patti_north", (248850, 866450), 315.0, 900.0, 880.0, 0.0, 0.32, 8.0, 71), ("patti_shoulder", (250650, 866330), 250.0, 480.0, 520.0, 20.0, 0.15, 9.0, 73),
         ("abuja_road_hill", (251800, 870350), 255.0, 960.0, 1720.0, 0.0, 0.30, 8.0, 79), ("abuja_road_hill_w", (250250, 871750), 215.0, 1050.0, 1250.0, -20.0, 0.22, 7.0, 83), ("ganaja_hill", (248250, 858250), 165.0, 860.0, 1330.0, 4.0, 0.10, 7.0, 89), ("ganaja_hill_s", (247300, 855300), 210.0, 1100.0, 1300.0, 30.0, 0.15, 6.0, 97),
         ("west_range", (241500, 867500), 240.0, 1500.0, 3200.0, -12.0, 0.45, 0.0, 101), ("north_range", (247000, 878000), 300.0, 3600.0, 1700.0, 12.0, 0.5, 0.0, 103), ("east_range", (263500, 855500), 190.0, 2600.0, 4200.0, 18.0, 0.35, 0.0, 107), ("south_range", (246500, 847500), 260.0, 3000.0, 2100.0, -20.0, 0.3, 0.0, 109)]


def banks():
    """The land outlines (clockwise): the town side north and south of the creek, the island where the rivers meet, the islet, the land between the rivers, the east bank."""
    import numpy as np
    c = Curve(U([p for p, _ in CREEK])); w = np.interp(c.s, c.knots, [h for _, h in CREEK]); up, down = [], []
    for s in list(np.arange(40.0, 4300.0, 24.0)) + list(np.arange(4300.0, c.length, 600.0)):
        (x, z), (dx, dz) = c.at(s), c.dir(s); h = float(np.interp(s, c.s, w)) + 2.5 * math.sin(s / 47.0) + 1.5 * math.sin(s / 19.0); up.append((round(x + dz * h, 1), round(z - dx * h, 1))); down.append((round(x - dz * h, 1), round(z + dx * h, 1)))
    def smooth(p):                                                                                      # a natural bank: the points joined by a curve, one every 40 m
        q = Curve(U(p)); return [tuple(round(v + 2.2 * math.sin(s / 31.0 + k), 1) for k, v in enumerate(q.at(s))) for s in np.arange(0.0, q.length, 40.0)] + [U(p)[-1]]
    far = -16000.0; north = smooth(BANK_N) + up + [(far, up[-1][1]), (far, 17000.0)]; south = smooth(BANK_S)[::-1] + [(far, -17000.0)][:0]; south = [(far, down[-1][1])] + down[::-1] + smooth(BANK_S) + [(far, -17000.0)]
    rings = [north, south] + [smooth(r + r[:1])[:-1] for r in (ISLAND, ISLET)] + [U(TONGUE), U(EAST)]
    return [r if LG.area(r) < 0 else r[::-1] for r in rings]


def seam():
    import numpy as np
    t = np.array([(n - N0) / 1000 for n, _ in SEAM]); k = np.polyfit(t, [e - E0 for _, e in SEAM], 3)[::-1]; return [round(float(v), 4) for v in k] + [round(float(t[0]), 3), round(float(t[-1]), 3)]


def bridge(pts, middle, reach=44.0, ramp=95.0, every=32.0):
    """As kaduna.bridge, for the low bridge over the creek."""
    c = Curve(pts); m = c.nearest(middle)[0]; a, b, d, f = m - reach - ramp, m - reach, m + reach, m + reach + ramp; e = lambda t: 0.0 if t <= 0 else 1.0 if t >= 1 else t * t * (3 - 2 * t); n = round(ramp / every)
    marks = [q + (r - q) * k / n for q, r in ((a, b), (d, f)) for k in range(n + 1)] + [m]; ss = sorted(marks + [s for s in c.knots if all(abs(s - k) > 30.0 for k in marks)]); ss = [s for s in ss if 0 <= s <= c.length]
    h = lambda s: Y + (DECK - Y) * min(e((s - a) / ramp), e((f - s) / ramp)); return [tuple(round(v, 2) for v in c.at(s)) for s in ss], [round(h(s), 3) for s in ss]


def on_deck(curve):
    import numpy as np
    k = [t for t in np.arange(0.0, curve.length, 1.0) if curve.height(t) > Y + 1.7]; return round(float(k[0]), 1), round(float(k[-1]), 1)


def build():
    c = City(RID, KD.profiles(), (-4400.0, -7700.0, 2700.0, 8000.0))
    M = U([(252985, 869700), (252975, 869200), (252890, 868750), (252700, 868400), (252420, 868130), (252130, 867950), (251920, 867740), (251830, 867450), (251815, 867050), (251845, 866600), (251840, 866100), (251815, 865600), (251790, 865250), (251795, 864900), (251800, 864500), (251800, 864200), (251740, 864050), (251600, 864000), (251500, 863910), (251440, 863720), (251330, 863400), (251250, 863150), (251215, 862900), (251185, 862680),
           (251080, 862470), (250900, 862360), (250650, 862345), (250350, 862330), (250000, 862255), (249740, 862180), (249560, 862080), (249535, 861900), (249610, 861700), (249655, 861500), (249660, 861262), (249660, 861060), (249760, 860910), (250000, 860790), (250300, 860670), (250550, 860560), (250740, 860400), (250835, 860180), (250845, 859850), (250840, 859400), (250850, 858950), (250890, 858550), (251000, 858120), (251100, 857720), (251155, 857300), (251190, 856930),
           (251260, 856560), (251380, 856230), (251450, 855950), (251470, 855650)])
    pts, ys = bridge(M, P(249660, 861262)); main = c.street(RID, "the highway, the river road and Ganaja Road", pts, "abuja_avenue", ys, main=True); mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]; main.deck = on_deck(mc)
    s1, s2, s3, s4, s5 = at(251920, 867740), at(251830, 866250), at(251740, 864050), at(249740, 862180), at(250740, 860400)
    main.right = [("strip", 0.0, s1 - 60), ("civic", s1 + 40, at(251815, 867050)), ("strip", at(251815, 867050) + 30, s2), ("old", s2, s3 - 60), ("strip", s3 + 40, s4), ("town", main.deck[1] + 40, s5), ("strip", s5, 1e6)]; main.left = [("strip", at(252700, 868400), at(251830, 866500)), ("strip", s3 + 40, s4), ("town", main.deck[1] + 40, s5), ("strip", s5, 1e6)]      # the river side of the old town's road stays open
    A = lambda i, n, p, prof, **k: c.street(i, n, U(p), prof, **k); R, C, D = "kano_arterial", "kano_collector", "kano_local"; both = lambda s: dict(left=s, right=s); T, B, V, O = both("town"), both(["shops"]), both("civic"), both("old")
    # ---- the roads out: Kabba road in the north-west, Okene road in the west
    A("kabba_road", "Kabba road", [(251900, 867710), (251600, 867640), (251300, 867660), (250900, 867780), (250500, 867990), (250000, 868260), (249500, 868490), (249000, 868650), (248500, 868720), (248000, 868720), (247500, 868700), (246900, 868720)], R, left=["strip"], right=["strip"])
    A("okene_road", "Okene road", [(249545, 862050), (249250, 862060), (248900, 862030), (248500, 862060), (248100, 862210), (247700, 862480), (247300, 862790), (246900, 863050)], R, left=["strip"], right=["strip"])
    # ---- the old town between Mount Patti and the river
    A("arc", "road round the old town", [(251760, 864075), (251560, 864050), (251300, 864020), (251000, 864000), (250730, 863850), (250580, 863610), (250545, 863350), (250620, 863120), (250700, 862900), (250750, 862640), (250770, 862355)], C, left=["civic", "shops"], right=["shops", "town"])
    A("old_ns", "street of the old town", [(251500, 865750), (251500, 865300), (251470, 864900), (251460, 864450), (251470, 864020)], C, **O); A("old_ns2", "street of the old town", [(251160, 865080), (251120, 864700), (251090, 864330), (251050, 864010)], D, **O)
    for k, n in enumerate((865350, 864900, 864450)): A("old_ew%d" % k, "lane of the old town", [(251785, n), (251480, n + 5), (251300, n + 10)] + ([(251110, n - 130)] if k == 1 else [(251100, n - 20)] if k == 2 else []), D, **O)
    A("river_st", "street by the river", [(251640, 863990), (251640, 863700), (251600, 863250), (251520, 862860), (251360, 862520), (251150, 862260), (251010, 861900), (250970, 861480)], D, left=["old", "town"], right=["old", "town"])
    A("mk_a", "market street", [(251425, 863690), (251640, 863700), (251790, 863700)], D, **B); A("mk_b", "market street", [(251280, 863250), (251600, 863250), (251760, 863255)], D, **B); A("mk_c", "market street", [(251210, 862860), (251520, 862860), (251690, 862870)], D, **B)
    A("mk_d", "market street", [(250555, 863500), (250900, 863510), (251360, 863500)], D, **B); A("mk_e", "market street", [(250655, 863040), (250950, 863050), (251235, 863050)], D, **B); A("mk_f", "market street", [(250745, 862680), (250960, 862690), (251185, 862690)], D, **T)
    # ---- the town west of it, to the foot of the hill
    A("west_link", "street under Mount Patti", [(250550, 863250), (250200, 863240), (249940, 863260), (249870, 863000), (249890, 862700), (250020, 862450), (250100, 862280)], C, **T); A("patti_foot", "street under Mount Patti", [(249930, 863265), (249760, 863620), (249640, 863900)], D, **T)
    A("west_ns", "street of the west town", [(249300, 862060), (249280, 862600), (249300, 863000), (249360, 863450), (249400, 863780)], D, **T); A("west_ew", "street of the west town", [(249880, 863000), (249300, 863000), (248900, 862960), (248680, 862600), (248580, 862060)], C, **T); A("west_ew2", "street of the west town", [(249885, 862640), (249280, 862600), (248690, 862610), (248150, 862640), (248080, 862220)], D, **T)
    A("south_ew", "street above the creek", [(249570, 861840), (249900, 861900), (250380, 861950), (250700, 861930), (251010, 861900)], D, **T); A("south_ns1", "street above the creek", [(250400, 862330), (250380, 861950), (250350, 861480)], D, **T); A("south_ns2", "street above the creek", [(249960, 862240), (249900, 861900), (249920, 861480)], D, **T)
    A("south_w", "street above the creek", [(249260, 862050), (249220, 861850), (248950, 861760), (248600, 861740), (248480, 862050)], D, **T)
    # ---- the north-west: the new town along the Kabba road
    A("nw_a", "street of the new town", [(249960, 868280), (250050, 868650), (250350, 868830), (250700, 868700), (250950, 868380), (251020, 868050), (250930, 867780)], C, **T); A("nw_b", "street of the new town", [(249000, 868650), (249050, 869100), (248950, 869480), (248500, 869450), (248050, 869350), (248000, 868725)], C, **T)
    A("nw_c", "street of the new town", [(247500, 868700), (247500, 869300), (247540, 869900), (247300, 870450)], C, **T); A("nw_d", "street of the new town", [(248045, 869350), (247505, 869350), (246950, 869340)], D, **T); A("nw_e", "street of the new town", [(248900, 868670), (248830, 868200), (248500, 867930), (248050, 867960), (247650, 868250), (247560, 868700)], D, **T)
    A("nw_f", "street of the new town", [(248300, 868720), (248290, 868300), (248270, 867950)], D, **T); A("nw_g", "street of the new town", [(249850, 868330), (249770, 867950), (249350, 867860), (248900, 867960), (248835, 868190)], D, **T); A("nw_h", "street of the new town", [(248500, 869450), (248500, 869050), (248500, 868725)], D, **T)
    A("nw_i", "street of the new town", [(248150, 869370), (248200, 869800), (247950, 870150), (247550, 869900)], D, **T); A("campus", "road of the government quarter", [(250650, 867900), (250640, 867560), (250850, 867300), (251250, 867270), (251560, 867330), (251820, 867330)], C, **V)
    # ---- Ganaja, south of the creek
    A("g_a", "street of Ganaja", [(249670, 860990), (249250, 860850), (248800, 860740), (248300, 860760)], C, **T); A("g_ns1", "street of Ganaja", [(249250, 860850), (249270, 860300), (249350, 859700), (249420, 859150)], D, **T); A("g_b", "street of Ganaja", [(250815, 860250), (250200, 860260), (249270, 860300), (248750, 860260)], C, **T)
    A("g_c", "street of Ganaja", [(250845, 859700), (250300, 859700), (249350, 859700)], D, **T); A("g_d", "street of Ganaja", [(250850, 859050), (250200, 859050), (249800, 859000), (249420, 859150)], D, **T); A("g_e", "street of Ganaja", [(250960, 858250), (250300, 858220), (249766, 858180)], C, **T); A("g_f", "street of Ganaja", [(251125, 857600), (250500, 857550), (249816, 857520)], D, **T)
    A("g_g", "street of Ganaja", [(251185, 857000), (250400, 856970), (249666, 857000)], C, **T); A("g_ns2", "street of Ganaja", [(250200, 860260), (250300, 859700), (250200, 859050), (250300, 858220), (250500, 857550), (250400, 856970), (250450, 856266)], C, **T); A("g_ns3", "street of Ganaja", [(249800, 859000), (249750, 858180), (249800, 857520), (249650, 857000), (249700, 856300)], D, **T)
    A("g_h", "street of Ganaja", [(251400, 856130), (250950, 856130), (250450, 856250), (249700, 856300)], D, **T); A("g_river", "street by the river", [(250840, 859370), (251150, 859330), (251270, 859060), (251210, 858750), (250870, 858620)], D, **O); A("g_i", "street of Ganaja", [(249900, 860840), (249900, 860265)], D, **T); A("g_j", "street of Ganaja", [(250560, 860550), (250540, 860255)], D, **T)
    c.network(); shore = banks(); c.water(shore); c.close_roads()
    c.reserve((*P(250990, 863120), *P(251060, 863440))); c.reserve((*P(250880, 863170), *P(250990, 863300)))                          # the lawn of the old residence, the market hall's yard
    lm = lambda prop, street, e, n, side, back, tag, **k: c.landmark(prop, *[L(prop, 1.0, tag)[q] for q in ("widthM", "depthM")], street, P(e, n), side, back, tag, **k)
    lm("lmk_lokoja_lugard_house_a", "arc", 250560, 863430, 1, 12.0, "lugard_house"); lm("kano_hotel_a", "mk_b", 251690, 863255, 1, 7.0, "hotel_river"); lm("rg_ngs_church_parish_a", "arc", 251150, 864010, 1, 8.0, "old_church"); lm("rg_ngn_mosque_medium_a", "old_ns", 251470, 864250, 1, 7.0, "town_mosque")
    for k, side in enumerate((1, -1)): c.landmark("kano_market_neighbourhood_a", 40.44, 30.58, "mk_b", P(251500, 863250), side, 5.0, "old_market_%d" % k)      # the market of the old town by the river (interpretation)
    c.fabric(STYLES); c.infill(STYLES, "town"); c.shore = shore; return c, main


ZONES = [("west town", (-6800, -2200, -4600, 3000), 84.0, 0.5, ["lokoja_bungalow_rust_a"] * 3 + ["lokoja_storey_rust_a", "kano_duplex_a"]), ("new town", (-6200, 5000, -4600, 8200), 84.0, 0.5, ["lokoja_bungalow_rust_a"] * 2 + ["aro_villa_2storey_hip_a", "kano_duplex_a"]), ("ganaja village", (-1900, -9800, 450, -7900), 84.0, 0.55, ["lokoja_bungalow_rust_a"] * 3 + ["lokoja_storey_rust_a"])]


def route(c, main):
    mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]; way = lambda i, n, e, nn: dict(id=i, name=n, kind="district", s=round(at(e, nn), 1)); a, b = main.deck
    r = LG.finish(c, main, "Lokoja: where the Niger and the Benue meet",
        "LOKOJA. The highway under the hills, the river road at the foot of Mount Patti, the old town, Ganaja and the meeting of the Niger and the Benue, true to scale and position (rivers, islands, hills and main roads from a free Sentinel-2 picture); the smaller streets are simplified. Landmarks are interpretations. Not a survey.", 7333,
        {"from": "Abuja road", "to": "Ganaja", "status": "planned", "worldMapRouteId": "abuja-lokoja", "realRoadKm": round(mc.length / 1000, 1), "gameLengthKm": round(mc.length / 1000, 2), "networkKm": round(sum(s.curve.length for s in c.streets) / 1000, 1), "elevationSource": "design (near-flat ground; hill heights from the published figure for Mount Patti, the others estimated)", "notes": "docs/LOKOJA_CITY.md. " + SOURCE},
        {"rings": c.shore}, "lokoja_skyline.json", lambda s: "kaduna_bridge" if a - 40 < s < b + 40 else "abuja_avenue", lambda s: "urban",
        [dict(id="creek_bridge", name="Creek bridge", startS=a, endS=b, valleyDepth=0.0, deckThickness=1.3, pierSpacing=26.0, pierGaps=c.gaps, overRoad=True)],
        [dict(id="wp_abuja_road", name="Abuja road", kind="district", s=0.0), way("wp_natako", "Kabba road junction", 251920, 867740), way("wp_river", "River road under Mount Patti", 251815, 865600), way("wp_town", "Old town", 251440, 863720), way("wp_ganaja_junction", "Ganaja junction", 249560, 862080), way("wp_ganaja", "Ganaja", 250840, 859400), way("wp_south", "Meeting of the rivers", 251450, 855950)], ZONES)
    r["terrain"].update(materialByZone="garden", hillAmplitude=0.35); r["water"].update(level=WATER_Y, bed=WATER_Y - 3.0, bank=14.0, shore="river", seam=seam())
    r["hills"] = [dict(id=i, x=P(*xz)[0], z=P(*xz)[1], height=h, radiusX=u, radiusZ=v, yawDeg=w, bald=0.25, flat=q, trees=t, seed=k, **({"masts": 4} if i == "patti_east" else {})) for i, xz, h, u, v, w, q, t, k in HILLS]
    inner = lambda p, k=0.94: [v for x, z in U(p) for v in (round(x * k + (1 - k) * sum(q[0] for q in U(p)) / len(p), 1), round(z * k + (1 - k) * sum(q[1] for q in U(p)) / len(p), 1))]
    r["woods"] = [dict(id="island", xz=inner(ISLAND), trees=5.0, size=5.5, seed=11), dict(id="islet", xz=inner(ISLET, 0.85), trees=9.0, size=4.5, seed=12), dict(id="between", xz=[v for p in U([(254250, 865050), (255000, 865950), (255800, 866750), (256350, 867400), (256700, 868600), (256500, 870000), (256500, 872500), (259500, 872500), (259000, 867200), (256000, 865900), (255000, 865250)]) for v in p], trees=2.4, size=8.0, seed=13),
                  dict(id="east_bank", xz=[v for p in U([(253050, 854000), (253080, 857000), (253230, 858000), (253500, 859700), (253950, 861150), (254600, 862200), (255100, 862900), (256100, 864100), (257600, 864600), (257600, 854000)]) for v in p], trees=1.6, size=7.5, seed=14), dict(id="flood_plain", xz=[v for p in U([(253350, 866400), (253900, 866700), (254450, 867400), (254800, 868300), (254900, 869200), (254750, 870200), (254400, 871000), (253500, 871000), (253450, 868500)]) for v in p], trees=5.0, size=6.0, seed=15)]
    keep = {p["id"]: p for p in json.loads((G.MASTER / "ng-kano-city.route.json").read_text())["propRules"]}; tree, shade = "rg_ngn_tree_street_broadleaf_a", "rg_ngn_tree_large_shade_a"
    pr = [dict(keep["lights_arterial_median"], profiles="kano_arterial,abuja_avenue,kaduna_bridge"), dict(keep["lights_collector"]), dict(keep["lights_local"], presence=0.6), dict(keep["trees_collector"], prop=shade, spacingMin=40.0, spacingMax=70.0, side="both"),
          dict(keep["trees_arterial"], prop=shade, profiles="kano_arterial,abuja_avenue", offsetMin=1.0, offsetMax=2.6, spacingMin=36.0, spacingMax=64.0, presence=0.75), dict(keep["cars_parked"], exclusionMargin=0.1, clearOfPoles=True, clearDepth=1.8), dict(keep["shelters_arterial"], profiles="kano_arterial,abuja_avenue"),
          dict(keep["cars_parked"], id="poles", prop="lagos_power_pole_a", side="left", profiles="kano_local,kano_collector", faceRoad=False, yawJitterDeg=0.0, exclusionMargin=0.1, offsetMin=1.6, offsetMax=1.8, spacingMin=38.0, spacingMax=44.0, presence=0.9, clearLength=0.0, clearDepth=0.0),
          dict(keep["cars_parked"], id="traders", prop="lagos_street_traders_a", side="both", profiles="kano_collector", exclusionMargin=0.1, clearOfPoles=True, offsetMin=1.2, offsetMax=1.35, spacingMin=46.0, spacingMax=90.0, presence=0.6, clearLength=9.6, clearDepth=2.3),
          dict(keep["cars_parked"], id="kiosks", prop="lagos_kiosks_a", side="both", profiles="kano_local,kano_collector", exclusionMargin=0.1, clearOfPoles=True, offsetMin=1.15, offsetMax=1.3, spacingMin=38.0, spacingMax=80.0, presence=0.7, clearLength=9.3, clearDepth=2.2)]
    r["propRules"] = pr; r["traffic"] = dict(densityScale=0.75, speedLimitScale=1.0, vehicleMix=["saloon_car", "minibus", "motorcycle", "tricycle_taxi", "truck"], network=True)
    boats = [(251917, 865200, 88), (251909, 864750, 92), (251906, 864250, 90), (251925, 863800, 85), (251800, 862680, 60), (251345, 861820, 65), (251206, 860400, 92), (251505, 859000, 88), (251800, 855900, 95), (251383, 857750, 88)]
    r["props"] = [AB.free(c, "canoes_%d" % k, "lokoja_canoes_a", P(e, n), w) for k, (e, n, w) in enumerate(boats) if AB.beside(c, P(e, n))]
    r["greenery"] = dict(kinds=[dict(prop=shade, weight=1.0, room=5.0), dict(prop=tree, weight=1.0, room=3.5), dict(prop="rg_ngn_tree_street_broadleaf_b", weight=1.0, room=3.0), dict(prop="lagos_palm_coconut_b", weight=0.5, room=3.0)], perHectare=20.0, patch=150.0, bare=0.34, margin=3.5, keepOff=[*P(250935, 863235), 60.0])
    return r


if __name__ == "__main__":
    sys.exit(LG.save(*build(), route))
