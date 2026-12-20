using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// P5-05 (design/gdd/routes.md): builds the extra Kangra routes as <see cref="RouteVariant"/> assets from the same
    /// OSM extract, projection, road graph and curve code as the main route (<see cref="OSMImporter"/>), on the road
    /// meshes already in the scene. Nothing in the scene is changed: a temporary RoutePath is used and removed.
    /// Unlike the main route import, one-way ways are respected (a return trip is its own path), and only roads a bus
    /// uses are allowed (no residential, living-street or track; service ways only as a last resort near stations).
    /// </summary>
    public partial class OSMImporter
    {
        /// <summary>One route to build: from the ISBT or an OSM stop node to the ISBT or an OSM stop node.</summary>
        public class VariantSpec
        {
            public string id, origin, destination;
            public long fromStop, toStop;   // OSM node ids of highway=bus_stop; 0 = Dharamshala ISBT
            public VariantSpec(string id, string origin, string destination, long fromStop, long toStop)
            { this.id = id; this.origin = origin; this.destination = destination; this.fromStop = fromStop; this.toStop = toStop; }
        }

        /// <summary>The approved routes (REAL_DATA: OSM node ids of the terminal stops, MapData/kangra.osm).</summary>
        public static readonly VariantSpec[] Variants =
        {
            new VariantSpec("isbt_fatehpur", "Dharamshala ISBT", "Fatehpur", 0, 2378804062),
            new VariantSpec("fatehpur_isbt", "Fatehpur", "Dharamshala ISBT", 2378804062, 0),
            new VariantSpec("isbt_gharoh", "Dharamshala ISBT", "Gharoh", 0, 442023024),
            new VariantSpec("gharoh_isbt", "Gharoh", "Dharamshala ISBT", 442023024, 0),
        };

        public const string VariantFolder = "Assets/BharatBus/Resources/Routes";
        const string IsbtName = "Dharamshala ISBT Bus Stand";

        // bus roads and their Dijkstra cost per metre (prefer the main roads a bus service uses)
        static readonly Dictionary<string, float> BusCost = new Dictionary<string, float>
        {
            {"trunk",1f},{"primary",1f},{"trunk_link",1f},{"primary_link",1f},
            {"secondary",1.2f},{"secondary_link",1.2f},{"tertiary",1.3f},{"tertiary_link",1.3f},
            {"unclassified",2.5f},{"service",6f},
        };
        static readonly Dictionary<string, NavRoadClass> NavClasses = new Dictionary<string, NavRoadClass>
        {
            {"motorway",NavRoadClass.Major},{"trunk",NavRoadClass.Major},{"motorway_link",NavRoadClass.Major},{"trunk_link",NavRoadClass.Major},
            {"primary",NavRoadClass.Primary},{"primary_link",NavRoadClass.Primary},
            {"secondary",NavRoadClass.Secondary},{"secondary_link",NavRoadClass.Secondary},
            {"tertiary",NavRoadClass.Tertiary},{"tertiary_link",NavRoadClass.Tertiary},
            {"unclassified",NavRoadClass.Minor},{"residential",NavRoadClass.Minor},{"living_street",NavRoadClass.Minor},
            {"service",NavRoadClass.Service},{"track",NavRoadClass.Service},
        };

        static double WorldConst(string name)
        {
            var f = typeof(KangraWorldBuilder).GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            if (f == null) throw new Exception("KangraWorldBuilder." + name + " not found");
            return Convert.ToDouble(f.IsLiteral ? f.GetRawConstantValue() : f.GetValue(null));
        }

        [MenuItem("Bharat Bus/Routes/Build Route Variants")]
        static void BuildVariantsMenu() => Debug.Log(BuildVariants());

        /// <summary>Builds every route in <see cref="Variants"/> into <see cref="VariantFolder"/>. Needs HP_Kangra open in Edit Mode.</summary>
        public static string BuildVariants()
        {
            if (EditorApplication.isPlaying) return "stop Play Mode first";
            var sceneRoute = UnityEngine.Object.FindFirstObjectByType<RoutePath>();
            var terrainGo = GameObject.Find("Terrain_Kangra");
            if (!sceneRoute || !terrainGo) return "open HP_Kangra first (needs RoutePath and Terrain_Kangra)";
            var imp = CreateInstance<OSMImporter>();
            try
            {
                // the same settings as the world import (KangraWorldBuilder.RunOsmImport), so the projection is identical
                imp.osmPath = Path.Combine("MapData", "kangra.osm");
                imp.south = WorldConst("S"); imp.west = WorldConst("W"); imp.north = WorldConst("N"); imp.east = WorldConst("E");
                imp.worldScale = 1f; imp.terrain = terrainGo.GetComponent<Terrain>(); imp.fitToTerrain = true;
                imp.routeMatch = "503"; imp.maxGradePercent = 12f;
                imp.Parse();
                imp.wayById = new Dictionary<long, Way>();
                foreach (var w in imp.ways) imp.wayById[w.id] = w;
                imp.graph = imp.BuildGraph();
                imp.stations = imp.CollectStations();
                imp.startStation = imp.FindStation(IsbtName);
                if (imp.startStation == null) return "ISBT station not found in OSM";
                imp.BuildNodeDegree();
                if (!AssetDatabase.IsValidFolder(VariantFolder)) { Directory.CreateDirectory(VariantFolder); AssetDatabase.Refresh(); }
                var log = new StringBuilder();
                foreach (var spec in Variants) log.AppendLine(imp.BuildVariant(spec, sceneRoute));
                AssetDatabase.SaveAssets();
                return log.ToString().TrimEnd();
            }
            finally { DestroyImmediate(imp); }
        }

        long StopGraphNode(long stopNode)
        {
            var p = P(stopNode); long best = 0; float bd = float.MaxValue;
            foreach (var kv in graph)
            {
                if (!kv.Value.Any(e => wayById.TryGetValue(e.way, out var w) && w.tags.TryGetValue("highway", out var h) && BusCost.ContainsKey(h) && h != "service")) continue;
                float d = Flat(P(kv.Key) - p); if (d < bd) { bd = d; best = kv.Key; }
            }
            return best;
        }

        /// <summary>True when the way may be driven from node u to node v (OSM oneway=yes / -1 respected).</summary>
        bool Allowed(Way w, long u, long v)
        {
            if (!w.tags.TryGetValue("oneway", out var ow) || ow == "no") return true;
            int iu = -1, iv = -1;
            for (int k = 0; k + 1 < w.refs.Count; k++)
            {
                if (w.refs[k] == u && w.refs[k + 1] == v) { iu = k; iv = k + 1; break; }
                if (w.refs[k] == v && w.refs[k + 1] == u) { iu = k + 1; iv = k; break; }
            }
            if (iu < 0) return false;
            if (ow == "yes" || ow == "true" || ow == "1") return iv > iu;
            if (ow == "-1") return iv < iu;
            return true;
        }

        string BuildVariant(VariantSpec spec, RoutePath sceneRoute)
        {
            long start = spec.fromStop == 0 ? startStation.access : StopGraphNode(spec.fromStop);
            long end = spec.toStop == 0 ? startStation.access : StopGraphNode(spec.toStop);
            // ---- directed shortest path over bus roads
            var cost = new Dictionary<long, float> { [start] = 0f };
            var prev = new Dictionary<long, (long node, long way)>();
            var heap = new SortedSet<(float c, long n)> { (0f, start) };
            while (heap.Count > 0)
            {
                var (c, u) = heap.Min; heap.Remove(heap.Min);
                if (c > cost[u]) continue;
                if (u == end) break;
                foreach (var e in graph[u])
                {
                    var w = wayById[e.way];
                    if (!w.tags.TryGetValue("highway", out var hw) || !BusCost.TryGetValue(hw, out float m) || !Allowed(w, u, e.to)) continue;
                    float nc = c + e.len * m;
                    if (cost.TryGetValue(e.to, out float old) && nc >= old) continue;
                    if (cost.ContainsKey(e.to)) heap.Remove((old, e.to));
                    cost[e.to] = nc; prev[e.to] = (u, e.way); heap.Add((nc, e.to));
                }
            }
            if (!cost.ContainsKey(end)) return $"{spec.id}: NOT BUILT, no legal path on bus roads";
            var chain = new List<long> { end }; var edgeWay = new List<long>();
            while (chain[chain.Count - 1] != start) { var pr = prev[chain[chain.Count - 1]]; edgeWay.Add(pr.way); chain.Add(pr.node); }
            chain.Reverse(); edgeWay.Reverse();

            // ---- points: the same curve, relaxation and road-surface heights as OSMImporter.BuildRoute
            var tmp = new GameObject("RouteVariant_build");
            tmp.transform.SetParent(sceneRoute.transform.parent, false);
            tmp.transform.localPosition = sceneRoute.transform.localPosition; tmp.transform.localRotation = sceneRoute.transform.localRotation; tmp.transform.localScale = sceneRoute.transform.localScale;
            try
            {
                var route = tmp.AddComponent<RoutePath>();
                var pts = CurveAlong(chain, edgeWay, route, out var pr2, out int onRoad);
                for (int i = 0; i < pts.Count; i++) pts[i] = tmp.transform.InverseTransformPoint(pts[i]);
                route.points = pts; route.pointRoad = pr2; route.loop = false; route.Build();

                var v = ScriptableObject.CreateInstance<RouteVariant>();
                v.id = spec.id; v.origin = spec.origin; v.destination = spec.destination;
                v.routeName = $"{spec.origin} → {spec.destination}";
                v.startsAtIsbt = spec.fromStop == 0; v.endsAtIsbt = spec.toStop == 0;
                v.points = pts; v.pointRoad = pr2; v.roads = route.roads; v.lengthM = route.Length;
                v.stops = VariantStops(route, spec);
                VariantJunctions(v, new HashSet<long>(edgeWay));
                var ways = new List<long>(); foreach (var w in edgeWay) if (ways.Count == 0 || ways[ways.Count - 1] != w) ways.Add(w);
                v.source = $"Built {DateTime.Now:yyyy-MM-dd HH:mm} by Bharat Bus/Routes/Build Route Variants from MapData/kangra.osm " +
                           $"(© OpenStreetMap contributors, ODbL). Path over {route.roads.Count} real OSM ways (REAL_DATA), in order: {string.Join(", ", ways)}. " +
                           "Curve and heights from the built road surface (DERIVED). Stops: OSM highway=bus_stop nodes (REAL_DATA); distance and side DERIVED.";
                string path = $"{VariantFolder}/{spec.id}.asset";
                var old = AssetDatabase.LoadAssetAtPath<RouteVariant>(path);
                if (old) { EditorUtility.CopySerialized(v, old); EditorUtility.SetDirty(old); DestroyImmediate(v); v = old; }
                else AssetDatabase.CreateAsset(v, path);
                return $"{spec.id}: {v.lengthM / 1000f:0.00} km, {pts.Count} points ({100f * onRoad / Mathf.Max(1, pts.Count):0}% on a road surface), {route.roads.Count} OSM ways, {v.stops.Count} stops, {v.junctions.Length} junctions";
            }
            finally { DestroyImmediate(tmp); }
        }

        /// <summary>Points along a node chain: the code of <see cref="BuildRoute"/> (same control points, sample step,
        /// relaxation and road-surface heights), so the route lies on the existing road meshes.</summary>
        List<Vector3> CurveAlong(List<long> chain, List<long> edgeWay, RoutePath route, out List<int> pr2, out int onRoad)
        {
            var roadIndex = new Dictionary<long, int>();
            var pts = new List<Vector3>(); pr2 = new List<int>();
            var nodeAt = new List<(long node, int at)>(); var wayEndAt = new List<(long node, int at)>();
            for (int k = 1; k < chain.Count; k++)
            {
                long wid = edgeWay[k - 1];
                if (!roadIndex.TryGetValue(wid, out int ri)) { roadIndex[wid] = ri = route.roads.Count; route.roads.Add(RoadInfoFor(wayById[wid])); }
                Vector3 a = P(chain[k - 1]), b = P(chain[k]);
                float len = Flat(b - a);
                var wy = wayById[wid];
                int ia = -1, ib = -1;
                for (int q2 = 0; q2 + 1 < wy.refs.Count; q2++)
                {
                    if (wy.refs[q2] == chain[k - 1] && wy.refs[q2 + 1] == chain[k]) { ia = q2; ib = q2 + 1; break; }
                    if (wy.refs[q2] == chain[k] && wy.refs[q2 + 1] == chain[k - 1]) { ia = q2 + 1; ib = q2; break; }
                }
                Vector3 p0, p3; float bend;
                if (ia >= 0)
                {
                    int lo = Mathf.Min(ia, ib);
                    WayCtrl(wy, lo, out var c0, out var c3);
                    if (ib > ia) { p0 = c0; p3 = c3; } else { p0 = c3; p3 = c0; }
                    bend = Mathf.Max(WayBend(wy, lo), WayBend(wy, lo + 1));
                }
                else { p0 = a * 2f - b; p3 = b * 2f - a; bend = 0f; }
                float st = bend > 8f ? 1.5f : 4f;
                int n = Mathf.Max(1, Mathf.CeilToInt(len / st));
                nodeAt.Add((chain[k - 1], pts.Count));
                if (k >= 2 && edgeWay[k - 2] != wid) wayEndAt.Add((chain[k - 1], pts.Count));
                if (wy.refs.Count > 0 && (wy.refs[0] == chain[k - 1] || wy.refs[wy.refs.Count - 1] == chain[k - 1])) wayEndAt.Add((chain[k - 1], pts.Count));
                for (int j = 0; j < n; j++)
                {
                    var q = j == 0 || len < 0.05f ? a : CentripetalCR(p0, a, b, p3, j / (float)n);
                    q.y = Mathf.Lerp(a.y, b.y, j / (float)n);
                    pts.Add(q); pr2.Add(ri);
                }
                if (k == chain.Count - 1) { nodeAt.Add((chain[k], pts.Count)); pts.Add(b); pr2.Add(ri); }
            }
            var fix = new bool[pts.Count];
            foreach (var (node, at) in nodeAt) if (nodeDegree.TryGetValue(node, out int dg) && dg > 1) fix[at] = true;
            fix[0] = true; fix[pts.Count - 1] = true;
            foreach (var (node, at) in wayEndAt) fix[at] = true;
            RelaxTightBends(pts, fix);
            for (int i = 0; i < pts.Count; i++) pts[i] = new Vector3(pts[i].x, GroundY(pts[i]), pts[i].z);
            if (fitToTerrain && terrain) SmoothHeights(pts);
            Physics.SyncTransforms();
            onRoad = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                float best = float.NegativeInfinity;
                foreach (var h in Physics.RaycastAll(pts[i] + Vector3.up * 80f, Vector3.down, 200f))
                {
                    var par = h.collider.transform.parent;
                    if (par && par.name == "Roads" && h.point.y > best) best = h.point.y;
                }
                if (!float.IsNegativeInfinity(best)) { pts[i] = new Vector3(pts[i].x, best, pts[i].z); onRoad++; }
            }
            return pts;
        }

        /// <summary>OSM bus stops along the route: the importer's rule (≤ busStopMaxDistance from the path, one per 60 m,
        /// left side and named preferred), none inside the ISBT approach, and the terminal stop always last.</summary>
        List<RouteVariant.Stop> VariantStops(RoutePath route, VariantSpec spec)
        {
            float L = route.Length;
            float startClear = spec.fromStop == 0 ? EdgeS(route, startStation, true) + 120f : 0f;
            float endClear = spec.toStop == 0 ? EdgeS(route, startStation, false) - 120f : L;
            var cand = new List<(long id, float s, float lat, Dictionary<string, string> t)>();
            foreach (var kv in nodeTags)
            {
                if (kv.Value.TryGetValue("amenity", out var am) && am == "bus_station") continue;
                if (kv.Key == spec.fromStop || kv.Key == spec.toStop) continue;
                int hint = -1;
                float s = route.Project(P(kv.Key), ref hint, out float lat, out float dist);
                if (dist > busStopMaxDistance || s < startClear || s > endClear) continue;
                cand.Add((kv.Key, s, lat, kv.Value));
            }
            // the terminal stops themselves
            foreach (long id in new[] { spec.fromStop, spec.toStop })
            {
                if (id == 0 || !nodeTags.TryGetValue(id, out var t)) continue;
                int hint = -1; float s = route.Project(P(id), ref hint, out float lat, out _);
                cand.Add((id, s, lat, t));
            }
            cand.Sort((a, b) => a.s.CompareTo(b.s));
            var kept = new List<(long id, float s, float lat, Dictionary<string, string> t)>();
            foreach (var c in cand)
            {
                int k = kept.FindIndex(x => Mathf.Abs(x.s - c.s) < 60f);
                if (k < 0) { kept.Add(c); continue; }
                if (kept[k].id == spec.fromStop || kept[k].id == spec.toStop) continue;           // terminals always stay
                if (c.id == spec.fromStop || c.id == spec.toStop) { kept[k] = c; continue; }
                bool cLeft = c.lat < 0f, kLeft = kept[k].lat < 0f;
                bool cNamed = c.t.ContainsKey("name"), kNamed = kept[k].t.ContainsKey("name");
                if ((cLeft && !kLeft) || (cLeft == kLeft && cNamed && !kNamed)) kept[k] = c;
            }
            var list = new List<RouteVariant.Stop>();
            foreach (var c in kept)
            {
                bool named = c.t.TryGetValue("name:en", out var en) | c.t.TryGetValue("name", out var nm);
                string name = !string.IsNullOrEmpty(en) ? en : !string.IsNullOrEmpty(nm) ? nm : $"Unnamed stop (OSM {c.id})";
                int hint = -1; route.Project(P(c.id), ref hint, out _, out _);
                long way = route.roads[route.pointRoad[Mathf.Clamp(hint, 0, route.pointRoad.Count - 1)]].wayId;
                list.Add(new RouteVariant.Stop
                {
                    name = name, hindiName = c.t.TryGetValue("name:hi", out var hi) ? hi : "", osmId = c.id, wayId = way, named = named,
                    latitude = nodes[c.id].lat, longitude = nodes[c.id].lon, s = Mathf.Clamp(c.s, 0f, L), lateral = c.lat,
                });
            }
            return list;
        }

        /// <summary>Junctions of this route: its OSM nodes shared with a drivable way it does not use, with the direction
        /// of each such branch over its first ~25 m (the algorithm of NavigationDataBuilder, on this route's ways).</summary>
        void VariantJunctions(RouteVariant v, HashSet<long> routeWays)
        {
            var at = new Dictionary<long, List<(Way w, int i)>>();
            foreach (var w in ways)
            {
                if (!w.tags.TryGetValue("highway", out var hw) || !NavClasses.ContainsKey(hw)) continue;
                for (int i = 0; i < w.refs.Count; i++)
                {
                    if (!at.TryGetValue(w.refs[i], out var l)) at[w.refs[i]] = l = new List<(Way, int)>();
                    l.Add((w, i));
                }
            }
            Vector2 Q(long id) { var p = P(id); return new Vector2(p.x, p.z); }
            var junctions = new List<NavMapData.Junction>(); var branches = new List<NavMapData.Branch>(); var done = new HashSet<long>();
            foreach (long wid in routeWays)
            {
                var w = wayById[wid];
                foreach (long nid in w.refs)
                {
                    if (done.Contains(nid) || !at.TryGetValue(nid, out var list) || !nodes.ContainsKey(nid)) continue;
                    if (!list.Any(a => !routeWays.Contains(a.w.id))) continue;
                    done.Add(nid);
                    var jp = Q(nid); int b0 = branches.Count;
                    foreach (var (bw, bi) in list)
                    {
                        if (routeWays.Contains(bw.id)) continue;
                        var cls = NavClasses[bw.tags["highway"]];
                        string bname = bw.tags.TryGetValue("name", out var nn) ? nn : "";
                        foreach (int nb in new[] { bi - 1, bi + 1 })
                        {
                            if (nb < 0 || nb >= bw.refs.Count || !nodes.ContainsKey(bw.refs[nb])) continue;
                            int k = nb; Vector2 q = Q(bw.refs[nb]);
                            while ((q - jp).magnitude < 25f && k + (nb - bi) >= 0 && k + (nb - bi) < bw.refs.Count && nodes.ContainsKey(bw.refs[k + (nb - bi)])) { k += nb - bi; q = Q(bw.refs[k]); }
                            var d = q - jp; if (d.sqrMagnitude < 1e-4f) continue;
                            branches.Add(new NavMapData.Branch { dir = d.normalized, cls = cls, name = bname });
                        }
                    }
                    junctions.Add(new NavMapData.Junction { nodeId = nid, pos = jp, branchStart = b0, branchCount = branches.Count - b0 });
                }
            }
            v.junctions = junctions.ToArray(); v.branches = branches.ToArray();
        }
    }
}

