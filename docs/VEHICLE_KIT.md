# Vehicles: one way in for every 3D model

Every vehicle the player can look at closely is **one file**, `Resources/Vehicles/<id>.bytes`, made from code by `tools/blender/vehicle_kit`. It does not matter where the 3D model comes from:

| The model is | How it comes in |
|---|---|
| a GLB from ARO 3D Studio, or any other GLB we may use | a small spec, `tools/blender/vehicle_kit/specs/<id>.json`, with `source` (address, SHA-256, licence) |
| modelled by our own Blender code | the same spec with `builder` instead of `source` (a module of `vehicle_kit` with `build(spec)`) |
| a finished Unity prefab with a `VehicleRig` | `VehicleDefinition.visualPrefab` or `Resources/Vehicles/<id>.prefab`, as before; it wins over the file |

The game asks in that order (prefab, vehicle file, placeholder boxes), so old and new vehicles work side by side and gameplay code never knows which one it got.

## Bringing in a model from outside
1. Check the licence allows a game, and add the row to `docs/ASSET_LICENSES.md` **first**.
2. Write the spec: which nodes are the wheels, the steering wheel, the glass and the lamps, what each material is (paint, leather, cloth, rubber, metal), the driver's seat and the dials. Everything else has a default. `specs/car_sport_01.json` is the example.
3. `PYTHONPATH=tools/blender python -m vehicle_kit.build --out <folder> <id>`, then `python -m vehicle_kit.preview <folder>/<id>.bytes <prefix> front rear cockpit cabin` and look at the pictures. The preview reads the finished file, so it shows what the game gets.
4. Give it its figures in `ARO.NetCore.VehicleCatalog` (engine, weight, gears, grip, springs, size of the dials). That is the **one place** they live; driving and later races read them there.

The model needs separate wheels and a separate steering wheel, metres, and preferably a modelled cabin. The kit does the rest: levels of detail, soft shadows baked into the corners, the driver with hands closed round this wheel's own rim, camera places, the instrument face.

### A model from ARO 3D Studio (one skin, colours in pictures)
A generated or scanned model usually has no parts and brings its colours as pictures. Three more lines in the spec make it a vehicle of the traffic:

- `"wheels": [{"node": "fl", "cut": {"at": [x, y, z], "radius": r, "width": w}, ...}]` cuts a wheel out of the skin at that place (metres, front at -y), so it can roll and steer.
- `"skin": {"side": 1024}` gives the near level one small picture of its own, painted again from the original's pictures. The levels further away keep their colours in their corners and need no picture.
- `"remove": [".*_LOD[123]"]` leaves the Studio's own lighter copies out: the kit makes its own.

Cracks and crumbs are closed and swept, and what no light reaches (the inner side of a double skin) goes. The first test was the Studio's keke: 115,000 faces came down to 13,000, about 1.8 MB with its picture. `"surfaces": {".*": {"smooth": 0.42, "metal": 0}}` calms the shine, which generated pictures often overdo.

Such a model needs an address the build can fetch it from (`source.url` with its SHA-256); models never go into this repository. Until the Studio's models have one, `ARO_VEHICLE_SPECS=<folder>` with `"source": {"file": "..."}` builds one on your own machine.

