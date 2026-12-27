# Damage, breakdowns and help on the road

The owner, 2026-12-26: on a spoiled road a car may crash or get stuck "until they have called emergency so that they will come and take ... the car to start moving. Then maybe the car will transfer to garage"; and "based on car number, the engine should be separate ... you have to categorize".

## What damage does (`NetCore/Breakdown.cs`, `EngineHealth`)

One damage figure, the one the game always had (0 to 100, from the force of each crash; the server keeps it and the Garage repairs it).

| Damage | The vehicle |
|---|---|
| under 40 | drives exactly as before |
| 40 to 70 | the engine loses up to 30 % of its power; from 50 a little smoke |
| 70 to 100 | it also misfires, will not go over 45 km/h, and smokes more and darker |
| 100 | the engine is dead: no power until help comes |

A crash is seen: up to six dents are pressed into the bodywork where it was hit, the paint is rubbed off to the primer, lamps and grille bend with the sheet (`VehicleDamageLook`, `ARO_VehicleDents.hlsl`), a lamp in the middle of the blow is broken and gives no light, a blow of 14 % or more cracks the window next to it, seen from outside and from the driver's seat (`ARO_VehicleGlass.shader`), and smoke comes from under the bonnet (`ARO_VehicleSmoke.shader`, worked out on the graphics chip). The marks stay until the vehicle is repaired.

## The call for help (`Game/RoadsideHelp.cs`, rules in `NetCore/Breakdown.cs`, the truck's way in `NetCore/HelpPath.cs`)

1. **Trouble is seen** when the engine is dead, the tank is empty (not at a pump), the vehicle lies on its side, or it has not moved 2 m in 6 s of pressing the pedal. Waiting, parking and queues never count.
2. **Call for help** (button, or G). The ARO Assist recovery truck (`recovery_01`, a service vehicle: seen from outside only) drives up along the road, passes on the free side and stops in front.
3. **The driver picks.** *Get me moving* (G): the vehicle is set upright on its lane, damage comes down to 65 at most (it runs, not at full strength), and an empty tank gets 8 litres. *Take me to the garage* (B): the winch pulls the vehicle onto the deck (a truck or bus too long for it follows on the bar), the picture goes dark, and the Garage opens on the repair page.
4. On *Resume* the vehicle stands on the road where help picked it up. On a job that also means the server sees no jump in the position.

**Money.** Help on the road is free and nothing here touches the wallet. A repair costs what the server's `garage_service_quote` says and is paid by the server's `repair_vehicle`, as before. The server learns of new damage only when a job is delivered (`complete_job`), so damage from free driving is put right by the garage without a charge. Charging for it needs a server function that records damage outside jobs: a live database change, so it waits for the owner's own yes.

**Known limit of the server.** `complete_job` accepts at most 3 % more damage per driven kilometre. A job with a heavy crash on a short trip is refused at delivery. This belongs in the same database change.

## Engine classes (`NetCore/EngineClass.cs`)

An engine's name is its class and its number, and the number is its horsepower: `Super 730`, `City 110`. A higher class is always the faster car (a test drives every pair against each other).

| Cars and vans | from | today |
|---|---|---|
| City | 0 hp | Tarmac Hatch, Lagos Danfo |
| Road | 150 hp | Sahel Hauler, Zuma Saloon, Zuma Family, Sahel 4x4 |
| Power | 250 hp | Obudu Highland |
| Sport | 400 hp | Zuma RS, Obudu Regent |
| Super | 600 hp | Zuma GT (734 hp, 0 to 100 km/h in about 3.2 s) |

Trucks and buses have their own: Light duty, Medium duty (from 260 hp), Heavy duty (from 400 hp). `EngineClasses.Of(vehicleClass, hp)` also names an upgraded engine. The figures themselves stay in `VehicleCatalog`. The three vehicles of the live backend keep theirs unchanged; the newer ones have traction control, so the strong engines do not only spin their tyres.

## Looking at it

`?smoke=drive&vehicle=car_saloon_01&trouble=dead|stuck|roll|fuel|crash`, with `&help=moving|garage` to let the page answer by itself. `VEH_ONLY=help node tools/webgl-vehicles.js` takes the pictures.
