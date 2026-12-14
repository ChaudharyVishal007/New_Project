# Graphics QA Strategy

**Owner:** `qa-lead`.

**Applies to every significant visual change:** anything that alters materials, shaders, lighting, terrain, roads,
vegetation, buildings, props, post-processing, quality profiles or the bus finish.
`project.yaml`: `testing.strict.visual: true`, so a visual story cannot close without the evidence below.

## 1. Fixed reference views

Captures must be comparable, so the camera is never framed by hand.

| Set | Tool | Views |
|---|---|---|
| Route chase views | `Tools/Audit/GraphicsBaseline.cs` (`Pose`: 16 m behind, 6 m up, looking 25 m ahead of the parked bus) | route metres 150, 2000, 5000, 8000, 11000, 12400, 15000, 17900 × profiles Low and Ultra |
| Bus exterior and cabin | `HRTCBusBuilder` capture scripts used in B4/B5 (`Docs/Screenshots/B5/final`, `cabin`) | front, ¾, sides, rear, cockpit |
| Close-ups (per phase) | added to `GraphicsBaseline.Points` or a phase-specific list, committed with the phase | e.g. a road cutting, a bridge, a bazaar |

Captures are **real Unity renders only**. No retouching, AI upscaling, generated images or reference photos are presented
as game output.

## 2. Evidence folder

```
production/qa/evidence/
  baseline_2026-12-14/            first audit (inventory, CSV, 16 captures, contact sheet)
  <phase>_<yyyy-mm-dd>/
    before/  after/               same file names, same views
    compare_*.png                 side-by-side sheets
    perf_before.csv perf_after.csv
    tests.txt                     run_all.sh output
    notes.md                      what changed, measured deltas, known issues
```

## 3. Gate for a significant visual change

1. **Before:** run `GraphicsBaseline` on the branch base and copy the captures and CSV to `before/`.
2. Implement on a phase branch (`gfx/<phase>-<topic>`).
3. **After:** run the same views into `after/`; build `compare_*.png` sheets.
4. **Art review** (art-director): the change matches `Docs/GRAPHICS_ART_BIBLE.md`; no regressions in other views.
5. **Material and lighting check** (technical-artist):
   - no pink or missing shaders;
   - correct sRGB/linear and normal-map import;
   - no NaN or black reflections;
   - LOD transitions without popping at 1× and 0.5× `lodBias`;
   - shadow acne or peter-panning checked at 3 sun angles (08:00, 12:00, 17:30).
6. **Tests:** `bash Tools/Tests/run_all.sh`. All suites pass and **console errors are 0**. For world, road or terrain
   changes, also run `--route` (full 18.15 km drive) and the world validator (`Docs/KANGRA_WORLD_VALIDATION.md`;
   ledges must stay 0).
7. **Performance:** compare `perf_before.csv` and `perf_after.csv` against the change budget in
   `Docs/GRAPHICS_PERFORMANCE_BUDGETS.md` §4.
8. **Systems intact:** navigation (`NavigationTests`), bus physics (`CoachPhysicsTests`), mods (`ModLoaderTests`),
   cockpit (`BusVisualTests`).
9. **Android build check** at each phase end: `run_all.sh --build-android` (no INTERNET or storage permission; APK size
   recorded).
10. **Device check** at each phase end, when a phone is available: `Tools/Android/device_validation.sh` launch on Vulkan
    and GLES, snapshots at 3 route points, and a 5-minute `session`. A phase may close in the Editor without a device,
    but its report must say "Editor only".

## 4. Regression coverage today

| Suite | File | Checks | Mode |
|---|---|---|---|
| Bus visual / cockpit | `Tools/Tests/BusVisualTests.cs` | 32 | Play |
| Coach physics | `Tools/Tests/CoachPhysicsTests.cs` | 29 | Play |
| Navigation | `Tools/Tests/NavigationTests.cs` | 30 | Play |
| Mod packages | `Tools/Tests/ModLoaderTests.cs` `Run` | 51 | Edit |
| Mod driving and recovery | `ModLoaderTests.Drive` | 19 | Play |
| Full route | `Tools/Tests/RouteDrive.cs` | pass/fail + metrics | Play |
| World validator | `WorldValidator.cs` (menu) | ledges, gaps | Edit |

**Gaps to fill as phases start:**
- **Automated visual checks:** a missing-shader scan, plus a "no magenta pixels" check on captures. Add to
  `GraphicsBaseline` in Phase 2.
- **Profile-switch test:** each `MobileQuality` profile applies without errors and restores.
- **Mesh-memory guard:** count Read/Write meshes in the build and fail above the agreed number once F1 is fixed.

## 5. Reporting

Every phase report states:
- what changed;
- the measured Editor deltas;
- the device results, or "not run — no device";
- tests passed and failed;
- the evidence folder;
- open issues.

No percentage "realism" scores and no claims of photorealism.
