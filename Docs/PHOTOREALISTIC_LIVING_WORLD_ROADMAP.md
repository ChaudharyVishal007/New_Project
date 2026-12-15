# Photorealistic Living-World Roadmap

*Written 3 December 2026 after auditing the actual project in the running Unity editor (6000.0.85f2). All numbers below were measured in this session unless marked otherwise.*

**What the numbers mean:**
- Editor numbers come from Play mode on the development Mac.
- They are good for before/after comparisons. They are **not** phone numbers.
- **No figure in this document was measured on an Android phone.** The APK has not yet run on real hardware.

---

## 1. Audit: what exists today

| # | Area | What is actually in the project | Status |
|---|---|---|---|
| 1 | Rendering pipeline | URP 17.0.4, Forward. The editor uses `URP_Kangra`; the Android build swaps in `URP_Kangra_Mobile` (AndroidBuilder). | Works. **Bug found:** the editor's pipeline was unassigned after the last APK build. It was fixed, and the builder now always restores it. |
| 2 | URP configuration | **Desktop:** HDR, MSAA 4×, 350 m shadows, 4 cascades, 4096 shadow map, soft shadows, SSAO.<br>**Mobile:** HDR, no MSAA (FXAA), render scale 0.8, 120 m shadows, 2 cascades, 2048 hard shadows, no additional lights, no depth/opaque textures. | Reasonable starting point |
| 3 | Lighting | One directional sun (2.2, fixed 38° elevation) and an HDRI sky (Poly Haven kloofendal, CC0) driving the ambient and reflections.<br>Exponential fog.<br>No baked GI, no lightmaps, no light probes.<br>No reflection probes before this milestone. | Static and believable at one time of day |
| 4 | Terrain | Two Unity terrains from Copernicus GLO-30:<br>- Kangra: 11.3 × 16.6 km, 4097² heightmap.<br>- Backdrop: 41.5 × 46.4 km, 2049², which supplies the Dhauladhar horizon.<br>4 layers each, alphamap 2048². | **Bug found:** every layer took smoothness from the albedo alpha (1.0), so all ground rendered mirror-glossy, like frost or snow. Fixed. |
| 5 | Roads | `RoadDressing` builds road meshes from OSM: camber, shoulders, markings texture, wear detail map, crash barriers, parapets, retaining walls, chevrons, signs, delineators, milestones, poles.<br>The route has 26 OSM ways (18.19 km). | Rich. **Drivability bug found** (see §2). |
| 6 | Buildings | 11,000+ assets: OSM + Microsoft footprints, chunked LOD0/1/2 (`KangraBuildingGenerator`).<br>A procedural 4×6 facade atlas and a 3×3 roof atlas. | Footprints are real. Facades are repetitive pastel boxes. |
| 7 | Vegetation | `ForestRenderer`: GPU-instanced fir cards in 250 m chunks.<br>1,219,854 trees, LOD0/LOD1, density thinning.<br>No grass, shrubs or broadleaf trees. | Fast. Only one species. |
| 8 | Traffic | `TrafficSpawner` + `TrafficVehicle` exist: route-following, lane, gap keeping, honking, a ±1.5 km pool. | **Not in the Kangra scene.** It has no vehicle prefabs and follows only the main route. |
| 9 | Pedestrians / passengers | `PassengerManager`, `Passenger`, `BusStop` (15 real OSM stops). | **No pedestrian system.** `PassengerManager` is not on the Kangra bus. |
| 10 | Weather | `DayNightWeather`: Clear / Rain / Mist, fog, wet-road smoothness, rain particles. | **Not in the Kangra scene.** |
| 11 | Day/night | Same script: an hour value, sun rotation and night lights. | **Not in the Kangra scene.** Too simple for the target (one sun path, no moon). |
| 12 | Vehicle (player) | `BusController`: wheel colliders, gearbox, retarder, air brakes, engine states. Door, lights, a 44k-triangle Blender-built HRTC-style model. | Works. Materials are flat colours, with no textures or dirt. |
| 13 | Audio | `BusAudioManager` (one manager, 13 sources, 6 emitters), `BusAudioConfig`. All 19 sounds are generated placeholders. | Works (previous milestone) |
| 14 | Camera | `BusCamera`: Chase / Cabin / Orbit / Door, drag-look, obstacle avoidance. | No suspension or vibration feel yet |
| 15 | Android | IL2CPP ARM64, Vulkan + GLES3, API 26+, ASTC 6×6 overrides (texture caps 1024/2048), baked collision meshes, landscape, offline (no internet permission). | Builds. **Never run on a phone.** |
| 16 | Performance (editor, desktop quality) | ISBT 19.7 ms per frame, 2,982 batches, 9.4M triangles.<br>Town 18.5 ms, 2,952 batches.<br>Highway 14.9 ms.<br>Kangra 9.4 ms.<br>Graphics memory 1.46 GB. | Desktop-heavy. The phone profile cuts this by 4–6× (see §5). |
| 17 | APK | 301.9 MB before this milestone. | Large, mostly the 4097² terrain and the building meshes |
| 18 | Major bottlenecks | See §2 | |
| 19 | Missing systems | See §3 | |
| 20 | Implementation order | See §6 | |

