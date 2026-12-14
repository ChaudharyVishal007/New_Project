# B3: Heavy-coach physics audit (before any change)

Source read: `Scripts/Bus/BusController.cs` (379 lines), `Scripts/Camera/BusCamera.cs`, `Scripts/Core/BusInput.cs`, `Editor/BusSetupWizard.cs` + `TestSceneBuilder.cs` (wheel tuning), `Tools/Tests/*`, and the runtime values of the bus in `HP_Kangra.unity` (dumped in Play mode).
Measurements: a probe (`B3Probe`) driving the bus on a temporary flat 1.5 km collider pad, plus the existing route autopilot.

## 1. Architecture (what exists)

- **One Rigidbody**, `BusController` and 4 `WheelCollider`s (2 axles: front steered, rear driven). Rear dual wheels are visual only (B1). There is no separate body or chassis split: the visible body is a child of the Rigidbody, so all body motion is physical (the Rigidbody's own roll and pitch on the suspension).
- **Drivetrain.** Torque curve (D8K-class, 1,400 Nm) → torque converter (2.0× stall multiplication, lock-up from 2nd) → 6-speed automatic → final drive 5.29. Engine RPM follows the wheels back through the ratios. Engine braking happens only with lock-up. Governor at 80 km/h.
- **Brakes.** 26 kNm pedal (55/45 front/rear per wheel), 40 kNm handbrake on the rear, hill-hold, driveline retarder (2,400 Nm; first 35% of the pedal, or automatic on descents steeper than 3%).
- **Steering.** Speed-sensitive lock, 40° → 9° at 70 km/h. Rate limit 45°/s on the road wheels. Simple Ackermann (×1.08 / ×0.94).
- **Stability.** One anti-roll value (35,000 N per unit of normalised travel difference) on both axles.
- **Resistance.** Aerodynamic drag ½ρCdA = 3.3; rolling resistance 0.008.
- **State exposed** (read by the HUD, audio and B2 cockpit): Speed, Rpm, Gear, Reverse, `LocalAccel` (smoothed, bus space), RetarderOn, IsBraking, Throttle01, EngineLoad, SlopePercent.
- **Camera.** `BusCamera` has 4 modes (Chase with a sphere-cast against hills, Cabin, Orbit, Door). The Cabin view is rigidly attached to `CabinCamAnchor` (the B2 eye).
- **Input.** Keyboard and on-screen pedals are binary (Throttle/Brake = 0 or 1). Steering is digital, tilt, or the wheel slider.
- **Existing tests.** `BusVisualTests` (32 checks, B1/B2), `NavigationTests` (30), and the M0b route autopilot (`Drive.cs`: impacts, launches, rollover, stuck). There was **no dedicated physics test**.

## 2. Parameters (runtime, before)

| Parameter | Value | Note |
|---|---|---|
| Mass | 13,500 kg | laden 12 m coach (APPROXIMATION) |
| Centre of mass | (0, 0.95, −0.50) bus-local; **1.24 m above ground** | 36.7% front / 63.3% rear static load |
| Inertia | box 12 × 2.55 × 3.5 m | about COM |
| Wheelbase / track | 6.0 m / 2.2 m | wheels at z +3.3 / −2.7 |
| Wheel | r 0.52 m, 120 kg, suspension distance 0.28 m, target 0.40 | |
| Spring / damper | **378,386 N/m / 30,271 N·s/m on all 4 wheels** | from the setup wizard: "per-wheel load × 3.2 / travel" |
| → ride frequency | **≈ 2.0 Hz front, 1.5 Hz rear** | air-sprung coaches are typically ~1.2–1.5 Hz |
| → damping ratio | ≈ 0.49 front, 0.38 rear | |
| Anti-roll | 35,000 (both axles) | |
| Friction fwd / side | extremum 0.4/1.1, asymptote 0.8/0.6, stiffness 1.6; side 0.25/1.0, 0.5/0.75, stiffness 1.8 (front) / 2.2 (rear) | |
| Physics | fixed Δt 0.01 s, wheel substeps (5, 12, 15) | |

## 3. Measured behaviour (before)

| Manoeuvre | Result |
|---|---|
| Rest | roll 0.00°, pitch 0.00°, all wheels at the 0.40 target |
| **Steady full throttle (pedal held)** | **Stuck in 1st gear at 25 km/h, 2,296 rpm, for 30 s** |
| Steady turn, 20 km/h (1.6 m/s²) | roll 0.50° |
| Steady turn, 40 km/h (2.4 m/s²) | roll 0.73° |
| Steady turn, 55 km/h (4.3 m/s²) | roll 1.33° → **roll gradient 3.0°/g** (barely visible from any camera) |
| Brake 50 → 0 km/h, full pedal | 1.6 s, peak decel 9.3 m/s², **dive 0.78°** |
| Acceleration from rest | nose up 0.41° |
| 6 cm bump at 40 km/h | pitch 0.19°, heave 1.4 cm, no airborne frames |
| Lane change at 70 km/h | roll 1.29°, yaw 15°/s, settles, no wheel lift |
| Full lock at 30/50/70 km/h | roll 1.6 / 2.5 / 2.7°, lateral up to 8.6 m/s², no wheel lift, stays upright |
| Low-speed full lock | rear-axle path radius 8.6 m |

## 4. Problems found

1. **Gearbox bug (major, gameplay).** The full-throttle upshift needed 2nd gear to land above the kick-down threshold plus 100 rpm (1,450 rpm). That means 2,552 rpm in 1st, above the 2,350 rpm governor cut. Because the pedal is binary, a player holding the accelerator never leaves 1st and is capped at about 25 km/h. Earlier autopilot tests did not catch it because the autopilot lifts the pedal often.
2. **Over-stiff springs.** About 2 Hz at the front is close to a truck on steel springs, not an air-sprung coach. Roll (3°/g) and dive (0.78° at 0.95 g) are too small to read as a heavy, tall vehicle.
3. **One anti-roll value for both axles.** With stiff springs this adds about 40% of the total roll stiffness. There is no per-axle balance.
4. **Rigid cabin view.** The driver's head is locked to the body, so braking and cornering are felt only through the horizon moving.
5. Observed but **not changed** (preserve braking / no validated data):
   - Peak deceleration of about 0.95 g (brake torque plus retarder) is strong for a coach. Typical emergency stops are about 0.6–0.7 g with ABS.
   - Tyres allow about 0.9 g lateral at full lock at 70 km/h, where a real coach would slide or tip earlier.
   - Peak acceleration spikes of about 4.4 m/s² at launch (converter multiplication). Mean 0–30 km/h is about 2 m/s².
6. Not an issue:
   - Ride height, wheel contact in ordinary turns, no launches over bumps, roll return (settles in under 1 s), low-speed radius.
   - The ground contact logic (WheelCollider raycasts) is fine. There is no need to replace WheelColliders.

## 5. Proposed changes (smallest set)

1. **Gearbox.** Full-throttle kick-down threshold 1,350 → 1,200 rpm and anti-hunt margin +100 → +50 rpm. The 1→2 shift becomes possible at about 2,200 rpm; after the shift, 2nd lands at about 1,300 rpm, above the kick-down threshold, so it does not hunt.
2. **Suspension from physical targets.** Spring = (2πf)²·m and damper = 2ζ√(k·m) per corner, with m the corner's static sprung load from the existing centre of mass.
   - Target f ≈ 1.35 Hz front / 1.45 Hz rear, ζ ≈ 0.35 (APPROXIMATION; 0.45 and 0.55 were also tried).
   - PhysX already carries the static load, so **ride height does not change**.
3. **Per-axle anti-roll** (front 9,000, rear 14,000), to land at a roll gradient of about 5–6°/g.
4. **Keep unchanged:**
   - mass, centre of mass and inertia (no validated data, and raising the COM would cut the rollover margin);
   - tyre friction, brake torque and the retarder (braking must be preserved);
   - steering lock and rate, and the B2 visual steering ratio.
5. **Cabin head motion** in `BusCamera` (visual only): a critically damped spring driven by `LocalAccel` that already exists.
   - At most 3.5 cm / 1.2°; set `cabinHeadMotion = 0` to disable.
6. **New `Tools/Tests/CoachPhysicsTests.cs`** covering the 17 brief items, plus the route autopilot over the full route.
