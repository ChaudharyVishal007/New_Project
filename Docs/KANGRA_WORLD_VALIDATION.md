# Kangra World Validation

Generated 2026-12-04 17:35. Result: **PASS**

| Check | Value | Result |
|---|---|---|
| Start station | Dharamshala ISBT Bus Stand (OSM way 228477921) 32.21818 N, 76.31727 E | PASS |
| End station | Kangra (OSM way 315134427) 32.11128 N, 76.27775 E | PASS |
| Route start → start station outline | 0.0 m | PASS |
| Route end → end station outline | 0.0 m | PASS |
| Arrival zone at destination | Kangra | PASS |
| Route | Dharamshala ISBT Bus Stand → Kangra | PASS |
| Route length | 18.22 km | PASS |
| Route points | 8864 | PASS |
| Route segments (OSM way runs) | 26 runs over 26 OSM ways | PASS |
| Points with road metadata | 8864/8864 | PASS |
| Disconnected route segments (gap > 6 m) | 0 | PASS |
| Duplicate route segments | 0 | PASS |
| Route self-intersections | 0 | PASS |
| Route points with invalid elevation | 0 | PASS |
| Route points not on a road surface | 0 | PASS |
| Route points blocked by solid objects | 0 | PASS |
| Ledges ≥0.15 m in the route carriageway (steps or terrain through the road) | 0 | PASS |
| Wheel tracks: top surface every 0.5 m along × 0.5 m across, ±(width/2 − 0.5 m) | 4,27,302 samples, worst +0.10 m at 16774.5 m lat -3.1 (Road_-2_-4_unclassified; step along), warnings 89, fails 0 | PASS |
| Road + shoulder edges: terrain vs road surface | 71,143 samples, worst -0.03 m, warnings 0, fails 0 | PASS |
| Junctions on route (61 sites with two road surfaces): worst step / penetration | 1,308 samples, worst +0.10 m at 16774.5 m lat -3.1 (Road_-2_-4_unclassified; step along), warnings 12, fails 0 | PASS |
| Dharamshala ISBT (station + 40 m approach) | 1,989 samples, worst +0.02 m, warnings 0, fails 0 | PASS |
| Kangra Bus Stand (station + 40 m approach) | 1,820 samples, worst +0.01 m, warnings 0, fails 0 | PASS |
| Route bus stops (±20 m) | 14,220 samples, worst +0.10 m at 16774.5 m lat -3.1 (Road_-2_-4_unclassified; step along), warnings 13, fails 0 | PASS |
| Buildings clear of the route carriageway (0.4–3.8 m high) | 0 | PASS |
| Bridges on route | 7 | PASS |
| Tunnels on route | 0 (none mapped between these stations in OSM) | PASS |
| Stations on route | 2 | PASS |
| Real OSM bus stops on route | 13 (7 named, 6 unnamed) | PASS |
| Stops ordered by route distance | yes | PASS |
| Stops not on the route road | 0 | PASS |
| Mesh colliders registered | 2750/2750 | PASS |
| Renderers with missing/unsupported shaders (pink) | 0 | PASS |
| Render pipeline assigned | URP_Kangra | PASS |
| Bus with body collider + 4 wheel colliders | yes | PASS |
| Bus spawns inside the start station | 0.0 m from outline | PASS |
| MobileQuality in scene | yes | PASS |
| Terrain layers with constant, matte smoothness (albedo-alpha smoothness = mirror-glossy ground) | 8/8 | PASS |
| Terrain full/lite material variants wired for graphics profiles | 2 terrains | PASS |
| Bus glass single-sided outside + inner cabin glass | yes | PASS |
| Baked reflection probes at bus stations | 2 | PASS |
| Terrain tree instances (should be 0: forest is GPU-instanced) | 0 | PASS |
| ForestRenderer trees | 12,17,799 | PASS |
| Main camera render, quality 1 | 11.5 ms | PASS |
| Main camera render, quality 0.6 | 6.4 ms | PASS |

## Details
- Road surface scan: tolerance 0.05 m (PASS ≤, WARNING up to 0.15 m, FAIL ≥ 0.15 m); samples without a road surface under them: 0.
- Route roads without an OSM name: 13 ways, 6760 m (station service roads etc.) — reported, not an error.
- Road widths from OSM width=*: 0/26 route ways; surfaces from OSM: 1; speed limits from OSM: 24.
- Forest at quality 1 (desktop): 18,106 visible tree instances in 92 chunks, 552 instanced draw calls; main camera render 11.5 ms (editor CPU submit).
- Forest at quality 0.6 (mobile): 8,159 visible tree instances in 39 chunks, 234 instanced draw calls; main camera render 6.4 ms (editor CPU submit).

