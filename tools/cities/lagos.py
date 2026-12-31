#!/usr/bin/env python3
"""LAGOS: the Third Mainland Bridge, Ring Road, the Marina and Lagos Island (phase 1; docs/LAGOS_CITY.md). True positions and true scale: the shoreline, the bridges, the Ring Road and the Marina are taken from a free Sentinel-2
picture (tools/cities/data/lagos_land.json), the street pattern inside the island is SIMPLIFIED (main streets where they are, the tight lanes between them left out) and minor streets carry no names.
Buildings: this city's own kit (tools/blender/lagos_kit) with Kano's kit filling in where it fits. Run from the repository root:  python3 tools/cities/lagos.py [--check] [--plan file.png]"""
import json, math, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import citygen as G                                                    # noqa: E402
from citygen import E, City, Curve, offset, Y                          # noqa: E402
import make_city_routes as K                                           # noqa: E402  Kano's building sizes and mixes

RID = "ng-lagos-island"; DATA = json.loads((Path(__file__).parent / "data" / "lagos_land.json").read_text()); KIT = json.loads((Path(__file__).parent / "data" / "lagos_kit_catalog.json").read_text())
EXT = Path(__file__).parent / "data" / "outside_catalog.json"                                   # models from outside the game (tools/blender/outside_kit)
SIZE = {p["id"]: (p["widthM"], p["depthM"]) for p in KIT["props"] + (json.loads(EXT.read_text())["props"] if EXT.is_file() else [])}; WATER_Y = 7.4; OBALENDE = (1755.0, -215.0); DECK = 17.5


def L(prop, weight, tag, w=None, d=None):
    if prop in SIZE: a, b = SIZE[prop]
    else: a, b = K.D[prop][0], K.D[prop][1]
    return dict(prop=prop, weight=weight, widthM=round(w or a, 2), depthM=round(d or b, 2), tag=tag)


def tower(n, w): return L("lagos_tower_%s_a" % n, w, "tower_" + n)


TEN = [L("lagos_tenement_%s" % c, w, "tenement_" + c) for c, w in zip("abcdef", (1.2, 1.0, 1.1, 1.0, 1.0, 1.1))]
MARINA = [tower("rib", 1.0), tower("band", 1.0), tower("black", 0.8), tower("blue", 0.8), tower("white", 0.8), tower("old", 0.9), tower("crate", 0.6), tower("glass_twin", 0.4), L("lagos_office_mid_a", 0.8, "office_a"), L("lagos_office_mid_b", 0.9, "office_b"), L("kano_bank_a", 0.4, "bank")]
BROAD = [L("lagos_office_mid_a", 1.3, "office_a"), L("lagos_office_mid_b", 1.3, "office_b"), tower("rib", 0.4), tower("old", 0.6), tower("band", 0.4), tower("crate", 0.4), tower("white", 0.3), L("lagos_market_house_a", 0.6, "market_house"), L("lagos_tenement_b", 0.6, "tenement_b"),
         L("lagos_tenement_d", 0.6, "tenement_d"), L("kano_office_block_a", 0.5, "kano_office"), L("kano_hotel_a", 0.3, "hotel")]
