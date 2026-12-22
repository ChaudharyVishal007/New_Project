# Traffic System Audit

2026-12-22. Sources: the code on `vehicle-pipeline`, the saved scene `HP_Kangra.unity`, earlier reports, and the traffic
suites run in the Unity Editor. **Nothing here was measured on a phone.** "By reading" = seen in the code, not yet
reproduced by a test. Plan and order: `Docs/TRAFFIC_IMPLEMENTATION_PLAN.md` (to be written in T0).

## Status by feature

| Feature | Status | Where |
|---|---|---|
| Left-hand, two-way lane driving on the main route | Implemented, verified (Living traffic 02, 03) | `Scripts/Traffic/TrafficVehicle.cs` |
| Following and stopping behind traffic and the bus | Implemented, verified; braking is on/off (D5) | same, `FixedUpdate` |
| Overtaking on the right | Partial: abort is defective (D2) | same, `UpdatePass`, `PassIsSafe` |
| Slowing for bends | Implemented; compares headings 30 m apart, fixed look-ahead | same |
| Speed limits | Defective: no data reaches it (D1) | `Scripts/Road/RoutePath.cs` `SpeedLimitAt` |
| Pooling and respawn | Implemented; no visibility check (D8) | `Scripts/Traffic/TrafficSpawner.cs` |
| Head, tail, brake lights and indicators | Implemented, verified (Living traffic 05, 07, 10) | `Scripts/Traffic/TrafficLights.cs` |
| Hazard lights | Partial: supported, nothing switches them on | same |
| Reverse lights | Missing (AI never reverses) | — |
| Engine and horn sound | Partial: wrong class for some vehicles, no Doppler (D9) | `Scripts/Audio/AmbienceManager.cs` |
| LODs, shared paint materials | Implemented, verified (3 LODs) | `Editor/LivingTrafficPrefabBuilder.cs` |
| Gradient, weather and night driving behaviour | Missing (D6, D7) | — |
| Driver types, vehicle width, mass, turning radius | Missing | — |
| Junctions, side roads, single-lane yielding, merging | Missing | — |
| Bus stops, parking, density by place and time | Missing | — |
| Animals | Code supports them; none are in the scene. Not tested | `Scripts/World/AnimalAI.cs` |
| Pedestrians in the road | Missing (people exist only at stops, `StandCrowd`) | — |
| Stuck and deadlock recovery, debug view | Missing | — |

## Defects

| # | Severity | Finding | Effect | Fix (stage) | Regression risk |
|---|---|---|---|---|---|
| D1 | High | `RoutePath.speedZones` is empty in the scene, so `SpeedLimitAt` always returns the fallback. The OSM limits (20, 25, 30, 60 km/h) sit unused in `RoutePath.roads` | Limits are ignored everywhere; the "no overtaking under 30 km/h" rule never fires | read `RoadAt(s).maxSpeedKmh` (T2) | medium: average speeds change |
| D2 | High | `OncomingWithin` looks only at `TrafficVehicle.All`, and an overtake can abort only in state `Out` | An overtaker does not abort for the player's bus, or once alongside (by reading) | include the bus; abort in any state (T1, T4) | medium |
| D3 | High | the bus's speed is read as `Mathf.Abs(ForwardSpeed)` | a reversing bus looks like one driving away (by reading) | signed speed along the lane (T1) | low |
| D4 | Medium | the bus is one point with a fixed 11 m length; it is ignored more than 2.8 m from the lane | a bus across the road, or partly in a lane, can be missed (by reading) | use its footprint (T1) | medium |
| D5 | Medium | braking switches straight to `brakeDecel` when the target speed drops | hard, unnatural stops | IDM following with reaction time (T2) | medium |
| D6 | Medium | no gradient term. 21 % of the route is steeper than 8 % (50 m windows) | loaded trucks climb as if on the flat | power and grade limit (T7) | low |
| D7 | Medium | weather and hour change only the headlights | same speed and gaps in rain, mist and night | weather factors (T10) | low |
| D8 | Medium | respawn requires only 400 m distance | a vehicle can vanish or appear in view on long sight lines (by reading) | visibility check (T8) | low |
| D9 | Low | horn and engine class test only `Truck`, `Bus`, `Bike` | `HeavyTruck` and `Scooter` sound like a car | map every kind (T10) | low |
| D10 | Low | unseeded `Random`; each vehicle checks all others every physics step | runs are not repeatable; cost grows with the square of the count | seed and sorted list (T0, T1) | low |

## Road repairs that traffic depends on

| Repair | Status |
|---|---|
| R1 buildings on roads | Done |
| R2 broken junctions | Importer fixed; **the built scene still has 71 stepped junctions** |
| R5 bus-impassable roads | Done (data and route check). Traffic does not use it: it never leaves the main route |
| R3, R4, R6, R7 | Not started |

The world has **no four-lane road** (NH503 four-laning is tagged as under construction), and all but about 250 m of the main
route is tagged or treated as two-lane.
