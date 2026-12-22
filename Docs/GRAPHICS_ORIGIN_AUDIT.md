# How the Current Graphics Were Made

2026-12-22. Read from the project's files and measured in the open Unity Editor and Blender 5.2. Nothing was measured on a phone.
No asset was changed for this audit. Evidence: `production/qa/evidence/graphics-origin-audit_2026-12-22/`
(`wireframe_sheet.png` and five wireframes). Counting tool: `Tools/Audit/GraphicsInventory.cs`.

## 1. Short answer

- Blender is used, but almost entirely **by Python scripts** (`bpy`), run without its window. Nobody has sculpted or modelled by hand.
- The world (roads, buildings, stations, trees, terrain) is **not made in Blender**. Unity editor scripts in C# generate it from map data.
- 11 of the 12 vehicle types in traffic are **downloaded** CC0 models. Only the new Alto-class car is our own.
- Only **one** vehicle, the Alto-class car, was reconstructed from measured photos and has an editable `.blend`.

## 2. Vehicles

| Vehicle | Made how | Triangles LOD0/1/2 | .blend | Script or source |
|---|---|---|---|---|
| Alto-class (`HatchSmallA`) | own; photo-measured side profile, lofted cage, subdivision, polygon cuts | 13,902 / 3,948 / 666 | yes | `Tools/Blender/vehicle_car.py`, `vehicle_kit.py`, `Tools/Vehicles/specs/hatch_small_a.json` |
| HRTC coach (player) | own; Python-built, bevels, booleans, baked colour, AO and grime; published 12 m coach dimensions; reference photos studied | 164,666 for all active bus renderers, LODs and interior included | no | `Tools/Blender/build_hrtc_volvo.py`, `hrtc_interior.py`, `hrtc_livery_9600.py` |
| 16 traffic vehicles (11 spawned) | **downloaded**, tevy CC0, converted | 3,196-7,918 LOD0 | no (source `.glb` kept) | `ThirdParty/tevy/`, `Tools/Blender/convert_tevy_traffic.py` |
| Hill midi and hill ordinary buses (playable) | own; Python boxes and bevels; approximate class dimensions | not counted here | no | `Tools/Blender/build_hill_buses.py` |
| 7 first traffic vehicles | own; boxes with guessed shapes; **retired** | 1,752-2,360 | no | `Tools/Blender/build_traffic_vehicles.py` |
| 10 more fleet specs (SUVs, sedan, coaches, truck, two-wheelers) | drafts, **not in the game** | - | no | `Tools/Vehicles/specs/` |

Real geometry or texture?

| Part | Alto-class | HRTC coach | Downloaded cars |
|---|---|---|---|
| Lamps | geometry: recessed bowl, bulb, lens | separate lamp meshes | thin lamp mesh coloured by palette |
| Windows | cut polygons with glass | separate glass | coloured faces |
| Doors | cut lines, not opening | front door opens | almost none |
| Bumpers and grille | geometry | geometry | grille is a flat colour area |

**Dimensions:** the Alto's come from two agreeing car websites, not from the maker, and its track width is approximate. The coach follows
published coach data. The downloaded cars follow no Indian model.

**Blueprints:** no manufacturer blueprint was used for any vehicle.

### Why vehicles do not look like Indian cars

1. 11 of 12 traffic types are stylised Western designs: a US pickup and taxi, a European city bus, a mining-style dump truck.
2. Their bodies are 1,678-2,335 triangles with no UV detail or normal maps (`wire_tevy_suv.png`).
3. Our first own cars were boxes with guessed proportions (`wire_first_hatchback.png`).
4. Before the Alto, no car was measured. The guessed Alto's outline overlapped the real one by 0.892. The measured v6 reached 0.975.
   v7 and v8 have not been re-scored.
5. Rules exclude badges and model names, so recognition depends on shape alone.

## 3. Environment