**What is reused rather than rebuilt:**
- the OSM, Copernicus and Microsoft pipeline
- road dressing
- the building generator
- `ForestRenderer`
- `BusController`, `BusAudioManager` and `BusCamera`
- `TrafficSpawner` and `TrafficVehicle`, which get extended rather than replaced
- `DayNightWeather`, which gets extended and put into the scene
- `PassengerManager` and `BusStop`
- `SaveData`
- `MobileQuality`, which now holds the graphics profiles

**Leave untouched:** the bus physics, the gearbox, the audio architecture, the OSM route and stop data, and the attribution.

## 2. Problems found by measuring, most serious first

1. **Route drivability (gameplay, pre-existing).** A scan of all 18.2 km in 1 m steps across the bus's wheel tracks found **77 places where a surface stands ≥0.15 m above the road**:
   - **48** are terrain poking through the road surface at lane edges.
   - **29** are joining side roads or station aprons at the wrong height.
   - The worst is **+1.75 m at 8.87 km**. The ISBT apron is +1.48 m; the side road at **6.18 km** is +0.50 m.
   - The test autopilot hits the 6.18 km ledge at 64 km/h, deflects and stops dead against a building.
   - The old validator check ignored roads and terrain, so it reported 0.
   - The validator now has a **Ledges** check, which **FAILS (77)**.
2. **Terrain looked like frost or snow.** All six terrain layers used *smoothness from albedo alpha*, which compresses to 1.0. *(Fixed in Milestone 1.)*
3. **Milky cabin glass.** The glass was double-sided with outward normals, and URP's "Preserve Specular" blending added the full lit colour of the glass regardless of its opacity. *(Fixed in Milestone 1.)*
4. **Overexposed, oversaturated grade:** post exposure +0.25, contrast +12, saturation +8. *(Re-graded in Milestone 1.)*
5. **Flat materials:** no roughness or AO maps on any world material, and no normal map on facades. *(Fixed in Milestone 1 for road, shoulder, concrete, wall, roof and facades.)*
6. **Draw calls at desktop quality:** about 3,000 batches and 9M triangles in town. The phone profiles bring this to 391–998 batches (see §5).
7. **Terrain painting:** large bare-earth (ForestFloor/Gravel) areas beside roads in towns. A human-scale grass/scrub/dirt mix is missing.
8. **Facade monotony:** one atlas, 4 colours, flat roofs, few rooftop details (water tanks only).
9. **Systems not in the scene:** traffic, weather/day-night and passengers exist as scripts, but none run in the shipped scene.

## 3. Missing for the target vision

- Traffic vehicles: models, pooling, lanes on the whole network, junctions, signals.
- Pedestrians.
- A 24-hour sky/sun/moon cycle.
- Weather visuals: rain on the windscreen, wipers, wet roads, puddles, spray.
- Street, building and shop lights at night.
- Broadleaf trees, shrubs and grass.
- Camera motion: suspension, vibration.
- Environmental and traffic audio.
- Licensed audio.
- A settings UI scene.
- Real-device performance data.

## 4. Render pipeline decision: stay on URP

Nothing found in the audit needs HDRP. The biggest visual problems were configuration bugs (terrain gloss, glass blending, grade) and missing material maps. All of these are fixed within URP at no extra GPU cost.
- HDRP does not run on most Android phones.
- Migrating would discard the mobile path, which is the project's first priority.

**Recommendation:** stay on URP. Get the remaining realism from:
- materials and textures
- terrain painting
- geometry variety
- light and reflection probes
- a proper sky/sun model
- measured post-processing

## 5. Performance baseline and budgets

Measured in the editor in Play mode on the development Mac, chase camera. Frame times include editor overhead. Use them only for comparison.

