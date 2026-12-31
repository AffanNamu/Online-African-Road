#!/usr/bin/env python3
"""PORT HARCOURT (Rivers): Aba Road from Rumuokwurusi past the Shell estate and the air base down to Garrison and Isaac Boro Park, the port on the Bonny River, the old township, Diobu, D-Line, the GRAs and Trans Amadi (docs/PORT_HARCOURT_CITY.md).
True positions and true scale: the river, the creeks, both quays, the main roads, the golf course and the stadium are read from a free Sentinel-2 picture (tools/cities/data/portharcourt_land.json); the smaller streets are SIMPLIFIED and carry no names. The ground is near-flat.
Buildings: the southern towns' and the port kit through tools/cities/harbour.py. Run from the repository root:  python3 tools/cities/portharcourt.py [--check] [--plan file.png]"""
import json, math, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import citygen as G                                                    # noqa: E402
import lagos as LG                                                     # noqa: E402
import abuja as AB                                                     # noqa: E402
import apapa as AP                                                     # noqa: E402
import harbour as HB                                                   # noqa: E402
import kaduna as KD                                                    # noqa: E402
from lagos import L, S, SIZE, tower, WATER_Y                           # noqa: E402
from citygen import City, Curve, offset, Y                             # noqa: E402

RID = "ng-portharcourt-city"; DATA = json.loads((Path(__file__).parent / "data" / "portharcourt_land.json").read_text()); E0, N0 = 280000.0, 530000.0        # UTM zone 32 N
P = lambda e, n: (round(e - E0, 1), round(n - N0, 1)); U = lambda pts: [P(*p) for p in pts]
MAIN = U([(286900, 537390), (286200, 537225), (285700, 537080), (285350, 536930), (284950, 536705), (284500, 536545), (284200, 536450), (283600, 536220), (283000, 535965), (282500, 535760), (282000, 535560), (281500, 535335), (281050, 535150), (280750, 535000), (280480, 534905), (280200, 534880), (279850, 534910), (279600, 534920), (279400, 534865), (279100, 534710),
          (278830, 534560), (278690, 534400), (278640, 534230), (278645, 534050), (278720, 533850), (278850, 533600), (279000, 533260), (279130, 532950), (279230, 532720), (279285, 532480), (279300, 532200), (279295, 531920), (279255, 531740), (279170, 531560), (279050, 531330), (278900, 531000), (278780, 530720), (278620, 530480), (278440, 530270), (278360, 530090),
          (278370, 529920), (278460, 529730), (278600, 529520), (278720, 529300), (278775, 529100), (278830, 528900), (278960, 528660), (279150, 528420), (279400, 528190), (279560, 528010), (279580, 527830), (279520, 527640), (279455, 527480), (279380, 527330), (279265, 527130), (279155, 526975), (279045, 526800), (278945, 526620), (278875, 526430),
          (278830, 526250), (278790, 526050), (278790, 525850), (278815, 525650), (278830, 525400), (278820, 525150), (278800, 524950)])
QUAY_N = U([(278745, 526600), (278795, 526770), (278860, 526940), (279050, 527225), (279190, 527440)]); QUAY_S = U([(278515, 524980), (278520, 525470)])     # the water's edge walked northwards: the river on the left
STADIUM = (280600.0, 533620.0)

