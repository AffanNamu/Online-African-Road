#!/usr/bin/env python3
"""LAGOS, third district: Eko Bridge, Ijora, Apapa and its PORT (docs/LAGOS_PORT_AND_RAIL.md). True positions and true scale: the shoreline, the quays, Eko Bridge, the railway viaduct and the main roads are read from a free Sentinel-2
picture (tools/cities/data/lagos_apapa_land.json); the yards inside the port and the smaller streets are SIMPLIFIED. The frame is Lagos Island's own, so both districts can show the same trains.
Buildings: the port kit (tools/blender/lagos_kit/port.py) with Lagos's and Kano's. Run from the repository root:  python3 tools/cities/apapa.py [--check] [--plan file.png]"""
import json, math, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import citygen as G                                                    # noqa: E402
import lagos as LG                                                     # noqa: E402
import abuja as AB                                                     # noqa: E402
import blue_line as BL                                                 # noqa: E402
import harbour as HB                                                   # noqa: E402
from lagos import L, S, SIZE, tower, WATER_Y                           # noqa: E402
from citygen import City, Curve, offset, Y                             # noqa: E402

RID = "ng-lagos-apapa"; DATA = json.loads((Path(__file__).parent / "data" / "lagos_apapa_land.json").read_text()); E0, N0, DECK = 543500.0, 714000.0, 16.0
P = lambda e, n: (round(e - E0, 1), round(n - N0, 1))
U = lambda pts: [P(e, n) for e, n in pts]
MAIN = U([(542569, 713218), (542495, 713478), (542420, 713740), (542380, 713880), (542300, 714060), (542225, 714230), (542130, 714390), (541900, 714760), (541770, 715010), (541705, 715170), (541640, 715290), (541550, 715340), (541455, 715300), (541385, 715210), (541280, 715140), (541130, 715100), (540950, 715075), (540700, 715055),
          (540480, 715015), (540330, 714930), (540255, 714780), (540240, 714550), (540238, 714250), (540245, 713980), (540300, 713780), (540420, 713570), (540560, 713320), (540700, 713090), (540850, 712920), (541010, 712790), (541180, 712690), (541400, 712580), (541650, 712450), (541870, 712320),
          (542010, 712215), (542160, 712130), (542480, 711985), (543000, 711775), (543330, 711640), (543450, 711580), (543500, 711490), (543470, 711390), (543370, 711320), (543200, 711345), (542900, 711483), (542620, 711612), (542330, 711760), (542150, 711720), (541950, 711700), (541700, 711640),
          (541400, 711540), (541150, 711460), (540900, 711380), (540650, 711330), (540420, 711360)])
QUAY_N = U([(541330, 712905), (541470, 712690), (541700, 712555), (542080, 712370), (542500, 712170), (542800, 712068), (543550, 711755), (543722, 711682)])      # the water's edge, west to east
QUAY_S = U([(543372, 711185), (542552, 711563), (542400, 711603), (542065, 711553), (541670, 711483), (541105, 711292)])                                         # east to west

HALLS = [L("rg_ngn_warehouse_hall_a", 1.0, "warehouse"), L("rg_ngn_warehouse_hall_b", 1.0, "warehouse"), L("rg_ngn_factory_a", 0.7, "factory"), L("port_shed_a", 0.8, "port_shed")]
STREET = LG.TEN + [L("lagos_office_mid_a", 0.8, "office_a"), L("lagos_office_mid_b", 0.8, "office_b"), L("rg_ngn_shop_row_roadside_a", 0.5, "shop_row"), L("rg_ngn_phone_shops_a", 0.4, "phone_shops"), L("lagos_market_house_a", 0.4, "market_house"), L("kano_midrise_apartments_a", 0.4, "apartments"), L("kano_bank_a", 0.2, "bank")]
STACKS = [L("port_stack_a", 1.2, "stack"), L("port_stack_b", 1.0, "stack"), L("port_stack_c", 0.8, "stack")]
STYLES = {"stacks": S(STACKS, (4.0, 4.0), (0.8, 0.8), 92.0, 0.97, rows=2), "stacks1": S(STACKS, (4.0, 4.0), (0.8, 0.8), 92.0, 0.97), "sheds": S([L("port_shed_a", 1.0, "port_shed")], (9.0, 9.0), (10.0, 16.0), 400.0, 1.0),
          "halls": S(HALLS, (8.0, 12.0), (5.0, 11.0), 260.0, 0.96), "street": S(STREET, (3.0, 5.0), (0.8, 3.5), 130.0, 0.97, LG.WORSHIP, 3, rows=2), "flats": S(LG.FLATS, (4.0, 7.0), (2.0, 5.0), 130.0, 0.95, LG.WORSHIP, 3, rows=2)}


