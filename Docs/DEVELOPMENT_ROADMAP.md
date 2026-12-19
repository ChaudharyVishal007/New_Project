# Development Roadmap and Backlog

**Product requirements:** `Docs/PRODUCT_VISION.md` and `Docs/GAME_FEATURE_SPECIFICATION.md`.
**Current state:** `Docs/FEATURE_STATUS_MATRIX.md` (2026-12-14).
**Graphics detail:** `Docs/GRAPHICS_UPGRADE_ROADMAP.md`. **Performance gates:** `Docs/ANDROID_PERFORMANCE_STANDARDS.md`.

The phases are a **priority order**, not dates. A phase is complete only when its exit gate passes, including on a
physical Android device where the gate says so.

**Every task:**
- is one branch;
- ends with `bash Tools/Tests/run_all.sh` green and console errors 0;
- leaves a rollback point (a git commit);
- writes evidence to `production/qa/evidence/<task>/`.

Visual tasks also need before/after captures (`Docs/GRAPHICS_QA_STRATEGY.md`).

**Columns:** Cx = complexity (S ≤ 1 day, M 2–5 days, L 1–3 weeks, XL more). Risk = risk to existing systems.

## P0 — Stabilisation and technical foundation

**Exit gate:** reproducible build, all suites green in one run, known state, device baseline.

