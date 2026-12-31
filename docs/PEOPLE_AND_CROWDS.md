# People you can see (P2 of the functional places, approved by the owner on 2026-11-14)

The owner's words: *"bus terminal ... put some people, visuals of people moving around ... passengers until passengers fill the bus ... we are building reality."* Decisions: P2 approved, **people built by code** (`docs/DECISIONS.md`).

**State:** level 1 (implemented) and level 2 (17 .NET tests, and the figures checked by eye in Blender renders). Level 3 (Unity compile and the browser check) waits for CI. Levels 4 and 5 are not reached. **Nothing is approved.**

## 0. Realistic people (2026-11-16, after the owner rejected the code-built figures)

The owner's words (2026-11-15): *"the people also, their face have to show like real people ... Why are you designing something unrealistic? Just plain 2D."* The ten designs of section 1 now have **realistic versions**: a real human body and face, with Kano dress made by our code. The crowd system (where people stand and walk, the hours, the bus) is unchanged; only the figures it draws are replaced.

**State:** level 1 (implemented) and level 2 (tests: 8 Blender, 13 .NET; every design checked in renders of the exported game meshes). Level 3 (the review build compiles, generates and draws them) waits for CI. Levels 4 and 5 not reached. **Nothing is approved.**

* **Body and face:** the CC0 MakeHuman base (`docs/ASSET_LICENSES.md`), shaped per design (sex, age, weight, height, an African ethnic blend, a seeded individual face from 31 face sliders) and posed by its game rig (53 bones, skin weights for every vertex). Lips, eyelids, nails, brows, cropped hair and the elder's grey beard are painted on the skin. Three skin tones (deep, medium, lighter brown).
* **Dress (our code), made new on 2026-12-27** after the owner asked for people who look as real as the drivers, light and fast. Clothes that sit close (trousers, shorts, shoes, caps) are fitted on the body. Everything that hangs (kaftans, the wide babban riga, shirts, blouse and wax-print wrapper, dresses, the abaya, sleeves, the scarf over shoulders and chest) is **laid over the posed body again in every frame** (`tools/blender/people_kit/cloth.py`): over the shoulders, straight down from the hips, pushed out by the leg that steps forward, with as much cloth in every ring as was cut for it; what is left over falls in folds. Hems are clean lines at every level of detail, no leg comes through, a scarf frames the face with a clean oval, a shirt has a folded collar. Folds, stitched hems and shade are drawn into the texture, so a phone needs no second texture. Three colourways per design; the ten people are in `street.py`.
* **Walk (`gait.py`):** joint angles of a real gait: heel first, the foot rolls to the toe, hips and shoulders turn against each other, hands hang with half-open fingers. The standing foot moves back exactly as fast as the game moves the person, so feet do not slide (tested).
* **The ten designs** have the ids of `PeopleKit.Designs` (tested), so the crowd swaps them one for one: man in kaftan and cap, man in babban riga, man in shirt and trousers, older man with grey beard, woman in hijab with blouse and wrapper, woman in long dress and long hijab, woman in abaya, market woman with head-tie and basin, schoolboy, schoolgirl in white hijab. Adults 1.57 to 1.79 m, children 1.32 and 1.40 m.
* **Game form (`tools/blender/people_kit/export.py`):** three levels of detail (about **3,500**, **1,150** and **380** triangles) that share one texture; one **2048 px atlas** of 256 px tiles (a tile per skin tone and per colourway of each design); **8 walk and 4 idle frames** with their normals. One file (`people.bytes`, 5.9 MB, format version 1 as before) and the atlas (2.6 MB). All ten are built in about two minutes, four at a time. Deterministic.
* **In the game (`NetCore/PeopleAsset.cs`, `NetCore/CrowdLook.cs`, `World/CrowdRenderer.cs`):** when `Resources/People/people.bytes` and `people_atlas.png` are present and hold every design, the crowd draws the real people as one mesh with one material. The nearest (14 within 22 m, 5 on a weak phone) get the detailed level and move smoothly between the stored poses, then the light level to 45 m, then the lightest. Everyone has a **shade of cloth and a height of their own** (the same for every player). They are posed 30 times a second (20 on the low tier). Where they stand and walk is unchanged.
* **Light (`Shaders/ARO_People.shader`):** their own small shader: one texture, soft light round cloth and skin, and head lamps close by no longer burn people to a yellow patch at night.
* **Where they are built:** nothing of this is committed (no binaries in this public repository; the MakeHuman data is fetched at a pinned commit by `tools/blender/people_kit/fetch_makehuman.sh`). The **review build** (`blender-unity.yml`) generates the people from the code and stages them under the git-ignored `Assets/ThirdParty/ARO/Resources/People`. The **playable build** gets them too (owner decision of 2026-11-16): its CI job runs `tools/blender/build_content.sh`, which builds the people with the building models.
* **Known limits:** the faces are good at crowd distance but coarse at arm's length (a 256 px tile per skin tone); cloth hangs still in the wind; no hair other than cropped and grey under caps and scarves.

