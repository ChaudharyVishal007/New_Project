# B3: Heavy intercity coach physics and suspension

The audit (before any change) is in `Docs/B3_PHYSICS_AUDIT.md`.

Evidence is in `Docs/Screenshots/B3/`:
- `before_after.png`: 8 views (straight, left turn, right turn, hard brake, acceleration, uneven road, cabin braking, cabin turn).
- `traces_before_after.png`: roll and pitch over time.
- Raw CSV traces in `traces_before/` and `traces_after/`.

"Before" uses the pre-B3 springs and anti-roll on the same manoeuvre. "After" uses the B3 suspension.

All numbers below are **Unity Editor measurements**. **No Android device has been tested.** Parameter targets are **APPROXIMATIONS** typical of air-sprung coaches. They are not validated Volvo 9400 / HRTC data, and the bus is not claimed to be physically accurate to a real Volvo.

## 1. Audit findings

1. **Gearbox bug.** With the accelerator held (the on-screen and keyboard pedals are on/off), the bus never left 1st gear and was capped at **25 km/h**. The full-throttle upshift needed 2nd gear to land above 1,450 rpm, which means 2,552 rpm in 1st, above the 2,350 rpm governor cut.
2. **Springs too stiff for a coach.** 378 kN/m on every wheel gave about **2.0 Hz front / 1.5 Hz rear** body bounce. Roll gradient was 3.0°/g (1.3° at 0.44 g) and brake dive 0.78° at 0.95 g, so the bus read as light and rigid.
3. One anti-roll value for both axles; no front/rear balance.
4. The cabin camera was rigid to the body.
5. Fine as they are: ride height, ground contact, no launches, low-speed turning radius, no rollover.

## 2. What changed

| Area | Change | File |
|---|---|---|
| **Gearbox** | Full-throttle kick-down 1,350 → 1,200 rpm; upshift anti-hunt margin +100 → +50 rpm. With the pedal held, 1→2 now happens at about 2,200 rpm and 2nd lands at about 1,300 rpm (above the kick-down threshold, so no hunting). Ratios, shift time and the torque model are unchanged. | `Scripts/Bus/BusController.cs` (`UpdateGear`) |
| **Suspension** | New `ConfigureSuspension()` runs in `Awake` (with `coachSuspension` on). Per corner: k = (2πf)²·m and c = 2ζ√(k·m), with m the corner's static sprung load from the existing centre of mass and axle positions. PhysX already carries the static load, so **ride height is unchanged** (rest compression 0.401 vs target 0.40). | `BusController.cs` |
| **Anti-roll** | Per axle (front 9,000 / rear 14,000). The legacy single `antiRoll` is kept and used when `coachSuspension` is off. | `BusController.cs` (`ApplyAntiRoll`) |
| **Cabin head motion** | Cabin view only, visual only. The driver's head is a critically damped spring (2.2 Hz) driven by `BusController.LocalAccel` (already computed). Braking moves it forward, acceleration back, cornering to the outside, bumps up and down. Clamped to **3.5 cm / 1.2°**. `cabinHeadMotion` = 0 turns it off. `HeadOffset` is exposed for tests. Chase, Orbit and Door are unchanged. | `Scripts/Camera/BusCamera.cs` |
| **Tests** | New `Tools/Tests/CoachPhysicsTests.cs` (29 checks) | |
| **Scene** | `BusController` serialises the new B3 fields (no other scene change) | `Assets/Scenes/HP_Kangra.unity` |

**Not changed:**
- mass, centre of mass and inertia;
- tyre friction curves;
- brake torque, retarder and engine model;
- steering lock and rate;
- WheelColliders, colliders, the B1 exterior, the B2 cockpit and cabin, the B2 visual steering ratio (18), the cockpit instruments;
- the navigation system, the route and roads.

Backup: `Backups/PreB3_2026-12-05/` (`BusController.cs`, `BusCamera.cs`, `HP_Kangra.unity`).

## 3. Parameters, before and after

| Parameter | Before | After |
|---|---|---|
| Front spring / damper (per wheel) | 378,386 N/m / 30,271 N·s/m | **169,433 / 13,982** |
| Rear spring / damper (per wheel) | 378,386 / 30,271 | **344,889 / 26,499** |
| Body bounce frequency front / rear | ≈ 2.0 / 1.5 Hz | **1.35 / 1.45 Hz** |
| Damping ratio front / rear | ≈ 0.49 / 0.38 | **0.35 / 0.35** (0.45 and 0.55 tried: almost the same, slightly firmer) |
| Anti-roll front / rear | 35,000 / 35,000 | **9,000 / 14,000** |
| Full-throttle kick-down / upshift margin | 1,350 rpm / +100 | **1,200 rpm / +50** |
| Mass, COM height, wheelbase, track, tyres, brakes, steering | 13,500 kg, 1.24 m, 6.0 m, 2.2 m, … | unchanged |

