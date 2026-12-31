#!/usr/bin/env python3
"""YOLA (Adamawa): the long bridge over the Benue, Jimeta with its market, the airport, Karewa and the old town of the emirs (docs/YOLA_CITY.md).
True positions and true scale: the river, Lake Njuwa, the bridge, the runway and the main roads are read from a free Sentinel-2 picture (31 December 2025); the smaller streets are SIMPLIFIED and carry no names. The ground is near-flat.
Buildings: the Yola, Lokoja, Kaduna and Lagos kits (tools/blender/lagos_kit) with Kano's. Run from the repository root:  python3 tools/cities/yola.py [--check] [--plan file.png]"""
import json, math, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import citygen as G                                                    # noqa: E402
import lagos as LG                                                     # noqa: E402
import abuja as AB                                                     # noqa: E402
import kaduna as KD                                                    # noqa: E402
import lokoja as LK                                                    # noqa: E402
from lagos import L, S                                                 # noqa: E402
from citygen import City, Curve, Y                                     # noqa: E402

RID = "ng-yola-city"; E0, N0 = 220000.0, 1023000.0; WATER_Y, DECK = 6.6, 14.6                           # the frame: metres from this point of UTM zone 33 N
SOURCE = "River, lake, bridge, runway and main roads read from Copernicus Sentinel-2 imagery of 31 December 2025 (free and open data; contains modified Copernicus Sentinel data 2025)."
U = lambda pts: [(round(e - E0, 1), round(n - N0, 1)) for e, n in pts]
P = lambda e, n: (round(e - E0, 1), round(n - N0, 1))
# the Benue from north-west to south-east: middle (E, N) and half its width in the dry season
RIVER = [((204000, 1036500), 130), ((210000, 1034600), 130), ((214000, 1033600), 125), ((216300, 1032500), 125), ((217556, 1031500), 120), ((218000, 1031130), 120), ((218444, 1030759), 120), ((219037, 1030352), 110), ((219778, 1030204), 100), ((220519, 1029833), 95), ((221000, 1029480), 100), ((221148, 1029130), 110), ((220900, 1028640), 125), ((221111, 1028093), 130), ((221481, 1027870), 130), ((221852, 1027574), 130),
         ((222370, 1026981), 130), ((222889, 1026611), 125), ((223556, 1026389), 120), ((224000, 1025870), 130), ((224296, 1025278), 135), ((224593, 1024611), 130), ((224963, 1023796), 120), ((225250, 1023250), 125), ((225700, 1022980), 130), ((226556, 1022833), 130), ((227400, 1022400), 130), ((227963, 1022130), 130), ((229500, 1021750), 130), ((234000, 1020700), 130), ((240000, 1019000), 130)]
# Lake Njuwa beside it, joined to the river by a channel (its shore against the clock)
LAKE = [(217150, 1031000), (216880, 1030900), (216600, 1030780), (216350, 1030560), (216430, 1030240), (216680, 1029820), (216880, 1029400), (217100, 1028960), (217300, 1028600), (217620, 1028330), (217950, 1028260), (218120, 1028500), (218130, 1028900), (218060, 1029320), (217960, 1029760), (217760, 1030120), (217560, 1030480), (217430, 1030780)]

