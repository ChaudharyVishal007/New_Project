# Bharat Bus Simulator — Unity Starter Kit (Kangra, Himachal Pradesh)

Version 1 scope: **only Kangra district is playable**. Every other location (the other 11 Himachal districts and other states) appears in the location screen with a lock and a **"Coming soon"** badge. Build the complete UI around Kangra first, then release new maps one by one by flipping a single checkbox.

---

## 1. What is in the kit

```
Assets/BharatBus/
  Scripts/
    Core/        GameManager, BusInput (keyboard/touch/tilt/gamepad), SaveData, FloatingOrigin, Compat
    Bus/         BusController (WheelCollider physics, auto gearbox, hill-hold, engine braking),
                 BusDoor, BusLights (headlights, brake, indicators), BusAudio (engine, horn), LiveryLoader
    Passengers/  BusStop, Passenger, PassengerManager (boarding, tickets, comfort, tips)
    Road/        RoutePath (route line + speed zones), TollLane (FASTag), TriggerRelay
    Traffic/     TrafficVehicle (lane following AI), TrafficSpawner (pool around the player)
    World/       AnimalAI (cows, goats, dogs, monkeys), DayNightWeather (day/night, rain, mist)
    Camera/      BusCamera (chase, cabin, orbit, door), MinimapCamera
    UI/          MainMenu, LocationSelectUI, LocationCard, GarageUI, SettingsMenu, PauseMenu,
                 SceneLoader (loading screen), HUD, MobileButton, SteeringWheelUI, MobileControlsLayout
    Locations/   LocationDatabase (which maps are playable / locked)
  Editor/
    OSMImporter            real roads, buildings, bus stops and route from OpenStreetMap
    BusSetupWizard         adds bus components and tunes WheelColliders
    LocationDatabaseCreator  creates the location list: Kangra open, the rest locked
```

Everything is offline. No server, no internet needed to play.

---

## 2. Project setup (once)

1. Install **Unity Hub** and **Unity 6 LTS** (6000.x) with **Android Build Support** (and iOS if needed). Unity 2022.3 LTS also works.
2. New project → template **Universal 3D (URP)**.
3. Copy the `Assets/BharatBus` folder from this zip into your project's `Assets` folder.
4. **Edit → Project Settings → Player → Other Settings → Active Input Handling = Both.** (The kit reads the classic Input Manager; Unity restarts.)
5. Window → TextMeshPro → **Import TMP Essential Resources** (if Unity asks).
6. Create tags: `Player`, `Animal`, `TrafficVehicle`. Create layers: `Vehicles`, `Minimap`.
7. Menu **Bharat Bus → Create Location Database**. This makes `Assets/BharatBus/Resources/LocationDatabase.asset` with Kangra playable and all others locked.
8. Create two scenes: `MainMenu` and `HP_Kangra`. Add both to **File → Build Settings** (MainMenu first).

---

## 3. Making the real Kangra map

The map comes from two free, real data sources:
- **Roads, buildings, bus stops:** OpenStreetMap (licence ODbL — you must show "Map data © OpenStreetMap contributors" in the game; MainMenu already prints it).
- **Mountains and valleys:** a 30 m elevation model (Copernicus GLO-30 or SRTM).

### 3a. Choose the area

The default area covers the Dharamshala – Kangra – Nagrota Bagwan – Palampur – Baijnath corridor:

| South | West | North | East |
|---|---|---|---|
| 32.00 | 76.20 | 32.30 | 76.72 |

That is roughly 49 km × 33 km at real scale. Check the box on openstreetmap.org and adjust if you want a different stretch. For your first test, use a **smaller box** (e.g. just Dharamshala → Kangra) so imports are quick.

### 3b. Download OpenStreetMap data

1. Open **overpass-turbo.eu**.
2. Paste this query and press **Run**, then **Export → raw OSM data** (saves an `.osm` file):

```
[out:xml][timeout:300][bbox:32.00,76.20,32.30,76.72];
(
  way["highway"~"^(motorway|trunk|primary|secondary|tertiary|unclassified|residential|living_street|service|track)(_link)?$"];
  way["building"];
  node["highway"="bus_stop"];
  node["amenity"="bus_station"];
);
(._;>;);
out body;
```

### 3c. Download elevation and convert it for Unity

1. Get a DEM GeoTIFF covering the same box, e.g. **Copernicus GLO-30** from OpenTopography (free account) or SRTM 30 m from USGS EarthExplorer.
2. Install **QGIS** (free; it includes GDAL). Find the lowest and highest elevation in your box:
   `gdalinfo -stats kangra_dem.tif` → note `Minimum` and `Maximum`.
3. Convert to a Unity heightmap (replace 400 / 5200 with your min / max, rounded outwards):