| Profile | Town (1.25 km): batches / SetPass / triangles | Highway (8 km): batches / triangles | Trees drawn (town) |
|---|---|---|---|
| Low | 391 / 27 / 0.58M | 455 / 1.16M | 1,539 |
| Medium (phone default) | 714 / 50 / 1.61M | 675 / 2.02M | 5,945 |
| High | 998 / 50 / 2.40M | 846 / 2.46M | 11,344 |
| Ultra (desktop/editor) | 2,995 / 86 / 9.13M | 2,296 / 7.15M | 18,333 |

**Proposed phone budgets (Medium).** These are targets to confirm on hardware, not measurements:
- ≤ 800 batches
- ≤ 2M triangles
- 30 fps on a mid-range 2022 phone
- ≤ 1.5 GB RAM
- ≤ 16 audio sources

**Next step:** measure the real numbers with the development APK on a phone. Build it from **Bharat Bus → Build Android APK (Development, profiling)**; a three-finger tap shows the overlay.

## 6. Milestones

Each milestone ends with these checks:
- compile
- world validator
- Play-mode drive
- the 25-step audio/bus test
- editor benchmark at the 4 fixed points (ISBT 60 m, town 1.25 km, highway 8 km, Kangra 18.08 km)
- an APK build when runtime cost changes

**Rollback** for every milestone is the same:
- The tools only edit generated assets and scene components, so restore the Milestone's listed files and re-run its menu step.
- The project is not under git. **Putting it under version control is strongly recommended before Milestone 2.**

### M1: Photorealistic graphics foundation (done in this session, see §7)

### M0b: Route drivability fix (PASSED 2026-12-04, see §8)

**Objective:** 0 ledges in the carriageway. The validator "Ledges" check must PASS without hiding any data.

**Files to inspect:**
- `OSMImporter.PrepareRoads` (junction height matching)
- `RoadDressing` (`CoversMainCarriageway`, skirts)
- `KangraWorldBuilder` (terrain flattening under roads)

**Changes:**
- Lower the terrain under every road footprint plus a margin.
- Clamp joining road ends to the main carriageway height within the junction radius.
- Blend the station apron edges.

**Assets:** none.

**Expected result:**
- no bumps or crashes
- roads no longer "swallowed" by terrain at their edges

**Performance:** none.

**Validation:**
- ledge scan = 0
- the autopilot drives the full 18 km at the speed limit without stopping

**Android:** none (geometry only).

**Rollback:** re-run the previous world build.

### M2: Living traffic (phase 2)

**Objective:** traffic on the real route, then the network.

**Files:**
- extend `TrafficSpawner` and `TrafficVehicle`, not new managers
- `RoutePath` gets lane data
- `MobileQuality` gets traffic density

**New:**
- per-class vehicle profiles (mass, acceleration, braking, wheelbase): car, SUV, taxi, truck, bus, auto-rickshaw, motorcycle
- original, low-poly, non-branded models generated in Blender (like the bus)

**Assets:** about 7 vehicle models with LOD0/LOD1, sharing one atlas material.

**Behaviour:**
- following distance and slowing in curves (already present)
- indicators and brake lights
- overtaking only where sight distance allows
- junction yield

**Traffic lights:** only where OSM has `highway=traffic_signals` on the route. No invented signals.

**Performance budget:** Medium ≤ 12 vehicles in view, pooled, about 60 batches.

**Validation:**
- no vehicle inside the player
- no permanent blocking
- flips = 0 in a 10-minute soak test

**Android:** check frame time with the development APK.

### M3: Day/night (phase 3)

**Objective:** a 24 h cycle that keeps the realism of M1.

**Files:**
- extend `DayNightWeather` and put it in the Kangra scene
- the sun/moon from the real latitude (32.2° N) and date, using a solar position formula
- sky exposure curve
- `BusLights` night defaults

**New:**
- street lights only at OSM `highway=street_lamp` positions, or along town roads labelled APPROXIMATION
- emissive window masks in the facade atlas, with about 25% lit at random

**Performance:**
- no realtime additional lights on Low/Medium (emissive + baked)
- High allows 4 per-object lights

**Validation:** sunrise, noon, sunset and night captures; HUD and lights work.

**Android:** test the night scene frame time.

### M4: Weather (phase 4)

**Objective:**
- clear → cloudy → rain → mist transitions over 60–120 s
- wet roads (the smoothness and darkening path already exists in `DayNightWeather`)
- windscreen drops and wipers in the cabin
- tyre spray

**Rule:** physics grip changes only through `BusController`'s existing friction parameters.

**Performance:** one rain particle system attached to the camera; the windscreen effect on one quad.

