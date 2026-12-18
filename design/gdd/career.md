# Career and Progression (P4-01)

Status: **APPROVED 2026-12-16** by the user. Decisions taken with the user on 2026-12-16:
levels unlock **shift variants of the real route**, level 5 in **about 12 good trips**, bad driving costs
**score and reputation only** (no level loss). Every number below is a tuning knob (APPROXIMATION), to be
checked in playtests.

## 1. Overview

The career turns single drives into a driver's working life with HRTC-style ordinary services on the real
ISBT Dharamshala ↔ Kangra road. Each completed trip gets a **trip score (0–100)** from how comfortably, safely
and lawfully it was driven and how well the stops were served. The score pays **XP**, a **completion bonus**
(on top of the fares and tips already earned) and moves **reputation**. XP raises the driver through
five levels, and each level opens **shifts**: the same real road in new conditions (reverse direction, rain,
night, mist, peak-hour crowds). More routes join the career when P5-05 adds validated ones; no road or stop is
invented to fill the career.

## 2. Player Fantasy

"I am a hill-route bus driver earning my seniority." The player should feel trusted with harder shifts because
they drove well, not because they repeated the same trip. A good driver is smooth (passengers stay comfortable),
safe (no collisions), lawful (within speed limits) and dependable (serves every stop).

## 3. Detailed Rules

### 3.1 Modes
- **Career:** choose an unlocked shift, drive it from start to the destination stand. Progress is saved.
- **Free drive:** everything is open from the start (all conditions, both directions). No XP, no reputation;
  fares, tips and existing crash fines still apply. Career locks never apply to free drive.

### 3.2 Trip
- A trip starts when the shift is loaded and ends when the bus enters the destination `RouteArrival` zone.
- Quitting or restarting before arrival ends the trip with **no XP, no bonus, no reputation change**; money already
  earned or fined during the trip stays (as today).
- Time paused does not count.

### 3.3 Levels and unlocks

| Level | Title | XP needed (total) | Unlocks |
|---|---|---|---|
| 1 | New driver | 0 | Dharamshala → Kangra, day, clear; Dharamshala → Fatehpur and Dharamshala → Gharoh (P5-05, `design/gdd/routes.md`) |
| 2 | Local route | 150 | Kangra → Dharamshala (reverse direction, same road); Rain; Fatehpur → Dharamshala and Gharoh → Dharamshala (P5-05) |
| 3 | Experienced | 400 | Evening and night shifts |
| 4 | Professional | 750 | Mist (valley fog); Peak-hour crowds |
| 5 | Expert | 1150 | Combined conditions (night + rain or mist); Expert badge |

Unlocks are permanent. Levels never go down. XP above 1150 keeps counting (for the record) but there is no level 6.

### 3.4 Reputation
- 0–100, starts at 50. Shown on the career screen as a bar with a word (Poor / Fair / Good / Respected / Trusted).
- Effect: scales how many passengers wait at stops (×0.8 at 0, ×1.0 at 50, ×1.2 at 100), so a trusted driver
  carries more people and earns more fares. It never blocks a shift.

### 3.5 Penalties
- Bad driving lowers the trip score, and therefore XP, bonus and reputation.
- The existing collision fines and breakdown repair in `GameManager.ReportCrash` stay as they are (they predate
  the career; not changed by this design). No new fines.
- No penalty can remove a level or an unlock.

### 3.6 Achievements (offline, local only)
First trip · Five-star trip · Clean trip (0 collisions) · Every stop served · Comfort ≥ 90 average ·
Night trip · Rain trip · Mist trip · 100 km driven · Reach level 5. Shown on the career screen; no online service.

## 4. Formulas

**Trip score** `S` (0–100, rounded):

```
S = 0.35·C + 0.30·F + 0.25·V + 0.10·L
C  comfort    = PassengerManager.TripComfortAvg (0–100); 100 if no passenger travelled
F  safety     = max(0, 100 − 25·collisions)          collisions = ReportCrash events that were not on cooldown
V  service    = 100 · StopsServed / StopsTotal        (RouteArrival); 100 if StopsTotal = 0
L  lawfulness = max(0, 100 − 2·tOver)                 tOver = seconds above (speed limit + 10 km/h)
```

**Stars:** S ≥ 90 → 5, ≥ 75 → 4, ≥ 60 → 3, ≥ 40 → 2, else 1.

**XP** for a completed trip:

```
XP = max(25, round(S × M))
M  = product of condition multipliers, capped at 1.6
     reverse direction 1.0 · rain 1.2 · night 1.2 · mist 1.3 · peak-hour crowds 1.1 · day clear 1.0
```

Pacing check: a good day trip (S ≈ 85, M = 1.0) gives 85 XP; with the conditions unlocked on the way the
average M is about 1.15, about 98 XP per trip, so level 5 (1150 XP) takes **about 12 good trips** (≈ 7 h at
30–40 min per trip). A poor trip (S = 40) still gives 40–48 XP: no dead ends.

