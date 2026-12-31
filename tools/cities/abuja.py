#!/usr/bin/env python3
"""ABUJA: Airport Road with the City Gate, the National Stadium, Constitution Avenue, the Three Arms Zone ring and Independence Avenue, with the Central Area, Garki and the edge of Wuse round them (docs/ABUJA_CITY.md).
True positions and true scale: the avenues, the ring, the expressways and the landmarks are read from a free Sentinel-2 picture (12 December 2024); the smaller streets are SIMPLIFIED and carry no names. The real city rolls over
low hills; here the ground is near-flat. Buildings: the Abuja and Lagos kits (tools/blender/lagos_kit) with Kano's kit filling in. Run from the repository root:  python3 tools/cities/abuja.py [--check] [--plan file.png]"""
import json, math, random, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import citygen as G                                                    # noqa: E402
import lagos as LG                                                     # noqa: E402
from lagos import L, S, SIZE, tower, RBT                               # noqa: E402
from citygen import E, City, Y                                         # noqa: E402

RID = "ng-abuja-central"; E0, N0 = 334000.0, 1001000.0                                                  # the frame: metres from this point of UTM zone 32 N
SOURCE = "Avenues, ring road, expressways and landmark positions read from Copernicus Sentinel-2 imagery of 12 December 2024 (free and open data; contains modified Copernicus Sentinel data 2024)."
U = lambda pts: [(round(e - E0, 1), round(n - N0, 1)) for e, n in pts]
P = lambda e, n: (round(e - E0, 1), round(n - N0, 1))
GATE, STADIUM, ASSEMBLY = P(329505, 999118), P(330020, 999420), P(336146, 1002519)

MIN = [L("abuja_ministry_a", 1.0, "ministry"), L("abuja_ministry_b", 1.0, "ministry_court"), L("kano_government_offices_a", 0.6, "government"), tower("crate", 0.5), L("lagos_office_mid_b", 0.6, "office_b")]
AVENUE = [L("abuja_ministry_a", 0.55, "ministry"), L("abuja_ministry_b", 0.9, "ministry_court"), tower("blue", 0.7), tower("glass_twin", 0.6), tower("white", 0.5), tower("band", 0.35), tower("black", 0.3), L("lagos_office_mid_a", 0.7, "office_a"), L("lagos_office_mid_b", 0.7, "office_b"), L("kano_bank_a", 0.5, "bank"), L("kano_hotel_a", 0.5, "hotel")]
CENTRAL = [L("lagos_office_mid_a", 1.2, "office_a"), L("lagos_office_mid_b", 1.2, "office_b"), L("abuja_ministry_b", 0.6, "ministry_court"), L("kano_office_block_a", 0.8, "kano_office"), tower("white", 0.35), tower("blue", 0.3), L("kano_hotel_a", 0.4, "hotel"), L("kano_bank_a", 0.4, "bank"), L("kano_midrise_apartments_a", 0.4, "apartments")]
GARKI = [L("kano_midrise_apartments_a", 1.3, "apartments"), L("lagos_office_mid_a", 0.4, "office_a"), L("rg_ngn_phone_shops_a", 0.5, "phone_shops"), L("rg_ngn_pharmacy_a", 0.4, "pharmacy"), L("kano_duplex_a", 0.9, "duplex"), L("aro_villa_2storey_hip_a", 0.6, "villa"), L("rg_ngn_shop_row_roadside_a", 0.5, "shop_row"), tower("flats", 0.12)]
HOMES = [L("kano_duplex_a", 1.5, "duplex"), L("aro_villa_2storey_hip_a", 1.6, "villa"), L("kano_midrise_apartments_a", 0.5, "apartments")]
CIVIC = [L("kano_school_a", 1.0, "school"), L("kano_hospital_general_a", 0.5, "hospital"), L("kano_government_offices_a", 0.8, "government"), L("abuja_ministry_b", 0.8, "ministry_court"), L("rg_ngs_church_hall_a", 0.4, "church_hall")]
STYLES = {"avenue": S(AVENUE, (9.0, 16.0), (6.0, 16.0), 190.0, 0.92), "ministries": S(MIN, (9.0, 15.0), (7.0, 16.0), 200.0, 0.94), "central": S(CENTRAL, (6.0, 10.0), (4.0, 9.0), 160.0, 0.93, LG.WORSHIP, 5), "garki": S(GARKI, (4.0, 7.0), (2.0, 5.0), 130.0, 0.95, LG.WORSHIP, 3, rows=2),
          "homes": S(HOMES, (5.0, 8.0), (3.0, 6.0), 130.0, 0.95, LG.WORSHIP, 4, rows=2), "civic": S(CIVIC, (8.0, 14.0), (6.0, 14.0), 190.0, 0.88)}