### M5: World life (phase 5)

**Objective:**
- pedestrians at real stops and stations (pooled, simple animation, LOD)
- `PassengerManager` on the bus, using the existing passenger architecture
- `AnimalAI` placement away from fast roads
- parked vehicles at stations
- ambience audio zones (forest/town/station) through `BusAudioManager`'s environment category

### M6: Vehicle realism (phase 6)

**Objective:**
- textured bus materials: paint with clearcoat-like smoothness, a dirt mask, rubber, chrome
- interior textures
- mirrors as cheap render textures on High only
- traffic vehicle materials

### M7: Advanced polish (phase 7)

**Objective:**
- a height-fog/haze shader for mountain depth
- cloud shadows
- terrain repaint for biomes: grass/scrub/agriculture from slope, elevation and OSM `landuse`; broadleaf trees and shrubs added to `ForestRenderer` as extra prototypes
- facade atlas v2: more colours, materials and rooftop details
- road decals: patches, oil, tyre marks

## 7. Milestone 1 result: graphics foundation

**What changed.** No map regeneration and no new geometry. Everything runs from **Bharat Bus → Graphics → Apply Graphics Foundation**, and it also runs automatically during "Prepare Kangra Scene For Mobile".

| Change | Detail |
|---|---|
| Terrain smoothness | 6 terrain layers: smoothness source Albedo-alpha → Constant (0.05–0.14; snow 0.32) |
| Terrain mask maps | Added from the CC0 ARM textures: AO and real roughness. Used on High/Ultra; Low/Medium use a lite terrain material without them, which is cheaper on phones. |
| World PBR | Road, concrete, shoulder, wall and roof: metallic/smoothness + occlusion maps packed from the CC0 ARM textures (`Tools/Art/make_pbr_masks.py`) |
| Building facades | New normal map + gloss mask derived from the procedural atlas: window glass reflects the sky, frames and sunshades are raised, shop openings recessed, shutters semi-metallic |
| Bus glass | Single-sided outside. The cabin camera swaps in inner glass with no reflections and alpha blending. |
| Grade | Exposure +0.25 → 0, contrast 12 → 6, saturation +8 → −4, bloom 0.25 → 0.15, vignette 0.18 → 0.12. Haze colour neutralised. |
| Reflection probes | Baked at Dharamshala ISBT and Kangra bus stand (128 px HDR) |
| Graphics profiles | Low / Medium / High / Ultra in `MobileQuality` (saved in `SaveData`). They control render scale, shadows, MSAA, SSAO, bloom, trees, LOD, terrain detail and material, view distance and cull distances. Automatic choice on phones from RAM, **not yet calibrated**. "GFX" button on the touch UI; the settings dropdown uses the same profiles. |
| Performance overlay | `PerfOverlay`, development builds only: F2 or a three-finger tap. Shows FPS, frame/CPU/GPU time, batches, SetPass, triangles, memory, trees/chunks, traffic, profile, weather. |
| Development APK | New menu item, `BharatBusSimulator_dev.apk` (frame timing on) |
| Validator | 5 new checks: terrain smoothness, terrain variants, glass, probes, ledges |
| Editor pipeline | The APK builder always restores the desktop URP asset afterwards |

**Measured before → after.** Editor, Ultra, same 4 viewpoints:
- ISBT: 2,982 → 3,029 batches, 9.38M → 9.47M triangles.
- Town: 2,952 → 2,993 batches.
- Highway: 2,299 → 2,297.
- Kangra: 2,029 → 2,008.
- Graphics memory: 1,459 → 1,488 MB.
- **The material upgrade costs no extra draw calls.** The +1% batches/triangles at the ISBT is the probe and lighting variation. Frame time is unchanged within editor noise (19.7 → 19.9 ms at ISBT, 18.5 → 18.4 ms in town).

**APK:** 301,907,215 → 307,496,999 bytes (**+5.3 MB, +1.9 %**). The increase is the new 2k mask and normal maps (ASTC 6×6) plus the lite terrain material's shader variants. The build succeeded in 1.9 min. Not yet run on a phone.

**Regression checks:**
- The 25-step bus/audio test gives the same 23/25 as before this milestone, with the same two steps failing (8 retarder, 23 downhill; both read retarder 0.00).
- The run ended with the bus on its side. A separate roll log of the same drives did not reproduce the rollover, but did show the autopilot hitting the 6.18 km ledge.
- So the ledges are confirmed to break the step-3 drive. Whether they also cause steps 8/23 and the rollover is **not proven yet**. Re-test after M0b.
- Glass swap, GFX cycling, toast message, save and overlay all verified in Play mode.
- After Play mode the URP asset is restored exactly (scale 1, 350 m, 4 cascades, MSAA 4).
- 0 console errors.

