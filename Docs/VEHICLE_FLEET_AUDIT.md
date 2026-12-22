# Vehicle fleet audit (fleet brief, phases 1, 5–10)

2026-12-22, Unity Editor 6000.0.85f2, read-only. Measured by `Tools/Audit/FleetAudit.cs` (raw output
`production/qa/evidence/fleet-audit_2026-12-22/fleet_audit_raw.txt`); views by `Tools/Audit/FleetShots.cs`
(`…/views/`, 17 vehicles × front, rear, left, right, top, front ¾, rear ¾, wireframe; contact sheets `sheet_traffic_*.png`).
**No vehicle was changed.** Phone performance: not measured (no device test; deferred by the user).

**Correction:** the *degenerate* column below counts triangles with an edge under 1 mm (the weld tolerance), not zero-area triangles; see H4.

**How to read the mesh checks.** *Open edges* count edges used by one triangle after welding vertices within 1 mm. Game
meshes built from separate panels (and open underneath) have many, so open edges are not holes by themselves: the views
decide. *Inward-facing* is the share of faces whose normal points toward the mesh centre: right for interiors and inner
panels, so it is a weak signal. *Degenerate* triangles (zero area) are always waste.

## 1. Inventory

### 1.1 Player buses

| Vehicle | Source | Size (as built) | Triangles LOD0 / LOD1 / LOD2 | Materials / textures | Physics | Notes |
|---|---|---|---|---|---|---|
| **HRTC Himsuta** (built-in) | `Tools/Blender/build_hrtc_volvo.py` + `hrtc_interior.py` → `Assets/BharatBus/Art/Bus/HRTC_Volvo.fbx` (3.7 MB), wheels `HRTC_Wheel.fbx`, `HRTC_WheelRear.fbx` | profile 12.0 × 2.55 × 3.6 m; body mesh bounds 12.57 × 3.12 × 3.72 m (with mirror arms and roof pod) | **150,393 / 39,964 / 3,181** (LOD0 includes interior 58,287 cabin + 15,538 cockpit + 11,348 steering wheel) | 9 / 9 (24.1 MB in the Editor) | `BusController` (B3), 4 `WheelCollider`s radius 0.52, suspension 0.28; axles z +3.30 / −2.70 (wheelbase **6.00 m**), track 2.20; one BoxCollider 2.55 × 3.31 × 11.90 | 3 Lights (2 headlights + dash fill), 15 shadow casters |
| Hill Midi (built-in profile) | `Tools/Blender/build_hill_buses.py` → `Resources/BuiltInVehicles/hill_midi.bytes` (.vehiclemod) | 9.0 × 2.45 × 3.08 m (script) | not measured in-engine this pass | — | vehicle profile (P5-02/04) | original, generic body-builder shape |
| Hill Ordinary (built-in profile) | same → `hill_ordinary.bytes` | 11.0 × 2.55 × 3.22 m (script) | not measured this pass | — | same | two doors, roof carrier |

### 1.2 Traffic (`Assets/BharatBus/Art/Traffic/Living/`, CC0 tevy sources, `Docs/VEHICLE_ASSET_CATALOG.md`)

