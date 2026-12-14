# Graphics Audit — baseline 2026-12-14

**Scope:** the build scene `HP_Kangra` as it is today (B5 state), audited before any graphics change.

**Evidence:** `production/qa/evidence/baseline_2026-12-14/`:
- `graphics_inventory.txt`: settings and assets, from `Tools/Audit/GraphicsAudit.cs`.
- `baseline_editor.csv`: 8 route points × 4 profiles, from `Tools/Audit/GraphicsBaseline.cs`.
- Ultra and Low captures from a fixed chase camera at each point, plus `contact_ultra_vs_low.png`.

**All measurements are Unity Editor measurements** (MacBook Pro M1, Metal, Play Mode). **No Android device was
available; nothing here is a phone measurement.**

## 1. Rendering configuration

| Item | Found | Assessment |
|---|---|---|
| Pipeline | One URP asset `URP_Kangra`, Forward, shared by all 6 Unity quality levels; `MobileQuality` rewrites it at runtime for Low/Medium/High/Ultra | sound design (one asset, runtime profiles); the 6 quality levels are unused |
| Editor profile (Ultra) | renderScale 1, MSAA 4×, HDR, 4096 shadow map, 350 m, 4 cascades, soft shadows, SSAO, additional lights per-pixel ×4 with shadows | desktop-class; not a phone profile |
| Post-processing | one global Volume: Tonemapping, Bloom, ColorAdjustments, WhiteBalance, Vignette | adequate; no LUT-based grade |
| SRP Batcher | on | good |
| Materials | 24 unique scene materials, **23 are stock URP Lit**; 59 materials in the build; no Shader Graph or custom shaders | cheap but visually flat: no detail maps, vertex-colour wear or decals |
| Lighting | 1 realtime directional sun + 2 bus headlight spots; **no lightmaps, no baked GI**, ambient from the skybox, 2 reflection probes (stations only) | everything else reflects the sky probe: metal and glass look generic |
| Fog | Exponential, density 0.00012, camera far 15 km | **almost no aerial perspective**: distant hills lack depth and scale |
| Terrain | 2 terrains (Kangra 11.3 × 16.6 km, heightmap 4097; scenery 41 × 46 km, 2049); URP Terrain/Lit; **4 layers each, 1024 px textures**, one 2048 splat map; no detail or grass; instanced | the largest visible surface uses 4 low-res layers: muddy browns, no slope or altitude variation |
| Vegetation | `ForestRenderer`: GPU-instanced, chunked, pre-shuffled; LOD0 ≤ 140 m, LOD1 ≤ 700 m, max 2.2 km, shadows ≤ 90 m; 6 tree meshes | right architecture; **one conifer look everywhere**; LOD1 reads as dark "sticks" on Low |
| Android player | Vulkan + GLES3, IL2CPP ARM64, minSdk 26, MT rendering on, ASTC 6×6 overrides | correct |

## 2. Content

| Category | Renderers | Triangles (all LODs) | Shadow casters | Notes |
|---|---|---|---|---|
| Roads (`OSM/Roads`) | 419 | 3.51 M | 0 | conformed to terrain (M0b); dense meshes |
| Buildings | 4,804 | 2.54 M | 2,539 | extruded footprints, facade atlas, 2,266 LODGroups |
| Road props | 156 | 1.05 M | 156 | merged per chunk |
| Bus | 30 | 0.17 M | 14 | B5 body, 3 LODs |
| Stations | 42 | 4 k | 40 | |

**Build assets**

| Asset type | Count | Size | Notes |
|---|---|---|---|
| Textures | 57 | ≈ 41 MB estimated Android GPU memory | ASTC 6×6. The largest are 2048 px atlases for bus, facades, road props, and the 2k sky HDR |
| Meshes | 5,572 | 7.8 M triangles, 1.15 GB in Editor memory | **5,545 have Read/Write enabled** |
| Collision meshes (`*_col`) | 143 | 104 MB | |
| MeshColliders | 2,750 | — | |

**APK** (last build report): user assets 534 MB uncompressed.
- **Meshes 385 MB (72 %)**, textures 88 MB (16.5 %), other 56 MB.
- Largest single files: the two terrains (54 MB and 34 MB), `forest.bytes` (8 MB), road chunks up to 6.5 MB each.
- APK on disk: 472 MB.

