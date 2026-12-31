#!/usr/bin/env python3
"""LAGOS, second district: Lekki Phase 1, the Lekki-Ikoyi Link Bridge, Ikoyi, Falomo Bridge and Victoria Island (docs/LAGOS_CITY.md). Same frame, same rules and same sources as tools/cities/lagos.py: shoreline, bridges and main roads
from a free Sentinel-2 picture (data/lagos_vi_land.json); the street pattern between them is SIMPLIFIED. Run from the repository root:  python3 tools/cities/lagos_vi.py [--check] [--plan file.png]"""
import json, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import citygen as G                                                    # noqa: E402
import lagos as LG                                                     # noqa: E402
from lagos import L, S, SIZE, tower, RBT                               # noqa: E402
from citygen import City, Curve, Y                                            # noqa: E402

RID = "ng-lagos-victoria"; DATA = json.loads((Path(__file__).parent / "data" / "lagos_vi_land.json").read_text()); LINK, FALOMO = 16.5, 17.5
OFFICES = [tower("glass_twin", 0.8), tower("blue", 1.0), tower("black", 0.7), tower("white", 0.9), tower("luxe", 0.7), tower("band", 0.5), L("lagos_office_mid_a", 1.3, "office_a"), L("lagos_office_mid_b", 1.3, "office_b"), L("kano_bank_a", 0.7, "bank"), L("kano_hotel_a", 0.6, "hotel")]
INNER = [L("lagos_office_mid_a", 1.1, "office_a"), L("lagos_office_mid_b", 1.1, "office_b"), L("kano_midrise_apartments_a", 0.8, "apartments"), L("kano_duplex_a", 0.7, "duplex"), L("aro_villa_2storey_hip_a", 0.6, "villa"), tower("flats", 0.5), tower("white", 0.3), L("kano_office_block_a", 0.5, "kano_office"), L("rg_ngn_pharmacy_a", 0.3, "pharmacy")]
IKOYI = [tower("luxe", 1.0), tower("flats", 0.9), tower("white", 0.5), L("kano_midrise_apartments_a", 0.9, "apartments"), L("kano_duplex_a", 1.0, "duplex"), L("aro_villa_2storey_hip_a", 1.0, "villa"), L("lagos_brazilian_house_a", 0.3, "old_house")]
HOMES = [L("kano_duplex_a", 1.5, "duplex"), L("aro_villa_2storey_hip_a", 1.4, "villa"), L("kano_midrise_apartments_a", 0.7, "apartments"), tower("flats", 0.12)]
FRONTS = [L("lagos_office_mid_a", 1.2, "office_a"), L("lagos_office_mid_b", 1.0, "office_b"), L("kano_bank_a", 0.6, "bank"), L("rg_ngn_phone_shops_a", 0.5, "phone_shops"), L("rg_ngn_pharmacy_a", 0.5, "pharmacy"), L("kano_midrise_apartments_a", 0.7, "apartments"), L("kano_duplex_a", 0.6, "duplex")]
STYLES = {"offices": S(OFFICES, (5.0, 9.0), (2.5, 7.0), 160.0, 0.96), "inner": S(INNER, (4.0, 7.0), (2.0, 5.0), 130.0, 0.96, LG.WORSHIP, 3, rows=2), "ikoyi": S(IKOYI, (6.0, 10.0), (4.0, 9.0), 150.0, 0.93, LG.WORSHIP, 4, rows=2), "homes": S(HOMES, (4.0, 6.5), (2.5, 5.0), 120.0, 0.95, LG.WORSHIP, 4, rows=2),
          "fronts": S(FRONTS, (4.0, 7.0), (1.5, 5.0), 140.0, 0.96, LG.WORSHIP[:2], 3)}


