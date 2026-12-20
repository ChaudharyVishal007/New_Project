# Kangra Road Network Audit

2026-12-19, branch `road-audit-1`. **Report only: no road, terrain or scene change was made.** Repairs wait for the
user's approval of the plan in section 6.

All numbers are measured from the project's own data (`MapData/kangra.osm`, OSM via Overpass, ODbL) and from the
**built** roads in `HP_Kangra.unity` in the Unity Editor. Nothing here was measured on a phone or driven on a real road.

Tools (re-runnable, read-only):

| Tool | What it does |
|---|---|
| `Tools/Audit/road_inventory.py` | OSM inventory inside the world box: classes, lanes, tags, bridges, connectivity |
| `Tools/Audit/RoadNetworkScan.cs` | probes the built road colliders every 5 m along each OSM way: road present, terrain through the road, floating road, gradient, cross slope, steps, bend radius, buildings on the road, junction height spread |
| `Tools/Audit/RoadAuditShots.cs` | renders oblique views of given points (evidence) |

Evidence: `production/qa/evidence/road-audit_2026-12-19/`. It holds:

- `road_inventory.json` and `road_scan_summary.txt`;
- `road_scan_samples.csv` (5,337 issue rows, with lat/lon);
- `road_scan_junctions.csv` and `main_route_way_ids.txt`;
- `hotspot_sheet.png` and `bld_sheet.png` (rendered checks).

## 1. Findings at a glance

| # | Finding | Size | Severity |
|---|---|---|---|
| F1 | **Buildings stand on roads.** Building footprints (Microsoft, DERIVED placement) overlap the carriageway | 27 km of road samples, 635 distinct building colliders; 6 of 8 rendered samples confirmed | **High** on any road the bus or traffic may use; 1 hit on the main route (32.1093, 76.2774) |
| F2 | **Broken junctions.** Road surfaces meeting at a junction at different heights (ramps ending in walls, a 7.9 m drop at 32.1905, 76.3218) | 71 of 1,320 junctions spread > 0.45 m over 3 m | High where a route would turn; main route not affected |
| F3 | **Steep and stepped surfaces off the main route.** Grade measured > 16 % over 10 m | 8.7 km (mostly within 20 m of junctions; the importer clamps each way to 12 %, so most of these are junction blends) | Medium |
| F4 | **Hairpins tighter than a 12 m bus can turn.** OSM centre-line radius < 12 m | 12.7 km of samples, mostly village roads; main route: 16 spots (the real hairpins near Dharamshala) | Information for routing; not a mesh defect |
| F5 | **Raised roads with tall vertical walls / dark cut faces** beside narrow village roads | seen in 4 of 10 rendered hotspots; not yet measured as a length | Medium (visual and fall-off risk) |
| F6 | **Disconnected pieces.** OSM network inside the box | 14 isolated components, 11.4 km (2.5 %); 586 dead ends away from the box edge (most are real cul-de-sacs) | Low |
| F7 | **Terrain through the road** | 0.8 km (87 spots), 89 % at junctions | Low |
| F8 | **OSM line with no built road** | 2.9 km (0.6 %): the box edge strip, tunnels (skipped on purpose) and offsets of up to ~15 m from the OSM line | Low |
| F9 | **NH503 four-lane under construction** is in OSM as `highway=construction` and is not built | 7.2 km in the box | Decision: build as the old road (now) or the new four-lane (when opened) |
| F10 | **Thin OSM tagging.** lanes on 13 % of length, width 3 %, surface 14 %, maxspeed 18 % | — | Limits how real widths and surfaces can be; class estimates fill the rest (DERIVED) |

**The main bus route (ISBT Dharamshala → Kangra, 18.2 km, 26 OSM ways) is in good shape:** no missing road, one
terrain spot, 3 surface steps and 12 "floating" samples, all at the ISBT apron and access road where retaining walls
lift the road on purpose. That matches the earlier route validation (`Docs/ROUTE_VALIDATION.md`).

## 2. What is in the game world (inventory)

World box (`KangraWorldBuilder`): 32.08–32.23 N, 76.24–76.36 E = 16.6 × 11.3 km = **187.6 km²**. Every drivable OSM class
is built as a road mesh except tunnels (`OSMImporter`). Widths: OSM `width`, then `lanes`, then a class estimate
(DERIVED).

