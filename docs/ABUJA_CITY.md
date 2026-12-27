# Abuja (route `ng-abuja-central`)

Owner direction, 23 December 2026: after Lagos come Kaduna, Abuja and Kogi, looking like the real cities. Abuja is the first of them, because it is the middle of the road network (`docs/NATIONAL_ROADS.md`).

## What is built

One map, true to scale and position: a 17.5 km main drive and 117 km of streets. In on Airport Road through the City Gate, round the National Stadium, up Constitution Avenue past the National Mosque and the ministries, round the Three Arms Zone with the National Assembly under Aso Rock, and back by Independence Avenue past the Christian Centre to the roundabout on Nnamdi Azikiwe Expressway. The expressways, the parkways and the grid of the Central Area, Garki and the edge of Wuse stand round it.

- `tools/cities/abuja.py`: the plan (planner: `citygen.py`, shared with Lagos). Run it to write the route.
- `tools/blender/lagos_kit/abuja.py`: nine buildings from code: the National Mosque, the National Christian Centre, the National Assembly, the City Gate, the Millennium Tower (168 m), one bay of the National Stadium (twelve make the ring), two ministries and an office tower of four shafts. The rest are the Lagos and Kano kits.
- `NetCore/FarHills.cs`, `World/FarHills.cs` (`RouteSpec.hills`): Aso Rock and eleven other rocks and hills, too far to drive on, drawn as one mesh with two materials, and the flat land between them and the loaded streets.
- `NetCore/Greenery.cs` (`RouteSpec.greenery`): trees on every open piece of ground that no road, house or landmark takes. The city is known for its green.
- `TerrainSpec.materialByZone = "garden"`: mown grass over red-brown earth.
- Night: rooms light up and the landmarks are floodlit (`World/NightWindows.cs`; the same for Lagos).

## Simplified, and not built

- The real city rolls over low hills; the ground here is nearly flat, and the flyovers of the ring expressways are ordinary junctions.
- Small streets are simplified and carry no names. No building carries a name, a logo or real writing.
- Inside the Three Arms Zone only the National Assembly is built. The Presidential Villa and the Supreme Court are left out on purpose.
- Maitama, Wuse, Asokoro and the south of Garki are distant buildings only.
- Free drive: jobs come with the server's data for Abuja (a change of the live database, the owner's decision).

## Checks

`AbujaRouteTests` (route, network, buildings, far skyline, hills, trees). After a change of the layout, renew the far skyline as described in `docs/LAGOS_CITY.md`. Pictures from the real game: `tools/webgl-city.js`, pages `gate`, `avenue`, `assembly`, `independence`, `abujanight`.

## Sources

| id | what | used for |
|---|---|---|
| ABJ-01 | Copernicus Sentinel-2, 12 December 2024 (free licence) | avenues, ring road, expressways, stadium, positions. Contains modified Copernicus Sentinel data 2024 |
| ABJ-02 | Wikimedia Commons, pictures of the National Mosque, the Christian Centre, the National Assembly, the City Gate, the Millennium Tower and the National Stadium | proportions and colours |
| ABJ-03 | English Wikipedia: Abuja, Aso Rock, Millennium Tower (Abuja), Abuja National Mosque, Moshood Abiola National Stadium | sizes and heights |

Photographs were looked at, never copied into the repository. No picture, map tile or outline from OpenStreetMap or Google is used. Landmarks are interpretations. Heights of the hills other than Aso Rock are estimates.

## The Assembly's grounds and Aso Rock (2026-12-27)

- Before the National Assembly: a straight paved walk between mown lawns, two rows of flags (`abuja_flags_a`), and railings along the road with a gate at the walk. `openViews` (circles x, z, radius) keeps rules with `hidesView` (street trees, shelters) out of the view from the road; street lights stay.
- Aso Rock is `dome` = 1 in `hills`: rounded top, nearly upright face with rain streaks, with a lower rock to its north and scrub at its foot. Shape read from Mark Fischer's photograph from the IBB golf course (Wikimedia Commons, CC BY-SA 2.0), looked at only; nothing of the picture is in the game. Height 400 m is the published figure.
