# The screen in the car: live map, way, music

Every vehicle has a tablet. It shows a live map that leads the driver to where the game wants them, in every part of the game, and plays music. Outside the cabin the same map stands in a small card, top right; a touch on either (or `M`) opens the big screen.

## What the driver sees
| Where | What |
|---|---|
| Inside, on the cabin's tablet | the map from behind and above, the next turn with its distance and road, the time and the way left, the clock, the song. The big speed panel, the job card, the money and the key line of the outside views are gone: the car's own dials and this screen say it |
| Outside, a card top right (`Show Minimap` switches it) | the same picture |
| The big screen | **Map** (drag, two fingers, + and -, the whole way, touch a place to go there), **Places** (the nearest fuel, food, markets, hospitals ... friends on the same road, and the other **Cities** a road leads to), **Music**, **Car** (speed, fuel, condition, lights, the job) |

The destination comes from the game itself, the most binding first: the finish of a race, the next stop of a bus route, the pick-up or delivery of a job, and only then a place the player chose. Other players on the same road (a room, a convoy, the street) are blue arrows with their names; the cars of a race have their own colours.

## How it works
| File | Job |
|---|---|
| `NetCore/Navigator.cs` | the way: over the lanes of the traffic network, one-way streets, junctions and roundabouts included; quickest by the roads' own speeds; the steps and the guidance. Pure, tested on every city |
| `NetCore/CityMap.cs` | what is drawn: roads, buildings, land by the water, places. All from the route file, so a new city has its map without extra work |
| `Game/CarNav.cs` | asks the game for the destination, follows the drive, finds a new way when the driver leaves it |
| `Game/MapPainter.cs`, `Shaders/ARO_CarMap.shader` | draws the map with one command buffer, no camera; it replaces the old round map, which drew the whole world a second time |
| `Game/CarScreen.cs`, `CarGlance.cs`, `CarScreenBig.cs`, `MapFace.cs`, `CarIcons.cs` | the screens. Only the one that is seen is drawn, 12 to 30 times a second by the device's quality level, and only when something moved |
| `Game/CarMusic.cs`, `Plugins/WebGL/ARO_Music.jslib` | the music |

The tablet itself belongs to the vehicles (`VehicleRig.screen`, docs/VEHICLE_KIT.md). An old box vehicle has none; it keeps the panels and the card.

## From city to city

Places > Cities lists every map the road network joins to this one (docs/NATIONAL_ROADS.md), with the kilometres and the road. The way then leads to the end of the road out of the city, on the side of the road that leads out (`Navigator.Plan`'s last two figures); `GateKeeper` changes the map there. The city stays chosen over the change of the map, so in the next one the way goes on by itself, until the car is in the city: "Welcome to Kano". Choosing another place, Stop, or changing the map by hand ends it.

## Music
- **The game's own songs:** `StreamingAssets/Music/manifest.json` lists `{ "songs": [ { "file", "title", "artist", "licence", "source", "seconds" } ] }`; a build without it has none. A song is fetched when it is first played, once: the browser then keeps it (Cache Storage "aro-car-songs"), so the next round and the next visit cost the player no data. A song is about 1.3 MB, and its name changes when its sound does. Every song needs its licence in docs/ASSET_LICENSES.md first. Five are the game's own, played by nobody and recorded nowhere: `tools/music/songs.py` holds the notes, `tools/music/band.py` makes every instrument from numbers, and the build makes the files (`python3 tools/music/songs.py Assets/StreamingAssets/Music`, numpy and ffmpeg, half a minute). They are Eko by Evening (Afrobeats), Palm Wine Road (highlife), Arewa Lights (talking drums and a one-string fiddle), Danfo Rush (afro-funk) and Third Mainland (log drums). A build without that step has no songs of its own.
- **The player's own songs:** the button "Play my own songs" carries the device's own file chooser. The files stay on the device: the page plays them from there, nothing is uploaded, nobody else hears them. The browser keeps a copy on the same device (at most 60 songs, 400 MB), so they are there next time; the X beside a song takes it out again.
- **On an iPhone:** the browser plays only after a touch (the player handles it), the volume is on the phone's buttons (the screen then hides its own), and songs of the Apple Music library cannot be chosen, only files.
- Volume: Settings, Audio, "Car Music" (`radio_volume`), under the master volume.

## Test pages
`?smoke=drive&route=ng-kano-city&goto=hospital:2&screen=map`: `goto` takes a kind of place and which of the nearest, `goto=city:kano` leads by road to another city, `screen` opens the big screen at `map`, `places`, `cities`, `music` or `car`. `tools/webgl-carscreen.js` takes the pictures; the workflow `car-screen.yml` puts them on the branch `ci-car-screen`.