HUB = dict(RBT, radius=42.0, island="paved", props=[("t%d" % i, "rg_ngn_tree_street_broadleaf_a", round(q * math.cos(math.radians(a)), 2), round(q * math.sin(math.radians(a)), 2), 0) for i, (q, a) in enumerate([(27.0, 36.0 * k) for k in range(10)] + [(13.0, 72.0 * k + 18) for k in range(5)])])


def profiles():
    e1 = json.loads((G.MASTER / "ng-kano-city.route.json").read_text()); out = [p for p in e1["profiles"] if p["id"] in ("kano_collector", "kano_local", "kano_arterial", "ring_landmark")]; base = next(p for p in out if p["id"] == "kano_arterial")
    out.append(dict(base, id="abuja_avenue", lanesPerDirection=3, laneWidth=3.5, medianWidth=4.0, medianStyle="planter", shoulderWidth=0.6, innerShoulderWidth=0.4, vergeWidth=2.0, sidewalkWidth=2.8, centreLineColor="white"))
    out.append(dict(base, id="abuja_expressway", roadClass="expressway", lanesPerDirection=3, laneWidth=3.6, medianWidth=4.0, medianStyle="planter", shoulderWidth=1.6, innerShoulderWidth=0.5, vergeWidth=2.0, kerbHeight=0.0, kerbPaint="none", sidewalkWidth=0.0, drainWidth=0.0, centreLineColor="white"))
    return out