def bridged(pts, bridges, every=48.0):
    """The road's points with the bridges' ramps worked into them: each bridge is (foot, top, top, foot, deck height); a ramp eases in and out, so its steepest part stays under the engine's 4 %."""
    c = Curve(pts); q = [[c.nearest(p)[0] for p in b[:4]] + [b[4]] for b in bridges]; marks = [round(a + (b - a) * k / max(1, round((b - a) / every)), 1) for f in q for a, b in ((f[0], f[1]), (f[2], f[3])) for k in range(max(1, round((b - a) / every)) + 1)]
    ss = sorted(marks + [s for s in c.knots if all(abs(s - m) > 32.0 for m in marks)]); e = lambda t: 0.0 if t <= 0 else 1.0 if t >= 1 else t * t * (3 - 2 * t); ys = []
    for s in ss: ys.append(max([Y] + [Y + (h - Y) * min(e((s - a) / (b - a)), e((f - s) / (f - d))) for a, b, d, f, h in q]))
    return [tuple(round(v, 2) for v in c.at(s)) for s in ss], [round(y, 3) for y in ys]


def build():
    c = City(RID, LG.profiles(), (700.0, -4700.0, 9200.0, 900.0))
    M = [(8700, -1262), (8200, -1305), (7900, -1335), (7700, -1350), (7580, -1335), (7500, -1290), (7420, -1240), (7310, -1185), (7200, -1120), (7100, -1060), (6985, -1016), (6900, -1006), (6630, -1030), (6500, -1041), (6330, -1055),
         (6250, -1080), (6200, -1140), (6185, -1240), (6195, -1400), (6215, -1510), (6180, -1600), (6090, -1655), (5960, -1645), (5800, -1550), (5670, -1420), (5550, -1320), (5420, -1285), (5200, -1310), (4950, -1410),
         (4700, -1500), (4400, -1590), (4150, -1645), (3950, -1680), (3820, -1735), (3730, -1825), (3620, -1990), (3500, -2230), (3450, -2350), (3400, -2570), (3385, -2800), (3383, -3200), (3380, -3600), (3376, -3900),
         (3350, -4010), (3270, -4070), (3150, -4084), (2900, -4086), (2600, -4096), (2300, -4110), (2130, -4105), (2010, -4060), (1935, -3970), (1870, -3830), (1800, -3700), (1740, -3500), (1708, -3300), (1700, -3000),
         (1690, -2760), (1640, -2560), (1560, -2420), (1450, -2310), (1350, -2230)]
    P, H = bridged(M, [((7735, -1348), (7430, -1246), (6500, -1041), (6190, -1190), LINK), ((3890, -1705), (3650, -1945), (3485, -2275), (3395, -2610), FALOMO)])
    main = c.street(RID, "Admiralty Way, Link Bridge, Falomo Bridge and Ahmadu Bello Way", P, "lagos_marina", H, main=True)
    a, b = main.curve.nearest((6800, -1015))[0], main.curve.nearest((3500, -2230))[0]; main.left = main.right = [("fronts", 0.0, a), ("homes", 0.0, a), ("ikoyi", a, b), ("offices", b, 1e6), ("inner", b, 1e6)]
    A = lambda *a, **k: c.street(*a, **k); B = dict(left=["offices", "inner"], right=["offices", "inner"]); I = dict(left="inner", right="inner"); K = dict(left="ikoyi", right="ikoyi"); H = dict(left="homes", right="homes"); F = dict(left=["fronts", "homes"], right=["fronts", "homes"])
    # ---- Victoria Island: Ozumba Mbadiwe along the creek, the grid between Akin Adesola and the bar beach
    A("ozumba", "Ozumba Mbadiwe Avenue", [(1980, -2340), (2200, -2470), (2500, -2520), (2850, -2500), (3100, -2410), (3400, -2300), (3520, -2240), (3800, -2200), (4100, -2170), (4300, -2110), (4480, -2070), (4620, -2100), (4800, -2250), (5000, -2400), (5200, -2520), (5500, -2650), (5700, -2680), (6000, -2600), (6300, -2520), (6500, -2400)], "kano_arterial", **B)
    A("odeku", "Adeola Odeku Street", [(1705, -3215), (2050, -3200), (2500, -3180), (2800, -3240), (3050, -3310), (3380, -3340)], "kano_collector", **B)
    A("ademola", "Adetokunbo Ademola Street", [(4120, -2190), (4120, -2500), (4120, -2800), (4180, -3050), (4210, -3200), (4100, -3400), (3980, -3700), (3860, -3850), (3700, -3903), (3376, -3900)], "kano_collector", **B)
    A("ns_e", "street of Victoria Island", [(5200, -2540), (5200, -2800), (5200, -3130), (5200, -3500), (5200, -3780)], "kano_collector", **B)
    A("ew_a", "street of Victoria Island", [(3385, -3130), (3770, -3130), (4200, -3130), (4700, -3130), (5200, -3130)], "kano_collector", **B)
    for k, z in (("b", -2850), ("c", -3440), ("d", -3690)): A("ew_%s" % k, "street of Victoria Island", [(1705, z), (2060, z), (2460, z), (2800, z), (3383, z)], "kano_local", **I)
    A("ew_e", "street of Victoria Island", [(1870, -3900), (2060, -3905), (2460, -3905), (2800, -3905), (3376, -3900)], "kano_local", **I)
    for k, x, top, bot in (("a", 2060, -2400, -4094), ("b", 2460, -2516, -4100), ("c", 2850, -2500, -4087)): A("nsv_%s" % k, "street of Victoria Island", [(x, top), (x, -2850), (x, -3190), (x, -3440), (x, -3690), (x, bot)], "kano_local", **I)
    A("sanusi", "street of Victoria Island", [(3770, -2205), (3770, -2500), (3770, -2770), (3770, -3130), (3770, -3440), (3700, -3700)], "kano_local", **I)
    for k, z in (("f", -2770), ("g", -3440)): A("ew_%s" % k, "street of Victoria Island", [(3385, z), (3770, z), (4115 if z > -3000 else 4090, z), (4700, z), (5200, z)], "kano_local", **I)
    A("ew_h", "street of Victoria Island", [(3980, -3700), (4300, -3690), (4700, -3690), (5200, -3690)], "kano_local", **I)
    A("nsv_d", "street of Victoria Island", [(4700, -2165), (4700, -2500), (4700, -2770), (4700, -3130), (4700, -3440), (4700, -3690)], "kano_local", **I)
    # ---- Ikoyi
    A("rewane", "Alfred Rewane Road", [(4370, 130), (4330, -60), (4240, -300), (4150, -550), (4050, -800), (3960, -1080), (3885, -1300), (3900, -1480), (3925, -1690)], "kano_arterial", **K)
    A("awolowo", "Awolowo Road", [(1500, -160), (1520, -400), (1570, -700), (1640, -1010), (1690, -1250), (1790, -1520), (2000, -1780), (2300, -1900), (2700, -1900), (3000, -1820), (3250, -1690), (3500, -1570), (3900, -1480)], "kano_collector", left=["fronts", "ikoyi"], right=["fronts", "ikoyi"])
    A("osborne", "Osborne Road", [(1190, -300), (1340, -230), (1500, -160), (1800, -60), (2100, 80), (2450, 280), (2800, 430), (3100, 480), (3350, 480), (3600, 430), (3900, 310), (4150, 200), (4370, 130), (4650, 60), (4850, -150), (4950, -420), (5050, -700), (5100, -1000), (5120, -1325)], "kano_arterial", **K)
    A("golf", "road north of the golf course", [(1640, -1010), (1800, -950), (2150, -840), (2500, -850), (2800, -800), (3100, -700), (3400, -720), (3700, -830), (4045, -810)], "kano_collector", **K)
    A("gerrard", "Gerrard Road", [(4050, -800), (4250, -740), (4600, -700), (4950, -800), (5100, -840), (5450, -840), (5800, -760), (6000, -660), (6100, -820), (6150, -1000)], "kano_collector", **K)
    A("bourdillon2", "street of Ikoyi", [(5550, -1310), (5520, -1050), (5450, -840), (5400, -600), (5350, -350), (5330, -100)], "kano_local", **K)
    A("ik_a", "street of Ikoyi", [(2990, 480), (3010, 250), (3090, 0), (3110, -300), (3100, -700)], "kano_local", **K)
    A("ik_b", "street of Ikoyi", [(3900, 310), (3700, 0), (3500, -300), (3400, -720)], "kano_local", **K)
    A("ik_c", "street of Ikoyi", [(3110, -300), (3500, -300), (3850, -420), (4170, -500), (4600, -400), (4940, -400)], "kano_local", **K)
    A("ik_d", "street of Ikoyi", [(4400, -1590), (4420, -1300), (4500, -1000), (4590, -710), (4610, -550), (4600, -400), (4650, 60)], "kano_local", **K)
    A("ik_e", "street of Ikoyi", [(3960, -1080), (4200, -1130), (4470, -1100), (4800, -1050), (5110, -1100), (5530, -1120), (5900, -1150), (6186, -1230)], "kano_local", **K)
    A("ik_f", "street of Ikoyi", [(4940, -400), (5360, -400), (5680, -430), (5790, -560), (5800, -760)], "kano_local", **K)
    A("ik_g", "street of Ikoyi", [(5960, -1645), (6000, -1850), (5850, -2050), (5600, -2130), (5350, -2000), (5150, -1750), (4950, -1410)], "kano_local", **K)
    # ---- Lekki Phase 1
    A("lekki_x", "Fola Osibo and the canal road", [(6530, -2450), (6980, -2450), (7500, -2455), (8000, -2455), (8500, -2455)], "kano_arterial", **F)
    A("lk_ns_g", "street of Lekki Phase 1", [(8500, -1280), (8500, -1600), (8500, -1860), (8500, -2160), (8500, -2452)], "kano_local", **H)
    A("lk_ns_e", "street of Lekki Phase 1", [(8000, -1325), (8000, -1600), (8000, -1860), (8000, -2160), (8000, -2452)], "kano_collector", **H)
    A("admiralty", "Admiralty Road", [(6500, -2400), (6660, -2370), (6735, -2120), (6735, -1880), (6795, -1710), (6965, -1590), (7230, -1490), (7500, -1470), (7750, -1465), (8000, -1460)], "kano_collector", **F)
    for k, z in (("a", -1860), ("b", -2160)): A("lk_ew_%s" % k, "street of Lekki Phase 1", [(6737, z), (7000, z), (7500, z), (8000, z), (8500, z)], "kano_local", **H)
    A("lk_ew_c", "street of Lekki Phase 1", [(7250, -1600), (7500, -1600), (8000, -1600), (8500, -1600)], "kano_local", **H)
    for k, x, top in (("a", 7000, -1560), ("b", 7250, -1490), ("c", 7500, -1470), ("d", 7750, -1348), ("f", 8250, -1300)): A("lk_ns_%s" % k, "street of Lekki Phase 1", [(x, top), (x, -1600 if x > 7100 else -1700), (x, -1860), (x, -2160), (x, -2452)], "kano_local" if x != 7500 else "kano_collector", **H)
    c.no_ring = ("ik_c",); c.network(); c.water(DATA["rings"]); c.close_roads()
    c.landmark("rg_ngs_church_hall_a", *SIZE["rg_ngs_church_hall_a"], "lekki_x", (7700, -2455), 1, 6.0, "church_hall"); c.landmark("rg_ngs_church_parish_a", *SIZE["rg_ngs_church_parish_a"], "awolowo", (2600, -1900), -1, 5.0, "church_parish")
    c.landmark("lagos_tower_glass_twin_a", *SIZE["lagos_tower_glass_twin_a"], "odeku", (2300, -3190), 1, 6.0, "tower_glass"); c.landmark("lagos_tower_luxe_a", *SIZE["lagos_tower_luxe_a"], "bourdillon2", (5500, -950), 1, 6.0, "tower_luxe")
    c.reserve((2700, -1330, 3650, -900))                                                               # the golf course and the park beside it: green ground
    c.fabric(STYLES); c.infill(STYLES, "homes"); return c, main


