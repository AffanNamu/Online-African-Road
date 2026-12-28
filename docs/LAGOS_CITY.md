# Lagos (routes `ng-lagos-island` and `ng-lagos-victoria`)

Owner direction, 23 December 2026: build the Nigerian cities fast, reuse Kano's parts with a new layout, but they must look like the real cities; Lagos first, with many more tall buildings than Kano, churches and mosques; a loading map after some distance so the game stays sharp and quick; outside 3D models must be able to stand beside the game's own.

## What is built

The southern 3.4 km of the Third Mainland Bridge, the elevated Ring Road round the west end of the island, the Marina, and the main streets of Lagos Island: a 10.4 km main drive and 47 km of streets, true to scale and position. Not built yet: the lanes between the main streets, Tafawa Balewa Square's stands and gates (its ground is kept open) and the mainland (it stands on the horizon as distant buildings only).

The second district (`ng-lagos-victoria`): Admiralty Way and the streets of Lekki Phase 1, the Lekki-Ikoyi Link Bridge with its 90 m tower and stay cables, Ikoyi, Falomo Bridge, Akin Adesola Street, the grid of Victoria Island and Ahmadu Bello Way: an 11.5 km main drive and 85 km of streets, in the same frame as the island, so the two can be joined later. Not built yet: Eko Atlantic, Oniru, Banana Island, the toll plaza, the slip roads of the bridges and the bridge that joins Victoria Island to Lagos Island.

- `tools/cities/citygen.py`: the general city planner. Streets are polylines; it cuts them where they meet, joins them, and lays buildings wherever there is room. Every later city uses it.
- `tools/cities/lagos.py`: the Lagos plan. Run it to write the route (readable in `tools/cities/routes/`, shipped packed as `Resources/Routes/<id>.route.bytes`, about 50 KB a district, read by `NetCore/PackedText.cs`); `--plan file.png` draws the plan.
- `tools/cities/lagos_vi.py`: the plan of the second district; it shares the styles, profiles and file format of `lagos.py`.
- `tools/blender/outside_kit/`: how a 3D model from outside the game gets in (its README has the steps).
- `tools/blender/lagos_kit/`: 26 buildings the Link Bridge's tower and cables, two rows of street traders and a power pole, built from code (11 towers of 42 to 159 m, 6 tenements, a Brazilian house, a market building, 2 office blocks, the cathedral on the Marina, the Central Mosque, a parish church, an assembly church, a street chapel). Kano's kit fills in where it fits.
- `NetCore/Water.cs`, `World/WaterSheet.cs`, `Shaders/ARO_Water.shader`: the lagoon. The route file holds the land outlines and the water level; the sea wall, quay and bed belong to the loaded chunks.
- Far skyline (`RouteSpec.skyline`): the tall buildings the game places, drawn in their simplest shape when their chunk is not loaded. `LagosRouteTests` fails when the list no longer matches the layout and says how to renew it.
- Night: every painted building carries a small image of what shines (`T_<id>_..._Glow`: lit rooms, shop fronts, floodlit walls of landmarks), faded in with the street lamps by `World/NightWindows.cs`. No light source and no extra draw call.
- Loading map: `NetCore/AreaPlan.cs` (when), `Game/AreaLoader.cs` (the screen), `ChunkStreamer.Prepare` (the work).

A building tagged `tower` may be up to 200 m high (`PropCatalogValidator.MaxTowerHeight`, `validate.TALL_MAX`); the 80 m limit still holds for everything else and for every footprint. This is a changed budget and needs the owner's review when the branch is merged.

## Sources

| id | what | used for |
|---|---|---|
| LAG-01 | Wikimedia Commons, categories "Lagos Island", "Marina, Lagos", "Skyline of Lagos" | proportions, colours and spacing of the Marina towers |
| LAG-02 | Copernicus Sentinel-2A, tile 31NEH, 20 December 2024 (free licence) | shoreline, bridges, Ring Road, Marina. Contains modified Copernicus Sentinel data 2024 |
| LAG-03 | Wikimedia Commons, street pictures of Idumota, Balogun and Isale Eko | the tenements, their balconies, shops and roofs |
| LAG-04 | Wikimedia Commons, Brazilian quarter houses | the Brazilian house |
| LAG-05 | English Wikipedia: Third Mainland Bridge, List of tallest buildings in Nigeria, Lagos Island | lengths, lanes, heights |
| LAG-06 | Wikimedia Commons, Ring Road and Eko Bridge | the elevated road, its painted barriers |
| LAG-07 | Wikimedia Commons, Cathedral Church of Christ and Central Mosque | the two landmarks |
| LAG-08 | World Highways, "Nigeria's giant city Lagos to benefit from a new cable-stayed bridge"; AS+P project page | the Link Bridge: 90 m tower, legs that lean together to 50 m and bend outward above, 28 stays, 225 m of deck hung from them |

Photographs were looked at, never copied into the repository. No picture, map tile or outline from OpenStreetMap or Google is used. Landmarks are interpretations; no building carries a company's name or logo.
