# Graphics — Current State Audit

**Date:** 2026-12-14. All measurements were taken in the Unity Editor (MacBook Pro M1, Metal); **no Android device was
tested**.

This document is the entry point. The measured baseline and findings F1–F10 are in `Docs/GRAPHICS_AUDIT.md`, with
evidence in `production/qa/evidence/baseline_2026-12-14/`. This page adds the system-level findings made afterwards.

## 1. What the player actually sees today

| Area | State | Source |
|---|---|---|
| Time of day | fixed **09:00 clear day**. `DayNightWeather` exists in code but **is not in the build scene**: no sunrise, sunset, night, rain, mist or wet roads in the game | GUID check of `HP_Kangra.unity`; `Docs/NAVIGATION.md` notes the same |
| Atmosphere | exponential fog 0.00012, far clip 15 km: little aerial perspective | inventory |
| Terrain | 4 layers at 1024 px per terrain, a 2048 splat map, no ground cover; wide dark-brown road bands | inventory, captures |
| Roads | asphalt + markings OK; no shoulders, drains or wear; 3.5 M triangles | inventory, captures |
| Buildings | 4,804 extruded footprints with a facade atlas; flat, no roof or rooftop detail | captures |
| Vegetation | GPU-instanced `ForestRenderer`, a single conifer look; LOD1 "stick" artifacts on Low | captures |
| Bus | B5 body, B2 cockpit and cabin; stock URP Lit materials; reflects the sky only | inventory |
| Traffic, passengers, animals | **none in the build** (code exists; traffic has no vehicle models) | GUID check |
| Lights | 1 realtime sun + 2 bus headlight spots; no baked GI; 2 reflection probes (stations) | inventory |
| Post | ACES tonemapping, bloom, colour adjustments, white balance, vignette; SSAO feature on Ultra | inventory |
| Profiles | `MobileQuality` Low–Ultra applied at runtime; **no in-game way to change it** (`SettingsMenu` is not in the build) | code |

## 2. Cost hot spots (Editor)

- **Ultra** costs 3–9× Low: up to 8,380 draw calls and 14.3 M triangles. Cause: 4 shadow cascades at 350 m, LOD bias 2,
  2,539 building shadow casters.
- **Meshes:** 72 % of the APK user assets (385 of 534 MB); 5,545 meshes have Read/Write enabled.
- **Transparency and overdraw:** low today. Glass and the bus are the only transparent surfaces, and there is no
  foliage alpha or particles in the build. Rain, ground cover and impostors will be the first overdraw risks; measure
  them when added.
- **GC:** not yet measured in steady driving. `GraphicsBaseline.Conditions` records `GC Allocated In Frame` from
  Milestone 1 on.

## 3. What is good and must be kept

- One URP Forward asset with runtime profiles.
- SRP Batcher with only 24 scene materials.
- ASTC 6×6 overrides.
- The instanced forest.
- 2,266 building LODGroups.
- Terrain shadows already off on phones.
- The data-driven world generators.
- The B5 bus.

## 4. Next

Ranked gaps: `Docs/GRAPHICS_GAP_ANALYSIS.md`. Milestones: `Docs/GRAPHICS_UPGRADE_ROADMAP.md`. Backlog position:
`Docs/DEVELOPMENT_ROADMAP.md` (P1).
