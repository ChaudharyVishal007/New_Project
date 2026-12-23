# Powertrain Variants and Brake Tuning (P5-04)

Status: **APPROVED in scope 2026-12-17** by the user: **per-bus data** (no manual gearbox) and **brakes retuned to
about 6.5 m/s²** for every bus, the HRTC bus included. All numbers are APPROXIMATION of each bus class (no
manufacturer data is copied); they are tuning knobs checked by the tests below and in playtests.
**Changed 2026-12-23** (real vehicle directive, 2026-12-22): the built-in Volvo 9600 now has its real drivetrain, a 6-speed
manual with a clutch worked by the driving aid; figures and sources are in `Docs/VEHICLE_PHYSICS_CALIBRATION.md`.

## 1. Overview

Each vehicle can carry its own engine (torque curve, idle and governed speed, exhaust brake), automatic gearbox
(gear ratios, reverse, final drive, shift time), driveline retarder, service-brake torque and speed governor. The
values come from an optional `powertrain` block in `vehicle.json`; without it a vehicle drives with the
format's fixed standard powertrain (the HRTC bus's values before 2026-12-23). The built-in Hill Midi and Hill Ordinary get smaller engines and five-speed gearboxes. The
service brakes of every bus are retuned so a full-pedal stop is about 6.5 m/s² instead of about 11 m/s².

## 2. Player Fantasy

"Each bus feels different": the midi is nimble but runs out of breath on the climbs, the ordinary bus is heavy and
slow uphill and has no retarder, so the driver must use the exhaust brake and the pedal on the descents. Braking
feels like a loaded bus: firm, never an instant stop.

## 3. Detailed Rules

1. `powertrain` is optional. Any field left out takes the format's standard value (`PowertrainConfig.FormatDefaults`).
2. Selecting a vehicle applies its powertrain to `BusController`; going back to the HRTC bus restores the HRTC values.
3. Vehicle packages have an automatic gearbox only (the built-in Volvo has a manual, `ManualDriveline`) (torque converter, lock-up from 2nd, kick-down): only its data changes. 4 to 8 forward ratios.
4. Brake wear (P5-03) scales the new brake torque the same way (`brakeFactor`).
5. The garage details show the engine and gearbox of each vehicle (peak torque, gears, retarder yes/no).
6. Invalid values refuse the package with a message, like every other `vehicle.json` field (mods are untrusted).

## 4. Formulas

Service-brake torque for a target full-pedal deceleration `a` (m/s²), mass `m` (kg), wheel radius `r` (m), two
axles with the 55 / 45 split per wheel (`b_axle = brakeTorque × share` per wheel):

`brakeTorque ≈ m × a × r / 2`   (sum over four wheels = 2 × brakeTorque)

The retarder and exhaust brake add to it above 8 km/h, so the torque is set from a measurement: full pedal from
40 km/h on the flat after a powered run-up (wheels turning), mean deceleration over the stop. Target 6.0–7.0 m/s².

Top speed check: `v = maxRpm × 2π / 60 × r / (topRatio × finalDrive)` ≥ the 80 km/h governor (AIS-018).

| Bus | Mass | Engine (peak) | Gears | Final drive | Retarder | Power/mass |
|-----|------|---------------|-------|-------------|----------|-----------|
| Volvo 9600 (HRTC Himsuta) | 13.5 t | 1,200 Nm 1,200–1,600 rpm, 221 kW at 2,200 rpm | 6, manual | 3.70 | 3,430 Nm | ≈ 16 kW/t |
| Hill Midi | 8.6 t | 640 Nm 1,200–1,800 rpm, 2,600 rpm max | 5 | 6.2 | none | ≈ 14 kW/t |
| Hill Ordinary | 11.8 t | 820 Nm 1,200–1,600 rpm, 2,500 rpm max | 5 | 6.2 | none | ≈ 12 kW/t |

## 5. Edge Cases

- A mod without `powertrain` drives as before: the old HRTC values are now the format's standard values.
- Manual gearbox: a sudden stop opens the clutch, so the engine does not stall while the clutch aid is on.
- Fewer than 4 or more than 8 gears, non-decreasing ratios, a torque curve with fewer than 3 points, rpm values not
  increasing, or values outside their range: the package is refused.
- A gear change in progress when the vehicle is switched: the gearbox resets to 1st.
- A powertrain that cannot reach 60 km/h on the flat is accepted with a warning (slow vehicles are allowed).

## 6. Dependencies

`BusController` (drivetrain and brake fields), `VehicleModFormat` (`powertrain` parsing and validation),
`VehicleHost` (apply and restore), `GarageMenu` (details), `BusCondition` (brake and engine factors on top).

## 7. Tuning Knobs

| Knob | Value | Safe range | Affects |
|------|-------|------------|---------|
| Target full-pedal deceleration | 6.5 m/s² | 5.5 – 7.5 | stopping distance; below 5.5 the descents need too much retarder |
| Torque curves | §4 | ± 20 % | acceleration and hill speed |
| Final drive | §4 | top speed ≥ 80 km/h | acceleration vs top speed |
| Exhaust brake (built-ins) | 300 / 380 Nm | 0 – 600 | descent control without retarder |

## 8. Acceptance Criteria

1. `powertrain` parses and validates (good values accepted, each bad value refused with a message).
2. Selecting each built-in bus sets its powertrain; the HRTC bus gets its own values back.
3. A mod without `powertrain` keeps the HRTC values.
4. Full-pedal stop from 40 km/h on the flat (powered run-up) for every bus: 6.0–7.0 m/s².
5. Each bus reaches 60 km/h on the flat and climbs the steepest stretch of the Kangra route test section.
6. The midi accelerates 0–40 km/h faster than the ordinary bus (power/mass), measured.
7. Existing B3 coach physics, route and condition tests still pass.
