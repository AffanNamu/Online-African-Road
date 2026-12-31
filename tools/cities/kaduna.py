#!/usr/bin/env python3
"""KADUNA: the highway from Kawo, Ahmadu Bello Way, Murtala Square, the central market and three bridges over the River Kaduna (docs/KADUNA_CITY.md).
True positions and true scale: the river, the bridges, the main roads and the open spaces are read from a free Sentinel-2 picture (27 December 2024); the smaller streets are SIMPLIFIED and carry no names. The ground is near-flat.
Buildings: the Kaduna, Abuja and Lagos kits (tools/blender/lagos_kit) with Kano's. Run from the repository root:  python3 tools/cities/kaduna.py [--check] [--plan file.png]"""
import json, math, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import citygen as G                                                    # noqa: E402
import lagos as LG                                                     # noqa: E402
import abuja as AB                                                     # noqa: E402
from lagos import L, S, tower                                         # noqa: E402
from citygen import E, City, Curve, Y                                  # noqa: E402

RID = "ng-kaduna-city"; E0, N0 = 329000.0, 1165000.0; WATER_Y, DECK = 6.6, 14.2                         # the frame: metres from this point of UTM zone 32 N
SOURCE = "River, bridges, main roads and open spaces read from Copernicus Sentinel-2 imagery of 27 December 2024 (free and open data; contains modified Copernicus Sentinel data 2024)."
U = lambda pts: [(round(e - E0, 1), round(n - N0, 1)) for e, n in pts]
P = lambda e, n: (round(e - E0, 1), round(n - N0, 1))
# the river from west to east: middle (E, N) and half its width with the sand banks
RIVER = [((325700, 1158900), 60), ((325900, 1159500), 60), ((326060, 1160300), 60), ((326150, 1160850), 60), ((326160, 1161250), 58), ((326400, 1161490), 56), ((326731, 1161480), 56), ((326981, 1161330), 58), ((327135, 1161170), 60), ((327269, 1160981), 60), ((327385, 1160769), 60), ((327558, 1160600), 62),
         ((327769, 1160535), 62), ((328154, 1160519), 58), ((328577, 1160570), 62), ((328808, 1160500), 72), ((329000, 1160340), 80), ((329154, 1160130), 80), ((329330, 1159960), 80), ((329600, 1159930), 80), ((329899, 1160040), 85), ((330192, 1160269), 95), ((330500, 1160620), 105), ((330808, 1160900), 110), ((331115, 1161130), 105),
         ((331462, 1161480), 85), ((331673, 1161846), 72), ((331885, 1162115), 66), ((332040, 1162385), 62), ((332140, 1162731), 62), ((332308, 1163154), 64), ((332462, 1163538), 66), ((332596, 1163980), 66), ((332758, 1164480), 66), ((332985, 1164825), 66), ((333115, 1165215), 66), ((333300, 1165500), 80), ((333668, 1165800), 80), ((333960, 1166320), 70),
         ((334220, 1166840), 66), ((334447, 1167360), 66), ((334512, 1167880), 64), ((334382, 1168335), 60), ((333993, 1168562), 60), ((333343, 1168660), 60), ((332953, 1168855), 60), ((332758, 1169245), 60), ((332720, 1169700), 60), ((332888, 1170025), 60), ((333343, 1170285), 62), ((333993, 1170545), 62), ((334577, 1170870), 62), ((335600, 1171400), 62)]

