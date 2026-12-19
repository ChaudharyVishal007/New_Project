# Traffic QA Report (Living Traffic, step 1)

2026-12-19, branch `traffic-living-1`. Unity Editor on a Mac; **no phone test** (device behaviour and performance
UNMEASURED). Evidence: `production/qa/evidence/traffic-living-1_2026-12-19/`.

## Automated: `Tools/Tests/LivingTrafficTests.cs` — 11/11 (`living_traffic_tests.txt`)

Two minutes of Normal traffic (24 vehicles, 12 types) on the real route, sampled every 10 frames.

| # | Check | Result |
|---|---|---|
| 01 | every spawned vehicle is a new model with lamps, wheels and 3 LODs | 24 vehicles, 12 types |
| 02 | left-hand traffic (each vehicle left of its own direction when not overtaking) | 15,236 / 15,236 samples |
| 03 | two-way traffic | 14 towards Kangra, 10 towards Dharamshala |
| 04 | wheels rotate | 24 / 24 |
| 05 | brake lights light when braking or standing | seen |
| 06 | front wheels / forks steer on bends; two-wheelers lean | seen |
| 07 | overtaking on the right with indicators, back into lane | 3 overtakes in 120 s |
| 08 | no two vehicles closer than 1 m in the same lane | smallest 1.5 m |
| 09 | nothing touches the player's bus | closest 0.93 m |
| 10 | headlights at night and in rain, off on a clear day | yes |
| 11 | a respawned vehicle starts clean | yes |

Found and fixed by these tests before they passed: (1) a vehicle moved by the spawner during an overtake kept the
opposite lane as its home lane (98 of 18,493 samples on the wrong side); (2) vehicles turning round at the route end
near a parked bus slowly emptied one direction (29 / 1 after two minutes). Both fixed in `TrafficSpawner`.

## Visual

- `lineup_1..4.png`: all 16 vehicles on the road in Edit Mode (scale, orientation, wheels, materials).
- `demo_day_8000_2.png`: an oncoming car passing the stopped HRTC bus on a mountain bend; `demo_day_8000_3.png`: a
  city bus and a van coming round the hairpin. `demo_day_2000_*`: town section, traffic hidden behind the bus from
  the chase camera. `demo_night_8000_*`: the night frames show the approaching headlights only faintly
  (`demo_night_8000_3.png`); the headlight state itself is verified by test 10.

## Regression

Full gate `tests_graphics.txt`: 25 suites, 22 passing, console errors 0. The three failures and what was done:

| Failure | Cause | Result |
|---|---|---|
| Traffic 03: Light = Normal (24 of 24) | Light took half of each type rounded up; with one per type every vehicle was Light | Light = every other vehicle after the shuffle; TrafficTests 10/10 |
| Living traffic 08: 0.4 m gap (gate), then overlaps of 2–3 m | the spawner's direction balancing placed a vehicle after checking free space in its OLD lane; an aborted overtake also dropped back too close | free space checked in the lane the vehicle will use (counting overtakers); an aborting vehicle slows below the one it tried to pass; LivingTrafficTests 11/11 three runs in a row (`tests_rerun2.txt`) |
| Coach physics 11: full lock at 70 km/h, roll 32.6° (gate), 25.8° (rerun 1), pass (rerun 2) | intermittent at the stability edge; the test runs with traffic Off and nothing in this branch touches the bus | recorded as intermittent (`tests_rerun.txt`); separate bus-physics investigation, not part of this change |

## Known issues / not done

- Main route only (side roads and junctions: road-network audit first).
- Rider meshes are simple project boxes; the tevy ambulance has UK-style markings (not in the mix).
- Baked-colour vehicles have one colour each.
- Traffic audio is not changed yet (audio brief).
- The motorcycle rider and the minimap overlap at some Game view sizes are cosmetic.