STREET_WORSHIP = [L("rg_ngs_chapel_a", 0.35, "chapel"), L("rg_ngn_mosque_small_b", 0.22, "mosque_small"), L("rg_ngs_church_parish_a", 0.12, "church_parish")]
OLD = TEN + STREET_WORSHIP[:2] + [L("lagos_brazilian_house_a", 0.5, "brazilian"), L("lagos_market_house_a", 0.3, "market_house"), L("rg_ngn_shop_row_roadside_a", 0.3, "shop_row")]
OLDMIX = TEN + STREET_WORSHIP + [L("lagos_brazilian_house_a", 0.7, "brazilian"), L("lagos_office_mid_a", 0.4, "office_a"), tower("flats", 0.35), L("kano_midrise_apartments_a", 0.4, "apartments"), L("rg_ngn_pharmacy_a", 0.3, "pharmacy"), L("rg_ngn_phone_shops_a", 0.3, "phone_shops")]
FLATS = [tower("flats", 1.0), tower("luxe", 0.5), L("kano_midrise_apartments_a", 0.8, "apartments"), L("lagos_office_mid_a", 0.5, "office_a"), L("kano_duplex_a", 0.6, "duplex"), L("aro_villa_2storey_hip_a", 0.5, "villa"), L("lagos_tenement_c", 0.6, "tenement_c"), L("lagos_tenement_e", 0.6, "tenement_e")]
WORSHIP = [L("rg_ngs_chapel_a", 1.2, "chapel"), L("rg_ngs_church_parish_a", 0.7, "church_parish"), L("rg_ngn_mosque_small_a", 0.9, "mosque_small"), L("rg_ngn_mosque_small_b", 0.9, "mosque_small"), L("rg_ngn_mosque_medium_a", 0.4, "mosque_medium")]
CIVIC = [L("kano_government_offices_a", 0.8, "government"), L("kano_school_a", 0.8, "school"), L("kano_hospital_general_a", 0.5, "hospital"), tower("flats", 0.7), tower("crate", 0.5), L("rg_ngs_church_hall_a", 0.5, "church_hall"), L("kano_midrise_apartments_a", 0.7, "apartments"), tower("luxe", 0.4), L("kano_hotel_a", 0.4, "hotel")]
S = lambda mix, setback, gap, block, presence, anchors=None, every=0, **k: dict(fixed=True, mix=mix, setback=setback, gap=gap, block=block, presence=presence, anchors=anchors, every=every, **k)
STYLES = {
    "marina": S(MARINA, (4.0, 9.0), (2.0, 7.0), 170.0, 0.97), "broad": S(BROAD, (3.0, 5.5), (0.6, 3.0), 150.0, 0.97), "old": S(OLD, (2.6, 3.4), (0.3, 1.6), 120.0, 0.98, WORSHIP[:1] + WORSHIP[2:4], 3, rows=2), "oldmix": S(OLDMIX, (2.5, 4.0), (0.5, 2.5), 120.0, 0.97, WORSHIP, 2),
    "tight": S(TEN + [L("lagos_brazilian_house_a", 0.4, "brazilian")], (2.6, 3.2), (0.2, 1.2), 100.0, 0.98, rows=3), "flats": S(FLATS, (4.0, 7.0), (2.0, 6.0), 130.0, 0.95, WORSHIP, 3), "civic": S(CIVIC, (5.0, 9.0), (3.0, 9.0), 170.0, 0.92),
}


def profiles():
    e1 = json.loads((G.MASTER / "ng-kano-city.route.json").read_text()); out = [p for p in e1["profiles"] if p["id"] in ("kano_collector", "kano_local", "kano_arterial", "kano_ramp", "ring_landmark", "ring_large")]
    base = next(p for p in out if p["id"] == "kano_arterial")
    out.append(dict(base, id="lagos_bridge", roadClass="expressway", lanesPerDirection=3, laneWidth=3.5, medianWidth=1.0, medianStyle="jersey", shoulderWidth=1.0, innerShoulderWidth=0.5, vergeWidth=0.6, kerbHeight=0.0, kerbPaint="none", sidewalkWidth=0.0, drainWidth=0.0, centreLineColor="white"))
    out.append(dict(base, id="lagos_marina", roadClass="arterial", lanesPerDirection=3, laneWidth=3.4, medianWidth=1.0, medianStyle="jersey", shoulderWidth=0.7, innerShoulderWidth=0.5, vergeWidth=0.8, kerbHeight=0.14, kerbPaint="black_white", sidewalkWidth=2.6, drainWidth=0.3, centreLineColor="white"))
    out.append(dict(next(p for p in out if p["id"] == "kano_collector"), id="lagos_bridge2", roadClass="arterial", lanesPerDirection=2, laneWidth=3.4, centreLine="double_solid", centreLineColor="yellow", shoulderWidth=0.8, vergeWidth=0.6, kerbHeight=0.0, sidewalkWidth=0.0, drainWidth=0.0))
    out.append(dict(next(p for p in out if p["id"] == "kano_local"), id="lagos_market")); out.append(dict(next(p for p in out if p["id"] == "kano_collector"), id="lagos_market_wide"))      # the market streets: the same road, with traders along the kerb
    return out