| Item | How | Data | Quality limit |
|---|---|---|---|
| Mountains, terrain | Unity terrain, 4097 and 2049 heightmaps | Copernicus 30 m elevation | 30 m source detail; only 4 ground layers |
| Roads | Unity C# meshes (`OSMImporter.cs`, `RoadDressing.cs`) | OpenStreetMap lines; most widths estimated | hard shoulder edges, one asphalt look |
| Houses, shops | Unity C# extruded footprints (`KangraBuildingGenerator.cs`) | Microsoft and OSM outlines | boxes with one painted facade atlas; heights mostly guessed |
| Himachali houses | **no dedicated model** (some get pitched sheet roofs) | - | no slate roofs, timber or verandas |
| Dhabas | **missing** (generic shop fronts only) | - | - |
| Temples | **missing**: nothing models the 69 mapped places of worship | OSM has them | drawn as ordinary buildings if they have an outline |
| Stadium and landmarks | **missing**: not modelled | OSM has 3 stadiums | - |
| Bus stands | Unity C# (`StationDressing.cs`, `StationRetaining.cs`) | real outlines | layout and signs approximate |
| Bridges | Unity C#: deck, rail, piers | OSM | generic |
| Tunnels | **missing**: skipped by the importer | - | - |
| Trees | Unity C# meshes, 4 species, impostors (`ForestSpecies.cs`, `ForestRenderer.cs`) | placement by height and slope | simple leaf cards |
| Rivers and water | **missing in 3D**; shown only on the navigation map | OSM | dry valleys |
| People | Blender Python boxes, 572-660 triangles (`build_people.py`) | - | block figures (`wire_person.png`) |

## 4. Rendering

| Feature | State |
|---|---|
| URP | URP 17 Forward; 107 of 120 materials use standard URP Lit; one custom shader (windscreen rain) |
| PBR textures | Poly Haven CC0 on terrain, asphalt, walls; 114 textures, **11 normal maps** |
| Metallic and roughness | yes, 29 materials metallic; traffic paint became metallic only in the uncommitted v8 work |
| Vehicle paint | simplified: one metallic layer, **no clear coat, no normal map** |
| Glass | transparent, no refraction |
| Reflections | sky plus 11 baked probes at low resolution; **no screen-space reflections** |
| Global illumination | **missing**: 0 lightmaps, 0 light probes; flat sky ambient |
| Ambient occlusion | screen-space on Ultra only; baked into the coach |
| Shadows | sun only; 60 m (Low) to 220 m (Ultra) |
| Night lighting | headlight spots and emissive lamps; no street or window light sources |
| Weather | rain, mist, wet roads (gloss change), windscreen drops, wipers |
| Post-processing | tonemapping, bloom, colour, white balance, vignette |
| Anti-aliasing | FXAA on Low and Medium; MSAA 2x High, 4x Ultra |
| LODs | traffic 3, buildings 3, trees with impostors, coach 3 |

## 5. Blender use

| Capability | Used? |
|---|---|
| Python geometry, bevels, mirroring, decimation, FBX export | yes, everywhere |
| Subdivision with creases, weighted normals | yes, new vehicle pipeline only |
| Booleans, texture baking | yes, HRTC coach only |
| Bezier or NURBS surfaces, sculpting, retopology | no |
| High-poly to low-poly normal map baking | **no** |
| UV unwrapping | basic; traffic vehicles use palette cells, not real unwraps |
| Cycles review renders | yes, Alto v4 to v8 |
| Side-by-side photo comparison and correction | yes, Alto only |

12 of 97 commits since 2026-12-14 touch the Blender scripts. Why not more: a script that builds a shape from numbers is repeatable and
testable, and suits an AI agent, but it does not give the surface judgement of a skilled artist. Time also went to systems and
world building first, and the photo-measured method started only today.

## 6. Root causes, in order of effect