def build():
    c = City(RID, profiles(), (-7200.0, -3700.0, 4400.0, 3700.0)); c.gaps = []
    # ---- the main drive: in from the airport, past the City Gate and round the north of the stadium, up Constitution Avenue, round the Three Arms Zone, back down Independence Avenue
    M = U([(328350, 998452), (328600, 998602), (328850, 998772), (329080, 998918), (329250, 999032), (329400, 999158), (329520, 999295), (329590, 999440), (329640, 999590), (329730, 999715), (329860, 999790), (330020, 999835), (330380, 999930), (330740, 1000042), (331100, 1000135), (331500, 1000285), (332055, 1000525), (332640, 1000836),
           (333040, 1001085), (333444, 1001336), (333778, 1001555), (334000, 1001690), (334528, 1001990), (334830, 1002190), (335000, 1002310), (335090, 1002400), (335150, 1002550), (335190, 1002750), (335240, 1002925), (335360, 1003060), (335550, 1003178), (335760, 1003255), (336000, 1003268), (336210, 1003212),
           (336400, 1003105), (336550, 1002960), (336660, 1002775), (336718, 1002575), (336722, 1002350), (336675, 1002100), (336560, 1001910), (336400, 1001765), (336225, 1001662), (336050, 1001628), (335850, 1001662), (335690, 1001705), (335560, 1001708), (335400, 1001628),
           (335050, 1001438), (334500, 1001106), (334181, 1000892), (333917, 1000700), (333472, 1000433), (333056, 1000175), (332750, 999990), (332417, 999808), (332050, 999660), (331700, 999520), (331300, 999390)]); hub = P(330850, 999262)
    dx, dz = hub[0] - M[-1][0], hub[1] - M[-1][1]; q = 1 - E.ring_dims(HUB["profile"], HUB["radius"])[1] / math.hypot(dx, dz); M.append((round(M[-1][0] + dx * q, 3), round(M[-1][1] + dz * q, 3)))
    main = c.street(RID, "Airport Road, Constitution Avenue, Three Arms Zone and Independence Avenue", M, "abuja_avenue", main=True); mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]
    a1, a2, a3 = at(330740, 1000042), at(335000, 1002310), at(335480, 1001680); main.stations = (a1, a2, a3)
    main.left = [("avenue", a1, a2 - 60), ("civic", a2 + 60, a3), ("avenue", a3 + 60, 1e6)]; main.right = [("avenue", a1, a2 - 60), ("homes", at(330740, 1000042), at(331500, 1000285)), ("avenue", a3 + 60, 1e6)]
    c.ring("hub", "Independence Avenue roundabout", hub, HUB); c.rings[0]["connect"].append(RID)
    A = lambda i, n, pts, prof, **k: c.street(i, n, U(pts), prof, **k); X, C, D = "abuja_expressway", "kano_collector", "kano_local"; H = dict(left="homes", right="homes"); K = dict(left=["central"], right=["central"]); Q = dict(left="garki", right="garki"); V = dict(left="ministries", right="ministries")
    # ---- the expressways and the parkway
    A("azikiwe", "Nnamdi Azikiwe Expressway", [(331440, 1004500), (331170, 1004290), (330830, 1004070), (330447, 1003842), (330079, 1003579), (329895, 1003263), (329816, 1002790), (329921, 1002263), (330026, 1001632), (330053, 1001000), (330184, 1000369), (330380, 999960), (330660, 999540), (330850, 999262), (331030, 999000), (331237, 998800), (331658, 998527), (332184, 998211), (332658, 997842)], X, left=["civic", "garki"], right=["garki"])
    A("south_arm", "road round the stadium", [(330850, 999262), (330400, 999150), (330160, 999075), (330000, 999050), (329830, 999040), (329620, 999015), (329460, 999005), (329375, 999042), (329330, 999095)], "kano_arterial")
    A("east_x", "eastern expressway", [(335079, 997632), (335553, 998526), (335800, 999300), (336050, 999700), (336350, 1000100), (336700, 1000400), (337050, 1000650), (337300, 1000800), (337525, 1001050), (337700, 1001425), (337825, 1001875), (337862, 1002325), (337825, 1002775), (337725, 1003125), (337575, 1003500)], X, left="homes", right="homes")
    A("parkway", "southern parkway", [(331031, 998998), (331095, 999048), (331230, 999040), (331420, 998990), (331760, 999080), (332100, 999240), (332700, 999560), (333300, 999890), (333700, 1000090), (333960, 1000270), (334300, 1000515), (334625, 1000700), (335000, 1000975), (335300, 1001125), (335600, 1001262), (336000, 1001300), (336300, 1001225), (336550, 1001100), (336800, 1000925), (337300, 1000800)], "kano_arterial", left=["central", "homes"], right=["garki", "homes"])
    A("north_pk", "northern parkway", [(330447, 1003842), (330816, 1003474), (331132, 1003158), (331447, 1002974), (331974, 1002868), (332605, 1002763), (333026, 1002711), (333395, 1002800), (333640, 1002900), (333990, 1003010)], "kano_arterial", left="homes", right=["garki", "homes"])
    # ---- the cross streets of the Central Area
    A("shagari", "Shehu Shagari Way", [(334600, 1003050), (334625, 1002900), (334712, 1002750), (334900, 1002450), (335000, 1002300), (335175, 1002000), (335400, 1001650), (335600, 1001325), (335800, 1000975), (336000, 1000675), (336200, 1000375), (336350, 1000100)], "kano_arterial", **V)
    A("c2", "cross street", [(333690, 1003700), (333800, 1003420), (333917, 1003183), (334083, 1002850), (334278, 1002517), (334514, 1002156), (334778, 1001767), (335000, 1001406), (335236, 1001017), (335389, 1000767), (335500, 1000461), (335500, 999989), (335480, 999650), (335560, 999420), (335740, 999180)], C, left=["ministries", "central", "garki"], right=["ministries", "central", "garki"])
    A("c3", "cross street", [(333417, 1002378), (333639, 1002140), (333800, 1001930), (333944, 1001690), (334167, 1001330), (334361, 1001044), (334556, 1000767), (334750, 1000489), (334875, 1000267), (334885, 1000000), (334870, 999720), (334850, 999460)], C, left=["ministries", "central", "garki"], right=["ministries", "central", "garki"])
    A("c3b", "cross street", [(333800, 1002640), (333880, 1002400), (333980, 1002160), (334200, 1001760), (334300, 1001580), (334500, 1001300), (334640, 1001100)], C, **K)
    A("c4", "cross street", [(332820, 1002200), (332833, 1002128), (333056, 1001822), (333250, 1001530), (333444, 1001239), (333722, 1000790), (333917, 1000480), (334083, 1000200), (334180, 999980), (334360, 999720)], C, left=["central", "garki"], right=["central", "garki"])
    A("k77", "cross street", [(333700, 1001500), (333880, 1001300), (334060, 1001080), (334181, 1000892)], D, **K)
    A("c6", "cross street", [(332990, 1001060), (333222, 1000700), (333420, 1000400), (333580, 1000060), (333800, 999700), (334020, 999380), (334300, 999060), (334420, 998960)], C, left=["central", "garki"], right=["central", "garki"])
    A("c5", "cross street", [(330053, 1001150), (330500, 1001200), (331100, 1001270), (331600, 1001275), (331900, 1001260), (332200, 1001230), (332380, 1001180), (332500, 1001060), (332640, 1000836), (332850, 1000540), (333056, 1000175), (333278, 999850), (333420, 999540)], C, left=["central", "garki"], right=["central", "garki"])
    A("w1", "cross street", [(332055, 1000525), (332230, 1000160), (332417, 999808), (332560, 999480)], C, **K)
    A("w2", "cross street", [(331500, 1000285), (331640, 999900), (331760, 999545), (331880, 999130)], C, **K)
    A("w3", "cross street", [(330950, 1000095), (331080, 999720), (331220, 999362), (331330, 998980)], C, **K)
    A("mid", "street between the avenues", [(331080, 999740), (331640, 999925), (332230, 1000180), (332850, 1000540), (333200, 1000700), (333560, 1001000), (333970, 1001190), (334190, 1001290), (334440, 1001395), (334850, 1001655), (335190, 1001975)], C, **K)
    A("north_st", "street behind Constitution Avenue", [(333250, 1001530), (333500, 1001720), (333800, 1001900), (334100, 1002020), (334330, 1002130), (334514, 1002230)], D, **K)
    A("assembly_way", "road to the National Assembly", [(335190, 1001990), (335400, 1002088), (335700, 1002265), (336000, 1002420), (336250, 1002330), (336450, 1002190), (336690, 1002130)], C)
    A("villa_link", "road to the lake", [(336720, 1002560), (337000, 1002525), (337425, 1002450), (337850, 1002350)], C, **H)
    # ---- Garki
    A("ga", "Garki street", [(331760, 998465), (331840, 998600), (332000, 998720), (332200, 998840), (332580, 999040), (333000, 999240), (333300, 999400), (333600, 999560), (333820, 999680)], C, **Q)
    A("gb", "Garki street", [(334360, 999720), (334620, 999830), (334880, 999960), (335200, 1000060), (335500, 1000150), (335760, 1000330), (336050, 1000600)], C, **Q)
    A("south_art", "southern arterial", [(332630, 997865), (333000, 998090), (333300, 998340), (333420, 998460), (333700, 998570), (334100, 998680), (334300, 998840), (334420, 999000), (334500, 999220), (334700, 999560), (334870, 999680), (335040, 999800), (335190, 999950), (335240, 1000200), (335180, 1000400), (335060, 1000520), (334930, 1000565), (334820, 1000548), (334745, 1000495)], "kano_arterial", **Q)
    A("gc", "Garki street", [(332700, 999560), (332790, 999380), (332880, 999190)], D, **Q); A("gd", "Garki street", [(332100, 999240), (332250, 999060), (332360, 998930)], D, **Q)
    A("ge", "Garki street", [(332580, 999040), (332700, 998700), (332760, 998300), (332830, 997990)], C, **Q); A("gf", "Garki street", [(333300, 999400), (333440, 999050), (333520, 998760), (333560, 998520)], C, **Q)
    A("gg", "Garki street", [(332720, 998620), (333100, 998720), (333500, 998860), (333850, 998990), (334180, 999190)], C, **Q); A("gh", "Garki street", [(334855, 999520), (335100, 999470), (335300, 999480), (335530, 999510)], D, **Q)
    # ---- Wuse and the edge of Maitama
    A("wa", "Wuse street", [(329990, 1002560), (330560, 1002720), (331070, 1002690), (331700, 1002470), (332000, 1002320), (332300, 1002220), (332820, 1002210), (333100, 1002330), (333417, 1002378)], C, **Q)
    A("wb", "Wuse street", [(331700, 1001265), (331660, 1001700), (331700, 1002000), (331740, 1002450), (331800, 1002900)], C, **Q); A("wc", "Wuse street", [(330030, 1001700), (330560, 1001800), (331080, 1001850), (331680, 1001850), (332300, 1001900), (332900, 1002010)], C, **Q)
    A("we", "Wuse street", [(331100, 1001270), (331080, 1001850), (331060, 1002300), (331070, 1002690), (331100, 1003190)], C, **Q); A("wd", "Wuse street", [(330500, 1001200), (330540, 1001800), (330560, 1002300), (330560, 1002720), (330560, 1003520), (330640, 1003650)], C, **Q)
    A("wy", "Wuse street", [(330000, 1002130), (330550, 1002240), (331065, 1002250), (331715, 1002150)], D, **Q)
    A("wz", "Wuse street", [(332250, 1001920), (332280, 1002210), (332420, 1002780)], D, **Q)
    A("ma", "Maitama street", [(331300, 1003080), (331500, 1003480), (332100, 1003620), (332700, 1003660), (333300, 1003620), (333520, 1003570), (333740, 1003580)], C, **H); A("md", "Maitama street", [(333917, 1003183), (334250, 1003150), (334600, 1003050)], C, **H); A("mb", "Maitama street", [(332600, 1002765), (332660, 1003200), (332700, 1003660)], D, **H); A("mc", "Maitama street", [(333395, 1002820), (333330, 1003200), (333300, 1003620)], D, **H)
    # ---- Asokoro, between the ring and the parkway, and east of Garki
    A("aa", "Asokoro street", [(336050, 1001300), (336100, 1000950), (336110, 1000710), (336020, 1000640)], D, **H); A("ab", "Asokoro street", [(335800, 1000980), (336100, 1000960), (336450, 1000900), (336640, 1000660), (336800, 1000470)], D, **H); A("ac", "Asokoro street", [(336580, 1001900), (336800, 1001600), (336850, 1001300), (336700, 1001010)], C, **H)
    A("ad", "Asokoro street", [(336830, 1001450), (337200, 1001450), (337700, 1001430)], D, **H)
    c.network(); c.close_roads()
    # ---- ground that is kept open: the stadium, the gate's lawn, Eagle Square, the Assembly's forecourt
    import numpy as np
    def disc(xz, r): t = np.arange(-r, r, 1.5); gx, gz = np.meshgrid(t, t); k = gx ** 2 + gz ** 2 < r * r; c._mark(xz[0] + gx[k], xz[1] + gz[k], 4)
    disc(STADIUM, 185.0); disc(GATE, 60.0); disc(P(330440, 999530), 80.0)
    for x0, z0, x1, z1 in ((335270, 1001830, 335395, 1001960), (336060, 1002440, 336420, 1002800)): a, b = P(x0, z0), P(x1, z1); c.reserve((*a, *b))
    lm = lambda prop, street, e, n, side, back, tag, **k: c.landmark(prop, *SIZE[prop], street, P(e, n), side, back, tag, **k)
    lm("lmk_abuja_national_mosque_a", RID, 334085, 1001745, -1, 8.0, "national_mosque"); lm("lmk_abuja_christian_centre_a", RID, 334480, 1001090, -1, 9.0, "christian_centre"); lm("lmk_abuja_millennium_tower_a", "mid", 334330, 1001345, -1, 7.0, "millennium_tower")
    lm("abuja_tower_quad_a", RID, 333610, 1001440, -1, 12.0, "quad_towers"); lm("lagos_tower_luxe_a", RID, 332300, 1000650, -1, 10.0, "tower_luxe"); lm("lagos_tower_blue_a", RID, 332900, 1001000, 1, 10.0, "tower_blue")
    for k, (street, e, n, side) in enumerate((("we", 331070, 1002490, 1), ("we", 331070, 1002490, -1), ("wa", 330820, 1002710, -1))): c.landmark("kano_market_neighbourhood_a", 40.44, 30.58, street, P(e, n), side, 5.0, "wuse_market_%d" % k)      # Wuse Market, Abuja's best known: three halls where its streets meet (interpretation)
    c.fabric(STYLES); c.infill(STYLES, "garki")
    return c, main


