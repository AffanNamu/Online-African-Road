# Jos (`ng-jos-city`)

The city on the high plateau, 1,217 m up between granite hills, in the middle of the roads from Yola to Kaduna and to Abuja (27 December 2026). Generator: `tools/cities/jos.py`; tests: `tests/NetCore.Tests/JosRouteTests.cs`.

- **True place and scale:** the Bukuru expressway, the way through Terminus to the Bauchi road, the Farin Gada road with the stadium, the Rukuba road, the ring road, the old airport road, the road round the wildlife park, the university, the wooded grounds and the hills. Read from a free Sentinel-2 picture. Smaller streets are simplified and carry no names.
- **The drive:** 21 km from the Bukuru expressway past the villa quarter to Terminus and the market streets, by the hospital hill and the university, and out on the Bauchi road. About 300 km of streets in all, the largest map so far.
- **Generic pieces:** the central mosque, the cathedral, the market halls, the hospital, the university buildings and the stadium's stands are the kits' pieces, not copies of the real buildings. Where the main market, the mosque and the cathedral stand is **my reading, not checked**: the picture shows roofs, not names.
- **Both faiths:** churches and mosques stand all over the city, as in the real one (`church` and `town` styles).
- **Hills:** the bald rocks inside the city, the great hill of the wildlife park, the ridge east of the Bauchi road and the Shere Hills behind it. Their heights are estimates. The ground is near-flat; the real city rolls.
- **Road network:** `kaduna-jos` (220 km), `abuja-jos` (270 km), `jos-yola` (520 km). They replace the old link from Kaduna to Yola, which only named Jos.
- **Not yet:** the Lamingo lake (its road is there), jobs to Jos (they need the live database).

## Sources

| id | what | used for |
|---|---|---|
| JOS-01 | Copernicus Sentinel-2, 11 November 2025 (free licence) | roads, stadium, university, wooded grounds, hills. Contains modified Copernicus Sentinel data 2025 |
| JOS-02 | Wikipedia (Wikiwand copy), Jos; Wikivoyage, Jos | height above the sea, names of the main roads, the stadium on the Farin Gada road, the churches' head offices, the wildlife park |
| JOS-03 | distancecalculator.net and kupi.com, driving distances from Jos | 222 km to Kaduna, 259 to 269 km to Abuja, 277 km to Gombe (Gombe to Yola 245 km: NR-05) |

No picture, map tile or outline from OpenStreetMap or Google is used.
