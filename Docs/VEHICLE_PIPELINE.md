# Vehicle production pipeline

Started 2026-12-22 for the brief "Use Blender to create our own premium Indian vehicle assets". Our own, original vehicles,
built by scripts from a per-vehicle spec, so that any vehicle can be rebuilt, improved or added without outside assets.

## Stages

| Stage | Where | What it does |
|---|---|---|
| 1. Reference research | `Docs/VEHICLE_REFERENCE_RESEARCH.md` §2, §5 | class dimensions with sources and status (official / secondary / unknown); study photos only in the private `Reference/` |
| 2. Vehicle spec | `Tools/Vehicles/specs/<id>.json` | id, Unity name, category, builder, provenance, dimensions, wheels, body curves, glazing zones, details, lights, interior, LOD budget, traffic profile, audio profile, preview paint |
| 3. Geometry | `Tools/Blender/build_vehicle.py` → builder (`vehicle_car.py`, …) → kit (`vehicle_kit.py`) | lofted body cage from the spec curves (stations × half cross-section), wheel arches in the side line, creased character lines, one subdivision level for LOD0; glass, pillars, cladding as face zones |
| 4. Details and lights | kit `patch` / `strip` (ray cast onto the finished body) | lamps (head, tail, indicators, side repeaters, reverse) with bezels, grilles, plates, panel gaps, handles, bumper lips; mirrors and wipers placed from the surface |
| 5. Interior | builder | seats, dashboard, steering wheel, a seated driver (right-hand drive: driver at −X), inner trim (stops the view through the far side) |
| 6. Wheels | kit `wheel` | tyre lathe with tread blocks and rounded sidewalls; alloy, steel-with-cover or plain-steel rim; origin at the hub, axle along X |
| 7. LODs | builder | LOD0 subdivided body + interior + transparent glass; LOD1 the cage, glass opaque, no interior; LOD2 decimated cage + wheel stand-ins (one draw call) |
| 8. Export | `Traffic_<UnityName>.fbx` | living-traffic contract: Body, Body_LOD1, Body_LOD2, Lamps (slots head / tail / indicator L / indicator R), Wheel_*, Front, Size |
| 9. Source | `Tools/Vehicles/blend/<id>.blend` | editable Blender file, kept outside `Assets/` (Unity would import a `.blend`) |
| 10. Review renders | `vehicle_render.py` (Cycles) | front, rear, left, right, front ¾, rear ¾, top, interior, night; inspected before integration |
| 11. Unity | `LivingTrafficPrefabBuilder`, `Tools/Graphics/SetLivingTraffic.cs` | prefab (LODGroup, wheels, steering pivots, lamps, paints, collider, `TrafficVehicle`), spawn mix |
| 12. Tests | `Tools/Tests/` | dimensions, wheel placement and rotation, steering, lamps on the body (`TrafficLampTests`), traffic behaviour (`LivingTrafficTests`, `TrafficTests`), performance (`Tools/Audit/GraphicsBaseline.cs`) |

Run one vehicle:

```
blender -b -P Tools/Blender/build_vehicle.py -- Tools/Vehicles/specs/<id>.json <out_dir> --render <render_dir>
```

## Budgets

Per vehicle, from the existing living traffic that was measured inside the +5 % frame budget
(`Docs/TRAFFIC_PERFORMANCE_REPORT.md`):

| LOD | Triangles (incl. wheels and lamps) | Notes |
|---|---|---|
| LOD0 | ≤ 8,000 (measured benchmark cars: ≤ 14,000) | close range only; transparent glass with interior |
| LOD1 | ≤ 3,000 (measured benchmark cars: ≤ 4,000) | the wheels count here as well; glass opaque |
| LOD2 | ≤ 900 | one merged mesh, one draw call |

The higher limit is for photo-measured vehicles (Alto-class v8: 13,902 / 3,948 / 666). Measured 2026-12-22, Unity Editor, Ultra,
8 cars in view (`Tools/Graphics/VehiclePerfAB.cs`): replacing Hatchback2 added 0.5 % batches (3,063 to 3,079) and 2.2 % triangles
(9.98 M to 10.20 M). Main-thread time was too noisy to compare (22.5 to 23.9 ms, and 23.0 ms with no cars at all). Not measured on
Low to High, nor on a phone.

Each vehicle is still measured in the game (`GraphicsBaseline`, traffic Off against Normal) before it joins the spawn mix.
The budget is unchanged: +5 % batches and +5 % triangles per profile at any route point.

## Rules

- Original geometry and materials only. No logos, badges, model names or traced drawings. Designs follow a class's
  proportions, not a protected design.
- Dimensions come from §5 of the research doc. Anything unpublished is marked APPROXIMATION in the spec's `provenance`.
- Audio: CC0 recordings only, labelled by vehicle class, never by make (`Docs/AUDIO_LICENSE_REGISTER.md`).
- Renders are inspected before a vehicle joins the game. A vehicle that looks wrong is fixed and rendered again.
- Editor measurements are not Android measurements. Device numbers stay UNMEASURED until a phone is tested.
