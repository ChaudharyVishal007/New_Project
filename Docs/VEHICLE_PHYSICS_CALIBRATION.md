# Vehicle physics calibration

## Volvo 9600 12.2 m (applied and driven in the Editor 2026-12-23; not on a phone)

Published values and sources are in `Docs/VEHICLE_MODEL_ACCURACY_REPORT.md`. DERIVED = calculated from published values.
ESTIMATED = no source found; must stay labelled as an estimate.

| Item | Before | Now in the game | Basis |
|---|---|---|---|
| Wheelbase | 6.0 m | 6.2 m | published |
| Track front / rear | 2.2 / 2.2 m | 2.054 / 1.837 m | published for the 9400 B8R 12 m |
| Engine torque | 1400 Nm at 1200-1600 rpm | 1200 Nm at 1200-1600 rpm | published |
| Engine power | about 230 kW at 2200 rpm (from the curve) | 221 kW at 2200 rpm (959 Nm) | published |
| Gearbox | 6-speed automatic with torque converter | 6-speed manual with clutch; automatic clutch and shifting as a driving aid | published type |
| 1st gear overall ratio | 17.8 (plus converter) | 22.0 | DERIVED: 14.5 degree gradeability at 18 t, 1200 Nm, 0.522 m tyre, 0.90 efficiency (assumed), 0.008 rolling resistance |
| Top gear overall ratio | 3.28 | 3.44 | ESTIMATED: 80 km/h at 1400 rpm |
| Gears 1-6 overall | 17.8 / 10.1 / 7.5 / 5.3 / 4.0 / 3.3 | 22.0 / 12.6 / 7.9 / 5.5 / 4.2 / 3.4 | ESTIMATED spacing: steps 1.75, 1.60, 1.42, 1.32, 1.22 |
| Mean steering lock | 40 degrees | 41.0 degrees (inner 45.4, outer 37.2) | DERIVED: 10.25 m turning radius, taken at the outer front wheel |
| Centre of mass along the bus | z -0.50 m | z -0.51 m | DERIVED: 6,500 / 11,500 kg axle loads |
| Maximum mass | 13,500 kg fixed | still 13,500 kg fixed; 18,000 kg limit with running mass by passengers NOT done | limit published; kerb mass not found |
| Suspension, anti-roll, damping | B3 values | keep, then check with the new axle positions | ESTIMATED |

Power-limited steady speed at 221 kW (calculated, not driven):

| Gradient | 13.5 t | 18 t |
|---|---|---|
| 4 % | 87 km/h (governed to 80) | 73 km/h |
| 6 % | 70 km/h | 56 km/h |
| 8 % | 57 km/h | 45 km/h |
| 10 % | 48 km/h | 37 km/h |

### Driven in the Editor (2026-12-23, `Tools/Tests/VolvoDriveTests.cs`, 13.5 t, undamaged)

| Check | Measured | Expected |
|---|---|---|
| Top speed, flat | 122.8 km/h, 6th, 2183 rpm | about 125 (ESTIMATED) |
| 6 % climb, steady | 66 km/h, 4th | 69 |
| 10 % climb, steady | 44 km/h, 3rd | 47 |
| 0-60 km/h | 16.5 s | no published figure |
| 12 % hill start | no roll-back, 20 km/h after 6 s | holds |
| Coasting in neutral near 60 km/h | 0.143 m/s2 | 0.142 (air + rolling) |
| Turning radius, outer front wheel | 10.58 m | 10.25 published |

Hidden drag removed: the Rigidbody had `linearDamping` 0.02 on top of the modelled air and rolling resistance, about 8,400 N at 112 km/h at 13.5 t.
It is 0 now, for every bus, so all buses also roll further off the accelerator.

### Manual gearbox and clutch (standalone test 2026-12-22; in the game 2026-12-23)