## 1. What is in the game

* **Ten figures in Kano dress**, built by code (`NetCore/People.cs`):
  * men: a man in a kaftan and kufi cap, a man in a wide babban riga over trousers, a man in shirt and trousers, an older man in a plain kaftan;
  * women: a woman in hijab, blouse and wrapper, a woman in a long dress and long hijab, a woman in a black abaya, a market woman with a head-tie and an enamel basin on her head;
  * children: a schoolboy with a school bag, a schoolgirl in a white hijab.
* **Shape:** bodies, robes, heads and hijabs are turned shapes with smooth rings: rounded shoulders, a waist, a neck, a jaw. Men have short hair, a kufi cap or (the older man) a grey beard. A hijab is one drape from the head over the shoulders with the face left open. Arms hang with the elbow a little bent.
* **Variety:** each figure has three colourways and three skin tones. There are two levels of detail (700 to 1,010 and 350 to 525 triangles). No faces are modelled: believable proportions and dress, a stylised look, not photoreal people.
* **Checked by eye:** the figures were exported from the game's own mesh code and rendered in Blender, with any wrongly facing surface painted red. The first version failed that check (slab bodies, bald heads, open sleeve and collar ends, legs swinging out through the robes) and was rebuilt. The renders are not in this repository (it holds no binaries).
* **Movement:** a rig of five rigid parts (body, legs, arms) gives a walk cycle (legs and arms in opposition, a small bob) and an idle sway. Under a long robe the stride is short (30 to 36% of the full swing), so the feet step out under the hem and no leg leaves it.
* **Where people are** (`NetCore/Crowd.cs`, `CrowdPlanner`), deterministic: the same people at the same places on every client, whichever chunks are loaded.
  * At every **fuel station**: an attendant beside the first pump (not where a vehicle stands), and a customer walking between the mart and the forecourt.
  * In front of **shops, markets, offices, banks, hotels, restaurants, clinics, hospitals and public buildings**: one to three people chatting in pairs, and someone walking along the frontage of the larger ones.
  * In front of **mosques**: two to five people.
  * At one **home** in four: someone at the gate.
  * At **bus stops** and at the **bus terminal** of the Kano city streets (its four shelters on the terminal plate): two to six people waiting under each shelter, facing the road or the bays, and someone walking behind it. People of a plate's own shelters, kiosks and stalls may stand on the plate; nobody else does.
  * At **kiosks and market stalls**: customers at the counter and the seller behind it.
  * On the **walkways of city streets**: walkers going back and forth (about 1.6 per 100 m of walkway a side). A walkway stretch ends wherever it would cross another road, a site plate or an island.
