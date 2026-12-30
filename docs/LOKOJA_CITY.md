# Lokoja (route `ng-lokoja-city`)

Owner direction, 23 December 2026: after Lagos come Kaduna, Abuja and Kogi, looking like the real cities. Lokoja is the capital of Kogi State and the place where the Niger and the Benue meet.

## What is built

One map, true to scale and position: a 17 km main drive and 89 km of streets. In on the Abuja road under the hills, round the Kabba road junction, down the river road at the foot of Mount Patti with the Niger on the left, through the old town, past Ganaja junction, over the creek and down Ganaja Road to where the two rivers run side by side. The new town along the Kabba road and the streets of the west town and of Ganaja stand round it.

- `tools/cities/lokoja.py`: the plan (planner: `citygen.py`).
- `tools/blender/lagos_kit/lokoja.py`: the first colonial residence on its iron stilts, a bungalow and a two-storey house under rust-brown zinc roofs (generic, for every later town), river canoes.
- `WaterSpec.seam`: two rivers of different colour in one bed. The brown Niger keeps to the west, the greener Benue to the east; the line between them wanders slowly, as it does in the satellite picture (`ARO_Water.shader`).
- `HillSpec.flat` and `HillSpec.trees`: hills with a level top and wooded slopes (Mount Patti). A car that leaves the streets now meets the slope instead of driving into the hill; this holds for Abuja's hills too.
- `RouteSpec.woods`: trees on the islands and the far bank, drawn from afar as one mesh each. Weak phones get about a third of all these trees.
- The world map has Lokoja and the planned route Abuja to Lokoja. The seed file for the database was made again to match; it is not applied to the live database (the owner's decision).

## Simplified, and not built

- The ground is near-flat: in the real town the streets climb a little towards the hill. The road up Mount Patti and its rest house are not built. The highway bridge over the Niger stands 25 km upstream, outside this map.
- The rivers stand as in December; in the rains the flood plain east of the Abuja road is under water.
- Small streets are simplified and carry no names. No building carries a name, a logo or real writing.
- Free drive: jobs come with the server's data for Lokoja (a change of the live database, the owner's decision).

## Checks

`LokojaRouteTests`. After a change of the layout, renew the far skyline as described in `docs/LAGOS_CITY.md`. Pictures from the real game: `tools/webgl-city.js`, pages `patti`, `rivers`, `loktown`, `ganaja`.

## Sources

| id | what | used for |
|---|---|---|
| LOK-01 | Copernicus Sentinel-2, 17 December 2025 (free licence) | rivers and their colours, islands, creek, outlines of the hills, main roads. Contains modified Copernicus Sentinel data 2025 |
| LOK-02 | Wikimedia Commons, pictures of Ganaja junction and of the town from Mount Patti; Nigeria Galleria and Blueprint on the first residence and the town's history | street furniture, roofs, the house on stilts (brought from England in parts, built without nails) |

Photographs were looked at, never copied into the repository. No picture, map tile or outline from OpenStreetMap or Google is used. Landmarks are interpretations: no close photograph of the residence could be opened, so its veranda and roof follow houses of the same kind. Hill heights other than Mount Patti's are estimates.

## Mount Patti and the rivers (2026-12-27)

- Mount Patti now has its peak with radio masts (`masts`) on a long lower ridge, read from Dotun55's photograph from the main road (Wikimedia Commons, CC BY-SA 4.0), looked at only.
- The rivers are drawn as lighter, silt-coloured water with short ripples and drifting patches (`WaterSheet`, `ARO/Water` `_Scale`, `_Swirl`); before, the water was so dark that it read as bare ground.