SHOP = [L("rg_ngn_shop_row_roadside_a", 1.2, "shop_row"), L("rg_ngn_phone_shops_a", 0.9, "phone_shops"), L("rg_ngn_pharmacy_a", 0.6, "pharmacy"), L("lagos_market_house_a", 0.8, "market_house"), L("kano_midrise_apartments_a", 0.9, "apartments"), L("lagos_office_mid_a", 0.6, "office_a"), L("kano_bank_a", 0.3, "bank")]
ABW = [L("lagos_office_mid_a", 1.0, "office_a"), L("lagos_office_mid_b", 1.0, "office_b"), L("kaduna_office_dark_a", 0.7, "office_dark"), L("kano_office_block_a", 0.9, "kano_office"), L("kano_bank_a", 0.7, "bank"), L("abuja_ministry_b", 0.35, "ministry_court"), L("kano_hotel_a", 0.3, "hotel"), tower("crate", 0.18), tower("old", 0.22), L("rg_ngn_phone_shops_a", 0.5, "phone_shops"), L("rg_ngn_pharmacy_a", 0.4, "pharmacy")]
CIVIC = [L("kano_government_offices_a", 1.0, "government"), L("abuja_ministry_b", 0.8, "ministry_court"), L("abuja_ministry_a", 0.35, "ministry"), L("kano_school_a", 0.9, "school"), L("kano_hospital_general_a", 0.5, "hospital"), L("lagos_office_mid_b", 0.5, "office_b"), L("kano_duplex_a", 0.5, "duplex")]
GRA = [L("kano_duplex_a", 1.4, "duplex"), L("aro_villa_2storey_hip_a", 1.5, "villa"), L("kano_midrise_apartments_a", 0.4, "apartments")]
TOWN = [L("kano_midrise_apartments_a", 0.9, "apartments"), L("kano_duplex_a", 1.1, "duplex"), L("rg_ngn_shop_row_roadside_a", 0.6, "shop_row"), L("aro_villa_2storey_hip_a", 0.8, "villa"), L("lagos_tenement_c", 0.35, "tenement_c"), L("lagos_tenement_e", 0.35, "tenement_e"), L("lagos_office_mid_a", 0.2, "office_a")]
WORSHIP = [L("rg_ngn_mosque_small_a", 1.2, "mosque_small"), L("rg_ngn_mosque_small_b", 1.2, "mosque_small"), L("rg_ngn_mosque_medium_a", 0.8, "mosque_medium"), L("rg_ngs_chapel_a", 0.8, "chapel"), L("rg_ngs_church_parish_a", 0.6, "church_parish")]
STYLES = {"abw": S(ABW, (6.0, 11.0), (2.5, 8.0), 160.0, 0.95, WORSHIP[2:], 6), "shops": S(SHOP, (3.5, 6.0), (0.8, 3.5), 130.0, 0.97, WORSHIP, 3, rows=2), "civic": S(CIVIC, (8.0, 14.0), (6.0, 14.0), 190.0, 0.88), "gra": S(GRA, (6.0, 10.0), (5.0, 10.0), 130.0, 0.9, WORSHIP, 6, rows=2),
          "town": S(TOWN, (3.5, 6.0), (1.5, 4.5), 120.0, 0.96, WORSHIP, 3, rows=2)}


def banks():
    """The land outlines (clockwise): the two banks of the river, each closed far outside the map."""
    c = Curve(U([p for p, _ in RIVER])); import numpy as np
    w = np.interp(c.s, c.knots, [h for _, h in RIVER]); left, right = [], []
    for s in np.arange(0.0, c.length, 22.0):
        (x, z), (dx, dz) = c.at(s), c.dir(s); h = float(np.interp(s, c.s, w)) + 7.0 * math.sin(s / 61.0) + 4.0 * math.sin(s / 23.0 + 1.0)
        left.append((round(x - dz * h, 1), round(z + dx * h, 1))); right.append((round(x + dz * h, 1), round(z - dx * h, 1)))
    far = 16000.0; north = left + [(far, left[-1][1]), (far, far), (-far, far), (-far, left[0][1])]; south = right[::-1] + [(-far, right[0][1]), (-far, -far), (far, -far), (far, right[-1][1])]
    return [r if LG.area(r) < 0 else r[::-1] for r in (north, south)]


def bridge(pts, middle, reach, ramp=175.0, every=44.0):
    """The road's points with a hump over the river: level for `reach` metres each side of `middle`, eased ramps of `ramp` metres. Returns points, heights and the stretch that stands on the deck."""
    c = Curve(pts); m = c.nearest(middle)[0]; a, b, d, f = m - reach - ramp, m - reach, m + reach, m + reach + ramp; e = lambda t: 0.0 if t <= 0 else 1.0 if t >= 1 else t * t * (3 - 2 * t); n = round(ramp / every)
    marks = [q + (r - q) * k / n for q, r in ((a, b), (d, f)) for k in range(n + 1)] + [m]; ss = sorted(marks + [s for s in c.knots if all(abs(s - k) > 32.0 for k in marks)]); ss = [s for s in ss if 0 <= s <= c.length]
    h = lambda s: Y + (DECK - Y) * min(e((s - a) / ramp), e((f - s) / ramp)); return [tuple(round(v, 2) for v in c.at(s)) for s in ss], [round(h(s), 3) for s in ss], c


def on_deck(curve):
    import numpy as np
    s = np.arange(0.0, curve.length, 1.0); k = [t for t in s if curve.height(t) > Y + 1.7]; return round(float(k[0]), 1), round(float(k[-1]), 1)


