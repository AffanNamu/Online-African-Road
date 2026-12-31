# Races: the strongest engine wins

Owner, 2026-12-23: some players come "to maybe perform, challenge themselves. So user will win only based on his car, if his car have the most powerful engine. So this is also another business for this game"; later the same day: "the racing place, it should be different" and "every player that you see in this game, it is a real player".

State: **prototype on the branch `work/races`**. Nothing here is merged, nothing is in the live game and nothing touches the live database.

## What a race is

- A place of its own, **Kano Raceway** (`Resources/Routes/ng-kano-raceway.route.json`, written by `tools/races/raceway.py`; CI checks the file against the script): four lanes one way, start line at 300 m, finish at 2,300 m, about 1,000 m to stop. It is not a real place and copies no real track. The ground, light poles, trees, workshops, car park and food stalls come from the route file; the kerbs, walls, fences, stands with people, gates, start lights, flags and boards are built by `RaceScenery`.
- Four cars, one to a lane, all on the same line. Five red lights, then green. `RaceEvents` holds four races: Danfo run (strongest rival 120 hp), Street race (230 hp), Kano cup (440 hp), Kings of Kano (670 hp).
- The RACE button shows while driving freely. From a city it takes the player to the raceway with the same world reload as choosing a region, and the menu offers the way back.
- Steering help holds the lane while the player does not steer; left and right change lanes. The race, not the wheel, is about the engine.
- On a phone the race shows its own pedals and arrows. (The rest of the game has no touch pedals: `TouchVehicleInput` is not used anywhere.)

## Why the engine decides

`RaceTune` applies in a race only, to a copy of the vehicle's figures. Every car races at the class weight (1,500 kg for cars and vans, 8,000 kg for trucks and buses), with the same gearbox, the same tyres and the same shape of engine curve. Its top speed is 40 km/h x the cube root of its kilowatts. So two cars differ by engine power alone, and cars with equal power need equal time. **Ordinary driving is unchanged.**

Real wheels lose power differently in every model: in the first race pictures (2026-12-23) the front-driven saloon with 245 hp lost to 231 hp. `RacePace` therefore holds the player's car, in a race and only with the pedal down, to the speed its engine is worth, up or down. Lifting, braking and knocks count as before.

`RaceModelTests` runs all ten cars with all four engines against all three fields (120 races): the finishing order is the order of the engines in every one. Example, Zuma Saloon in the Street race: 200 hp loses to 230 hp; with the first upgrade, 240 hp, it wins. The power a race uses is the engine's number (`EngineClasses.Number`, rounded to ten), so what the shop, the garage and the grid show is what decides.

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

## The player's account: garage, races, time trials and seasons (in the live database since 30 December 2026, on the owner's yes)

Two migrations: `20261228000001_ledger_race_kinds.sql` and `20261228000002_races_and_garage.sql`. They add columns and tables and never remove or rewrite anything a player has. The game works before and after them: `RaceBank` asks the server for the garage once; a server without the functions answers "could not find the function", and then the test purse of the device is used as before.

| Call | What it does |
|---|---|
| `get_race_garage()` | coins, vehicles with engine step, look, what a dealer pays; gives every player the free first car once |
| `buy_vehicle(definition)` | the function that exists already, now with the ten cars and the ARO Titans in the catalogue |
| `buy_vehicle_engine(vehicle, stage)`, `buy_vehicle_style(vehicle, look)` | priced on the server, engines one step at a time |
| `sell_vehicle(vehicle)` | 60% of the price and 50% of the engines, less for damage. Never the free ones, never on a job, a bus route or a driving convoy. The row stays with `sold_by`, so job history keeps its vehicle |
| `start_race(event, vehicle)`, `finish_race(run, seconds, place)` | the server notes the engine at the start; at the finish it refuses a time the engine cannot reach (99.6% of the best one) or that is longer than the clock on the wall, and works out the best place that time allows. Prize once a day per race, a better place later pays the difference, 150 for taking part 20 times a day, 10 to 25 XP |
| `get_race_board(class, season)` | the time trial ranking of one engine class in one month |
| `claim_season_prizes()` | pays the prizes of finished months once: 10,000, 6,000, 3,000, and 1,000 down to 10th, in classes with at least three drivers |

All figures (prices, engines, rivals, least times) stand in the migration between `--@@FIGURES@@` and `--@@END@@`; `RaceServerTests` fails when they differ from the game's code (`ARO_WRITE_RACE_FIGURES=1` writes them anew). The rules are tested in `supabase/tests/56_races_and_garage.sql`, with two clicks at once in `30_concurrency.sh`, and broken on purpose by `mutants_race.py`.

