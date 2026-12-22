# Automotive production studio

Set up 2026-12-22 for the brief "Build a multi-agent automotive 3D production studio". Goal: realistic Indian vehicles,
made, inspected, refined and integrated by a team of Claude Code agents on this Mac, with no paid services.
Tool selection: `Docs/AUTOMOTIVE_TOOLING_RESEARCH.md`. Production pipeline (scripts, specs, budgets):
`Docs/VEHICLE_PIPELINE.md`.

## Agents (`.claude/agents/auto-*.md`)

| # | Agent | Owns | Main output |
|---|---|---|---|
| 1 | `auto-production-director` | `production/vehicles/<id>.md` | stage assignments, gate decisions, approvals |
| 2 | `auto-research-specialist` | `Docs/VEHICLE_REFERENCE_RESEARCH.md`, `Reference/<Vehicle>/` | exact generation, dimensions with sources, licensed references |
| 3 | `auto-geometry-reconstruction` | `Reference/<Vehicle>/*_points_m.json`, the spec's curves | measured profile, plan, sections, feature positions |
| 4 | `auto-blender-artist` | `Tools/Blender/vehicle_*.py`, `build_vehicle.py`, `Tools/Vehicles/specs/`, `Tools/Vehicles/blend/` | master model, game LODs, FBX |
| 5 | `auto-material-specialist` | `Tools/Blender/vehicle_render.py` materials, traffic material code | paint, glass, chrome, rubber, interior materials |
| 6 | `auto-visual-qa` (independent, read-only) | `Reference/<Vehicle>/qa/` | PASS / REJECT with measured corrections |
| 7 | `auto-rigging-specialist` | wheel, steering and lamp rules | functional wheels, steering, lamps |
| 8 | `auto-audio-specialist` | `Docs/AUDIO_LICENSE_REGISTER.md`, `Tools/Audio/` | CC0 class sounds |
| 9 | `auto-mobile-technical-artist` | LOD budgets, LOD ranges | Android-fit LODs and materials |
| 10 | `auto-unity-integrator` | `LivingTrafficPrefabBuilder`, `SetLivingTraffic` | prefabs, spawn mix, in-game captures |
| 11 | `auto-qa-performance` | `Tools/Tests/` vehicle suites, `production/qa/evidence/` | test results, Editor performance, APK size and permissions |

The director spawns each agent as a subagent with a precise brief. The Visual QA agent always runs as a separate
subagent that did not build the model, and it has no edit tools.

## Workflow and gates

```
G1 research ──► G2 dimensions ──► G3 reference alignment ──► G4 geometry (spec) ──► build (master + LODs)
   ──► clay + wire renders ──► G5 VISUAL QA (shape) ──┐
        ▲                                             │ REJECT: corrections to the blender artist / geometry
        └─────────────────────────────────────────────┘
   ──► materials + interior ──► final renders (day, night, interior) ──► G6 VISUAL QA (look) ──► (REJECT loops back)
   ──► G7 rigging check ──► G8 LODs and budgets ──► USER APPROVAL (benchmark vehicles)
   ──► G9 Unity integration ──► G10 traffic + audio ──► G11 regression suites ──► G12 Editor profiling ──► merge
```

| Gate | Pass condition | Evidence |
|---|---|---|
| G1 research | exact generation and years; references for front, rear, both sides, three-quarters, interior | `Reference/<Vehicle>/REFERENCES.md` |
| G2 dimensions | L, W, H, wheelbase, tracks, GC, tyre size: each with a source and status | research doc §5 row |
| G3 alignment | perspective fit with residuals; two views agree on shared heights | `*_points_m.json`, method note |
| G4 geometry | spec builds; `CHECK lamps: ok`; LOD budgets | build log |
| G5 / G6 visual QA | independent agent's PASS, after looking at every view against the photos | `Reference/<Vehicle>/qa/report_vN.md` |
| G7 rigging | wheels, steering, lamp slots and halves | `VehiclePipelineTests` |
| G8 LODs | budgets in the spec; silhouette kept at LOD1 and LOD2 | renders of each LOD |
| User approval | benchmark vehicles shown to the user before the fleet is scaled | message with renders |
| G9-G12 | prefab, spawn, suites green, Editor performance inside `GRAPHICS_PERFORMANCE_BUDGETS.md` | `production/qa/evidence/<vehicle>/` |

A failed gate returns the vehicle to the responsible agent with the QA corrections; the loop repeats until PASS or a
genuine limitation is recorded in the vehicle record. Builds are headless and write to their own output folders, so
parallel agents never share a Blender session or file.

## Vehicle record template (`production/vehicles/<id>.md`)

```
# <id>: <target vehicle, generation, years>
Status: <stage> | Branch: <branch> | Owner now: <agent>
## Gates
| Gate | State | Evidence | Date |
## Open corrections (from visual QA)
1. ...
## Limitations (design rights, unknown dimensions, method limits)
```

## Order

1. Benchmark: entry hatchback, Alto 2010-2013 class (`hatch_small_a`). Nothing else is scaled before the user approves it.
2. Then the benchmark list: Scorpio Classic, Gypsy, Fortuner, a sedan (Verna or Dzire), Volvo 9600, Scania Metrolink,
   BharatBenz intercity bus, BharatBenz heavy truck, Activa. Then the fleet in the user's list, Himachal-common first.

## Rules

Licences, offline operation, measured claims and file ownership: the "Studio rules" block in every `auto-*` agent.