HILLS = [  # the granite round the city: middle, height above the ground, half widths, turn, how bald (heights: Aso Rock 400 m from the published figure, the others estimated)
    ("aso_rock", (339118, 1004389), 410.0, 640.0, 470.0, 28.0, 1.0, 7), ("aso_foot", (339120, 1004620), 175.0, 1050.0, 900.0, -30.0, 0.7, 13), ("aso_north", (338800, 1004960), 235.0, 620.0, 430.0, 62.0, 0.95, 19), ("aso_east", (340650, 1004050), 250.0, 760.0, 560.0, -20.0, 0.95, 11), ("aso_shoulder", (340000, 1005400), 210.0, 1300.0, 800.0, 25.0, 0.45, 17), ("asokoro_ridge", (341400, 1001500), 170.0, 900.0, 1700.0, 8.0, 0.35, 23),
    ("katampe", (331900, 1006700), 160.0, 900.0, 600.0, 30.0, 0.55, 29), ("north_hills", (335800, 1008600), 230.0, 2200.0, 900.0, -8.0, 0.4, 31), ("north_east", (343500, 1007400), 330.0, 1900.0, 1300.0, 18.0, 0.7, 37), ("east_hills", (345200, 1002300), 300.0, 1400.0, 2400.0, 0.0, 0.5, 41),
    ("guzape", (338600, 998300), 120.0, 700.0, 520.0, 15.0, 0.6, 43), ("stadium_hill", (329300, 1000420), 45.0, 210.0, 170.0, 30.0, 0.5, 47), ("south_hills", (331500, 993300), 190.0, 2600.0, 900.0, 6.0, 0.35, 53), ("west_hills", (324200, 1003800), 210.0, 1200.0, 2300.0, -14.0, 0.45, 59)]