SHOP = [L("rg_ngn_shop_row_roadside_a", 1.2, "shop_row"), L("rg_ngn_phone_shops_a", 0.9, "phone_shops"), L("rg_ngn_pharmacy_a", 0.5, "pharmacy"), L("lokoja_storey_rust_a", 0.6, "storey_rust"), L("lagos_market_house_a", 0.6, "market_house"), L("kano_midrise_apartments_a", 0.35, "apartments"), L("lagos_office_mid_a", 0.16, "office_a"), L("kano_bank_a", 0.35, "bank"), L("kaduna_office_dark_a", 0.05, "office_dark"), L("kano_shopping_parade_a", 0.4, "parade")]
TOWN = [L("rg_ngn_bungalow_a", 1.0, "bungalow"), L("lokoja_bungalow_rust_a", 1.0, "bungalow_rust"), L("rg_ngn_house_block_corrugated_a", 1.0, "house_block"), L("kano_duplex_a", 0.5, "duplex"), L("rg_ngn_hausa_compound_a", 0.6, "compound"), L("rg_ngn_shop_row_roadside_a", 0.35, "shop_row"), L("aro_villa_2storey_hip_a", 0.3, "villa")]
OLD = [L("rg_ngn_hausa_compound_a", 1.2, "compound"), L("rg_ngn_hausa_compound_b", 1.2, "compound"), L("rg_ngn_house_mudbrick_a", 0.9, "mudbrick"), L("rg_ngn_house_mudbrick_b", 0.9, "mudbrick"), L("rg_ngn_house_block_corrugated_a", 0.8, "house_block"), L("lokoja_bungalow_rust_a", 0.5, "bungalow_rust"), L("rg_ngn_shop_row_roadside_a", 0.3, "shop_row")]
CIVIC = [L("kano_government_offices_a", 1.0, "government"), L("abuja_ministry_b", 0.6, "ministry_court"), L("kano_school_a", 1.0, "school"), L("kano_hospital_general_a", 0.4, "hospital"), L("lagos_office_mid_b", 0.4, "office_b"), L("kano_duplex_a", 0.6, "duplex")]
WORSHIP = [L("rg_ngn_mosque_small_a", 1.2, "mosque_small"), L("rg_ngn_mosque_small_b", 1.2, "mosque_small"), L("rg_ngn_mosque_medium_a", 0.8, "mosque_medium"), L("rg_ngs_chapel_a", 0.7, "chapel"), L("rg_ngs_church_parish_a", 0.4, "church_parish")]
FAITH_OLD = [L("rg_ngn_mosque_traditional_a", 1.0, "mosque_traditional"), L("rg_ngn_mosque_traditional_b", 1.0, "mosque_traditional"), L("rg_ngn_mosque_small_a", 0.8, "mosque_small"), L("rg_ngn_mosque_medium_a", 0.5, "mosque_medium")]
STYLES = {"town": S(TOWN, (3.5, 6.0), (1.5, 4.5), 120.0, 0.95, WORSHIP, 3, rows=3), "old": S(OLD, (2.5, 4.5), (0.8, 3.0), 110.0, 0.97, FAITH_OLD, 3, rows=3), "shops": S(SHOP, (3.5, 6.0), (0.8, 3.5), 130.0, 0.97, WORSHIP, 4, rows=2), "strip": S(SHOP, (4.0, 7.0), (1.0, 4.0), 140.0, 0.92, WORSHIP, 6),
          "civic": S(CIVIC, (8.0, 14.0), (6.0, 14.0), 190.0, 0.88), "gra": S(KD.GRA, (6.0, 10.0), (5.0, 10.0), 130.0, 0.9, WORSHIP, 6, rows=2)}


def profiles():
    out = KD.profiles(); ar = next(p for p in out if p["id"] == "kano_arterial"); return out + [dict(ar, id="yola_bridge", medianStyle="painted", vergeWidth=0.6, sidewalkWidth=1.4)]


def banks():
    """The land outlines (clockwise): the north bank; the south bank with the lake cut into it."""
    import numpy as np
    c = Curve(U([p for p, _ in RIVER])); w = np.interp(c.s, c.knots, [h for _, h in RIVER]); left, right = [], []; near = lambda s: -7600.0 < c.at(s)[0] < 9600.0
    for s in np.arange(0.0, c.length, 24.0):
        if not near(s) and int(s / 24.0) % 20 and s < c.length - 24.0: continue
        (x, z), (dx, dz) = c.at(s), c.dir(s); h = float(np.interp(s, c.s, w)); a, b = h + 9.0 * math.sin(s / 71.0) + 4.0 * math.sin(s / 23.0 + 1.0), h + 9.0 * math.sin(s / 83.0 + 2.0) + 4.0 * math.sin(s / 27.0)
        left.append((round(x - dz * a, 1), round(z + dx * a, 1))); right.append((round(x + dz * b, 1), round(z - dx * b, 1)))
    lake = Curve(U(LAKE)); shore = [tuple(round(v + 6.0 * math.sin(s / 43.0 + k) + 3.0 * math.sin(s / 17.0 + 2 * k), 1) for k, v in enumerate(lake.at(s))) for s in np.arange(0.0, lake.length, 30.0)]
    k0, k1 = (min(range(len(right)), key=lambda k: math.dist(right[k], q)) for q in (shore[0], shore[-1])); right = right[:k0 + 1] + shore + right[max(k0 + 1, k1):]; far = 17000.0
    north = left + [(far, left[-1][1]), (far, far), (-far, far), (-far, left[0][1])]; south = right[::-1] + [(-far, right[0][1]), (-far, -far), (far, -far), (far, right[-1][1])]
    return [r if LG.area(r) < 0 else r[::-1] for r in (north, south)]


