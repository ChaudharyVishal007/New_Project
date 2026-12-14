# Graphics Performance Budgets

**Status: PROVISIONAL.** The Editor baseline is measured (`Docs/GRAPHICS_AUDIT.md` §3). The Android numbers below are
**targets, not measurements**: no physical device has been profiled. They become binding, and are written into
`project.yaml` (`performance.draw_call_limit`, `memory_ceiling_mb`), only after the first device baseline
(`Docs/B5M5_ANDROID_VALIDATION.md` run plan).

## 1. Device tiers (to be confirmed with real phones)

| Tier | `MobileQuality` profile | Target | Example class (to verify) |
|---|---|---|---|
| Low | Low | **30 FPS** stable (33.3 ms) | 4–6 GB RAM, Adreno 6xx / Mali-G5x |
| Medium | Medium | **30–45 FPS** stable | 6–8 GB, Adreno 7xx / Mali-G7x |
| High | High | **60 FPS** where the device supports it (16.7 ms) | 8 GB+, recent flagship GPU |
| Ultra | Ultra | Editor and desktop reference only — **not a phone target** | — |

"Stable" means the 1 % low stays within 15 % of the target over a 15-minute drive, with no thermal throttling step
(the `DeviceDiagnostics` 10 s windows plus `dumpsys thermalservice`).

## 2. Per-frame budgets (worst point on the route, chase camera)

| Metric | Low | Medium | High | Editor baseline today (Low / Medium / High) |
|---|---|---|---|---|
| CPU main thread | ≤ 20 ms | ≤ 18 ms | ≤ 11 ms | 7.4 / 5.1 / 5.6 ms (M1 Mac, ~2–4× faster than mid phones) |
| GPU frame | ≤ 28 ms | ≤ 22 ms | ≤ 14 ms | not measurable in the Editor |
| Batches | ≤ 450 | ≤ 700 | ≤ 1,000 | 566 / 838 / 1,012 → **Low and Medium over budget** |
| SetPass calls | ≤ 60 | ≤ 80 | ≤ 100 | 40 / 63 / 65 ✓ |
| Triangles rendered (incl. shadow passes) | ≤ 1.0 M | ≤ 1.8 M | ≤ 3.0 M | 1.64 / 2.47 / 3.35 M → **all over at the worst point** |
| Shadow casters | ≤ 60 | ≤ 150 | ≤ 200 | 91 / 180 / 185 |
| Real-time lights with shadows | 1 (sun) | 1 | 1 | 1 ✓ |
| Post-process passes | tonemap + grade | + bloom | + bloom | as profiles |

The Android limits come from common mid-range GLES3/Vulkan guidance and the current Low profile's numbers. **They are
starting values to validate, not facts about this game on a phone.**

## 3. Memory and size budgets

| Metric | Budget | Today | Source |
|---|---|---|---|
| Process PSS on a 4 GB phone (Low) | ≤ 1.4 GB | unknown | device `dumpsys meminfo` (TOTAL PSS) |
| Process PSS on 6–8 GB phones | ≤ 2.0 GB | unknown | device |
| Texture memory (GPU) | ≤ 160 MB Low, ≤ 256 MB High | ≈ 41 MB build textures (ASTC estimate) — room to grow | `GraphicsAudit` |
| Mesh memory | ≤ 300 MB Low | 1.15 GB in Editor; 5,545 meshes keep a CPU copy | `GraphicsAudit`; device needed |
| APK | ≤ 350 MB (≤ 150 MB base + on-demand split later if needed) | 472 MB (meshes 385 MB of 534 MB user assets) | build report |
| Cold start to drivable | ≤ 25 s Low, ≤ 15 s High | unknown | `[DevPerf] scene ready`, `am start -W` |

## 4. Change budget rule

Every graphics change states its expected cost before work starts, and its measured cost after (QA strategy §3):

| Cost type | Allowed without Technical Director sign-off |
|---|---|
| Batches at the worst route point | + 5 % per profile |
| Triangles | + 5 % per profile |
| Texture memory | + 8 MB per change |
| APK | + 10 MB per change |
| CPU main thread (Editor) | + 0.3 ms |

A change that exceeds any of these needs an offsetting saving elsewhere in the same phase, or an explicit decision by
the technical director and art director. **Savings come first:** Phase 8's mesh and shadow work (Roadmap) is
scheduled early, as Phase 2a, because it pays for the visual phases.

## 5. Measurement method

- **Editor:** `Tools/Audit/GraphicsBaseline.cs` (fixed camera at 8 route points × 4 profiles; Unity ProfilerRecorder
  counters).
- **Device:**
  - `Tools/Android/device_validation.sh`: `launch vulkan|gles`, `snapshot`, `session 15`.
  - `[DevPerf]` logcat lines: FPS, 1 % low, memory.
  - Android GPU Inspector or Snapdragon Profiler for GPU time, when available.
- Keep Editor and device numbers in **separate tables**. Never mix them in one claim.
