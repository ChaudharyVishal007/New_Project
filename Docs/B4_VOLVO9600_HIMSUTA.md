# B4: Volvo 9600-inspired coach in Himsuta-style greens (stage 1)

Assessment and references: `Docs/B4_VOLVO9600_HIMSUTA_ASSESSMENT.md`.

**Comparisons:**
- Before/after: `Docs/Screenshots/B4/before_after.png`.
- Against the reference photos (private, copyrighted): `Reference/B4_Volvo9600_Himsuta/reference_vs_B4.png`.

**After screenshots:**
- Exterior: `Docs/Screenshots/B4/after/` (11 views).
- Cockpit and cabin: `Docs/Screenshots/B4/after_cabin/` (10 views).

**What this is not.** This is an **original model and original artwork inspired by** the visible design of the Volvo 9600 and the current HRTC Himsuta colour scheme. It is not a copy of Volvo's model, it carries no Volvo badge or brand bar, and it does not use the corporation's seal. It is **not** an official or licensed HRTC or Volvo vehicle. Colours are **APPROXIMATIONS** sampled from photos. All measurements are from the Unity Editor; it has **not been checked on an Android device**.

## 1. What changed

| Area | B1/B2 | B4 |
|---|---|---|
| Body height | 3.52 m (+6 cm crown) | **3.62 m** (+6 cm crown), low faired AC pod: **about 3.84 m overall** (9600 seater spec: about 3.8 m) |
| Front profile | upright, roof edge at y −5.15 | near-vertical lower fascia, **windscreen raked about 19° from 1.8 m**, flowing into a domed roof; **taller windscreen** (1.34–3.40 m) |
| Side glazing | framed panes 2.04–3.20 m with sliding sections, starting just behind the door | **flush smoked band 2.02–3.36 m**, thin joints only. Door side: a solid panel (roundel) between door and first window. Driver side: glass right behind the driver window, for visibility |
| Front lamps | 4 round projectors in a flat black bar | **angular LED clusters** (3 modules + DRL light guide + indicator strip each side), snapped onto the curved skin by ray cast; recessed slatted grille; no badge |
| Mirrors | rabbit-ear | long **antenna arms** from the roof edge |
| Rear | rounded box | rounder roof dome; high-mounted stop lamp moved under it; rest kept (**no rear reference photo, so unverified**) |
| Livery | white, blue and red geometry bands | **projected artwork** (`Tools/Blender/hrtc_livery_9600.py`, original). Details below the table. |
| Glass (outside view) | 62% opaque | **82%** deep smoked band. The cabin camera still uses the 42% inner glass, so the driver's and passengers' view out is unchanged |
| Body collider | 0.39–3.59 m | **0.39–3.70 m** (contact only; mass, centre of mass, inertia and suspension unchanged) |

**Livery contents:**
- deep bottle-green body;
- mint fascia, front corners and door;
- mint brush-stroke swoosh with feathers;
- gold waist line with a front kick-up;
- black visor with "HRTC";
- "GOVT. VEHICLE" plate on the mint;
- original placeholder roundel;
- English side lettering.

**How the livery works.** `hrtc_livery_9600.py` draws side (left and right), front and rear images in metres. During the albedo bake, the generator's Paint material projects them by face normal (side → y,z; front and rear → x,z; roof → body green) and blends at rounded corners. Grime and AO still apply. No new runtime material or texture.

**Unchanged:** the B2 interior and cockpit (only the rear wall was lowered, because it poked through the rounder rear dome), the B3 physics, the lamp, door and indicator systems, wheels, navigation and the route.

## 2. Colours (APPROXIMATION)

| Colour | Photo sample | Used in B4 | Why it differs |
|---|---|---|---|
| Dark green | #123A31 | **#0E3229** | Unity's ACES tonemapping lifted the sample to a teal-green |
| Mint | #6CC4B4 | **#64BEA3** | the sample rendered too cyan in Unity; shifted greener toward the delivery photo |
| Gold | #D6A22E | #D6A22E | — |