## 4. Results (flat test pad, same inputs before and after)

| Manoeuvre | Before | After |
|---|---|---|
| Steady full throttle | **stuck in 1st, 25 km/h** | 1→2→3→4, **65 km/h after 20 s** (53 km/h at 12 s) |
| Turn, 20 km/h (1.5 m/s²) | 0.50° roll | 0.92° |
| Turn, 40 km/h (2.4 m/s²) | 0.73° | 1.44° |
| Turn, 55 km/h (4.3 m/s²) | 1.33° | **2.54–2.60°** |
| Roll gradient | 3.0°/g | **5.9°/g** |
| Roll return after release (to within ±0.3°) | 0.2–0.8 s | 0.33–0.81 s, overshoot ≤ 0.71° (at 20 km/h) |
| Full brake, 50 → 0 km/h | dive 0.75–0.78°, 10.5 m | **dive 1.34°**, **10.4 m** (stopping preserved) |
| Full throttle from rest | nose up 0.41° | **0.72°**, rear compressed more than front |
| Three 6 cm bumps at about 37 km/h, coasting | peak roll 0.35°, pitch 0.28°, sharper spikes | **peak roll 0.28°, pitch 0.22°**, smoother (see traces) |
| Lane change at 70 km/h | roll 1.29° | 2.19°, all wheels grounded, settles to 0 |
| Full lock at 30 / 50 / 70 km/h | 1.6 / 2.5 / 2.7°, upright | 3.4 / 5.1 / 5.6°, upright, no flip |
| Low-speed full lock | 8.6 m radius | 8.6 m |
| Cabin head, hard braking | rigid | forward 3.3–3.5 cm (clamped), back to 0 at rest |

**Route** (existing M0b autopilot, full ISBT → Kangra, 18.15 km, hairpins, climbs and descents):
- 0 impacts, launches, terrain contacts and stuck events;
- maximum tilt 7.8° pitch / 7.7° roll at s = 304 m (8 km/h), which is the road surface there (6.7° roll before);
- 0 console errors.

**6.18 km high-speed pass (64 km/h):** maximum vertical acceleration **4.7 m/s² (was 10.1)**, 0 airborne frames.

## 5. Tests

| Suite | Result |
|---|---|
| `CoachPhysicsTests` (new) | **29 PASS / 0 FAIL** |
| `BusVisualTests` (B1 + B2: lamps, door, LOD, cockpit needles, gear, steering wheel, tell-tales, materials) | **32 / 0** |
| `NavigationTests` (M8) | **30 / 0** (rain N/A, as before) |
| Route autopilot, full route, and the 6.18 km pass | PASS |
| Console | 0 errors |

What `CoachPhysicsTests` covers, by brief item:
1. Straight line
2. Roll grows with lateral acceleration, sits within 4–8°/g, is limited when slow and controlled when fast, and leans to the outside
3. Smooth return
4. Brake dive 0.8–2.5° and settling
5. Squat 0.2–1.5°
6. Bump response
7. No excessive bouncing (motion over 0.05° ends within 1.5 s)
8. Wheel contact in ordinary turns
9. No bump-stop contact (clipping proxy)
10. No launch
11. No flip at full lock at 30 / 50 / 70 km/h
12. Low-speed radius 7–11 m
13. Lane change at 70 km/h
14. Stopping distance within 10% of the pre-B3 springs
15. Gearbox upshifts with the pedal held; retarder engages

It also checks the head motion: bounded, back to zero at rest, can be switched off, and the camera sits exactly on the B2 eye when stopped.

Items 16 and 17 (navigation, cockpit and exterior) are covered by `NavigationTests` and `BusVisualTests`.

No existing assertion was weakened. During development, three B3 test-setup errors were fixed:
- the bump was placed beyond the test window after the gearbox fix;
- the camera was sampled between the physics interpolation update and the camera's own update;
- throttle on/off squat was counted as bump bounce.

## 6. Performance (Editor, Apple Silicon; not a phone)

- **Frame time.** ISBT 23.9–24.0 ms, town 21.4–21.5 ms, highway 17.9–18.0 ms, Kangra 9.5–9.7 ms. B2 was 23.8 / 21.3 / 18.5 / 9.6 ms, so the difference is within noise. Batches are unchanged.
- **Per-call cost.** `BusController.FixedUpdate` about 4 µs per call, **0 B allocated**. `BusCamera.UpdateHead` about 1 µs, 0 B.
- **What B3 does not add:** Rigidbodies, raycasts or FixedUpdate work. The suspension setup runs once in `Awake`.
- **Release APK.** 470.69 MB (+about 7 KB vs B2). No `INTERNET` permission; the only permission is the Android-generated `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`.

## 7. Remaining limitations