`Assets/BharatBus/Scripts/Bus/ManualDriveline.cs`, tested by `bash Tools/Drivetrain/run.sh` in a simple one-dimensional simulation (no tyre slip, no Unity): 18 of 18 checks pass.
Steady climbs with the automatic-shift aid: 13.5 t 6 % 68 km/h, 10 % 47 km/h; 18 t 6 % 55, 8 % 41, 10 % 34 km/h; no gear hunting.
18 t starts on 13.5 degrees; the published 14.5 degrees is the exact limit of the derived first gear, with nothing in hand.

**Faults found and fixed 2026-12-23 (Editor only).** The regression run failed the top-speed and climb checks:
- Driven wheels that stood still for one 20 ms step at speed put the box in 1st, where it stayed at about 8,400 rpm. The aid now returns to the gear for the road speed when the engine would pass 110 % of its limit.
- With the pedal down on a climb the box kept too high a gear until 1,000 rpm (6 % in 6th: 69 to 57 km/h in 15 s). It now changes down as soon as the gear cannot hold the climb and the next one down pulls harder.
- `Tools/Drivetrain/run.sh`: 33 checks pass. In the game: Volvo drive 9/9, mod driving 19/19 (twice), full Kangra route PASS.
- The mod coach's "brakes to a stop" failure was the test, not the coach: it held the foot brake for 0.5 s after stopping, and the gear assist selects reverse after 0.45 s. The test now holds the coach on the handbrake.

### Top speed (user decision 2026-12-22: real top speeds, no 80 km/h governor)

| Bus | Top speed | Basis |
|---|---|---|
| Volvo 9600 12.2 m | about 125 km/h | ESTIMATED from the derived gearing at 2200 rpm; no published figure for the 12.2 m (dealer listings give 80, the legal limiter, for the 13.5 and 15 m) |
| Tata LPO 1613 | 94 km/h | dealer listing for the 1613/58 (motorfloor.com); applies to the short bus only as an assumption |

## Tyre side grip, all buses (2026-12-23)

- Fault: side grip was 1.8 front / 2.2 rear. At full steering lock every bus tipped over in the Editor: Hill Midi, Tata and Leyland at
  50 km/h (Tata and Leyland were merged like that the same day), the HRTC bus at 70 km/h after its track was corrected for the 9600.
- Now 0.65 front / 0.75 rear (ESTIMATED, heavy tyre on dry road), peak at a smaller slip so the response to small steering is unchanged.
  The front slides first, so the bus runs wide.
- `Tools/Tests/RolloverTests.cs`: 0/4 before, 4/4 after, at 30, 50 and 70 km/h. The run before accelerated to speed; the run after sets the
  speed directly to save time. Editor only.

## Steering lock and brake air, found on the full route (2026-12-23)

- The full route run stopped at 6.55 km, a right hairpin of about 9 m radius with the parapet 4.3 m from the road centre. Three causes:
  1. **Steering lock:** the game reduced the lock from walking pace on (37 degrees at 7 km/h). Now the full lock is available up to 15 km/h, as on a
     real bus, and falls to 9 degrees at 70 km/h (driving aid). HRTC bus: 41 degrees mean, 45.4 inner / 37.2 outer, DERIVED from the published 10.25 m radius.
     All buses: wheel angles from their own wheelbase and front track (Ackermann) instead of fixed factors.
  2. **Brake air:** a pedal stab of one frame used the air of a full application. Chambers now fill in 0.4 s (APPROXIMATION); ten stabs cost 0.2 bar, not 3.5.
  3. **The test driver** stabbed the brake every frame, which locked the spring brakes, and turned in too late. It now brakes with one graduated press and
     looks 12 m ahead with the outline of the bus. Pass criteria unchanged.
- Not the cause: tyre grip (old and new grip both stuck), the wall (smooth and continuous there) or the length of the 9600 (+0.1 m).
- Calculation from the real road and wall positions: a 12.2 m bus passes in one go with 41 degrees, and not with 35 to 38 degrees along the lines tried.
