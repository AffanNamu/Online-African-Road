# Driving styles

The computer drivers of a city share a temper. A route picks it by name in its file:

```json
"traffic": { "network": true, "style": "hurried" }
```

| style | what it is like |
|---|---|
| `calm` (also when nothing is written) | the traffic as it was: one queue per direction, long gaps, a horn only behind somebody who could have gone seven seconds ago |
| `brisk` | shorter gaps, quicker starts, some lane changes, a danfo that stops now and then |
| `hurried` | a Lagos afternoon: everybody follows closely; danfos brake for a passenger, stand a few seconds and rush off; cars pull into a three-metre gap; okadas and kekes squeeze past whatever stands; horns after a second and a half, a hand out of the window, a few words above the roof |

The figures are in `NetCore/DrivingStyle.cs`, one block per style. A new city style is a new block and its name in `For` and `Names`.

How it works: `NetTrafficSim` (`TrafficNetwork.cs`) still drives every vehicle along its lane with the same car following. A style that weaves adds a place across the road (`TrafficWeave.cs`): two vehicles are in each
other's way only when the bands they use overlap, and a band is taken only when it is free ahead, beside and behind. In junction boxes and on roundabouts everybody keeps in line. Drivers' reactions are
put in `NetTrafficSim.Reactions`; `TrafficManager` passes them on and `Game/TrafficVoices.cs` plays the horn (`HornTones`), shows the hand (the node `driver_hand` of the traffic model) and the words.

Rules for the words: short, funny, friendly. No insults, nothing about where people come from or what they believe. `DrivingStyleTests` reads every line.

Limits: a route without `traffic.network` (one road, one queue) takes only the distances, speeds and the mix of vehicles from its style.

To look at a style on any map: `?smoke=drive&style=hurried`.

## Denser traffic, and which motorcycles run where (2026-12-28, branch work/vehicles)

- `TrafficConfig.Town()` keeps the vehicles near the player: about 11 within 250 m where there were 4, with the same cap for a phone. Motorcycles are one in five in the calm and brisk styles and nearly one in four in the hurried one, in cities only.
- A driver turns round 13 m before a road ends, and stops when there is no ground ahead (a bridge without its end).
- `NetCore/MotorcycleRule.cs`: inside Yola only the small electric motorcycle (`ebike_01`), past the bridge at Jimeta the normal ones. Another route names its own area in `traffic.smallMotorcycleArea` (x, z, x, z ...). `?ebikes=1` puts the rule on any map of a test page.
- Cost on a phone: a far vehicle is one drawing (a rider or keke driver one more); the light around the lamps of all the traffic is one drawing (`TrafficGlow`); on the low setting only the lighter levels of the models are kept in memory. `[Traffic] ... glow= ms=` in the log of a test page.

## A jam that never cleared (fixed 2026-12-31)

Before a roundabout the road opens like a fan, several lines of vehicles stand beside each other and one vehicle at a time may enter. Three faults could lock it for good: a vehicle that had been given the box was overtaken by
an okada and held it for ever (it now gives it back); a line could wait without end while others were luckier (who has stood much longer goes first); and vehicles on fanned-out lanes seemed to stand in each other's way
(places across the road are now measured as if the road had not opened). `DrivingStyleTests.ABusyRoundaboutNeverLocksUp` drives six seeds of seven minutes each.
