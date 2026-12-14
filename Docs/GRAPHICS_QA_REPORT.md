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
