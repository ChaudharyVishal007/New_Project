# Technical Architecture

The **actual** architecture of the Unity project (2026-12-14), the **target** structure from the product blueprint, and
the gaps between them.

**Engine:** Unity 6000.0.85f2, URP 17.0.4 Forward, IL2CPP ARM64, Android API 26+, Vulkan with GLES3 fallback.
**Code:** 59 runtime scripts in `Assets/BharatBus/Scripts/` (namespace `BharatBus`, mods in `BharatBus.Mods`) and 14
editor tools in `Assets/BharatBus/Editor/`.

## 1. Runtime structure today

```
HP_Kangra.unity (the only build scene)
├─ World (generated, static)       Terrain_Kangra + Terrain_Scenery, Kangra_OSM {Roads, RoadDetails, Buildings, Stations, …}
│                                  ForestRenderer (GPU instancing), ReflectionProbes (2)
├─ Bus                             BusController (B3 physics) · BusDoor · BusLights · BusAudioManager · CockpitInstruments
│                                  VehicleHost (B5: built-in ⇄ .vehiclemod)
├─ Main Camera                     BusCamera (Chase, Cabin, Orbit, Door)
├─ GameManager                     pause, messages, crashes
├─ MobileQuality                   Low/Medium/High/Ultra runtime profiles (URP asset + component settings)
├─ Navigation, NavigationUI        NavigationManager, NavigationHUD (+ NavigationMapView created at runtime) — M8
├─ MobileUI                        MobileDash, MobileButton ×6, SteeringWheelUI, MobileControlsLayout
├─ GarageMenu                      in-game garage (B5)
├─ Sun, PostProcessing (Volume), EventSystem
└─ runtime-created                 DeviceDiagnostics (logcat metrics)
Static services: SaveData (PlayerPrefs JSON), RoutePath.Main, ModRegistry (Mods/ folder), BusInput.I
```

**Code that exists but is not in the build** (see `FEATURE_STATUS_MATRIX.md`):
- `DayNightWeather`
- `TrafficSpawner` / `TrafficVehicle`
- `PassengerManager` / `Passenger`
- `AnimalAI`
- `NavigationAudio`
- `LiveryLoader`
- `MainMenu`, `SettingsMenu`, `PauseMenu`, `GarageUI`, `HUD`, `LocationSelectUI`, `SceneLoader`, `LocationCard`
- `TollLane`, `FloatingOrigin`, `MinimapCamera`

## 2. Target structure (blueprint) mapped to the code

| Blueprint module | Today | Gap |
|---|---|---|
| Game Flow and UI | no menu scene; in-game panels only | menu scene, flow, settings (P6-01, P1-02) |
| World Manager | static generated scene; no streaming | fine for one region; chunk streaming only if a second region needs it |
| Vehicle Manager / Vehicle Profiles | `VehicleHost` + `.vehiclemod` profiles; the built-in bus is captured from the scene | built-in buses as profiles (P5-02) |
| Physics and Controls | `BusController`, `BusInput` | — |
| Cockpit and Interior | `CockpitInstruments`, B2 meshes | gauges for simulated fuel, air, temperature (P3-04) |
| Vehicle Mod Loader | `Mods/*` (data-only, validated) | — |
| Terrain and Environment | generators + terrain + `ForestRenderer` | graphics P1 tasks |
| Road and Route System | `RoutePath`, generated roads | multiple routes (P4-02) |
| Traffic and Pedestrians | code only | models + integration (P2) |
| Weather and Day/Night | code only | integration (P1-01) |
| Passenger System | code only | integration (P3) |
| Mission and Progression, Economy | money fields only | P4 |
| Offline Navigation | M8 | voice cues (P0-03) |
| Graphics and LOD Manager / Performance and Quality Manager | `MobileQuality`, LODGroups, `DeviceDiagnostics` | calibration and governor (`ANDROID_GRAPHICS_BUDGET.md`) |
| Career and Save Manager | `SaveData` (unversioned) | v2 save (P0-04) |
| Audio Manager | `BusAudioManager` (layered engine), nav audio unused | licensed clips, ambience, nav cues |

## 3. Architecture rules (blueprint), with current compliance

| Rule | Today |
|---|---|
| Core simulation does not depend on UI | ✅ `BusController` reads `BusInput`; UI writes `BusInput` |
| Navigation needs no internet | ✅ M8 data baked offline |
| Vehicle visuals replaceable without touching physics | ✅ `VehicleHost` swaps visuals and profile |
| Traffic independent of passenger progression | ✅ separate code (both inactive) |
| Graphics profiles don't change gameplay | ✅ `MobileQuality` touches rendering only. Keep it this way: cull distances must never hide physics colliders |
| Save data versioned and validated | ❌ v1 PlayerPrefs JSON (P0-04); the mod registry is already atomic |
| World content reusable across regions | ⚠️ generators are data-driven (OSM, DEM), but paths and names are Kangra-specific |
| Every major system has a documented interface | ⚠️ milestone docs exist; ADRs missing (P0-06) |

## 4. Data and build pipeline

| Step | Input | Output |
|---|---|---|
| Source data | OSM, Copernicus GLO-30, Microsoft footprints (`MapData/`) | `OSMImporter`, `KangraWorldBuilder`, `RoadTerrainConformity`, `RoadDressing`, `KangraBuildingGenerator`, `StationDressing` → `Assets/BharatBus/Generated/` → validated by `WorldValidator` |
| Bus | Blender scripts (`Tools/Blender/`) | `Art/Bus` → `HRTCBusBuilder` |
| Navigation | — | `NavigationDataBuilder` |
| Build | — | `AndroidBuilder` (IL2CPP, permission policy, URP restore) |
| Tests | — | `Tools/Tests/run_all.sh` (Pipeline CLI, Editor); `Tools/Android/device_validation.sh` (device) |

## 5. Known technical risks

1. **Mesh memory and APK size:** meshes are 72 % of the APK; 5,545 meshes were readable. **P1-03 (2026-12-14):** 5,539 made non-readable, APK −31.8 MB (measured); RAM saving UNMEASURED; a device drive must confirm the non-readable colliders.
2. **One static scene:** fine for Kangra V1. A second region needs streaming or additive scenes; decide by ADR before
   P7.
3. **Integration debt:** five gameplay systems are coded but never integrated or tested. Their code may need repair
   when integrated; treat them as UNVERIFIED, not done.
4. **No device data** yet: all performance claims are Editor-only.