**What a cheat can still do.** The race runs on the player's device, so a changed game can claim a time close to the best its engine allows. It cannot claim the time of a stronger engine, win a race its engine cannot win, be paid twice or be paid faster than races take. Rankings between top players would need a server that drives along.

**Ordinary driving.** A vehicle of the account with a bought engine pulls harder everywhere (its torque times 1.2, 1.4 or 1.65; the top speed stays). A vehicle without a bought engine drives exactly as before.

**Time trial and rankings.** Alone on the strip, the same two kilometres. Each engine class (City, Road, Power, Sport, Super) has its own ranking, a new one every calendar month (UTC). Without the server's rankings the screen shows only this device's own times and says so; nobody is made up.

**The way in.** "Races" in the main menu takes the player to the race ground (it replaced "Store", which only said "coming soon"); the race menu opens there by itself, and "Back to" returns to the place they came from.

**Race real players.** The button in the race menu (`DashboardScreen.FindQuickRace`, rules in `QuickRace`) joins an open convoy that waits for a race, the fullest first, and is ready at once; when nobody waits it opens one for four that others can find. Two players who press at the same moment both open one; so whoever waits alone looks again (every 8 s, after two minutes every 30 s) and one of the two moves over (`QuickRace.Move`). With two or more drivers who are ready the race starts by itself after 20 s (5 s with a full grid) and brings everybody onto the road; the leader can start sooner, and anybody can leave, as in any convoy. It uses the convoy functions that are live already, needs no database change, and pays no coins. Tried by two browsers on a throw-away database: `tools/webgl-rooms.js … quick` (one waits, one finds) and `together` (both at once).

Still open: results of convoy races on the server.

## The garage and the coin shop (test coins only)

The owner chose coin packs as the first way to earn (2026-12-25). `RaceShop` is the shop as it could look: cars and engines with the car in the round, and four coin packs. It spends **test coins** kept on the device (`TestPurse`), takes no money, and touches neither the wallet nor the server.

