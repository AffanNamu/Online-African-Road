# Long trucks: heads and bodies

The player drives the **head** (Aro Titan 440, 460, 480) alone, reverses up to a **body** (container, fuel tank, long board, open body), connects it, drives with it and drops it. A job asks for the body its cargo needs.

## Where things are

| What | Where |
| --- | --- |
| The models, from code | `tools/blender/vehicle_kit/tractor.py` (heads), `trailer.py` (bodies), `combination.py` (pictures of both together), `specs/aro_titan_*.json`, `specs/trailer_*.json` |
| Figures and rules, no engine | `NetCore/Trailers.cs`: the bodies and their weights, which cargo needs which body, when the pin is in the jaw, what the driver is told, how a body follows, what goes over the network, how far out the cameras stand, where a body waits beside a road. Tests: `tests/NetCore.Tests/TrailerTests.cs` |
| Heads' engines and chassis | `NetCore/VehicleCatalog.cs` (`Head = true`) |
| The body in the world | `Vehicles/TrailerModelFactory.cs` (from the file), `Vehicles/Trailer.cs` (joint, weight, legs, brakes, lamps, air lines) |
| The game around it | `Game/TrailerYard.cs`: which bodies stand where, the panel with the gold button, the job's body, the last metres when reversing |
| Test pages and pictures | `tools/webgl-longtrucks.js`, `.github/workflows/long-trucks.yml` (pictures on the branch `ci-long-trucks`) |

## How it drives

One `ConfigurableJoint` at the king pin holds head and body (turn 88 degrees each way, nod 14, lean 7). The mass of the body sits over its own axles because wheel colliders cannot carry a mass that lies in front of all of them; the share the pin
really carries (about 30 percent) is passed on as a force, up on the body and down on the plate, so the head sinks a little and its driven wheels grip. The wheels of the body brake with the head's pedal, stronger when loaded. The legs carry the
body until they are up and again before it is let go. A parked body does not move.

Connecting: within 16 m behind the head the panel shows the distance and the side. In the last 9 m the head rolls back at a walking pace and stands when the pin is in the jaw; the driver only steers. Then **G**, d-pad right or the gold button.

## What the phone controls need

* `TouchVehicleInput.PressHitch()` does the same as G. The panel's own gold button already works with a finger; it stands in the middle at the bottom (660 x 112 on the 1920 x 1080 canvas, 150 above the edge). Move it if a control stands there.
* `TrailerYard.Current.On` says whether a body is on. Reversing needs a brake pedal that can be held and steering at the same time.

## What online play needs

* Two bytes beside the vehicle's own state: `TrailerYard.Current.NetBody` and `NetBend` (`TrailerNet` packs and reads them; anything unreadable draws no body).
* At the other players: `VehicleModelFactory.BuildTrailer(spec, ..., physics: false)` for the look, its pin on the plate (`VehicleRig.coupling`), its heading from the bend; between two messages `FollowBody.Yaw` turns it as the head moves.
* Convoy starting places and finishing lines are laid out for vehicles of 8 m; a long truck is about 17 m.

## What the live database needs (nothing has been changed; the owner decides)

* `vehicle_definitions`: `aro_titan_480` exists as "coming soon"; `aro_titan_440` and `aro_titan_460` do not exist yet. Players can own a head once its row is there and available.
* Jobs weigh at most about 4 tonnes today. The body already fits the cargo's name; until jobs carry 5 tonnes or more the driving uses a full load of its kind.

## Test pages

`?smoke=drive&vehicle=aro_titan_480` and one of: `&trailer=trailer_box_01:box` (starts with the body on; `&bend=20` turns it), `&gap=8` with it (the body waits 8 m behind), `&bodies=1` (the four bodies beside the road), `&cargo=Fuel (Diesel)` (a job on this page alone).