def build():
    c = City(RID, profiles(), (-7200.0, -8300.0, 8600.0, 8700.0))
    M = U([(223480, 1031300), (223360, 1030900), (223270, 1030450), (223150, 1030000), (222960, 1029520), (222750, 1029130), (222519, 1028833), (221963, 1028389), (221630, 1028033), (221370, 1027680), (221270, 1027560), (221130, 1027490), (220900, 1027475), (220667, 1027500), (219926, 1027648), (219111, 1027685), (218444, 1027707), (218000, 1027537), (217481, 1027278), (217250, 1027010), (217148, 1026800), (217160, 1026620), (217300, 1026500), (217550, 1026460),
           (217926, 1026389), (218444, 1025907), (218889, 1025611), (219556, 1025167), (220074, 1024870), (220370, 1024650), (220470, 1024450), (220481, 1024200), (220444, 1023722), (220430, 1022900), (220430, 1022240), (220430, 1021204), (220519, 1020685), (220778, 1020240), (221148, 1019870), (221350, 1019560), (221481, 1019315), (221578, 1018759), (221780, 1018470), (222037, 1018167), (222481, 1017759), (222926, 1017574), (223444, 1017485), (224037, 1017574), (224852, 1017648),
           (225400, 1017800), (226000, 1017920), (226300, 1017800), (226630, 1017574), (227370, 1017167), (227963, 1016685), (228600, 1016250)])
    pts, ys, _ = KD.bridge(M, P(221823, 1028247), 560.0, 210.0, 52.0); main = c.street(RID, "the Benue bridge, Jimeta and the road to Yola town", pts, "kano_arterial", ys, main=True); mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]; main.deck = KD.on_deck(mc)
    a, b = main.deck; s1, s2, s3, s4, s5, s6 = at(217481, 1027278), at(217926, 1026389), at(220400, 1024600), at(220430, 1021204), at(221148, 1019870), at(226000, 1017920)
    main.right = [("town", 0.0, a - 60), ("civic", s2 + 700, s3 - 60), ("strip", s3 + 40, s4), ("town", s5, s5 + 1500), ("strip", s5 + 1600, s6), ("town", s6 + 60, 1e6)]; main.left = [("town", 0.0, a - 60), ("strip", b + 60, s1), ("shops", s2, s3 - 60), ("civic", s3 + 60, s4 - 500), ("old", s5 + 60, s6 - 300), ("town", s6 + 60, 1e6)]
    # Lake and river side of the Jimeta road stay open: gardens on the flood plain
    A = lambda i, n, p, prof, **k: c.street(i, n, U(p), prof, **k); R, C, D = "kano_arterial", "kano_collector", "kano_local"; both = lambda s: dict(left=s, right=s); T, B, V, O, H = both("town"), both(["shops"]), both("civic"), both("old"), both("gra")
    A("numan_road", "Numan road", [(217155, 1026560), (217010, 1026430), (216910, 1026167), (216860, 1025800), (216740, 1025520), (216480, 1025400), (216148, 1025352), (215630, 1025463), (215037, 1025685), (214400, 1025860), (213700, 1026060), (213000, 1026250)], R, left=["strip"], right=["strip"])
    A("airport_road", "airport road", [(216880, 1025900), (217040, 1025870), (217150, 1025760), (217180, 1025500), (217230, 1025150), (217330, 1024700), (217430, 1024250)], C)
    # ---- Jimeta between the flood plain and the trunk road
    g = "street of Jimeta"
    A("j_ns2", g, [(219250, 1027680), (219270, 1027200), (219300, 1026700), (219330, 1026250), (219370, 1025700), (219410, 1025270)], C, **B); A("j_ns", "Jimeta main street", [(219963, 1027640), (220037, 1026759), (220100, 1026150), (220290, 1025400), (220330, 1025060), (220240, 1024770)], C, **B)
    A("j_ns1", g, [(218600, 1027700), (218650, 1027200), (218720, 1026700), (218740, 1026300), (218800, 1025680)], C, **B); A("j_ns0", g, [(218050, 1027550), (218060, 1027100), (218050, 1026750), (217985, 1026340)], D, **T)
    A("j_ns3", g, [(220620, 1027510), (220640, 1027000), (220660, 1026500), (220700, 1026000), (220740, 1025500), (220780, 1025000), (220790, 1024380)], D, **T); A("j_ns4", g, [(221150, 1027490), (221180, 1027000), (221200, 1026500), (221250, 1026000), (221300, 1025500), (221320, 1025000), (221330, 1024390)], D, **T)
    A("j_ew2", g, [(218050, 1026760), (218690, 1026740), (219300, 1026720), (220035, 1026700), (220650, 1026680), (221195, 1026690), (221630, 1026700)], C, **B); A("j_ew4", g, [(218770, 1025900), (219370, 1025850), (220160, 1025850), (220710, 1025830), (221265, 1025820), (221775, 1025830), (222130, 1025800)], C, **B)
    A("j_ns5", g, [(221630, 1026690), (221700, 1026250), (221780, 1025800), (221820, 1025300), (221850, 1024900), (221870, 1024460)], D, **T); A("j_ns6", g, [(222130, 1025800), (222330, 1025350), (222480, 1024900), (222540, 1024440)], D, **T)
    A("j_ew1", g, [(218060, 1027230), (218650, 1027220), (219270, 1027230), (220000, 1027230), (220630, 1027230), (221165, 1027230)], D, **T); A("j_ew3", g, [(218745, 1026310), (219325, 1026290), (220085, 1026280), (220675, 1026260), (221225, 1026260), (221695, 1026280)], D, **T)
    A("j_ew5", g, [(219390, 1025470), (220270, 1025430), (220745, 1025400), (221305, 1025390), (221815, 1025380), (222310, 1025380)], D, **T); A("j_ew6", g, [(220780, 1024900), (221320, 1024890), (221850, 1024900), (222480, 1024900)], D, **T)
    A("k_ew1", "Karewa road", [(220480, 1024330), (220790, 1024330), (221150, 1024340), (221600, 1024450), (222200, 1024480), (222760, 1024420)], C, **V)
    # ---- between the airport and the trunk road
    g = "street south of the trunk road"
    A("sw_ns1", g, [(219470, 1025215), (219330, 1024800), (219220, 1024450), (219130, 1024000), (219060, 1023400), (219000, 1022800), (218960, 1022300), (218935, 1021889)], C, **B); A("sw_ns2", g, [(218610, 1025790), (218560, 1025300), (218500, 1024800), (218440, 1024200), (218420, 1023600), (218440, 1023000), (218460, 1022400), (218480, 1021810)], D, **T)
    A("sw_ns3", g, [(219740, 1025060), (219760, 1024600), (219780, 1024110), (219770, 1023590), (219740, 1023050), (219710, 1022500), (219700, 1022080), (219680, 1021500), (219720, 1021000)], D, **T); A("sw_ew1", g, [(218440, 1024130), (219150, 1024120), (219780, 1024110), (220470, 1024110)], C, **T); A("sw_ew0", g, [(218500, 1024700), (219300, 1024680), (219760, 1024600)], D, **T)
    A("sw_ew2", g, [(218420, 1023600), (219080, 1023590), (219775, 1023590), (220440, 1023600)], D, **T); A("sw_ew3", g, [(218440, 1023050), (219030, 1023050), (219740, 1023050), (220430, 1023060)], C, **T); A("sw_ew4", g, [(218460, 1022550), (218980, 1022550), (219710, 1022560), (220430, 1022600)], D, **T)
    A("jalingo_road", "Jalingo road", [(220435, 1022290), (219700, 1022080), (218950, 1021870), (218200, 1021720), (217750, 1021400), (217400, 1021150), (216700, 1021100), (216000, 1020850), (215300, 1020500)], R, left=["town"], right=["town"]); A("sw_s2", g, [(218930, 1021860), (218940, 1021450), (219690, 1021470), (220430, 1021480)], D, **T)
    # ---- Karewa and the government quarter
    g = "street of Karewa"
    A("k_ns4", g, [(222750, 1024420), (222700, 1023750), (222750, 1023200), (222600, 1022780)], D, **H)
    A("k_ew2", g, [(220445, 1023750), (221000, 1023700), (221600, 1023680), (222200, 1023700), (222700, 1023750)], C, **H); A("k_ew3", g, [(220435, 1023200), (221000, 1023160), (221600, 1023140), (222250, 1023160), (222750, 1023200)], D, **H); A("k_ew4", g, [(220430, 1022700), (221000, 1022640), (221500, 1022600), (222100, 1022720), (222600, 1022800)], C, **H); A("k_ew5", g, [(220430, 1022150), (221000, 1022080), (221645, 1022085)], D, **H)
    A("k_ns1", g, [(221000, 1024330), (220980, 1023700), (221000, 1023160), (221000, 1022640), (221000, 1022080)], D, **H); A("k_ns2", g, [(221600, 1024450), (221610, 1023680), (221600, 1023140), (221500, 1022600), (221590, 1022080)], D, **H); A("k_ns3", g, [(222220, 1024470), (222200, 1023700), (222250, 1023160), (222100, 1022720)], D, **H)
    # ---- west Jimeta round the stadium and south of the Numan road
    g = "street of west Jimeta"
    A("w_ew1", g, [(217150, 1026820), (216600, 1026850), (216000, 1026830), (215400, 1026800), (214700, 1026780), (214100, 1026700), (213600, 1026700)], C, **B); A("w_ew2", g, [(217440, 1027230), (216900, 1027290), (216300, 1027300), (215700, 1027300), (215100, 1027280), (214500, 1027250)], D, **T); A("w_ew3", g, [(216350, 1027780), (215710, 1027780), (215150, 1027760)], D, **T)
    A("w_ew0", g, [(216900, 1026240), (216400, 1026280), (215900, 1026300), (215350, 1026300), (215030, 1026300)], D, **T); A("w_ns1", g, [(216350, 1027780), (216330, 1027300), (216350, 1026840), (216390, 1026280), (216400, 1025390)], D, **T); A("w_ns2", g, [(215710, 1027780), (215700, 1027300), (215720, 1026820), (215700, 1026300), (215680, 1025450)], C, **T)
    A("w_ns3", g, [(215150, 1027760), (215120, 1027280), (215100, 1026790), (215080, 1026300), (215060, 1025680)], D, **T); A("w_ns4", g, [(214100, 1026700), (214140, 1026300), (214180, 1025920)], D, **T); A("w_ns5", g, [(214500, 1027250), (214480, 1026765)], D, **T)
    A("ws_ns1", g, [(216540, 1025410), (216500, 1024900), (216480, 1024400), (216480, 1023900), (216500, 1023345)], D, **T); A("ws_ns2", g, [(215610, 1025470), (215620, 1024900), (215600, 1024400), (215600, 1023900), (215620, 1023345)], C, **T); A("ws_ns3", g, [(214800, 1025760), (214780, 1025300), (214760, 1024880), (214760, 1024390), (214760, 1023900)], D, **T)
    A("ws_ew1", g, [(216950, 1024920), (216500, 1024900), (215620, 1024900), (214770, 1024880), (214200, 1024860)], D, **T); A("ws_ew2", g, [(217000, 1024420), (216480, 1024400), (215600, 1024410), (214760, 1024395), (214200, 1024380)], C, **B); A("ws_ew3", g, [(217040, 1023900), (216480, 1023900), (215600, 1023900), (214760, 1023900)], D, **T); A("ws_ew4", g, [(217060, 1023400), (216500, 1023400), (215620, 1023400)], D, **T)
    A("ws_ns4", g, [(216950, 1024920), (217000, 1024420), (217040, 1023900), (217060, 1023345)], D, **T)
    # ---- the old town of the emirs
    g = "street of Yola town"
    A("y_ns7", g, [(226000, 1018720), (226000, 1018200), (226010, 1017930)], D, **O)
    A("y_n1", "road along the old town", [(221160, 1019870), (221700, 1020010), (222300, 1020230), (223000, 1020330), (223800, 1020350), (224500, 1020300), (225000, 1020250), (225350, 1020150)], C, right=["old"]); A("y_ew4", g, [(221800, 1018450), (222300, 1018490), (222860, 1018480), (223460, 1018420), (224200, 1018420), (224950, 1018360), (225600, 1018300), (226000, 1018200)], C, left=["old"], right=["shops"])
    A("y_ew2", g, [(221470, 1019340), (222000, 1019380), (222500, 1019390), (223100, 1019400), (223700, 1019340), (224300, 1019330), (225000, 1019250), (225640, 1019150)], C, **O); A("y_ns3", g, [(223500, 1020345), (223500, 1019880), (223480, 1019380), (223470, 1018950), (223460, 1018420), (223450, 1018020), (223440, 1017490)], C, left=["old"], right=["shops"])
    A("y_ns5", g, [(225000, 1020250), (225000, 1019750), (224990, 1019260), (224980, 1018840), (224950, 1018360), (224930, 1018000), (224900, 1017660)], C, **O); A("y_ns1", g, [(222300, 1020230), (222260, 1019850), (222250, 1019390), (222230, 1018930), (222300, 1018490), (222330, 1017890)], D, **O); A("y_ns2", g, [(222950, 1020325), (222920, 1019870), (222900, 1019400), (222880, 1018950), (222860, 1018480), (222850, 1018040), (222840, 1017600)], D, **O)
    A("y_ew3", "road between the palace and the mosque", [(221560, 1018900), (222100, 1018930), (222700, 1018950), (223300, 1018950), (223900, 1018940), (224600, 1018880), (225300, 1018800), (226000, 1018700)], C, **O); A("y_ew1", g, [(222260, 1019850), (222900, 1019870), (223500, 1019885), (224250, 1019850), (225000, 1019750)], D, **O); A("y_ew5", g, [(222180, 1018030), (222850, 1018040), (223450, 1018020), (224200, 1018030), (224930, 1018000), (225530, 1018010)], D, **O)
    A("y_ns4", g, [(224250, 1020320), (224250, 1019850), (224230, 1019330)], D, **O); A("y_ns4b", g, [(224200, 1018420), (224200, 1018030), (224180, 1017590)], D, **O); A("y_ns6", g, [(225640, 1019150), (225620, 1018760), (225600, 1018300), (225540, 1017850)], D, **O)
    # ---- south of it, the schools, the way to Fufore
    g = "street south of Yola town"
    A("ys_ns1", g, [(222490, 1017750), (222350, 1017300), (222300, 1016800), (222350, 1016300), (222500, 1015800), (222700, 1015300)], C, **T); A("ys_ns2", g, [(223000, 1017555), (222980, 1017100), (222970, 1016600), (222990, 1016100), (223020, 1015600), (223030, 1015100)], C, **B); A("ys_ns3", g, [(223600, 1017500), (223580, 1017050), (223560, 1016600), (223580, 1016065)], D, **T)
    A("ys_ew1", g, [(222320, 1017110), (222980, 1017090), (223580, 1017060), (224205, 1017080)], D, **T); A("ys_ew2", g, [(222310, 1016620), (222970, 1016600), (223560, 1016600), (224100, 1016610)], D, **T); A("ys_ew3", g, [(222390, 1016120), (222990, 1016110), (223580, 1016120)], D, **T); A("ys_ew4", g, [(222590, 1015580), (223020, 1015580)], D, **T); A("ys_ns4", g, [(224180, 1017580), (224150, 1017080), (224100, 1016610)], D, **T)
    A("ys_school", "road of the schools", [(225100, 1017700), (224980, 1017250), (225050, 1016700), (225150, 1016200)], C, **V); A("e_ns1", g, [(226640, 1017570), (226500, 1017100), (226400, 1016600), (226350, 1016100)], C, **T); A("e_ns2", g, [(227150, 1017300), (226980, 1016900), (226870, 1016500), (226840, 1016050)], D, **T); A("e_ew1", g, [(225980, 1016850), (226450, 1016850), (226960, 1016860)], D, **T); A("e_ew2", g, [(225900, 1016350), (226370, 1016360), (226850, 1016370)], D, **T)
    # ---- west of the road between the two towns
    g = "street of the new quarter"
    A("ww_ew1", g, [(221290, 1019660), (220600, 1019450), (220050, 1019390), (219400, 1019430), (218800, 1019480)], C, **T); A("ww_ew2", g, [(220560, 1020610), (220100, 1020300), (219450, 1020100), (218850, 1020050)], C, **T); A("ww_ew3", g, [(220600, 1018900), (220060, 1018900), (219420, 1018900), (218850, 1018920)], D, **T); A("ww_ns1", g, [(220100, 1020300), (220070, 1019850), (220050, 1019390), (220060, 1018900)], D, **T); A("ww_ns2", g, [(219450, 1020100), (219420, 1019750), (219400, 1019430), (219420, 1018900)], D, **T)
    A("ww_ns3", g, [(218850, 1020050), (218810, 1019480), (218850, 1018920)], D, **T); A("ww_ns4", g, [(220600, 1019450), (220590, 1018900)], D, **T)
    # ---- the north bank, the Mubi road
    g = "street of the north bank"
    A("n_ew2", g, [(223190, 1030130), (223800, 1030050), (224500, 1030000), (225100, 1030030)], C, **T); A("n_ew1", g, [(223300, 1030580), (222700, 1030500), (222150, 1030350)], D, **T); A("n_ns1", g, [(222700, 1030500), (222640, 1030000), (222585, 1029495)], D, **T); A("n_ew3", g, [(222970, 1029550), (222590, 1029550), (222000, 1029640)], D, **T); A("n_ns2", g, [(223800, 1030050), (223800, 1029560), (223500, 1029330), (222880, 1029360)], D, **T)
    A("n_ns3", g, [(224500, 1030000), (224480, 1029560), (223800, 1029550)], D, **T); A("n_ew4", g, [(223340, 1030880), (223900, 1030830), (224500, 1030820)], D, **T); A("n_ns4", g, [(224500, 1030820), (224510, 1030400), (224500, 1030000)], D, **T); A("n_ns5", g, [(223900, 1030830), (223850, 1030450), (223800, 1030050)], D, **T)
    c.network(); shore = banks(); c.water(shore); c.close_roads()
    for e0, n0, e1, n1 in ((217500, 1021950, 218330, 1025700), (217260, 1024300, 217960, 1026370), (214360, 1025960, 214880, 1026560), (223620, 1019420, 224120, 1019780)): c.reserve((*P(e0, n0), *P(e1, n1)))                     # the airport, the stadium, the prayer ground
    lm = lambda prop, street, e, n, side, back, tag, **k: c.landmark(prop, *[L(prop, 1.0, tag)[q] for q in ("widthM", "depthM")], street, P(e, n), side, back, tag, **k)
    lm("lmk_yola_central_mosque_a", "y_ew3", 224190, 1018920, 1, 8.0, "central_mosque"); lm("yola_palace_gate_a", "y_ew3", 224190, 1018920, -1, 12.0, "lamido_palace")
    lm("kano_market_neighbourhood_a", "j_ns1", 218740, 1026450, 1, 5.0, "jimeta_market"); lm("kano_market_neighbourhood_a", "j_ns1", 218740, 1026150, 1, 5.0, "jimeta_market_b"); lm("kano_motor_park_a", RID, 219000, 1025540, -1, 6.0, "motor_park"); lm("kano_government_offices_a", "airport_road", 217175, 1025560, 1, 9.0, "air_terminal"); lm("rg_ngn_warehouse_hall_a", "airport_road", 217215, 1025250, 1, 9.0, "hangar"); lm("kano_hotel_a", RID, 220440, 1023400, 1, 8.0, "hotel"); lm("abuja_ministry_b", RID, 220440, 1022450, -1, 12.0, "secretariat")
    lm("kano_university_faculty_a", "ys_school", 225050, 1016700, -1, 9.0, "college"); lm("rg_ngs_church_hall_a", "sw_ew3", 219400, 1023050, 1, 7.0, "church_hall"); lm("kano_mosque_grand_a", "j_ns", 220070, 1026500, 1, 7.0, "jimeta_mosque")
    c.fabric(STYLES); c.infill(STYLES, "town"); c.shore = shore; return c, main


