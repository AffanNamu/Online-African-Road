# Races: the strongest engine wins

Owner, 2026-12-23: some players come "to maybe perform, challenge themselves. So user will win only based on his car, if his car have the most powerful engine. So this is also another business for this game"; later the same day: "the racing place, it should be different" and "every player that you see in this game, it is a real player".

State: **prototype on the branch `work/races`**. Nothing here is merged, nothing is in the live game and nothing touches the live database.

## What a race is

- A place of its own, **Kano Raceway** (`Resources/Routes/ng-kano-raceway.route.json`, written by `tools/races/raceway.py`; CI checks the file against the script): four lanes one way, start line at 300 m, finish at 2,300 m, about 1,000 m to stop. It is not a real place and copies no real track. The ground, light poles, trees, workshops, car park and food stalls come from the route file; the kerbs, walls, fences, stands with people, gates, start lights, flags and boards are built by `RaceScenery`.
- Four cars, one to a lane, all on the same line. Five red lights, then green. `RaceEvents` holds three races: Street race (strongest rival 231 hp), City cup (435 hp), Kings of Kano (620 hp).
- The RACE button shows while driving freely. From a city it takes the player to the raceway with the same world reload as choosing a region, and the menu offers the way back.
- Steering help holds the lane while the player does not steer; left and right change lanes. The race, not the wheel, is about the engine.
- On a phone the race shows its own pedals and arrows. (The rest of the game has no touch pedals: `TouchVehicleInput` is not used anywhere.)

## Why the engine decides

`RaceTune` applies in a race only, to a copy of the vehicle's figures. Every car races at the class weight (1,500 kg for cars and vans, 8,000 kg for trucks and buses), with the same gearbox, the same tyres and the same shape of engine curve. Its top speed is 40 km/h x the cube root of its kilowatts. So two cars differ by engine power alone, and cars with equal power need equal time. **Ordinary driving is unchanged.**

Real wheels lose power differently in every model: in the first race pictures (2026-12-23) the front-driven saloon with 245 hp lost to 231 hp. `RacePace` therefore holds the player's car, in a race and only with the pedal down, to the speed its engine is worth, up or down. Lifting, braking and knocks count as before.

`RaceModelTests` runs all ten cars with all four engines against all three fields (120 races): the finishing order is the order of the engines in every one. Example, Zuma Saloon in the Street race: 204 hp, 42.5 s, loses to 231 hp (41.0 s); with the first upgrade 245 hp, 40.3 s, wins.

| Engine | Power | |
| --- | --- | --- |
| Stock | x 1.00 | as the car came |
| Street | x 1.20 | air, exhaust, tuning |
| Sport | x 1.40 | turbo |
| Race | x 1.65 | full race engine |

## Computer drivers and real players

`RaceSim` keeps the clock, the order and the computer drivers; their cars use the player's own engine model, so nobody has speed that their engine does not give. Every place in a race has a driver kind: `Computer`, `Here` (this player's own physics) or `Online` (another player). `RaceSim.Place` puts a person's car where their own game says it is; a computer driver cannot be moved that way and a real player is never driven by the computer. To let friends race: give the places of a field to the players of a session, start the countdown at a shared time, send each car's distance, speed and side position, and draw it with `RaceSession.Move`. For prizes between players the server must decide the engine and check the time (below).

## For the map screen in the car and for convoys (read this, do not build a second one)

Owner, 2026-12-24: the car's screen shows a live map "for every part of the game", races included, and players "will create their own room and play".

**The map.** `RaceSession.Now` is the session of the running race, null when there is none. `RaceSession.Now.Map` (`RaceMap` in `NetCore/RaceModel.cs`) has everything a map draws and changes nothing:

| Read | What it is |
| --- | --- |
| `Course` | world x and z (`V2.X`, `V2.Y`) of the middle of the strip, start to finish, every 20 m; `WidthM` is the width |
| `Start`, `Finish`, `LengthM`, `Name` | the two lines, the length, the place's name |
| `ToGoM` | metres the player still has to go |
| `Racers` | first place first: `X`, `Z`, `HeadingDeg`, `Place`, `Name`, colour, `Done` (0..1), `IsPlayer`, `Finished`, `Driver` |

It is brought up to date with every physics step; read it as often as the screen redraws. On the race ground without a race, `RaceTracks.ForRoute(routeId)` gives the start and finish distances.

**Convoys** (the owner's word for playing together). The convoy itself (making it, joining, who is ready) belongs to the online work. A race takes a convoy's players like this:

1. Make a racer for each other player: `RaceSim.Make(name, vehicleId, engineStage, 0.34f, false)` and set its `Id`.
2. Call `RaceSession.Begin(event, myCar, myStage, friends)` on every device. Each friend takes a computer driver's place, the weakest first.
3. About ten times a second send `Sim.Player.S`, `.V` and `.Lat`; on arrival call `RaceSession.MoveOnline(id, s, v, lat)`. The car, the order, the list on the screen and the map follow.

Still open for convoys: one shared start time (each device counts down for itself today), smoothing between two messages, more than four racers (a second row works in the rules, not yet checked on screen), and a check by the server of which engine a player really owns.

## What the live game would need (a proposal, NOT applied; needs the owner's yes)

Money and progress only ever change by server rules (`docs/DECISIONS.md`), so a race with prizes needs, as `SECURITY DEFINER` functions with database tests:

1. The ten cars in `vehicle_definitions` (price, level). Until then nobody can own them.
2. `vehicle_engines (player_vehicle_id, stage)` and `buy_engine(vehicle, stage, key)`: one step at a time, coins from the wallet through the ledger, idempotent like `buy_vehicle`.
3. `race_events` (rivals, prizes) and `race_runs`; `start_race(event, vehicle)` stores the engine stage on the server, `finish_race(run, seconds, place)` pays once. The server works out the least time that engine can need (`RaceTune` in SQL, held equal by a contract test) and refuses anything faster.
4. Pay the full prize of an event once a day and a tenth after that, so that nobody earns by repeating a 45 second race.

Prices to start from, in the scale of the live economy (a job pays about 270 to 1,260 coins, a bus costs 45,000): Street engine 10% of the car's price, Sport 20%, Race 35%. Prizes for a first place: Street race 500, City cup 1,500, Kings of Kano 4,000; second place half, third a quarter.

## Ways to earn (the owner chooses)

1. **Coin packs.** Players may buy coins with money and spend them on engines and cars; everything can also be earned by driving. Needs a payment provider and, in the stores, the stores' own payment.
2. **Boards at the raceway.** The walls, gates and stands are places to sell to businesses. The advertising system in this repository is built for it (`docs/ADVERTISING_SYSTEM.md`).
3. **Race season.** A monthly pass: extra cups, paints, a name on the board. It should give no engine power.

Coins must never be paid out as money, and entry fees must not feed a prize pot that can be cashed: that is gambling law, not game design.

## Pictures and checks

`races.yml` runs on this branch: .NET tests, one WebGL build, then `tools/webgl-races.js` runs whole races in a browser (`?smoke=drive&route=ng-kano-raceway&race=street&vehicle=car_saloon_01&stage=0`) and publishes pictures and logs to the branch `ci-races`. It checks the place, the order, that the car stays on the strip and that the real physics needs the time the rules promise.

## Before a merge

- The full `ci.yml`, by hand; it skips this branch on push.
- `work/nigerian-cities` adds a loading map after some distance: it must not come up during a race.
- `work/online-play` changes `GameBootstrap`, `GameFlow`, `Hud` and `SmokeMode` too; expect small conflicts.
- The cars come from `work/vehicles`, which this branch is built on.