FAITH = [L("rg_ngs_chapel_a", 1.3, "chapel"), L("rg_ngs_church_parish_a", 1.1, "church_parish"), L("rg_ngs_church_hall_a", 0.4, "church_hall"), L("rg_ngn_mosque_small_a", 0.2, "mosque_small")]
SHOP = [L("rg_ngn_shop_row_roadside_a", 0.9, "shop_row"), L("rg_ngn_phone_shops_a", 0.7, "phone_shops"), L("rg_ngn_pharmacy_a", 0.5, "pharmacy"), L("lagos_market_house_a", 0.7, "market_house"), L("kano_midrise_apartments_a", 0.7, "apartments"), L("lagos_office_mid_a", 0.8, "office_a"), L("lagos_office_mid_b", 0.4, "office_b"), L("lagos_tenement_b", 0.5, "tenement_b"), L("lagos_tenement_d", 0.5, "tenement_d"), L("kano_bank_a", 0.4, "bank")]
CENTRE = [L("lagos_office_mid_a", 1.1, "office_a"), L("lagos_office_mid_b", 1.1, "office_b"), L("kaduna_office_dark_a", 0.5, "office_dark"), L("kano_bank_a", 0.6, "bank"), L("kano_hotel_a", 0.3, "hotel"), tower("crate", 0.3), tower("old", 0.35), tower("flats", 0.3), L("lagos_market_house_a", 0.5, "market_house"), L("rg_ngn_phone_shops_a", 0.4, "phone_shops")]
TOWN = [L("lagos_tenement_c", 1.0, "tenement_c"), L("lagos_tenement_e", 1.0, "tenement_e"), L("lagos_tenement_a", 0.5, "tenement_a"), L("lokoja_storey_rust_a", 0.8, "storey_rust"), L("lokoja_bungalow_rust_a", 1.0, "bungalow_rust"), L("kano_duplex_a", 0.7, "duplex"), L("aro_villa_2storey_hip_a", 0.4, "villa"), L("kano_midrise_apartments_a", 0.4, "apartments"), L("rg_ngn_shop_row_roadside_a", 0.35, "shop_row")]
OLD = [L("lagos_market_house_a", 1.1, "market_house"), L("lokoja_storey_rust_a", 1.3, "storey_rust"), L("lagos_tenement_b", 0.8, "tenement_b"), L("lagos_tenement_c", 0.8, "tenement_c"), L("lagos_tenement_f", 0.6, "tenement_f"), L("lokoja_bungalow_rust_a", 0.6, "bungalow_rust"), L("rg_ngn_shop_row_roadside_a", 0.5, "shop_row")]
STYLES = {"centre": S(CENTRE, (5.0, 9.0), (1.5, 6.0), 160.0, 0.96, FAITH[1:3], 6), "shops": S(SHOP, (3.5, 6.0), (0.8, 3.5), 130.0, 0.97, FAITH, 4, rows=2), "strip": S(SHOP, (4.0, 7.0), (1.0, 4.0), 140.0, 0.94, FAITH, 6), "town": S(TOWN, (3.0, 5.5), (1.0, 4.0), 120.0, 0.96, FAITH, 3, rows=2),
          "old": S(OLD, (2.5, 4.0), (0.5, 2.5), 110.0, 0.98, FAITH, 3, rows=2), "gra": S(KD.GRA, (6.0, 10.0), (5.0, 10.0), 130.0, 0.92, FAITH, 6, rows=2), "civic": S(KD.CIVIC, (8.0, 14.0), (6.0, 14.0), 190.0, 0.9), "halls": S(AP.HALLS, (8.0, 12.0), (5.0, 11.0), 260.0, 0.96, rows=2), "stacks": AP.STYLES["stacks"], "stacks1": AP.STYLES["stacks1"], "sheds": AP.STYLES["sheds"]}


