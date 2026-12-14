# B4.2 audit: Volvo 9600-inspired body geometry + HRTC Himsuta livery

**Status: audit and proposal only. Nothing has been modified.**

**Visual gap analysis** (B1 vs current B4.1 vs real Volvo 9600 photos):
- Front: `Docs/Screenshots/B4/gap_front.png`
- Side: `Docs/Screenshots/B4/gap_side.png`
- Rear: `Docs/Screenshots/B4/gap_rear.png`
- Proposed body (concept elevations at real scale, current outline overlaid, your livery layout): `Docs/Screenshots/B4/proposed_body_concept.png`
- Livery mapping of your texture sheet: `Docs/B4_LIVERY_MAPPING.md`

**Reference photos** (private, in `Reference/B4_Volvo9600_Himsuta/`, sources in `SOURCES.md`):
- HRTC 9600 delivery, Shimla and Sarkaghat thumbnails;
- KSRTC 9600 side (CC0);
- a 13.5 m two-axle 9600 walkaround (front, side and **rear** frames).

The result will be an original model inspired by the 9600's visible design. There will be no Volvo badge, diagonal brand bar or wordmarks, and nothing copied from Volvo's model.

## 1. What the real 9600 has that our bus does not

### Front: the biggest gap → partial REMODEL (new front-cap module)

| # | Volvo 9600 (photos) | Current B4.1 | Change |
|---|---|---|---|
| F1 | One-piece **panoramic windscreen**, strongly curved in plan; its **bottom edge sweeps up toward the corners**; the top flows into the roof dome | Rounded-box nose, rectangular screen opening, straight bottom edge | New screen cutter with a curved lower edge; stronger plan wrap at the top (corner set-back 0.42 → about 0.55 m); smoother screen-to-roof transition |
| F2 | Black **eyebrow/visor** band integrated into the roof cap | Painted black band only | Slightly raised visor surface in the roof cap; destination display behind it (route board kept) |
| F3 | Wide black **front mask** in a shallow V between the lamps, with a horizontal bright bar | Flat skin with painted mask and a small slatted grille | Raised V-shaped mask panel (about 2 cm proud) with a neutral bright bar; **no** Volvo badge or diagonal bar |
| F4 | **Slim slanted LED headlamps** rising from the mask into the corners | Three-module clusters in a housing | Slim lamp strips following the mask edge into the corner. The same lamp groups (`Lamp_Head`, `Lamp_IndicatorL/R`) and `Headlamp_L/R` markers, so B1 lights keep working |
| F5 | Low, wide **bumper** with fog lamps and a bright strip | Rubber lip and fog boxes | Bumper volume 4–6 cm proud, following the rounded nose, with fog lamps and a bright strip |

### Side: already close → ADAPT

| # | Volvo 9600 | Current B4.1 | Change |
|---|---|---|---|
| S1 | Tall high-deck body, long flush black glasshouse, level window line | Flush band 2.02–3.36 m, level | **Keep** (it matches) |
| S2 | Large roof-edge radius; roof cap rolls down at the front and rear | Roof edge from the 0.22 m bevel | Larger roof-edge radius, softer front and rear roof caps |
| S3 | Low AC fairing integrated into the roof line | Box pod with bevel, 15 cm high | Lower (about 12 cm), longer, tapered ends |
| S4 | Flush luggage doors, tight arches with black trims, black lower skirt | Bay gaps, rubber lips | Black arch trims and a lower skirt strip; bays kept |
| S5 | 12.2 m two-axle seater: 6.2 m wheelbase, about 3.8 m tall | 12.0 m, 6.0 m, about 3.84 m | **Keep** 12.0 m / 6.0 m: wheel positions, axles and physics stay exactly as tested (about 2% visual difference) |

### Rear: clearly different → REMODEL the rear face