ZONES = [("eko atlantic", (1500, -4950, 5200, -4250), 150.0, 0.5, LG.T("luxe", "glass_twin", "blue", "white")), ("lagos island", (-1300, -1900, 1500, 300), 85.0, 0.75, LG.T("rib", "band", "black", "blue", "white", "old") + ["lagos_office_mid_a", "lagos_tenement_a", "lagos_tenement_d"] * 3),
         ("oniru", (4900, -4000, 8900, -2700), 95.0, 0.5, ["lagos_office_mid_a", "lagos_office_mid_b", "lagos_tower_flats_a", "lagos_tower_luxe_a"]), ("banana island", (5400, -900, 9000, 900), 100.0, 0.4, LG.T("luxe", "flats") + ["lagos_office_mid_a"] * 2),
         ("lekki east", (8750, -4200, 10300, 1200), 100.0, 0.5, ["lagos_office_mid_a", "lagos_office_mid_b", "lagos_tower_flats_a"])]


def route(c, main):
    mc = main.curve; at = lambda p: mc.nearest(p)[0]
    def up(a, b):                                                                                       # the deck begins and ends where it stands 1.6 m above the ground
        s, e = at(a), at(b)
        while mc.height(s) < Y + 1.6: s += 2.0
        while mc.height(e) < Y + 1.6: e -= 2.0
        return s, e
    way = lambda i, n, p: dict(id=i, name=n, kind="district", s=round(at(p), 1)); link, fal = up((7735, -1348), (6190, -1190)), up((3890, -1705), (3395, -2610)); high = lambda a, b: [g for g in c.gaps if a < g["from"] < b]
    r = LG.finish(c, main, "Lagos: Lekki, the Link Bridge, Ikoyi and Victoria Island",
        "LAGOS, second district. Admiralty Way in Lekki Phase 1, the Lekki-Ikoyi Link Bridge, Ikoyi, Falomo Bridge, Akin Adesola Street and Ahmadu Bello Way on Victoria Island, true to scale and position (shoreline, bridges and main roads from a free Sentinel-2 picture); the street pattern between them is simplified. Landmarks are interpretations from photographs. Not a survey.", 7322,
        {"from": "Lekki Phase 1", "to": "Victoria Island", "status": "planned", "worldMapRouteId": "lagos-ibadan", "realRoadKm": 12.6, "gameLengthKm": round(mc.length / 1000, 2), "networkKm": round(sum(s.curve.length for s in c.streets) / 1000, 1), "elevationSource": "design (near-flat ground, bridge decks estimated)", "notes": "docs/LAGOS_CITY.md. " + DATA["source"]},
        DATA, "lagos_vi_skyline.json", lambda s: "lagos_bridge" if link[0] - 30 < s < link[1] or fal[0] - 25 < s < fal[1] + 25 else "lagos_marina", lambda s: "urban",
        [dict(id=i, name=n, startS=round(a, 1), endS=round(b, 1), valleyDepth=0.0, deckThickness=1.6, pierSpacing=36.0, pierGaps=high(a, b), overRoad=True) for i, n, (a, b) in (("link", "Lekki-Ikoyi Link Bridge", link), ("falomo", "Falomo Bridge", fal))],
        [dict(id="wp_lekki", name="Lekki Phase 1", kind="district", s=0.0), way("wp_link", "Lekki-Ikoyi Link Bridge", (6850, -1012)), way("wp_ikoyi", "Ikoyi", (5200, -1310)), way("wp_vi", "Victoria Island", (3383, -3200)), way("wp_abw", "Ahmadu Bello Way", (1700, -3000))], ZONES)
    t = at((6765, -1018)); put = lambda i, prop, s, lat, yaw: dict(id=i, prop=prop, text="", corridor="", s=round(s, 1), lateral=lat, yawDeg=yaw, scale=1.0)          # the Link Bridge's tower: a leg each side, the stays fore and aft (lagos_kit/bridge.py)
    kano = {p["id"]: p for p in json.loads((G.MASTER / "ng-kano-city.route.json").read_text())["propRules"]}; r["propRules"] += [dict(kano["trees_local_a"], presence=0.85, side="both"), dict(kano["trees_local_b"], presence=0.6)]      # Ikoyi and Lekki are green
    r["props"] = [put("link_leg_r", "lmk_lagos_link_tower_a", t, 23.0, -90.0), put("link_leg_l", "lmk_lagos_link_tower_a", t, -23.0, 90.0)] + [put("link_%s_%s" % (n, w), "lmk_lagos_link_stays_%s_a" % n, t + k * d, 0.0, y) for n, d in (("near", 28.0), ("far", 84.15)) for w, k, y in (("on", 1, 0.0), ("back", -1, 180.0))]
    return r


if __name__ == "__main__":
    sys.exit(LG.save(*build(), route))