- Targets are typical coach values (APPROXIMATION). There is no validated Volvo 9400 / HRTC suspension, COM or inertia data.
- **Brakes are still strong** (peak about 9.2 m/s², about 0.95 g, including the retarder). A real coach emergency stop is about 0.6–0.7 g with ABS. Left unchanged because the brief requires braking to be preserved. There is no ABS model.
- **Tyres grip about 0.9 g** at full lock at 70 km/h without wheel lift. A real coach would slide or tip earlier. Unchanged (no tyre data; lowering grip risks sliding on hairpins).
- **Peak acceleration at launch** (about 4.4 m/s² spike from torque-converter multiplication) is high for 13.5 t. Unchanged (drivetrain preserved).
- Steering at highway speed allows about 1 g of lateral demand at full input (9° lock at 70 km/h). The game relies on the player.
- Roll overshoot at 20 km/h (about 0.7°) comes from the bus's yaw response when the steering returns quickly, not from the springs.
- **Body flex, separate cab/air-bag dynamics, seat movement and passenger effects are not modelled.** The whole coach is one rigid body on 4 WheelColliders; the rear dual wheels are visual only.
- Evidence uses a flat test pad for repeatable manoeuvres; the route itself was tested with the autopilot. Test-only visuals created at runtime (bump markers) rendered incorrectly in the Editor, so they were left out of the screenshots. The bump colliders work, as the traces show.
- **Physical Android testing is still pending.**


## 8. B3.1: Final configuration check and braking/grip audit (2026-12-05)

### 8.1 Exact tested settings
- **Scene and code.** `HP_Kangra.unity` (the only build scene, and the only file containing a `BusController`; there is no bus prefab) stores `coachSuspension 1, rideFreq 1.35/1.45, dampingRatio 0.35, antiRoll 9000/14000`. The field default in `BusController.cs` is also 0.35.
- **All four wheels.** The wheel colliders in the scene still store the pre-B3 values (378,385.75 / 30,270.86 on 4 of 4 wheels). `BusController.Awake` → `ConfigureSuspension()` overwrites them on both axles (front 169,433 / 13,982, rear 344,889 / 26,499; confirmed at runtime by `CoachPhysicsTests`).
- **No hidden overrides.** `ConfigureSuspension` is the only runtime code that writes `suspensionSpring`. Nothing at runtime writes friction curves. `BusSetupWizard` / `TestSceneBuilder` change springs only when their editor menus are run.
- **Previous APK is not the tested build.** The values block was searched in the APK's packed scene (`level0`) as raw floats. The 20:06 APK contains **`dampingRatio 0.45`**: it was built from the scene before the 0.35 save at 20:07:47. It is **not** the final B3 build.

### 8.2 Where 0.95 g braking and 0.9 g cornering come from

**Braking is limited by brake torque, not tyre grip.** Full pedal, from `BusController.FixedUpdate`:

| Source | Calculation | Deceleration |
|---|---|---|
| Foundation brakes | 26,000 Nm × (0.55 front + 0.45 rear) × 2 wheels = 52,000 Nm ÷ 0.52 m = 100 kN; ÷ 13,980 kg (body + wheels) | **≈ 7.2 m/s²** |
| Driveline retarder | pedal above 35% → 100%: 2,400 Nm × 5.29 = 12.7 kNm at the axle, above 25 km/h | **≈ 1.75 m/s²** |
| Engine braking | only with the converter locked: ≈ 0.2 m/s² | **≈ 0.2 m/s²** |
| Drag + rolling resistance at 50 km/h | | **≈ 0.12 m/s²** |
| **Sum** | | **≈ 9.3 m/s² (0.95 g)**, matching the measured 9.2–9.3 |

**Why the wheels never lock.** The tyres could carry far more braking force than this: forward friction peak 1.1 × stiffness 1.6. The front brake (14.3 kNm per wheel) is well below the lock-up torque on dry tarmac, so the wheels never lock. That is why there is no skid and no need for ABS today.

**The biggest gameplay factor is the pedal.** It is **binary** (keyboard and touch), so every brake press is an emergency stop. A real driver uses about 0.1–0.3 g for normal stops.

**Test conditions** were ideal: flat, dry, laden mass 13.5 t, full pedal from 50 km/h. Mass is not the cause: deceleration from brake torque scales as 1/m, so a lighter (unladen) bus would stop harder still.

**Cornering about 0.9 g** at full lock at 70 km/h comes from two things:
- **Steering geometry.** The 9° lock at 70 km/h asks for about 1.0 g (radius = 6 m ÷ tan 9° ≈ 38 m).
- **Tyre saturation** at about 0.9 g (the measured 8.9 m/s² is below the demanded 10 m/s²; the bus scrubs speed from 70 to 46 km/h).

The bus does not tip because the WheelCollider tyre forces act 0.1 m above the contact patch, and the static stability factor for track 2.2 m and centre-of-mass height 1.24 m is about 0.9–0.96.

