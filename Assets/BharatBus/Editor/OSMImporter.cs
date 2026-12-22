using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Imports real roads, buildings, bus stops and the bus route from an OpenStreetMap .osm (XML)
    /// file, fitted onto a Unity Terrain made from real elevation data (see README: "Kangra map").
    ///
    /// Menu: Bharat Bus > OSM Importer
    /// Map data © OpenStreetMap contributors (ODbL). Show this credit in your game.
    /// </summary>
    public partial class OSMImporter : EditorWindow
    {
        // ---------- settings ----------
        string osmPath = "";
        // Kangra corridor: Dharamshala – Kangra – Nagrota Bagwan – Palampur – Baijnath
        double south = 32.00, west = 76.20, north = 32.30, east = 76.72;
        float worldScale = 1f;
        float minElevation = 400f, maxElevation = 5200f;

        bool importRoads = true, importBuildings = true, importBusStops = true, buildRoute = true;
        string routeMatch = "154";                     // text found in the road's ref or name tag
        double routeStartLat = 32.2190, routeStartLon = 76.3234; // Dharamshala (used only when no start station is set)
        [Tooltip("OSM name of the amenity=bus_station where the route starts / ends (empty = old behaviour).")]
        string routeStartStation = "", routeEndStation = "";
        [Tooltip("Extra real footprints where OSM has none (Microsoft ML footprints, 'lon lat lon lat …' per line). Empty = OSM only.")]
        string extraBuildingsPath = "";
        float detailCorridorM = 300f;   // buildings this close to the route (or a route station) get full LOD0 detail
        float busStopMaxDistance = 30f;

        Terrain terrain;
        bool fitToTerrain = true, carveTerrain = true;
        float maxGradePercent = 14f;
        float carveBlend = 8f;

        Material roadMaterial, buildingMaterial, roofMaterial;
        [SerializeField] Passenger[] passengerPrefabs = new Passenger[0];
        string outputFolder = "Assets/BharatBus/Generated/Kangra";
        float chunkSize = 1000f;
        bool addColliders = true;

        Vector2 scroll;

        [MenuItem("Bharat Bus/OSM Importer")]
        static void Open() => GetWindow<OSMImporter>("OSM Importer");

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.HelpBox("1) Download the .osm file (README has the Overpass query).\n2) Create a Terrain, click 'Align terrain', then import the elevation RAW into it.\n3) Click IMPORT.", MessageType.Info);

            GUILayout.Label("Source", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            osmPath = EditorGUILayout.TextField(".osm file", osmPath);
            if (GUILayout.Button("…", GUILayout.Width(30))) { var p = EditorUtility.OpenFilePanel("OSM XML", "", "osm,xml"); if (!string.IsNullOrEmpty(p)) osmPath = p; }
            EditorGUILayout.EndHorizontal();

            GUILayout.Label("Area (lat/lon)", EditorStyles.boldLabel);
            south = EditorGUILayout.DoubleField("South", south);
            west = EditorGUILayout.DoubleField("West", west);
            north = EditorGUILayout.DoubleField("North", north);
            east = EditorGUILayout.DoubleField("East", east);
            worldScale = EditorGUILayout.Slider(new GUIContent("World scale", "1 = real size. 0.5 makes the map half as big (like Bus Simulator Indonesia) — also scales heights so slopes stay drivable."), worldScale, 0.25f, 1f);
            Vector2 sz = ProjectSize();
            EditorGUILayout.LabelField("Map size in Unity", $"{sz.x / 1000f:0.0} km × {sz.y / 1000f:0.0} km");

            GUILayout.Label("Terrain", EditorStyles.boldLabel);
            terrain = (Terrain)EditorGUILayout.ObjectField("Terrain", terrain, typeof(Terrain), true);
            minElevation = EditorGUILayout.FloatField("Lowest elevation (m)", minElevation);
            maxElevation = EditorGUILayout.FloatField("Highest elevation (m)", maxElevation);
            if (GUILayout.Button("Align terrain to this area")) AlignTerrain();
            fitToTerrain = EditorGUILayout.Toggle("Put roads on terrain", fitToTerrain);
            carveTerrain = EditorGUILayout.Toggle("Flatten terrain under roads", carveTerrain);
            maxGradePercent = EditorGUILayout.Slider("Max road gradient %", maxGradePercent, 5f, 25f);

            GUILayout.Label("What to import", EditorStyles.boldLabel);
            importRoads = EditorGUILayout.Toggle("Roads", importRoads);
            importBuildings = EditorGUILayout.Toggle("Buildings", importBuildings);
            importBusStops = EditorGUILayout.Toggle("Bus stops (from OSM)", importBusStops);
            buildRoute = EditorGUILayout.Toggle("Bus route", buildRoute);
            if (buildRoute)
            {
                routeMatch = EditorGUILayout.TextField(new GUIContent("Route road ref/name contains", "e.g. 154 for NH154, or a road name"), routeMatch);
                routeStartLat = EditorGUILayout.DoubleField("Route start lat", routeStartLat);
                routeStartLon = EditorGUILayout.DoubleField("Route start lon", routeStartLon);
            }
            busStopMaxDistance = EditorGUILayout.FloatField("Bus stop max distance from route (m)", busStopMaxDistance);

            GUILayout.Label("Output", EditorStyles.boldLabel);
            roadMaterial = (Material)EditorGUILayout.ObjectField("Road material", roadMaterial, typeof(Material), false);
            buildingMaterial = (Material)EditorGUILayout.ObjectField("Building wall material", buildingMaterial, typeof(Material), false);
            roofMaterial = (Material)EditorGUILayout.ObjectField("Roof material", roofMaterial, typeof(Material), false);
            SerializedObject so = new SerializedObject(this);
            EditorGUILayout.PropertyField(so.FindProperty("passengerPrefabs"), true);
            so.ApplyModifiedProperties();
            outputFolder = EditorGUILayout.TextField("Mesh folder", outputFolder);
            chunkSize = EditorGUILayout.FloatField("Chunk size (m)", chunkSize);
            addColliders = EditorGUILayout.Toggle("Add mesh colliders", addColliders);

            EditorGUILayout.Space();
            GUI.enabled = File.Exists(osmPath);
            if (GUILayout.Button("IMPORT", GUILayout.Height(36))) Run();
            GUI.enabled = true;
            EditorGUILayout.EndScrollView();
        }

        // ---------- projection ----------
        double Lat0 => (south + north) * 0.5;
        double Lon0 => (west + east) * 0.5;
        float X(double lon) => (float)((lon - Lon0) * 111320.0 * Math.Cos(Lat0 * Math.PI / 180.0) * worldScale);
        float Z(double lat) => (float)((lat - Lat0) * 110574.0 * worldScale);
        Vector2 ProjectSize() => new Vector2(X(east) - X(west), Z(north) - Z(south));

        void AlignTerrain()
        {
            if (!terrain) { EditorUtility.DisplayDialog("OSM Importer", "Assign a Terrain first.", "OK"); return; }
            Undo.RecordObject(terrain.terrainData, "Align terrain");
            Undo.RecordObject(terrain.transform, "Align terrain");
            Vector2 s = ProjectSize();
            terrain.terrainData.size = new Vector3(s.x, (maxElevation - minElevation) * worldScale, s.y);
            terrain.transform.position = new Vector3(X(west), 0f, Z(south));
            EditorUtility.SetDirty(terrain.terrainData);
            Debug.Log($"Terrain aligned: {s.x:0} × {s.y:0} m, height {(maxElevation - minElevation) * worldScale:0} m. Now import your RAW heightmap (Terrain > Settings > Import Raw, 16-bit, Windows byte order).");
        }

        // ---------- data ----------
        struct LL { public double lat, lon; }
        class Way { public long id; public List<long> refs = new List<long>(); public Dictionary<string, string> tags = new Dictionary<string, string>(); }

        Dictionary<long, LL> nodes;
        Dictionary<long, Dictionary<string, string>> nodeTags;
        readonly List<(long id, string amenity)> facilityNodes = new List<(long, string)>();
        List<Way> ways;

        static readonly Dictionary<string, float> RoadWidth = new Dictionary<string, float>
        {
            {"motorway",14f},{"trunk",9f},{"primary",8f},{"secondary",7f},{"tertiary",6f},
            {"unclassified",5f},{"residential",5f},{"living_street",4f},{"service",3.5f},{"track",3f},
            {"motorway_link",6f},{"trunk_link",6f},{"primary_link",6f},{"secondary_link",5.5f},{"tertiary_link",5f},
        };

        void Parse()
        {
            nodes = new Dictionary<long, LL>(1 << 20);
            nodeTags = new Dictionary<long, Dictionary<string, string>>();
            ways = new List<Way>();
            var ci = CultureInfo.InvariantCulture;
            var settings = new XmlReaderSettings { IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore };
            using (var r = XmlReader.Create(osmPath, settings))
            {
                Way cur = null;
                long curNode = 0;
                Dictionary<string, string> curNodeTags = null;
                while (r.Read())
                {
                    if (r.NodeType == XmlNodeType.Element)
                    {
                        switch (r.Name)
                        {
                            case "node":
                                long id = long.Parse(r.GetAttribute("id"), ci);
                                nodes[id] = new LL { lat = double.Parse(r.GetAttribute("lat"), ci), lon = double.Parse(r.GetAttribute("lon"), ci) };
                                if (!r.IsEmptyElement) { curNode = id; curNodeTags = new Dictionary<string, string>(); }
                                break;
                            case "way":
                                cur = new Way { id = long.Parse(r.GetAttribute("id"), ci) };
                                if (r.IsEmptyElement) { ways.Add(cur); cur = null; }
                                break;
                            case "nd":
                                cur?.refs.Add(long.Parse(r.GetAttribute("ref"), ci));
                                break;
                            case "tag":
                                if (cur != null) cur.tags[r.GetAttribute("k")] = r.GetAttribute("v");
                                else if (curNodeTags != null) curNodeTags[r.GetAttribute("k")] = r.GetAttribute("v");
                                break;
                        }
                    }
                    else if (r.NodeType == XmlNodeType.EndElement)
                    {
                        if (r.Name == "way" && cur != null) { ways.Add(cur); cur = null; }
                        else if (r.Name == "node" && curNode != 0)
                        {
                            if (curNodeTags != null && IsBusStop(curNodeTags)) nodeTags[curNode] = curNodeTags;
                            if (curNodeTags != null && curNodeTags.TryGetValue("amenity", out var amn) && (amn == "toilets" || amn == "public_bath" || amn == "drinking_water")) facilityNodes.Add((curNode, amn));
                            curNode = 0; curNodeTags = null;
                        }
                    }
                }
            }
            Debug.Log($"OSM: {nodes.Count:N0} nodes, {ways.Count:N0} ways, {nodeTags.Count} bus stops.");
        }

        static bool IsBusStop(Dictionary<string, string> t) =>
            (t.TryGetValue("highway", out var h) && h == "bus_stop") ||
            (t.TryGetValue("amenity", out var a) && a == "bus_station") ||
            (t.TryGetValue("public_transport", out var p) && (p == "platform" || p == "stop_position") && t.ContainsKey("bus"));

        Vector3 P(long nodeId)
        {
            var n = nodes[nodeId];
            return new Vector3(X(n.lon), 0f, Z(n.lat));
        }

        float GroundY(Vector3 p)
        {
            if (!terrain || !fitToTerrain) return 0f;
            return terrain.SampleHeight(p) + terrain.transform.position.y;
        }

        // ---------- main ----------
        void Run()
        {
            try
            {
                EditorUtility.DisplayProgressBar("OSM Importer", "Reading OSM file…", 0.05f);
                Parse();
                EnsureFolder(outputFolder);
                RoadDressing.CleanGenerated(outputFolder);
                wayById = new Dictionary<long, Way>();
                foreach (var w in ways) wayById[w.id] = w;
                graph = BuildGraph();
                stations = CollectStations();
                startStation = FindStation(routeStartStation);
                endStation = FindStation(routeEndStation);
                if (terrain && fitToTerrain)
                    foreach (var st in new[] { startStation, endStation }) if (st != null) FlattenStation(st);
                RoadDressing.Exclusions = new List<List<Vector3>>();
                foreach (var st in new[] { startStation, endStation }) if (st != null) RoadDressing.Exclusions.Add(st.ring);
                var root = new GameObject("Kangra_OSM");
                Undo.RegisterCreatedObjectUndo(root, "OSM import");

                // 1. road centre-lines: resampled with every OSM node kept as a vertex, heights smoothed
                //    per way and then made identical at shared junction nodes (no steps between ways)
                EditorUtility.DisplayProgressBar("OSM Importer", "Preparing roads…", 0.2f);
                var roads = PrepareRoads();

                // 2. carve terrain under roads (corridor = asphalt + shoulder + drain), bridges excluded
                if (carveTerrain && terrain && fitToTerrain && importRoads)
                {
                    EditorUtility.DisplayProgressBar("OSM Importer", "Flattening terrain under roads…", 0.35f);
                    Carve(roads);
                    foreach (var st in new[] { startStation, endStation }) if (st != null) FlattenStation(st, true);
                }

                // 3. road surfaces (asphalt + shoulders + skirts) and markings
                RoadDressing.Mats dress = null;
                if (importRoads)
                {
                    EditorUtility.DisplayProgressBar("OSM Importer", "Building road meshes…", 0.5f);
                    dress = RoadDressing.EnsureMaterials(roadMaterial);
                    foreach (var r in roads) RoadDressing.Analyze(r, fitToTerrain ? terrain : null);
                    var parent = new GameObject("Roads").transform; parent.SetParent(root.transform);
                    RoadDressing.BuildRoadSurfaces(roads, ChunkKey, parent, dress, outputFolder, addColliders);
                    RoadDressing.BuildMarkings(roads, ChunkKey, parent, dress, outputFolder);
                }

                int badCols = RoadDressing.RefreshColliders(root.transform);
                if (badCols > 0) Debug.LogWarning($"[Road] {badCols} mesh colliders could not be registered with physics");

                // 5. route
                RoutePath route = null;
                if (buildRoute)
                {
                    EditorUtility.DisplayProgressBar("OSM Importer", "Building bus route…", 0.8f);
                    route = BuildRoute(root.transform);
                    if (route) { var ds = route.gameObject.AddComponent<DataSource>(); ds.dataClass = DataClass.Derived; ds.note = "Path over real OSM ways (REAL_DATA); points resampled every ≤4 m, heights from the built road surface (DERIVED)."; }
                }

                // 4. buildings (after the route, so the detailed corridor follows it)
                if (importBuildings)
                {
                    EditorUtility.DisplayProgressBar("OSM Importer", "Building houses…", 0.84f);
                    BuildBuildings(root.transform, roads, route);
                }

                // 6. bus stops
                var stops = new List<(BusStop stop, bool shelter)>();
                if (importBusStops && route)
                {
                    EditorUtility.DisplayProgressBar("OSM Importer", "Placing bus stops…", 0.88f);
                    stops = PlaceStops(root.transform, route);
                }
                if (importRoads && dress != null && route && (startStation != null || endStation != null))
                {
                    EditorUtility.DisplayProgressBar("OSM Importer", "Bus stations…", 0.91f);
                    StationDressing.Build(ToData(startStation), ToData(endStation), route, root.transform, dress, outputFolder, fitToTerrain ? terrain : null);
                    // M0b: make joining roads, aprons and terrain conform to the final road surfaces
                    if (fitToTerrain && terrain && !RoadTerrainConformity.SkipInImport) RoadTerrainConformity.Run(false);
                }

                // 7. roadside infrastructure: parapets, barriers, walls, drains, signs, milestones, poles, stop furniture
                if (importRoads && dress != null)
                {
                    EditorUtility.DisplayProgressBar("OSM Importer", "Roadside details…", 0.93f);
                    var details = new GameObject("RoadDetails").transform; details.SetParent(root.transform);
                    var st = RoadDressing.BuildInfrastructure(roads, route, stops, ChunkKey, details, dress, outputFolder, fitToTerrain ? terrain : null);
                    Debug.Log($"[Road] parapet blocks {st.parapets}, crash barrier {st.barrierM} m, retaining wall {st.wallM} m, chevrons {st.chevrons}, signs {st.signs}, " +
                              $"delineators {st.delineators}, milestones {st.milestones}, poles {st.poles}, rocks {st.rocks}, shelters {st.shelters}; {RoadDressing.BlockedProps} props skipped because they would stand on another road");
                }

                RoadDressing.RefreshColliders(root.transform);
                // road edges: slope the verges onto the ground, then make walls and barriers continuous (Docs/BUS_STUCK_ROOT_CAUSE_REPORT.md)
                if (importRoads && dress != null && fitToTerrain && terrain && !RoadTerrainConformity.SkipInImport) Debug.Log("[RoadEdge] " + RoadEdgeRepair.Verges(20f) + "\n" + RoadEdgeRepair.Guards());
                EditorSceneManager.MarkSceneDirty(root.scene);
                AssetDatabase.SaveAssets();
                Selection.activeGameObject = root;
                Debug.Log("OSM import finished. Map data © OpenStreetMap contributors.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("OSM Importer", "Import failed: " + e.Message, "OK");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        /// <summary>
        /// Real footprints: OSM building=* first, then Microsoft ML footprints where OSM has nothing (centroid not inside
        /// an OSM building). Footprints that cover a mapped carriageway are skipped (reported). Kangra-style geometry
        /// via KangraWorldBuilder; detailed LOD0 within detailCorridorM of the route.
        /// </summary>
        void BuildBuildings(Transform root, List<RoadDressing.Road> roads, RoutePath route)
        {
            var parent = new GameObject("Buildings").transform; parent.SetParent(root.transform);
            var ds = parent.gameObject.AddComponent<DataSource>(); ds.dataClass = DataClass.RealData;
            ds.note = "Footprints: OSM building=* and Microsoft Global ML Building Footprints (ODbL) — REAL_DATA positions/outlines. Floors (unless OSM height/levels), colours, windows, shops, roofs and tanks are APPROXIMATIONS; shop fronts face mapped roads (DERIVED).";
            RoadDressing.IsMainRouteWay = id => wayById.TryGetValue(id, out var rw) && IsRouteRoad(rw);
            if (importRoads) RoadDressing.BuildOccupancy(roads);
            Rect map = new Rect(X(west) + 5f, Z(south) + 5f, X(east) - X(west) - 10f, Z(north) - Z(south) - 10f);

            // route corridor grid (100 m cells) for the LOD0 decision
            var corridor = new HashSet<(int, int)>();
            if (route)
            {
                int r = Mathf.CeilToInt(detailCorridorM / 100f);
                for (float s = 0; s <= route.Length; s += 25f)
                {
                    route.Sample(s, 0, out var p, out _);
                    int cx = Mathf.FloorToInt(p.x / 100f), cz = Mathf.FloorToInt(p.z / 100f);
                    for (int dz = -r; dz <= r; dz++) for (int dx = -r; dx <= r; dx++) corridor.Add((cx + dx, cz + dz));
                }
            }
            bool Detailed(Vector2 c) => corridor.Contains((Mathf.FloorToInt(c.x / 100f), Mathf.FloorToInt(c.y / 100f)));
            RoadDressing.InCorridor = p3 => Detailed(new Vector2(p3.x, p3.z));
            // buildings inside a route station: internal yard roads are mapped right beside them, so no road-overlap test
            bool InStation(Vector2 c) { foreach (var st in new[] { startStation, endStation }) if (st != null && InPoly(st.ring, new Vector3(c.x, 0, c.y))) return true; return false; }

            var fps = new List<KangraBuildingGenerator.Footprint>();
            var osmPolys = new Dictionary<(int, int), List<List<Vector2>>>();
            int skippedRoad = 0, osmCount = 0, msCount = 0, msDup = 0;
            var overlapping = new List<long>();
            foreach (var w in ways)
            {
                if (!w.tags.ContainsKey("building") || w.refs.Count < 4 || w.refs[0] != w.refs[w.refs.Count - 1]) continue;
                if (!w.refs.TrueForAll(nodes.ContainsKey)) continue;
                var poly = new List<Vector2>();
                for (int i = 0; i < w.refs.Count - 1; i++) { var p = P(w.refs[i]); poly.Add(new Vector2(p.x, p.z)); }
                var c = KangraBuildingGenerator.Centroid(poly);
                if (!map.Contains(c)) continue;
                var key = (Mathf.FloorToInt(c.x / 50f), Mathf.FloorToInt(c.y / 50f));
                if (!osmPolys.TryGetValue(key, out var lst)) osmPolys[key] = lst = new List<List<Vector2>>();
                lst.Add(poly);
                if (importRoads && !InStation(c) && FootprintOnRoad(poly)) { overlapping.Add(w.id); skippedRoad++; continue; }
                bool tagged = w.tags.ContainsKey("height") || w.tags.ContainsKey("building:levels");
                fps.Add(new KangraBuildingGenerator.Footprint { id = w.id, source = "OSM", poly = poly, heightM = BuildingHeight(w) * worldScale, heightReal = tagged, detailed = Detailed(c) });
                osmCount++;
            }
            if (!string.IsNullOrEmpty(extraBuildingsPath) && File.Exists(extraBuildingsPath))
            {
                var ci = CultureInfo.InvariantCulture;
                long id = 1;
                foreach (var line in File.ReadLines(extraBuildingsPath))
                {
                    id++;
                    var parts = line.Split(' ');
                    if (parts.Length < 6) continue;
                    var poly = new List<Vector2>(parts.Length / 2);
                    for (int i = 0; i + 1 < parts.Length; i += 2)
                    {
                        double lon = double.Parse(parts[i], ci), lat = double.Parse(parts[i + 1], ci);
                        poly.Add(new Vector2(X(lon), Z(lat)));
                    }
                    var c = KangraBuildingGenerator.Centroid(poly);
                    if (!map.Contains(c)) continue;
                    // OSM wins: skip ML footprints whose centre lies in an OSM building
                    bool dup = false;
                    for (int dz = -1; dz <= 1 && !dup; dz++) for (int dx = -1; dx <= 1 && !dup; dx++)
                        if (osmPolys.TryGetValue((Mathf.FloorToInt(c.x / 50f) + dx, Mathf.FloorToInt(c.y / 50f) + dz), out var lst))
                            foreach (var op in lst) if (InPoly(op.ConvertAll(q => new Vector3(q.x, 0, q.y)), new Vector3(c.x, 0, c.y))) { dup = true; break; }
                    if (dup) { msDup++; continue; }
                    if (importRoads && !InStation(c) && FootprintOnRoad(poly)) { skippedRoad++; continue; }
                    fps.Add(new KangraBuildingGenerator.Footprint { id = -id, source = "MSFT", poly = poly, detailed = Detailed(c) });
                    msCount++;
                }
            }
            // the largest footprint inside a route station is its terminal building (built by StationDressing)
            foreach (var st in new[] { startStation, endStation })
            {
                if (st == null) continue;
                KangraBuildingGenerator.Footprint best = null; float ba = 0;
                foreach (var f in fps)
                {
                    var c = KangraBuildingGenerator.Centroid(f.poly);
                    if (!InPoly(st.ring, new Vector3(c.x, 0, c.y))) continue;
                    float a = Mathf.Abs(KangraBuildingGenerator.Area(f.poly));
                    if (a > ba) { ba = a; best = f; }
                }
                if (best != null && ba > 150f) { best.isTerminal = true; st.terminal = best; }
            }
            // only the terminal is exempt from the road-overlap test; other yard buildings must keep the driving line free
            int yardSkipped = fps.RemoveAll(f => !f.isTerminal && InStation(KangraBuildingGenerator.Centroid(f.poly)) && importRoads && FootprintOnRoad(f.poly));
            skippedRoad += yardSkipped;
            var mats = KangraBuildingGenerator.EnsureMaterials();
            var stats = KangraBuildingGenerator.Build(fps, parent, mats, outputFolder,
                p => GroundY(p), p => RoadDressing.CoversRoad(p));
            Debug.Log($"[Buildings] {stats.buildings:N0} built ({osmCount:N0} OSM + {msCount:N0} Microsoft ML footprints; {msDup:N0} ML duplicates of OSM skipped; {skippedRoad} on a mapped road skipped), " +
                      $"{stats.detailed:N0} detailed within {detailCorridorM:0} m of the route, {stats.shopFronts:N0} shop-front walls, {stats.awnings:N0} awnings, {stats.balconies:N0} balconies, {stats.tanks:N0} roof tanks, {stats.pitched:N0} pitched roofs, {stats.chunks} chunks; " +
                      $"LOD0 {stats.trisLod0 / 1000:N0}k tris, LOD1 {stats.trisLod1 / 1000:N0}k tris, LOD2 {stats.trisLod2 / 1000:N0}k tris");
            if (overlapping.Count > 0) Debug.LogWarning($"[Road] {overlapping.Count} OSM buildings skipped because their footprint overlaps a mapped road (check against imagery): " + string.Join(", ", overlapping.Take(40)));
        }

        /// <summary>Does the footprint cover road asphalt? Samples the polygon interior on a 1 m grid.</summary>
        static bool FootprintOnRoad(List<Vector2> poly)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            foreach (var q in poly) { x0 = Mathf.Min(x0, q.x); z0 = Mathf.Min(z0, q.y); x1 = Mathf.Max(x1, q.x); z1 = Mathf.Max(z1, q.y); }
            var ring = poly.ConvertAll(q => new Vector3(q.x, 0, q.y));
            int hits = 0, inside = 0, mainHits = 0;
            for (float x = x0 + 0.5f; x < x1; x += 1f)
                for (float z = z0 + 0.5f; z < z1; z += 1f)
                {
                    var p = new Vector3(x, 0, z);
                    if (!InPoly(ring, p)) continue;
                    inside++;
                    if (RoadDressing.CoversRoadCore(p)) hits++;
                    if (RoadDressing.CoversMainCarriageway(p)) mainHits++;
                }
            // strict on the route's main road; on other roads a real overlap, not a corner grazing the centre band
            return mainHits >= 2 || hits >= Mathf.Max(3, inside / 12);
        }

        string ChunkKey(Vector3 p) => $"{Mathf.FloorToInt(p.x / chunkSize)}_{Mathf.FloorToInt(p.z / chunkSize)}";

        float BuildingHeight(Way w)
        {
            var ci = CultureInfo.InvariantCulture;
            if (w.tags.TryGetValue("height", out var hs) && float.TryParse(hs.Replace("m", "").Trim(), NumberStyles.Float, ci, out float h)) return h;
            if (w.tags.TryGetValue("building:levels", out var ls) && float.TryParse(ls, NumberStyles.Float, ci, out float l)) return l * 3.1f + 0.6f;
            // typical Himachal houses: 2–3 storeys
            var rnd = new System.Random((int)(w.id % int.MaxValue));
            return 3.1f * rnd.Next(1, 4) + 0.6f;
        }

        // ---------- road preparation ----------
        List<RoadDressing.Road> PrepareRoads()
        {
            var roads = new List<RoadDressing.Road>();
            var anchors = new List<(RoadDressing.Road r, List<(long node, int i)> at)>();
            float step = 4f * Mathf.Max(0.5f, worldScale);
            BuildNodeDegree();
            // only build what lies on the elevation data: OSM ways crossing the edge continue for km beyond it
            Rect inside = new Rect(X(west) + 10f, Z(south) + 10f, X(east) - X(west) - 20f, Z(north) - Z(south) - 20f);
            int clipped = 0;
            foreach (var w in ways)
            {
                if (!w.tags.TryGetValue("highway", out var hw) || !RoadWidth.TryGetValue(hw, out float width)) continue;
                if (w.refs.Count < 2 || !w.refs.TrueForAll(nodes.ContainsKey)) continue;
                if (w.tags.TryGetValue("tunnel", out var tn) && tn != "no") continue;
                if (w.tags.TryGetValue("area", out var ar) && ar == "yes") continue;
                width = RoadWidthFor(w, out bool widthReal);
                // bus-station access roads (service ways touching a real station outline) must take a 2.55 m bus:
                // DERIVED minimum width of 7 m when OSM gives no width
                if (!widthReal && hw == "service" && TouchesStation(w)) { width = Mathf.Max(width, 7f); stationAccessWays.Add(w.id); }
                string surface = SurfaceClass(w);
                var raw = new List<Vector3>();
                foreach (var id in w.refs) raw.Add(P(id));
                var all = ResampleAnchored(raw, step, out int[] idx, EndControl(w, 0, Mathf.Min(1, w.refs.Count - 1)), EndControl(w, w.refs.Count - 1, Mathf.Max(0, w.refs.Count - 2)));
                {
                    var fix = new bool[all.Count];
                    for (int k = 0; k < idx.Length; k++)
                        if (k == 0 || k == idx.Length - 1 || (nodeDegree.TryGetValue(w.refs[k], out int dg) && dg > 1)) fix[idx[k]] = true;
                    RelaxTightBends(all, fix);
                }
                bool bridge = w.tags.TryGetValue("bridge", out var br) && br != "no";
                // split into the runs of points that are inside the map
                int start = -1;
                for (int i = 0; i <= all.Count; i++)
                {
                    bool inMap = i < all.Count && inside.Contains(new Vector2(all[i].x, all[i].z));
                    if (inMap && start < 0) start = i;
                    if (inMap || start < 0) continue;
                    int end = i - 1; int a = start; start = -1;
                    if (end - a < 1) continue;
                    if (a > 0 || end < all.Count - 1) clipped++;
                    var pts = all.GetRange(a, end - a + 1);
                    for (int k = 0; k < pts.Count; k++) pts[k] = new Vector3(pts[k].x, GroundY(pts[k]), pts[k].z);
                    if (fitToTerrain && terrain) SmoothHeights(pts);
                    var r = new RoadDressing.Road { pts = pts, width = width * worldScale, kind = hw, bridge = bridge && a == 0 && end == all.Count - 1, surface = surface, wayId = w.id };
                    var at = new List<(long, int)>();
                    for (int k = 0; k < idx.Length; k++) if (idx[k] >= a && idx[k] <= end) at.Add((w.refs[k], idx[k] - a));
                    roads.Add(r);
                    anchors.Add((r, at));
                }
            }

            // junctions: OSM nodes used by more than one road (or twice by the same road)
            var uses = new Dictionary<long, List<(RoadDressing.Road r, int i)>>();
            foreach (var (r, at) in anchors)
                foreach (var (node, i) in at)
                {
                    if (!uses.TryGetValue(node, out var l)) uses[node] = l = new List<(RoadDressing.Road, int)>();
                    l.Add((r, i));
                }
            MatchJunctionHeights(roads, uses);
            foreach (var r in roads)
            {
                if (r.bridge)
                {
                    // a straight deck between its two (junction-matched) ends, not following the valley floor
                    float y0 = r.pts[0].y, y1 = r.pts[r.pts.Count - 1].y, total = 0f;
                    var acc = new float[r.pts.Count];
                    for (int i = 1; i < r.pts.Count; i++) acc[i] = total += Flat(r.pts[i] - r.pts[i - 1]);
                    for (int i = 1; i < r.pts.Count - 1; i++) r.pts[i] = new Vector3(r.pts[i].x, Mathf.Lerp(y0, y1, acc[i] / Mathf.Max(total, 0.01f)), r.pts[i].z);
                }
            }
            // carve/draw lower classes first so trunk roads win where corridors overlap
            roads.Sort((a, b) => RoadDressing.Rank(a.kind).CompareTo(RoadDressing.Rank(b.kind)));
            Debug.Log($"[Road] {roads.Count} roads prepared, {uses.Count(kv => kv.Value.Count > 1)} junctions height-matched, {roads.Count(r => r.bridge)} bridges, {clipped} ways clipped at the map edge.");
            return roads;
        }

        /// <summary>Resample keeping every original vertex; idx[k] = index of raw[k] in the output.</summary>

        // ---------- minimum-radius relaxation (tight apexes) ----------
        /// <summary>Centreline radius below which a bend is relaxed. A curve forced exactly through a sparsely-mapped
        /// apex node can bend at ~5 m radius, tighter than a 12 m coach can turn (7.2 m at the rear axle at full lock);
        /// real hill-road hairpins carrying buses are built well above that.</summary>
        public const float MinCentrelineRadius = 10f;
        public const float MaxRelaxShift = 3f;          // m from the curve through the OSM nodes (DERIVED, within mapping accuracy)
        Dictionary<long, int> nodeDegree;
        Dictionary<long, List<Way>> waysAtNode;

        void BuildNodeDegree()
        {
            nodeDegree = new Dictionary<long, int>();
            waysAtNode = new Dictionary<long, List<Way>>();
            foreach (var w in ways)
            {
                if (!w.tags.TryGetValue("highway", out var hw) || !RoadWidth.ContainsKey(hw)) continue;
                foreach (var n in w.refs)
                {
                    nodeDegree[n] = nodeDegree.TryGetValue(n, out int c) ? c + 1 : 1;
                    if (!waysAtNode.TryGetValue(n, out var l)) waysAtNode[n] = l = new List<Way>();
                    if (!l.Contains(w)) l.Add(w);
                }
            }
        }

        /// <summary>
        /// Curve control point beyond a way's end node: the neighbouring node of the straightest continuing way at that
        /// node (within 60°), so consecutive ways join with a continuous tangent instead of a kink; otherwise the
        /// extrapolated point (a genuine end or a sharp turn at a junction).
        /// </summary>
        Vector3 EndControl(Way w, int endIdx, int innerIdx)
        {
            long n = w.refs[endIdx];
            Vector3 pn = P(n), pin = P(w.refs[innerIdx]);
            Vector3 dir = pn - pin; dir.y = 0; Vector3 extra = pn * 2f - pin;
            if (dir.sqrMagnitude < 1e-6f || waysAtNode == null || !waysAtNode.TryGetValue(n, out var list)) return extra;
            dir.Normalize();
            float best = 0.5f; Vector3 bp = extra;
            foreach (var u in list)
            {
                if (u == w) continue;
                for (int k = 0; k < u.refs.Count; k++)
                {
                    if (u.refs[k] != n) continue;
                    foreach (int m in new[] { k - 1, k + 1 })
                    {
                        if (m < 0 || m >= u.refs.Count || !nodes.ContainsKey(u.refs[m])) continue;
                        var d = P(u.refs[m]) - pn; d.y = 0; if (d.sqrMagnitude < 1e-6f) continue;
                        float dot = Vector3.Dot(dir, d.normalized);
                        if (dot > best) { best = dot; bp = P(u.refs[m]); }
                    }
                }
            }
            return bp;
        }

        /// <summary>Control points for the curve segment between way nodes i and i+1 (way order).</summary>
        void WayCtrl(Way w, int i, out Vector3 p0, out Vector3 p3)
        {
            int c = w.refs.Count;
            p0 = i > 0 ? P(w.refs[i - 1]) : EndControl(w, 0, Mathf.Min(1, c - 1));
            p3 = i + 2 < c ? P(w.refs[i + 2]) : EndControl(w, c - 1, Mathf.Max(0, c - 2));
        }

        /// <summary>Bend at way node i (degrees), from the way's own neighbours only (0 at its ends).</summary>
        float WayBend(Way w, int i)
        {
            if (i <= 0 || i >= w.refs.Count - 1) return 0f;
            var a = P(w.refs[i]) - P(w.refs[i - 1]); var b = P(w.refs[i + 1]) - P(w.refs[i]); a.y = 0; b.y = 0;
            return a.sqrMagnitude < 1e-6f || b.sqrMagnitude < 1e-6f ? 0f : Vector3.Angle(a, b);
        }

        /// <summary>
        /// Relax points where the plan curvature exceeds 1/MinCentrelineRadius, Jacobi-style (deterministic: the road
        /// mesh and the route line, which hold the same samples, get the same result). Fixed points (junction nodes,
        /// way ends) never move, so connectivity is unchanged; no point moves more than MaxRelaxShift.
        /// </summary>
        static void RelaxTightBends(List<Vector3> pts, bool[] fix)
        {
            int n = pts.Count; if (n < 3) return;
            var orig = pts.ToArray(); var cur = pts.ToArray(); var nxt = new Vector3[n];
            for (int it = 0; it < 60; it++)
            {
                bool any = false;
                for (int i = 0; i < n; i++)
                {
                    nxt[i] = cur[i];
                    if (fix[i] || i == 0 || i == n - 1) continue;
                    Vector2 A = new Vector2(cur[i - 1].x, cur[i - 1].z), B = new Vector2(cur[i].x, cur[i].z), C = new Vector2(cur[i + 1].x, cur[i + 1].z);
                    float ab = (A - B).magnitude, bc = (B - C).magnitude, ca = (C - A).magnitude;
                    float area2 = Mathf.Abs((B.x - A.x) * (C.y - A.y) - (C.x - A.x) * (B.y - A.y));
                    if (area2 < 1e-6f) continue;
                    float R = ab * bc * ca / (2f * area2);
                    if (R >= MinCentrelineRadius) continue;
                    Vector2 mid = (A + C) * 0.5f;
                    Vector2 q = Vector2.Lerp(B, mid, 0.5f);
                    Vector2 o = new Vector2(orig[i].x, orig[i].z);
                    if ((q - o).magnitude > MaxRelaxShift) q = o + (q - o).normalized * MaxRelaxShift;
                    if ((q - B).sqrMagnitude > 1e-8f) { nxt[i] = new Vector3(q.x, cur[i].y, q.y); any = true; }
                }
                var t = cur; cur = nxt; nxt = t;
                if (!any) break;
            }
            for (int i = 0; i < n; i++) pts[i] = cur[i];
        }

        /// <summary>
        /// Resample a way through ALL its OSM nodes (each node stays exactly where OSM puts it; idx[k] = its index in
        /// the output). Between nodes the line follows a centripetal Catmull-Rom curve instead of a straight segment:
        /// real roads are continuous curves and OSM nodes are points sampled along them, so straight segments turned
        /// every sparsely-mapped bend into a polygon with a visible corner at each node. Centripetal parameterisation
        /// does not overshoot or loop on uneven node spacing. Sampling is denser where the road bends.
        /// Positions between nodes are DERIVED (smooth interpolation of REAL_DATA nodes).
        /// </summary>
        static List<Vector3> ResampleAnchored(List<Vector3> raw, float step, out int[] idx, Vector3? startCtrl = null, Vector3? endCtrl = null)
        {
            var o = new List<Vector3>();
            idx = new int[raw.Count];
            // drop exact duplicates for the curve, but keep an index for every raw node
            var pts = new List<Vector3>(); var map = new int[raw.Count];
            for (int k = 0; k < raw.Count; k++)
            {
                if (pts.Count > 0 && Flat(raw[k] - pts[pts.Count - 1]) < 0.05f) { map[k] = pts.Count - 1; continue; }
                map[k] = pts.Count; pts.Add(raw[k]);
            }
            int n = pts.Count;
            float Deflect(int i)   // bend at node i (degrees)
            {
                if (i <= 0 || i >= n - 1) return 0f;
                var a = pts[i] - pts[i - 1]; var b = pts[i + 1] - pts[i]; a.y = 0; b.y = 0;
                return a.sqrMagnitude < 1e-6f || b.sqrMagnitude < 1e-6f ? 0f : Vector3.Angle(a, b);
            }
            var outIdx = new int[n];
            for (int i = 0; i < n; i++)
            {
                if (i > 0)
                {
                    Vector3 p0 = i >= 2 ? pts[i - 2] : (startCtrl ?? pts[i - 1] * 2f - pts[i]);   // continuation / extrapolated
                    Vector3 p1 = pts[i - 1], p2 = pts[i];
                    Vector3 p3 = i + 1 < n ? pts[i + 1] : (endCtrl ?? pts[i] * 2f - pts[i - 1]);
                    float len = Flat(p2 - p1);
                    float bend = Mathf.Max(Deflect(i - 1), Deflect(i));
                    float st = bend > 8f ? Mathf.Min(step, 1.5f) : step;
                    int segs = Mathf.Max(1, Mathf.CeilToInt(len / st));
                    for (int j = 1; j < segs; j++)
                    {
                        var q = CentripetalCR(p0, p1, p2, p3, j / (float)segs);
                        q.y = Mathf.Lerp(p1.y, p2.y, j / (float)segs);              // heights are re-derived later
                        o.Add(q);
                    }
                }
                outIdx[i] = o.Count;
                o.Add(pts[i]);
            }
            for (int k = 0; k < raw.Count; k++) idx[k] = outIdx[map[k]];
            return o;
        }

        /// <summary>Centripetal Catmull-Rom (alpha 0.5) between p1 and p2 in plan, t in [0,1].</summary>
        static Vector3 CentripetalCR(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            Vector2 P0 = new Vector2(p0.x, p0.z), P1 = new Vector2(p1.x, p1.z), P2 = new Vector2(p2.x, p2.z), P3 = new Vector2(p3.x, p3.z);
            float T(Vector2 a, Vector2 b, float ti) => ti + Mathf.Max(1e-4f, Mathf.Sqrt((b - a).magnitude));
            float t0 = 0f, t1 = T(P0, P1, t0), t2 = T(P1, P2, t1), t3 = T(P2, P3, t2);
            float u = Mathf.Lerp(t1, t2, t);
            Vector2 A1 = (t1 - u) / (t1 - t0) * P0 + (u - t0) / (t1 - t0) * P1;
            Vector2 A2 = (t2 - u) / (t2 - t1) * P1 + (u - t1) / (t2 - t1) * P2;
            Vector2 A3 = (t3 - u) / (t3 - t2) * P2 + (u - t2) / (t3 - t2) * P3;
            Vector2 B1 = (t2 - u) / (t2 - t0) * A1 + (u - t0) / (t2 - t0) * A2;
            Vector2 B2 = (t3 - u) / (t3 - t1) * A2 + (u - t1) / (t3 - t1) * A3;
            Vector2 C = (t2 - u) / (t2 - t1) * B1 + (u - t1) / (t2 - t1) * B2;
            return new Vector3(C.x, p1.y, C.y);
        }

        // ---------- geometry helpers ----------
        static List<Vector3> Resample(List<Vector3> pts, float step)
        {
            var o = new List<Vector3> { pts[0] };
            float carry = 0;
            for (int i = 1; i < pts.Count; i++)
            {
                Vector3 a = pts[i - 1], b = pts[i];
                float seg = Vector3.Distance(a, b);
                float d = step - carry;
                while (d < seg) { o.Add(Vector3.Lerp(a, b, d / seg)); d += step; }
                carry = seg - (d - step);
            }
            if (Vector3.Distance(o[o.Count - 1], pts[pts.Count - 1]) > 0.5f) o.Add(pts[pts.Count - 1]);
            return o;
        }

        void SmoothHeights(List<Vector3> p)
        {
            int n = p.Count;
            var y = new float[n];
            for (int i = 0; i < n; i++) y[i] = p[i].y;
            for (int pass = 0; pass < 3; pass++)
            {
                var t = (float[])y.Clone();
                for (int i = 0; i < n; i++)
                {
                    float sum = 0; int c = 0;
                    for (int k = -4; k <= 4; k++) { int j = i + k; if (j < 0 || j >= n) continue; sum += t[j]; c++; }
                    y[i] = sum / c;
                }
            }
            float g = maxGradePercent / 100f;
            for (int i = 1; i < n; i++) { float ds = Vector3.Distance(p[i], p[i - 1]); y[i] = Mathf.Clamp(y[i], y[i - 1] - g * ds, y[i - 1] + g * ds); }
            for (int i = n - 2; i >= 0; i--) { float ds = Vector3.Distance(p[i], p[i + 1]); y[i] = Mathf.Clamp(y[i], y[i + 1] - g * ds, y[i + 1] + g * ds); }
            for (int i = 0; i < n; i++) p[i] = new Vector3(p[i].x, y[i], p[i].z);
        }

        void Carve(List<RoadDressing.Road> roads)
        {
            var td = terrain.terrainData;
            int res = td.heightmapResolution;
            Vector3 tp = terrain.transform.position, size = td.size;
            float cell = size.x / (res - 1);
            float[,] h = td.GetHeights(0, 0, res, res);
            var target = new float[res, res];
            var weight = new float[res, res];
            var ceiling = new float[res, res];   // under bridges: terrain may not rise above deck − clearance
            for (int z = 0; z < res; z++) for (int x = 0; x < res; x++) ceiling[z, x] = float.MaxValue;
            float blend = carveBlend * worldScale;
            foreach (var road in roads)
            {
                if (road.bridge)
                {
                    // the 30 m DEM smooths small valleys away; open the gap under the deck instead of burying it
                    float rb = road.width * 0.5f + 3f;
                    int rcb = Mathf.CeilToInt(rb / cell);
                    foreach (var p in road.pts)
                    {
                        int cx = Mathf.RoundToInt((p.x - tp.x) / size.x * (res - 1));
                        int cz = Mathf.RoundToInt((p.z - tp.z) / size.z * (res - 1));
                        float lim = (p.y - 3f - tp.y) / size.y;
                        for (int dz = -rcb; dz <= rcb; dz++)
                            for (int dx = -rcb; dx <= rcb; dx++)
                            {
                                int x = cx + dx, z = cz + dz;
                                if (x < 0 || z < 0 || x >= res || z >= res) continue;
                                ceiling[z, x] = Mathf.Min(ceiling[z, x], lim);
                            }
                    }
                    continue;
                }
                var pts = road.pts;
                float r = RoadDressing.CorridorHalfWidth(road.kind, road.width);
                int rc = Mathf.CeilToInt((r + blend) / cell);
                foreach (var p in pts)
                {
                    int cx = Mathf.RoundToInt((p.x - tp.x) / size.x * (res - 1));
                    int cz = Mathf.RoundToInt((p.z - tp.z) / size.z * (res - 1));
                    float hn = (p.y - tp.y) / size.y;
                    for (int dz = -rc; dz <= rc; dz++)
                        for (int dx = -rc; dx <= rc; dx++)
                        {
                            int x = cx + dx, z = cz + dz;
                            if (x < 0 || z < 0 || x >= res || z >= res) continue;
                            float wx = tp.x + x * cell, wz = tp.z + z * size.z / (res - 1);
                            float d = Mathf.Sqrt((wx - p.x) * (wx - p.x) + (wz - p.z) * (wz - p.z));
                            float wgt = d <= r ? 1f : Mathf.SmoothStep(1f, 0f, (d - r) / blend);
                            // 30 cm under the asphalt so terrain triangles never z-fight through the road; shallower at the shoulders
                            float depth = d <= road.width * 0.5f + 0.6f ? 0.30f : 0.08f;
                            // M0b: several centreline points (4 m apart) cover a vertex at full weight; the old rule
                            // let the LAST one win, which on a 12 % grade put terrain up to ~0.7 m above the road.
                            // Take the LOWEST candidate instead (terrain must stay under every road surface).
                            float tgt = hn - depth / size.y;
                            if (wgt > 0f && (wgt > weight[z, x] + 1e-4f || (wgt >= weight[z, x] - 1e-4f && tgt < target[z, x])))
                            { weight[z, x] = Mathf.Max(wgt, weight[z, x]); target[z, x] = tgt; }
                        }
                }
            }
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    if (weight[z, x] > 0) h[z, x] = Mathf.Lerp(h[z, x], target[z, x], weight[z, x]);
                    if (weight[z, x] < 0.99f && h[z, x] > ceiling[z, x]) h[z, x] = Mathf.Max(0f, ceiling[z, x]);
                }
            Undo.RegisterCompleteObjectUndo(td, "Carve roads");
            td.SetHeights(0, 0, h);
        }

        // ---------- route ----------
        // ---------- road graph, stations, route ----------
        struct Edge { public long to; public float len, mult; public long way; }
        Dictionary<long, Way> wayById;
        Dictionary<long, List<Edge>> graph;
        class Station { public Way way; public string name; public List<Vector3> ring = new List<Vector3>(); public Vector3 centroid; public long access; public double lat, lon; public bool wall; public float pa, pb, pc; public bool graded; public KangraBuildingGenerator.Footprint terminal; }
        List<Station> stations;
        Station startStation, endStation;
        readonly HashSet<long> stationAccessWays = new HashSet<long>();

        bool TouchesStation(Way w)
        {
            foreach (var st in new[] { startStation, endStation })
            {
                if (st == null) continue;
                foreach (var n in w.refs)
                {
                    var p = P(n);
                    if (InPoly(st.ring, p) || DistToRing(st.ring, p) < 15f) return true;
                }
            }
            return false;
        }

        bool IsRouteRoad(Way w)
        {
            string m = routeMatch.Replace(" ", "").ToLowerInvariant();
            if (m.Length == 0) return false;
            string tag = (w.tags.TryGetValue("ref", out var a) ? a : "") + "|" + (w.tags.TryGetValue("name", out var b) ? b : "");
            return tag.Replace(" ", "").ToLowerInvariant().Contains(m);
        }

        /// <summary>All drivable OSM ways as a graph. Cost multiplier: route road 1, other main roads 2, minor roads 4.</summary>
        Dictionary<long, List<Edge>> BuildGraph()
        {
            var adj = new Dictionary<long, List<Edge>>();
            foreach (var w in ways)
            {
                if (!w.tags.TryGetValue("highway", out var hw) || !RoadWidth.ContainsKey(hw)) continue;
                if (w.refs.Count < 2 || !w.refs.TrueForAll(nodes.ContainsKey)) continue;
                float mult = IsRouteRoad(w) ? 1f : RoadDressing.Rank(hw) >= 3 ? 2f : 4f;
                for (int k = 1; k < w.refs.Count; k++)
                {
                    long u = w.refs[k - 1], v = w.refs[k];
                    float len = Flat(P(u) - P(v));
                    if (!adj.TryGetValue(u, out var lu)) adj[u] = lu = new List<Edge>();
                    if (!adj.TryGetValue(v, out var lv)) adj[v] = lv = new List<Edge>();
                    lu.Add(new Edge { to = v, len = len, mult = mult, way = w.id });
                    lv.Add(new Edge { to = u, len = len, mult = mult, way = w.id });
                }
            }
            return adj;
        }

        static bool InPoly(List<Vector3> ring, Vector3 p)
        {
            bool inside = false;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
                if ((ring[i].z > p.z) != (ring[j].z > p.z) && p.x < (ring[j].x - ring[i].x) * (p.z - ring[i].z) / (ring[j].z - ring[i].z) + ring[i].x) inside = !inside;
            return inside;
        }

        /// <summary>amenity=bus_station areas (closed ways). Access node = drivable node on/inside the outline nearest its centre.</summary>
        List<Station> CollectStations()
        {
            var list = new List<Station>();
            foreach (var w in ways)
            {
                if (!w.tags.TryGetValue("amenity", out var am) || am != "bus_station") continue;
                if (w.refs.Count < 4 || w.refs[0] != w.refs[w.refs.Count - 1] || !w.refs.TrueForAll(nodes.ContainsKey)) continue;
                var st = new Station { way = w, name = w.tags.TryGetValue("name", out var n) ? n : $"Bus station (OSM way {w.id})", wall = w.tags.TryGetValue("barrier", out var b) && b == "wall" };
                double la = 0, lo = 0;
                for (int i = 0; i < w.refs.Count - 1; i++) { st.ring.Add(P(w.refs[i])); la += nodes[w.refs[i]].lat; lo += nodes[w.refs[i]].lon; }
                st.lat = la / st.ring.Count; st.lon = lo / st.ring.Count;
                foreach (var q in st.ring) st.centroid += q;
                st.centroid /= st.ring.Count;
                var ringSet = new HashSet<long>(w.refs);
                float best = float.MaxValue;
                foreach (var kv in graph)
                {
                    var p = P(kv.Key);
                    if (Mathf.Abs(p.x - st.centroid.x) > 300f || Mathf.Abs(p.z - st.centroid.z) > 300f) continue;
                    if (!ringSet.Contains(kv.Key) && !InPoly(st.ring, p)) continue;
                    float d = Flat(p - st.centroid);
                    if (d < best) { best = d; st.access = kv.Key; }
                }
                if (st.access == 0)   // no road inside: nearest drivable node to the outline (DERIVED connection)
                    foreach (var kv in graph) { float d = Flat(P(kv.Key) - st.centroid); if (d < best) { best = d; st.access = kv.Key; } }
                list.Add(st);
            }
            Debug.Log($"[Road] bus stations in data: {list.Count} ({string.Join(", ", list.ConvertAll(x => x.name))})");
            return list;
        }

        Station FindStation(string name)
        {
            if (string.IsNullOrEmpty(name) || stations == null) return null;
            var st = stations.Find(x => string.Equals(x.name, name, StringComparison.OrdinalIgnoreCase))
                  ?? stations.Find(x => x.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
            if (st == null) Debug.LogWarning($"[Road] bus station '{name}' not found in OSM data");
            return st;
        }

        /// <summary>
        /// Grade the yard inside the real station outline (DERIVED): a least-squares plane through the real
        /// terrain inside the outline, ground set 0.3 m below it (the paved yard sits on the plane), blended
        /// 8 m outside. Following the natural slope keeps entry/exit roads level with the yard edge.
        /// </summary>
        void FlattenStation(Station st, bool insideOnlyNoRaise = false)
        {
            var td = terrain.terrainData; var tp = terrain.transform.position; var size = td.size;
            int res = td.heightmapResolution;
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var q in st.ring) { minX = Mathf.Min(minX, q.x); minZ = Mathf.Min(minZ, q.z); maxX = Mathf.Max(maxX, q.x); maxZ = Mathf.Max(maxZ, q.z); }
            const float blend = 8f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((minX - blend - tp.x) / size.x * (res - 1)), 0, res - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((maxX + blend - tp.x) / size.x * (res - 1)), 0, res - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((minZ - blend - tp.z) / size.z * (res - 1)), 0, res - 1), z1 = Mathf.Clamp(Mathf.CeilToInt((maxZ + blend - tp.z) / size.z * (res - 1)), 0, res - 1);
            int w = x1 - x0 + 1, h = z1 - z0 + 1;
            var hs = td.GetHeights(x0, z0, w, h);
            Vector3 Cell(int x, int z) => new Vector3(tp.x + (x0 + x) * size.x / (res - 1), 0, tp.z + (z0 + z) * size.z / (res - 1));
            if (!st.graded)
            {
                // least squares y = a + b·x + c·z over the cells inside the outline (coordinates relative to the centroid)
                double n = 0, sx = 0, sz = 0, sxx = 0, szz = 0, sxz = 0, sy = 0, sxy = 0, szy = 0;
                for (int z = 0; z < h; z++)
                    for (int x = 0; x < w; x++)
                    {
                        var p = Cell(x, z); if (!InPoly(st.ring, p)) continue;
                        double X = p.x - st.centroid.x, Z = p.z - st.centroid.z, Y = hs[z, x] * size.y + tp.y;
                        n++; sx += X; sz += Z; sxx += X * X; szz += Z * Z; sxz += X * Z; sy += Y; sxy += X * Y; szy += Z * Y;
                    }
                if (n < 3) { st.pa = GroundY(st.centroid); st.pb = st.pc = 0f; }
                else
                {
                    // solve the 3×3 normal equations (Cramer)
                    double[,] A = { { n, sx, sz }, { sx, sxx, sxz }, { sz, sxz, szz } }; double[] B = { sy, sxy, szy };
                    double Det(double[,] M) => M[0, 0] * (M[1, 1] * M[2, 2] - M[1, 2] * M[2, 1]) - M[0, 1] * (M[1, 0] * M[2, 2] - M[1, 2] * M[2, 0]) + M[0, 2] * (M[1, 0] * M[2, 1] - M[1, 1] * M[2, 0]);
                    double d = Det(A); var sol = new double[3];
                    for (int k = 0; k < 3; k++) { var M = (double[,])A.Clone(); for (int r = 0; r < 3; r++) M[r, k] = B[r]; sol[k] = Math.Abs(d) > 1e-9 ? Det(M) / d : 0; }
                    st.pa = (float)sol[0]; st.pb = (float)sol[1]; st.pc = (float)sol[2];
                }
                st.graded = true;
            }
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    var p = Cell(x, z);
                    float target = (StationPlane(st, p) - 0.3f - tp.y) / size.y;
                    bool inside = InPoly(st.ring, p);
                    if (insideOnlyNoRaise) { if (inside) hs[z, x] = Mathf.Min(hs[z, x], target); continue; }
                    float d = inside ? 0f : DistToRing(st.ring, p);
                    if (d > blend) continue;
                    hs[z, x] = Mathf.Lerp(hs[z, x], target, Mathf.SmoothStep(1f, 0f, d / blend));
                }
            td.SetHeights(x0, z0, hs);
        }

        static float StationPlane(Station st, Vector3 p) => st.pa + st.pb * (p.x - st.centroid.x) + st.pc * (p.z - st.centroid.z);

        static float DistToRing(List<Vector3> ring, Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                Vector2 a = new Vector2(ring[j].x, ring[j].z), b = new Vector2(ring[i].x, ring[i].z), q = new Vector2(p.x, p.z), ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
            }
            return best;
        }

        /// <summary>
        /// Shortest path over the real road network (Dijkstra). With start/end stations: from the start
        /// station's access node to the end station's. Otherwise (old behaviour): from the node of the route
        /// road nearest the start point to the furthest node of that road inside the terrain.
        /// The route road is preferred (cost ×1) over other main roads (×2) and minor roads (×4); the path
        /// is simple (no node twice), so loops and duplicate segments cannot occur, and no road is invented.
        /// </summary>
        RoutePath BuildRoute(Transform root)
        {
            long startNode, endNode = 0;
            string how;
            if (startStation != null) { startNode = startStation.access; how = $"from '{startStation.name}' (OSM way {startStation.way.id})"; }
            else
            {
                Vector3 sp = new Vector3(X(routeStartLon), 0, Z(routeStartLat));
                startNode = 0; float bd = float.MaxValue;
                foreach (var w in ways) if (IsRouteRoad(w)) foreach (var n in w.refs) if (graph.ContainsKey(n)) { float d = Flat(P(n) - sp); if (d < bd) { bd = d; startNode = n; } }
                how = $"from the route road nearest ({routeStartLat}, {routeStartLon}), {bd:0} m away";
            }
            if (startNode == 0 || !graph.ContainsKey(startNode)) { Debug.LogWarning("[Road] no start node; route not built."); return null; }

            var cost = new Dictionary<long, float> { [startNode] = 0f };
            var real = new Dictionary<long, float> { [startNode] = 0f };
            var prev = new Dictionary<long, (long node, long way)>();
            var heap = new SortedSet<(float c, long n)> { (0f, startNode) };
            long target = endStation != null ? endStation.access : 0;
            while (heap.Count > 0)
            {
                var (c, u) = heap.Min; heap.Remove(heap.Min);
                if (c > cost[u]) continue;
                if (u == target) break;
                foreach (var e in graph[u])
                {
                    float nc = c + e.len * e.mult;
                    if (cost.TryGetValue(e.to, out float old) && nc >= old) continue;
                    if (cost.ContainsKey(e.to)) heap.Remove((old, e.to));
                    cost[e.to] = nc; real[e.to] = real[u] + e.len; prev[e.to] = (u, e.way);
                    heap.Add((nc, e.to));
                }
            }
            if (endStation != null)
            {
                if (!real.ContainsKey(target)) { Debug.LogError($"[Road] '{endStation.name}' is not connected to the start by any OSM road. Route not built."); return null; }
                endNode = target; how += $" to '{endStation.name}' (OSM way {endStation.way.id})";
            }
            else
            {
                Rect inside = new Rect(X(west) + 150f, Z(south) + 150f, X(east) - X(west) - 300f, Z(north) - Z(south) - 300f);
                float far = 0f;
                foreach (var w in ways) if (IsRouteRoad(w)) foreach (var n in w.refs)
                {
                    if (!real.TryGetValue(n, out float d)) continue;
                    var p = P(n); if (!inside.Contains(new Vector2(p.x, p.z))) continue;
                    if (d > far) { far = d; endNode = n; }
                }
                how += " to the furthest point of the route road on the map";
            }

            // node chain with the OSM way of each edge
            var chain = new List<long> { endNode }; var edgeWay = new List<long>();
            while (chain[chain.Count - 1] != startNode) { var pr = prev[chain[chain.Count - 1]]; edgeWay.Add(pr.way); chain.Add(pr.node); }
            chain.Reverse(); edgeWay.Reverse();

            var go = new GameObject("RoutePath");
            go.transform.SetParent(root, false);
            var route = go.AddComponent<RoutePath>();
            var roadIndex = new Dictionary<long, int>();
            var pts = new List<Vector3>(); var pr2 = new List<int>();
            var nodeAt = new List<(long node, int at)>(); var wayEndAt = new List<(long node, int at)>();
            float onMatch = 0f, total = 0f;
            for (int k = 1; k < chain.Count; k++)
            {
                long wid = edgeWay[k - 1];
                if (!roadIndex.TryGetValue(wid, out int ri)) { roadIndex[wid] = ri = route.roads.Count; route.roads.Add(RoadInfoFor(wayById[wid])); }
                Vector3 a = P(chain[k - 1]), b = P(chain[k]);
                float len = Flat(b - a); total += len; if (IsRouteRoad(wayById[wid])) onMatch += len;
                // the same centripetal curve (and control points) as the road mesh of this OSM way, so the route
                // lies on the road centreline: control points by way index, continuing into the next way at its ends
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
                // a node where the way of the next edge differs, or the way's own first/last node: fixed like a way end
                if (k >= 2 && edgeWay[k - 2] != wid) wayEndAt.Add((chain[k - 1], pts.Count));
                if (wayById[wid].refs.Count > 0 && (wayById[wid].refs[0] == chain[k - 1] || wayById[wid].refs[wayById[wid].refs.Count - 1] == chain[k - 1])) wayEndAt.Add((chain[k - 1], pts.Count));
                for (int j = 0; j < n; j++)
                {
                    var q = j == 0 || len < 0.05f ? a : CentripetalCR(p0, a, b, p3, j / (float)n);
                    q.y = Mathf.Lerp(a.y, b.y, j / (float)n);
                    pts.Add(q); pr2.Add(ri);
                }
                if (k == chain.Count - 1) { nodeAt.Add((chain[k], pts.Count)); pts.Add(b); pr2.Add(ri); }
            }
            {
                // identical relaxation to the road meshes (same samples, same fixed nodes) so the route stays on the road
                if (nodeDegree == null) BuildNodeDegree();
                var fix = new bool[pts.Count];
                foreach (var (node, at) in nodeAt) if (nodeDegree.TryGetValue(node, out int dg) && dg > 1) fix[at] = true;
                fix[0] = true; fix[pts.Count - 1] = true;
                foreach (var (node, at) in wayEndAt) fix[at] = true;
                RelaxTightBends(pts, fix);
            }
            for (int i = 0; i < pts.Count; i++) pts[i] = new Vector3(pts[i].x, GroundY(pts[i]), pts[i].z);
            if (fitToTerrain && terrain) SmoothHeights(pts);
            // the route rides on the built road surface (bridge decks and station aprons included)
            Physics.SyncTransforms();
            int onRoad = 0;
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
            route.points = pts;
            route.pointRoad = pr2;
            route.loop = false;
            route.routeName = startStation != null && endStation != null ? $"{startStation.name} → {endStation.name}" : $"Route on '{routeMatch}'";
            route.Build();
            Debug.Log($"[Road] Route built {how}: {route.Length / 1000f:0.00} km, {chain.Count} OSM nodes, {route.roads.Count} OSM ways, " +
                      $"{100f * onMatch / Mathf.Max(1f, total):0}% on '{routeMatch}'; {100f * onRoad / Mathf.Max(1, pts.Count):0}% of points on the road surface.");
            return route;
        }

        RoutePath.RoadInfo RoadInfoFor(Way w)
        {
            var ci = CultureInfo.InvariantCulture;
            string hw = w.tags.TryGetValue("highway", out var h) ? h : "";
            var info = new RoutePath.RoadInfo { wayId = w.id, highway = hw };
            info.name = w.tags.TryGetValue("name:en", out var ne) ? ne : w.tags.TryGetValue("name", out var n) ? n : "";
            info.refTag = w.tags.TryGetValue("ref", out var r) ? r : "";
            info.surfaceFromOsm = w.tags.TryGetValue("surface", out var sf);
            info.surface = info.surfaceFromOsm ? sf : "asphalt (estimated)";
            info.lanesFromOsm = w.tags.TryGetValue("lanes", out var ln) && int.TryParse(ln, out info.lanes);
            if (!info.lanesFromOsm) info.lanes = RoadDressing.Rank(hw) >= 3 ? 2 : 1;
            info.widthM = RoadWidthFor(w, out info.widthFromOsm);
            if (!info.widthFromOsm && stationAccessWays.Contains(w.id)) info.widthM = Mathf.Max(info.widthM, 7f);
            if (w.tags.TryGetValue("maxspeed", out var ms))
            {
                var num = new string(ms.TakeWhile(ch => char.IsDigit(ch) || ch == '.').ToArray());
                if (float.TryParse(num, NumberStyles.Float, ci, out float v)) { info.maxSpeedKmh = ms.Contains("mph") ? v * 1.609f : v; info.speedFromOsm = true; }
            }
            info.bridge = w.tags.TryGetValue("bridge", out var b) && b != "no";
            info.tunnel = w.tags.TryGetValue("tunnel", out var t) && t != "no";
            return info;
        }

        /// <summary>Width priority: OSM width → OSM lanes with the class estimate as a floor → class estimate.</summary>
        float RoadWidthFor(Way w, out bool fromOsm)
        {
            fromOsm = false;
            string hw = w.tags.TryGetValue("highway", out var h) ? h : "";
            float cls = RoadWidth.TryGetValue(hw, out var cw) ? cw : 4f;
            if (w.tags.TryGetValue("width", out var ws))
            {
                var num = new string(ws.Trim().TakeWhile(ch => char.IsDigit(ch) || ch == '.').ToArray());
                if (float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && v >= 2f && v <= 30f) { fromOsm = true; return v; }
            }
            if (w.tags.TryGetValue("lanes", out var ln) && int.TryParse(ln, out int lanes) && lanes > 0) return Mathf.Max(cls * 0.8f, lanes * 3.2f);
            return cls;
        }

        /// <summary>asphalt / concrete / unpaved from OSM surface=*; untagged roads are asphalt.</summary>
        static string SurfaceClass(Way w)
        {
            if (!w.tags.TryGetValue("surface", out var s)) return "asphalt";
            switch (s)
            {
                case "concrete": case "concrete:plates": case "concrete:lanes": case "paving_stones": case "sett": case "cobblestone": case "metal": return "concrete";
                case "unpaved": case "gravel": case "fine_gravel": case "dirt": case "ground": case "compacted": case "earth": case "mud": case "sand": case "grass": case "pebblestone": return "unpaved";
                default: return "asphalt";
            }
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        /// <summary>Length of the taper (m) beyond a way's outermost junction.</summary>
        public const float JunctionBlendLen = 40f;

        /// <summary>
        /// Makes every road meeting at a junction node pass through the same height there (the mean of their heights).
        /// Per road, the corrections at its junction points are interpolated by distance BETWEEN consecutive junctions and
        /// tapered to zero over <see cref="JunctionBlendLen"/> beyond the outermost ones, so each junction point lands
        /// exactly on its target. (R2, Docs/ROAD_NETWORK_AUDIT.md: the earlier version added a 40 m taper per junction;
        /// where junctions are closer than 40 m the tapers summed and pushed points off their targets, leaving steps of
        /// up to 9 m between roads at 71 junctions.)
        /// </summary>
        public static void MatchJunctionHeights(List<RoadDressing.Road> roads, Dictionary<long, List<(RoadDressing.Road r, int i)>> uses)
        {
            var delta = new Dictionary<RoadDressing.Road, SortedDictionary<int, float>>();
            foreach (var kv in uses)
            {
                if (kv.Value.Count < 2) continue;
                float target = 0f;
                foreach (var (r, i) in kv.Value) target += r.pts[i].y;
                target /= kv.Value.Count;
                foreach (var (r, i) in kv.Value)
                {
                    r.junctions.Add(i);
                    if (!delta.TryGetValue(r, out var d)) delta[r] = d = new SortedDictionary<int, float>();
                    d[i] = target - r.pts[i].y;       // a road using the node twice gets the same target both times
                }
            }
            foreach (var kv in delta)
            {
                var r = kv.Key; int n = r.pts.Count;
                var s = new float[n];
                for (int i = 1; i < n; i++) s[i] = s[i - 1] + Flat(r.pts[i] - r.pts[i - 1]);
                var idx = kv.Value.Keys.ToList(); var dv = kv.Value.Values.ToList();
                var c = new float[n];
                for (int j = 0; j < n; j++)
                {
                    if (j <= idx[0]) { float t = 1f - (s[idx[0]] - s[j]) / JunctionBlendLen; c[j] = t > 0f ? dv[0] * t : 0f; continue; }
                    if (j >= idx[idx.Count - 1]) { float t = 1f - (s[j] - s[idx[idx.Count - 1]]) / JunctionBlendLen; c[j] = t > 0f ? dv[dv.Count - 1] * t : 0f; continue; }
                    int k = 0; while (idx[k + 1] < j) k++;
                    float L = s[idx[k + 1]] - s[idx[k]];
                    c[j] = L < 1e-4f ? dv[k] : Mathf.Lerp(dv[k], dv[k + 1], (s[j] - s[idx[k]]) / L);
                }
                for (int j = 0; j < n; j++) r.pts[j] += Vector3.up * c[j];
            }
        }

        /// <summary>
        /// Real OSM stops within busStopMaxDistance of the route, ordered by distance along the route.
        /// Stops facing each other across the road (within 60 m) are one stop; the one on the left of the
        /// direction of travel is kept. Stops inside/next to the start and end stations are part of those
        /// stations. Names are never invented: unnamed stops get a visible "Unnamed stop (OSM id)" label.
        /// </summary>
        List<(BusStop stop, bool shelter)> PlaceStops(Transform root, RoutePath route)
        {
            var parent = new GameObject("BusStops").transform; parent.SetParent(root, false);
            var ds = parent.gameObject.AddComponent<DataSource>(); ds.dataClass = DataClass.RealData; ds.note = "Stop positions, names and OSM ids are REAL_DATA; distance/sequence are DERIVED; shelters are APPROXIMATIONS (only where OSM shelter=yes).";
            float L = route.Length;
            float startClear = 0f, endClear = L;
            if (startStation != null) { startClear = EdgeS(route, startStation, true) + 120f; }
            if (endStation != null) { endClear = EdgeS(route, endStation, false) - 120f; }

            var cand = new List<(long id, float s, float lat, Dictionary<string, string> t)>();
            foreach (var kv in nodeTags)
            {
                if (kv.Value.TryGetValue("amenity", out var am) && am == "bus_station") continue;
                int hint = -1;
                float s = route.Project(P(kv.Key), ref hint, out float lat, out float dist);
                if (dist > busStopMaxDistance * worldScale || s < startClear || s > endClear) continue;
                cand.Add((kv.Key, s, lat, kv.Value));
            }
            cand.Sort((a, b) => a.s.CompareTo(b.s));
            var kept = new List<(long id, float s, float lat, Dictionary<string, string> t)>();
            foreach (var c in cand)
            {
                int k = kept.FindIndex(x => Mathf.Abs(x.s - c.s) < 60f);
                if (k < 0) { kept.Add(c); continue; }
                bool cLeft = c.lat < 0f, kLeft = kept[k].lat < 0f;
                bool cNamed = c.t.ContainsKey("name"), kNamed = kept[k].t.ContainsKey("name");
                if ((cLeft && !kLeft) || (cLeft == kLeft && cNamed && !kNamed)) kept[k] = c;
            }

            var result = new List<(BusStop, bool)>();
            int seq = 1;
            if (startStation != null)
                result.Add((StationStop(parent, route, startStation, (startClear - 120f) * 0.5f, seq++), true));
            foreach (var c in kept)
            {
                var t = c.t;
                bool named = t.TryGetValue("name:en", out var en) | t.TryGetValue("name", out var nm);
                string name = !string.IsNullOrEmpty(en) ? en : !string.IsNullOrEmpty(nm) ? nm : $"Unnamed stop (OSM {c.id})";
                string hi = t.TryGetValue("name:hi", out var h) ? h : "";
                var stop = CreateStop(parent, route, c.s, name, hi, false, -3.4f * worldScale);
                Fill(stop, route, StopType.BusStop, c.id, named, nodes[c.id].lat, nodes[c.id].lon, c.s, seq++);
                stop.leftSideOfTravel = c.lat < 0f;
                bool shelter = t.TryGetValue("shelter", out var sh) && sh == "yes";
                result.Add((stop, shelter));
            }
            if (endStation != null)
                result.Add((StationStop(parent, route, endStation, (endClear + 120f + L) * 0.5f, seq++), true));
            Debug.Log($"[Road] stops on route: {result.Count} ({kept.Count} real OSM stops between the stations, {kept.Count(k => k.t.ContainsKey("name"))} named, merged from {cand.Count} OSM stop nodes)");
            return result;
        }

        /// <summary>Distance along the route where it leaves (start) / enters (end) the station outline.</summary>
        static float EdgeS(RoutePath route, Station st, bool leaving)
        {
            float L = route.Length;
            if (leaving) { for (float s = 0; s < L; s += 4f) { route.Sample(s, 0, out var p, out _); if (!InPoly(st.ring, p)) return s; } return 0f; }
            for (float s = L; s > 0; s -= 4f) { route.Sample(s, 0, out var p, out _); if (!InPoly(st.ring, p)) return s; }
            return L;
        }

        BusStop StationStop(Transform parent, RoutePath route, Station st, float s, int seq)
        {
            s = Mathf.Clamp(s, 10f, route.Length - 10f);
            var stop = CreateStop(parent, route, s, st.name, st.way.tags.TryGetValue("name:hi", out var hi) ? hi : "", true, 0f);
            stop.GetComponent<BoxCollider>().size = new Vector3(9f, 4f, 30f);
            Fill(stop, route, StopType.BusStation, st.way.id, st.way.tags.ContainsKey("name"), st.lat, st.lon, s, seq);
            return stop;
        }

        static void Fill(BusStop stop, RoutePath route, StopType type, long osmId, bool named, double lat, double lon, float s, int seq)
        {
            stop.stopType = type; stop.osmId = osmId; stop.hasOsmName = named;
            stop.latitude = lat; stop.longitude = lon; stop.distanceFromStartM = s; stop.sequence = seq;
            var ri = route.RoadAt(s); stop.wayId = ri != null ? ri.wayId : 0;
            stop.gameObject.name = $"BusStop_{seq:00}_{stop.stopName}";
        }

        BusStop CreateStop(Transform parent, RoutePath route, float s, string name, string hindi, bool terminus, float lateral)
        {
            route.Sample(s, lateral, out Vector3 pos, out Vector3 fwd);
            var go = new GameObject("BusStop_" + name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd));
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(4.5f, 4f, terminus ? 30f : 18f);
            box.center = new Vector3(0, 2f, 0);
            var stop = go.AddComponent<BusStop>();
            stop.stopName = name; stop.hindiName = hindi; stop.isTerminus = terminus;
            stop.maxWaiting = terminus ? 14 : 8;
            stop.passengerPrefabs = passengerPrefabs;
            var wa = new GameObject("WaitingArea").transform;
            wa.SetParent(go.transform, false);
            wa.localPosition = new Vector3(-3.5f, 0, 0); wa.localScale = new Vector3(2.5f, 1, 8f);
            stop.waitingArea = wa;
            var away = new GameObject("WalkAway").transform;
            away.SetParent(go.transform, false);
            away.localPosition = new Vector3(-12f, 0, 6f);
            stop.walkAwayPoint = away;
            return stop;
        }

        // station data for StationDressing
        public class StationData
        {
            public string name; public long wayId; public double lat, lon; public List<Vector3> ring; public long access; public Vector3 accessPos; public bool wall;
            public Vector3 centroid; public float pa, pb, pc;
            public List<Vector2> terminal;                                  // footprint of the main building (OSM/Microsoft), null if none
            public List<(string amenity, Vector3 pos)> facilities = new List<(string, Vector3)>();   // OSM toilets / baths / drinking water
            /// <summary>Height of the graded yard surface (DERIVED plane through the real terrain).</summary>
            public float Yard(Vector3 p) => pa + pb * (p.x - centroid.x) + pc * (p.z - centroid.z);
        }
        StationData ToData(Station st)
        {
            if (st == null) return null;
            var d = new StationData { name = st.name, wayId = st.way.id, lat = st.lat, lon = st.lon, ring = st.ring, access = st.access, accessPos = P(st.access), wall = st.wall, centroid = st.centroid, pa = st.pa, pb = st.pb, pc = st.pc, terminal = st.terminal?.poly };
            foreach (var (id, am) in facilityNodes) { var p = P(id); if (InPoly(st.ring, p) || DistToRing(st.ring, p) < 10f) d.facilities.Add((am, p)); }
            return d;
        }

        static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        // ---------- mesh builder ----------
        class MeshBuilder
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();

            public void Ribbon(List<Vector3> pts, float width, float lift)
            {
                int start = v.Count;
                float dist = 0;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 f = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]);
                    if (i > 0 && i < pts.Count - 1) f = pts[i + 1] - pts[i - 1];
                    f.y = 0; f.Normalize();
                    Vector3 r = Vector3.Cross(Vector3.up, f) * (width * 0.5f);
                    if (i > 0) dist += Vector3.Distance(pts[i], pts[i - 1]);
                    v.Add(pts[i] - r + Vector3.up * lift);
                    v.Add(pts[i] + r + Vector3.up * lift);
                    uv.Add(new Vector2(0, dist / width));
                    uv.Add(new Vector2(1, dist / width));
                }
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    int a = start + i * 2;
                    // left a, right a+1; next row a+2, a+3 — clockwise seen from above
                    t.Add(a); t.Add(a + 2); t.Add(a + 1);
                    t.Add(a + 1); t.Add(a + 2); t.Add(a + 3);
                }
            }

            public bool Building(List<Vector2> poly, float y0, float y1, MeshBuilder roof)
            {
                if (SignedArea(poly) < 0) poly.Reverse();       // make counter-clockwise
                if (Mathf.Abs(SignedArea(poly)) < 4f) return false;
                float perim = 0;
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                    float len = Vector2.Distance(a, b);
                    int s = v.Count;
                    v.Add(new Vector3(a.x, y0, a.y)); v.Add(new Vector3(a.x, y1, a.y));
                    v.Add(new Vector3(b.x, y1, b.y)); v.Add(new Vector3(b.x, y0, b.y));
                    float h = (y1 - y0) / 3.1f;
                    uv.Add(new Vector2(perim / 3f, 0)); uv.Add(new Vector2(perim / 3f, h));
                    uv.Add(new Vector2((perim + len) / 3f, h)); uv.Add(new Vector2((perim + len) / 3f, 0));
                    perim += len;
                    // outward-facing for a CCW polygon
                    t.Add(s + 3); t.Add(s + 0); t.Add(s + 1);
                    t.Add(s + 3); t.Add(s + 1); t.Add(s + 2);
                }
                var tri = EarClip(poly);
                int rs = roof.v.Count;
                foreach (var p in poly) { roof.v.Add(new Vector3(p.x, y1, p.y)); roof.uv.Add(p / 4f); }
                for (int i = 0; i < tri.Count; i += 3) { roof.t.Add(rs + tri[i]); roof.t.Add(rs + tri[i + 2]); roof.t.Add(rs + tri[i + 1]); }
                return true;
            }

            static float SignedArea(List<Vector2> p)
            {
                float a = 0;
                for (int i = 0; i < p.Count; i++) { var q = p[i]; var r = p[(i + 1) % p.Count]; a += q.x * r.y - r.x * q.y; }
                return a * 0.5f;
            }

            static List<int> EarClip(List<Vector2> p)
            {
                var res = new List<int>();
                var idx = new List<int>();
                for (int i = 0; i < p.Count; i++) idx.Add(i);
                int guard = 0;
                while (idx.Count > 3 && guard++ < 10000)
                {
                    bool clipped = false;
                    for (int i = 0; i < idx.Count; i++)
                    {
                        int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                        Vector2 A = p[a], B = p[b], C = p[c];
                        if ((B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x) <= 0) continue; // reflex
                        bool inside = false;
                        foreach (int k in idx)
                        {
                            if (k == a || k == b || k == c) continue;
                            if (InTri(p[k], A, B, C)) { inside = true; break; }
                        }
                        if (inside) continue;
                        res.Add(a); res.Add(b); res.Add(c);
                        idx.RemoveAt(i);
                        clipped = true;
                        break;
                    }
                    if (!clipped) break;
                }
                if (idx.Count == 3) { res.Add(idx[0]); res.Add(idx[1]); res.Add(idx[2]); }
                else if (idx.Count > 3) for (int i = 1; i < idx.Count - 1; i++) { res.Add(idx[0]); res.Add(idx[i]); res.Add(idx[i + 1]); } // fallback fan
                return res;
            }

            static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            {
                float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
                float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
                float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
                bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                return !(neg && pos);
            }

            public void Emit(string name, Transform parent, Material mat, string folder, bool collider, bool isRoad)
            {
                if (v.Count == 0) return;
                var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
                mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, $"{folder}/{name}.asset");
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                if (mat) mr.sharedMaterial = mat;
                mr.shadowCastingMode = isRoad ? ShadowCastingMode.Off : ShadowCastingMode.On;
                if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }
        }
    }
}