```
gdal_translate -of ENVI -ot UInt16 -outsize 2049 2049 -scale 400 5200 0 65535 -projwin 76.20 32.30 76.72 32.00 kangra_dem.tif kangra_height.raw
```

### 3d. Build it in Unity

1. Open the `HP_Kangra` scene. **GameObject → 3D Object → Terrain.** In Terrain Settings set **Heightmap Resolution = 2049**.
2. Menu **Bharat Bus → OSM Importer**. Fill in:
   - the `.osm` file and the area (same numbers as above)
   - **World scale**: start with **0.5** (map is half size, like Bus Simulator Indonesia, and slopes stay drivable). Use 1 for true scale later.
   - Terrain = your terrain, Lowest / Highest elevation = the min / max you used in gdal_translate.
3. Click **Align terrain to this area**.
4. Select the Terrain → Terrain Settings → **Import Raw** → choose `kangra_height.raw`, Depth **16 bit**, Byte Order **Windows**, Resolution 2049, tick **Flip Vertically**. The real mountains appear.
5. Back in the importer:
   - **Route road ref/name contains**: the main road's reference. Click the road on openstreetmap.org and read its `ref` tag (for example a national highway number), then type that number. The default `154` is only a guess.
   - **Route start**: Dharamshala (32.2190, 76.3234) or wherever your duty starts.
   - Assign road, wall and roof materials, and your passenger prefabs.
6. Click **IMPORT**. You get roads fitted and flattened into the terrain, buildings (2–3 storey Himachal-style heights), a `RoutePath`, and **BusStop** objects at real bus stop locations with their names (and Hindi names where OSM has `name:hi`).
7. Paint the terrain: grass and terraced fields in the valley, pine/deodar forest on slopes, rock and snow on the Dhauladhar peaks. Free textures: **ambientCG**, **Poly Haven** (both CC0).

> If the route stops early, OpenStreetMap has a gap or the road changes `ref`. Edit the RoutePath points, or import twice with different matches and join them.

---

## 4. Building the bus prefab

```
Bus  (tag Player)  — Rigidbody, BusController, BusDoor, BusLights, BusAudio,
                     PassengerManager, FloatingOrigin, LiveryLoader
 ├─ Body            your 3D model (MeshCollider convex or a few BoxColliders)
 ├─ CenterOfMass    empty, ~0.9 m above the ground, slightly behind the middle
 ├─ DoorPoint       empty just outside the front door (passengers walk here)
 ├─ CabinCamAnchor  at the driver's eyes — driver sits on the RIGHT in India
 ├─ WheelColliders  FL, FR, RL, RR  (WheelCollider components)
 ├─ WheelMeshes     FL, FR, RL, RR  (visual wheels)
 ├─ Headlights      2 × Spot Light
 └─ Audio           3 AudioSources: engine (loop), horn (loop), sfx
```

1. Select the root → **Bharat Bus → Add Bus Components To Selection**.
2. In BusController fill **Axles**: front axle (steering ✔), rear axle (motor ✔). Assign wheel colliders and meshes.
3. **Bharat Bus → Tune Bus Wheels** sets suspension and grip for an 11-tonne bus.
4. BusDoor: add the door mesh(es) as leaves, use the component's context menu **Capture closed pose**, move the door to open, **Capture open pose**.
5. Hill buses in Himachal are shorter (about 10 m) than plains buses. Keep that in mind for the model.

**Do not** use real logos or brand names (HRTC, Tata, Ashok Leyland, Volvo, etc.) without permission. Make generic look-alike buses and let players add skins through the livery system (below).

---

## 5. Gameplay scene checklist (`HP_Kangra`)

| Object | Components |
|---|---|
| GameManager | GameManager (locationId = `hp_kangra`), BusInput |
| Bus | the prefab above |
| Main Camera | BusCamera (bus, cabinAnchor), rain ParticleSystem as child |
| MinimapCamera | Camera + MinimapCamera → RenderTexture shown in the HUD |
| Kangra_OSM | created by the importer (Roads, Buildings, RoutePath, BusStops) |
| Traffic | TrafficSpawner with car, taxi, truck, bus, tempo prefabs (each with TrafficVehicle, kinematic Rigidbody, collider, tag TrafficVehicle, layer Vehicles) |
| Animals | a few cows, goats and monkeys near villages (AnimalAI, collider, tag Animal) |
| Weather | DayNightWeather (sun, skyboxes, rain, wet road materials, night lights) |
| HUD Canvas | HUD, PauseMenu, touch controls (MobileButton, SteeringWheelUI, MobileControlsLayout) |
| EventSystem | standard |