* **The hour:** everyone is out from 07:00 to 19:00. About 60% are out in the evening, 35% early in the morning and 12% at night. It is the same people every night.
* **The bus fills up.** When a bus halts at a stop, the server answers how many board and how many alight (`serve_stop`). That many people walk in front of the bus: first those getting off step out of the door and walk away, then those boarding walk from the kerb to the door one after the other and disappear into the bus. At most 12 of each are drawn; the HUD keeps the exact numbers.
* **Drawing** (`World/CrowdRenderer.cs`): the nearest people first, at most **60** (20 on the low tier), within 140 m. Everyone is in **one mesh with one material** (a small palette texture), rebuilt each frame from pre-posed frames. People cast shadows except on the low tier.
* **On the ground:** everyone stands at the ground height of the spot they are on (walkway, plate or terrain), and the mesh is written relative to the chunk under the camera, so people do not shimmer 100 km from the origin.
* **Visual only:** people have no collider and do not react to vehicles. Nothing about them is sent over the network.

## 2. How this differs from the proposal (honest)

| Proposal | Done | Why |
|---|---|---|
| A Blender family with vertex-animation textures | The figures are built by code in the game's own C# (NetCore), with a five-part rig posed on the CPU | They then appear in the public build as well as the review build, need no binary assets or private staging, and are fully unit-tested. One mesh still means one draw call. A Blender-built production family can replace the geometry later with the same rig (one bone per vertex). |
| Crowds at terminals and shelters | The game's bus stops (`bus_stop`), including the four shelters of the E1 bus terminal plate; not the kit's terminal hall and long shelters | The kit's terminal and shelter models are not in the game's catalogue yet: they stand only in review scenes. |
| Density by district and hour | By hour; the district shows through where the shops, mosques and walkways are | The simpler rule gave believable streets; a per-district factor can be added in `CrowdPlanner`. |

## 3. Tests (`tests/NetCore.Tests/PeopleTests.cs`, 17)

* Ten designs, two of them children, three colourways each, valid palette indices.
* Every face of every part looks outwards (the game culls back faces), and each figure encloses a person-sized volume.
* The poses are shared by every colourway and skin tone (one pose set per design and level).
* Everyone stands on the ground where they are (within 2 cm), on E1, F1 and the shipped road.
* Every figure in every colourway and skin tone builds within 400 to 1,100 triangles and 620 vertices, and LOD 1 is cheaper. Adults are 1.65 to 1.9 m (2.05 m with the basin), children 1.0 to 1.35 m. The feet are on the ground and the skin tone is used.
* The walk: at a quarter cycle the left foot is forward and the right back, the arms swing in opposition, the body bobs. The idle keeps the feet still. Under a robe the step is 8 to 22 cm and the rear shin stays inside the hem.
* The crowd is the same when the route is rebuilt, and every person belongs to one chunk. E1 has 150 or more people, 20 or more walkers, an attendant at each of its stations, people at its mosques and eight or more people waiting at the terminal's shelters. The shipped road has its station attendant and a waiting group at its bus stop.
* **Nobody stands or walks on a carriageway, a shoulder, a site plate or an island, or inside a solid prop.** This covers every spot and every point and mid-point of every path, on E1, F1 and the shipped road.
* Walkers stay beyond the kerb at walkway height.
* The night has fewer people than the day, and they are among the day's people. The budget is held (60, or 20 on the low tier), nearest first.
* The bus: the server's numbers (at most 12 drawn of each), first off then on. Boarding passengers wait on the kerb side, end at the door and are gone after it.

In the browser, `tools/webgl-pump.js` (public build, and review build with the real models) logs the crowd at the station and takes a picture of it (informational).

## 4. Not done
* The realistic people (section 0) in the playable public build: the owner's decision after the review pictures.
* Crowds at mosques by prayer time, attendants at every pump, market bustle (P4).
* People stepping aside for vehicles.
* The kit's bus terminal and shelters in the game's routes, with their boarding points.

## 5. Getting out of the way of a car (2026-12-28, branch work/vehicles)

The owner (2026-12-27): people stood in one place, a car drove through them, "the man will run to give the car its way to pass". Mild on purpose: no injury and no blood.