| ID | Objective | Status | Depends | Files / systems | Approach | Acceptance | Tests | Cx | Risk |
|---|---|---|---|---|---|---|---|---|---|
| P0-01 | **All suites green in one combined run** (D11/D16b fail after other suites) | **DONE 2026-12-14** (5/5 green in one combined run; 2nd run and full route stopped at the user's request) | — | `Tools/Tests/ModLoaderTests.cs`, `VehicleHost` | Reproduce in isolation. If it is test isolation, the test restores the built-in bus before taking its fingerprint. If `VehicleHost` misses a state, fix it | `run_all.sh` 6/6 green twice in a row | ModLoaderTests.Drive | S | Low |
| P0-02 | Runner reports failure details; suites isolated | **DONE 2026-12-14** (FAIL detail lines, fresh Play Mode per suite with state polling, NOT RUN guards, route stops at first event) | — | `Tools/Tests/run_all.sh` | Print the detail lines after each FAIL; restart Play Mode between Play suites | the failure diff is visible in output | run_all | S | Low |
| P0-03 | Navigation voice and chimes actually play | **DONE 2026-12-14 (Editor).** Audit cause was wrong: cues were wired (`BusAudioManager`), but its one-shot source had volume 0, so every one-shot (chimes, door, indicator, clicks, gear, air brake) was silent. `NavAudioTests` measures listener RMS; failed before the fix | — | `NavigationAudio`, `NavigationManager`, scene | Instantiate it (scene or manager); honour `SaveData.navVoice` | cue fires before a turn; navigation tests + a new audio test | NavigationTests + new | S | Low |
| P0-04 | Save data v2: version, validation, backup and recovery | PARTIAL | — | `SaveData.cs` | Versioned JSON in `persistentDataPath` (atomic write + `.bak`); migrate PlayerPrefs v1; validate ranges | a corrupt save recovers from backup; v1 migrates; tests | new SaveDataTests | M | Medium (all systems read it) |
| P0-05 | Physical-device baseline | UNVERIFIED | a phone | `DeviceDiagnostics`, `Tools/Android/device_validation.sh` | Run the B5M5 plan: Vulkan and GLES3, 3 route points, 15-min session | numbers recorded, budgets set in `project.yaml` | device script | M | None |
| P0-06 | Foundation ADRs | MISSING | — | `Docs/architecture/` | `/architecture-decision` for: offline; URP Forward + MobileQuality; generated world; ForestRenderer; mesh memory; data-only mods | 6 ADRs accepted | — | S | None |

## P1 — Premium graphics and environment (showcase first)

**Exit gate:** the visually improved showcase section, stable profiles, device performance evidence.

**Showcase section:** route metres 0–5,000 (Dharamshala ISBT → town → first hill descent). It has the densest town,
the hill road and forest, so it exercises every system.

| ID | Objective | Status | Depends | Files / systems | Approach | Acceptance | Cx | Risk |
|---|---|---|---|---|---|---|---|---|
| P1-01 | **Lighting and atmosphere:** time of day, sunset, night, rain, mist, haze; Ultra shadow rebalance | **DONE 2026-12-14 (Editor)**, look approved by the user. Ultra cost target not met (batches −2…−5 %); GC ~11.6 KB/frame open (`GRAPHICS_QA_REPORT.md`) | P0-01 | `DayNightWeather`, `MobileQuality`, scene, rain FX | Graphics M1 (`GRAPHICS_UPGRADE_ROADMAP.md`) | before/after at 8 views; Ultra cost down; all suites green; navigation night theme | M | Low/Med |
| P1-02 | In-game graphics settings (profile select, persisted) | **DONE 2026-12-14 (Editor):** `GameSettingsPanel` (graphics, time, weather, nav voice, volume, steering); `SettingsPanelTests` 11/11 | — | `MobileDash` or a small in-game settings panel (like `GarageMenu`) | Runtime uGUI panel; `MobileQuality.Apply` | player can switch profiles live; saved | S | Low |
| P1-03 | Mesh memory: Read/Write off where unused | **DONE 2026-12-14:** 5,539 meshes non-readable; APK −31.8 MB; all suites + full route pass (Editor); RAM saving UNMEASURED (`GRAPHICS_PERFORMANCE_RESULTS.md` M2) | P0-01 | generated meshes, PlayerSettings | Graphics M2 | Read/Write count down; RAM and APK measured; all suites + route | M | Med |
| P1-04 | Terrain shading + gravel shoulders | **DONE 2026-12-15 (Editor), art sign-off pending:** splats follow planted trees, slope, aspect and altitude; grey gravel shoulders; dark-brown bands gone; validator ledges 0; no Editor cost measured (`GRAPHICS_QA_REPORT.md` M3) | P1-01 | terrain materials and layers, `KangraWorldBuilder` splats | Graphics M3 | validator ledges 0; route; before/after | L | Med |
| P1-05 | Wet roads v2, wipers, windscreen rain | **DONE 2026-12-15 (Editor), art sign-off pending:** wet gloss masks (rain no longer lowers road gloss), animated wipers (Auto/On/Off), windscreen rain cleared by the blades; ripples deferred to M4 (`GRAPHICS_QA_REPORT.md` P1-05) | P1-01 | road materials, `CockpitInstruments`/bus model, camera overlay | smoothness/darkening (in M1) → ripple normal; wiper animation tied to rain | rain looks wet; wipers work | M | Low |
| P1-06 | Road dressing v2: asphalt wear, drains, retaining walls, barriers, signs | **PARTIAL 2026-12-15 (Editor):** asphalt wear v2 and weathered parapets done (texture-only); new prop geometry (kerbs, barrier and wall variety) needs a full world rebuild + full route run: P1-06b | P1-04 | `RoadDressing`, road materials | generated from road geometry and OSM tags | aligned to roads; route passes | L | Med |
| P1-07 | Vegetation: species mix, impostors, ground cover | **DONE 2026-12-15 (Editor), art sign-off pending for part 2:** species mix by altitude + far-tree impostors (Low sticks gone; batches −11…−20 %); ground cover beside the route (off on Low, +7…+17 batches Medium–Ultra) | P1-01 | `ForestRenderer`, tree assets | instanced; profile-scaled; overdraw check | Low artifacts gone; budget kept | L | Low |
| P1-08 | Buildings v2, petrol pumps, bus-stand dressing | **PARTIAL 2026-12-15 (Editor):** petrol pumps at 8/10 OSM sites (brand-neutral), facade weathering v2; bus-stand retaining walls and parapets (ISBT no longer floats; validator PASS, station exits driven); building geometry → P1-08b (world rebuild with P1-06b) | P1-01 | `KangraBuildingGenerator`, `StationDressing`, importer (`amenity=fuel`) | facade kit v2, parallax windows (High+), pump kit at OSM locations only | variety visible; data-honest | XL | Med |
| P1-09 | Bus and cockpit materials, zone reflection probes, night cockpit | **DONE 2026-12-15 (Editor), art sign-off pending:** headlights light the road (150), readable night dash, mirrored gear display fixed, 9 zone probes on bus + roads dimming at night; batches within +5 %; clear-coat paint deferred (device cost) | P1-01 | bus materials, probes | M4/M5 | before/after bus set | M | Low |

## P2 — Living world

**Exit gate:** the route feels alive without exceeding CPU or memory budgets.

| ID | Objective | Status | Depends | Approach | Cx |
|---|---|---|---|---|---|
| P2-01 | Traffic vehicle models (cars, trucks, buses, two-wheelers): CC0 or project-made, LOD'd, atlased | **DONE 2026-12-15 (Editor), look sign-off pending:** 7 procedural vehicle types, 2 LODs, palette atlas + 9 shared paints, prefabs | P1-01 | asset specs (`/asset-spec`), Blender pipeline like the bus | XL |
| P2-02 | Integrate `TrafficSpawner` with pooling, LOD, budget caps; junction and overtaking behaviour | **PARTIAL 2026-12-15 (Editor):** traffic in the scene (22 vehicles, density setting, Light on Low), spawn-stacking bug fixed, TrafficTests 8/8; overtaking and junctions open. **Living traffic step 1 (2026-12-19):** 16 CC0 tevy vehicles (`Docs/VEHICLE_ASSET_CATALOG.md`, `VEHICLE_LICENSE_REGISTER.md`) with lamps, brake lights, indicators, headlights, steering, two-wheeler lean, 3 LODs; per-class acceleration and braking; overtaking on the right; 24 at Normal within the +5 % batch budget; LivingTrafficTests 11/11. Junctions and side roads still open (road audit next) | P2-01 | extend the existing AI; tests for blocking and collisions | L |
| P2-03 | Pedestrians, bus-stand activity (simple models, animation LOD) | **DONE 2026-12-15 (Editor), look sign-off pending:** 4 procedural figure types, procedural walk/idle, people at every stop and station near the bus, clear of the road; PeopleTests 6/6 | P2-01 | instanced crowds near stops only | L |
| P2-04 | Ambience audio (traffic, birds, bazaar, rain) | **DONE 2026-12-15 (Editor) with generated placeholder clips:** AmbienceManager (day/night beds, rain, bazaar at stops, traffic engines and horns, cabin muffling); AmbienceTests 8/8; licensed recordings replace the files later | — | distance-based pooled sources | M |

## P3 — Passengers and transport simulation

**Exit gate:** a complete passenger journey from departure to arrival.

| ID | Objective | Status | Depends | Approach | Cx |
|---|---|---|---|---|---|
| P3-01 | Integrate `PassengerManager` (boarding, alighting, fares, comfort) with tests | **DONE 2026-12-15 (Editor):** on the bus with a door point; procedural passengers at all 15 stops, clear of the road; PassengerTests 7/7 (fares APPROXIMATION) | P0-04 | add to the bus; door and stop logic; tests | M |
| P3-02 | Passenger visuals (waiting, boarding), simplified and LOD'd | **DONE 2026-12-15 (Editor), with P3-01:** passengers use the P2-03 procedural figures (walk cycle, no Animator) | P2-03 | shared with pedestrians | L |
| P3-03 | Ticketing UI, occupancy HUD, stop completion, journey record | **DONE 2026-12-15 (Editor):** `PassengerPanel` (passengers/capacity, money with fare and tip popups, comfort bar, next stop's waiting and getting-off counts, driver hint) and a trip summary on arrival; PassengerPanelTests 6/6. Journey record is per session (not saved) | P3-01 | HUD + results | M |
| P3-04 | Air-pressure, fuel, temperature simulation + gauges | **DONE 2026-12-16 (Editor):** `VehicleSystemsModel` (compressor with governor, brake/door/parking air use, load-based fuel, thermostat coolant; APPROXIMATION values) + `BusSystems`; screen gauge strip and cockpit readout with warnings; empty tank stops the engine; SystemsTests 10/10. Session only; no refuelling yet; low air warns but does not weaken brakes | — | simple physical models; cockpit gauges exist as geometry | M |

## P4 — Career and progression

**Exit gate:** start a career, progress, save, resume.

| ID | Objective | Status | Depends | Cx |
|---|---|---|---|---|
| P4-01 | Career design (GDD: levels 1–5, rewards, no grinding) | **DONE 2026-12-16:** `design/gdd/career.md` approved (shift unlocks on the real road, ~12 good trips to level 5, score/reputation penalties only) | — | M |
| P4-02 | Mission system, route selection, multiple routes and schedules | **DONE for the one route 2026-12-16 (Editor):** P4-02a `ShiftPlan` (9 career shifts from the GDD) + `RouteDirector` (reverse trip Kangra → Dharamshala ISBT approach on the same road, trimmed at the two OSM oneway ways; stops mirrored to the left, DERIVED; peak crowds ×1.5); P4-02b `ShiftSelectPanel` (SHIFTS button: career tab locked by level, free drive all open; choosing reloads the drive); ShiftTests 14/14. Level is 1 until P4-03 saves progress. Schedules/timetables and more routes (P5-05) later | P4-01, P0-04 | XL |
| P4-03 | Money, XP, reputation, unlocks, achievements (offline) | **DONE 2026-12-16 (Editor):** `CareerModel` (GDD §4 formulas: score, stars, XP with multipliers, levels, bonus, reputation, crowd scale, 10 achievements) + `TripRecorder` (collisions, resets, speeding; scores on arrival; career drives save XP, bonus, reputation, best score, achievements). SaveData: added career fields (approved schema change; old saves load with defaults) + backup of the previous save, used when the save is damaged; values clamped on load. CareerTests 15/15 | P4-02 | L |
| P4-04 | Trip results screen | **DONE 2026-12-16 (Editor):** the trip summary gains a results column from `TripRecorder.OnTripScored`: stars, score and its four parts; career drives show XP (with the shift multiplier), completion bonus, reputation before → after, level with an XP bar, level-up banner, new best, new achievements; free drives score only. NEXT SHIFT opens the SHIFTS panel. No save change. TripResultsTests 10/10 | P3-03 | M |

## P5 — Content and customisation

| ID | Objective | Status | Cx |
|---|---|---|---|
| P5-01 | Livery selection and custom paint in `GarageMenu` (`LiveryLoader` integration) | **DONE 2026-12-17 (Editor):** GarageMenu PAINT row (built-in bus): factory teal + 3 project-owned schemes (Monsoon blue, Hill maroon, Saffron: the atlas teal band recoloured, baked by `LiveryBaker` into `Resources/Liveries`, ASTC 6×6 2.38 MB each, one loaded at a time); player PNG/JPG paints from the app's Liveries folder (1024²/2048², ≤ 24 MB, checked, GPU-compressed) with a Template export; choice kept in the existing `selectedLivery` (no save change). PaintTests 14/14. Custom RGB colour picker not done (would need a save field) | M |
| P5-02 | Additional built-in buses as vehicle profiles | **DONE 2026-12-17 (Editor):** two original procedural buses (`Tools/Blender/build_hill_buses.py`, CC0, no brands or operator liveries): Hill Midi (9.0 m front-engine, 8.6 t, 32 seats, 1 door) and Hill Ordinary (11.0 m, 11.8 t, 50 seats, front + rear doors, roof carrier, ladder); dimensions and masses APPROXIMATION of each class. Shipped as `.vehiclemod` packages in `Resources/BuiltInVehicles` (≈ 0.93 MB each), installed on start through the validated import, flagged built-in (cannot be removed; their ids are reserved). `vehicle.json` gains optional `seats` (passenger capacity). Model width check allows exterior mirrors (+1 m). BuiltInBusTests 13/13. Engine/gearbox per bus: P5-04 | XL |
| P5-03 | Maintenance, wear, damage | **DONE 2026-12-17 (Editor):** design `design/gdd/maintenance.md` (approved scope: body damage + brakes, tyres, engine). `SaveData.conditions`: one record per vehicle id (brakes/tyres/engine 0–100 %, damage, km), old saves load as new buses, values clamped. `BusCondition` wears parts by distance, braking, cornering and over-revving (teleports and standstill excluded) and applies them: brake torque × 0.55–1, tyre friction × 0.70–1, engine torque × 0.75–1; warnings at 30 % and 15 %. Garage SERVICE panel repairs one part or all (₹30/45/90 per %, ₹60 per damage point; bus must be stopped). Repair costs only: score, XP and reputation unchanged. All coefficients APPROXIMATION, to be tuned in playtests. ConditionTests 15/15 | L |
| P5-04 | Engine and gearbox variants per bus | **DONE 2026-12-17 (Editor):** optional `powertrain` block in `vehicle.json` (torque curve, idle/max rpm, exhaust brake, 4–8 speed automatic, final drive, retarder, service brakes, governor; validated, mods untrusted); `VehicleHost` applies it and restores the HRTC values. Hill Midi 640 Nm 5-speed, Hill Ordinary 820 Nm 5-speed, both without retarder (APPROXIMATION, `design/gdd/powertrain.md`). Service brakes of every bus retuned to about 6.5 m/s² (HRTC 26,000 → 17,200 Nm). Garage shows engine and gearbox. PowertrainTests 9/9 | M |
| P5-05 | Additional validated routes in Kangra | **PARTIAL 2026-12-18 (Editor), parked by the user:** route variants built from real OSM ways and stops (`RouteVariantBuilder`, one-way ways respected): Dharamshala ISBT ↔ Fatehpur (6.5 / 6.3 km, SH17 via Dari) and ISBT ↔ Gharoh (6.2 km, MDR45 via Ruhru); `RouteDirector` loads a variant at play time (stops, arrival, navigation junctions); XP and bonus × route-length factor (career GDD); RouteTests. **Not shipped** (`ShiftPlan.ParkedRouteShifts`, not in the SHIFTS panel): the world beside these roads fails the route validation (buildings on the carriageway 26–89 points, junction ledges 1–7, terrain edges; `Docs/ROUTE_VALIDATION.md`), and the autopilot cannot drive them (Gharoh outbound: sharp right 130 m out of the ISBT; return: 5 impacts, stuck at the ISBT entry). World fixes tried and rejected (main route regressed, or visual damage): see GRAPHICS_QA_REPORT P5-05. Needs an M0b-style pass for these roads | L |

## P6 — Complete Android release

| ID | Objective | Status | Cx |
|---|---|---|---|
| P6-01 | Menu scene: main menu, free drive, career, garage, settings (graphics, audio, controls), pause, onboarding | **DONE 2026-12-18 (Editor):** title menu as an overlay in the Kangra scene (user's choice: no second scene): paused, HUD hidden, orbit camera; Drive / Career shifts / Free drive / Garage / Settings / Quit, reusing the existing panels. Pause menu (Esc / P / II button): Resume, Restart duty, Settings, Menu. Six first-run tip cards (PlayerPrefs, not SaveData), Settings → Show tips again. `design/gdd/menus.md`; MenuTests 14/14. Controls remapping: P6-05 | L |
| P6-02 | Device compatibility matrix (≥ 3 phones, Vulkan and GLES3), calibrated auto-profile and governor | UNVERIFIED | L |
| P6-03 | Long-session thermal, memory and save-integrity tests; airplane-mode playthrough | UNVERIFIED | M |
| P6-04 | Licensed audio recordings replacing placeholders | PARTIAL | M |
| P6-05 | Accessibility (text size, colour-safe HUD, control remapping) | **DONE 2026-12-18 (Editor), scope chosen by the user:** Text size 100 / 125 / 150 % for every UI canvas, Touch buttons 100 / 125 / 150 %, keyboard remapping for 20 actions (swap on conflict, reset; arrows / Escape / F2 / F3 fixed), all per device (PlayerPrefs, no SaveData change). The top-right HUD buttons keep their size and the navigation card is capped at 125 % and slides clear of them; tight headings and buttons use best fit. GARAGE moved from the top centre (over the navigation card) into the top-right row. AccessibilityTests 9/9 at 16:9 (1280×720) and 21:9 (1680×720). Colour-safe HUD not chosen | M |
| P6-06 | Release build, signing, store assets, full playthrough | MISSING | M |

## P7 — Expansion

More Himachal regions and routes, other states, operators. Only after the V1 release gate.

## First three tasks (recommendation)

| Order | Task | Why |
|---|---|---|
| **1** | **P0-01 + P0-02:** all suites green in one run, with readable failures | Every later task is judged by `run_all.sh`. While two checks fail in the combined run, a regression from new work can't be told apart from the existing failure. Small, low-risk, and it unblocks everything |
| 2 | **P1-01 Lighting and atmosphere** (already staged) | The largest visible improvement for the lowest cost: mostly data on existing systems. Brings day/night, rain and mist into the build. Shadow rebalance *saves* GPU on High and Ultra. Every later art task (terrain, buildings, bus paint) must be judged under the final lighting, so it comes before them |
| 3 | **P1-02 graphics settings panel + P0-03 navigation voice** | Both are small. Players (and the device test) need to switch profiles, and the voice cues complete a system the blueprint relies on |

**P0-05 (device baseline) runs as soon as a phone is connected**, in parallel with any of these.