def profiles():
    out = [p for p in AB.profiles() if p["id"] != "abuja_expressway"]; av = next(p for p in out if p["id"] == "abuja_avenue")
    out.append(dict(av, id="kaduna_bridge", medianStyle="painted", vergeWidth=0.6, sidewalkWidth=1.6)); return out


def build():
    c = City(RID, profiles(), (-3000.0, -6500.0, 4700.0, 5900.0))
    M = U([(330031, 1170500), (329922, 1170156), (329750, 1169656), (329641, 1169250), (329588, 1168875), (329609, 1168500), (329672, 1168188), (329744, 1167781), (329812, 1167375), (329850, 1167094), (329844, 1166840), (329734, 1166620), (329500, 1166430), (329250, 1166219), (329062, 1166020), (328844, 1165915), (328594, 1165844), (328406, 1165725), (328250, 1165550),
           (328140, 1165344), (328105, 1165125), (328112, 1164875), (328146, 1164500), (328177, 1164000), (328200, 1163558), (328219, 1163154), (328250, 1162808), (328272, 1162440), (328225, 1162230), (328100, 1162030), (327808, 1161660), (327577, 1161340), (327420, 1161145), (327269, 1160981), (327110, 1160800), (327010, 1160600), (326965, 1160380), (326965, 1160000), (327000, 1159600), (327030, 1159250), (327080, 1158900)])
    pts, ys, _ = bridge(M, P(327269, 1160981), 82.0); main = c.street(RID, "Kawo, Ahmadu Bello Way and Kaduna Bridge", pts, "abuja_avenue", ys, main=True); mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]
    s1, s2, s3, s4 = at(329850, 1167094), at(329062, 1166000), at(328105, 1165125), at(327577, 1161340); main.deck = on_deck(mc)
    main.left = [("town", 0.0, s1 - 40), ("abw", s1 + 40, s2), ("civic", s2, s3 - 60), ("abw", s3, s4 - 60), ("town", main.deck[1] + 60, 1e6)]; main.right = [("civic", at(329641, 1169250), s1 - 40), ("town", s1 + 40, s2), ("shops", s2, s3), ("abw", s3, s4 - 60), ("town", main.deck[1] + 60, 1e6)]
    A = lambda i, n, p, prof, **k: c.street(i, n, U(p), prof, **k); R, C, D = "kano_arterial", "kano_collector", "kano_local"; both = lambda s: dict(left=s, right=s); T, H, B, V = both("town"), both("gra"), both(["shops"]), both("civic")

    def over(i, n, p, middle, reach, ramp=175.0, **k):                                                # a street with a bridge of its own
        q, y, _ = bridge(U(p), P(*middle), reach, ramp); st = c.street(i, n, q, R, y, **k); a, b = on_deck(st.curve); st.decks = [(a, b)]; return st
    # ---- the through roads
    A("ring_n", "northern ring road", [(327000, 1167469), (327500, 1167031), (328094, 1166797), (328875, 1166797), (329438, 1166969), (329850, 1167094), (330250, 1167062), (330625, 1167031), (331062, 1166906), (331500, 1166719), (331950, 1166560)], R, left=["town"], right=["town"])
    over("square_n", "road past Murtala Square to the eastern bridge", [(328700, 1165010), (329000, 1165115), (329250, 1165160), (329500, 1165190), (329720, 1165130), (329850, 1164960), (329915, 1164710), (330038, 1164462), (330192, 1164000), (330346, 1163538), (330500, 1163100), (330700, 1162800), (331000, 1162500), (331250, 1162330), (331440, 1162170), (331580, 1161985), (331673, 1161846), (331780, 1161700), (331950, 1161450), (332080, 1161150), (332154, 1160900), (332290, 1160450), (332360, 1159900)], (331673, 1161846), 78.0, left=["civic", "gra", "town"], right=["abw", "shops", "town"])
    A("independence", "Independence Way", [(329055, 1166010), (329281, 1165875), (329406, 1165719), (329438, 1165500), (329500, 1165190)], C, **V)
    A("junction", "Junction Road", [(327590, 1161355), (328038, 1161410), (328500, 1161500), (328962, 1161596), (329577, 1161692), (329962, 1161788), (330346, 1161846), (330750, 1162050), (330920, 1162230), (331010, 1162420), (331060, 1162560)], R, left=["shops"], right=["town"])
    A("market_way", "avenue to the central market", [(329010, 1165118), (329045, 1164800), (329077, 1164423), (329192, 1163923), (329269, 1163462), (329327, 1163115), (329423, 1162692), (329481, 1162385), (329558, 1161962), (329577, 1161692)], R, left=["abw", "shops"], right=["abw", "shops"])
    over("south_bridge", "southern bridge", [(328640, 1161532), (328700, 1161250), (328690, 1160980), (328620, 1160760), (328570, 1160570), (328520, 1160330), (328440, 1160000), (328330, 1159650)], (328570, 1160570), 72.0, left=["town"], right=["town"])
    A("south_link", "road south of the river", [(326985, 1159790), (327400, 1159730), (327900, 1159720), (328350, 1159715), (328800, 1159500), (329300, 1159420)], C, **T)
    # ---- the government quarter round Lugard Hall and Murtala Square
    A("crescent_w", "western crescent", [(328790, 1165895), (328745, 1165700), (328745, 1165480), (328790, 1165260), (328850, 1165070)], D, **V); A("crescent_e", "eastern crescent", [(329030, 1165995), (329110, 1165700), (329125, 1165430), (329120, 1165140)], D, **V)
    A("lugard_drive", "drive before Lugard Hall", [(328765, 1165342), (328870, 1165342), (328968, 1165342), (329060, 1165342), (329122, 1165342)], D)
    A("square_s", "road south of Murtala Square", [(328146, 1164470), (328400, 1164440), (328654, 1164404), (329077, 1164423), (329385, 1164500), (329640, 1164590), (329920, 1164690)], C, left=["civic", "abw"], right=["abw", "gra"])
    A("rabah", "street north-east of the square", [(329345, 1165800), (329600, 1165930), (330000, 1166141), (330531, 1166406), (331000, 1166438), (331500, 1166375), (331950, 1166300)], C, **H)
    A("ns_e", "street of the government quarter", [(330750, 1166425), (330719, 1165625), (330641, 1165312), (330600, 1164900), (330660, 1164562), (330577, 1164154), (330510, 1163860), (330590, 1163640)], C, **H)
    A("gq_a", "street of the government quarter", [(330020, 1166150), (330080, 1165800), (330080, 1165400), (330030, 1165000), (329905, 1164760)], D, **H); A("gq_b", "street of the government quarter", [(329465, 1165370), (329760, 1165400), (330080, 1165400), (330650, 1165350), (331130, 1165400), (331700, 1165450)], D, **H)
    A("gq_c", "street of the government quarter", [(331000, 1166438), (331080, 1165900), (331130, 1165400), (331160, 1164900), (331100, 1164500), (331038, 1164070)], C, **H); A("gq_d", "street of the government quarter", [(329980, 1164570), (330300, 1164850), (330600, 1164900), (331160, 1164900), (331700, 1164950)], D, **H)
    A("gq_e", "street of the government quarter", [(330080, 1165780), (330400, 1165760), (330725, 1165740), (331095, 1165770), (331700, 1165850)], D, **H); A("gq_f", "street of the government quarter", [(330160, 1164080), (330570, 1164130), (330850, 1164300), (331090, 1164450), (331650, 1164500)], D, **H)
    # ---- the market town between Ahmadu Bello Way and the avenue
    A("golf_s", "road south of the golf course", [(328215, 1163220), (328808, 1163288), (329300, 1163330), (329769, 1163423), (330346, 1163519), (330577, 1163692), (331038, 1164038), (331500, 1164250)], C, left=["shops", "town"], right=["shops", "town"]); A("golf_w", "street by the golf course", [(328200, 1163620), (328654, 1163665), (329231, 1163762), (329450, 1163790)], C, **B)
    A("mk_a", "market street", [(328250, 1162810), (328800, 1162790), (329395, 1162810)], C, **B); A("mk_b", "market street", [(328272, 1162430), (328850, 1162420), (329470, 1162435)], C, **B); A("mk_c", "market street", [(328115, 1162050), (328560, 1162020), (328990, 1162030), (329540, 1162050)], D, **B)
    A("mk_ns1", "market street", [(328500, 1163260), (328530, 1162800), (328560, 1162425), (328560, 1162020), (328545, 1161515)], D, **B); A("mk_ns2", "market street", [(328960, 1163305), (328960, 1162790), (328980, 1162420), (328990, 1162030), (328990, 1161600)], D, **B)
    A("ab_a", "street west of the avenue", [(328650, 1164405), (328640, 1164000), (328654, 1163665), (328660, 1163270)], D, **B); A("ab_b", "street west of the avenue", [(328165, 1164030), (328640, 1164030), (329165, 1164040)], D, **B)
    A("se_a", "street of the south-east", [(329330, 1163110), (329800, 1163080), (330480, 1163130)], C, **T); A("se_b", "street of the south-east", [(329430, 1162660), (329900, 1162640), (330300, 1162680), (330720, 1162780)], C, **T); A("se_c", "street of the south-east", [(329520, 1162190), (329950, 1162180), (330450, 1162230), (330930, 1162330)], D, **T)
    A("se_ns1", "street of the south-east", [(329820, 1163430), (329800, 1163080), (329900, 1162640), (329950, 1162180), (329960, 1161790)], D, **T); A("se_ns2", "street of the south-east", [(330250, 1163120), (330300, 1162680), (330400, 1162225), (330350, 1161850)], D, **T)
    # ---- Tudun Wada, west of Ahmadu Bello Way
    A("tw_a", "street of Tudun Wada", [(328146, 1164520), (327600, 1164480), (327100, 1164350), (327030, 1163900), (327000, 1163500), (327040, 1162950), (327000, 1162480), (327060, 1162150)], C, **T); A("tw_b", "street of Tudun Wada", [(328200, 1163540), (327769, 1163520), (327000, 1163480), (326620, 1163460)], C, **B)
    A("tw_c", "street of Tudun Wada", [(327600, 1164480), (327640, 1164000), (327720, 1163520), (327690, 1163000), (327620, 1162500), (327560, 1162050), (327620, 1161640)], C, **T); A("tw_d", "street of Tudun Wada", [(328230, 1163010), (327690, 1163000), (327040, 1162950), (326640, 1162920)], D, **T); A("tw_e", "street of Tudun Wada", [(328270, 1162500), (327620, 1162500), (327000, 1162480), (326640, 1162440)], D, **T)
    A("tw_f", "street of Tudun Wada", [(328170, 1164020), (327640, 1164000), (327030, 1163900), (326700, 1163850)], D, **T); A("tw_g", "street of Tudun Wada", [(328130, 1164980), (327600, 1164950), (327150, 1164900)], C, **T); A("tw_h", "street of Tudun Wada", [(327950, 1163525), (327960, 1163000), (327950, 1162400)], D, **B)
    # ---- the north: Unguwan Shanu, Unguwan Rimi, the barracks
    A("rimi", "road to Unguwan Rimi", [(329705, 1167990), (330125, 1168240), (330531, 1168500), (330938, 1168781), (331500, 1169156)], C, **B); A("kawo_a", "street of Kawo", [(329930, 1170170), (330500, 1170230), (331200, 1170250), (331700, 1170240)], C, **T); A("kawo_b", "street of Unguwan Shanu", [(329645, 1169270), (330200, 1169300), (330700, 1169320), (331300, 1169340)], C, **T)
    A("kawo_c", "street of Unguwan Shanu", [(330500, 1170230), (330460, 1169800), (330420, 1169310), (330350, 1168860), (330290, 1168350)], D, **T); A("kawo_d", "street of Unguwan Shanu", [(329780, 1169760), (330460, 1169770), (331100, 1169790), (331650, 1169800)], D, **T); A("kawo_e", "street of Unguwan Shanu", [(331100, 1170245), (331100, 1169790), (331120, 1169330), (331130, 1168920)], D, **T)
    A("kawo_f", "street of Unguwan Shanu", [(329590, 1168850), (330000, 1168850), (330350, 1168860), (330800, 1168690)], D, **T); A("nr_a", "street of Unguwan Rimi", [(329840, 1167230), (330300, 1167300), (330700, 1167400), (331200, 1167420), (331800, 1167400)], D, **H); A("nr_b", "street of Unguwan Rimi", [(329770, 1167620), (330300, 1167700), (330750, 1167850), (331250, 1167900), (331800, 1167900)], D, **T)
    A("nr_c", "street of Unguwan Rimi", [(330780, 1168670), (330760, 1168250), (330750, 1167850), (330700, 1167400), (330625, 1167030)], D, **T); A("nr_d", "street of Unguwan Rimi", [(331300, 1169030), (331260, 1168400), (331250, 1167900), (331200, 1167420), (331130, 1166870)], D, **T); A("nda", "road past the academy", [(329600, 1168480), (329000, 1168480), (328400, 1168350), (328280, 1167800), (328350, 1167250), (328500, 1166810)], C, **V)
    A("nw_a", "street of Tudun Nupawa", [(328594, 1165860), (328450, 1166250), (328420, 1166500), (328440, 1166790)], D, **T); A("nw_b", "street of Tudun Nupawa", [(328320, 1165640), (327900, 1165750), (327500, 1165900), (327250, 1166350), (327200, 1166900), (327270, 1167230)], D, **T); A("nw_c", "street of Tudun Nupawa", [(329230, 1166210), (328950, 1166380), (328450, 1166350), (327900, 1166300), (327290, 1166300)], D, **T)
    # ---- the south and the east bank
    A("so_a", "street of Barnawa", [(326965, 1160170), (327460, 1160160), (328000, 1160150), (328480, 1160120)], D, **T); A("so_b", "street of Barnawa", [(327040, 1159170), (327450, 1159160), (328000, 1159190), (328560, 1159240), (329050, 1159200)], C, **T); A("so_c", "street of Barnawa", [(327470, 1160290), (327460, 1160160), (327450, 1159730), (327450, 1159160), (327460, 1158800)], D, **T)
    A("so_d", "street of Barnawa", [(327990, 1160290), (328000, 1160150), (327990, 1159720), (328000, 1159190), (328010, 1158850)], D, **T); A("so_e", "street of Barnawa", [(328800, 1159505), (328790, 1159245), (328780, 1158880)], D, **T)
    A("ea_a", "street of the east bank", [(332175, 1160830), (332700, 1160850), (333300, 1160860)], C, **T); A("ea_b", "street of the east bank", [(331200, 1160290), (331700, 1160350), (332290, 1160400), (332800, 1160420), (333350, 1160410)], C, **T); A("ea_c", "street of the east bank", [(332040, 1161280), (332400, 1161360), (332720, 1161330), (332700, 1160850), (332790, 1160420), (332830, 1159950)], D, **T)
    c.network(); shore = banks(); c.water(shore); c.close_roads()
    import numpy as np
    def disc(e, n, r): x, z = P(e, n); t = np.arange(-r, r, 1.5); gx, gz = np.meshgrid(t, t); k = gx ** 2 + gz ** 2 < r * r; c._mark(x + gx[k], z + gz[k], 4)
    for e0, n0, e1, n1 in ((328885, 1165352, 329051, 1165600), (329110, 1164520, 329830, 1165080)): c.reserve((*P(e0, n0), *P(e1, n1)))       # the lawn of Lugard Hall, Murtala Square
    for e, n, r in ((327992, 1161130, 118.0), (329720, 1163950, 190.0), (329900, 1163720, 170.0), (329600, 1164230, 90.0)): disc(e, n, r)         # the stadium, the golf course
    lm = lambda prop, street, e, n, side, back, tag, **k: c.landmark(prop, *[L(prop, 1.0, tag)[q] for q in ("widthM", "depthM")], street, P(e, n), side, back, tag, **k)
    lm("lmk_kaduna_sultan_bello_mosque_a", RID, 329800, 1167560, -1, 9.0, "sultan_bello_mosque"); lm("abuja_ministry_a", RID, 328140, 1164250, -1, 10.0, "ministry_block"); lm("lagos_tower_crate_a", RID, 328190, 1163800, 1, 9.0, "tower_crate"); lm("lagos_tower_old_a", "market_way", 329150, 1164150, -1, 9.0, "tower_old"); lm("kano_hotel_a", "independence", 329435, 1165560, 1, 9.0, "hotel_square")
    for k, (e, n, side) in enumerate(((328660, 1162795, 1), (329080, 1162800, -1))): c.landmark("kano_market_neighbourhood_a", 40.44, 30.58, "mk_a", P(e, n), side, 5.0, "central_market_%d" % k)      # the central market, east of Ahmadu Bello Way (interpretation)
    c.fabric(STYLES); c.infill(STYLES, "town"); c.shore = shore; return c, main


