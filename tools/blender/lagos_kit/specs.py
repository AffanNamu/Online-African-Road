"""The Lagos kit's asset table (ids: rg_ngs_ = southern Nigeria, lagos_ = city specific, lmk_lagos_ = landmark). They are kept in a table of their own (_R), apart from the transport kit's."""
from __future__ import annotations
from transport_kit import registry as _REG
from . import patterns, towers as T, streets as S, worship as W, bridge as B, traders as TR, rank as K, abuja as A, kaduna as D, abuja_street as AS, lokoja as K2, yola as YO, port as PO, rail as RL, cattle as CT, garden as GD, roundabout as RB, ibadan as IB        # noqa: F401  (patterns registers the facades and colours)
from aro_blender import materials as AM
from transport_kit import surface as SB
AM.LIBRARY.setdefault("roof_tile_charcoal_l", ((0.16, 0.17, 0.18), 0.7, 0.0, 0.0, "surface bake only: charcoal roofing")); SB.PATTERN["roof_tile_charcoal_l"] = SB._roof_tile

_R: dict[str, dict] = {}


def spec(asset_id, *a, **k): _REG.spec(asset_id, *a, **k); _R[asset_id] = _REG.SPECS.pop(asset_id)


SZ, SM = (1024, 512, 256), (1024, 256, 128)
_T = [  # id, builder, half width, front y, back y, height, note, target
    ("lagos_tower_rib_a", T.tower_rib_a, 20.4, -13.0, 12.5, 55.0, "14-storey 1960s office slab: close pale ribs over dark blue panels, a banking hall in front", [41, 28, 64]),
    ("lagos_tower_band_a", T.tower_band_a, 16.0, -12.0, 13.0, 68.0, "18-storey office tower in deep ochre concrete bands with ribbon windows and an aerial", [32, 26, 84]),
    ("lagos_tower_black_a", T.tower_black_a, 19.0, -12.5, 18.0, 84.0, "22-storey black curtain-wall tower with a pale service core", [38, 32, 90]),
    ("lagos_tower_blue_a", T.tower_blue_a, 19.5, -12.0, 12.0, 68.0, "16-storey blue glass tower with a dark stone shaft", [39, 27, 70]),
    ("lagos_tower_white_a", T.tower_white_a, 18.0, -11.0, 11.5, 77.0, "20-storey white-ribbed block with a red crown band (no name on it)", [36, 25, 98]),
    ("lagos_tower_step_a", T.tower_step_a, 20.0, -18.0, 14.0, 121.0, "32-storey stepped telecommunications tower under a 38 m aerial", [40, 34, 160]),
    ("lagos_tower_crate_a", T.tower_crate_a, 22.5, -9.5, 10.0, 39.0, "10-storey government slab behind an egg-crate concrete sunshade", [45, 22, 43]),
    ("lagos_tower_glass_twin_a", T.tower_glass_twin_a, 28.0, -16.0, 12.5, 53.0, "two glass office towers on one podium", [57, 30, 57]),
    ("lagos_tower_flats_a", T.tower_flats_a, 15.0, -9.0, 9.0, 42.0, "12-storey flats with balconies, washing and air conditioners on every wall", [31, 20, 46]),
    ("lagos_tower_luxe_a", T.tower_luxe_a, 14.5, -16.0, 13.5, 93.0, "24-storey residential tower of white slabs and glass balconies", [31, 30, 98]),
    ("lagos_tower_old_a", T.tower_old_a, 16.5, -10.0, 11.0, 57.0, "15-storey stained concrete office tower of the 1980s with a stair tower and aerials", [30, 22, 72]),
]
for _i, _f, _hw, _y0, _y1, _h, _n, _t in _T: spec(_i, "buildings", _f, [(-_hw, _y0 + 2.0, 0.0, _hw, _y1, _h)], _n, target=_t, surface=SZ, version=1); _R[_i]["tall"] = True
_S = [
    ("lagos_tenement_a", S.tenement_a, 14, 12, 13.0, "three floors of balconies over shops, faded green render, rusted hipped roof"), ("lagos_tenement_b", S.tenement_b, 16, 13, 16.0, "four floors over shops, oxblood render, flat roof with tanks"),
    ("lagos_tenement_c", S.tenement_c, 12, 12, 10.0, "two floors over shops, sand render, blue aluminium roof"), ("lagos_tenement_d", S.tenement_d, 18, 14, 16.0, "four floors over shops, grey render, rusted roof"),
    ("lagos_tenement_e", S.tenement_e, 13, 12, 13.0, "three floors over shops, pink render, green roof"), ("lagos_tenement_f", S.tenement_f, 15, 12, 13.0, "three floors over shops, yellow render, flat roof"),
]
for _i, _f, _w, _d, _h, _n in _S: spec(_i, "buildings", _f, [(-_w / 2, -_d / 2 + 1.0, 0.0, _w / 2, _d / 2, _h)], "Lagos Island tenement: " + _n + " (generic signs)", target=[_w + 1.4, _d + 2, _h + 3], surface=SM, version=1)
spec("lagos_brazilian_house_a", "buildings", S.brazilian_a, [(-8.0, -6.4, 0.0, 8.0, 7.0, 9.0)], "Brazilian returnee house: two storeys, round arches with white mouldings, a scrolled pediment", target=[17, 15, 12], surface=SM, version=1)
spec("lagos_market_house_a", "buildings", S.market_house_a, [(-15.0, -5.6, 0.0, 15.0, 10.0, 14.4)], "four-storey market building with open galleries of goods on every floor", target=[31, 19, 18], surface=SM, version=1)
spec("lagos_office_mid_a", "buildings", S.office_mid_a, [(-11.0, -7.5, 0.0, 11.0, 9.0, 24.6)], "seven-storey office block with air conditioners, a lit ground floor and an aerial", target=[23, 19, 33], surface=SM, version=1)
spec("lagos_office_mid_b", "buildings", S.office_mid_b, [(-13.0, -7.5, 0.0, 13.0, 9.0, 31.4)], "nine-storey brown and white office block", target=[27, 19, 35], surface=SM, version=1)
spec("lmk_lagos_cathedral_marina_a", "buildings", W.cathedral_a, [(-13.5, -27.0, 0.0, 13.5, 28.0, 17.0), (-17.5, 6.0, 0.0, 17.5, 18.0, 15.0), (5.1, -32.9, 0.0, 13.9, -24.1, 33.0)], "the cathedral on the Marina, interpreted from photographs: grey render with white mouldings, a clock tower, lancets, buttresses, a crossing lantern", target=[37, 61, 39], surface=(2048, 512, 256), version=1)
spec("lmk_lagos_central_mosque_a", "buildings", W.central_mosque_a, [(-25.0, -19.0, 0.0, 25.0, 19.0, 11.0)], "the Central Mosque, interpreted from photographs: four minarets with arcaded drums and gold caps, a gold dome, an arcaded hall", target=[51, 39, 47], surface=(2048, 512, 256), version=1)
spec("rg_ngs_church_parish_a", "buildings", W.church_parish_a, [(-6.5, -9.0, 0.0, 6.5, 15.0, 8.0), (-2.6, -13.6, 0.0, 2.6, -8.6, 17.0)], "parish church: cream render, a blue roof, a bell tower with a spire, lancet windows (generic)", target=[21, 33, 28], surface=SM, version=1)
spec("rg_ngs_church_hall_a", "buildings", W.church_hall_a, [(-14.0, -8.0, 0.0, 14.0, 18.0, 10.0)], "modern assembly church: a wide hall with a glazed gable, white fins and a large cross (generic)", target=[34, 40, 17], surface=SM, version=1)
spec("rg_ngs_chapel_a", "buildings", W.chapel_a, [(-5.0, -5.0, 0.0, 5.0, 7.5, 5.0)], "small street church with a stepped gable and a red cross (generic)", target=[12, 14, 9], surface=(512, 256, 128), version=1)
spec("lmk_lagos_link_tower_a", "buildings", B.link_leg, [(-3.2, -9.0, 0.0, 3.2, 3.2, 26.0)], "one leg of the Link Bridge's tower with its half of the crossbeams, from the creek bed to the top (two make the tower)", target=[11, 29, 95], surface=(512, 256, 128), version=1); _R["lmk_lagos_link_tower_a"]["tall"] = True
for _i, _f in (("lmk_lagos_link_stays_near_a", B.stays_near), ("lmk_lagos_link_stays_far_a", B.stays_far)): spec(_i, "buildings", _f, [], "the Link Bridge's stay cables, white, half of the fan on one side of the tower", target=None, surface=None, version=1)
spec("lagos_street_traders_a", "props", TR.traders_a, [], "street traders under four umbrellas: tables of produce, basins on the kerb (generic)", target=[9.6, 2.3, 2.6], surface=(512, 256, 128), version=1)
spec("lagos_street_traders_b", "props", TR.traders_b, [], "street traders: two umbrellas, clothes rails, a row of shoes (generic)", target=[7.5, 2.3, 2.6], surface=(512, 256, 128), version=1)
spec("lagos_power_pole_a", "props", TR.power_pole_a, [(-0.17, -0.17, 0.0, 0.17, 0.17, 9.6)], "concrete power pole with crossarms, a fuse box and coils of wire", target=[2.2, 0.6, 9.8], surface=(256, 128, 64), version=1)
spec("lagos_danfo_rank_a", "props", K.danfo_rank_a, [(-7.7, -0.9, 0.0, -3.0, 0.9, 1.95), (-2.35, -0.9, 0.0, 2.4, 0.9, 1.95), (3.0, -0.9, 0.0, 7.75, 0.9, 1.95)], "three yellow minibuses with black stripes waiting at the kerb (generic, no make)", target=[15.6, 2.1, 2.6], surface=(512, 256, 128), version=1)
spec("lagos_keke_row_a", "props", K.keke_row_a, [(_x - 1.4, -0.68, 0.0, _x + 1.4, 0.68, 1.86) for _x in (-3.5, 0.0, 3.5)], "three yellow tricycle taxis waiting nose to tail at the kerb (generic, no make)", target=[10.0, 1.5, 2.0], surface=(512, 256, 128), version=1)
spec("lagos_kiosks_a", "props", K.kiosks_a, [(-4.6, -0.75, 0.0, 4.4, 0.95, 2.5)], "three painted steel lock-up kiosks, two open over their counters (generic)", target=[9.3, 2.7, 2.7], surface=(512, 256, 128), version=1)
spec("lagos_palm_coconut_a", "vegetation", K.palm_a, [(-0.2, -0.2, 0.0, 0.2, 0.2, 6.0)], "coconut palm, about 11 m, leaning", target=[7.5, 6.5, 11.5], surface=(512, 256, 128), version=1)
spec("lagos_palm_coconut_b", "vegetation", K.palm_b, [(-0.2, -0.2, 0.0, 0.2, 0.2, 5.0)], "coconut palm, about 8.5 m", target=[6.5, 6.5, 9.0], surface=(512, 256, 128), version=1)

