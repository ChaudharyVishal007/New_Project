using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Builds the offline navigation data (NavMapData) and puts the navigation system into the Kangra scene.
    ///   Bharat Bus/Navigation/Build Navigation Data   – parse MapData/kangra.osm (same file and projection as the
    ///                                                    world import), junction topology, relief from the terrain
    ///   Bharat Bus/Navigation/Add Navigation To Scene  – NavigationManager + NavigationUI canvas (also run by Android Prepare)
    /// Nothing here touches roads, terrain or the RoutePath.
    /// </summary>
    public static class NavigationDataBuilder
    {
        const string Root = "Assets/BharatBus";
        const string OutDir = Root + "/Generated/Navigation";
        public const string DataPath = OutDir + "/NavMapData_Kangra.asset";
        const string ReliefPath = OutDir + "/NavRelief_Kangra.png";
        const string FontPath = Root + "/Fonts/NotoSans.ttf";
        static string MapDir => Path.Combine(Directory.GetCurrentDirectory(), "MapData");

        static readonly Dictionary<string, NavRoadClass> Classes = new Dictionary<string, NavRoadClass>
        {
            {"motorway",NavRoadClass.Major},{"trunk",NavRoadClass.Major},{"motorway_link",NavRoadClass.Major},{"trunk_link",NavRoadClass.Major},
            {"primary",NavRoadClass.Primary},{"primary_link",NavRoadClass.Primary},
            {"secondary",NavRoadClass.Secondary},{"secondary_link",NavRoadClass.Secondary},
            {"tertiary",NavRoadClass.Tertiary},{"tertiary_link",NavRoadClass.Tertiary},
            {"unclassified",NavRoadClass.Minor},{"residential",NavRoadClass.Minor},{"living_street",NavRoadClass.Minor},
            {"service",NavRoadClass.Service},{"track",NavRoadClass.Service},
        };

        class Node { public double lat, lon; public string place, name; }
        class Way { public long id; public List<long> refs = new List<long>(); public string highway, waterway, name, refTag; }

        [MenuItem("Bharat Bus/Navigation/Build Navigation Data", priority = 60)]
        public static void BuildMenu()
        {
            var r = Build();
            EditorUtility.DisplayDialog("Bharat Bus", r, "OK");
        }

        [MenuItem("Bharat Bus/Navigation/Add Navigation To Scene", priority = 61)]
        public static void SetupMenu() { Debug.Log(EnsureScene()); EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); }

        // ------------------------------------------------------------------ data
        public static string Build()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string osm = Path.Combine(MapDir, "kangra.osm");
            if (!File.Exists(osm)) return "MapData/kangra.osm not found";
            var route = UnityEngine.Object.FindFirstObjectByType<RoutePath>();
            var terrainGo = GameObject.Find("Terrain_Kangra");
            if (!route || !terrainGo) return "Open the Kangra scene first (needs RoutePath and Terrain_Kangra).";
            var terrain = terrainGo.GetComponent<Terrain>();

            // projection: identical to OSMImporter (Lat0/Lon0 = centre of the import bounds from KangraWorldBuilder)
            double S = Const("S"), W = Const("W"), N = Const("N"), E = Const("E");
            double lat0 = (S + N) * 0.5, lon0 = (W + E) * 0.5, cosLat = Math.Cos(lat0 * Math.PI / 180.0);
            Vector2 P(double lat, double lon) => new Vector2((float)((lon - lon0) * 111320.0 * cosLat), (float)((lat - lat0) * 110574.0));

            var nodes = new Dictionary<long, Node>(); var ways = new List<Way>();
            Parse(osm, nodes, ways);

            var td = terrain.terrainData; var tp = terrain.transform.position;
            var bounds = new Rect(tp.x, tp.z, td.size.x, td.size.z);
            var data = AssetDatabase.LoadAssetAtPath<NavMapData>(DataPath);
            bool create = !data; if (create) data = ScriptableObject.CreateInstance<NavMapData>();
            data.bounds = bounds;
            data.elevationDatum = Datum();

            // ---- lines (roads + rivers), simplified
            var lines = new List<NavMapData.Line>(); var pts = new List<Vector2>();
            int roads = 0, rivers = 0;
            foreach (var w in ways)
            {
                NavRoadClass cls;
                if (w.highway != null && Classes.TryGetValue(w.highway, out cls)) roads++;
                else if (w.waterway == "river" || w.waterway == "canal") { cls = NavRoadClass.Water; rivers++; }
                else continue;
                var poly = new List<Vector2>();
                foreach (long id in w.refs) if (nodes.TryGetValue(id, out var n)) poly.Add(P(n.lat, n.lon));
                if (poly.Count < 2) continue;
                bool any = false; foreach (var p in poly) if (bounds.Contains(p)) { any = true; break; }
                if (!any) continue;
                var simp = Simplify(poly, 1.5f);
                lines.Add(new NavMapData.Line { osmId = w.id, cls = cls, name = w.name ?? "", refTag = w.refTag ?? "", start = pts.Count, count = simp.Count });
                pts.AddRange(simp);
            }
            data.lines = lines.ToArray(); data.points = pts.ToArray();

            // ---- junctions on the route (OSM topology): route-way nodes shared with another drivable way
            var routeWays = new HashSet<long>(); foreach (var ri in route.roads) routeWays.Add(ri.wayId);
            data.routeWayIds = new List<long>(routeWays).ToArray();
            var waysAtNode = new Dictionary<long, List<(Way w, int i)>>();
            foreach (var w in ways)
            {
                if (w.highway == null || !Classes.ContainsKey(w.highway)) continue;
                for (int i = 0; i < w.refs.Count; i++)
                {
                    if (!waysAtNode.TryGetValue(w.refs[i], out var l)) waysAtNode[w.refs[i]] = l = new List<(Way, int)>();
                    l.Add((w, i));
                }
            }
            var junctions = new List<NavMapData.Junction>(); var branches = new List<NavMapData.Branch>();
            var done = new HashSet<long>();
            foreach (var w in ways)
            {
                if (!routeWays.Contains(w.id)) continue;
                foreach (long nid in w.refs)
                {
                    if (done.Contains(nid) || !waysAtNode.TryGetValue(nid, out var at) || !nodes.TryGetValue(nid, out var nd)) continue;
                    bool other = false; foreach (var a in at) if (!routeWays.Contains(a.w.id)) { other = true; break; }
                    if (!other) continue;
                    done.Add(nid);
                    var jp = P(nd.lat, nd.lon); int b0 = branches.Count;
                    foreach (var (bw, bi) in at)
                    {
                        if (routeWays.Contains(bw.id)) continue;
                        var cls = Classes[bw.highway];
                        foreach (int nb in new[] { bi - 1, bi + 1 })
                        {
                            if (nb < 0 || nb >= bw.refs.Count || !nodes.TryGetValue(bw.refs[nb], out var nn)) continue;
                            // direction over the first ~25 m of the branch (one node can be very close)
                            int k = nb; Vector2 q = P(nn.lat, nn.lon);
                            while ((q - jp).magnitude < 25f && k + (nb - bi) >= 0 && k + (nb - bi) < bw.refs.Count && nodes.TryGetValue(bw.refs[k + (nb - bi)], out var n2)) { k += nb - bi; q = P(n2.lat, n2.lon); }
                            var d = q - jp; if (d.sqrMagnitude < 1e-4f) continue;
                            branches.Add(new NavMapData.Branch { dir = d.normalized, cls = cls, name = bw.name ?? "" });
                        }
                    }
                    junctions.Add(new NavMapData.Junction { nodeId = nid, pos = jp, branchStart = b0, branchCount = branches.Count - b0 });
                }
            }
            data.junctions = junctions.ToArray(); data.branches = branches.ToArray();

            // ---- places
            var places = new List<NavMapData.Place>();
            foreach (var kv in nodes)
            {
                var n = kv.Value;
                if (n.place == null || string.IsNullOrEmpty(n.name)) continue;
                if (n.place != "city" && n.place != "town" && n.place != "village" && n.place != "suburb" && n.place != "hamlet" && n.place != "neighbourhood" && n.place != "locality") continue;
                var p = P(n.lat, n.lon); if (!bounds.Contains(p)) continue;
                places.Add(new NavMapData.Place { name = n.name, kind = n.place, pos = p });
            }
            data.places = places.ToArray();

            // ---- projection check: OSM route-way nodes vs the in-game RoutePath (smoothing may shift ≤ 3 m)
            route.Build();
            float sum = 0, mx = 0; int cnt = 0;
            foreach (var w in ways)
            {
                if (!routeWays.Contains(w.id)) continue;
                foreach (long id in w.refs)
                {
                    if (!nodes.TryGetValue(id, out var n)) continue;
                    var p = P(n.lat, n.lon); int h = -1;
                    route.Project(new Vector3(p.x, 0, p.y), ref h, out _, out float d);
                    if (d > 50f) continue;     // node of a route way beyond the part the route uses
                    sum += d; mx = Mathf.Max(mx, d); cnt++;
                }
            }
            data.projectionCheckMeanM = cnt > 0 ? sum / cnt : -1; data.projectionCheckMaxM = mx;

            // ---- relief
            Directory.CreateDirectory(OutDir);
            Relief(terrain, data);
            data.source = "Roads, rivers, junctions, places: © OpenStreetMap contributors (ODbL), MapData/kangra.osm, same extract and projection as the world. " +
                          "Relief and elevations: DERIVED from the game terrain (Copernicus GLO-30 DEM, © DLR e.V. 2010-2014 and © Airbus 2014-2018, provided under COPERNICUS by the European Union and ESA). " +
                          $"Built {DateTime.Now:yyyy-MM-dd HH:mm}.";
            if (create) AssetDatabase.CreateAsset(data, DataPath); else EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            string msg = $"Navigation data: {roads} roads + {rivers} rivers → {data.lines.Length} lines, {data.points.Length:N0} points; " +
                         $"{data.junctions.Length} junctions on the route ({data.branches.Length} branches); {data.places.Length} places; " +
                         $"projection check {cnt} route nodes: mean {data.projectionCheckMeanM:0.00} m, max {data.projectionCheckMaxM:0.00} m; datum {data.elevationDatum} m; {sw.Elapsed.TotalSeconds:0.0} s";
            Debug.Log("[Navigation] " + msg);
            return msg;
        }

        static double Const(string name)
        {
            var f = typeof(KangraWorldBuilder).GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            if (f == null) throw new Exception("KangraWorldBuilder." + name + " not found");
            return Convert.ToDouble(f.IsLiteral ? f.GetRawConstantValue() : f.GetValue(null));
        }

        static float Datum()
        {
            var r = File.ReadAllText(Path.Combine(MapDir, "height_range.txt")).Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            return float.Parse(r[0], System.Globalization.CultureInfo.InvariantCulture);
        }

        static void Parse(string path, Dictionary<long, Node> nodes, List<Way> ways)
        {
            var settings = new XmlReaderSettings { IgnoreComments = true, IgnoreWhitespace = true };
            using (var r = XmlReader.Create(path, settings))
            {
                Node node = null; Way way = null;
                while (r.Read())
                {
                    if (r.NodeType == XmlNodeType.Element)
                    {
                        switch (r.Name)
                        {
                            case "node":
                                node = new Node { lat = double.Parse(r.GetAttribute("lat"), System.Globalization.CultureInfo.InvariantCulture), lon = double.Parse(r.GetAttribute("lon"), System.Globalization.CultureInfo.InvariantCulture) };
                                nodes[long.Parse(r.GetAttribute("id"))] = node; way = null;
                                if (r.IsEmptyElement) node = null;
                                break;
                            case "way": way = new Way { id = long.Parse(r.GetAttribute("id")) }; node = null; break;
                            case "nd": way?.refs.Add(long.Parse(r.GetAttribute("ref"))); break;
                            case "tag":
                                string k = r.GetAttribute("k"), v = r.GetAttribute("v");
                                if (node != null) { if (k == "place") node.place = v; else if (k == "name") node.name = v; }
                                else if (way != null)
                                {
                                    if (k == "highway") way.highway = v; else if (k == "waterway") way.waterway = v;
                                    else if (k == "name") way.name = v; else if (k == "ref") way.refTag = v;
                                }
                                break;
                        }
                    }
                    else if (r.NodeType == XmlNodeType.EndElement)
                    {
                        if (r.Name == "way" && way != null) { ways.Add(way); way = null; }
                        else if (r.Name == "node") node = null;
                    }
                }
            }
        }

        static List<Vector2> Simplify(List<Vector2> p, float tol)
        {
            var keep = new bool[p.Count]; keep[0] = keep[p.Count - 1] = true;
            var st = new Stack<(int, int)>(); st.Push((0, p.Count - 1));
            while (st.Count > 0)
            {
                var (a, b) = st.Pop(); float dm = 0; int im = -1;
                Vector2 ab = p[b] - p[a];
                for (int i = a + 1; i < b; i++)
                {
                    float t = Mathf.Clamp01(Vector2.Dot(p[i] - p[a], ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                    float d = Vector2.Distance(p[i], p[a] + ab * t);
                    if (d > dm) { dm = d; im = i; }
                }
                if (dm > tol && im > 0) { keep[im] = true; st.Push((a, im)); st.Push((im, b)); }
            }
            var o = new List<Vector2>(); for (int i = 0; i < p.Count; i++) if (keep[i]) o.Add(p[i]);
            return o;
        }

        // ------------------------------------------------------------------ relief (hillshade × elevation tint)
        static void Relief(Terrain terrain, NavMapData data)
        {
            var td = terrain.terrainData; var tp = terrain.transform.position;
            const int H = 2048; int Wd = Mathf.RoundToInt(H * td.size.x / td.size.z);
            float datum = data.elevationDatum;
            float px = td.size.x / Wd, pz = td.size.z / H;
            var heights = new float[Wd * H];
            float mn = float.MaxValue, mx = float.MinValue;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < Wd; x++)
                {
                    float h = td.GetInterpolatedHeight((x + 0.5f) / Wd, (y + 0.5f) / H);
                    heights[y * Wd + x] = h; mn = Mathf.Min(mn, h); mx = Mathf.Max(mx, h);
                }
            var tex = new Texture2D(Wd, H, TextureFormat.RGB24, false);
            var col = new Color32[Wd * H];
            Vector3 light = new Vector3(-0.5f, 0.70710677f, 0.5f).normalized;     // sun from the north-west, 45° up (cartographic convention)
            for (int y = 0; y < H; y++)
                for (int x = 0; x < Wd; x++)
                {
                    float hl = heights[y * Wd + Mathf.Max(0, x - 1)], hr = heights[y * Wd + Mathf.Min(Wd - 1, x + 1)];
                    float hd = heights[Mathf.Max(0, y - 1) * Wd + x], hu = heights[Mathf.Min(H - 1, y + 1) * Wd + x];
                    var n = new Vector3(-(hr - hl) / (2 * px), 1f, -(hu - hd) / (2 * pz)).normalized;
                    float shade = Mathf.Clamp01(Vector3.Dot(n, light));
                    float e = heights[y * Wd + x] + datum;
                    Color baseC = Hypso(e);
                    float k = Mathf.Lerp(0.62f, 1.08f, shade);
                    col[y * Wd + x] = (Color32)(baseC * k);
                }
            tex.SetPixels32(col); tex.Apply();
            File.WriteAllBytes(ReliefPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(ReliefPath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(ReliefPath);
            imp.textureType = TextureImporterType.Default; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 2048; imp.textureCompression = TextureImporterCompression.Compressed;
            var android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true; android.maxTextureSize = 2048; android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            data.relief = AssetDatabase.LoadAssetAtPath<Texture2D>(ReliefPath);
            data.reliefRect = new Rect(tp.x, tp.z, td.size.x, td.size.z);
            data.reliefMinElevation = mn + datum; data.reliefMaxElevation = mx + datum;
        }

        static Color Hypso(float e)
        {
            // muted hypsometric tints: valley greens → hill beige → rock grey → snow (Dhauladhar)
            var stops = new (float e, Color c)[]
            {
                (400, new Color(0.74f, 0.83f, 0.68f)), (900, new Color(0.82f, 0.86f, 0.70f)), (1500, new Color(0.88f, 0.86f, 0.72f)),
                (2400, new Color(0.84f, 0.79f, 0.70f)), (3400, new Color(0.78f, 0.77f, 0.76f)), (4300, new Color(0.95f, 0.96f, 0.97f)),
            };
            if (e <= stops[0].e) return stops[0].c;
            for (int i = 1; i < stops.Length; i++) if (e <= stops[i].e) return Color.Lerp(stops[i - 1].c, stops[i].c, (e - stops[i - 1].e) / (stops[i].e - stops[i - 1].e));
            return stops[stops.Length - 1].c;
        }

        // ------------------------------------------------------------------ scene
        /// <summary>Adds (or refreshes) NavigationManager and the NavigationUI canvas. Idempotent.</summary>
        public static string EnsureScene()
        {
            var data = AssetDatabase.LoadAssetAtPath<NavMapData>(DataPath);
            if (!data) return "Navigation: no NavMapData yet — run Bharat Bus/Navigation/Build Navigation Data";
            var route = UnityEngine.Object.FindFirstObjectByType<RoutePath>();
            var bus = UnityEngine.Object.FindFirstObjectByType<BusController>();
            if (!route || !bus) return "Navigation: scene has no RoutePath or bus";

            var mgr = UnityEngine.Object.FindFirstObjectByType<NavigationManager>();
            if (!mgr) mgr = new GameObject("Navigation").AddComponent<NavigationManager>();
            mgr.data = data; mgr.route = route; mgr.bus = bus;

            var font = EnsureFont();
            var hud = UnityEngine.Object.FindFirstObjectByType<NavigationHUD>(FindObjectsInactive.Include);
            if (!hud)
            {
                var go = new GameObject("NavigationUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                hud = go.AddComponent<NavigationHUD>();
            }
            var canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var mobile = GameObject.Find("MobileUI");
            int below = mobile && mobile.GetComponent<Canvas>() ? mobile.GetComponent<Canvas>().sortingOrder - 1 : 0;
            canvas.sortingOrder = below;                         // touch controls stay on top
            var sc = hud.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; sc.matchWidthOrHeight = 0.5f;
            if (mobile && mobile.GetComponent<CanvasScaler>()) sc.matchWidthOrHeight = mobile.GetComponent<CanvasScaler>().matchWidthOrHeight;
            hud.nav = mgr; hud.font = font;
            hud.gameObject.SetActive(true);
            if (!UnityEngine.Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>())
                new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
            EditorUtility.SetDirty(mgr); EditorUtility.SetDirty(hud);
            return $"Navigation: NavigationManager + NavigationUI ready (canvas order {below}, font {(font ? font.name : "built-in")})";
        }

        static Font EnsureFont()
        {
            var f = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (f) return f;
            string src = Path.Combine(Directory.GetCurrentDirectory(), "Tools/Fonts/NotoSans[wdth,wght].ttf");
            if (!File.Exists(src)) return null;
            Directory.CreateDirectory(Path.GetDirectoryName(FontPath));
            File.Copy(src, FontPath, true);
            File.Copy(Path.Combine(Directory.GetCurrentDirectory(), "Tools/Fonts/OFL.txt"), Path.Combine(Path.GetDirectoryName(FontPath), "OFL.txt"), true);
            AssetDatabase.ImportAsset(FontPath);
            return AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        }
    }
}
