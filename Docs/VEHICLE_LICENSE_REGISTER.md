# Vehicle Licence Register

Every third-party vehicle source looked at for traffic, with its licence status. A model is used only when its licence
is verified for a commercial, offline, closed-source game. Statuses: **VERIFIED_CC0**, **VERIFIED_CC_BY**,
**OTHER_COMMERCIAL_PERMISSION**, **REQUIRES_PERMISSION**, **UNVERIFIED**, **NOT_FOUND**, plus **CODE_ONLY_REFERENCE**
for code that may only inform the design.

Brand note: no vehicle in the game carries a manufacturer name, badge, logo or official livery (project rule 4). Where
the fleet calls for an "Alto-class" car or a "premium rear-engine coach", the model is an original or a CC0 vehicle of
that class, never a claimed licensed replica.

Last checked: 2026-12-19. Sources read through the public GitHub API and the providers' own catalogues; nothing was
fetched by bypassing an access control.

## In use

| Asset | Source | Author | Licence | Evidence | Status |
|---|---|---|---|---|---|
| 16 vehicles: hatchback, SUV, estate car, off-road 4×4, pickup truck, kei van, delivery van, yellow taxi, sport motorcycle, cruiser motorcycle, motor scooter, dump truck, cement mixer, fuel truck, city bus, ambulance (all version 1, LOD1 + LOD2 files) | https://tevy.dev/models/&lt;slug&gt; (site code: https://github.com/iruizsalinas/tevy) | iruizsalinas (tevy) | CC0 1.0 | per-model `"license": "CC0-1.0"` in tevy's catalogue; `asset.copyright: "CC0 1.0, https://tevy.dev"` inside every GLB; repository LICENSE: "The 3D models in site/public/models are released under CC0 1.0". sha256 of every file verified against tevy's index (`ThirdParty/tevy/<slug>/source.json`) | **VERIFIED_CC0**. Provenance (hand-made, procedural or AI-assisted) is not stated by tevy: recorded as unverified provenance; the CC0 dedication is the rights holder's statement |
| Converted traffic vehicles (`Assets/BharatBus/Art/Traffic/Living`) | made from the tevy files by `Tools/Blender/convert_tevy_traffic.py` | this project | CC0 inputs, project-owned changes (palette materials, lamps, indicators, riders, LODs) | — | project-owned derivative of CC0 |
| Earlier procedural traffic (`Art/Traffic/Traffic_*.prefab`, P2-01) | `Tools/Blender/build_traffic_vehicles.py` | this project | project-owned | — | project-owned (no longer spawned) |

## Looked at, not used

| Source | Licence | Finding | Status |
|---|---|---|---|
| https://github.com/mintdotgg/free-3d-models (catalogue of 646 road vehicles) | CC0 1.0 (repository) | README: "Mint's own models in this catalog are AI-generated" (Mint AI 3D Modeler), the featured Kenney cars excepted. Every vehicle is one mesh with one material (wheels cannot rotate), sizes are normalised (not metres), ~19–20k triangles, no LODs, no per-model author field | **UNVERIFIED** provenance (AI-generated; rights in AI output uncertain); not used |
| https://github.com/RoadwayVR/IndianAssets (`IndianCars/`: IndianBus1, IndianCarWhite, IndianWhiteCar2, IndianVanBlue, Tuk-Tuk Yellow) | README: "distributed under CC-BY License" | no CC-BY version, no LICENSE file, no statement of who made the models or how; each is a 3.2–4.8 MB FBX with a single 3 MB `texture_0.png` (typical of scanned or generated meshes); wheel separation not yet checked | **UNVERIFIED**; not imported. To use: confirm the CC-BY version and authorship with the authors, keep their attribution and paper citations |
| https://github.com/maajor/OSMTrafficSim | GPL-3.0 | Unity 2023.1 + Entities 1.0 (ECS), Houdini tool chain; BVH neighbour search, OSM road graph | **CODE_ONLY_REFERENCE**: GPL code cannot go into a closed-source paid game; ideas only, no code copied |
| https://github.com/hexnniliuum/RoadSimulation | MIT | Unity 6.3 project, right-hand traffic, procedural grid roads; kinematic agents, safe following with look-ahead, junction conflict maps, roundabouts | code may be adapted with the MIT notice; step 1 copied no code (the existing TrafficVehicle was extended). Kept as a reference for junctions (step 2) |

## Tools used at build time only (nothing shipped)

| Tool | Licence | Use |
|---|---|---|
| Blender 5.2 (glTF importer with meshopt decoding) | GPL (tool output is not covered) | conversion |
| Binomial basis_universal `basisu` 2.50 (Homebrew) | Apache-2.0 | decodes tevy's KTX2 textures to PNG |
