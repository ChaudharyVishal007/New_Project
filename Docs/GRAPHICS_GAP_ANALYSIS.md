# Graphics Gap Analysis

**Sources:**
- current state: `Docs/GRAPHICS_CURRENT_STATE_AUDIT.md` and `Docs/GRAPHICS_AUDIT.md` (Editor baseline 2026-12-14);
- reference techniques: `Docs/REVERSE_ENGINEERING_RESEARCH.md`.

**Scales**, all 1–3:

| Dimension | 1 | 3 |
|---|---|---|
| **Vis** (visual impact) | small | large |
| **GPU** cost | negligible | high |
| **CPU** cost | negligible | high |
| **Mem** (RAM, VRAM, APK) | negligible | high |
| **Diff** (difficulty) | easy | hard |
| **Risk** to existing systems | low | high |

**Value** = Vis × 3 − (GPU + CPU + Mem) − Diff − Risk; higher is better. A negative cost means a **saving**.

| # | Gap (today → target) | Technique | Vis | GPU | CPU | Mem | Diff | Risk | Value |
|---|---|---|---|---|---|---|---|---|---|
| G1 | No day/night or weather in the build (system exists, not in the scene) → morning, midday, golden hour, sunset, night, rain, mist | wire `DayNightWeather`; add per-condition presets (sun, ambient, fog, LUT, wetness) | 3 | 1 | 1 | 1 | 1 | 2 | **3** |
| G2 | Almost no aerial perspective (fog 0.00012, far clip 15 km) → layered haze, depth | fog per condition; far-clip and cull distances per profile | 3 | 0 | −1 | 0 | 1 | 1 | **8** |
| G3 | Ultra/High shadow cost (4 cascades, 350 m, soft, 2,539 building casters) → shadows where the camera is | 2 cascades ≤ 150 m on High; building LOD1+ casters off | 1 | −2 | −2 | 0 | 1 | 1 | **5** |
| G4 | 5,545 meshes with Read/Write on (CPU copy of all vertices) → non-readable except where code needs it | importer and serialised-mesh flag; prebaked collision meshes | 0 | 0 | 0 | −3 | 2 | 2 | **−1** (pure saving: ranked by memory, see roadmap) |
| G5 | Terrain reads as mud → slope and altitude blending, macro variation, rock cuttings | terrain material/shader variant, splat regeneration | 3 | 1 | 0 | 1 | 2 | 2 | **3** |
| G6 | Flat buildings → chajjas, parapets, tanks, shutters, window depth | facade kit v2; parallax interior windows (near only) | 3 | 2 | 1 | 1 | 3 | 2 | **0** |
| G7 | Tree monoculture and LOD1 "sticks" on Low → species mix, impostors | ForestRenderer data and impostor cards | 2 | 0 | 0 | 1 | 2 | 1 | **2** |
| G8 | Hard road edges → shoulders, drains, barriers, asphalt wear | road material v2; edge meshes from road geometry | 3 | 1 | 1 | 1 | 3 | 2 | **1** |
| G9 | Generic reflections (2 probes) → zone probes for bus paint and glass, wet roads | 8–12 baked low-res probes | 2 | 0 | 0 | 1 | 1 | 1 | **3** |
| G10 | No wet roads → rain darkening, smoothness, ripples, headlight glints | road-material keyword driven by `DayNightWeather.wet` | 3 | 1 | 0 | 0 | 1 | 1 | **6** |
| G11 | Bus finish: stock Lit paint and glass → clearcoat look, dirt and grime by weather | bus material params, a dirt mask | 2 | 0 | 0 | 0 | 1 | 1 | **4** |
| G12 | Cockpit and cabin: B2 materials, no night interior light | emissive instrument glow, interior light at night | 2 | 0 | 0 | 0 | 1 | 1 | **4** |
| G13 | Road meshes 3.5 M triangles, meshes 72 % of the APK → resampled roads, compressed meshes | chord-error resampling (M0b rule), mesh compression | 0 | −2 | −1 | −3 | 3 | 3 | **0** (saving, high risk) |
| G14 | No ground cover → near-road grass and shrubs (instanced, profile-scaled) | instanced cards, alpha-clip, overdraw-checked | 2 | 2 | 1 | 1 | 2 | 1 | **−1** |
| G15 | No traffic in the build (system exists, not in the scene) | wire `TrafficSpawner`; LOD'd traffic materials | 2 | 1 | 2 | 1 | 2 | 2 | **−2** (gameplay milestone, not graphics) |

## Reading the table

- **Do first** (highest value, low risk, mostly data): G2 atmosphere, G10 wet roads (needs G1), G3 shadow rebalance,
  G1 time and weather presets.
- **Memory savings** (G4, G13) are not scored for looks but are required to stay inside the Android budget. G4 goes
  early because it is low-risk if checked carefully. G13 goes late because the road meshes are tied to the M0b
  drivability work (ledges = 0).
- **Big art work** (G5, G6, G8, G7) follows once the lighting frame is right. Lighting changes how every material
  reads, so tuning materials first would mean tuning them twice.
- **G15 traffic** is gameplay-scope; it is tracked here because it adds draw calls when it lands.
