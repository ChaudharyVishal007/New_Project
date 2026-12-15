using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Turns OSM road centre-lines into a Himachal-style road: cambered asphalt → gravel shoulder →
    /// skirt into the terrain, painted markings, and roadside infrastructure placed from the real
    /// terrain around the road (parapets / crash barriers on drop-offs, stone retaining walls and
    /// drains on cut slopes, chevrons and warning signs on sharp bends, delineators, NH milestones,
    /// utility poles, roadside rocks, bus stop shelters and bus bay markings).
    ///
    /// Everything is generated at editor time into a few combined meshes per 1 km chunk:
    /// one asphalt+shoulder mesh per road class (existing behaviour), one markings mesh, one props
    /// mesh (atlas + stone submeshes) and one collision mesh. Shared materials, no per-object
    /// GameObjects, so it stays cheap on Android.
    ///
    /// Called by OSMImporter.Run (and therefore by Bharat Bus → Build Kangra World).
    /// </summary>
    public static class RoadDressing
    {
        public const string ArtDir = "Assets/BharatBus/Art/Road";

        // ------------------------------------------------------------------ data
        public class Road
        {
            public List<Vector3> pts;          // centre-line, y = road surface (before lift), ~4 m spacing
            public float width;                // asphalt width (m)
            public string kind;                // OSM highway=*
            public bool bridge;
            public string surface = "asphalt";   // asphalt / concrete / unpaved (from OSM surface=*, default asphalt)
            public long wayId;
            public List<int> junctions = new List<int>();   // point indices shared with other roads

            // analysis (filled by Analyze)
            internal Vector3[] right;
            internal float[] s, curv;            // distance along, signed curvature (1/m, + = turning right)
            internal bool[] nearJunction;
            internal bool[,] valley, hill;       // [side 0 = left, 1 = right, i]
            internal float[,] edgeY, outerY;     // asphalt edge height and shoulder outer height per side
        }

        public class Mats { public Material asphalt, concrete, shoulder, markings, props, stone; }

        /// <summary>Areas (e.g. real bus station outlines) where no markings or roadside props are generated.</summary>
        public static List<List<Vector3>> Exclusions = new List<List<Vector3>>();
        static bool Excluded(Vector3 p)
        {
            foreach (var ring in Exclusions)
            {
                bool inside = false;
                for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
                    if ((ring[i].z > p.z) != (ring[j].z > p.z) && p.x < (ring[j].x - ring[i].x) * (p.z - ring[i].z) / (ring[j].z - ring[i].z) + ring[i].x) inside = !inside;
                if (inside) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ road classes
        public static int Rank(string kind)
        {
            switch (kind)
            {
                case "motorway": case "trunk": return 6;
                case "primary": return 5;
                case "secondary": return 4;
                case "tertiary": case "motorway_link": case "trunk_link": case "primary_link": case "secondary_link": return 3;
                case "unclassified": case "residential": case "tertiary_link": return 2;
                default: return 1;   // living_street, service, track
            }
        }
        public static float Lift(string kind) => 0.06f + 0.008f * Rank(kind);   // higher class wins at junctions
        public static float ShoulderWidth(string kind) => Rank(kind) >= 4 ? 1.4f : Rank(kind) >= 2 ? 0.9f : 0.5f;
        /// <summary>Half-width of the flattened corridor (asphalt + shoulder + drain/wall space).</summary>
        public static float CorridorHalfWidth(string kind, float width) => width * 0.5f + ShoulderWidth(kind) + (Rank(kind) >= 3 ? 1.0f : 0.3f);
        static bool HasCentreLine(Road r) => Rank(r.kind) >= 3 && r.width >= 5.5f;
        static bool HasEdgeLines(Road r) => Rank(r.kind) >= 4 && r.width >= 6f;
        static bool GetsInfrastructure(Road r) => Rank(r.kind) >= 3;
        static bool GetsSigns(Road r) => Rank(r.kind) >= 4;

        // tuning
        const float SharpRadius = 50f;        // chevrons, barriers, warning signs below this radius
        const float CurveRadius = 200f;       // solid centre line / delineators below this
        const float ValleyDrop = 4f;          // m below the road 14 m out → drop-off side
        const float HillRise = 6f;          // m above the road 14 m out → cut slope side
        const float JunctionClear = 14f;      // no markings / props this close to a junction

        // ------------------------------------------------------------------ materials
        public static Mats EnsureMaterials(Material asphalt)
        {
            if (!AssetDatabase.IsValidFolder(ArtDir + "/Materials")) AssetDatabase.CreateFolder(ArtDir, "Materials");
            ImportTex(ArtDir + "/road_props_atlas.png", true, TextureWrapMode.Clamp, 2048);
            ImportTex(ArtDir + "/road_markings.png", true, TextureWrapMode.Repeat, 128);
            ImportTex(ArtDir + "/road_detail.png", false, TextureWrapMode.Repeat, 2048);
            if (System.IO.File.Exists(ArtDir + "/road_wear_v2.png")) ImportTex(ArtDir + "/road_wear_v2.png", false, TextureWrapMode.Repeat, 2048);
            ImportTex(ArtDir + "/stacked_stone_wall_diff_1k.jpg", true, TextureWrapMode.Repeat, 1024);
            ImportTex(ArtDir + "/stacked_stone_wall_nor_gl_1k.jpg", false, TextureWrapMode.Repeat, 1024, true);

            var m = new Mats();
            m.asphalt = asphalt ? asphalt : Lit("M_Asphalt", null, null, new Color(0.3f, 0.3f, 0.3f), 0.18f);
            // wear: darker wheel paths, dirty edges, patches and cracks across the road width
            // P1-06: wear v2 (Tools/Art/make_road_wear.py): wheel tracks, oil band, edge break-up, patches, sealed cracks
            var detail = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/road_wear_v2.png") ?? AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/road_detail.png");
            if (detail && m.asphalt.HasProperty("_DetailAlbedoMap"))
            {
                m.asphalt.SetTexture("_DetailAlbedoMap", detail);
                m.asphalt.SetTextureScale("_DetailAlbedoMap", new Vector2(1f, 0.05f));
                m.asphalt.SetFloat("_DetailAlbedoMapScale", 1f);
                m.asphalt.EnableKeyword("_DETAIL_MULX2");
                m.asphalt.SetFloat("_Smoothness", 0.14f);
                EditorUtility.SetDirty(m.asphalt);
            }
            var gravel = TerrainSplatPainter.GreyGravel()   // grey shoulders (art bible; P1-04)
                      ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BharatBus/Generated/World/T_Gravel.png")
                      ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BharatBus/Art/Textures/gravel_diff_2k.jpg");
            m.shoulder = Lit("M_RoadShoulder", gravel, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BharatBus/Art/Textures/gravel_nor_gl_2k.jpg"), new Color(0.86f, 0.82f, 0.76f), 0.08f);
            m.concrete = Lit("M_RoadConcrete", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BharatBus/Art/Textures/asphalt_02_diff_2k.jpg"),
                             AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BharatBus/Art/Textures/asphalt_02_nor_gl_2k.jpg"), new Color(1.55f, 1.5f, 1.42f), 0.12f);
            m.markings = Lit("M_RoadMarkings", AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/road_markings.png"), null, Color.white, 0.22f);
            m.props = Lit("M_RoadProps", AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/road_props_atlas.png"), null, Color.white, 0.25f);
            m.stone = Lit("M_StoneWall", AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/stacked_stone_wall_diff_1k.jpg"),
                          AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/stacked_stone_wall_nor_gl_1k.jpg"), new Color(0.92f, 0.9f, 0.86f), 0.1f);
            AssetDatabase.SaveAssets();
            return m;
        }

        static void ImportTex(string path, bool srgb, TextureWrapMode wrap, int max, bool normal = false)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) { Debug.LogWarning("[Road] missing texture " + path); return; }
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType == type && ti.sRGBTexture == srgb && ti.wrapMode == wrap && ti.maxTextureSize == max) return;
            ti.textureType = type; ti.sRGBTexture = srgb; ti.wrapMode = wrap; ti.maxTextureSize = max;
            ti.mipmapEnabled = true; ti.anisoLevel = 4; ti.filterMode = FilterMode.Trilinear;
            ti.SaveAndReimport();
        }

        static Material Lit(string name, Texture2D albedo, Texture2D normal, Color tint, float smooth)
        {
            string p = ArtDir + "/Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, p); }
            if (albedo) mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", 0f);
            if (normal) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ analysis
        static float TerrainY(Terrain t, Vector3 p) => t ? t.SampleHeight(p) + t.transform.position.y : p.y;

        /// <summary>Tangents, curvature and which side drops away / rises, from the carved terrain.</summary>
        public static void Analyze(Road r, Terrain t)
        {
            int n = r.pts.Count;
            r.right = new Vector3[n]; r.s = new float[n]; r.curv = new float[n]; r.nearJunction = new bool[n];
            r.valley = new bool[2, n]; r.hill = new bool[2, n]; r.edgeY = new float[2, n]; r.outerY = new float[2, n];
            var head = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 f = i == 0 ? r.pts[1] - r.pts[0] : i == n - 1 ? r.pts[n - 1] - r.pts[n - 2] : r.pts[i + 1] - r.pts[i - 1];
                f.y = 0; f.Normalize();
                r.right[i] = Vector3.Cross(Vector3.up, f);
                head[i] = Mathf.Atan2(f.x, f.z);
                if (i > 0) r.s[i] = r.s[i - 1] + Flat(r.pts[i] - r.pts[i - 1]);
            }
            for (int i = 0; i < n; i++)
            {
                int a = Mathf.Max(0, i - 5), b = Mathf.Min(n - 1, i + 5);   // ±20 m: ignore OSM node jitter
                float ds = r.s[b] - r.s[a];
                r.curv[i] = ds > 1f ? Mathf.DeltaAngle(head[a] * Mathf.Rad2Deg, head[b] * Mathf.Rad2Deg) * Mathf.Deg2Rad / ds : 0f;
            }
            foreach (int j in r.junctions)
                for (int i = 0; i < n; i++)
                    if (Mathf.Abs(r.s[i] - r.s[j]) < JunctionClear) r.nearJunction[i] = true;
            if (Exclusions.Count > 0)
                for (int i = 0; i < n; i++) if (Excluded(r.pts[i])) r.nearJunction[i] = true;

            float half = r.width * 0.5f, sw = ShoulderWidth(r.kind), lift = Lift(r.kind);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = r.pts[i];
                for (int side = 0; side < 2; side++)
                {
                    float sg = side == 0 ? -1f : 1f;
                    Vector3 dir = r.right[i] * sg;
                    float edgeY = p.y + lift;
                    r.edgeY[side, i] = edgeY;
                    if (r.bridge || !t) { r.outerY[side, i] = edgeY; continue; }
                    float far = TerrainY(t, p + dir * (half + sw + 14f));
                    float near = TerrainY(t, p + dir * (half + sw + 6f));
                    r.valley[side, i] = p.y - far > ValleyDrop && p.y - near > 1.0f;
                    r.hill[side, i] = far - p.y > HillRise && near - p.y > 1.5f;
                    float ty = TerrainY(t, p + dir * (half + sw)) + 0.03f;
                    // hill side keeps a flat shoulder for the drain; elsewhere the shoulder meets the ground
                    r.outerY[side, i] = r.hill[side, i] ? edgeY - 0.04f : Mathf.Clamp(ty, edgeY - 1.5f, edgeY + 0.5f);
                }
            }
            for (int side = 0; side < 2; side++) { Debounce(r.valley, side, n); Debounce(r.hill, side, n); }
        }

        /// <summary>Remove flags shorter than 4 points (~16 m) and fill gaps of 1–2 points.</summary>
        static void Debounce(bool[,] f, int side, int n)
        {
            for (int i = 1; i < n - 2; i++)
                if (!f[side, i] && f[side, i - 1] && (f[side, i + 1] || f[side, i + 2])) f[side, i] = true;
            int run = 0;
            for (int i = 0; i <= n; i++)
            {
                if (i < n && f[side, i]) { run++; continue; }
                if (run > 0 && run < 4) for (int k = i - run; k < i; k++) f[side, k] = false;
                run = 0;
            }
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        // ------------------------------------------------------------------ mesh builder (multi-submesh)
        public class MB
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int>[] sub;
            public MB(int subCount) { sub = new List<int>[subCount]; for (int i = 0; i < subCount; i++) sub[i] = new List<int>(); }
            public bool Empty => v.Count == 0;

            public int V(Vector3 p, Vector2 t) { v.Add(p); uv.Add(t); return v.Count - 1; }

            /// <summary>Triangle facing roughly along n (winding fixed automatically).</summary>
            public void Tri(int s, int a, int b, int c, Vector3 n)
            {
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n) < 0) { int x = b; b = c; c = x; }
                sub[s].Add(a); sub[s].Add(b); sub[s].Add(c);
            }

            public void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect uvr, Vector3 n)
            {
                int i0 = V(a, new Vector2(uvr.xMin, uvr.yMin)), i1 = V(b, new Vector2(uvr.xMax, uvr.yMin));
                int i2 = V(c, new Vector2(uvr.xMax, uvr.yMax)), i3 = V(d, new Vector2(uvr.xMin, uvr.yMax));
                Tri(s, i0, i1, i2, n); Tri(s, i0, i2, i3, n);
            }

            /// <summary>Oriented box: centre, axes (unit), half sizes. All faces use the same UV rect.</summary>
            public void Box(int s, Vector3 c, Vector3 ax, Vector3 ay, Vector3 az, Vector3 h, Rect uvr)
            {
                Vector3 X = ax * h.x, Y = ay * h.y, Z = az * h.z;
                Quad(s, c - X - Y + Z, c + X - Y + Z, c + X + Y + Z, c - X + Y + Z, uvr, az);
                Quad(s, c + X - Y - Z, c - X - Y - Z, c - X + Y - Z, c + X + Y - Z, uvr, -az);
                Quad(s, c + X - Y + Z, c + X - Y - Z, c + X + Y - Z, c + X + Y + Z, uvr, ax);
                Quad(s, c - X - Y - Z, c - X - Y + Z, c - X + Y + Z, c - X + Y - Z, uvr, -ax);
                Quad(s, c - X + Y + Z, c + X + Y + Z, c + X + Y - Z, c - X + Y - Z, uvr, ay);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(v); mesh.SetUVs(0, uv);
                mesh.subMeshCount = sub.Length;
                for (int i = 0; i < sub.Length; i++) mesh.SetTriangles(sub[i], i);
                mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
                return mesh;
            }
        }

        static GameObject Emit(MB mb, string name, Transform parent, Material[] mats, string folder, bool collider, ShadowCastingMode shadows, MB collision = null)
        {
            if (mb.Empty) return null;
            var mesh = mb.ToMesh(name);
            AssetDatabase.CreateAsset(mesh, $"{folder}/{name}.asset");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadows;
            if (collision != null && !collision.Empty)
            {
                var cm = collision.ToMesh(name + "_col");
                AssetDatabase.CreateAsset(cm, $"{folder}/{name}_col.asset");
                go.AddComponent<MeshCollider>().sharedMesh = cm;
            }
            else if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            // layers drive per-distance culling on phones (MobileQuality): small details and minor streets drop out first
            int detail = LayerMask.NameToLayer("RoadDetail"), minor = LayerMask.NameToLayer("RoadMinor");
            if (detail >= 0 && (name.StartsWith("RoadProps_") || name.StartsWith("RoadMarkings_") || name.StartsWith("StopMarkings_"))) go.layer = detail;
            else if (minor >= 0 && name.StartsWith("Road_") && !(name.Contains("trunk") || name.Contains("primary") || name.Contains("secondary"))) go.layer = minor;
            return go;
        }

        /// <summary>
        /// Delete meshes generated by an earlier import (only our own prefixes), so CreateAsset never
        /// overwrites a mesh a live MeshCollider still references, and old chunks don't pile up.
        /// </summary>
        public static void CleanGenerated(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            var prefixes = new[] { "Road_", "RoadMarkings_", "RoadProps_", "StopMarkings_", "Walls_", "Roofs_", "Bld_", "Terminal", "Station" };
            var paths = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = System.IO.Path.GetFileName(path);
                foreach (var pre in prefixes) if (file.StartsWith(pre)) { paths.Add(path); break; }
            }
            var failed = new List<string>();
            AssetDatabase.DeleteAssets(paths.ToArray(), failed);
            Debug.Log($"[Road] removed {paths.Count - failed.Count} previously generated meshes");
        }

        /// <summary>Re-register MeshColliders with physics (needed after their meshes were (re)created this session).</summary>
        public static int RefreshColliders(Transform root)
        {
            int n = 0;
            foreach (var mc in root.GetComponentsInChildren<MeshCollider>())
            {
                var m = mc.sharedMesh; mc.sharedMesh = null; mc.sharedMesh = m;
                if (mc.bounds.size == Vector3.zero) n++;
            }
            Physics.SyncTransforms();
            return n;
        }

        // ------------------------------------------------------------------ road surface
        /// <summary>Asphalt (submesh 0) + shoulders and skirts (submesh 1), chunked by road class.</summary>
        public static void BuildRoadSurfaces(List<Road> roads, System.Func<Vector3, string> chunkKey, Transform parent, Mats m, string folder, bool colliders)
        {
            var chunks = new Dictionary<string, MB>();
            foreach (var r in roads)
            {
                string key = chunkKey(r.pts[0]) + "_" + r.kind + (r.surface == "asphalt" ? "" : "_" + r.surface);
                if (!chunks.TryGetValue(key, out var mb)) chunks[key] = mb = new MB(2);
                AddRoadSurface(mb, r);
            }
            foreach (var kv in chunks)
            {
                var top = kv.Key.EndsWith("_unpaved") ? m.shoulder : kv.Key.EndsWith("_concrete") ? m.concrete : m.asphalt;
                Emit(kv.Value, "Road_" + kv.Key, parent, new[] { top, m.shoulder }, folder, colliders, ShadowCastingMode.Off);
            }
        }

        static void AddRoadSurface(MB mb, Road r)
        {
            int n = r.pts.Count;
            float half = r.width * 0.5f, sw = ShoulderWidth(r.kind), lift = Lift(r.kind);
            float camber = Mathf.Min(0.04f, r.width * 0.005f);
            int prevL = -1, prevC = -1, prevR = -1;
            int[] prevSi = new int[2], prevSo = new int[2], prevSk = new int[2];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = r.pts[i], rt = r.right[i], up = Vector3.up;
                float v = r.s[i] / Mathf.Max(1f, r.width);
                int L = mb.V(p - rt * half + up * lift, new Vector2(0f, v));
                int C = mb.V(p + up * (lift + camber), new Vector2(0.5f, v));
                int R = mb.V(p + rt * half + up * lift, new Vector2(1f, v));
                if (i > 0)
                {
                    mb.Tri(0, prevL, prevC, L, up); mb.Tri(0, L, prevC, C, up);
                    mb.Tri(0, prevC, prevR, C, up); mb.Tri(0, C, prevR, R, up);
                }
                prevL = L; prevC = C; prevR = R;

                for (int side = 0; side < 2; side++)
                {
                    float sg = side == 0 ? -1f : 1f;
                    Vector3 dir = rt * sg;
                    float vs = r.s[i] / 2.5f;
                    Vector3 inner = p + dir * half + up * lift;
                    Vector3 outer = p + dir * (half + sw); outer.y = r.outerY[side, i];
                    Vector3 skirt = outer - up * (r.bridge ? 0.9f : 1.6f);
                    int si = mb.V(inner, new Vector2(0f, vs));
                    int so = mb.V(outer, new Vector2(sw / 2.5f, vs));
                    int sk = mb.V(skirt, new Vector2(sw / 2.5f + 0.6f, vs));
                    if (i > 0)
                    {
                        mb.Tri(1, prevSi[side], prevSo[side], si, up); mb.Tri(1, si, prevSo[side], so, up);
                        mb.Tri(1, prevSo[side], prevSk[side], so, dir); mb.Tri(1, so, prevSk[side], sk, dir);
                    }
                    prevSi[side] = si; prevSo[side] = so; prevSk[side] = sk;
                }
            }
        }

        // ------------------------------------------------------------------ markings
        public static void BuildMarkings(List<Road> roads, System.Func<Vector3, string> chunkKey, Transform parent, Mats m, string folder)
        {
            var chunks = new Dictionary<string, MB>();
            MB Get(Vector3 p) { string k = chunkKey(p); if (!chunks.TryGetValue(k, out var mb)) chunks[k] = mb = new MB(1); return mb; }
            foreach (var r in roads)
            {
                if (r.pts.Count < 3 || r.surface != "asphalt") continue;   // no paint on unpaved / paved-stone roads
                var mb = Get(r.pts[r.pts.Count / 2]);
                float half = r.width * 0.5f;
                if (HasEdgeLines(r))
                {
                    LineAlong(mb, r, -(half - 0.3f), 0.15f, i => !r.nearJunction[i], false);
                    LineAlong(mb, r, +(half - 0.3f), 0.15f, i => !r.nearJunction[i], false);
                }
                if (HasCentreLine(r))
                {
                    // solid through bends (no overtaking), 3 m dash / 6 m gap on straights
                    LineAlong(mb, r, 0f, 0.12f, i => !r.nearJunction[i] && (Mathf.Abs(r.curv[i]) > 1f / CurveRadius || r.s[i] % 9f < 3f), false);
                }
            }
            foreach (var kv in chunks)
                Emit(kv.Value, "RoadMarkings_" + kv.Key, parent, new[] { m.markings }, folder, false, ShadowCastingMode.Off);
        }

        /// <summary>Paint strip at a lateral offset; `on(i)` decides per segment. Follows the camber.</summary>
        static void LineAlong(MB mb, Road r, float offset, float w, System.Func<int, bool> on, bool yellow)
        {
            float half = r.width * 0.5f, lift = Lift(r.kind), camber = Mathf.Min(0.04f, r.width * 0.005f);
            float u0 = yellow ? 0.55f : 0.05f, u1 = yellow ? 0.95f : 0.45f;
            for (int i = 0; i < r.pts.Count - 1; i++)
            {
                if (!on(i)) continue;
                Vector3 a = Point(r, i, offset), b = Point(r, i + 1, offset);
                Vector3 ra = r.right[i] * (w * 0.5f), rb = r.right[i + 1] * (w * 0.5f);
                float va = r.s[i] / 4f, vb = r.s[i + 1] / 4f;
                mb.Quad(0, a - ra, a + ra, b + rb, b - rb, new Rect(u0, va, u1 - u0, vb - va), Vector3.up);
            }
            Vector3 Point(Road rr, int i, float off)
            {
                float y = rr.pts[i].y + lift + camber * (1f - Mathf.Abs(off) / Mathf.Max(0.1f, half)) + 0.012f;
                var p = rr.pts[i] + rr.right[i] * off; p.y = y; return p;
            }
        }

        // ------------------------------------------------------------------ roadside infrastructure
        static Rect Cell(int c, int row)
        {
            const float pad = 3f / 2048f, sz = 1f / 8f;
            return new Rect(c * sz + pad, 1f - (row + 1) * sz + pad, sz - 2 * pad, sz - 2 * pad);
        }
        static readonly Rect SpeedFace = Cell(0, 0), CurveL = Cell(2, 0), CurveR = Cell(3, 0), HairL = Cell(4, 0), HairR = Cell(5, 0),
            BusStopFace = Cell(6, 0), SignBack = Cell(7, 0), ChevronPointRight = Cell(0, 1), ChevronPointLeft = Cell(1, 1),
            MilestoneSmall = Cell(2, 1), Concrete = Cell(3, 1), ParapetWhite = Cell(4, 1), ParapetStripe = Cell(5, 1), Galvanised = Cell(6, 1),
            Rock = Cell(7, 1), PoleConcrete = Cell(0, 2), Delineator = Cell(2, 2), ShelterRoof = Cell(3, 2),
            ShelterWall = Cell(4, 2), Bench = Cell(5, 2), Black = Cell(6, 2), DrainCell = Cell(7, 2);
        static Rect MilestoneFace(int km) { km = Mathf.Clamp(km, 0, 31); return Cell(km % 8, 3 + km / 8); }

        class Chunk { public MB props = new MB(2), col = new MB(1), marks = new MB(1); }

        // ---- every road's asphalt, so no solid prop is ever placed across another road (side roads, station exits)
        const float OccCell = 1.5f;
        static Dictionary<long, int> occ = new Dictionary<long, int>();   // cell → owning road index (-1 = several roads / station yard)
        static int curRoad = -1;                                          // road whose props are being placed
        static long OccKey(float x, float z) => ((long)Mathf.FloorToInt(x / OccCell) + 1000000L) * 4000000L + Mathf.FloorToInt(z / OccCell) + 1000000L;
        /// <summary>True if p lies on any road's asphalt (call BuildOccupancy first).</summary>
        public static bool CoversRoad(Vector3 p) => occ.ContainsKey(OccKey(p.x, p.z));
        /// <summary>Cells a building must not cover: the carriageway of the main route road, the centre line (±1.2 m) of any other road.</summary>
        static HashSet<long> core = new HashSet<long>();
        public static System.Func<long, bool> IsMainRouteWay = _ => false;
        public static bool CoversRoadCore(Vector3 p) => core.Contains(OccKey(p.x, p.z));
        static HashSet<long> coreMain = new HashSet<long>();
        /// <summary>Carriageway of the main route road (strict: no building may intrude).</summary>
        public static bool CoversMainCarriageway(Vector3 p) => coreMain.Contains(OccKey(p.x, p.z));

        public static void BuildOccupancy(List<Road> roads)
        {
            occ.Clear(); core.Clear(); coreMain.Clear();
            for (int ri = 0; ri < roads.Count; ri++)
            {
                var r = roads[ri];
                float half = r.width * 0.5f + 0.4f;
                float coreHalf = IsMainRouteWay(r.wayId) ? r.width * 0.5f - 0.3f : 0.8f;
                for (int i = 0; i < r.pts.Count; i++)
                {
                    // fill continuously along the road (points are ~4 m apart, cells 1.5 m)
                    int steps = i < r.pts.Count - 1 ? Mathf.Max(1, Mathf.CeilToInt(Flat(r.pts[i + 1] - r.pts[i]) / 0.75f)) : 1;
                    for (int k2 = 0; k2 < steps; k2++)
                    {
                        float tt = k2 / (float)steps;
                        Vector3 c = i < r.pts.Count - 1 ? Vector3.Lerp(r.pts[i], r.pts[i + 1], tt) : r.pts[i];
                        Vector3 rt = i < r.pts.Count - 1 ? Vector3.Slerp(r.right[i], r.right[i + 1], tt) : r.right[i];
                        for (float l = -half; l <= half; l += 0.75f)
                        {
                            var p = c + rt * l; long k = OccKey(p.x, p.z);
                            occ[k] = occ.TryGetValue(k, out int o) && o != ri ? -1 : ri;
                            if (Mathf.Abs(l) <= coreHalf) core.Add(k);
                            if (Mathf.Abs(l) <= coreHalf && IsMainRouteWay(r.wayId)) coreMain.Add(k);
                        }
                    }
                }
            }
            foreach (var ring in Exclusions)   // station yards are driving areas too
            {
                float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
                foreach (var q in ring) { x0 = Mathf.Min(x0, q.x); z0 = Mathf.Min(z0, q.z); x1 = Mathf.Max(x1, q.x); z1 = Mathf.Max(z1, q.z); }
                for (float x = x0; x <= x1; x += OccCell) for (float z = z0; z <= z1; z += OccCell) if (Excluded(new Vector3(x, 0, z))) occ[OccKey(x, z)] = -1;
            }
        }
        /// <summary>True if p (with the given clearance) touches any road surface.</summary>
        static bool OnAnyRoad(Vector3 p, float clearance = 0.6f)
        {
            for (float dx = -clearance; dx <= clearance; dx += clearance)
                for (float dz = -clearance; dz <= clearance; dz += clearance)
                    if (occ.TryGetValue(OccKey(p.x + dx, p.z + dz), out int o) && (o != curRoad || o == -1)) return true;
            return false;
        }
        public static int BlockedProps;
        /// <summary>Set by the importer: is a point inside the detailed route corridor (town streets get poles/wires there).</summary>
        public static System.Func<Vector3, bool> InCorridor = _ => false;

        public struct Stats { public int parapets, barrierM, wallM, chevrons, signs, delineators, milestones, poles, rocks, shelters; }

        /// <summary>Roadside props for all roads (by class), milestones along the route, bus stop furniture.</summary>
        public static Stats BuildInfrastructure(List<Road> roads, RoutePath route, IEnumerable<(BusStop stop, bool shelter)> stops,
                                                System.Func<Vector3, string> chunkKey, Transform parent, Mats m, string folder, Terrain t)
        {
            var st = new Stats();
            BuildOccupancy(roads);
            BlockedProps = 0;
            var chunks = new Dictionary<string, Chunk>();
            Chunk Get(Vector3 p) { string k = chunkKey(p); if (!chunks.TryGetValue(k, out var c)) chunks[k] = c = new Chunk(); return c; }
            var rnd = new System.Random(503);

            for (int roadIdx = 0; roadIdx < roads.Count; roadIdx++)
            {
                var r = roads[roadIdx];
                curRoad = roadIdx;
                // town streets (residential/unclassified) near the route: utility poles and overhead wires only
                if (Rank(r.kind) == 2 && r.pts.Count > 15 && InCorridor(r.pts[r.pts.Count / 2]))
                {
                    UtilityLine(Get, r, r.width * 0.5f + ShoulderWidth(r.kind) + 1.0f, ref st);
                    continue;
                }
                if (!GetsInfrastructure(r) || r.pts.Count < 6) continue;
                int n = r.pts.Count;
                float half = r.width * 0.5f, sw = ShoulderWidth(r.kind), edge = half + sw;

                if (r.bridge)
                {
                    for (int side = 0; side < 2; side++)
                        for (int i = 0; i < n - 1; i++) ContinuousRail(Get(r.pts[i]), r, side, i, edge - 0.15f, 0.9f, 0.25f, Concrete);
                    // piers wherever the deck is well above the ground (deck geometry is DERIVED; pier layout is an APPROXIMATION)
                    for (float sp = 8f; sp < r.s[n - 1] - 8f; sp += 15f)
                    {
                        int i = IndexAtS(r, sp);
                        float deckBottom = r.pts[i].y - 0.9f, ground = TerrainY(t, r.pts[i]);
                        if (deckBottom - ground < 2f) continue;
                        Vector3 f = Fwd(r, i);
                        for (int k = -1; k <= 1; k += 2)
                        {
                            var c0 = r.pts[i] + r.right[i] * k * Mathf.Max(0.8f, half - 1.2f);
                            c0.y = (deckBottom + ground - 1f) * 0.5f;
                            var hs = new Vector3(0.45f, (deckBottom - ground + 1f) * 0.5f, 0.45f);
                            Get(r.pts[i]).props.Box(0, c0, r.right[i], Vector3.up, f, hs, Concrete);
                            Get(r.pts[i]).col.Box(0, c0, r.right[i], Vector3.up, f, hs, Concrete);
                        }
                    }
                    continue;
                }

                // ---- drop-off side: barriers on sharp bends, parapet blocks elsewhere
                for (int side = 0; side < 2; side++)
                {
                    float sg = side == 0 ? -1f : 1f;
                    float nextParapetS = 0f;
                    for (int i = 0; i < n - 1; i++)
                    {
                        if (r.nearJunction[i] || !r.valley[side, i]) continue;
                        bool sharp = Mathf.Abs(r.curv[i]) > 1f / SharpRadius;
                        var c = Get(r.pts[i]);
                        if (sharp) { if (OnAnyRoad(Side(r, side, i, edge - 0.2f, 0)) || OnAnyRoad(Side(r, side, i + 1, edge - 0.2f, 0))) { BlockedProps++; continue; } WBeam(c, r, side, i, edge - 0.2f); st.barrierM += 4; }
                        else if (r.s[i] >= nextParapetS)
                        {
                            Vector3 f = (r.pts[i + 1] - r.pts[i]); f.y = 0; f.Normalize();
                            Vector3 pos = r.pts[i] + r.right[i] * sg * (edge - 0.1f); pos.y = r.outerY[side, i] + 0.27f;
                            if (OnAnyRoad(pos)) { BlockedProps++; continue; }
                            bool stripe = ((int)(r.s[i] / 1.9f)) % 3 == 0;
                            var hs = new Vector3(0.18f, 0.32f, 0.6f);
                            c.props.Box(0, pos, r.right[i], Vector3.up, f, hs, stripe ? ParapetStripe : ParapetWhite);
                            c.col.Box(0, pos, r.right[i], Vector3.up, f, hs, Concrete);
                            nextParapetS = r.s[i] + 1.9f;
                            st.parapets++;
                        }
                    }
                }

                // ---- cut-slope side: drain + dry-stone retaining wall; rocks where it isn't walled
                for (int side = 0; side < 2; side++)
                {
                    float sg = side == 0 ? -1f : 1f;
                    for (int i = 0; i < n - 1; i++)
                    {
                        var c = Get(r.pts[i]);
                        if (r.hill[side, i] && r.hill[side, i + 1] && !r.nearJunction[i])
                        {
                            if (OnAnyRoad(Side(r, side, i, edge + 0.3f, 0)) || OnAnyRoad(Side(r, side, i + 1, edge + 0.3f, 0)) ||
                                OnAnyRoad(Side(r, side, i, edge + 1.2f, 0)) || OnAnyRoad(Side(r, side, i + 1, edge + 1.2f, 0))) { BlockedProps++; continue; }
                            Drain(c, r, side, i, edge);
                            float rise = TerrainY(t, r.pts[i] + r.right[i] * sg * (edge + 6f)) - r.pts[i].y;
                            StoneWall(c, r, side, i, edge + 0.6f, Mathf.Clamp(rise * 0.6f + 0.6f, 1.0f, 3.0f));
                            st.wallM += 4;
                        }
                        else if (!r.valley[side, i] && !r.nearJunction[i] && rnd.NextDouble() < 0.06)
                        {
                            Vector3 pos = r.pts[i] + r.right[i] * sg * (edge + 0.6f + (float)rnd.NextDouble() * 1.5f);
                            pos.y = TerrainY(t, pos);
                            if (OnAnyRoad(pos, 1f)) { BlockedProps++; continue; }
                            RockAt(c, pos, 0.25f + (float)rnd.NextDouble() * 0.55f, rnd);
                            st.rocks++;
                        }
                    }
                }

                // ---- bends: chevrons on the outside, warning signs before, delineators on moderate curves
                if (GetsSigns(r))
                {
                    foreach (var (a, b) in Runs(r, i => Mathf.Abs(r.curv[i]) > 1f / SharpRadius && !r.nearJunction[i], 3))
                    {
                        float turn = 0f; for (int i = a; i <= b; i++) turn += r.curv[i] * (i < n - 1 ? r.s[i + 1] - r.s[i] : 0f);
                        bool rightTurn = turn > 0f, hairpin = Mathf.Abs(turn) > 120f * Mathf.Deg2Rad;
                        int outside = rightTurn ? 0 : 1;   // outside of a right turn is the left side
                        float nextS = r.s[a];
                        for (int i = a; i <= b; i++)
                        {
                            if (r.s[i] < nextS) continue;
                            ChevronBoard(Get(r.pts[i]), r, outside, i, edge + 0.35f, rightTurn);
                            nextS = r.s[i] + 12f; st.chevrons++;
                        }
                        // India drives on the left: each direction's sign stands on its own left side, 60 m before the bend
                        int before = IndexAtS(r, r.s[a] - 60f), after = IndexAtS(r, r.s[b] + 60f);
                        if (r.s[a] > 60f && !r.nearJunction[before]) { SignPost(Get(r.pts[before]), r, 0, before, edge + 0.5f, +1, hairpin ? (rightTurn ? HairR : HairL) : (rightTurn ? CurveR : CurveL), true); st.signs++; }
                        if (r.s[n - 1] - r.s[b] > 60f && !r.nearJunction[after]) { SignPost(Get(r.pts[after]), r, 1, after, edge + 0.5f, -1, hairpin ? (rightTurn ? HairL : HairR) : (rightTurn ? CurveL : CurveR), true); st.signs++; }
                    }
                    float nextDel = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        float k = Mathf.Abs(r.curv[i]);
                        if (r.nearJunction[i] || k < 1f / CurveRadius || k > 1f / SharpRadius || r.s[i] < nextDel) continue;
                        int outside = r.curv[i] > 0 ? 0 : 1;
                        if (r.valley[outside, i]) continue;   // parapets already there
                        DelineatorPost(Get(r.pts[i]), r, outside, i, edge + 0.3f);
                        nextDel = r.s[i] + 10f; st.delineators++;
                    }
                    // speed limit, both directions, every 1.5 km on national/state roads
                    if (Rank(r.kind) >= 5)
                        for (float sPos = 200f; sPos < r.s[n - 1] - 50f; sPos += 1500f)
                        {
                            int i = IndexAtS(r, sPos);
                            if (r.nearJunction[i]) continue;
                            SignPost(Get(r.pts[i]), r, 0, i, edge + 0.5f, +1, SpeedFace, false);
                            SignPost(Get(r.pts[i]), r, 1, i, edge + 0.5f, -1, SpeedFace, false);
                            st.signs += 2;
                        }
                    // utility poles with wires on the cut-slope (or left) side
                    UtilityLine(Get, r, edge + 2.2f, ref st);
                }
            }

            if (route) Milestones(Get, route, roads, ref st);
            if (stops != null) foreach (var (stop, shelter) in stops) BusStopFurniture(Get, stop, shelter, roads, ref st);

            foreach (var kv in chunks)
            {
                Emit(kv.Value.props, "RoadProps_" + kv.Key, parent, new[] { m.props, m.stone }, folder, false, ShadowCastingMode.On, kv.Value.col);
                Emit(kv.Value.marks, "StopMarkings_" + kv.Key, parent, new[] { m.markings }, folder, false, ShadowCastingMode.Off);
            }
            return st;
        }

        static IEnumerable<(int a, int b)> Runs(Road r, System.Func<int, bool> f, int minLen)
        {
            int start = -1;
            for (int i = 0; i <= r.pts.Count; i++)
            {
                bool on = i < r.pts.Count && f(i);
                if (on && start < 0) start = i;
                if (!on && start >= 0) { if (i - start >= minLen) yield return (start, i - 1); start = -1; }
            }
        }

        static int IndexAtS(Road r, float s)
        {
            s = Mathf.Clamp(s, 0f, r.s[r.s.Length - 1]);
            int lo = 0, hi = r.s.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (r.s[mid] <= s) lo = mid; else hi = mid; }
            return lo;
        }

        static Vector3 Side(Road r, int side, int i, float offset, float y)
        {
            var p = r.pts[i] + r.right[i] * (side == 0 ? -offset : offset); p.y = y; return p;
        }

        static void WBeam(Chunk c, Road r, int side, int i, float offset)
        {
            float sg = side == 0 ? -1f : 1f;
            Vector3 a = Side(r, side, i, offset, r.outerY[side, i]), b = Side(r, side, i + 1, offset, r.outerY[side, i + 1]);
            Vector3 n = r.right[i] * -sg;   // faces the road
            for (int k = 0; k < 2; k++)
            {
                float y0 = 0.5f + k * 0.17f, y1 = y0 + 0.15f;
                c.props.Quad(0, a + Vector3.up * y0, b + Vector3.up * y0, b + Vector3.up * y1, a + Vector3.up * y1, Galvanised, n);
                c.props.Quad(0, b + Vector3.up * y0 - n * 0.06f, a + Vector3.up * y0 - n * 0.06f, a + Vector3.up * y1 - n * 0.06f, b + Vector3.up * y1 - n * 0.06f, Galvanised, -n);
            }
            Vector3 f = b - a; f.y = 0; f.Normalize();
            c.props.Box(0, a + Vector3.up * 0.4f - n * 0.12f, r.right[i], Vector3.up, f, new Vector3(0.05f, 0.42f, 0.05f), Galvanised);
            c.props.Box(0, a + Vector3.up * 0.66f - n * 0.08f, r.right[i], Vector3.up, f, new Vector3(0.03f, 0.03f, 0.04f), Delineator);   // reflector
            var mid = (a + b) * 0.5f + Vector3.up * 0.45f;
            c.col.Box(0, mid, r.right[i], Vector3.up, f, new Vector3(0.1f, 0.45f, Flat(b - a) * 0.5f + 0.05f), Concrete);
        }

        static void ContinuousRail(Chunk c, Road r, int side, int i, float offset, float height, float thick, Rect cell)
        {
            Vector3 a = Side(r, side, i, offset, r.edgeY[side, i]), b = Side(r, side, i + 1, offset, r.edgeY[side, i + 1]);
            if (OnAnyRoad(a, 0.3f) || OnAnyRoad(b, 0.3f) || OnAnyRoad((a + b) * 0.5f, 0.3f)) { BlockedProps++; return; }   // where bridge ways join at an angle
            Vector3 f = b - a; float len = f.magnitude; if (len < 0.01f) return; f /= len;
            Vector3 rt = Vector3.Cross(Vector3.up, f).normalized;
            var mid = (a + b) * 0.5f + Vector3.up * height * 0.5f;
            var hs = new Vector3(thick * 0.5f, height * 0.5f, len * 0.5f);
            c.props.Box(0, mid, rt, Vector3.up, f, hs, cell);
            c.col.Box(0, mid, rt, Vector3.up, f, hs, cell);
        }

        static void Drain(Chunk c, Road r, int side, int i, float offset)
        {
            float y0 = r.outerY[side, i], y1 = r.outerY[side, i + 1];
            Vector3 a0 = Side(r, side, i, offset, y0), a1 = Side(r, side, i, offset + 0.3f, y0 - 0.25f), a2 = Side(r, side, i, offset + 0.6f, y0);
            Vector3 b0 = Side(r, side, i + 1, offset, y1), b1 = Side(r, side, i + 1, offset + 0.3f, y1 - 0.25f), b2 = Side(r, side, i + 1, offset + 0.6f, y1);
            c.props.Quad(0, a0, b0, b1, a1, DrainCell, Vector3.up);
            c.props.Quad(0, a1, b1, b2, a2, DrainCell, Vector3.up);
        }

        static void StoneWall(Chunk c, Road r, int side, int i, float offset, float h)
        {
            float sg = side == 0 ? -1f : 1f;
            float y0 = r.outerY[side, i] - 0.4f, y1 = r.outerY[side, i + 1] - 0.4f;
            Vector3 a = Side(r, side, i, offset, y0), b = Side(r, side, i + 1, offset, y1);
            Vector3 n = r.right[i] * -sg, back = -n * 0.5f;
            float u0 = r.s[i] / 1.8f, u1 = r.s[i + 1] / 1.8f, vh = (h + 0.4f) / 1.8f;
            Vector3 H = Vector3.up * (h + 0.4f);
            c.props.Quad(1, a, b, b + H, a + H, new Rect(u0, 0f, u1 - u0, vh), n);
            c.props.Quad(1, a + H, b + H, b + H + back, a + H + back, new Rect(u0, vh, u1 - u0, 0.3f), Vector3.up);
            c.props.Quad(1, b + back, a + back, a + H + back, b + H + back, new Rect(u1, 0f, u0 - u1, vh), -n);
            Vector3 f = b - a; f.y = 0; float len = f.magnitude; if (len < 0.01f) return; f /= len;
            c.col.Box(0, (a + b) * 0.5f + H * 0.5f + back * 0.5f, Vector3.Cross(Vector3.up, f), Vector3.up, f, new Vector3(0.25f, (h + 0.4f) * 0.5f, len * 0.5f), Concrete);
        }

        static void RockAt(Chunk c, Vector3 pos, float size, System.Random rnd)
        {
            // squashed, randomly rotated octahedron-ish boulder
            var rot = Quaternion.Euler((float)rnd.NextDouble() * 30f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 30f);
            Vector3 sc = new Vector3(1f + (float)rnd.NextDouble() * 0.6f, 0.55f + (float)rnd.NextDouble() * 0.3f, 1f + (float)rnd.NextDouble() * 0.5f) * size;
            Vector3[] d = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back,
                            new Vector3(0.6f, 0.5f, 0.6f), new Vector3(-0.6f, 0.5f, -0.6f), new Vector3(0.6f, 0.5f, -0.6f), new Vector3(-0.6f, 0.5f, 0.6f) };
            var pts = new Vector3[d.Length];
            for (int k = 0; k < d.Length; k++) pts[k] = pos + rot * Vector3.Scale(d[k].normalized * (0.85f + (float)rnd.NextDouble() * 0.3f), sc) + Vector3.up * size * 0.3f;
            int[,] tris = { { 2, 6, 4 }, { 2, 0, 6 }, { 2, 8, 0 }, { 2, 5, 8 }, { 2, 7, 5 }, { 2, 1, 7 }, { 2, 9, 1 }, { 2, 4, 9 },
                            { 6, 0, 4 }, { 8, 5, 0 }, { 7, 1, 5 }, { 9, 4, 1 },
                            { 3, 4, 0 }, { 3, 0, 5 }, { 3, 5, 1 }, { 3, 1, 4 } };
            Vector3 centre = pos + Vector3.up * size * 0.3f;
            for (int k = 0; k < tris.GetLength(0); k++)
            {
                Vector3 A = pts[tris[k, 0]], B = pts[tris[k, 1]], C = pts[tris[k, 2]];
                int i0 = c.props.V(A, new Vector2(Rock.xMin, Rock.yMin)), i1 = c.props.V(B, new Vector2(Rock.xMax, Rock.yMin)), i2 = c.props.V(C, new Vector2(Rock.center.x, Rock.yMax));
                c.props.Tri(0, i0, i1, i2, (A + B + C) / 3f - centre);
            }
        }

        static Vector3 Fwd(Road r, int i) { int j = Mathf.Min(i + 1, r.pts.Count - 1), k = Mathf.Max(0, j - 1); var f = r.pts[j] - r.pts[k]; f.y = 0; return f.normalized; }

        static void ChevronBoard(Chunk c, Road r, int side, int i, float offset, bool rightTurnForward)
        {
            Vector3 f = Fwd(r, i);
            Vector3 basePos = Side(r, side, i, offset, r.outerY[side, i]);
            if (OnAnyRoad(basePos)) { BlockedProps++; return; }
            c.props.Box(0, basePos + Vector3.up * 0.75f, r.right[i], Vector3.up, f, new Vector3(0.04f, 0.75f, 0.04f), Black);
            Vector3 centre = basePos + Vector3.up * 1.3f, rt = r.right[i] * 0.3f, up = Vector3.up * 0.3f;
            // forward traffic sees the face pointing -f; reverse traffic sees +f. Arrows point the way each one turns.
            Vector3 fa = centre - f * 0.03f, fb = centre + f * 0.03f;
            c.props.Quad(0, fa - rt - up, fa + rt - up, fa + rt + up, fa - rt + up, rightTurnForward ? ChevronPointRight : ChevronPointLeft, -f);
            c.props.Quad(0, fb + rt - up, fb - rt - up, fb - rt + up, fb + rt + up, rightTurnForward ? ChevronPointLeft : ChevronPointRight, f);
            c.col.Box(0, basePos + Vector3.up * 0.75f, r.right[i], Vector3.up, f, new Vector3(0.06f, 0.75f, 0.06f), Black);
        }

        /// <summary>Sign on a post. dirSign = +1: read by traffic going forward along the road (face points backwards).</summary>
        static void SignPost(Chunk c, Road r, int side, int i, float offset, int dirSign, Rect face, bool triangle)
        {
            Vector3 f = Fwd(r, i) * dirSign;
            Vector3 basePos = Side(r, side, i, offset, r.outerY[side, i]);
            if (OnAnyRoad(basePos)) { BlockedProps++; return; }
            c.props.Box(0, basePos + Vector3.up * 1.1f, r.right[i], Vector3.up, f, new Vector3(0.035f, 1.1f, 0.035f), Galvanised);
            c.col.Box(0, basePos + Vector3.up * 1.1f, r.right[i], Vector3.up, f, new Vector3(0.05f, 1.1f, 0.05f), Concrete);
            Vector3 rt = Vector3.Cross(Vector3.up, f).normalized * 0.45f, up = Vector3.up * 0.45f;   // reader's right
            Vector3 centre = basePos + Vector3.up * (triangle ? 2.15f : 2.2f);
            Vector3 front = centre - f * 0.04f, back = centre - f * 0.02f;
            c.props.Quad(0, front - rt - up, front + rt - up, front + rt + up, front - rt + up, face, -f);
            c.props.Quad(0, back + rt - up, back - rt - up, back - rt + up, back + rt + up, SignBack, f);
        }

        static void DelineatorPost(Chunk c, Road r, int side, int i, float offset)
        {
            Vector3 p = Side(r, side, i, offset, r.outerY[side, i]);
            if (OnAnyRoad(p)) { BlockedProps++; return; }
            c.props.Box(0, p + Vector3.up * 0.5f, r.right[i], Vector3.up, Fwd(r, i), new Vector3(0.06f, 0.5f, 0.06f), Delineator);
        }

        static void UtilityLine(System.Func<Vector3, Chunk> get, Road r, float offset, ref Stats st)
        {
            int n = r.pts.Count;
            int side = 0;   // prefer the cut-slope side, otherwise the left side
            int hillL = 0, hillR = 0; for (int i = 0; i < n; i++) { if (r.hill[0, i]) hillL++; if (r.hill[1, i]) hillR++; }
            if (hillR > hillL) side = 1;
            float nextS = 20f;
            var arm = new Vector3[3];
            Vector3[] prevArm = null;
            for (int i = 0; i < n; i++)
            {
                if (r.s[i] < nextS) continue;
                if (r.nearJunction[i] || r.valley[side, i]) { prevArm = null; nextS = r.s[i] + 8f; continue; }
                float o = offset + (r.hill[side, i] ? 0.8f : 0f);
                Vector3 p = Side(r, side, i, o, r.outerY[side, i] - 0.2f);
                if (OnAnyRoad(p, 1f)) { BlockedProps++; prevArm = null; nextS = r.s[i] + 8f; continue; }
                var c = get(p);
                Vector3 f = Fwd(r, i);
                c.props.Box(0, p + Vector3.up * 4.2f, r.right[i], Vector3.up, f, new Vector3(0.09f, 4.2f, 0.09f), PoleConcrete);
                c.props.Box(0, p + Vector3.up * 7.8f, r.right[i], Vector3.up, f, new Vector3(0.6f, 0.05f, 0.05f), Black);
                c.col.Box(0, p + Vector3.up * 4.2f, r.right[i], Vector3.up, f, new Vector3(0.12f, 4.2f, 0.12f), Concrete);
                for (int k = 0; k < 3; k++) arm[k] = p + Vector3.up * 7.86f + r.right[i] * ((k - 1) * 0.5f);
                if (prevArm != null)
                    for (int k = 0; k < 3; k++) Wire(c, prevArm[k], arm[k]);
                prevArm = (Vector3[])arm.Clone();
                nextS = r.s[i] + 40f; st.poles++;
            }
        }

        static void Wire(Chunk c, Vector3 a, Vector3 b)
        {
            const int seg = 6; float sag = Mathf.Min(0.9f, Vector3.Distance(a, b) * 0.02f);
            Vector3 prev = a;
            for (int k = 1; k <= seg; k++)
            {
                float t = k / (float)seg;
                Vector3 p = Vector3.Lerp(a, b, t) - Vector3.up * sag * 4f * t * (1f - t);
                Vector3 d = (p - prev).normalized, side = Vector3.Cross(d, Vector3.up).normalized * 0.015f, up = Vector3.up * 0.015f;
                c.props.Quad(0, prev - side, p - side, p + side, prev + side, Black, Vector3.up);
                c.props.Quad(0, prev - up, prev + up, p + up, p - up, Black, side);
                c.props.Quad(0, prev + up, prev - up, p - up, p + up, Black, -side);
                prev = p;
            }
        }

        // ------------------------------------------------------------------ route-based: milestones, bus stops
        static Road Nearest(List<Road> roads, Vector3 p, out int idx)
        {
            Road best = null; idx = 0; float bd = float.MaxValue;
            foreach (var r in roads)
                for (int i = 0; i < r.pts.Count; i += 2)
                {
                    float d = Flat(r.pts[i] - p);
                    if (d < bd) { bd = d; best = r; idx = i; }
                }
            return best;
        }

        static void Milestones(System.Func<Vector3, Chunk> get, RoutePath route, List<Road> roads, ref Stats st)
        {
            route.Build();
            float L = route.Length;
            for (float s = 0f; s < L; s += 200f)
            {
                route.Sample(s, 0f, out var pc, out var fwd);
                var r = Nearest(roads, pc, out int i);
                if (r == null || r.nearJunction[i]) continue;
                curRoad = roads.IndexOf(r);
                bool km = Mathf.RoundToInt(s) % 1000 == 0;
                // on the left of the direction of travel toward Kangra, just beyond the shoulder
                Vector3 rt = Vector3.Cross(Vector3.up, fwd).normalized;
                float off = r.width * 0.5f + ShoulderWidth(r.kind) + 0.5f;
                Vector3 p = pc - rt * off;
                int side = Vector3.Dot(r.right[i], rt) > 0 ? 0 : 1;
                p.y = r.outerY[side, i];
                if (OnAnyRoad(p)) { BlockedProps++; continue; }
                var c = get(p);
                if (km)
                {
                    int toGo = Mathf.RoundToInt((L - s) / 1000f);
                    c.props.Box(0, p + Vector3.up * 0.45f, rt, Vector3.up, fwd, new Vector3(0.18f, 0.45f, 0.1f), Concrete);
                    Vector3 face = p + Vector3.up * 0.48f - fwd * 0.105f, ru = rt * 0.18f, uu = Vector3.up * 0.42f;
                    c.props.Quad(0, face - ru - uu, face + ru - uu, face + ru + uu, face - ru + uu, MilestoneFace(toGo), -fwd);
                    Vector3 face2 = p + Vector3.up * 0.48f + fwd * 0.105f;
                    c.props.Quad(0, face2 + ru - uu, face2 - ru - uu, face2 - ru + uu, face2 + ru + uu, MilestoneFace(toGo), fwd);
                    c.col.Box(0, p + Vector3.up * 0.45f, rt, Vector3.up, fwd, new Vector3(0.18f, 0.45f, 0.1f), Concrete);
                    st.milestones++;
                }
                else c.props.Box(0, p + Vector3.up * 0.2f, rt, Vector3.up, fwd, new Vector3(0.1f, 0.2f, 0.06f), MilestoneSmall);
            }
        }

        static void BusStopFurniture(System.Func<Vector3, Chunk> get, BusStop stop, bool osmShelter, List<Road> roads, ref Stats st)
        {
            var tr = stop.transform;
            var r = Nearest(roads, tr.position, out int i);
            if (r == null) return;
            curRoad = roads.IndexOf(r);
            Vector3 fwd = tr.forward; fwd.y = 0; fwd.Normalize();
            Vector3 left = -Vector3.Cross(Vector3.up, fwd).normalized;
            // centre-line point next to the stop
            Vector3 centre = r.pts[i];
            int side = Vector3.Dot(r.right[i], left) > 0 ? 1 : 0;
            float half = r.width * 0.5f, edge = half + ShoulderWidth(r.kind);
            float y = r.outerY[side, i];
            Vector3 back = centre + left * (edge + 1.8f); back.y = y;
            var c = get(back);
            if (OnAnyRoad(back, 1.5f)) osmShelter = false;   // no room off the carriageway: sign and bay only

            if (stop.isTerminus || osmShelter)   // only where OSM says there is a shelter (or at the termini)
            {
                // open shelter: 4 posts, back wall, sloping roof, bench
                Vector3 rt = Vector3.Cross(Vector3.up, left);   // along the road
                foreach (var k in new[] { -1.9f, 1.9f })
                    foreach (var d in new[] { -0.7f, 0.7f })
                    {
                        var post = back + rt * k + left * d + Vector3.up * 1.25f;
                        c.props.Box(0, post, left, Vector3.up, rt, new Vector3(0.05f, 1.25f, 0.05f), Galvanised);
                        c.col.Box(0, post, left, Vector3.up, rt, new Vector3(0.07f, 1.25f, 0.07f), Concrete);
                    }
                c.props.Box(0, back + left * 0.72f + Vector3.up * 1.1f, left, Vector3.up, rt, new Vector3(0.04f, 0.9f, 1.9f), ShelterWall);
                c.col.Box(0, back + left * 0.72f + Vector3.up * 1.1f, left, Vector3.up, rt, new Vector3(0.06f, 0.9f, 1.9f), Concrete);
                c.props.Box(0, back + Vector3.up * 2.55f, left, Vector3.up, rt, new Vector3(1.0f, 0.06f, 2.2f), ShelterRoof);
                c.props.Box(0, back + left * 0.45f + Vector3.up * 0.45f, left, Vector3.up, rt, new Vector3(0.2f, 0.04f, 1.6f), Bench);
                c.props.Box(0, back + Vector3.up * 0.05f, left, Vector3.up, rt, new Vector3(1.0f, 0.05f, 2.2f), Concrete);   // plinth
                st.shelters++;
            }
            // bus stop sign facing approaching traffic
            Vector3 signPos = back - left * 0.9f + fwd * 3.0f;
            c.props.Box(0, signPos + Vector3.up * 1.2f, left, Vector3.up, fwd, new Vector3(0.035f, 1.2f, 0.035f), Galvanised);
            Vector3 rs = left * -0.35f, us = Vector3.up * 0.35f, fc = signPos + Vector3.up * 2.35f - fwd * 0.04f;
            c.props.Quad(0, fc - rs - us, fc + rs - us, fc + rs + us, fc - rs + us, BusStopFace, -fwd);
            Vector3 bc = fc + fwd * 0.02f;
            c.props.Quad(0, bc + rs - us, bc - rs - us, bc - rs + us, bc + rs + us, BusStopFace, fwd);

            // yellow bus bay box in the left lane: dashed outline, 18 m long
            float laneOff = half - 1.6f, y0 = r.pts[i].y + Lift(r.kind) + 0.014f;
            Vector3 bayC = centre + left * laneOff; bayC.y = y0;
            Vector3 along = fwd * 9f, across = left * 1.5f;
            DashedLine(c.marks, bayC - along - across, bayC + along - across, 0.15f);
            DashedLine(c.marks, bayC - along + across, bayC + along + across, 0.15f);
            DashedLine(c.marks, bayC - along - across, bayC - along + across, 0.15f);
            DashedLine(c.marks, bayC + along - across, bayC + along + across, 0.15f);
        }

        static void DashedLine(MB mb, Vector3 a, Vector3 b, float w)
        {
            Vector3 d = b - a; float len = d.magnitude; if (len < 0.1f) return; d /= len;
            Vector3 s = Vector3.Cross(Vector3.up, d) * (w * 0.5f);
            for (float t = 0; t < len; t += 1.5f)
            {
                Vector3 p0 = a + d * t, p1 = a + d * Mathf.Min(len, t + 0.9f);
                mb.Quad(0, p0 - s, p0 + s, p1 + s, p1 - s, new Rect(0.6f, 0f, 0.3f, 0.3f), Vector3.up);
            }
        }
    }
}
