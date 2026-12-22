# Vehicle modelling recommendations (fleet brief, phases 11–12)

2026-12-22. Based on `Docs/VEHICLE_REFERENCE_RESEARCH.md` and `Docs/VEHICLE_FLEET_AUDIT.md`. **Proposal only: nothing is
changed until approved.** Every change keeps the bus physics (B3), wheel colliders, dimensions (unless approved), M8
navigation, traffic architecture and offline Android operation, and runs the regression gate.

## 1. Keep / improve / remodel / replace

| Vehicle | Recommendation | Why |
|---|---|---|
| **HRTC Himsuta** | **Improve now** (H1, H4, H5); **remodel the front and rear** toward the Volvo 9600 (H2, H6) after approval of a design pass | main vehicle; the JB3-inspired face does not match the 9600 the user wants; dimensions and physics stay |
| Hill Midi, Hill Ordinary | **Keep** (measure in-engine in the next pass) | original, plausible Indian body-builder buses |
| Scooter, Mixer, Tanker, Offroad, SUV, MiniVan | **Keep, improve** (T2 indicators, T3 riders) | plausible classes, clean geometry |
| Hatchback2, Estate, Taxi, Pickup | **Replace** with original Indian-class models (Alto / WagonR-class hatch, Dzire-class sedan, white MPV taxi, Bolero Pik-Up-class pickup) | Western shapes and sizes |
| DumpTruck | **Replace** with an Indian cab-over tipper | bonneted US truck |
| CityBus | **Replace** with an HRTC-ordinary-class traffic bus (reuse Hill Ordinary geometry as a traffic prefab) | European red low-floor bus |
| Ambulance | **Replace** with an Indian van ambulance (white, red cross, no UK chequers) | UK markings |
| SportBike, Cruiser | **Keep**; add a commuter motorcycle | Indian commuter bikes dominate |
| DeliveryVan | **Keep** for now (low priority) | generic panel van |
| **New** | auto-rickshaw, Indian cab-over lorry (open body, container), Tata Ace-class mini truck, Bolero / Thar-class 4×4, Indian police vehicle | missing classes on Himachal roads |

No licensed asset source fits (all named sources are CC-BY, non-commercial or generic; research §1). New and replacement
vehicles are **original project-owned models** made by Blender scripts, as the HRTC bus and the hill buses already are.

## 2. Workflow for each new or remodelled vehicle

1. **Dimensions first:** overall length, width, height, wheelbase and tracks from the research table; unknowns stay unknown
   and the model states its assumption.
2. **Reference setup** in our own Blender script (the blueprint2blend idea, reimplemented; its code is non-commercial):
   a bounding box at the real size, private study photos as planes in `Reference/` (never shipped, never traced as if orthographic).
3. **Block-out**, then the identifying parts in geometry (front face, lamps, grille, bumpers, windows, wheel arches,
   mirrors), mirrored modelling, real scale, +Z forward for Unity.
4. **Silhouette check:** front / side / rear / top renders from `FleetShots.cs` compared with the reference proportions;
   measured, not eyeballed (length/height, wheelbase/length, overhangs).
5. **LODs:** LOD0 hero detail (player bus), LOD1 nearby traffic (≤ 8 k triangles), LOD2 distant (≤ 1 k), LOD3 impostor or
   shared block for very distant traffic (new, optional).
6. **Function:** wheels on pivots, steering pivots, lamp mesh with head / tail / brake / reverse / indicators on the body
   surface, BoxCollider separate from the visual mesh, one shadow caster.
7. **Validate:** BusVisualTests / LivingTrafficTests / PowertrainTests, the 8 views, console errors 0, and the graphics
   budget rule (+5 % batches / triangles per profile).

## 3. Prioritised repair list

| Order | Item | Size | Risk |
|---|---|---|---|
| 1 | **H1** mirror the rear-left dual wheel (and add a wheel-symmetry check to BusVisualTests, seen failing first): **done 2026-12-22** (e646d304) | small | low |
| 2 | ~~H4 degenerate triangles~~: dropped after a strict check found none (audit H4 corrected) | — | — |
| 3 | **H5** skip the interior in the chase view while driving: **done 2026-12-22** (`InteriorVisibility`; captures identical; Editor −5.8 % triangles Low, −3.4 % High; cabin, orbit, showroom and title keep it) | small | low |
| 4 | **T2** snap traffic indicator lamps onto the body surface: **done 2026-12-22** (ray cast onto the body in `convert_tevy_traffic.py`; all 16 re-converted; TrafficLampTests fails 10/16 on the old models, worst 101.8 cm, passes 16/16 on the new, worst 1.0 cm) | small | low |
| 5 | **T3** replace block riders with a simple original rider mesh: **done 2026-12-22** (cause: the riders' UVs were lost when merged into the body, so all faces sampled a dark palette corner; now a shaped figure, 524 triangles, hands on the fork grips where found; TrafficRiderTests fails 9/9 on the old models, passes 9/9 on the new; Editor cost with 10 bikes in view +0.04 % triangles Low, +0.06 % High) | medium | low |
| 6 | **H2 / H6** Volvo 9600-direction front and rear remodel of the HRTC body (design proposal with renders first) | large | medium (identity; keep livery, dimensions, physics) |
| 7 | Replace CityBus with an HRTC-ordinary traffic bus | medium | low |
| 8 | New auto-rickshaw, Indian cab-over lorry, Alto-class hatch | large | low |
| 9 | Remaining replacements and new classes (§1) | large | low |

## 4. Decisions needed from the user

1. Approve the repair list order (items 1–5 are fixes; 6 changes the bus's look).
2. **Dimensions (H3):** keep 12.0 × 2.55 × 3.6 m, wheelbase 6.0 m, or move toward the 9600's 12.2 × 2.6 × 3.8 m, 6.2 m
   (needs a physics re-tune and the full regression gate).
3. **Front design (H2):** move the HRTC body from the JB3-inspired face toward the Volvo 9600 (raked one-piece screen,
   black mask, narrow angular lamps, slim bumper), keeping the Himsuta livery and no Volvo marks.