| Class | Built km | Notes |
|---|---|---|
| trunk (NH503, NH154, NH303, NH3/NH103/NH205 refs) | 32.9 | |
| primary (SH17, NH503 sections) | 28.9 | |
| secondary (MDR45, MDR55) | 17.6 | |
| tertiary | 128.0 | |
| unclassified (village roads) | 157.4 | |
| residential + living street | 100.9 | |
| service | 21.7 | |
| track (unpaved) | 10.9 | |
| **total** | **~498 km** of the 501 km in OSM (by the scan's 5 m sampling; the Python inventory's clipped length is 455 km) | |

Lane distribution (OSM `lanes` tag only; untagged ways are unknown, not guessed):

| Lanes | km |
|---|---|
| two-lane | 56.3 |
| single-lane | 2.5 |
| multi-lane one-way | 1.0 |
| four-lane two-way | 0 inside the box (the NH503 four-lane is under construction, F9) |
| unknown (not tagged) | 395.2 |

Other inventory figures:

- **Surface** (OSM): asphalt 51.2 km, paving stones 5.4 km, concrete 4.1 km, unpaved/ground 1.1 km, untagged 393 km.
- **Structures:** 83 bridge ways (3.0 km); 69 ways on a non-zero layer.
- **Gradient** of the built surface (10 m windows):

  | Gradient | Share of windows |
  |---|---|
  | 0–4 % | 41 % |
  | 4–8 % | 25 % |
  | 8–12 % | 15 % |
  | 12–16 % | 16 % |
  | over 16 % | 2 % |

  The real roads are steeper in places: the importer caps every way at 12 % (`maxGradePercent`). That cap is APPROXIMATION.

## 3. Kangra district coverage (section 14 of the brief) — measured 2026-12-20

Data:
- **Boundary:** the OSM relation Kangra (admin_level 5, Wikidata Q727232), committed as `MapData/district/kangra_district.osm`.
- **Roads and places:** 12 Overpass tiles over the district bbox in `MapData/district/tiles/` (73 MB, ODbL; not
  committed — re-downloadable).
- **Tools:** `Tools/Audit/district_polygon.py` and `Tools/Audit/district_inventory.py`.
- **Output:** `production/qa/evidence/road-audit_2026-12-19/district_inventory.json`.

