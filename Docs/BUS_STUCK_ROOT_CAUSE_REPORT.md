# Why the bus got stuck at road edges, and the repair

Date: 2026-12-22. All results: Unity Editor on a Mac. Nothing here was measured on a phone.

## What was tested

The bus is driven off the road at 15 km/h with 1.0 m of overlap at 14 places on the ISBT Dharamshala to Kangra route
(`Tools/Tests/RoadEdgeDrive.cs`; `2485L` = 2,485 m along the route, left side), then steered back.
Data: `production/qa/evidence/road-edges_2026-12-22/`.

| Run | Back on the road | Stuck | Fell |
|---|---|---|---|
| Before (`drive_15kmh.csv`) | 5 | 7 | 2 |
| Verges sloped, walls still separate boxes | 12 | 2 (3465L, 7565L) | 0 |
| Verges sloped, continuous walls (`drive_15kmh_after.csv`) | 14 | 0 | 0 |

## Causes

1. **A hidden step at the edge.** The road mesh ended in a near-vertical skirt, so a wheel leaving the shoulder dropped and the chassis
   grounded (1455L, 2485L), or the bus rolled over (6445L, 7675R).
2. **Walls and barriers made of separate boxes.** On curves each joint left a small exposed end face. At 3465L and 7565L the contact log
   shows the front corner of the bus pressed against a face pointing straight back along the bus (normals z -0.97 and -1.00).

## Repair (`Assets/BharatBus/Editor/RoadEdgeRepair.cs`)

- **Verges:** within 20 m of the main route, the outer edge of the shoulder now slopes to the ground (4:1, else 3:1, else 2:1, at most 4.5 m).
  Genuine falls, and edges beside another road or a building, are left alone.
- **Walls and barriers:** collision only, the visible models are unchanged. 51,765 solid pieces kept, 13,619 gaps closed, 8,275 open ends flared
  away from the road; low-friction contact material.
- The terrain, road widths, bus dimensions and bus physics were not changed.
- `OSMImporter` now runs the repair at the end of an import. That path compiles but a full re-import has not been run.

## Limits

- 14 places at one speed is a sample, not proof for the whole route. Roads further than 20 m from the main route still have the old edge.
- Seen in the pictures and not caused by this repair: stray shapes floating in the sky near 1,455 m, and a trench between two roads there.
