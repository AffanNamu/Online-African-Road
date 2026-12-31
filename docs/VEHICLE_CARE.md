# Vehicle care: oil, brakes and tyres that wear

The owner's directive of 2026-12-27 (section B: vehicle maintenance and condition). It stands on what was there: the server's own odometer, the Garage's Maintenance page, the coins and their ledger. The damage figure
(crashes, `docs/BREAKDOWNS.md`) stays what it was.

## What there is

| Part | Life | Felt from 60 % on | Worn out |
|---|---|---|---|
| Engine oil | 250 km | less engine power | 82 % of the power |
| Brakes | 400 km | longer way to stop | 65 % of the brake force |
| Tyres | 600 km | less grip, twice as much lost on a wet road | 82 % dry, 64 % in heavy rain |

* **Rules:** `NetCore/VehicleWear.cs` (pure, `tests/NetCore.Tests/VehicleWearTests.cs`). Nothing is felt before 60 %, then it comes slowly; a worn-out vehicle still drives to the garage.
* **In the drive:** `VehicleController.Wear` counts on with every kilometre and lowers power, brake force and grip. From 85 % the engine sign in the cabin lights up and the driver is told once which part is due.
  Races are driven with new parts: the strongest engine wins.
* **In the Garage** (Maintenance): a bar and a word for each part, *Change* for one part, *Full service* for all that are worn. Prices come from the server and grow with the vehicle's weight.

## On the server (prepared, NOT live)

`supabase/migrations/20261231000001_vehicle_service.sql`: three numbers per vehicle (the odometer reading at the last service of each part), the function `service_vehicle`, and the wear and prices added to what
`list_my_vehicles` and `get_vehicle_service_quote` answer. Wear is only ever worked out from the odometer the server itself keeps, so a changed game cannot fake it. Vehicles that exist start with new parts. Tests:
`supabase/tests/58_vehicle_service.sql`, `40_upgrade.sh`, 14 mutants (`mutants_service.py`). **It goes into the live database only with the owner's own yes.** Until then the game works as before: parts count as new,
and the Service button says that it opens soon.

Kilometres in free driving are not counted by the server (as with damage), so they wear the parts only until the drive ends.

## Looking at it

`?smoke=drive&vehicle=car_saloon_01&wear=95,95,95` starts a test drive with worn parts (oil, brakes, tyres, per cent).

**On the road.** Tyres can also be changed at a tyre mender's stand beside the street (docs/PEOPLE_AND_CROWDS.md, section 7): stop at it, press F or the button. It is `service_vehicle` with the part `tyres` and costs the same.