def profiles():
    out = LG.profiles(); b = next(p for p in out if p["id"] == "lagos_bridge2")
    out.append(dict(b, id="port_yard", roadClass="collector", lanesPerDirection=1, laneWidth=4.0, centreLine="dashed", centreLineColor="white", shoulderWidth=0.6, vergeWidth=1.0)); return out


def build():
    c = City(RID, profiles(), (-4700.0, -3100.0, 900.0, 2600.0)); mc = Curve(MAIN); at = lambda e, n: mc.nearest(P(e, n))[0]; a, b = at(541900, 714760), at(541640, 715290)
    ramp = [round(a + (b - a) * k / 12, 1) for k in range(13)]; ss = sorted(ramp + [s for s in mc.knots if all(abs(s - q) > 30.0 for q in ramp)]); e = lambda t: 1.0 if t <= 0 else 0.0 if t >= 1 else 1 - t * t * (3 - 2 * t)
    main = c.street(RID, "Eko Bridge, Wharf Road, the port and Creek Road", [tuple(round(v, 2) for v in mc.at(s)) for s in ss], "lagos_marina", [round(Y + (DECK - Y) * e((s - a) / (b - a)), 3) for s in ss], main=True); mc = main.curve
    g0, g1 = at(541960, 712250), at(542330, 711760); main.gate = (g0, g1); w = at(540560, 713320)
    main.left = [("street", b, w), ("halls", w, g0), ("sheds", g0 + 60, at(543330, 711640)), ("stacks1", at(543330, 711640), g1), ("halls", g1, 1e6), ("street", g1, 1e6)]
    main.right = [("street", b, w), ("halls", w, g0), ("stacks", g0 + 40, at(543330, 711640)), ("stacks1", at(542800, 711530), at(542560, 711640)), ("halls", g1, 1e6), ("street", g1, 1e6)]
    A = lambda *q, **k: c.street(*q, **k); H = dict(left=["halls", "street"], right=["halls", "street"]); T = dict(left="street", right="street"); F = dict(left="flats", right="flats"); K2 = dict(left=["stacks", "stacks1"], right=["stacks", "stacks1"])
    # ---- the terminal: a road along each quay for the cranes and the trucks, the streets of the container yard between
    ql = Curve([p for p in QUAY_N[3:7]]); q = offset(ql, 130.0, ql.length - 20.0, -48.0)
    A("quay_n", "north quay", [P(542048, 712195), P(542092, 712262)] + q + [P(543545, 711650), P(543478, 711545)], "port_yard", zone="industrial", right=["stacks1"])
    A("yard_a", "container yard", U([(542400, 711725), (542418, 711830), (542490, 711862), (542600, 711815), (542860, 711707), (543287, 711533), (543493, 711455)]), "port_yard", zone="industrial", **K2)
    for k, (e1, n1, e2, n2) in enumerate(((542600, 712085, 542628, 711610), (542960, 711955, 542905, 711482), (543280, 711815, 543205, 711346))): A("cross_%d" % k, "container yard", [P(e1, n1), P((e1 + e2) / 2, (n1 + n2) / 2), P(e2, n2)], "port_yard", zone="industrial", left="stacks1", right="stacks1")
    A("sheds", "road of the transit sheds", U([(541830, 712035), (541960, 712020), (542120, 711985), (542235, 711925), (542300, 711850), (542318, 711775)]), "port_yard", zone="industrial", left=["sheds", "stacks1"], right=["sheds", "stacks1"])
    A("loading", "way into the loading yard", U([(542060, 711711), (542057, 711755), (542054, 711800)]), "port_yard", zone="industrial")
    # ---- Apapa town and its warehouses
    A("creek_w", "Creek Road", U([(540420, 711360), (540190, 711450), (540060, 711680), (539860, 711900), (539680, 712100)]), "kano_arterial", **H)
    A("burma", "Burma Road", U([(540900, 711380), (540880, 711650), (540900, 712000), (540930, 712350), (540900, 712650), (540855, 712915)]), "kano_collector", **T)
    A("commercial", "Commercial Road", U([(541400, 711540), (541390, 711850), (541400, 712200), (541410, 712575)]), "kano_collector", **H)
    A("dock", "Dockyard Road", U([(541870, 712320), (541830, 712150), (541800, 711950), (541810, 711670)]), "kano_collector", **H)
    A("warehouse", "Warehouse Road", U([(540420, 711360), (540400, 711700), (540390, 712000), (540430, 712400), (540480, 712850), (540560, 713320)]), "kano_collector", **H)
    A("ew_a", "street of Apapa", U([(540395, 711750), (540882, 711760), (541393, 711790), (541804, 711800)]), "kano_collector", **T)
    A("ew_b", "street of Apapa", U([(540410, 712150), (540915, 712150), (541398, 712120), (541822, 712090)]), "kano_local", **T)
    A("ew_c", "street of Apapa", U([(540460, 712560), (540912, 712530), (541408, 712420), (541640, 712452)]), "kano_local", **T)
    A("ns_a", "street of Apapa", U([(541150, 711460), (541150, 711775), (541150, 712135), (541150, 712480), (541175, 712692)]), "kano_local", **T)
    A("ns_b", "street of Apapa", U([(540650, 711330), (540640, 711755), (540660, 712150), (540690, 712545), (540700, 713090)]), "kano_local", **T)
    for k, (n0, x0, x1) in enumerate(((711960, 540400, 541810), (712330, 540425, 541402))): A("ew_%s" % "de"[k], "street of Apapa", U([(x0, n0), (540645, n0), (540905, n0), (541150, n0), (541398, n0)] + ([(541815, n0)] if k == 0 else [])), "kano_local", **T)
    A("ns_c", "street of Apapa", U([(541610, 711620), (541600, 711795), (541610, 711960), (541610, 712105)]), "kano_local", **T)
    A("wns_a", "street west of the warehouses", U([(540050, 711690), (540040, 712000), (540060, 712255), (540080, 712718), (540070, 713100), (540056, 713585)]), "kano_local", **T)
    A("west_ew3", "street of Apapa", U([(539660, 713180), (540070, 713130), (540530, 713100)]), "kano_local", **T)
    A("wns_b", "street of Ijora", U([(540600, 715040), (540590, 714840), (540600, 714640), (540570, 714290)]), "kano_local", **T)
    A("iganmu_b", "street of Iganmu", U([(540150, 715150), (540400, 715230), (540700, 715260)]), "kano_local", **T)
    A("western_b", "street of Ebute Metta", U([(541560, 715660), (541800, 715700), (542050, 715780)]), "kano_local", **T); A("western_c", "street of Ebute Metta", U([(541495, 715868), (541700, 715930), (542050, 716000), (542230, 716030)]), "kano_local", **T)
    A("iddo", "road to Iddo", U([(542052, 715968), (542065, 715780), (542090, 715560), (542060, 715330), (541960, 715180)]), "kano_collector", **T)
    A("iddo_b", "street of Ebute Metta", U([(542088, 715590), (542280, 715640), (542440, 715720)]), "kano_local", **T); A("iddo_c", "street of Ebute Metta", U([(542072, 715380), (542230, 715420), (542400, 715500)]), "kano_local", **T)
    A("oshodi", "Apapa to Oshodi road", U([(540420, 713570), (540050, 713620), (539600, 713640), (539100, 713560), (538900, 713500)]), "kano_arterial", **H)
    A("west", "street west of the warehouses", U([(539680, 712100), (539720, 712700), (539600, 713640)]), "kano_collector", **T)
    A("west_ew", "street of Apapa", U([(539690, 712330), (540050, 712260), (540410, 712150)]), "kano_local", **T); A("west_ew2", "street of Apapa", U([(539720, 712700), (540100, 712720), (540470, 712760)]), "kano_local", **T)
    # ---- Ijora and Iganmu
    A("western", "Western Avenue", U([(541550, 715340), (541585, 715480), (541560, 715660), (541400, 715960), (541180, 716300)]), "kano_arterial", **T)
    A("iganmu", "Iganmu road", U([(540330, 714930), (540150, 715150), (539980, 715480), (539880, 715800), (539700, 716150)]), "kano_arterial", **T)
    A("ijora_a", "street of Ijora", U([(540880, 715065), (540870, 714800), (540840, 714500), (540690, 714310), (540240, 714250)]), "kano_collector", **H)
    A("ijora_b", "street of Ijora", U([(540245, 714600), (540600, 714640), (540860, 714640)]), "kano_local", **H)
    A("waterside", "Marine road", U([(540240, 714060), (540560, 714050), (540800, 713880), (540860, 713600), (540800, 713300), (540710, 713080)]), "kano_collector", left=["halls", "street"], right=["halls", "street"])
    A("ijora_c", "road under the bridge", U([(541280, 715140), (541370, 714930), (541560, 714780), (541720, 714720)]), "kano_local", **H)
    A("theatre", "road past the National Theatre station", U([(540950, 715075), (540985, 715330), (540930, 715530), (540780, 715620), (540500, 715690), (540250, 715690), (539920, 715660)]), "kano_collector", left=["street"], right=[("street", 0.0, 545.0), ("street", 755.0, 1e6)])         # the station stands open to the street: the people on the platform are seen from the car
    # the quarter behind the National Theatre station, so that the line runs through a crowded town (coordinator's note of 2026-12-27: a station in a bare field is not Lagos)
    A("orile_a", "street behind the railway", U([(539740, 716085), (539960, 716095), (540300, 715985), (540620, 715858), (540800, 715800), (541020, 715738), (541250, 715690), (541380, 715740), (541495, 715790)]), "kano_collector", **T)
    A("orile_b", "street behind the railway", U([(540020, 716075), (540110, 716210), (540420, 716110), (540690, 716005), (540900, 715945), (541130, 715880), (541430, 715905)]), "kano_local", **T)
    A("orile_c", "street behind the railway", U([(540130, 716240), (540220, 716370), (540480, 716290), (540760, 716190), (541010, 716110), (541190, 716060), (541330, 716045)]), "kano_local", **T)
    for k, w in enumerate(([(540390, 715945), (540420, 716110), (540480, 716290), (540520, 716420)], [(540655, 715845), (540690, 716005), (540760, 716190), (540800, 716330)], [(540880, 715775), (540900, 715945), (540955, 716130), (541000, 716280)], [(541110, 715715), (541130, 715880), (541190, 716060)])): A("orile_ns%d" % k, "street behind the railway", U(w), "kano_local", **T)
    A("costain", "street of Iganmu", U([(540700, 715055), (540715, 715250), (540680, 715420), (540570, 715540), (540510, 715690)]), "kano_collector", **T)
    c.network(); c.water(DATA["rings"]); c.close_roads(); BL.keep_free(c)
    HB.reserve(c, PORT); HB.block(c, P(540780, 715655), 110.0, 74.0, 180.0); disc = lambda e, n, a, b, yaw: HB.block(c, P(e, n), a, b, yaw); disc(542790, 711612, 216.0, 84.0, 25.0); disc(543072, 711482, 216.0, 84.0, 25.0); disc(542054, 711852, 206.0, 110.0, 0.0); disc(541914, 711846, 72.0, 84.0, 0.0)
    c.landmark("port_silos_a", *SIZE["port_silos_a"], "commercial", P(541400, 712450), 1, 10.0, "silos"); c.landmark("port_tanks_a", *SIZE["port_tanks_a"], RID, P(541010, 712790), -1, 9.0, "tanks_a"); c.landmark("port_tanks_a", *SIZE["port_tanks_a"], RID, P(540700, 713090), -1, 9.0, "tanks_b")
    c.fabric(STYLES); c.infill(STYLES, "street"); return c, main


