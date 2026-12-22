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
| Lights and wipers | `Tools/Tests/LightsWipersTests.cs` | 7 | switch cycles Off → Parking → Low with real Lights and tail glow; high beam refused without headlights, range ×1.7 and aim up, HIGH lamp; beams reach the road; fog: shorter/wider beams, brighter rear, FOG lamp, cleared with the lights; K/U input and HIGH/FOG/WIPER touch buttons light; wiper stalk order, High faster than Low, Intermittent pauses, Off parks; Auto only in rain |
| Horns | `Tools/Tests/HornTests.cs` | 9 | three distinct sounds; wheel horn held/released; one instance however often pressed; Electric/Dual-tone setting; separate air horn and source; 3D, air horn carries further; animals hear each with its own reach; air horn needs ≥ 2.5 bar; touch AIR holds it |
| Mirrors | `Tools/Tests/MirrorTests.cs` | 4 | screens on the glass facing the driver, interior skipped; renders only in the cabin view, alternating; setting turns them off; cost in the cabin view within the change budget (Low and High) |
| Dash map | `Tools/Tests/DashMapTests.cs` | 4 | on the dash facing the driver; one map at a time; bus marker where the map draws the bus; Show minimap setting still works |
| HUD (clean view) | `Tools/Tests/HudTests.cs` check 09 | 1 | the HUD button hides the information panels and restores them |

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

## Measurements (steps 4-7)

Mirrors, cabin view at the bus stand, Editor (`MirrorTests` 04): Low +1.7 % batches, +3.9 % triangles, −0.02 ms main thread; High +2.2 %, +2.3 %, +0.13 ms. A first version with a 75 m view and the cab interior drawn measured +5.3 % triangles on Low (over budget) and was changed before commit. Both mirrors every frame (prototype): +27 % batches, +2 ms.

High beam: range 85 → 145 m. Wipers in 5 s: Low 4 wipes, High 6; Intermittent ~1 per 5.25 s.

Horn tones (spectrum peaks): dual tone 328 + 416 Hz; electric 420 Hz with odd harmonics; air 220 Hz with a full harmonic series. All three are GENERATED PLACEHOLDERS.

## Known issues and watch items

- One earlier powertrain run measured the HRTC full-pedal stop at 5.95 m/s² (limit 6.0) and 0–40 km/h in 10.1 s; reruns gave 6.44 / 6.39 m/s² and 7.8–7.9 s. Not reproduced; watched in later gates.
- The 3D console D/N/R buttons do not light: they are part of the baked cockpit mesh.
- OIL and BATT lamps are derived from the engine state (no oil or electrical model).

## Evidence

`production/qa/evidence/cockpit-cluster_2026-12-21/` (before/after captures, cabin view), `cockpit-airbrakes_2026-12-21/`, `cockpit-gears_2026-12-21/` (test logs, full gate).

## Full gate

`run_all.sh --graphics`, Editor only, 2026-12-21: **36 suites run, 0 failing, console errors 0**, Editor save restored. Includes the new cockpit (10), air brake (7) and gear (8) suites, the systems suite with the cluster-display checks, and the loading-screen reload with the no-errors check. Powertrain 9/9 (the HRTC stop measured in range).

### Full gate for steps 4-7 (2026-12-22)

`run_all.sh --graphics`, Editor only: **40 suites, 38 PASS, 2 FAIL, console errors 0** (`cockpit-dashmap_2026-12-22/tests_graphics.txt`).
- Gears 08 failed: the test allowed 0.6 s for gear assist to return R → D; in R the bus had begun rolling back (the brake pedal is the reverse throttle in assist), and in the slower gate run the accelerator (brake in R) had not stopped it yet. Behaviour unchanged; the test now waits up to 4 s for D.
- Mirrors 04 failed on Low main thread +0.43 ms (limit 0.3) while its mirrors-off baseline read 5.48 ms against 4.27 ms in a quiet run. The test now takes the median of three alternating off/on pairs; the limit is unchanged.
- Reruns: Gears 8/8; Mirrors 4/4 (Low pairs +0.07 / −0.03 / +0.01 ms, median +0.01; batches +2.5 %, triangles +4.0 %).
