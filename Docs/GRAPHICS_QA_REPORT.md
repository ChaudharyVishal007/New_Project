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

## P1-05 — Wet roads v2, wipers, windscreen rain, 2026-12-15

Branch `p1-05-wet-roads`. Evidence: `production/qa/evidence/p1-05_2026-12-15/`. All checks in the **Unity Editor**; nothing on a phone.

### Findings

- **Rain made roads less glossy.** URP Lit shades smoothness as `_Smoothness × mask alpha`; the asphalt mask alpha averages
  0.23, so the wet multiplier 0.75 (below the dry 0.9) *lowered* the effective gloss from 0.21 to 0.17. No multiplier
  could exceed 0.23.
- **The wipers were static:** modelled parked and joined into the body mesh by the Blender script.

### What changed

| File | Change |
|---|---|
| `DayNightWeather.cs` | `wetGlossMaps`: a wet mask per wet surface, swapped in while wet; multiplier blends from the dry-equivalent to 1; exact restore of map, smoothness and colour on exit; `EffectiveSmoothness()` for tests |
| `Tools/Art/make_wet_masks.py` → `asphalt_02_mask_wet_2k.png`, `gravel_mask_wet_2k.png` | water fills the low parts of the surface first (height channel); asphalt alpha 0.23 → 0.75 |
| `BusWipers.cs` (new) | two wipers (72 triangles each) sweeping 82° in the windscreen plane (22° rake) about the model's spindles, tandem, 1.25 s per wipe; Auto (rain) / On / Off, key V and a settings row (session only, not saved); off mid-stroke finishes and parks |
| `HRTCWiperStrip.cs` (new, import step) | removes the baked wipers from `HRTC_Volvo.fbx` at import: only triangles with all three vertices inside the two wiper volumes; removed 760 / 142 / 28 (LOD0/1/2), stable for volumes from 6 to 20 cm |
| `WindscreenRain.shader` (new) + `windscreen_drops.png` | rain film outside the windscreen, cabin view only, 1 texture sample, branch-free, no keywords; time since the blade last passed each pixel is computed analytically, drops regrow in 1.6 s |
| `GameSettingsPanel.cs` | "Wipers" row (7 rows; row height adapts) |
| `Tools/Graphics/P105Wire.cs`, `Tools/Tests/WeatherCabinTests.cs` (12 checks), `run_all.sh` | wiring, tests |

Vehicle mods: wipers and the film are children of the built-in body, which `VehicleHost` hides for a mod.

### Iterations

1. Film v1 (`cabin/`): blades left no clear arc (an `acos(saturate())` clamp broke the pass-time maths) and the drops read
   as white beads. Fixed with `clamp(-1, 1)`, checked with a temporary debug view (removed), then opacity 0.55 → 0.40
   and a darker tint (`cabin_v2/`, `wipers_sheet.png`).

### Results

| Check | Result |
|---|---|
| Weather cabin tests | **12/12** (`weather_cabin_tests.txt`): baked wipers removed (30,878 → 30,118 body triangles), parked in clear Auto, sweep 82° in rain, blade tips 1.8 cm in front of the glass through the sweep, Off parks in 0.48 s, wet asphalt effective smoothness 0.21 → 0.75 and exact restore, film only in cabin + rain, settings row |
| `run_all.sh --graphics` | 7/7 suites, console errors 0 (`tests_graphics.txt`) |
| Mod driving (wipers live under the swappable body) | 19/19, console 0 (`tests_mod_driving.txt`) |
| Wet road before/after | `wet_road_compare.png` (rain, 150 m and 12.4 km, High and Low): sky and light now reflect on the wet asphalt |
| Editor cost, clear weather (8 views × 4 profiles vs P1-04) | batches +2…+3 (the wipers), triangles −1.4…−2.1 k, texture +3 MB; frame time within session drift (±0.3 ms) |
| Editor cost, rain (3 views) | batches +3…+4, frame time +0.2…+0.3 ms (within drift), GC unchanged (Editor floor) |
| Import warnings | 46 on reimport of `HRTC_Volvo.fbx`: self-intersecting polygons in `Interior_Cabin`, `DoorLeaf`, body; LOD naming. Pre-existing in the model, not from the strip |
| Device | UNMEASURED |

### Open items

1. Art sign-off (the user).
2. Rain ripples and puddles need an animated normal (a road shader variant) and zone reflection probes: Graphics M4.
3. The windscreen curves back ~6 cm at the sides; the wipers sweep a plane, so the outer blade ends stand off slightly.
4. Drops are not refractive (no opaque-texture copy on mobile); the dashboard wiper switch does not animate.

## P1-06 (part 1) — Asphalt wear v2 and weathered parapets, 2026-12-15

Branch `p1-06-road-dressing`. Evidence: `production/qa/evidence/p1-06_2026-12-15/`. All checks in the **Unity Editor**.

### Scope decision

`RoadDressing` already generates parapets, W-beam barriers on sharp drop-off bends, drains and dry-stone walls on cuts,
rocks, chevrons, curve/hairpin signs, delineators, speed limits, poles and wires, milestones and stop furniture. Its
geometry is only rebuilt by the full OSM world import (terrain carve, conformity, colliders), so new prop geometry is
split into **P1-06b** (needs a full world rebuild, the world validator and a full route run). This part is texture-only.

### What changed

| File | Change |
|---|---|
| `Tools/Art/make_road_wear.py` → `Art/Road/road_wear_v2.png` (256×2048, linear) | wear v2: lighter polished wheel tracks, darker oil band at each lane centre, dusty broken edge toward the shoulder, 7 irregular repair patches with sealed seams, wandering sealed cracks (longitudinal, transverse, two alligator zones), low-frequency mottling. Mean 119 (old 120): same overall brightness under `_DETAIL_MULX2` |
| `M_Road.mat`, `RoadDressing.EnsureMaterials` | detail albedo → `road_wear_v2.png` (old `road_detail.png` kept as fallback) |
| `Tools/Art/patch_parapet_cells.py` → `road_props_atlas.png` cells (4,1), (5,1) only | weathered parapets: road splash grime at the base, rain streaks from the top, occasional chipped paint; striped cell keeps four black bands. Pixel diff confirms only x 1024–1535, y 256–511 changed |
| `Tools/Graphics/P106Wire.cs` | import settings (linear, repeat, aniso 4, Android 1024 ASTC 6×6) and the material assignment |

### Iterations

1. v1 (`after/`, `closeup_08000m.png`): a straight dark band down one edge (patch polygons wrapped per point across the
   tile seam, and cracks that kept their start heading); fixed. Wear too faint against the base asphalt.
2. v2 (`after_v2/`, `closeup_v2_*.png`, `compare_v2_Ultra.png`): wear contrast raised (tracks +6.5 %, oil −7.5 %, edge +17 %).
   Parapet chipping reduced from camouflage-like to occasional.

### Results

| Check | Result |
|---|---|
| Before/after, 8 views × 4 profiles | before = P1-05 final captures (same world state); `compare_v2_Ultra.png`, close-ups at 8.0 and 12.4 km |
| Tests `run_all.sh --graphics` | 7/7 suites, console errors 0 (`tests_graphics.txt`) |
| Editor cost | none measurable: batches, triangles and texture memory unchanged; frame time ±0.04 ms |
| Route / validator | not re-run: no geometry, collider or height changed |
| Device | UNMEASURED |

### Open items (P1-06b)

1. Kerbs at town sections, barrier variety (W-beam on more drop-offs, crash-barrier end terminals), retaining-wall variety
   (concrete, gabion), sign coverage QA: needs the full world rebuild + validator + full route run.
2. One tiling wear texture for every road: per-road variation (offset per road) would hide repetition.

## P1-07 (part 1) — Species mix and far-tree impostors, 2026-12-15

Branch `p1-07-vegetation`. Evidence: `production/qa/evidence/p1-07_2026-12-15/`. All checks in the **Unity Editor**.

### Findings

- 1,217,799 procedural trees, all conifers (deodar 19 % even on the 500–1,000 m valley floor).
- Far trees (beyond 140 m) were the LOD0 branch cards in fewer whorls: seen edge-on they read as dark sticks with flat
  plates, worst on Low (audit F6). They cost 56–64 triangles and 2 materials (2 draw calls per species per chunk).

### What changed

| File | Change |
|---|---|
| `Assets/BharatBus/Editor/ForestSpecies.cs` (new) | broadleaf species (trunk, 5 limbs, 64 leaf-cluster cards; 322 tris); impostor atlas (each species rendered once under flat white light, black/white backgrounds for exact alpha, colour bleed for mips); far trees = 3 crossed quads (6 tris, one material for all species); species re-assigned by altitude with 300 m stands |
| `Tools/Art/make_broadleaf_texture.py` → `Art/Trees/broadleaf_cluster.png` | procedural leaf-cluster card |
| `Generated/World/forest.bytes` | only the species nibble of each record changed; positions, rotations, scales untouched (old file in `Backups/p1-07/`) |
| `Generated/World/Trees/` | `Broadleaf_LOD0`, `*_Impostor` meshes, `T_TreeImpostors.png` (1024×512; Android 1024 ASTC), `M_TreeImpostor`, `M_BroadLeaves` |
| `ForestRenderer.cs` | rebuilds a cached chunk when the prototype count changes; `ResetCache()` (an Editor-only stale-cache error found while applying) |
| `KangraWorldBuilder.cs` | a full rebuild applies the same species and impostors |