| Car | Coins | Street / Sport / Race engine |
|---|---|---|
| Lagos Danfo 100 hp | 14,000 | 1,400 / 2,800 / 4,900 |
| Tarmac Hatch 110 hp (every racer's first car) | 15,000 | 1,500 / 3,000 / 5,300 |
| Sahel Hauler 170 hp | 20,000 | 2,000 / 4,000 / 7,000 |
| Zuma Saloon 200 hp | 24,000 | 2,400 / 4,800 / 8,400 |
| Zuma Family 220 hp | 28,000 | 2,800 / 5,600 / 9,800 |
| Sahel 4x4 230 hp | 36,000 | 3,600 / 7,200 / 12,600 |
| Obudu Highland 280 hp | 48,000 | 4,800 / 9,600 / 16,800 |
| Zuma RS 410 hp | 85,000 | 8,500 / 17,000 / 29,800 |
| Obudu Regent 440 hp | 100,000 | 10,000 / 20,000 / 35,000 |
| Zuma GT 730 hp | 150,000 | 15,000 / 30,000 / 52,500 |

**Classes** (`EngineClasses` of the vehicle work, docs/BREAKDOWNS.md: one set for shop, garage and races; owner 2026-12-26: "categorize"), by the power of the engine a vehicle has now. Cars: City under 150 hp, Road from 150, Power from 250, Sport from 400, Super from 600. The races climb with them: Danfo run (City), Street race (Road), Kano cup (Sport), Kings of Kano (Super). Trucks and buses: Light duty under 260 hp, Medium duty from 260, Heavy duty from 400. A stronger engine can lift a vehicle into the next class.

**Trucks.** The first car and a basic truck (Savanna 4x2, worth 40,000) are free. City bus 45,000, Harmattan 6x2 60,000 (the live catalogue's prices). The long Aro Titans have their prices in `RacePrices` already (80,000 for the Titan 40 to 120,000 for the Titan 620) and show up by themselves once `work/long-trucks` is merged. "Take it for a drive" puts the truck on the race ground with its engine and colours; its figures are a copy, so ordinary driving stays as it is.

**Looks** (`VehicleStyles`, `VehicleDresser`): 12 body colours (2% of the vehicle's price, gold twice that), dark windows (1%), five wheel designs built from figures (`WheelBuilder`, 4 to 6%), seven wheel colours (1%), and back to the factory look for nothing. A look is tried on in the room before it is paid, stays on the car in a race, and never changes how it drives. Trucks and buses keep their own wheels. Another player does not see it yet: that needs the style in the network state (`work/online-play`) and in the database.

Prizes for the first place, once a day: Danfo run 300, Street race 500, Kano cup 1,500, Kings of Kano 4,000; second place half, third a quarter. Every finished race also pays 150, at most 20 times a day.

Packs: 5,000 coins for 500 naira (0.99 dollars), 16,500 for 1,500 (2.99), 48,000 for 4,000 (6.99), 130,000 for 10,000 (17.99). At most 20,000 naira a player a day.

**Nobody has to pay** (owner's requirements, section 2.2). `RaceShopTests` plays a racer who never buys coins, 45 minutes a day: the Danfo run on day 1, the Street race by day 9, the Kano cup by day 32, Kings of Kano by day 62; with half the time in jobs 1, 7, 27 and 54. These are the model's figures, not measured players. Money saves time; it buys nothing that cannot be earned.

## Taking payment (compared 2026-12-25 on the companies' own pages; the choice and any sign-up are the owner's)

| Way | Takes | Kept from a 4,000 naira pack | What to know |
|---|---|---|---|
| Paystack, web | 1.5% + 100 naira (the 100 falls away under 2,500; at most 2,000); foreign cards 3.9% + 100 | 3,840 | Starts with an ID, BVN and a bank account in the same name; up to 8 million naira in all, no limit once the business is registered. Its list bars paid-entry games with a prize without approval, and foreign cards for "online gaming". Ask in writing first |
| Flutterwave, web | 2% (foreign 4.8%), VAT of 7.5% on the fee | about 3,914 | Its list bars "virtual currency or credits that can be ... converted to physical or digital goods": game coins look barred |
| Apple, iPhone app | 15% under 1 million dollars a year (small business programme, apply), otherwise more | 3,400 | Must be used for coins in the app; coins may not expire; outside the US the app may not point to a web shop. Coins bought on the web may be used in the app if the app sells them too. 99 dollars a year for the account |
| Google Play, Android app | 15% of the first million dollars a year in Nigeria today; new fees there by 30 September 2027 | 3,400 | Must be used for coins in the app; no pointing to other payment. 25 dollars once for the account. Nigeria can be paid |
| Stripe | not open to Nigerian businesses (it points to Paystack) | | |
| Paddle | bars virtual currency | | |
| Lemon Squeezy | closes on 31 March 2027 | | |
| Xsolla | made for games and takes local Nigerian payment; no fees on its public pages | | Ask for an offer if Paystack says no |

Pick: Paystack on the web first (after its written yes for game coins), then the stores' own payment when the phone apps exist.

Because of these rules, and gambling law, the game keeps to this: no entry fee for a race, no staking, no paying coins out as money, no giving coins to other players, no chance boxes.

How a real purchase must run: the server makes the order (pack and price from its own table) and the player pays on the payment company's page; the company tells the server (signed webhook, an Edge Function), which checks the signature, amount and currency with the company and then adds the coins through the ledger once (`idempotency_key` = the payment's reference; a new kind `COIN_PURCHASE`). The game never says "paid" by itself. A refund takes the coins back. Keys stay in the server's secrets.

Sources: paystack.com/pricing; support.paystack.com articles 2123970, 2128898, 2127042, 2127682; flutterwave.com/ng/pricing and its list of prohibited businesses; developer.apple.com App Review Guidelines 3.1.1 and 3.1.3(b), small business programme, enrolment; support.google.com/googleplay 112622, 9858738, 9306917, 6112435 and the Android developers blog of March 2026; stripe.com/global; paddle.com/support/aup; docs.lemonsqueezy.com/migration/faq; xsolla.com/pricing.

## Pictures and checks

`races.yml` runs on this branch: .NET tests, one WebGL build, then `tools/webgl-races.js` runs whole races in a browser (`?smoke=drive&route=ng-kano-raceway&race=street&vehicle=car_saloon_01&stage=0`) and publishes pictures and logs to the branch `ci-races`. The page `race=shop` is clicked through like a player would: engine, coin pack, car, colour, windows, wheels, inside, the free truck and a drive in it. It checks the place, the order, that the car stays on the strip and that the real physics needs the time the rules promise.

## Before a merge

- The full `ci.yml`, by hand; it skips this branch on push.
- `work/nigerian-cities` adds a loading map after some distance: it must not come up during a race.
- `work/online-play` changes `GameBootstrap`, `GameFlow`, `Hud` and `SmokeMode` too; expect small conflicts.
- The cars come from `work/vehicles`, which this branch is built on.
