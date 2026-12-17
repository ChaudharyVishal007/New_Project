# Maintenance, Wear and Damage (P5-03)

Status: **APPROVED in scope 2026-12-17** by the user: body damage plus wear on **brakes, tyres and engine**,
saved **per bus**, worn parts drive worse, a **SERVICE** section in the garage costs money; wear and damage
affect **repair costs only** (trip score and reputation unchanged). Every number below is a tuning knob
(APPROXIMATION), to be checked in playtests.

## 1. Overview

Every bus the player drives (the HRTC bus, the built-in Hill Midi and Hill Ordinary, imported mods) keeps a
condition record: brakes, tyres and engine from 100 % (new) down to 0 %, body damage from 0 to 100, and an
odometer. Distance wears all three parts; hard braking, hard cornering and over-revving wear them faster. Worn
brakes stop longer, worn tyres grip less, a worn engine pulls less. Crashes add body damage, as before. In the
garage the player sees each part's condition and pays to repair one part or to service the whole bus.

## 2. Player Fantasy

"This is my bus and I look after it." Gentle driving visibly saves money; the bus feels tired before a service
and fresh after it. No sudden failures: the player is warned well before a part becomes dangerous.

## 3. Detailed Rules

1. Condition is kept per vehicle id; a bus never driven is new (100 / 100 / 100, damage 0).
2. Wear accrues only while the bus moves (the distance driven each physics step), for the bus being driven.
3. Body damage comes from crashes (`GameManager.ReportCrash`, unchanged: impact speed × 1.6). At 100 the
   existing breakdown applies (mechanic repair fee, damage set to 25).
4. Warnings: a message when brakes, tyres or engine first fall below 30 % ("service soon") and 15 % ("worn out").
5. Repairs happen in the garage only, with the bus stopped; each part is restored to 100 % (body to 0). The cost
   is paid even when money goes negative (the same rule as fines).
6. Wear and damage do not change the trip score, XP or reputation.

## 4. Formulas

Distance `ds` (m) per physics step; `b` = brake input 0–1; `a_lat` = lateral acceleration (m/s²);
`r` = engine speed share (0 at idle, 1 at the governed maximum); `dt` = step time (s). Conditions in %.

| Part | Wear per step |
|------|---------------|
| Brakes | `ds × (0.00002 + 0.003 × b²)` |
| Tyres  | `ds × (0.00015 + 0.0008 × max(0, a_lat − 2))` |
| Engine | `ds × 0.0001 + dt × (r > 0.92 ? 0.01 : 0)` |

Typical 18 km trip with ordinary braking and cornering: brakes ≈ 3–4 %, tyres ≈ 3 %, engine ≈ 2 % → a service
every 8–12 trips.

Effects (`c` = condition / 100):

| Effect | Formula | At 0 % |
|--------|---------|--------|
| Brake torque × | `0.55 + 0.45 c_brakes` | 55 % |
| Tyre grip (WheelCollider friction stiffness) × | `0.70 + 0.30 c_tyres` | 70 % |
| Engine torque × | `0.75 + 0.25 c_engine` | 75 % |
| Body damage (unchanged) | engine torque × `1 − damage / 220` | — |

Repair cost (₹) per % restored: brakes 30, tyres 45, engine 90; body 60 per damage point.
Full service of a bus at 50 / 50 / 50, damage 20: 1,500 + 2,250 + 4,500 + 1,200 = ₹ 9,450.

## 5. Edge Cases

- Switching vehicle saves the old bus's condition and loads the new one's (damage included).
- Removed mods keep no record use; a record for an unknown id is ignored (kept, harmless).
- Old saves without condition records load as new buses.
- Damaged or out-of-range values in the save are clamped (0–100).
- Paused game or stopped bus: no wear.
- Teleports (`ResetTo`) are not driving: a step longer than 5 m is ignored.

## 6. Dependencies

`BusController` (brake and engine factors), `WheelCollider` friction, `GameManager` (damage, money, messages),
`VehicleHost` (vehicle id, changes), `SaveData` (records), `GarageMenu` (SERVICE panel).

## 7. Tuning Knobs

All coefficients live in `ConditionModel` (one place):

| Knob | Value | Safe range | Affects |
|------|-------|------------|---------|
| Wear rates (base / extra) | see §4 | × 0.5 – × 3 | how many trips between services |
| Effect floors (brakes / tyres / engine) | 0.55 / 0.70 / 0.75 | 0.5 – 0.9 | how dangerous a neglected bus feels; below 0.5 braking is unsafe on the descents |
| Warning thresholds | 30 % / 15 % | 10 – 50 % | how early the player is told |
| Price per % (brakes / tyres / engine), per damage point | ₹ 30 / 45 / 90, ₹ 60 | × 0.5 – × 2 | money pressure against trip income (₹ 375–690 bonus per career trip) |

## 8. Acceptance Criteria

1. Formulas: fixed inputs give the values in §4 (unit checks).
2. Driving 1 km wears all three parts; standing still does not; a teleport does not.
3. Hard braking wears brakes faster than gentle braking over the same distance.
4. At 0 % brakes the wheel brake torque is 55 % of new; tyre stiffness 70 %; engine torque 75 %.
5. Condition is per bus and survives a save / load and a vehicle switch.
6. The garage shows each part with its cost; repairing a part restores it and charges exactly the cost.
7. Old saves load; out-of-range values are clamped.
8. Warnings fire once per threshold crossing.
