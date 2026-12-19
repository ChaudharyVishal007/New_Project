# Feature Status Matrix

**Audited:** 2026-12-14, against `Docs/GAME_FEATURE_SPECIFICATION.md` (the product blueprint).

**Method**
- Read the code.
- Checked whether each component is **actually in the build scene** (`Assets/Scenes/HP_Kangra.unity`, GUID references)
  or created at runtime.
- Checked the test suites in `Tools/Tests/`.
- Ran `Tools/Tests/run_all.sh` (Editor).

**Statuses**

| Status | Meaning |
|---|---|
| **COMPLETE** | implemented and verified by tests or evidence (Editor unless stated) |
| **PARTIAL** | implemented but incomplete, or the code exists but is not in the build |
| **MISSING** | not implemented |
| **BROKEN** | exists but fails validation |
| **UNVERIFIED** | code exists, not adequately tested |

**No feature is COMPLETE on Android hardware:** no physical device has been tested yet.

Complexity: S (≤ 1 day), M (2–5 days), L (1–3 weeks), XL (more). Priority follows `Docs/DEVELOPMENT_ROADMAP.md` (P0–P7).

## Key finding

Several systems the blueprint lists as existing **have code but are not in the shipping scene**, so the game players get
has none of them:
- ~~`DayNightWeather` (day/night, rain, mist, wet roads)~~: integrated 2026-12-14 (P1-01)
- `TrafficSpawner` / `TrafficVehicle` (traffic). There are also **no traffic vehicle models** in the project.
- `PassengerManager` / `Passenger` (boarding, fares). The 15 `BusStop`s *are* in the scene.
- `AnimalAI`
- the menu scripts: `MainMenu`, `SettingsMenu`, `PauseMenu`, `GarageUI`, `HUD`, `LocationSelectUI`. **There is no
  menu scene in the build.**
- `LiveryLoader`
- ~~`NavigationAudio` (navigation voice and chimes; referenced nowhere)~~: wrong finding, corrected 2026-12-14. The cues were wired through `BusAudioManager`; they were silent because its one-shot source had volume 0 (fixed, P0-03)

The only build scene is `HP_Kangra`.

## System 1 — World and geography

