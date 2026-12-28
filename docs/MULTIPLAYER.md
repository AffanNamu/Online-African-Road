# Multiplayer

The owner's goal (2026-12-23): every moving car in the game is a real person playing online, with that person seen inside; parked cars are empty. Computer drivers stay until enough people play (not decided by the owner yet).

## How it works now
- **Transport and sessions.** Unity Multiplayer Services *Sessions* with Relay (`SessionService`), Netcode for GameObjects 2.2. One player's browser is the host, the relay passes the others through to it. Browsers have no UDP: the web build uses secure WebSockets (`UseWebSockets`, set before every session).
- **Why it never connected before.** The project used `com.unity.services.multiplayer` 1.1.2. Unity's changelog for 1.1.5: "Fixed an internal task scheduling issue that caused Session Create and Join operations to hang indefinitely on WebGL." The project now uses 1.1.8.
- **Streets** (`StreetRules`, `StreetOnline`). A player who sits in a vehicle is put on a street with others who drive the same world and the same network version: join one with room, else open one. No server of ours is asked and nothing is stored. When a street ends (its host left), the others find the next one. The panel in the drive says who is there and how far away. `StreetOnline.SwitchedOn` is the one switch.
- **Convoys** (private groups) have a session of their own; see below. A player leaves the street when they join one.
- **What travels.** The place, the speed and the turning of the car 15 times a second when it moves (`NetMotion`, 37 bytes; nothing when it stands), five bytes of state 10 times a second (lamps, horn, brake, reverse, steering, speed, damage), once the name, the model and the driver's look. Positions never touch Supabase.
- **What the others see** (`RemoteCar`). The same model, wheels that roll and steer, lamps, the name above it (within 140 m, if the setting is on), and the driver of the vehicle file at the wheel in the player's own shirt and skin tone (`DriverLook`, from the player's id, so it is the same every time). The hands turn the wheel as the player does.
- **Not a trust boundary.** Names are self-declared, rewards never depend on session data; each player's own telemetry is validated server-side (SECURITY.md).

## Convoys: play together with friends (2026-12-24)
The owner chose the name on 2026-12-24: playing together is called a **convoy** everywhere a player reads it. The code of the newer parts says `Room` for the same thing.
The owner: "they should maybe create a room and play in many ... for jobs and for races". Built on the convoy lobby that was there (leader, invite only, password, ready check, chat), not beside it.
- **The leader plans** (`DashboardRoomPlan`, rules in `RoomPlan`): drive together in one of the worlds, one job for everybody, or a race. The server checks it, tells everybody and clears the ready flags. At the start it checks every member: online, ready, level, a working truck, no other job.
- **Everybody goes to the same world** (`GameFlow.ConvoyDriveFlow`, `ReloadWorld`, `ContinueRoom`): a player who has another world loaded gets the right one first and carries on there. Each starts at a place of their own in the row, 22 m apart, the leader in front (`RoomPlan.Slot`, `FromBack`).
- **A job together**: each takes the same job with their own truck and their own assignment, drives it, and is paid by the ordinary rules (`complete_job` already pays 10% more for each partner, at most 30%). Strangers still cannot take a full job.
- **A race** (`RoomRace`, `RoomRaceRules`, hooks in `RaceSession`): only the players of the convoy, no computer drivers. When all stand on the grid (or after 60 s) the host sets the signal on the shared clock; each game counts down to the same moment, shows the others where they really are and tells the others its own finishing time. No coins are won or lost.
- **The database migration `20261224000001_room_plan.sql` is LIVE since 2026-12-26** (the owner's yes of that day covered this one alone; run 52016414822 of `supabase-apply.yml` with `only`, checks passed, no row lost): four columns on `convoys`, the new function `set_room_plan`, and new versions of `accept_job`, `set_my_ready`, `start_convoy_drive`, `_convoy_json` and `list_open_convoys`. Five older migrations still wait for their own yes (`20261021…`, `20261022…`, `20261023…`, `20261110…`, `20261114…`): never run the workflow without `only` for one change.
- The leader's browser hosts: when the leader closes the game, the drive ends and the convoy is back in the lobby.

## Players' cars hit each other (2026-12-26)
The owner said yes to it that day. Rules in `ARO.NetCore` (`CarMotion`, `BumpRules`), physics in `RemoteBody`, decisions in `PlayerBumper`. It is the same on a street, in a convoy and in a convoy's race.
- **Each game moves its own car only.** The other player's car is a body in it with its weight, one upright box over all of its ground (with the cars' own boxes a low sports car slid under a high one and climbed it, browser test of 2026-12-27), on a layer that meets nothing but the player's own car and what it pulls (`VehicleLayers`: 28 mine, 29 others). When they touch, the physics pushes both.
- **Where the other car is now.** News takes 100 to 250 ms. Every game carries the last news on along the same bend to this moment (at most 0.45 s), so that both games see the same crash. This is what Watch Dogs 2 and others do; drawn as it arrives, a car at 100 km/h would be 5 m behind itself.
- **After a hit** the other car moves freely for a quarter of a second, until its own game has said what the hit did, and goes back to its news within 0.6 s. No hit gives more push, lift or spin than two bodies of these weights can (`BumpRules.MaxPush`). If only one game saw the hit, it tells the other (`TellHitRpc`), which then feels it, never harder than it thinks possible itself.
- **Long trucks.** The body behind another player's truck is there too (`RemoteTrailer`), hangs on the truck's plate, and counts in its weight.
- **Who can not be hit** (the cars pass through each other, and the car blinks when one drives close to it): the first 5 s after arriving or being put back on the road; a player away for 30 s or in the menu; news older than 0.9 s; two cars that still stand in each other; in a race whoever is home, creeps or goes the wrong way round.
- **Blocking**: whoever pushes against a player's car for 3 s and gets nowhere may drive through it. **Ramming**: three hard hits (25 km/h or more) of one's own making within a minute, and one's car hits nobody for 45 s. The other games count too.
- **Damage**: only one's own part of the blame counts, nothing for the one who was rammed (`VehicleController.DamageShare`). Both cars get their dents (`VehicleDamageLook`). `PlayerBumper.Hit` tells the rest of the game about a hit.