**Not done in M1 (deliberately):**
- terrain repaint and biomes
- new trees or shrubs
- facade atlas v2
- height fog
- bus textures and dirt

These need new assets or generation passes and are planned for M6 and M7.

## 8. Milestone 0b result: route drivability: **PASS** (2026-12-04)

The world validator's overall result is **PASS**. Route ledges are **0**. The full-route drive and the 6.18 km test pass, with 0 console errors. M2 may start (after the user-queued M8 navigation and bus-realism briefs).

### What was built
- **Smooth roads** (user request: "turns should be smooth curves like real roads").
  - `OSMImporter`: centripetal Catmull-Rom through every OSM node, adaptive 1.5 m / 4 m step.
  - Way-to-way joints are C1-continuous.
  - Bends tighter than 10 m centreline radius are relaxed by up to 3 m. Junction nodes and way ends stay fixed. OSM node positions are unchanged (DERIVED).
- **Build-time conformity** (`Editor/RoadTerrainConformity.cs`, menu *Bharat Bus/Roads/Fix Road–Terrain Conformity (M0b)*, also runs inside the import).
  - **Earlier stages:**
    - station terrace (ISBT crossfall 30.6% → 0%)
    - single-lane width
    - unfold
    - hairpin widening, plus inside-edge prop set-back
    - shoulder levelling
    - mitred joints
    - junction dominance passes
    - re-weld
    - shoulders under carriageway
  - **Route lane flatten**, then markings follow:
    - **Vertical profile:**
      - the lane gets a smoothed profile (±5 m, three passes);
      - it is raised where another carriageway stands over it (339 m of route, up to 0.59 m);
      - everything in the lane within 0.8 m, and anything over it up to 2.5 m, is set to that profile.
    - **Edge cases:**
      - the lane's own sagging edge columns are lifted;
      - visible vertices of a column are snapped individually (fixes weld mismatches);
      - shoulder and skirt corners that climb out of or hang into the lane slide sideways to its edge (no height change);
      - side-road shoulders reaching up to 2 m beyond the lane come down.
    - Everything else ramps back to its own level over 20 m.
  - **Buildings kept 0.4 m clear of the route carriageway.** 3,144 vertices in 97 meshes. OSM footprints stood up to 0.6 m inside the estimated width (DERIVED).
  - Terrain is lowered only. It is raised only under aprons and widened hairpins.
  - **Route heights snap to the topmost road surface.** This fixes a 1.6 m fake dip where the route followed a yard road buried under the ISBT terrace.
- **Validator** (`WorldValidator.RouteSurfaceScan`): topmost surface every 0.5 m along × 0.5 m across. Tolerance: 0.05 m warning, 0.15 m fail. New check: buildings clear of the route carriageway.

### Geometry: before → after
| Measure | Original straight world | Smooth world, no conformity | **M0b** |
|---|---|---|---|
| Ledge sites ≥ 0.15 m | 103 (47 terrain through road) | 45 | **0** |
| Worst step in the wheel tracks | 1.75 m | | **0.10 m** (warning band) |
| Terrain through road | 47 | | **0** |

- The Bus Stand Road fork (270–310 m) was the hardest site: three overlapping meshes and a 1.6 m height difference between branches. It is fixed by the lane rules above.
- **Tried and reverted:** pulling down triangle corners outside the lane corridor (18–52 sites).
- **Two bugs found and fixed on the way:**
  - corridor sampling skipped cells on diagonals;
  - a skirt vertex could lift its whole column.

### Route checks
- **Route:** 18,218 m. Scan every 0.5 m along × 0.5 m across, ±(width/2 − 0.5 m).

| Check | Result |
|---|---|
| Ledges | **PASS** (0) |
| Wheel tracks | **PASS**: 427,302 samples, 0 fails, 89 warnings, worst 0.10 m |
| Road + shoulder edges | **PASS**: 71,143 samples, worst −0.03 m |
| Junctions (61 sites) | **PASS**: worst 0.10 m |
| **Dharamshala ISBT** (station + 40 m) | **PASS**: worst 0.02 m (was 52 fails) |
| **Kangra Bus Stand** | **PASS**: worst 0.01 m |
| Route bus stops (13 real OSM stops) | **PASS**: worst 0.10 m |
| Buildings clear of the carriageway | **PASS** (0) |