| Requirement | Status | Implementation / files | Evidence | Missing work | Dep. | Pri | Cx |
|---|---|---|---|---|---|---|---|
| Real road network | COMPLETE (Editor) | `OSMImporter`, `KangraWorldBuilder`, `RoadTerrainConformity` | world validator (ledges 0), full-route autopilot | device check | — | P0 | — |
| Terrain elevation | COMPLETE (Editor) | Copernicus GLO-30 → `Terrain_Kangra` 4097², `Terrain_Scenery` | validator; `Docs/KANGRA_WORLD_VALIDATION.md` | — | — | — | — |
| Terrain shading | PARTIAL (Editor, 2026-12-15) | `TerrainSplatPainter` (P1-04): forest floor under planted trees, earth on mid/south slopes and ridges, rock on cuts, greener valley grass | `production/qa/evidence/p1-04_2026-12-15/` | macro variation (needs a terrain shader variant), art sign-off, device check | P1-04 | P1 | M |
| Bridges, junctions | PARTIAL | bridge handling in importer, conformity and dressing | validator | bridge decks and parapet visuals | P1 | P1 | M |
| Tunnels | PARTIAL | importer and validator know `tunnel`; none on the showcase route | — | none needed for V1 route | — | P5 | — |
| Villages, towns, buildings | PARTIAL | `KangraBuildingGenerator`: 4,804 extruded footprints, facade atlas (weathering v2, P1-08), LODs | captures | chajja / stair-room geometry, exposed brick (P1-08b, world rebuild) | — | P1 | L |
| Bus stands and stops | PARTIAL | `StationDressing` (ISBT, Kangra) + 15 `BusStop`s; P1-08: retaining walls + parapets under the levelled yards (`StationRetaining`) | nav tests use stops; `p1-08_2026-12-15/stations_compare.png` | shelters, vendors, activity (P2 passengers) | — | P1/P2 | M |
| Petrol pumps, roadside facilities | PARTIAL (Editor, 2026-12-15) | `FuelStations`: brand-neutral kit at 8 of 10 OSM `amenity=fuel` locations (REAL_DATA position, physics-checked placement); 2 skipped and reported | `p1-08_2026-12-15/fuel_sheet_v7.png`; validator PASS | the 2 skipped sites; dhabas, workshops | — | P1 | M |
| Forests, trees | PARTIAL (Editor, 2026-12-15) | `ForestRenderer` (GPU-instanced, chunked); P1-07: 4 species by altitude (chir 52 %, broadleaf 40 %, deodar 6 %, fir 1 %; APPROXIMATION), far-tree impostors (6 tris, 1 material) | `p1-07_2026-12-15/compare_v2_*.png`; Editor batches −11…−20 %, triangles −12…−22 % | ground cover; bamboo, eucalyptus; top-view impostors | — | P1 | M |
| Grass, ground cover, rocks | PARTIAL (Editor, 2026-12-15) | `GroundCoverBuilder` + second `ForestRenderer`: 92k grass tufts, shrubs, stones beside the route (raycast-checked onto terrain only), off on Low (P1-07 part 2) | `p1-07b_2026-12-15/closeup_v3_*.png`, VegetationTests | other roads; device check | P1 terrain | P1 | M |
| Barriers, signs | PARTIAL | `RoadDressing` (props, signs, barriers in code) | captures | variety, reflective signs, alignment QA | — | P1 | M |
| Landmarks | UNVERIFIED | stations only | — | data-driven list (OSM tourism/historic) | — | P5 | M |
| Terrain LOD / culling | COMPLETE (Editor) | terrain pixel error per profile, cull distances, LODGroups (2,266) | baseline | occlusion culling not baked | — | P1 | S |

## System 2 — Roads and driving environment

| Requirement | Status | Implementation | Evidence | Missing work | Pri | Cx |
|---|---|---|---|---|---|---|
| Asphalt surface | PARTIAL (Editor, 2026-12-15) | URP Lit + asphalt texture + wear v2 detail (`road_wear_v2.png`: wheel tracks, oil band, edge break-up, patches, sealed cracks; P1-06) | `p1-06_2026-12-15/closeup_v2_*.png` | per-road variation (one tiling texture), fresh-repair decals | P1 | M |
| Lane markings | PARTIAL | road mesh markings | captures | by OSM class; zebra where mapped | P1 | S |
| Shoulders, drainage | PARTIAL (Editor, 2026-12-15) | grey gravel shoulder mesh + terrain shoulder band from road coverage (P1-04); the dark-brown bands are gone | `p1-04_2026-12-15/compare_v2_*.png` | drains, retaining walls (P1-06) | P1 | L |
| Signs, speed limits | PARTIAL | speed limit in the nav HUD; physical signs in `RoadDressing` | nav tests | sign coverage QA | P1 | M |
| Guardrails | PARTIAL | `RoadDressing` barriers | — | valley-side coverage | P1 | M |
| Hairpins, gradients | COMPLETE (Editor) | real geometry, conformity | full route passes | device feel | — | — |
| Wet roads | PARTIAL (Editor, 2026-12-15) | `DayNightWeather`: wet gloss masks (water fills the low parts of the asphalt) swapped in while wet; effective smoothness 0.21 → 0.75 (before P1-05 rain *lowered* it); darkening; exact restore | `p1-05_2026-12-15/wet_road_compare.png`, WeatherCabinTests 09–10 | rain ripples, puddles (zone reflection probes done in P1-09) | P1 | S |
| Road fog, night visibility | COMPLETE (Editor) | exponential haze per time of day; moonlit night + auto headlights | `p1-01_2026-12-14/conditions_sheet.png` | device check | P1 | — |

## System 3 — Vehicle simulation

