# Touch controls

Owner's yes of 2026-12-24: phone controls in C#, one set for the web page, the iPhone app and the Android app, modern to look at, and fast. The player chooses the steering, the places of the buttons and the camera.

## What the player has
| Where | What |
|---|---|
| Left thumb | steering. **Slide** (first choice: put the thumb down anywhere in the lower left and move it), **Wheel** (goes round under the finger like a real one, more than a full turn each way when set calm; in the inside view the car's own steering wheel can be taken by the rim too), **Arrows**, or **Tilt** (turn the phone) |
| Right thumb | gas and brake. They are not switches: further up the pedal is more. A lever for forward (D) and back (R), the handbrake |
| Above the steering | left and right indicator, hazard lights, lights (off, on, high beam), horn |
| Top | menu, camera, choices. They stand clear of the map card outside, and of the car's own screen, dials and the driver's hands inside |
| Free part of the screen | one finger turns the camera, two fingers bring it nearer or further, two quick taps put it back |

**Choices** (kept on the device): steering style, pedals to the left, size of the buttons, how strongly they show, how quickly the steering answers, and *Move the buttons*: every button can be dragged to where the hand wants it.
**Camera**: all eight views by name in one strip, each with the place the player gave it; the last view is there again the next time.

The controls show when the screen is touched, and go when a key, a mouse or a gamepad is used. Keyboard and gamepad work as before.

## How it works
| File | Job |
|---|---|
| `NetCore/TouchModel.cs` | places of the buttons for any screen (points, cut-outs, both hands), steering, pedals, lever. Pure, tested |
| `NetCore/TouchDeck.cs` | which finger holds what; the strips and panels; camera gestures |
| `NetCore/CameraOrbit.cs` | the player's own camera place per view, and how it is kept |
| `NetCore/TouchArt.cs`, `TouchScene.cs` | every shape, drawn by code into one picture at the screen's own sharpness; every button as squares of one mesh |
| `Game/TouchControls.cs` | the only Unity part: fingers from the Input System, one draw call, the words |

* **Fast**: the fingers are read before the vehicle in the same frame; one draw call and one picture for all buttons; no picture files to load; the mesh is made again only when something changed.
* **One road in**: the thumbs join in `KeyboardVehicleInput.Read`, so a city drive, a job, a race and a drive with friends have them without their own code. A race has no pads of its own any more while these show.
* **The car's own screen stays free** inside: the buttons keep their places, and the driver's head rests a few degrees to the side and sees a little wider, only as much as that vehicle and that phone need (`TouchLayout.HeadFor`, `FollowCamera.HeadTurn`).
* **The lever** uses the inputs the vehicle already has (its brake at a standstill means back); the driving code is unchanged. So the engine button and gears by hand are not here: they need a change in the driving code, which is the owner's to allow.

## Tests
`TouchTests` (.NET): no button on another, none under a cut-out or on the map card, on screens from 568 x 320 to a tablet, both hands, all sizes and styles; steering, pedals, lever, camera, saved choices.
`tools/webgl-touch.js` (workflow `touch.yml`, pictures on the branch `ci-touch`): the real WebGL build in a phone-sized browser with several real touch points at once. It drives, brakes, reverses, uses every button, goes through the views and the choices, loads the page again, and checks that nothing covers the car's screen.
`tools/touch/preview`: drawings of the buttons without Unity, to judge a change in seconds. They are drawings, not the game.

**Only a real phone can show**: how fast it is, how it feels, tilting (the iPhone asks for permission), and the cut-out of a real phone.

## For the phone apps (not built today)
The same code runs there. The iPhone app still needs an Apple developer account, a build on a Mac runner and a text saying why the app reads motion; the Android app a signing key and a Play account; both a Unity build target in the workflow, a safe-area check on devices, and a frame rate set to the screen's (60 or 120).

## The web version on a phone
A phone's graphics chip reads pictures in ASTC, a computer's in DXT. One web build holds one of the two, and the other device unpacks everything in its memory, which can be too much for a phone. So the build of `touch.yml` makes both (`BuildScript`, `-phoneTextures`): the page asks the browser what it can read and loads that data file only. The host sends the packed files with `Content-Encoding: gzip`, so the browser unpacks them while they arrive.
The test page for real phones is `tools/testpage` (workflows `testpage.yml`, `testpage-live.yml`).

## The data of a phone

The owner's phone lost about 5 GB on the test page (2026-12-27): every start, and every time the iPhone closed the page and loaded it again, downloaded the whole game (142 MB then). Players pay for every MB, on Wi-Fi too, so:

* **Once.** `tools/testpage/pack.js` cuts the big files into pieces named after their content; `store.js` downloads a piece once and keeps it in the browser's storage (Cache Storage). Every start, and every reload, reads from there. A download that breaks off goes on where it stopped. A new build fetches only the pieces that changed, and the old ones leave the phone.
* **Said first.** The start page shows how many MB this start will download before anything is fetched, or that nothing is needed.
* **Less.** The pieces are packed with Brotli. The vehicle files lie beside the game (`VehicleFiles`), so a player downloads the traffic and the chosen vehicle, not all of them. A phone gets only the phone's pictures: ETC2, crunched, at most 1024 points (`ContentTextureImporter.ForPhones`).
* **While driving** nothing big is fetched. The game's own songs are downloaded once each and kept (`ARO_Music.jslib`).
* Unity's own "data caching" is off: it keeps a second copy and holds the whole file in memory while it writes it.
* Measured by `tools/testpage/data.js` (counted at the server, in Chromium and in WebKit, Safari's engine); workflow `testpage-memory.yml`.

The Android and iPhone apps carry the game inside the app: nothing of the above is downloaded while playing.

## The memory of a phone

An iPhone closes a page that takes too much memory and loads it again by itself. Counted by `tools/testpage/watch.js` (the game's own memory, pictures, shapes, render targets) over a long drive (`memory.js`):

* An iPhone cannot read the picture form of computers (DXT) and unpacks it: 476 MB of pictures in Lagos instead of 125. The phone data file carries a form it reads as it is.
* The page holds the whole data file in memory for as long as it is open (174 MB for a phone). Most of the vehicles in it are never on the road of one drive: they now lie beside the game. And the largest building pictures (2048 points) go to a phone at 1024.
* The game's memory grew in the middle of a drive (239 to 286 MB); Safari copies all of it each time. It now starts at 320 MB and grows in steps of 32.
* If a phone still loads the page again, the drive goes on in the same vehicle at the same place (`LastPlace`), and the page says for a moment how much the game took.