Replace these once a daylight photo with a colour card (or the operator's paint codes) is available. The only place to change them is the palette at the top of `hrtc_livery_9600.py`; then rebuild.

## 3. Validation (Editor)

| Check | Result |
|---|---|
| `BusVisualTests` (lamps, door, LOD, cockpit needles and gear, steering wheel, tell-tales, materials) | **32 PASS / 0 FAIL** |
| `CoachPhysicsTests` (B3) | **29 / 0** (with the new collider) |
| `NavigationTests` | **30 / 0** |
| Full route, 18.15 km | see section 6 |
| Cockpit / cabin | needles, gear display, steering wheel to ±727°, warning lamps, door, night: all working (`after_cabin/`) |
| Missing materials | 0 |
| Console errors | 0 |

## 4. Performance (Editor)

| | B2/B3 | B4 |
|---|---|---|
| Exterior LOD0 triangles (body + glass) | 26,779 | **20,402** |
| Whole bus at close range (LOD0, incl. interior) | 134,711 triangles / 30 draw calls | **127,897** / 30 |
| LOD1 / LOD2 | 37,971 / 2,676 | 35,563 / 2,039 |
| Materials / textures | 9 / 8 (23.8 MB Editor) | same |
| ISBT frame / batches | 23.8–24.0 ms / 3,292 | 23.5–23.7 ms / 3,295 |

Lower triangle counts mainly come from the flush glazing (no sliding sections or frames) and the livery being texture, not geometry.

## 5. Remaining gaps (honest)

1. **Front shape (biggest gap).** The real nose is strongly curved in plan view, with a wraparound screen, a deep black "eyebrow" visor and headlamps sweeping up into the corner. B4's front is still square in plan view with a 0.22 m corner radius. Rounding it means re-fitting the B2 dashboard, steps and door landing, which are built to the square front. Suggested next step: **B4.1 front sculpt + cockpit re-fit**.
2. **Rear:** unverified (no reference photo); it keeps the B1 layout in the new colours.
3. **Lettering:** Devanagari side lettering isn't possible with the current tools (no complex-script shaping in PIL or Blender here), so the side text is English.
4. **Branding:** the roundel is an original placeholder by design, and there is no Volvo badge. Exact branding is your decision.
5. **Colours:** approximate (section 2).
6. **Wheelbase and length:** kept at 6.0 m / 12.0 m (9600 12.2 m: 6.2 m / 12.2 m) so the physics wheel positions and tests stay valid. The visual difference is about 2%.
7. **Height and centre of mass:** the centre of mass is unchanged although the body is 10 cm taller (no validated data). The B3 roll tests still pass.

## 6. Files

**New:**
- `Tools/Blender/hrtc_livery_9600.py`
- `Tools/Blender/livery/*.png`
- `Docs/B4_VOLVO9600_HIMSUTA.md`
- `Docs/Screenshots/B4/`
- `Reference/B4_Volvo9600_Himsuta/reference_vs_B4.png`

**Modified:**
- `Tools/Blender/build_hrtc_volvo.py`: roof, profile, openings, glazing, front lamps and grille, mirrors, AC pod, livery projection shader, door split by plane.
- `Tools/Blender/hrtc_interior.py`: rear wall height.
- `Assets/BharatBus/Editor/HRTCBusBuilder.cs`: collider size, outside glass tint.
- `Assets/BharatBus/Editor/GraphicsFoundation.cs`: outside glass tint.
- Regenerated: `Art/Bus/HRTC_Volvo.fbx`, wheel FBX files and atlases.
- `Assets/Scenes/HP_Kangra.unity`

**Backup:** `Backups/PreB4_2026-12-06/` (generator scripts, `Art/Bus`, builder, scene).

## 7. Route and APK
- **Full route ISBT → Kangra, 18,150 m:** PASS.
  - Simulated 1,814 s, average 37 km/h, max 59 km/h.
  - **0 impacts, 0 launches, 0 terrain contacts, 0 stuck.** The taller collider hits nothing.
  - Max tilt 7.8° / 7.6° at s = 304 m (road surface, as before).
  - 0 console errors.
- **Release APK:** `~/Downloads/BharatBusSimulator.apk`, built **2026-12-06 10:17 IST**, **471,018,188 bytes (471.02 MB; +0.33 MB vs B3)**, build succeeded.
  - Permissions: only `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` (Android-generated); **no INTERNET**.
  - The packed scene data contains the B3 suspension block (damping 0.35) and the B4 body collider (2.55 × 3.31 × 11.9 m).
- **Physical Android testing: still pending.**