RBT = dict(design="landmark", profile="ring_landmark", radius=20.0, apron=0.0, island="paved", splitter=(14.0, 3.0), flare=0.0, mouth=1.8, props=[("p%d" % i, "palm_tree", round(12 * math.cos(math.radians(60 * i)), 2), round(12 * math.sin(math.radians(60 * i)), 2), 0) for i in range(6)])
OBAL = dict(RBT, radius=24.0, island="grass", props=[(q[0], q[1], round(q[2], 2), round(q[3], 2), q[4]) for q in G.RI.island(0, 24.0)])          # Obalende: a fountain with flowers


def build():
    c = City(RID, profiles(), (-2300.0, -2900.0, 3000.0, 6100.0))
    # ---- the main drive: over the Third Mainland Bridge with the skyline ahead, onto the elevated Ring Road round the west end of the island, down to the Marina, past the towers to Obalende
    M = [(1167, 6944), (1333, 5944), (1222, 5278), (833, 4278), (443, 3444), (0, 2778), (-222, 2278), (-300, 2050), (-350, 1600), (-330, 1200), (-300, 960), (-355, 800), (-480, 690), (-640, 610), (-900, 490), (-1150, 370), (-1330, 235), (-1435, 80), (-1475, -110), (-1430, -300), (-1320, -470), (-1150, -640), (-1000, -745),
         (-500, -1070), (0, -1400), (450, -1730), (650, -1870), (850, -1945), (1050, -1925), (1230, -1820), (1370, -1640), (1460, -1400), (1530, -1100), (1590, -800), (1650, -500)]; dx, dz = OBALENDE[0] - 1650, OBALENDE[1] + 500; q = 1 - E.ring_dims(OBAL["profile"], OBAL["radius"])[1] / math.hypot(dx, dz); M.append((round(1650 + dx * q, 3), round(-500 + dz * q, 3)))
    up = lambda x, z: 0
    M = M[1:]; ys = [DECK] * len(M); i0 = M.index((-1150, -640)); 
    for i in range(i0 + 1, len(M)): ys[i] = Y
    ys[i0] = 13.2; ys[i0 - 1] = 16.4
    main = c.street(RID, "Third Mainland Bridge, Ring Road and Marina", M, "lagos_bridge", ys, main=True, left=["civic", "flats", "oldmix"], right=["civic", "flats"])
    mc = main.curve; at = lambda p: mc.nearest(p)[0]; s_down = at((-1000, -745)); main.split = s_down
    # ---- streets, the through ones first
    tinubu = (-330.0, -655.0)
    c.ring("tinubu", "Tinubu Square", tinubu, RBT); c.ring("obalende", "Obalende roundabout", OBALENDE, OBAL); c.rings[1]["connect"].append(RID)
    A = lambda *a, **k: c.street(*a, **k)
    A("carter", "Carter Bridge and Nnamdi Azikiwe Street", [(-1480, 2200), (-1340, 1880), (-1200, 1560), (-1100, 1330), (-985, 1060), (-880, 810), (-800, 620), (-740, 480), (-700, 330), (-690, 170), (-640, -60), (-560, -260), (-460, -450), tinubu], "lagos_bridge2", [13.6, 13.6, 13.6, 13.6, 13.6, 13.0, Y, Y, Y, Y, Y, Y, Y, Y], decks=[(0.5, 1698.0)], left=["broad", "old"], right=["broad", "old"])
    A("kgv", "road past Tafawa Balewa Square", [(860, -1945), (905, -1700), (930, -1400), (930, -1150), (905, -960), (900, -800), (890, -640)], "kano_arterial", left=["civic", "flats"], right=["civic", "flats"])
    b0, b1, bx = at((-960, -770)), at((640, -1870)), at((700, -1900)); shore = offset(mc, b0 + 40, b1, 262.0)
    A("broad", "Broad Street and Adeniji Adele Road", [(915, -1610), (800, -1600)] + [q for q in reversed(shore) if q[0] < 690] + [(-1090, -400), (-1190, -310), (-1265, -190), (-1290, -40), (-1240, 90), (-1090, 260), (-860, 385), (-600, 490), (-300, 560), (50, 545), (400, 470), (700, 350), (950, 215), (1250, 120), (1560, 40), (1700, -60), OBALENDE], "kano_collector", left=["broad", "old", "tight"], right=["broad", "old", "tight"])
    A("marina_in", "Marina", offset(mc, b0 + 95, at((600, -1840)), 62.0) + [(760, -1795), (905, -1770)], "kano_collector", left=["marina", "broad"])
    A("igbosere", "Igbosere Road", [tinubu, (0, -640), (350, -640), (760, -640), (1200, -600), (1640, -560)], "kano_collector", left=["oldmix", "tight"], right=["oldmix", "tight"])
    A("ikoyi_out", "Osborne Road", [OBALENDE, (1900, -110), (2080, 0), (2330, 90), (2640, 120)], "kano_arterial", left=["broad", "tight"], right=["broad", "tight"])               # the way on to Ikoyi and Victoria Island (road_network.json)
    A("idumagbo", "Idumagbo Avenue", [(-1275, -30), (-1130, 10), (-900, 110), (-690, 200), (-380, 290), (0, 300), (380, 230), (800, 60), (1300, -60), (1560, -150), OBALENDE], "lagos_market_wide", left=["old", "tight"], right=["old", "tight"])
    A("tokunbo", "Tokunbo Street", [(-520, -330), (-250, -280), (0, -300), (400, -330), (800, -330), (1250, -340), (1680, -380)], "lagos_market_wide", left=["oldmix", "tight"], right=["old", "tight"])
    A("campbell", "Campbell Street", [(-60, -960), (200, -950), (560, -960), (900, -950), (1570, -930)], "kano_collector", left=["flats", "tight"], right=["flats", "tight"])
    A("force", "Force Road", [(690, -1350), (930, -1330), (1200, -1290), (1490, -1290)], "kano_collector", left="civic", right=["civic", "flats"])
    # streets from the Marina up into the island: the station of the Marina, then where each goes on
    ups = [(-880, [(-880, -230), (-900, 100), (-905, 365)], "l"), (-640, [], "c"), (-400, [tinubu], "c"), (-130, [(60, -900), (20, -640), (-50, -480), (-66, -100), (-56, 555)], "l"), (130, [(345, -960), (350, -640), (344, -100), (354, 485)], "c"),
           (390, [(585, -950), (565, -640), (554, -100), (564, 410)], "l"), (600, [(745, -1335)], "c")]
    for k, (x0, rest, w) in enumerate(ups):
        s = at((x0, -900 - (x0 + 900) * 0.66)); (x, z), d = mc.at(s), mc.dir(s); n = (-d[1], d[0]); p = lambda q: (x + n[0] * q, z + n[1] * q)
        A("up%d" % k, "street up from the Marina", [p(0), p(62), p(162), p(262)] + rest, "lagos_market" if w == "l" else "kano_collector", left=["broad", "oldmix", "tight"], right=["broad", "oldmix", "tight"])
    for nm, x, bot, top in (("b", 150, -640, 530), ("e", 770, -955, 315), ("f", 1020, -625, 190), ("g", 1260, -940, 118)):
        A("ns_%s" % nm, "street of the old town", [(x, bot), (x, -480), (x - 6, -100), (x + 4, top)], "lagos_market", left="tight", right="tight")
    A("isale", "street through Isale Eko", [(-640, 20), (-450, 60), (-250, 40), (50, 0), (420, -60), (800, -130)], "lagos_market", left="tight", right="tight")
    A("moloney", "Moloney Street", [(1210, -1290), (1200, -1100), (1190, -940)], "kano_local", left=["flats", "tight"], right=["flats", "tight"])
    A("balogun", "Balogun Street", [(-1215, -300), (-1080, -250), (-880, -190), (-620, -110)], "lagos_market", left="tight", right="tight")
    A("ereko", "market street", [(-1110, 20), (-1080, -120), (-1050, -260), (-1010, -455)], "lagos_market", left="tight", right="tight")
    c.network(); c.water(DATA["rings"]); c.close_roads(); import blue_line; blue_line.keep_free(c)
    # ---- the landmarks choose their ground first
    c.landmark("lmk_lagos_cathedral_marina_a", *SIZE["lmk_lagos_cathedral_marina_a"], "marina_in", (-215, -1130), -1, 5.0, "cathedral"); c.landmark("lmk_lagos_central_mosque_a", *SIZE["lmk_lagos_central_mosque_a"], "carter", (-600, -150), 1, 4.0, "central_mosque")
    c.landmark("lagos_tower_step_a", *SIZE["lagos_tower_step_a"], "marina_in", (90, -1340), -1, 6.0, "tower_step"); c.landmark("lagos_tower_luxe_a", *SIZE["lagos_tower_luxe_a"], "campbell", (700, -960), 1, 5.0, "tower_luxe")
    c.landmark("rg_ngs_church_hall_a", *SIZE["rg_ngs_church_hall_a"], "igbosere", (1000, -620), -1, 5.0, "church_hall"); c.landmark("rg_ngs_church_parish_a", *SIZE["rg_ngs_church_parish_a"], "tokunbo", (640, -330), -1, 4.0, "church_parish")
    c.reserve((700, -1330, 890, -1000))                                                                 # Tafawa Balewa Square: open ground until its stands and gates are built (phase 2)
    c.fabric(STYLES); c.infill(STYLES, "oldmix")
    return c, main