DOME = dict(aso_rock=1.0, aso_north=0.6, katampe=0.35, guzape=0.35)        # the great bare rocks: rounded tops, nearly upright streaked faces (from photographs of Aso Rock seen from the west)
ZONES = [("maitama", (-1300, 2750, 2000, 5200), 74.0, 0.6, ["kano_duplex_a", "aro_villa_2storey_hip_a"] * 3 + ["kano_midrise_apartments_a", "lagos_tower_luxe_a"]), ("wuse", (-4100, 2900, -1300, 4600), 72.0, 0.62, ["kano_midrise_apartments_a", "kano_duplex_a"] * 3 + ["lagos_office_mid_a", "lagos_office_mid_b"]),
         ("wuye", (-7600, -400, -4300, 3600), 78.0, 0.5, ["kano_midrise_apartments_a", "kano_duplex_a", "aro_villa_2storey_hip_a"] * 2 + ["lagos_office_mid_a"]), ("garki south", (-2400, -5200, 1300, -3150), 72.0, 0.6, ["kano_midrise_apartments_a", "kano_duplex_a"] * 3 + ["lagos_office_mid_a", "lagos_tower_flats_a"]),
         ("asokoro", (2600, -3000, 5600, 900), 78.0, 0.55, ["kano_duplex_a", "aro_villa_2storey_hip_a"] * 3 + ["kano_midrise_apartments_a"])]


