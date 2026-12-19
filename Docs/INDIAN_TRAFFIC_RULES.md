# Indian Traffic Rules as Simulated (Living Traffic)

APPROXIMATION of Indian road practice on the Kangra hill route. Values are tuning knobs, checked by
`Tools/Tests/LivingTrafficTests.cs`; they are not measured from real traffic.

## Rules

| Rule | Implementation |
|---|---|
| Left-hand traffic | each vehicle drives 1.75 m left of the route centre in its own direction of travel (`HomeLane`) |
| Overtake on the right | only when blocked, on a straight stretch, outside 30 km/h zones, with the oncoming lane clear for the whole pass + 50 m; indicator right out, left back; one at a time |
| Following distance | the vehicle keeps a speed it can stop from (its comfortable braking) before the gap, and never closer than 1.5 m bumper to bumper |
| Bends | slows when the heading 30 m ahead turns more than 12° (stronger for heavy vehicles: `curveCaution`) |
| Speed zones | never above the OSM speed limit of the road it is on |
| The player's bus | treated like any vehicle ahead; it may be overtaken under the same rules; vehicles honk if it blocks them |
| Oncoming overtakers | a vehicle coming at you in your lane is an obstacle closing at its own speed |
| Lights | headlights from 18:30 to 06:30, in rain and in mist; brake lights when slowing or stopped; indicators while overtaking |

## Vehicle classes

| Class (examples) | Cruise km/h | Accel m/s² | Hardest brake m/s² | Plans with m/s² | Bend caution | Overtakes |
|---|---|---|---|---|---|---|
| Hatchback, estate, taxi | 44–46 | 2.0–2.2 | 7.5 | 5.0 | 1.0 | yes |
| SUV, off-road 4×4 | 40–45 | 1.7–1.9 | 6.5–7.0 | 4.5–4.8 | 1.1–1.2 | yes |
| Pickup, mini van, delivery van | 38–40 | 1.3–1.6 | 6.0–6.5 | 4.2–4.5 | 1.2–1.3 | no |
| Motorcycles | 42–46 | 2.3–2.8 | 6.5–7.0 | 5.0–5.5 | 0.8–0.9 | yes |
| Scooter | 36 | 2.0 | 6.0 | 4.5 | 0.9 | no |
| Heavy trucks (dump, mixer, tanker) | 28–30 | 0.75–0.8 | 5.0 | 3.2 | 1.5 | no |
| Bus | 36 | 1.0 | 5.5 | 3.8 | 1.3 | no |
| Ambulance | 45 | 1.5 | 6.5 | 4.5 | 1.1 | no (sirens and priority: later) |
