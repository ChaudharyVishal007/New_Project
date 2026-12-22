# hatch_small_a: entry hatchback, Maruti Suzuki Alto (2010-2013) class, benchmark vehicle
Status: G5 visual QA (shape), first independent review pending | Branch: vehicle-pipeline | Owner now: auto-visual-qa

## Gates
| Gate | State | Evidence | Date |
|---|---|---|---|
| G1 research | done: Alto 2010-2013 (LX/LXi, black bumpers); 12 CC photos of this generation (2 excluded: older European Suzuki body) | `Reference/Alto_2010_2013/REFERENCES.md` | 2026-12-22 |
| G2 dimensions | done: 3,495 x 1,475 x 1,460, wheelbase 2,360, GC 160, 145/80 R12 (secondary, 2 sources agree); track 1,295/1,290 from the 2010-14 K10 (APPROXIMATION). Earlier spec used the 2022 K10 by mistake: corrected | research doc section 5; spec `provenance` | 2026-12-22 |
| G3 alignment | done: perspective fit on wheel centres and ground contacts (side photo 05); length off 2.1 %, roof +6.3 % before correction to published values; rear photo 08 agrees on tail-lamp heights (0.68-1.01 m) | `Reference/Alto_2010_2013/side_points_m.json`, `side_measurement_grid.png` | 2026-12-22 |
| G4 geometry | done: builds, `CHECK lamps: ok`, LOD0 9,722 / LOD1 2,852 / LOD2 548 (budget 10k / 3k / 0.9k) | build log | 2026-12-22 |
| G5 visual QA (shape) | open: self-check showed sides fuller than the real car, front fender bulge; independent review not yet run | `Reference/Alto_2010_2013/compare_v2_measured_creased.png` | |
| G6 visual QA (look) | not started | | |
| G7-G12, user approval | not started | | |

## Open corrections
1. Sides fuller than the real car's flat panels (self-check, to be confirmed by the QA agent).
2. Front fender bulge.

## Limitations
- The real car's design belongs to its maker: the model follows its proportions and shapes with no logos, badges or names; it
  is not an official or licensed replica.
- Track width of this generation not found (K10 2010-14 value used).
- Engine audio waits for the user's listening check of the CC0 clips.
