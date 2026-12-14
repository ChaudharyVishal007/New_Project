# Bharat Bus Simulator: Project Report

*Status as of 3 December 2026. This report was written by checking the actual project files and the running Unity editor.*

---

## 1. Summary

**What it is:** a realistic Indian bus-driving simulator built in Unity. The first map is **Kangra district, Himachal Pradesh**, made from real-world data. The player drives an **HRTC Volvo** coach on real hill roads around Dharamshala.

**Target:** **Android first**, and **fully offline**: no server, no login, no ads, no internet permission.

**Overall progress: about 35% toward a shippable version 1.** The technical foundation is largely done:
- the real-terrain map pipeline
- the bus model
- realistic drivetrain physics
- touch controls
- a one-click Android APK build

Most of the gameplay is still missing. Traffic, passengers, fares, menus, sound and the career loop exist as scripts but are not yet connected to the Kangra scene.

**Latest build:** `BharatBusSimulator.apk` (165 MB, ARM64, Android 8.0+), built 3 Dec 2026. **It has not yet been tested on a real phone.**

---

## 2. Tech stack

| Area | Choice |
|---|---|
| Engine | Unity **6000.0.85f2** (Unity 6 LTS), upgraded from 6000.0.23f1 on 3 Dec 2026 |
| Rendering | URP 17.0.4, linear colour space |
| Graphics profiles | Desktop: `URP_Kangra` (HDR, MSAA 4×, SSAO, 350 m shadows, 4 cascades). Android: `URP_Kangra_Mobile` (no MSAA or SSAO, 0.8 render scale, 120 m shadows, 2 cascades) |
| Physics | PhysX with WheelColliders, 100 Hz fixed step (0.01 s), vehicle substeps |
| Android | IL2CPP, ARM64 only, Vulkan with OpenGL ES 3 fallback, minimum API 26, landscape only, debug-signed |
| Input | Classic Input Manager (keyboard, gamepad, touch buttons, on-screen steering wheel, tilt) |
| UI | uGUI. The mobile HUD uses built-in UI Text, because TextMeshPro's essential resources are not imported yet |
| Saves | Local `SaveData` (JSON, PlayerPrefs) |
| External tools | Blender 5.2 (procedural bus model), GDAL (elevation data processing), Python with Pillow (UI art) |
| Editor automation | Unity CLI plus the **Unity Pipeline** package (1.0.1), so an AI agent can compile, run C#, take screenshots and build from the command line |

**Data sources (attribution required in the game):**
- Roads, buildings and bus stops: **OpenStreetMap**, © OpenStreetMap contributors, ODbL licence.
- Elevation: **Copernicus GLO-30** 30 m DEM, © DLR/ESA.
- Textures and sky: **Poly Haven**, CC0.

---

## 3. Architecture

### 3.1 Folder layout

```
BharatBusSimulator/
├─ Assets/
│  ├─ Scenes/
│  │  └─ HP_Kangra.unity                  ← the only scene in the build right now
│  └─ BharatBus/
│     ├─ Scripts/                         ← runtime game code (C#)
│     │  ├─ Core/        GameManager, BusInput, SaveData, FloatingOrigin, Compat
│     │  ├─ Bus/         BusController (drivetrain physics), BusDoor, BusLights, BusAudio, LiveryLoader
│     │  ├─ Camera/      BusCamera (chase/cabin/orbit/door), MinimapCamera
│     │  ├─ Road/        RoutePath, TollLane, TriggerRelay
│     │  ├─ Passengers/  BusStop, Passenger, PassengerManager
│     │  ├─ Traffic/     TrafficVehicle, TrafficSpawner
│     │  ├─ World/       AnimalAI, DayNightWeather
│     │  ├─ Locations/   LocationDatabase
│     │  ├─ UI/          HUD, MainMenu, LocationSelectUI, LocationCard, GarageUI, SettingsMenu,
│     │  │               PauseMenu, SceneLoader, MobileButton, SteeringWheelUI, MobileControlsLayout
│     │  └─ Mobile/      MobileDash, MobileQuality                       (new)
│     ├─ Editor/                          ← build-time tools (menu "Bharat Bus/…")
│     │  ├─ KangraWorldBuilder.cs   real-terrain world generator                  (new, 811 lines)
│     │  ├─ OSMImporter.cs          OpenStreetMap roads/buildings/route/stops      (kit)
│     │  ├─ HRTCBusBuilder.cs       imports the HRTC Volvo model onto the bus     (new)
│     │  ├─ AndroidBuilder.cs       one-click Android APK                          (new)
│     │  ├─ TestSceneBuilder.cs     bus assembly + flat test track                 (new)
│     │  ├─ BusSetupWizard.cs, LocationDatabaseCreator.cs                          (kit)
│     ├─ Art/   Textures, Sky (HDRI), Trees, Bus (FBX + materials), UI (touch sprites, app icon)
│     └─ Generated/  World (terrains, URP assets, materials, terrain layers), Kangra (road/building meshes)
├─ MapData/        kangra.osm, DEM GeoTIFFs, height RAW files (source data, outside Assets)
├─ Tools/Blender/  build_hrtc_volvo.py   procedural bus model generator
└─ Docs/           this report
```

