# Project Stage Analysis

**Date**: 2026-12-14
**Stage**: Production
**Stage Confidence**: PASS — the configured stage (`project.yaml`: Production) and the observed stage agree:
74 C# source files under `Assets/` (≥ 10, the Production row) and 30+ working systems with Editor tests.
**Tier**: `workflow: standard` (rigor standard) — only GDDs for built systems and Foundation ADRs count as gaps.

## Completeness Overview

- **Design:** 0 framework GDDs (`design/gdd/`), 0 concept/systems index. Design intent exists in
  **non-framework format**: `README.md` (scope), `Docs/PHOTOREALISTIC_LIVING_WORLD_ROADMAP.md`, milestone docs
  B1–B5, M8 (`Docs/NAVIGATION.md`), `Docs/KANGRA_WORLD_VALIDATION.md`. `artifact-check.sh` cannot see these
  (it checks framework paths only): 25 of 49 lifecycle steps are `NO_CHECK`, every globbed design step `ABSENT`.
- **Code:** 74 source files — systems: Bus (controller, lights, door, cockpit, livery), Camera, Audio,
  Navigation (7 files), Passengers, Road, Traffic, World (forest, day/night, animals), Mobile (quality, dash),
  UI, Mods (8 files), Core; editor tools: world builder, OSM importer, road dressing/conformity, building
  generator, bus builder, navigation data, world validator, Android builder.
- **Architecture:** 0 ADRs, no `docs/architecture/architecture.md`. Decisions are recorded inside milestone docs
  (e.g. own GLB loader vs glTFast in `Docs/OFFLINE_VEHICLE_MODS.md`, coach suspension model in
  `Docs/B3_HEAVY_COACH_PHYSICS.md`).
- **Production:** no sprints or epics in `production/`. Work is tracked as briefs → milestone reports.
  The graphics programme now has `Docs/GRAPHICS_ROADMAP.md`.
- **Tests:** 5 Editor suites in `Tools/Tests/` (bus visual 32, coach physics 29, navigation 30, mod package 51,
  mod driving 19) + full-route autopilot (`RouteDrive.cs`) + `Tools/Tests/run_all.sh`. No NUnit tests
  (framework default for Unity) and no CI workflow. No physical-device runs yet.

## Gaps Identified (standard tier)

1. **No GDDs for built systems.** Recommendation: do NOT mass-produce GDDs. Reverse-document only the systems the
   graphics programme touches (world/environment, rendering profiles) when work starts on them
   (`/reverse-document design Assets/BharatBus/Scripts/World`).
2. **No Foundation ADRs.** The key decisions exist in prose. Recommendation: record the 4–5 that constrain all future
   graphics work as ADRs (offline-only; URP Forward single asset + MobileQuality profiles; generated-world pipeline
   from MapData; instanced ForestRenderer; mesh memory policy) with `/architecture-decision`.
3. **Framework test conventions vs this project.** Tests are Pipeline `script run` suites, not NUnit.
   `engine.test_root: Tools/Tests` and `testing.framework: custom` are configured; `/test-setup` would scaffold
   GitHub Actions + NUnit, which cannot drive this project's Pipeline suites in CI. Not recommended now.

## Recommended Next Steps

1. Graphics Phase 1 completion: device baseline on a real phone (blocked: no device connected).
2. Write the Foundation ADRs listed in gap 2 (before Phase 2 changes rendering).
3. Start Graphics Phase 2 per `Docs/GRAPHICS_ROADMAP.md`.
