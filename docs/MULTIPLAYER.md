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
- The leader's browser hosts. When the leader's game goes (closed, a phone call, an empty battery) the convoy drives on: its members meet within seconds on a street of its own (`ConvoyLine`, `StreetRules.ConvoyKey`; only members know its number), and the leader finds them there on coming back. Nobody is moved. A member who only lost their own line looks back at the leader's session once. A race is over instead, and a leader who comes back to an empty road is back in the lobby. The server needs no change for it.

## Players' cars hit each other (2026-12-26)
The owner said yes to it that day. Rules in `ARO.NetCore` (`CarMotion`, `BumpRules`, `CarCrash`), the other car's body in `RemoteBody`, decisions in `PlayerBumper`. It is the same on a street, in a convoy and in a convoy's race.
- **Each game moves its own car only.** The other player's car is a body in it, with its weight and one box over all of its ground (`VehicleLayers`: layer 28 mine, 29 others; the two meet nothing of each other in the physics engine).
- **The crash is worked out by the game itself** (`CarCrash`, 2026-12-28). The physics engine was tried twice in the browser: with the cars' own boxes a low sports car climbed a high one, and with one tall box a fast car was 1.7 m deep in the other before the engine answered. Now every pair of boxes is looked at one step ahead, stopped at the metal however fast they are, and pushed and turned as two bodies of these weights are. Nothing can climb, dive under a trailer or be thrown. `tests/NetCore.Tests/CrashTests.cs` plays ten crashes between two games with 50, 180 and 300 ms of delay: both must end with both cars in the same place.
- **Where the other car is now.** News takes 100 to 250 ms. Every game carries the last news on along the same bend to this moment (at most 0.45 s), so that both games see the same crash. This is what Watch Dogs 2 and others do; drawn as it arrives, a car at 100 km/h would be 5 m behind itself.
- **After a hit** the other car moves freely for a quarter of a second, until its own game has said what the hit did, and goes back to its news within 0.6 s. While it is led back to its place, only its real speed counts in a touch, not the speed of the correction (`CarFollow.Honest`): two cars that lean on each other gain none. If only one game saw the hit, it tells the other (`TellHitRpc`), which then feels it, never harder than it thinks possible itself.
- **Long trucks.** The body behind another player's truck is there too (`RemoteTrailer`), hangs on the truck's plate, and counts in its weight.
- **Who can not be hit** (the cars pass through each other, and the car blinks when one drives close to it): the first 5 s after arriving or being put back on the road; a player away for 30 s or in the menu; news older than 0.9 s; two cars that still stand in each other; in a race whoever is home, creeps or goes the wrong way round.
- **Blocking**: whoever pushes against a player's car for 3 s and gets nowhere may drive through it. **Ramming**: three hard hits (25 km/h or more) of one's own making within a minute, and one's car hits nobody for 45 s. The other games count too.
- **Damage**: only one's own part of the blame counts, nothing for the one who was rammed (`VehicleController.Struck`, the same figures as for a wall). Both cars get their dents (`VehicleDamageLook`). `PlayerBumper.Hit` tells the rest of the game about a hit.