# the harbour's furniture: which quays have cranes, where ships lie (from their bow, by the quay's own metres), the ways of the boats
PORT = dict(quays=[dict(id="n", line=QUAY_N[3:7], cranes=[90, 200, 290, 470, 640, 900, 985, 1100], ships=[("a", 330.0, 4), ("b", 760.0, 5), ("a", 1180.0, 5)]), dict(id="s", line=QUAY_S[0:2], cranes=[260, 420, 640], ships=[("b", 640.0, 4)])],
            masts=U([(542330, 712010), (542700, 711930), (543120, 711790), (542560, 711760), (543060, 711560), (543400, 711700)]), gantries=[])
CHANNEL = U([(541300, 713350), (541750, 712950), (542350, 712650), (543000, 712420), (543650, 712130), (543980, 711850), (544120, 711560), (544020, 711520), (543860, 711800), (543600, 711980), (542900, 712270), (542200, 712530), (541650, 712800), (541250, 713250)])
FLEETS = [dict(id="ferries", props=["port_boat_ferry_a"], path=CHANNEL, speed=6.5, count=2), dict(id="bananas", props=["port_boat_banana_a"], path=U([(541850, 714200), (541950, 713700), (541900, 713200), (542500, 712850), (543200, 712480), (543000, 712350), (542200, 712700), (541600, 713100), (541350, 713600), (541500, 714100)]), speed=8.5, count=5),
          dict(id="tug", props=["port_boat_tug_a"], path=U([(541900, 712650), (542700, 712330), (543500, 712030), (543700, 712150), (543200, 712350), (542300, 712700)]), speed=2.8, count=1), dict(id="barge", props=["port_boat_barge_a"], path=U([(541250, 713450), (541500, 713050), (542100, 712780), (542900, 712480), (543600, 712230), (543950, 711900), (544060, 711880), (543760, 712170), (543000, 712540), (542200, 712860), (541600, 713150), (541350, 713550)]), speed=2.2, count=1),
          dict(id="canoes_n", props=["port_boat_canoe_a"], path=U([(541700, 714100), (541800, 713900), (541720, 713650), (541560, 713500), (541450, 713700), (541550, 713950)]), speed=0.8, count=9), dict(id="canoes_s", props=["port_boat_canoe_a"], path=U([(542700, 711400), (542500, 711430), (542200, 711400), (542250, 711300), (542600, 711250), (542850, 711220)]), speed=0.7, count=3),
          dict(id="bananas_s", props=["port_boat_banana_a"], path=U([(541300, 711260), (542000, 711370), (542600, 711400), (543100, 711180), (543500, 711090), (543480, 711050), (543050, 711110), (542500, 711310), (542000, 711270), (541400, 711190)]), speed=7.5, count=2)]