spec("abuja_taxi_rank_a", "props", AS.taxi_rank_a, [(x - 2.3, -0.88, 0.0, x + 2.3, 0.88, 1.5) for x in (-5.4, 0.05, 5.45)], "three green taxis with a white band waiting at the kerb (generic, no make)", target=[15.5, 1.8, 1.6], surface=(512, 256, 128), version=1)
spec("abuja_hedge_beds_a", "props", AS.hedge_beds_a, [(-6.5, -0.8, 0.0, 6.5, 0.8, 0.95)], "clipped hedge with flowering bushes in two kerbed beds", target=[13.0, 1.6, 1.0], surface=(512, 256, 128), version=1)

_A = [  # Abuja (docs/ABUJA_CITY.md): id, builder, collision boxes, note, target, texture sizes, tag
    ("lmk_abuja_national_mosque_a", A.national_mosque_a, [(-29.0, -29.0, 0.0, 29.0, 29.0, 14.0)], "the National Mosque, interpreted from photographs: a ribbed eight-sided hall, a gold dome, four slim minarets with gold spires", [77, 77, 76], (2048, 512, 256), "mosque"),
    ("lmk_abuja_christian_centre_a", A.christian_centre_a, [(-36.0, -7.0, 0.0, 31.0, 23.0, 9.0), (-10.6, -21.6, 0.0, -1.4, -12.4, 60.0)], "the National Christian Centre, interpreted from photographs: a climbing salmon roof over rows of pointed arches, a cross-shaped tower with a glazed head", [76, 50, 76], (2048, 512, 256), "church"),
    ("lmk_abuja_national_assembly_a", A.national_assembly_a, [(-36.0, -14.0, 0.0, 36.0, 18.0, 24.0)], "the National Assembly, interpreted from photographs: a white colonnaded block under a green dome", [74, 41, 48], SZ, "office"),
    ("lmk_abuja_city_gate_a", A.city_gate_a, [(-16.3, -3.0, 0.0, -6.3, 3.0, 25.0), (6.3, -3.0, 0.0, 16.3, 3.0, 25.0)], "the City Gate, interpreted from photographs: two white swept pylons, a beam with an arch, a flag on stays", [35, 11, 25], (512, 256, 128), "monument"),
    ("lmk_abuja_millennium_tower_a", A.millennium_tower_a, [(-14.0, -14.0, 0.0, 14.0, 17.0, 60.0)], "the Millennium Tower, interpreted from its published description: three concrete columns, a round deck, steel sails, a glass pyramid", [42, 38, 168], (1024, 256, 128), "tower"),
    ("abuja_ministry_a", A.ministry_a, [(-36.0, -8.0, 0.0, 36.0, 11.0, 38.0)], "ten-storey federal office slab in brown and cream bands (generic)", [73, 24, 43], SZ, "office"),
    ("abuja_ministry_b", A.ministry_b, [(-23.0, -16.0, 0.0, 23.0, 20.0, 26.0)], "six-storey office round a courtyard with white piers (generic)", [48, 43, 30], SZ, "office"),
    ("abuja_tower_quad_a", A.tower_quad_a, [(-31.0, -17.0, 0.0, 31.0, 23.0, 56.0)], "four fourteen-storey brown glass towers joined at a glazed core (generic)", [64, 50, 61], SZ, "tower"),
    ("abuja_stadium_bay_a", A.stadium_bay_a, [(-28.0, 5.0, 0.0, 28.0, 30.0, 30.0)], "one twelfth of a stadium: raked tiers, a colonnade, a white roof on masts (generic; twelve make the ring)", [71, 74, 47], SM, "stadium"),
]
_D = [  # Kaduna (docs/KADUNA_CITY.md)
    ("lmk_kaduna_lugard_hall_a", D.lugard_hall_a, [(-34.0, -8.0, 0.0, 34.0, 10.0, 6.0), (-11.5, -13.4, 0.0, 11.5, 14.0, 10.6)], "Lugard Hall, interpreted from photographs: white arcaded wings, a two-storey centre, a pale green dome on an eight-sided drum", [69, 30, 27], SZ, "monument"),
    ("lmk_kaduna_sultan_bello_mosque_a", D.sultan_bello_mosque_a, [(-21.0, -12.0, 0.0, 21.0, 24.0, 9.0), (-28.0, -23.0, 0.0, -22.0, -17.0, 40.0), (22.0, -23.0, 0.0, 28.0, -17.0, 40.0)], "the Sultan Bello Mosque, interpreted from photographs: a sand-coloured hall under a wide dome, four round minarets", [57, 53, 49], (2048, 512, 256), "mosque"),
    ("kaduna_rail_span_a", D.rail_span_a, [(-26.0, -4.6, 0.0, 26.0, 4.6, 15.0)], "one 48 m span of an old steel railway bridge on masonry piers (generic; two or more in a row)", [52, 9.2, 22], SM, "bridge"),
    ("kaduna_grandstand_a", D.grandstand_a, [(-36.0, -7.4, 0.0, 36.0, 7.0, 9.0)], "covered grandstand of a town stadium (generic)", [74, 16, 15], SM, "stadium"),
    ("kaduna_office_dark_a", D.office_dark_a, [(-19.5, -8.0, 0.0, 19.5, 8.0, 21.0)], "six-storey charcoal office block with orange panels (generic)", [40, 18, 25], SZ, "office"),
]
_K = [  # Lokoja (docs/LOKOJA_CITY.md)
    ("lmk_lokoja_lugard_house_a", K2.lugard_house_a, [(-12.0, -7.5, 0.0, 12.0, 7.5, 6.0)], "the first colonial residence, interpreted from descriptions and photographs: a boarded white house with verandas on iron stilts under a wide zinc roof", [28, 20, 11], SZ, "monument"),
    ("lokoja_bungalow_rust_a", K2.bungalow_rust_a, [(-7.5, -3.6, 0.0, 7.5, 3.4, 3.0), (2.4, 4.6, 0.0, 7.2, 7.2, 2.3)], "plastered bungalow with a front porch under a rust-brown hipped roof, a small kitchen behind (generic)", [16.5, 13.5, 5.6], SM, "house"),
    ("lokoja_storey_rust_a", K2.storey_rust_a, [(-6.6, -3.8, 0.0, 6.6, 5.6, 6.6)], "old two-storey town house with a front balcony under a rust-brown hipped roof (generic)", [14.5, 12.5, 9.6], SM, "house"),
]
_Y = [  # Yola (docs/YOLA_CITY.md)
    ("lmk_yola_gate_a", YO.gate_a, [(-1.3, -0.7, 0.0, 1.3, 0.7, 5.4), (-13.6, -0.7, 0.0, -11.0, 0.7, 5.4), (11.0, -0.7, 0.0, 13.6, 0.7, 5.4)], "the welcome gate, interpreted from a photograph: two low arches over a divided road on pairs of fluted columns, a notched crown; it stands across its road", [35, 3.0, 11.2], SZ, "monument"),
    ("lmk_yola_central_mosque_a", YO.central_mosque_a, [(-24.0, -15.0, 0.0, 24.0, 25.0, 10.0), (-29.6, -19.7, 0.0, -25.6, -15.6, 30.0), (25.6, -19.7, 0.0, 29.6, -15.6, 30.0)], "the Central Mosque, interpreted from its description: a cream arcaded hall, a green dome, four square minarets (colours assumed)", [61, 53, 43], (2048, 512, 256), "mosque"),
    ("yola_palace_gate_a", YO.palace_gate_a, [(-11.0, -6.3, 0.0, 11.0, 9.0, 9.0), (-21.6, -3.4, 0.0, 21.6, 8.0, 4.2)], "gatehouse of a northern palace: earth render, two towers, pinnacles, moulded plaster panels (generic)", [44, 17, 12], SZ, "monument"),
]
spec("lokoja_canoes_a", "props", K2.canoes_a, [], "three wooden river canoes tied to poles; the origin is on the river bed, they float 2.85 m above it (generic)", target=[12.8, 7.0, 4.6], surface=(512, 256, 128), version=1)
spec("kaduna_lawn_a", "props", GD.lawn_a, [], "20 x 14 m of mown lawn with hedges and flowering bushes (generic)", target=[19.9, 14.2, 1.2], surface=(512, 512, 256), version=1)
spec("kaduna_railing_a", "props", GD.railing_a, [(-6.0, -0.25, 0.0, 6.0, 0.25, 1.9)], "12 m of low white wall with railings and pillars (generic)", target=[12.1, 0.7, 2.0], surface=(512, 256, 128), version=1)
spec("abuja_flags_a", "props", GD.flags_a, [(-9.6, -0.7, 0.0, 9.6, 0.7, 0.62)], "a row of five national flags on white poles over a flower bed (generic)", target=[20.0, 1.4, 11.2], surface=(512, 256, 128), version=1)
spec("mubi_cattle_pen_a", "props", CT.cattle_a, [(-8.5, -3.5, 0.0, 8.5, 3.5, 1.4)], "a pen of poles with eight zebu cattle and a trough, as at a northern cattle market (generic)", target=[17.0, 7.0, 2.1], surface=(512, 512, 128), version=1)
for _i, _f, _c, _n, _t in (                                                                # centrepieces of roundabouts (roundabout.py)
    ("rbt_fountain_a", RB.fountain_a, [(-8.6, -4.2, 0.0, 8.6, 4.2, 1.6), (-4.2, -8.6, 0.0, 4.2, 8.6, 1.6)], "a round pool with a fountain of three bowls and flowers round it (generic)", [22.5, 22.5, 7.9]),
    ("rbt_flowers_a", RB.flowers_a, [(-8.0, -8.0, 0.0, 8.0, 8.0, 0.9)], "a hill of flowers in rings between clipped hedges (generic)", [24.5, 24.5, 5.5]),
    ("rbt_crown_a", RB.crown_a, [(-6.4, -6.4, 0.0, 6.4, 6.4, 1.3)], "a crown of six golden blades round a white globe (this game's own design)", [20.8, 20.8, 14.9]),
    ("rbt_drums_a", RB.drums_a, [(-5.4, -5.4, 0.0, 5.4, 5.4, 5.0)], "three tall talking drums on a round step (this game's own design)", [18.6, 18.6, 9.9]),
    ("rbt_calabash_a", RB.calabash_a, [(-7.8, -4.0, 0.0, 7.8, 4.0, 1.6), (-4.0, -7.8, 0.0, 4.0, 7.8, 1.6)], "three clay calabashes on a rock, pouring into a pool (this game's own design)", [19.2, 19.2, 6.6])):
    spec(_i, "buildings", _f, _c, _n, target=_t, surface=(1024, 512, 128), version=1)