def front(x, d):
    """A point of the Assembly's grounds: x metres to the right as one looks out of its front door, d metres before the middle of the building."""
    a = math.radians(208.0); return ASSEMBLY[0] + d * math.sin(a) + x * math.cos(a), ASSEMBLY[1] + d * math.cos(a) - x * math.sin(a)


def assembly_grounds(c):
    """The lawns, flags and railings before the National Assembly (its real front is a wide mown lawn with a straight walk, from photographs)."""
    out = [("abuja_flags_a", *front(s * 26.0, 47.0), 208.0) for s in (-1, 1)] + [("kaduna_lawn_a", *front(s * x, d), 208.0) for s in (-1, 1) for x in (17.6, 38.4, 59.2) for d in (77.5, 92.5)]
    out += [("abuja_hedge_beds_a", *front(s * 8.2, d), 208.0 - 90.0 * s) for s in (-1, 1) for d in (77.0, 92.0)]
    done = [free(c, "grounds_%d" % k, prop, xz, yaw) for k, (prop, xz, yaw) in enumerate((q[0], (q[1], q[2]), q[3]) for q in out)]
    road, s0, d, side, _ = beside(c, front(0.0, 100.0)); st = next(q for q in c.streets if q.id == road); h = c.prof["kano_collector"]; half = h["laneWidth"] + h["shoulderWidth"] + h["drainWidth"] + h["vergeWidth"] + h["sidewalkWidth"]
    for s in (-1, 1):       # the railings follow the road, with a gate 18 m wide at the walk
        for k in range(6): done.append(dict(id="grounds_rail_%s%d" % ("lr"[s > 0], k), prop="kaduna_railing_a", text="", corridor=road, s=round(s0 + s * (15.1 + 12.08 * k), 2), lateral=round(side * (half + 7.0), 2), yawDeg=-90.0 * side, scale=1.0))
    return done


def backdrop(c, hills):
    """The districts beyond the last street of this map, as distant buildings only."""
    import numpy as np
    rnd = random.Random(20261224); out = {}; pts = np.array([(x, z) for st in c.streets for x, z in zip(st.curve.x[::6], st.curve.z[::6])])
    for name, (x0, z0, x1, z1), step, share, props in ZONES:
        for i in range(int((x1 - x0) / step)):
            for j in range(int((z1 - z0) / step)):
                x, z = x0 + (i + 0.5) * step + rnd.uniform(-0.3, 0.3) * step, z0 + (j + 0.5) * step + rnd.uniform(-0.3, 0.3) * step; ok = rnd.random() < share; prop = rnd.choice(props); yaw = rnd.choice((0, 90, 180, 270)) + 28 + rnd.uniform(-6, 6)
                if ok and np.hypot(pts[:, 0] - x, pts[:, 1] - z).min() > 150.0 and all(math.hypot(h["x"] - x, h["z"] - z) > max(h["radiusX"], h["radiusZ"]) * 1.1 for h in hills): out.setdefault(prop, []).extend([round(x, 1), Y, round(z, 1), round(yaw)])
    return [dict(prop=k, beyond=True, at=v) for k, v in sorted(out.items())]