ZONES = [("lagos island", (-1420, -1900, 1500, 300), 85.0, 0.75, LG.T("rib", "band", "black", "blue", "white", "old") + ["lagos_office_mid_a", "lagos_tenement_a", "lagos_tenement_d"] * 3), ("ebute metta", (-1700, 1000, 300, 4400), 85.0, 0.6, ["lagos_tenement_%s" % k for k in "abdef"] * 2 + ["lagos_office_mid_a", "lagos_tower_flats_a"]),
         ("surulere", (-6200, 1900, -2500, 4400), 110.0, 0.5, ["lagos_tenement_%s" % k for k in "abdef"] + ["lagos_office_mid_b", "lagos_tower_flats_a"]), ("ajegunle", (-7300, -2700, -4800, 1400), 110.0, 0.5, ["lagos_tenement_%s" % k for k in "abdef"]), ("victoria island", (1100, -4300, 3400, -2300), 95.0, 0.6, LG.T("glass_twin", "blue", "black", "luxe", "white") + ["lagos_office_mid_a"] * 2)]
CLEAR = (90,)
TROUBLES = [("wharf_holes", (541180, 712690), (541560, 712497), "broken", 2, "both"), ("creek_works", (541620, 711620), (541430, 711550), "works", 2, "right"), ("creek_holes", (541060, 711430), (540760, 711352), "broken", 3, "both")]