### Gameplay (real bus physics, unchanged; test autopilot at 4× time scale)
- **Full route, ISBT 60 m → Kangra arrival zone: PASS.**
  - 0 impacts, 0 launches, 0 stuck, 0 rollovers, 0 non-road contacts, 0 wheels on terrain over road.
  - Maximum speed 59 km/h (OSM limit 60). Maximum roll 10.3°.
  - Average speed 29–45 km/h per segment.
- **6.18 km test at 64 km/h: PASS 3/3** (62–64 km/h, 0 airborne frames, no events). Also PASS at 74 km/h earlier.
  - The pass starts at 6,138 m on the straight through the junction.
  - The R 29 m bend at 6,200 m cannot be taken at 64 km/h by any coach.
- **Hairpin 6.55 km** (stuck before M0b): passes at walking pace, as a driver would.
- **Kangra bay:** no contact when entering the bay as a driver would (centre of the yard, ≤ 15 km/h).
- **Console: 0 errors.**

### Performance (editor, Ultra, same 4 points as §7)
| Point | M1 | M0b |
|---|---|---|
| ISBT | 19.9 ms, 9.4 M tris | **24.5 ms, 13.9 M tris** |
| Town | 18.4 ms | **21.7 ms** |
| Highway | 14.9 ms | **18.3–21.5 ms** (3 runs, noisy) |
| Kangra | 9.4 ms | **9.7–10.7 ms** |

- Graphics memory 1.46 → 1.33 GB.
- **Cause (measured):** road mesh triangles went from 1,463,669 to 3,260,537 (×2.2). This comes from the smooth-curve tessellation and is drawn again in each shadow cascade.
- **Follow-up (not done):** chord-error-based resampling instead of a fixed 1.5 m step on bends, and roads out of the far shadow cascades.
- **Not measured on a phone yet.**

### Files changed
- Code:
  - `Assets/BharatBus/Editor/RoadTerrainConformity.cs` (new)
  - `Assets/BharatBus/Editor/WorldValidator.cs`
  - `Assets/BharatBus/Editor/OSMImporter.cs`
- Generated by the tools:
  - `Generated/Kangra/Road_*`, `RoadMarkings_*`, `RoadProps_*`
  - building meshes near the route
  - `Generated/World/Terrain_Kangra.asset`
  - `Scenes/HP_Kangra.unity`
- Backups:
  - `Backups/M0b_2026-12-03/` (original straight world)
  - `Backups/PreSmoothRoads_2026-12-04/`
  - `Backups/RawSmooth_2026-12-04/` (smooth world before conformity; the base the tool runs on)
  - **`Backups/M0bPass_2026-12-04/`** (this passing generation)
# B3 — Bharat Bus Simulator: Heavy Intercity Coach Physics & Suspension Upgrade

You are working on my existing **Bharat Bus Simulator** project in Unity 6.

The goal is to improve the driving physics so the existing bus behaves more like a heavy Indian intercity highway coach travelling through the roads of Kangra, Dharamshala and Himachal Pradesh.

This is an incremental upgrade to the existing project. Do not rebuild the vehicle controller or replace working systems.

## 1. Current project baseline

- Unity: 6000.0.85f2
- Render pipeline: URP 17.0.4
- Platform: Android-first, offline-first
- Existing vehicle controller: `BusController`
- Existing wheel physics: WheelColliders
- Existing gearbox, retarder, braking and steering systems
- Existing camera: `BusCamera`
- Existing audio: `BusAudioManager`
- Exterior upgrade: B1 completed
- Cockpit and passenger cabin: B2 completed
- Offline navigation: M8 completed

Latest known-good APK:

`~/Downloads/BharatBusSimulator.apk`

Latest APK size: approximately 470.68 MB.

B1 and B2 have passed Unity Editor tests. No physical Android validation has been performed yet.

## 2. First step: inspect before changing anything

Before implementing anything, inspect:

- `BusController`
- WheelCollider configuration and suspension settings
- Rigidbody mass, center of mass and inertia
- Existing steering and gearbox calculations
- Acceleration and braking logic
- Retarder behaviour
- Existing vehicle constraints and ground-contact logic
- `BusCamera`
- Existing vehicle tests
- Kangra driving scene and road geometry
- Existing save/configuration systems

Identify what already exists and what is missing.

Create a short audit report:

`Docs/B3_PHYSICS_AUDIT.md`

Document the current physics architecture, existing parameters, problems observed and proposed changes.

Do not make assumptions about the existing implementation. Read the actual code.

## 3. Heavy-coach suspension behaviour