ZONES = [("north bank town", (2200, 8800, 5400, 10600), 84.0, 0.5, ["lokoja_bungalow_rust_a", "rg_ngn_bungalow_a", "rg_ngn_house_block_corrugated_a"]), ("west", (-9400, -600, -7300, 4600), 84.0, 0.5, ["lokoja_bungalow_rust_a", "rg_ngn_bungalow_a", "kano_duplex_a"]), ("south", (1600, -10400, 3800, -8500), 84.0, 0.5, ["rg_ngn_hausa_compound_a", "lokoja_bungalow_rust_a"])]
HILLS = [("bagale", (229500, 1026500), 150.0, 2300.0, 1700.0, 10.0, 0.30, 0.0, 131), ("bagale_n", (232500, 1031500), 190.0, 2600.0, 2100.0, -20.0, 0.25, 0.0, 137), ("west_hills", (206000, 1019500), 170.0, 2600.0, 2000.0, 25.0, 0.35, 0.0, 139), ("south_hills", (218000, 1008500), 210.0, 3600.0, 1900.0, -8.0, 0.3, 0.0, 149), ("verre_hills", (227500, 1006500), 260.0, 3400.0, 2300.0, 14.0, 0.25, 0.0, 151), ("north_hills", (217500, 1040500), 180.0, 3200.0, 1700.0, 6.0, 0.35, 0.0, 157)]


