# Game Feature Specification

**Source:** the product owner's blueprint (2026-12-14). Status per requirement: `Docs/FEATURE_STATUS_MATRIX.md`.

**Requirement IDs:** `S<system>.<n>` are referenced by the backlog (`Docs/DEVELOPMENT_ROADMAP.md`). **V1** marks Version 1.0
scope; **Later** marks advanced or post-V1 items.

## S1 World and geography

**V1**
- S1.1 real road network
- S1.2 terrain elevation and slopes
- S1.3 roads, bridges, junctions
- S1.4 villages and towns
- S1.5 houses and commercial buildings
- S1.6 bus stands and stops
- S1.7 petrol pumps and roadside facilities
- S1.8 forests, trees, grass, rocks
- S1.9 barriers and signs
- S1.10 regional architecture
- S1.11 landmarks

**Technical:** terrain LOD, instanced vegetation, modular buildings, atlases, occlusion and frustum culling, controlled
density, chunked loading when needed.

**Acceptance:** no terrain holes or road intersections; buildings and roads aligned; distant LODs; no excessive
spawning; recognisable and consistent.

## S2 Roads and driving environment

**V1**
- S2.1 asphalt variation
- S2.2 lane markings
- S2.3 shoulders
- S2.4 signs and speed limits
- S2.5 guardrails
- S2.6 drainage
- S2.7 bridges and tunnels
- S2.8 roadside objects
- S2.9 hairpins and gradients
- S2.10 surface damage where appropriate

**Later:** S2.11 wet roads (V1 via weather), S2.12 water pools, S2.13 roadside fog, S2.14 day/night visibility,
S2.15 location-specific dressing.

**Rule:** roads are designed for real bus handling (curves, slopes, widths, junctions), not just screenshots.

## S3 Vehicle simulation

**V1**
- S3.1 physics
- S3.2 wheel colliders
- S3.3 suspension
- S3.4 steering
- S3.5 engine and gearbox
- S3.6 brakes and air brakes
- S3.7 retarder
- S3.8 parking brake
- S3.9 lights and indicators
- S3.10 wipers
- S3.11 doors
- S3.12 mirrors and camera views
- S3.13 cockpit
- S3.14 passenger interior
- S3.15 functional instruments

**Later:** S3.16 engine characteristics per bus, S3.17 gearbox configurations, S3.18 damage, S3.19 fuel consumption
(V1 basic), S3.20 maintenance (V1 basic), S3.21 wear, S3.22 per-bus sound profiles.

**Architecture:** a reusable vehicle profile (dimensions, mass and centre of mass, axles, suspension, colliders, driver
camera, model, light and door anchors). The existing built-in bus and `.vehiclemod` architecture is preserved and
extended.

## S4 Passengers

**V1**
- S4.1 waiting at stops
- S4.2 boarding and exiting
- S4.3 capacity
- S4.4 destinations
- S4.5 occupancy
- S4.6 tickets
- S4.7 satisfaction
- S4.8 stop completion
- S4.9 journey tracking

**Later:** passenger types, groups, preferences, wheelchair access, luggage, complaints, dynamic demand.

**Performance:** simplified models, animation LOD, no simulation far away.

## S5 Traffic AI

**V1**
- S5.1 cars, trucks, buses, motorcycles
- S5.2 lanes
- S5.3 junctions
- S5.4 speed variation
- S5.5 overtaking
- S5.6 braking
- S5.7 collision avoidance
- S5.8 pooling

**Later:** market congestion, bus-stand traffic, slow hill vehicles, per-type behaviour, emergency stops, restrictions.

**Rule:** a few intelligent vehicles over many simple ones.

## S6 Weather and atmosphere

**V1**
- S6.1 day/night cycle
- S6.2 sunrise and sunset
- S6.3 clear
- S6.4 rain
- S6.5 mist
- S6.6 fog
- S6.7 cloud variation
- S6.8 wet roads
- S6.9 windshield effects
- S6.10 headlight visibility

**Later:** rain intensity, thunder, seasons, snow where suitable, weather difficulty.

**Rule:** scalable by profile; no sudden GPU or memory spikes.

## S7 Navigation

**V1** (M8 foundation)
- S7.1 offline routing
- S7.2 minimap
- S7.3 full map
- S7.4 position
- S7.5 next stop
- S7.6 remaining distance
- S7.7 ETA
- S7.8 turn instructions
- S7.9 wrong-way detection
- S7.10 off-route detection
- S7.11 route completion

**Later:** route selection, multiple destinations, alternatives, schedules, difficulty, history, stop schedules.

## S8 Career and progression

**Levels:** 1 New driver → 2 Local route → 3 Experienced → 4 Professional → 5 Expert.

**Rewards:** money, XP, reputation, bus unlocks, routes, customisation, achievements.

**Rule:** no artificial grind; a premium game respects the player's time.

## S9 Garage and customisation

**V1**
- S9.1 bus selection
- S9.2 preview
- S9.3 information
- S9.4 specifications
- S9.5 custom paint
- S9.6 liveries
- S9.7 interior options
- S9.8 wheel options
- S9.9 vehicle mod import
- S9.10 built-in restoration

**Later:** accessories, dashboard themes, seat materials, extra lights, maintenance and repair.

**Rule:** the built-in bus always remains available.

## S10 Audio

| Category | Sounds |
|---|---|
| Engine | start, idle, acceleration, shutdown (RPM- and load-driven) |
| Driving | gears, road, tyres |
| Braking | air release, retarder, brakes |
| Vehicle | doors, indicators, wipers, horn |
| Environment | wind, rain, birds, traffic |
| Passengers | boarding, ambience, announcements |
| Navigation | turn instructions, stop chimes |

Distance-based audio, pooling, appropriate compression.

## S11 UI and UX

**Screens:** main menu, career, free drive, garage, vehicle selection, route selection, graphics / audio / controls
settings, map, pause, trip results, save/load, achievements.

**HUD:** speed, gear, fuel, navigation, next stop, passengers, indicators, headlights, brake and parking brake, minimap.
The HUD must not obstruct the road or cockpit.

## S12 Save, offline and release

**Save:** local saves, career, money and XP, ownership, customisation, route progress, preferences, validation,
backup and recovery.

**Offline:**
- no login;
- no server;
- all content local;
- no compulsory ads;
- no remote assets;
- **no INTERNET permission** unless a future product decision changes it.

## Play modes

Career (main), Free drive, Driving school, Challenges (fog, bends, night, precision parking).

## Graphics profiles

| | Low | Medium | High | Ultra |
|---|---|---|---|---|
| Render scale | reduced | balanced | high | highest supported |
| Shadows | minimal | moderate | higher | highest practical |
| Vegetation | low | medium | high | highest practical |
| LOD distance | short | balanced | longer | longest practical |
| Reflections | minimal | selective | improved | selective high |
| Post | minimal | basic | enhanced | enhanced |

**Ultra is never enabled automatically on unsuitable devices.** Performance standards are in
`Docs/ANDROID_PERFORMANCE_STANDARDS.md`.
