# B5M5: Android validation and mod compatibility audit

**Date:** 2026-12-06

## Status: physical-device testing NOT performed yet

No Android phone was connected to this Mac:
- `adb devices` listed nothing;
- the USB device tree showed no phone;
- no emulator is installed.

So **none of the on-phone checks in Phases 1–5 have been run**, and this report claims none of them.

What *was* done:
- APK inspection.
- The Phase 6 BUSSID boundary.
- Editor tests for every Phase 5 recovery case, including two new code fixes.
- Diagnostics built into the APK, so a phone run produces real numbers.
- A device script that runs the phone checks in about an hour once a phone is plugged in.

## Results by phase

| Phase | Item | Status | Evidence |
|---|---|---|---|
| 1 | APK builds | ✅ | `~/Downloads/BharatBusSimulator.apk`, 471,987,447 bytes, IL2CPP arm64-v8a, minSdk 26, targetSdk 36, Vulkan + GLES3 |
| 1 | No INTERNET / storage permission | ✅ APK inspection | `aapt dump permissions`: only Android's own `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` |
| 1 | Installs, starts, scene loads, garage, controls, lights, door, audio, navigation **on a phone** | ⛔ not run | needs a device |
| 1 | Same features in the Editor | ✅ Editor | visual 32/32, physics 29/29, navigation 30/30, full Kangra route clean (B5 M1/M2 runs) |
| 2 | SAF picker import, persistence across restart, rescan, remove **on a phone** | ⛔ not run | needs a device |
| 2 | Same logic in the Editor | ✅ Editor | registry reload = restart (13, 13d), rescan without duplicates (18), removal (13c), built-in kept (13b, D16) |
| 3 | Rendering on Vulkan and GLES3 | ⛔ not run | needs a device. Editor renders on Metal; screenshots in `Docs/Screenshots/B5/mods/` |
| 4 | Load time, FPS, memory, thermals **on a phone** | ⛔ not run | needs a device. Editor timings exist (import 11–24 ms, vehicle switch 10–26 ms, garage open 16 ms) but are **not phone measurements** |
| 5 | Failure and recovery | ✅ Editor | see the table below |
| 6 | BUSSID boundary | ✅ Editor | tests 16–16d. The exact message is shown in the garage |

## Phase 5 in the Editor (`Tools/Tests/ModLoaderTests.cs`: Run 51/51, Drive 19/19)

| Case | Test | Result |
|---|---|---|
| Corrupt `.vehiclemod` | 07, 07b, 07c | refused, nothing installed |
| Unsupported `.bussidmod` | 16, 16b (renamed by the picker), 16c (the real JB3 file, header only), 16d (drop folder) | refused with the agreed message |
| Duplicate vehicle id | 05 / 05b | refused; explicit replace works |
| Missing model / textures | 03, 03b, 04, 04b | refused |
| Invalid physics configuration | 08–08e, 09–09g | refused with the specific field |
| Oversized package | 17 (100 MB + 1 byte) | refused before the archive is opened |
| Interrupted import | 19 (half-written `.importing` folder), 19b (replace stopped half-way) | **new fix**: cleaned or restored at start-up |
| App restart after a failed import | 20 | no trace left, registry unchanged |
| Removing the vehicle being driven | D16, D16b | **built-in bus returns, its values identical** |
| Invalid saved `selectedVehicleId` | D15, D15b | built-in bus, save repaired |
| Imported vehicle drives the real route | D4 | 1 km of Kangra, 0 airborne frames |

## Bugs found and fixed in B5M5

1. **Interrupted replace could lose a vehicle.**
   - Problem: if the app was killed between moving the old copy aside and moving the new copy in, the registry later dropped the vehicle.
   - Fix: `ModRegistry.RecoverInterrupted` restores `<id>.old` and deletes half-written `<id>.importing` folders at start-up.
2. **BUSSID files gave a generic "damaged ZIP" error,** and the drop folder ignored them silently.
   - Fix: they are recognised by extension or by their 13-byte .NET BinaryFormatter (MS-NRBF) header and refused with the exact agreed message. They are never parsed.
   - The header check matters because files from the Android picker arrive renamed to `.vehiclemod`.
3. **Oversized-package message said "100 MB; the limit is 100 MB".**
   - Fix: it now shows one decimal place.
4. **Start-up fallback was untestable.**
   - Fix: the saved-selection logic moved to `VehicleHost.RestoreSavedSelection()`, with unchanged behaviour, and is now covered by tests D15 and D15b.

Earlier B5 fixes, kept:
- the missing `com.unity.modules.androidjni` module (the Android build failed without it);
- the garage preview covering the list;
- the vehicle height check.

## Added for the phone run

- **`DeviceDiagnostics`** (runtime, no scene change, no network). Writes to logcat (tag `Unity`):
  - `[DevInfo]`: device, Android version, **graphics API in use**, GPU, RAM, resolution, refresh rate, quality level.
  - `[DevPerf] scene … ready N s after start`.
  - `[DevPerf]` every 10 s: average FPS, 1 % low, worst frame, and Unity, Mono and graphics memory, plus vehicle and speed. The first window is labelled warm-up.
- **`[ModPerf]` lines:** import time and size, vehicle switch time with memory, garage open time.
- **`Tools/Android/device_validation.sh`:**
  - `preflight`, `install`: device, permissions, timed install.
  - `launch vulkan|gles`: cold start with a forced API; waits for the scene; crash check.
  - `snapshot <label>`, `mods`, `pushmod <file>`: screenshot, memory, temperature; Mods folder.
  - `session 15`: FPS, PSS memory, battery temperature and thermal status every 30 s while you drive.
  - Output goes to `Docs/AndroidValidation/<date>/report.txt`.

## Phone run plan (about 60 minutes, you hold the phone)

1. Phone: Settings → About → tap *Build number* 7× → Developer options → **USB debugging** on. Connect by USB and accept the "Allow USB debugging" prompt.
2. I run `preflight`, `install`, `launch vulkan`, then `snapshot 01_start`.
3. You open **GARAGE**, then close it; I take `snapshot 02_garage`.
4. **Import with the picker:** I copy `example_midi_coach.vehiclemod` to the phone's Downloads. You tap GARAGE → **Import file…** and choose it. I run `mods` and `snapshot 03_imported`.
5. You drive the example coach: check lights, indicators, brake, door and cabin view. Snapshots each time.
6. You close the app; I run `launch vulkan` again → it should still be installed. You tap **Rescan** → no duplicate.
7. **Failure files:** corrupt, BUSSID, duplicate. I push them with `pushmod`; you tap Rescan; snapshot.
8. You remove the coach while driving it → the HRTC bus returns.
9. You drive for **15 minutes** while I run `session 15`.
10. I run `launch gles` and repeat steps 3–5 briefly. Then the report.

A second phone (different Android version or GPU vendor) would cover the "Android 11+ and newer" item.

## Not possible from here

- Every on-phone measurement listed above, until a device is connected.
- Interrupting an import physically, e.g. pulling the battery: covered by simulated folder states (19, 19b) only.
- The picker UI on different vendor skins. It is the system picker, but OEM file apps differ.
- Testing more than one Android version or GPU vendor without more devices.

## Offline confirmation

- **APK:** no INTERNET permission; no storage permission; no account, server or cloud code added.
- **Mod code:** no reference to networking, `BinaryFormatter`, reflection or assembly loading.
  - `UnityWebRequest` and `BinaryFormatter` appear in IL2CPP metadata at the same counts as the pre-mod APK; they come from the Unity and .NET base libraries.
- **Picker:** a non-exported activity using the system file picker. It reads one file the player chooses and copies it into app-private storage.