Code size: about 2,400 lines of runtime C# across 36 scripts, and about 2,400 lines of editor tooling across 7 scripts.

### 3.2 Runtime architecture

```
                ┌──────────────┐
 touch / keys → │   BusInput   │  (singleton: Throttle, Brake, Steer, Handbrake + events
 tilt / pad     └──────┬───────┘   Door, Horn, Camera, Lights, Pause…)
                       │
        ┌──────────────┼───────────────────────────────┐
        ▼              ▼                               ▼
┌───────────────┐ ┌───────────┐                  ┌────────────┐
│ BusController │ │ BusCamera │                  │ MobileDash │ speed / gear / RPM / retarder,
│  Rigidbody +  │ │ chase /   │                  │  + touch   │ steer-mode switch, RESET
│ 4 WheelCollid.│ │ cabin …   │                  │  controls  │
└──────┬────────┘ └───────────┘                  └────────────┘
       │ state: SpeedKmh, Gear, Rpm, Rpm01, Reverse, SlopePercent, RetarderOn, LocalAccel
       ▼
 HUD / BusAudio / PassengerManager (comfort from LocalAccel) / GameManager (damage, money, messages)

 RoutePath (centre-line of the NH503 route) → bus spawn, RESET snapping, traffic lanes, stop order
 GameManager (singleton) → damage, money, toasts; SaveData → persistent progress/settings
 MobileQuality → phone settings at startup (60 fps cap, tree/terrain distances, FXAA)
```

### 3.3 Driving physics (BusController)

The drivetrain is physically based, not arcade:

- **Engine:** torque curve of a Volvo D8K-class engine: 350 hp, 1400 Nm from 1200 to 1600 rpm, idle at 600 rpm, governed at 2200 rpm.
- **Torque converter:** up to 2.0× torque multiplication at stall (1700 rpm), and it locks up from 2nd gear.
- **Gearbox:** 6-speed automatic with ratios 3.36, 1.91, 1.42, 1.00, 0.75 and 0.62, final drive 5.29, 88% driveline efficiency. Shift points depend on throttle (early shifts when light, kick-down when full). Each shift cuts torque for 0.45 s.
- **Engine RPM** comes back from the rear wheels' speed through the gear ratios. Wheelspin, labouring on climbs and engine braking therefore come out of the model itself.
- **Retarder:** 2400 Nm on the propeller shaft. It engages automatically when coasting on slopes steeper than −3%, and over the first 35% of brake-pedal travel.
- **Vehicle:**
  - Mass 13.5 t (laden coach), with an inertia tensor of a 12 × 2.55 × 3.5 m box.
  - Centre of mass 0.95 m up and 0.5 m toward the rear.
  - Air drag ½ρCdA ≈ 3.3, rolling resistance 0.008.
  - Speed governor at 80 km/h, the Indian bus limit.
- **Steering:** rate-limited to 45°/s to imitate hydraulic power steering, with simple Ackermann geometry. The steering angle shrinks with speed (40° at low speed, 9° at speed).
- **Also:** anti-roll bars, hill-hold, automatic reverse (hold brake while stopped), and torque reduced by damage.
- **Wheelbase:** 6.0 m (front axle +3.3 m, rear axle −2.7 m), wheel radius 0.52 m, rear-wheel drive.

### 3.4 Content pipelines (reproducible)

**A. Kangra world:** menu `Bharat Bus → Build Kangra World`, about 40 s.
1. OpenStreetMap extract for bbox S 32.08, W 76.24, N 32.23, E 76.36: 29k nodes, 3.4k ways, 2,235 buildings, 39 bus stops.
2. Copernicus DEM processed with GDAL: no-data filled, then cropped and scaled to 16-bit RAW for two terrains:
   - **Main terrain:** 4097² heightmap over about 11.3 × 16.6 km, height range 380–4920 m.
   - **Backdrop terrain:** 2049² heightmap over about 41 × 46 km, showing the Dhauladhar range and its snow line. It has holes cut where it overlaps the main terrain.
