# Living Traffic — Architecture

Step 1 (2026-12-19): real vehicle models and class behaviour on the validated main route. It extends the existing
P2-02 traffic; no second traffic system was made.

## What already existed (P2-01 / P2-02)

| Part | State before step 1 |
|---|---|
| `TrafficSpawner` | pool of vehicles in a ±1.5 km window around the player, both directions, density Off / Light / Normal, respawn far ahead out of sight, turn round inside both stations |
| `TrafficVehicle` | kinematic Rigidbody on the `RoutePath` (left-hand lane offsets), following distance with a stopping-distance limit, hard 1.5 m gap, slows for bends and speed zones, stops for the bus and animals, honks when blocked, spins wheels |
| Vehicles | 7 procedural box-built types (hatchback, sedan, utility, tempo, truck, bus, motorbike), 2 LODs, shared paints |
| Missing | real models, lights, indicators, steering, per-class acceleration and braking, overtaking, junctions, side roads |

## What step 1 adds

```
ThirdParty/tevy/<slug>/lod1.glb, lod2.glb, source.json   (CC0 originals, sha256-verified, not shipped)
        │  Tools/Blender/convert_tevy_traffic.py  (KTX2 → PNG with basisu, meshopt decoded by Blender)
        ▼
Assets/BharatBus/Art/Traffic/Living/Traffic_<Name>.fbx (+ _Tex.png for baked-colour vehicles)
  Body (LOD0 = tevy LOD2) · Body_LOD1 (35 %) · Body_LOD2 (body + wheels, 12 %) · Wheel_* (hub pivots)
  Lamps (4 submeshes: head, tail/brake, indicator L, indicator R) · Fork · Rider · SteeringWheel + SteeringAxis
        │  LivingTrafficPrefabBuilder (Editor)
        ▼
Traffic_<Name>.prefab:  LODGroup (3) · BoxCollider · kinematic Rigidbody · TrafficVehicle (class values)
                        · TrafficLights · TrafficPaint (shared paints) · layer Vehicles
```

| Component | Role |
|---|---|
| `TrafficVehicle` (extended) | per-class `accel`, `brakeDecel`, `comfortBrake`, `cruiseKmh`, `curveCaution`; `LaneNow` (driven lateral offset) vs `lane` (counted lane) vs `HomeLane`; overtaking state machine; oncoming overtakers treated as obstacles; steering angle from route curvature (front-wheel pivots, steering wheel about its column axis); two-wheeler lean `atan(v²κ/g)` on the visual model only |
| `TrafficLights` (new) | head (night 18:30–06:30, rain, mist), tail (dim at night), brake (decelerating or stopped), indicators (1.5 Hz). State = cached arrays of shared materials (no per-vehicle instances; SRP batcher intact) |
| `TrafficSpawner` (fixed) | respawns a vehicle in its home lane (not the lane of an overtake) and rebalances directions (a route-end turn could empty one direction) |
| `LivingTrafficPrefabBuilder` (Editor) | builds the 16 prefabs and their class values |

## Overtaking (India: on the right)

1. Blocked: a vehicle or the bus ahead slower than 75 % of cruise, within the following zone, for 2.5 s.
2. Safe: pass time ≤ 18 s; the road straight within 16° over the whole look-ahead (to 400 m); no 30 km/h zone ahead;
   no oncoming vehicle (or the bus coming the other way) that could reach the passing zone before the pass ends + 50 m;
   only one overtake at a time in a stretch.
3. Out (indicator right) → Alongside → Back (indicator left) when clear of the passed vehicle by 8 m + 0.6 s of speed.
   An oncoming vehicle while still behind aborts the pass (back into lane).
4. Lateral speed 1.4 m/s; the counted lane flips at half-way so followers and oncoming traffic react correctly.

## Limits of step 1 (planned next)

- Main route only: side roads and junctions wait for the side-road world fixes (P5-05 finding: buildings and ledges
  beside those roads).
- No reverse lights on AI traffic (it never reverses).
- Baked-colour vehicles (bikes, trucks, 4×4, ambulance) keep one colour each; painted ones vary.
- Missing Indian types: auto-rickshaw, Indian lorry, minibus, premium coaches, Indian-style ambulance — original models
  in the fleet step.
- Audio per vehicle: the audio step.
