# The port of Lagos, its railway and its bad roads (route `ng-lagos-apapa`)

Owner direction, 26 December 2026: a port with big ships, small boats moving, cranes and containers, where players take goods, made so that Port Harcourt can use it later; stations with people and trains that never stop a driver; spoiled roads and road works that are hard to pass. Very realistic, light and fast.

## What is built

The third district of Lagos, true to scale and position, in the frame of Lagos Island: a 12 km main drive and 52 km of streets. Over Eko Bridge beside the railway viaduct, through Ijora, down Wharf Road and the port gate, past the sheds and round the quays under the cranes, back by Creek Road.

- `tools/cities/apapa.py`: the plan. `tools/cities/harbour.py`: the furniture of any harbour (cranes, ships, aprons, masts, boats) from its quays as lines; a new harbour city gives it its own quays. `tools/cities/blue_line.py`: the railway, shared by this district and Lagos Island.
- `tools/blender/lagos_kit/port.py`, `rail.py`: 34 generic pieces. Ships come in sections (bow, middles, stern), so a ship can have any length.
- `NetCore/Fleet.cs`: ships, boats and trains (`RouteSpec.fleets`). Where each one is follows from the clock all players share, so everybody sees the same boat at the same place, and nothing is sent over the network. `PropInstancer` draws them with the buildings.
- `RouteSpec.rails`: a viaduct laid from 20 m spans, with stations. **No train ever stops a player**: the track is about 7 m clear above every street, no pier stands on a road, and a test (`FleetTests.NoTrainOrTrackIsEverInAPlayersWay`) fails if a later change breaks that.
- `CrowdPlanner`: passengers on the stairs and platforms, drivers by the waiting trucks, loaders at the sheds.
- `RouteSpec.troubles`: the bad stretches (below).

## For the trucks: where a container is loaded

Site `loading_yard`, reached from Creek Road by the road `loading_0`. The marked lane under the first gantry is the loading point: plate coordinates x = 30, z = -6.6, the truck standing along x. The gantry already holds a container above it. The move of the container onto the player's flat body belongs to the long trucks.

## For the vehicles: the bad stretches

`RoadTroubles.At(spec, corridor, s, lateral)` gives 0 on a sound road and 1 to 3 on a bad one, for wear, for getting stuck and for the call for help.

| id | where | kind | severity |
|---|---|---|---|
| wharf_holes | Wharf Road before the port | broken, both sides | 2 |
| creek_works | Creek Road | road works on the right | 2 |
| creek_holes | the end of Creek Road | broken, both sides | 3: no whole way through |

The broken pieces are real shapes on the road, up to about 20 cm high, so wheels climb and drop.

## Simplified, and assumed

- The yards inside the port, the smaller streets of Apapa and Ijora and the crane positions are simplified. The real terminal has about a kilometre of berth and 13 mobile harbour cranes; here there are eleven.
- The way from Lagos Island to Apapa leaves by Carter Bridge and arrives at the start of Eko Bridge.
- Stations: the Marina's long blue vault follows photographs; the National Theatre's is a plain one of the same family.
- No company, badge, ship's name or logo is shown.

## Sources

| id | what | used for |
|---|---|---|
| LAG-10 | Copernicus Sentinel-2, 20 December 2024 (free licence) | shoreline, quays, Eko Bridge, viaduct, main roads. Contains modified Copernicus Sentinel data 2024 |
| LAG-11 | APM Terminals, page on the Apapa terminal | berth length, area, numbers of cranes, gantries, stackers and trucks |
| LAG-12 | English Wikipedia, Lagos Port Complex | terminals, flour mills, tank farms, trucks waiting on the roads |
| LAG-13 | English Wikipedia and Wikiwand, Lagos Rail Mass Transit; a paper of the Heinrich Boell Foundation | line, stations, elevated part, trains a day, four-car trains |
| LAG-14 | eyesofalagosboy.com, 23 March 2026 | Marina station, viaduct by the water, tugs |
| LAG-15 | People's Daily / Xinhua, 27 March 2024 | the look of the train |

Photographs were looked at, never copied into the repository. The four example pictures the owner sent gave the idea only; nothing of them is copied.

## Checks

`LagosApapaTests`, `FleetTests`. Pictures from the real game: `tools/webgl-city.js`, pages `port`, `eko`, `theatre`, `badroad`, `terminal`.

## Surroundings (2026-12-27)

- **Loading point**: `port_loading_a` (a yard gantry lowering a container on a flat-bed) stands in the loading yard, 34 m west of the lane's middle. It is a still scene; a crane that loads the player's own truck needs the flat-body trailer of the long trucks work and can use the same spot.
- **Boat landing** (`boat_landing` in `tools/cities/apapa.py`): canoes and passenger boats tied up bow to the shore between Wharf Road and the quay, others coming and going, traders and kiosks on the bank. Tied boats are a fleet with one path point, `turn` -90 and `speed` 0.
- **Station quarter**: streets `orile_*` behind the railway, a forecourt with danfos, kekes, kiosks and traders. The forecourt plate must stay clear of the foot of the stairs, because a plate is ground for vehicles (`PassengersWalkAtTheStationAndOffTheRoads`).
- **Truck parks and sheds**: `park_a`, `park_b`, `park_c` and the `sheds` road round the container yard.
