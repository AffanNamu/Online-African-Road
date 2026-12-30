# Port Harcourt (`ng-portharcourt-city`)

The port city of Rivers State, on the Bonny River (27 December 2026; the owner named it with Lagos on 26 December for its port). Generator: `tools/cities/portharcourt.py`; tests: `tests/NetCore.Tests/PortHarcourtRouteTests.cs`.

- **True place and scale:** the river, the creeks and islands, both quays, Aba Road, Ikwerre Road, the East-West Road, Trans Amadi, the Eastern Bypass, the old township and the stadium. Read from a free Sentinel-2 picture. Smaller streets are simplified.
- **The drive:** 19 km from Rumuokwurusi down Aba Road past Garrison and Isaac Boro Park, through the port gate, along the quay and out on the river road. 289 km of streets in all.
- **The port:** `tools/cities/harbour.py` furnishes the two quays with the pieces of Apapa: three ships, eight harbour cranes, container stacks, masts, tanks and silos, two yards of waiting trucks (`apapa.truck_park`) and a landing of canoes and passenger boats (`apapa.boat_landing`). Fleets move on the river and on two creeks.
- **Bad stretches:** `harbour_holes` (the river road south of the port gate, severity 3) and `aba_works` (road works on Aba Road, severity 2).
- **Mangroves** stand on the islands and the far shore (`woods`).
- **Generic pieces:** the cathedral, the government house, the markets, the hospital and the hotel are other cities' pieces, not copies of the real buildings, and no company is shown. The number and places of cranes and ships are **mine, not checked**.
- **Heights:** the ground is near-flat; bank and deck heights are estimates.
- **Road network:** `lokoja-portharcourt` (470 km by Ajaokuta, Nsukka, Enugu and Aba) and `lagos-portharcourt` (610 km by Epe, Benin City and Warri). Both lengths are estimates.
- **Not yet:** jobs to Port Harcourt (they need the live database).

## Sources

| id | what | used for |
|---|---|---|
| PHC-01 | Copernicus Sentinel-2, 13 December 2023 (free licence) | river, creeks, quays, main roads, stadium, quarters. Contains modified Copernicus Sentinel data 2023 |

No picture, map tile or outline from OpenStreetMap or Google is used.
