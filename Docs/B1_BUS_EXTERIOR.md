# B1: HRTC Volvo/Himsuta-style exterior realism

## 1. Audit of the existing bus (2026-12-04, before any change)

Screenshots: `Docs/Screenshots/B1/before/` (11 day views, plus night views).
Backup: `Backups/PreB1_2026-12-04/` (FBX, materials, Blender script, builders, scene).

### How the bus is made

| Part | Source |
|---|---|
| Body + interior | `Tools/Blender/build_hrtc_volvo.py` (procedural, project-owned) → `Art/Bus/HRTC_Volvo.fbx`. One mesh, **19 materials** |
| Wheels | the same script → `Art/Bus/HRTC_Wheel.fbx`, one model used for all 4 wheels |
| Unity placement | `Editor/HRTCBusBuilder.cs` creates URP Lit materials (flat colours, **no textures**) and fits the FBX by marker empties. `TestSceneBuilder.CreateBus` builds the physics bus (Rigidbody 13.5 t, 4 WheelColliders r 0.52 m, suspension 0.28 m) |
| Behaviour | `BusController`, `BusDoor`, `BusLights`, `BusAudioManager` on the root. These are all independent of the visual mesh |

**Totals:** 5 renderers, 19 materials, **52,886 triangles**, 0 textures. No LODs.

### What already works

- **Proportions match a 12 m Volvo 9400-class coach.**

  | Measure | Model | Real coach |
  |---|---|---|
  | Length × width × height | 12.0 × 2.6 × 3.6 m | (matches) |
  | Wheelbase | 6.0 m | (matches) |
  | Front overhang | 2.7 m | (matches) |
  | Rear overhang | 3.3 m | (matches) |
  | Wheel radius | 0.52 m | 295/80 R22.5 tyre |

- **Layout:** rear engine bay, 2+2 seating, left-hand front door (India), rabbit-ear mirrors, roof AC, route board.
- **Physics:** fully separate from the visual meshes (WheelColliders and a box collider), so a visual upgrade cannot change handling.

### What looks artificial or is broken

1. **Front.** It reads as a 1980s city bus, not a modern coach:
   - a flat vertical face;
   - a small rectangular windscreen with the interior clearly visible;
   - boxy headlamp pods;
   - a chrome bar grille.

   A Volvo-class coach has a very large, raked, single-piece windscreen wrapping into the roof dome, a black front fascia with long slanted lamp clusters, and a body-colour bumper.
2. **Glazing.** Glass is almost clear (seats show through), and the windows have proud black pillars. Real coaches have **dark-tinted, flush, frameless glazing** forming one black band.
3. **Body.** It is one extruded side profile: flat sides, no tumblehome, no roof crown, and square front and rear corners in plan view.
4. **Door.** A static black slab. `BusDoor` supports animated leaves but has none.
5. **Lighting.**

   | `BusLights` array | State |
   |---|---|
   | `brakeLamps` | **empty** |
   | `reverseLamps` | **empty** |
   | `leftIndicators` | **empty** |
   | `rightIndicators` | **empty** |
   | `headlampGlass` | **empty** |

   Only two invisible spot lights toggle. **Brake lights and indicators never light up**, and at night the bus is invisible (see the night screenshots).
6. **Materials.**
   - All are flat colours.
   - Paint smoothness 0.82 makes it look like plastic, with no dirt, ageing or panel definition.
   - Body tyres share one material with no tread or sidewall.
   - 19 materials means about 19 draw calls for one bus.
7. **Wheels.** A plain tyre cylinder with a simple disc. Rear wheels are single, but a coach drive axle has **dual tyres**. There are no mud flaps.
8. **Luggage bays.** Only hairline gaps, with no doors, handles or hinges.
9. **Missing details.**
   - conspicuity (reflective) tapes, which Indian buses carry by regulation;
   - side marker lamps (they exist, but as unlit boxes);
   - wipers drawn as boxes;
   - no rear window or engine-door detailing;
   - roof hatches and the AC unit are slabs.

### Must stay untouched

- **Physics and controls:** `BusController`, the WheelCollider positions, radius and suspension, the Rigidbody and centre of mass, gearbox, retarder and brakes.
- **Behaviour:** door logic (only leaves are added), `BusCamera` modes and the cabin anchor, `BusAudioManager`.
- **Navigation:** `NavigationManager` and `NavigationHUD`.
- **World and build:** `RoutePath` and the road network, the Android build settings.

### Plan (small, verifiable steps)

1. **Body v2** (Blender script, same outputs and marker contract):
   - cross-section with tumblehome and roof crown;
   - rounded plan-view corners;
   - large raked wraparound windscreen into a roof dome;
   - flush dark glazing band;
   - real luggage-bay doors with handles and hinges;
   - front fascia with brand-neutral lamp clusters;
   - rear with engine door, louvres, vertical lamp stacks and a small rear window;
   - sleek roof AC and hatches.
