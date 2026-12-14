# Release Acceptance Criteria (Definition of Done)

A project can have hundreds of features and still not be a complete game. **Version 1.0 ships only when every gate
below passes on the release build**, plus a full playthrough on physical devices.

## Release gates

| Area | Requirement | How it is verified |
|---|---|---|
| Gameplay | complete journey from the menu to the destination | scripted playthrough + manual run |
| Career | progression, rewards and saving work | career test suite + manual run |
| Vehicles | controls, physics and instruments validated | CoachPhysicsTests, BusVisualTests, device drive |
| Passengers | boarding, exiting, journey completion | passenger suite + route run |
| World | no critical missing geometry or broken routes | `WorldValidator` (ledges 0), full-route autopilot |
| Navigation | correct offline routing and stop information | NavigationTests + device run |
| Traffic | no persistent blocking or uncontrolled collisions | traffic soak (30 min) |
| Graphics | every profile renders correctly (no pink, missing textures or flicker) | profile sweep captures on Vulkan and GLES3 |
| Performance | meets target on supported test devices | `ANDROID_PERFORMANCE_STANDARDS.md` §1, device matrix |
| Memory | no uncontrolled growth or critical memory failures | 15-min session PSS trend; mod import/remove cycles |
| Stability | no known release-blocking crashes | crash-free device sessions; logcat clean |
| Offline | essential gameplay works in airplane mode | airplane-mode playthrough; `aapt` shows no INTERNET |
| Compatibility | supported Android configurations tested | device matrix (≥ 3 devices, Android 11–12 and 14+) |
| Save system | progress survives restart; corrupt saves recover | save tests (corrupt, truncated, old version) + manual |
| QA | critical and high-priority defects resolved | bug list review |

## Per-feature Definition of Done

A feature is **COMPLETE** only when:
1. it is implemented and integrated in the build scene (not just present as code);
2. automated tests cover it and pass in the combined `run_all.sh` run;
3. it works in the Android build, offline;
4. it is inside its performance budget (Editor delta, and device numbers when available);
5. visual features have before/after evidence;
6. its documentation and status are updated in `Docs/FEATURE_STATUS_MATRIX.md`;
7. it has been validated on a physical device before being called **device-ready**.

## Release-candidate checklist (P6)

- Release build signed; version and build number incremented.
- APK size within budget; permissions checked.
- Full playthrough on each matrix device (career start → route → save → restart → resume).
- A 15-minute thermal session per device.
- Airplane-mode run.
- Mod import, failure and removal on device.
- Store assets from real captures; no claims beyond what was tested.