namespace BharatBus.EditorTools
{
    /// <summary>
    /// P5-05 validation of every <see cref="RouteVariant"/> against the main route's checks (WorldValidator): path on a
    /// road surface, no gaps / duplicates / self-intersections, nothing solid in the bus's way, the M0b surface scan
    /// (ledges, wheel tracks, edges, junctions), stops on the route road, steepest grade. Writes Docs/ROUTE_VALIDATION.md.
    /// </summary>
    public static class RouteVariantValidator
    {
        public const string ReportPath = "Docs/ROUTE_VALIDATION.md";

        [MenuItem("Bharat Bus/Routes/Validate Route Variants")]
        static void Menu() { bool ok = Run(out string s); EditorUtility.DisplayDialog("Route validation", (ok ? "PASS" : "FAIL") + "\n\n" + s, "OK"); }

        public static string RunText() { bool ok = Run(out string s); return (ok ? "PASS" : "FAIL") + "\n" + s; }

        public const string BusAccessPath = "MapData/derived/bus_access.csv";

        /// <summary>R5 bus-access table (way id → status, reasons), or null when it has not been generated.</summary>
        public static Dictionary<long, (string status, string reasons)> BusAccess()
        {
            if (!System.IO.File.Exists(BusAccessPath)) return null;
            var d = new Dictionary<long, (string, string)>();
            foreach (var line in System.IO.File.ReadAllLines(BusAccessPath))
            {
                if (line.StartsWith("#") || line.StartsWith("way_id")) continue;
                var f = SplitCsv(line); if (f.Count < 6 || !long.TryParse(f[0], out long id)) continue;
                d[id] = (f[4], f[5]);
            }
            return d;
        }