def route(c, main):
    mc = main.curve; r = E.fix_meta(E.base_route(RID, "Abuja: City Gate, Central Area and the Three Arms Zone",
        "ABUJA. Airport Road with the City Gate and the National Stadium, Constitution Avenue, the Three Arms Zone ring road, Independence Avenue, Shehu Shagari Way and the streets of the Central Area, Garki and the edge of Wuse, true to scale and position (read from a free Sentinel-2 picture); smaller streets are simplified, the ground is near-flat, the hills round the city are pictures only. Landmarks are interpretations from photographs. Not a survey.",
        7331, dict(E.TERRAIN, hillAmplitude=0.35, materialByZone="garden")))
    r["meta"].update({"from": "Airport Road", "to": "Independence Avenue", "status": "planned", "worldMapRouteId": "abuja-lokoja", "realRoadKm": round(mc.length / 1000, 1), "gameLengthKm": round(mc.length / 1000, 2), "networkKm": round(sum(s.curve.length for s in c.streets) / 1000, 1),
                      "elevationSource": "design (near-flat ground)", "notes": "docs/ABUJA_CITY.md. " + SOURCE})
    r["profiles"] = list(c.prof.values()); r["controlPoints"] = [dict(id="m_%d" % i, x=x, z=z, elevation=Y, zone="urban", surface="good", profile="abuja_avenue") for i, (x, z) in enumerate(main.pts)]
    r["roads"] = c.roads(); r["rings"] = c.ring_specs(); r["frontage"] = c.rules
    keep = {p["id"]: p for p in json.loads((G.MASTER / "ng-kano-city.route.json").read_text())["propRules"]}; tree, shade = "rg_ngn_tree_street_broadleaf_a", "rg_ngn_tree_large_shade_a"
    pr = [dict(keep["lights_arterial_median"], profiles="kano_arterial,abuja_avenue,abuja_expressway"), dict(keep["lights_collector"]), dict(keep["lights_local"]), dict(keep["trees_collector"], hidesView=True, prop=shade, spacingMin=34.0, spacingMax=56.0, side="both", presence=0.7), dict(keep["trees_local_a"], hidesView=True, side="both", presence=0.8),
          dict(keep["trees_arterial"], hidesView=True, prop=tree, profiles="kano_arterial,abuja_avenue", offsetMin=1.0, offsetMax=2.6, spacingMin=17.0, spacingMax=25.0, presence=0.9), dict(keep["trees_arterial"], id="trees_avenue_b", hidesView=True, prop=shade, profiles="abuja_avenue", offsetMin=6.5, offsetMax=8.5, spacingMin=46.0, spacingMax=80.0, presence=0.6),
          dict(keep["trees_expressway"], profiles="abuja_expressway"), dict(keep["cars_parked"], exclusionMargin=0.1, clearOfPoles=True, clearDepth=1.8), dict(keep["shelters_collector"], hidesView=True), dict(keep["shelters_arterial"], profiles="kano_arterial,abuja_avenue"),
          dict(keep["cars_parked"], id="kiosks", prop="lagos_kiosks_a", side="both", profiles="kano_local", exclusionMargin=0.1, clearOfPoles=True, offsetMin=1.15, offsetMax=1.3, spacingMin=60.0, spacingMax=120.0, presence=0.5, clearLength=9.3, clearDepth=2.2),
          dict(keep["cars_parked"], id="taxis", prop="abuja_taxi_rank_a", side="both", profiles="kano_collector", exclusionMargin=0.1, clearOfPoles=True, offsetMin=1.05, offsetMax=1.2, spacingMin=70.0, spacingMax=130.0, presence=0.7, clearLength=15.5, clearDepth=1.9),
          dict(keep["cars_parked"], id="hedges", prop="abuja_hedge_beds_a", side="both", profiles="abuja_avenue,kano_arterial,kano_collector", exclusionMargin=0.3, clearOfPoles=True, offsetMin=3.2, offsetMax=3.5, spacingMin=16.0, spacingMax=30.0, presence=0.85, clearLength=13.0, clearDepth=1.6)]
    r["propRules"] = pr; r["traffic"] = dict(densityScale=0.8, speedLimitScale=1.0, vehicleMix=["saloon_car", "minibus", "saloon_car", "truck"], network=True)
    way = lambda i, n, e, nn: dict(id=i, name=n, kind="district", s=round(mc.nearest(P(e, nn))[0], 1))
    r["waypoints"] = [dict(id="wp_airport_road", name="Airport Road", kind="district", s=0.0), way("wp_gate", "Abuja City Gate", 329400, 999158), way("wp_constitution", "Constitution Avenue", 331500, 1000285), way("wp_three_arms", "Three Arms Zone", 335150, 1002550), way("wp_independence", "Independence Avenue", 335050, 1001438)]
    put = lambda i, prop, xz, yaw: free(c, i, prop, xz, yaw)
    r["props"] = [put("city_gate", "lmk_abuja_city_gate_a", GATE, 62.0), put("assembly", "lmk_abuja_national_assembly_a", ASSEMBLY, 208.0)] + assembly_grounds(c)
    for k in range(12): a = 2 * math.pi * k / 12; r["props"].append(put("stadium_%d" % k, "abuja_stadium_bay_a", (STADIUM[0] + 136.0 * math.sin(a), STADIUM[1] + 136.0 * math.cos(a)), math.degrees(a)))
    r["sites"] = [plate(c, "assembly_court", "Forecourt of the National Assembly", P(336122, 1002474), 208.0, 100.0, 36.0), plate(c, "assembly_walk", "Walk to the National Assembly", front(0.0, 92.0), 208.0, 13.0, 45.0), plate(c, "eagle_square", "Eagle Square", P(335332, 1001895), 238.0, 90.0, 56.0)]
    view = [*(round(v, 1) for v in front(0.0, 96.0)), 78.0]; r["openViews"] = view + [*(round(v, 1) for v in front(0.0, 170.0)), 70.0]        # nothing tall between the road and the dome
    ring = [*r["openViews"]] + [v for q in r["props"] if q["id"] in ("city_gate", "assembly") for v in (*(GATE if q["id"] == "city_gate" else ASSEMBLY), 30.0 if q["id"] == "city_gate" else 52.0)]
    r["greenery"] = dict(kinds=[dict(prop="rg_ngn_tree_large_shade_a", weight=1.0, room=5.0), dict(prop="rg_ngn_tree_street_broadleaf_a", weight=1.2, room=3.5), dict(prop="rg_ngn_tree_street_broadleaf_b", weight=1.0, room=3.0)], perHectare=20.0, patch=190.0, bare=0.33, margin=4.0, keepOff=[*STADIUM, 170.0, *ring])
    r["hills"] = [dict(id=i, x=P(*xz)[0], z=P(*xz)[1], height=h, radiusX=a, radiusZ=b, yawDeg=w, bald=q, seed=s, **({"dome": DOME[i]} if i in DOME else {})) for i, xz, h, a, b, w, q, s in HILLS]
    sky = Path(__file__).parent / "data" / "abuja_skyline.json"; r["skyline"] = (json.loads(sky.read_text()) if sky.is_file() else []) + backdrop(c, r["hills"])
    return r


