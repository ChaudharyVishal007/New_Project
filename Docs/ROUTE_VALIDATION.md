# Route Validation (P5-05)

Generated 2026-12-20 10:12 by `Bharat Bus/Routes/Validate Route Variants` in the Editor, on the road meshes of `HP_Kangra`. Design: `design/gdd/routes.md`. The same checks as `Docs/KANGRA_WORLD_VALIDATION.md` for the main route.

## Fatehpur → Dharamshala ISBT (`fatehpur_isbt`): **FAIL**

| Check | Value | Result |
|---|---|---|
| Only bus-suitable roads (bus_access.csv) | all ways BUS_OK | PASS |
| Route | Fatehpur → Dharamshala ISBT | PASS |
| Route length | 6.31 km | PASS |
| Route points | 3084 | PASS |
| OSM ways (all REAL_DATA) | 26 | PASS |
| Points with road metadata | 3084/3084 | PASS |
| Disconnected route segments (gap > 6 m) | 0 | PASS |
| Duplicate route segments | 0 | PASS |
| Route self-intersections | 0 | PASS |
| Route points with invalid elevation | 0 | PASS |
| Route points not on a road surface | 0 | PASS |
| Route points blocked by solid objects | 9 (first at 2220 m: Bld_14_18) | **FAIL** |
| Ledges ≥0.15 m in the route carriageway | 7; worst 0.77 m at 5999.0 m lat +2.3 (Road_1_6_primary; step across) | **FAIL** |
| Wheel tracks: top surface every 0.5 m along × 0.5 m across | 1,37,460 samples, worst +0.77 m at 5999.0 m lat +2.3 (Road_1_6_primary; step across), warnings 294, fails 60 | **FAIL** |
| Road + shoulder edges: terrain vs road surface | 24,203 samples, worst +1.82 m at 1575 m lat +4.6, warnings 7, fails 27 | **FAIL** |
| Junctions on route (56 sites): worst step / penetration | 1,189 samples, worst +0.36 m at 4839.5 m lat +2.0 (Road_2_6_trunk_link; step along), warnings 31, fails 16 | **FAIL** |
| Real OSM bus stops on route | 21 (14 named) | PASS |
| Stops off the route (> 30 m) | 0 | PASS |
| Stops ordered by route distance | yes | PASS |
| Navigation junctions (OSM topology) | 89 (96 branches) | PASS |
| Bridges on route | 6 | PASS |
| Steepest 50 m | 14.0 % at 4970 m | PASS |
  - ledge 0.18 m at 1438.5 m lat -2.5 (Road_4_4_primary_link; step along)
  - ledge 0.29 m at 1442.0 m lat +2.5 (Road_4_4_primary; step across)
  - ledge 0.21 m at 4834.5 m lat +1.5 (Road_2_6_trunk_link; step along)
  - ledge 0.77 m at 5999.0 m lat +2.3 (Road_1_6_primary; step across)
  - ledge 0.17 m at 6004.0 m lat -1.7 (Road_1_6_primary; step across)
  - ledge 0.18 m at 6015.5 m lat +2.3 (Road_1_6_primary; step along)
  - ledge 0.31 m at 6018.0 m lat +2.3 (Road_1_6_primary; step across)

Stops in driving order:

| # | Name | OSM node | Lat | Lon | Distance | Side |
|---|---|---|---|---|---|---|
| 1 | Fatehpur | 2378804062 | 32.19031 | 76.35551 | 0.00 km | left |
| 2 | Unnamed stop (OSM 11359810095) *(no OSM name)* | 11359810095 | 32.19055 | 76.35303 | 0.27 km | right |
| 3 | Siddhapur | 2378804063 | 32.19059 | 76.35238 | 0.33 km | left |
| 4 | Sidhpur | 560446702 | 32.19299 | 76.34782 | 0.84 km | left |
| 5 | Sheela Chowk (To Gaggal) | 2735619462 | 32.19675 | 76.34346 | 1.45 km | left |
| 6 | Unnamed stop (OSM 3067019069) *(no OSM name)* | 3067019069 | 32.19830 | 76.34381 | 1.64 km | right |
| 7 | Dari Bazaar | 3067019064 | 32.19724 | 76.34108 | 1.95 km | right |
| 8 | Mela Ground | 3067019066 | 32.19855 | 76.33750 | 2.33 km | right |
| 9 | Dari | 11359810046 | 32.20069 | 76.33472 | 2.69 km | left |
| 10 | Unnamed stop (OSM 3067019074) *(no OSM name)* | 3067019074 | 32.20284 | 76.33210 | 3.04 km | right |
| 11 | Unnamed stop (OSM 2378804067) *(no OSM name)* | 2378804067 | 32.20379 | 76.33048 | 3.22 km | right |
| 12 | Charan | 3067019065 | 32.20557 | 76.32802 | 3.55 km | left |
| 13 | Civil Lines | 3067019061 | 32.20578 | 76.32456 | 4.27 km | right |
| 14 | Unnamed stop (OSM 11359809989) *(no OSM name)* | 11359809989 | 32.20662 | 76.32404 | 4.38 km | left |
| 15 | Prayas Bhawan | 11359766838 | 32.20792 | 76.32334 | 4.54 km | left |
| 16 | Unnamed stop (OSM 5078615866) *(no OSM name)* | 5078615866 | 32.21044 | 76.32186 | 4.86 km | right |
| 17 | Post Office | 2378804068 | 32.21119 | 76.32116 | 4.97 km | left |
| 18 | Zonal Hospital | 11359810105 | 32.21302 | 76.32015 | 5.19 km | left |
| 19 | DMC Office | 2488655823 | 32.21505 | 76.31825 | 5.60 km | left |
| 20 | Dharamshala private bus stop (volvo, zingbus, flixbus, etc.) | 12917754511 | 32.21457 | 76.31711 | 5.90 km | left |
| 21 | Unnamed stop (OSM 2378804069) *(no OSM name)* | 2378804069 | 32.21543 | 76.31741 | 6.00 km | left |

Roads in driving order (OSM ways): 44098699 Dharamshala Palampur Road SH17, 44098700 Dharamshala Palampur Road SH17, 44098701 Dharamshala Palampur Road SH17, 692481155 (unnamed primary_link), 692481160 Gaggal Dari Road, 692481157 Dharamshala Palampur Road SH17, 44099745 Dharamshala Palampur Road SH17, 44099746 Dari Road SH17, 1222919508 Dari Road SH17, 193647000 Dharamshala Palampur Road SH17, 44099747 Dharamshala Palampur Road SH17, 44099748 Dari Road SH17, 44099749 Charan Pul SH17, 44099750 Dharamshala Palampur Road SH17, 701781211 Dharamshala Palampur Road SH17, 1454099279 Dharamshala Palampur Road SH17, 701781212 Dharamshala Palampur Road SH17, 44099752 Dharamshala Palampur Road SH17, 44099753 Dharamshala Palampur Road SH17, 1225152432 (unnamed trunk_link), 192107739 Civil Lines Road NH503, 1454099280 Dharamshala Road NH503, 199210706 Dharamshala Road NH503, 44099899 Bus Stand Road NH503, 1225225862 Bus Stand Road NH503, 102807911 (unnamed service)

## Gharoh → Dharamshala ISBT (`gharoh_isbt`): **FAIL**

