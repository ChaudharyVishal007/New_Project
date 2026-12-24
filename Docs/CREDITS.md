# Bharat Bus Simulator: Data Sources and Credits

In code these live in `Assets/BharatBus/Scripts/Core/DataCredits.cs`:
- `DataCredits.MapAttribution` is shown on the driving HUD at all times.
- `DataCredits.FullText()` is for a future Credits screen.

Keep this file and that class in sync.

| Used for | Source | Licence | Required attribution |
|---|---|---|---|
| Roads, bus stations, bus stops, building outlines, names (incl. `name:hi`), amenities | OpenStreetMap (`MapData/kangra.osm`, Overpass extract) | ODbL 1.0 | "© OpenStreetMap contributors", https://www.openstreetmap.org/copyright |
| Building footprints where OSM has none (52,790 buildings, incl. both terminal blocks' surroundings) | Microsoft Global ML Building Footprints, quadkey 123103322 | ODbL 1.0 | "Building footprints © Microsoft", https://github.com/microsoft/GlobalMLBuildingFootprints |
| Terrain elevation | Copernicus DEM GLO-30 | Copernicus DEM licence | "© DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved" |
| Textures: asphalt_02, leafy_grass, forest_ground_04, aerial_rocks_02, gravel, painted_plaster_wall, worn_corrugated_iron, snow_field_aerial, stacked_stone_wall, fir_tree_01 (twigs and bark); HDRI kloofendal_48d_partly_cloudy_puresky | Poly Haven | CC0 1.0 | None required. Credited as good practice. |
| Fonts used to render sign, milestone and station-board textures | Noto Sans, Noto Sans Devanagari (`Tools/Fonts`, with `OFL.txt`) | SIL Open Font License 1.1 | Licence text kept with the fonts |
| Bus model, buildings, road furniture, facade/roof/sign/road atlases | Original procedural content (`Tools/Blender`, `Tools/Art`, editor generators) | Project-owned | — |
| Ambience and traffic sounds (P2-04), `Assets/BharatBus/Audio/Ambience/` | Generated placeholders, project-owned (`Tools/Audio/synth_ambience.py`); no recordings | Project | — |
| People figures (4 types) and their palette colours (P2-03) | Procedural, project-owned (`Tools/Blender/build_people.py`) | Project | — |
| Traffic vehicles (7 types), `traffic_palette.png` (P2-01) | Procedural, project-owned (`Tools/Blender/build_traffic_vehicles.py`); generic types, no brand shapes or marks | Project | — |
| Fuel-station kit, facade weathering v2 (P1-08) | Procedural, project-owned (`FuelStations.cs`, `Tools/Art/weather_facade_v2.py`); no brand marks | Project | — |
| `grass_tuft.png`, ground-cover meshes (P1-07 part 2) | Procedural, project-owned (`Tools/Art/make_grass_tuft.py`, `GroundCoverBuilder.cs`) | Project | — |
| `broadleaf_cluster.png`, broadleaf tree mesh, tree impostor atlas (P1-07) | Procedural, project-owned (`Tools/Art/make_broadleaf_texture.py`, `ForestSpecies.cs`); the impostor atlas is rendered from the project's own tree meshes | Project | — |
| `road_wear_v2.png`, parapet cells of `road_props_atlas.png` (P1-06) | Procedural, project-owned (`Tools/Art/make_road_wear.py`, `Tools/Art/patch_parapet_cells.py`) | Project | — |
| `asphalt_02_mask_wet_2k.png`, `gravel_mask_wet_2k.png` (P1-05) | Derived from the PBR masks above by `Tools/Art/make_wet_masks.py` (alpha raised where the height channel is low) | CC0 1.0 | None required. |
| `asphalt_clean_*` (2026-12-24) | Derived from asphalt_02 by `Tools/Art/make_clean_asphalt.py` (cracked columns covered) | CC0 1.0 | None required |
| `road_decals*.png`, `road_paint_worn.png`, `road_wear_gloss.png`, `Resources/Effects/smoke_puffs.png` (2026-12-24) | Own work, Blender and `Tools/Art/make_road_decals.py` | Project-owned | None required |
| `windscreen_drops.png`, wiper meshes, `WindscreenRain.shader` (P1-05) | Procedural, project-owned (`Tools/Art/make_windscreen_drops.py`, `BusWipers.cs`) | Project | — |
| `T_GravelGrey.png`, `T_GrassGreen.png` (P1-04) | Derived from the Poly Haven CC0 `gravel` and `leafy_grass` diffuse textures by `TerrainSplatPainter` (desaturate/lift, colour scale) | CC0 1.0 | None required. |
| PBR mask maps (`*_mask_2k.png`) | Derived from the Poly Haven CC0 ARM textures above by `Tools/Art/make_pbr_masks.py` (channel repacking only) | CC0 1.0 | None required. |
| Facade normal and gloss maps (`facade_atlas_normal.png`, `facade_atlas_mask.png`) | Derived from the project's own facade atlas by `Tools/Art/make_pbr_masks.py` | Project-owned | — |
| In-game navigation map: road/river centre-lines, junctions, place names (`Generated/Navigation/NavMapData_Kangra.asset`) | OpenStreetMap, same `MapData/kangra.osm` extract | ODbL 1.0 | Covered by the on-screen "© OpenStreetMap contributors" line |
| Navigation relief map (`Generated/Navigation/NavRelief_Kangra.png`) | Rendered from the game terrain (Copernicus DEM GLO-30): hillshade and elevation tint | Copernicus DEM licence (DERIVED) | Covered by the Copernicus line above |
| Navigation UI font (`Assets/BharatBus/Fonts/NotoSans.ttf`, bundled in the game) | Noto Sans (copied from `Tools/Fonts`, `OFL.txt` alongside) | SIL Open Font License 1.1 | Licence text shipped next to the font |
| Interface fonts (`Assets/BharatBus/Fonts/BarlowCondensed-*.ttf`, `Inter-Variable.ttf`, bundled in the game) | Barlow Condensed (The Barlow Project Authors), Inter (The Inter Project Authors), from github.com/google/fonts | SIL Open Font License 1.1 | `OFL-BarlowCondensed.txt`, `OFL-Inter.txt` and `FONTS.md` (sources, sha256) shipped next to the fonts |
| Navigation chimes | Synthesised at runtime (`NavChimes`), no recordings | Project-owned | — |
| Bus model, wheels and their baked atlases (`Art/Bus/HRTC_*.fbx`, `Art/Bus/Textures/HRTC_*`) | Original procedural content (`Tools/Blender/build_hrtc_volvo.py`; colours, AO and grime baked in Blender). No manufacturer model, logo or livery copied; the livery is an original HRTC-style scheme and the plate number is fictional | Project-owned | — |
| B4 livery artwork (`Tools/Blender/livery/*.png`, from `Tools/Blender/hrtc_livery_9600.py`) | Original artwork drawn from simple geometry. The colour scheme follows the current HRTC Himsuta coaches as seen in photos; shapes are not traced, the roundel is an original placeholder (not the corporation's seal), and there is no Volvo badge. The body is inspired by the Volvo 9600's visible design; it is not Volvo's model, and the coach is not an official or licensed vehicle | Project-owned | — |
| Reference photos used for B4 research (`Reference/B4_Volvo9600_Himsuta/`) | Wikimedia Commons (CC0 and CC BY-SA 4.0, Jazze7), YouTube thumbnails and press photos; sources listed in `SOURCES.md` there | Research only: **not shipped**, not in `Assets/` | — |
| Twelve Himachali people (`Assets/BharatBus/Art/People/Himachal`, from `Tools/Blender/build_himachali_people.py` and `bake_people_game.py`) | Bodies, skins, eyes and some hair and shoes: MakeHuman core and system assets (CC0). Clothes, caps, jewellery, footwear and other hair: our own Blender work. No real person's face was copied | Shipped. MPFB (GPLv3) is a tool only and is not in the project | CC0 / own |
| Terrain shader (`Assets/BharatBus/Shaders/Terrain`) | Copy of Unity URP 17.0.4 terrain shaders, changed to read heights at full precision | Shipped | Unity Companion Licence |

## Not part of the game (reference only)

These are kept in `Reference/`, outside `Assets/`, and are never shipped:
- Esri World Imagery tiles used to study station layouts (© Esri and its data providers)

## Notes

- **Fonts:** sign textures used to be drawn with macOS system fonts (Helvetica, Arial, Kohinoor). They are now all re-rendered with Noto (OFL), because the macOS fonts' licences don't clearly allow redistribution in a game.
- **Station appearance:** Kangra Bus Stand and Dharamshala ISBT are approximations based on OSM, Microsoft footprints and satellite imagery. They are not official reproductions.
