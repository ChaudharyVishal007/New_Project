# Why the vehicles look cartoon-like: audit with evidence

2026-12-22. Evidence folder: `production/qa/evidence/vehicle-look-audit_2026-12-22/` (Unity captures of the shipped
traffic, Blender renders of the pipeline's earlier models) and `production/qa/evidence/hatch_small_a/` (benchmark renders).
Measurements: `AgentScripts/VehicleLookAudit.cs` (Unity, materials and meshes of every traffic prefab),
`Tools/Vehicles/silhouette_iou.py` (silhouette overlap against a traced reference), and the vendored
`topology_report.py` (proyecto26, MIT).

## 1. The traffic in the game today (CC0 tevy conversions, 16 prefabs)

Unity captures: `sheet_traffic_front34.png`, `sheet_traffic_left.png`, `sheet_traffic_rear34.png`.

| Finding | Measured evidence | Effect |
|---|---|---|
| Faceted, low-detail source models | car bodies 1,678-2,335 triangles (Hatchback2 2,264, Estate 1,794, SUV 2,003, Taxi 1,864); vertex count about equal to the triangle count, i.e. flat-shaded facets | blocky silhouettes, visible facets in reflections: the stylised "low-poly" look |
| Paint is not car paint | every `M_TrafficPaint_*`: metallic 0.00, smoothness 0.62, no texture | flat, plastic body colour; no metallic sparkle or clear-coat reflection |
| Details are flat colour cells | lamps, grilles, trim, glass from one 64 px palette on `M_TrafficDetail` (metallic 0, smoothness 0.35); no normal maps; no second UV set | chrome looks like white plastic, lamps like stickers, no panel definition |
| Western designs | US pickup and taxi, UK ambulance, European city bus (fleet audit T1) | not Indian traffic |
| Lighting is not the cause | 11 baked reflection probes (64-128 px) and skybox reflections in the scene | probes are coarse but present |

## 2. The pipeline's own first models (Blender, before the measured rebuild)

Renders: `pilot_workbench_*.png`, `draft_*_workbench.png`; benchmark v4 `hatch_small_a/renders_v4/hatch_small_a_front34.png`.

| Root cause | Evidence | Fix applied |
|---|---|---|
| **Guessed geometry** instead of measured | the v2 Alto's side silhouette overlapped the traced real car by only **0.892**: the windscreen was set too far back and too steep (blue wedge), and the guessed lower curves sat 9-13 cm too low (red band) (`Reference/Alto_2010_2013/qa/iou_side_v2model.png`) | side profile rebuilt from a 2 cm trace of a perspective-corrected photo: overlap **0.976-0.978** |
| **Too few control points** in the body section (8 per half), smoothed by subdivision | the v4 render shows inflated sides and ballooning fenders, soft everywhere | 12-point section with support points beside every character line (flat door panels, crisp sill, shoulder, belt, window seal, tight roof edge) |
| **Primitive and decal details** | first drafts were boxes (`draft_*`); lamps were flat white patches ("painted-on") | lamps built as chrome reflector + bulbs + clear glass lens, wrapping the corner |
| **One material for all details** (no metallic or roughness variation) | chrome trim and handles rendered white | per-cell metallic and smoothness mask with photographic PBR values |
| **Soft smooth-shading** | auto-smooth normals make flat panels look curved | Weighted Normal (keep sharp), after proyecto26's hard-surface stack |
| **Review renders tone-mapped with AgX** | desaturated, washed-out paint | Khronos PBR Neutral |
| Generic body for many vehicles | five cars from one builder with different curves | the benchmark is measured per vehicle; nothing is scaled from another vehicle |

## 3. What this means

The cartoon look had several measurable causes, not one: stylised source meshes and non-metallic flat materials in the
shipped traffic, and guessed geometry, too few control points, decal details and uniform materials in the pipeline's first
models. Each is being fixed with a measurement that shows the change: silhouette overlap, topology report, and
before/after renders from the same camera. A parametric body built from measured photos still has a ceiling: an artist's
hand-built model or a scan of a real car carries more surface detail. The strongest next step is our own photo scan of a
real vehicle with Apple Object Capture (`Docs/APPLE_SILICON_RECONSTRUCTION_RESEARCH.md`).