## Stops (in driving order)
| # | Name | Type | OSM id | Lat | Lon | Distance | Road (OSM way) |
|---|---|---|---|---|---|---|---|
| 1 | Dharamshala ISBT Bus Stand | BusStation | 228477921 | 32.21818 | 76.31727 | 0.04 km | (unnamed service)  (102807911) |
| 2 | Unnamed stop (OSM 11362302828) *(no OSM name)* | BusStop | 11362302828 | 32.21582 | 76.31731 | 0.26 km | Bus Stand Road NH503 (1225225862) |
| 3 | Dharamshala private bus stop (volvo, zingbus, flixbus, etc.) | BusStop | 12917754511 | 32.21457 | 76.31711 | 0.41 km | Dharamshala Road NH503 (199210706) |
| 4 | DMC Office | BusStop | 11359809994 | 32.21539 | 76.31844 | 0.74 km | Dharamshala Road NH503 (199210706) |
| 5 | Ayurvedic Hospital | BusStop | 11359809979 | 32.21353 | 76.31993 | 1.06 km | Dharamshala Road NH503 (199210706) |
| 6 | Post Office | BusStop | 2378804068 | 32.21119 | 76.32116 | 1.34 km | Dharamshala Road NH503 (1454099280) |
| 7 | Unnamed stop (OSM 5078615866) *(no OSM name)* | BusStop | 5078615866 | 32.21044 | 76.32186 | 1.44 km | Civil Lines Road NH503 (192107739) |
| 8 | Unnamed stop (OSM 13810133633) *(no OSM name)* | BusStop | 13810133633 | 32.20739 | 76.32243 | 1.78 km | Civil Lines Road NH503 (192107739) |
| 9 | Gaggal | BusStop | 3283924336 | 32.15360 | 76.27003 | 11.57 km | Dharamshala Road NH503 (44800566) |
| 10 | Mataur | BusStop | 11359766827 | 32.13340 | 76.29506 | 14.92 km | (unnamed trunk) NH503;NH154 (321687685) |
| 11 | Unnamed stop (OSM 11359810096) *(no OSM name)* | BusStop | 11359810096 | 32.13152 | 76.29586 | 15.28 km | (unnamed trunk) NH503;NH154 (704229635) |
| 12 | Mataur | BusStop | 11359766867 | 32.13080 | 76.29514 | 15.39 km | (unnamed trunk) NH503 (38540613) |
| 13 | Unnamed stop (OSM 6500990888) *(no OSM name)* | BusStop | 6500990888 | 32.12582 | 76.29022 | 16.17 km | (unnamed trunk) NH503 (38540613) |
| 14 | Unnamed stop (OSM 11359810033) *(no OSM name)* | BusStop | 11359810033 | 32.12128 | 76.28680 | 16.77 km | (unnamed trunk) NH503 (38540613) |
| 15 | Kangra | BusStation | 315134427 | 32.11128 | 76.27775 | 18.18 km | (unnamed service)  (1225340552) |

## Route roads (in driving order)
| OSM way | Name | Ref | Type | Lanes | Width | Surface | Max speed | Bridge |
|---|---|---|---|---|---|---|---|---|
| 102807911 |  |  | service | 1 (est.) | 7.0 m (est.) | asphalt (estimated) | — |  |
| 1225225862 | Bus Stand Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 20 km/h |  |
| 44099899 | Bus Stand Road | NH503 | primary | 1 | 3.8 m (est.) | asphalt (estimated) | 20 km/h |  |
| 199210706 | Dharamshala Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 25 km/h |  |
| 1454099280 | Dharamshala Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 25 km/h |  |
| 192107739 | Civil Lines Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 30 km/h |  |
| 636308828 | Gaggal Dharamshala Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 60 km/h |  |
| 636308827 | Gaggal Dharamshala Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 60 km/h | yes |
| 194167807 | Gaggal Dharamshala Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 60 km/h |  |
| 636308831 | Gaggal Dharamshala Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 60 km/h | yes |
| 636308833 | Gaggal Dharamshala Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 60 km/h |  |
| 636308836 | Dharamshala Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 60 km/h |  |
| 636308834 | Dharamshala Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 60 km/h | yes |
| 44800566 | Dharamshala Road | NH503 | primary | 2 | 6.4 m (est.) | asphalt (estimated) | 60 km/h |  |
| 484050159 |  | NH503;NH154 | trunk | 2 | 7.2 m (est.) | asphalt (estimated) | 60 km/h |  |
| 484050158 |  | NH503;NH154 | trunk | 2 | 7.2 m (est.) | asphalt (estimated) | 60 km/h | yes |
| 192107741 |  | NH503;NH154 | trunk | 2 | 7.2 m (est.) | asphalt (estimated) | 60 km/h |  |
| 321687686 |  | NH503;NH154 | trunk | 2 | 7.2 m (est.) | asphalt (estimated) | 60 km/h | yes |
| 321687685 |  | NH503;NH154 | trunk | 2 | 7.2 m (est.) | asphalt (estimated) | 60 km/h |  |
| 321688177 |  | NH503;NH154 | trunk | 2 | 7.2 m (est.) | asphalt (estimated) | 60 km/h | yes |
| 321688179 |  | NH503;NH154 | trunk | 2 | 7.2 m (est.) | asphalt (estimated) | 60 km/h |  |
| 321688178 |  | NH503;NH154 | trunk | 2 | 7.2 m (est.) | asphalt (estimated) | 60 km/h | yes |
| 321688180 |  | NH503;NH154 | trunk | 2 | 7.2 m (est.) | asphalt (estimated) | 60 km/h |  |
| 704229635 |  | NH503;NH154 | trunk | 2 | 7.2 m (est.) | asphalt (estimated) | 25 km/h |  |
| 38540613 |  | NH503 | trunk | 2 | 7.2 m (est.) | asphalt (estimated) | 25 km/h |  |
| 1225340552 |  |  | service | 1 (est.) | 7.0 m (est.) | asphalt | — |  |

Data: © OpenStreetMap contributors (ODbL); elevation © DLR/ESA Copernicus GLO-30. Classes: REAL_DATA (OSM/DEM values), DERIVED (computed from them), APPROXIMATION (procedural where the source has no detail).