## Test
`tools/webgl-online.js` (workflow `online.yml`, results on the branch `ci-online`): two separate browsers join a street of their own through the real service, look at each other, one drives past the other, the positions are compared, the traffic on the wire is measured, the host leaves and the other finds a street again. Test pages: `?smoke=drive&net=<word>&name=<name>[&netcam=1]`, on loopback pages only. Every other loopback page stays off the streets, so the browser tests of the rest of the game never meet a real player.
`tools/webgl-rooms.js` (job `rooms` of the same workflow, results on the branch `ci-rooms`): two players on a throw-away database make a room, plan, get ready, start and play: a job, a drive in Kano, a race.
`tools/webgl-online.js <build> <prefix> crash` (same workflow, results on the branch `ci-crash`): a car drives into another one, rams it until it is taken out, drives into the body of a long truck, passes the truck that bars the road, and is hit by the truck; both games write down where they have both cars, and the two are compared. Key F9 on a test page shuts the cameras, so that a machine without a graphics card runs the game at full speed.
Pure rules: `tests/NetCore.Tests/BumpTests.cs`, `StreetTests.cs`, `RoomPlanTests.cs`. Database: `supabase/tests/55_room_plan.sql`, `mutants_room.py`.

## Known gaps
- A dent in another player's car is seen by the two who crashed, not by a third player.
- Whoever changes their own game can still drive through others or claim hits. A claimed hit moves a car no more than its own game thinks possible (`BumpRules.Told`).
- The host is a player's browser: when that player closes the game or hides the tab, the street ends for everybody and they look for another (a few seconds alone).
- At most 8 players on a street (`StreetRules.PlayersPerStreet`): the host uploads every car to every guest, which grows with the square of the players.
- The traffic is each player's own: two players do not see the same computer-driven cars.
- One driver model per vehicle, in different clothes and skin tones; no women, no choice of face yet.

## Growing to streets full of real players
The step that changes everything is a **street server of our own** instead of a player's browser as host: it stays when players leave, and it sends each player only the 30 nearest cars, so a city can hold hundreds.
Rough measurement (2026-12-23, one Node process, synthetic players, 10 updates a second, 20 bytes a car, 30 nearest cars each): 300 players 7% of one processor core and 5 KB/s a player; 1,000 players 48% of one core and 6 KB/s a player, 5.8 MB/s together. Real players and the encryption cost more; half of that is a safe first figure.
Prices looked up on 2026-12-23: see the table in the owner's report of that day; sources Unity Gaming Services pricing (Relay: 50 average players free with 3 GiB each, then $0.16 a player and $0.09 per GiB in Europe and the US), Hetzner (CX23 5.49 EUR a month, 20 TB of traffic included).