Species mix (APPROXIMATION; the forest is procedural, not surveyed): ≤ 600 m chir 45 % / broadleaf 55 %;
1,000 m chir 55 / broadleaf 40 / deodar 5; 1,500 m chir 65 / deodar 15 / broadleaf 15 / fir 5; 2,000 m deodar 45 / chir 35 /
fir 15 / broadleaf 5; 2,600 m deodar 60 / fir 35 / chir 5. Result: chir pine 52.5 %, broadleaf 40.1 %, deodar 6.2 %, fir 1.2 %.

### Iterations

1. v1 (`after/`): broadleaf crown perched on a long bare trunk (umbrella); foliage too light against the conifers.
2. v2 (`after_v2/`, `compare_v2_*.png`): lower, fuller crown (64 clusters); leaf tint 0.74/0.78/0.70 (deep green).

### Results (Editor, 8 views averaged; before = P1-06 final captures)

| Profile | frame ms | render thread ms | batches | triangles | texture MB |
|---|---|---|---|---|---|
| Low | 7.76 → 7.19 (-7 %) | 1.93 → 1.78 (-8 %) | 497 → 441 (-11 %) | 1273346 → 1117937 (-12 %) | 578 → 584 |
| Medium | 7.74 → 7.13 (-8 %) | 2.72 → 2.40 (-11 %) | 706 → 602 (-15 %) | 1809050 → 1519986 (-16 %) | 569 → 575 |
| High | 9.20 → 8.03 (-13 %) | 3.37 → 2.79 (-17 %) | 909 → 739 (-19 %) | 2375901 → 1856708 (-22 %) | 585 → 591 |
| Ultra | 16.05 → 14.03 (-13 %) | 7.74 → 6.23 (-19 %) | 2543 → 2039 (-20 %) | 8165543 → 6455329 (-21 %) | 655 → 661 |

| Check | Result |
|---|---|
| Visual | Low: the distant "sticks with plates" are gone (`compare_v2_Low.png`); valleys and towns show broadleaf trees among chir pine |
| Console errors | 0 (after the cache fix) |
| Tests `run_all.sh --graphics` | 7/7 suites, console errors 0 (`tests_graphics.txt`) |
| Device | UNMEASURED (the Editor frame-time gain is not a phone number) |

### Open items (P1-07 part 2)

1. Ground cover near the road (instanced grass tufts, shrubs, stones; Medium+ only).
2. Impostors are single-view (side): seen from high above, far trees look thinner; an octahedral or top view would help.
3. Bamboo clumps and roadside eucalyptus (art bible) are not modelled yet.

## P1-07 (part 2) — Ground cover beside the route, 2026-12-15

Branch `p1-07b-ground-cover`. Evidence: `production/qa/evidence/p1-07b_2026-12-15/`. All checks in the **Unity Editor**.

### What changed

| File | Change |
|---|---|
| `Assets/BharatBus/Editor/GroundCoverBuilder.cs` (new) | candidates on a jittered 0.8 m grid, 0.5–8 m beyond each route shoulder, in noise clumps; each raycast from above and kept only when the first hit is the terrain (not road, shoulder, building, prop, wall) and the slope is ≤ 40°; stones favoured on 15–35° slopes, shrubs only > 2 m from the shoulder. 92,427 pieces (grass 73,101, shrubs 8,691, stones 10,635), 718 KB |
| `Generated/World/GroundCover/` | `groundcover.bytes` (ForestRenderer format, 64 m chunks), GrassTuft (3 cards, 6 tris), Shrub (6 tris), Stone (32 tris), `M_GrassTuft`, `M_Shrub` (stones reuse `M_StoneWall`) |
| `Tools/Art/make_grass_tuft.py` → `Art/Vegetation/grass_tuft.png` | procedural tuft, colours from the terrain's valley grass |
| `ForestRenderer.cs` | `minQualityScale` (skip below a profile; counters zeroed), `instanceHeight` (culling bounds per renderer) |
| Scene | `GroundCover` object: second ForestRenderer, no shadows, off on Low, 36 / 48 / 60 m on Medium / High / Ultra |
| `KangraWorldBuilder.cs` | a full rebuild builds the ground cover after the forest |
| `Tools/Tests/VegetationTests.cs` (5 checks), `run_all.sh` | species, impostors, ground cover on terrain only, off on Low |

No colliders: ground cover is visual only and cannot affect driving.

### Iterations

1. v1: grass tufts read as bright yellow specks; a shrub stood in the drain beside the carriageway.
2. v2: tuft tint 0.66/0.74/0.55, denser grid with stronger clumping.
3. v3 (`after_v3/`, `closeup_v3_*.png`, `compare_v3_Ultra.png`): no shrubs within 2 m of the shoulder.

### Results (Editor, 8 views averaged; before = P1-07 part 1 final captures)

| Profile | frame ms | render thread ms | batches | triangles |
|---|---|---|---|---|
| Low | 7.19 → 7.46 | 1.78 → 1.81 | 441 → 441 | 1117937 → 1117934 |
| Medium | 7.13 → 7.31 | 2.40 → 2.42 | 602 → 609 | 1519986 → 1525607 |
| High | 8.03 → 8.22 | 2.79 → 2.84 | 739 → 748 | 1856708 → 1862826 |
| Ultra | 14.03 → 14.33 | 6.23 → 6.32 | 2039 → 2056 | 6455329 → 6468162 |

Low: identical batches and triangles (ground cover off). Frame-time differences are within the session drift measured in
P1-04 (±0.3 ms).

| Check | Result |
|---|---|
| Vegetation tests | 5/5: 4 species, 6-tri impostors on one material, 2,311/2,311 sampled pieces on terrain, Low 0 draw calls / Medium drawn |
| Tests `run_all.sh --graphics` | 8/8 suites (incl. the new vegetation suite), console errors 0 (`tests_graphics.txt`) |
| Device | UNMEASURED |

### Notes

- Latent risk found: `ForestRenderer` positions instances in absolute world coordinates and does not follow
  `FloatingOrigin` shifts. No `FloatingOrigin` exists in the scene today, so nothing shifts; if one is added, both the
  forest and the ground cover need shift support.
- Ground cover follows the driven route only (not every road); other roads stay bare.

## P1-08 (part 1) — Petrol pumps at OSM locations, facade weathering v2, 2026-12-15

Branch `p1-08-buildings`. Evidence: `production/qa/evidence/p1-08_2026-12-15/`. All checks in the **Unity Editor**.

### Scope decision

Building geometry (chajja slabs, roof stair rooms, exposed brick) is generated inside the full OSM world import, like the
road props: it moves to the world-rebuild pass with P1-06b (**P1-08b**). This part adds new, separate objects (fuel
stations) and a texture-only facade upgrade.

### Petrol pumps (`Assets/BharatBus/Editor/FuelStations.cs`)

- **REAL_DATA** position: the 10 `amenity=fuel` nodes/ways in `MapData/kangra.osm`. **DERIVED** orientation: faces the
  nearest road. **APPROXIMATION** layout: 12 × 11 m forecourt, 10 × 6 m canopy, two dispenser islands, 3.6 × 2.4 m kiosk,
  a ground-following concrete apron to the road edge.
- **Brand-neutral** (project rule 4): white canopy with a plain blue-teal band, no logo or brand name, although OSM
  tags Indian Oil / Bharat Petroleum / Hindustan Petroleum at several sites.
- Placement is physics-checked: forecourt points on terrain (≥ 80 %; service lanes allowed, never a through road,
  building, wall or prop), ground fall ≤ 2.8 m (3 m slab skirt), canopy and kiosk volumes free of any collider, the apron
  starting only where the ground is terrain all the way across (it never lips over a road).
- **8 of 10 built** (2–15 m from the OSM point); node 4767902194 and node 11363346388 skipped (no clear forecourt within
  35 m), reported in `fuel_build_log.txt`, never forced. Colliders: forecourt, apron, pillars, islands, kiosk, canopy.
- World validator after placement: **PASS**, route points blocked by solid objects 0, ledges 0 (`world_validation.md`).
- Captures `fuel_sheet_v7.png` (+ `fuel_v7/`). Way 625726613 sits on a sloping site: its forecourt stands as a
  cut-and-fill platform, accepted.