| Vehicle | Size L × W × H (m, incl. mirrors) | Triangles LOD0 / 1 / 2 | Body mesh: open edges, degenerate | Indian equivalent? |
|---|---|---|---|---|
| Hatchback2 | 4.14 × 2.03 × 1.46 | 4,086 / 2,432 / 433 | 318, 4 | no: Western hatch; longer than Alto (3.53) / WagonR (3.66) |
| Estate | 4.74 × 2.08 × 1.50 | 3,564 / 2,269 / 376 | 226, 10 | no (stands in for a sedan; Dzire 3.995) |
| SUV | 4.65 × 2.14 × 1.70 | 3,587 / 2,101 / 372 | 245, 4 | close to Innova / Scorpio size, Western shape |
| Offroad | 4.53 × 2.16 × 2.45 | 5,308 / 2,756 / 613 | 88, 0 | 4×4 class; not a Thar / Gypsy shape |
| Pickup | 5.34 × 2.21 × 1.81 | 3,911 / 2,265 / 418 | 188, 9 | US full-size; Indian pickups (Bolero Pik-Up) are narrower |
| MiniVan | 3.39 × 1.78 × 2.03 | 4,010 / 2,135 / 417 | 336, 0 | close to an Eeco / local van in size |
| DeliveryVan | 5.95 × 2.46 × 2.55 | 3,196 / 1,845 / 316 | 150, 0 | no (Western panel van) |
| Taxi | 5.05 × 2.13 × 1.66 | 3,408 / 2,055 / 357 | 282, 14 | no (US sedan with roof sign; hill taxis are MPVs / sedans, white) |
| SportBike | 2.04 × 0.70 × 1.09 (bike) | 5,800 / 2,982 / 672 | — | sport bike; Indian commuter bikes more common |
| Cruiser | 2.41 × 0.90 × 1.65 | 7,017 / 4,208 / 804 | 20, 0 | cruiser class |
| Scooter | 1.84 × 0.71 × 1.61 | 5,270 / 3,351 / 607 | 8, 0 | yes, scooter class |
| DumpTruck | 9.39 × 3.24 × 3.59 | 6,334 / 4,370 / 744 | 20, 0 | no (US bonneted); Indian trucks are cab-over |
| Mixer | 9.55 × 3.18 × 3.91 | 7,918 / 4,930 / 936 | 116, 0 | generic cab-over, plausible |
| Tanker | 9.13 × 3.18 × 3.82 | 6,967 / 4,576 / 814 | 23, 0 | generic cab-over, plausible |
| CityBus | 12.40 × 2.80 × 3.10 | 3,996 / 2,259 / 406 | 471, 0 | no (European low-floor red city bus) |
| Ambulance | 7.32 × 2.55 × 3.00 | 5,410 / 3,275 / 620 | 36, 0 | no (UK chequer markings) |

Every traffic prefab: 3 LODs, separate wheels on pivots, front-wheel steer pivots, a lamp mesh (head, tail/brake, indicators),
one BoxCollider, kinematic Rigidbody, one shadow caster (LOD0 body), shared paint materials (5 per vehicle, textures
0–0.3 MB). No wheel colliders (kinematic traffic), no Lights (emissive lamps only).

**Missing from the fleet** (brief phase 3): auto-rickshaw, Indian cab-over lorry (open body / container), local minibus,
state-transport ordinary bus as traffic, Indian ambulance and police vehicle, Alto- / WagonR-class small hatch,
Bolero- / Thar-class 4×4, Tata Ace-class mini truck, commuter motorcycle.

## 2. HRTC Himsuta defect report (highest priority)

Reference: Volvo 9600 12.2 m (`Docs/VEHICLE_REFERENCE_RESEARCH.md` §2: 12,200 × 2,600 × 3,800 mm, wheelbase 6,200 mm,
43+1+1 seats) and the B4 photo study (`Docs/B4_VOLVO9600_HIMSUTA_ASSESSMENT.md`). Views: `views/HRTC_Himsuta_*.png`.