        static List<string> SplitCsv(string line)
        {
            var r = new List<string>(); var sb = new StringBuilder(); bool q = false;
            foreach (char ch in line)
            {
                if (ch == '"') q = !q;
                else if (ch == ',' && !q) { r.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(ch);
            }
            r.Add(sb.ToString()); return r;
        }

        public static bool Run(out string summary)
        {
            var sceneRoute = Object.FindFirstObjectByType<RoutePath>();
            var busT = Object.FindFirstObjectByType<BusController>()?.transform;
            var terrain = GameObject.Find("Terrain_Kangra")?.GetComponent<Terrain>();
            var md = new StringBuilder(); var sum = new StringBuilder(); bool allOk = true;
            md.AppendLine("# Route Validation (P5-05)").AppendLine();
            md.AppendLine($"Generated {System.DateTime.Now:yyyy-MM-dd HH:mm} by `Bharat Bus/Routes/Validate Route Variants` in the Editor, on the road meshes of `HP_Kangra`. " +
                          "Design: `design/gdd/routes.md`. The same checks as `Docs/KANGRA_WORLD_VALIDATION.md` for the main route.").AppendLine();
            if (!sceneRoute || !terrain) { summary = "open HP_Kangra first"; return false; }
            var variants = AssetDatabase.FindAssets("t:RouteVariant", new[] { OSMImporter.VariantFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<RouteVariant>(AssetDatabase.GUIDToAssetPath(g))).OrderBy(v => v.id).ToList();
            if (variants.Count == 0) { summary = "no route variants built"; return false; }
            Physics.SyncTransforms();
            foreach (var v in variants)
            {
                var checks = new List<(string name, string value, bool pass)>(); var ledges = new List<string>();
                void C(string n, object val, bool pass) => checks.Add((n, val?.ToString(), pass));
                var tmp = new GameObject("RouteVariant_validate");
                tmp.transform.SetParent(sceneRoute.transform.parent, false);
                tmp.transform.localPosition = sceneRoute.transform.localPosition; tmp.transform.localRotation = sceneRoute.transform.localRotation; tmp.transform.localScale = sceneRoute.transform.localScale;
                try
                {
                    var route = tmp.AddComponent<RoutePath>();
                    route.points = new List<Vector3>(v.points); route.pointRoad = new List<int>(v.pointRoad); route.roads = v.roads; route.Build();
                    // R5: every OSM way of the route must be BUS_OK in MapData/derived/bus_access.csv (DERIVED, Tools/Audit/bus_access.py)
                    var access = BusAccess();
                    if (access != null)
                    {
                        var bad = route.roads.Where(r => access.TryGetValue(r.wayId, out var st) && st.status != "BUS_OK").Select(r => $"{r.wayId} {r.highway} ({access[r.wayId].reasons})").Distinct().ToList();
                        C("Only bus-suitable roads (bus_access.csv)", bad.Count == 0 ? "all ways BUS_OK" : string.Join("; ", bad.Take(5)), bad.Count == 0);
                    }
                    int n = route.Count, gaps = 0, invalidY = 0, offRoad = 0, dup = 0, selfX = 0;
                    var pts = new Vector3[n];
                    for (int i = 0; i < n; i++) pts[i] = tmp.transform.TransformPoint(route.points[i]);
                    var segSet = new HashSet<(long, long, long, long)>();
                    for (int i = 0; i < n; i++)
                    {
                        var p = pts[i]; var ri = route.roads[route.pointRoad[i]];
                        float ty = terrain.SampleHeight(p) + terrain.transform.position.y;
                        if (float.IsNaN(p.y) || (Mathf.Abs(ty - p.y) > 15f && !ri.bridge)) invalidY++;
                        bool hit = false;
                        foreach (var h in Physics.RaycastAll(p + Vector3.up * 30f, Vector3.down, 60f)) { var par = h.collider.transform.parent; if (par && par.name == "Roads") { hit = true; break; } }
                        if (!hit) offRoad++;
                        if (i > 0)
                        {
                            if (Vector3.Distance(Flat(pts[i - 1]), Flat(p)) > 6f) gaps++;
                            var a = Key(pts[i - 1]); var b = Key(p);
                            var k = a.Item1 < b.Item1 || (a.Item1 == b.Item1 && a.Item2 <= b.Item2) ? (a.Item1, a.Item2, b.Item1, b.Item2) : (b.Item1, b.Item2, a.Item1, a.Item2);
                            if (!segSet.Add(k)) dup++;
                        }
                    }
                    for (int i = 1; i < n; i++)
                        for (int j = i + 3; j < n; j++)
                        {
                            if (Mathf.Abs(pts[i].x - pts[j].x) > 30f || Mathf.Abs(pts[i].z - pts[j].z) > 30f) continue;
                            if (Cross(pts[i - 1], pts[i], pts[j - 1], pts[j]) && Mathf.Abs(pts[i].y - pts[j].y) < 4f) selfX++;
                        }
                    int blocked = 0; string firstBlock = "";
                    for (float s = 0f; s <= route.Length; s += 4f)
                    {
                        route.Sample(s, 0f, out var p, out var f);
                        foreach (var h in Physics.OverlapBox(p + Vector3.up * 2.1f, new Vector3(1.1f, 1.3f, 2f), Quaternion.LookRotation(f)))
                        {
                            if (h.isTrigger || h is TerrainCollider || (busT && h.transform.IsChildOf(busT))) continue;
                            var par = h.transform.parent; if (par && par.name == "Roads") continue;
                            blocked++; if (firstBlock == "") firstBlock = $" (first at {s:0} m: {h.name})"; break;
                        }
                    }
                    // steepest grade over 50 m
                    float steep = 0f, steepAt = 0f;
                    for (float s = 0f; s + 50f <= route.Length; s += 10f)
                    {
                        route.Sample(s, 0f, out var a, out _); route.Sample(s + 50f, 0f, out var b, out _);
                        float g = Mathf.Abs(b.y - a.y) / 50f * 100f; if (g > steep) { steep = g; steepAt = s; }
                    }
                    int bridges = 0; for (int i = 0; i < n; i++) if ((i == 0 || route.pointRoad[i] != route.pointRoad[i - 1]) && route.roads[route.pointRoad[i]].bridge) bridges++;
                    // stops: on the route (≤ 30 m) and on a road surface beside it
                    int stopsOff = 0, stopsNamed = v.stops.Count(s => s.named);
                    foreach (var st in v.stops) if (Mathf.Abs(st.lateral) > 30f || st.s < 0f || st.s > route.Length + 1f) stopsOff++;
                    var rep = RouteSurfaceScan.Run(route, busT);
                    string R(RouteSurfaceScan.Result r) => $"{r.samples:N0} samples, worst {r.worst:+0.00;-0.00} m{(r.worst > RouteSurfaceScan.MaxRoadTerrainPenetration ? " at " + r.worstAt : "")}, warnings {r.warn}, fails {r.fail}";

                    C("Route", v.routeName, true);
                    C("Route length", $"{route.Length / 1000f:0.00} km", route.Length > 1000f);
                    C("Route points", n, n > 1);
                    C("OSM ways (all REAL_DATA)", route.roads.Count, route.roads.Count > 0);
                    C("Points with road metadata", $"{(route.pointRoad.Count == n ? n : 0)}/{n}", route.pointRoad.Count == n);
                    C("Disconnected route segments (gap > 6 m)", gaps, gaps == 0);
                    C("Duplicate route segments", dup, dup == 0);
                    C("Route self-intersections", selfX, selfX == 0);
                    C("Route points with invalid elevation", invalidY, invalidY == 0);
                    C("Route points not on a road surface", offRoad, offRoad == 0);
                    C("Route points blocked by solid objects", blocked + firstBlock, blocked == 0);
                    C($"Ledges ≥{RouteSurfaceScan.LedgeHeight:0.00} m in the route carriageway", rep.ledgeSites == 0 ? "0" : $"{rep.ledgeSites}; worst {rep.wheel.worst:0.00} m at {rep.wheel.worstAt}", rep.ledgeSites == 0);
                    C("Wheel tracks: top surface every 0.5 m along × 0.5 m across", R(rep.wheel), rep.wheel.fail == 0);
                    C("Road + shoulder edges: terrain vs road surface", R(rep.edge), rep.edge.fail == 0);
                    C($"Junctions on route ({rep.junctionSites} sites): worst step / penetration", R(rep.junction), rep.junction.fail == 0);
                    C("Real OSM bus stops on route", $"{v.stops.Count} ({stopsNamed} named)", v.stops.Count >= 2);
                    C("Stops off the route (> 30 m)", stopsOff, stopsOff == 0);
                    C("Stops ordered by route distance", v.stops.Zip(v.stops.Skip(1), (a, b) => a.s <= b.s).All(x => x) ? "yes" : "no", v.stops.Zip(v.stops.Skip(1), (a, b) => a.s <= b.s).All(x => x));
                    C("Navigation junctions (OSM topology)", $"{v.junctions.Length} ({v.branches.Length} branches)", v.junctions.Length > 0);
                    C("Bridges on route", bridges, true);
                    C("Steepest 50 m", $"{steep:0.0} % at {steepAt:0} m", true);
                    ledges = rep.ledgeList;
                }
                finally { Object.DestroyImmediate(tmp); }
                bool ok = checks.All(c => c.pass); allOk &= ok;
                sum.AppendLine($"{v.id}: {(ok ? "PASS" : "FAIL")}" + (ok ? "" : " — " + string.Join("; ", checks.Where(c => !c.pass).Select(c => $"{c.name}: {c.value}"))));
                md.AppendLine($"## {v.routeName} (`{v.id}`): **{(ok ? "PASS" : "FAIL")}**").AppendLine();
                md.AppendLine("| Check | Value | Result |").AppendLine("|---|---|---|");
                foreach (var c in checks) md.AppendLine($"| {c.name} | {c.value} | {(c.pass ? "PASS" : "**FAIL**")} |");
                foreach (var l in ledges) md.AppendLine($"  - ledge {l}");
                md.AppendLine().AppendLine("Stops in driving order:").AppendLine().AppendLine("| # | Name | OSM node | Lat | Lon | Distance | Side |").AppendLine("|---|---|---|---|---|---|---|");
                int q = 1; foreach (var st in v.stops) md.AppendLine($"| {q++} | {st.name}{(st.named ? "" : " *(no OSM name)*")} | {st.osmId} | {st.latitude:0.00000} | {st.longitude:0.00000} | {st.s / 1000f:0.00} km | {(st.lateral < 0 ? "left" : "right")} |");
                md.AppendLine().AppendLine("Roads in driving order (OSM ways): " + string.Join(", ", v.roads.Select(r => $"{r.wayId} {(string.IsNullOrEmpty(r.name) ? "(unnamed " + r.highway + ")" : r.name)} {r.refTag}".Trim()))).AppendLine();
            }
            md.AppendLine("Data: © OpenStreetMap contributors (ODbL); elevation © DLR/ESA Copernicus GLO-30. REAL_DATA: OSM ways, nodes, names, ids. DERIVED: curve, heights, distances, stop side.");
            File.WriteAllText(ReportPath, md.ToString());
            summary = sum.ToString().TrimEnd();
            return allOk;
        }

        /// <summary>
        /// P5-05: conform the world along every route variant (M0b passes that are safe to repeat; see
        /// <see cref="RoadTerrainConformity.RunExtraRoutes"/>), then save the scene. Changes generated road meshes,
        /// building chunk meshes and terrain heights: commit or back up first. Rebuild the variants afterwards so their
        /// heights follow the corrected surface.
        /// </summary>
        /// <summary>P5-05: ledge sites of every route variant (from the surface scan), conformed with
        /// <see cref="RoadTerrainConformity.RunExtraRoutesAtSites"/>; the scene is saved.</summary>
        public static string ConformLedgeSites()
        {
            if (EditorApplication.isPlaying) return "stop Play Mode first";
            var main = Object.FindFirstObjectByType<RoutePath>(); if (!main) return "open HP_Kangra first";
            var busT = Object.FindFirstObjectByType<BusController>()?.transform;
            var variants = AssetDatabase.FindAssets("t:RouteVariant", new[] { OSMImporter.VariantFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<RouteVariant>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            var temps = new List<GameObject>(); var routes = new List<RoutePath>(); var sites = new List<Vector3>();
            try
            {
                foreach (var v in variants)
                {
                    var go = new GameObject("RouteVariant_sites_" + v.id);
                    go.transform.SetParent(main.transform.parent, false);
                    go.transform.localPosition = main.transform.localPosition; go.transform.localRotation = main.transform.localRotation; go.transform.localScale = main.transform.localScale;
                    var r = go.AddComponent<RoutePath>();
                    r.points = new List<Vector3>(v.points); r.pointRoad = new List<int>(v.pointRoad); r.roads = v.roads; r.Build();
                    temps.Add(go); routes.Add(r);
                    var rep = RouteSurfaceScan.Run(r, busT);
                    foreach (var l in rep.ledgeList)
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(l, @" at ([0-9.]+) m lat ([-+0-9.]+)");
                        if (!m.Success) continue;
                        float s = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                        r.Sample(s, 0f, out var p, out _); sites.Add(p);
                    }
                }
                if (sites.Count == 0) return "no ledge sites";
                return $"{sites.Count} ledge sites\n" + RoadTerrainConformity.RunExtraRoutesAtSites(main, routes, sites);
            }
            finally
            {
                foreach (var go in temps) Object.DestroyImmediate(go);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(main.gameObject.scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(main.gameObject.scene);
            }
        }

        public static string ConformVariantRoutes(bool light = true)
        {
            if (EditorApplication.isPlaying) return "stop Play Mode first";
            var main = Object.FindFirstObjectByType<RoutePath>();
            if (!main) return "open HP_Kangra first";
            var variants = AssetDatabase.FindAssets("t:RouteVariant", new[] { OSMImporter.VariantFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<RouteVariant>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            var temps = new List<GameObject>(); var routes = new List<RoutePath>();
            try
            {
                foreach (var v in variants)
                {
                    var go = new GameObject("RouteVariant_conform_" + v.id);
                    go.transform.SetParent(main.transform.parent, false);
                    go.transform.localPosition = main.transform.localPosition; go.transform.localRotation = main.transform.localRotation; go.transform.localScale = main.transform.localScale;
                    var r = go.AddComponent<RoutePath>();
                    r.points = new List<Vector3>(v.points); r.pointRoad = new List<int>(v.pointRoad); r.roads = v.roads; r.Build();
                    temps.Add(go); routes.Add(r);
                }
                return light ? RoadTerrainConformity.RunExtraRoutesLight(main, routes) : RoadTerrainConformity.RunExtraRoutes(main, routes);
            }
            finally
            {
                foreach (var go in temps) Object.DestroyImmediate(go);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(main.gameObject.scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(main.gameObject.scene);
            }
        }

        /// <summary>
        /// P5-05: removes buildings that stand on a route variant's carriageway (the importer's rule for the main road:
        /// a footprint overlapping a mapped road is a data conflict and is not built). Buildings are merged per 250 m
        /// chunk, so a blocking building is found by rays down onto the carriageway (0.4 m – 30 m above the road) hitting
        /// its LOD1 collider; its connected LOD1 piece is the building. Its triangles are deleted from LOD1 (also the
        /// collider), and LOD0 / LOD2 triangles inside its plan outline are deleted too. Other buildings are not touched.
        /// </summary>
        public static string RemoveBuildingsOnRoutes()
        {
            if (EditorApplication.isPlaying) return "stop Play Mode first";
            var main = Object.FindFirstObjectByType<RoutePath>(); if (!main) return "open HP_Kangra first";
            var variants = AssetDatabase.FindAssets("t:RouteVariant", new[] { OSMImporter.VariantFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<RouteVariant>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            Physics.SyncTransforms();
            // chunk collider -> hit LOD1 triangle indices
            var hitTris = new Dictionary<MeshCollider, HashSet<int>>();
            var tmp = new GameObject("RouteVariant_buildings"); tmp.transform.SetParent(main.transform.parent, false);
            tmp.transform.localPosition = main.transform.localPosition; tmp.transform.localRotation = main.transform.localRotation;
            try
            {
                var route = tmp.AddComponent<RoutePath>();
                foreach (var v in variants)
                {
                    route.points = new List<Vector3>(v.points); route.pointRoad = new List<int>(v.pointRoad); route.roads = v.roads; route.Build();
                    for (float s = 0f; s <= route.Length; s += 0.5f)
                    {
                        var ri = route.RoadAt(s); float half = (ri != null && ri.widthM > 1f ? ri.widthM : 6.4f) * 0.5f;
                        route.Sample(s, 0f, out var c, out _);
                        route.Sample(Mathf.Max(0, s - 2), 0, out var a, out _); route.Sample(Mathf.Min(route.Length, s + 2), 0, out var b, out _);
                        var f = b - a; f.y = 0; if (f.sqrMagnitude < 1e-6f) continue;
                        var right = Vector3.Cross(Vector3.up, f.normalized);
                        void Hits(RaycastHit[] hs)
                        {
                            foreach (var h in hs)
                            {
                                if (!(h.collider is MeshCollider mc) || !mc.name.StartsWith("Bld_") || h.triangleIndex < 0) continue;
                                if (!hitTris.TryGetValue(mc, out var set)) hitTris[mc] = set = new HashSet<int>();
                                set.Add(h.triangleIndex);
                            }
                        }
                        for (float lat = -half + 0.25f; lat <= half - 0.25f; lat += 0.5f)
                            Hits(Physics.RaycastAll(c + right * lat + Vector3.up * 30f, Vector3.down, 29.6f));
                        // walls standing across the road are parallel to the vertical rays: cast across the carriageway too
                        if (Mathf.Abs(s - Mathf.Round(s)) < 0.01f)
                            foreach (float y in new[] { 1f, 2f, 3f })
                            {
                                Hits(Physics.RaycastAll(c - right * half + Vector3.up * y, right, 2f * half));
                                Hits(Physics.RaycastAll(c + right * half + Vector3.up * y, -right, 2f * half));
                            }
                    }
                }
            }
            finally { Object.DestroyImmediate(tmp); }

            var (buildings, tris, chunks) = RemoveHitBuildings(hitTris);
            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(main.gameObject.scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(main.gameObject.scene);
            return $"Buildings on the route variants' carriageways removed: {buildings} in {chunks.Count} chunks ({tris:N0} triangles): {string.Join(", ", chunks)}";
        }

        /// <summary>
        /// Deletes whole buildings from the merged 250 m building chunks: every building whose LOD1 collider triangle
        /// appears in <paramref name="hitTris"/> (its connected LOD1 piece), plus the LOD0 / LOD2 triangles inside its plan
        /// outline. Other buildings are not touched. Mesh assets are modified in place (caller saves); with
        /// <paramref name="countOnly"/> nothing is changed and only the counts are returned.
        /// </summary>
        public static (int buildings, int tris, List<string> chunks) RemoveHitBuildings(Dictionary<MeshCollider, HashSet<int>> hitTris, bool countOnly = false)
        {
            int buildings = 0, tris = 0; var chunks = new List<string>();
            foreach (var kv in hitTris)
            {
                var mc = kv.Key; var m1 = mc.sharedMesh; if (!m1) continue;
                var verts = m1.vertices; var all = m1.triangles;
                // vertices of one building: shared indices or the same position (faces are split for flat shading)
                var parent = Enumerable.Range(0, verts.Length).ToArray();
                int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
                void Union(int x, int y) { x = Find(x); y = Find(y); if (x != y) parent[x] = y; }
                var byPos = new Dictionary<Vector3Int, int>();
                for (int i = 0; i < verts.Length; i++)
                {
                    var q = Vector3Int.RoundToInt(verts[i] * 100f);
                    if (byPos.TryGetValue(q, out int j)) Union(i, j); else byPos[q] = i;
                }
                for (int t = 0; t < all.Length; t += 3) { Union(all[t], all[t + 1]); Union(all[t + 1], all[t + 2]); }
                var kill = new HashSet<int>(kv.Value.Select(t => Find(all[t * 3])));
                buildings += kill.Count;
                if (countOnly) { chunks.Add($"{mc.name} ({kill.Count})"); continue; }
                // plan outlines (local XZ bounds per removed building) and height range, for LOD0 / LOD2
                var boxes = new List<(Rect r, float y0, float y1)>();
                foreach (int root in kill)
                {
                    float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
                    for (int i = 0; i < verts.Length; i++) if (Find(i) == root) { var v = verts[i]; x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x); z0 = Mathf.Min(z0, v.z); z1 = Mathf.Max(z1, v.z); y0 = Mathf.Min(y0, v.y); y1 = Mathf.Max(y1, v.y); }
                    boxes.Add((Rect.MinMaxRect(x0 - 0.3f, z0 - 0.3f, x1 + 0.3f, z1 + 0.3f), y0 - 0.5f, y1 + 3f));
                }
                tris += Strip(m1, (vs, a, b, c) => kill.Contains(Find(a)));
                var chunk = mc.transform;
                foreach (var mf in chunk.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh || mf.sharedMesh == m1) continue;
                    tris += Strip(mf.sharedMesh, (vs, a, b, c) =>
                    {
                        var ctr = (vs[a] + vs[b] + vs[c]) / 3f;   // chunk parts share the chunk's local space
                        foreach (var bx in boxes) if (bx.r.Contains(new Vector2(ctr.x, ctr.z)) && ctr.y >= bx.y0 && ctr.y <= bx.y1) return true;
                        return false;
                    });
                }
                mc.sharedMesh = null; mc.sharedMesh = m1;
                chunks.Add($"{mc.name} ({kill.Count})");
            }
            return (buildings, tris, chunks);
        }

        /// <summary>Deletes the triangles a predicate selects, from every submesh; returns how many.</summary>
        static int Strip(Mesh m, System.Func<Vector3[], int, int, int, bool> remove)
        {
            var vs = m.vertices; int removed = 0;
            for (int sm = 0; sm < m.subMeshCount; sm++)
            {
                var t = m.GetTriangles(sm); var keep = new List<int>(t.Length);
                for (int i = 0; i < t.Length; i += 3)
                {
                    if (remove(vs, t[i], t[i + 1], t[i + 2])) { removed++; continue; }
                    keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]);
                }
                if (keep.Count != t.Length) m.SetTriangles(keep, sm);
            }
            if (removed > 0) { m.RecalculateBounds(); EditorUtility.SetDirty(m); }
            return removed;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        static (long, long) Key(Vector3 p) => ((long)Mathf.Round(p.x * 2f), (long)Mathf.Round(p.z * 2f));
        static bool Cross(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            float D(Vector3 p, Vector3 q, Vector3 r) => (q.x - p.x) * (r.z - p.z) - (q.z - p.z) * (r.x - p.x);
            float d1 = D(c, d, a), d2 = D(c, d, b), d3 = D(a, b, c), d4 = D(a, b, d);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }
    }
}