Improve suspension behaviour while preserving the existing WheelCollider-based vehicle physics unless the audit proves a specific limitation that requires a targeted change.

Implement or improve:

### A. Body roll

- The coach should lean naturally when turning.
- Body roll should depend on speed, steering input and lateral acceleration.
- Slow turns should produce limited body movement.
- Faster turns should produce more noticeable but controlled body roll.
- Avoid exaggerated leaning that makes the bus look unstable.
- The body must return smoothly to its normal position after a turn.

### B. Braking dive

- During hard braking, the front of the coach should dip slightly.
- The rear should respond with believable weight transfer.
- Normal braking should produce subtle movement.
- Emergency braking should produce a more noticeable response.
- The body should recover smoothly after braking.

### C. Acceleration squat

- Under acceleration, the rear should compress slightly.
- The front should respond naturally.
- Do not make the bus bounce excessively when accelerating.

### D. Suspension travel

- Improve suspension response over uneven road surfaces.
- Support controlled compression and rebound.
- Avoid excessive bouncing after bumps.
- Prevent visible wheel/body clipping.
- Preserve correct tyre contact with the road.
- Avoid introducing instability at higher speeds.

### E. Vehicle weight and inertia

Review the existing Rigidbody configuration.

If changes are needed, calibrate:

- Vehicle mass
- Center of mass
- Inertia tensor
- Suspension spring and damper values
- Suspension distance
- Wheel friction curves

Do not blindly increase vehicle mass or stiffness.

The objective is believable heavy-coach behaviour, not simply making the bus harder to turn.

## 4. Himachal road driving behaviour

Test the bus on existing roads in the Kangra scene.

Pay particular attention to:

- Tight mountain turns
- Hairpin bends
- Uphill climbs
- Downhill sections
- Uneven road surfaces
- Normal highway driving
- Hard braking before turns
- Low-speed manoeuvring

The bus should feel heavy and stable without becoming unresponsive.

Avoid unrealistic behaviour such as:

- Sudden body rotation
- Wheel lifting during ordinary turns
- Excessive sideways sliding
- Sudden suspension bouncing
- Uncontrolled movement on downhill sections
- Vehicle launching or flipping over minor road imperfections

Do not modify road geometry or navigation data as part of this milestone unless a specific physics issue requires it.

## 5. Steering and stability

Improve steering behaviour only where the audit identifies a genuine issue.

Check:

- Steering response at low speed
- Steering response at highway speed
- Steering return-to-center behaviour
- Stability during lane changes
- Steering response on hairpin bends
- Body roll relationship with steering input

Preserve the existing B1 steering-wheel animation.

The steering wheel must continue to reflect actual front-wheel steering angle using the existing visual ratio.

Do not change the visual steering ratio simply to make the vehicle appear more realistic.

## 6. Passenger and cabin movement

The B2 interior is already implemented.

If appropriate, introduce subtle body movement that is visible from the existing cabin camera:

- Small body movement during acceleration
- Slight forward movement during braking
- Controlled lateral movement during turns
- Suspension response over road irregularities

Do not individually animate 45 passenger seats.

Do not introduce passenger models or new passenger simulation in B3.

Preserve the dashboard, steering wheel, instruments, camera positioning and existing cabin geometry.

## 7. Camera behaviour

Inspect `BusCamera`.

If necessary, introduce subtle camera response to vehicle movement.

Requirements:

- Avoid excessive camera shaking.
- Avoid camera clipping through the dashboard.
- Preserve all existing camera modes.
- Preserve the B2 driver eye position and cockpit visibility.
- Keep navigation HUD elements readable.
- Do not introduce unnecessary camera lag.

Camera movement must be configurable and must not change the underlying vehicle physics.

## 8. Mobile performance

This is an Android-first simulator.

Requirements:

- Avoid unnecessary per-frame allocations.
- Avoid expensive physics calculations.
- Avoid adding unnecessary Rigidbody components.
- Avoid excessive FixedUpdate processing.
- Avoid expensive raycasts unless genuinely required.
- Keep physics calculations deterministic and stable.
- Do not introduce internet dependencies or INTERNET permission.
- Preserve existing mobile quality profiles.

Prefer simple, efficient calculations using existing physics data.

## 9. Testing requirements

Create or extend tests in the existing test architecture.

Test the following:

