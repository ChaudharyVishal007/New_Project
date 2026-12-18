# Additional Kangra Routes (P5-05)

Status: **APPROVED 2026-12-18** by the user: two new routes from Dharamshala ISBT (Fatehpur via Dari and Sidhpur;
Gharoh via Ruhru), each in both directions, chosen in the SHIFTS panel; XP scaled by route length; outbound shifts
unlock at level 1, return shifts at level 2.

**Implementation status 2026-12-18: PARTIAL, parked by the user.** Path building, data, loader, XP factor and tests
are done; the shifts are kept out of the SHIFTS panel (`ShiftPlan.ParkedRouteShifts`) because acceptance criteria 2 and
4 fail: the world beside these roads does not pass the route validation, and the bus cannot drive them end to end
(details: `Docs/GRAPHICS_QA_REPORT.md`, P5-05). Rule 6 below takes effect when they pass.

## 1. Overview

The game has one route today (Dharamshala ISBT → Kangra, 18.2 km, and its reverse). P5-05 adds two shorter routes on
real roads that are already in the generated world, with their real OSM bus stops. Each route is stored as data
(a `RouteVariant` asset); when a shift on it is loaded, `RouteDirector` swaps the scene's route, stops, arrival zone
and navigation junctions for that data. The scene, terrain, road meshes and the main route are not changed.

| Route | Length | Roads (OSM, REAL_DATA) | Character |
|-------|--------|------------------------|-----------|
| Dharamshala ISBT → Fatehpur | ≈ 6.5 km | NH503 Bus Stand Road / Dharamshala Road, then SH17 Dharamshala–Palampur Road through Charan, Dari and Sidhpur; 7 bridges | town traffic, then a valley road with a one-way section |
| Dharamshala ISBT → Gharoh | ≈ 5.9 km | NH503, then MDR45 Dharamshala–Shahpur Road (secondary) through Ruhru | narrower hill road, few stops |

Lengths are from the OSM network (shortest legal path); the built routes will report their own measured lengths.

## 2. Player Fantasy

"A local run": shorter trips out of the same ISBT, on narrower roads into the villages around Dharamshala, with
different stops and a different rhythm from the long highway trip to Kangra.

## 3. Detailed Rules

1. **Path.** Each direction is its own path over the real OSM road graph, built in the Editor by the same code as
   the main route (Dijkstra, every OSM node kept, the road mesh's own curve). One-way ways are respected, so the
   return trip may use the other carriageway where OSM maps one. Nothing is invented: a route that cannot be
   built on OSM roads is not shipped.
2. **Ends.** Outbound trips start inside the ISBT, like the main route. A route ends at its terminal OSM bus stop
   (Fatehpur, Gharoh): the arrival zone is placed there and the trip ends when the bus enters it. Return trips start
   at that stop and end at the ISBT; if one-way Bus Stand Road prevents a legal entry, they end at the ISBT
   approach, as the main reverse trip does today.
3. **Stops.** Real OSM `highway=bus_stop` nodes within 30 m of the path, merged within 60 m (the importer's rule).
   Unnamed stops show as "Bus stop". Stops are placed on the left of the direction of travel (DERIVED placement at
   the OSM position).
4. **Navigation.** Junctions are rebuilt for each route from the same OSM topology (the branches are the roads the
   route does not take), so turn instructions follow the new route.
5. **Validation.** Each route must pass the main route's checks before it ships: every point on a road surface,
   no gaps, duplicates or self-intersections, nothing solid in the bus's way, no ledges ≥ 0.15 m in the wheel
   tracks, stops on the route road. The report is written to `Docs/ROUTE_VALIDATION.md`.
6. **Shifts.** Each route gets two shifts in `ShiftPlan.Catalog` and the SHIFTS panel: outbound (day, clear) unlocks
   at level 1, return (day, clear) at level 2 (career GDD §3.3 gains these rows). Free drive offers all of them.
7. **Not changed:** the scene file, terrain, road meshes, the main route and its reverse, traffic, passengers and
   fares (they follow whatever route is loaded).

## 4. Formulas

Stop selection: `dist(stop, path) ≤ 30 m`, then one stop per 60 m of route (left side preferred, named preferred).

XP and the trip bonus scale with the route length, so short routes do not earn as
much as the 18 km trip: `lengthFactor = clamp(L / 18.2 km, 0.4, 1.0)`, `XP = max(25, round(S × multiplier ×
lengthFactor))`. Fares already depend on passengers carried, so they need no change.

`L` is the loaded route's measured length (`RoutePath.Length`). Example: Gharoh 5.9 km, S = 85, multiplier 1.0 →
factor clamp(0.324, 0.4, 1) = 0.4 → XP = max(25, round(85 × 0.4)) = 34. The main route (18.2 km) gets factor 1.0, so
its XP is unchanged.

## 5. Edge Cases

- A path that would leave the generated terrain, or a road with no mesh under it: the route fails validation and is
  not shipped.
- One-way ways on a route: the return trip is built separately (rule 1), never by reversing the outbound points.
- Two OSM stops with the same name on opposite sides (e.g. "Dari"): merged into one per direction (rule 3).
- A stop inside the ISBT area: skipped; the station itself is the first or last stop.
- An old save, or a shift id that no longer exists: falls back to the main route (`fwd_day`).

## 6. Dependencies

`RoutePath` (points and road metadata), `RouteDirector` (applies a variant before other systems read the route),
`ShiftPlan` / `ShiftSelectPanel` (route field and shifts), `BusStop`, `RouteArrival`, `NavigationManager` /
`NavMapData` (junctions), `OSMImporter` (path building, Editor only), `WorldValidator` / `RouteSurfaceScan`
(validation, Editor only), career (`CareerModel.Xp` and the trip bonus take the length factor; `design/gdd/career.md`).

## 7. Tuning Knobs

| Knob | Value | Safe range | Affects |
|------|-------|------------|---------|
| Stop search distance | 30 m | 20 – 40 | which OSM stops are included |
| Stop merge distance | 60 m | 40 – 100 | stops on both sides of the road |
| Arrival zone before the terminal stop | 10 m | 0 – 30 | where the trip ends |
| Length factor floor | 0.4 | 0.3 – 0.6 | XP of short routes |

## 8. Acceptance Criteria

1. Both routes, both directions, are built only from OSM ways in `MapData/kangra.osm`, with the OSM way ids listed.
2. Each route passes every validation check in rule 5 (`Docs/ROUTE_VALIDATION.md`).
3. Loading each shift puts the bus at the route start, the stops of that route only, and the arrival zone at its end;
   the main route and its reverse are unchanged (existing tests pass).
4. The bus drives each route end to end under the test autopilot without leaving the road or getting stuck.
5. Navigation gives the turn at the point where the route leaves the main road (for example into MDR45 for
   Gharoh).
6. The SHIFTS panel lists the new shifts; career locks follow the unlock table; free drive has them all.
7. Existing suites still pass; console errors 0.
