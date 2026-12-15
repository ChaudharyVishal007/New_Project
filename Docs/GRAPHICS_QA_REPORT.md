# Graphics QA Report

All checks ran in the **Unity Editor** (Mac M1, Metal). **Nothing was tested on an Android phone.**

## Milestone 1 — Lighting and atmosphere (P1-01), 2026-12-14

Branch `p1-01-lighting`. Evidence: `production/qa/evidence/p1-01_2026-12-14/`.

### What changed

| File | Change |
|---|---|
| `Assets/BharatBus/Scripts/World/DayNightWeather.cs` | Time-of-day keyframes (night, pre-dawn, dawn, morning, midday, afternoon, golden hour, sunset, dusk), Rain and Mist modifiers, exponential haze, sky exposure/tint on a runtime copy of the HDRI, wet roads (restored on exit), auto headlights, rain density per profile |
| `HP_Kangra.unity` (via `Tools/Graphics/M1Wire.cs`) | `DayNightWeather` object (09:00 clear by default), rain particles on the camera, 274 building LOD1+ renderers stop casting shadows |
| `Assets/BharatBus/Art/Weather/` | procedural rain-streak texture and material (project-made, 16 KB) |
| `MobileQuality.cs` | Ultra: 2 shadow cascades / 220 m, LOD bias 1.5 (was 4 / 350 m / 2.0) |
| `BusLights.cs` | bug fix: `SetHeadlights` before `Start` threw `ArgumentNullException`; `Start` no longer forces the headlights off |
| `Tools/Tests/run_all.sh` | `--graphics` mode (no driving suites) |

Not touched: bus physics, navigation, mods, world generators, terrain data.

### Iterations (all kept as evidence)

1. **v1, staged keyframes as written:** every daytime view darker and muddier than the baseline (near-black shadows, grey
   buildings) plus 1 console error (headlight start order). Rejected: `after_v1_uncalibrated/compare_*.png`.
   Cause: keyframe sun ≈ 40 % weaker than the scene's 2.2, and flat trilight ambient instead of the scene's sky ambient.
2. **v2, calibrated:** daylight ambient from the HDRI sky again (it now follows sky exposure and tint); sun keyframes
   scaled so midday = 2.2. Day views match the baseline's brightness: `compare_Ultra.png`, `compare_Low.png`.
   Sweep `conditions_v1/`: **night almost black** (fails "night readable"), and rain drops spawned at the lens drew a
   large streak.
3. **v3:** night moonlight 0.3, night ambient ≈ 2.5×, small night exposure lift; rain emitter moved 4–28 m ahead.
   Sweep `conditions/` + `conditions_sheet.png`: night readable (road edges, barriers, buildings), streak gone.

### Results

