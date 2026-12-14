# M8: Real-time navigation (offline)

The in-game navigation for the HRTC route Dharamshala ISBT → Kangra Bus Stand (18.2 km).

- It is fully offline and uses only data packaged with the game.
- It tracks the real player bus.
- It reads the existing route; it never replaces or moves it.

## 1. Architecture

```
MapData/kangra.osm ──┐                        (editor, once)
Copernicus terrain ──┼─► NavigationDataBuilder ─► NavMapData_Kangra.asset + NavRelief_Kangra.png
RoutePath (scene) ───┘

RoutePath (authoritative) ─► NavigationRoute (built once at start: 2 m samples, elevation, grade,
                                expected time, junctions, maneuvers, steep sections)
BusController (real bus) ──► NavigationManager (10 Hz: projection, progress, maneuver, stop, ETA, trip, cues)
                                 │ events OnCue / OnTripComplete
                                 ├─► NavigationHUD (card, info panel, pills, full map, profile, trip panel, themes)
                                 │      └─► NavigationMapView (vector mini/full map, per-frame transforms only)
                                 └─► BusAudioManager.NavCueHeard (voice pack clip or generated chime, existing source)
```

| File | Role |
|---|---|
| `Scripts/Navigation/NavMapData.cs` | Packaged map data: OSM road and river lines, junction topology, places, relief, elevation datum |
| `Scripts/Navigation/NavigationRoute.cs` | Read-only navigation view of `RoutePath`, with maneuver and steep-section detection |
| `Scripts/Navigation/NavigationManager.cs` | Real-time state, ETA, stops, trip, cues |
| `Scripts/Navigation/NavigationHUD.cs` | UI layout, themes, change-only text updates |
| `Scripts/Navigation/NavigationMapView.cs` | Map rendering (mini and full), markers, labels, zoom, pan, orientation |
| `Scripts/Navigation/NavGraphics.cs` | Vector line mesh, vector icons (chevron, pin, maneuver arrows), procedural sprites |
| `Scripts/Navigation/NavigationAudio.cs` | `NavVoicePack` (voice clips by key) and `NavChimes` (generated placeholder cues) |
| `Editor/NavigationDataBuilder.cs` | Menus: *Bharat Bus → Navigation → Build Navigation Data / Add Navigation To Scene* |
| `Tools/Tests/NavigationTests.cs` | Play-mode validation suite (section 10) |

New routes need only a `RoutePath` (with OSM metadata), `BusStop`s and a rebuilt `NavMapData`. None of the navigation code is specific to this route.

## 2. Route data source (what is authoritative)

| Need | Source (existing, reused) | Label |
|---|---|---|
| Centre-line, distance, progress | `RoutePath` (8,864 points, 18,218 m). The importer builds it from the OSM route ways (Catmull-Rom through every OSM node) | REAL_DATA geometry, DERIVED smoothing |
| Road names, refs, classes, speed limits | `RoutePath.roads` / `pointRoad` (26 OSM ways: `name`, `ref` NH503 / NH154, `highway`, `maxspeed`) | REAL_DATA |
| Bus stops | `BusStop.All`: 15 stops from OSM (13 `highway=bus_stop` plus 2 `amenity=bus_station`), with route distance and sequence | REAL_DATA positions; unnamed stops shown as "Bus stop" |
| Destination | `RouteArrival.stationName` ("Kangra"), falling back to the route-end `BusStationInfo` | REAL_DATA |
| Elevation and gradient | Route height (road surface after M0b) + datum 380 m (`MapData/height_range.txt`, Copernicus GLO-30). ISBT 1,345 m, Kangra 705 m | DERIVED |
| Junctions | OSM nodes of the route's ways that another drivable way also uses, with each branch's direction (`NavMapData.junctions`) | REAL_DATA topology |
| Map background | OSM road and river centre-lines (1,188 lines, 15,583 points after 1.5 m simplification), 185 OSM places, relief rendered from the game terrain | REAL_DATA / DERIVED |