_SH = (1024, 512, 128); _TX = (512, 256, 128)
_P = [  # the port and the city railway (docs/LAGOS_PORT_AND_RAIL.md); everything afloat and every railway car has no collision box: nothing drives there
    ("port_ship_bow_a", PO.ship_bow_a, [], "the first 50 m of a container ship, dark blue (generic, no name)", None, _SH, "ship"), ("port_ship_mid_box_a", PO.ship_mid_box_a, [], "50 m of a container ship with four bays of boxes on deck (generic)", None, (2048, 512, 256), "ship"),
    ("port_ship_stern_a", PO.ship_stern_a, [], "the stern of a container ship with its deckhouse, bridge and funnel (generic)", None, _SH, "ship"), ("port_ship_bow_b", PO.ship_bow_b, [], "the bow of a rust-red bulk carrier (generic, no name)", None, _SH, "ship"),
    ("port_ship_mid_bulk_b", PO.ship_mid_bulk_b, [], "50 m of a bulk carrier: two hatches and a deck crane (generic)", None, _SH, "ship"), ("port_ship_stern_b", PO.ship_stern_b, [], "the stern of a bulk carrier with its deckhouse (generic)", None, _SH, "ship"),
    ("port_boat_banana_a", PO.boat_banana_a, [], "open passenger boat of the lagoon with people in orange vests (generic)", None, _TX, "boat"), ("port_boat_ferry_a", PO.boat_ferry_a, [], "small roofed passenger ferry (generic)", None, _TX, "boat"),
    ("port_boat_canoe_a", PO.boat_canoe_a, [], "fishing canoe with two men and a net (generic)", None, _TX, "boat"), ("port_boat_tug_a", PO.boat_tug_a, [], "harbour tug hung with tyres (generic)", None, _TX, "boat"), ("port_boat_barge_a", PO.boat_barge_a, [], "pusher barge with eighteen containers (generic)", None, SM, "boat"),
    ("port_crane_harbour_a", PO.crane_harbour_a, [(-4.2, -9.5, 0.0, 4.2, 9.5, 9.0), (-9.5, -8.8, 0.0, 9.5, -6.4, 2.4), (-9.5, 6.4, 0.0, 9.5, 8.8, 2.4)], "mobile harbour crane reaching over the quay with a container on its ropes (generic)", None, SM, "crane"),
    ("port_crane_rtg_a", PO.crane_rtg_a, [(-6.4, -12.5, 0.0, 6.4, -11.1, 5.0), (-6.4, 11.1, 0.0, 6.4, 13.0, 5.0)], "yard gantry on rubber tyres over six rows of containers (generic)", None, SM, "crane"), ("port_reach_stacker_a", PO.reach_stacker_a, [(-4.2, -1.9, 0.0, 7.0, 1.9, 4.0)], "reach stacker with a container (generic)", None, _TX, "machine"),
    ("port_stack_a", PO.stack_a, [(-6.1, -7.5, 0.0, 6.1, 7.5, 9.0)], "a block of stacked containers, two to four high (generic, no company)", None, SM, "yard"), ("port_stack_b", PO.stack_b, [(-6.1, -7.5, 0.0, 6.1, 7.5, 11.0)], "a block of stacked containers, three to five high (generic)", None, SM, "yard"),
    ("port_stack_c", PO.stack_c, [(-6.1, -7.5, 0.0, 6.1, 7.5, 5.2)], "a low block of stacked containers (generic)", None, SM, "yard"), ("port_shed_a", PO.shed_a, [(-32.0, -11.0, 0.0, 32.0, 15.0, 10.0)], "transit shed with ten loading doors under a blue awning (generic)", None, SZ, "warehouse"),
    ("port_gate_a", PO.gate_a, [(-17.0, -7.0, 0.0, -14.8, 7.0, 6.0), (14.8, -7.0, 0.0, 17.0, 7.0, 6.0)], "port gate over a four-lane road (generic words)", None, SM, "gate"), ("port_light_mast_a", PO.light_mast_a, [(-0.8, -0.8, 0.0, 0.8, 0.8, 8.0)], "30 m floodlight mast of a container yard (generic)", None, (256, 128, 64), "yard"),
    ("port_tanks_a", PO.tanks_a, [(-24.0, -10.0, 0.0, 24.0, 12.0, 14.0)], "two white fuel tanks inside a bund wall (generic)", None, SM, "depot"), ("port_silos_a", PO.silos_a, [(-18.5, -14.0, 0.0, 18.5, 15.6, 40.0)], "flour mill on the quay: eight silos, a head house, a mill building (generic)", None, SZ, "mill"),
    ("port_trucks_parked_a", PO.trucks_parked_a, [(-8.1, -5.4, 0.0, 8.2, 5.4, 3.4)], "three container trucks waiting side by side (generic, no make)", None, SM, "yard"),
    ("port_loading_a", PO.loading_a, [(-6.4, -12.5, 0.0, 6.4, -11.1, 5.0), (-6.4, 11.1, 0.0, 6.4, 13.0, 5.0), (-6.5, -4.7, 0.0, 9.9, -2.1, 3.4)], "a yard gantry lowering a container on to a truck (generic, no make)", None, SM, "crane"),
    ("works_broken_road_a", PO.broken_road_a, [], "11 x 6.4 m of broken road: holes with water, mud, gravel and crumbled tarmac; wheels climb it", None, _SH, "road_damage"), ("works_broken_road_b", PO.broken_road_b, [], "7.5 x 3.2 m of broken road in one lane", None, _SH, "road_damage"),
    ("works_barriers_a", PO.works_barriers_a, [(-5.8, -0.7, 0.0, 5.8, 0.8, 1.1)], "striped barrels, a board on trestles and a sign round a closed lane (generic)", None, _TX, "road_works"), ("works_heaps_a", PO.works_heaps_a, [(-6.6, -1.1, 0.0, 2.3, 1.3, 1.0), (3.2, -1.2, 0.0, 5.7, 0.7, 1.7)], "heaps of red earth and stone, concrete pipes (generic)", None, _TX, "road_works"),
    ("works_excavator_a", PO.excavator_a, [(-2.5, -1.5, 0.0, 2.3, 1.5, 2.9)], "yellow tracked excavator (generic, no make)", None, _TX, "road_works"),
    ("lagos_rail_span_a", RL.rail_span_a, [(-1.7, -1.7, 0.0, 1.7, 1.7, 10.0)], "20 m of two-track viaduct on a round pier", None, _TX, "rail"), ("lagos_rail_span_b", RL.rail_span_b, [], "20 m of two-track viaduct over a road, without a pier", None, _TX, "rail"),
    ("lagos_train_cab_a", RL.train_cab_a, [], "end car of the city train: a sky-blue face in a white frame, dark blue sides with coloured bands (no badge)", None, _TX, "train"), ("lagos_train_mid_a", RL.train_mid_a, [], "middle car of the city train", None, _TX, "train"),
    ("lmk_lagos_marina_station_a", RL.marina_station_a, [(-21.0, -9.0, 0.0, 21.0, 9.0, 8.6)], "the Marina station, interpreted from photographs: two platforms over the street under a long sky-blue vault", None, SZ, "rail_station"),
    ("lagos_rail_station_a", RL.rail_station_a, [(-16.5, -9.0, 0.0, 16.5, 9.0, 8.6)], "a plain station of the city railway: two platforms over the street under a grey vault (generic)", None, SZ, "rail_station"),
]
_PG = {q[0]: q[6] for q in _P}; _AFLOAT = {"ship", "boat", "train", "road_damage", "road_works", "machine"}
for _i, _f, _b, _n, _t, _s, _g in _P: spec(_i, "buildings" if _g == "ship" or _i == "port_boat_barge_a" or _i == "port_boat_tug_a" else "props" if _g in _AFLOAT else "buildings", _f, _b, _n, target=_t, surface=_s, version=1); _R[_i]["tall"] = False
_I = [  # Ibadan (docs/IBADAN_CITY.md)
    ("lmk_ibadan_hill_hall_a", IB.mapo_hall_a, [(-27.0, -14.0, 0.0, 27.0, 20.0, 3.8), (-19.0, -9.6, 3.8, 19.0, 15.0, 13.0)], "the white hall on the hill of the old town, own interpretation of its description: six great columns and a gable on two green terraces, a broad flight of steps", [55, 42, 18], SZ, "monument"),
    ("lmk_ibadan_cream_tower_a", IB.cream_tower_a, [(-15.0, -6.0, 0.0, 15.0, 11.0, 103.0), (-18.0, -12.0, 0.0, 18.0, -6.0, 6.0)], "the tall office tower at Dugbe, own interpretation of its description: 26 cream storeys with close ribs, a round room and a mast on the roof", [36, 25, 121], SZ, "tower"),
]
for _i, _f, _b, _n, _t, _s, _g in _A + _D + _K + _Y + _I: spec(_i, "buildings", _f, _b, _n, target=_t, surface=_s, version=1); _R[_i]["tall"] = _g == "tower"

