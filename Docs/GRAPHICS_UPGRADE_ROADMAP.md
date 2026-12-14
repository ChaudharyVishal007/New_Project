# Graphics Upgrade Roadmap: implementation milestones

This document turns the phased programme (`Docs/GRAPHICS_ROADMAP.md`, phases 0–9) and the ranked gaps
(`Docs/GRAPHICS_GAP_ANALYSIS.md`, G1–G15) into **small, tested milestones**.

**Each milestone follows the brief's 10 steps:**
1. Inspect.
2. Name the files.
3. Record the baseline.
4. Propose.
5. State benefit and cost.
6. Implement a limited change.
7. Compile and test.
8. Capture before/after.
9. Compare metrics.
10. Fix regressions.

It runs on its own branch and ends with a commit, a push and a report in `Docs/GRAPHICS_PERFORMANCE_RESULTS.md` and
`Docs/GRAPHICS_QA_REPORT.md`.

## Proposed rendering architecture (kept and extended, not replaced)

```
URP 17 Forward (single URP_Kangra asset) ─┬─ MobileQuality: Low/Medium/High/Ultra runtime profiles (+ governor, gated Ultra)
                                          ├─ DayNightWeather: time-of-day + weather presets (sun, ambient, sky, fog, LUT, wetness)
                                          ├─ Global Volume: ACES tonemap, LUT grade per preset, bloom (Medium+)
                                          ├─ Terrain/Lit (2 terrains) → terrain shader variant: slope/altitude/macro (M3)
                                          ├─ Generated world (roads, buildings, props): URP Lit, atlases, SRP Batcher, LODGroups
                                          ├─ ForestRenderer: GPU instancing, chunked LOD, impostors (Phase 4)
                                          └─ Reflection probes by route zone (Phase 6/7)
```

No pipeline change (no Deferred, no HDRP), no new rendering framework. Every addition is a material or shader variant, a
preset, or a setting on an existing component.

## Milestone 1 — Lighting and atmosphere foundation (G1, G2, G3; Phase 6 + 2.1 + 2a.2)

| Step | Content |
|---|---|
| Files | Scene `HP_Kangra.unity` (add the `DayNightWeather` object); `Assets/BharatBus/Scripts/World/DayNightWeather.cs` (presets: dawn, morning, midday, afternoon, golden hour, sunset, night × clear, rain, mist; sky exposure and tint for the HDRI; ambient; fog; wetness); `MobileQuality.cs` (Ultra/High shadow rebalance, fog-aware far clip); a new night-sky material; a rain particle system on the camera (instanced, ≤ 2,000 particles, Medium+) |
| Not touched | bus physics, navigation, mods, world generators, terrain data |
| Baseline | `production/qa/evidence/baseline_2026-12-14/` (8 views × 4 profiles) |
| Benefit | Every surface gains depth and mood: haze separates ridges and makes the scale read. Golden hour, sunset and night exist for the first time; rain darkens roads with existing smoothness hooks |
| Cost (expected) | ≈ 0 for fog and presets. Shadow rebalance **saves**: Ultra triangles and batches expected −30 to −50 %. Rain particles ≈ 0.3–0.6 ms GPU on Medium+ (to measure). Night sky material < 1 MB |
| Tests | `run_all.sh` (all suites); a new time-and-weather sweep (`GraphicsBaseline.Conditions`: 3 views × 6 conditions × Low/High, with stats); console 0; the navigation theme switch at night |
| Acceptance | Before/after at the 8 views. No profile above its batch or triangle baseline (Ultra must drop). Night readable with headlights. 0 console errors; all suites pass |
| Risk | Low/medium: fog and colour changes affect every view (art review needed). Headlights auto-on at night use the existing `BusLights` API |

## Milestone 2 — Mesh memory (G4; Phase 2a.1)

| Step | Content |
|---|---|
| Files | Generated mesh assets' `m_IsReadable` (`Assets/BharatBus/Generated/**`), an editor tool to set it, `PlayerSettings` "Prebake Collision Meshes" |
| Inspect first | every runtime reader of mesh data (`mesh.vertices`, `GetVertices`, `RecalculateBounds` on shared meshes, MeshCollider assignment at runtime, `RoadTerrainConformity`, `ForestRenderer`, navigation, the mod loader's own meshes, which stay runtime-created) |
| Benefit | Removes the CPU copy of ~5,500 meshes: expected hundreds of MB less RAM on device, with no visual change |
| Cost | Build time; risk of a runtime reader throwing on a non-readable mesh (guarded by the full test run and route) |
| Acceptance | Read/Write count reduced to the meshes code needs; all suites plus the full route pass; Editor memory and APK compared; a device PSS comparison if a phone is available |

## Milestone 3 — Terrain and road-edge shading (G5 + G8 first part; Phase 2.2–2.3)

| Step | Content |
|---|---|
| Files | Terrain materials `M_Terrain_Kangra`, `M_Terrain_Scenery` (URP Terrain/Lit variant or a terrain Shader Graph), terrain layers (2048 px arrays, CC0 or project-made), splat regeneration in `KangraWorldBuilder` for shoulders (gravel/earth) instead of dark-brown bands |
| Benefit | The largest surface on screen stops reading as mud: slope rock, altitude variation, gravel shoulders. Road edges look built |
| Cost | Terrain shader ALU +, textures + ≈ 15–20 MB (inside the budget); splat regeneration touches world data, so the world validator must stay at ledges = 0 |
| Acceptance | Before/after at 8 views; terrain GPU cost (device) or Editor render-thread delta ≤ budget; route passes; validator passes |

## Later milestones (order by value, from the gap analysis)

| Milestone | Gaps |
|---|---|
| M4 | wet-road material v2 + zone reflection probes (G10, G9) |
| M5 | bus finish + cockpit night (G11, G12) |
| M6 | vegetation impostors + species (G7) |
| M7 | facade kit v2 + parallax windows (G6) |
| M8 | road edges and barriers (G8 rest) |
| M9 | road mesh resampling (G13) |
| M10 | ground cover (G14) |
| M11 | device-calibrated profiles + governor (`ANDROID_GRAPHICS_BUDGET.md`) |

Traffic wiring (G15) is a gameplay milestone; it is listed because it changes the draw-call budget.