def route(c, main):
    """This district's own facts; what every district of Lagos shares is in finish()."""
    s1 = main.split; mc = main.curve; e = s1
    while mc.height(e) < Y + 1.6: e -= 2.0
    way = lambda i, n, p: dict(id=i, name=n, kind="district", s=round(mc.nearest(p)[0], 1)); return waterside(finish(c, main, "Lagos: Third Mainland Bridge, Ring Road, the Marina and Lagos Island",
        "LAGOS, phase 1. The southern 3.4 km of the Third Mainland Bridge, the elevated Ring Road, the Marina and the main streets of Lagos Island, true to scale and position (shoreline, bridges and main roads from a free Sentinel-2 picture); the lanes between the main streets are left out and the street pattern is simplified. Landmarks are interpretations from photographs. Not a survey.", 7321,
        {"from": "Third Mainland Bridge", "to": "Lagos Island", "status": "planned", "worldMapRouteId": "lagos-ibadan", "realRoadKm": 11.8, "gameLengthKm": round(mc.length / 1000, 2), "networkKm": round(sum(s.curve.length for s in c.streets) / 1000, 1),
                                          "elevationSource": "design (near-flat island, bridge decks estimated)", "notes": "docs/LAGOS_CITY.md. " + DATA["source"]},
        DATA, "lagos_skyline.json", lambda s: "lagos_bridge" if s < s1 - 1 else "lagos_marina", lambda s: "highway" if s < 3548 else "urban",
        [dict(id="tmb", name="Third Mainland Bridge and the elevated Ring Road", startS=0.5, endS=round(e, 1), valleyDepth=0.0, deckThickness=1.6, pierSpacing=36.0, pierGaps=c.gaps, overRoad=True)],
        [dict(id="wp_tmb", name="Third Mainland Bridge", kind="district", s=1120.0), way("wp_ring", "Ring Road, Lagos Island", (-640, 610)), way("wp_marina", "Marina", (-500, -1070)), way("wp_obalende", "Obalende", (1650, -500))], ZONES), [("", "start", 1000.0), ("carter_0", "start", 560.0)])