from transport_kit import common as _C
for _id, _sp in _R.items():
    if _id in _PG: _sp["bake_rules"] = 2; _C.extra(_id, "L", "LANDMARK" if _id.startswith("lmk_") else "CITY_SPECIFIC" if _id.startswith("lagos_") else "REGIONAL", RL.REF if "rail" in _PG[_id] or _PG[_id] == "train" else PO.REF, tags=(_PG[_id],)); continue
    if _id.startswith(("abuja_", "lmk_abuja_")): _sp["bake_rules"] = 2; _C.extra(_id, "L", "LANDMARK" if _id.startswith("lmk_") else "CITY_SPECIFIC", A.REF, tags=(next((a[6] for a in _A if a[0] == _id), "street"),)); continue
    if _id.startswith(("kaduna_", "lmk_kaduna_")): _sp["bake_rules"] = 2; _C.extra(_id, "L", "LANDMARK" if _id.startswith("lmk_") else "CITY_SPECIFIC", D.REF, tags=(next((a[6] for a in _D if a[0] == _id), "street"),)); continue
    if _id.startswith(("lokoja_", "lmk_lokoja_")): _sp["bake_rules"] = 2; _C.extra(_id, "L", "LANDMARK" if _id.startswith("lmk_") else "REGIONAL", K2.REF, tags=(next((a[6] for a in _K if a[0] == _id), "river"),)); continue
    if _id.startswith("lmk_ibadan_"): _sp["bake_rules"] = 2; _C.extra(_id, "L", "LANDMARK", IB.REF, tags=(next(a[6] for a in _I if a[0] == _id),)); continue
    if _id.startswith(("yola_", "lmk_yola_")): _sp["bake_rules"] = 2; _C.extra(_id, "L", "LANDMARK" if _id.startswith("lmk_") else "REGIONAL", YO.REF, tags=(next(a[6] for a in _Y if a[0] == _id),)); continue
    if _id.startswith(("lagos_", "lmk_lagos_", "rg_ngs_")):
        _sp["bake_rules"] = 2; _C.extra(_id, "L", "LANDMARK" if _id.startswith("lmk_") else "CITY_SPECIFIC" if _id.startswith("lagos_") else "REGIONAL", ["LAG-01", "LAG-07"], tags=tuple(t for t in (["tower"] if "tower" in _id else ["church"] if "church" in _id or "chapel" in _id or "cathedral" in _id else ["mosque"] if "mosque" in _id else ["shops"] if "tenement" in _id or "market" in _id else ["office"])))


