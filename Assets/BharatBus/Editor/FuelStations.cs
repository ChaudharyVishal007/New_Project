// P1-08: petrol pumps at the OSM amenity=fuel locations only (EDIT MODE).
//   REAL_DATA     position: the OSM node, or the centroid of the OSM way (MapData/kangra.osm)
//   DERIVED       orientation: the forecourt faces the nearest road; set back so nothing touches the carriageway
//   APPROXIMATION layout (canopy, two dispenser islands, kiosk, forecourt slab), sizes and colours
// Brand-neutral: white canopy with a plain band, no logos, no brand names (project rule 4), even where OSM has brand=*.
// Each candidate layout is checked with physics: every footprint point must land on the terrain (not on a road,
// building, wall or prop) and the canopy/kiosk volumes must not overlap any collider. A station with no valid layout
// within 35 m of its OSM point is skipped and reported, never forced.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    public static class FuelStations
    {
        const string Dir = "Assets/BharatBus/Art/Fuel";
        const double S = 32.08, W = 76.24, N = 32.23, E = 76.36;          // same projection as KangraWorldBuilder / OSMImporter
        static double Lat0 => (S + N) * 0.5;
        static double Lon0 => (W + E) * 0.5;
        static float X(double lon) => (float)((lon - Lon0) * 111320.0 * Math.Cos(Lat0 * Math.PI / 180.0));
        static float Z(double lat) => (float)((lat - Lat0) * 110574.0);

        public struct Site { public string id, label; public Vector2 xz; }

        /// <summary>amenity=fuel nodes and ways (centroids) from an OSM file, in world XZ.</summary>
        public static List<Site> Read(string osmPath)
        {
            var doc = new XmlDocument(); doc.Load(osmPath);
            var nodes = new Dictionary<string, Vector2>();
            foreach (XmlElement n in doc.SelectNodes("/osm/node"))
                nodes[n.GetAttribute("id")] = new Vector2(X(double.Parse(n.GetAttribute("lon"), CultureInfo.InvariantCulture)), Z(double.Parse(n.GetAttribute("lat"), CultureInfo.InvariantCulture)));
            var sites = new List<Site>();
            foreach (XmlElement el in doc.SelectNodes("/osm/node|/osm/way"))
            {
                if (el.SelectSingleNode("tag[@k='amenity' and @v='fuel']") == null) continue;
                Vector2 p;
                if (el.Name == "node") p = nodes[el.GetAttribute("id")];
                else
                {
                    var pts = el.SelectNodes("nd").Cast<XmlElement>().Select(nd => nd.GetAttribute("ref")).Where(nodes.ContainsKey).Select(r => nodes[r]).ToList();
                    if (pts.Count == 0) continue;
                    p = pts.Aggregate(Vector2.zero, (a, b) => a + b) / pts.Count;
                }
                sites.Add(new Site { id = $"{el.Name} {el.GetAttribute("id")}", label = $"OSM {el.Name} {el.GetAttribute("id")}", xz = p });
            }
            return sites;
        }

        public static string Build(string osmPath)
        {
            var log = new StringBuilder();
            var sites = Read(osmPath);
            var osmRoot = GameObject.Find("Kangra_OSM");
            Vector3 shift = osmRoot ? osmRoot.transform.position : Vector3.zero;
            var root = GameObject.Find("FuelStations"); if (root) UnityEngine.Object.DestroyImmediate(root);
            root = new GameObject("FuelStations");
            var mats = Materials();
            var mesh = StationMesh();
            Physics.SyncTransforms();
            int built = 0;
            foreach (var site in sites)
            {
                var anchor = new Vector3(site.xz.x, 0, site.xz.y) + shift;
                if (!NearestRoad(anchor, out var roadPt, out var awayDir)) { log.AppendLine($"SKIP {site.label}: no road within 60 m"); continue; }
                var along = Vector3.Cross(Vector3.up, awayDir);   // = the station transform's local +x (LookRotation(away))
                bool placed = false;
                // candidate layouts: setback from the road point, then shifts along the road, nearest to the OSM point first
                var cands = new List<(Vector3 c, float set)>();
                for (float set = 3f; set <= 22f; set += 1.5f) for (float sh = -14f; sh <= 14f; sh += 2f) cands.Add((roadPt + awayDir * set + along * sh, set));
                float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;   // candidates carry the road height; the OSM anchor has y = 0
                foreach (var (c, set) in cands.OrderBy(k => Flat(k.c - anchor)))
                {
                    if (Flat(c - anchor) > 35f) break;
                    if (!Fits(c, along, awayDir, out float baseY) || !ApronFits(c, along, awayDir, set)) continue;
                    var go = new GameObject("FuelStation " + site.id);
                    go.transform.SetParent(root.transform, false);
                    go.transform.SetPositionAndRotation(new Vector3(c.x, baseY, c.z), Quaternion.LookRotation(awayDir, Vector3.up));
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats; mr.shadowCastingMode = ShadowCastingMode.On;
                    AddColliders(go);
                    Apron(go.transform, c, along, awayDir, set, baseY, site.id, mats[(int)M.Concrete]);
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                    log.AppendLine($"BUILT {site.label}: {Flat(c - anchor):0.0} m from the OSM point, {Flat(c - roadPt):0.0} m from the road");
                    built++; placed = true; break;
                }
                if (!placed) log.AppendLine($"SKIP {site.label}: no clear forecourt within 35 m (buildings / roads / slope)");
            }
            log.Insert(0, $"fuel stations: {sites.Count} in OSM, {built} built\n");
            return log.ToString();
        }

        // ------------------------------------------------------------------ placement checks
        static bool NearestRoad(Vector3 p, out Vector3 roadPt, out Vector3 away)
        {
            roadPt = default; away = default; float best = float.MaxValue;
            for (float r = 0f; r <= 60f; r += 1f)
            {
                for (int k = 0; k < (r == 0 ? 1 : 48); k++)
                {
                    float a = k * Mathf.PI * 2f / 48f;
                    var q = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                    if (FirstHit(q, out var h) && IsRoad(h.collider) && r < best) { best = r; roadPt = h.point; }
                }
                if (best < float.MaxValue) break;
            }
            if (best == float.MaxValue) return false;
            // direction away from the road: average of non-road directions around the road point
            Vector3 sum = Vector3.zero;
            for (int k = 0; k < 36; k++)
            {
                float a = k * Mathf.PI * 2f / 36f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                if (FirstHit(roadPt + d * 9f, out var h) && !IsRoad(h.collider)) sum += d;
            }
            if (best > 0.5f) sum += (p - roadPt).normalized * 4f;     // prefer the side the OSM point is on
            away = sum.sqrMagnitude > 1e-4f ? new Vector3(sum.x, 0, sum.z).normalized : Vector3.forward;
            return true;
        }

        static bool IsRoad(Collider c) => c && (c.name.StartsWith("Road") || (c.transform.parent && c.transform.parent.name == "Roads"));

        static bool FirstHit(Vector3 p, out RaycastHit hit)
        {
            var hits = Physics.RaycastAll(new Vector3(p.x, 3000f, p.z), Vector3.down, 6000f, ~0, QueryTriggerInteraction.Ignore);
            hit = default; if (hits.Length == 0) return false;
            hit = hits.OrderBy(h => h.distance).First(); return true;
        }

        // layout in station space: +z away from the road, x along it. Forecourt slab 12 x 11 m (x +-6, z 0..11).
        static readonly Vector2[] Footprint = Grid(-6f, 6f, 0f, 11f, 1.5f);
        static Vector2[] Grid(float x0, float x1, float z0, float z1, float step)
        {
            var l = new List<Vector2>(); for (float x = x0; x <= x1; x += step) for (float z = z0; z <= z1; z += step) l.Add(new Vector2(x, z)); return l.ToArray();
        }

        static bool Fits(Vector3 c, Vector3 along, Vector3 away, out float baseY)
        {
            baseY = 0f; float lo = float.MaxValue, hi = float.MinValue; int onTerrain = 0;
            foreach (var f in Footprint)
            {
                var q = c + along * f.x + away * f.y;
                if (!FirstHit(q, out var h)) return false;
                if (h.collider is TerrainCollider) { onTerrain++; lo = Mathf.Min(lo, h.point.y); hi = Mathf.Max(hi, h.point.y); continue; }
                // a forecourt may touch a service lane, never a building, wall, prop or a through road
                if (!(IsRoad(h.collider) && h.collider.name.Contains("service"))) return false;
            }
            if (onTerrain < Footprint.Length * 0.8f) return false;
            if (hi - lo > 2.8f) return false;                             // the slab skirt reaches 3 m: steeper ground would show a gap
            baseY = hi;
            var rot = Quaternion.LookRotation(away, Vector3.up);
            // canopy and kiosk volumes must be free of every collider except the terrain
            foreach (var (centre, half) in new[] { (new Vector3(0, 3.2f, 4.5f), new Vector3(5.2f, 2.6f, 3.2f)), (new Vector3(0, 1.6f, 9.4f), new Vector3(2f, 1.6f, 1.4f)) })
                foreach (var col in Physics.OverlapBox(new Vector3(c.x, baseY, c.z) + rot * centre, half, rot, ~0, QueryTriggerInteraction.Ignore))
                    if (!(col is TerrainCollider)) return false;
            return true;
        }

        // ------------------------------------------------------------------ access apron (forecourt edge to the road)
        static bool ApronFits(Vector3 c, Vector3 along, Vector3 away, float set)
        {
            for (float z = -set + 0.5f; z < 0f; z += 1.5f)
                for (float x = -4.5f; x <= 4.5f; x += 1.5f)
                {
                    if (!FirstHit(c + along * x + away * z, out var h)) return false;
                    if (!(h.collider is TerrainCollider) && !IsRoad(h.collider)) return false;   // never over a building, wall or prop
                }
            return true;
        }

        /// <summary>A 9 m wide concrete apron that follows the ground (7 height columns) up to the forecourt top. It starts
        /// where the ground is terrain all the way across, so it never sits on (or lips over) a road surface.</summary>
        static void Apron(Transform station, Vector3 c, Vector3 along, Vector3 away, float set, float baseY, string id, Material concrete)
        {
            const int Cols = 7; const float HalfW = 4.5f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int rows = Mathf.Max(2, Mathf.CeilToInt(set / 1.0f) + 1);
            int emitted = 0;
            for (int r = 0; r < rows; r++)
            {
                float z = Mathf.Lerp(-set + 0.3f, 0.2f, r / (float)(rows - 1));
                var ys = new float[Cols]; bool allTerrain = true;
                for (int k = 0; k < Cols; k++)
                {
                    float x = Mathf.Lerp(-HalfW, HalfW, k / (float)(Cols - 1));
                    if (FirstHit(c + along * x + away * z, out var h) && h.collider is TerrainCollider) ys[k] = h.point.y + 0.18f;   // clears the LOD terrain surface
                    else allTerrain = false;
                }
                if (!allTerrain && emitted == 0) continue;          // still on the road (or its shoulder mesh): start later
                for (int k = 0; k < Cols; k++)
                {
                    float x = Mathf.Lerp(-HalfW, HalfW, k / (float)(Cols - 1));
                    float y = r == rows - 1 ? baseY + 0.12f : (allTerrain ? ys[k] : baseY + 0.12f);
                    var wp = c + along * x + away * z;
                    v.Add(station.InverseTransformPoint(new Vector3(wp.x, y, wp.z))); uv.Add(new Vector2(x / 3f, z / 3f));
                }
                if (emitted > 0)
                {
                    int o = v.Count - 2 * Cols;
                    for (int k = 0; k < Cols - 1; k++) t.AddRange(new[] { o + k, o + Cols + k, o + k + 1, o + k + 1, o + Cols + k, o + Cols + k + 1 });
                }
                emitted++;
            }
            if (emitted < 2) return;
            var m = new Mesh { name = "FuelApron_" + id.Replace(' ', '_') };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            string path = $"{Dir}/{m.name}.asset";
            m = SaveMesh(m, path);
            var go = new GameObject("Apron"); go.transform.SetParent(station, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = concrete;
            go.AddComponent<MeshCollider>().sharedMesh = m;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        // ------------------------------------------------------------------ geometry (one shared mesh, 5 submeshes)
        enum M { White, Band, Dark, Kerb, Concrete }

        static Material[] Materials()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/BharatBus/Art", "Fuel");
            Material Mk(string n, Color c, float sm, float metal)
            {
                string p = $"{Dir}/{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
                m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", sm); m.SetFloat("_Metallic", metal); m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
            }
            var concrete = AssetDatabase.LoadAssetAtPath<Material>("Assets/BharatBus/Art/Road/Materials/M_RoadConcrete.mat");
            return new[]
            {
                Mk("M_FuelWhite", new Color(0.86f, 0.87f, 0.86f), 0.35f, 0.1f),
                Mk("M_FuelBand", new Color(0.10f, 0.36f, 0.48f), 0.4f, 0.1f),      // plain neutral band: no brand colours or logos
                Mk("M_FuelDark", new Color(0.09f, 0.10f, 0.11f), 0.5f, 0.2f),
                Mk("M_FuelKerb", new Color(0.82f, 0.66f, 0.12f), 0.2f, 0f),
                concrete ? concrete : Mk("M_FuelConcrete", new Color(0.6f, 0.6f, 0.58f), 0.1f, 0f),
            };
        }

        static Mesh StationMesh()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var tris = Enumerable.Range(0, 5).Select(_ => new List<int>()).ToArray();
            void Box(M m, Vector3 c, Vector3 h)
            {
                Vector3[] ax = { Vector3.right, Vector3.up, Vector3.forward };
                for (int a = 0; a < 3; a++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var nn = ax[a] * s; var u = ax[(a + 1) % 3]; var w = ax[(a + 2) % 3];
                        Vector3 fc = c + Vector3.Scale(nn, h), hu = Vector3.Scale(u, h), hw = Vector3.Scale(w, h);
                        int o = v.Count;
                        v.Add(fc - hu - hw); v.Add(fc + hu - hw); v.Add(fc + hu + hw); v.Add(fc - hu + hw);
                        for (int k = 0; k < 4; k++) { n.Add(nn); }
                        float su = hu.magnitude * 2f, sw = hw.magnitude * 2f;
                        uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(su, 0)); uv.Add(new Vector2(su, sw)); uv.Add(new Vector2(0, sw));
                        // Unity's front-face normal is Cross(b - a, c - a): (0,1,2) gives hu x hw = the face axis
                        if (s > 0) tris[(int)m].AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); else tris[(int)m].AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
                    }
            }
            // forecourt slab 12 x 11 m (top at y 0.12, skirt 3 m down for sloping ground)
            Box(M.Concrete, new Vector3(0, -1.44f, 5.5f), new Vector3(6f, 1.56f, 5.5f));
            // canopy: 10 x 6 m roof at 5.0-5.6 m with a 0.6 m band all round, 4 pillars
            Box(M.White, new Vector3(0, 5.3f, 4.5f), new Vector3(5f, 0.3f, 3f));
            Box(M.Band, new Vector3(0, 5.3f, 1.47f), new Vector3(5.05f, 0.32f, 0.05f));
            Box(M.Band, new Vector3(0, 5.3f, 7.53f), new Vector3(5.05f, 0.32f, 0.05f));
            Box(M.Band, new Vector3(-5.03f, 5.3f, 4.5f), new Vector3(0.05f, 0.32f, 3.05f));
            Box(M.Band, new Vector3(5.03f, 5.3f, 4.5f), new Vector3(0.05f, 0.32f, 3.05f));
            foreach (var px in new[] { -2.6f, 2.6f }) foreach (var pz in new[] { 3.0f, 6.0f }) Box(M.White, new Vector3(px, 2.6f, pz), new Vector3(0.16f, 2.5f, 0.16f));
            // two dispenser islands (kerb 3.2 x 1.0 m) with a dispenser each, under the canopy
            foreach (var ix in new[] { -2.6f, 2.6f })
            {
                Box(M.Kerb, new Vector3(ix, 0.2f, 4.5f), new Vector3(0.5f, 0.08f, 1.6f));
                Box(M.White, new Vector3(ix, 1.0f, 4.5f), new Vector3(0.28f, 0.75f, 0.45f));
                Box(M.Band, new Vector3(ix, 1.45f, 4.5f), new Vector3(0.3f, 0.18f, 0.47f));
                Box(M.Dark, new Vector3(ix, 1.05f, 4.5f), new Vector3(0.3f, 0.25f, 0.28f));
            }
            // kiosk behind the canopy: 3.6 x 2.4 x 3.0 m, band and a dark window strip facing the forecourt
            Box(M.White, new Vector3(0, 1.62f, 9.4f), new Vector3(1.8f, 1.5f, 1.2f));
            Box(M.Band, new Vector3(0, 2.95f, 9.4f), new Vector3(1.85f, 0.18f, 1.25f));
            Box(M.Dark, new Vector3(-0.5f, 1.55f, 8.18f), new Vector3(1.0f, 0.6f, 0.03f));
            Box(M.Dark, new Vector3(1.15f, 1.15f, 8.18f), new Vector3(0.4f, 1.0f, 0.03f));
            var m = new Mesh { name = "FuelStation" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            m.subMeshCount = 5; for (int s = 0; s < 5; s++) m.SetTriangles(tris[s], s);
            m.RecalculateBounds(); m.RecalculateTangents();
            return SaveMesh(m, $"{Dir}/FuelStation_Mesh.asset");
        }

        /// <summary>Creates the mesh asset, or rewrites an existing one IN PLACE (Clear + set data). CopySerialized onto an
        /// existing asset left the Editor drawing the old GPU copy, so edit-mode captures showed stale geometry.</summary>
        static Mesh SaveMesh(Mesh src, string path)
        {
            var dst = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!dst) { AssetDatabase.CreateAsset(src, path); return src; }
            dst.Clear();
            dst.SetVertices(src.vertices); dst.SetNormals(src.normals); dst.SetUVs(0, src.uv);
            dst.subMeshCount = src.subMeshCount;
            for (int i = 0; i < src.subMeshCount; i++) dst.SetTriangles(src.GetTriangles(i), i);
            dst.RecalculateBounds(); dst.RecalculateTangents(); dst.UploadMeshData(false);
            EditorUtility.SetDirty(dst); UnityEngine.Object.DestroyImmediate(src);
            return dst;
        }

        static void AddColliders(GameObject go)
        {
            void B(Vector3 c, Vector3 size) { var b = go.AddComponent<BoxCollider>(); b.center = c; b.size = size; }
            B(new Vector3(0, -1.44f, 5.5f), new Vector3(12f, 3.12f, 11f));      // forecourt (drivable top)
            foreach (var px in new[] { -2.6f, 2.6f }) foreach (var pz in new[] { 3.0f, 6.0f }) B(new Vector3(px, 2.6f, pz), new Vector3(0.32f, 5f, 0.32f));
            foreach (var ix in new[] { -2.6f, 2.6f }) B(new Vector3(ix, 0.9f, 4.5f), new Vector3(1.0f, 1.8f, 3.2f));
            B(new Vector3(0, 1.62f, 9.4f), new Vector3(3.6f, 3f, 2.4f));
            B(new Vector3(0, 5.3f, 4.5f), new Vector3(10f, 0.6f, 6f));
        }
    }
}