def build():
    c = City(RID, AP.profiles(), (-4300.0, -5700.0, 7400.0, 9100.0)); main = c.street(RID, "Aba Road, the port and the river road", MAIN, "kano_arterial", [Y] * len(MAIN), main=True); mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]
    g0, g1 = at(279455, 527480), at(278875, 526430); main.gate = (g0, g1); shell0, shell1 = at(284300, 536480), at(282950, 535945); base0, base1 = at(281650, 535400), at(279650, 534925); park = at(278420, 529810)
    main.left = [("strip", 0.0, at(285700, 537080)), ("shops", at(285350, 536930), at(279850, 534910)), ("gra", at(279600, 534920), at(278690, 534400)), ("strip", at(278640, 534230), at(279285, 532480)), ("centre", at(279285, 532480), at(279050, 531330)), ("shops", at(279050, 531330), park - 220), ("gra", park + 150, at(278960, 528660)), ("centre", at(278960, 528660), g0), ("halls", g0 + 60, g1), ("halls", g1, at(278790, 525850)), ("town", at(278790, 525850), 1e6)]
    main.right = [("strip", 0.0, at(285700, 537080)), ("shops", at(285350, 536930), shell0), ("strip", shell1, base0), ("strip", base1, at(278690, 534400)), ("shops", at(278640, 534230), at(279285, 532480)), ("centre", at(279285, 532480), at(279050, 531330)), ("shops", at(279050, 531330), at(278440, 530270)), ("halls", at(278960, 528660), g0), ("stacks", g0 + 160, g1 - 60), ("halls", g1, at(278815, 525650)), ("stacks", at(278820, 525600), 1e6)]
    A = lambda i, n, p, prof, **k: c.street(i, n, U(p), prof, **k); R, C, D, M = "kano_arterial", "kano_collector", "kano_local", "lagos_market"; both = lambda *s: dict(left=list(s), right=list(s)); T, B, V, O, H, K, W, X = both("town"), both("shops", "town"), both("civic", "gra"), both("old"), both("gra"), both("strip", "town"), both("halls"), both("centre", "old")

    def grid(pre, name, e, n, turn, us, vs, prof=D, wide=(), run={}, **k):
        """A checkerboard quarter; `run` lets single streets go on past it, by so many metres before their first and after their last point, to meet the roads round it."""
        def longer(p, a, b):
            (x0, z0), (x1, z1), (x2, z2), (x3, z3) = p[0], p[1], p[-2], p[-1]; l, m = math.hypot(x1 - x0, z1 - z0), math.hypot(x3 - x2, z3 - z2); q = list(p)
            if a: q = [(x0 - (x1 - x0) * a / l, z0 - (z1 - z0) * a / l)] + q[1:]
            if b: q = q[:-1] + [(x3 + (x3 - x2) * b / m, z3 + (z3 - z2) * b / m)]
            return q
        for kind, i, p in G.checker(e, n, turn, us, vs):
            p = longer(p, *run.get("%s%d" % (kind, i), (0, 0))); A("%s_%s%d" % (pre, kind, i), name, p, C if ("uv"[kind == "ew"], i) in wide else prof, **k)
    # ---- the port: a road along the quay for the cranes and the trucks, short ways to the river road
    A("quay", "quay road", [(278905, 526500), (278835, 526560), (278825, 526640), (278880, 526800), (278945, 526925), (279110, 527175), (279195, 527305), (279280, 527350), (279385, 527340)], "port_yard", zone="industrial", left=["stacks1"], right=["stacks1"])
    A("quay_x", "way across the yard", [(279010, 527022), (279080, 526975), (279150, 526930)], "port_yard", zone="industrial", left=["stacks1"], right=["stacks1"])
    A("yard_way", "way to the truck yards", [(278842, 526272), (278800, 526271), (278752, 526270)], "port_yard", zone="industrial")
    A("okrika", "road of the river jetties", [(278822, 525640), (278745, 525638), (278675, 525600), (278634, 525515), (278624, 525400), (278622, 525250), (278624, 525140), (278650, 525050), (278715, 525008), (278805, 525010)], "port_yard", zone="industrial", right=["stacks1"], left=["stacks1"])
    # ---- the through roads
    A("ew_road", "East-West Road", [(286900, 535650), (286550, 536080), (286200, 536480), (285900, 536850), (285700, 537080), (285350, 537430), (285000, 537650), (284600, 537910), (284200, 538050), (283750, 538070), (283300, 538000), (282700, 537860), (282000, 537690), (281400, 537560), (280900, 537500), (280500, 537560), (280000, 537710), (279500, 537900), (279000, 538120), (278400, 538250), (277700, 538330), (277000, 538420), (276400, 538490), (275800, 538570)], R, **K)
    A("ikwerre", "Ikwerre Road", [(278460, 529730), (278250, 529800), (277990, 530030), (277760, 530230), (277520, 530420), (277250, 530720), (277080, 531100), (277010, 531500), (276990, 532100), (277000, 533000), (277000, 534000), (276960, 534900), (276800, 535500), (276550, 536150), (276380, 536900), (276330, 537700), (276400, 538490)], R, left=["shops", "town"], right=["shops", "town"])
    A("trans_amadi", "Trans Amadi Road", [(279300, 531980), (279700, 531995), (280200, 531995), (280700, 531990), (281100, 531930), (281500, 531820), (281950, 531700), (282400, 531500), (282750, 531200), (283000, 530850), (283200, 530400), (283300, 529900), (283330, 529300), (283300, 528700)], R, left=["shops", "town"], right=["shops", "town"])
    A("rumuola", "Rumuola Road", [(278700, 534440), (278300, 534490), (277800, 534500), (277400, 534500), (277000, 534480)], C, **K)
    A("stadium_road", "road to the stadium", [(279850, 534905), (279790, 534680), (279850, 534400), (279880, 534080), (279890, 533820), (279970, 533570), (280150, 533380), (280400, 533310), (280850, 533320), (280930, 533680), (280970, 534000), (281000, 534350), (281010, 534700), (281020, 535130)], C, **K)
    A("gra2_main", "road through the new residential area", [(278640, 534270), (279000, 534265), (279400, 534240), (279880, 534185), (280300, 534130), (280650, 534080), (280970, 534010), (281400, 533850), (281800, 533950), (282300, 534400), (282800, 534800), (283400, 535050), (284000, 535230), (284600, 535320), (285200, 535450), (285900, 535580), (286600, 535690)], C, **K)
    A("rumuomasi", "road to Rumuomasi", [(281010, 533330), (281050, 533000), (281200, 532650), (281350, 532300), (281500, 531820)], C, **W)
    A("elelenwo", "Elelenwo Road", [(285350, 536930), (285200, 536500), (285330, 536050), (285500, 535750), (285750, 535400), (285980, 535050), (286000, 534600), (286010, 534250)], C, left=["shops", "town"], right=["shops", "town"])
    A("woji", "Woji Road", [(284000, 535230), (283950, 534800), (283980, 534300), (284050, 533800), (284150, 533300), (284300, 532900)], C, **B)
    # ---- the port side of the town and the old township
    A("station", "Station Road", [(279570, 527950), (279690, 527840), (279810, 527640), (279900, 527440), (279990, 527220), (280020, 526980), (280010, 526640), (280020, 526350)], C, **X)
    A("aggrey", "Aggrey Road", [(279300, 526600), (279650, 526630), (280015, 526640), (280400, 526640), (280690, 526640), (281100, 526650), (281550, 526650), (281850, 526590), (282130, 526420), (282330, 526150), (282450, 525850), (282560, 525500), (282600, 525150), (282590, 524800), (282550, 524520), (282535, 524440)], C, left=["shops", "old"], right=["shops", "old"])
    A("bypass", "Eastern Bypass", [(279980, 532000), (280130, 531680), (280290, 531330), (280420, 531060), (280330, 530800), (280180, 530600), (279930, 530450), (279880, 530200), (279980, 530050), (280230, 529810), (280400, 529590), (280480, 529400), (280530, 529150), (280550, 528750), (280500, 528350), (280490, 527950), (280500, 527620), (280620, 527350), (280690, 527000), (280690, 526640)], R, left=["shops", "town"], right=["shops", "town"])
    A("azikiwe", "Azikiwe Road", [(279400, 528190), (279560, 528300), (279720, 528130), (279900, 527930), (280080, 527760), (280290, 527650), (280500, 527620)], C, left=["civic", "centre"], right=["civic", "centre"])
    A("harbour_road", "Harbour Road", [(279520, 527640), (279640, 527400), (279560, 527150), (279420, 526950), (279310, 526780), (279300, 526600), (279290, 526380), (279200, 526150), (279120, 525900), (278960, 525750), (278810, 525700)], C, **T)
    A("industry", "Industry Road", [(279640, 527380), (279800, 527180), (279800, 526900), (279780, 526640), (279760, 526400), (279600, 526200), (279200, 526150)], C, **T)
    tw = "street of the old township"
    for k, n in enumerate((527000, 526830, 526500, 526360)): A("tw_ew%d" % k, tw, [(280015, n), (280350, n), (280690, n - 2), (281050, n), (281420, n - 2), (281845 if k else 281080, n - 4)][:6 if k else 4], M if k in (1, 2) else D, **O)
    for k, e in enumerate((280200, 280380, 280530, 280880, 281060, 281240, 281460, 281800)): A("tw_ns%d" % k, tw, [(e, 527040 if e < 281060 else 526860), (e, 526740), (e + 1, 526560), (e, 526330)], M if k in (1, 4, 5) else D, **O)
    bk = "street of Borokiri"; 
    grid("bk", bk, 281850, 524700, 0.0, (0, 230, 480, 970), (0, 220, 440, 660, 880), wide=(("v", 2), ("u", 1)), run=dict(ns1=(225, 0)), **O); A("bk_s", bk, [(280900, 524450), (281300, 524480), (281700, 524500), (282100, 524480), (282550, 524520), (283000, 524560)], C, **O); A("bk_l3", bk, [(281700, 524870), (281720, 524600), (281690, 524020)], D, **O); 
    # ---- Old GRA between the railway and the bypass, round the golf course
    ga = "road of the old residential area"; A("gra_a", ga, [(278775, 529080), (279000, 528980), (279230, 528860), (279450, 528700), (279680, 528560), (279950, 528430), (280250, 528360), (280500, 528340)], C, **V); A("gra_b", ga, [(279180, 528390), (279320, 528560), (279450, 528700), (279560, 528830), (279700, 528860), (279850, 528700), (279950, 528430), (279900, 528180), (279900, 527930)], C, **V); A("gra_c", ga, [(280250, 528360), (280250, 528080), (280280, 527660)], D, **V)
    A("gra_d", ga, [(278620, 529500), (278820, 529560), (279000, 529440), (279110, 529200), (279230, 528860)], C, **H); A("gra_e", ga, [(280250, 528360), (280260, 528700), (280300, 529000), (280530, 529090)], D, **H); A("gra_f", ga, [(279900, 528180), (280250, 528080), (280490, 528060)], D, **V); A("gra_g", ga, [(278820, 529560), (278780, 529800), (278640, 529980), (278370, 530010)], C, **H)
    A("gra_h", ga, [(279560, 528300), (279680, 528560)], D, **V)
    # ---- Diobu: the crowded quarter south-west of Ikwerre Road
    dio = "street of Diobu"; grid("db", dio, 276880, 529690, 42.0, (0, 200, 400, 600, 800), (0, 180, 360, 540, 720), wide=(("v", 2), ("u", 2)), **O); A("db_l1", dio, [(277520, 530420), (277290, 530160), (277140, 530080)], C, **B); A("db_l2", dio, [(277990, 530030), (277760, 529790), (277600, 529690)], C, **B); A("db_l3", dio, [(278250, 529800), (278080, 529560), (277930, 529480)], D, **O)
    grid("dn", dio, 277230, 531180, 0.0, (0, 220, 440, 660, 880, 1100), (0, 200, 400, 600), wide=(("v", 1), ("u", 3)), run=dict(ew1=(200, 725), ns3=(0, 580)), **O); A("dn_l1", dio, [(278780, 530720), (278560, 530830), (278340, 530960), (278110, 531180)], C, **B); A("dn_l2", dio, [(277780, 531180), (277840, 530900), (277980, 530600), (278050, 530330), (277990, 530030)], C, **B); 
    A("dn_l5", dio, [(278450, 530280), (278200, 530440), (277980, 530600), (277650, 530760), (277240, 530730)], C, **B); 
    # ---- D-Line between Aba Road and the creek
    dl = "street of D-Line"; grid("dl", dl, 279150, 530440, -14.0, (0, 180, 360, 540), (0, 180, 360, 540, 740), wide=(("v", 2), ("u", 1)), run=dict(ew0=(680, 0), ew2=(285, 0)), **T); A("dl_l4", dl, [(279680, 530655), (279790, 530520), (279885, 530380)], C, **B); A("dl_l5", dl, [(279545, 531190), (279650, 531400), (279740, 531650), (279760, 531990)], C, **B)
    # ---- west of Aba Road: Mile Four, Rumuola, Rumuokwuta
    ru = "street of Rumuola"; grid("ra", ru, 277250, 532350, 0.0, (0, 340, 770, 1060, 1350, 1650), (0, 210, 420, 640, 860), wide=(("v", 2), ("u", 2), ("u", 4)), run=dict(ew2=(245, 320), ns2=(0, 225)), **T); A("ra_l3", ru, [(278660, 533210), (278700, 533480), (278790, 533700)], C, **B)
    grid("rb", ru, 277250, 533420, 0.0, (0, 230, 460, 700, 940, 1160), (0, 220, 440, 660, 880), wide=(("u", 3),), run=dict(ns3=(0, 205), ew1=(0, 410), ew2=(245, 0), ew3=(0, 235)), **T); 
    rk = "street of Rumuokwuta"; A("rk_a", rk, [(276930, 535120), (277300, 535130), (277700, 535100), (278100, 535120), (278450, 535100), (278640, 535000), (278750, 534800), (278790, 534540)], C, **B); A("rk_b", rk, [(277660, 534500), (277670, 534800), (277690, 535110), (277680, 535500), (277720, 535900)], C, **T); A("rk_c", rk, [(278160, 534495), (278150, 534800), (278150, 535115), (278140, 535500)], D, **T); A("rk_d", rk, [(277250, 535130), (277240, 535450), (277300, 535800)], D, **T); A("rk_e", rk, [(277010, 534800), (277350, 534800), (277670, 534800), (278150, 534800), (278600, 534790)], D, **T)
    A("ro_a", "street of Rumuokoro", [(276370, 537150), (276800, 537160), (277200, 537250), (277600, 537450), (277950, 537750), (278200, 538080), (278260, 538270)], C, **T); A("ro_b", "street of Rumuokoro", [(277100, 538410), (277100, 538000), (277150, 537600), (277200, 537250), (277250, 536850), (277200, 536500)], C, **T); A("ro_c", "street of Rumuokoro", [(276360, 537700), (276750, 537700), (277140, 537660), (277560, 537650), (277840, 537650)], D, **T)
    A("rs_a", "street of Rumuokwurusi", [(284640, 536590), (284700, 536900), (284780, 537200), (284900, 537450), (285000, 537650)], C, **T); A("on_a", "street of Rumuodara", [(281700, 535430), (281720, 535900), (281700, 536400), (281680, 536900), (281640, 537620)], C, **T); A("on_b", "street of Rumuodara", [(281720, 535900), (281950, 536000), (282070, 536050)], D, **T); A("on_c", "street of Rumuodara", [(281690, 536700), (282000, 536680), (282320, 536650)], D, **T)
    # ---- the new residential area east of Aba Road, the stadium
    g2 = "road of the new residential area"; grid("g2", g2, 278960, 533300, 0.0, (100, 330, 560, 790), (0, 210, 420, 640), wide=(("u", 2),), run=dict(ew1=(165, 0), ew2=(0, 140), ns2=(0, 300)), **H); A("g2_l5", g2, [(279340, 534250), (279300, 534500), (279360, 534860)], D, **H); A("g2_l6", g2, [(279290, 534500), (279560, 534520), (279830, 534500)], D, **H)
    A("el_a", "street of Elekahia", [(279290, 532480), (279600, 532480), (279900, 532500), (280200, 532520), (280550, 532540), (280900, 532560), (281230, 532570)], C, **B); grid("el", "street of Elekahia", 279480, 532680, 0.0, (0, 220, 440, 660, 880, 1100, 1320), (0, 200, 400), wide=(("u", 3),), run=dict(ns3=(690, 310), ew1=(330, 285)), **T); A("el_l5", "street of Elekahia", [(279600, 532480), (279600, 532240), (279600, 532000)], D, **T); A("el_l6", "street of Elekahia", [(280660, 532540), (280660, 532260), (280660, 532000)], D, **T)
    rm = "street of Rumuomasi"; grid("rm", rm, 280130, 534330, 0.0, (0, 230, 460, 690), (0, 210, 400), run=dict(ns2=(250, 0), ns1=(0, 165), ew1=(300, 195)), **T); 
    # ---- Trans Amadi: works and warehouses
    ta = "street of Trans Amadi"; grid("ta", ta, 281560, 532080, -20.0, (0, 300, 620, 940, 1240), (0, 290, 600, 900, 1200), prof=C, run=dict(ns0=(320, 0), ns2=(860, 0)), **W); A("ta_l3", ta, [(281970, 533320), (281800, 533600), (281600, 533890)], C, **W); A("ta_l4", ta, [(281380, 532410), (281320, 532380)], C, **W)
    am = "street of Amadi"; grid("am", am, 281480, 529900, 0.0, (0, 240, 480, 720, 960, 1220), (0, 260, 520, 800, 1100), wide=(("v", 3), ("u", 3)), run=dict(ew3=(0, 440), ns3=(0, 590)), **T); A("am_l3", am, [(280180, 530220), (280420, 530300), (280700, 530390), (281000, 530500), (281260, 530540), (281480, 530560)], C, **B); A("am_l4", am, [(280180, 530600), (280200, 530400), (280180, 530220), (280120, 529910)], D, **B)
    ab = "street of Abuloma"; grid("ab", ab, 282150, 528500, 0.0, (0, 240, 480, 720, 960), (0, 230, 460, 700, 940, 1180), wide=(("v", 3), ("u", 2)), run=dict(ns2=(0, 230), ew3=(0, 225)), **T); A("ab_l3", ab, [(283300, 528720), (283600, 528450), (284000, 528350), (284300, 528350)], C, **T); 
    # ---- the north-east: Rumuogba, Woji, Elelenwo
    rg = "street of Rumuogba"; grid("rg", rg, 282300, 535050, 22.0 - 44.0, (0, 230, 460, 700, 940, 1180), (0, 200, 420), wide=(("u", 3),), **T); A("rg_l1", rg, [(282500, 535760), (282450, 535440)], C, **T); A("rg_l2", rg, [(283600, 536220), (283560, 535920)], C, **T); A("rg_l3", rg, [(282980, 535310), (283050, 534930)], C, **T)
    wj = "street of Woji"; grid("wj", wj, 284200, 533500, 0.0, (0, 240, 480), (0, 230, 460, 700, 960, 1240), wide=(("v", 3), ("u", 2)), run=dict(ew3=(235, 0), ns2=(0, 595)), **T); 
    ev = "street of Elelenwo"; grid("ev", ev, 284150, 535640, 0.0, (0, 240, 480, 720, 960), (0, 210, 430, 650), wide=(("v", 1), ("u", 2)), run=dict(ns2=(315, 290), ew1=(0, 305)), **T); 
    
    A("sh_n", "street behind the estate", [(284720, 537580), (284400, 537560), (283900, 537480), (283300, 537450), (282700, 537350), (282400, 537000), (282300, 536550), (282100, 536100), (282000, 535560)], C, **T); A("on_l3", "street of Rumuodara", [(282700, 537350), (282700, 537850)], C, **T)
    c.network(); c.water(DATA["rings"]); c.close_roads(); HB.reserve(c, PORT); [HB.block(c, P(*q[:2]), 96.0, 84.0, q[2]) for q in PARKS]
    import numpy as np
    def disc(e, n, r): x, z = P(e, n); t = np.arange(-r, r, 1.5); gx, gz = np.meshgrid(t, t); k = gx ** 2 + gz ** 2 < r * r; c._mark(x + gx[k], z + gz[k], 4)
    disc(*STADIUM, 125.0)
    for e0, n0, e1, n1 in OPEN: c.reserve((*P(e0, n0), *P(e1, n1)))
    lm = lambda prop, street, e, n, side, back, tag, **k: c.landmark(prop, *[L(prop, 1.0, tag)[q] for q in ("widthM", "depthM")], street, P(e, n), side, back, tag, **k)
    lm("abuja_ministry_a", "azikiwe", 279850, 527980, 1, 12.0, "secretariat"); lm("lagos_tower_rib_a", "azikiwe", 280080, 527760, 1, 10.0, "point_block"); lm("kano_government_offices_a", "azikiwe", 280290, 527650, -1, 10.0, "government_house"); lm("rg_ngs_church_hall_a", "aggrey", 280850, 526645, 1, 6.0, "cathedral"); lm("kano_market_neighbourhood_a", "aggrey", 281650, 526640, -1, 5.0, "town_market")
    lm("kano_market_neighbourhood_a", "ikwerre", 277760, 530230, 1, 5.0, "mile_one_market"); lm("kano_motor_park_a", "ikwerre", 277080, 531100, -1, 6.0, "motor_park"); lm("kano_hospital_general_a", "gra_a", 279680, 528560, -1, 9.0, "hospital"); lm("kano_hotel_a", RID, 279290, 532100, -1, 8.0, "hotel"); lm("kano_supermarket_a", RID, 278990, 533300, 1, 8.0, "supermarket"); lm("rg_ngs_church_hall_a", RID, 281300, 535260, 1, 8.0, "church_hall"); lm("kano_motor_park_a", RID, 286000, 537180, -1, 6.0, "motor_park_e")
    c.landmark("port_silos_a", *SIZE["port_silos_a"], RID, P(279300, 527200), -1, 10.0, "silos"); c.landmark("port_tanks_a", *SIZE["port_tanks_a"], "harbour_road", P(279150, 526000), 1, 9.0, "tanks_a"); c.landmark("port_tanks_a", *SIZE["port_tanks_a"], RID, P(278800, 526100), -1, 9.0, "tanks_b")
    c.fabric(STYLES); c.infill(STYLES, "town"); return c, main