- **Projection check:** the builder re-projects the OSM route nodes with the importer's exact formula and constants (read from `KangraWorldBuilder` by reflection, not duplicated). Mean distance to the in-game route is **0.30 m** over 444 nodes.
- **Not used:** Google Maps, other online tiles, screenshots or Street View. Nothing is downloaded at runtime.

## 3. Position projection

- **Rate.** At 10 Hz, `NavigationManager` calls `RoutePath.Project(bus.position, ref hint)`. This is the same projection `PassengerManager` uses: a ±60-segment window around the last segment (a full search only after a jump), giving `S` (m along the route), lateral offset and distance from the centre-line.
- **Smooth marker.** The map reads the bus transform every frame, so the marker never teleports. Map rotation (heading-up) uses a 0.25 s smoothed yaw.
- **Off route.** More than 25 m from the centre-line for over 1.5 s. Progress is held at the last on-route value, so distances don't jump to another part of the route, and the card shows "Return to the route".
- **Wrong way.** Moving forward at more than 8 km/h with heading against the route (dot < −0.3) for over 2 s. Reverse gear is reported as *reversing*, not wrong way.

## 4. Route progress

| Value | How it is computed |
|---|---|
| Travelled | `S` |
| Remaining | `Length − S` |
| Percent | `S / Length` |

All three come from the actual route length; nothing is hard-coded.

**Arrival** needs both of these:
- the bus within `destinationRadius` (60 m) of the route end;
- at least 90% of the route's 5% checkpoints passed in order. A checkpoint only counts when the bus is within 400 m past it.

This means a teleport, reset or shortcut near the end cannot complete the trip. A completed trip resets once the bus is back on the route more than 1 km from the end.

## 5. Maneuver detection (from real geometry only)

1. **Junction turns.** For each OSM junction on the route, take the mean travel direction 35–8 m before and 8–35 m after, and use the signed angle `a`.

   | Angle | Instruction |
   |---|---|
   | ≥ 160° | Hairpin junction (a through route never reverses onto the same road) |
   | ≥ 115° | Sharp left / right |
   | ≥ 35° | Turn left / right |
   | Another branch leaves within 40° of our exit | Keep left / right (side from the branch direction) |
   | Straight | "Continue straight" only when the road name changes or a secondary-or-higher road crosses |

   One maneuver per 30 m cluster; a real turn replaces a "continue" just before it.
2. **Mountain bends (no junction).** Heading change over 40 m windows. ≥ 135° is a hairpin; ≥ 70° is a sharp bend. Hairpins get voice cues; sharp bends are shown with "Mountain road – slow down".
3. **Arrive** at the route end.
4. **Text.** "Turn right onto Dharamshala Road", using the OSM name, else the ref (NH503 / NH154), else nothing.

Result for this route: 37 maneuvers. Examples:
- 303 m: Turn right onto Dharamshala Road
- 3,002 m and 3,084 m: hairpins
- 6,548 m: hairpin
- 9,129 m: Turn right onto Dharamshala Road
- 11,587 m: Turn left onto NH503 / NH154
- 18,217 m: Arrive at Kangra

**Steep sections:** |grade| ≥ 7% for ≥ 150 m (6 on this route).
**Elevation:** total climb 145 m and total descent 785 m, from a 20 m smoothed profile.

**Cues:**

| Cue | Distance before the maneuver |
|---|---|
| Prepare | 500 m (only when moving) |
| Approach | 200 m |
| Now | max(40 m, 4 s × speed) |

Each cue fires once per maneuver.

## 6. ETA

- **Model.** `ETA = expected time to go × pace`.
- **Expected time.** Integrated once over the route at 2 m steps. Speed is min(0.9 × OSM speed limit, curve speed at 1.6 m/s² lateral), with a floor of 8 km/h.
- **Pace.** The driver's own measured ratio of actual to expected time, as a decaying sum (about 200 s memory) with a **120 s prior at 1.0**. Ticks below 8 km/h are ignored, so pulling away, queues and stops don't swing the estimate. While stopped, the ETA is held, not inflated. Limits are 0.6–3.0.
- **Measured** (section 10):
  - largest change between updates: 0.35 s;
  - 2.5 s of hard braking moved the arrival by −9 s;
  - 20 s stopped: no change;
  - sustained 14 km/h raised the pace to 1.14.