## 3. Performance baseline (Editor, fixed chase camera, averages over 90 frames)

| Profile | Frame ms | CPU main ms | CPU render ms | Batches | SetPass | Draw calls | Triangles | Shadow casters |
|---|---|---|---|---|---|---|---|---|
| Low | 6.0–15.4 (avg 9) | 2.3–7.4 | 1.6–3.0 | 428–566 | 37–40 | 497–761 | 0.85–1.64 M | 29–91 |
| Medium | 6.4–11.3 (8) | 2.8–5.1 | 2.1–3.6 | 582–838 | 58–63 | 659–1,218 | 1.05–2.47 M | 62–180 |
| High | 7.1–10.0 (9) | 3.4–5.6 | 2.4–4.1 | 756–1,012 | 57–65 | 836–1,914 | 1.36–3.35 M | 68–185 |
| Ultra | 11.1–25.7 (18) | 6.8–21.1 | 5.0–10.8 | 2,003–3,196 | 90–108 | 2,209–8,380 | 4.68–14.28 M | 130–387 |

The heaviest points are the dense town sections at 150 m (ISBT), 2,000 m, 5,000 m and 8,000 m. Editor memory
counters (2.1 GB mesh, 0.6 GB texture) include Editor-owned data and **say nothing about device RAM**.

## 4. Findings, ranked (visual impact × cost × risk)

| # | Finding | Evidence | Impact |
|---|---|---|---|
| F1 | **Meshes dominate APK size and RAM.** Read/Write on 5,545 meshes keeps a CPU copy of every vertex; roads alone are 3.5 M triangles; separate `_col` collision meshes add 104 MB | inventory, build report | Android RAM and APK size; no visual cost to fix |
| F2 | **Ultra costs 3–9× Low for little visible gain.** 4 cascades × 350 m shadows, lodBias 2, full forest | CSV + contact sheet | wasted headroom: the budget should go to materials and atmosphere instead |
| F3 | **Flat buildings.** Pastel boxes, decal windows; no chajjas (sunshades), parapets, rooftop water tanks, sloped tin/slate roofs, ground-floor shop shutters or signage | captures 5,000, 12,400, 17,900 m | the strongest "not Himachal" signal in town sections |
| F4 | **Terrain reads as mud.** 4 layers at 1024 px, wide dark-brown bands along every road, uniform grass, vertical stripe-textured road cuttings; no slope or altitude blending, no ground cover | captures 150, 5,000 m | the largest surface on screen |
| F5 | **No aerial perspective.** Fog 0.00012 with a 15 km far plane: ridges at 5 km look as crisp as the road | all captures | cheap fix, large realism gain, and it allows shorter draw distances |
| F6 | **Monoculture forest; tree LOD1 artifacts on Low.** One conifer type everywhere, including 700 m Kangra town; distant trees render as dark sticks | 150 m and 17,900 m Low | visible on the cheapest profile, which most phones will use |
| F7 | **Roads lack edges.** Good asphalt and markings, but no shoulders, kerbs, drains, retaining-wall faces or crash-barrier variety; hard asphalt-to-dirt edge | all captures | mountain-road identity |
| F8 | **Generic reflections.** Only 2 station probes; glass and metal (bus, shop shutters) reflect the sky everywhere | inventory | medium; bus finish |
| F9 | **Lighting is realtime only.** No baked AO or GI; shadows are the only depth cue, and Low has neither SSAO nor cascades | Low captures | baked or vertex AO for buildings is cheap on mobile |
| F10 | **6 unused Unity quality levels** next to `MobileQuality`'s 4 profiles | inventory | confusing; low risk |

**Kept as good:**
- the instanced forest architecture;
- SRP Batcher and shared atlases (only 24 scene materials);
- ASTC texture overrides;
- the LODGroups on buildings;
- the B5 bus;
- one URP asset with runtime profiles.

## 5. Not assessed

- Any Android frame time, GPU time, RAM, thermals or loading time: no device was connected.
- GPU frame time in the Editor: the counter is not reported on Metal Play Mode, so only CPU counters were captured.
- Night, rain and fog visuals, and their cost: the baseline captured the default clear day (09:00) only.
- Overdraw: no tool run yet. It matters most for foliage and rain particles; Phase 4/6 should measure it.