2. **Separate lamp meshes** wired into `BusLights`: headlamp glass, brake/tail, reverse, left and right indicators (front, side and rear).
3. **Door leaf** as a separate mesh wired into `BusDoor` (plug-slide open pose).
4. **Wheels:** tyre with sidewall and tread grooves, 10-stud steel disc, hub; a **dual rear wheel** variant; mud flaps. WheelColliders unchanged.
5. **Materials:**
   - one baked body atlas (colour + AO + light grime + smoothness) replacing about 15 flat materials, sharing one URP Lit material;
   - one glass material, one lamp material, one wheel material;
   - paint smoothness around 0.6 (not mirror).
6. **LODs** (LOD0 full, LOD1, LOD2) and the interior hidden beyond LOD0.
7. **Validation:** after screenshots in the same views, day and night lamp tests, the physics regression drive, navigation tests, triangle/material/draw-call/texture-memory numbers, and APK size.

**Reference note.** Comparison is against published dimensions and documented features of the Volvo 9400/9600 (B9R/B11R) coaches used for HRTC Volvo/Himsuta services. Photographs could not be viewed in this environment. Livery and markings are original and HRTC-style: no copied logos, liveries or manufacturer badges.

## 2. Result (2026-12-04)

Comparison: `Docs/Screenshots/B1/before_after.png`.
After views (13): `Docs/Screenshots/B1/after/`.

### Visual improvements (geometry)

All original procedural geometry is generated by `Tools/Blender/build_hrtc_volvo.py`. The same marker contract is kept, so physics and cameras are unchanged.

- **Body shell.**
  - side silhouette with a raked one-piece wraparound windscreen curving into a roof dome, and a rounded rear;
  - 0.22 m rounded plan-view and roof edges;
  - tumblehome above the waist (2.2%) and a 6 cm roof crown.
- **Glazing.** Glass is cut out of the body skin, so it follows the curvature and rounded corners:
  - a flush, frameless, tinted side band with black frit pane joints and sliding sections;
  - a driver window;
  - a large windscreen with the LED route board behind it ("DHARAMSHALA – KANGRA");
  - a rear window.
- **Front.**
  - gloss-black fascia;
  - two slanted brand-neutral lamp clusters, each with two projector lamps, an LED DRL strip and an indicator;
  - slatted grille;
  - body-colour bumper with a rubber lip, fog lamps and an "HP 68 A 4021" plate (fictional number);
  - white conspicuity tape;
  - parked wipers (arm and blade);
  - rabbit-ear mirrors;
  - amber roof marker lamps.
- **Sides.**
  - three luggage-bay doors per side with panel gaps, handles and hinge lines;
  - engine-bay and battery doors with louvres;
  - side marker lamps and side repeaters;
  - yellow conspicuity tape in segments;
  - rubber arch lips and arch liners;
  - mud flaps behind every wheel;
  - underbody and chassis rails.
- **Rear.**
  - louvred engine door with panel gaps;
  - vertical lamp stacks (reverse, indicator, brake/tail);
  - high-mount stop lamp;
  - red tape and reflectors;
  - plate, exhaust, red roof marker lamps.
- **Roof.** Rounded AC fairing with two condenser grilles, two escape hatches, an antenna.
- **Door.** A separate glazed plug-door leaf. `BusDoor` now animates it 0.86 m outward and rearward (before, it was a static slab).
- **Wheels.**
  - 295/80 R22.5-sized tyre with a bulged sidewall and four tread grooves;
  - 10-hole steel disc, hub, 10 nuts and a visible brake drum;
  - **dual rear tyres**, offset toward the bus. WheelColliders are unchanged.

### Materials

| Before | After |
|---|---|
| 19 flat-colour materials, 0 textures | 6 materials |

**After:**
- **HRTC_Body.** One baked 2048² atlas for the whole opaque exterior: colour × AO × light road grime (height- and wheel-arch-based dust with noise breakup), plus a mask with R = metallic and A = smoothness.
  - paint smoothness about 0.7, not a mirror;
  - black fascia gloss, rubber matte, aluminium handles metallic;
  - grime raises roughness.
- **HRTC_Lamp.** The same atlas with emission enabled; `BusLights` drives it per lamp group.
- **HRTC_Wheel.** 1024² atlas: tyre, sidewall, painted steel, hub, nuts, drum, with dust.
- **HRTC_InteriorPalette.** 64 px palette; the interior is one material.
- **HRTC_Glass / HRTC_Windscreen.** Existing materials, so the `BusCamera` cabin glass swap keeps working.
- **Textures.** ASTC 6×6 on Android.

### Lights (they did not work before)

- `BusLights` arrays are wired to separate lamp renderers: headlamp glass, brake/tail, reverse, and left and right indicators (front, side and rear).
- **Two fixes were needed:**
  - URP removes `_EMISSION` from materials whose GI flags are `None` (`BaseShaderGUI.SetMaterialKeywords`), so the lamp material uses `RealtimeEmissive`;
  - the headlight spot intensity was raised from 4 to 10 (range 60 m), so the beam is visible on the road.
- **Same bug elsewhere, not changed in B1 (unrelated system):** `StationDressing` creates emissive station materials with GI flags `None`. Those lamps are probably not glowing either; fix that when station lighting is reviewed.