**Completion bonus** (₹, paid on arrival, on top of fares and tips):

```
bonus = round(5 × S × P / 5) × 5      P = pay rate by level: 1.0, 1.1, 1.2, 1.35, 1.5
```

e.g. S = 85 at level 1 → ₹425; at level 5 → ₹640.

**Route length factor** (P5-05, `design/gdd/routes.md` §4): XP and bonus are multiplied by
`lengthFactor = clamp(L / 18.2 km, 0.4, 1.0)` (L = loaded route length) before rounding, and the 25 XP minimum still
applies. Dharamshala → Kangra (18.2 km) is unchanged; a 6 km route earns about 0.4× of the XP and bonus.

**Reputation:**

```
rep ← clamp(rep + 0.25 × (S − 60), 0, 100)
```

A trip above 60 raises it, below 60 lowers it (S = 100 → +10, S = 20 → −10).

**Waiting-crowd scale** = 0.8 + 0.4 × rep / 100.

## 5. Edge Cases

| Case | Handling |
|---|---|
| No passengers carried the whole trip | C = 100 (nobody was uncomfortable); V still counts stops served |
| Route has no stops | V = 100 |
| Quit, crash-reset or app killed mid-trip | No XP / bonus / reputation; trip not recorded |
| Bus repositioned (reset to road) during a trip | Counts as one collision for F (prevents skipping sections) |
| Money negative after fines | Allowed (as today); bonus is added normally |
| Imported mod vehicle (B5) | Career allowed; same scoring |
| Traffic density Off (settings) | Allowed; no change to XP (it is a performance setting, not a difficulty) |
| Speed limit unknown on a segment | No lawfulness time counted there |
| Save from before the career (no career fields) | Starts at level 1, 0 XP, reputation 50; nothing else changes |
| Corrupt save | Existing fallback (new SaveData); see P4-03 for a backup copy |

## 6. Dependencies

- **Exists:** `PassengerManager` (comfort, trip counters), `RouteArrival` (arrival, stops served, elapsed time),
  `GameManager` (money, `ReportCrash`), `RoutePath.SpeedLimitAt`, `DayNightWeather` (time of day, Rain, Mist),
  `SaveData` (JSON in PlayerPrefs), `PassengerPanel` trip summary (P3-03).
- **To build:** P4-02 shift selection and the reverse-direction trip (start/arrival zones and stop order reversed on
  the same `RoutePath`; needs a feasibility check), peak-hour crowd setting; P4-03 XP/level/reputation/achievement
  storage (**SaveData schema change, will be asked before implementing**); P4-04 score and stars on the trip
  summary; P6-01 career screen in the menu.

## 7. Tuning Knobs

All in one `CareerConfig` (serialized, data-driven).

| Knob | Default | Safe range | Affects |
|---|---|---|---|
| Score weights C/F/V/L | 0.35/0.30/0.25/0.10 | each 0.05–0.5, sum 1 | what "good driving" means |
| Collision penalty | 25 | 10–50 | how harshly one crash hurts the score |
| Speeding tolerance / rate | +10 km/h, 2 per s | 0–20 km/h, 0.5–5 | strictness on speed limits |
| Star thresholds | 90/75/60/40 | ±10 each, ascending | how rare five stars are |
| XP minimum | 25 | 0–50 | floor for poor trips (no dead ends) |
| Condition multipliers, cap | 1.0–1.3, cap 1.6 | 1.0–1.5, cap 1.3–2.0 | reward for harder shifts |
| Level thresholds | 150/400/750/1150 | ×0.5–×2 | career length (default ≈ 12 good trips) |
| Pay rates | 1.0–1.5 | 1.0–2.0, ascending | money growth with seniority |
| Bonus factor | 5 ₹ per point | 2–10 | completion bonus vs fares |
| Reputation rate / pivot | 0.25 / 60 | 0.1–0.5 / 50–70 | how fast reputation moves |
| Crowd scale | 0.8–1.2 | 0.6–1.4 | passenger numbers vs reputation |

## 8. Acceptance Criteria

1. Given fixed trip inputs, the score, stars, XP, bonus and reputation match the formulas above (unit tests).
2. A new save starts at level 1, 0 XP, reputation 50, with only the level-1 shift unlocked.
3. Reaching each XP threshold unlocks exactly the shifts in table 3.3, and the unlock survives save and reload.
4. Simulated pacing: 12 trips at S = 85 with the average unlocked multipliers reach level 5; no trip gives < 25 XP.
5. Quitting mid-trip changes no career value.
6. A save written before the career loads without error and keeps its money, settings and vehicle.
7. Free drive offers all conditions at level 1 and never changes XP or reputation.
8. Works fully offline; no new permissions (APK checked with `aapt dump permissions`).