- `NetCore/CrowdMotion.cs` decides, `World/CrowdRenderer.cs` draws. Somebody who sees a car coming at them looks up, runs to the free side, watches it pass and walks back. A car that still touches them pushes them aside like a solid body; a harder push puts them on hands and knees, and they get up. The car loses a little speed. Traffic and the player's vehicle count alike.
- Four in five of the people who stood before shops, mosques and gates now stroll a few steps, wait and come back. They keep out of every house's ground, 20 m inside the square they belong to, because a house of the next square may reach over the edge.
- People file version 2: running (6 frames) and going down (2 frames) in the two nearer levels; whole numbers of half a millimetre, so ten figures weigh about 4 MB in the download.
- Test page: `?smoke=drive&people=1&react=run` (or `push`), log `[ReactCam] shot N`. `[Crowd] ... ms=` is what the people cost the processor for each picture.

## How crowded a city is (2026-12-27)

`RouteSpec.walkwayPeople` is the number of people walking on each 100 m of a street's walkway by day: 1.6 where a route says nothing (Kano, the roads between cities), 6 on Lagos Island, 5 in Apapa, 2.8 to 4 in the other new cities (`PEOPLE` in `tools/cities/lagos.py`). Above 2, walkers keep to all of the walkway's width instead of its middle. The drawing budget (60 people, 20 on the low tier) is unchanged: when more are near, those behind the eye are left out first.

## 6. Danfo passengers and street sellers (2026-12-31, owner's directive: local public transport, pedestrians and roadside activity)

* **Danfos stop for people you can see** (`TrafficWeave.Passengers`, `CrowdPlanner.DanfoWaiting/DanfoStands`, `CrowdRenderer.Danfo`). The driver chooses the place some way ahead; there one to three people wait beside the
  road (nobody appears nearer than 38 m before the driver's eyes). The danfo brakes at the last moment, pulls to the kerb, people get out first and in after, it waits for the last one and rushes off. Never on a bridge or
  where the ground beside the road falls away.
* **Street sellers where the traffic waits** (`NetCore/Hawkers.cs`): market women with a basin walk beside the line before a junction or a roundabout of a real road, at most six near the player, by day. When a vehicle
  stands on the lane at the kerb, one comes to its window, says what she has and goes back when it drives or after a few seconds. The player's car and the computer's are the same to her. She runs from a car like
  everybody. She sells nothing for coins.
* **No download:** both use the people that are there.
* **Test pages:** `?smoke=drive&people=1&street=danfo|seller` (`Game/StreetCam.cs`), `VEH_ONLY=street node tools/webgl-vehicles.js`. Tests: `DanfoStopTests`, `HawkerTests`.
* **Not there yet:** a man who sells, a conductor in the door of the danfo, a vulcaniser's stand.

Every danfo has a conductor (`CrowdPlanner.Conductor`): he steps out before anybody else, stands beside the door, calls "Enter with your change o!" and gets in last; the danfo waits for him.
Kekes and taxis stop for passengers too, less often, with one or two people and no conductor.

## 7. The tyre mender beside the road

`NetCore/RoadsideStands.cs` puts the stand of a vulcaniser behind the walkway of a town's streets: on the wide roads every few hundred metres, here and there in a small street, always on free and level ground, looking to
the road. It follows from the map alone (every player sees the same ones) and moves no prop of the map: 319 in Kano, 354 in Yola, 67 on Lagos Island when it was written. The man behind the bench is one of the crowd
(`CrowdAgent.Stand`), so he goes home at night; walkers and shop customers keep clear of the stand. `World/StandRenderer.cs` draws the near ones with the traffic's own material from one model
(`tools/blender/vehicle_kit/stand.py`, about 0.1 MB to download, fetched when the first stand comes near). A car that stops beside one can buy new tyres there (`Game/TyreStop.cs`): the same request to the server as the
Garage's button (docs/VEHICLE_CARE.md), on the same button as at a fuel pump; a server without the vehicle care offers nothing. Test page: `?smoke=drive&people=1&street=tyres`.
