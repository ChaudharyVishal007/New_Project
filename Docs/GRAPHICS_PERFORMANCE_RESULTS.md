# Graphics Performance Results

Every number here was measured in the **Unity Editor** (MacBook Pro M1, Metal, Play Mode) with `Tools/Audit/GraphicsBaseline.cs`.
**No Android device was tested.** Editor frame times are noisy (±60 % between runs at the same view), so the
draw-call, triangle and shadow-caster counters are the trustworthy comparison; frame time is indicative only.
Device numbers: **UNMEASURED** (no phone connected).

## Milestone 1 — Lighting and atmosphere (P1-01), 2026-12-14

Branch `p1-01-lighting`. Same 8 route views × 4 profiles, same fixed camera pose as the baseline.
Before: `production/qa/evidence/baseline_2026-12-14/baseline_editor.csv`.
After: `production/qa/evidence/p1-01_2026-12-14/after/baseline_editor.csv`.

| Profile | Batches | Triangles | Shadow casters | Frame time (indicative) |
|---|---|---|---|---|
| Low | −1 … +1 % (max 566 → 564) | −2 … +1 % (max 1.64 M → 1.67 M) | −16 … +35 % | noise |
| Medium | −3 … +2 % (max 838 → 817) | −5 … +2 % | −23 … +31 % | noise |
| High | −2 … +1 % (max 1,012 → 998) | −5 … 0 % | −27 … +30 % | noise |
| **Ultra** | **−5 … −2 %** (max 3,196 → 3,109) | **−20 … −4 %** (max 14.3 M → 13.5 M) | **−58 … −34 % (mean −51 %)** | −25 … +38 % |

**Against the plan:**
- The plan expected Ultra batches and triangles to fall 30–50 % from the shadow rebalance (4 cascades / 350 m → 2 / 220 m,
  LOD bias 2 → 1.5). Shadow casters halved, but **batches fell only 2–5 % and triangles 4–20 %. The target was not met.**
  Ultra's remaining cost (≈ 3× High in batches) comes from settings this milestone did not touch: SSAO (a depth-normals
  prepass that redraws the scene), unlimited road-detail and minor-road cull distances (`roadDetailCull = 0`,
  `roadMinorCull = 0`), the 15 km far clip and full forest density. Each needs its own measured change
  (candidate for Graphics M11, profile calibration).
- Low, Medium and High: unchanged within noise (Low's shadow-caster swings come from the new sun direction at 09:00).
  Low's maximum triangle count rose 1.4 % (1.64 M → 1.67 M) at one view, inside run-to-run variation.

### Time and weather (High and Low, 3 views × 7 conditions)

`production/qa/evidence/p1-01_2026-12-14/conditions/conditions_editor.csv`

- Batches vary by ≤ 8 % across conditions. Night is the cheapest (no sun shadows: 0 shadow casters, −6 to −11 % batches).
- Rain on High: up to about +1.3 ms Editor frame time at one view, inside noise elsewhere. Rain particles: 1,800 max on
  High/Ultra, 70 % on Medium, 35 % on Low.
- **GC allocation: ~11.6 KB per frame in every condition.** Investigated 2026-12-14 with `Tools/Audit/GcHunt.cs`
  (each project behaviour type disabled in turn, then all of them): **10.7 KB/frame remains with every BharatBus
  behaviour disabled**, so ~92 % is the Unity Editor's own Play Mode overhead, which a player build does not have. The
  only clear project contributor is `BusAudioManager` (~370 B/frame) through its `OnGUI` debug overlay; it and
  `PerfOverlay` are compiled only for the Editor and development builds (`#if UNITY_EDITOR || DEVELOPMENT_BUILD`),
  so release APKs do not have them. Remaining differences are within ±0.5 KB noise. **No release-build allocation
  problem found in the Editor; the 0 B/frame target is UNMEASURED until a development build is profiled on a phone.**

### Size

New assets: `Assets/BharatBus/Art/Weather` = 16 KB (procedural rain streak texture + material). APK delta: not built for
this milestone (UNMEASURED).

## Milestone 2 — Mesh memory (P1-03), 2026-12-14

Branch `p1-03-mesh-memory`. Evidence: `production/qa/evidence/p1-03_2026-12-14/`.

**Change:** Read/Write turned off on 5,539 of the 5,545 readable mesh assets (`Tools/Audit/MeshReadableAudit.cs`, one
`m_IsReadable` line per asset). Kept readable: the 6 `ForestRenderer` tree meshes (referenced from a script field; kept
by the conservative rule). No runtime script reads mesh vertex data (inventory: only the mod loader, which builds its
own meshes, and a `.bounds` read). No MeshCollider has non-uniform, negative or skewed scale, no particle system uses
a mesh, and `Prebake Collision Meshes` was already on, so the engine needs none of them readable.

| Measure | Before | After | Change | How |
|---|---|---|---|---|
| Android APK (release, IL2CPP) | 472,042,651 B | 440,205,831 B | **−31.8 MB (−6.7 %)** | `AndroidBuilder`, measured |
| macOS player build size | 1,226 MB | 1,150 MB | −76 MB | `Tools/Build/MacPlayer.cs`, measured |
| macOS player: Unity allocated memory | 1,238 MB | **UNMEASURED** | — | the "after" run paused in the background; re-running it was not permitted in this session |
| Android RAM (PSS) | — | — | **UNMEASURED** | no phone |

The APK saving was isolated from shader stripping: one Android build also rewrote URP's variant-prefiltering settings
(after the macOS target switch); with those restored exactly, the APK size was the same to 60 bytes, so the saving
comes from the meshes. The URP asset is unchanged in this milestone.

**Limit:** the Editor keeps mesh data even for non-readable meshes, so Play Mode tests cannot show a non-readable
failure. The macOS player loaded the scene in 2.3 s with no exceptions in its log, but was not driven.

## M3 — Terrain shading (P1-04), 2026-12-15 (Editor, Mac M1, Metal)

Route views × profiles averaged, `production/qa/evidence/p1-04_2026-12-15/*/baseline_editor.csv`.

| Profile | frame ms: before / before (re-measured) / after / after (repeat) | render-thread ms | batches | triangles |
|---|---|---|---|---|
| Low | 7.15 / 7.64 / 7.67 / 7.65 | 1.82 / 1.92 / 1.90 / 1.91 | 494.5 → 495.0 | unchanged |
| Medium | 7.38 / 7.85 / 7.69 / 7.71 | 2.56 / 2.72 / 2.69 / 2.69 | 706.1 → 706.6 | unchanged |
| High | 8.76 / 8.99 / 8.89 / 9.07 | 3.19 / 3.31 / 3.30 / 3.36 | 908.5 → 907.6 | unchanged |
| Ultra | 15.72 / 16.04 / 16.35 / 16.20 | 7.50 / 7.70 / 7.83 / 7.77 | 2541.8 → 2538.8 | unchanged |

Conclusion: no Editor cost distinguishable from session drift. Device cost UNMEASURED.