## Talking and meeting on the road (2026-12-31)
Players on the same street, in a convoy or in a race have a People page on the car's screen (key P, or a touch on the list of players at the right).
- **Words**: eight ready ones (`NetCore/RoadTalk.cs`), one byte each. They stand in gold over the speaker's car for five seconds and as a line for everybody. Ready words need no moderator and no typing at the wheel; free text stays in the convoy's lobby, where it can be reported. At most one in 1.5 s and six in half a minute, held by the sender AND by every receiver (`TalkGate`). "Follow me" and "I need help" offer the way to the speaker.
- **Meeting place**: "Meet here", or "At my goal" for the place the player is driving to. One for each road, the newest counts. Everybody gets the question with Go / Not now, a blue pin on every map and a sign in the world, and all see how many are there. It ends when its maker ends it or leaves, or after 20 minutes. It travels in a variable of the player (`NetworkVehicle.Meet`), so whoever comes later sees it too.
- **Friends**: "Add friend" sends the asker's own player number to that one player only; the other's number comes back only with their yes. Then both games ask the server (`send_friend_request`), and the second request makes the friendship. No change of the database was needed.
- **Friends elsewhere**: the page also lists the friends who are online, with the city they drive in ("Driving in Kano"; the heartbeat now sends the city), how far it is by road, "Drive there" (the car's map leads to that city by the real roads) and, for whoever is in a convoy, "Invite". The list is read only while the page is open, at most every 20 seconds.
- **Where players drive now**: the numbers for every city come from the online service's own list of open streets (`SessionService.StreetsAsync`, `StreetRules.Where`): names of streets and how full they are, nobody's identity. Shown to whoever is alone on the road (with "Drive there"), under Places > Cities and on the world map. Asked for only while such a page is open, at most every 30 seconds.
- **Mute** stops one player's words, questions and places for this session.
- **Convoy invitations** come while driving as the same small card (Open / Later). They are read only when the bell's count grows.
- Keys: P opens and closes the page, Y and N answer the card. `StreetRules.Protocol` is 4: older builds stay among themselves.

## A convoy goes on to the next city (2027-01-01)
The leader of a convoy that just drives may leave the map by any road (`GameFlowJourney`, `GateKeeper`). A member cannot: the sign says that the leader drives out first.
1. The leader's game asks the server: `end_convoy_drive`, then `set_room_plan(drive, <next map>)`. If that fails nobody goes anywhere.
2. It tells the others (`NetworkVehicle.JourneyRpc`, taken only from the host). They see "The convoy drives on to Kaduna" with Come / Stay; no answer within 10 seconds means Come. Stay leaves the convoy.
3. Everybody loads the next map behind the travel cover, which says who is still awaited. Members say they are ready, the leader starts the drive (`start_convoy_drive`) with a new live session, and all come in by the same road in a row, 22 m apart, the leader in front.
4. After 150 seconds without everybody the leader gets the convoy page and can start by hand.
No change of the database. A shared job or a race stays in its map.

## Test
`tools/webgl-online.js` (workflow `online.yml`, results on the branch `ci-online`): two separate browsers join a street of their own through the real service, look at each other, one drives past the other, the positions are compared, the traffic on the wire is measured, the host leaves and the other finds a street again. Test pages: `?smoke=drive&net=<word>&name=<name>[&netcam=1]`, on loopback pages only. Every other loopback page stays off the streets, so the browser tests of the rest of the game never meet a real player.
`tools/webgl-rooms.js` (job `rooms` of the same workflow, results on the branch `ci-rooms`): two players on a throw-away database make a room, plan, get ready, start and play: a job, a drive in Kano, a race.
`tools/webgl-online.js <build> <prefix> crash` (same workflow, results on the branch `ci-crash`): a car drives into another one, rams it until it is taken out, drives into the body of a long truck, passes the truck that bars the road, and is hit by the truck; both games write down where they have both cars, and the two are compared. Key F9 on a test page shuts the cameras, so that a machine without a graphics card runs the game at full speed.
Pure rules: `tests/NetCore.Tests/BumpTests.cs`, `CrashTests.cs`, `StreetTests.cs`, `RoomPlanTests.cs`. Database: `supabase/tests/55_room_plan.sql`, `mutants_room.py`.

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

## Messages between friends (written, not live)

`supabase/migrations/20270101000001_friend_messages.sql` is **prepared and tested, not applied**: applying it to the live database is the owner's decision (`supabase-apply.yml` with `only`). Until then `list_friend_chats` answers "Could not find the function", `FriendService.CanWrite` stays false and the Message button of the Friends page is disabled with its reason, as before.

With it: a friend can be written to (300 characters), also while offline; the bell rings once for the unread lines of a friend and never tells what was written; "Read" appears under the last lines the friend has seen; a line can be reported (it is hidden from whoever reports it, and the report keeps the text); who is blocked or no longer a friend can neither write nor read. The last 200 lines of each pair are kept. The open window looks for new lines every 3 s while the friends write and every 15 s after two quiet minutes (`FriendChatRules.NextLook`), to save data.

Tests: `supabase/tests/58_friend_messages.sql`, `FriendChatRulesTests`, and the part "messages between friends" of `tools/webgl-rooms.js` (two browsers).

## Lists follow the finger

The lists of the menu (friends, convoys, chat, jobs, vehicles, countries, bus stops) listened to the mouse wheel only. `FingerScroll` lets them be dragged, with a run-on after a swipe; a drag that begins on a button does not press it.

## The car meet

Every evening from 20:00 to 21:00 in West Africa (19:00 UTC) drivers gather in the warehouse yard of one city, another one each day (`CarMeet`: Abuja, Kano, Victoria Island, Jos, Port Harcourt, Kaduna, Yola). Real players are spread over many cities and hours; one place and one hour bring them together. Every game works it out from the date, so no server is asked and nothing is stored, and nothing claims that anybody is there: the sign over the yard counts the real cars.

Half an hour before it begins, whoever drives is asked once ("Car meet in Kano", Go / Drive there / Not now; not in a convoy). The pin stands on the maps, the People page and the world map's cities say when the next one is, on the clock of the player's device. At most 8 see each other (one street). Test pages have none, except with `&meet=1`.
