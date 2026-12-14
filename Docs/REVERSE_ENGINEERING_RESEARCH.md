# Reverse-Engineering and Reference-Game Research

**Date:** 2026-12-14.

**Purpose:** understand *why* the best driving and bus simulators look convincing, and which of those techniques can be
**independently recreated** in Unity 6000.0 URP on Android.

**Legal boundary:** no proprietary code, assets, shaders, maps or audio are extracted, decompiled or reused. No DRM,
authentication or anti-cheat is touched.

**Evidence labels**
- **CONFIRMED** — stated by the developer or by official documentation, with a source link.
- **OBSERVED** — seen in public screenshots, trailers or store listings; describes appearance only.
- **INFERRED** — a reasoned guess from indirect evidence; never treated as fact.

## 1. The supplied reverse-engineering repository: REA

| Item | Finding |
|---|---|
| What it is | `morluto/rea` "Reverse Engineer Anything", local copy at `/Users/vishal/Documents/All Documents/REA`, commit `b83b9ca` (2026-10-17), MIT. An MCP server and CLI that drives binary and application analysis tools |
| Capabilities (from its README and docs) | Native disassembly and decompilation (Ghidra, Hopper, IDA, rizin, objdump); Android APK manifests, classes and decompiled Java (JADX, Apktool); adb device access (logcat, dumpsys, `screencap`, files); .NET metadata and CIL; Go, Rust, WASM, EVM, Flutter metadata; packet captures; browser and Electron observation; SQLite; firmware |
| Rendering, shaders, textures, meshes, GPU profiling | **None.** No graphics capture, no shader or material inspection, no frame analysis |
| Unity games | Detects `libunity.so` by name only. Its .NET guide says it does **not decode IL2CPP**, the backend Unity mobile games use |
| Licence and policy | MIT. Its `DISCLAIMER.md` excludes "copying proprietary software or reproducing its protected code and assets" and "circumventing … anti-cheat" |
| **Legitimate use here** | Only on **our own** build and devices: APK manifest and permission audit, logcat, screen capture, device file inspection. `Tools/Android/device_validation.sh` already does these with plain adb and aapt |
| Not used for | Unpacking third-party games' assets, shaders or code. That is excluded by both REA's licence terms and this project's rules |
| Installed or executed? | **No.** It was read only. Running its `npm` setup would add a Node toolchain and an MCP server for no graphics benefit |

**Conclusion:** REA contributes no graphics capability. The useful "reverse engineering" is visual and technical
analysis of public material (§2–4), plus our own measurement tools (Unity profiler counters, Frame Debugger, Android
GPU Inspector or Snapdragon Profiler on a device).

## 2. Reference games

| Game | Engine | What the public material shows |
|---|---|---|
| **Bus Simulator Indonesia** (Maleo, mobile) | **INFERRED Unity:** the `.bussidmod` file analysed in B5 serialises .NET types from `Assembly-CSharp`, Unity's default script assembly. Its mod textures are KTX ETC1 (observed in our read-only decode) | **CONFIRMED** (store and update notes): v4.0 was a major graphics-quality update with dirt and washing, damage and repair, and new cities; 4.0.2 fixed tree-shadow and skybox issues; 4.3.2 added a 60 FPS option [1][2][3]. **OBSERVED:** dense, colourful liveries; strong vehicle focus; simple environments |
| **Bus Simulator: Ultimate** (Zuuks, mobile) | Not confirmed by any source found | **CONFIRMED:** Low/Medium/High/Ultra quality presets in Settings [4]. **OBSERVED** (user reviews): heat and battery drain complaints; mixed views on lighting ("flat") and textures [5] |
| **Euro / American Truck Simulator** (SCS, PC) | **CONFIRMED:** in-house Prism3D [6] | **CONFIRMED** (SCS blog): v1.40 lighting relies on the renderer (HDR) instead of baking subtle shadows into models [7]; per-weather lighting presets change scene illumination and reflectivity [8]; rain adds road reflections [7]; parallax interiors fake lit rooms behind building windows, adapted to time of day [9] |
| **Forza Horizon 4** (Playground, PC/console) | ForzaTech | **CONFIRMED:** parallax interior mapping, used because modelled interiors "would exceed our budgets", faded out for small windows and shallow angles [10] |

## 3. What makes them look realistic

Ranked by contribution to the overall impression; these are analysis judgements, labelled as such.

1. **Lighting that changes with weather and time.** Per-condition presets for sun, ambient, fog and reflectivity
   (CONFIRMED for ETS2). It is the single biggest mood lever, and cheap: these are parameter sets, not new passes.
2. **Atmospheric depth.** Distance haze and fog that tints distant terrain toward the sky colour (OBSERVED in every
   reference). Our audit F5: almost absent.
3. **Wet surfaces.** Darker albedo, higher smoothness and reflections of lights on the road in rain (CONFIRMED for
   ETS2). On mobile, a smoothness-and-darkening shader change plus a probe or planar-free trick is enough.
4. **Believable buildings at speed.** Window depth and interiors (parallax interior mapping, CONFIRMED for ETS2 and
   FH4), facade variation, rooftop clutter. Our audit F3: flat boxes.
5. **Vehicle material quality.** Clearcoat-looking paint, glass reflections and dirt layers. BUSSID's dirt and wash
   system is CONFIRMED.
6. **Silhouette-rich vegetation** with species variety and good distant LODs or impostors. Our audit F6: monoculture
   plus LOD artifacts.
