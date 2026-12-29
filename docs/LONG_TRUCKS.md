# Long trucks: heads and bodies

The player drives the **head** (Aro Titan 40, 60, 440, 460, 480, 560, 620) alone, reverses up to a **body** (container, fuel tank, long board, open body), connects it, drives with it and drops it. A job asks for the body its cargo needs.

## Where things are

| What | Where |
| --- | --- |
| The models, from code | `tools/blender/vehicle_kit/tractor.py` (heads), `longnose.py` (what stands in front of the windscreen of the 560 and 620, and the room behind their seats), `trailer.py` (bodies), `combination.py` (pictures of both together), `specs/aro_titan_*.json`, `specs/trailer_*.json` |
| Figures and rules, no engine | `NetCore/Trailers.cs`: the bodies and their weights, which cargo needs which body, when the pin is in the jaw, what the driver is told, how a body follows, what goes over the network, how far out the cameras stand, where a body waits beside a road. Tests: `tests/NetCore.Tests/TrailerTests.cs` |
| Heads' engines and chassis | `NetCore/VehicleCatalog.cs` (`Head = true`) |
| The body in the world | `Vehicles/TrailerModelFactory.cs` (from the file), `Vehicles/Trailer.cs` (joint, weight, legs, brakes, lamps, air lines) |
| The game around it | `Game/TrailerYard.cs`: which bodies stand where, the panel with the gold button, the job's body, the last metres when reversing |
| Test pages and pictures | `tools/webgl-longtrucks.js`, `.github/workflows/long-trucks.yml` (pictures on the branch `ci-long-trucks`) |

## How it drives

One `ConfigurableJoint` at the king pin holds head and body (turn 78 degrees each way, nod 14, lean 7; the plate rubs, so the body does not whip round). The mass of the body sits over its own axles because wheel colliders cannot carry a mass that lies in front of all of them; the share the pin
really carries (about 30 percent) is passed on as a force, up on the body and down on the plate, so the head sinks a little and its driven wheels grip. The wheels of the body brake with the head's pedal, stronger when loaded. The legs carry the
body until they are up and again before it is let go. A parked body does not move.

Connecting: within 16 m behind the head the panel shows the distance and the side. In the last 9 m the head rolls back at a walking pace and stands when the pin is in the jaw; the driver only steers. Then **G**, d-pad right or the gold button.

At speed the front wheels turn only as far as the load stays upright (`LongSteer`), and the driven wheels do not spin under a body. The sides of a body are solid down to 0.42 m, so a barrier turns it away.

## The heads and their engines

The engine follows the number in the name; a test keeps it so.

| Head | Kind | Engine | Its own look |
| --- | --- | --- | --- |
| Titan 40 | town, two axles | 340 HP, 1,700 Nm | red and cream, painted bars, round lamps, words on the visor |
| Titan 60 | town, three axles | 400 HP, 1,950 Nm | black and gold, tall shield, steel guard |
| Titan 440 | long roads | 440 HP | orange, one bright wing over a honeycomb mouth, round lamps, covered wheels |
| Titan 460 | long roads | 460 HP | blue, two framed mouths, upright lines of light, bright caps |
| Titan 480 | long roads | 480 HP | white and gold, black mask with slats that dip to the middle |
| Titan 560 | long nose, classic | 560 HP, 2,700 Nm | red, bright drum grille, twin round lamps, two stacks, bright caps; red leather, wood, brass lamps |
| Titan 620 | long nose, modern | 620 HP, 3,000 Nm | green and gold, one flowing skin, lines of light, closed sides, covered wheels; ivory and green, small lights in the ceiling |

For the shop and the garage: `VehicleCatalog` holds the figures; paint, second colour and leather are three colours of each vehicle (`paint1`, `paint2`, `accent` in its spec, masks in the file), wheels are a mesh of their own. A suggestion only, prices are the owner's: 40 free or first, 60 and 440 to 480 for coins earned by driving, 560 and 620 the dear ones.

