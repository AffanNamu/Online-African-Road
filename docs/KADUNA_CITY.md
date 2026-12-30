# Kaduna (route `ng-kaduna-city`)

Owner direction, 23 December 2026: after Lagos come Kaduna, Abuja and Kogi, looking like the real cities.

## What is built

One map, true to scale and position: a 13 km main drive and 133 km of streets. Down from Kawo past the Sultan Bello Mosque, round Lugard Hall and Murtala Square, along Ahmadu Bello Way between the market town and Tudun Wada, and over the River Kaduna beside the old railway bridge into Barnawa. Two more bridges stand where they stand in the city. Unguwan Shanu, Unguwan Rimi, the government quarter and the east bank are laid out round it.

- `tools/cities/kaduna.py`: the plan (planner: `citygen.py`).
- `tools/blender/lagos_kit/kaduna.py`: Lugard Hall, the Sultan Bello Mosque, a span of the steel railway bridge (four stand in the river), a covered grandstand and a dark office block with orange panels. The rest are the Lagos, Abuja and Kano kits.
- `WaterSpec.shore = "river"`: natural earth banks and brown water in place of Lagos's sea wall, with an unseen fence at the water so nobody drives in.

## Simplified, and not built

- The ground is near-flat; the river has one channel with steady banks (the real one splits round sand banks in the dry season).
- Small streets are simplified and carry no names. No building carries a name, a logo or real writing.
- The barracks and the academy are open ground with trees, on purpose. Kakuri, Rigasa and the far side of Barnawa are distant buildings only. The railway itself is only its bridge.
- Free drive: jobs come with the server's data for Kaduna (a change of the live database, the owner's decision).

## Checks

`KadunaRouteTests`. After a change of the layout, renew the far skyline as described in `docs/LAGOS_CITY.md`. Pictures from the real game: `tools/webgl-city.js`, pages `kadbridge`, `kadmarket`, `lugard`, `kadmosque`.

## Sources

| id | what | used for |
|---|---|---|
| KAD-01 | Copernicus Sentinel-2, 27 December 2024 (free licence) | river, bridges, main roads, open spaces. Contains modified Copernicus Sentinel data 2024 |
| KAD-02 | Wikimedia Commons, pictures of Lugard Hall, the Sultan Bello Mosque, Ahmadu Bello Way and the bridges over the River Kaduna | proportions and colours |
| KAD-03 | Daily Trust, "At 100, Kaduna is young and old" | names of streets and districts |

Photographs were looked at, never copied into the repository. No picture, map tile or outline from OpenStreetMap or Google is used. Landmarks are interpretations.