7. **Road-edge detail.** Shoulders, kerbs, barriers, wear: OBSERVED in the PC references, weaker in the mobile ones.

## 4. Technique suitability for Unity 6000.0 URP on Android

| Technique | Used by | Suitable on mobile? | Notes and cost |
|---|---|---|---|
| Per-time and per-weather lighting presets (sun, ambient, fog, smoothness, LUT) | ETS2 (C) | **Yes: best value** | Data only; cost ≈ 0 ms |
| Exponential or height fog, aerial perspective | all (O) | **Yes** | URP fog is per-vertex/pixel and nearly free; enables shorter draw distances (a saving) |
| Colour-grading LUT per time of day | common | **Yes** | One LUT pass already in the post stack |
| Wet-road shader (darken + smoothness + normal ripple) | ETS2 (C) | **Yes** | Small ALU cost on road materials only |
| Parallax interior mapping on windows | ETS2, FH4 (C) | **Yes, near the road and on High/Medium only** | One shader on a facade window mask. Fades out with distance and at shallow angles as FH4 does |
| Texture arrays / atlases, SRP Batcher | — | **Yes** (already used) | Unity docs: SRP Batcher cuts CPU setup per draw [11] |
| GPU-instanced vegetation with impostors | — | **Yes** (ForestRenderer exists) | Fix the LOD1 artifacts; add impostor cards |
| Reflection probes by zone (baked, low res) | — | **Yes** | Memory ≈ 0.5–1 MB each at 128 px |
| Baked or vertex AO on buildings | — | **Yes** | Removes the need for SSAO on mobile |
| Dynamic resolution | — | **Vulkan only** on Android (Unity docs) [12] | Need a GLES3 fallback (fixed render scale); not combined with STP |
| SSAO, soft shadows, 4 cascades | Ultra today | **Too expensive for Low and Medium** | Unity guidance: reduce soft-shadow quality and shadow casters on low-end mobile [11][13] |
| Screen-space reflections, volumetric fog, real-time GI | PC refs | **No** | GPU cost and bandwidth beyond mobile budgets |
| Planar reflections for wet roads | — | **No** | A second scene render; use probes and fake specular instead |
| Mesh LOD (Unity 6.2+) | — | **Not available** in 6000.0 | Use LODGroups and decimated meshes |

## 5. Greatest visual benefit per millisecond (ranked)

1. **Atmosphere:** fog, aerial haze and LUT per time of day. ≈ 0 ms, and it also enables draw-distance savings.
2. **Wiring in and finishing the existing `DayNightWeather`** (sun, ambient, skybox, fog, wet roads). Currently absent
   from the build scene (audit).
3. **Terrain shading:** slope and altitude blend, macro variation. Small ALU cost; replaces "mud".
4. **Shadow rebalance:** fewer cascades and casters, used where the camera is. Saves milliseconds, then reinvested in
   items 1–3.
5. **Building facades:** window parallax plus rooftop and chajja kit. Medium cost, limited to near distances.
6. **Vegetation:** impostors and species mix. Fixes the Low artifacts; neutral cost.
7. **Bus finish:** zone reflection probes and dirt layer. Small cost.

## Sources

1. [Bus Simulator Indonesia 4.0.2 release notes (APKMirror)](https://apkmirror.com/apk/maleo/bus-simulator-indonesia/bus-simulator-indonesia-4-0-2-release)
2. [Bus Simulator Indonesia 4.3.2 release (APKMirror)](https://apkmirror.com/apk/maleo/bus-simulator-indonesia/bus-simulator-indonesia-4-3-2-release)
3. [BUSSID major update — Google Play event](https://play.google.com/store/apps/eventdetails/4828570153181950970)
4. [Bus Simulator Ultimate — quality setting Q&A (AppGamer)](https://www.appgamer.com/bus-simulator-ultimate/answers/25344-how-do-i-get-a-higher-quality)
5. [Bus Simulator : Ultimate — App Store listing and reviews](https://apps.apple.com/us/app/-/id1461749632)
6. [Prism3D — SCS Software technology](https://scssoft.com/technology)
7. [SCS blog: Under the hood — new lighting system (2021)](https://blog.scssoft.com/2021/03/under-hood-new-lighting-system.html)
8. [SCS blog archive 2014 (weather lighting presets)](https://blog.scssoft.com/2014)
9. [SCS blog: Under the hood — parallax interiors (2025)](https://blog.scssoft.com/2025/02/under-hood-parallax-interiors.html)
10. [Game Developer: Playground Games shader development (parallax interiors)](https://www.gamedeveloper.com/design/game-tech-deep-dive-a-window-into-playground-games-latest-shader-development)
11. [Unity Manual: Configure for better performance in URP](https://docs.unity3d.com/Manual/urp/configure-for-better-performance.html)
12. [Unity Manual: Introduction to Dynamic Resolution](https://docs.unity3d.com/Manual/DynamicResolution-introduction.html)
13. [Unity: Mobile game optimization tips, part 2](https://unity.com/how-to/mobile-game-optimization-tips-part-2)
14. [UDK: Interior mapping (technique origin, J. van Dongen)](https://docs.unrealengine.com/udk/Three/DevelopmentKitGemsInteriorMapping.html)

Unity documentation pages cited are for 6.2–6.4. Behaviour must be re-checked against 6000.0 before relying on it (see
`Docs/engine-reference/unity/VERSION.md`).
