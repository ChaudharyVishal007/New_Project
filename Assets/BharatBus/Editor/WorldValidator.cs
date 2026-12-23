using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// "Bharat Bus → Validate Kangra World": checks the generated real-world map and route and writes
    /// Docs/KANGRA_WORLD_VALIDATION.md. Runs automatically at the end of Build Kangra World.
    /// </summary>
    public static class WorldValidator
    {
        const string ReportPath = "Docs/KANGRA_WORLD_VALIDATION.md";

        [MenuItem("Bharat Bus/Validate Kangra World", priority = 90)]
        public static void Menu() { bool ok = Run(); EditorUtility.DisplayDialog("Kangra World Validation", (ok ? "PASS" : "FAIL") + "\n\nReport: " + ReportPath, "OK"); }

        class Check { public string name, value; public bool pass; }

        public static bool Run()
        {
            var checks = new List<Check>();
            void C(string n, object v, bool pass) => checks.Add(new Check { name = n, value = v?.ToString(), pass = pass });
            var info = new StringBuilder();
            Physics.SyncTransforms();

            var route = Object.FindFirstObjectByType<RoutePath>();
            var stations = Object.FindObjectsByType<BusStationInfo>(FindObjectsSortMode.None);
            var stops = Object.FindObjectsByType<BusStop>(FindObjectsSortMode.None).OrderBy(s => s.sequence).ToArray();
            var terrain = GameObject.Find("Terrain_Kangra")?.GetComponent<Terrain>();
            if (!route) { C("Route exists", "missing", false); return Write(checks, info, false); }
            route.Build();

            // ---------- stations
            var startSt = stations.FirstOrDefault(s => s.isRouteStart);
            var endSt = stations.FirstOrDefault(s => s.isRouteEnd);
            route.Sample(0f, 0f, out var r0, out _); route.Sample(route.Length, 0f, out var r1, out _);
            float dStart = startSt ? startSt.Distance(r0) : -1f, dEnd = endSt ? endSt.Distance(r1) : -1f;
            C("Start station", startSt ? $"{startSt.osmName} (OSM way {startSt.osmWayId}) {startSt.latitude:0.00000} N, {startSt.longitude:0.00000} E" : "none", startSt);
            C("End station", endSt ? $"{endSt.osmName} (OSM way {endSt.osmWayId}) {endSt.latitude:0.00000} N, {endSt.longitude:0.00000} E" : "none", endSt);
            C("Route start → start station outline", $"{dStart:0.0} m", startSt && dStart <= 5f);
            C("Route end → end station outline", $"{dEnd:0.0} m", endSt && dEnd <= 5f);
            var arrival = Object.FindFirstObjectByType<RouteArrival>();
            C("Arrival zone at destination", arrival ? $"{arrival.stationName}" : "missing", arrival && endSt && endSt.Distance(arrival.transform.position) <= 10f);

            // ---------- route geometry
            int n = route.Count;
            int gaps = 0, invalidY = 0, offRoad = 0, dup = 0, selfX = 0;
            var pts = new Vector3[n];
            for (int i = 0; i < n; i++) pts[i] = route.transform.TransformPoint(route.points[i]);
            float minT = terrain ? terrain.transform.position.y - 5f : -1000f, maxT = terrain ? terrain.transform.position.y + terrain.terrainData.size.y + 5f : 10000f;
            var segSet = new HashSet<(long, long, long, long)>();
            for (int i = 0; i < n; i++)
            {
                var p = pts[i];
                if (float.IsNaN(p.y) || p.y < minT || p.y > maxT) invalidY++;
                else if (terrain)
                {
                    var ri = route.pointRoad.Count == n ? route.roads[route.pointRoad[i]] : null;
                    float ty = terrain.SampleHeight(p) + terrain.transform.position.y;
                    if (Mathf.Abs(ty - p.y) > 15f && (ri == null || !ri.bridge)) invalidY++;
                }
                bool hit = false;
                foreach (var h in Physics.RaycastAll(p + Vector3.up * 30f, Vector3.down, 60f))
                { var par = h.collider.transform.parent; if (par && par.name == "Roads") { hit = true; break; } }
                if (!hit) offRoad++;
                if (i > 0)
                {
                    if (Vector3.Distance(Flat(pts[i - 1]), Flat(p)) > 6f) gaps++;
                    var a = Key(pts[i - 1]); var b = Key(p);
                    var k = a.Item1 < b.Item1 || (a.Item1 == b.Item1 && a.Item2 <= b.Item2) ? (a.Item1, a.Item2, b.Item1, b.Item2) : (b.Item1, b.Item2, a.Item1, a.Item2);
                    if (!segSet.Add(k)) dup++;
                }
            }
            // self-intersections (non-adjacent segments crossing in plan, ignoring bridge/underpass levels > 4 m apart)
            for (int i = 1; i < n; i++)
                for (int j = i + 3; j < n; j++)
                {
                    if (Mathf.Abs(pts[i].x - pts[j].x) > 30f || Mathf.Abs(pts[i].z - pts[j].z) > 30f) continue;
                    if (Cross(pts[i - 1], pts[i], pts[j - 1], pts[j]) && Mathf.Abs(pts[i].y - pts[j].y) < 4f) selfX++;
                }
            int segRuns = 0, bridgesOnRoute = 0, tunnelsOnRoute = 0, unnamed = 0;
            float unnamedLen = 0f;
            if (route.pointRoad.Count == n)
            {
                for (int i = 0; i < n; i++)
                {
                    if (i == 0 || route.pointRoad[i] != route.pointRoad[i - 1])
                    {
                        segRuns++;
                        var ri = route.roads[route.pointRoad[i]];
                        if (ri.bridge) bridgesOnRoute++;
                        if (ri.tunnel) tunnelsOnRoute++;
                    }
                    if (i > 0 && string.IsNullOrEmpty(route.roads[route.pointRoad[i]].name)) unnamedLen += route.DistanceAt(i) - route.DistanceAt(i - 1);
                }
                unnamed = route.roads.Count(r => string.IsNullOrEmpty(r.name));
            }
            C("Route", route.routeName, true);
            C("Route length", $"{route.Length / 1000f:0.00} km", route.Length > 1000f);
            C("Route points", n, n > 1);
            C("Route segments (OSM way runs)", $"{segRuns} runs over {route.roads.Count} OSM ways", route.roads.Count > 0);
            C("Points with road metadata", $"{(route.pointRoad.Count == n ? n : 0)}/{n}", route.pointRoad.Count == n);
            C("Disconnected route segments (gap > 6 m)", gaps, gaps == 0);
            C("Duplicate route segments", dup, dup == 0);
            C("Route self-intersections", selfX, selfX == 0);
            C("Route points with invalid elevation", invalidY, invalidY == 0);
            C("Route points not on a road surface", offRoad, offRoad == 0);
            // anything solid standing in the bus's way along the route (bus-sized box above each point)
            int blocked = 0; string firstBlock = "";
            var busT = Object.FindFirstObjectByType<BusController>()?.transform;
            for (float s = 0f; s <= route.Length; s += 4f)
            {
                route.Sample(s, 0f, out var p, out var f);
                foreach (var h in Physics.OverlapBox(p + Vector3.up * 2.1f, new Vector3(1.1f, 1.3f, 2f), Quaternion.LookRotation(f)))
                {
                    if (h.isTrigger || h is TerrainCollider || (busT && h.transform.IsChildOf(busT))) continue;
                    var par = h.transform.parent;
                    if (par && par.name == "Roads") continue;
                    blocked++; if (firstBlock == "") firstBlock = $" (first at {s:0} m: {h.name})"; break;
                }
            }
            C("Route points blocked by solid objects", blocked + firstBlock, blocked == 0);

            // Road surface scan (M0b): full carriageway width every 1 m, plus road/shoulder edges, junctions, stations
            // and bus stops. The check above ignores roads and terrain on purpose; this one is about them.
            {
                var rep = RouteSurfaceScan.Run(route, busT);
                string R(RouteSurfaceScan.Result r) => $"{r.samples:N0} samples, worst {r.worst:+0.00;-0.00} m{(r.worst > RouteSurfaceScan.MaxRoadTerrainPenetration ? " at " + r.worstAt : "")}, warnings {r.warn}, fails {r.fail}";
                C($"Ledges ≥{RouteSurfaceScan.LedgeHeight:0.00} m in the route carriageway (steps or terrain through the road)", rep.ledgeSites == 0 ? "0" : $"{rep.ledgeSites} ({rep.terrainLedges} terrain through road, {rep.ledgeSites - rep.terrainLedges} surface steps); worst {rep.wheel.worst:0.00} m at {rep.wheel.worstAt}", rep.ledgeSites == 0);
                C("Wheel tracks: top surface every 0.5 m along × 0.5 m across, ±(width/2 − 0.5 m)", R(rep.wheel), rep.wheel.fail == 0);
                C("Road + shoulder edges: terrain vs road surface", R(rep.edge), rep.edge.fail == 0);
                C($"Junctions on route ({rep.junctionSites} sites with two road surfaces): worst step / penetration", R(rep.junction), rep.junction.fail == 0);
                C("Dharamshala ISBT (station + 40 m approach)", R(rep.isbt), rep.isbt.samples > 0 && rep.isbt.fail == 0);
                C("Kangra Bus Stand (station + 40 m approach)", R(rep.kangra), rep.kangra.samples > 0 && rep.kangra.fail == 0);
                C("Route bus stops (±20 m)", R(rep.stops), rep.stops.fail == 0);
                // buildings: nothing built may stand inside the route carriageway (0.4–3.8 m, the height of a coach)
                {
                    int sites = 0; float lastS = -100; string first = "";
                    for (float s = 0; s < route.Length; s += 1f)
                    {
                        var ri = route.RoadAt(s); float half = (ri != null && ri.widthM > 1f ? ri.widthM : 6.4f) * 0.5f;
                        route.Sample(s, 0, out var c, out _);
                        route.Sample(Mathf.Max(0, s - 2), 0, out var a, out _); route.Sample(Mathf.Min(route.Length, s + 2), 0, out var b, out _);
                        var f = b - a; f.y = 0; if (f.sqrMagnitude < 1e-6f) continue;
                        var rt = Vector3.Cross(Vector3.up, f.normalized);
                        bool hit = false;
                        for (float l = -half; l <= half + 1e-3f && !hit; l += 0.4f)
                        {
                            var p = c + rt * l;
                            foreach (var h in Physics.OverlapCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 3.8f, 0.1f))
                                if (h.name.StartsWith("Bld_") || (h.transform.parent && h.transform.parent.name.StartsWith("Bld_"))) { hit = true; if (first == "") first = $" (first at {s:0} m: {h.name})"; break; }
                        }
                        if (hit) { if (s - lastS > 15f) sites++; lastS = s; }
                    }
                    C("Buildings clear of the route carriageway (0.4–3.8 m high)", sites + first, sites == 0);
                }
                info.AppendLine($"- Road surface scan: tolerance {RouteSurfaceScan.MaxRoadTerrainPenetration:0.00} m (PASS ≤, WARNING up to {RouteSurfaceScan.LedgeHeight:0.00} m, FAIL ≥ {RouteSurfaceScan.LedgeHeight:0.00} m); samples without a road surface under them: {rep.noSurface}.");
                foreach (var l in rep.ledgeList.Take(40)) info.AppendLine("  - ledge " + l);
            }
            C("Bridges on route", bridgesOnRoute, true);
            C("Tunnels on route", tunnelsOnRoute + " (none mapped between these stations in OSM)", true);
            info.AppendLine($"- Route roads without an OSM name: {unnamed} ways, {unnamedLen:0} m (station service roads etc.) — reported, not an error.");
            info.AppendLine($"- Road widths from OSM width=*: {route.roads.Count(r => r.widthFromOsm)}/{route.roads.Count} route ways; surfaces from OSM: {route.roads.Count(r => r.surfaceFromOsm)}; speed limits from OSM: {route.roads.Count(r => r.speedFromOsm)}.");

            // ---------- stops
            var stationStops = stops.Where(s => s.stopType == StopType.BusStation).ToArray();
            var realStops = stops.Where(s => s.stopType == StopType.BusStop).ToArray();
            bool ordered = true;
            for (int i = 1; i < stops.Length; i++) if (stops[i].distanceFromStartM < stops[i - 1].distanceFromStartM || stops[i].sequence != stops[i - 1].sequence + 1) ordered = false;
            int stopsOffRoute = 0;
            foreach (var s in stops) { int hint = -1; route.Project(s.transform.position, ref hint, out _, out float d); if (d > 6f) stopsOffRoute++; }
            C("Stations on route", stationStops.Length, stationStops.Length == 2);
            C("Real OSM bus stops on route", $"{realStops.Length} ({realStops.Count(s => s.hasOsmName)} named, {realStops.Count(s => !s.hasOsmName)} unnamed)", realStops.Length > 0);
            C("Stops ordered by route distance", ordered ? "yes" : "no", ordered);
            C("Stops not on the route road", stopsOffRoute, stopsOffRoute == 0);

            // ---------- world
            int badCols = 0, cols = 0;
            foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None)) { cols++; if (mc.sharedMesh == null || mc.bounds.size == Vector3.zero) badCols++; }
            int pink = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                foreach (var m in r.sharedMaterials) if (!m || !m.shader || !m.shader.isSupported || m.shader.name.Contains("InternalError")) { pink++; break; }
            var bus = Object.FindFirstObjectByType<BusController>();
            bool busOk = bus && bus.GetComponentInChildren<BoxCollider>() && bus.GetComponentsInChildren<WheelCollider>().Length == 4;
            C("Mesh colliders registered", $"{cols - badCols}/{cols}", badCols == 0);
            C("Renderers with missing/unsupported shaders (pink)", pink, pink == 0);
            C("Render pipeline assigned", GraphicsSettings.defaultRenderPipeline ? GraphicsSettings.defaultRenderPipeline.name : "NONE", GraphicsSettings.defaultRenderPipeline);
            C("Bus with body collider + 4 wheel colliders", busOk ? "yes" : "no", busOk);
            if (bus && startSt) C("Bus spawns inside the start station", $"{startSt.Distance(bus.transform.position):0.0} m from outline", startSt.Distance(bus.transform.position) <= 3f);
            C("MobileQuality in scene", Object.FindFirstObjectByType<MobileQuality>() ? "yes" : "no — run Prepare Kangra Scene For Mobile", true);

            // ---------- graphics foundation (materials / glass / probes)
            int glossyLayers = 0, layerCount = 0;
            foreach (var t in Terrain.activeTerrains)
                foreach (var l in t.terrainData.terrainLayers)
                {
                    if (!l) continue;
                    layerCount++;
                    if (l.smoothnessSource != TerrainLayerSmoothnessSource.Constant || l.smoothness > 0.4f) glossyLayers++;
                }
            C("Terrain layers with constant, matte smoothness (albedo-alpha smoothness = mirror-glossy ground)", $"{layerCount - glossyLayers}/{layerCount}", glossyLayers == 0);
            var mqv = Object.FindFirstObjectByType<MobileQuality>();
            bool variants = mqv && mqv.terrains != null && mqv.terrains.Length == Terrain.activeTerrains.Length && mqv.terrainLite != null && mqv.terrainLite.Length == mqv.terrains.Length;
            C("Terrain full/lite material variants wired for graphics profiles", variants ? $"{mqv.terrains.Length} terrains" : "no — run Bharat Bus > Graphics > Apply Graphics Foundation", variants);
            var busCam = Object.FindFirstObjectByType<BusCamera>();
            bool Pane(Material m) => m && m.shader && m.shader.name == "BharatBus/VehicleGlass";
            bool glassOk = busCam && Pane(busCam.glassOutside) && Pane(busCam.windscreenOutside) && !busCam.glassInside;
            C("Bus glass: VehicleGlass shader, both faces, no inside swap", glassOk ? "yes" : "no", glassOk);
            int probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).Count(p => p.mode == UnityEngine.Rendering.ReflectionProbeMode.Custom ? p.customBakedTexture : p.bakedTexture);
            C("Baked reflection probes at bus stations", probes, probes >= 2);

            // ---------- forest
            var forest = Object.FindFirstObjectByType<ForestRenderer>();
            int terrainTrees = 0; foreach (var t in Terrain.activeTerrains) terrainTrees += t.terrainData.treeInstanceCount;
            C("Terrain tree instances (should be 0: forest is GPU-instanced)", terrainTrees, terrainTrees == 0);
            C("ForestRenderer trees", forest ? forest.TotalTrees.ToString("N0") : "missing", forest && forest.TotalTrees > 0);
            var cam = Camera.main;
            if (forest && cam)
            {
                foreach (var q in new[] { 1f, 0.6f })
                {
                    ForestRenderer.QualityScale = q;
                    cam.Render();
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    for (int k = 0; k < 3; k++) cam.Render();
                    float ms = (float)sw.Elapsed.TotalMilliseconds / 3f;
                    info.AppendLine($"- Forest at quality {q} ({(q < 1f ? "mobile" : "desktop")}): {forest.LastVisibleInstances:N0} visible tree instances in {forest.LastVisibleChunks} chunks, {forest.LastDrawCalls} instanced draw calls; main camera render {ms:0.0} ms (editor CPU submit).");
                    C($"Main camera render, quality {q}", $"{ms:0.0} ms", ms < 100f);
                }
                ForestRenderer.QualityScale = 1f;
            }
            return Write(checks, info, checks.All(c => c.pass));
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        static (long, long) Key(Vector3 p) => ((long)Mathf.Round(p.x * 2f), (long)Mathf.Round(p.z * 2f));

        static bool Cross(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            float D(Vector3 p, Vector3 q, Vector3 r) => (q.x - p.x) * (r.z - p.z) - (q.z - p.z) * (r.x - p.x);
            float d1 = D(c, d, a), d2 = D(c, d, b), d3 = D(a, b, c), d4 = D(a, b, d);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }

        static bool Write(List<Check> checks, StringBuilder info, bool ok)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Kangra World Validation");
            sb.AppendLine();
            sb.AppendLine($"Generated {System.DateTime.Now:yyyy-MM-dd HH:mm}. Result: **{(ok ? "PASS" : "FAIL")}**");
            sb.AppendLine();
            sb.AppendLine("| Check | Value | Result |");
            sb.AppendLine("|---|---|---|");
            foreach (var c in checks) sb.AppendLine($"| {c.name} | {c.value} | {(c.pass ? "PASS" : "**FAIL**")} |");
            sb.AppendLine();
            sb.AppendLine("## Details");
            sb.Append(info);
            var route = Object.FindFirstObjectByType<RoutePath>();
            var stops = Object.FindObjectsByType<BusStop>(FindObjectsSortMode.None).OrderBy(s => s.sequence).ToArray();
            if (stops.Length > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Stops (in driving order)");
                sb.AppendLine("| # | Name | Type | OSM id | Lat | Lon | Distance | Road (OSM way) |");
                sb.AppendLine("|---|---|---|---|---|---|---|---|");
                foreach (var s in stops)
                {
                    var ri = route ? route.RoadAt(s.distanceFromStartM) : null;
                    string road = ri == null ? "" : $"{(string.IsNullOrEmpty(ri.name) ? "(unnamed " + ri.highway + ")" : ri.name)} {ri.refTag} ({ri.wayId})";
                    sb.AppendLine($"| {s.sequence} | {s.stopName}{(s.hasOsmName ? "" : " *(no OSM name)*")} | {s.stopType} | {s.osmId} | {s.latitude:0.00000} | {s.longitude:0.00000} | {s.distanceFromStartM / 1000f:0.00} km | {road} |");
                }
            }
            if (route && route.roads.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Route roads (in driving order)");
                sb.AppendLine("| OSM way | Name | Ref | Type | Lanes | Width | Surface | Max speed | Bridge |");
                sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
                var seen = new HashSet<int>();
                foreach (int k in route.pointRoad)
                {
                    if (!seen.Add(k)) continue;
                    var r = route.roads[k];
                    sb.AppendLine($"| {r.wayId} | {r.name} | {r.refTag} | {r.highway} | {r.lanes}{(r.lanesFromOsm ? "" : " (est.)")} | {r.widthM:0.0} m{(r.widthFromOsm ? "" : " (est.)")} | {r.surface} | {(r.speedFromOsm ? r.maxSpeedKmh.ToString("0") + " km/h" : "—")} | {(r.bridge ? "yes" : "")} |");
                }
            }
            sb.AppendLine();
            sb.AppendLine("Data: © OpenStreetMap contributors (ODbL); elevation © DLR/ESA Copernicus GLO-30. Classes: REAL_DATA (OSM/DEM values), DERIVED (computed from them), APPROXIMATION (procedural where the source has no detail).");
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, sb.ToString());
            Debug.Log($"[Validate] {(ok ? "PASS" : "FAIL")}: {checks.Count(c => c.pass)}/{checks.Count} checks passed → {ReportPath}\n" + string.Join("\n", checks.Where(c => !c.pass).Select(c => $"FAIL {c.name}: {c.value}")));
            return ok;
        }
    }

    /// <summary>
    /// Route surface scan shared by the validator and the M0b tests. Every 1 m along the route:
    ///  - carriageway: full width every 0.5 m (both wheel paths and the centre); anything standing above the route's
    ///    own road surface (terrain, a joining road, an apron) is a penetration
    ///  - edges: road edge and shoulder edge, terrain against the highest road surface there
    /// PASS ≤ MaxRoadTerrainPenetration, WARNING below LedgeHeight, FAIL ≥ LedgeHeight.
    /// </summary>
    public static class RouteSurfaceScan
    {
        public static float MaxRoadTerrainPenetration = 0.05f;
        public static float LedgeHeight = 0.15f;

        public class Result
        {
            public int samples, warn, fail; public float worst = float.NegativeInfinity; public string worstAt = "";
            public void Add(float pen, string where)
            {
                samples++;
                if (pen > worst) { worst = pen; worstAt = where; }
                if (pen >= LedgeHeight) fail++; else if (pen > MaxRoadTerrainPenetration) warn++;
            }
        }

        public class Report
        {
            public Result wheel = new Result(), edge = new Result(), junction = new Result(), isbt = new Result(), kangra = new Result(), stops = new Result();
            public int ledgeSites, terrainLedges, junctionSites, noSurface;
            public List<string> ledgeList = new List<string>();
        }

        static readonly RaycastHit[] hits = new RaycastHit[24];

        /// <summary>Point at (s, lateral) in a SMOOTHED route frame. RoutePath.Sample uses each segment's own
        /// direction, so lateral offsets jump sideways at every route vertex on a bend; that shows up as a fake
        /// "step" on a graded road. Direction here = route over ±2 m, so sample lines move continuously.</summary>
        static Vector3 At(RoutePath route, float s, float lat)
        {
            route.Sample(s, 0f, out var c, out _);
            route.Sample(Mathf.Max(0f, s - 2f), 0f, out var a, out _);
            route.Sample(Mathf.Min(route.Length, s + 2f), 0f, out var b, out _);
            var f = b - a; f.y = 0;
            if (f.sqrMagnitude < 1e-6f) return c;
            var right = Vector3.Cross(Vector3.up, f.normalized);
            return c + right * lat;
        }

        static int Cast(Vector3 p, Transform bus)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 4f, Vector3.down, hits, 8f, ~0, QueryTriggerInteraction.Ignore);
            int k = 0;
            for (int i = 0; i < n; i++) if (!(bus && hits[i].transform.IsChildOf(bus))) hits[k++] = hits[i];
            return k;
        }

        /// <summary>Topmost surface under a point (one hit per collider is enough: we want the top), and the
        /// highest road surface at or below it. Hits more than 3 m under / 2.5 m over the reference are ignored.</summary>
        static bool Top(Vector3 p, Transform bus, out float top, out bool topIsTerrain, out float roadBelow, out string name)
        {
            int n = Cast(p, bus);
            top = float.NegativeInfinity; roadBelow = float.NegativeInfinity; topIsTerrain = false; name = null;
            for (int i = 0; i < n; i++)
            {
                float y = hits[i].point.y;
                if (y < p.y - 3f || y > p.y + 2.5f) continue;
                if (y > top) { top = y; topIsTerrain = hits[i].collider is TerrainCollider; name = hits[i].collider.name; }
            }
            if (top == float.NegativeInfinity) return false;
            for (int i = 0; i < n; i++)
            {
                float y = hits[i].point.y;
                if (hits[i].collider.name.StartsWith("Road_") && y <= top + 1e-4f && y > p.y - 3f) roadBelow = Mathf.Max(roadBelow, y);
            }
            return true;
        }

        /// <summary>
        /// Physical surface scan along the route. For each wheel-path line (lateral ±(width/2 − 0.5 m), 0.5 m apart),
        /// every 0.5 m along the route, the TOPMOST surface is sampled (that is what a tyre touches):
        ///  - penetration: terrain is the top surface while a road lies under it (terrain through the road)
        ///  - step along: the top surface jumps between consecutive samples by more than the route grade explains
        ///  - step across: the top surface jumps between neighbouring wheel-path lines
        /// The sample value is the largest of the three; PASS ≤ tolerance, WARNING &lt; LedgeHeight, FAIL ≥ LedgeHeight.
        /// </summary>
        public static Report Run(RoutePath route, Transform bus)
        {
            var rep = new Report();
            route.Build();
            var stations = Object.FindObjectsByType<BusStationInfo>(FindObjectsSortMode.None);
            var stops = Object.FindObjectsByType<BusStop>(FindObjectsSortMode.None).Select(b => b.transform.position).ToArray();
            float lastLedge = -10f, lastJunction = -100f;
            const float ds = 0.5f, dl = 0.5f;
            float[] prevTop = null; float prevRouteY = 0; float[] prevLat = null;
            for (float s = 2f; s < route.Length - 2f; s += ds)
            {
                var info = route.RoadAt(s);
                float w = info != null && info.widthM > 1f ? info.widthM : 6.4f;
                // at a width change (e.g. two-lane road splitting into a one-lane leg) use the narrower carriageway:
                // the lane that ends there is not driven through
                foreach (float o in new[] { -2f, 2f })
                {
                    var ni = route.RoadAt(Mathf.Clamp(s + o, 0f, route.Length));
                    if (ni != null && ni.widthM > 1f) w = Mathf.Min(w, ni.widthM);
                }
                float sw = RoadDressing.ShoulderWidth(info != null ? info.highway : "primary");
                route.Sample(s, 0f, out var c, out _);
                Result zone = null;
                foreach (var st in stations)
                    if (st.Contains(c) || Vector3.Distance(c, st.accessPoint) < 40f) zone = st.isRouteStart ? rep.isbt : rep.kangra;
                bool nearStop = stops.Any(q => Vector3.Distance(q, c) < 20f);
                float half = Mathf.Max(0.5f, w * 0.5f - 0.5f);
                int nl = Mathf.FloorToInt(2f * half / dl) + 1;
                var lats = new float[nl]; var tops = new float[nl];
                float worstHere = float.NegativeInfinity; string what = null; bool junction = false;
                for (int j = 0; j < nl; j++)
                {
                    float lat = -half + j * dl; lats[j] = lat;
                    var p = At(route, s, lat);
                    if (!Top(p, bus, out float top, out bool terr, out float road, out string nm)) { tops[j] = float.NaN; rep.noSurface++; continue; }
                    tops[j] = top;
                    int n = Cast(p, bus);
                    for (int i = 0; i < n; i++) { float y = hits[i].point.y; if (hits[i].collider.name.StartsWith("Road_") && y < top - 0.01f && y > top - 2.5f) junction = true; }
                    float pen = terr && road > float.NegativeInfinity ? top - road : 0f;           // terrain through the road
                    float along = 0f;
                    if (prevTop != null && prevLat != null && prevLat.Length == nl && !float.IsNaN(prevTop[j]))
                        along = Mathf.Abs((top - prevTop[j]) - (c.y - prevRouteY));             // step beyond the route grade
                    float across = j > 0 && !float.IsNaN(tops[j - 1]) ? Mathf.Abs(top - tops[j - 1]) : 0f;
                    float v = Mathf.Max(pen, Mathf.Max(along, across));
                    string where = $"{s:0.0} m lat {lat:+0.0;-0.0} ({nm}; {(v == pen ? "terrain through road" : v == along ? "step along" : "step across")})";
                    rep.wheel.Add(v, where);
                    zone?.Add(v, where);
                    if (nearStop) rep.stops.Add(v, where);
                    if (v > worstHere) { worstHere = v; what = where; }
                }
                prevTop = tops; prevLat = lats; prevRouteY = c.y;
                if (junction)
                {
                    if (s - lastJunction > 15f) rep.junctionSites++;
                    lastJunction = s;
                    rep.junction.Add(Mathf.Max(0f, worstHere), what ?? $"{s:0} m");
                }
                if (worstHere >= LedgeHeight)
                {
                    if (s - lastLedge > 2f) { rep.ledgeSites++; if (what.Contains("terrain through")) rep.terrainLedges++; rep.ledgeList.Add($"{worstHere:0.00} m at {what}"); }
                    lastLedge = s;
                }
                if (Mathf.Abs(s - Mathf.Round(s)) > 0.01f) continue;     // edges every 1 m
                foreach (float lat in new[] { -w * 0.5f, w * 0.5f, -(w * 0.5f + sw), w * 0.5f + sw })
                {
                    var p = At(route, s, lat);
                    int n = Cast(p, bus);
                    float road = float.NegativeInfinity, terr = float.NegativeInfinity;
                    for (int i = 0; i < n; i++)
                    {
                        float y = hits[i].point.y;
                        if (Mathf.Abs(y - p.y) > 2.5f) continue;
                        if (hits[i].collider.name.StartsWith("Road_")) road = Mathf.Max(road, y);
                        else if (hits[i].collider is TerrainCollider) terr = Mathf.Max(terr, y);
                    }
                    if (road == float.NegativeInfinity || terr == float.NegativeInfinity) continue;
                    rep.edge.Add(terr - road, $"{s:0} m lat {lat:+0.0;-0.0}");
                }
            }
            return rep;
        }
    }
}