| # | Defect | Evidence | Severity |
|---|---|---|---|
| H1 | **Rear-left dual wheels stick out 33.5 cm beyond the body side** (x −1.610 … −0.915 m against a body half-width of 1.275; the rear-right pair is flush at 0.590 … 1.285). The left rear wheel mesh is placed outward instead of mirrored. Visible in play. | measured in Edit and Play mode; `defect_rear_left_wheel_play.png`, front and rear views | **high** (visible, simple fix) |
| H2 | **Body design follows the B5 "JB3-inspired" brief**, not the Volvo 9600: the front has twin round lamps on a teal panel and a flat lower face; the 9600 has a large raked one-piece screen over a black mask with narrow angular LED lamps and a slim bumper with fog lamps | front, front ¾ views vs B4 photo study | high (identity) |
| H3 | **Smaller than the reference**: 12.0 × 2.55 × 3.6 m, wheelbase 6.00 m against 12.2 × 2.6 × 3.8 m, 6.2 m. **Not to be changed without approval** (brief; physics and colliders depend on it) | §1.1, vehicle profile | medium (decision) |
| H4 | ~~1,607 degenerate triangles~~ **Corrected 2026-12-22:** the audit welded vertices within 1 mm, so it counted thin slivers with an edge under 1 mm. A strict check (area < 0.01 mm² or two corners within 0.1 mm) finds **0** degenerate triangles in all three body LODs. The slivers are valid geometry from bevels; no defect | strict check run in Play mode | none (cleanup optional) |
| H5 | LOD0 is 150 k triangles, of which ~85 k are the interior and steering wheel; the interior is drawn at LOD0 even from outside | §1.1 | medium (Android cost in chase view) |
| H6 | Rear design unverified: no usable 9600 rear photo was found (B4); the current rear (HRTC lettering, three round lamps per side, grille) is an APPROXIMATION | rear view | medium |
| H7 | Side mirrors on arms, luggage doors, door details simplified; no side indicator repeaters | side, front views | low |
| H8 | Engine torque 1,400 Nm in the profile vs 1,200 Nm for the 9600's D8K (`Volvo` spec). Physics, not geometry: listed for the cockpit/physics owner, not changed here | profile vs §2 | low (decision) |
| H9 | **Front plate lettering half-buried** (found 2026-12-22 during the H2 design pass): the plate follows the skin, which leans forward toward the plate's top, while the flat lettering is set at the skin depth of one height, so the top half of the letters sits behind the plate. Same build code places the rear plate, not yet checked | zoomed Blender preview of the shipped B5 front | low (visible close up) |

Working and verified (not defects): front steering, wheel rotation, suspension (B3), headlights / tail / brake / reverse /
indicators / hazard (BusLights), doors (BusDoor), wipers (BusWipers), live mirrors and cluster (brief 4), colliders
separate from the visual mesh (BoxCollider + WheelColliders).

## 3. Traffic findings

| # | Finding | Evidence | Severity |
|---|---|---|---|
| T1 | **Fleet is Western, not Indian** (US pickup and bonneted dump truck, UK ambulance, red European city bus, US-style taxi) | contact sheets | high (authenticity) |
| T2 | **Indicator lamps float** just outside the bodywork at the corners on several cars (added at DERIVED positions in the conversion). **Fixed 2026-12-22:** measured 6–102 cm off the body on 10 of 16 vehicles; now ray-cast onto the body, worst 1.0 cm (TrafficLampTests) | front ¾ / rear ¾ sheets; `lamps_before_after.png` | medium |
| T3 | Two-wheeler riders are black block placeholders. **Fixed 2026-12-22:** the boxes rendered black because their UVs were lost in the merge with the body (all 192 vertices at UV 0,0); replaced by a shaped, coloured figure (TrafficRiderTests) | sheets; `riders_before_after.png` | medium |
| T4 | Car widths of 2.03–2.21 m (with mirrors) are wide for Indian roads; bodies are longer than the Indian small cars they stand in for | §1.2 | low–medium |
| T5 | Geometry is otherwise clean (few open edges on trucks and bikes, no degenerate triangles on most); LODs and draw cost are sensible (≤ 8 k triangles LOD0, 1 shadow caster each) | §1.2 | — |

## 4. Android performance (Editor measurements only)

- Main bus: 150 k triangles at LOD0, 9 materials, 15 shadow casters; LOD1 40 k, LOD2 3 k. The interior at LOD0 is the
  single largest cost when the camera is outside.
- Traffic: 3.2–7.9 k triangles at LOD0, 1 shadow caster, shared materials: within the traffic budgets measured in the
  living-traffic step (`Docs/TRAFFIC_PERFORMANCE_REPORT.md`).
- Batches and triangle budgets for the route: `Docs/GRAPHICS_PERFORMANCE_BUDGETS.md` (Low and Medium already over at the
  worst point; any new vehicle detail must be paid for).
