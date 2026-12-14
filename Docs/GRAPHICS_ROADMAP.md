# Graphics Roadmap

**Goal:** a high-quality Indian mountain-road bus simulator with realistic graphics, believable environmental detail
and stable Android performance.

**Basis:** `Docs/GRAPHICS_AUDIT.md` (findings F1–F10), budgets in `Docs/GRAPHICS_PERFORMANCE_BUDGETS.md`, process in
`Docs/GRAPHICS_QA_STRATEGY.md`.

**Priority score:** each task is rated 1–3 for *visual impact* (V), *performance gain or cost* (P, positive = saves),
*memory* (M, positive = saves) and *risk* (R, 3 = low risk). Phases run in order. Within a phase, work goes highest
score first.

Each phase:
- is one branch (`gfx/pN-<topic>`);
- has one owner agent, with reviewers;
- ends with the QA gate (`GRAPHICS_QA_STRATEGY.md` §3), a phase report, a commit and a push.

## Phase 0 — Framework integration and project safety ✅ (2026-12-14)

- Claude Code Game Studios 1.3.0 adopted. Config, agents and docs: `Docs/AI_STUDIO_ARCHITECTURE.md`.
- Git baseline `de6079f`, pushed to the private GitHub repo.
- `run_all.sh`, `RouteDrive.cs` (the lost route autopilot, rebuilt and tracked), audit tools.

**Open:** a device-validation run (needs a phone).

## Phase 1 — Existing graphics and performance audit ✅ Editor / ⛔ device

- **Done:** inventory, an 8-point × 4-profile Editor baseline, 16 reference captures, findings F1–F10.
- **Open:** the **device baseline** (Low and Medium, Vulkan and GLES3, 3 route points, a 15-min session) before any
  budget becomes binding.

## Phase 2 — Terrain, mountains and landscape (with 2a mesh/shadow savings first)

| Task | Owner | V | P | M | R | Notes |
|---|---|---|---|---|---|---|
| 2a.1 Mesh Read/Write off where no code reads the mesh; keep collision via prebaked collision meshes; measure RAM and APK (F1) | unity-specialist + performance-analyst | 0 | 2 | 3 | 2 | pays for later phases. Check `PlayerSettings` "Prebake Collision Meshes" and every runtime mesh reader first |
| 2a.2 Rebalance profiles: Ultra/High shadow distance, cascades, lodBias, forest scale (F2) | technical-artist | 1 | 3 | 1 | 3 | target: High ≈ today's Medium cost with Ultra-like look at the bus |
| 2a.3 Retire the 6 unused Unity quality levels, or map them to the profiles (F10) | technical-artist | 0 | 0 | 0 | 3 | |
| 2.1 Aerial perspective: height and distance fog per time of day; haze colour from the sky; shorter far plane on Low (F5) | technical-artist | 3 | 2 | 0 | 3 | biggest visual gain per millisecond |
| 2.2 Terrain shader: slope and altitude blending, macro variation, rock cuttings, higher-res layers (texture arrays) (F4) | technical-artist + environment-artist | 3 | −1 | −1 | 2 | stays within the texture budget (+~20 MB) |
| 2.3 Replace the dark-brown road-edge bands with gravel/earth shoulder blending (F4/F7) | environment-artist | 3 | 0 | 0 | 2 | splat regeneration in `KangraWorldBuilder`; re-run the world validator |
| 2.4 Distant ridges and snow line on `Terrain_Scenery` (silhouette, snow above an altitude threshold) | environment-artist | 2 | 0 | 0 | 3 | real DEM heights only |

**Acceptance:** before/after at all 8 views; Low batches and triangles not above the baseline; full route passes;
ledges = 0.

## Phase 3 — Roads, bridges and roadside

| Task | Owner | V | P | M | R |
|---|---|---|---|---|---|
| 3.1 Asphalt material: wheel-track wear, patching, edge break-up, wet response | technical-artist | 3 | 0 | −1 | 3 |
| 3.2 Shoulders, drains and retaining-wall faces along conformed road edges (generated from road geometry) | environment-artist + tools-programmer | 3 | −1 | −1 | 2 |
| 3.3 Barriers and parapets on valley-side edges and OSM bridges (`bridge=yes` only) | environment-artist | 2 | −1 | 0 | 2 |
| 3.4 Road-mesh density: chord-error resampling to cut the 3.5 M road triangles (with the M0b ledge rule) | tools-programmer | 0 | 2 | 3 | 1 |
| 3.5 Markings by OSM class; zebra crossings only where mapped | environment-artist | 2 | 0 | 0 | 3 |