ZONES = [("barnawa", (-600, -8800, 4300, -6500), 74.0, 0.6, ["kano_duplex_a", "aro_villa_2storey_hip_a"] * 3 + ["kano_midrise_apartments_a"]), ("kakuri", (-3600, -8800, -900, -6500), 80.0, 0.5, ["kano_midrise_apartments_a", "kano_duplex_a", "lagos_office_mid_a"]), ("east bank", (4700, -5200, 7000, 300), 78.0, 0.5, ["kano_duplex_a", "aro_villa_2storey_hip_a"] * 2 + ["kano_midrise_apartments_a"]),
         ("rigasa", (-6600, -2600, -3100, 2200), 70.0, 0.62, ["kano_duplex_a", "lagos_tenement_c", "aro_villa_2storey_hip_a"]), ("kawo", (-3200, 5900, 3600, 7200), 74.0, 0.55, ["kano_duplex_a", "kano_midrise_apartments_a", "aro_villa_2storey_hip_a"])]


def river_life(c, r):
    """What a river is for: canoes tied up below the bridge, fishermen drifting on both sides of it, traders on the bank."""
    line = Curve(U([p for p, _ in RIVER])); w = lambda s: float(__import__("numpy").interp(s, line.knots, [h for _, h in RIVER])); m = line.nearest(P(327269, 1160981))[0]; out = []
    def spot(s, k): (x, z), (dx, dz) = line.at(s), line.dir(s); return (round(x + dz * k, 1), round(z - dx * k, 1)), math.degrees(math.atan2(dx, dz))
    for n, (ds, side, inside) in enumerate(((-52.0, -1, 13.0), (-78.0, -1, 14.0), (58.0, 1, 13.0), (92.0, 1, 15.0), (74.0, -1, 14.0))): xz, h = spot(m + ds, side * (w(m + ds) - inside)); out.append(AB.free(c, "canoes_%d" % n, "lokoja_canoes_a", xz, h + 90.0))
    for n, (ds, side) in enumerate(((-60.0, -1), (-72.0, -1), (66.0, 1), (80.0, -1))): xz, h = spot(m + ds, side * (w(m + ds) + 24.0)); out.append(AB.free(c, "bank_%d" % n, ("lagos_street_traders_a", "lagos_street_traders_b")[n % 2], xz, h + 90.0 * (1 if side < 0 else 3)))
    loop = lambda a, b: [v for s, k in [(a + (b - a) * t / 6, 22.0) for t in range(7)] + [(b - (b - a) * t / 6, -24.0) for t in range(7)] for v in spot(m + s, k)[0]]
    r["fleets"] = [dict(id="fishers_%s" % n, kind="boat", props=["port_boat_canoe_a"], at=[0.0], path=loop(a, b), y=WATER_Y - 1.0, yaw=0.0, speed=0.9, loop=True, count=3, phase=0.1, dwell=0.0, cull=700.0) for n, a, b in (("up", 45.0, 420.0), ("down", -420.0, -45.0))]
    return [q for q in out if q]