| Requirement | Status | Implementation | Evidence | Missing work | Pri | Cx |
|---|---|---|---|---|---|---|
| Physics, wheel colliders, suspension | COMPLETE (Editor) | `BusController` (B3 coach model) | CoachPhysicsTests 29/29, full route | device feel | — | — |
| Steering | COMPLETE (Editor) | 3 steering modes, speed-sensitive | tests, route | — | — | — |
| Engine and gearbox | COMPLETE (Editor) | engine states, automatic gearbox; per-vehicle powertrain from `vehicle.json` `powertrain` (P5-04, 2026-12-17): HRTC 1,400 Nm 6-speed + retarder, Hill Midi 640 Nm 5-speed, Hill Ordinary 820 Nm 5-speed | CoachPhysicsTests, PowertrainTests 9/9, `production/qa/evidence/p5-04_2026-12-17/` | manual gearbox (not planned); feel tuning in playtests | — | — |
| Braking, retarder | COMPLETE (Editor) | service brake, retarder, engine braking; full pedal retuned to about 6.5 m/s² from 40 km/h for every bus (P5-04: HRTC 6.49, midi 6.24, ordinary 6.31, measured after a powered run-up) | CoachPhysicsTests (retarder checks), PowertrainTests 05 | — | — | — |
| Air brakes (simulation) | PARTIAL (Editor, 2026-12-16) | `VehicleSystemsModel`: compressor 7.2/8.1 bar governor, brake applications, door cycles and parking release use air, low-air warning < 5.5 bar (P3-04; APPROXIMATION values) | SystemsTests 01-03, 09 | low air does not weaken the brakes (B3 untouched); device check | P3 | — |
| Parking brake | COMPLETE (Editor) | handbrake + tell-tale | BusVisualTests | — | — | — |
| Headlights, indicators | COMPLETE (Editor) | `BusLights`; P1-09: headlights 150 / 85 m light the road at night (10 lit nothing) | BusVisualTests 32/32; WeatherCabinTests 14 | device cost of two per-pixel spots | — | — |
| Wipers | COMPLETE (Editor, 2026-12-15) | `BusWipers`: two wipers sweep in the windscreen plane; Auto (rain) / On / Off, key V and settings row (session only); baked static wipers stripped at import (`HRTCWiperStrip`); windscreen rain film in the cabin view, cleared where the blades pass | `p1-05_2026-12-15/wipers_sheet.png`, WeatherCabinTests 01–08, 11–12 | device check; cockpit switch animation | P1 | S |
| Doors | COMPLETE (Editor) | `BusDoor` | tests | — | — | — |
| Mirrors | PARTIAL | mirror geometry; no rendered mirror view | — | mirror view (cheap RT or camera inset) | P2 | M |
| Camera views | COMPLETE (Editor) | `BusCamera`: Chase, Cabin, Orbit, Door | tests | — | — | — |
| Cockpit, instruments | PARTIAL | `CockpitInstruments` (B2): speed, RPM, gear, wheel, pedals, tell-tales; P1-09: readable at night (dial 1.5, glowing needles, dash fill), gear display no longer mirrored | BusVisualTests; WeatherCabinTests 13; SystemsTests 07, 09 | air/fuel/coolant shown as a digital readout on the gear display (P3-04), not as needle gauges | P3 | S |
| Passenger interior | COMPLETE (Editor) | B2/B4 cabin | captures | detail polish (P1) | P1 | M |
| Damage, fuel, maintenance, wear | PARTIAL | fuel burn and coolant temperature (P3-04, session only; empty tank stops the engine); P5-03 (2026-12-17): per-bus condition saved (`SaveData.conditions`), wear of brakes, tyres and engine with driving effects, crash damage per bus, garage SERVICE panel with repair costs (`design/gdd/maintenance.md`) | SystemsTests 04-06, 10; ConditionTests 15/15, `production/qa/evidence/p5-03_2026-12-17/` | refuelling at the fuel stations, saving fuel level, wear rates tuned in playtests | P4/P5 | L |
| Vehicle profiles | COMPLETE (Editor) | `VehicleHost` + `.vehiclemod`; built-in profiles Hill Midi (9 m, 32 seats) and Hill Ordinary (11 m, 50 seats, 2 doors) shipped as packages in `Resources/BuiltInVehicles`, installed by `ModRegistry.EnsureBuiltIns` (P5-02, 2026-12-17) | ModLoaderTests, BuiltInBusTests 13/13, `production/qa/evidence/p5-02_2026-12-17/` | paint for the new buses, art sign-off | P5 | M |