| Check | Result |
|---|---|
| Console errors (route captures, both sweeps, tests) | **0** |
| Tests `run_all.sh --graphics` | mod package 51/51, bus visual 32/32, coach physics 29/29, navigation 30/30 (`tests_graphics.txt`) |
| Mod driving + full route | **not run** (skipped at the user's request; this milestone does not touch physics or driving code) |
| Before/after at 8 route views × 4 profiles | `compare_Ultra.png`, `compare_Low.png` + `after/` (32 captures) |
| Time × weather | 3 views × 7 conditions × Low/High: `conditions/` (42 captures) |
| Night readable | yes, moonlit; headlight pools are ahead of the bus and not visible from the chase camera |
| Ultra cost down 30–50 % | **not met**: batches −2…−5 %, triangles −4…−20 %, shadow casters −51 % (`GRAPHICS_PERFORMANCE_RESULTS.md`) |
| GC 0 B/frame | Editor shows ~11.6 KB/frame, but ~10.7 KB of it is Editor overhead (`GcHunt`, 2026-12-14); project share is debug overlays stripped from release builds. Device: UNMEASURED |
| Android build / device | not run in this milestone (UNMEASURED) |

### Visual differences a reviewer should know about

- At 09:00 the sun now comes from the east at a real morning elevation, so morning shadows are longer and some slopes
  (e.g. 150 m) fall into shade. Before, the sun had a fixed arbitrary angle.
- Distant ridges show more haze (fog density 0.0003 vs 0.00012): intended aerial perspective.
- No in-game way to change time or weather yet, except the `N` key (day/night) and the existing weather input; a menu is
  P1-02 (settings panel).

### Open items

1. Ultra cost: SSAO, unlimited road-detail culling, far clip and forest density (Graphics M11 calibration).
2. ~~Steady-state GC ~11.6 KB/frame~~: mostly Editor overhead (see `GRAPHICS_PERFORMANCE_RESULTS.md`); confirm 0 B/frame on a device development build.
3. Art sign-off on the looks (the user).
4. Android build + device run when a phone is available.

## Milestone 3 — Terrain shading and gravel shoulders (P1-04), 2026-12-15

Branch `p1-04-terrain`. Evidence: `production/qa/evidence/p1-04_2026-12-15/`. All checks in the **Unity Editor**; nothing on a phone.

### Cause

The main terrain's "forest floor" layer covered 54 % of the ground wherever a tree *could* grow (the old noise mask), not where
trees stand, and a dark red-brown gravel layer was splatted ±1 texel (≈ ±8 m) around every road vertex. The road's own
shoulder mesh (`M_RoadShoulder`) used the same red-brown gravel. Together they made the flat brown ground in every view.

### What changed

| File | Change |
|---|---|
| `Assets/BharatBus/Editor/TerrainSplatPainter.cs` (new) | Main-terrain splats: forest floor only under the 1,008,385 planted trees (decoded from `forest.bytes`); earth on mid slopes (18–30°), dry south faces and higher ground, with patch noise; rock on cuts (30–40°); grey gravel shoulders from road-mesh coverage (3×3 subsamples per texel) and distance (fades over ~7 m) |
| `Assets/BharatBus/Generated/World/T_GravelGrey.png`, `T_GrassGreen.png` (new) | derived from the Poly Haven CC0 gravel and leafy-grass textures (Android: 1024 px, ASTC 6×6) |
| `TL_Grass`, `TL_Gravel`, `M_RoadShoulder` | point at the new textures (grass layer is shared by both terrains, so their seam stays invisible) |
| `Terrain_Kangra.asset` | alphamap repainted (heights, trees, roads, colliders untouched) |
| `KangraWorldBuilder.cs`, `RoadDressing.cs` | a full rebuild now paints the same way (painter runs after the forest is planted) |
| `Tools/Graphics/M3Terrain.cs`, `compare_sheet.py` | repaint/restore tool (old alphamap kept in `Backups/p1-04/`), before/after sheet |

Coverage (main terrain): grass 38.3 → 48.6 %, forest floor/earth 54.1 → 46.0 % (now under trees and on slopes), rock 2.5 → 2.9 %, gravel 5.1 → 2.5 %.

### Iterations

1. **v1** (`compare_v1_Ultra.png`): splats fixed, but the road's own shoulder mesh still drew a red-brown strip and the grass
   read as one dry yellow-olive.
2. **v2** (`compare_v2_Ultra.png`, `compare_v2_Low.png`): grey shoulder material, greener valley grass, stronger earth patches.

### Results

| Check | Result |
|---|---|
| Before/after, 8 route views × 4 profiles | `before/`, `after_v2/`, sheets for Ultra and Low |
| Time × weather (3 views × 7 conditions × Low/High) | `conditions/`, `conditions_sheet_High.png`: ground reads correctly in all |
| World validator | **PASS**, ledges ≥ 0.15 m in the carriageway: **0** (`world_validation.md`) |
| Tests `run_all.sh --graphics` | 6/6 suites pass, console errors 0 (`tests_graphics.txt`) |
| Batches, SetPass, triangles | unchanged (same shader, same 4 layers, same geometry) |
| Editor frame time | no measurable cost. The first comparison showed +0.3–0.6 ms, but re-measuring the **old** splat in the same session gave the same numbers (Low 7.64 vs 7.65–7.67 ms; Ultra 16.04 vs 16.20–16.35 ms): Editor drift, not the change |
| Texture memory | +2–3 MB in the Editor (two new 2048² textures); Android 1024² ASTC ≈ +1.4 MB (estimate, not measured) |
| Mod driving, full route | not run (heights and colliders not touched; validator covers the carriageway) |
| Device | UNMEASURED |

### Open items

1. Art sign-off (the user).
2. Macro variation to hide tiling at distance needs a terrain shader variant (not in URP Terrain/Lit): later milestone.
3. The 2048² alphamap is ~5.5 × 8 m per texel, so shoulder bands are soft; crisp edges come from the shoulder mesh. Drains and retaining walls are P1-06.
