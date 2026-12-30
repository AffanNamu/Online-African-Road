# Contracts between cities

Section E of the owner's engineering directive of 2026-12-27 (trucking and logistics). State of 2026-12-29, branch `work/long-trucks`.

## What was there before (audit of the code, nothing counted that is only a picture)

| Wish | Before | Now |
| --- | --- | --- |
| Cargo of several kinds | AVAILABLE: 14 kinds in the live job board, fragile and special ones among them | the same 14 are used |
| Destinations and rewards | PARTIALLY AVAILABLE: only between places on the Lagos to Ibadan road; every city map was free drive | offers at the depot of all 13 maps that the road network joins |
| City to city: Kano to Lagos, Kano to Yola | MISSING: gates joined the maps, but a job and a body were lost on the way through | one contract over several maps; the body and its load come along |
| Fuel and refuelling | AVAILABLE: tank, use per km, pumps. Paying at pumps needs a prepared database change that is not live | the road between two cities takes fuel too, never the last 15 litres |
| Deadlines | MISSING | urgent loads: a time from the driven km; late loses 2 % a minute, never more than 40 % |
| Cargo damage, vehicle condition | PARTIALLY AVAILABLE: the vehicle's damage and its repair; the load did not care | damage done with the load on lowers the pay, 2.5 times as much for fragile cargo, never below 40 % |
| Better work for better drivers | PARTIALLY AVAILABLE: levels on jobs | town from level 1, between neighbours from 2, long haul from 4; weight and distance raise the pay |
| Checked by the server | AVAILABLE for jobs | the same way for contracts: prepared and tested, NOT live (see below) |

Still missing: a company's own contracts and fleets, resting places, contracts that ask for a special licence, a dispatcher's page outside the depot. They belong to the career and company work.

## How it plays

1. A long truck starts in the hall of its depot. Standing there, the list shows three loads for other cities: what, how far, what it pays, which body it needs, how much time.
2. Taking one puts the body in its bay. Reverse, connect, and the load is on.
3. The marker leads to the road out of the city. On the line under the job: the pay as things stand, the state of the cargo, the time left.
4. Through the gate the next map loads; the truck comes in with the same body, load, damage and less fuel. A contract over several maps goes on to the next gate.
5. In the last city the marker is its depot. Stop there and it is paid.

Kano to Lagos Island is six maps, 104 km at the wheel for 1012 km of road; Kano to Yola four maps, 33 km at the wheel for 970 km of road.

## Where it is

- `NetCore/Contracts.cs`: every number (pay, time, lateness, cargo care, levels, fuel), the offers, a running contract. Tests: `tests/NetCore.Tests/ContractTests.cs`.
- `Resources/WorldMap/contract_places.json`: depots and gates, read from the maps by that test (`ARO_WRITE_CONTRACTS=1` writes it and the same table into the migration; without it the test compares).
- `Game/ContractDesk.cs`: the running contract across maps. `Game/TrailerYard.cs`: the body through a gate. `Game/WarehouseStop.cs`: the list. `Jobs/ContractService.cs`: the calls to the server.
- `supabase/migrations/20261229000001_intercity_contracts.sql` with `supabase/tests/57_contracts.sql`: **prepared, not applied. It changes the live database only after the owner's own yes**, and it needs the migration that puts the Titans in the shop first (`work/races`). It makes the offers, lets one player take one, checks every map, gate and speed on the way, takes the fuel, and pays once.

Without that change a signed-in player sees no contracts. A test page shows them with `&contracts=1`: made by the same rules, nothing is paid and the game says so. `&carry=from,to` with a `&trailer=` starts with a load on.
