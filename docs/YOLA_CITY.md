# Yola and Jimeta (route `ng-yola-city`)

Owner direction, 23 December 2026: later cities include Yola, the start of long jobs to Kano and to Lagos, with a choice of road by Jos or by Jalingo.

## What is built

One map, true to scale and position: a 27 km main drive and 227 km of streets. Over the long Benue bridge into Jimeta, past the market and the airport, down through Karewa, round the old town of the emirs with its mosque and palace, and on to the south-east.

- `tools/cities/yola.py`: the plan (planner: `citygen.py`).
- `tools/blender/lagos_kit/yola.py`: the welcome gate over the road, the central mosque, the gatehouse of the palace.
- The Benue with its bends, Lake Njuwa cut into the south bank, tree clumps on the plain (`RouteSpec.woods`; their simple shapes keep about 300 m from every road).
- `road_network.json`: two ways out. By the Numan road to Jos and Kaduna, and past the airport to Jalingo, Lafia and Abuja.

## Simplified, and not built

- The Jalingo road leaves behind the airport: a shortening. In reality it leaves the Gombe road at Numan, 50 km west (docs/NATIONAL_ROADS.md).
- The colours of the central mosque, the look of the palace gate and the place of the welcome gate on the Numan road are assumed: no close photograph could be opened.
- The ground is near-flat; small streets are simplified and carry no names. No building carries a real name or logo.
- Free drive: jobs need the server's data for Yola (a change of the live database, the owner's decision).

## Checks

`YolaRouteTests`. Pictures from the real game: `tools/webgl-city.js`, pages `yolagate`, `benue`, `jimeta`, `yolamosque`.

## Sources

| id | what | used for |
|---|---|---|
| YOL-01 | Copernicus Sentinel-2, 31 December 2025 (free licence) | river, lake, bridge, runway, main roads. Contains modified Copernicus Sentinel data 2025 |
| YOL-02 | Wikimedia Commons, "Yola-main-entrance" and "Yola-bridge-road"; English Wikipedia, Yola Central Mosque | the welcome gate, the bridge road, the outline of the mosque |

Photographs were looked at, never copied into the repository. No picture, map tile or outline from OpenStreetMap or Google is used.