3. OSMImporter carves roads into the terrain and builds:
   - road ribbon meshes (324 chunks)
   - buildings: extruded walls plus roofs, in 122 combined objects
   - the NH503 bus route (currently about 2.4 km), plus 3 bus stops on it
4. Terrain painting by slope, height, noise and road distance: grass, forest floor, rock, gravel and snow.
5. Procedural conifer trees (deodar, chir pine, young fir) using cards with LOD:
   - 1.18 million trees on the main terrain
   - about 210,000 trees on the backdrop
6. Lighting: HDRI sky, sun, exponential haze, and post-processing (ACES, bloom, colour adjustments, vignette).

**B. HRTC Volvo bus:** `Tools/Blender/build_hrtc_volvo.py`, run headless, about 10 s.
- Shape: Volvo 9400 proportions, 12 m long, 2.6 m wide, 3.6 m high, with a hollow shell and real window openings.
- Exterior:
  - flush glazing, raked windscreen with wipers, "rabbit-ear" mirrors
  - LED route board ("DHARAMSHALA"), headlights, tail lights and indicators
  - engine louvres, roof AC unit and luggage-bay panel lines
- Livery: HRTC-style white, blue and red, with "HRTC" lettering and a fleet number. The livery is approximate, not matched to a real photo.
- Interior: dashboard, gauges, steering wheel, driver's seat, 2+2 passenger seats, door steps and luggage racks.
- Polygon count: about 44k triangles in one mesh, plus a separate wheel mesh.
- Unity import:
  - URP materials are remapped by name, including transparent glass and emissive lights.
  - Marker empties make orientation and scale independent of FBX axis conversion.
  - Wheel visuals follow the WheelColliders.

**C. Android build:** menu `Bharat Bus → Build Android APK`, about 10 minutes.
1. Opens the Kangra scene, swaps in the HRTC bus, builds the touch UI and adds MobileQuality.
2. Temporarily uses the mobile URP asset, sets player settings, and builds `~/Downloads/BharatBusSimulator.apk`.
3. Restores the desktop graphics settings afterwards.

---

## 4. Progress by area