OPEN = [(279260, 528880, 280180, 529420), (278480, 529560, 278780, 529760), (281150, 535550, 281560, 536100)]                 # the golf course, Isaac Boro Park, the pleasure park
PARKS = [(278790.0, 526470.0, 285.0), (278702.0, 526328.0, 278.0)]    # the yards of waiting trucks and boxes south of the quay
LANDING = (P(278585, 525650), P(278620, 525985))                                                 # the shore between the two quays: small boats
PORT = dict(quays=[dict(id="n", line=QUAY_N, cranes=[120, 250, 420, 560, 700, 830], ships=[("a", 430.0, 5), ("b", 850.0, 5)]), dict(id="s", line=QUAY_S, cranes=[150, 330], ships=[("b", 470.0, 5)])],
            masts=U([(278930, 526760), (279060, 526920), (279230, 527200), (278720, 525300)]), gantries=[])
CHANNEL = U([(278420, 525000), (278370, 525500), (278420, 526000), (278480, 526400), (278560, 526800), (278740, 527120), (278930, 527420), (279060, 527660), (279050, 527850), (278902, 527962), (279009, 527761), (278894, 527441), (278688, 527181), (278490, 526834), (278395, 526445), (278315, 525999), (278270, 525500), (278300, 525000)])
FLEETS = [dict(id="ferries", props=["port_boat_ferry_a"], path=CHANNEL, speed=6.5, count=2), dict(id="bananas", props=["port_boat_banana_a"], path=CHANNEL, speed=8.5, count=4), dict(id="tug", props=["port_boat_tug_a"], path=U([(278480, 526150), (278540, 526550), (278680, 526900), (278620, 526950), (278440, 526600), (278400, 526200)]), speed=2.6, count=1),
          dict(id="canoes_n", props=["port_boat_canoe_a"], path=U([(278325, 527971), (278649, 527982), (278900, 527985), (278640, 527970), (278300, 527900), (277946, 527777), (277916, 527750)]), speed=0.8, count=6), dict(id="canoes_c", props=["port_boat_canoe_a"], path=U([(279541, 525385), (279962, 525613), (280377, 525812), (280649, 525983), (280632, 525946), (280311, 525777), (279891, 525596), (279542, 525375)]), speed=0.8, count=8),
          dict(id="bananas_c", props=["port_boat_banana_a"], path=U([(281180, 528300), (281200, 528900), (281330, 529300), (281316, 529380), (281187, 528988), (281122, 528400), (281230, 527900), (281298, 527949)]), speed=6.0, count=3)]
