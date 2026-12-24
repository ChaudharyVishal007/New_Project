# Kangra World Coverage Audit

Measured 2026-12-24 for the Kangra district brief (`production/briefs/kangra-district-brief_2026-12-24.md`, section 3).
Map: `production/qa/evidence/kangra-district_2026-12-24/coverage_map.png`. Numbers: `inventory.json`, `landmarks_osm.csv` (same folder).

**The game does not cover the district. It covers a Dharamshala - Kangra corridor.**

| | Real district | In the game world | Share |
|---|---|---|---|
| Area (OSM boundary) | 5,711 km2 | about 188 km2 (whole box) | 3.3 % |
| Drivable road in OSM | 6,318 km | 455 km inside the box | 7.2 % |
| Towns and cities (OSM) | 12 | 2 (Dharamshala, Kangra) | |
| Villages (OSM) | 592 | 135 | 23 % |

- **Boundary:** OSM relation 364074, not an official Survey of India or district administration boundary. **To verify.** Chintpurni falls inside or on this line although it is usually listed under Una.
- **Game world box:** 32.08-32.23 N, 76.24-76.36 E, about 11.3 x 16.6 km.
- **Terrain:** Copernicus GLO-30, 30 m between real samples; the 4097 grid is interpolated, so it adds smoothness, not real detail. Height accuracy against surveyed points: **not measured**.
- **Road share** means OSM roads inside the box, not roads proven drivable by the bus. Lanes are untagged on 92 % and surface on 90 % of district road length.
- **Not in the game:** Palampur, Baijnath, Bir, Jawalamukhi, Dehra, Nagrota Bagwan, Nurpur, Jaisinghpur, Indora, Fatehpur, McLeod Ganj (just north of the box). Nadaun lies outside the district polygon.
- **Building coverage per town and navigation graph coverage outside the box:** not assessed yet.

## What our saved data contains

| Data | Game box | Rest of the district |
|---|---|---|
| Roads, place names, bus stations | yes | yes (12 OSM tiles) |
| Temples, rivers, railways, schools, land use, peaks | yes (`MapData/kangra.osm`) | yes, downloaded 2026-12-24 (24 OSM tiles, `MapData/district/places/`) |
| Heights | yes | yes, all 5 tiles (4 downloaded 2026-12-24, `MapData/district/dem/`) |
| Building outlines (Microsoft) | yes | quadkey 123103322 only; the rest not checked |

2,021 named features were found inside the boundary, 366 of them in the game box. OSM is incomplete in villages, so
this is a minimum, not the real total. The downloaded files are not committed; `fetch_district_data.py` fetches them again.

## Proposed expansion order (from the brief)

1. Dharamshala with the HPCA stadium: benchmark, already inside the present world and data.
2. Kangra and Gaggal: also inside.
3. Jawalamukhi and Dehra. 4. Palampur and Baijnath. 5. The rest.

One scene cannot hold the district on a phone; regions need to be loaded as the bus drives (`Docs/ROAD_NETWORK_AUDIT.md` section 4).
The loading design is an architecture decision and is not made here.

## Reproduce

`Tools/Audit/district_polygon.py`, `district_inventory.py`, `district_landmarks.py`, `district_coverage_map.py`.
Sources: OpenStreetMap contributors (ODbL), Copernicus DEM GLO-30.
