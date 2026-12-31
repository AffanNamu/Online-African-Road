# Where a drive begins

Owner directive of 2026-12-27: a truck should first be seen in a warehouse, a normal car parked close to a home.

- `Resources/Routes/start_places.json` has two lines per world: a **depot** and a **home**. A line says beside which road (`corridor`, "" = the main road), at which metre the gate opens (`s`), on which side (`side` 1 = right), and how wide the road is there (`half`).
- `NetCore/StartPlaces.cs` turns a line into a paved plate with its pieces. `RouteDefinition.Prepare` adds the plates to the route data in memory; the route files stay as they are. If a road has changed and a plate no longer fits, the world is built without it (an error in the log) and drives start on the road.
- `DrivingSession.Enter` puts the vehicle there: trucks and big buses in the hall of the depot, cars, vans, small buses and motorcycles at the home. The next free spot is taken when another player stands on the first.
- Not from a start place: a car that comes from another map by road, a drive that goes on after a reload, a bus route (its first stop), the race ground, and a convoy of two or more (a row on the road, so that they set off together).
- The bodies of the long trucks wait in four bays beside the hall (`StartPlaces.Bay`, used by `TrailerYard`).
- The models: `tools/blender/transport_kit/places.py` (hall, yard, mast, home).

## The yard at work (2026-12-30)

Owner, 2026-12-29: a truck should stand in a proper yard with warehouses, other trucks and forklifts, light to download and good to look at.

- The ground is poured in 5 m slabs with dark joints (`SitePlateSpec.slabM`), each with its own piece of the concrete picture: no new picture, no visible repeat.
- `StartPlaces.Parked`: an Aro Titan 440 with its container, a Titan 560 alone, a box truck in the third bay, a small truck in the corner. `World/YardTrucks.cs` draws them from the street versions of the vehicles (`"yard": true` in a vehicle's spec writes a small one: the two Titans and the container are 1.0 MB together, packed).
- Forklifts, wrapped goods, trees, a guard, a driver and loaders are models the game already had.
- The loading map covers every start and goes away when the hall and the trucks stand (`Game/AreaLoader.cs`): nobody sees an empty yard first.
- `Nothing_in_the_depot_stands_in_the_way` checks every spot, the way out and the room to back up to a body.

## A new city

    cd tests/NetCore.Tests && ARO_WRITE_START_PLACES=1 dotnet test --filter Find_the_places

fills in the worlds that have no line yet: it looks at straight, level plots with no water, junction or building in the way, and prefers a depot among halls and a home among homes. A line may also be written by hand. The tests in `StartPlaceTests` check every world of `DriveRegions`, so a new city without its two lines fails there. Set `ARO_ROUTE=<id>` to look at one world, `ARO_WRITE_START_PLACES=all` to choose again.

## Looking at it

Test pages start on the road as before, without a loading map; `?smoke=drive&place=depot` or `&place=home` starts at the place.
