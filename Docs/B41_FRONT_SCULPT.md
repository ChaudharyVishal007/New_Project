# B4.1: Front sculpt and cockpit re-fit

This follows `Docs/B4_VOLVO9600_HIMSUTA.md`.

- **Before/after (B4 → B4.1):** `Docs/Screenshots/B41/before_after.png`
- **Screenshots:** exterior in `Docs/Screenshots/B41/after/`, cockpit and cabin in `Docs/Screenshots/B41/after_cabin/`
- **Reference comparison (private):** `Reference/B4_Volvo9600_Himsuta/reference_vs_B41.png`

Everything here is original geometry and artwork **inspired by** the Volvo 9600 front, with no badge. All results are from the Unity Editor; it has **not been tested on an Android device**.

## Changes

| Area | B4 | B4.1 |
|---|---|---|
| Nose in plan view | square, 0.22 m corner radius | **rounded**: the corner set-back grows with height, from ≈ 0.10 m at the bumper to ≈ 0.42 m at the windscreen, and fades out by y = −5.2 so the sides stay straight (`nose_dy` in `build_hrtc_volvo.py`) |
| Windscreen | flat face, 1.34–3.40 m | **wraps round the curved corners** to y = −5.24, then a slim A-pillar |
| Door | y −5.80…−4.92 (it would sit on the curve) | **y −5.20…−4.32**, on the flat side (the flat leaf still slides 0.86 m back) |
| Driver window | −5.66…−4.98 | **−5.14…−4.40**, beside the driver's seat |
| Door-side first window | from −3.95 | from −3.60 (the roundel panel sits behind the moved door) |
| Headlamps | angular clusters | sweep **up into the corners** (outer edge to 1.36 m) |
| Bumper lip | straight box | follows the rounded skin |
| Front livery | mint lower front, small black mask | **black band** carries the lamps and grille across the full width; the mint below forms a **smile** rising up the corners; silver line; "GOVT. VEHICLE" |
| Side livery | — | black wrap and visor ahead of the door and driver window; roundel moved |
| Windscreen (outside view) | 22% opaque | **45%**, so it reads as glass from outside. The cabin camera still uses the inner windscreen (6%), so the driver's view is unchanged |

**Interior re-fit** (`hrtc_interior.py`):
- The static cockpit (dashboard, landing, driver well) goes through the same nose deformation, after splitting its long edges, so nothing pokes through the rounded corners.
- The steering wheel, cluster and pedals are on the centre line, so the deformation leaves them unchanged.
- Entrance steps, deck edge, entrance pole and rail moved back 0.6 m with the door; the extinguisher moved to the front landing.

**Build fixes found on the way:**
- The extra cut planes near the nose must be added **after** the corner bevel and must not coincide with existing planes. Otherwise the bevel overlaps, the exact boolean fails, and the fallback solver re-caps the inner shell, which blocked every window from inside.

## Validation (Editor)

| Check | Result |
|---|---|
| BusVisualTests | **32 / 0** (door opens 0.86 m and closes; lamps; LOD; cockpit needles and gear; steering wheel; warning lamps) |
| CoachPhysicsTests | **29 / 0** |
| NavigationTests | **30 / 0** |
| Full route, 18,150 m | **0 impacts, launches, terrain contacts or stuck events**; average 36 km/h; max tilt 7.8°/7.6° at s = 304 m (road) |
| Cockpit, cabin, door, night | working (`after_cabin/`) |
| Missing materials / console errors | 0 / 0 |

**Performance:**

| | B4 | B4.1 |
|---|---|---|
| Exterior LOD0 triangles | 20,402 | 24,708 (denser nose) |
| Bus close up (LOD0, incl. interior) | 127,897 | 135,882 |
| LOD1 / LOD2 | — | 36,965 / 2,470 |
| ISBT frame | 23.5 ms | 22.9–23.2 ms |

**APK:** `~/Downloads/BharatBusSimulator.apk`, built **2026-12-06 16:57**, **471,154,796 bytes (471.15 MB)**, build succeeded.
- Permissions: only `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`; **no INTERNET**.
- The packed scene contains the B3 suspension block (damping 0.35) and the B4 collider.

## Still different from the real 9600
1. The real front is a single smooth, deeply curved surface. Ours is a rounded box with a near-vertical lower fascia and a moderately raked screen.
2. The real headlamps are larger and run along the windscreen pillar. Ours are smaller clusters that rise into the corner.
3. The real visor and roof cap are more sculpted. Ours is a black band.
4. The rear is still unverified (no reference photo).
5. Colours are still approximate (no colour-card photo).

Closing gaps 1–3 would need a hand-modelled front cap (a separate mesh) rather than the extruded, deformed profile. That is a larger task.

**Backup:** `Backups/PreB41_2026-12-06/`.
