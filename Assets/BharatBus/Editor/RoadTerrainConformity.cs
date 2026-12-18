using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Build-time road/terrain conformity pass (milestone M0b). Works on the EXISTING generated road meshes and
    /// terrain: no OSM re-import, no road moved in plan, the road surface stays authoritative.
    ///
    /// Root causes it corrects (see Docs/PHOTOREALISTIC_LIVING_WORLD_ROADMAP.md, M0b):
    ///  A. OSMImporter.Carve took each terrain vertex's target from whichever 4 m centreline point was processed last
    ///     (not the road beside it), so on grades the terrain ended up to ~0.7 m above the carriageway.
    ///  B. Junction matching only equalised centrelines at the shared OSM node. Flat cross-sections of a joining road
    ///     (and its shoulders, which RoadDressing tilts up to +0.5 m toward the terrain) stood above the main road
    ///     surface where they overlap it; station aprons are fitted planes independent of the service roads under them.
    ///
    /// Passes:
    ///  1. Junctions: where a lower-class road (or any road on a station apron) lies over a higher-class surface, its
    ///     column of vertices is set to that surface − JoinBelow; equal-class overlaps only lower the protruding one.
    ///     The change is ramped back along the joining road's own mesh (connectivity, not radius) over RampLength.
    ///     Height differences above GradeSeparation are left alone (genuinely different levels).
    ///  2. Markings follow the surface under them.
    ///  3. Terrain: every heightmap vertex whose neighbouring cells touch a road top surface is capped at the lowest
    ///     road height in those cells − margin. Lowering only, followed by a short smooth falloff; nothing else moves.
    ///  4. Route point heights are re-snapped to the corrected surface (plan position unchanged).
    /// </summary>
    public static class RoadTerrainConformity
    {
        public const float JoinBelow = 0.03f;          // joining road sits this far under the road it meets
        public const float RampLength = 20f;           // m of joining road over which the change fades out
        public const float GradeSeparation = 2.5f;     // larger differences = genuinely different levels (bridges)
        public const float CarriagewayMargin = 0.10f;  // terrain this far below asphalt (16-bit height step is ~0.07 m)
        public const float ShoulderMargin = 0.06f;
        public const float Falloff = 6f;               // m: terrain lowering fades out over this distance
        public const float RouteCorridor = 20f;        // m either side of the route: conformed without limits
        public const float OffRouteMaxRoadChange = 1.0f;  // elsewhere: joining-road change cap (m)
        public const float OffRouteMaxTerrainDrop = 2.0f; // elsewhere: deeper = road buried by the old grade clamp; left as is, no trenches
        public const int PublicRoadRank = 3;           // tertiary and above: aprons meet these, not the other way round
        const float Cell = 2f;                         // spatial hash cell (m)

        static HashSet<long> routeCells;
        static RoutePath routeForCorridor;
        /// <summary>P5-05: extra routes (route variants) whose corridors are conformed like the main route's. Empty for the
        /// normal M0b run, which then behaves exactly as before.</summary>
        static List<RoutePath> extraRoutes = new List<RoutePath>();
        /// <summary>P5-05: the scene's own route, given explicitly while temporary variant RoutePaths exist in the scene.</summary>
        static RoutePath mainOverride;
        static RoutePath MainRoute => mainOverride ? mainOverride : Object.FindFirstObjectByType<RoutePath>();
        static IEnumerable<RoutePath> CorridorRoutes() { if (routeForCorridor) yield return routeForCorridor; foreach (var x in extraRoutes) if (x) yield return x; }
        static void BuildRouteCorridor()
        {
            routeCells = new HashSet<long>();
            routeForCorridor = MainRoute;
            if (!routeForCorridor) return;
            int r = Mathf.CeilToInt(RouteCorridor / 10f);
            foreach (var rt in CorridorRoutes())
            {
                rt.Build();
                for (float s = 0; s <= rt.Length; s += 5f)
                {
                    rt.Sample(s, 0, out var p, out _);
                    int x = Mathf.FloorToInt(p.x / 10f), z = Mathf.FloorToInt(p.z / 10f);
                    for (int dz = -r; dz <= r; dz++) for (int dx = -r; dx <= r; dx++) routeCells.Add(((long)(x + dx) << 32) ^ (uint)(z + dz));
                }
            }
        }
        static HashSet<long> routeFine;    // 2 m cells within ~3 m of the route centreline
        static void BuildRouteFine()
        {
            routeFine = new HashSet<long>();
            if (!routeForCorridor) return;
            foreach (var rt in CorridorRoutes())
                for (float s = 0; s <= rt.Length; s += 1f)
                {
                    rt.Sample(s, 0, out var p, out _);
                    int x = Mathf.FloorToInt(p.x / 2f), z = Mathf.FloorToInt(p.z / 2f);
                    for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) routeFine.Add(((long)(x + dx) << 32) ^ (uint)(z + dz));
                }
        }

        /// <summary>
        /// P5-05: conform the corridors of extra routes (route variants on roads that already exist) with the passes that
        /// are safe to repeat on an already-conformed world: junctions, rejoin, shoulders under joining roads, markings,
        /// buildings kept clear of each route's carriageway, terrain capped under road surfaces, main route heights
        /// re-snapped. The plan-shape passes (terrace, narrow, unfold, widen, mitre) and the main-route lane pass are not
        /// repeated. The caller passes temporary RoutePaths and saves the scene after removing them.
        /// </summary>
        /// <summary>
        /// P5-05, light variant: only the passes that move buildings and lower terrain (both idempotent on a conformed
        /// world): buildings kept clear of each EXTRA route's carriageway, terrain capped under road surfaces with the
        /// corridor widened to the extra routes. Road meshes, markings and the main route are not touched.
        /// </summary>
        public static string RunExtraRoutesLight(RoutePath main, List<RoutePath> extra)
        {
            var log = new StringBuilder();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            mainOverride = main; extraRoutes = extra ?? new List<RoutePath>();
            try
            {
                BuildRouteCorridor(); BuildRouteFine(); offCache.Clear();
                var roads = Collect();
                log.AppendLine($"Extra route corridors (light): {extraRoutes.Count} routes, {routeCells.Count:N0} corridor cells; road meshes {roads.Count} (not modified)");
                foreach (var rt in extraRoutes) if (rt) ClearRouteOfBuildings(log, rt);
                var root = GameObject.Find("Kangra_OSM");
                if (root) RoadDressing.RefreshColliders(root.transform);
                Terrain(roads, log);
                Physics.SyncTransforms();
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            }
            finally { mainOverride = null; extraRoutes = new List<RoutePath>(); }
            log.AppendLine($"Done in {sw.Elapsed.TotalSeconds:0} s");
            Debug.Log("[Conformity extra routes, light] " + log);
            return log.ToString();
        }

        /// <summary>
        /// P5-05, site-limited: the junction and shoulder passes with the corridor widened to the extra routes, but their
        /// result is kept only near the given sites (ledges found by the route validation): full within
        /// <paramref name="inner"/> m, blended back to the existing surface by <paramref name="outer"/> m, unchanged beyond.
        /// Then markings follow the surface and terrain is capped under it (lowering only). Buildings and route heights
        /// are not touched.
        /// </summary>
        public static string RunExtraRoutesAtSites(RoutePath main, List<RoutePath> extra, List<Vector3> sites, float inner = 25f, float outer = 40f)
        {
            var log = new StringBuilder();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            mainOverride = main; extraRoutes = extra ?? new List<RoutePath>();
            try
            {
                BuildRouteCorridor(); BuildRouteFine(); offCache.Clear();
                var roads = Collect();
                var hash = BuildHash(roads, false);
                Junctions(roads, hash, log);
                ShouldersUnder(roads, log);
                // the main route's own roads never move: vertices of a road that carries the main route (most of its
                // carriageway centre on the main route line) within MainFreeze m of that line are restored, so the joining
                // roads of the new routes adapt to it, never the other way round
                var freeze = new HashSet<long>(); var mainLine = new HashSet<long>();
                if (main)
                {
                    int rc = Mathf.CeilToInt(MainFreeze / Cell);
                    for (float s = 0; s <= main.Length; s += 1f)
                    {
                        main.Sample(s, 0, out var p, out _);
                        int x = Mathf.FloorToInt(p.x / Cell), z = Mathf.FloorToInt(p.z / Cell);
                        for (int dz = -rc; dz <= rc; dz++) for (int dx = -rc; dx <= rc; dx++) freeze.Add(((long)(x + dx) << 32) ^ (uint)(z + dz));
                        for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) mainLine.Add(((long)(x + dx) << 32) ^ (uint)(z + dz));
                    }
                }
                long K(Vector3 q) => ((long)Mathf.FloorToInt(q.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(q.z / Cell);
                var mainRoads = new Dictionary<RoadMesh, HashSet<int>>();
                foreach (var r in roads)
                {
                    var tot = new Dictionary<int, int>(); var on = new Dictionary<int, int>();
                    var t0 = r.subTris.Length > 0 ? r.subTris[0] : new int[0];
                    foreach (int i in new HashSet<int>(t0))
                    {
                        int id = r.vRoad[i]; tot[id] = tot.TryGetValue(id, out int a) ? a + 1 : 1;
                        if (mainLine.Contains(K(r.v0[i]))) on[id] = on.TryGetValue(id, out int b) ? b + 1 : 1;
                    }
                    var set = new HashSet<int>(); foreach (var kv in tot) if (on.TryGetValue(kv.Key, out int c) && c > kv.Value * 0.3f) set.Add(kv.Key);
                    mainRoads[r] = set;
                }
                int kept = 0, blended = 0, frozen = 0;
                foreach (var r in roads)
                    for (int i = 0; i < r.v.Length; i++)
                    {
                        if (Mathf.Abs(r.v[i].y - r.v0[i].y) < 1e-5f) continue;
                        if (mainRoads[r].Contains(r.vRoad[i]) && freeze.Contains(K(r.v0[i]))) { r.v[i].y = r.v0[i].y; frozen++; continue; }
                        float d = float.MaxValue;
                        foreach (var q in sites) { float dx = r.v0[i].x - q.x, dz = r.v0[i].z - q.z; d = Mathf.Min(d, dx * dx + dz * dz); }
                        d = Mathf.Sqrt(d);
                        float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, outer, d));
                        if (w >= 0.999f) kept++; else if (w > 0.001f) blended++;
                        r.v[i].y = Mathf.Lerp(r.v0[i].y, r.v[i].y, w);
                    }
                log.AppendLine($"Sites {sites.Count}: {kept:N0} changed vertices kept, {blended:N0} blended, {frozen:N0} on the main route restored, the rest restored");
                WriteMeshes(roads);
                Markings(roads, log);
                var root = GameObject.Find("Kangra_OSM");
                if (root) RoadDressing.RefreshColliders(root.transform);
                Terrain(roads, log);
                Physics.SyncTransforms();
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            }
            finally { mainOverride = null; extraRoutes = new List<RoutePath>(); }
            log.AppendLine($"Done in {sw.Elapsed.TotalSeconds:0} s");
            Debug.Log("[Conformity extra routes, sites] " + log);
            return log.ToString();
        }

        public static string RunExtraRoutes(RoutePath main, List<RoutePath> extra)
        {
            var log = new StringBuilder();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            mainOverride = main; extraRoutes = extra ?? new List<RoutePath>();
            try
            {
                BuildRouteCorridor(); BuildRouteFine(); offCache.Clear();
                var roads = Collect();
                log.AppendLine($"Extra route corridors: {extraRoutes.Count} routes, {routeCells.Count:N0} corridor cells; road meshes {roads.Count}");
                var hash = BuildHash(roads, false);
                Junctions(roads, hash, log);
                Rejoin(log);
                ShouldersUnder(roads, log);
                WriteMeshes(roads);
                Markings(roads, log);
                foreach (var rt in CorridorRoutes()) ClearRouteOfBuildings(log, rt);
                var root = GameObject.Find("Kangra_OSM");
                if (root) RoadDressing.RefreshColliders(root.transform);
                Terrain(roads, log);
                Physics.SyncTransforms();
                RouteHeights(log);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            }
            finally { mainOverride = null; extraRoutes = new List<RoutePath>(); }
            log.AppendLine($"Done in {sw.Elapsed.TotalSeconds:0} s");
            Debug.Log("[Conformity extra routes] " + log);
            return log.ToString();
        }
        static bool OnRouteLine(Vector3 p) => routeFine != null && routeFine.Contains(((long)Mathf.FloorToInt(p.x / 2f) << 32) ^ (uint)Mathf.FloorToInt(p.z / 2f));

        /// <summary>Within ~RouteCorridor of the route (10 m cells, conservative).</summary>
        static bool NearRoute(Vector3 p) => routeCells != null && routeCells.Contains(((long)Mathf.FloorToInt(p.x / 10f) << 32) ^ (uint)Mathf.FloorToInt(p.z / 10f));

        class RoadMesh
        {
            public GameObject go; public Mesh mesh; public int rank; public bool station;
            public Vector3[] v0, v;                    // world positions: original / corrected
            public Vector2[] uv;
            public int[][] subTris;
            public int[] vGroup; public Vector3[] gPos; public float[] gTop; public List<int>[] gAdj; public int[] gComp;
            public int[] vRoad; public List<int>[] gRoads; public int[] gFirst; public bool[] isCarr;   // road identity (raw-index strips; see RoadIds)
            public Dictionary<int, bool> onRoute = new Dictionary<int, bool>();   // road id -> carries the route
        }

        [MenuItem("Bharat Bus/Roads/Fix Road–Terrain Conformity (M0b)", priority = 70)]
        public static void Menu()
        {
            if (!EditorUtility.DisplayDialog("Road–terrain conformity", "Modifies the generated road meshes, terrain heights and route heights of the open Kangra scene.\n\nA backup should exist (Backups/M0b_*). Continue?", "Run", "Cancel")) return;
            EditorUtility.DisplayDialog("Road–terrain conformity", Run(), "OK");
        }

        /// <summary>Development switch: build the world without the conformity pass (to snapshot the raw import).</summary>
        public static bool SkipInImport;
        /// <summary>Development: world points whose road-surface height is logged after every stage.</summary>
        public static Vector3[] TracePoints;

        public static string Run() => Run(true);

        public static string Run(bool saveScene)
        {
            var log = new StringBuilder();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            BuildRouteCorridor();
            BuildRouteFine();
            offCache.Clear();
            var roads = Collect();
            Trace("collect", roads, log);
            TerraceStations(roads, log);
            Trace("terrace", roads, log);
            int narrowV = NarrowSingleLane(roads, log);
            Trace("narrow", roads, log);
            int unfolded = Unfold(roads);
            Trace("unfold", roads, log);
            WidenHairpins(roads, log);
            Trace("widen", roads, log);
            LevelShoulders(roads, log);
            log.AppendLine($"Inner-edge folds on tight bends pinched: {unfolded} edge vertices");
            int mitred = Miter(roads);
            foreach (var r in roads) RoadColumns(r);
            Trace("mitre", roads, log);
            log.AppendLine($"Way-to-way joints mitred at OSM nodes: {mitred}, {foldedJoints} left square (mitre would fold a short end segment) (removes the wedge gap on the outside of a bend and the overlap step on the inside)");
            log.AppendLine($"Road meshes: {roads.Count} ({roads.Sum(r => r.v.Length):N0} vertices)");
            var hash = BuildHash(roads, false);
            int jFixed = Junctions(roads, hash, log);
            Trace("junctions", roads, log);
            Rejoin(log);
            Trace("rejoin", roads, log);
            ShouldersUnder(roads, log);
            Trace("shoulders", roads, log);
            RouteLaneFlatten(roads, log);
            Trace("lane", roads, log);
            // RouteLaneAuthority(roads, log);   // tried 3 Dec: lowering whole triangles exposed new dips (6 → 11 sites); kept for reference, not used
            WriteMeshes(roads);
            int marks = Markings(roads, log);
            ClearRouteOfBuildings(log);
            ShiftForWidenings(log);
            var root = GameObject.Find("Kangra_OSM");
            if (root) RoadDressing.RefreshColliders(root.transform);
            Terrain(roads, log);
            MoveStationContents(log);
            Physics.SyncTransforms();
            RouteHeights(log);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (saveScene) EditorSceneManager.SaveOpenScenes();
            log.AppendLine($"Done in {sw.Elapsed.TotalSeconds:0} s");
            Debug.Log("[Conformity] " + log);
            return log.ToString();
        }


        /// <summary>Diagnostics: every road surface covering each point (current meshes), with road identity.</summary>
        public static string Probe(Vector3[] points)
        {
            BuildRouteCorridor(); BuildRouteFine();
            var roads = Collect();
            var hash = BuildHash(roads, false);
            var sb = new StringBuilder();
            foreach (var p in points)
            {
                sb.AppendLine($"@ {p}");
                long k = ((long)Mathf.FloorToInt(p.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / Cell);
                if (!hash.TryGetValue(k, out var list)) continue;
                var seen = new HashSet<(int, int)>();
                foreach (var tr in list)
                {
                    var B = roads[tr.mesh]; var bt = B.subTris[tr.sub];
                    if (!HeightAt(B.v0[bt[tr.t]], B.v0[bt[tr.t + 1]], B.v0[bt[tr.t + 2]], p.x, p.z, out float y)) continue;
                    int road = B.vRoad[bt[tr.t]];
                    if (!seen.Add((tr.mesh, tr.t * 4 + tr.sub))) continue;
                    // distance to this road's nearest end (centre vertex with one centre neighbour)
                    sb.AppendLine($"   {B.go.name} road#{road}{(B.onRoute.TryGetValue(road, out bool o) && o ? " ROUTE" : "")} sub{tr.sub} tri{tr.t / 3} y={y:0.00}");
                }
            }
            return sb.ToString();
        }


        static void Trace(string stage, List<RoadMesh> roads, StringBuilder log)
        {
            if (TracePoints == null || TracePoints.Length == 0) return;
            var sb = new StringBuilder($"TRACE {stage}:");
            foreach (var p in TracePoints)
            {
                var ys = new List<string>();
                foreach (var R in roads)
                    for (int s0 = 0; s0 < R.subTris.Length; s0++)
                    {
                        var t = R.subTris[s0];
                        for (int k = 0; k < t.Length; k += 3)
                        {
                            Vector3 a = R.v[t[k]], b = R.v[t[k + 1]], c = R.v[t[k + 2]];
                            if (Mathf.Abs(a.x - p.x) > 12f || Mathf.Abs(a.z - p.z) > 12f) continue;
                            if (HeightAt(a, b, c, p.x, p.z, out float y)) ys.Add($"{R.go.name.Replace("Road_", "")}#{R.vRoad[t[k]]}s{s0}:{y:0.00}");
                        }
                    }
                sb.Append($" | ({p.x:0},{p.z:0}) {string.Join(" ", ys.Distinct())}");
            }
            log.AppendLine(sb.ToString());
        }

        // ------------------------------------------------------------------ collect
        static int RankOf(string name, out bool station)
        {
            station = name.StartsWith("Road_Station_");
            if (station) return 100;
            var parts = name.Substring(5).Split('_').Skip(2).ToList();          // drop chunk x/z
            if (parts.Count > 1 && (parts[^1] == "concrete" || parts[^1] == "unpaved")) parts.RemoveAt(parts.Count - 1);
            return RoadDressing.Rank(string.Join("_", parts));
        }

        static List<RoadMesh> Collect()
        {
            var list = new List<RoadMesh>();
            var root = GameObject.Find("Kangra_OSM");
            if (!root) return list;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.name.StartsWith("Road_") || !mf.sharedMesh) continue;
                var m = mf.sharedMesh;
                var rm = new RoadMesh { go = mf.gameObject, mesh = m, rank = RankOf(mf.name, out bool st), station = st };
                var lv = m.vertices; var l2w = mf.transform.localToWorldMatrix;
                rm.v0 = new Vector3[lv.Length];
                for (int i = 0; i < lv.Length; i++) rm.v0[i] = l2w.MultiplyPoint3x4(lv[i]);
                rm.v = (Vector3[])rm.v0.Clone();
                rm.uv = m.uv;
                rm.subTris = new int[m.subMeshCount][];
                for (int s = 0; s < m.subMeshCount; s++) rm.subTris[s] = m.GetTriangles(s);
                // weld columns: same plan position (1 cm) = one column (surface vertex + skirt bottom etc.)
                var key = new Dictionary<long, int>();
                rm.vGroup = new int[lv.Length];
                var gp = new List<Vector3>(); var gt = new List<float>();
                for (int i = 0; i < lv.Length; i++)
                {
                    long k = ((long)Mathf.RoundToInt(rm.v0[i].x * 100f) << 32) ^ (uint)Mathf.RoundToInt(rm.v0[i].z * 100f);
                    if (!key.TryGetValue(k, out int g)) { g = gp.Count; key[k] = g; gp.Add(rm.v0[i]); gt.Add(float.NegativeInfinity); }
                    rm.vGroup[i] = g;
                    gt[g] = Mathf.Max(gt[g], rm.v0[i].y);
                }
                rm.gPos = gp.ToArray(); rm.gTop = gt.ToArray();
                rm.gAdj = new List<int>[gp.Count];
                for (int g = 0; g < gp.Count; g++) rm.gAdj[g] = new List<int>(6);
                foreach (var tris in rm.subTris)
                    for (int t = 0; t < tris.Length; t += 3)
                        for (int e = 0; e < 3; e++)
                        {
                            int a = rm.vGroup[tris[t + e]], b = rm.vGroup[tris[t + (e + 1) % 3]];
                            if (a != b && !rm.gAdj[a].Contains(b)) { rm.gAdj[a].Add(b); rm.gAdj[b].Add(a); }
                        }
                // connected pieces = separate roads inside one chunk mesh
                rm.gComp = new int[gp.Count];
                for (int g = 0; g < gp.Count; g++) rm.gComp[g] = -1;
                int comp = 0;
                for (int g = 0; g < gp.Count; g++)
                {
                    if (rm.gComp[g] >= 0) continue;
                    var stk = new Stack<int>(); stk.Push(g); rm.gComp[g] = comp;
                    while (stk.Count > 0) { int c = stk.Pop(); foreach (int n in rm.gAdj[c]) if (rm.gComp[n] < 0) { rm.gComp[n] = comp; stk.Push(n); } }
                    comp++;
                }
                RoadIds(rm);
                RoadColumns(rm);
                // a road carries the route if most of its carriageway centre vertices lie on the route line
                var tot = new Dictionary<int, int>(); var on = new Dictionary<int, int>();
                var t0 = rm.subTris.Length > 0 ? rm.subTris[0] : new int[0];
                var used = new HashSet<int>(t0);
                foreach (int i in used)
                {
                    int r = rm.vRoad[i];
                    tot[r] = tot.TryGetValue(r, out int a) ? a + 1 : 1;
                    if (OnRouteLine(rm.v0[i])) on[r] = on.TryGetValue(r, out int b) ? b + 1 : 1;
                }
                foreach (var kv in tot) rm.onRoute[kv.Key] = on.TryGetValue(kv.Key, out int c) && c > kv.Value * 0.3f;
                list.Add(rm);
            }
            return list;
        }





        // ------------------------------------------------------------------ station terraces
        public const float MaxApronCrossfall = 0.06f;   // a bus yard steeper than this across is terraced
        public const float MaxApronGrade = 0.08f;       // along the yard
        static readonly List<(RoadMesh m, Vector3 c, Vector3 u, float bx, float bz, float a0, float along, float a0new)> terraces = new List<(RoadMesh, Vector3, Vector3, float, float, float, float, float)>();
        // exit ramp per terrace (same order as terraces): along-axis position of the exit, height to add there, ramp length
        static readonly List<(float tExit, float dExit, float len)> terraceRamps = new List<(float, float, float)>();

        /// <summary>Height change at a point for a terraced apron (linear: new terrace − old fitted plane).</summary>
        static float TerraceNewY((RoadMesh m, Vector3 c, Vector3 u, float bx, float bz, float a0, float along, float a0new) t, Vector3 p)
        {
            float tt = Vector3.Dot(new Vector3(p.x - t.c.x, 0, p.z - t.c.z), t.u);
            float y = t.a0new + t.along * tt;
            int i = terraces.FindIndex(x => x.m == t.m);
            if (i >= 0 && i < terraceRamps.Count)
            {
                var r = terraceRamps[i];
                float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(tt - r.tExit) / r.len);   // 1 at the exit, 0 a ramp-length away
                y += r.dExit * w;
            }
            return y;
        }

        /// <summary>Height change at a point for a terraced apron (new terrace with exit ramp − old fitted plane).</summary>
        static float TerraceDelta((RoadMesh m, Vector3 c, Vector3 u, float bx, float bz, float a0, float along, float a0new) t, Vector3 p)
        {
            float oldY = t.a0 + t.bx * (p.x - t.c.x) + t.bz * (p.z - t.c.z);
            return TerraceNewY(t, p) - oldY;
        }

        /// <summary>
        /// The ISBT apron was fitted as one plane to a steep hillside: ~30 % crossfall across the bus path (the bus
        /// rolls ~20° and strikes the exit). A real hillside bus stand is a level terrace with retaining walls. Where an
        /// apron's crossfall exceeds MaxApronCrossfall, keep its slope along the yard's long axis (capped) and level it
        /// across. Station structures, bays and the bus stop move with it; the terrain pass builds the terrace under it.
        /// </summary>
        static void TerraceStations(List<RoadMesh> roads, StringBuilder log)
        {
            terraces.Clear(); terraceRamps.Clear();
            foreach (var A in roads)
            {
                if (!A.station) continue;
                // least-squares plane through the apron's top vertices
                int n = 0; double sx = 0, sz = 0, sy = 0;
                for (int g = 0; g < A.gPos.Length; g++) { sx += A.gPos[g].x; sz += A.gPos[g].z; sy += A.gTop[g]; n++; }
                if (n < 10) continue;
                var c = new Vector3((float)(sx / n), (float)(sy / n), (float)(sz / n));
                double xx = 0, xz = 0, zz = 0, xy = 0, zy = 0;
                for (int g = 0; g < A.gPos.Length; g++)
                {
                    double dx = A.gPos[g].x - c.x, dz = A.gPos[g].z - c.z, dy = A.gTop[g] - c.y;
                    xx += dx * dx; xz += dx * dz; zz += dz * dz; xy += dx * dy; zy += dz * dy;
                }
                double det = xx * zz - xz * xz; if (System.Math.Abs(det) < 1e-6) continue;
                float bx = (float)((xy * zz - zy * xz) / det), bz = (float)((zy * xx - xy * xz) / det);
                // long axis (principal component of the outline)
                double ang = 0.5 * System.Math.Atan2(2 * xz, xx - zz);
                var u = new Vector3((float)System.Math.Cos(ang), 0, (float)System.Math.Sin(ang));
                var v = Vector3.Cross(Vector3.up, u);
                float along = bx * u.x + bz * u.z, across = bx * v.x + bz * v.z;
                if (Mathf.Abs(across) <= MaxApronCrossfall)
                {
                    log.AppendLine($"Station {A.go.name}: crossfall {Mathf.Abs(across) * 100:0.0}% ≤ {MaxApronCrossfall * 100:0}%, left as built");
                    continue;
                }
                float alongC = Mathf.Clamp(along, -MaxApronGrade, MaxApronGrade);
                // a level terrace at the yard's own height, with a ramp INSIDE the yard to where the route actually
                // leaves (or enters) it: there the terrace keeps the ORIGINAL height, which is where the original yard
                // met the original road, so nothing outside the yard has to move
                var stInfo = Object.FindObjectsByType<BusStationInfo>(FindObjectsSortMode.None).FirstOrDefault(x => "Road_Station_" + x.osmWayId == A.go.name);
                float a0new = c.y; float tExit = 0, dExit = 0, rampLen = 1f;
                Vector3? exit = null;
                var rt = routeForCorridor;
                if (stInfo != null && rt)
                {
                    bool prevIn = false; bool first = true;
                    for (float sr = 0; sr <= rt.Length; sr += 0.5f)
                    {
                        rt.Sample(sr, 0, out var rp, out _);
                        bool inside = stInfo.Contains(rp);
                        if (!first && inside != prevIn) { exit = rp; if (stInfo.isRouteStart) break; }   // start: first leave; end: last entry
                        prevIn = inside; first = false;
                    }
                }
                if (exit.HasValue)
                {
                    var ap = exit.Value;
                    float oldAtExit = c.y + bx * (ap.x - c.x) + bz * (ap.z - c.z);
                    tExit = Vector3.Dot(new Vector3(ap.x - c.x, 0, ap.z - c.z), u);
                    dExit = oldAtExit - (a0new + alongC * tExit);
                    rampLen = Mathf.Max(20f, 1.5f * Mathf.Abs(dExit) / MaxApronGrade);   // smoothstep peak slope = 1.5 × mean
                }
                var t = (A, c, u, bx, bz, c.y, alongC, a0new);
                terraces.Add(t); terraceRamps.Add((tExit, dExit, rampLen));
                for (int i = 0; i < A.v0.Length; i++) A.v0[i].y += TerraceDelta(t, A.v0[i]);
                A.v = (Vector3[])A.v0.Clone();
                for (int g = 0; g < A.gPos.Length; g++) { float d = TerraceDelta(t, A.gPos[g]); A.gPos[g].y += d; A.gTop[g] += d; }
                log.AppendLine($"Station {A.go.name}: terraced — crossfall {Mathf.Abs(across) * 100:0.0}% → 0%, grade along the yard {along * 100:0.0}% → {alongC * 100:0.0}%, exit ramp {dExit:+0.00;-0.00} m over {rampLen:0} m inside the yard to the point where the route leaves it (original height kept there)");
            }
        }


        static float DistToRing(Vector3[] ring, Vector3 p)
        {
            if (ring == null || ring.Length < 2) return float.PositiveInfinity;
            float best = float.PositiveInfinity;
            for (int i = 0; i < ring.Length; i++)
            {
                Vector2 a = new Vector2(ring[i].x, ring[i].z), b = new Vector2(ring[(i + 1) % ring.Length].x, ring[(i + 1) % ring.Length].z), q = new Vector2(p.x, p.z);
                var ab = b - a; float tt = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * tt));
            }
            return best;
        }

        /// <summary>Move everything standing on a terraced apron with it (station meshes, bus stop points, the bus).</summary>
        static void MoveStationContents(StringBuilder log)
        {
            if (terraces.Count == 0) return;
            int meshes = 0, transforms = 0;
            foreach (var st in Object.FindObjectsByType<BusStationInfo>(FindObjectsSortMode.None))
            {
                var t = terraces.FirstOrDefault(x => x.m.go.name == "Road_Station_" + st.osmWayId);
                if (t.m == null) continue;
                var stationRoot = GameObject.Find("Kangra_OSM/Stations/Station_" + st.osmName);
                if (stationRoot)
                    foreach (var mf in stationRoot.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var m = mf.sharedMesh; if (!m) continue;
                        var l2w = mf.transform.localToWorldMatrix; var w2l = mf.transform.worldToLocalMatrix; var lv = m.vertices;
                        for (int i = 0; i < lv.Length; i++) { var w = l2w.MultiplyPoint3x4(lv[i]); w.y += TerraceDelta(t, w); lv[i] = w2l.MultiplyPoint3x4(w); }
                        m.vertices = lv; m.RecalculateBounds(); EditorUtility.SetDirty(m); meshes++;
                        foreach (var mc in mf.GetComponents<MeshCollider>()) { var cm = mc.sharedMesh; mc.sharedMesh = null; mc.sharedMesh = cm; }
                    }
                // colliders that use separate meshes (e.g. Terminal_*_col)
                if (stationRoot)
                    foreach (var mc in stationRoot.GetComponentsInChildren<MeshCollider>(true))
                    {
                        var m = mc.sharedMesh; var mf = mc.GetComponent<MeshFilter>();
                        if (!m || (mf && mf.sharedMesh == m)) continue;
                        var l2w = mc.transform.localToWorldMatrix; var w2l = mc.transform.worldToLocalMatrix; var lv = m.vertices;
                        for (int i = 0; i < lv.Length; i++) { var w = l2w.MultiplyPoint3x4(lv[i]); w.y += TerraceDelta(t, w); lv[i] = w2l.MultiplyPoint3x4(w); }
                        m.vertices = lv; m.RecalculateBounds(); EditorUtility.SetDirty(m); mc.sharedMesh = null; mc.sharedMesh = m; meshes++;
                    }
                // bus stops in the station, and the bus if it spawns there
                foreach (var stop in Object.FindObjectsByType<BusStop>(FindObjectsSortMode.None))
                    if (st.Contains(stop.transform.position))
                    {
                        foreach (var tr in stop.GetComponentsInChildren<Transform>(true)) { if (tr == stop.transform) continue; }
                        var p = stop.transform.position; p.y += TerraceDelta(t, p); stop.transform.position = p;   // children follow
                        EditorUtility.SetDirty(stop.transform); transforms++;
                    }
                var bus = Object.FindFirstObjectByType<BusController>();
                if (bus && st.Contains(bus.transform.position))
                {
                    var p = bus.transform.position; p.y += TerraceDelta(t, p); bus.transform.position = p;
                    EditorUtility.SetDirty(bus.transform); transforms++;
                }
                st.accessPoint.y += TerraceDelta(t, st.accessPoint);
                for (int i = 0; st.footprint != null && i < st.footprint.Length; i++) st.footprint[i].y += TerraceDelta(t, st.footprint[i]);
                EditorUtility.SetDirty(st);
            }
            log.AppendLine($"Terraced station contents moved with the apron: {meshes} meshes, {transforms} objects (bus stop, bus)");
        }

        // ------------------------------------------------------------------ single-lane widths from OSM lanes
        public const float SingleLaneWidth = 3.75f;   // DERIVED: IRC single-lane carriageway, used when OSM says lanes=1
        static readonly List<(RoadMesh m, int road)> narrowed = new List<(RoadMesh, int)>();

        /// <summary>
        /// Route ways tagged lanes=1 in OSM, with no OSM width, were built at the class default (primary: 6.4 m).
        /// Where such a way switches back on itself (Bus Stand Road at the ISBT) the two legs, 4.3 m apart, then
        /// overlap with a 0.9 m height difference. Narrow those carriageways to one lane (DERIVED width) in place:
        /// edges slide toward the centreline, shoulders/skirts follow. The route's road record is updated too.
        /// </summary>
        static int NarrowSingleLane(List<RoadMesh> roads, StringBuilder log)
        {
            narrowed.Clear();
            var route = routeForCorridor;
            if (!route || route.pointRoad.Count != route.points.Count) return 0;
            var hash = BuildHash(roads, false);
            int moved = 0;
            for (int k = 0; k < route.roads.Count; k++)
            {
                var info = route.roads[k];
                if (info.lanes != 1 || !info.lanesFromOsm || info.widthFromOsm || info.widthM <= SingleLaneWidth + 0.5f) continue;
                // which mesh roads carry this way: count route points of the way lying on each road's carriageway
                var votes = new Dictionary<(RoadMesh, int), int>();
                for (int i = 0; i < route.points.Count; i++)
                {
                    if (route.pointRoad[i] != k) continue;
                    var p = route.transform.TransformPoint(route.points[i]);
                    long key = ((long)Mathf.FloorToInt(p.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / Cell);
                    if (!hash.TryGetValue(key, out var list)) continue;
                    foreach (var tr in list)
                    {
                        if (tr.sub != 0) continue;
                        var B = roads[tr.mesh]; var bt = B.subTris[0];
                        if (!HeightAt(B.v0[bt[tr.t]], B.v0[bt[tr.t + 1]], B.v0[bt[tr.t + 2]], p.x, p.z, out float y) || Mathf.Abs(y - p.y) > 1.5f) continue;
                        var id = (B, B.vRoad[bt[tr.t]]);
                        votes[id] = votes.TryGetValue(id, out int c) ? c + 1 : 1;
                    }
                }
                foreach (var kv in votes)
                {
                    if (kv.Value < 5) continue;
                    var (m, road) = kv.Key;
                    moved += NarrowRoad(m, road, SingleLaneWidth * 0.5f);
                    narrowed.Add((m, road));
                }
                log.AppendLine($"Single-lane width: way {info.wayId} \"{info.name}\" lanes=1 (OSM) → {SingleLaneWidth} m carriageway (was {info.widthM} m class default; DERIVED)");
                info.widthM = SingleLaneWidth;
            }
            return moved;
        }

        static int NarrowRoad(RoadMesh rm, int road, float newHalf)
        {
            var carr = new HashSet<int>(rm.subTris[0]);
            var shld = rm.subTris.Length > 1 ? new HashSet<int>(rm.subTris[1]) : new HashSet<int>();
            var byV = new Dictionary<int, (int c, int l, int r)>();
            var key = new Dictionary<(int vy, int x), int>();
            foreach (int i in carr) if (rm.vRoad[i] == road) key[(Mathf.RoundToInt(rm.uv[i].y * 1000f), Mathf.RoundToInt(rm.uv[i].x * 2f))] = i;
            int moved = 0;
            // shoulder vertices of this road by plan position
            var shPos = new Dictionary<long, List<int>>();
            foreach (int i in shld)
            {
                if (rm.vRoad[i] != road) continue;
                long k = ((long)Mathf.RoundToInt(rm.v0[i].x * 100f) << 32) ^ (uint)Mathf.RoundToInt(rm.v0[i].z * 100f);
                if (!shPos.TryGetValue(k, out var l)) shPos[k] = l = new List<int>(); l.Add(i);
            }
            var shAll = shld.Where(i => rm.vRoad[i] == road).ToList();
            foreach (var kv in key)
            {
                if (kv.Key.x != 1) continue;
                int c = kv.Value;
                foreach (int side in new[] { 0, 2 })
                {
                    if (!key.TryGetValue((kv.Key.vy, side), out int e)) continue;
                    var dir = rm.v0[e] - rm.v0[c]; dir.y = 0;
                    float half = dir.magnitude; if (half <= newHalf + 0.01f) continue;
                    dir /= half;
                    var delta = -dir * (half - newHalf);
                    var ep = rm.v0[e];
                    // shoulder vertices on the same ray beyond (and at) the edge
                    foreach (int i in shAll)
                    {
                        var d = rm.v0[i] - ep; d.y = 0;
                        float along = Vector3.Dot(d, dir);
                        if (along < -0.02f || along > 3f || (d - dir * along).magnitude > 0.02f) continue;
                        rm.v0[i] += delta; moved++;
                    }
                    rm.v0[e] += delta; moved++;
                }
            }
            rm.v = (Vector3[])rm.v0.Clone();
            return moved;
        }



        // ------------------------------------------------------------------ usable shoulders on the route
        public const float MaxShoulderDrop = 0.12f;
        /// <summary>
        /// RoadDressing lets a valley-side shoulder fall up to 1.5 m over its 0.9–1.4 m width: a cliff edge right beside
        /// the lane, so a wheel straying past the carriageway edge drops and the coach rolls (found at the Bus Stand Road
        /// leg, 284 m). On route roads the outer shoulder edge is raised to at most MaxShoulderDrop below the lane edge;
        /// the skirt bottom stays where it was (the skirt just gets taller), so the embankment stays covered.
        /// </summary>
        static void LevelShoulders(List<RoadMesh> roads, StringBuilder log)
        {
            int raised = 0; float maxRaise = 0;
            foreach (var rm in roads)
            {
                if (rm.station || rm.uv == null || rm.subTris.Length < 2) continue;
                var carr = rm.subTris[0];
                var shld = rm.subTris[1].Distinct().ToList();
                var key = new Dictionary<(int road, int vy, int x), int>();
                foreach (int i in carr) key[(rm.vRoad[i], Mathf.RoundToInt(rm.uv[i].y * 1000f), Mathf.RoundToInt(rm.uv[i].x * 2f))] = i;
                // shoulder vertices by road, bucketed by plan position (1 m cells) for the ray search
                var buckets = new Dictionary<(int, long), List<int>>();
                foreach (int vi in shld)
                {
                    long k = ((long)Mathf.FloorToInt(rm.v0[vi].x) << 32) ^ (uint)Mathf.FloorToInt(rm.v0[vi].z);
                    if (!buckets.TryGetValue((rm.vRoad[vi], k), out var l)) buckets[(rm.vRoad[vi], k)] = l = new List<int>();
                    l.Add(vi);
                }
                foreach (var kv in key)
                {
                    if (kv.Key.x != 1) continue;
                    if (!(rm.onRoute.TryGetValue(kv.Key.road, out bool on) && on)) continue;
                    int c = kv.Value;
                    foreach (int sx in new[] { 0, 2 })
                    {
                        if (!key.TryGetValue((kv.Key.road, kv.Key.vy, sx), out int e)) continue;
                        var E = rm.v0[e]; var dir = E - rm.v0[c]; dir.y = 0; float hl = dir.magnitude; if (hl < 0.3f) continue; dir /= hl;
                        // the outer shoulder vertex: on the ray beyond the edge, the highest vertex at that plan point
                        int top = -1; float best = float.NegativeInfinity;
                        for (float a = 0.4f; a <= 3.2f; a += 0.7f)
                        {
                            var q = E + dir * a;
                            long k = ((long)Mathf.FloorToInt(q.x) << 32) ^ (uint)Mathf.FloorToInt(q.z);
                            for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
                            {
                                long kk = ((long)(Mathf.FloorToInt(q.x) + dx) << 32) ^ (uint)(Mathf.FloorToInt(q.z) + dz);
                                if (!buckets.TryGetValue((kv.Key.road, kk), out var l)) continue;
                                foreach (int vi in l)
                                {
                                    var d = rm.v0[vi] - E; d.y = 0;
                                    float along = Vector3.Dot(d, dir);
                                    if (along < 0.3f || along > 3.2f || (d - dir * along).magnitude > 0.05f) continue;
                                    if (rm.v0[vi].y > best) { best = rm.v0[vi].y; top = vi; }
                                }
                            }
                        }
                        if (top < 0) continue;
                        float want = E.y - MaxShoulderDrop;
                        if (rm.v0[top].y >= want) continue;
                        maxRaise = Mathf.Max(maxRaise, want - rm.v0[top].y);
                        rm.v0[top].y = want; raised++;
                    }
                }
                rm.v = (Vector3[])rm.v0.Clone();
            }
            log.AppendLine($"Route shoulders levelled: {raised} outer shoulder edges raised to ≤{MaxShoulderDrop * 100:0} cm below the lane edge (largest {maxRaise:0.00} m; skirts lengthened, not moved)");
        }

        // ------------------------------------------------------------------ hairpin widening (route)
        public const float CoachSweptRadius = 12.0f;   // outer front corner of the 12 m coach at full lock (40°, 6 m wheelbase)
        public const float HairpinMargin = 1.0f;
        public const float MaxWidening = 3.5f;
        static readonly List<(Vector3 e, Vector3 dir, float extra)> widenings = new List<(Vector3, Vector3, float)>();
        // inside edge of the same tight bends: props (signs, posts) set back so the coach's off-tracking rear clears them
        static readonly List<(Vector3 e, Vector3 dir, float extra)> insideSetbacks = new List<(Vector3, Vector3, float)>();
        public const float InsidePropSetback = 1.5f;
        static readonly HashSet<(RoadMesh, int)> widenedVerts = new HashSet<(RoadMesh, int)>();

        /// <summary>
        /// The tightest route hairpins (effective centreline radius ~9 m with the 6.4 m class-default width) leave the
        /// outer road edge at 12.0–12.2 m from the turn centre: no margin for a 12 m coach whose front sweeps ~12 m.
        /// Hill roads widen hairpins on the outside for buses. Where (R + half-width) is below the coach's swept radius
        /// + margin, move the outer edge (and its shoulder/skirt) outward, tapered over 10 m each side. DERIVED geometry.
        /// </summary>
        static int WidenHairpins(List<RoadMesh> roads, StringBuilder log)
        {
            widenings.Clear(); widenedVerts.Clear(); insideSetbacks.Clear();
            int sections = 0; float maxExtra = 0;
            foreach (var rm in roads)
            {
                if (rm.station || rm.uv == null || rm.subTris.Length < 1) continue;
                var carr = rm.subTris[0];
                var shld = rm.subTris.Length > 1 ? rm.subTris[1].Distinct().ToList() : new List<int>();
                var key = new Dictionary<(int road, int vy, int x), int>();
                foreach (int i in carr) key[(rm.vRoad[i], Mathf.RoundToInt(rm.uv[i].y * 1000f), Mathf.RoundToInt(rm.uv[i].x * 2f))] = i;
                var byRoad = new Dictionary<int, List<(int vy, int c, int l, int r)>>();
                foreach (var kv in key)
                {
                    if (kv.Key.x != 1) continue;
                    if (!(rm.onRoute.TryGetValue(kv.Key.road, out bool on) && on)) continue;
                    if (!key.TryGetValue((kv.Key.road, kv.Key.vy, 0), out int l) || !key.TryGetValue((kv.Key.road, kv.Key.vy, 2), out int r)) continue;
                    if (!byRoad.TryGetValue(kv.Key.road, out var lst)) byRoad[kv.Key.road] = lst = new List<(int, int, int, int)>();
                    lst.Add((kv.Key.vy, kv.Value, l, r));
                }
                foreach (var kv in byRoad)
                {
                    var cs = kv.Value.OrderBy(q => q.vy).ToList();
                    int n = cs.Count; if (n < 5) continue;
                    var sAt = new float[n]; var head = new float[n];
                    for (int i = 1; i < n; i++) { var d = rm.v0[cs[i].c] - rm.v0[cs[i - 1].c]; d.y = 0; sAt[i] = sAt[i - 1] + d.magnitude; }
                    for (int i = 0; i < n; i++)
                    {
                        var d = rm.v0[cs[Mathf.Min(n - 1, i + 1)].c] - rm.v0[cs[Mathf.Max(0, i - 1)].c];
                        head[i] = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    }
                    var extra = new float[n]; var outSide = new int[n];
                    for (int i = 0; i < n; i++)
                    {
                        int a = i, b = i;
                        while (a > 0 && sAt[i] - sAt[a] < 12f) a--;
                        while (b < n - 1 && sAt[b] - sAt[i] < 12f) b++;
                        float L = sAt[b] - sAt[a]; if (L < 6f) continue;
                        float th = Mathf.DeltaAngle(head[a], head[b]);
                        if (Mathf.Abs(th) < 20f) continue;
                        float R = L / (Mathf.Abs(th) * Mathf.Deg2Rad);
                        float half = Vector3.Distance(new Vector3(rm.v0[cs[i].l].x, 0, rm.v0[cs[i].l].z), new Vector3(rm.v0[cs[i].c].x, 0, rm.v0[cs[i].c].z));
                        float need = CoachSweptRadius + HairpinMargin - (R + half);
                        if (need <= 0) continue;
                        extra[i] = Mathf.Min(MaxWidening, need);
                        outSide[i] = th > 0 ? 0 : 2;     // heading increasing (clockwise) = right turn: outside is left (L)
                    }
                    // taper: each section takes the largest neighbouring need, fading linearly over 10 m
                    var ext = new float[n]; var side = new int[n];
                    for (int i = 0; i < n; i++)
                        for (int j = 0; j < n; j++)
                        {
                            if (extra[j] <= 0) continue;
                            float w = extra[j] * (1f - Mathf.Abs(sAt[i] - sAt[j]) / 10f);
                            if (w > ext[i]) { ext[i] = w; side[i] = outSide[j]; }
                        }
                    for (int i = 0; i < n; i++)
                    {
                        if (ext[i] <= 0.02f) continue;
                        int e = side[i] == 0 ? cs[i].l : cs[i].r, c = cs[i].c;
                        var dir = rm.v0[e] - rm.v0[c]; dir.y = 0; float hl = dir.magnitude; if (hl < 0.5f) continue; dir /= hl;
                        var eOld = rm.v0[e];
                        var delta = dir * ext[i];
                        // shoulder/skirt vertices on the same ray (at and beyond the edge)
                        foreach (int vi in shld)
                        {
                            if (rm.vRoad[vi] != kv.Key) continue;
                            var d = rm.v0[vi] - eOld; d.y = 0;
                            float along = Vector3.Dot(d, dir);
                            if (along < -0.02f || along > 3f || (d - dir * along).magnitude > 0.02f) continue;
                            rm.v0[vi] += delta; widenedVerts.Add((rm, vi));
                        }
                        rm.v0[e] += delta; widenedVerts.Add((rm, e));
                        widenings.Add((eOld, dir, ext[i]));
                        int ie = side[i] == 0 ? cs[i].r : cs[i].l;
                        var idir = rm.v0[ie] - rm.v0[c]; idir.y = 0;
                        if (idir.sqrMagnitude > 0.25f) insideSetbacks.Add((rm.v0[ie], idir.normalized, InsidePropSetback));
                        sections++; maxExtra = Mathf.Max(maxExtra, ext[i]);
                    }
                }
                rm.v = (Vector3[])rm.v0.Clone();
            }
            log.AppendLine($"Hairpin widening (route, outside of bends where R + half-width < {CoachSweptRadius + HairpinMargin:0.0} m): {sections} cross-sections widened, up to {maxExtra:0.00} m (DERIVED)");
            return sections;
        }

        /// <summary>Guardrails, walls, delineators and edge lines on the outside of a widened hairpin move out with the edge.</summary>
        static void ShiftForWidenings(StringBuilder log)
        {
            ShiftProps(widenings, true, "outside (widened)", log);
            ShiftProps(insideSetbacks, false, "inside (set back)", log);
        }

        static void ShiftProps(List<(Vector3 e, Vector3 dir, float extra)> widenings, bool withMarkings, string what, StringBuilder log)
        {
            if (widenings.Count == 0) return;
            var cells = new Dictionary<long, List<int>>();
            for (int i = 0; i < widenings.Count; i++)
            {
                var e = widenings[i].e; int x = Mathf.FloorToInt(e.x / 5f), z = Mathf.FloorToInt(e.z / 5f);
                for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) { long k = ((long)(x + dx) << 32) ^ (uint)(z + dz); if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<int>(); l.Add(i); }
            }
            var root = GameObject.Find("Kangra_OSM"); if (!root) return;
            int moved = 0, meshes = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                bool props = mf.name.StartsWith("RoadProps_"), marks = mf.name.StartsWith("RoadMarkings_");
                if ((!props && !(marks && withMarkings)) || !mf.sharedMesh) continue;
                var m = mf.sharedMesh; var lv = m.vertices; var l2w = mf.transform.localToWorldMatrix; var w2l = mf.transform.worldToLocalMatrix; bool any = false;
                for (int i = 0; i < lv.Length; i++)
                {
                    var p = l2w.MultiplyPoint3x4(lv[i]);
                    long k = ((long)Mathf.FloorToInt(p.x / 5f) << 32) ^ (uint)Mathf.FloorToInt(p.z / 5f);
                    if (!cells.TryGetValue(k, out var list)) continue;
                    float best = 1e9f; int bi = -1;
                    foreach (int wi in list)
                    {
                        var w = widenings[wi]; var d = p - w.e; d.y = 0;
                        float along = Vector3.Dot(d, w.dir);
                        if (along < (marks ? -0.6f : -0.3f) || along > 4f) continue;
                        float lateral = (d - w.dir * along).magnitude;
                        if (lateral > 2.5f) continue;
                        if (lateral < best) { best = lateral; bi = wi; }
                    }
                    if (bi < 0) continue;
                    var ww = widenings[bi]; p += ww.dir * ww.extra; lv[i] = w2l.MultiplyPoint3x4(p); any = true; moved++;
                }
                if (!any) continue;
                m.vertices = lv; m.RecalculateBounds(); EditorUtility.SetDirty(m); meshes++;
            }
            log.AppendLine($"Hairpin bends, {what}: {moved:N0} prop/marking vertices in {meshes} meshes moved with the edge");
        }

        // ------------------------------------------------------------------ inner-edge folds on tight bends
        /// <summary>
        /// On a bend tighter than the half-width, square cross-sections 4 m apart cross each other on the inside: the
        /// inner edge runs backwards and the carriageway folds over itself (a crease the wheel feels). Pinch each
        /// folded run of inner-edge vertices to one point (shared height); shoulder vertices of the same cross-sections
        /// move with it. Centrelines do not move.
        /// </summary>
        static int Unfold(List<RoadMesh> roads)
        {
            int pinched = 0;
            foreach (var rm in roads)
            {
                if (rm.station || rm.uv == null || rm.uv.Length != rm.v0.Length || rm.subTris.Length < 1) continue;
                var carr = new HashSet<int>(rm.subTris[0]);
                var shld = rm.subTris.Length > 1 ? new HashSet<int>(rm.subTris[1]) : new HashSet<int>();
                // cross-sections per road: centre vertex + L + R (same uv.y), ordered by uv.y
                var byRoad = new Dictionary<int, List<(float v, int c, int l, int r)>>();
                var key = new Dictionary<(int road, int vy, int x), int>();
                foreach (int i in carr) key[(rm.vRoad[i], Mathf.RoundToInt(rm.uv[i].y * 1000f), Mathf.RoundToInt(rm.uv[i].x * 2f))] = i;
                foreach (var kv in key)
                {
                    if (kv.Key.x != 1) continue;
                    if (!key.TryGetValue((kv.Key.road, kv.Key.vy, 0), out int l) || !key.TryGetValue((kv.Key.road, kv.Key.vy, 2), out int r)) continue;
                    if (!byRoad.TryGetValue(kv.Key.road, out var lst)) byRoad[kv.Key.road] = lst = new List<(float, int, int, int)>();
                    lst.Add((kv.Key.vy, kv.Value, l, r));
                }
                // shoulder vertices by position of their inner point (si coincides with L/R)
                var shByPos = new Dictionary<(int, long), List<int>>();
                foreach (int i in shld)
                {
                    long k = ((long)Mathf.RoundToInt(rm.v0[i].x * 100f) << 32) ^ (uint)Mathf.RoundToInt(rm.v0[i].z * 100f);
                    if (!shByPos.TryGetValue((rm.vRoad[i], k), out var l)) shByPos[(rm.vRoad[i], k)] = l = new List<int>();
                    l.Add(i);
                }
                foreach (var kv in byRoad)
                {
                    var cs = kv.Value.OrderBy(q => q.v).ToList();
                    if (cs.Count < 3) continue;
                    // shoulder cross-section members: si at the edge point, so/skirt further out on the same line
                    List<int> ShoulderOf(int edge, int centre)
                    {
                        var res = new List<int>();
                        var e = rm.v0[edge]; var c = rm.v0[centre];
                        var dir = new Vector3(e.x - c.x, 0, e.z - c.z).normalized;
                        long k = ((long)Mathf.RoundToInt(e.x * 100f) << 32) ^ (uint)Mathf.RoundToInt(e.z * 100f);
                        if (!shByPos.TryGetValue((kv.Key, k), out var si)) return res;
                        res.AddRange(si);
                        // outer shoulder + skirt: shoulder vertices on the same ray within 3 m beyond the edge
                        foreach (int i in shld)
                        {
                            if (rm.vRoad[i] != kv.Key) continue;
                            var d = rm.v0[i] - e; d.y = 0;
                            float along = Vector3.Dot(d, dir);
                            if (along < 0.05f || along > 3f || (d - dir * along).magnitude > 0.02f) continue;
                            res.Add(i);
                        }
                        return res;
                    }
                    foreach (int side in new[] { 0, 1 })
                    {
                        int Edge(int j) => side == 0 ? cs[j].l : cs[j].r;
                        int j0 = 1;
                        while (j0 < cs.Count)
                        {
                            Vector3 fwd = rm.v0[cs[j0].c] - rm.v0[cs[j0 - 1].c]; fwd.y = 0;
                            float seg = fwd.magnitude; if (seg < 1e-3f) { j0++; continue; }
                            fwd /= seg;
                            Vector3 de = rm.v0[Edge(j0)] - rm.v0[Edge(j0 - 1)]; de.y = 0;
                            if (Vector3.Dot(de, fwd) > 0.05f * seg) { j0++; continue; }
                            // folded run: extend while the edge keeps running backwards
                            int a = j0 - 1, b = j0;
                            while (b + 1 < cs.Count)
                            {
                                Vector3 f2 = rm.v0[cs[b + 1].c] - rm.v0[cs[b].c]; f2.y = 0; float s2 = f2.magnitude;
                                Vector3 d2 = rm.v0[Edge(b + 1)] - rm.v0[Edge(b)]; d2.y = 0;
                                if (s2 < 1e-3f || Vector3.Dot(d2, f2 / s2) > 0.05f * s2) break;
                                b++;
                            }
                            Vector3 pin = Vector3.zero;
                            for (int j = a; j <= b; j++) pin += rm.v0[Edge(j)];
                            pin /= b - a + 1;
                            for (int j = a; j <= b; j++)
                            {
                                int ev = Edge(j);
                                var delta = pin - rm.v0[ev];
                                var sh = ShoulderOf(ev, cs[j].c);
                                rm.v0[ev] += delta;
                                foreach (int i in sh) rm.v0[i] += delta;
                            }
                            pinched += b - a + 1;
                            j0 = b + 1;
                        }
                    }
                }
                rm.v = (Vector3[])rm.v0.Clone();
            }
            return pinched;
        }

        // ------------------------------------------------------------------ 0. mitred joints between consecutive ways
        class RoadEnd
        {
            public RoadMesh m; public int road, c; public Vector3 node, outDir, edge;   // edge: unit, toward the "+" side
            public List<(int v, float off)> section = new List<(int, float)>();      // end cross-section vertices, signed offset
        }

        /// <summary>
        /// Every road strip ends in a flat cross-section square to its own direction. Where two ways meet at an angle
        /// that leaves a wedge gap on the outside of the bend (terrain shows through) and an overlap with a crease on
        /// the inside. Move both end cross-sections onto the bisector (a mitre), same plan points and heights for both.
        /// Centrelines and OSM nodes do not move; only end-edge vertices slide along their own edge line.
        /// </summary>

        /// <summary>Pair end-section vertices of two roads that share plan points: per plan point, both lists sorted
        /// by height and paired in order (surface with surface, skirt bottom with skirt bottom). No height limit, so
        /// a joint that was stepped in the source data is still welded.</summary>
        static List<(int x, int y)> PairByRole(RoadEnd X, RoadEnd Y)
        {
            long K(Vector3 p) => ((long)Mathf.RoundToInt(p.x * 20f) << 32) ^ (uint)Mathf.RoundToInt(p.z * 20f);
            var gx = new Dictionary<long, List<int>>(); var gy = new Dictionary<long, List<int>>();
            foreach (var (v, _) in X.section) { var k = K(X.m.v0[v]); if (!gx.TryGetValue(k, out var l)) gx[k] = l = new List<int>(); l.Add(v); }
            foreach (var (v, _) in Y.section) { var k = K(Y.m.v0[v]); if (!gy.TryGetValue(k, out var l)) gy[k] = l = new List<int>(); l.Add(v); }
            var res = new List<(int, int)> { (X.c, Y.c) };
            foreach (var kv in gx)
            {
                if (!gy.TryGetValue(kv.Key, out var ly)) continue;
                var a = kv.Value.OrderByDescending(v => X.m.v0[v].y).ToList();
                var b = ly.OrderByDescending(v => Y.m.v0[v].y).ToList();
                for (int i = 0; i < Mathf.Min(a.Count, b.Count); i++) res.Add((a[i], b[i]));
            }
            return res;
        }

        static int foldedJoints;
        static Dictionary<(RoadMesh, int, RoadMesh, int), Vector3> partners = new Dictionary<(RoadMesh, int, RoadMesh, int), Vector3>();
        const float JointRadius = 3f;   // mitre partners are exempt from each other only this close to their shared node (the seam); beyond it real overlaps (forks) are resolved by priority
        // mitred joints: matched vertex pairs (X vertex, Y vertex) incl. the centre at the node
        static List<(RoadMesh X, RoadMesh Y, List<(int x, int y)> pairs)> joints = new List<(RoadMesh, RoadMesh, List<(int, int)>)>();
        static int Miter(List<RoadMesh> roads)
        {
            var ends = new List<RoadEnd>();
            foreach (var rm in roads)
            {
                if (rm.station || rm.uv == null || rm.uv.Length != rm.v0.Length || rm.subTris.Length == 0) continue;
                var t0 = rm.subTris[0];
                // centre vertices (uv.x = 0.5) and their centre neighbours
                var cAdj = new Dictionary<int, HashSet<int>>();
                var adj = new Dictionary<int, HashSet<int>>();
                for (int k = 0; k < t0.Length; k += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = t0[k + e], b = t0[k + (e + 1) % 3];
                        if (!adj.TryGetValue(a, out var sa)) adj[a] = sa = new HashSet<int>(); sa.Add(b);
                        if (!adj.TryGetValue(b, out var sb2)) adj[b] = sb2 = new HashSet<int>(); sb2.Add(a);
                    }
                foreach (var kv in adj)
                {
                    int c = kv.Key;
                    if (Mathf.Abs(rm.uv[c].x - 0.5f) > 1e-3f) continue;
                    var cn = kv.Value.Where(x => Mathf.Abs(rm.uv[x].x - 0.5f) < 1e-3f).ToList();
                    if (cn.Count != 1) continue;                                  // interior centre vertices have two
                    Vector3 node = rm.v0[c], prev = rm.v0[cn[0]];
                    var outDir = new Vector3(prev.x - node.x, 0, prev.z - node.z).normalized;   // along the road, away from the node
                    var edge = Vector3.Cross(Vector3.up, -outDir).normalized;                    // the end edge line
                    var e = new RoadEnd { m = rm, road = rm.vRoad[c], c = c, node = node, outDir = outDir, edge = edge };
                    // all vertices of this road lying on the end edge line (carriageway L/R, shoulder si/so/skirt)
                    for (int i = 0; i < rm.v0.Length; i++)
                    {
                        if (rm.vRoad[i] != e.road || i == c) continue;
                        var d = rm.v0[i] - node; d.y = 0;
                        if (d.magnitude > 12f || Mathf.Abs(Vector3.Dot(d, outDir)) > 0.02f) continue;
                        e.section.Add((i, Vector3.Dot(d, edge)));
                    }
                    if (e.section.Count >= 2) ends.Add(e);
                }
            }
            // pair ends that share an OSM node: the straightest continuation
            var byNode = new Dictionary<long, List<RoadEnd>>();
            foreach (var e in ends)
            {
                long k = ((long)Mathf.RoundToInt(e.node.x * 20f) << 32) ^ (uint)Mathf.RoundToInt(e.node.z * 20f);
                if (!byNode.TryGetValue(k, out var l)) byNode[k] = l = new List<RoadEnd>();
                l.Add(e);
            }
            int done = 0; foldedJoints = 0; partners.Clear(); joints.Clear();
            foreach (var l in byNode.Values)
            {
                if (l.Count < 2) continue;
                RoadEnd X = null, Y = null; float bestDot = -0.5f;                   // ≤ 120° deflection only
                for (int i = 0; i < l.Count; i++)
                    for (int j = i + 1; j < l.Count; j++)
                    {
                        if (l[i].m == l[j].m && l[i].road == l[j].road) continue;   // a loop closing on itself: not a joint
                        float d = Vector3.Dot(l[i].outDir, l[j].outDir);
                        if (d < bestDot) { bestDot = d; X = l[i]; Y = l[j]; }
                    }
                if (X == null || bestDot > -0.5f) continue;
                bool straight = Vector3.Angle(X.outDir, -Y.outDir) < 0.5f;          // already square: no plan change needed
                var eY = Vector3.Dot(X.edge, Y.edge) < 0 ? -Y.edge : Y.edge;
                float signY = Vector3.Dot(X.edge, Y.edge) < 0 ? -1f : 1f;
                var mDir = (X.edge + eY).normalized;
                float cosX = Vector3.Dot(mDir, X.edge);
                if (cosX < 0.5f) continue;
                // remember, so the joint can be reverted if it would fold a triangle
                var saved = new List<(RoadMesh m, int v, Vector3 p)>();
                foreach (var e in new[] { X, Y }) foreach (var (vi, _) in e.section) saved.Add((e.m, vi, e.m.v0[vi]));
                foreach (var (e, sign) in straight ? new (RoadEnd, float)[0] : new[] { (X, 1f), (Y, signY) })
                {
                    float cosE = e == X ? cosX : Vector3.Dot(mDir, eY);
                    foreach (var (vi, off) in e.section)
                    {
                        float o = off * sign;                                       // offset in X's edge frame
                        var p = e.node + mDir * (o / cosE);
                        e.m.v0[vi].x = p.x; e.m.v0[vi].z = p.z;
                    }
                }
                // equal heights for coincident points (paired by role, see PairByRole)
                foreach (var (xv, yv) in PairByRole(X, Y))
                {
                    float h = (X.m.v0[xv].y + Y.m.v0[yv].y) * 0.5f;
                    X.m.v0[xv].y = h; Y.m.v0[yv].y = h;
                }
                // a short last segment on the inside of a sharp bend can make the mitred edge overtake the previous
                // cross-section: that flips triangles (a hole). Then keep the original square ends for this joint.
                bool folded = false;
                foreach (var e in new[] { X, Y })
                {
                    var moved = new HashSet<int>(e.section.Select(q => q.v)); moved.Add(e.c);
                    foreach (var tris in e.m.subTris)
                        for (int k = 0; k < tris.Length && !folded; k += 3)
                        {
                            if (!moved.Contains(tris[k]) && !moved.Contains(tris[k + 1]) && !moved.Contains(tris[k + 2])) continue;
                            Vector3 a = e.m.v0[tris[k]], b = e.m.v0[tris[k + 1]], c2 = e.m.v0[tris[k + 2]];
                            var oa = saved.FirstOrDefault(q => q.m == e.m && q.v == tris[k]); var ob = saved.FirstOrDefault(q => q.m == e.m && q.v == tris[k + 1]); var oc = saved.FirstOrDefault(q => q.m == e.m && q.v == tris[k + 2]);
                            Vector3 a0 = oa.m != null ? oa.p : a, b0 = ob.m != null ? ob.p : b, c0 = oc.m != null ? oc.p : c2;
                            float n0 = Vector3.Cross(b0 - a0, c0 - a0).y, n1 = Vector3.Cross(b - a, c2 - a).y;
                            if (Mathf.Abs(n0) < 1e-4f) continue;                         // vertical skirt
                            if (Mathf.Sign(n0) != Mathf.Sign(n1) || Mathf.Abs(n1) < Mathf.Abs(n0) * 0.1f) folded = true;
                        }
                }
                if (folded) { foreach (var (m, v, p0) in saved) m.v0[v] = p0; foldedJoints++; continue; }
                partners[(X.m, X.road, Y.m, Y.road)] = X.node; partners[(Y.m, Y.road, X.m, X.road)] = X.node;
                var pairs = PairByRole(X, Y);
                joints.Add((X.m, Y.m, pairs));
                done++;
            }
            foreach (var rm in roads) rm.v = (Vector3[])rm.v0.Clone();
            return done;
        }

        // ------------------------------------------------------------------ spatial hash of top-surface triangles
        struct TriRef { public int mesh, sub, t; }

        static Dictionary<long, List<TriRef>> BuildHash(List<RoadMesh> roads, bool corrected)
        {
            var h = new Dictionary<long, List<TriRef>>();
            for (int mi = 0; mi < roads.Count; mi++)
            {
                var r = roads[mi]; var v = corrected ? r.v : r.v0;
                for (int s = 0; s < r.subTris.Length; s++)
                {
                    var tris = r.subTris[s];
                    for (int t = 0; t < tris.Length; t += 3)
                    {
                        Vector3 a = v[tris[t]], b = v[tris[t + 1]], c = v[tris[t + 2]];
                        if (!IsTop(a, b, c)) continue;
                        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / Cell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / Cell);
                        int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / Cell), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / Cell);
                        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
                            {
                                long k = ((long)x << 32) ^ (uint)z;
                                if (!h.TryGetValue(k, out var l)) h[k] = l = new List<TriRef>(4);
                                l.Add(new TriRef { mesh = mi, sub = s, t = t });
                            }
                    }
                }
            }
            return h;
        }

        /// <summary>Upward-facing (drivable) triangle: excludes the vertical skirts.</summary>
        static bool IsTop(Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a);
            float len = n.magnitude;
            return len > 1e-5f && Mathf.Abs(n.y) / len > 0.25f;
        }

        static bool HeightAt(Vector3 a, Vector3 b, Vector3 c, float x, float z, out float y)
        {
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            y = 0;
            if (Mathf.Abs(d) < 1e-8f) return false;
            float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
            float l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
            float l3 = 1 - l1 - l2;
            const float e = -1e-4f;
            if (l1 < e || l2 < e || l3 < e) return false;
            y = l1 * a.y + l2 * b.y + l3 * c.y;
            return true;
        }

        // ------------------------------------------------------------------ 1. junctions
        static int Junctions(List<RoadMesh> roads, Dictionary<long, List<TriRef>> hash, StringBuilder log)
        {
            int anchorsTotal = 0, junctionSites = 0, apronCols = 0; float worstStep = 0;
            // pass 1: vertex columns lying over a surface they must meet (raise or lower to just under it)
            for (int mi = 0; mi < roads.Count; mi++)
            {
                var A = roads[mi];
                int G = A.gPos.Length;
                var delta = new float[G]; var anchored = new bool[G];
                for (int g = 0; g < G; g++)
                {
                    Vector3 p = A.gPos[g]; float top = A.gTop[g];
                    long k = ((long)Mathf.FloorToInt(p.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / Cell);
                    if (!hash.TryGetValue(k, out var list)) continue;
                    float best = float.PositiveInfinity; int bestRank = -1;
                    foreach (var tr in list)
                    {
                        if (tr.sub != 0) continue;   // meet the other road's CARRIAGEWAY; its shoulders slope away to the terrain
                        var B = roads[tr.mesh];
                        var tris = B.subTris[tr.sub];
                        int roadB = B.vRoad[tris[tr.t]];
                        int roadA = A.gRoads[g][0];
                        if (tr.mesh == mi && A.gRoads[g].Contains(roadB))
                        {
                            // same road: only a far-apart part lying over this one (loop / switchback) counts
                            int va = A.gFirst[g];
                            if (!SameRoadFar(A, va, tris[tr.t]) || !NearRoute(p) || !SelfDominates(A, va, tris[tr.t])) continue;
                        }
                        else
                        {
                            foreach (int r in A.gRoads[g]) if (Dominates(A, mi, roadA, A, mi, r, p)) roadA = r;   // node shared by roads: the strongest
                            if (!Dominates(A, mi, roadA, B, tr.mesh, roadB, p)) continue;
                        }
                        if (!HeightAt(B.v0[tris[tr.t]], B.v0[tris[tr.t + 1]], B.v0[tris[tr.t + 2]], p.x, p.z, out float y)) continue;
                        if (Mathf.Abs(y - top) > GradeSeparation) continue;     // different level (bridge / underpass)
                        int rk = B.station ? 100 : B.rank;
                        if (rk > bestRank || (rk == bestRank && y < best)) { bestRank = rk; best = y; }
                    }
                    if (bestRank < 0) continue;
                    float target = best - JoinBelow;
                    if (!NearRoute(p) && Mathf.Abs(target - top) > OffRouteMaxRoadChange) continue;   // off-route: leave large mismatches
                    delta[g] = target - top; anchored[g] = true;
                    if (B_isStation(bestRank) || A.station) apronCols++;
                    worstStep = Mathf.Max(worstStep, Mathf.Abs(delta[g]));
                }
                int nAnch = anchored.Count(b => b);
                if (nAnch == 0) continue;
                anchorsTotal += nAnch;
                var seen = new bool[G];
                for (int g = 0; g < G; g++)
                {
                    if (!anchored[g] || seen[g]) continue;
                    junctionSites++;
                    var stk = new Stack<int>(); stk.Push(g); seen[g] = true;
                    while (stk.Count > 0) { int c = stk.Pop(); foreach (int nb in A.gAdj[c]) if (anchored[nb] && !seen[nb]) { seen[nb] = true; stk.Push(nb); } }
                }
                RampAndApply(A, delta, anchored);
            }
            // pass 2: triangle interiors. A joining-road triangle can straddle the main road's edge with all its
            // vertices outside it; sample each triangle and lower it until it sits under every surface it must meet.
            int iter = 0, triFixes = 0; float residual = 0;
            var samples = new (float a, float b, float c)[] { (1, 0, 0), (0, 1, 0), (0, 0, 1), (.5f, .5f, 0), (0, .5f, .5f), (.5f, 0, .5f), (1 / 3f, 1 / 3f, 1 / 3f) };
            var trace = new StringBuilder(); var lastFixes = new List<string>();
            for (; iter < 20; iter++)
            {
                var cur = BuildHash(roads, true);
                residual = 0; int triFixesIter = 0;
                for (int mi = 0; mi < roads.Count; mi++)
                {
                    var A = roads[mi]; int G = A.gPos.Length;
                    var drop = new float[G]; var anch = new bool[G]; bool any = false;
                    for (int s = 0; s < A.subTris.Length; s++)
                    {
                        var t = A.subTris[s];
                        for (int k = 0; k < t.Length; k += 3)
                        {
                            Vector3 a = A.v[t[k]], b = A.v[t[k + 1]], c = A.v[t[k + 2]];
                            if (!IsTop(a, b, c)) continue;
                            int road = A.vRoad[t[k]];
                            float need = 0; string needWhy = null;
                            foreach (var w in samples)
                            {
                                Vector3 q = a * w.a + b * w.b + c * w.c;
                                long key = ((long)Mathf.FloorToInt(q.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(q.z / Cell);
                                if (!cur.TryGetValue(key, out var list)) continue;
                                foreach (var tr in list)
                                {
                                    if (tr.sub != 0) continue;   // carriageway only (see pass 1)
                                    var B = roads[tr.mesh]; var bt = B.subTris[tr.sub];
                                    int roadB = B.vRoad[bt[tr.t]];
                                    if (tr.mesh == mi && roadB == road)
                                    {
                                        if (!SameRoadFar(A, t[k], bt[tr.t]) || !NearRoute(q) || !SelfDominates(A, t[k], bt[tr.t])) continue;
                                    }
                                    else if (!Dominates(A, mi, road, B, tr.mesh, roadB, q)) continue;
                                    if (!HeightAt(B.v[bt[tr.t]], B.v[bt[tr.t + 1]], B.v[bt[tr.t + 2]], q.x, q.z, out float y)) continue;
                                    if (Mathf.Abs(y - q.y) > GradeSeparation) continue;
                                    float r = q.y - (y - JoinBelow);        // >0: sticks up, <0: dips under
                                    if (Mathf.Abs(r) <= 0.005f) continue;
                                    if (!NearRoute(q) && Mathf.Abs(r) > OffRouteMaxRoadChange) continue;
                                    if (r > need) { need = r; needWhy = $"{A.go.name}#{road}{(A.onRoute.TryGetValue(road, out bool o1) && o1 ? " (route)" : "")} sub{s} under {B.go.name}#{roadB}{(B.onRoute.TryGetValue(roadB, out bool o2) && o2 ? " (route)" : "")} sub{tr.sub} at {q} r={r:0.00} yB={y:0.00}"; }
                                }
                            }
                            if (need <= 0) continue;                            // lowering only: nothing may stick up
                            float change = -need;
                            if (iter >= 15) lastFixes.Add(needWhy);
                            triFixes++; triFixesIter++; any = true; residual = Mathf.Max(residual, Mathf.Abs(change));
                            foreach (int vi in new[] { t[k], t[k + 1], t[k + 2] })
                            {
                                int g = A.vGroup[vi];
                                drop[g] = Mathf.Min(drop[g], change);
                                anch[g] = true;
                            }
                        }
                    }
                    if (any) RampAndApply(A, drop, anch);
                }
                trace.Append($" {residual:0.00}/{triFixesIter}");
                if (residual < 0.01f) break;
            }
            log.AppendLine($"Junctions: {junctionSites} overlap sites conformed ({anchorsTotal:N0} vertex columns, {apronCols} on station aprons), largest change {worstStep:0.00} m, ramped over {RampLength:0} m; triangle-interior pass: {triFixes:N0} triangle fixes in {iter + 1} iterations, residual {residual:0.000} m; per-iteration residual/fixes:{trace}");
            foreach (var f in lastFixes.Distinct().Take(12)) log.AppendLine("   late fix: " + f);
            return junctionSites;
        }


        /// <summary>
        /// Which road each vertex belongs to. RoadDressing emits every road as its own block of vertices: two roads
        /// never share a vertex INDEX even where their positions coincide at an OSM node. So a road's carriageway is a
        /// connected component over raw indices (submesh 0); each shoulder strip (submesh 1) joins the carriageway it
        /// shares the most welded positions with.
        /// </summary>
        static void RoadIds(RoadMesh rm)
        {
            int n = rm.v0.Length;
            rm.isCarr = new bool[n];
            if (rm.subTris.Length > 0) foreach (int i in rm.subTris[0]) rm.isCarr[i] = true;
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            var sub = new int[n]; for (int i = 0; i < n; i++) sub[i] = -1;
            for (int s = 0; s < rm.subTris.Length; s++)
            {
                var t = rm.subTris[s];
                for (int k = 0; k < t.Length; k += 3)
                {
                    sub[t[k]] = sub[t[k + 1]] = sub[t[k + 2]] = s;
                    int a = Find(t[k]), b = Find(t[k + 1]), c = Find(t[k + 2]);
                    parent[b] = a; parent[Find(c)] = a;
                }
            }
            rm.vRoad = new int[n];
            var carriageGroupRoad = new Dictionary<int, int>();       // welded group -> carriageway component (any)
            for (int i = 0; i < n; i++) if (sub[i] == 0) { int r = Find(i); rm.vRoad[i] = r; carriageGroupRoad[rm.vGroup[i]] = r; }
            var votes = new Dictionary<int, Dictionary<int, int>>();
            for (int i = 0; i < n; i++)
            {
                if (sub[i] == 0) continue;
                int comp = Find(i);
                if (!carriageGroupRoad.TryGetValue(rm.vGroup[i], out int road)) continue;
                if (!votes.TryGetValue(comp, out var v)) votes[comp] = v = new Dictionary<int, int>();
                v[road] = v.TryGetValue(road, out int c) ? c + 1 : 1;
            }
            for (int i = 0; i < n; i++)
            {
                if (sub[i] == 0) continue;
                int comp = Find(i);
                rm.vRoad[i] = votes.TryGetValue(comp, out var v) ? v.OrderByDescending(kv => kv.Value).First().Key : comp;
            }
            rm.gRoads = new List<int>[rm.gPos.Length];
            for (int g = 0; g < rm.gPos.Length; g++) rm.gRoads[g] = new List<int>(2);
            for (int i = 0; i < n; i++) if (!rm.gRoads[rm.vGroup[i]].Contains(rm.vRoad[i])) rm.gRoads[rm.vGroup[i]].Add(rm.vRoad[i]);
        }


        /// <summary>
        /// Re-key vertex columns by (plan position, road) so that where two roads share a position at an OSM node,
        /// changing one road never moves the other's vertices. Adjacency stays within a road.
        /// </summary>
        static void RoadColumns(RoadMesh rm)
        {
            int n = rm.v0.Length;
            var key = new Dictionary<(long, int), int>();
            var gp = new List<Vector3>(); var gt = new List<float>();
            rm.vGroup = new int[n];
            for (int i = 0; i < n; i++)
            {
                long k = ((long)Mathf.RoundToInt(rm.v0[i].x * 100f) << 32) ^ (uint)Mathf.RoundToInt(rm.v0[i].z * 100f);
                var kk = (k, rm.vRoad[i]);
                if (!key.TryGetValue(kk, out int g)) { g = gp.Count; key[kk] = g; gp.Add(rm.v0[i]); gt.Add(float.NegativeInfinity); }
                rm.vGroup[i] = g; gt[g] = Mathf.Max(gt[g], rm.v0[i].y);
            }
            rm.gPos = gp.ToArray(); rm.gTop = gt.ToArray();
            rm.gAdj = new List<int>[gp.Count];
            for (int g = 0; g < gp.Count; g++) rm.gAdj[g] = new List<int>(6);
            foreach (var tris in rm.subTris)
                for (int t = 0; t < tris.Length; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = rm.vGroup[tris[t + e]], b = rm.vGroup[tris[t + (e + 1) % 3]];
                        if (a != b && !rm.gAdj[a].Contains(b)) { rm.gAdj[a].Add(b); rm.gAdj[b].Add(a); }
                    }
            rm.gFirst = new int[gp.Count];
            for (int i = n - 1; i >= 0; i--) rm.gFirst[rm.vGroup[i]] = i;
            rm.gRoads = new List<int>[gp.Count];
            for (int g = 0; g < gp.Count; g++) rm.gRoads[g] = new List<int>(1);
            for (int i = 0; i < n; i++) if (rm.gRoads[rm.vGroup[i]].Count == 0) rm.gRoads[rm.vGroup[i]].Add(rm.vRoad[i]);
        }

        /// <summary>
        /// Strict priority between two roads (a total order, so every overlap has exactly one winner and nothing can
        /// push back): station rules first (minor roads follow an apron; an apron follows public roads), then road
        /// class, then "carries the route", then a fixed tie-break. True if road B (rb) constrains road A (ra).
        /// </summary>

        /// <summary>Two places on the SAME road strip far apart along it (a loop or switchback lying over itself)
        /// are handled like two roads: the part carrying the route at that spot wins, else the later part.</summary>
        const float SelfOverlapUv = 1.2f;   // uv.y = s / width; 1.2 ≈ 5–8 m along the road (the ISBT loop passes back alongside only ~20 m later; folds are pinched separately)
        static bool SameRoadFar(RoadMesh m, int va, int vb) => m.rank >= PublicRoadRank && !m.station && m.isCarr[va] && m.isCarr[vb] && Mathf.Abs(m.uv[va].y - m.uv[vb].y) > SelfOverlapUv;   // carriageway uv only (shoulder uv uses another scale)
        static int projHint = -1;
        static readonly Dictionary<(RoadMesh, int), float> offCache = new Dictionary<(RoadMesh, int), float>();
        static bool SelfDominates(RoadMesh m, int va, int vb)
        {
            // the part whose surface matches the route centreline height (where the route is) wins
            // decided from the ORIGINAL geometry (v0) so the order cannot flip as passes move vertices: deciding it
            // from current heights let two legs of a loop take turns pushing each other down (a sinking cycle)
            float Off(int v)
            {
                if (offCache.TryGetValue((m, v), out float cached)) return cached;
                float res = OffRaw(v); offCache[(m, v)] = res; return res;
            }
            float OffRaw(int v)
            {
                var p = m.v0[v];
                float s = routeForCorridor.Project(p, ref projHint, out float lat, out float dist);
                if (dist > 6f) { projHint = -1; s = routeForCorridor.Project(p, ref projHint, out lat, out dist); }
                if (dist > 6f) return 99f;
                routeForCorridor.Sample(s, 0, out var c, out _);
                return Mathf.Abs(p.y - c.y);
            }
            if (!routeForCorridor) return m.uv[vb].y > m.uv[va].y;
            float oa = Off(va), ob = Off(vb);
            if (Mathf.Abs(oa - ob) > 0.05f) return ob < oa;
            return m.uv[vb].y > m.uv[va].y;
        }

        static bool B_isStation(int r) => r >= 100;

        static bool Dominates(RoadMesh A, int mA, int roadA, RoadMesh B, int mB, int roadB, Vector3 at)
        {
            // mitred joint: near the node they abut (no overlap to resolve); further along normal priority applies
            if (partners.TryGetValue((A, roadA, B, roadB), out var node) && new Vector2(at.x - node.x, at.z - node.z).magnitude < JointRadius) return false;
            if (A.station && B.station) return false;
            if (B.station) return A.rank < PublicRoadRank;
            if (A.station) return B.rank >= PublicRoadRank;
            if (B.rank != A.rank) return B.rank > A.rank;
            bool ra = A.onRoute.TryGetValue(roadA, out bool x) && x, rb = B.onRoute.TryGetValue(roadB, out bool y) && y;
            if (ra != rb) return rb;
            return mB != mA ? mB > mA : roadB > roadA;
        }

        /// <summary>Spread per-column changes back along the mesh (Dijkstra over its own connectivity) and apply them.</summary>
        static void RampAndApply(RoadMesh A, float[] delta, bool[] anchored)
        {
            int G = A.gPos.Length;
            var dist = new float[G]; var src = new int[G];
            var pq = new SortedSet<(float, int)>();
            for (int g = 0; g < G; g++) { dist[g] = anchored[g] ? 0 : float.PositiveInfinity; src[g] = anchored[g] ? g : -1; if (anchored[g]) pq.Add((0f, g)); }
            while (pq.Count > 0)
            {
                var (d, c) = pq.Min; pq.Remove(pq.Min);
                if (d > dist[c]) continue;
                foreach (int nb in A.gAdj[c])
                {
                    if (anchored[nb]) continue;
                    float nd = d + Vector2.Distance(new Vector2(A.gPos[c].x, A.gPos[c].z), new Vector2(A.gPos[nb].x, A.gPos[nb].z));
                    if (nd >= RampLength || nd >= dist[nb]) continue;
                    if (dist[nb] < float.PositiveInfinity) pq.Remove((dist[nb], nb));
                    dist[nb] = nd; src[nb] = src[c]; pq.Add((nd, nb));
                }
            }
            var final = new float[G];
            for (int g = 0; g < G; g++)
                final[g] = anchored[g] ? delta[g] : src[g] >= 0 ? delta[src[g]] * (1f - Mathf.SmoothStep(0f, 1f, dist[g] / RampLength)) : 0f;
            for (int i = 0; i < A.v.Length; i++) A.v[i].y += final[A.vGroup[i]];
        }


        /// <summary>
        /// After the junction passes a third road at the same node may have moved one partner of a mitred joint and
        /// not the other. Weld every joint again: matched vertices get one shared height (the mean), and each road
        /// ramps back to its own surface over RampLength.
        /// </summary>
        static int Rejoin(StringBuilder log)
        {
            int n = 0; float worst = 0;
            var perMesh = new Dictionary<RoadMesh, (float[] d, bool[] a)>();
            (float[] d, bool[] a) Get(RoadMesh m) { if (!perMesh.TryGetValue(m, out var t)) perMesh[m] = t = (new float[m.gPos.Length], new bool[m.gPos.Length]); return t; }
            foreach (var (X, Y, pairs) in joints)
            {
                foreach (var (xv, yv) in pairs)
                {
                    float hx = X.v[xv].y, hy = Y.v[yv].y;
                    if (Mathf.Abs(hx - hy) < 0.005f) continue;
                    float h = (hx + hy) * 0.5f;
                    var tx = Get(X); var ty = Get(Y);
                    int gx = X.vGroup[xv], gy = Y.vGroup[yv];
                    tx.d[gx] = h - hx; tx.a[gx] = true; ty.d[gy] = h - hy; ty.a[gy] = true;
                    worst = Mathf.Max(worst, Mathf.Abs(hx - hy)); n++;
                }
            }
            foreach (var kv in perMesh) RampAndApply(kv.Key, kv.Value.d, kv.Value.a);
            log.AppendLine($"Joints re-welded after junction passes: {n} vertex pairs (largest mismatch {worst:0.00} m), ramped over {RampLength:0} m");
            return n;
        }


        /// <summary>
        /// A shoulder may never stand above any carriageway (its own road's included: on the inside of a tight bend
        /// the outer shoulder edge, lifted toward the terrain by RoadDressing, folds back over the lane; at joints a
        /// partner's shoulder can lie over the other's lane). Only outer-shoulder vertices and their skirt move; the
        /// inner shoulder edge is the carriageway edge and stays.
        /// </summary>
        static void ShouldersUnder(List<RoadMesh> roads, StringBuilder log)
        {
            int fixedV = 0, it = 0; float worst = 0;
            var samples = new (float a, float b, float c)[] { (1, 0, 0), (0, 1, 0), (0, 0, 1), (.5f, .5f, 0), (0, .5f, .5f), (.5f, 0, .5f), (1 / 3f, 1 / 3f, 1 / 3f) };
            for (; it < 6; it++)
            {
                var hash = BuildHash(roads, true);
                int changedThis = 0;
                for (int mi = 0; mi < roads.Count; mi++)
                {
                    var A = roads[mi];
                    if (A.subTris.Length < 2) continue;
                    var carrPos = new HashSet<(long, int)>();
                    foreach (int i in A.subTris[0]) carrPos.Add(((((long)Mathf.RoundToInt(A.v0[i].x * 100f)) << 32) ^ (uint)Mathf.RoundToInt(A.v0[i].z * 100f), A.vRoad[i]));
                    var t = A.subTris[1];
                    var drop = new Dictionary<int, float>();          // vertex index -> lowering (outer shoulder only)
                    for (int k = 0; k < t.Length; k += 3)
                    {
                        Vector3 a = A.v[t[k]], b = A.v[t[k + 1]], c = A.v[t[k + 2]];
                        if (!IsTop(a, b, c)) continue;
                        float need = 0;
                        foreach (var w in samples)
                        {
                            Vector3 q = a * w.a + b * w.b + c * w.c;
                            long key = ((long)Mathf.FloorToInt(q.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(q.z / Cell);
                            if (!hash.TryGetValue(key, out var list)) continue;
                            foreach (var tr in list)
                            {
                                if (tr.sub != 0) continue;                                       // against carriageways only
                                var B = roads[tr.mesh]; var bt = B.subTris[0];
                                if (!HeightAt(B.v[bt[tr.t]], B.v[bt[tr.t + 1]], B.v[bt[tr.t + 2]], q.x, q.z, out float y)) continue;
                                float r = q.y - y;                                       // above the lane surface itself
                                if (r <= 0.02f || r > GradeSeparation) continue;         // shared edge (r≈0) is fine
                                need = Mathf.Max(need, r + 0.01f);
                            }
                        }
                        if (need <= 0) continue;
                        foreach (int vi in new[] { t[k], t[k + 1], t[k + 2] })
                        {
                            long pk = (((long)Mathf.RoundToInt(A.v0[vi].x * 100f)) << 32) ^ (uint)Mathf.RoundToInt(A.v0[vi].z * 100f);
                            if (carrPos.Contains((pk, A.vRoad[vi]))) continue;                  // inner edge = lane edge: keep
                            drop[vi] = Mathf.Max(drop.TryGetValue(vi, out float d0) ? d0 : 0f, need);
                        }
                        worst = Mathf.Max(worst, need);
                    }
                    if (drop.Count == 0) continue;
                    // move the whole column (outer shoulder vertex + skirt bottom) of the same road
                    var byCol = new Dictionary<int, float>();
                    foreach (var kv in drop) { int g = A.vGroup[kv.Key]; byCol[g] = Mathf.Max(byCol.TryGetValue(g, out float x) ? x : 0f, kv.Value); }
                    for (int i = 0; i < A.v.Length; i++)
                        if (byCol.TryGetValue(A.vGroup[i], out float d)) { A.v[i].y -= d; changedThis++; }
                }
                fixedV += changedThis;
                if (changedThis == 0) break;
                fixedV -= 0;
            }
            log.AppendLine($"Shoulders kept under every carriageway: {fixedV} shoulder/skirt vertices lowered (largest {worst:0.00} m) in {it + 1} passes");
        }


        /// <summary>
        /// Final rule, stated as the requirement itself: inside the route's carriageway nothing may stand above the
        /// route road's own surface. Reference = the route road surface at the centreline every 0.5 m (the road is
        /// flat across). Any road triangle inside the carriageway corridor (any road: loops, parallel legs, joint
        /// partners, aprons) that sticks up is lowered to just under the reference and ramped back along its mesh.
        /// </summary>
        static void RouteLaneAuthority(List<RoadMesh> roads, StringBuilder log)
        {
            var route = routeForCorridor;
            if (!route) return;
            const float ds = 0.5f, cell = 0.5f;
            int ns = Mathf.FloorToInt(route.Length / ds) + 1;
            var refY = new float[ns];
            var half = new float[ns];
            var hash0 = BuildHash(roads, true);
            for (int i = 0; i < ns; i++)
            {
                float s = i * ds;
                route.Sample(s, 0, out var c, out _);
                float best = float.PositiveInfinity, y0 = c.y;
                long key = ((long)Mathf.FloorToInt(c.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(c.z / Cell);
                if (hash0.TryGetValue(key, out var list))
                    foreach (var tr in list)
                    {
                        if (tr.sub != 0) continue;
                        var B = roads[tr.mesh]; var bt = B.subTris[0];
                        if (!HeightAt(B.v[bt[tr.t]], B.v[bt[tr.t + 1]], B.v[bt[tr.t + 2]], c.x, c.z, out float y)) continue;
                        if (Mathf.Abs(y - c.y) < best) { best = Mathf.Abs(y - c.y); y0 = y; }
                    }
                refY[i] = y0;
                float w = 99f;
                foreach (float o in new[] { -2f, 0f, 2f }) { var ri = route.RoadAt(Mathf.Clamp(s + o, 0, route.Length)); w = Mathf.Min(w, ri != null && ri.widthM > 1f ? ri.widthM : 6.4f); }
                half[i] = w * 0.5f;
            }
            // corridor raster: 0.5 m cells -> nearest route station index (by lateral distance)
            var corr = new Dictionary<long, (int i, float lat)>();
            for (int i = 0; i < ns; i++)
            {
                float s = i * ds;
                route.Sample(s, 0, out var c, out _);
                route.Sample(Mathf.Max(0, s - 2), 0, out var a, out _); route.Sample(Mathf.Min(route.Length, s + 2), 0, out var b, out _);
                var f = b - a; f.y = 0; if (f.sqrMagnitude < 1e-6f) continue;
                var right = Vector3.Cross(Vector3.up, f.normalized);
                for (float lat = -half[i]; lat <= half[i] + 1e-3f; lat += 0.25f)
                {
                    var p = c + right * lat;
                    long k = ((long)Mathf.FloorToInt(p.x / cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / cell);
                    if (!corr.TryGetValue(k, out var e) || Mathf.Abs(lat) < Mathf.Abs(e.lat)) corr[k] = (i, lat);
                }
            }
            var samples = new (float a, float b, float c)[] { (1, 0, 0), (0, 1, 0), (0, 0, 1), (.5f, .5f, 0), (0, .5f, .5f), (.5f, 0, .5f), (1 / 3f, 1 / 3f, 1 / 3f) };
            int fixes = 0, it = 0; float worst = 0;
            for (; it < 5; it++)
            {
                int fixesIt = 0;
                foreach (var A in roads)
                {
                    int G = A.gPos.Length;
                    var drop = new float[G]; var anch = new bool[G]; bool any = false;
                    for (int sub = 0; sub < A.subTris.Length; sub++)
                    {
                        var t = A.subTris[sub];
                        for (int k = 0; k < t.Length; k += 3)
                        {
                            Vector3 a = A.v[t[k]], b = A.v[t[k + 1]], c = A.v[t[k + 2]];
                            if (!IsTop(a, b, c)) continue;
                            float need = 0;
                            foreach (var w in samples)
                            {
                                Vector3 q = a * w.a + b * w.b + c * w.c;
                                long kk = ((long)Mathf.FloorToInt(q.x / cell) << 32) ^ (uint)Mathf.FloorToInt(q.z / cell);
                                if (!corr.TryGetValue(kk, out var e)) continue;
                                float r = q.y - refY[e.i];
                                if (r <= 0.05f || r > GradeSeparation) continue;     // camber/tolerance; bridges over the route
                                need = Mathf.Max(need, r + JoinBelow);
                            }
                            if (need <= 0) continue;
                            fixesIt++; any = true; worst = Mathf.Max(worst, need);
                            foreach (int vi in new[] { t[k], t[k + 1], t[k + 2] }) { int g = A.vGroup[vi]; drop[g] = Mathf.Min(drop[g], -need); anch[g] = true; }
                        }
                    }
                    if (any) RampAndApply(A, drop, anch);
                }
                fixes += fixesIt;
                if (fixesIt == 0) break;
            }
            log.AppendLine($"Route lane authority: {fixes} triangles lowered under the route lane surface (largest {worst:0.00} m) in {it + 1} passes");
        }


        /// <summary>
        /// Final lane guarantee: inside the route's own lane corridor (±half its actual width) every road vertex within
        /// 0.8 m of the route surface (anything above it up to GradeSeparation inside the lane proper) is set to that
        /// surface; every lane column is anchored, and roads leaving the lane ramp back to their own level over
        /// RampLength. Junction mouths, forks, loop overlaps and tilted narrow legs become one flat lane.
        /// </summary>
        static void RouteLaneFlatten(List<RoadMesh> roads, StringBuilder log)
        {
            var route = routeForCorridor; if (!route) return;
            const float ds = 0.5f, cell = 0.5f, Band = 0.8f;
            int ns = Mathf.FloorToInt(route.Length / ds) + 1;
            var refY = new float[ns]; var half = new float[ns]; var excess = new float[ns]; var rightAt = new Vector3[ns];
            var hash0 = BuildHash(roads, true);
            for (int i = 0; i < ns; i++)
            {
                float s = i * ds; route.Sample(s, 0, out var c, out _);
                float best = float.PositiveInfinity, y0 = c.y;
                long key = ((long)Mathf.FloorToInt(c.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(c.z / Cell);
                if (hash0.TryGetValue(key, out var list))
                    foreach (var tr in list)
                    {
                        if (tr.sub != 0) continue;
                        var B = roads[tr.mesh]; var bt = B.subTris[0];
                        if (!HeightAt(B.v[bt[tr.t]], B.v[bt[tr.t + 1]], B.v[bt[tr.t + 2]], c.x, c.z, out float y)) continue;
                        if (Mathf.Abs(y - c.y) < best) { best = Mathf.Abs(y - c.y); y0 = y; }
                    }
                refY[i] = y0;
                float w = 99f;
                foreach (float o in new[] { -2f, 0f, 2f }) { var ri = route.RoadAt(Mathf.Clamp(s + o, 0, route.Length)); w = Mathf.Min(w, ri != null && ri.widthM > 1f ? ri.widthM : 6.4f); }
                half[i] = w * 0.5f;
                route.Sample(Mathf.Max(0, s - 2), 0, out var ra, out _); route.Sample(Mathf.Min(route.Length, s + 2), 0, out var rb, out _);
                var fr = rb - ra; fr.y = 0; rightAt[i] = fr.sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, fr.normalized) : Vector3.right;
                // another carriageway standing over the lane (inside one big triangle whose corners all lie outside the
                // corridor, so no vertex rule reaches it — the 306 m fork): the lane must ride at least that high
                for (float lat = -(half[i] - 0.3f); lat <= half[i] - 0.3f + 1e-3f; lat += 0.5f)
                {
                    var q = c + rightAt[i] * lat;
                    long kq = ((long)Mathf.FloorToInt(q.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(q.z / Cell);
                    if (!hash0.TryGetValue(kq, out var lq)) continue;
                    foreach (var tr in lq)
                    {
                        if (tr.sub != 0) continue;
                        var B = roads[tr.mesh]; if (B.station) continue; var bt = B.subTris[0];
                        if (!HeightAt(B.v[bt[tr.t]], B.v[bt[tr.t + 1]], B.v[bt[tr.t + 2]], q.x, q.z, out float y)) continue;
                        float ex = y - y0;
                        if (ex > 0.12f && ex <= Band) excess[i] = Mathf.Max(excess[i], ex);
                    }
                }
            }
            // spread each excess ±15 m (≥ the smoothing support) so the smoothed lane still clears it at the peak
            {
                int R = Mathf.RoundToInt(15f / ds); var dil = new float[ns];
                for (int i = 0; i < ns; i++) if (excess[i] > 0) for (int j = Mathf.Max(0, i - R); j <= Mathf.Min(ns - 1, i + R); j++) dil[j] = Mathf.Max(dil[j], excess[i]);
                int raised = 0; float maxEx = 0;
                for (int i = 0; i < ns; i++) if (dil[i] > 0) { refY[i] += dil[i]; raised++; maxEx = Mathf.Max(maxEx, dil[i]); }
                log.AppendLine($"Route lane raised to clear a higher carriageway inside the lane: {raised * ds:0} m of route (largest {maxEx:0.00} m)");
            }
            // smooth vertical alignment: a real road has vertical curves, not steps or a 4 m sawtooth of grade changes
            // (found: a 0.36 m drop at the 307 m joint that grounded the coach's belly). Moving average over ±5 m,
            // three passes: macro grades and hills are kept, steps and kinks are rounded out.
            {
                int win = Mathf.RoundToInt(5f / ds);
                var tmp = new float[ns];
                for (int pass = 0; pass < 3; pass++)
                {
                    for (int i = 0; i < ns; i++)
                    {
                        int a = Mathf.Max(0, i - win), b = Mathf.Min(ns - 1, i + win);
                        float sum = 0; for (int j = a; j <= b; j++) sum += refY[j];
                        tmp[i] = sum / (b - a + 1);
                    }
                    System.Array.Copy(tmp, refY, ns);
                }
            }
            // corridor = lane + EdgeMargin: a triangle lying in the lane can have its outer vertex just beyond the
            // edge (found: 0.4 m wedges at 3974 m and in the ISBT yard road), so those vertices must be reached too
            const float EdgeMargin = 0.75f, ShoulderReach = 2f;   // shoulders only are reached out to ShoulderReach
            // sampled at 0.2 m both ways (< cell / 2): at 0.5 m along, diagonal stretches skipped whole cells and the
            // vertices in them were never levelled (found: +0.46 m shoulder vertex inside the lane at 9580 m)
            var corr = new Dictionary<long, (int i, float lat)>();
            for (float s = 0; s <= route.Length; s += 0.2f)
            {
                int i = Mathf.Clamp(Mathf.RoundToInt(s / ds), 0, ns - 1);
                route.Sample(s, 0, out var c, out _);
                route.Sample(Mathf.Max(0, s - 2), 0, out var a, out _); route.Sample(Mathf.Min(route.Length, s + 2), 0, out var b, out _);
                var f = b - a; f.y = 0; if (f.sqrMagnitude < 1e-6f) continue;
                var right = Vector3.Cross(Vector3.up, f.normalized);
                for (float lat = -half[i] - ShoulderReach; lat <= half[i] + ShoulderReach + 1e-3f; lat += 0.2f)
                {
                    var p = c + right * lat;
                    long k = ((long)Mathf.FloorToInt(p.x / cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / cell);
                    if (!corr.TryGetValue(k, out var e) || Mathf.Abs(lat) < Mathf.Abs(e.lat)) corr[k] = (i, lat);
                }
            }
            int moved = 0; float maxMove = 0;
            int pushed = 0, snapped = 0;
            foreach (var A in roads)
            {
                if (A.station && terraces.Any(x => x.m == A)) continue;   // terraced yards (ISBT) keep their terrace
                var top = new HashSet<int>();
                foreach (var t in A.subTris)
                    for (int k = 0; k < t.Length; k += 3)
                        if (IsTop(A.v[t[k]], A.v[t[k + 1]], A.v[t[k + 2]])) { top.Add(t[k]); top.Add(t[k + 1]); top.Add(t[k + 2]); }
                // shoulder slivers climbing out of the lane (298 m fork: a corner 2.95 m off a 3.75 m lane, 1.64 m up):
                // the shoulder's in-lane corners slide sideways to the lane edge — no height change, no ramp — so the
                // bank stands beside the lane instead of across it
                var carr = new HashSet<int>(); foreach (int vi in A.subTris[0]) carr.Add(A.vGroup[vi]);
                var gVert = new int[A.gPos.Length]; for (int vi = A.v.Length - 1; vi >= 0; vi--) gVert[A.vGroup[vi]] = vi;
                // a column (vGroup) moves as one, so "below the lane" must mean its HIGHEST vertex is below — a skirt
                // vertex under a flush lane vertex once lifted the whole column 0.86 m (16900 m)
                var colMax = new float[A.gPos.Length]; for (int g = 0; g < colMax.Length; g++) colMax[g] = float.NegativeInfinity;
                for (int vi = 0; vi < A.v.Length; vi++) { int g = A.vGroup[vi]; if (A.v[vi].y > colMax[g]) colMax[g] = A.v[vi].y; }
                // is this column joined (mesh edge) to a column lying on the lane surface? i.e. part of what is visible in the lane
                bool NextToLane(int g, float r) { foreach (int nb in A.gAdj[g]) if (Mathf.Abs(A.v[gVert[nb]].y - r) <= Band) return true; return false; }   // neighbour is (or will be flattened into) the lane
                var topSide = new HashSet<int>();
                for (int si = 1; si < A.subTris.Length; si++) { var t = A.subTris[si]; for (int k = 0; k < t.Length; k += 3) if (IsTop(A.v[t[k]], A.v[t[k + 1]], A.v[t[k + 2]])) { topSide.Add(t[k]); topSide.Add(t[k + 1]); topSide.Add(t[k + 2]); } }
                {
                    var push = new Dictionary<int, Vector3>();
                    // a visible shoulder/skirt corner hanging deep inside the lane (304 m: 4.9 m down at lat +1.5) slides out
                    foreach (int vi in topSide)
                    {
                        int g = A.vGroup[vi]; if (carr.Contains(g) || push.ContainsKey(g)) continue;
                        var p = A.v[vi];
                        long kk = ((long)Mathf.FloorToInt(p.x / cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / cell);
                        if (!corr.TryGetValue(kk, out var e) || Mathf.Abs(e.lat) >= half[e.i] - 0.05f) continue;
                        if (refY[e.i] - colMax[g] <= Band || !NextToLane(g, refY[e.i])) continue;
                        push[g] = rightAt[e.i] * ((e.lat < 0 ? -1f : 1f) * (half[e.i] + 0.05f) - e.lat);
                    }
                    for (int si = 1; si < A.subTris.Length; si++)
                    {
                        var t = A.subTris[si];
                        for (int k = 0; k < t.Length; k += 3)
                        {
                            if (!IsTop(A.v[t[k]], A.v[t[k + 1]], A.v[t[k + 2]])) continue;
                            float maxY = Mathf.Max(A.v[t[k]].y, Mathf.Max(A.v[t[k + 1]].y, A.v[t[k + 2]].y));
                            for (int j = 0; j < 3; j++)
                            {
                                int vi = t[k + j]; int g = A.vGroup[vi]; if (carr.Contains(g) || push.ContainsKey(g)) continue;
                                var p = A.v[vi];
                                long kk = ((long)Mathf.FloorToInt(p.x / cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / cell);
                                if (!corr.TryGetValue(kk, out var e) || Mathf.Abs(e.lat) >= half[e.i] - 0.05f) continue;
                                float r = refY[e.i];
                                if (Mathf.Abs(p.y - r) > Band || maxY - r < 0.15f) continue;   // only triangles that climb out of the lane
                                push[g] = rightAt[e.i] * ((e.lat < 0 ? -1f : 1f) * (half[e.i] + 0.05f) - e.lat);
                            }
                        }
                    }
                    if (push.Count > 0)
                    {
                        for (int vi = 0; vi < A.v.Length; vi++) if (push.TryGetValue(A.vGroup[vi], out var dv)) A.v[vi] += dv;
                        pushed += push.Count;
                    }
                }
                // per column: the highest top vertex decides; the whole column (incl. skirt) moves by the same amount
                var colDelta = new Dictionary<int, float>(); var colTarget = new Dictionary<int, float>();
                for (int vi = 0; vi < A.v.Length; vi++)
                {
                    var p = A.v[vi];
                    long kk = ((long)Mathf.FloorToInt(p.x / cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / cell);
                    if (!corr.TryGetValue(kk, out var e)) continue;
                    bool isTop = top.Contains(vi);   // over-lane applies to every vertex (sliver/skirt corners too)
                    float r = refY[e.i];
                    int g = A.vGroup[vi];
                    // anything standing over the lane itself (a diverging branch at a fork, its bank, an embankment) up to
                    // grade-separation height comes down to the lane; RampAndApply then lets that road climb back to its
                    // own level over RampLength, as a real fork separates gradually
                    float al = Mathf.Abs(e.lat), up = p.y - r; bool inCorr = al <= half[e.i] + EdgeMargin, carrG = carr.Contains(g);
                    bool overLane = inCorr && up > Band && up < GradeSeparation;
                    // the lane's own carriageway sagging far below inside the lane (302 m: edge vertex 1.02 m low)
                    bool underLane = isTop && carrG && al <= half[e.i] && r - colMax[g] > Band && r - colMax[g] < GradeSeparation && NextToLane(g, r);
                    // a side road's SHOULDER climbing away from inside the lane to a corner beyond the corridor (9581 m)
                    bool shoulderReach = isTop && !carrG && al > half[e.i] + EdgeMargin && up > 0.03f && up <= Band;
                    if (TracePoints != null)
                        foreach (var tp in TracePoints)
                            if (new Vector2(tp.x - p.x, tp.z - p.z).magnitude < 0.35f)
                                log.AppendLine($"TRACE lane-decision {A.go.name} v{vi} g{g} y {p.y:0.00} r {r:0.00} up {up:+0.00} lat {e.lat:+0.00} half {half[e.i]:0.00} top {isTop} carr {carrG} over {overLane} under {underLane} reach {shoulderReach} inCorr {inCorr}");
                    if (!overLane && !underLane && !shoulderReach && (!inCorr || !isTop || Mathf.Abs(up) > Band)) continue;
                    // already flush: anchored with zero change, so no ramp from a neighbour can pull it into a dip
                    float d = Mathf.Abs(p.y - r) < 0.03f ? 0f : (r - 0.01f) - p.y;
                    if (!colDelta.TryGetValue(g, out float d0) || Mathf.Abs(d) > Mathf.Abs(d0)) colDelta[g] = d;
                    colTarget[g] = r - 0.01f;
                }
                if (colDelta.Count == 0) continue;
                var delta = new float[A.gPos.Length]; var anch = new bool[A.gPos.Length];
                foreach (var kv in colDelta) { delta[kv.Key] = kv.Value; anch[kv.Key] = true; if (kv.Value != 0f) moved++; maxMove = Mathf.Max(maxMove, Mathf.Abs(kv.Value)); }
                RampAndApply(A, delta, anch);
                // one column can hold two visible vertices at different heights (a weld mismatch: 0.41 m at 304 m);
                // a single column delta keeps that gap, so every visible vertex of a lane column takes the lane height
                for (int vi = 0; vi < A.v.Length; vi++)
                    if (top.Contains(vi) && colTarget.TryGetValue(A.vGroup[vi], out float tgt))
                    {
                        float dv = tgt - A.v[vi].y;
                        if (Mathf.Abs(dv) > 0.03f && Mathf.Abs(dv) < GradeSeparation) { A.v[vi].y = tgt; snapped++; }
                    }
            }
            log.AppendLine($"Shoulder corners slid out of the route lane: {pushed}; visible lane vertices snapped within their column: {snapped}");
            log.AppendLine($"Route lane flattened: {moved} vertex columns inside the route lane set to the lane surface (largest change {maxMove:0.00} m), other surfaces ramped back over {RampLength:0} m");
        }


        public const float MainFreeze = 6f;            // P5-05: m around the main route centreline that extra-route passes never move
        public const float BuildingClearance = 0.4f;   // m beyond the carriageway edge
        /// <summary>
        /// Real building footprints (OSM / Microsoft, REAL_DATA) were found up to ~0.6 m inside the ESTIMATED route
        /// carriageway (class-default width, OSM has no width tag), so a bus in its lane scraped walls in town. Push
        /// building vertices out to BuildingClearance beyond the carriageway edge along the route (render LODs and
        /// collider meshes alike; DERIVED, sub-metre, within footprint accuracy). Idempotent.
        /// </summary>
        static void ClearRouteOfBuildings(StringBuilder log, RoutePath only = null)
        {
            var route = only ? only : routeForCorridor; if (!route) return;
            const float ds = 0.5f, cell = 0.5f;
            var corr = new Dictionary<long, (float lat, float half, Vector3 right)>();
            for (float s = 0; s <= route.Length; s += 0.2f)
            {
                route.Sample(s, 0, out var c, out _);
                route.Sample(Mathf.Max(0, s - 2), 0, out var a, out _); route.Sample(Mathf.Min(route.Length, s + 2), 0, out var b, out _);
                var f = b - a; f.y = 0; if (f.sqrMagnitude < 1e-6f) continue;
                var right = Vector3.Cross(Vector3.up, f.normalized);
                var ri = route.RoadAt(s); float half = (ri != null && ri.widthM > 1f ? ri.widthM : 6.4f) * 0.5f;
                for (float lat = -(half + BuildingClearance); lat <= half + BuildingClearance + 1e-3f; lat += 0.2f)
                {
                    var p = c + right * lat;
                    long k = ((long)Mathf.FloorToInt(p.x / cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / cell);
                    if (!corr.TryGetValue(k, out var e) || Mathf.Abs(lat) < Mathf.Abs(e.lat)) corr[k] = (lat, half, right);
                }
            }
            var done = new HashSet<Mesh>(); int moved = 0, meshes = 0; float maxPush = 0;
            void Process(Mesh m, Transform t)
            {
                if (!m || !done.Add(m)) return;
                var lv = m.vertices; var l2w = t.localToWorldMatrix; var w2l = t.worldToLocalMatrix; bool any = false;
                for (int i = 0; i < lv.Length; i++)
                {
                    var w = l2w.MultiplyPoint3x4(lv[i]);
                    long k = ((long)Mathf.FloorToInt(w.x / cell) << 32) ^ (uint)Mathf.FloorToInt(w.z / cell);
                    if (!corr.TryGetValue(k, out var e)) continue;
                    float need = e.half + BuildingClearance - Mathf.Abs(e.lat);
                    if (need <= 0.01f) continue;
                    w += e.right * (Mathf.Sign(e.lat == 0 ? 1f : e.lat) * need);
                    lv[i] = w2l.MultiplyPoint3x4(w); any = true; moved++; maxPush = Mathf.Max(maxPush, need);
                }
                if (!any) return;
                m.vertices = lv; m.RecalculateBounds(); EditorUtility.SetDirty(m); meshes++;
            }
            var root = GameObject.Find("Kangra_OSM"); if (!root) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.name.StartsWith("Bld_") || (mf.transform.parent && mf.transform.parent.name.StartsWith("Bld_"))) Process(mf.sharedMesh, mf.transform);
            foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true))
                if (mc.name.StartsWith("Bld_") || (mc.transform.parent && mc.transform.parent.name.StartsWith("Bld_")))
                { Process(mc.sharedMesh, mc.transform); var cm = mc.sharedMesh; mc.sharedMesh = null; mc.sharedMesh = cm; }
            log.AppendLine($"Buildings kept clear of the route carriageway: {moved:N0} vertices in {meshes} meshes pushed back to {BuildingClearance} m beyond the edge (largest {maxPush:0.00} m; DERIVED)");
        }

        static void WriteMeshes(List<RoadMesh> roads)
        {
            foreach (var r in roads)
            {
                // always write: mitring changes plan positions too (v0 is no longer the stored mesh)
                var w2l = r.go.transform.worldToLocalMatrix;
                var lv = new Vector3[r.v.Length];
                for (int i = 0; i < lv.Length; i++) lv[i] = w2l.MultiplyPoint3x4(r.v[i]);
                r.mesh.vertices = lv;
                r.mesh.RecalculateBounds();
                EditorUtility.SetDirty(r.mesh);
            }
        }

        // ------------------------------------------------------------------ 2. markings follow their surface
        static int Markings(List<RoadMesh> roads, StringBuilder log)
        {
            var before = BuildHash(roads, false);
            int moved = 0, meshes = 0;
            var root = GameObject.Find("Kangra_OSM");
            if (!root) return 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!(mf.name.StartsWith("RoadMarkings_") || mf.name.StartsWith("StopMarkings_")) || !mf.sharedMesh) continue;
                var m = mf.sharedMesh; var lv = m.vertices; var l2w = mf.transform.localToWorldMatrix; var w2l = mf.transform.worldToLocalMatrix;
                bool any = false;
                for (int i = 0; i < lv.Length; i++)
                {
                    var p = l2w.MultiplyPoint3x4(lv[i]);
                    long k = ((long)Mathf.FloorToInt(p.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / Cell);
                    if (!before.TryGetValue(k, out var list)) continue;
                    // the surface this marking was painted on: the closest one just below it
                    float bestGap = 0.3f, d = 0; bool found = false;
                    foreach (var tr in list)
                    {
                        var R = roads[tr.mesh]; var tris = R.subTris[tr.sub];
                        int a = tris[tr.t], b = tris[tr.t + 1], c = tris[tr.t + 2];
                        if (!HeightAt(R.v0[a], R.v0[b], R.v0[c], p.x, p.z, out float y0)) continue;
                        float gap = p.y - y0;
                        if (gap < -0.02f || gap > bestGap) continue;
                        HeightAt(R.v[a], R.v[b], R.v[c], p.x, p.z, out float y1);
                        bestGap = gap; d = y1 - y0; found = true;
                    }
                    if (!found || Mathf.Abs(d) < 1e-4f) continue;
                    p.y += d; lv[i] = w2l.MultiplyPoint3x4(p); any = true; moved++;
                }
                if (!any) continue;
                m.vertices = lv; m.RecalculateBounds(); EditorUtility.SetDirty(m); meshes++;
            }
            log.AppendLine($"Markings: {moved:N0} vertices in {meshes} meshes moved with their road surface");
            // markings painted on the part of a narrowed carriageway that no longer exists: collapse those triangles
            if (narrowed.Count > 0)
            {
                var after = BuildHash(roads, true); int removed = 0;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.name.StartsWith("RoadMarkings_") || !mf.sharedMesh) continue;
                    var m = mf.sharedMesh; var lv = m.vertices; var l2w = mf.transform.localToWorldMatrix; var tris = m.triangles; bool any = false;
                    for (int k = 0; k < tris.Length; k += 3)
                    {
                        var c = (l2w.MultiplyPoint3x4(lv[tris[k]]) + l2w.MultiplyPoint3x4(lv[tris[k + 1]]) + l2w.MultiplyPoint3x4(lv[tris[k + 2]])) / 3f;
                        bool nearNarrowed = false, onRoad = false;
                        long key = ((long)Mathf.FloorToInt(c.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(c.z / Cell);
                        if (before.TryGetValue(key, out var lb))
                            foreach (var tr in lb) { var R = roads[tr.mesh]; var t = R.subTris[tr.sub]; if (tr.sub == 0 && narrowed.Contains((R, R.vRoad[t[tr.t]])) && HeightAt(R.v0[t[tr.t]], R.v0[t[tr.t + 1]], R.v0[t[tr.t + 2]], c.x, c.z, out _)) nearNarrowed = true; }
                        if (!nearNarrowed) continue;
                        if (after.TryGetValue(key, out var la))
                            foreach (var tr in la) { var R = roads[tr.mesh]; var t = R.subTris[tr.sub]; if (tr.sub == 0 && HeightAt(R.v[t[tr.t]], R.v[t[tr.t + 1]], R.v[t[tr.t + 2]], c.x, c.z, out float y) && Mathf.Abs(y - c.y) < 0.3f) onRoad = true; }
                        if (onRoad) continue;
                        tris[k + 1] = tris[k]; tris[k + 2] = tris[k]; removed++; any = true;
                    }
                    if (any) { m.triangles = tris; EditorUtility.SetDirty(m); }
                }
                log.AppendLine($"Markings off the narrowed single-lane carriageway removed: {removed} triangles");
            }
            return moved;
        }

        // ------------------------------------------------------------------ 3. terrain
        static void Terrain(List<RoadMesh> roads, StringBuilder log)
        {
            var t = UnityEngine.Terrain.activeTerrains.FirstOrDefault(x => x.name == "Terrain_Kangra");
            if (!t) { log.AppendLine("Terrain_Kangra not found"); return; }
            var td = t.terrainData; int res = td.heightmapResolution; Vector3 tp = t.transform.position, size = td.size;
            float cx = size.x / (res - 1), cz = size.z / (res - 1);
            var ceil = new float[res, res];
            for (int z = 0; z < res; z++) for (int x = 0; x < res; x++) ceil[z, x] = float.PositiveInfinity;
            var poly = new List<Vector3>(8); var tmp = new List<Vector3>(8);
            foreach (var r in roads)
                for (int s = 0; s < r.subTris.Length; s++)
                {
                    float margin = s == 0 ? CarriagewayMargin : ShoulderMargin;
                    var tris = r.subTris[s];
                    for (int k = 0; k < tris.Length; k += 3)
                    {
                        Vector3 a = r.v[tris[k]], b = r.v[tris[k + 1]], c = r.v[tris[k + 2]];
                        if (!IsTop(a, b, c)) continue;
                        float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                        float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                        int x0 = Mathf.Max(0, Mathf.FloorToInt((minX - tp.x) / cx)), x1 = Mathf.Min(res - 1, Mathf.CeilToInt((maxX - tp.x) / cx));
                        int z0 = Mathf.Max(0, Mathf.FloorToInt((minZ - tp.z) / cz)), z1 = Mathf.Min(res - 1, Mathf.CeilToInt((maxZ - tp.z) / cz));
                        for (int gz = z0; gz <= z1; gz++)
                            for (int gx = x0; gx <= x1; gx++)
                            {
                                // the four terrain cells around this vertex: clip the road triangle to them and take
                                // the lowest road height there (a plane's minimum over a polygon is at a vertex)
                                float vx = tp.x + gx * cx, vz = tp.z + gz * cz;
                                poly.Clear(); poly.Add(a); poly.Add(b); poly.Add(c);
                                Clip(poly, tmp, 0, vx - cx, true); Clip(poly, tmp, 0, vx + cx, false);
                                Clip(poly, tmp, 2, vz - cz, true); Clip(poly, tmp, 2, vz + cz, false);
                                if (poly.Count < 3) continue;
                                float lo = float.PositiveInfinity;
                                foreach (var q in poly) lo = Mathf.Min(lo, q.y);
                                float lim = lo - margin;
                                if (lim < ceil[gz, gx]) ceil[gz, gx] = lim;
                            }
                    }
                }
            // terraced aprons: terrain under them follows the terrace both ways (a built-up yard, not a floating slab)
            var floorH = new float[res, res];
            for (int z = 0; z < res; z++) for (int x = 0; x < res; x++) floorH[z, x] = float.NegativeInfinity;
            foreach (var tr in terraces)
            {
                var r = tr.m;
                for (int s0 = 0; s0 < r.subTris.Length; s0++)
                {
                    var tris = r.subTris[s0];
                    for (int k = 0; k < tris.Length; k += 3)
                    {
                        Vector3 a = r.v[tris[k]], b = r.v[tris[k + 1]], c = r.v[tris[k + 2]];
                        if (!IsTop(a, b, c)) continue;
                        int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - tp.x) / cx)), x1 = Mathf.Min(res - 1, Mathf.CeilToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - tp.x) / cx));
                        int z0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - tp.z) / cz)), z1 = Mathf.Min(res - 1, Mathf.CeilToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) - tp.z) / cz));
                        for (int gz = z0; gz <= z1; gz++)
                            for (int gx = x0; gx <= x1; gx++)
                                if (HeightAt(a, b, c, tp.x + gx * cx, tp.z + gz * cz, out float y)) floorH[gz, gx] = Mathf.Max(floorH[gz, gx], y - 0.15f);
                    }
                }
            }
            // widened hairpins: built-up strip under the new outer part of the road
            foreach (var r in roads)
                for (int s0 = 0; s0 < r.subTris.Length; s0++)
                {
                    var tris = r.subTris[s0];
                    for (int k = 0; k < tris.Length; k += 3)
                    {
                        if (!widenedVerts.Contains((r, tris[k])) && !widenedVerts.Contains((r, tris[k + 1])) && !widenedVerts.Contains((r, tris[k + 2]))) continue;
                        Vector3 a = r.v[tris[k]], b = r.v[tris[k + 1]], c = r.v[tris[k + 2]];
                        if (!IsTop(a, b, c)) continue;
                        int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - tp.x) / cx)), x1 = Mathf.Min(res - 1, Mathf.CeilToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - tp.x) / cx));
                        int z0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - tp.z) / cz)), z1 = Mathf.Min(res - 1, Mathf.CeilToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) - tp.z) / cz));
                        for (int gz = z0; gz <= z1; gz++)
                            for (int gx = x0; gx <= x1; gx++)
                                if (HeightAt(a, b, c, tp.x + gx * cx, tp.z + gz * cz, out float y)) floorH[gz, gx] = Mathf.Max(floorH[gz, gx], y - 0.15f);
                    }
                }
            var h = td.GetHeights(0, 0, res, res);
            int raisedV = 0; float maxRaise = 0;
            if (terraces.Count > 0 || widenedVerts.Count > 0)
            {
                // embankment: raise to the terrace floor, blended out over 10 m
                const float Emb = 10f;
                int ex = Mathf.CeilToInt(Emb / cx), ez = Mathf.CeilToInt(Emb / cz);
                var raise = new float[res, res];
                for (int z = 0; z < res; z++)
                    for (int x = 0; x < res; x++)
                    {
                        if (float.IsNegativeInfinity(floorH[z, x])) continue;
                        float cur = tp.y + h[z, x] * size.y, up = floorH[z, x] - cur;
                        if (up <= 0) continue;
                        for (int dz = -ez; dz <= ez; dz++)
                            for (int dx = -ex; dx <= ex; dx++)
                            {
                                int X = x + dx, Z = z + dz;
                                if (X < 0 || Z < 0 || X >= res || Z >= res) continue;
                                float dist = Mathf.Sqrt(dx * dx * cx * cx + dz * dz * cz * cz);
                                float w = float.IsNegativeInfinity(floorH[Z, X]) ? (dist >= Emb ? 0f : 1f - Mathf.SmoothStep(0f, 1f, dist / Emb)) : (dx == 0 && dz == 0 ? 1f : 0f);
                                if (w > 0) raise[Z, X] = Mathf.Max(raise[Z, X], up * w);
                            }
                    }
                for (int z = 0; z < res; z++)
                    for (int x = 0; x < res; x++)
                        if (raise[z, x] > 0) { h[z, x] += raise[z, x] / size.y; raisedV++; maxRaise = Mathf.Max(maxRaise, raise[z, x]); }
            }
            var drop = new float[res, res];
            int changed = 0, buried = 0; float maxDrop = 0; double sumDrop = 0;
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    if (float.IsPositiveInfinity(ceil[z, x])) continue;
                    float cur = tp.y + h[z, x] * size.y;
                    if (cur <= ceil[z, x]) continue;
                    float d = cur - ceil[z, x];
                    if (d > OffRouteMaxTerrainDrop && !NearRoute(new Vector3(tp.x + x * cx, 0, tp.z + z * cz))) { buried++; continue; }
                    drop[z, x] = d; changed++; maxDrop = Mathf.Max(maxDrop, d); sumDrop += d;
                }
            // falloff: neighbours outside the road footprint follow a fraction of the lowering, so the cut blends
            int rx = Mathf.CeilToInt(Falloff / cx), rz = Mathf.CeilToInt(Falloff / cz), blended = 0;
            var extra = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float d = drop[z, x];
                    if (d <= 0) continue;
                    for (int dz = -rz; dz <= rz; dz++)
                        for (int dx = -rx; dx <= rx; dx++)
                        {
                            int X = x + dx, Z = z + dz;
                            if (X < 0 || Z < 0 || X >= res || Z >= res || !float.IsPositiveInfinity(ceil[Z, X])) continue;
                            float dist = Mathf.Sqrt(dx * dx * cx * cx + dz * dz * cz * cz);
                            if (dist >= Falloff) continue;
                            float w = 1f - Mathf.SmoothStep(0f, 1f, dist / Falloff);
                            extra[Z, X] = Mathf.Max(extra[Z, X], d * w);
                        }
                }
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float d = drop[z, x] > 0 ? drop[z, x] : extra[z, x];
                    if (d <= 0) continue;
                    if (drop[z, x] <= 0) blended++;
                    // round DOWN to the 16-bit height step so storage never pushes a vertex back up
                    float hn = h[z, x] - d / size.y;
                    h[z, x] = Mathf.Max(0f, Mathf.Floor(hn * 65535f) / 65535f);
                }
            Undo.RegisterCompleteObjectUndo(td, "Road conformity");
            td.SetHeights(0, 0, h);
            EditorUtility.SetDirty(td);
            log.AppendLine($"Terrain: {changed:N0} vertices under road footprints lowered (max {maxDrop:0.00} m, mean {(changed > 0 ? sumDrop / changed : 0):0.00} m); {blended:N0} neighbours blended over {Falloff:0} m; raised only under terraced station aprons and widened hairpins: {raisedV:N0} vertices (max {maxRaise:0.00} m, 10 m embankment); {buried:N0} off-route vertices over roads buried >{OffRouteMaxTerrainDrop:0} m left unchanged (pre-existing, no trenches cut)");
        }

        /// <summary>Sutherland–Hodgman clip of a polygon (XZ) against an axis-aligned half-plane.</summary>
        static void Clip(List<Vector3> poly, List<Vector3> tmp, int axis, float bound, bool keepGreater)
        {
            if (poly.Count == 0) return;
            tmp.Clear();
            for (int i = 0; i < poly.Count; i++)
            {
                Vector3 p = poly[i], q = poly[(i + 1) % poly.Count];
                float pv = p[axis] - bound, qv = q[axis] - bound;
                if (!keepGreater) { pv = -pv; qv = -qv; }
                bool pin = pv >= 0, qin = qv >= 0;
                if (pin) tmp.Add(p);
                if (pin != qin) tmp.Add(Vector3.Lerp(p, q, pv / (pv - qv)));
            }
            poly.Clear(); poly.AddRange(tmp);
        }

        // ------------------------------------------------------------------ 4. route heights
        static void RouteHeights(StringBuilder log)
        {
            var route = MainRoute;
            if (!route) return;
            var hits = new RaycastHit[16];
            int moved = 0; float maxMove = 0;
            var stations = Object.FindObjectsByType<BusStationInfo>(FindObjectsSortMode.None);
            for (int i = 0; i < route.points.Count; i++)
            {
                var w = route.transform.TransformPoint(route.points[i]);
                foreach (var st in stations)
                {
                    var tr = terraces.FirstOrDefault(x => x.m.go.name == "Road_Station_" + st.osmWayId);
                    if (tr.m != null && st.Contains(w)) w.y += TerraceDelta(tr, w);   // the yard moved: follow it, then snap
                }
                // the TOPMOST road surface within ±GradeSeparation: that is what the wheels run on. (Nearest-to-old-height
                // picked a yard road buried 1.6 m under the ISBT terrace.) Real grade separations (bridges) are > 4.5 m,
                // so an overpass above the route is never inside this window.
                int n = Physics.RaycastNonAlloc(w + Vector3.up * 3f, Vector3.down, hits, 6f, ~0, QueryTriggerInteraction.Ignore);
                float top = float.NegativeInfinity;
                for (int k = 0; k < n; k++)
                {
                    if (!hits[k].collider.name.StartsWith("Road_")) continue;
                    float hy = hits[k].point.y;
                    if (Mathf.Abs(hy - w.y) < GradeSeparation && hy > top) top = hy;
                }
                if (float.IsNegativeInfinity(top)) continue;
                float best = Mathf.Abs(top - w.y), y = top;
                if (best < 0.005f) continue;
                maxMove = Mathf.Max(maxMove, best); moved++;
                w.y = y; route.points[i] = route.transform.InverseTransformPoint(w);
            }
            route.Build();
            EditorUtility.SetDirty(route);
            log.AppendLine($"Route: {moved} of {route.points.Count} point heights re-snapped to the road surface (max {maxMove:0.00} m; plan positions unchanged)");
        }
    }
}
