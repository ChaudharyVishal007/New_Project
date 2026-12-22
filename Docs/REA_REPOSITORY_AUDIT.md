# REA repository audit (vehicle reverse-engineering brief, 2026-12-22)

Repository given by the user: `/Users/vishal/Documents/All Documents/REA`, package **rea-agents 6.6.0** ("Reverse engineer
anything from your terminal or agent", MIT licence, 859 MB with node_modules). Inspected: the source tree (`src/`), the
CLI (`node scripts/rea.mjs --help`, run), the skill (`skills/reverse-engineer-anything/SKILL.md`, 207 tools) and the docs index.

## What it is

A **software** reverse-engineering toolkit and MCP server: binaries and decompilers (Ghidra, IDA, Hopper, rizin/Cutter,
objdump, GDB, JEB), Android packages (apktool, jadx, adb), Apple bundles, .NET, Go, Rust, WASM, EVM bytecode, firmware,
Electron/JavaScript applications, browser and process runtime capture, packet captures, SQLite, signal recordings.

## Does it do vehicle geometry? No

Searched the source, docs, skills, scripts and experiments for 3D or vision functionality:

| Term | Files |
|---|---|
| blender, photogrammetry, point cloud, opencv / cv2, gltf, wireframe, "3d model", "computer vision", multi-view, vertices, "image analysis" | 0 each |
| mesh | 2, both unrelated (`src/go/GoElfImage.ts`: ELF section *names*Header; `src/domain/browserScenarioCaptureValues.ts`) |

There is no image analysis, geometry reconstruction, mesh analysis, wireframe generation, surface reconstruction,
photogrammetry, texture or material reconstruction, or 3D asset optimisation in this repository. Vehicle reconstruction
is therefore done with Blender, Python and the project's own tools (`Docs/VEHICLE_PIPELINE.md`): CC-licensed reference
photos, a perspective fit on the wheel centres and ground contacts, measured profile points scaled to published
dimensions, lofted subdivision surfaces in Blender, and comparison sheets.

## Capabilities actually used

| REA command | Used for | Result |
|---|---|---|
| `inspect-artifact` | inventory of our release APK (`~/Downloads/BharatBusSimulator.apk`, 21 Dec) | **worked**: 1,421 file entries with hashes; size breakdown `production/qa/evidence/rea-audit_2026-12-22/apk_size_breakdown.txt` (assets/bin/Data 427 MB stored of 452 MB). Baseline for the vehicle fleet's APK size impact |
| `inspect-android-package` | decoded manifest (permissions) of the same APK | **unavailable**: needs a caller-supplied jadx-headless-mcp 0.7.1 JAR (`REA_JADX_MCP_JAR`), which REA does not download. Not installed (an external download needs the user's approval). The offline check stays `aapt dump permissions` (project rule 1) |

Possibly useful later: `capture-adb-screen`, `inspect-adb-display` and `inspect-adb-package` for the Android device test
(deferred by the user); `compare-web-screenshots` compares two PNG artifacts but is not a silhouette or similarity metric.

## Not used, deliberately

REA must not be used to extract models, textures or data from other games' packages (for example BUSSID): project rule 4
and the user's own brief (§16) forbid it.