def run_on(r, ends):
    """Roads that run on past the place where a player leaves the map (NetCore/RoadEnds.cs): nobody sees where they are cut off. Barriers and a heap of earth close them there."""
    r["runOn"] = []
    for k, (road, end, metres) in enumerate(ends):
        r["runOn"].append(dict(corridor=road, end=end, metres=metres))
        for i, lat in enumerate((-10.5, -6.0, -1.5, 3.0, 7.5)):
            q = dict(id="closed_%d_%d" % (k, i), prop="works_barriers_a", text="", corridor=road, s=34.0, lateral=lat, yawDeg=90.0, scale=1.0); r["props"].append(q)
    return r


def waterside(r, ends):
    """What moves on the water and on the high track as seen from the island: the city railway with its Marina station, the boats of the lagoon, the ships and cranes of the port across the harbour (docs/LAGOS_PORT_AND_RAIL.md)."""
    import apapa, blue_line, harbour
    harbour.vista(r, apapa.PORT, apapa.FLEETS + LAGOON, WATER_Y); blue_line.add(r, WATER_Y, RAIL_CLEAR); return run_on(r, ends)


RAIL_CLEAR = ()
LAGOON = [dict(id="canoes_l", props=["port_boat_canoe_a"], path=[(330, 2300), (520, 2050), (480, 1700), (300, 1450), (120, 1600), (160, 1950)], speed=0.8, count=4), dict(id="ferries_l", props=["port_boat_ferry_a"], path=[(900, 1000), (1300, 1500), (1500, 2600), (1300, 3800), (1000, 3700), (1150, 2600), (950, 1600)], speed=7.0, count=2),
          dict(id="bananas_l", props=["port_boat_banana_a"], path=[(700, 900), (900, 1300), (800, 2000), (900, 2900), (700, 2700), (620, 1900), (600, 1200)], speed=8.0, count=2)]


