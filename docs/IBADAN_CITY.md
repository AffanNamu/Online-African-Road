# Ibadan (`ng-ibadan-city`)

The great city of rust roofs between Lagos and Lokoja (1 January 2027). Generator: `tools/cities/ibadan.py`; tests: `tests/NetCore.Tests/IbadanRouteTests.cs`.

- **True place and scale:** the Lagos road, Challenge, Molete, the channel road to Dugbe, Mokola, Sango and the Oyo road; the ring road, the Mapo road through the old town, Gate and Iwo road, the secretariat and Bodija roads, the Eleyele road, the expressway round the east, the big stadium, the green valley under the hill, the campus and the forests. Read from a free Sentinel-2 picture.
- **Smaller streets** are simplified and carry no names. `weave()` draws a grown quarter between two real roads: rows and lanes bent by one soft wave, so crossings stay true and nothing looks ruled.
- **The drive:** 24 km from the factories on the Lagos road to the Oyo road. More than 420 km of streets in all, the largest map so far.
- **The look:** the old town and most of the city are the rust-roofed bungalows and storeyed houses of the real one, some houses in the old Brazilian style, villas in Bodija and the old villa quarter, green ground.
- **Landmarks** (`tools/blender/lagos_kit/ibadan.py`): the white hall with six great columns on its two green terraces on the Mapo road, and the 26-storey cream tower at Dugbe. Own interpretation of their descriptions, with no names on them and no photograph copied. The hall stands on terraces because the ground is near-flat.
- **Generic pieces:** the central mosque, the cathedral, the market halls, the stadium's stands, the station, the hospital and the university buildings are the kits' pieces, not copies. Where the mosque, the cathedral, the hospital and the markets stand is **my reading, not checked**: the picture shows roofs, not names.
- **Road network:** `ibadan-road-city` (the end of the Lagos road leads into the city) and `ibadan-lokoja` (385 km by Ife, Akure and Okene) from the Ife road.
- **Not yet:** the Ogunpa channel and the Ona river as water, Eleyele lake, the ground's hills, the road north by Ilorin (waits for Ilorin), jobs into the city (they need the live database).

## Sources

| id | what | used for |
|---|---|---|
| IBA-01 | Copernicus Sentinel-2, 20 December 2024 (free licence) | roads, stadiums, campus, wooded grounds. Contains modified Copernicus Sentinel data 2024 |
| IBA-02 | general knowledge of the city's quarters, not checked against a second source | names of the quarters and of the main roads |
| NR-01 | `docs/NATIONAL_ROADS.md` | the road to Lokoja (the old 390 km from the end of the Lagos road, less the way through the city) |

No picture, map tile or outline from OpenStreetMap or Google is used.