| # | Volvo 9600 (walkaround photos) | Current B4.1 | Change |
|---|---|---|---|
| R1 | **No rear window**: a tall solid upper panel under a rolled roof cap | Rear window | Remove the rear glass; solid upper panel ("HRTC", "Himachal Parivahan" per your sheet). The rear row sees a wall, as on the real coach |
| R2 | Rounded rear corner pillars | Square corners with the 0.22 m bevel | Rear plan rounding (like the nose, about 0.3 m) |
| R3 | **Tall vertical LED tail-lamp clusters** (round elements) at the lower corners | Small box lamps | Tall clusters, about 0.62–1.75 m, five round elements each side: brake ×2, indicator ×2, reverse. Same lamp groups (`Lamp_Brake`, `Lamp_IndicatorL/R`, `Lamp_Reverse`) |
| R4 | Big **engine hatch** with two horizontal bright slots | Louvred hatch | Rounded-rectangle hatch outline, two bright slots; louvres removed |
| R5 | Slim bumper with reflectors; high stop lamp | Rubber lip, tape | Slim bumper, reflector strip; high stop lamp kept |

## 2. Can the existing geometry be adapted?

**Partly. Nothing is rebuilt from scratch.**

| Part | Decision | Why |
|---|---|---|
| Side shell, window band, door, driver window, luggage bays, arches, wheels, chassis | **Adapt** | Already close to the 9600 in proportion; small edits |
| Front cap (y −6.0 to about −4.8 m, bumper to roof) | **Remodel** inside the generator (new front-cap module replacing today's extruded-and-deformed nose) | The 9600 face comes from surfaces our extruded profile cannot express: curved screen bottom edge, raised V mask, slim lamps along the mask, sculpted visor |
| Rear face (y 5.4 to 6.0 m) | **Remodel** inside the generator | No rear window, rounded pillars, tall lamp clusters and the hatch are all new shapes |
| Livery | Redrawn per your sheet | See `B4_LIVERY_MAPPING.md` |

## 3. What stays exactly as it is

- **Chassis and physics:**
  - length 12.0 m, width 2.6 m, axles at −3.3 / +2.7 m, wheel radius;
  - suspension, mass, centre of mass, inertia;
  - B3 tests: CoachPhysicsTests must stay 29/0.
- **B1 functions:**
  - lamp object names and groups for BusLights (headlamps, indicators, brake, reverse);
  - door leaf, `DoorOpenOffset`, `DoorMarker`;
  - LODGroup.
- **B2 interior:**
  - cockpit, dashboard, steering wheel, instruments, cabin and seats;
  - the cabin eye marker.
  - The dashboard follows the nose shape through the existing `nose_mesh` step. The windscreen base stays at about 1.25–1.34 m, below the 1.76 m dash top.
- **M8 navigation and the route:** untouched.
- **Collider:** fitted to the new outline as in B4; contact only.

## 4. Risks and how they're handled

- **Boolean failures** on the new caps. Cut planes are added after the bevel and de-duplicated (the B4.1 lesson). Every build is checked for empty or failed cuts and inside-view blockages.
- **Triangle budget:** about +4–6k for the front cap and rear lamps (exterior LOD0 about 29–31k, still under B1's 26.8k + interior budget). LOD1/2 re-decimated.
- **Rear-row passengers** lose the rear window (true to the 9600).
- **Brightwork** is kept brand-neutral throughout.

## 5. Proposed order (after your approval)

1. **Rear face** (R1–R5): least risk to the cockpit; quick previews, then a Unity check.
2. **Front cap** (F1–F5) with the cockpit check from the driver's eye.
3. **Side adaptations** (S2–S4).
4. **Livery** from your sheet, with Hindi via Noto Sans Devanagari.
5. **Full validation:**
   - BusVisualTests, CoachPhysicsTests, NavigationTests;
   - full route;
   - front, side and rear screenshots next to the references;
   - APK.

## 6. Decisions needed

From the livery mapping:
1. **Emblem:** original placeholder (recommended) or the real seal?
2. **Website text:** omit (recommended) or keep?
3. **Upper body:** fully black above the waist?
4. **Font:** OK to download Noto Sans Devanagari once (build-time only)?

New with this audit:

5. **Rear window:** remove it as on the real 9600?
6. **Length and wheelbase:** keep 12.0 m / 6.0 m (recommended, physics unchanged), or lengthen to the 12.2 m / 6.2 m spec? That would mean re-tuning and re-testing the physics.