Bugs found and fixed on the way (in this tool): candidate distance compared a road-height point with a y = 0 anchor
(nothing was ever placed); `along` was the mirror of the station's local +x (apron winding flipped); and rewriting an
existing mesh asset with `EditorUtility.CopySerialized` left the Editor drawing the old GPU copy, so edit-mode captures
v1–v5 all showed stale geometry. Meshes are now rewritten in place (Clear + set + upload). `ForestSpecies` and `GroundCoverBuilder` use the same
CopySerialized pattern: their saved assets are correct and Play Mode reloads them (their evidence is Play-Mode captures),
but an edit-mode view right after re-running them can be stale; switch them to the in-place rewrite when next touched.

### Facade weathering v2 (`Tools/Art/weather_facade_v2.py`)

Post-pass on `facade_atlas.png` (run after `make_building_atlas.py`, before `make_pbr_masks.py`); only plaster pixels
change, so the glass/frame/metal classification of the mask and normal maps is unchanged (glass 6.8 %, metal 14.6 %).
Adds soft cast shadows under chajjas and sills, grey-green monsoon stains, damp plinths on ground-floor bays, plaster
mottling, split AC units beside some upper windows; removes the base atlas's scratch-like streak lines on plaster
(not on grills). `facade_atlas_before_after.png`, `buildings_*.png`.

### Results (Editor, 8 views averaged; before = P1-07 part 2 final captures)

| Profile | frame ms | batches | triangles | texture MB |
|---|---|---|---|---|
| Low | 7.46 → 7.47 | 441 → 444 | 1117934 → 1118217 | 584 → 579 |
| Medium | 7.31 → 7.35 | 609 → 612 | 1525607 → 1526096 | 575 → 570 |
| High | 8.22 → 8.26 | 748 → 751 | 1862826 → 1863466 | 591 → 587 |
| Ultra | 14.33 → 14.15 | 2056 → 2064 | 6468162 → 6469846 | 660 → 656 |

| Check | Result |
|---|---|
| Tests `run_all.sh --graphics` | 8/8 with the fuel stations (`tests_graphics.txt`); final run with the facade: 8/8, console 0 (`tests_graphics_final.txt`) |
| Console errors | 0 |
| World validator | PASS (blocked 0, ledges 0) |
| Device | UNMEASURED |

### Open items

1. P1-08b (world rebuild): chajja and stair-room geometry, exposed brick on unfinished upper floors, shop signboards.
2. Bus-stand dressing v2 (`StationDressing`): not started.
3. The two skipped fuel sites need a hand-checked layout against imagery.

## P1-08 (part 2) — Bus-stand retaining walls and parapets, 2026-12-15

Evidence: `production/qa/evidence/p1-08_2026-12-15/stations_*`, `route_station_exits.txt`. All checks in the **Unity Editor**.

**Finding.** `StationDressing` levels each yard (REAL_DATA OSM outline) at its access-road height. On the Dharamshala
hillside the ISBT yard therefore overhung the slope as a floating concrete slab with a dark skirt, the first thing a
player sees.

**Change.** `Assets/BharatBus/Editor/StationRetaining.cs` (new; separate "StationRetaining" objects, yard and stations
unchanged), wired by `P108Wire.Retaining`:
- stone retaining-wall faces wherever the yard edge stands > 0.4 m above the DEM ground just outside (DERIVED), and on
  the hill side where the ground stands above the yard;
- 0.9 m concrete parapets with colliders where the drop exceeds 1.2 m, except within 12 m of the route (the way in and
  out) and where a collider already stands on the edge.

| Station | Wall (yard above ground) | Wall (cut into hill) | Parapet | Parapet held back near the route |
|---|---|---|---|---|
| Dharamshala ISBT Bus Stand | 182 m | 94 m | 108 m | 70 m |
| Kangra | 278 m | 61 m | 46 m | 0 m |

| Check | Result |
|---|---|
| Before/after | `stations_compare.png` (ISBT: retaining wall and parapet replace the floating slab edge) |
| World validator | PASS: route points blocked 0, ledges 0, arrival zone Kangra (`world_validation_stations.md`) |
| Autopilot out of the ISBT (60 → 800 m) and into Kangra (17,300 → 18,150 m) | both PASS: impacts 0, stuck 0, off-route 0, console 0 (`route_station_exits.txt`) |
| Tests `run_all.sh --graphics` | 8/8, console 0 (`tests_graphics_stations.txt`) |
| Device | UNMEASURED |

## P1-09 — Night driving: headlights, cockpit, zone reflection probes, 2026-12-15

Branch `p1-09-bus-cockpit` (stacked on `p1-08-buildings`). Evidence: `production/qa/evidence/p1-09_2026-12-15/`. Editor only.

### Findings

- **Headlights lit nothing:** two real spot lights at intensity 10 (URP inverse-square: ≈ 0.04 at 15 m). An intensity
  sweep (10 / 40 / 120 / 300, cabin view at night) chose 150: a visible low-beam pool without over-exposing the road.
- **Night dashboard unreadable:** dial print at 0.6 emission, needles not emissive (shared cockpit material).
- **Gear display mirrored** (pre-existing since B2): the driver read "1D". `HRTCBusBuilder` aimed the TextMesh with
  `model.up`, but the FBX root is rotated ~90° about X. Found while capturing; checked with zoomed captures.
- Baked probes (2 stations) kept daylight brightness at night: `RenderSettings.reflectionIntensity` only scales the sky.

### What changed