| Check | Value | Result |
|---|---|---|
| Only bus-suitable roads (bus_access.csv) | all ways BUS_OK | PASS |
| Route | Gharoh → Dharamshala ISBT | PASS |
| Route length | 6.17 km | PASS |
| Route points | 4001 | PASS |
| OSM ways (all REAL_DATA) | 6 | PASS |
| Points with road metadata | 4001/4001 | PASS |
| Disconnected route segments (gap > 6 m) | 0 | PASS |
| Duplicate route segments | 0 | PASS |
| Route self-intersections | 0 | PASS |
| Route points with invalid elevation | 0 | PASS |
| Route points not on a road surface | 0 | PASS |
| Route points blocked by solid objects | 0 | PASS |
| Ledges ≥0.15 m in the route carriageway | 1; worst 0.22 m at 6016.5 m lat -2.2 (Road_1_6_primary; step across) | **FAIL** |
| Wheel tracks: top surface every 0.5 m along × 0.5 m across | 1,34,280 samples, worst +0.22 m at 6016.5 m lat -2.2 (Road_1_6_primary; step across), warnings 38, fails 5 | **FAIL** |
| Road + shoulder edges: terrain vs road surface | 23,570 samples, worst +1.50 m at 1183 m lat +4.6, warnings 8, fails 22 | **FAIL** |
| Junctions on route (10 sites): worst step / penetration | 440 samples, worst +0.22 m at 6016.5 m lat -2.2 (Road_1_6_primary; step across), warnings 12, fails 4 | **FAIL** |
| Real OSM bus stops on route | 6 (3 named) | PASS |
| Stops off the route (> 30 m) | 0 | PASS |
| Stops ordered by route distance | yes | PASS |
| Navigation junctions (OSM topology) | 14 (15 branches) | PASS |
| Bridges on route | 1 | PASS |
| Steepest 50 m | 19.0 % at 4570 m | PASS |
  - ledge 0.22 m at 6016.5 m lat -2.2 (Road_1_6_primary; step across)

Stops in driving order:

| # | Name | OSM node | Lat | Lon | Distance | Side |
|---|---|---|---|---|---|---|
| 1 | Gharoh | 442023024 | 32.21122 | 76.28408 | 0.00 km | right |
| 2 | Ruhru | 10955160749 | 32.21338 | 76.29125 | 1.08 km | left |
| 3 | Unnamed stop (OSM 442023025) *(no OSM name)* | 442023025 | 32.21445 | 76.29621 | 1.89 km | right |
| 4 | Unnamed stop (OSM 442023037) *(no OSM name)* | 442023037 | 32.21523 | 76.30151 | 2.43 km | right |
| 5 | Unnamed stop (OSM 4787752443) *(no OSM name)* | 4787752443 | 32.22098 | 76.31092 | 3.99 km | left |
| 6 | Dharamsala- Private Volvo Stop | 6390764987 | 32.21933 | 76.31616 | 5.56 km | left |

Roads in driving order (OSM ways): 57771742 Dharamshala Shahpur Road MDR45, 625725454 Dharamshala Shahpur Road MDR45, 625725456 Dharamshala Shahpur Road MDR45, 555263894 Dharamshala Shahpur Road MDR45, 555263896 Dharamshala Shahpur Road NH503, 102807911 (unnamed service)

## Dharamshala ISBT → Fatehpur (`isbt_fatehpur`): **FAIL**

| Check | Value | Result |
|---|---|---|
| Only bus-suitable roads (bus_access.csv) | all ways BUS_OK | PASS |
| Route | Dharamshala ISBT → Fatehpur | PASS |
| Route length | 6.50 km | PASS |
| Route points | 3423 | PASS |
| OSM ways (all REAL_DATA) | 23 | PASS |
| Points with road metadata | 3423/3423 | PASS |
| Disconnected route segments (gap > 6 m) | 0 | PASS |
| Duplicate route segments | 0 | PASS |
| Route self-intersections | 0 | PASS |
| Route points with invalid elevation | 0 | PASS |
| Route points not on a road surface | 0 | PASS |
| Route points blocked by solid objects | 9 (first at 1684 m: Bld_8_23) | **FAIL** |
| Ledges ≥0.15 m in the route carriageway | 4; worst 2.03 m at 311.0 m lat -2.7 (Road_1_6_primary; step along) | **FAIL** |
| Wheel tracks: top surface every 0.5 m along × 0.5 m across | 1,34,617 samples, worst +2.03 m at 311.0 m lat -2.7 (Road_1_6_primary; step along), warnings 244, fails 171 | **FAIL** |
| Road + shoulder edges: terrain vs road surface | 24,672 samples, worst +1.83 m at 4941 m lat -4.6, warnings 5, fails 24 | **FAIL** |
| Junctions on route (58 sites): worst step / penetration | 1,192 samples, worst +1.24 m at 302.5 m lat -1.7 (Road_1_6_primary; step across), warnings 9, fails 21 | **FAIL** |
| Real OSM bus stops on route | 21 (13 named) | PASS |
| Stops off the route (> 30 m) | 0 | PASS |
| Stops ordered by route distance | yes | PASS |
| Navigation junctions (OSM topology) | 77 (83 branches) | PASS |
| Bridges on route | 6 | PASS |
| Steepest 50 m | 14.0 % at 1010 m | PASS |
  - ledge 0.19 m at 282.5 m lat +1.3 (Road_1_6_primary; step across)
  - ledge 0.35 m at 287.5 m lat -2.7 (Road_1_6_primary; step along)
  - ledge 0.27 m at 2880.5 m lat -2.7 (Road_2_5_service; step along)
  - ledge 0.23 m at 3743.5 m lat +1.6 (Road_3_4_tertiary; step along)