## System 4 — Passengers

| Requirement | Status | Implementation | Evidence | Missing work | Pri | Cx |
|---|---|---|---|---|---|---|
| Waiting, boarding, exiting, capacity, fares, comfort | COMPLETE (Editor, 2026-12-15) | `PassengerManager` on the bus (capacity 42, distance fares APPROXIMATION, comfort, tips); procedural `Passenger_*` figures at all 15 stops, clear of the road (P3-01) | PassengerTests 7/7, PassengerPanelTests 6/6; `p3-01_2026-12-15/boarding_sheet.png`, `p3-03_2026-12-15/panel_sheet.png` | device check | P3 | — |
| Destination passengers, journey tracking | PARTIAL | each passenger has a destination stop 1–4 stops ahead; alighting there tested (PassengerTests 06) | PassengerTests, PassengerPanelTests | trip summary on arrival (P3-03) is per session; saved trip history not built | P3 | M |
| Satisfaction, types, luggage, accessibility | MISSING | comfort only | — | design | P3+ | L |

## System 5 — Traffic AI

| Requirement | Status | Implementation | Evidence | Missing work | Pri | Cx |
|---|---|---|---|---|---|---|
| Cars, trucks, buses, motorcycles | PARTIAL | `TrafficSpawner` (±1.5 km), `TrafficVehicle`; living traffic step 1 (2026-12-19): 16 CC0 tevy models (12 in the mix, 24 at Normal), `TrafficLights` (head, tail, brake, indicators), steering, lean, per-class acceleration and braking, overtaking on the right | TrafficTests, LivingTrafficTests 11/11, `traffic-living-1_2026-12-19/`, `Docs/TRAFFIC_*.md` | junctions and side roads (after the road audit), Indian types (auto-rickshaw, lorry, coaches), traffic audio, collision consequences | P2 | M |
| Junctions, overtaking, collision avoidance | MISSING/UNVERIFIED | gap keeping only | none | AI design | P2 | L |
| Pedestrians, bus-stand activity | PARTIAL (Editor, 2026-12-15) | `StandCrowd` + `PersonFigure` (P2-03): 4 procedural figure types at every stop and station near the bus, procedural walk/idle, clear of the road, no colliders | `p2-03_2026-12-15/people_sheet.png`, PeopleTests 6/6 | boarding/alighting (P3), town pedestrians away from stops | P2 | M |

## System 6 — Weather and atmosphere

| Requirement | Status | Implementation | Evidence | Missing work | Pri | Cx |
|---|---|---|---|---|---|---|
| Day/night, sunrise, sunset | COMPLETE (Editor) | `DayNightWeather` in the scene: 10 time-of-day looks, sun path E→W; look approved 2026-12-14 | `GRAPHICS_QA_REPORT.md` M1; navigation night theme test | player time selection (P1-02 settings); device check | P1 | — |
| Rain, mist, fog, wet roads | PARTIAL | rain particles (per-profile density), mist, wet roads; **no rain audio clip** | `p1-01_2026-12-14/conditions` | rain audio (licensed/CC0), device cost | P1 | S |
| Windshield effects | MISSING | — | — | screen-space drops (cheap) | P1 | M |
| Thunder, seasons, snow | MISSING | — | — | V2 | P7 | — |

## System 7 — Navigation