def finish(c, main, name, about, seed, meta, data, skyline, prof, zone, bridges, waypoints, zones):
    """The route file of one district: the parts every district of Lagos shares."""
    mc = main.curve; r = E.fix_meta(E.base_route(c.id, name, about, seed, dict(E.TERRAIN, hillAmplitude=0.25, materialByZone="coast"))); r["meta"].update(meta)
    r["profiles"] = list(c.prof.values())
    r["controlPoints"] = [dict(id="m_%d" % i, x=x, z=z, elevation=y, zone=zone(s), surface="good", profile=prof(s)) for i, ((x, z), y, s) in enumerate(zip(main.pts, main.ys, mc.knots))]
    r["bridges"] = bridges
    r["roads"] = c.roads(); r["rings"] = c.ring_specs(); r["frontage"] = c.rules
    kano = json.loads((G.MASTER / "ng-kano-city.route.json").read_text())["propRules"]; keep = {p["id"]: p for p in kano}; pr = []
    for k in ("lights_arterial_median", "lights_collector", "lights_local", "trees_arterial", "trees_collector", "cars_parked", "shelters_collector", "lights_ramp"): pr.append(dict(keep[k]))
    pr[4].update(spacingMin=70.0, spacingMax=120.0)
    pr.append(dict(keep["lights_arterial_median"], id="lights_bridge", profiles="lagos_bridge,lagos_marina")); pr.append(dict(keep["lights_collector"], id="lights_bridge2", profiles="lagos_bridge2")); pr.append(dict(keep["trees_arterial"], id="trees_marina", profiles="lagos_marina", spacingMin=16.0, spacingMax=24.0)); pr.append(dict(keep["shelters_arterial"], id="shelters_marina", profiles="lagos_marina"))
    wide = {"kano_local": "kano_local,lagos_market", "kano_collector": "kano_collector,lagos_market_wide"}
    if "lagos_market" in c.prof and any(st.profile.startswith("lagos_market") for st in c.streets):
        for q in pr:
            if q["id"] != "cars_parked": q["profiles"] = wide.get(q["profiles"], q["profiles"])
        for i, prop, side, a, b, n in (("traders_left", "lagos_street_traders_a", "left", 14.0, 30.0, 9.6), ("traders_right", "lagos_street_traders_b", "right", 13.0, 27.0, 7.6)):
            pr.append(dict(keep["cars_parked"], id=i, prop=prop, side=side, profiles="lagos_market,lagos_market_wide", offsetMin=1.25, offsetMax=1.4, spacingMin=a, spacingMax=b, presence=0.72, exclusionMargin=0.1, clearLength=n, clearDepth=2.0, clearOfPoles=True))
        pr.insert(len(pr) - 2, dict(keep["lights_local"], id="power_poles", prop="lagos_power_pole_a", side="right", profiles="lagos_market,lagos_market_wide", offsetMin=0.15, offsetMax=0.25, spacingMin=34.0, spacingMax=42.0, exclusionMargin=0.05))
    for q in pr:
        if q["prop"] == "palm_tree": q["prop"] = "lagos_palm_coconut_a"
    pr.append(dict(next(q for q in pr if q["id"] == "trees_marina"), id="palms_marina_b", prop="lagos_palm_coconut_b", spacingMin=34.0, spacingMax=52.0, presence=0.7))
    park = dict(keep["cars_parked"], exclusionMargin=0.1, clearOfPoles=True)
    pr[pr.index(next(q for q in pr if q["id"] == "cars_parked"))] = dict(park, clearDepth=1.8)
    pr.append(dict(park, id="danfos", prop="lagos_danfo_rank_a", side="both", profiles="kano_collector,lagos_market_wide,kano_arterial", offsetMin=1.1, offsetMax=1.25, spacingMin=34.0, spacingMax=60.0, presence=0.9, clearLength=15.6, clearDepth=2.1))
    pr.append(dict(park, id="kiosks", prop="lagos_kiosks_a", side="both", profiles="kano_local,kano_collector", offsetMin=1.15, offsetMax=1.3, spacingMin=30.0, spacingMax=60.0, presence=0.75, clearLength=9.3, clearDepth=2.2))
    r["propRules"] = pr; r["traffic"] = dict(densityScale=0.9, speedLimitScale=1.0, vehicleMix=["saloon_car", "minibus", "motorcycle", "tricycle_taxi", "truck"], network=True)
    r["waypoints"] = waypoints
    near = [ring for ring in data["rings"] if area(ring) < 0]                                             # clockwise = land; the small inland ponds are left out
    r["water"] = dict(level=WATER_Y, bed=WATER_Y - 5.0, bank=7.0, land=[dict(xz=[v for p in ring for v in p]) for ring in near])
    sky = Path(__file__).parent / "data" / skyline                                         # the tall buildings the game itself places (written by tests' SkylineTool, checked by LagosRouteTests)
    r["skyline"] = (json.loads(sky.read_text()) if sky.is_file() else []) + far_only(c, backdrop(near, zones))
    return r