## A head alone and other warehouses

`Game/WarehouseStop.cs`, rules in `NetCore/Warehouses.cs`. Without a job, a head shows the nearest warehouse with open work (within 12 km): GO puts the marker on it, NEXT names another. Standing there (45 m, 6 km/h) the three best paid jobs are listed with the body each needs; TAKE THIS JOB or G asks the server exactly as the Jobs page does (`accept_job`), with the head the player sits in. Then the body waits beside the road there. A warehouse exists where the job board has a job that starts there, so a city without jobs shows none. The box stands on the left, under the job card (492 x 532 on the 1920 x 1080 canvas).

## What a port's crane needs

* The long board `trailer_flat_01` takes a grey sea container (load `container`, 12.19 x 2.44 x 2.70 m, the size every crane model should lift).
* `TrailerYard.Current.On` is the body behind the player's head (or a parked `Trailer`). `t.LoadSpot` is the point in the world where the middle of the container's underside comes to rest, and the container lies along `t.transform.forward`.
* `t.Receive("container", 24000f, height, seconds, landed)`: from `height` metres over that point the body's own container comes down, slower at the end, and its weight lands on the wheels. Until then the crane moves its own copy: hide that copy when `Receive` answers true and hang the cable on `t.LoadPart("container")`. It waits while the truck rolls; false when the body is not free.
* `t.GiveUp(height, seconds, gone)`: the way back, for unloading.
* The driver cannot drop the body while a load hangs over it (`t.Hanging`).

## What the phone controls need

* `TouchVehicleInput.PressHitch()` does the same as G. The panel's own gold button already works with a finger; it stands in the middle at the bottom (660 x 112 on the 1920 x 1080 canvas, 150 above the edge). Move it if a control stands there.
* `TrailerYard.Current.On` says whether a body is on. Reversing needs a brake pedal that can be held and steering at the same time.

## What online play needs

* Two bytes beside the vehicle's own state: `TrailerYard.Current.NetBody` and `NetBend` (`TrailerNet` packs and reads them; anything unreadable draws no body).
* At the other players: `VehicleModelFactory.BuildTrailer(spec, ..., physics: false)` for the look, its pin on the plate (`VehicleRig.coupling`), its heading from the bend; between two messages `FollowBody.Yaw` turns it as the head moves.
* Convoy starting places and finishing lines are laid out for vehicles of 8 m; a long truck is about 17 m.

## What the live database needs (nothing has been changed; the owner decides)

* `vehicle_definitions`: `aro_titan_480` exists as "coming soon"; the other six heads do not exist yet. Players can own a head once its row is there and available.
* Jobs weigh at most about 4 tonnes today. The body already fits the cargo's name; until jobs carry 5 tonnes or more the driving uses a full load of its kind.

## Test pages

`?smoke=drive&vehicle=aro_titan_480` and one of: `&trailer=trailer_box_01:box` (starts with the body on; `&bend=20` turns it), `&gap=8` with it (the body waits 8 m behind), `&bodies=1` (the four bodies beside the road), `&cargo=Fuel (Diesel)` (a job on this page alone), `&warehouse=1` (a warehouse 160 m ahead with three jobs, on this page alone), `&trailer=trailer_flat_01&crane=1` (a container is set down after 6 s).

## On a phone (2026-12-29)

- The test page has a section "Aro Titan long trucks" with all seven heads. "What it pulls": container, tank, open or flat. "How it starts": the body eight metres behind (reverse, tap CONNECT, drive, tap DROP), the body on already, or in the warehouse with all four bodies in their bays and loads for other cities (`docs/CONTRACTS.md`).
- The words and the CONNECT / DROP button stand between the controls, at least 44 points high (`NetCore/HitchPanel.cs`, test `TheButtonToConnectABodyIsClearOfTheControls`).
- `tools/testpage/titan.js` plays it by touch alone on the finished page; `.github/workflows/long-trucks.yml` runs it (jobs `site` and `phone`).