| Requirement | Status | Implementation | Evidence | Missing work | Pri | Cx |
|---|---|---|---|---|---|---|
| Offline routing, minimap, full map, next stop, distance, ETA, turn instructions, off-route | COMPLETE (Editor) | M8 `Navigation*` | NavigationTests 30/30 | device check | P0 | — |
| Voice and chime cues | COMPLETE (Editor): chimes | `BusAudioManager` plays `NavChimes` (or a `NavVoicePack` clip); one-shot volume fixed 2026-12-14; `navVoice` setting honoured | `NavAudioTests` (listener RMS) | recorded voice clips (licensed), device check | P0 | S |
| Route selection, multiple routes, schedules | PARTIAL (Editor) | single real route; P4-02a: both directions (reverse trimmed at OSM oneway ways) and 9 shift variants (`ShiftPlan`, `RouteDirector`), SHIFTS selection panel (career locks, free drive); no schedules | ShiftTests 14/14 | schedules; more routes: P5-05 data, loader and tests done but parked (world beside the new roads fails validation, `Docs/ROUTE_VALIDATION.md`) | P4/P5 | L |

## System 8 — Career and progression

| Requirement | Status | Implementation | Evidence | Missing work | Pri | Cx |
|---|---|---|---|---|---|---|
| Career levels, missions, rewards, XP, reputation, unlocks, achievements | PARTIAL (Editor) | `design/gdd/career.md`; `CareerModel`, `TripRecorder`, career fields in `SaveData` (with backup); shifts unlock by level in the SHIFTS panel | CareerTests 15/15, ShiftTests 14/14, TripResultsTests 10/10 | achievements screen (P6-01) | P4 | XL |

## System 9 — Garage and customization

| Requirement | Status | Implementation | Evidence | Missing work | Pri | Cx |
|---|---|---|---|---|---|---|
| Bus selection, preview, info, mod import, built-in restore | COMPLETE (Editor) | `GarageMenu`, `VehicleHost`, `ModRegistry` | ModLoaderTests 51/51; Drive 19/19 in the combined run (2026-12-14, P0-01 fixed) | device test | P0 | — |
| Livery selection, custom paint | DONE (Editor, 2026-12-17) | `LiveryLoader` (added to the bus by `GarageMenu`), `PaintSchemes`, `LiveryBaker`; GarageMenu PAINT row: factory + 3 built-in schemes + player PNG files, Template export | `production/qa/evidence/p5-01_2026-12-17/`, `PaintTests` 14/14 | RGB colour picker (save field), device check of runtime compression | P5-01 | P5 | M |
| Interior, wheel options, accessories | MISSING | — | — | — | P5 | L |

## System 10 — Audio

| Requirement | Status | Implementation | Evidence | Missing work | Pri | Cx |
|---|---|---|---|---|---|---|
| Engine (RPM and load layered), start, gears, retarder, air, doors, indicators, horn, reverse, tyres, wind, cabin | PARTIAL | `BusAudioManager`: a sound architecture with 5 RPM layers | `Docs/AUDIO.md` | **every clip is GENERATED / PLACEHOLDER**; licensed recordings needed | P1/P6 | M |
| Rain, birds, traffic, passengers, announcements | PARTIAL (Editor, 2026-12-15) | `AmbienceManager` (P2-04): rain, birds/insects by hour, wind, bazaar at stops, distant traffic, traffic engines and horns, cabin muffling; **GENERATED / PLACEHOLDER clips** (`synth_ambience.py`) | AmbienceTests 8/8 | licensed recordings; passenger voices and announcements (P3) | P2/P3 | M |

## System 11 — UI and UX