### 8.3 Conservative calibration plan (recommended, not implemented)

Each stage needs `CoachPhysicsTests`, a full-route drive and an on-device feel check. Do them one at a time.

**Stage 1: progressive brake pedal (lowest risk).**
- Air-brake-like build-up in `BusInput`: the brake ramps 0 → 1 over about 0.4 s while held and releases in about 0.2 s.
- A tap gives a gentle stop; holding still reaches full braking, so maximum safety is unchanged.
- Existing stopping-distance assertions stay valid apart from about 0.2 s of build-up delay (about +2.5 m from 50 km/h), which must be stated in the test.

**Stage 2: brake torque calibrated to about 0.7 g at full pedal including the retarder.** *Done in P5-04 (2026-12-17), with your approval: `brakeTorque` 17,200 Nm, measured 6.49 m/s² full pedal 40 → 5 km/h on the flat after a powered run-up (`PowertrainTests` 05). The table in 8.2 describes the pre-P5-04 tuning.*
- `brakeTorque` 26,000 → about 17,500–18,000 Nm.
- Effect: 50 → 0 km/h at full pedal goes from about 10.4 m to about 14 m. Typical coach dry-road emergency stops are about 13–16 m (APPROXIMATION).
- This **intentionally** changes "stopping distance within ±10% of pre-B3". The check would be re-based to a target band (for example 0.65–0.75 g, 12–16 m) **only with your approval**.

**Stage 3: lateral tyre grip.**
- Sideways stiffness 1.8 / 2.2 → about 1.4 / 1.7, aiming at a 0.75–0.8 g limit.
- Keep the front lower than the rear, so the bus understeers (pushes wide) rather than spins.
- Verify:
  - hairpins on the route autopilot (they need only about 0.1–0.2 g);
  - the lane change at 70 km/h;
  - roll still 4–8°/g.
- Forward stiffness unchanged.

**ABS: not now.**
- Wheels cannot lock on dry roads with the current or Stage 2 torque, so an ABS model would never act and could not be tested meaningfully.
- It becomes necessary with wet or ice friction (the planned M4 weather). Example: wet μ ≈ 0.5 with about 34 kN front wheel load gives about 8.8 kNm lock torque, below the Stage 2 front brake of about 9.8 kNm, so the front wheels would lock.
- ABS should therefore be added together with the surface-friction work, with its own lock and modulation tests.

### 8.4 B3.1 regression and release build: status

**Release build: DONE.**
- `~/Downloads/BharatBusSimulator.apk`, built **2026-12-05 21:13 IST**, **470,685,684 bytes (470.69 MB)**, `[Android] BUILD SUCCEEDED`.
- Before that, Unity sat blocked in a native modal dialog (main thread in `_NSTryRunModal`) from about 20:13 to 21:12. The build ran as soon as the dialog was closed.
- **Permissions:** only `com.bharatbus.simulator.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` (Android-generated). **No `INTERNET`.**
- **Tested settings are in the APK.** The packed scene (`assets/bin/Data/level0.split*`) contains exactly **one** `BusController` B3 block with `coachSuspension=1, rideFreq 1.35/1.45, dampingRatio 0.35, antiRoll 9000/14000`, and **zero** blocks with 0.45. The 20:06 APK (0.45) has been replaced and is not the B3 build.

**Regression on this exact configuration (Editor, Play mode; run started 2026-12-05 21:14):**

| Check | Result |
|---|---|
| `CoachPhysicsTests` | **29 PASS / 0 FAIL**. Hard braking: 50→0 in 10.5 m, dive 1.34°, no bump-stop contact. High-speed lane change at 70 km/h: roll 2.18°, all wheels grounded, settles. Full lock at 70 km/h: upright. Gearbox reaches 4th / 65 km/h. Retarder engages. |
| `BusVisualTests` (B1 + B2) | **32 / 0** |
| `NavigationTests` (M8) | **30 / 0** (rain N/A, as before) |
| 6.18 km stretch at 64 km/h | PASS: 63 km/h held, max vertical 5.6 m/s², max roll 8.4° (road camber), 0 airborne frames, no events |
| Console | 0 errors |
| Full route ISBT → Kangra (climbs, descents, hairpins) | **PASS** (re-run 2026-12-06; the first attempt stalled overnight with the Editor unresponsive and was stopped): 18,151 m, 1,817 s simulated, average 37 km/h, max 59 km/h, **0 impacts, 0 launches, 0 terrain contacts, 0 stuck**. Max tilt 7.6° pitch / 7.7° roll at s = 304 m (8 km/h, the road surface). 0 console errors. |

**Remaining:** physical Android device testing (not done). The braking/grip calibration in 8.3 is a recommendation awaiting your decision; nothing was changed.