ZONES = [("okrika side", (4600, -5200, 6900, -2700), 86.0, 0.5, ["lokoja_bungalow_rust_a"] * 3 + ["lokoja_storey_rust_a", "lagos_tenement_c"]), ("north", (-3000, 9100, 6500, 10600), 92.0, 0.5, ["lokoja_bungalow_rust_a", "lagos_tenement_c", "kano_duplex_a"]), ("west", (-6400, 1200, -4300, 8200), 90.0, 0.5, ["lokoja_bungalow_rust_a", "lagos_tenement_c", "kano_duplex_a"])]
MANGROVE = [[(276200, 526300), (277600, 527200), (278500, 527700), (278650, 527480), (278250, 526700), (278080, 525800), (278000, 524900), (277700, 524700), (276900, 525000), (276300, 525600)], [(277700, 528100), (278150, 528150), (278150, 529050), (277650, 528700)], [(279750, 524950), (280500, 525100), (280750, 525750), (280500, 525850), (279800, 525450), (279600, 525250)], [(281700, 525900), (282000, 525500), (281650, 525250), (281350, 525500)][:0], [(282250, 527250), (283900, 527250), (284000, 526200), (283300, 525750), (283050, 526500), (282700, 527050)]]
TROUBLES = [("harbour_holes", (278860, 526400), (278790, 525900), "broken", 3, "both"), ("aba_works", (278850, 533600), (279090, 533050), "works", 2, "right")]