def route(c, main):
    mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]; way = lambda i, n, e, nn: dict(id=i, name=n, kind="district", s=round(at(e, nn), 1)); a, b = main.deck
    r = LG.finish(c, main, "Yola: the Benue bridge, Jimeta and the town of the Lamido",
        "YOLA. The long bridge over the Benue, Jimeta and its market, the airport, Karewa, the old town with the Lamido's palace and the Central Mosque, true to scale and position (river, lake, bridge, runway and main roads from a free Sentinel-2 picture); the smaller streets are simplified. Landmarks are interpretations. Not a survey.", 7334,
        {"from": "Mubi road", "to": "Fufore road", "status": "planned", "worldMapRouteId": "kaduna-yola", "realRoadKm": round(mc.length / 1000, 1), "gameLengthKm": round(mc.length / 1000, 2), "networkKm": round(sum(s.curve.length for s in c.streets) / 1000, 1), "elevationSource": "design (near-flat ground; the bridge deck and the hills are estimated)", "notes": "docs/YOLA_CITY.md. " + SOURCE},
        {"rings": c.shore}, "yola_skyline.json", lambda s: "yola_bridge" if a - 40 < s < b + 40 else "kano_arterial", lambda s: "urban",
        [dict(id="benue_bridge", name="Benue bridge", startS=a, endS=b, valleyDepth=0.0, deckThickness=1.5, pierSpacing=30.0, pierGaps=c.gaps, overRoad=True)],
        [dict(id="wp_mubi", name="Mubi road", kind="district", s=0.0), way("wp_bridge", "Benue bridge", 221963, 1028389), way("wp_jimeta", "Jimeta", 219926, 1027648), way("wp_numan", "Numan road junction", 217160, 1026620), way("wp_market", "Jimeta market", 218444, 1025907), way("wp_karewa", "Karewa", 220440, 1023722), way("wp_yola", "Yola town", 221481, 1019315), way("wp_schools", "Fufore road", 224852, 1017648)], ZONES)
    r["terrain"].update(hillAmplitude=0.4); r["terrain"].pop("materialByZone", None); r["water"].update(level=WATER_Y, bed=WATER_Y - 3.0, bank=14.0, shore="river", seam=[-100000.0, 0.0, 0.0, 0.0, -20.0, 20.0])
    r["hills"] = [dict(id=i, x=P(*xz)[0], z=P(*xz)[1], height=h, radiusX=u, radiusZ=v, yawDeg=w, bald=0.6, flat=q, trees=t, seed=k) for i, xz, h, u, v, w, q, t, k in HILLS]
    poly = lambda p: [v for q in U(p) for v in q]
    r["woods"] = [dict(id="plain_n", xz=poly([(221500, 1029350), (221250, 1028750), (221500, 1028400), (222150, 1027800), (222650, 1027250), (223300, 1026900), (223000, 1027800), (222650, 1028500), (222250, 1028780), (221900, 1029150)]), trees=2.2, size=5.5, seed=21), dict(id="plain_j", xz=poly([(218350, 1027950), (218450, 1028600), (218500, 1029400), (219300, 1029700), (220200, 1029450), (220650, 1028900), (220600, 1028300), (220900, 1027750), (219900, 1027850), (219100, 1027880)]), trees=1.6, size=5.0, seed=22),
                  dict(id="plain_s", xz=poly([(222950, 1025900), (223350, 1025900), (223700, 1025300), (224100, 1024300), (224500, 1023500), (225000, 1022900), (226400, 1022450), (227800, 1021800), (227200, 1021000), (225400, 1021000), (223700, 1021600), (223300, 1022600), (223100, 1023800), (222900, 1024900)]), trees=1.3, size=5.5, seed=23)]
    keep = {p["id"]: p for p in json.loads((G.MASTER / "ng-kano-city.route.json").read_text())["propRules"]}; tree, shade = "rg_ngn_tree_street_broadleaf_a", "rg_ngn_tree_large_shade_a"; park = dict(keep["cars_parked"], exclusionMargin=0.1, clearOfPoles=True)
    r["propRules"] = [dict(keep["lights_arterial_median"], profiles="kano_arterial,yola_bridge"), dict(keep["lights_collector"]), dict(keep["lights_local"], presence=0.5), dict(keep["trees_collector"], prop=shade, spacingMin=44.0, spacingMax=80.0, side="both"), dict(keep["trees_arterial"], prop=shade, profiles="kano_arterial", offsetMin=1.0, offsetMax=2.6, spacingMin=40.0, spacingMax=70.0, presence=0.75),
          dict(park, clearDepth=1.8), dict(keep["shelters_arterial"], profiles="kano_arterial"),
          dict(keep["cars_parked"], id="poles", prop="lagos_power_pole_a", side="left", profiles="kano_local,kano_collector", faceRoad=False, yawJitterDeg=0.0, exclusionMargin=0.1, offsetMin=1.6, offsetMax=1.8, spacingMin=38.0, spacingMax=44.0, presence=0.9, clearLength=0.0, clearDepth=0.0),
          dict(park, id="kekes", prop="lagos_keke_row_a", side="both", profiles="kano_collector,kano_arterial", offsetMin=1.1, offsetMax=1.25, spacingMin=60.0, spacingMax=120.0, presence=0.7, clearLength=10.0, clearDepth=1.5),
          dict(park, id="traders", prop="lagos_street_traders_a", side="both", profiles="kano_collector", offsetMin=1.2, offsetMax=1.35, spacingMin=46.0, spacingMax=90.0, presence=0.6, clearLength=9.6, clearDepth=2.3), dict(park, id="kiosks", prop="lagos_kiosks_a", side="both", profiles="kano_local,kano_collector", offsetMin=1.15, offsetMax=1.3, spacingMin=38.0, spacingMax=80.0, presence=0.65, clearLength=9.3, clearDepth=2.2)]
    r["traffic"] = dict(densityScale=0.75, speedLimitScale=1.0, vehicleMix=["saloon_car", "minibus", "motorcycle", "tricycle_taxi", "truck"], network=True)
    put = lambda i, prop, e, n, yaw: AB.free(c, i, prop, P(e, n), yaw)
    r["props"] = [put("welcome_gate", "lmk_yola_gate_a", 214480, 1025838, 285.0), put("stand_w", "kaduna_grandstand_a", 214490, 1026250, 90.0), put("stand_e", "kaduna_grandstand_a", 214720, 1026250, 270.0)] + [put("canoes_%d" % k, "lokoja_canoes_a", e, n, w) for k, (e, n, w) in enumerate(((221560, 1028030, 40), (221330, 1027790, 130), (217660, 1028420, 90), (222010, 1027210, 130))) if AB.beside(c, P(e, n))]
    run = lambda e: 1026200 - (e - 217300) * 3700 / 800                                                                                 # the runway's line, 3 km and 45 m wide, laid in pieces so that each is measured from a street of its own
    r["sites"] = [AB.plate(c, "prayer_ground", "Prayer ground", P(223870, 1019600), 0.0, 240.0, 190.0, "gravel")] + [AB.plate(c, "runway_%d" % k, "Runway", P(217330 + 52.0 * k, run(217330 + 52.0 * k)), 167.8, 45.0, 245.6, "asphalt") for k in range(8)] + [AB.plate(c, "apron", "Apron", P(217335, 1025480), 167.8, 110.0, 230.0, "concrete")]
    r["greenery"] = dict(kinds=[dict(prop=shade, weight=1.0, room=5.0), dict(prop=tree, weight=1.0, room=3.5), dict(prop="rg_ngn_tree_street_broadleaf_b", weight=1.0, room=3.0)], perHectare=11.0, patch=170.0, bare=0.48, margin=3.5, keepOff=[*P(214600, 1026250), 160.0, *P(223870, 1019600), 200.0] + [v for k in range(9) for v in (*P(217250 + 95 * k, run(217250 + 95 * k)), 260.0)])
    r["electricOnlyLand"] = [1]                                                         # the land south of the Benue, Jimeta and Yola: only small electric motorcycles (owner, 27 December 2026; NetCore/MotorcycleRules.cs)
    return r


if __name__ == "__main__":
    sys.exit(LG.save(*build(), route))