def _roofed(far, near):
    """The far shape of a tall building with what breaks its roof line: a plant room, a water tank and a mast as high as the full model's (owner, 27 December 2026: the far side of Lagos read as plain boxes). About 30 triangles."""
    def make():
        p = far(); top = max((f for f in p.bm.faces if max(v.co.z for v in f.verts) - min(v.co.z for v in f.verts) < 0.01), key=lambda f: f.verts[0].co.z * 1000 + f.calc_area()); z = top.verts[0].co.z; xs, ys = [v.co.x for v in top.verts], [v.co.y for v in top.verts]; whole = near(); full = max([v.co.z for v in whole.bm.verts]); del whole      # the name keeps the full model alive while it is read: without it Blender frees the mesh under the loop and crashes
        if full - z < 1.5: return p
        w, d, cx, cy = max(xs) - min(xs), max(ys) - min(ys), (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2; h = min(4.2, full - z); key = p.keys[0] if not str(p.keys[0]).startswith("glass") else "concrete"
        p.box(cx - 0.26 * w, cy - 0.22 * d, z, cx + 0.06 * w, cy + 0.26 * d, z + h, "concrete", skip=("bottom",)); p.box(cx + 0.20 * w, cy - 0.10 * d, z, cx + 0.30 * w, cy + 0.12 * d, z + 0.62 * h, "concrete_dark", skip=("bottom",))
        if full - z > 5.0: p.box(cx - 0.12 * w - 0.22, cy - 0.22, z + h, cx - 0.12 * w + 0.22, cy + 0.22, full, "concrete_dark", skip=("bottom",))
        return p
    return make


for _id, _sp in _R.items():
    if _id.startswith(("lagos_tower_", "lagos_office_mid_", "kaduna_office_")): _sp["lods"][2] = _roofed(_sp["lods"][2], _sp["lods"][0])
IDS = [i for i in _R if i.startswith(("lagos_", "lmk_lagos_", "rg_ngs_", "abuja_", "lmk_abuja_", "kaduna_", "lmk_kaduna_", "lokoja_", "lmk_lokoja_", "yola_", "lmk_yola_", "mubi_", "lmk_ibadan_", "rbt_", "port_", "works_"))]
