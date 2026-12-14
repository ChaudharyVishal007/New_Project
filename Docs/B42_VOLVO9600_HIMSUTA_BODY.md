# B4.2: Volvo 9600-inspired body redesign + HRTC Himsuta livery

**Where to look:**
- **Final views** (front, front 3/4, rear, rear 3/4, door side, driver side): `Docs/Screenshots/B42/final_front_rear_sides.png`, plus individual shots in `Docs/Screenshots/B42/after/`.
- **Driver seat and cabin:** `Docs/Screenshots/B42/after_cabin/`.
- **B1 vs B4.2:** `Docs/Screenshots/B42/before_after_B1.png`.
- **Comparison against the real photos and your livery sheet:** `Reference/B4_Volvo9600_Himsuta/B42_comparison_vs_references.png` (private, because it contains third-party photos).
- **Plan documents:** `Docs/B4_BODY_GEOMETRY_AUDIT.md`, `Docs/B4_LIVERY_MAPPING.md`.

**What this is:**
- Original geometry and artwork **inspired by** the Volvo 9600 and the HRTC Himsuta colours.
- No Volvo badge, brand bar or wordmarks; no official seal (original placeholder roundel); no website.
- Not an official or licensed HRTC or Volvo vehicle.
- Colours are APPROXIMATIONS.
- Results are from the Unity Editor only; nothing has been tested on an Android device.

## Your decisions, as applied

| # | Decision | Applied |
|---|---|---|
| 1 | Original placeholder emblem | ✔ |
| 2 | No website | ✔ |
| 3 | Fully black above the waist | ✔ |
| 4 | Noto Sans Devanagari, downloaded once, build-time only | ✔ `Tools/Blender/fonts/` (SIL OFL licence included); the game ships only the baked texture and stays offline |
| 5 | No rear window | ✔ |
| 6 | Keep 12.0 m length and 6.0 m wheelbase, chassis and physics | ✔ |

## Geometry changes (all in `Tools/Blender/build_hrtc_volvo.py`)

**Rear (remodelled):**
- Rear window and its glass removed: a solid upper panel with a frame.
- Rounded corner pillars: the rear face is pulled forward at the corners by 0.26–0.34 m (`nose_dy`).
- Tall red tail clusters, narrowing toward the top, at both corners. Each has three round LED elements with bright bezels: indicator (amber), static white, reverse.
- Engine hatch with outline gaps and two horizontal bright slots; the old louvres were removed.
- Wide low bumper, rubber lip, segmented red reflector strip; plate moved onto the hatch area.
- The high-mounted stop lamp is kept.
- All parts are snapped onto the curved rear skin by ray cast.

**Front (remodelled):**
- **Panoramic windscreen** whose bottom edge sweeps up toward the corners (1.31 m in the centre, 1.60–1.72 m at the corners). It wraps round a stronger rounded nose (corner set-back 0.12 m at the bumper, 0.48 m at the top).
- Raised glossy **black V mask** under the screen, with a **horizontal bright bar**.
- **L-shaped LED headlamps** in the corner panels: two round projectors, an L-shaped daytime strip and an indicator.
- Black lower intake with slats; **wide low bumper** with a rubber lip; round fog lamps.
- **Black visor** along the top of the screen, blending into the roof cap.

**Side (adapted):**
- Roof edge rounded to a 0.36 m radius.
- **Low faired AC unit** with tapered ends.
- Black lower skirt (livery); black arch lips kept.
- Proportions, window band, door, driver window, luggage bays, wheels and axles unchanged.

**Interior re-fit (`hrtc_interior.py`):**
- The cabin (rear wall, racks) follows the rounded rear corners; the cockpit follows the stronger nose.
- No other interior change.

**Build robustness (needed on the reshaped body):**
- `cut_checked` now also detects a boolean that silently keeps the cutter's faces (a slab standing out of the body). It retries with the float solver, and for openings falls back to slicing the hole.
- Glass and door panels are sliced from the skin instead of boolean-intersected.
- New cut planes are kept clear of existing cutter edges.