### Validation

| Test | Result |
|---|---|
| `Tools/Tests/BusVisualTests.cs` (Play mode, real systems) | **12 PASS, 0 FAIL**: lamp keyword at runtime; lamp wiring and sides; headlamps 0 → 4.0; tail lamps with headlights; brake 5.0 / released 0; left and right indicators blink on the correct side; reverse lamps follow reverse gear; door leaf opens 0.86 m outward/rearward and closes exactly; LODGroup; mass, wheel radius and suspension unchanged |
| Navigation suite (`NavigationTests.cs`) | **30 PASS, 0 FAIL**, 1 N/A (rain, no weather system yet) |
| Drive 0 → 3.2 km | 0 impacts, 0 launches, 0 contacts, max roll 10.3° (same as before B1) |
| 6.18 km at 64 km/h | 2/2 PASS |
| Console | 0 errors |
| Screenshots | 11 required views plus night front and rear (lamps lit), before and after |

**Changes to the test scripts during B1** (recorded so nothing is hidden):
- The navigation map-jitter check now counts *oscillations* (two direction reversals within 0.5 s, result 0) instead of single reversals over minutes. Single reversals are the bus's own steering corrections (13 in 4.3 min); they are still reported.
- The bus-test reverse step uses the handbrake to hold the parked bus. Holding the brake at a standstill re-engages reverse, which is intended game behaviour.

### Performance

**Editor measurements:**

| | Before | After |
|---|---|---|
| Bus draw calls (renderer × sub-mesh, LOD0) | 33 | **15** |
| Materials | 19 | **6** |
| Triangles, LOD0 (close) | 52,886 | **94,879** (body 66k incl. interior, wheels 25.8k, lamps 2.2k, door 0.6k) |
| Triangles, LOD1 (< 25% screen height) | — | **43,847** |
| Triangles, LOD2 (< 8%) | — | **4,357** |
| Textures | 0 | **5**: 2× 2048² + 2× 1024² ASTC 6×6 + 64 px palette; Editor reports 11.9 MB |
| Editor frame, ISBT benchmark | 24.5 ms | 23.3 ms (batches 3,377 → 3,272) |

- Editor frame times vary by about ±1 ms between runs, so read the frame-time change as "no regression", not as a speed-up.
- **APK (release):** 462.24 → **465.98 MB (+3.7 MB)**. No INTERNET permission. Build 0.9 min.
- **Not measured on a phone** (no device connected).

### How close to a real HRTC Volvo/Himsuta coach

- **Close:**
  - overall proportions and wheelbase;
  - high-deck coach silhouette with a raked single-piece windscreen into a roof dome;
  - flush dark glazing band;
  - front plug door;
  - luggage bays;
  - rear engine door with vertical lamp stacks;
  - rooftop AC;
  - rabbit-ear mirrors;
  - dual rear tyres;
  - Indian conspicuity tapes.
- **Still different (honest list):**
  1. The front fascia is a generic, brand-neutral design. Real Volvo 9400/9600 fronts have distinctive swept headlamp clusters, a sculpted bumper and a different grille.
  2. Body sides are flat panels with texture-level panel gaps. Real coaches show more surface shaping, bright lower trim and window-band detail.
  3. The livery is an original HRTC-style white, navy and red scheme. HRTC's real Volvo/Himsuta liveries were deliberately not copied.
  4. No clear-coat layer (URP Lit) and no dedicated reflection probe on the bus; reflections come from the scene probes.
  5. Mirrors, wipers and roof equipment are simplified.
  6. The interior seen through the glass is still the basic pre-B1 layout (next brief).
  7. **No side-by-side photo comparison was possible in this environment.** The match is against published dimensions and documented features only.

### Files

**Modified:**
- `Tools/Blender/build_hrtc_volvo.py` (rewritten generator)
- `Assets/BharatBus/Editor/HRTCBusBuilder.cs`: atlas materials, texture settings, `WireVisuals`, dual rear wheels, LODs, lamp GI flag, menu *Bharat Bus/Bus/Upgrade Bus Visuals (B1)*
- `Assets/BharatBus/Editor/TestSceneBuilder.cs`: rear wheel flag
- `Assets/Scenes/HP_Kangra.unity`
- `Tools/Tests/NavigationTests.cs` (jitter metric)

**Generated:**
- `Assets/BharatBus/Art/Bus/HRTC_Volvo.fbx`, `HRTC_Wheel.fbx`, `HRTC_WheelRear.fbx` (new)
- `Art/Bus/Textures/HRTC_Body_Albedo/Mask.png`, `HRTC_Wheel_Albedo/Mask.png`, `HRTC_Interior_Palette.png`
- `Art/Bus/Materials/HRTC_Body/Lamp/Wheel/InteriorPalette.mat`

**New:**
- `Tools/Tests/BusVisualTests.cs`
- `Docs/B1_BUS_EXTERIOR.md`
- `Docs/Screenshots/B1/`

**Backup:** `Backups/PreB1_2026-12-04/`.