def beside(c, xz):
    """The street a point of the map is measured from: the nearest one that has the point squarely beside it (the main road only reaches 130 m, so it is not used), its station, the distance to its right and its heading."""
    best = None
    for st in c.streets:
        if st.main: continue
        s, d, side = st.curve.nearest(xz); (x, z), (dx, dz) = st.curve.at(s), st.curve.dir(s); err = math.hypot(x + dz * d * side - xz[0], z - dx * d * side - xz[1])
        if err < 1.0 and (best is None or d < best[2]): best = (st.id, s, d, side, math.degrees(math.atan2(dx, dz)))
    return best


def free(c, i, prop, xz, yaw):
    """A single prop at a point of the map, given to the engine as a station and a distance beside the nearest street."""
    road, s, d, side, head = beside(c, xz); return dict(id=i, prop=prop, text="", corridor=road, s=round(s, 2), lateral=round(d * side, 2), yawDeg=round((yaw - head + 180) % 360 - 180, 1), scale=1.0)


def plate(c, i, name, xz, yaw, w, d, surface="paving", props=()):
    """A paved open space at a point of the map; `yaw` is the way its front looks."""
    road, s, q, side, head = beside(c, xz); return dict(id=i, name=name, corridor=road, s=round(s, 2), lateral=round(q * side, 2), forward=0.0, widthM=w, depthM=d, yawDeg=round((yaw - head + 180) % 360 - 180, 1), surface=surface, kerb="plain", kerbHeight=0.12, heightOffset=0.0, dropRoadKerb=False, entrances=[], marks=[],
                                                        props=[dict(id="%s_%d" % (i, k), prop=a, text="", x=x, z=z, yawDeg=y, scale=1.0) for k, (a, x, z, y) in enumerate(props)])


if __name__ == "__main__":
    sys.exit(LG.save(*build(), route))
