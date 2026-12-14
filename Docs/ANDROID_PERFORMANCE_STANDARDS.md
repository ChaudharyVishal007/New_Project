# Android Performance Standards

The standards every feature must meet before it is called **device-ready**. Related documents:
- numeric budgets: `Docs/GRAPHICS_PERFORMANCE_BUDGETS.md` (provisional until measured on devices);
- profile architecture: `Docs/ANDROID_GRAPHICS_BUDGET.md`;
- test process: `Docs/GRAPHICS_QA_STRATEGY.md`.

## 1. Targets (initial engineering targets — adjust after device profiling)

| Device class | Target | Frame budget |
|---|---|---|
| Lower-tier supported | stable 30 FPS | 33.33 ms |
| Mid-range | stable 30–60 FPS | 33.33–16.67 ms |
| Higher-end | 60 FPS | 16.67 ms |
| Sustained play | no thermal frame-rate collapse over 15+ minutes | — |

"Stable" means:
- the 1 % low stays within 15 % of the target;
- no frame above 3× the budget outside loading;
- no profile step-down caused by throttling during a 15-minute drive (unless the governor does it by design).

**CPU and GPU time are measured separately.** A 30 FPS game with a 30 ms GPU frame has no headroom, whatever its average
says.

## 2. What must be measured, and how

| Metric | Device method | Editor method (not a substitute) |
|---|---|---|
| FPS, 1 % low, worst frame | `DeviceDiagnostics` `[DevPerf]` 10 s windows (logcat) | `GraphicsBaseline` |
| CPU main and render thread | Unity Profiler on a development build; `ProfilerRecorder` | `GraphicsBaseline` counters |
| GPU frame time | Android GPU Inspector / Snapdragon Profiler / Arm Performance Studio | not available on Metal Play Mode |
| Draw calls, SetPass, triangles | Frame Debugger (development build), ProfilerRecorder | `GraphicsBaseline` |
| PSS RAM | `adb shell dumpsys meminfo` (TOTAL PSS) | — |
| Texture and mesh memory | Memory Profiler (development build) | `GraphicsAudit` estimates |
| GC allocations | `GC Allocated In Frame` counter; target **0 B per frame in steady driving** | `GraphicsBaseline.Conditions` |
| Load time | `am start -W` + `[DevPerf] scene ready` | — |
| Thermals | `dumpsys thermalservice`, battery temperature over `session 15` | — |
| APK size | build report + file size | same |

**If a measurement can't be taken, it is reported as UNMEASURED** with the reason. It is never estimated and presented
as a result.

## 3. Memory strategy

- **Textures:** ASTC (6×6 default; 4×4 or 5×5 only where measured necessary), mipmaps, no duplicates, atlases and
  arrays.
- **Meshes:** non-readable unless code reads them; LODs on everything repeated; compression evaluated per mesh set.
- **Runtime:** pool frequently spawned objects (traffic, passengers, particles). No per-frame allocations in steady
  driving. Unload unused assets after vehicle switches (the mod loader already destroys what it creates).
- **Budgets per device class** after profiling. No single RAM limit for every phone.
- **Imported vehicle mods** are measured (`[ModPerf]`) and capped by import limits.

## 4. Device test matrix (minimum before release)

| Slot | Requirement |
|---|---|
| Lower-tier | 4 GB RAM, older Adreno / Mali GPU, GLES3 |
| Mid-range | 6–8 GB RAM, Vulkan |
| Higher-end | 8 GB+ RAM, recent GPU, 90/120 Hz display (check frame pacing at 60) |
| Android versions | at least one device on Android 11–12 and one on 14+ |

## 5. Gate for every milestone

1. Editor: before/after numbers within the change budget (`GRAPHICS_PERFORMANCE_BUDGETS.md` §4).
2. Android build: builds; no INTERNET or storage permission; APK size delta stated.
3. Device (when available): launch on Vulkan and GLES3, a 5-minute session, PSS and FPS recorded.
4. Phase exit: a 15-minute sustained session on each test device.
