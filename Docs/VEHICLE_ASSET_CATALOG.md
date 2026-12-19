# Vehicle Asset Catalogue (Living Traffic)

Traffic vehicles in `Assets/BharatBus/Art/Traffic/Living` (step 1, 2026-12-19). Source models: CC0 tevy vehicles
(`Docs/VEHICLE_LICENSE_REGISTER.md`), converted by `Tools/Blender/convert_tevy_traffic.py` and wired by
`LivingTrafficPrefabBuilder`. Triangles per LOD include wheels and lamps at LOD0. Dimensions include mirrors.

| Game name | Source (tevy) | Class | L × W × H (m) | Wheelbase | Wheels | LOD0 / LOD1 / LOD2 tris | Colours | Notes |
|---|---|---|---|---|---|---|---|---|
| Hatchback2 | hatchback | Car | 4.10 × 2.03 × 1.46 | 2.60 | 4 | 4,086 / 2,432 / 433 | white, silver, red, grey, blue | |
| Estate | estate-car | Car | 4.70 × 2.08 × 1.50 | 2.80 | 4 | 3,564 / 2,269 / 376 | white, silver, grey, black, blue | stands in for a sedan |
| SUV | suv | SUV | 4.65 × 2.14 × 1.70 | 2.75 | 4 | 3,587 / 2,101 / 372 | white, black, silver, grey, red | |
| Offroad | offroad-4x4 | SUV | 4.49 × 2.16 × 2.45 | 2.40 | 4 | 5,308 / 2,756 / 613 | baked (beige) | short-wheelbase 4×4 type; roof rack |
| Pickup | pickup-truck | Pickup | 5.30 × 2.21 × 1.81 | 3.20 | 4 | 3,911 / 2,265 / 418 | white, silver, grey | |
| MiniVan | kei-van | Van | 3.39 × 1.78 × 2.03 | 2.45 | 4 | 3,818 / 2,135 / 417 | white, silver, blue | small van, close to a local passenger van in size |
| DeliveryVan | delivery-van | Van | 5.95 × 2.46 × 2.55 | 3.66 | 4 | 3,004 / 1,845 / 316 | white, yellow, silver | |
| Taxi | yellow-taxi | Taxi | 5.05 × 2.13 × 1.66 | 2.92 | 4 | 3,408 / 2,055 / 357 | white (hill taxis) | roof sign kept; the yellow / checker paint is replaced by white |
| SportBike | sport-motorcycle | Bike | 2.04 × 0.70 × 1.09 | 1.43 | 2 | 5,800 / 2,982 / 672 | baked | project rider (APPROXIMATION), fork steers, lean |
| Cruiser | cruiser-motorcycle | Bike | 2.41 × 0.90 × 1.30 | 1.66 | 2 | 7,017 / 3,732 / 804 | baked (teal) | project rider |
| Scooter | motor-scooter | Scooter | 1.84 × 0.71 × 1.30 | 1.30 | 2 | 5,270 / 2,459 / 607 | baked (orange) | project rider |
| DumpTruck | dump-truck | Heavy truck | 9.35 × 3.24 × 3.59 | 6.05 | 6 | 6,334 / 4,370 / 744 | baked (yellow) | |
| Mixer | cement-mixer-truck | Heavy truck | 9.51 × 3.18 × 3.91 | 6.60 | 6 | 7,918 / 4,930 / 936 | baked | not in the step 1 mix |
| Tanker | fuel-truck | Heavy truck | 9.13 × 3.18 × 3.82 | 6.60 | 6 | 6,967 / 4,576 / 814 | baked (white) | rear service platform |
| CityBus | city-bus | Bus | 12.40 × 2.80 × 3.10 | 6.00 | 4 | 3,804 / 2,259 / 406 | red, blue, white, green | low-floor city bus; Indian intercity / state buses: fleet step |
| Ambulance | ambulance | Emergency | 7.28 × 2.55 × 3.00 | 4.10 | 4 | 5,410 / 3,275 / 620 | baked | UK-style chequer markings; not in the step 1 mix; an Indian-style ambulance in the fleet step |

Every prefab: 3 LODs (LOD2 = one merged mesh), separate wheels on hub pivots, front-wheel (or fork) steer pivots, a
lamp mesh with head, tail / brake and left / right indicators (indicators added at the corners where the model had
none; DERIVED placement), BoxCollider, kinematic Rigidbody, one shadow caster (LOD0 body). Painted vehicles share
the 9 traffic paint materials (no per-vehicle material instances); baked-colour vehicles use one 512 px texture each.

## Not yet in the library (fleet step, original models)

Auto-rickshaw, Indian lorry (open body / container), local minibus, premium rear-engine coach, state transport bus,
Indian-style ambulance and police vehicle, Alto-class small hatchback, Gypsy-class 4×4, Scorpio-/Fortuner-class SUVs.