## Phase 4 — Vegetation and forests

| Task | Owner | V | P | M | R |
|---|---|---|---|---|---|
| 4.1 Fix tree LOD1 "stick" artifacts on Low (F6): impostor cards or a better LOD1 | technical-artist | 3 | 0 | 0 | 3 |
| 4.2 Species mix by altitude and slope in `ForestRenderer` data (pine, broadleaf, bamboo, shrubs); 4–6 new LOD'd models (CC0 or project-made) | environment-artist | 3 | −1 | −1 | 2 |
| 4.3 Near-road ground cover, instanced, profile-scaled, with an overdraw check | technical-artist | 2 | −1 | 0 | 2 |
| 4.4 Wind sway in vertex shader (cheap), off on Low | unity-shader-specialist | 1 | 0 | 0 | 3 |

## Phase 5 — Buildings and environmental props

| Task | Owner | V | P | M | R |
|---|---|---|---|---|---|
| 5.1 Facade kit v2 in `KangraBuildingGenerator`: chajjas, parapets, water tanks, stair rooms, weathering; still footprint-driven (F3) | environment-artist + tools-programmer | 3 | −1 | −1 | 2 |
| 5.2 Bazaar ground floors: shutters and generic signage atlases where OSM marks shops or commercial use | environment-artist | 3 | −1 | 0 | 2 |
| 5.3 Roof types: flat RCC (most); tin and slate by a rule set, labelled APPROXIMATION | environment-artist | 2 | 0 | 0 | 3 |
| 5.4 Baked or vertex AO for buildings (F9) | technical-artist | 2 | 0 | 0 | 2 |
| 5.5 Building shadow casters: LOD1+ off; cut the 2,539 casters | performance-analyst | 0 | 2 | 0 | 3 |

## Phase 6 — Lighting, weather and atmosphere

| Task | Owner | V | P | M | R |
|---|---|---|---|---|---|
| 6.1 Time-of-day grade LUTs (dawn, day, sunset, night) in `DayNightWeather` | technical-artist | 3 | 0 | 0 | 3 |
| 6.2 Rain: wet asphalt (darkening + specular), screen and windshield drops, mist banks; overdraw-checked particles | technical-artist | 3 | −1 | 0 | 2 |
| 6.3 Night: street-light pools in towns (baked or light cookies), emissive windows; bus headlights stay the realtime lights | technical-artist | 3 | −1 | 0 | 2 |
| 6.4 Reflection probes by route zone (≈ 8–12, baked, low res) (F8) | technical-artist | 2 | 0 | −1 | 3 |

## Phase 7 — Bus materials, reflections and finish

| Task | Owner | V | P | M | R |
|---|---|---|---|---|---|
| 7.1 Paint clearcoat look, glass with zone probes, rubber and chrome, dirt by weather | technical-artist | 2 | 0 | 0 | 3 |
| 7.2 Cockpit glass reflections and night instrument glow | technical-artist | 2 | 0 | 0 | 3 |

B4/B5 geometry and livery stay unchanged.

## Phase 8 — Android performance optimisation

| Task | Owner | V | P | M | R |
|---|---|---|---|---|---|
| 8.1 Device-driven profile tuning (Low/Medium/High), with auto-profile thresholds from measured devices | performance-analyst | 0 | 3 | 1 | 3 |
| 8.2 Occlusion culling for town sections (bake, measure) | performance-analyst | 0 | 2 | 0 | 2 |
| 8.3 APK: mesh compression, removing the unused backup terrain asset if not referenced, optional install-time asset pack | unity-specialist | 0 | 0 | 3 | 2 |
| 8.4 Load time: async scene parts, warm-up of shader variants | unity-specialist | 0 | 2 | 0 | 2 |

## Phase 9 — Full-route visual and performance validation

- Every QA view captured at every profile.
- The full-route autopilot (`RouteDrive`) passes.
- The world validator shows 0 ledges.
- Device sessions on ≥ 2 phones (Vulkan and GLES3), 15 minutes each.
- A final report that keeps Editor and device results separate.

## Next milestone

**Phase 2a + 2.1 (savings and atmosphere)**, on branch `gfx/p2-atmosphere-savings`:
- mesh Read/Write audit and fix (F1);
- profile rebalance (F2);
- aerial perspective (F5).

This is the lowest-risk, highest-return pair. It saves memory and draw calls, and gives the largest visible depth gain,
before any new art is made. Prerequisite: the Foundation ADRs (`Docs/adoption-plan-2026-12-14.md` step 2a), and a device
baseline if a phone is available.
