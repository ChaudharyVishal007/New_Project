# Android Graphics Budget and Quality-Profile Architecture

**Numeric budgets** are in `Docs/GRAPHICS_PERFORMANCE_BUDGETS.md`, the single source of truth. All of them are
**PROVISIONAL until measured on a phone**. This document defines **how profiles are chosen, switched and protected** on
Android.

## 1. Profiles (existing `MobileQuality`, extended)

`Assets/BharatBus/Scripts/Mobile/MobileQuality.cs` already holds Low, Medium, High and Ultra profiles. It applies them at
runtime **without a restart**: render scale, shadow distance and cascades, MSAA, post, bloom, SSAO, forest scale, LOD
bias, terrain error and basemap distance, far clip, and per-layer cull distances.

| Profile | Intent | Current values (code) | Planned change (roadmap milestone) |
|---|---|---|---|
| Low | 30 FPS on 4 GB / older GPUs | scale 0.7, shadows 60 m ×1 cascade, no MSAA, no bloom or SSAO, forest 0.4, LOD bias 0.5, far 4.5 km | + fog-hidden far clip; fix tree LOD1 artifacts |
| Medium | stable 30–45 FPS | 0.8, 120 m ×2, bloom, forest 0.6, LOD 0.7, far 6 km | + LUT per time of day; wet roads |
| High | 60 FPS where supported | 0.9, 180 m ×2, MSAA 2×, forest 0.8, LOD 1, far 9 km | + parallax windows near the road, zone probes |
| Ultra | **highest mobile tier, gated** | 1.0, 350 m ×4, MSAA 4×, SSAO, full forest, LOD 2, far 15 km | rebalance (G3): 2 cascades ≤ 200 m, building LOD1+ shadow casters off; SSAO off by default |

## 2. Choosing the profile: measured, not by device name

The current `AutoProfile()` uses RAM and GPU-name heuristics and is **not validated** (its own comment says so). Target
design:

1. **First launch:** a seed tier from capability facts Unity exposes (`SystemInfo.systemMemorySize`,
   `graphicsMemorySize`, `graphicsDeviceType` Vulkan or GLES3, `maxTextureSize`, `supportsComputeShaders`,
   `processorCount`). Never above High on a first launch.
2. **Calibration** (first drive, ~60 s): `DeviceDiagnostics` already measures 10 s windows (average FPS, 1 % low).
   - If the 1 % low stays below 90 % of the target for 2 windows, drop one profile.
   - If it stays above 140 % of the target for 3 windows and the device isn't thermally throttled, allow one step up.
   - The result is stored in `SaveData` (`graphicsQuality`).
3. **Runtime governor** (optional, Low/Medium only): the same rule over 30 s windows, with hysteresis (no more than one
   change per 2 minutes), so sustained thermal throttling steps quality down instead of dropping frames.
4. **The player can always pick** a profile manually. The governor never raises quality above the player's choice.

## 3. Ultra gating

Ultra is offered only if **all** hold:
- Vulkan;
- `systemMemorySize` ≥ 8 GB;
- the calibration run at High kept its 1 % low at ≥ 1.4× the 30 FPS target;
- no thermal throttling during calibration (Android thermal status ≤ `MODERATE`, through a small Java call to
  `PowerManager.getCurrentThermalStatus()`; API 29+, otherwise skip the check).

Otherwise Ultra is hidden and High is the cap.

## 4. Runtime switching rules

- Switching profiles must not allocate per frame or reload scenes. `MobileQuality.Apply` changes URP asset values and
  component settings only.
- **Render-scale changes** reallocate render targets (a one-off spike). They are allowed in menus and by the governor;
  never per frame.
- **Dynamic resolution** (`ScalableBufferManager`) is Vulkan-only on Android in Unity's docs. If adopted for High, it
  needs a GLES3 fallback to a fixed scale. Evaluate it in roadmap Phase 8, measured.

## 5. Memory protection

- **Texture streaming** (mipmap streaming) is off today. Evaluate it when texture memory grows past ~120 MB (today
  ≈ 41 MB in build textures).
- **Mesh memory** is the real risk (G4, G13): the Read/Write fix is the first milestone. No new large mesh set is added
  without a memory line in its milestone report.
- **APK budget** ≤ 350 MB target (472 MB today). New assets need size justification.

## 6. Not measurable yet

These are unmeasured until a phone is connected (`Tools/Android/device_validation.sh`):
- GPU frame time, thermal behaviour, PSS RAM, load time, Vulkan vs GLES3 differences.

Editor numbers never stand in for them.