1. Vehicle remains stable during straight-line driving.
2. Body roll increases appropriately during turns.
3. Body roll returns smoothly after steering is released.
4. Braking produces controlled front suspension compression.
5. Acceleration produces controlled rear squat.
6. Suspension responds to uneven roads.
7. Suspension does not produce excessive bouncing.
8. Wheels maintain appropriate road contact.
9. No wheel/body clipping.
10. No vehicle launching on ordinary road surfaces.
11. No unexpected vehicle flipping.
12. Low-speed steering remains controllable.
13. Highway-speed steering remains stable.
14. Existing braking behaviour is preserved.
15. Existing gearbox and retarder functionality is preserved.
16. Existing navigation remains functional.
17. Existing cockpit and exterior remain intact.

Run all existing relevant tests:

- BusVisualTests
- NavigationTests
- Any existing vehicle physics tests

Do not weaken existing assertions merely to make tests pass.

## 10. Before-and-after evidence

Capture comparable screenshots or recordings showing:

- Straight driving
- A left turn
- A right turn
- Hard braking
- Acceleration
- Suspension response on uneven roads

Save evidence under:

`Docs/Screenshots/B3/`

Create:

`Docs/B3_HEAVY_COACH_PHYSICS.md`

Include:

- Initial physics audit
- Files changed
- Parameters before and after
- Explanation of each physics improvement
- Test results
- Performance observations
- Remaining limitations

## 11. Strict preservation requirements

Do not:

- Rebuild `BusController` from scratch.
- Replace the existing WheelCollider system without strong technical justification.
- Change the B1 exterior model.
- Change the B2 cockpit or passenger cabin.
- Break the steering-wheel animation.
- Break dashboard instrument readings.
- Break the navigation system.
- Change route geometry.
- Remove existing tests.
- Introduce fake vehicle telemetry.
- Claim that the vehicle is physically accurate to a real Volvo coach without validated reference specifications.
- Claim Android testing has passed without testing an actual Android device.

Use existing architecture and make the smallest necessary changes.

## 12. Final completion report

At completion, provide:

1. Initial audit findings.
2. Physics improvements implemented.
3. Exact files modified.
4. Important physics parameters before and after.
5. Test results with pass/fail counts.
6. Driving scenarios tested.
7. Performance impact in Unity Editor.
8. APK size and build status, if a new APK is built.
9. Confirmation that the release APK has no INTERNET permission.
10. Remaining limitations.
11. Whether physical Android testing is still pending.

**Success criteria:** The bus should feel like a heavy intercity coach driving through Himachal roads, with believable suspension, weight transfer, body roll and braking response, while all B1, B2 and M8 systems continue working.

Start with the audit. Do not begin implementation until you understand the existing physics architecture.
## 9. M8 result: offline real-time navigation: **PASS** (Editor) (2026-12-04)

The full write-up is in `Docs/NAVIGATION.md`. The Google SDK assessment is in `Docs/GOOGLE_NAVIGATION_SDK_ASSESSMENT.md`: not suitable (no offline mode, billing per trip, large-vehicle routing only in the US and Japan, commercial turn-by-turn use only).

**What was built:**
- The `RoutePath` (from OSM) stays the single source of truth.
- `NavMapData` is baked from the same `kangra.osm` and terrain. The projection check gives a mean offset of 0.30 m.
- The HUD has:
  - a maneuver card
  - a route panel with stops and ETA
  - a heading-up minimap with elevation, gradient, road and OSM speed-limit
  - a full north-up map with an elevation profile
  - a trip summary
  - Day/Sunset/Night themes
- Cues go through `BusAudioManager` (generated chimes, voice-pack ready).

**Validation:**
- `Tools/Tests/NavigationTests.cs`: 30 PASS, 0 FAIL, 1 N/A (rain: no weather system until M4).
- Night theme verified through the override; automatic switching awaits M3 `DayNightWeather`.
- Console: 0 errors.

**Builds:**
- Release APK 462 MB (no INTERNET permission).
- Dev APK 493 MB.
- Navigation adds about 3.4 MB.

**Not done:**
- On-phone FPS, CPU, memory and battery: not measured, no device connected.
- Real voice clips.
- 3D navigation view (the 2D topographic map is the mobile fallback).

**M0b follow-up found here:** road meshes are +152 MB in the build since M1, from the smooth-curve tessellation. Fix this before the APK grows further:
- chord-error resampling (fewer points on gentle bends);
- mesh vertex compression for generated road meshes.

**Proposed next** (from the user's Bus Masters India layout reference, ideas only, no assets):
- an optional round top-left cluster (minimap, speed, gear, distance to go);
- in-world route chevrons at junctions and yard exits;
- explicit D/R and an engine-start screen in the bus-realism brief.