LANDING = ((-2030.0, -1310.0), (-1800.0, -1445.0))          # the shore between Wharf Road and the quay


def boat_landing(c, r, shore=LANDING):
    """Where the small boats come in beside the port: canoes and passenger boats tied up bow to the shore, others coming and going before the ships, traders and passengers on the bank."""
    (ax, az), (bx, bz) = shore; l = math.hypot(bx - ax, bz - az); ux, uz = (bx - ax) / l, (bz - az) / l; nx, nz = -uz, ux; head = math.degrees(math.atan2(ux, uz)) % 360
    at = lambda q, out: (round(ax + ux * q + nx * out, 1), round(az + uz * q + nz * out, 1)); y = WATER_Y - 1.0
    for n, (q, out, boat, gaps) in enumerate(((98.0, 13.0, "port_boat_canoe_a", (0.0, 2.6, 5.4, 9.0, 12.0, 16.2, 18.8)), (128.0, 15.5, "port_boat_banana_a", (0.0, 4.2, 9.6, 14.0)), (172.0, 13.0, "port_boat_canoe_a", (0.0, 3.1, 5.8, 10.4, 13.2, 15.9)), (212.0, 15.5, "port_boat_banana_a", (0.0, 4.6, 8.9)))):
        r["fleets"].append(dict(id="tied_%d" % n, kind="boat", props=[boat] * len(gaps), at=list(gaps), turn=[-90.0 + (k * 37 % 11 - 5) for k in range(len(gaps))], path=list(at(q, out)), y=y, yaw=round(head, 1), speed=0.0, loop=False, count=1, phase=0.13 * n, dwell=0.0, cull=600.0))
    ring = lambda pts: [v for q, out in pts for v in at(q, out)]
    for i, boat, pts, v, k in (("landing_canoes", "port_boat_canoe_a", ((60, 34), (110, 30), (170, 36), (215, 48), (170, 66), (100, 72), (62, 52)), 0.9, 4), ("landing_bananas", "port_boat_banana_a", ((90, 62), (200, 58), (330, 96), (420, 150), (330, 185), (190, 150), (100, 105)), 4.5, 3)):
        r["fleets"].append(dict(id=i, kind="boat", props=[boat], at=[0.0], path=ring(pts), y=y, yaw=0.0, speed=v, loop=True, count=k, phase=0.2, dwell=0.0, cull=900.0))
    bank = [("lagos_street_traders_a", 70, 14, 0), ("lagos_kiosks_a", 88, 15, 0), ("lagos_street_traders_b", 107, 13, 0), ("lagos_street_traders_a", 126, 14, 0), ("lagos_kiosks_a", 148, 15, 0), ("lagos_street_traders_b", 168, 13, 0), ("lagos_street_traders_a", 190, 14, 0), ("lagos_palm_coconut_a", 79, 9, 0), ("lagos_palm_coconut_b", 117, 8, 90), ("lagos_palm_coconut_a", 158, 9, 40), ("lagos_palm_coconut_a", 200, 8, 200)]
    r["props"] += [q for q in (AB.free(c, "landing_%d" % k, p, at(q0, -back), (math.degrees(math.atan2(nx, nz)) + t) % 360) for k, (p, q0, back, t) in enumerate(bank)) if q]