| Requirement | Status | Implementation | Evidence | Missing work | Pri | Cx |
|---|---|---|---|---|---|---|
| Main menu, career, free drive, route select, settings (graphics, audio, controls), pause, trip results, achievements | COMPLETE (Editor, 2026-12-18) | P6-01: `TitleMenu` overlay in HP_Kangra (no menu scene, by choice), `PauseMenu` (code-built, II button + Esc / P), `FirstRunTips`; existing `ShiftSelectPanel`, `GarageMenu`, `GameSettingsPanel`, trip results. Old `MainMenu` / `LocationSelectUI` (separate-scene design) unused | MenuTests 14/14, `production/qa/evidence/p6-01_2026-12-18/` | device check | P6 | — |
| Accessibility: text size, touch button size, keyboard remapping | COMPLETE (Editor, 2026-12-18) | P6-05: `UiScale` (per-device text / touch scales on every canvas scaler; HUD button row kept at 100 %, navigation card capped and moved clear), `KeyBindings` + `KeyBindingsPanel` (20 actions); Settings rows Text size, Touch buttons; Keyboard keys button | AccessibilityTests 9/9 at 16:9 and 21:9, `production/qa/evidence/p6-05_2026-12-18/` | colour-safe HUD (not chosen); gamepad remapping; device check of touch sizes | P6 | — |
| **Graphics profile selection** | COMPLETE (Editor) | `GameSettingsPanel` (SETTINGS button, top right): Auto/Low/Medium/High/Ultra saved; also time, weather, nav voice, volume, steering | `SettingsPanelTests` 11/11; `p1-02_2026-12-14/settings_panel_open.png` | localization, gamepad navigation, device check | P1 | — |
| In-game HUD (speed, gear, nav, next stop, minimap, tell-tales) | COMPLETE (Editor) | `MobileDash`, `NavigationHUD`, `PassengerPanel` (P3-03), `SystemsGauges` (P3-04) | nav, visual, passenger panel and systems tests | — | — | — |
| Trip results | DONE (Editor) | `RouteArrival`, `PassengerPanel` trip summary + results column (P4-04): stars, score parts, XP, bonus, reputation, level bar, level-up, best, achievements; NEXT SHIFT | PassengerPanelTests 6/6, TripResultsTests 10/10 | saved trip history | P4 | M |

## System 12 — Save, offline, release

| Requirement | Status | Implementation | Evidence | Missing work | Pri | Cx |
|---|---|---|---|---|---|---|
| Local save | PARTIAL | `SaveData` = one JSON string in PlayerPrefs | — | **versioning, validation, backup and recovery** | P0/P4 | M |
| Mod registry save | COMPLETE (Editor) | atomic `registry.json`, recovery | ModLoaderTests 13–20 | — | — | — |
| No INTERNET permission | COMPLETE (APK inspection) | `AndroidBuilder` | `aapt dump permissions` | **airplane-mode device run** | P0 | S |
| Android build reproducible | COMPLETE | `AndroidBuilder` | builds 2026-12-06, 2026-12-14 | device install | P0 | — |
| Mesh memory / APK size | PARTIAL (2026-12-14, P1-03) | Read/Write off on 5,539 world meshes, collision meshes prebaked | APK 472.0 → 440.2 MB (measured); `p1-03_2026-12-14/` | RAM saving UNMEASURED; device drive to confirm non-readable colliders | P1 | S |
| Device performance | UNVERIFIED | `DeviceDiagnostics`, device script | — | **physical-device run** | P0 | M |

## BROKEN or under investigation (from this audit's test run)

| Item | Status | Detail |
|---|---|---|
| ~~Mod driving D11 / D16b "built-in bus restored exactly"~~ | **FIXED 2026-12-14 (P0-01)** | Cause: the reference fingerprint was taken wherever earlier suites left the bus; spring k differed ~0.005 % with world position (float precision) and D3 started off the road. The test now sets its own start state. Combined `run_all.sh`: 5/5 suites green, 0 console errors (`production/qa/evidence/p0-01_2026-12-14/run1.txt`) |
| Hairpin at route 6.55 km (Gaggal–Dharamshala Road) | OPEN — world data to check | OSM centre-line radius ~8.5 m on a 6.4 m road: a 12 m bus needs ~35° lock, available only below ~5 km/h, so it must crawl at full lock. Real hairpins usually widen at the apex; compare with the real road before changing geometry (REAL_DATA vs APPROXIMATION). Evidence: `hairpin_s6559_rail_contact.png` |
| ~~`NavigationAudio` never instantiated~~ | **FIXED 2026-12-14 (P0-03)** | real cause: `BusAudioManager` one-shot source at volume 0 silenced every one-shot sound |