## Livery (redrawn from your sheet, not copied)
- `Tools/Blender/hrtc_livery_9600.py` with the lettering tool `Tools/Blender/livery_text.swift` (CoreText, Noto Sans Devanagari).
- **Sides:** black upper body sweeping down the front corner, gold dividing line along its edge, mint field and feathers at the front quarter, dark-green lower body, black skirt.
  - **Driver side (English):** "HIMACHAL ROAD TRANSPORT CORPORATION" and "HIMSUTA" slanting down toward the front.
  - **Door side (Hindi):** "हिमसुता" rising toward the rear and "हिमाचल रोड ट्रांसपोर्ट कारपोरेशन".
  - Both sides: placeholder roundel, EMERGENCY EXIT label, fictional yellow fleet tag.
- **Front:** black visor with "HRTC", black mask, mint corner "wings" and lower front, gold line along the mask, "GOVT. VEHICLE".
- **Rear:** black upper panel with "HRTC" and "Himachal Parivahan", red/white corner stripes, gold line, dark-green lower, mint bumper, black skirt.
- **Lettering size:** fixed in metres, uniform scale, so nothing is stretched. Left and right are oriented correctly; lettering is never mirrored.

## Preserved and verified
- **Lamps:** the groups `Lamp_Head`, `Lamp_Brake`, `Lamp_Reverse` and `Lamp_IndicatorL/R` keep their names.
  - Tests: indicators on the correct sides (x ∓1.20), tail lamps on with the headlights, brake lamps when braking, reverse lamps in reverse.
  - `Headlamp_L/R` markers moved to the new lamp positions.
- **Door:** opens 0.86 m and closes.
- **Cockpit:** gear, needles, steering ±727°, warning lamps and night all work. The windscreen view from the B2 driver seat is clear (see `after_cabin/`).
- **Chassis:** wheel, axle, length and wheelbase unchanged; collider as in B4; physics tests below.

## Validation
| Check | Result |
|---|---|
| BusVisualTests (B1 lamps, door, LOD; B2 cockpit) | **32 PASS / 0 FAIL** |
| CoachPhysicsTests (B3) | **29 / 0** |
| NavigationTests (M8) | **30 / 0** |
| Full Kangra route, 18,150 m | **PASS**: 0 impacts, 0 launches, 0 terrain contacts, 0 stuck; average 36 km/h, max 59 km/h; max tilt 8.0°/7.8° at s = 304 m (road surface) |
| Console errors | 0 |

**Performance (Editor):**
- Frame time at ISBT: 22.8–23.1 ms.
- Triangles: whole bus close up 147,728 (30 draw calls); LOD1 39,520; LOD2 3,144.
- Materials and textures unchanged (9 / 8).

**Release APK:** `~/Downloads/BharatBusSimulator.apk`, rebuilt after the final visual fixes (see below), build succeeded.
- Permissions: only `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` (Android-generated); **no INTERNET**.
- The packed scene contains the B3 suspension block (damping 0.35) and the body collider.
- **Physical Android testing: still pending.**

## Remaining differences from the real 9600 (honest)
1. The real nose is longer and more bulbous. Ours keeps the existing front overhang (12.0 m body) and a moderately raked screen.
2. The rear upper panel is glossy and catches a strong sky highlight in bright sun. That is realistic, but it can wash out the lettering at some angles.
3. Mirror arms, door and luggage-door details are simplified.
4. Colours are approximate (no colour-card photo).
5. Your sheet's small details (amber side markers, EURO badge, roof hatches) are partly represented by existing geometry; Volvo marks are deliberately omitted.

**Backup:** `Backups/PreB42_2026-12-06/`.

## Final visual fixes (after the first B4.2 build)
- **"HRTC" on the visor** is now real white lettering lying on the curved visor. The flat projection faded into the roof there.
- **Windscreen cutter:** its back face was moved off the existing cut planes. This removed a stray sliver of inner lining visible at the front corners.
- **Roof-edge radius set to 0.24 m.** 0.30 m and above made the window-top and windscreen booleans fail (tested at 0.01 / 0.24 / 0.30 / 0.36). The roof-edge change is therefore modest: B1's bevel was 0.22 m.
- **After the fixes:** BusVisualTests 32/0, 0 console errors. Physics, colliders and the route are unaffected (visual-only geometry).
- **Final shots:** `Docs/Screenshots/B42/final/` (front, front 3/4 both sides, both sides, rear, rear 3/4).