## 7. Bus stops

- **Source.** Existing `BusStop` components (OSM), sorted by route distance.
- **Next stop.** The first stop with `RouteS − S > −15 m`.
- **At stop.** The bus is inside the stop's zone (`BusStop.Contains`), and "ARRIVED · name" is shown. Stopping (< 1 km/h) inside the zone counts the stop as completed and plays the stop cue.
- **Advance.** Automatic once the bus is past the stop.
- Passenger boarding and fares remain in `PassengerManager`; navigation only reads stop data.

## 8. UI

Reference 1920 × 1080. Every position is a field on `NavigationHUD`. The default layout avoids the existing touch controls.

| Element | Where | Shows |
|---|---|---|
| Maneuver card | top centre | Vector arrow, distance, instruction, road ref / "Mountain road – slow down" / wrong-way / off-route / at-stop / arrived |
| Route panel | bottom centre-left | Destination, remaining distance, ETA, progress bar, next stop and distance |
| Mini-map (330 px) | bottom centre-right, between wheel and pedals | Heading-up (default) or north-up. Bus lower than centre. Completed route (grey) and upcoming route (blue with casing), OSM roads by class, rivers, relief, junctions, stops, destination pin, place names. Pills for elevation + gradient and for current road + ref. Tap to open the full map |
| Full map (850 × 856) | centre | North-up overview (toggle to heading-up), zoom ±, recenter, drag to pan, mouse-wheel zoom. Whole route, stops, junctions, road and place names, elevation profile (steep sections orange/red, current position) |
| Trip complete | centre | Destination, distance, duration, average speed, stops completed |
| Themes | | Day / Sunset / Night palettes (dark map, brighter route, white text at night). Automatic from `DayNightWeather.hour` when that system exists (M3); `themeOverride` for tests and settings |

- **Canvas.** Its own screen-space-overlay canvas, sorted below the touch controls, so fog, rain and post-processing never reach it.
- **Text.** Noto Sans (OFL), 17–44 px at 1080p (legible at 720p).
- **Settings** (`SaveData`). `showMinimap` (existing), `navNorthUp`, `navVoice`.

## 9. Offline behaviour

- **No network code.** No network API, SDK, tile provider or API key. All data is in the APK (`NavMapData` ≈ 0.6 MB serialized, relief texture ASTC 6×6).
- **No INTERNET permission.** `AndroidBuilder` keeps `forceInternetPermission = false`; the APK manifest check is recorded in section 11.
- **Should work in airplane mode, without a SIM or Wi-Fi.** No code path tries to connect. I have **not tested this on a phone yet.**

## 10. Validation (Editor, Play mode, real bus physics)

`Tools/Tests/NavigationTests.cs`, run in Play mode at 3× time scale for the driving parts:

```
unity command script run --file Tools/Tests/NavigationTests.cs --entry NavigationTests.Run --args '[3]' --timeout 3000
```

**Result (2026-12-04): 30 PASS, 0 FAIL, 1 N/A.**