Speed zones (school zones, sharp bends, market areas) go in **RoutePath → Speed Zones** (distance in metres along the route). Traffic obeys them.

---

## 6. The full UI (build this before adding more maps)

Canvas settings for every screen: **Scale With Screen Size, 1920×1080, Match = 0.5**, landscape only.

**MainMenu scene**
- **Home:** title, money, stats, buttons *Continue · Locations · Garage · Settings · Quit* → `MainMenu` methods.
- **Locations:** `LocationSelectUI` with a state tab row and a grid of `LocationCard` prefabs (thumbnail, name, Hindi name, description, difficulty dots, lock overlay, "Coming soon" badge, status text). Kangra shows **PLAY**; everything else is locked.
- **Garage:** `GarageUI` with a showroom bus on a turntable and livery ◀ ▶.
- **Settings:** `SettingsMenu` — graphics quality, steering mode (buttons / tilt / wheel), volume, minimap, reset progress.
- **Loading screen:** `SceneLoader` on its own canvas (sort order 100) with progress bar and driving tips.

**Gameplay HUD (same layout as the browser prototype)**
- Top left: money, passengers 12/42, comfort %, damage %, "+₹35 ticket" popups.
- Top centre: next stop name (English + Hindi), distance, waiting / getting off.
- Top right: minimap.
- Bottom centre: speedometer, gear, gradient (▲ 9%).
- Hint pill and toast messages in the middle.
- Right side: Horn, Door, Camera, Lights, Weather, Pause buttons.
- Touch: steering arrows *or* steering wheel *or* tilt; accelerator and brake pedals; handbrake.
- **Pause menu:** Resume, Restart duty, Settings, Main menu.

**Fonts:** the default TMP font has no ₹ or Hindi letters. Add **Noto Sans** and **Noto Sans Devanagari** (Google Fonts, free) as TMP font assets and set them as fallbacks. TextMeshPro does not join Hindi conjunct letters correctly, so for Hindi signboards and titles either use images, or use Unity 6's UI Toolkit with its advanced text option for complex scripts (check that it's enabled in your Unity version).

---

## 7. Liveries (skins) like Bus Simulator Indonesia

- Built-in skins: add textures to **LiveryLoader → Built In**.
- Player skins: players copy PNG/JPG files into `<persistentDataPath>/Liveries/` (the Garage screen shows the exact path). They appear in the garage automatically.
- Publish a **livery template PNG** (the bus body's UV layout) so players can paint their own.

---

## 8. Adding the next location later

1. Build the new scene (e.g. `HP_Shimla`) with the same importer steps.
2. Add it to Build Settings.
3. Open `LocationDatabase.asset` → that location → untick **Coming Soon** (and tick **Unlocked By Default**, or set an **Unlock Price** in ₹ earned in game).
4. Add a thumbnail. Done — it shows up as playable in the location screen.

---

## 9. Mobile performance targets (budget Android phones)

- Quality levels: Low (no shadows, 0.75 render scale), Medium, High. Let SettingsMenu pick.
- Static batching is set by the importer. Keep traffic around 10–16 vehicles (TrafficSpawner window 1.2–1.5 km).
- Terrain: Pixel Error 8–10 on mobile, Basemap distance 300, use 4 terrain layers max.
- Trees: use the Terrain tree system with LODs and billboards.
- Fog hides the far distance — use it (mist weather is great in Himachal).
- Target 30 fps on low-end, 60 fps on mid-range: `Application.targetFrameRate` is set in MainMenu.

---

## 10. Free asset sources (check each licence)

- **Poly Haven, ambientCG** — CC0 textures, HDRI skies.
- **Kenney, Quaternius** — CC0 low-poly vehicles, props and characters (good placeholders).
- **Mixamo** — free character animations (idle, walk) for passengers.
- **Freesound** — horns, engines, rain (licences vary: CC0 or CC-BY with credit).
- For the hero bus model, commission a 3D artist or buy one on the Unity Asset Store. Make sure the licence allows commercial use in a game.

---

## 11. Suggested roadmap

1. **Week 1–2:** bus prefab driving well on a test terrain (BusController tuning).
2. **Week 3–4:** Kangra import (small area first), route, stops, passengers.
3. **Week 5–6:** full UI (menu, locations with locked cards, garage, settings, loading, pause, HUD, touch controls).
4. **Week 7–8:** traffic, animals, weather, sounds, liveries; Android build; test on a cheap phone.
5. **After release:** next Himachal district (untick "Coming soon"), then other states.

Controls (PC): W/S accelerate/brake (hold S when stopped = reverse) · A/D steer · Space handbrake · E doors · H horn · C camera · L headlights · N day/night · R weather · Q/Z indicators · Esc pause.