| Cause | Verdict | Evidence |
|---|---|---|
| Basic procedural geometry | **main cause** | block people, box houses, first cars |
| Wrong vehicle designs | **main cause** | 11 of 12 traffic types are Western |
| Missing content | **main cause** | no water, temples, stadium, dhabas, tunnels |
| Lack of surface detail | **main cause** | 11 normal maps in the whole game; palette-coloured traffic |
| No baked or indirect light | **strong** | 0 lightmaps, 0 light probes |
| Simple materials | strong | no clear coat; traffic paint non-metallic until v8 |
| Limits of scripted modelling | strong | v8 still has notes: bonnet line, pillar reflections, basic interior |
| References | strong for all but the Alto and coach | no photo set used for other vehicles in the game |
| Optimisation and LODs | small so far | even LOD0 cars are simple |
| Hardware | **unknown** | never measured on a phone |

## 7. Inventory

| Asset category | Creation method | Technology | Path | Limitation | Recommended improvement |
|---|---|---|---|---|---|
| Alto-class car | measured script | Blender Python | `Art/Traffic/Living/Traffic_HatchSmallA.fbx` | basic interior | normal-map bake, clear coat |
| Other traffic | downloaded CC0 | Blender conversion | `Art/Traffic/Living/` | Western, faceted | replace one by one with measured Indian types |
| HRTC coach | script | Blender Python, bakes | `Art/Bus/HRTC_Volvo.fbx` | no `.blend`; front not the approved 9600 style | bring in the approved front and rear |
| People | script | Blender Python | `Art/People/` | boxes | new rigged characters |
| Buildings | generated | Unity C# | `Generated/Kangra/` | extruded boxes | kit of Himachali houses, shops, dhabas near the route |
| Roads | generated | Unity C# | `Generated/Kangra/` | hard edges | the road-edge work already planned |
| Terrain | generated | Unity terrain | `Generated/World/` | 30 m detail | near-road rocks and cut slopes |
| Trees | generated | Unity C# | `Generated/World/Trees/` | simple cards | better close-up models |
| Bus stands | generated | Unity C# | `Generated/Kangra/` | approximate | photo-based rebuild |
| Water, temples, stadium, tunnels | none | - | - | missing | build from OSM positions |

| Total | Value |
|---|---|
| Editable `.blend` files | **1** (plus Blender's automatic backup) |
| Blender Python scripts | 16 files, about 5,200 lines |
| Imported model files (FBX) | 31: 16 from downloads, 15 our own |
| Unity-generated mesh files for the world | 5,539 files in `Generated/Kangra` |
| Vehicle models | 17 traffic (12 spawned), 3 playable buses, 7 retired |
| Textures / materials | 114 / 120 |
| Scene draw cost, Editor | Low 0.74-1.45 M triangles, 379-511 batches (2026-12-19); Ultra close-up test today 9.9 M triangles, 2,884 batches |
| APK | 452 MB (2026-12-21). Last build report, before compression: meshes 312.5 MB, textures 98 MB |
| Visual checks | same-camera before/after captures, photo sheets, outline overlap, independent visual review (Alto), 9 pipeline tests |

## 8. Can it look much better on Android?

Yes, clearly better than today. Matching GTA V, Forza Horizon or Euro Truck Simulator 2 is **not realistic** here: those have large art
teams, licensed or scanned vehicles and stronger hardware. A strong mobile bus simulator is the honest target.

**Possible with the tools we have:** measured Indian vehicles; high-to-low normal-map bakes; clear-coat paint; light probes and baked
AO near the route; a Himachali building kit; water; close-up trees.

**Genuinely needed from outside:**
1. **A test on a real Android phone.** Without it, every budget is a guess.
2. **Our own photo sets or scans of real vehicles, houses and shops.** This gives the biggest gain in realism.
3. **A human 3D artist** for hero assets (coach, people), if the goal is beyond good scripted quality.

## 9. Not verified

- Any frame rate, memory or look on a phone.
- The outline score of Alto v7 and v8, and an independent review of v8.
- How the pre-2026-12-14 assets were made beyond what the scripts and credits say (Git history starts that day).