def truck_park(c, i, e, n, w, d, yaw, to=P):
    """A paved yard full of waiting trucks between the terminal's roads, with its painted bays."""
    mark = lambda kind, x, z, a=0.0, l=0.0, w_=0.0, k=1, y=False: dict(kind=kind, x=x, z=z, angleDeg=a, length=l, width=w_, count=k, closed=False, yellow=y); bays = int((w - 12.0) / 4.2); x0 = -bays * 2.1; ps = []
    for row, (z, turn) in enumerate(((-d / 2 + 11.0, 90.0), (d / 2 - 11.0, -90.0))):
        for k in range(bays // 4):
            if (k * 7 + row * 3) % 5 != 2: ps.append(("port_trucks_parked_a", round(x0 + 4.2 * (4 * k + 1.5), 1), z, turn))
    ps += [("port_stack_c", round(x, 1), 0.0, 90.0) for x in (-w * 0.30, w * 0.12, w * 0.12 + 16.0)] + [("port_reach_stacker_a", round(-w * 0.12, 1), 2.0, 160.0)]
    return dict(AB.plate(c, i, "truck park of the port", to(e, n), yaw, w, d, "concrete", ps), kerb="none", marks=[mark("bay_row", round(x0, 1), -d / 2 + 2.0, 0.0, 18.0, 4.2, bays), mark("bay_row", round(x0, 1), d / 2 - 20.0, 0.0, 18.0, 4.2, bays), mark("line", -w / 2 + 6.0, 9.6, 90.0, w - 12.0, 0.25, y=True), mark("line", -w / 2 + 6.0, -9.6, 90.0, w - 12.0, 0.25, y=True)])


def loading_yard(c):
    """The yard where a driver fetches a container: a gantry over a marked lane, the stacks behind, a row of bays for waiting trucks. The middle of the lane under the gantry is the loading point (docs/LAGOS_PORT_AND_RAIL.md)."""
    st = next(s for s in c.streets if s.src == "loading"); L_ = st.curve.length; mark = lambda kind, x, z, a=0.0, l=0.0, w=0.0, n=1, y=False: dict(kind=kind, x=x, z=z, angleDeg=a, length=l, width=w, count=n, closed=False, yellow=y)
    P_ = [("port_crane_rtg_a", 30.0, -10.0, 0.0), ("port_crane_rtg_a", -52.0, 31.0, 0.0), ("port_crane_rtg_a", 50.0, 31.0, 180.0), ("port_loading_a", -34.0, -10.0, 0.0), ("port_trucks_parked_a", -76.0, -36.0, 90.0), ("port_trucks_parked_a", -55.0, -36.0, 90.0), ("port_trucks_parked_a", 47.0, -36.0, 90.0), ("port_trucks_parked_a", 72.0, -36.0, 90.0), ("port_reach_stacker_a", -8.0, 14.0, 30.0), ("port_reach_stacker_a", 74.0, -26.0, 200.0), ("port_light_mast_a", -94.0, 8.0, 0.0), ("port_light_mast_a", 94.0, 8.0, 0.0)]
    P_ += [("port_stack_%s" % "abcab"[k % 5], -84.5 + 13.0 * k, 34.0, 180.0 * (k % 2)) for k in range(14)] + [("port_stack_c", -60.0, -16.0, 0.0), ("port_stack_a", -73.0, -16.0, 0.0)]
    return dict(id="loading_yard", name="Container loading yard", corridor=st.id, s=round(L_ - 0.02, 2), lateral=0.0, forward=52.0, widthM=200.0, depthM=104.0, yawDeg=0.0, surface="concrete", kerb="plain", kerbHeight=0.12, heightOffset=0.0, dropRoadKerb=True, entrances=[{"edge": "back", "from": -9.0, "to": 9.0}],
                marks=[mark("hatch", 30.0, -6.6, 90.0, 18.0, 4.2, y=True), mark("line", 6.0, -4.3, 90.0, 60.0, 0.2, y=True), mark("line", 6.0, -8.9, 90.0, 60.0, 0.2, y=True), mark("arrow_straight", 0.0, -6.6, 90.0), mark("bay_row", -92.0, -46.0, 0.0, 17.0, 4.2, 14), mark("bay_row", 34.0, -46.0, 0.0, 17.0, 4.2, 13)],
                props=[dict(id="ly_%d" % k, prop=a, text="", x=x, z=z, yawDeg=y, scale=1.0) for k, (a, x, z, y) in enumerate(P_)])


def route(c, main):
    mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]; g0, g1 = main.gate; end = 0.0
    while mc.height(end) > Y + 1.6: end += 2.0
    way = lambda i, n, e, nn: dict(id=i, name=n, kind="district", s=round(at(e, nn), 1))
    r = LG.finish(c, main, "Lagos: Eko Bridge, Apapa and the port",
        "LAGOS, third district. Over Eko Bridge with the port across the water, past the National Theatre station of the city railway, down Wharf Road through the port gate, along the quays under the cranes and back by Creek Road, true to scale and position (shoreline, quays, bridge, viaduct and main roads from a free Sentinel-2 picture); the yards and the smaller streets are simplified. Ships, stations and sheds are interpretations from photographs; no company is shown. Not a survey.", 7349,
        {"from": "Eko Bridge", "to": "Creek Road", "status": "planned", "worldMapRouteId": "lagos-ibadan", "realRoadKm": round(mc.length / 1000, 1), "gameLengthKm": round(mc.length / 1000, 2), "networkKm": round(sum(s.curve.length for s in c.streets) / 1000, 1), "elevationSource": "design (near-flat ground, bridge deck estimated)", "notes": "docs/LAGOS_PORT_AND_RAIL.md. " + DATA["source"]},
        DATA, "lagos_apapa_skyline.json", lambda s: "lagos_bridge" if s < end + 25 else "lagos_marina", lambda s: "industrial" if g0 < s < g1 else "highway" if s < end else "urban",
        [dict(id="eko", name="Eko Bridge", startS=0.5, endS=round(end, 1), valleyDepth=0.0, deckThickness=1.6, pierSpacing=36.0, pierGaps=c.gaps, overRoad=True)],
        [dict(id="wp_eko", name="Eko Bridge", kind="district", s=560.0), way("wp_ijora", "Ijora", 541130, 715100), way("wp_wharf", "Wharf Road, Apapa", 541180, 712690), dict(id="wp_port", name="The port", kind="district", s=round(g0 + 80, 1)), way("wp_creek", "Creek Road", 541400, 711540)], ZONES)
    q = next(k for k in r["propRules"] if k["id"] == "lights_bridge2"); r["propRules"].append(dict(q, id="lights_port", profiles="port_yard", spacingMin=52.0, spacingMax=52.0))
    line = mc.nearest; r["skyline"] = [dict(q, at=[v for k in range(0, len(q["at"]), 4) if not q.get("beyond") or (line((q["at"][k], q["at"][k + 2]))[1] > 45 and BL.near((q["at"][k], q["at"][k + 2]))[0] > 40) for v in q["at"][k:k + 4]]) for q in r["skyline"]]      # no far building on the bridge or the railway
    HB.furnish(c, r, PORT, FLEETS, WATER_Y, main); BL.add(r, WATER_Y, CLEAR, ("theatre",))
    off = [v for e, n, q in ((542300, 711980, 420.0), (542800, 711800, 400.0), (543300, 711550, 420.0), (541990, 711900, 300.0), (540780, 715700, 60.0)) for v in (*P(e, n), q)]
    r["greenery"] = dict(kinds=[dict(prop="lagos_palm_coconut_a", weight=1.0, room=3.0), dict(prop="rg_ngn_tree_large_shade_a", weight=0.8, room=5.0), dict(prop="rg_ngn_tree_street_broadleaf_a", weight=1.0, room=3.5)], perHectare=11.0, patch=150.0, bare=0.42, margin=4.0, keepOff=off)      # the open ground by the water and between the streets
    r["props"] += [q for q in (AB.free(c, "station_%d" % k, p, (x, z), y) for k, (p, x, z, y) in enumerate(BL.grounds(c, "theatre"))) if q]
    life = [("lagos_danfo_rank_a", 540742, 715652, 108.0), ("lagos_danfo_rank_a", 540822, 715626, 108.0), ("kano_keke_rank_a", 540700, 715668, 108.0), ("kano_keke_rank_a", 540782, 715640, 108.0)] + [(("lagos_kiosks_a", "lagos_street_traders_a", "lagos_street_traders_b")[k % 3], 540722 + 11.5 * k * 0.95, 715688 - 11.5 * k * 0.31, 198.0) for k in range(11)]       # what waits before a station: danfos and kekes, kiosks, traders under umbrellas
    r["props"] += [q for q in (AB.free(c, "station_life_%d" % k, p, P(e, n), y) for k, (p, e, n, y) in enumerate(life)) if q]
    r["sites"] = [AB.plate(c, "station_court", "Station forecourt", P(540767.5, 715661.5), 198.0, 74.0, 30.0), loading_yard(c), truck_park(c, "park_c", 541914, 711846, 66.0, 78.0, 0.0), truck_park(c, "park_a", 542790, 711612, 210.0, 78.0, 25.0), truck_park(c, "park_b", 543072, 711482, 210.0, 78.0, 25.0)] + HB.apron(c, PORT)
    r["troubles"] = [dict(id=i, corridor="", kind=k, **{"from": round(at(*a), 1), "to": round(at(*b), 1)}, severity=v, side=w) for i, a, b, k, v, w in TROUBLES]
    boat_landing(c, r); LG.run_on(r, [("", "start", 430.0)])
    for t in r["troubles"]:                                                                            # the rough stretches read as damaged road to the traffic and the surface material too
        for p, s in zip(r["controlPoints"], mc.knots):
            if t["kind"] == "broken" and t["from"] - 20 < s < t["to"] + 5: p["surface"] = "damaged"
    return r


if __name__ == "__main__":
    sys.exit(LG.save(*build(), route))