**Licensing and data-quality limits:**
- OSM is ODbL and needs attribution, which the game already shows.
- The OSM boundary is not the legal survey boundary. Its area (5,711 km²) is within 0.5 % of the official 5,739 km²
  ([hpkangra.nic.in](https://hpkangra.nic.in/demography/)).
- Lane, width and surface tags are sparse (below).
- Places near the edge depend on the polygon's accuracy: the OSM town nodes Chintpurni and Bagalamukhi fall inside the
  OSM polygon, although Chintpurni is usually listed under Una district. **To check.**

| Item | District | Game world | Share |
|---|---|---|---|
| Area | 5,711 km² (OSM polygon) | 187.6 km² (box lies wholly inside) | **3.3 %** |
| Drivable road length (OSM) | 6,317.7 km | 455.1 km | **7.2 %** |
| Settlements (OSM place nodes) | 2 cities, 10 towns, 592 villages, 562 hamlets | 1 city, 1 town, 135 villages, 21 hamlets | villages 23 % |
| OSM bus stations | 18 named (ISBTs at Dharamshala, McLeod Ganj, Palampur, Baijnath; Kangra, Dehra, Jwalamukhi, Bir, Nagrota Bagwan …) | Dharamshala ISBT, Kangra | |
| Road graph | 91 connected pieces; the largest holds 98.6 % of road nodes | | |

**Road classes:**

| Class | District km | In game world km | Share |
|---|---|---|---|
| unclassified | 3164.5 | 144.2 | 5 % |
| tertiary | 1379.8 | 119.2 | 9 % |
| secondary | 388.0 | 16.0 | 4 % |
| residential | 384.5 | 45.6 | 12 % |
| primary | 291.7 | 26.4 | 9 % |
| trunk | 289.9 | 30.3 | 10 % |
| service | 187.3 | 19.0 | 10 % |
| track | 154.5 | 9.7 | 6 % |
| living_street | 75.7 | 44.5 | 59 % |

**Lanes** (OSM `lanes` tag; 5,830.2 km untagged — not guessed):

| Lanes | km |
|---|---|
| unknown | 5830.2 |
| two/three-lane | 378.8 |
| single-lane | 64.7 |
| dual carriageway side (2+ lanes one-way) | 44.0 |

**Notes on lanes and surfaces:**
- No OSM way in the district is tagged as a four-lane two-way road.
- The 44 km of "2+ lanes one-way" are the carriageways of divided sections.
- The NH154 / NH503 four-laning appears as `highway=construction`: trunk 3.6 km, ? 0.4 km, trunk NH503 8.6 km, trunk NH154 7.8 km.
- Surface is tagged on 645 km: asphalt 406.1 km; unpaved, ground or dirt about 165 km.

**Numbered roads** (OSM `ref`, km inside the district): NH154 132.7 km, NH503 81.1 km, SH22 80.5 km, NH303 63.5 km, SH27 52.7 km, SH17 50.4 km, SH23 39.1 km, MDR55 27.3 km, SH39 21.1 km, NH44 20.4 km, NH3 16.3 km, SH28 15.0 km, MDR43 14.2 km, MDR45 13.8 km, MDR47 11.9 km, NH20a 5.2 km, MDR48 4.4 km.

**The brief's places** (OSM place nodes, tested against the polygon):

| Place | OSM | Inside the district polygon | In the game world |
|---|---|---|---|
| Kangra | OSM place=town (32.1032, 76.2724) | **inside** | **yes** |
| Dharamshala | OSM place=city (32.2143, 76.3197) | **inside** | **yes** |
| McLeod Ganj | OSM place=suburb (32.2353, 76.3262) | **inside** | no |
| Dehra Gopipur | OSM place=town (31.8787, 76.2258) | **inside** | no |
| Jawalamukhi | OSM place=town (31.8741, 76.3209) | **inside** | no |
| Nadaun | OSM place=town (31.7819, 76.3435) | **outside** (Hamirpur district: Census 2011 sub-district 141) | no |
| Palampur | OSM place=city (32.1095, 76.536) | **inside** | no |
| Baijnath | OSM place=town (32.0498, 76.645) | **inside** | no |
| Bir | OSM place=village (32.0445, 76.7255) | **inside** | no |
| Jaisinghpur | OSM place=village (31.8988, 76.599) | **inside** | no |
| Nurpur | OSM place=town (32.2997, 75.884) | **inside** | no |
| Indora | OSM place=village (32.1379, 75.6901) | **inside** | no |
| Fatehpur | OSM place=village (32.1123, 75.9444) | **inside** | no |
| Nagrota Bagwan | OSM place=town (32.1079, 76.3785) | **inside** | no |
| Shahpur | OSM place=village (32.2215, 76.1759) | **inside** | no |
| Jawali | OSM place=village (32.1455, 76.0111) | **inside** | no |
| Nagrota Surian | OSM place=village (32.0507, 76.0888) | **inside** | no |
| Rakkar | OSM place=village (31.7817, 76.2437) | **inside** | no |
| Gaggal | OSM place=village (32.1523, 76.2703) | **inside** | **yes** |

**Major missing connections:**
- The game world is one corridor. Every road leaving it is cut at the box edge, including:
  - NH154 east to Nagrota Bagwan – Palampur – Baijnath;
  - NH154 west to Shahpur – Nurpur;
  - NH503 south to Ranital – Dehra – Jwalamukhi;
  - the roads up to McLeod Ganj, 0.6 km beyond the north edge;
  - SH17 and the MDRs.
- Inside the district the OSM road graph is nearly whole: 98.6 % of nodes are in one piece. The 90 small pieces are
  data gaps, private roads or roads that cross the boundary.

**Honest statement:**
- The game covers 3.3 % of the district's area, 7.2 % of its OSM road length and 2 of its 12 OSM towns/cities (Kangra
  and Dharamshala), plus Gaggal and 135 villages.
- It is a Dharamshala – Kangra corridor, not the district.

## 4. Technical limits for district scale (from measured project numbers)

- Today's 187.6 km² world uses one 4097² terrain (2.8 m cells) plus a scenery terrain, about 500 km of road meshes,
  2,265 building colliders and 195 OSM places. Graphics and Android budgets were measured for this size only.
- The district is about 30× the area. At the same detail, one scene cannot hold it on a phone. It needs **streamed
  zones** (terrain tiles and road/building chunks loaded around the bus). That is an architecture decision (ADR)
  before any expansion. Nothing like it exists in the project yet.
- The DEM (Copernicus GLO-30, 30 m) and Microsoft building footprints cover the whole district, so data is not the
  blocker; streaming, memory and APK size are. APK size growth from road meshes is already an open issue.

## 5. Proposed development zones (geographically connected, for later approval)

Each zone joins the previous one by a real road, so the world stays one connected network. Zone limits are drafts
until the boundary and the district road data are downloaded.

| Zone | Area | Joined by | Why this order |
|---|---|---|---|
| Z0 (today) | Dharamshala – Gaggal – Kangra | — | built |
| Z1 | McLeod Ganj and upper Dharamshala | Dharamshala – McLeod Ganj roads | 0.6 km beyond the north edge (OSM place node 32.2353 N); McLeod Ganj ISBT is in OSM; steep hairpins |
| Z2 | Kangra – Nagrota Bagwan – Palampur | NH154 | main east corridor, HRTC depot towns |
| Z3 | Palampur – Baijnath – Bir | NH154 | continues Z2 |
| Z4 | Gaggal – Shahpur – Nurpur | NH154 west (towards Pathankot) | west corridor |
| Z5 | Nurpur – Indora – Fatehpur | district roads | lowlands near Punjab |
| Z6 | Kangra – Ranital – Dehra – Jawalamukhi | NH503 south | south corridor |
| Z7 | Jawali, Jaisinghpur, Rakkar, Nagrota Surian, villages | MDRs between the zones | fills the network |

## 6. Prioritised repair plan (approved 2026-12-20: R1, R5, R2 — results in section 8)

| Priority | Repair | Scope | How | Risk |
|---|---|---|---|---|
| R1 | Remove buildings that stand on roads | the 635 building colliders found by the scan (all classes), main-route hit first | in the building generator: skip a footprint that overlaps a built road corridor plus a margin; regenerate buildings only (not roads or terrain) | low; footprints are DERIVED, removing overlaps restores the real road |
| R2 | Repair the 71 broken junctions | junction height blending in the importer (all roads meeting at a node share one surface height inside a radius) | importer change plus a rebuild of road meshes; the main route excluded, or re-validated with the route suites | medium: road rebuild, needs the full gate and RouteSurfaceScan |
| R3 | Raised roads and vertical walls (F5) | measure first (wall height beside the road), then soften the carve slopes on minor roads | terrain carve parameters | medium |
| R4 | Gradient cap per class | keep 12 % for trunk/primary/secondary, allow up to the measured DEM grade on village roads (≤ 18 %) to stop deep cuts | importer setting | medium; changes many minor roads |
| R5 | Mark bus-impassable roads | tag ways with bends under 12 m or width under 5 m as not for buses (navigation and route variants avoid them) | data only, no mesh change | low |
| R6 | Reconnect or remove isolated pieces | 14 components, 11.4 km | check each against OSM: leave real ones, join where OSM has a missing link (OSM edit upstream is the user's choice) | low |
| R7 | NH503 four-lane (F9) | decide old road (current) or new four-lane when opened | user decision; build only from OSM once it is open | — |

Suggested order: R1 → R5 → R2 → R3 → R4 → R6, one branch per repair. Each repair needs before/after captures from the
same camera, this scan re-run (the issue counts must fall), and the full test gate.

## 7. Decisions (status)

1. District data download: **approved and done** (2026-12-20). The section 3 numbers are now measured.
2. Repairs: R1, R5 and R2 approved and done (section 8). R2's scene repair is deferred to the next road/world build, by
   the user's choice. R3, R4, R6 and R7 are not started.
3. Streamed zones (section 4) are not started. This needs an architecture decision before any expansion.

## 8. Repair log

### R1 — buildings removed from roads (2026-12-20, branch `road-repair-r1`)

Tool: `Assets/BharatBus/Editor/RoadBuildingClearance.cs` (menu *Bharat Bus/Roads/Remove Buildings On Roads*).

How it works:
- **Probe:** the built carriageway itself (road submesh 0, middle 60 % of its width by the across-road UV; station yards
  excluded) is probed every ~1 m.
- **Removal:** a building whose collider stands over the probe is removed whole, with
  `RouteVariantValidator.RemoveHitBuildings` (the P5-05 method, now shared).
- **Untouched:** roads, terrain and the other buildings.
- **Why the middle 60 %:** a narrower band protects buildings at the road edge where the road width is a class estimate
  (DERIVED).

| Measure | Before | After |
|---|---|---|
| Buildings removed | — | 1,661 in 614 chunks (121,211 triangles); 2 emptied chunk colliders removed |
| Scan: road length with a building in the middle 60 % (scan box, OSM line) | 26.8 km | 9.5 km |
| Main route building hit | 1 | 0 |
| Rendered samples (same 8 cameras) | 6 of 8 blocked | 0 blocked on the carriageway |
| Batches / triangles vs traffic-Off baseline (Editor, 8 points × 4 profiles) | — | batches −0.6 to +2.5 %, triangles −0.1 to −1.7 % |
| Tests | — | gate 25 suites; only failure was console errors from the 2 empty colliders (fixed); reran shift, paint, route, menu and accessibility tests: all pass, console errors 0 |

**What the scan still flags (9.5 km):** buildings at the edges of narrow lanes, where the scan's class-estimate width is
wider than the built road. Eight samples were checked: none stands on the carriageway.

**Evidence:** `production/qa/evidence/road-repair-r1_2026-12-20/`. It holds:
- before and after sheets: `before_bld_sheet.png`, `after_bld_sheet.png`, `remaining_sheet.png`;
- `perf_after/`;
- `tests_graphics.txt` and `tests_rerun.txt`;
- the scan rerun.

**Rollback:** the building chunk meshes are in git.

### R5 — bus-impassable roads marked (2026-12-20, branch `road-repair-r5`)

`Tools/Audit/bus_access.py` → `MapData/derived/bus_access.csv` (DERIVED; data only, no mesh change). One row per drivable
way in the world box.

**Coach used:** 2.6 m wide, 3.6 m high.

**Rules:**
- OSM says no: access, motor_vehicle or vehicle = no/private.
- maxwidth or maxheight below the bus.
- Class track, living_street or service (bus-station access excepted).
- Carriageway narrower than 4.5 m.
- Ways with bus/psv = yes, an NH/SH/MDR ref, or on the validated main route are never restricted by the class or width
  rules.
- Bends under 10 m are a note, not a restriction: real hill buses take such hairpins, and coarse OSM geometry
  exaggerates them.

| Result | Ways |
|---|---|
| BUS_OK | 669 (224 with a tight-bend note) |
| BUS_RESTRICTED | 515: living_street 256, service 196, track 43, tertiary 14, residential 3, secondary 2, unclassified 1 (reasons: width 514, class 495, access 16) |

`RouteVariantValidator` now checks that every way of a route is BUS_OK. All four route variants pass, and the main route
is BUS_OK by construction. The same validation run shows R1's side effect: route points blocked by buildings fell from
89 / 26 / 80 / 26 to 9 / 0 / 9 / 0. The variants still fail their surface-ledge checks, as before (parked since P5-05).

### R2 — broken junctions (2026-12-20, branch `road-repair-r2`): cause fixed in the importer; built roads NOT repaired yet

**Cause (measured):**
- `OSMImporter` matched junction heights with one 40 m taper per junction, and the tapers were summed.
- In villages, junctions often lie closer than 40 m, so the sums pushed junction points off their targets.
- The probe (`Tools/Audit/JunctionProbe.cs`, `junction_probe_before.csv`) shows roads meeting up to 6.5 m apart within
  2 m of a junction: 64 of the 71 flagged junctions are height steps.

**Importer fix (done):**
- `OSMImporter.MatchJunctionHeights` interpolates the corrections between a road's junctions, so every junction lands
  exactly on its target.
- `Tools/Tests/JunctionHeightTests.cs` passes 6/6. The test includes the old routine failing the same fixture by
  1.75 m, which shows that the test really catches the bug. It is now in the gate (Edit Mode).
- The fix takes effect at the next road build. **The current scene's roads still have the 71 steps.**

**In-place repair attempt (rolled back):**
- What it did: a tool ramped the minor road's mesh vertices near each junction (`JunctionRepair_attempt.cs.txt` in the
  evidence folder).
- By its own measure it cut mismatched junctions from 185 to 51.
- But the general scan rose from 71 to 109 junction steps. The renders show humps and notches (`check_sheet.png`), and
  one junction went from 0.49 m to 3.09 m.
- Editing merged road chunk meshes vertex by vertex is not reliable. Meshes, terrain and scene were restored to the R1
  commit, and the rescan is back to 71.

**Impact today:**
- None of the 71 junctions is on the main route or the four route variants.
- They matter only for free driving and future routes on village roads.

**Options for the built roads (user decision):**
1. Roads-only rebuild with the fixed importer, keeping terrain, buildings, stations and the main route. This needs a new
   rebuild path and local terrain re-carving; it is medium-to-high risk and needs a full gate.
2. Leave the scene as it is until the next planned world rebuild, when the fix applies automatically.