Stops in driving order:

| # | Name | OSM node | Lat | Lon | Distance | Side |
|---|---|---|---|---|---|---|
| 1 | Unnamed stop (OSM 11362302828) *(no OSM name)* | 11362302828 | 32.21582 | 76.31731 | 0.26 km | left |
| 2 | Dharamshala private bus stop (volvo, zingbus, flixbus, etc.) | 12917754511 | 32.21457 | 76.31711 | 0.41 km | right |
| 3 | DMC Office | 11359809994 | 32.21539 | 76.31844 | 0.75 km | left |
| 4 | Ayurvedic Hospital | 11359809979 | 32.21353 | 76.31993 | 1.06 km | left |
| 5 | Post Office | 2378804068 | 32.21119 | 76.32116 | 1.34 km | right |
| 6 | Unnamed stop (OSM 5078615866) *(no OSM name)* | 5078615866 | 32.21044 | 76.32186 | 1.45 km | left |
| 7 | Civil Lines | 3067019062 | 32.20760 | 76.32366 | 1.81 km | left |
| 8 | Unnamed stop (OSM 11359766822) *(no OSM name)* | 11359766822 | 32.20658 | 76.32424 | 1.93 km | left |
| 9 | Civil Lines | 3067019061 | 32.20578 | 76.32456 | 2.03 km | left |
| 10 | Charan | 3067019065 | 32.20557 | 76.32802 | 2.75 km | right |
| 11 | Unnamed stop (OSM 2378804067) *(no OSM name)* | 2378804067 | 32.20379 | 76.33048 | 3.08 km | left |
| 12 | Unnamed stop (OSM 3067019074) *(no OSM name)* | 3067019074 | 32.20284 | 76.33210 | 3.26 km | left |
| 13 | Dari | 3067019073 | 32.20077 | 76.33511 | 3.64 km | left |
| 14 | Dari | 3067019071 | 32.20022 | 76.33636 | 3.79 km | left |
| 15 | Unnamed stop (OSM 3067019072) *(no OSM name)* | 3067019072 | 32.20019 | 76.34173 | 4.38 km | left |
| 16 | Unnamed stop (OSM 3067019069) *(no OSM name)* | 3067019069 | 32.19830 | 76.34381 | 4.86 km | right |
| 17 | Sheela Chowk | 11359810062 | 32.19689 | 76.34387 | 5.04 km | left |
| 18 | Sidhpur | 560446702 | 32.19299 | 76.34782 | 5.65 km | right |
| 19 | Siddhapur | 2378804063 | 32.19059 | 76.35238 | 6.17 km | right |
| 20 | Unnamed stop (OSM 11359810095) *(no OSM name)* | 11359810095 | 32.19055 | 76.35303 | 6.23 km | left |
| 21 | Fatehpur | 2378804062 | 32.19031 | 76.35551 | 6.50 km | right |

Roads in driving order (OSM ways): 102807911 (unnamed service), 1225225862 Bus Stand Road NH503, 44099899 Bus Stand Road NH503, 199210706 Dharamshala Road NH503, 1454099280 Dharamshala Road NH503, 1510791828 Dharamshala Palampur Road SH17, 44099753 Dharamshala Palampur Road SH17, 44099752 Dharamshala Palampur Road SH17, 701781212 Dharamshala Palampur Road SH17, 1454099279 Dharamshala Palampur Road SH17, 701781211 Dharamshala Palampur Road SH17, 44099750 Dharamshala Palampur Road SH17, 44099749 Charan Pul SH17, 44099748 Dari Road SH17, 44099747 Dharamshala Palampur Road SH17, 193647000 Dharamshala Palampur Road SH17, 45019170 (unnamed tertiary) Dharamshala Palampur Road, 44099745 Dharamshala Palampur Road SH17, 692481157 Dharamshala Palampur Road SH17, 692481152 Dharamshala Palampur Road SH17, 44098701 Dharamshala Palampur Road SH17, 44098700 Dharamshala Palampur Road SH17, 44098699 Dharamshala Palampur Road SH17