def far_only(c, sets, reach=150.0):
    """The buildings of the backdrop are drawn all the time in their simplest shape: none may stand near a street of the map itself (2026-12-27: Lagos Island's stood on the roads of the port)."""
    import numpy as np
    pts = np.array([(x, z) for st in c.streets for x, z in zip(st.curve.x[::6], st.curve.z[::6])]); out = []
    for q in sets:
        at = q["at"]; keep = [v for k in range(0, len(at), 4) if np.hypot(pts[:, 0] - at[k], pts[:, 1] - at[k + 2]).min() > reach for v in at[k:k + 4]]
        if keep: out.append(dict(q, at=keep))
    return out


def area(r): return 0.5 * sum(r[i][0] * r[(i + 1) % len(r)][1] - r[(i + 1) % len(r)][0] * r[i][1] for i in range(len(r)))


def inside(rings, x, z, margin):
    """On land and `margin` from every shore."""
    hit = False
    for r in rings:
        n = len(r); c = False
        for i in range(n):
            (ax, az), (bx, bz) = r[i], r[i - 1]
            if (az > z) != (bz > z) and x < (bx - ax) * (z - az) / (bz - az) + ax: c = not c
            dx, dz = bx - ax, bz - az; t = max(0.0, min(1.0, ((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz + 1e-9)))
            if math.hypot(ax + dx * t - x, az + dz * t - z) < margin: return False
        hit |= c
    return hit


T = lambda *n: ["lagos_tower_%s_a" % k for k in n]
ZONES = [("ikoyi", (1950, -1850, 4500, 500), 95.0, 0.55, T("luxe", "flats", "white") + ["lagos_office_mid_a", "lagos_office_mid_b"] * 2), ("victoria island", (1250, -4200, 4500, -2100), 90.0, 0.62, T("glass_twin", "blue", "black", "luxe", "white", "flats") + ["lagos_office_mid_a"] * 3),
         ("apapa", (-2400, -2750, 260, -1350), 85.0, 0.55, ["rg_ngn_warehouse_hall_a", "rg_ngn_warehouse_hall_b", "rg_ngn_factory_a"] * 2 + ["lagos_office_mid_a", "lagos_tenement_d", "lagos_tower_old_a"]),
         ("ebute metta", (-2400, 700, 400, 4900), 80.0, 0.62, ["lagos_tenement_%s" % k for k in "abdef"] * 2 + ["lagos_office_mid_a", "lagos_office_mid_b", "lagos_tower_flats_a"])]


def backdrop(rings, zones):
    """The far shores, where no road of this district leads, as distant buildings only (their simplest shape), denser and taller where the real ones are."""
    import random
    rnd = random.Random(20261223); out = {}
    for name, (x0, z0, x1, z1), step, share, props in zones:
        x = x0
        while x < x1:
            z = z0
            while z < z1:
                px, pz = x + rnd.uniform(-0.32, 0.32) * step, z + rnd.uniform(-0.32, 0.32) * step; ok = rnd.random() < share; prop = rnd.choice(props); yaw = rnd.choice((0, 90, 180, 270)) + rnd.uniform(-6, 6)
                if ok and inside(rings, px, pz, 34.0) and min(math.hypot(px + 1200, pz - 1560), math.hypot(px + 1100, pz - 1330)) > 60: out.setdefault(prop, []).extend([round(px, 1), Y, round(pz, 1), round(yaw)])
                z += step
            x += step
    return [dict(prop=k, beyond=True, at=v) for k, v in sorted(out.items())]


PEOPLE = {"ng-lagos-island": 6.0, "ng-lagos-apapa": 5.0, "ng-lagos-victoria": 4.0, "ng-kaduna-city": 4.0, "ng-jos-city": 4.0, "ng-ibadan-city": 5.0, "ng-mubi-city": 4.0, "ng-yola-city": 3.5, "ng-jalingo-city": 3.5, "ng-lokoja-city": 3.5, "ng-abuja-central": 2.8, "ng-portharcourt-city": 5.0}         # people on each 100 m of walkway (RouteSpec.walkwayPeople; 1.6 where a route says nothing)


def save(c, m, make):
    mc = m.curve
    # no pier of the elevated road may stand on a street below it
    c.gaps = []
    for st in c.streets:
        if st.main: continue
        for a, b in mc.crossings(st.curve):
            if mc.height(a) - st.curve.height(b) > 4.0: d, e = mc.dir(a), st.curve.dir(b); w = (c.geo[st.profile]["formation"] + 2.5) / max(0.35, abs(d[0] * e[1] - d[1] * e[0])) + 3.0; c.gaps.append({"from": round(a - w, 1), "to": round(a + w, 1)})
    c.gaps.sort(key=lambda g: g["from"])
    r = make(c, m); r["props"] += c.ring_lights(); r["walkwayPeople"] = PEOPLE[c.id]; p = G.MASTER / (c.id + ".route.json"); old = p.read_text() if p.is_file() else ""; n = G.write(r, p); new = p.read_text()
    if "--check" in sys.argv: p.write_text(old); G.pack(p); print("up to date" if old == new else "OUT OF DATE"); return 0 if old == new else 1
    print("wrote", p.name, n // 1024, "KB:", len(r["roads"]), "roads,", len(r["rings"]), "roundabouts,", r["meta"]["networkKm"], "km,", len(r["frontage"]), "building stretches", round(sum(f["sTo"] - f["sFrom"] for f in r["frontage"]) / 1000, 1), "km of frontage")
    for w in c.warn: print("  note:", w)
    if "--plan" in sys.argv: G.picture(c, sys.argv[sys.argv.index("--plan") + 1], 0.42)
    return 0


if __name__ == "__main__":
    sys.exit(save(*build(), route))