def route(c, main):
    mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]; way = lambda i, n, e, nn: dict(id=i, name=n, kind="district", s=round(at(e, nn), 1)); g0, g1 = main.gate
    r = LG.finish(c, main, "Port Harcourt: Aba Road, the port and the old township",
        "PORT HARCOURT. Aba Road from Rumuokwurusi past the Shell estate, Garrison and Isaac Boro Park to the port on the Bonny River, with the old township, Diobu, D-Line, both residential areas and Trans Amadi, true to scale and position (river, creeks, quays and main roads from a free Sentinel-2 picture); the smaller streets are simplified. Landmarks are interpretations; no company is shown. Not a survey.", 7351,
        {"from": "Rumuokwurusi", "to": "The port and the river road", "status": "planned", "worldMapRouteId": "abuja-port-harcourt", "realRoadKm": round(mc.length / 1000, 1), "gameLengthKm": round(mc.length / 1000, 2), "networkKm": round(sum(s.curve.length for s in c.streets) / 1000, 1), "elevationSource": "design (near-flat ground)", "notes": "docs/PORT_HARCOURT_CITY.md. " + DATA["source"]},
        DATA, "portharcourt_skyline.json", lambda s: "kano_arterial", lambda s: "industrial" if g0 < s < g1 else "urban", [],
        [dict(id="wp_rumuokwurusi", name="Rumuokwurusi", kind="district", s=0.0), way("wp_airforce", "Air Force junction", 280750, 535000), way("wp_garrison", "Garrison", 279300, 531980), way("wp_park", "Isaac Boro Park", 278460, 529730), dict(id="wp_port", name="The port", kind="district", s=round(g0 + 80, 1)), way("wp_river", "River road", 278815, 525650)], ZONES)
    r["terrain"]["materialByZone"] = "garden"      # the delta is green: grass over red-brown earth, not the sand and worn concrete of Lagos
    q = next(k for k in r["propRules"] if k["id"] == "lights_bridge2"); r["propRules"].append(dict(q, id="lights_port", profiles="port_yard", spacingMin=52.0, spacingMax=52.0));
    HB.furnish(c, r, PORT, FLEETS, WATER_Y, main); sx, sz = P(*STADIUM)
    r["props"] += [q for q in (AB.free(c, "stand_%s" % k, "kaduna_grandstand_a", (sx + dx, sz), yaw) for k, dx, yaw in (("w", -62.0, 90.0), ("e", 62.0, -90.0))) if q]
    r["sites"] = [AB.plate(c, "stadium_pitch", "Stadium", P(*STADIUM), 0.0, 72.0, 108.0, "gravel")] + [AP.truck_park(c, "park_" + "abc"[k], e, n, 90.0, 78.0, y, P) for k, (e, n, y) in enumerate(PARKS)] + HB.apron(c, PORT); AP.boat_landing(c, r, LANDING)
    poly = lambda p: [v for q in U(p) for v in q]
    r["woods"] = [dict(id="mangrove_%d" % k, xz=poly(p), trees=26.0, size=5.0, seed=61 + k) for k, p in enumerate(MANGROVE) if p]
    off = [v for e, n, d in ((279000, 527000, 330.0), (278900, 526700, 260.0), (278680, 525300, 380.0), (280600, 533620, 130.0)) for v in (*P(e, n), d)]
    r["greenery"] = dict(kinds=[dict(prop="rg_ngn_tree_large_shade_a", weight=1.2, room=5.0), dict(prop="rg_ngn_tree_street_broadleaf_a", weight=1.0, room=3.5), dict(prop="lagos_palm_coconut_a", weight=0.9, room=3.0)], perHectare=14.0, patch=150.0, bare=0.35, margin=4.0, keepOff=off)
    r["troubles"] = [dict(id=i, corridor="", kind=k, **{"from": round(at(*a), 1), "to": round(at(*b), 1)}, severity=v, side=w) for i, a, b, k, v, w in TROUBLES]
    for t in r["troubles"]:
        for p, s in zip(r["controlPoints"], mc.knots):
            if t["kind"] == "broken" and t["from"] - 20 < s < t["to"] + 5: p["surface"] = "damaged"
    return r


if __name__ == "__main__":
    sys.exit(LG.save(*build(), route))