| File | Change |
|---|---|
| `HRTCBusBuilder.cs`, scene (via `Tools/Graphics/P109Wire.cs`) | headlights 150 / 85 m / 60° (inner 32°); gear text aimed with the bus's real up, +Z away from the eye |
| `CockpitInstruments.cs` | dial print 1.5; speed and rpm needles glow orange at night; optional `dashFill` light follows the headlights |
| `HRTC_Cockpit.mat` | emission keyword on with black emission (no change by day; the needles' property blocks light them) |
| Scene | `DashFill`: point light 0.15 / 1.0 m above the dash, cool white, on with the headlights |
| `ZoneProbes.cs` (new) | 9 baked 64 px HDR probes every 2 km of route (464 KB), box 700 × 200 × 700 m, 60 m blend; used only by bus and road renderers (449), the other 5,030 keep the sky reflection |
| `DayNightWeather.cs` | `reflectionProbes` (all 11): intensity = baked × look reflection (day 1.00 → night 0.18) |
| `WeatherCabinTests.cs` | checks 13–15: gear text readable, headlights on and ≥ 100 at night, probes dim at night |

### Iterations

1. Dash fill 0.35 / 1.4 m washed the door pillar and curtain: reduced to 0.15 / 1.0 m.
2. Gear text: a 180° turn about its own axis gave an upside-down "1"; facing the eye gave a mirror; the fix was the up
   vector (three zoomed captures, `gear_display_fixed.png`).
3. **Probes on every renderer broke static batching:** worst-point batches +14 % Low, +15 % Medium, +25 % High
   (budget rule + 5 %; all three over their limits). Restricting probe use to bus and road renderers brought them back.

### Results (Editor)

| Profile | Worst-point batches: before P1-09 / first version / final | Average frame ms before → final |
|---|---|---|
| Low | 506 / 578 / **499** | 7.47 → 7.16 |
| Medium | 691 / 798 / **696** | 7.35 → 7.18 |
| High | 857 / 1,070 / **866** | 8.26 → 8.07 |
| Ultra | 2,792 / 3,249 / **2,870** | 14.15 → 13.71 |

Time × weather (3 views; before = P1-05):

| Condition | Profile | frame ms before (P1-05) | P1-09 v1 | P1-09 final | batches before → final |
|---|---|---|---|---|---|
| midday | Low | 4.63 | 4.37 | 4.20 | 516 → 470 |
| midday | High | 7.67 | 6.23 | 6.17 | 962 → 836 |
| night | Low | 4.23 | 5.13 | 3.90 | 484 → 441 |
| night | High | 7.77 | 6.20 | 6.00 | 900 → 780 |
| rain | Low | 5.03 | 4.30 | 4.27 | 523 → 477 |
| rain | High | 7.60 | 6.47 | 6.47 | 969 → 844 |

The +0.9 ms night Low reading of the first version did not repeat (3.90 ms final): Editor noise.

| Check | Result |
|---|---|
| Before/after | `compare_final.png` (day exterior, day cabin, night cabin, night exterior) |
| Weather cabin tests | 15/15 incl. the three new checks |
| Tests `run_all.sh --graphics` | 8/8, console 0 (`tests_graphics.txt`) |
| Console errors | 0 |
| Device | UNMEASURED (two per-pixel spot lights at night: check on a phone) |

### Open items

1. Clear-coat paint (URP Complex Lit) not done: heavier per pixel on phones; decide with a device measurement.
2. Probes are baked at the Editor's daytime light; a night bake or a tinted night set would be more accurate.
3. Saloon interior lights stay as before (dim blue at night, bright with the door open).

## P2-01 — Traffic vehicle models, 2026-12-15

Branch `p2-01-traffic-models`. Evidence: `production/qa/evidence/p2-01_2026-12-15/lineup_sheet.png`. Editor only.

| Item | Detail |
|---|---|
| Generator | `Tools/Blender/build_traffic_vehicles.py` (Blender 5.2, headless): original procedural geometry of generic Indian-road vehicle **types**, no copied models, brand shapes, logos or badges |
| Vehicles | Hatchback 3.7 m, Sedan/taxi 4.4 m, Utility 4.2 m, Tempo 3.8 m (open bed, yellow plate), Truck 7.8 m (wooden body, tarp), Bus 10 m, Motorbike 2.0 m with rider |
| Cost | LOD0 body 1.5–1.9 k tris + wheels (104 tris each); LOD1 0.5–0.7 k; culled below 1.2 % of screen height |
| Materials | `M_TrafficDetail` (64 px palette atlas, point filter) + 9 shared paint materials; `TrafficPaint` picks a weighted paint per vehicle type at spawn (no per-instance materials) |
| Prefabs | `TrafficPrefabBuilder` (`Tools/Graphics/P201Wire.cs`): oriented by the Front marker, BoxCollider from the Size marker, kinematic Rigidbody, `TrafficVehicle` (kind, length, cruise 30–45 km/h, curve caution, wheels), LODGroup, layer `Vehicles`, tag `TrafficVehicle`; meshes non-readable |
| Iterations | v1: sharp boxes, wheels buried in the bodies → 2-segment angle bevel, tyres flush with the body side |
| Not yet | Traffic is not in the Kangra scene (P2-02: spawner, budget caps, settings, autopilot/tests interplay). Rider is a simple blocky figure |

## P2-02 — Traffic on the Kangra route, 2026-12-15

Branch `p2-02-traffic`. Evidence: `production/qa/evidence/p2-02_2026-12-15/`. All checks in the **Unity Editor**.

### Findings

- `TrafficSpawner` / `TrafficVehicle` existed but were not in the scene, and read the player from `PassengerManager`
  (P3, not in the scene): no recycling around the player and no braking for the bus.
- **Spawn stacking bug** (regression test watched failing first): on a point-to-point route `Wrap` clamps, so every
  vehicle spawned behind the start landed on s = 0. Measured with the old spawner: bus and truck overlapping by 7.8 m at
  s = 3–4 m, inside the ISBT yard.

### What changed

| File | Change |
|---|---|
| `Scripts/Navigation/RouteTracker.cs` (new) | the player's route position (s, lateral, distance), split out of PassengerManager; on the bus |
| `TrafficSpawner.cs` | follows RouteTracker; traffic kept 250 m inside both route ends (out of the stations), turning round there; spawn spacing from vehicle lengths; density Off / Light / Normal (`SetDensity`), default Light on the Low profile, Normal otherwise, until the player chooses |
| `TrafficVehicle.cs` | RouteTracker for the bus ahead; turns round at the spawner's bounds |
| `GameSettingsPanel.cs` | "Traffic" row (session only, not saved) |
| Scene (`Tools/Graphics/P202Wire.cs`) | RouteTracker on the bus; "Traffic" object: 22 vehicles (per direction: 2 hatchbacks, 2 taxis, utility, tempo, 2 trucks, bus, 2 motorbikes) |
| `run_all.sh` | traffic set Off in every fresh Play Mode (deterministic suites); new `TrafficTests` suite |
| `TrafficTests.cs` (new, 8 checks) | no overlap at spawn; density levels; out of the stations; on the road; moves and keeps gaps; stops behind a stopped bus without moving it; Low default |

### Results (Editor)

| Check | Result |
|---|---|
| Traffic tests | 8/8: smallest spawn gap 6.1 m (was −7.8 m); Off 0 / Light 14 / Normal 22; s 282…1,162 m at start; 22/22 on the road; 28 km/h average, gaps kept; stops 3.7 m behind the bus, bus moved 0.19 m |
| Captures | `traffic_sheet.png` (trucks and motorbikes on the hairpin climb) |
| Cost, traffic Normal vs Off (8 views, same session) | main thread +0.20…+0.32 ms; worst-point batches Low +5.2 %, Medium +1.6 %, High +4.0 %, Ultra +3.9 %; triangles unchanged. Low is over the +5 % rule, so **Low defaults to Light** traffic |
| Tests `run_all.sh --graphics` | 9/9 incl. TrafficTests 8/8, console 0 (`tests_graphics.txt`) |
| Device | UNMEASURED |

### Open items

1. The bus hitting traffic: traffic is kinematic, so a collision stops the bus like a wall; damage/penalties and traffic
   reaction belong to the career/fines work.
2. Overtaking and junction behaviour (roadmap P2-02 approach) are not implemented: traffic follows the route lanes.
3. The full-route autopilot runs with traffic Off; a mixed-traffic route drive is a later test.

## P2-03 — People at bus stands and stops, 2026-12-15

Branch `p2-03-people`. Evidence: `production/qa/evidence/p2-03_2026-12-15/people_sheet.png`. All checks in the **Unity Editor**.

| Item | Detail |
|---|---|
| Figures | `Tools/Blender/build_people.py`: four original low-poly figure types (shirt and trousers; salwar-kameez with dupatta; elder in shawl and Himachali cap; school uniform with bag), 570–660 tris, separate limbs; shared traffic palette (9 people colours added) |
| Animation | `PersonFigure`: procedural limb swing when walking, weight shift and arm sway when standing; no Animator or clips; allocation-free |
| Crowd | `StandCrowd`: 5 people per stop inside its waiting area, 16 per station (4 pacing) on the open part of the real OSM yard within 30 m of the stand; never within the road half-width + 1 m (stops) / + 2 m (stations) of the route; no colliders; populated only within 220 m of the bus and pooled; Low profile shows half |
| Prefabs / scene | `PeoplePrefabBuilder` (`Tools/Graphics/P203Wire.cs`); "Crowds" object in the scene |
| Tests | `PeopleTests` 6/6: crowd present, 20 people at the starting stand, no colliders, nobody within 1 m of the carriageway (incl. station yards), walkers move, far stands emptied |
| Iterations | v1: 6 people stood ~3 m from the ISBT driving line (test 04 failed) → route clearance; v2: station people only from the yard outline, but the yard rays started at y = 0 under the 965 m yard (0 people) → yard height; v3: walkers' pacing line could cross the route → pace ±3 m around their own spot with both ends checked; v4: Kangra crowd thin across a large yard → gather within 30 m of the stand, 16 per station |
| Cost (traffic off, 8 views) | worst-point batches Low 498 → 498, Medium 694 → 693, High 866 → 867, Ultra 2,874 → 2,930 (+2 %, the ISBT view); frame time within drift |
| Tests `run_all.sh --graphics` | 10/10 incl. PeopleTests 6/6, console 0 (`tests_graphics.txt`) |
| Device | UNMEASURED |

Open: people do not board or alight yet (P3 passengers); no crowd at night variation; figures are blocky up close.

## P2-04 — World ambience, 2026-12-15

Branch `p2-04-ambience`. Evidence: `production/qa/evidence/p2-04_2026-12-15/`. Editor only.

| Item | Detail |
|---|---|
| Clips | `Tools/Audio/synth_ambience.py`: **generated placeholders** (no recordings, no third-party audio), seamless mono 22.05 kHz loops: birds (day), night insects, monsoon rain, bus-stand murmur (wordless babble), distant traffic, wind in pines; traffic horns (car, truck, bike) and an engine loop. Replace any file with a licensed recording of the same name |
| Imports | loops: forced mono, Vorbis 0.45, compressed in memory; one-shots: ADPCM, decompress on load. Estimated ~0.5 MB of audio memory (UNMEASURED on a device) |
| `AmbienceManager` | 2D beds cross-faded by the hour (birds ↔ insects), damped in rain, wind stronger higher up, distant traffic following the traffic density; rain bed driven by DayNightWeather; one 3D bazaar source at the nearest stop/station (stations louder); 4 pooled 3D engine voices on the nearest traffic, pitched by speed; a horn of the right type on every traffic vehicle; cabin view lowers outside ambience to 45 % with a 1.8 kHz low-pass. Allocation-free after start |
| Tests | `AmbienceTests` 8/8: all clips; birds 0.35 by day / 0 at night, insects the reverse; rain on in rain and off after, birds damped; bazaar 0.70 at the ISBT; distant traffic 0 when off; 22/22 vehicles with horns (attached lazily: the spawner starts after the manager); cabin muffles (0.35 → 0.16, 1.8 kHz); output reaches the AudioListener (peak RMS 0.0026 at 2 % volume, Editor mute lifted and restored) |
| Tests `run_all.sh --graphics` | 11/11 incl. AmbienceTests 8/8, console 0 (`tests_graphics.txt`) |
| Device | UNMEASURED |

Test isolation found by the gate: with ambience playing, `NavAudioTests` could no longer separate a navigation cue
from the background (floor 0.0007, cue 0.0020, cue-off 0.0024). The nav test now silences the AmbienceManager while it
measures and restores it (4/4 again, floor 0); the manager resumes its loops when re-enabled. The runner's
traffic-off command got a 120 s timeout (it once exceeded 30 s right after entering Play Mode).

Open: real recordings (licensed audio, the user's item); temple bells/river sound at mapped places (data-driven, later); reverb in the cabin.

## P3-01 — Passengers: waiting, boarding, alighting, fares, 2026-12-15

Branch `p3-01-passengers`. Evidence: `production/qa/evidence/p3-01_2026-12-15/boarding_sheet.png`. Editor only.

| Item | Detail |
|---|---|
| Integration | `PassengerManager` (existing: comfort from acceleration, alight-then-board exchange with the door open and the bus stopped inside a stop, fares, tips) added to the bus with a `DoorPoint` outside the front door (left side); the P2-03 figures became `Passenger_*` prefabs (Passenger drives PersonFigure: no Animator); every stop spawns them |
| Safety | `BusStop.SpawnWaiting` now picks spots clear of the driving line (shared `StandCrowd.ClearOfRoute`), on the ground, facing the road; skips a spawn when no spot is clear. Decorative crowds at plain stops are off (real waiting passengers replace them); stations keep theirs |
| Fares | ₹10 minimum + ₹2.2 per km, rounded to ₹5 — **APPROXIMATION**, not an official HRTC fare table (ISBT → Kangra, 18.1 km: ₹50) |
| Tests | `PassengerTests` 7/7: system wired (15 stops); waiting passengers clear of the road; nobody boards with the door shut; 3 board through the open door and pay (₹100–120); they reach the door in ~4.6 s and despawn; all 3 alight at their destination (tips ₹144–174 at full comfort); fare formula |
| Tests `run_all.sh --graphics` | first run: bus visual suite threw a NullReferenceException at entry and the run left 190 console errors (`tests_graphics.txt`); the suite alone: 32/32, 0 errors; full rerun: **12/12, console 0** (`tests_graphics_rerun.txt`). Not reproduced (the first run started right after a recompile); the runner now names the suite that leaves console errors, with the first message |
| Device | UNMEASURED |

Test notes: two first-run failures were test timing (the alighting wait returned before the exchange began; boarders
need up to ~8 s to walk to the door at 1.0 m/s), not product faults.

## P3-03 — Passenger card, driver hint, trip summary, 2026-12-15

Branch `p3-03-passenger-hud` (on P3-01). Evidence: `production/qa/evidence/p3-03_2026-12-15/panel_sheet.png`,
`panel_trip_summary.png` (game-view capture), `before_screen.png`. Editor only.

| Item | Detail |
|---|---|
| Card (top-right, under SETTINGS) | passengers aboard / 42, money (red when negative) with floating "+₹N ticket / tip" popups, comfort % and bar, next stop's waiting and getting-off counts |
| Driver hint (centre) | only what the navigation card and toasts do not already say: key/tap to open the doors, stop the bus, doors left open while leaving, Keep LEFT, boarding in progress |
| Trip summary | on the real `RouteArrival` trigger at Kangra: route, distance, time, stops served, passengers carried and delivered, fares, tips, comfort average/lowest; CONTINUE closes it and driving goes on. Trip counters live in `PassengerManager` (session only, **not saved**: no SaveData schema change) |
| Display only | the panel reads PassengerManager / GameManager / BusDoor and changes no game state |
| Tests | `run_all.sh --graphics` 13/13, console 0 (`tests_graphics.txt`); `PassengerPanelTests` 6/6 (card, hint at a stop, boarding count and fare popups, real arrival shows the summary, summary values, CONTINUE) |
| Cost (traffic off, 8 route points, with vs without the panel, same session) | worst-point batches Low 499 → 501, Medium 691 → 693, High 866 → 868, Ultra 2,992 → 2,934 (noise); mean main-thread CPU within ±0.03 ms. Within budget |
| Device | UNMEASURED |

Fixes during review: the hint first repeated the navigation card's stop messages (trimmed); a 0.96-alpha summary
looked see-through under linear-space blending (now opaque, lowered below the arrival toast).
Known gaps: UI strings are English-only and hard-coded like the rest of the project's UI (no localization system
exists yet); the summary's "Time" reads 0:00 when the bus is teleported (the timer starts when the bus first moves).

## P3-04 — Air brakes, fuel and coolant: simulation and gauges, 2026-12-16

Branch `p3-04-gauges`. Evidence: `production/qa/evidence/p3-04_2026-12-16/gauges_sheet.png` (cockpit before / after /
warning state; screen strip normal / warning), `warning_cluster_zoom.png`. Editor only.

| Item | Detail |
|---|---|
| Model | `VehicleSystemsModel` (plain class, unit-tested) driven by `BusSystems` on the bus. **All values APPROXIMATION** for a 12 m diesel coach, no manufacturer data |
| Air | compressor governed 7.2 → 8.1 bar (fill 6 → 8.1 bar in ~49 s at idle, faster with rpm); a full brake application uses 0.35 bar (release none), a door movement 0.08, parking-brake release 0.25, leak 0.002 bar/s; LOW AIR below 5.5 bar. **Low air does not weaken the brakes** (B3 physics untouched) |
| Fuel | 250 L tank, starts at 70 %; 2 L/h idle + up to 55 L/h at full load and rated rpm (50 km/h cruise ≈ 25 L/100 km); LOW FUEL below 10 %; an empty tank stops the engine and blocks restarting until fuel is added |
| Coolant | starts 60 °C; warms to 80 °C in ~3 min idling; thermostat 82–92 °C; idle settles ~84 °C, a 30-min full-load climb ~92 °C; OVERHEAT above 105 °C |
| Display | screen strip under the speed card (AIR / FUEL / TEMP bars, red at warnings, blue while cold); digital readout on the cockpit gear display with a second warning line; one toast per warning episode |
| Not done | levels are session only (saving them is a SaveData schema change: ask first); no refuelling at the P1-08 fuel stations yet; no needle gauges (no gauge geometry in the cockpit model) |
| Tests | `SystemsTests` 10/10 (6 model checks with fixed inputs, 4 live) |
| Cost (traffic off, 8 route points, with vs without, same session) | worst-point batches Low 500 → 503, Medium 696 → 699, High 868 → 871, Ultra 2,994 → 2,975; mean main-thread CPU −0.05 to +0.14 ms (mixed sign: within drift). Within budget |
| Device | UNMEASURED |

### P3-04 gate: traffic fix found on the way (P2-02 bug)

The first P3-04 gate failed TrafficTests 06 once (smallest same-lane gap 0.9 m at s≈265; three solo reruns passed with
4.0 m; `tests_graphics_run1_traffic_flake.txt`). Cause: at the end of its range a vehicle turned round into the other lane
at the same spot, even when another vehicle was already there. New regression check **TrafficTests 09** stages that turn
next to a vehicle; it was **watched failing** on the unfixed code (−0.2 m, the two overlapped), then `TrafficVehicle`
was changed to turn round only when the other lane is clear within following distance + 6 m and otherwise wait at the
end (out of the player's sight): 09 then measured 10.1 m, TrafficTests 9/9. Gate rerun: `tests_graphics.txt`.

## P4-02a — Shifts and the reverse-direction trip, 2026-12-16

Branch `p4-02-shifts`. Evidence: `production/qa/evidence/p4-02_2026-12-16/` (`reverse_start.png`, `reverse_gaggal_stop.png`,
`reverse_night_mist.png`, `tests_graphics.txt`). Editor only.

| Item | Detail |
|---|---|
| Shifts | `ShiftPlan`: the 9 career shifts of `design/gdd/career.md` §3.3 (direction, weather, hour, peak crowds, required level). Default plan = the original duty, so an unset plan changes nothing |
| Reverse trip | `RouteDirector` (runs before the route is read; play-time only, the scene asset is not modified). OSM tags two route ways `oneway=yes` (44099899 Bus Stand Road at the ISBT exit, 36 m; 1225340552 into Kangra stand, 79 m). Decision with the user: the reverse trip uses the longest stretch avoiding them, forward 306–18,138 m, reversed: **17,832 m**, from just outside Kangra stand to the start of Bus Stand Road ("Dharamshala ISBT (approach)"). Nothing invented |
| Stops | 12 stops on the kept stretch are mirrored to the left of the new direction at the same OSM node location (**DERIVED** placement); ISBT stand, stop 02 and Kangra stand are outside the stretch and switched off. The stop signs and stand crowds stay where they are (real side) |
| Follows automatically | navigation (manoeuvres, next stop, destination), traffic lanes, stop order, fares, arrival zone |
| Not done | shift selection screen (P4-02b), peak-hour crowd scaling, schedules |
| Tests | `ShiftTests` 10/10 (reloads the scene with the reverse night-mist shift, then with the default plan) |
| Cost | none on the default drive (the director only acts when a shift asks for it); no graphics change, so no perf pass |
| Device | UNMEASURED |

### P4-02b — Shift selection panel, 2026-12-16

Evidence: `shifts_career_tab.png`, `shifts_free_tab.png`, `shifts_button.png`, `tests_graphics_p402b.txt` (same folder). Editor only.

| Item | Detail |
|---|---|
| Panel | `ShiftSelectPanel`: SHIFTS button top right (left of SETTINGS; J in the Editor) opens the 9 shifts. Career tab: shifts above the driver's level show "Level N" and cannot be chosen; Free drive tab: all open, no XP (GDD §3.1). Choosing restarts the drive with that plan (scene reload). Pauses while open |
| Peak hour | `RouteDirector`: waiting passengers per stop ×1.5 on peak shifts (APPROXIMATION) |
| Known gaps | career level reads 1 until P4-03 saves progress; English-only hard-coded strings and no gamepad navigation, like the other in-game panels (no localization or gamepad UI system yet) |
| Tests | `ShiftTests` 14/14 (11–14: locks at level 1, a locked shift is refused, free drive opens all, a real choice reloads as reverse + free drive + peak crowds, unpaused) |
| Cost | one more overlay canvas, panel hidden while driving; no graphics change, no perf pass |

## P4-03 — Career progress: XP, levels, reputation, achievements, saved, 2026-12-16

Branch `p4-03-career-progress`. Evidence: `production/qa/evidence/p4-03_2026-12-16/` (`shifts_level3.png`, `tests_graphics.txt`). Editor only.

| Item | Detail |
|---|---|
| Formulas | `CareerModel`: design/gdd/career.md §4 as pure functions with a `CareerConfig` of tuning values (APPROXIMATION). Score = 0.35 comfort + 0.30 safety (−25 per collision) + 0.25 stops served + 0.10 lawfulness (−2 per second above limit + 10 km/h); stars at 40/60/75/90; XP = score × condition multiplier (cap 1.6), minimum 25; levels at 150/400/750/1150 XP; bonus ₹5 per point × pay rate by level; reputation += 0.25 × (score − 60) |
| Recording | `TripRecorder`: fined crashes (new `GameManager.OnCrash`, cooldown respected) and reset-to-road presses count as collisions; speeding time uses the OSM posted limit (none counted where OSM has no maxspeed). Scores on `RouteArrival`; career drives pay the bonus, add XP/reputation/best score/achievements and save. Free drive: score only. Level-up toast |
| Reputation in play | waiting passengers per stop × 0.8–1.2 by reputation in career drives (GDD §3.4) |
| Save (approved schema change) | added `careerXp`, `reputation`, `tripsCompleted`, `bestScores`, `achievements`; a save without them loads with the defaults and keeps everything else (test 10). Each save first copies the previous good save to a backup key; a damaged save loads the backup (test 12); out-of-range values are clamped (test 13) |
| Fixed during review | the trip summary (order 520) covered the SHIFTS panel after arriving; the panel is now order 530 |
| Pacing check | simulated: 13 trips at score 85 over the unlocked shifts reach level 5 (GDD: about 12) |
| Not done | score/stars on the trip summary (P4-04); achievements screen (P6-01) |
| Tests | `CareerTests` 15/15 (snapshot and restore the Editor's real save) |
| Cost | no rendering change; per-frame cost is one speed comparison |
| Device | UNMEASURED |

## P4-04 — Trip results screen, 2026-12-16

Branch `p4-04-trip-results`. Evidence: `production/qa/evidence/p4-04_2026-12-16/` (`results_career_levelup.png`, `results_free_drive.png`, `results_next_shift.png`, `tests_graphics.txt`). Editor only.

| Item | Detail |
|---|---|
| Layout | the trip summary (order 520) widens to 1640 × 680 (1920 × 1080 reference) with two columns: the P3-03 trip facts on the left, results on the right. Stars are a procedural sprite (no font glyph or third-party asset) |
| Results | from `TripRecorder.OnTripScored`: stars, score / 100, comfort / safety / stops / speed-limit parts. Career: XP earned (with the shift multiplier when above 1), completion bonus, reputation before → after with its word, level and title, XP bar inside the level, XP to the next level; banner lines for level-up, first or new best score on the shift (`TripResult.bestBefore`, not saved), new achievements by name. Free drive: score only, with a note that the career is unchanged |
| Buttons | CONTINUE closes the summary (unchanged); NEXT SHIFT opens the SHIFTS panel (order 530, above the summary) |
| Save | no schema change; display only |
| Captures | taken by teleporting the bus into the Kangra arrival zone, so time reads 0 min 00 s and stops 0 of 13; the money figure (−₹65,758) is the Editor save's earlier crash fines |
| Test hygiene fixed | `PassengerPanelTests` drove a scored career arrival and saved it to the Editor's real save each gate run (P4-03 side effect); it now snapshots and restores the save. `ShiftTests` pins level 1 for its lock checks. Restoring after a capture run: the Editor save was set back to 431 XP, 5 trips, reputation 58 and the money before the bonus; best scores and achievements earned in earlier test runs could not be recovered and were cleared. `ResultsCapture.Arrive` now refuses to run without a snapshot |
| Traffic fix (found by this gate) | TrafficTests 06 measured a 0.8 m gap (a motorbike closing on a sedan at s≈250): braking is capped at 7 m/s² and nothing else kept vehicles apart. `TrafficVehicle` now slows to a speed it can stop from at 5 m/s² before the following distance, and never advances closer than 1.5 m bumper to bumper (then matches the leader's speed). New regression test 10 (a bike at 72 km/h 20 m behind a stopped car) failed before the fix (−32.8 m: drove through) and passes after (1.5 m). `Place` takes an optional start speed. Average traffic speed in test 06 was 25 km/h in this run (29 before), above the test's 10 km/h floor |
| Gate save guard | `run_all.sh` snapshots the Editor's save before the Play suites, reports `SAVE CHANGED after <suite>` when a suite leaves career values changed (counted as a failure), and restores the snapshot at the end. Added because the career part of the save grew during a gate although each arrival suite, run alone, left it unchanged. Its first run named the two suites: navigation tests (check 7 drives to the end of the route: +60 XP, 1 trip) and shift tests (check 08, the reverse arrival: +117 XP, 1 trip). Both now snapshot and restore the save themselves |
| Tests | `TripResultsTests` 10/10 (snapshot and restore the save); `TrafficTests` 10/10. Full gate `run_all.sh --graphics`: 17 suites, 0 failing, console errors 0, no `SAVE CHANGED` line (`tests_graphics.txt`). Editor only |
| Cost | UI built once; refreshed only on arrival. No rendering change. Traffic: one square root per vehicle per physics step |
| Device | UNMEASURED |

## P5-01 — Bus paint: built-in schemes and player paints, 2026-12-17

Editor only (Unity 6000.0.85f2, Android build target). No phone measurement.

| Item | Result |
|------|--------|
| Finding | The bus body is one 2048² atlas (`HRTC_Body_Albedo`) on all three LODs and the door leaf; the `Paint`/`LiveryBlue`/`LiveryRed` materials are not on the model. The livery's teal paint is the 140–170° hue band (measured hue histogram of the atlas) |
| Built-in schemes | `PaintSchemes`: Monsoon blue 212°, Hill maroon 352° (value ×0.8), Saffron 30° (saturation ×1.4). Only the teal band is recoloured (weight fades over ±17–25° hue and saturation 0.08–0.18); white panels, lettering, lamps, chrome stay. Project-owned derived textures, baked offline by `LiveryBaker` (17.7 % of atlas pixels changed). The baked atlas keeps the baseline atlas's lettering unchanged |
| Cost | Each baked paint: ASTC 6×6 2048² with mips, **2.38 MB** (measured, `Profiler.GetRuntimeMemorySizeLong`, Android target in Editor); APK ≈ +7.1 MB for three (within + 10 MB per change). Loaded from Resources only when chosen, one at a time, previous one unloaded; factory paint uses the original material (no extra cost). All body slots share one material instance |
| Player paints | PNG/JPG in `persistentDataPath/Liveries` (app-private, no storage permission), listed by name, loaded only when chosen: ≤ 24 MB file, square 1024 or 2048, else refused with the reason and the factory paint stays. Compressed at load (`Texture2D.Compress`: ETC2_RGBA8 in the Editor with the Android target, ≈ 5.3 MB with mips), CPU copy dropped. Runtime format on a phone UNMEASURED |
| Template | GARAGE → PAINT → Template writes the body atlas as `_template_HRTC_Body.png` into the paint folder (GPU readback; mean difference to the source 0.5/255) |
| Save | Uses the existing `selectedLivery` field: no save format change. A missing index falls back to the factory paint |
| Captures | `paint_<n>_<scheme>_front/side.png` for the four paints, same poses; `garage_paint_row.png` |
| Tests | `PaintTests` 14/14. Full gate `run_all.sh --graphics`: 18 suites, 0 failing, console errors 0, no `SAVE CHANGED` (`tests_graphics.txt`) |
| Device | UNMEASURED |


## P5-02 — Built-in vehicle profiles: Hill Midi and Hill Ordinary, 2026-12-17

Editor only (Unity 6000.0.85f2, Android build target). No phone measurement.

| Item | Result |
|------|--------|
| Models | `Tools/Blender/build_hill_buses.py` (procedural, CC0, original): front-engine Indian body-builder proportions, two-piece raked windscreen, destination board, rabbit-ear mirrors, sliding-window band with pillars, rub rails, mud flaps; 2x2 seats, driver area with engine hump, grab rails. No brand shapes, logos, lettering or operator liveries (cream / forest green with a saffron line; white / sky / navy) |
| Values | Hill Midi 9.0 × 2.45 m, 8.6 t, wheelbase 4.6 m, 0.48 m wheels, 32 seats, 1 door. Hill Ordinary 11.0 × 2.55 m, 11.8 t, wheelbase 5.6 m, 0.52 m wheels, 50 seats, front + rear doors, roof carrier, ladder. APPROXIMATION of each class, not of a make |
| Budget | LOD0 7,174 / 8,200 triangles; LOD1 exterior only; LOD2 textured block. 1024×512 livery per bus, embedded in the GLB (loaded uncompressed by the mod loader, ≈ 2.8 MB with mips, only for the bus being driven). Packages 0.93 MB each in `Resources/BuiltInVehicles` (APK ≈ + 1.9 MB) |
| Install | `ModRegistry.EnsureBuiltIns` at start: the normal validated import into the Mods folder, flagged built-in with a content hash; 54 ms first install, 2–3 ms when current. Built-ins cannot be removed and their ids are reserved |
| Loader changes | Optional `seats` in `vehicle.json` sets the passenger capacity (missing = 42); boarding can no longer go negative after switching to a smaller bus while full. Model width check: up to the body width + 1.0 m (exterior mirrors); it refused the midi's 3.39 m mirror span before |
| Captures | `bus_<id>_front/rear.png` for the HRTC bus and both new buses, same poses; `bus_<id>_cabin.png` (driver view after moving the wheel down and forward) |
| Tests | `BuiltInBusTests` 13/13: install and reinstall, physics and seats from `vehicle.json`, LODs, lamps and doors, 1 km of the Kangra route at 40 km/h for each bus (no airborne frames, max roll 4.7°), HRTC values restored, protection, garage list. Full gate (`tests_graphics.txt`): 19 suites, 18 passing, console errors 0, save restored; the failure was this suite's stop check measuring after automatic reverse had engaged (holding the brake at a standstill selects reverse after 0.45 s). The check now records the lowest speed while braking (0.1 km/h); rerun 13/13 (`builtin_bus_tests_rerun.txt`). Editor only |
| Noted, not changed | Every bus, the HRTC included, stops from 40 km/h in about 1 s and 6 m (≈ 11 m/s²), harder than a real bus; brake tuning belongs with P5-04 drivetrain variants |
| Device | UNMEASURED |

## P5-03 — Maintenance, wear and damage, 2026-12-17

Scope approved by the user: body damage plus wear on brakes, tyres and engine, saved per bus, repair costs only.
Design: `design/gdd/maintenance.md`. All wear rates, effect floors and prices are APPROXIMATION (tuning knobs, to be
checked in playtests).

| Item | Result |
|------|--------|
| Save schema | `SaveData.conditions`: one record per vehicle id (brakes, tyres, engine 0–100 %, damage 0–100, km). Approved schema change. Old saves load as new buses; out-of-range values clamped |
| Driving effects | `BusCondition` (added by `VehicleHost`): brake torque × 0.55–1, tyre friction stiffness × 0.70–1, engine torque × 0.75–1 (`BusController.brakeFactor` / `engineFactor`). Wear by distance, braking, cornering and over-revving; standstill and teleports excluded. Warnings at 30 % and 15 % |
| Save reload | Found by the tests: after `SaveData.Load` the bus kept a stale record object while the garage repaired the saved one. `BusCondition.Current` now re-binds when the save instance changes |
| Garage | SERVICE panel per selected vehicle: each part with its state and price, Repair per part, Service all; the bus must be stopped. `service_panel.png` (worn HRTC bus: brakes 24 % "service soon", ₹6,960 full service). The panel is opaque: at 0.98 alpha the details text showed through |
| Partial braking | `BusInput.mBrakeAmount` (0–1) for tests and analogue pedals; keyboard braking unchanged |
| Tests | `ConditionTests` 15/15 (formulas, effect floors, prices, real driving wear on the Kangra route, standstill and teleport, hard vs gentle braking, per-bus records across a switch and a save / load, crash damage, SERVICE repair and full service with exact charges, old and damaged saves, warnings). Editor only. Full gate (`tests_graphics.txt`): 20 suites, 19 passing; nav audio 02 failed because the background floor was 0.0026 (cue 0.00157, same level as always). Rerun alone twice: 4/4 both times, floor 0 (`nav_audio_rerun.txt`). The failure depends on leftover sound from the run order, not on this change |
| Not measured | Device performance (one `FixedUpdate` per bus, no allocations by design: UNMEASURED on a phone); wear rates against real trips (playtest) |

## P5-04 — Engine, gearbox and brakes per bus, 2026-12-17

Scope approved by the user: per-bus data (no manual gearbox) and every bus braking at about 6.5 m/s². Design:
`design/gdd/powertrain.md`. All values are APPROXIMATION of each bus class; Editor only.

| Item | Result |
|------|--------|
| Format | Optional `powertrain` block in `vehicle.json` (engine torque curve, idle / max rpm, exhaust brake, 4–8 speed automatic, final drive, shift time, retarder, service brakes, governor). Every value validated; fields left out keep the HRTC values; a mod without the block drives as before. `Docs/VEHICLE_MOD_FORMAT.md` |
| Apply / restore | `VehicleHost` applies the block through `BusController.SetPowertrain` (gearbox reset to 1st) and restores the HRTC powertrain when the HRTC bus is selected again |
| Built-in buses | Hill Midi 640 Nm, 5-speed, final drive 6.2, exhaust brake; Hill Ordinary 820 Nm, 5-speed, final drive 6.2, exhaust brake; packages rebuilt by `Tools/Blender/build_hill_buses.py` |
| Brakes | HRTC `brakeTorque` 26,000 → 17,200 Nm (scene and code default; this is Stage 2 of the B3 calibration plan). Full pedal 40 → 5 km/h on the flat after a powered run-up: HRTC 6.49, midi 6.24, ordinary 6.31 m/s² (was about 9.1 for the HRTC) |
| Tuning found by the tests | First midi data (600 Nm, final drive 6.8) was slower 0–40 km/h than the ordinary bus (10.2 s vs 9.7 s): three gear changes before 40 km/h. Final drive 6.2 and 640 Nm: 8.3 s vs 9.7 s |
| Performance on the route | 0–40 km/h on the flat: HRTC 6.5 s, midi 8.3 s, ordinary 9.7 s; top on a 700 m flat: 82 / 77 / 75 km/h; steepest 300 m (5.3 %) from a standstill: all climb it, slowest point 38 / 30 / 24 km/h |
| Garage | Details show the engine line, e.g. "640 Nm · 5-speed automatic · exhaust brake" (`garage_midi.png`, `garage_ordinary.png`, `garage_hrtc.png`) |
| Tests | `PowertrainTests` 9/9 (`powertrain_tests.txt`). Full gate (`tests_graphics.txt`): 17 suites passed, coach physics 29/29 with the new brakes among them; the last 4 did not start because the Editor (open 14 days, low memory) stalled entering Play Mode. After a Unity restart they ran (`tests_graphics_rerun.txt`): paint 14/14, built-in bus 13/13, condition 15/15, powertrain 9/9, console errors 0 |
| Open, not from this task | The minimap draws over the garage panel (also in the P5-03 capture). Remove is shown for built-in buses but disabled (no effect) |
| Not measured | Device performance; feel of the new braking in a playtest |

## P5-05 — Additional Kangra routes (PARTIAL, parked), 2026-12-18

Scope approved by the user: Dharamshala ISBT ↔ Fatehpur and ISBT ↔ Gharoh in the SHIFTS panel, XP scaled by route
length (`design/gdd/routes.md`). After the world work below the user chose to **park** the routes: code, data and tests
are merged, the shifts are not shown. Editor only.

| Item | Result |
|------|--------|
| Route data | `Bharat Bus/Routes/Build Route Variants` (`RouteVariantBuilder`, a partial of `OSMImporter` reusing its projection, graph and curve code): 4 variants in `Resources/Routes` (≈ 0.2 MB each). REAL_DATA OSM ways (23 / 26 / 6 / 6) and OSM stops (21 / 21 / 6 / 6), one-way ways respected (the return trips are their own paths), 100 % of points on a road surface |
| Runtime | `ShiftPlan.routeId`; `RouteDirector.ApplyVariant` swaps route, stops (copies of a scene stop on the left at the OSM positions), bus start, arrival zone and navigation junctions at play time; the scene asset is unchanged. `CareerModel.LengthFactor` (clamp(L / 18.2 km, 0.4, 1)); the main route keeps factor 1 |
| Tests | `RouteTests` 10/10 (`route_tests.txt`): data, each shift loads its route, XP factor, default plan unchanged. Found by the tests: at Sheela Chowk the return route makes a short out-and-back on OSM link roads, and a stop placed by one segment's direction ended up on the right; stops now use the road direction over ±8 m and move along the route (≤ 30 m) to the left side. Full gate (`tests_graphics.txt`): 22 suites, 21 passing, the route suite failing on exactly that stop before the fix; console errors 0 |
| Validation | `Docs/ROUTE_VALIDATION.md` (the main route's checks): all 4 FAIL on the world beside the new roads: buildings on the carriageway (26–89 points), junction ledges (1–7 sites, worst 2.0 m), terrain above road edges (22–27 sites) |
| Drive | Autopilot (`RouteDrive`): Gharoh outbound stopped at 130 m (sharp right out of the ISBT, impact); return reached 6.0 of 6.2 km with 5 impacts, stuck at the ISBT entry (`drive_gharoh_*.txt`) |
| World fixes tried | (1) M0b junction + shoulder passes with the corridor widened to the new routes: main route validation went from PASS to FAIL (10 ledges, Kangra stand): rolled back. (2) Same, limited to the ledge sites with the main route's roads frozen: the new routes' ledges did not improve: rolled back. (3) Buildings pushed / removed off the carriageways and terrain capped under the roads: the checks improved (blocked 0, edges PASS) but the captures show damage: thin wall slabs left of pushed buildings (`fatehpur_1484m_building_after.png`) and a trench beside the Gharoh road (`gharoh_2591m_edge_after.png`, before/after from the same camera): **rejected and rolled back**. The world in this commit is the original (main route validation PASS, unchanged) |
| Tools kept | `RoadTerrainConformity.RunExtraRoutes / RunExtraRoutesLight / RunExtraRoutesAtSites` and `RouteVariantValidator.ConformVariantRoutes / ConformLedgeSites / RemoveBuildingsOnRoutes` (Editor, not run by any build step; results above) |
| Not measured | Device anything; the new routes are not playable |

## P6-01 — Title menu, pause menu and first-run tips, 2026-12-18

Scope approved by the user: title overlay in the Kangra scene (no second scene), first-run tips, pause menu with
Resume / Restart duty / Settings / Menu (`design/gdd/menus.md`). Editor only.

| Item | Result |
|------|--------|
| Title | `TitleMenu` (canvas 540): first load of a session and after Menu; game paused, HUD canvases below 500 hidden, `BusCamera` off and the camera orbiting the bus at 6 °/s in unscaled time. Drive / Career shifts / Free drive / Garage / Settings / Quit; the title hides while a panel is open and comes back. Shows level, money, next duty and the data credits. `title.png` |
| Pause | `PauseMenu` rewritten code-built (the old serialized version was not in the scene): II button left of SHIFTS, Esc / P; Resume, Restart duty (no title), Settings (returns to pause), Menu (title). Ignored while the title or a panel already pauses. Android background → pause. `pause.png` |
| Tips | `FirstRunTips`: six cards (steering, pedals / reverse, doors and stops, indicators / horn / lights, navigation, garage and shifts), checked against the real bindings (`BusInput`) and the boarding rule (doors fully open, < 1 km/h). Once per device (PlayerPrefs `bharatbus_tips_seen_v1`, no SaveData change); Settings → Show tips again. `tips.png` |
| Automation | `run_all.sh` calls `TitleMenu.Dismiss()` with traffic off before each suite, so suites start in the drive as before |
| Tests | `MenuTests` 14/14. Full gate (`tests_graphics.txt`): 23 suites, 21 passing. Navigation map jitter (1 oscillation in 5.7 min) did not repeat: 30/30 twice alone (`nav_rerun.txt`). Nav audio 02 failed 3 times in a row with a raised floor (0.0037): the title now holds the scene paused at start, so the bus's engine start-up ran after `Dismiss()` and was still sounding when the test measured silence. The game behaviour is right (the engine starts when the player presses Drive); `run_all.sh` now waits 8 s after `Dismiss()`, and nav audio then passed 4/4 twice (floor 0) |
| Open, not from this task | The minimap is not dimmed by the pause shade and draws over the garage panel (also in the P5-03 capture) |
| Not measured | Device: touch size and safe area on a real phone; title camera cost (one camera, no extra render) |

## P6-05 — Text size, touch button size, keyboard remapping, 2026-12-18

Scope chosen by the user (colour-safe HUD not chosen); `design/gdd/accessibility.md`. All three are per-device
preferences in `PlayerPrefs`; `SaveData` is unchanged. Editor only.

| Item | Result |
|------|--------|
| Text size | Settings → Text size 100 / 125 / 150 %: `UiScale` divides every screen-space canvas scaler's reference resolution (fonts, buttons, offsets grow; panels anchored to screen fractions stay put), re-applied on scene load and once a second for canvases built later. Tight texts (headings, settings arrows, garage buttons and details, the pause note, the credits line, tip bodies as a last resort) use best fit and shrink to their box |
| HUD layout | At 125 / 150 % the top-right buttons (GARAGE, II, SHIFTS, SETTINGS) keep their 100 % size and place; the navigation card is capped at 125 % and slides left just enough to clear them, never over the speed block. GARAGE moved from the top centre, where it covered the navigation card at every size (also visible in the P5-03 capture), into the top-right row |
| Touch buttons | Settings → Touch buttons 100 / 125 / 150 % scales only the touch-controls canvas (`MobileUI`). The speed / gear block is part of that canvas in the scene, so it follows the touch size, not the text size |
| Keyboard keys | Settings → Keyboard keys: 20 actions (`KeyBindings`, used by `BusInput`, garage, shifts, settings, wipers, time of day); pick and press, Escape cancels, a used key swaps between the two actions, Reset to defaults. Arrows, Escape and F2 / F3 stay fixed. Game keys are ignored while the panel is open. The tips show the current keys |
| Captures | HUD at 100 / 125 / 150 % (`hud_1_*.png`, `hud_125_*.png`, `hud_15_*.png`) and settings at 150 % (`settings_150_*.png`), at 16:9 (1280×720, `_169`) and 21:9 (1680×720, `_219`); the Game view size is set by `Tools/Graphics/GameViewSize.cs` |
| Tests | `AccessibilityTests` 9/9 at both 16:9 and 21:9: scales reach the right canvases, persist across a reload; no text overflows at 150 % on HUD, settings, keys, pause, title, the 6 tips, shifts and garage; rebind, swap, fixed keys refused, persistence, tips text, panel pick / cancel / reset. Found and fixed by the 16:9 run: 6 texts that wrapped past their box |
| Gate | `tests_graphics.txt`: 24 suites, all passing, but 336 console errors after the built-in bus suite: `NavigationMapView` heading NaN. Cause (older bug, more likely now that the game pauses more): with the game paused (frame time 0) and the map heading settled exactly on the bus heading, `Mathf.SmoothDampAngle` returns a NaN velocity (0 / 0) and the heading stayed NaN. Fixed: `NavigationMapView.SmoothHeading` uses real time with a floor and recovers from NaN; regression check MenuTests 15 (the raw call gives NaN, the helper does not). Reruns (`map_nan_fix_rerun.txt`): navigation 30/30, built-in bus 13/13, menu 15/15, console errors 0 |
| Not measured | Phones: real touch sizes, safe areas and notches; readability at arm's length |

## Living traffic step 1 — real vehicle models, lights, overtaking, 2026-12-19

Brief: living Indian traffic on the existing roads (step 1: main route). Details: `Docs/LIVING_TRAFFIC_ARCHITECTURE.md`,
`VEHICLE_ASSET_CATALOG.md`, `VEHICLE_LICENSE_REGISTER.md`, `INDIAN_TRAFFIC_RULES.md`, `TRAFFIC_PERFORMANCE_REPORT.md`,
`TRAFFIC_QA_REPORT.md`. Editor only; no phone test.

| Item | Result |
|---|---|
| Models | 16 CC0 tevy vehicles (sha256-verified, originals in `ThirdParty/tevy`), converted in Blender (KTX2 decoded with basisu, palette atlas, lamps, indicators, riders, 3 LODs); 12 types in the traffic mix |
| Behaviour | per-class acceleration / braking; brake lights, indicators, headlights (night, rain, mist); front-wheel / fork steering and two-wheeler lean; overtaking on the right when safe |
| Performance | 24 vehicles at Normal: worst +4.3 % batches, +0.8 % triangles over traffic Off (Editor; budget +5 %) after three reductions (`TRAFFIC_PERFORMANCE_REPORT.md`) |
| Tests | LivingTrafficTests 11/11 (three runs), TrafficTests 10/10; gate 22/25 with the three failures explained in `TRAFFIC_QA_REPORT.md` |
| Captures | `lineup_*.png` (all 16), `demo_day_8000_2.png` / `_3.png` (traffic passing the bus on a hairpin), night frames weak (headlights faint) |