## Dharamshala ISBT → Gharoh (`isbt_gharoh`): **FAIL**

| Check | Value | Result |
|---|---|---|
| Only bus-suitable roads (bus_access.csv) | all ways BUS_OK | PASS |
| Route | Dharamshala ISBT → Gharoh | PASS |
| Route length | 6.17 km | PASS |
| Route points | 4001 | PASS |
| OSM ways (all REAL_DATA) | 6 | PASS |
| Points with road metadata | 4001/4001 | PASS |
| Disconnected route segments (gap > 6 m) | 0 | PASS |
| Duplicate route segments | 0 | PASS |
| Route self-intersections | 0 | PASS |
| Route points with invalid elevation | 0 | PASS |
| Route points not on a road surface | 0 | PASS |
| Route points blocked by solid objects | 0 | PASS |
| Ledges ≥0.15 m in the route carriageway | 1; worst 0.17 m at 149.0 m lat +1.8 (Road_1_6_primary; step along) | **FAIL** |
| Wheel tracks: top surface every 0.5 m along × 0.5 m across | 1,34,275 samples, worst +0.17 m at 149.0 m lat +1.8 (Road_1_6_primary; step along), warnings 39, fails 2 | **FAIL** |
| Road + shoulder edges: terrain vs road surface | 23,565 samples, worst +2.05 m at 2591 m lat +4.6, warnings 0, fails 26 | **FAIL** |
| Junctions on route (10 sites): worst step / penetration | 435 samples, worst +0.17 m at 149.0 m lat +1.8 (Road_1_6_primary; step along), warnings 12, fails 2 | **FAIL** |
| Real OSM bus stops on route | 6 (3 named) | PASS |
| Stops off the route (> 30 m) | 0 | PASS |
| Stops ordered by route distance | yes | PASS |
| Navigation junctions (OSM topology) | 14 (15 branches) | PASS |
| Bridges on route | 1 | PASS |
| Steepest 50 m | 19.5 % at 1540 m | PASS |
  - ledge 0.16 m at 147.5 m lat +1.3 (Road_1_7_service; step across)

Stops in driving order:

| # | Name | OSM node | Lat | Lon | Distance | Side |
|---|---|---|---|---|---|---|
| 1 | Dharamsala- Private Volvo Stop | 6390764987 | 32.21933 | 76.31616 | 0.60 km | right |
| 2 | Unnamed stop (OSM 4787752443) *(no OSM name)* | 4787752443 | 32.22098 | 76.31092 | 2.18 km | right |
| 3 | Unnamed stop (OSM 442023037) *(no OSM name)* | 442023037 | 32.21523 | 76.30151 | 3.74 km | right |
| 4 | Unnamed stop (OSM 442023025) *(no OSM name)* | 442023025 | 32.21445 | 76.29621 | 4.27 km | right |
| 5 | Ruhru | 10955160749 | 32.21338 | 76.29125 | 5.09 km | right |
| 6 | Gharoh | 442023024 | 32.21122 | 76.28408 | 6.17 km | right |

Roads in driving order (OSM ways): 102807911 (unnamed service), 555263896 Dharamshala Shahpur Road NH503, 555263894 Dharamshala Shahpur Road MDR45, 625725456 Dharamshala Shahpur Road MDR45, 625725454 Dharamshala Shahpur Road MDR45, 57771742 Dharamshala Shahpur Road MDR45

Data: © OpenStreetMap contributors (ODbL); elevation © DLR/ESA Copernicus GLO-30. REAL_DATA: OSM ways, nodes, names, ids. DERIVED: curve, heights, distances, stop side.