def route(c, main):
    mc = main.curve; at = lambda e, n: mc.nearest(P(e, n))[0]; way = lambda i, n, e, nn: dict(id=i, name=n, kind="district", s=round(at(e, nn), 1)); a, b = main.deck
    r = LG.finish(c, main, "Kaduna: Kawo, Ahmadu Bello Way and the River Kaduna",
        "KADUNA. The highway from Kawo, Ahmadu Bello Way, Lugard Hall and Murtala Square, the market streets, Tudun Wada, Unguwan Rimi and three bridges over the River Kaduna, true to scale and position (river, bridges and main roads from a free Sentinel-2 picture); the smaller streets are simplified. Landmarks are interpretations from photographs. Not a survey.", 7332,
        {"from": "Kawo", "to": "Barnawa", "status": "planned", "worldMapRouteId": "kaduna-kano", "realRoadKm": round(mc.length / 1000, 1), "gameLengthKm": round(mc.length / 1000, 2), "networkKm": round(sum(s.curve.length for s in c.streets) / 1000, 1), "elevationSource": "design (near-flat ground, bridge decks estimated)", "notes": "docs/KADUNA_CITY.md. " + SOURCE},
        {"rings": c.shore}, "kaduna_skyline.json", lambda s: "kaduna_bridge" if a - 40 < s < b + 40 else "abuja_avenue", lambda s: "urban",
        [dict(id="kaduna_bridge", name="Kaduna Bridge", startS=a, endS=b, valleyDepth=0.0, deckThickness=1.5, pierSpacing=30.0, pierGaps=c.gaps, overRoad=True)],
        [dict(id="wp_kawo", name="Kawo", kind="district", s=0.0), way("wp_mosque", "Sultan Bello Mosque", 329800, 1167560), way("wp_lugard", "Lugard Hall", 328850, 1165915), way("wp_abw", "Ahmadu Bello Way", 328146, 1164500), way("wp_market", "Central Market", 328250, 1162810), way("wp_bridge", "Kaduna Bridge", 327577, 1161340), way("wp_south", "Barnawa", 326965, 1160000)], ZONES)
    r["terrain"].update(materialByZone="garden", hillAmplitude=0.35); r["water"].update(level=WATER_Y, bed=WATER_Y - 3.0, bank=14.0, shore="river")
    keep = {p["id"]: p for p in json.loads((G.MASTER / "ng-kano-city.route.json").read_text())["propRules"]}; tree, shade = "rg_ngn_tree_street_broadleaf_a", "rg_ngn_tree_large_shade_a"
    pr = [dict(keep["lights_arterial_median"], profiles="kano_arterial,abuja_avenue,kaduna_bridge"), dict(keep["lights_collector"]), dict(keep["lights_local"]), dict(keep["trees_collector"], prop=shade, spacingMin=34.0, spacingMax=60.0, side="both"),
          dict(keep["trees_arterial"], prop=shade, profiles="kano_arterial,abuja_avenue", offsetMin=1.0, offsetMax=2.6, spacingMin=30.0, spacingMax=52.0, presence=0.8), dict(keep["trees_arterial"], id="trees_avenue_b", prop=tree, profiles="abuja_avenue", offsetMin=1.0, offsetMax=2.6, spacingMin=34.0, spacingMax=60.0, presence=0.7),
          dict(keep["cars_parked"], exclusionMargin=0.1, clearOfPoles=True, clearDepth=1.8), dict(keep["shelters_collector"]), dict(keep["shelters_arterial"], profiles="kano_arterial,abuja_avenue"),
          dict(keep["cars_parked"], id="kiosks", prop="lagos_kiosks_a", side="both", profiles="kano_local,kano_collector", exclusionMargin=0.1, clearOfPoles=True, offsetMin=1.15, offsetMax=1.3, spacingMin=38.0, spacingMax=80.0, presence=0.7, clearLength=9.3, clearDepth=2.2)]
    r["propRules"] = pr; r["traffic"] = dict(densityScale=0.85, speedLimitScale=1.0, vehicleMix=["saloon_car", "minibus", "motorcycle", "tricycle_taxi", "truck"], network=True)
    put = lambda i, prop, e, n, yaw: AB.free(c, i, prop, P(e, n), yaw); m = at(327269, 1160981)
    hx, hn = 328968, 1165470                                                                           # Lugard Hall stands in its garden: lawns, a paved forecourt, a wall with railings to the drive (docs/KADUNA_CITY.md)
    garden = [("kaduna_lawn_a", hx + s * x, n, 180.0) for s in (-1, 1) for n in (1165369, 1165387) for x in (17.5, 39.0, 60.5)] + [("kaduna_lawn_a", hx + s * 52.0, n, 90.0) for s in (-1, 1) for n in (1165414, 1165437, 1165462)]
    garden += [("kaduna_railing_a", hx + s * (14.5 + 12.06 * k), 1165355.5, 180.0) for s in (-1, 1) for k in range(5)] + [("kaduna_railing_a", hx + s * 73.0, 1165361.8 + 12.06 * k, 90.0) for s in (-1, 1) for k in range(12)] + [("abuja_hedge_beds_a", hx + s * 5.9, n, -90.0 * s) for s in (-1, 1) for n in (1165372, 1165387)]
    r["props"] = [put("garden_%d" % k, *q) for k, q in enumerate(garden)] + river_life(c, r) + [put("lugard_hall", "lmk_kaduna_lugard_hall_a", 328968, 1165470, 180.0), put("stand_w", "kaduna_grandstand_a", 327905, 1161100, 90.0), put("stand_e", "kaduna_grandstand_a", 328085, 1161170, -90.0)] + [dict(id="rail_%d" % k, prop="kaduna_rail_span_a", text="", corridor="", s=round(m + 48.0 * (k - 1.5), 1), lateral=30.0, yawDeg=90.0, scale=1.0) for k in range(4)]
    r["sites"] = [AB.plate(c, "lugard_court", "Forecourt of Lugard Hall", P(hx, 1165428), 180.0, 66.0, 40.0), AB.plate(c, "lugard_walk", "Garden walk", P(hx, 1165381), 180.0, 8.0, 48.0), AB.plate(c, "murtala_square", "Murtala Square", P(329470, 1164800), 0.0, 96.0, 60.0)]
    r["greenery"] = dict(kinds=[dict(prop=shade, weight=1.2, room=5.0), dict(prop=tree, weight=1.0, room=3.5), dict(prop="rg_ngn_tree_street_broadleaf_b", weight=1.0, room=3.0)], perHectare=16.0, patch=170.0, bare=0.40, margin=3.5, keepOff=[*P(328968, 1165470), 48.0, *P(327995, 1161135), 105.0, *P(329470, 1164800), 150.0])
    return r


if __name__ == "__main__":
    sys.exit(LG.save(*build(), route))
