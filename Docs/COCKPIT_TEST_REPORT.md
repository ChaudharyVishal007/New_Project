# Cockpit test report (brief 4)

All results are from the Unity Editor (6000.0.85f2, macOS). **No phone results yet**: no Android device has been connected (see `Docs/UI_UX_AUDIT.md`, stage 9). A control counts as working only when a test shows the simulation value changing, not because something animates.

## Suites

| Suite | File | Checks | Covers |
|---|---|---|---|
| Cockpit | `Tools/Tests/CockpitTests.cs` | 10 | centre display position and facing; air/fuel/coolant bars follow `VehicleSystemsModel`; LOW AIR, LOW FUEL, TEMP, STOP lamps from fixed model states; P lamp follows the parking brake; tachometer needle matches RPM; OIL/CHARGE with the engine off; start-up lamp check and needle sweep; old text line gone; dials backlit by day |
| Air brakes | `Tools/Tests/AirBrakeTests.cs` | 7 | both circuits fill; one circuit leaking costs only its axle; spring brakes partly at 3.5 bar, fully at 2.2; latched after a stop until 5.0 bar; no pull-away at 2 bar; normal pull-away; front circuit empty: weaker but working brakes (flat-route stop) |
| Gears | `Tools/Tests/GearTests.cs` | 8 | assist: N with engine off, D once running; manual: D refused with engine off, N revs without moving, D forward, R refused while moving, R backward at a standstill, N cuts drive at speed; F/B keys step R←N→D; touch D button selects and lights; cluster shows N; assist keeps hold-brake-for-reverse |
| Systems | `Tools/Tests/SystemsTests.cs` | 10 | model behaviour (P3-04); checks 07 and 09 now read the cluster display |
| Loading screen | `Tools/Tests/LoadingScreenTests.cs` | 4 | check 04 (new): a real scene reload logs no errors (regression for cluster quads that carried MeshColliders) |
| Regression | Powertrain 9, Coach physics 29, HUD 8, Accessibility 9, Settings 17 | | driving feel and UI unchanged with full air and gear assist on |

## Measurements

Full-pedal stop 40 → 5 km/h on a flat stretch of the route (s ≈ 16,850 m), HRTC bus, Editor:

| Case | Deceleration |
|---|---|
| Both axles, air system off | 6.48, 6.45, 6.43 m/s² |
| Both axles, air system on | 6.37, 6.45 m/s² (brake factors stayed 1.0) |
| Rear axle only | 3.60 m/s² |
| Front axle only | 4.14 m/s² |

Gears (manual mode): full throttle in N → 2,200 rpm, 0.0 km/h; D → 22.7 km/h in 3 s; R → −15.0 km/h; N at 22.7 km/h with the pedal held → 20.9 km/h after 1.5 s.

Air: compressor at idle refills from 3.0 to the 5.0 bar spring-brake reset in about 42 s (model, APPROXIMATION).

## Results by run

| Date | Branch | Result |
|---|---|---|
| 2026-12-21 | `cockpit-cluster` | Cockpit 10/10 |
| 2026-12-21 | `cockpit-airbrakes` | Air brakes 7/7 (after check 07 was moved to the flat route: its first version drove off the bus stand unsteered and measured a collision), Systems 10/10, Cockpit 10/10, Coach physics 29/29, Powertrain 9/9 |
| 2026-12-21 | `cockpit-gears` | Gears 8/8, HUD 8/8, Cockpit 10/10, Settings 17/17, Powertrain 9/9, Coach physics 29/29, Accessibility 9/9, Loading screen 4/4 |
| 2026-12-21 | `cockpit-gears` full gate | 36 suites, 36 PASS, console errors 0 (`tests_graphics.txt`) |

## Known issues and watch items

- One earlier powertrain run measured the HRTC full-pedal stop at 5.95 m/s² (limit 6.0) and 0–40 km/h in 10.1 s; reruns gave 6.44 / 6.39 m/s² and 7.8–7.9 s. Not reproduced; watched in later gates.
- The 3D console D/N/R buttons do not light: they are part of the baked cockpit mesh.
- OIL and BATT lamps are derived from the engine state (no oil or electrical model).

## Evidence

`production/qa/evidence/cockpit-cluster_2026-12-21/` (before/after captures, cabin view), `cockpit-airbrakes_2026-12-21/`, `cockpit-gears_2026-12-21/` (test logs, full gate).

## Full gate

`run_all.sh --graphics`, Editor only, 2026-12-21: **36 suites run, 0 failing, console errors 0**, Editor save restored. Includes the new cockpit (10), air brake (7) and gear (8) suites, the systems suite with the cluster-display checks, and the loading-screen reload with the no-errors check. Powertrain 9/9 (the HRTC stop measured in range).
