# Offline vehicle mods: architecture (Milestone 2)

**Status:** design written after inspecting the project. Implementation follows this document. The game stays completely offline: no INTERNET permission, no accounts, no servers.

## 1. What exists today (inspected)

| Item | Finding |
|---|---|
| Build scenes | **Only `Assets/Scenes/HP_Kangra.unity`**. `MainMenu`, `GarageUI`, `LiveryLoader`, `HUD`, `PauseMenu`, `SettingsMenu`, `LocationSelectUI`, `SceneLoader` and `PassengerManager` are scripts with **no instance in the shipping scene** |
| In-game UI | `MobileDash` (uGUI): driving controls, camera, lights, reset |
| The bus | One scene object `Bus`: `Rigidbody`, `BusController`, `BusDoor`, `BusLights`, `BusAudioManager`, `CockpitInstruments`. Children: `Body/HRTC_Volvo` (model, LODGroup, interior), `BodyCollider` (box), `CenterOfMass`, `CabinCamAnchor`, `WheelColliders/FL,FR,RL,RR`, `WheelMeshes/…`, `Headlight_L/R` |
| Systems holding a `BusController` / bus reference | `BusCamera` (bus, cabinAnchor), `NavigationManager`, `MobileDash`, `GameManager`, `BusAudioManager`, `TrafficVehicle`, `RouteArrival`, `TollLane`, `CockpitInstruments` |
| Physics setup | WheelCollider positions, radius and springs are **scene values**. `BusController.Awake` sets mass, centre of mass, inertia and (B3) springs from ride frequency. `axles[]` holds the wheels |
| Save data | `SaveData` (JSON in `persistentDataPath`): money, unlocked locations, livery, settings, navigation |
| Player files | `LiveryLoader` already reads PNGs from `persistentDataPath/Liveries` (not in the shipping scene) |

## 2. Integration strategy: one chassis host, swappable vehicles

Imported vehicles **reuse the existing `Bus` object** rather than spawning a second vehicle.

- Every system above keeps its reference (camera, navigation, HUD, audio, traffic, route triggers, save). Nothing needs rewiring and nothing can be left pointing at a destroyed object.
- **`VehicleProfile`** (runtime data) describes one vehicle:
  - dimensions, axles and wheels (position, radius, steering, drive);
  - mass and centre of mass;
  - suspension (ride frequency, damping);
  - body collider box;
  - driver eye;
  - door, light and mirror anchors;
  - visual root.