| Area | Done | Status |
|---|---|---|
| Toolchain: Unity, Android SDK/NDK, Blender, GDAL, editor automation | 95% | ✅ Working. Unity 6000.0.85f2 with Pipeline lets an agent build and test without manual clicks |
| Real terrain and map data pipeline | 75% | ✅ Real elevation, OSM roads and buildings, two-level terrain with Dhauladhar backdrop. ⚠️ Road edges show seams and ditches where they meet the carved terrain |
| Forest and vegetation | 60% | ✅ Dense conifer forests with LODs. ❌ No grass or bushes, no billboards; far too many trees for phones (1.4M total) |
| Buildings and towns | 25% | ⚠️ Plain extruded boxes with flat roofs from OSM. No Himachali architecture, shops, signs or props |
| Roads | 45% | ✅ Real road network carved into the terrain. ❌ No lane markings, crash barriers, retaining walls, milestones or signs. Seams to fix |
| Bus 3D model | 65% | ✅ Detailed exterior and interior, correct proportions and India layout (door left, driver right). ❌ Door, steering wheel, wipers and lights don't animate; no textures or dirt; livery approximate |
| Driving physics | 70% | ✅ Full drivetrain model, implemented and compiling. ⚠️ Not yet tuned by play-testing, especially on a phone |
| Cameras | 70% | ✅ Chase, cabin (driver's eye), orbit and door cameras exist; cabin view tuned to the new model |
| Mobile controls and dashboard | 60% | ✅ Steering wheel, arrows or tilt, pedals, handbrake, horn, camera, door and reset; speed, gear and RPM dashboard. ❌ No mirrors, indicator or lights buttons; not tested on a device |
| Mobile performance | 30% | ✅ Mobile URP profile and runtime limits. ❌ 1.18M trees and a 4097² terrain are too heavy; needs tree culling, impostors and possibly terrain streaming |
| Gameplay: passengers, tickets, stops | 15% | ⚠️ Scripts exist but aren't connected (0 PassengerManager in the scene; no passenger models) |
| Traffic AI | 10% | ⚠️ Scripts exist but aren't connected (0 TrafficSpawner; no vehicle models) |
| Animals, day/night, weather | 10% | ⚠️ Scripts exist but aren't connected |
| Bus sound | 5% | ⚠️ BusAudio script exists; no engine, horn or door sound clips; not on the bus |
| Bus lights and door | 10% | ⚠️ BusLights and BusDoor scripts exist; not on the bus |
| Menus and game flow (main menu, location select, garage, settings, pause, loading) | 10% | ⚠️ Scripts exist; no MainMenu scene; the build opens straight into Kangra |
| Career, economy, saves | 15% | ⚠️ SaveData and GameManager money and damage exist; no missions, duty schedule or progression |
| Licensing and credits screen | 0% | ❌ OSM, Copernicus and Poly Haven attribution must be shown in game (legal requirement for OSM) |
| Testing and QA | 5% | ❌ No device testing yet, no automated tests |
| Store readiness (signing key, AAB, privacy policy, store listing) | 0% | ❌ Currently a debug-signed APK for sideloading |

**Weighted overall: about 35%.**

---

## 5. Known issues

1. **Road seams:** gaps and sharp ditches where road meshes meet the carved terrain (visible on the NH503 near the spawn point).
2. **Route length:** the generated bus route is only about 2.4 km, with 3 stops, because the route builder's greedy chaining of NH503 ways stops early. It should follow the full Dharamshala corridor.
3. **Performance risk on phones:** 1.18M + 0.21M tree instances, a 4097² heightmap and 2k textures. The first APK is 165 MB. Frame rate on mid-range phones is unknown.
4. **Render pipeline reset:** after the Unity upgrade the project's default render pipeline was empty, so everything rendered magenta. It's fixed, and the Android builder now has a fallback. Whether the existing APK was affected needs a phone test.
5. **TextMeshPro essentials** are not imported, so the kit's TMP-based HUD and menus can't be used until they are.
6. **Input system:** the project uses the classic Input Manager only. Fine for now; migrating to the new Input System is optional.
7. **Livery and branding:** "HRTC" lettering and colours are approximations. Check trademark use before any public release.

---

## 6. Recommended next steps (in order)

1. **Test the APK on a real Android phone.** Measure frame rate, check controls, tune the steering and pedal feel.
2. **Mobile performance pass:**
   - thin trees to about 150–250k and add billboard impostors
   - lower the backdrop tree density
   - reduce terrain resolution or stream it in tiles
   - use ASTC texture sizes of 1k on mobile
3. **Fix the road:** blend road edges into the terrain, add shoulders and retaining walls, lane markings and crash barriers on hairpins. Extend the route to the full corridor with more real bus stops.
4. **Put the existing systems on the bus and scene:** BusDoor (animated door), BusLights, BusAudio (engine and horn clips), PassengerManager with simple passenger models, TrafficSpawner with 3–4 vehicle models (trucks, cars, other HRTC buses, bikes), cattle and dogs on the road, DayNightWeather.
5. **Game flow:** MainMenu scene, then location select (Kangra unlocked, others "coming soon"), garage and livery, settings (graphics quality, steering mode), pause menu, loading screen, and an attribution/credits screen.
6. **Gameplay loop:** a duty run along the route, timetable, fares and tips, a comfort score, fines for crashes and over-speeding, and unlockable buses.
7. **Bus polish:** animated door, wheel and wipers; working lights at night; a dirt and dust shader; exact HRTC livery from reference photos; dual rear wheels.
8. **Release prep:** upload keystore, AAB, Play Store listing and privacy policy (offline, no data collected).

---

## 7. How to work with the project

- Open in **Unity 6000.0.85f2** through Unity Hub (project path: `BharatBusSimulator`).
- Menu **Bharat Bus** in the top menu bar:
  - `Build Kangra World`: regenerates the whole map from `MapData/`
  - `Replace Bus With HRTC Volvo`: puts the model on the bus in the open scene
  - `Prepare Kangra Scene For Mobile (no build)`
  - `Build Android APK`: writes `~/Downloads/BharatBusSimulator.apk`
  - `Build Test Drive Scene`: a flat test track
- Regenerate the bus model: `blender -b -P Tools/Blender/build_hrtc_volvo.py -- Assets/BharatBus/Art/Bus <preview_dir>`
- PC controls: W/S throttle and brake (hold S while stopped to reverse), A/D steer, Space handbrake, C camera, H horn, E door.
- Phone controls: steering wheel (bottom-left); pedals, P and HORN (bottom-right); CAM, DOOR, STEER mode and RESET (top-right).