## The screen in the cabin
Every vehicle a player can sit in has a tablet beside the wheel: node `display`, role `display` in the vehicle file, one flat piece with exact picture places (u to the driver's right, v up). Its picture area is **always 16:10** (`VehicleScreen.Aspect` = 1.6), whatever the vehicle, so one picture fits every cabin. Draw it at 1024 x 640 or 768 x 480 on a phone.

```csharp
var screen = rig.screen;                      // VehicleRig.screen, a VehicleScreen; null for the old placeholder boxes
screen.Show(myRenderTexture);                 // stays on until the next call; the caller owns the texture
if (screen.InView) RedrawTheMap();            // only while the camera sits inside is it worth drawing
screen.Rest();                                // back to the quiet map picture the vehicle came with
```

The screen gives its own light (it dims itself at night) under glass that catches a little sky (`ARO/VehicleScreen`). `screen.Surface` is the renderer, for touches by ray: the hit's texture place is the place on the picture. Where it stands is one line of the spec: `"tablet": {"at": [x, y, z], "w": 0.27, "tilt": 8, "yaw": 10}` (Blender axes, metres, degrees; `yaw` turns it to the driver). A cabin without one does not build.

## Cabins of the year 2050
`"cabin_look": "2050"` in the spec of a car, truck, van or bus gives it the driver's place of `vehicle_kit/cabin50.py`: one floating sheet of glass with the digital instruments and the map tablet, a low squared wheel, a dark wing over a light body, one line of light from door to door (`"glow": [r, g, b]`, which also tints the cabin at night) and a woven brass pattern. The car's own materials keep its character: `dash`, `dash2`, `seat`, `seat_mid`, `trim`, `metal`, `inlay`, `wheel_inlay`, `charm`. A model from outside gets the glass, the tray and the selector from its function in `extras.py` (`car_sport_01`). The instruments are the picture `dash50` of the file; the game lights the ring, sets the speed from the strip of digits, the gear letter and the power bars (`ARO/VehicleDash`, `_Style` 1).

Between dash and seat a small tray floats, with the **selector** (a turning part of its own, role `selector` in the file) in the driver's reach. `"pattern"` (diamonds, zigzag, rings, waves, arrows, speed) gives each vehicle its own woven or cut ornament.

## What moves, sounds and glows
All of it is presentation: it reads the vehicle and never changes how it drives.

| Part | Where | What it does |
|---|---|---|
| Instruments, gear hand, nod | `NetCore/CabinMotion.cs` (pure, tested), used by `VehicleAnimator` | The figure and the ring run smoothly to the true speed; the engine ring drops at each gear change; signs for indicators, lights, handbrake, low fuel (under 12 percent) and damage, all lit for a moment at the start as in a real car. When park, reverse or drive changes, the right hand goes to the selector, turns it and returns; the cabin gives a small nod (the Camera Shake setting turns it down) |
| Places for the hand | points `reach_at` and `reach_turn` in the vehicle file | the wrist on the selector and how it is turned there; without them the hand stays on the wheel |
| Sound | `NetCore/EngineTones.cs` (pure, tested), played by `EngineAudio` | Loops made in code when the drive starts, one calm and one pulling, and short sounds for a gear change, the selector, the indicator and a lorry's air brake. A browser cannot run `OnAudioFilterRead`, which is why the old engine was silent on the web |
| Glow of the lamps | points `lamp_<brake, left, right, reverse, head>_<n>` (the angles carry half the width and height), drawn by `LampGlow` with `ARO/VehicleGlow` | A lit lamp throws light around itself, so it is seen by day too: the player's vehicle, other players' vehicles and the traffic within 220 m |
| Lamps of the traffic | `TrafficLampState` in `CabinMotion.cs` | brakes when it slows or stands, indicates before it turns |

## What is in the file
The format is written down at the top of `vehicle_kit/pack.py` and read by `ARO.NetCore.VehicleAsset`, which refuses a bad file with the reason. The look of a surface travels in its vertices (colour, shadow, metal, smoothness, which paint, what kind of material), so bodywork, wheels, cabin and driver share one material (`ARO/Vehicle`): a car is about fifteen draw calls and no texture atlas. Glass and the instrument face have their own small shaders. The paints are material colours (`_BaseColor`, `_Paint2`, `_Accent`), so the Garage recolours it.

`VehicleModelFactory` builds the vehicle, `VehicleAnimator` turns the steering wheel with the driver's arms on it, steers the brake calipers and moves the needles, `VehicleSky` tells the shaders what sky to reflect.

## The traffic
A spec with `"traffic": true` also writes `<id>_traffic.bytes`: three lighter levels of detail of the same model, everything that does not move joined together. A spec with `"only_traffic": true` writes only that (the keke, the okada with its rider). `ARO.NetCore.TrafficFleet` says which model and paint an agent of the traffic wears, `TrafficModelFactory` draws it (one mesh per level, wheels of its own only in the nearest level), and `TrafficManager` moves it exactly as it moved the boxes. A model that is missing falls back to the box.

The finest level (and the picture of a one-skin model) lies in a file of its own, `<id>_near.bytes`, and only the highest setting reads it: a phone downloads and keeps about 5 MB for the whole traffic instead of 11 (packed), and never touches the other file. In a build that keeps the vehicle files beside the game, read it with the same call as the others (`VehicleFiles.Read(id + "_near")`), and leave it out of what is fetched before the start.

## Checks
`tests/NetCore.Tests/VehicleFileTests.cs` (format, figures, arms, car cameras), `CabinMotionTests.cs` (instruments, gear hand, traffic lamps, engine sounds), `tools/blender/tests/test_vehicle_kit.py` (build), `tools/webgl-vehicles.js` (the real game, with pictures). Binaries are never committed: CI builds the files from the specs.

## Service vehicles

A spec with `"service": true` (the recovery truck, `recovery_01`) is only ever seen from outside: it gets a `_traffic` file and no file of its own. A `deck` point says where a loaded vehicle stands. Indicator lamps higher than 2.95 m are beacons and shine all round (`LampGlow`). See `docs/BREAKDOWNS.md`.