- **Built-in profile:** captured from the scene at startup. This is the HRTC Himsuta bus with all B1, B2 and B3 values.
- **Imported profile:** built **only** from a validated `vehicle.json`. Nothing is guessed: missing required values are an import error.
- **`VehicleHost.Apply(profile)`:**
  1. Swaps the visual: hides `Body`, parents the imported model under `Body/Imported`.
  2. Moves the WheelColliders and wheel visuals.
  3. Sets radius and spring per axle (B3 `ConfigureSuspension` maths), mass, centre of mass and inertia.
  4. Resizes `BodyCollider`, moves `CabinCamAnchor`, and re-points `BusLights` / `BusDoor` at the imported anchors (or disables a feature the mod doesn't provide, with a notice).
  5. Resets the bus at the current route position.
- **Built-in fallback:** `VehicleHost.Apply(builtIn)` restores the saved built-in configuration exactly. If anything in an import throws, the host re-applies the built-in profile: **the HRTC bus is always available.**
- **Cockpit:** imported vehicles may provide an `interior` node; otherwise the cabin camera uses their `driverEye` with no cockpit model. The B2 `CockpitInstruments` stay bound to the built-in bus only.
- **Axle limits:** the existing physics drives 2 axles. A mod may declare **2 or 3 axles** (3 = tag axle, unpowered and unsteered). More than 3 is rejected with an error. The BUSSID JB3 has 4 arches; see `VEHICLE_MOD_SECURITY.md` for why BUSSID files are not imported at all.

## 3. Package, loading and safety
- **Format:** `.vehiclemod` (a ZIP), specified in `VEHICLE_MOD_FORMAT.md`.
- **Loader:** the game's own GLB reader (`GlbLoader`, about 300 lines, no dependencies). glTFast 6.21.0 was evaluated first. It supports Unity 6000.0 and IL2CPP, but it pulls in `unitywebrequest`, Burst and Collections, and networking references can make Unity add the INTERNET permission (*Internet Access: Auto*). A vehicle needs only a small part of glTF (see the format document), so a reader that can only read bytes is the safer choice for an offline game.
- **Validation:** before anything is loaded, every package passes `ModValidator`: size, paths, JSON schema, counts, textures and physics sanity. Limits are in `VEHICLE_MOD_SECURITY.md`.
- **Storage:**
  - managed folder `persistentDataPath/Mods/` (Android: `Android/data/<package>/files/Mods/`), app-specific, so **no storage permission**;
  - each accepted vehicle is unpacked to `Mods/<vehicleId>/` together with the original `.vehiclemod`;
  - the registry is `Mods/registry.json`;
  - the selected vehicle is stored in `SaveData.selectedVehicleId`.
- **Getting files in:**
  1. **File picker:** Android Storage Access Framework (`ACTION_OPEN_DOCUMENT`) via a small Java plugin. No permission needed; the chosen file is copied into `Mods/Incoming/`.
  2. **Copy by USB/PC** into `Android/data/<package>/files/Mods/`. Android 11+ file managers usually can't write there, hence the picker.
  3. **Rescan button.**

## 4. Garage
There's no menu scene in the build, so the garage is an **in-game panel** opened from `MobileDash` (also from the keyboard in the Editor).

**List:** the built-in HRTC Himsuta bus plus imported vehicles. Each entry shows:
- name and preview (`preview.png`, or a placeholder);
- author, length × width × height, axles;
- built-in or imported status;
- for failed imports, the error.

**Actions:** Select (spawns on the current road position), Built-in bus, Remove (imported only: deletes `Mods/<id>/`, never game assets), Import file…, Rescan.

## 5. Documents
- `VEHICLE_MOD_FORMAT.md`: package and schema (versioned).
- `VEHICLE_MOD_CREATOR_GUIDE.md`: making a compatible vehicle in Blender; example package.
- `VEHICLE_MOD_SECURITY.md`: threat model, limits, why BUSSID packages are not imported.
- `B5_JB3_IMPLEMENTATION.md`: Milestone 1 report.

## 6. Implementation and test results (2026-12-06)

**Code:**
- `Assets/BharatBus/Scripts/Mods/`:
  - `ModPackage`: safe ZIP reading.
  - `MiniJson`: strict JSON parsing.
  - `GlbInspector`: pre-scan of the model.
  - `GlbLoader`: data-only GLB → meshes, materials, textures.
  - `VehicleModFormat`: schema and validation.
  - `ModRegistry`: install, remove, rescan.
  - `VehicleHost`: on the `Bus`; swaps and restores.
  - `GarageMenu`: in-game garage.
- `Assets/Plugins/Android/ModPicker.androidlib` (SAF picker activity, not exported, no permissions).
- `SaveData.selectedVehicleId`.
- Template materials: `Assets/BharatBus/Art/Mods/`.
- `Packages/manifest.json`: + `com.unity.modules.androidjni`, a built-in engine module needed for the picker call.

**Where each test ran.** Every result below is from the **Unity Editor on macOS**, except the APK inspection. **Nothing has been run on a physical Android phone yet.**

| Test | Result |
|---|---|
| `Tools/Tests/ModLoaderTests.cs` → `Run`: package, validation, security, registry | **42 / 42 pass**: valid package, invalid manifest (4 cases), missing model / non-GLB, missing or external texture, missing preview, duplicate id + explicit replace, oversized texture, corrupt archive / truncated archive / truncated GLB, malformed config (5 cases), wrong wheel positions and axle layout (7 cases), path traversal, executable file type, sub-folders, zip bomb, too many entries, registry save/reload/remove, corrupt registry, drop-folder rescan, GLB load + handedness |
| `ModLoaderTests.Drive` (Play Mode): imported vehicle | **15 / 15 pass**: select and save; physics from `vehicle.json`; settles on all wheels; **drives 1 km of the real Kangra route** (s 12,400 → 13,400 m, 97 s, top 39 km/h, max roll 4.6°, 0 airborne frames); brakes to a stop; door opens; lamp groups; cabin eye; a size-mismatched mod is refused and the built-in bus returns; **built-in bus restored exactly** (mass, inertia, centre of mass, collider, every WheelCollider position/radius/spring/damper, lamps, door, cockpit); B3 suspension values intact |
| Existing suites with the mod loader installed | Visual 32/32, coach physics 29/29, navigation 30/30 |
| Full Kangra route, built-in bus, mod loader installed | 18,150 m, 1,826 s, 0 impacts, 0 launches, 0 off-road contacts, 0 stuck; 0 console errors |
| Android APK (471,978,075 bytes) | Build succeeded. Permissions: **no INTERNET, no storage permission** (only Android's internal `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`). `ModPickerActivity` present with `exported=false`; mod classes present in IL2CPP metadata; B3 suspension block and collider present. `UnityWebRequest` / `BinaryFormatter` names appear in the metadata exactly as in the pre-mod APK (Unity / .NET base libraries); the mod code references neither |

**Not yet verified (needs a phone):**
- The SAF picker flow, including the `UnitySendMessage` callback.
- Writing to `Android/data/<package>/files/Mods/` over USB.
- URP shader variants for imported materials on GLES3/Vulkan.
- Load time and memory for a large mod.
- Frame rate with an imported vehicle.

Screenshots: `Docs/Screenshots/B5/mods/` (garage, example coach front ¾, side, rear ¾, cabin view).