| # | Scenario | Measured |
|---|---|---|
| 1 | Bus at route start | S 60.0 m for a bus at 60 m; 0.33%; next maneuver ahead; destination "Kangra"; heading-up marker 0.0°, map rotation = bus yaw; north-up marker = −yaw |
| 2 | Halfway | 50.00% at 9,109 m |
| 3 | Major junction (Turn left, 6,198 m, OSM node) | Distance never rose (max +0.00 m); cues Prepare → Approach → Now; next maneuver advanced after passing |
| 4 | Approaching stop (Gaggal) | Next stop stayed Gaggal; distance never rose; ARRIVED when stopped in the zone; stop counted; cue played |
| 5 | Leaving stop | Advanced to Mataur (next in order) |
| 6 | Near destination | 13 m remaining; card "Arrive at Kangra" |
| 7 | Completion | No completion after a teleport near the end (0/20 checkpoints); completion after passing checkpoints in order (20/20); not premature; Arrived cue |
| 8 | Wrong direction | Detected at 23 km/h; cue |
| 9 | Temporary off-route (34 m) | Detected; progress held at 8,000 m; back-on-route detected |
| 10 | Reversing | Reverse gear: "reversing", never "wrong way"; S 10,000 → 9,973.6 |
| 11 | Stopping 20 s | ETA 9.7 → 9.7 min |
| 12 | High speed (57 km/h) | Max ETA change per 0.1 s update 0.35 s; 2.5 s hard braking moved the arrival −9 s |
| 13 | Low speed (≤ 14 km/h) | Pace 1.00 → 1.14; ETA 9.7 → 10.5 min in steps ≤ 0.5 s |
| 14 | Night / sunset | Themes switch (dark map, bright route; screenshot checked). The scene has no `DayNightWeather` yet, so automatic switching by hour is **untested until M3** |
| 15 | Rain | **N/A**: no rain system in the scene yet (M4). Navigation has no dependency on weather |
| 16 | Heavy fog (density 0.03, about 60 m) | Overlay canvas stays crisp (screenshot checked) |
| — | Marker vs bus | Max 1.39 px between the marker and the map-drawn bus position over 17,542 driving frames |
| — | Jitter | 11 rotation-direction reversals over 0.3° in 17,542 frames; largest single-frame turn 2.2° |
| — | GC | 0 B/frame attributable to navigation (text is rebuilt only when a displayed value changes) |
| — | CPU (Editor) | Tick 0.004 ms at 10 Hz; HUD 0.001 ms; map 0.24 ms/frame. **Editor measurements, not a phone** |
| — | Console | 0 errors |

## 11. Android

**Builds (2026-12-04):**

| APK | Location | Size | Build time | Permissions |
|---|---|---|---|---|
| Release | `~/Downloads/BharatBusSimulator.apk` | 462 MB | 2.8 min | **no INTERNET** |
| Development (profiler) | `~/Downloads/BharatBusSimulator_dev.apk` | 493 MB | 3.1 min | INTERNET (see below) |

- **Development APK permission.** Unity adds INTERNET to Development builds for the profiler and debugger connection; it is not needed by the game.
- **Navigation's share of the build** (Unity build report, uncompressed):
  - Noto Sans font 2.0 MB
  - relief texture 1.2 MB (ASTC 6×6)
  - map data 0.17 MB
  - about 3.4 MB in total
- **What else grew.** The rest of the +155 MB since the M1 release APK (307 MB) is the M0b smooth-road meshes (build-report meshes 230 → 382 MB). That is tracked as an M0b follow-up.
- **On-device numbers** (FPS impact, CPU, memory, battery): **not yet measured.** No phone was connected. Measure with the dev APK's performance overlay (three-finger tap) and the Unity Profiler: the markers `Navigation.Tick`, `Navigation.HUD` and `Navigation.Map` are in the build.

**Performance strategy:**
- No per-frame LINQ, allocation, terrain query or texture generation.
- Route data is built once.
- Map meshes are rebuilt only on zoom steps or every 15 m of progress.
- Road tiles of 1.5 km are culled outside the view, with level of detail by zoom (minor and service roads hidden when zoomed out).
- The map is a sub-canvas, isolating re-batching.
- About 40 pooled markers and labels.
- Audio uses the existing one-shot source (no new AudioSource).

## 12. Limitations and next steps

- Voice cues are generated chimes. `NavVoicePack` (keys such as `prepare_TurnLeft`, `now_HairpinRight`, `arrived`) is ready for licensed recordings; credit them in `CREDITS.md`.
- No 3D navigation view. The 2D topographic map is the Android-safe fallback the brief allows; a 3D view would need its own budget on a real phone first.
- Proposed from the Bus Masters India layout reference (layout ideas only, no assets):
  - a speed-limit sign from OSM `maxspeed`;
  - an optional round top-left cluster combining minimap, speed, gear and remaining distance;
  - in-world route chevrons at junctions and yard exits.
- Google Navigation SDK: assessed and not suitable (`Docs/GOOGLE_NAVIGATION_SDK_ASSESSMENT.md`).
