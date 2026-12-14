using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// "Bharat Bus > Build Kangra World" builds Assets/Scenes/HP_Kangra.unity from real data in MapData/:
    ///   main_height.raw      4097² 16-bit heightmap of the drivable area (Copernicus GLO-30)
    ///   backdrop_height.raw  2049² 16-bit heightmap of the surrounding hills and the Dhauladhar range
    ///   height_range.txt     "min max" metres used to scale both RAW files
    ///   kangra.osm           OpenStreetMap roads, buildings and bus stops
    /// It sets up URP (linear, HDR, soft shadows, post-processing), a real-sky HDRI, haze,
    /// textured terrain, procedural deodar/fir forests, runs the OSM importer and drops the bus
    /// on NH503 at Dharamshala. Batch: -executeMethod BharatBus.EditorTools.KangraWorldBuilder.Build
    /// </summary>
    public static class KangraWorldBuilder
    {
        // Drivable area = the OSM download box. Projection is centred on it (same as OSMImporter).
        const double S = 32.08, W = 76.24, N = 32.23, E = 76.36;
        // Scenery around it (lower resolution), reaching the Dhauladhar peaks in the north.
        const double BS = 32.00, BW = 76.08, BN = 32.42, BE = 76.52;
        const int MainRes = 4097, BackRes = 2049;

        const string Root = "Assets/BharatBus";
        const string Art = Root + "/Art";
        const string Gen = Root + "/Generated/World";
        const string ScenePath = "Assets/Scenes/HP_Kangra.unity";
        static string MapDir => Path.Combine(Directory.GetCurrentDirectory(), "MapData");

        static double Lat0 => (S + N) * 0.5;
        static double Lon0 => (W + E) * 0.5;
        static float X(double lon) => (float)((lon - Lon0) * 111320.0 * Math.Cos(Lat0 * Math.PI / 180.0));
        static float Z(double lat) => (float)((lat - Lat0) * 110574.0);

        [MenuItem("Bharat Bus/Build Kangra World")]
        public static void Build()
        {
            var t0 = DateTime.Now;
            try
            {
                Step("Project settings", 0.02f);
                TestSceneBuilder.EnsureTagsAndLayers();
                PlayerSettings.colorSpace = ColorSpace.Linear;
                EnsureFolder(Gen);
                SetupURP();

                Step("Textures", 0.06f);
                ConfigureTextures();
                var mats = CreateMaterials();

                Step("Scene", 0.1f);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                var range = File.ReadAllText(Path.Combine(MapDir, "height_range.txt")).Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                float minE = float.Parse(range[0], System.Globalization.CultureInfo.InvariantCulture);
                float maxE = float.Parse(range[1], System.Globalization.CultureInfo.InvariantCulture);

                Step("Main terrain", 0.15f);
                var main = MakeTerrain("Terrain_Kangra", Path.Combine(MapDir, "main_height.raw"), MainRes, W, S, E, N, minE, maxE, 0f);
                main.heightmapPixelError = 3;

                Step("Scenery terrain", 0.2f);
                var back = MakeTerrain("Terrain_Scenery", Path.Combine(MapDir, "backdrop_height.raw"), BackRes, BW, BS, BE, BN, minE, maxE, -0.6f);
                back.heightmapPixelError = 6;
                CutHoleUnder(back, main);

                Step("OpenStreetMap import (roads, buildings, route, stops)", 0.3f);
                RunOsmImport(main, minE, maxE, mats);

                Step("Painting terrain", 0.6f);
                var keepOut = BuildKeepOutGrid(main, 4f, out var roadNear);
                PaintMain(main, mats, roadNear);
                PaintBackdrop(back, mats);

                Step("Forests", 0.75f);
                var trees = CreateTreePrefabs(mats);
                var forest = new List<TreeRec>();
                PlantTrees(main, trees, keepOut, 9f, 1, forest);
                PlantTrees(back, trees, null, 22f, 2, forest, main);
                SetupForest(forest, trees, main, back);

                Step("Sky, sun, haze, post-processing", 0.85f);
                SetupLighting(mats);

                Step("Bus and camera", 0.9f);
                PlaceBusAndCamera();

                Step("Saving", 0.95f);
                EnsureFolder("Assets/Scenes");
                EditorSceneManager.SaveScene(scene, ScenePath);
                TestSceneBuilder.AddToBuildSettings(ScenePath);
                BakeEnvironment();
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();
                WorldValidator.Run();
                Debug.Log($"[KangraWorld] Done in {(DateTime.Now - t0).TotalSeconds:0}s → {ScenePath}. Map data © OpenStreetMap contributors; elevation © DLR/ESA Copernicus GLO-30.");
            }
            catch (Exception e)
            {
                Debug.LogError("[KangraWorld] Build failed: " + e);
                throw;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        static void Step(string what, float p)
        {
            Debug.Log("[KangraWorld] " + what);
            if (!Application.isBatchMode) EditorUtility.DisplayProgressBar("Build Kangra World", what, p);
        }

        // ------------------------------------------------------------------ URP
        static void SetupURP()
        {
            string assetPath = Gen + "/URP_Kangra.asset", rendPath = Gen + "/URP_Kangra_Renderer.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (!asset)
            {
                var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                var ppd = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                if (!ppd)
                {
                    var m = typeof(PostProcessData).GetMethod("GetDefaultPostProcessData", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                    ppd = m?.Invoke(null, null) as PostProcessData;
                }
                AssetDatabase.CreateAsset(rd, rendPath);
                var rso = new SerializedObject(rd);
                var pp = rso.FindProperty("postProcessData");
                if (pp != null && ppd) { pp.objectReferenceValue = ppd; rso.ApplyModifiedPropertiesWithoutUndo(); }
                else Debug.LogWarning("[KangraWorld] Could not assign PostProcessData; post-processing may be missing.");
                AddSSAO(rd);
                asset = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            asset.supportsHDR = true;
            asset.msaaSampleCount = 4;
            asset.renderScale = 1f;
            asset.shadowDistance = 350f;
            asset.shadowCascadeCount = 4;
            asset.supportsCameraDepthTexture = true;
            var so = new SerializedObject(asset);
            Set(so, "m_MainLightShadowmapResolution", p => p.intValue = 4096);
            Set(so, "m_SoftShadowsSupported", p => p.boolValue = true);
            Set(so, "m_AdditionalLightShadowsSupported", p => p.boolValue = true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);

            GraphicsSettings.defaultRenderPipeline = asset;
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = null; }
            QualitySettings.SetQualityLevel(cur, false);
            AssetDatabase.SaveAssets();
        }

        static void AddSSAO(UniversalRendererData rd)
        {
            try
            {
                var type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
                if (type == null) return;
                var feat = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
                feat.name = "SSAO";
                AssetDatabase.AddObjectToAsset(feat, rd);
                rd.rendererFeatures.Add(feat);
                AssetDatabase.SaveAssets();
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feat, out string _, out long id))
                {
                    var so = new SerializedObject(rd);
                    var map = so.FindProperty("m_RendererFeatureMap");
                    if (map != null) { map.InsertArrayElementAtIndex(map.arraySize); map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id; so.ApplyModifiedPropertiesWithoutUndo(); }
                }
                EditorUtility.SetDirty(rd);
            }
            catch (Exception e) { Debug.LogWarning("[KangraWorld] SSAO not added: " + e.Message); }
        }

        static void Set(SerializedObject so, string prop, Action<SerializedProperty> f)
        {
            var p = so.FindProperty(prop);
            if (p != null) f(p); else Debug.LogWarning("[KangraWorld] URP setting not found: " + prop);
        }

        // ------------------------------------------------------------------ textures & materials
        static void ConfigureTextures()
        {
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                bool changed = false;
                if (p.Contains("_nor_gl") && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                if (p.Contains("_arm_") && ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }
                if (p.Contains("/Trees/") && !ti.isReadable) { ti.isReadable = true; changed = true; }
                if (changed) ti.SaveAndReimport();
            }
            // fir twigs: merge colour + alpha into one cut-out texture
            string twig = Art + "/Trees/fir_twig_rgba.png";
            if (!File.Exists(twig))
            {
                var col = new Texture2D(2, 2); col.LoadImage(File.ReadAllBytes(Art + "/Trees/fir_tree_01_twig_diff_1k.png"));
                var alp = new Texture2D(2, 2); alp.LoadImage(File.ReadAllBytes(Art + "/Trees/fir_tree_01_twig_alpha_1k.png"));
                var c = col.GetPixels32(); var a = alp.GetPixels32();
                for (int i = 0; i < c.Length; i++) c[i].a = a[i].r;
                var o = new Texture2D(col.width, col.height, TextureFormat.RGBA32, false);
                o.SetPixels32(c); o.Apply();
                File.WriteAllBytes(twig, o.EncodeToPNG());
                AssetDatabase.ImportAsset(twig);
            }
            if (AssetImporter.GetAtPath(twig) is TextureImporter tw)
            {
                tw.alphaIsTransparency = true;
                tw.mipMapsPreserveCoverage = true;   // keeps foliage full at a distance
                tw.alphaTestReferenceValue = 0.45f;
                tw.SaveAndReimport();
            }
        }

        static Texture2D Tex(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/" + file);

        class Mats
        {
            public Material road, wall, roof, bark, needles, needlesFar, sky;
            public TerrainLayer grass, forest, rock, gravel, snow, farForest;
        }

        static Mats CreateMaterials()
        {
            var m = new Mats();
            m.road = Lit("Road", Tex("Textures/asphalt_02_diff_2k.jpg"), Tex("Textures/asphalt_02_nor_gl_2k.jpg"), new Color(0.82f, 0.82f, 0.82f), 0.18f, Vector2.one);
            m.wall = Lit("Wall", Tex("Textures/painted_plaster_wall_diff_2k.jpg"), Tex("Textures/painted_plaster_wall_nor_gl_2k.jpg"), new Color(0.98f, 0.93f, 0.84f), 0.1f, Vector2.one);
            m.roof = Lit("Roof", Tex("Textures/worn_corrugated_iron_diff_2k.jpg"), Tex("Textures/worn_corrugated_iron_nor_gl_2k.jpg"), new Color(0.75f, 0.78f, 0.8f), 0.35f, Vector2.one);
            m.bark = Lit("Bark", Tex("Trees/fir_tree_01_bark_diff_1k.png"), Tex("Trees/fir_tree_01_bark_nor_gl_1k.png"), Color.white, 0.05f, new Vector2(1f, 2f));
            m.needles = Lit("Needles", Tex("Trees/fir_twig_rgba.png"), null, new Color(0.78f, 0.9f, 0.82f), 0.08f, Vector2.one, true);
            m.needlesFar = Lit("NeedlesFar", null, null, new Color(0.13f, 0.2f, 0.12f), 0.05f, Vector2.one);

            m.grass = Layer("Grass", "Textures/leafy_grass_diff_2k.jpg", "Textures/leafy_grass_nor_gl_2k.jpg", 5f, new Vector4(0.85f, 0.95f, 0.75f, 1));
            m.forest = Layer("ForestFloor", "Textures/forest_ground_04_diff_2k.jpg", "Textures/forest_ground_04_nor_gl_2k.jpg", 6f, new Vector4(0.55f, 0.7f, 0.45f, 1));
            m.rock = Layer("Rock", "Textures/aerial_rocks_02_diff_2k.jpg", "Textures/aerial_rocks_02_nor_gl_2k.jpg", 24f, new Vector4(1, 1, 1, 1));
            m.gravel = Layer("Gravel", "Textures/gravel_diff_2k.jpg", "Textures/gravel_nor_gl_2k.jpg", 3f, new Vector4(0.9f, 0.85f, 0.78f, 1));
            m.snow = Layer("Snow", "Textures/snow_field_aerial_col_2k.jpg", "Textures/snow_field_aerial_nor_gl_2k.jpg", 30f, new Vector4(1, 1, 1, 1));
            m.farForest = Layer("FarForest", "Textures/forest_ground_04_diff_2k.jpg", "Textures/forest_ground_04_nor_gl_2k.jpg", 30f, new Vector4(0.28f, 0.42f, 0.25f, 1));
            return m;
        }

        static Material Lit(string name, Texture2D albedo, Texture2D normal, Color tint, float smooth, Vector2 tiling, bool cutout = false)
        {
            string path = Gen + "/M_" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = !mat;
            if (isNew) mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (albedo) mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", tint);
            mat.SetTextureScale("_BaseMap", tiling);
            if (normal) { mat.SetTexture("_BumpMap", normal); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", 0f);
            if (cutout)
            {
                mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", 0.45f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
                mat.SetFloat("_Cull", 0f);    // render both sides of the needle cards
                mat.doubleSidedGI = true;
            }
            mat.enableInstancing = true;
            if (isNew) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
            return mat;
        }

        static TerrainLayer Layer(string name, string diff, string nor, float tile, Vector4 tint)
        {
            string path = Gen + "/TL_" + name + ".terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            bool isNew = !l;
            if (isNew) l = new TerrainLayer();
            l.diffuseTexture = tint == new Vector4(1, 1, 1, 1) ? Tex(diff) : Tinted(diff, tint, name);
            l.normalMapTexture = Tex(nor);
            l.normalScale = 1f;
            l.tileSize = new Vector2(tile, tile);
            l.smoothnessSource = TerrainLayerSmoothnessSource.Constant;   // albedo has no alpha: the default (alpha) made terrain mirror-glossy
            l.smoothness = 0.08f;
            l.metallic = 0f;
            if (isNew) AssetDatabase.CreateAsset(l, path); else EditorUtility.SetDirty(l);
            return l;
        }

        // Bakes a colour tint into a copy of the texture (terrain shaders ignore per-layer tints).
        static Texture2D Tinted(string src, Vector4 tint, string name)
        {
            string path = $"{Gen}/T_{name}.png";
            if (!File.Exists(path))
            {
                var tex = new Texture2D(2, 2);
                tex.LoadImage(File.ReadAllBytes(Art + "/" + src));
                var px = tex.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    px[i].r = (byte)(px[i].r * tint.x); px[i].g = (byte)(px[i].g * tint.y); px[i].b = (byte)(px[i].b * tint.z);
                }
                var o = new Texture2D(tex.width, tex.height, TextureFormat.RGB24, true);
                o.SetPixels32(px); o.Apply();
                File.WriteAllBytes(path, o.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ terrain
        static Terrain MakeTerrain(string name, string rawPath, int res, double w, double s, double e, double n, float minE, float maxE, float yOffset)
        {
            var td = new TerrainData { heightmapResolution = res };
            float sx = X(e) - X(w), sz = Z(n) - Z(s);
            td.size = new Vector3(sx, maxE - minE, sz);
            td.alphamapResolution = 2048;
            td.baseMapResolution = 2048;

            byte[] bytes = File.ReadAllBytes(rawPath);
            if (bytes.Length != res * res * 2) throw new Exception($"{rawPath}: expected {res * res * 2} bytes, got {bytes.Length}");
            var h = new float[res, res];
            for (int row = 0; row < res; row++)
            {
                int y = res - 1 - row;          // RAW row 0 is north; terrain y 0 is south
                int o = row * res * 2;
                for (int x = 0; x < res; x++)
                    h[y, x] = (bytes[o + x * 2] | (bytes[o + x * 2 + 1] << 8)) / 65535f;
            }
            td.SetHeights(0, 0, h);
            AssetDatabase.CreateAsset(td, $"{Gen}/{name}.asset");

            var go = Terrain.CreateTerrainGameObject(td);
            go.name = name;
            go.transform.position = new Vector3(X(w), yOffset, Z(s));
            var t = go.GetComponent<Terrain>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));
            mat.EnableKeyword("_NORMALMAP");
            AssetDatabase.CreateAsset(mat, $"{Gen}/M_{name}.mat");
            t.materialTemplate = mat;
            t.drawInstanced = true;
            t.basemapDistance = 1500f;
            t.treeDistance = 2200f;
            t.treeBillboardDistance = 2200f;
            t.treeMaximumFullLODCount = 400;
            t.shadowCastingMode = ShadowCastingMode.On;
            Debug.Log($"[KangraWorld] {name}: {sx / 1000f:0.0} × {sz / 1000f:0.0} km, relief {maxE - minE:0} m, res {res}");
            return t;
        }

        static void CutHoleUnder(Terrain back, Terrain main)
        {
            var td = back.terrainData;
            int hr = td.holesResolution;
            var holes = new bool[hr, hr];
            Vector3 bp = back.transform.position, bs = td.size;
            Vector3 mp = main.transform.position, ms = main.terrainData.size;
            float inset = 4f;
            for (int y = 0; y < hr; y++)
                for (int x = 0; x < hr; x++)
                {
                    float wx = bp.x + (x + 0.5f) / hr * bs.x, wz = bp.z + (y + 0.5f) / hr * bs.z;
                    bool inside = wx > mp.x + inset && wx < mp.x + ms.x - inset && wz > mp.z + inset && wz < mp.z + ms.z - inset;
                    holes[y, x] = !inside;   // true = solid surface
                }
            td.SetHoles(0, 0, holes);
        }

        // ------------------------------------------------------------------ OSM
        static void RunOsmImport(Terrain main, float minE, float maxE, Mats m)
        {
            var imp = ScriptableObject.CreateInstance<OSMImporter>();
            void F(string name, object v)
            {
                var f = typeof(OSMImporter).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f == null) throw new Exception("OSMImporter field not found: " + name);
                f.SetValue(imp, v);
            }
            F("osmPath", Path.Combine(MapDir, "kangra.osm"));
            F("south", S); F("west", W); F("north", N); F("east", E);
            F("worldScale", 1f);
            F("minElevation", minE); F("maxElevation", maxE);
            F("terrain", main);
            F("routeMatch", "503");                   // NH503 Dharamshala – Kangra
            F("routeStartLat", 32.2190); F("routeStartLon", 76.3234);
            // first real route: Dharamshala ISBT → Kangra bus stand (OSM amenity=bus_station names, unchanged)
            F("routeStartStation", "Dharamshala ISBT Bus Stand");
            F("routeEndStation", "Kangra");
            F("extraBuildingsPath", Path.Combine(MapDir, "ms_buildings_kangra.txt"));   // Microsoft ML footprints (ODbL) where OSM has none
            F("roadMaterial", m.road); F("buildingMaterial", m.wall); F("roofMaterial", m.roof);
            F("outputFolder", Root + "/Generated/Kangra");
            F("maxGradePercent", 12f);

            // AlignTerrain would resize the terrain; ours is already placed with the same projection.
            var run = typeof(OSMImporter).GetMethod("Run", BindingFlags.Instance | BindingFlags.NonPublic);
            run.Invoke(imp, null);
            Object.DestroyImmediate(imp);
            if (!GameObject.Find("Kangra_OSM")) throw new Exception("OSM import produced nothing (see errors above).");
        }

        // keepOut: cells where no tree may grow (roads, buildings). roadNear: 0..1 per alphamap texel.
        static bool[,] BuildKeepOutGrid(Terrain t, float cell, out float[,] roadNear)
        {
            var size = t.terrainData.size; var tp = t.transform.position;
            int gx = Mathf.CeilToInt(size.x / cell), gz = Mathf.CeilToInt(size.z / cell);
            var grid = new bool[gz, gx];
            int ar = t.terrainData.alphamapResolution;
            roadNear = new float[ar, ar];
            var osm = GameObject.Find("Kangra_OSM");
            foreach (var mf in osm.GetComponentsInChildren<MeshFilter>())
            {
                bool road = mf.transform.parent && mf.transform.parent.name == "Roads";
                float r = road ? 7f : 5f;
                int rc = Mathf.CeilToInt(r / cell);
                var verts = mf.sharedMesh.vertices;
                var tr = mf.transform;
                // fill every cell a triangle covers (station yards and roofs have vertices only on their outline)
                var tris = mf.sharedMesh.triangles;
                for (int ti = 0; ti < tris.Length; ti += 3)
                {
                    Vector3 A = tr.TransformPoint(verts[tris[ti]]) - tp, B = tr.TransformPoint(verts[tris[ti + 1]]) - tp, Cc = tr.TransformPoint(verts[tris[ti + 2]]) - tp;
                    int bx0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, Cc.x)) / cell)), bx1 = Mathf.Min(gx - 1, Mathf.FloorToInt(Mathf.Max(A.x, Mathf.Max(B.x, Cc.x)) / cell));
                    int bz0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.z, Mathf.Min(B.z, Cc.z)) / cell)), bz1 = Mathf.Min(gz - 1, Mathf.FloorToInt(Mathf.Max(A.z, Mathf.Max(B.z, Cc.z)) / cell));
                    if ((bx1 - bx0) * (bz1 - bz0) > 40000) continue;
                    for (int z = bz0; z <= bz1; z++)
                        for (int x = bx0; x <= bx1; x++)
                        {
                            float px = (x + 0.5f) * cell, pz = (z + 0.5f) * cell;
                            float d1 = (px - B.x) * (A.z - B.z) - (A.x - B.x) * (pz - B.z), d2 = (px - Cc.x) * (B.z - Cc.z) - (B.x - Cc.x) * (pz - Cc.z), d3 = (px - A.x) * (Cc.z - A.z) - (Cc.x - A.x) * (pz - A.z);
                            if (!((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0))) grid[z, x] = true;
                        }
                }
                for (int i = 0; i < verts.Length; i++)
                {
                    var v = tr.TransformPoint(verts[i]);
                    int cx = Mathf.FloorToInt((v.x - tp.x) / cell), cz = Mathf.FloorToInt((v.z - tp.z) / cell);
                    for (int dz = -rc; dz <= rc; dz++)
                        for (int dx = -rc; dx <= rc; dx++)
                        {
                            int x = cx + dx, z = cz + dz;
                            if (x >= 0 && z >= 0 && x < gx && z < gz) grid[z, x] = true;
                        }
                    if (road)
                    {
                        int ax = Mathf.RoundToInt((v.x - tp.x) / size.x * (ar - 1)), az = Mathf.RoundToInt((v.z - tp.z) / size.z * (ar - 1));
                        for (int dz = -1; dz <= 1; dz++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int x = ax + dx, z = az + dz;
                                if (x >= 0 && z >= 0 && x < ar && z < ar) roadNear[z, x] = Mathf.Max(roadNear[z, x], dx == 0 && dz == 0 ? 1f : 0.6f);
                            }
                    }
                }
            }
            return grid;
        }

        // ------------------------------------------------------------------ splat painting
        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        // Where forests grow: patchy noise, denser on higher, steeper ground (Kangra valley floor is farmland).
        static float ForestMask(float wx, float wz, float elev, float slope)
        {
            float n = Mathf.PerlinNoise(wx / 900f + 31.7f, wz / 900f + 11.3f) * 0.65f + Mathf.PerlinNoise(wx / 220f + 3.1f, wz / 220f + 7.9f) * 0.35f;
            float elevBias = Smooth(650f, 1300f, elev) * 0.35f - Smooth(3000f, 3600f, elev) * 0.9f;
            float slopeBias = Smooth(8f, 25f, slope) * 0.15f;
            return Smooth(0.5f, 0.62f, n + elevBias + slopeBias);
        }

        static void PaintMain(Terrain t, Mats m, float[,] roadNear)
        {
            var td = t.terrainData;
            td.terrainLayers = new[] { m.grass, m.forest, m.rock, m.gravel };
            int ar = td.alphamapResolution;
            var a = new float[ar, ar, 4];
            Vector3 tp = t.transform.position, size = td.size;
            float minE = MinElevation();
            for (int z = 0; z < ar; z++)
                for (int x = 0; x < ar; x++)
                {
                    float nx = (float)x / (ar - 1), nz = (float)z / (ar - 1);
                    float slope = td.GetSteepness(nx, nz);
                    float elev = td.GetInterpolatedHeight(nx, nz) + minE;
                    float wx = tp.x + nx * size.x, wz = tp.z + nz * size.z;
                    float rock = Smooth(30f, 42f, slope);
                    float forest = ForestMask(wx, wz, elev, slope) * (1 - rock);
                    float gravel = roadNear[z, x] * (1 - rock) * 0.9f;
                    forest *= 1 - gravel;
                    float grass = Mathf.Max(0f, 1f - rock - forest - gravel);
                    a[z, x, 0] = grass; a[z, x, 1] = forest; a[z, x, 2] = rock; a[z, x, 3] = gravel;
                }
            td.SetAlphamaps(0, 0, a);
        }

        static void PaintBackdrop(Terrain t, Mats m)
        {
            var td = t.terrainData;
            td.terrainLayers = new[] { m.grass, m.farForest, m.rock, m.snow };
            int ar = td.alphamapResolution;
            var a = new float[ar, ar, 4];
            Vector3 tp = t.transform.position, size = td.size;
            float minE = MinElevation();
            for (int z = 0; z < ar; z++)
                for (int x = 0; x < ar; x++)
                {
                    float nx = (float)x / (ar - 1), nz = (float)z / (ar - 1);
                    float slope = td.GetSteepness(nx, nz);
                    float elev = td.GetInterpolatedHeight(nx, nz) + minE;
                    float wx = tp.x + nx * size.x, wz = tp.z + nz * size.z;
                    float snowLine = 3500f + (Mathf.PerlinNoise(wx / 700f, wz / 700f) - 0.5f) * 500f;
                    float snow = Smooth(snowLine - 150f, snowLine + 150f, elev) * (1f - Smooth(48f, 60f, slope));
                    float rock = Mathf.Max(Smooth(32f, 44f, slope), Smooth(2900f, 3400f, elev)) * (1 - snow);
                    float forest = ForestMask(wx, wz, elev, slope) * (1 - rock - snow);
                    float grass = Mathf.Max(0f, 1f - rock - forest - snow);
                    a[z, x, 0] = grass; a[z, x, 1] = forest; a[z, x, 2] = rock; a[z, x, 3] = snow;
                }
            td.SetAlphamaps(0, 0, a);
        }

        static float MinElevation()
        {
            var r = File.ReadAllText(Path.Combine(MapDir, "height_range.txt")).Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return float.Parse(r[0], System.Globalization.CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ trees
        // Twig cut-outs in fir_twig_rgba.png (u0, v0, u1, v1); each twig grows from the bottom edge up.
        static readonly Rect[] Twigs =
        {
            Rect.MinMaxRect(0.30f, 0.225f, 0.64f, 0.55f),
            Rect.MinMaxRect(0.64f, 0.175f, 0.96f, 0.54f),
            Rect.MinMaxRect(0.655f, 0.63f, 0.94f, 0.96f),
            Rect.MinMaxRect(0.19f, 0.69f, 0.425f, 0.95f),
        };

        struct TreeShape { public string name; public float height, crownStart, maxBranch, trunkR, droop; public int whorls, perWhorl; }

        static GameObject[] CreateTreePrefabs(Mats m)
        {
            var shapes = new[]
            {
                new TreeShape { name = "Deodar",   height = 26f, crownStart = 0.18f, maxBranch = 5.2f, trunkR = 0.45f, droop = 18f, whorls = 15, perWhorl = 6 },
                new TreeShape { name = "ChirPine", height = 20f, crownStart = 0.45f, maxBranch = 4.2f, trunkR = 0.35f, droop = 4f,  whorls = 10, perWhorl = 6 },
                new TreeShape { name = "YoungFir", height = 9f,  crownStart = 0.08f, maxBranch = 2.4f, trunkR = 0.16f, droop = 12f, whorls = 9,  perWhorl = 5 },
            };
            var prefabs = new List<GameObject>();
            EnsureFolder(Gen + "/Trees");
            foreach (var s in shapes)
            {
                var lod0 = TreeMesh(s, false); AssetDatabase.CreateAsset(lod0, $"{Gen}/Trees/{s.name}_LOD0.asset");
                var lod1 = TreeMesh(s, true); AssetDatabase.CreateAsset(lod1, $"{Gen}/Trees/{s.name}_LOD1.asset");

                var root = new GameObject(s.name);
                var r0 = Part(root, "LOD0", lod0, new[] { m.bark, m.needles });
                var r1 = Part(root, "LOD1", lod1, new[] { m.bark, m.needlesFar });
                r1.shadowCastingMode = ShadowCastingMode.On;
                var lg = root.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.06f, new Renderer[] { r0 }), new LOD(0.0015f, new Renderer[] { r1 }) });
                lg.fadeMode = LODFadeMode.None;
                string path = $"{Gen}/Trees/{s.name}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);
                prefabs.Add(prefab);
            }
            return prefabs.ToArray();
        }

        static MeshRenderer Part(GameObject root, string name, Mesh mesh, Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            return r;
        }

        static Mesh TreeMesh(TreeShape s, bool far)
        {
            var rnd = new System.Random(s.name.GetHashCode() ^ (far ? 77 : 13));
            var v = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>();
            var trunkT = new List<int>(); var leafT = new List<int>();

            // tapered trunk
            int sides = far ? 5 : 8;
            int rings = 2;
            for (int r = 0; r <= rings; r++)
            {
                float y = s.height * 0.92f * r / rings;
                float rad = Mathf.Lerp(s.trunkR, s.trunkR * 0.12f, (float)r / rings);
                for (int i = 0; i <= sides; i++)
                {
                    float ang = i * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                    v.Add(d * rad + Vector3.up * y); nrm.Add(d); uv.Add(new Vector2((float)i / sides, y / 2f));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a = r * (sides + 1) + i, b = a + sides + 1;
                    trunkT.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }

            int whorls = far ? Mathf.Max(4, s.whorls / 3) : s.whorls;
            int per = far ? 4 : s.perWhorl;
            float golden = 137.5f * Mathf.Deg2Rad;
            int k = 0;
            for (int w = 0; w < whorls; w++)
            {
                float t = (w + 0.5f) / whorls;                     // 0 = bottom of crown, 1 = top
                float y = Mathf.Lerp(s.height * s.crownStart, s.height * 0.97f, t);
                float len = Mathf.Lerp(s.maxBranch, s.maxBranch * 0.15f, Mathf.Pow(t, 0.85f)) * (far ? 1.25f : 1f);
                for (int b = 0; b < per; b++, k++)
                {
                    float ang = k * golden + (float)rnd.NextDouble() * 0.4f;
                    var dir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                    float droop = (s.droop + (float)rnd.NextDouble() * 10f) * Mathf.Deg2Rad;
                    var along = (dir * Mathf.Cos(droop) - Vector3.up * Mathf.Sin(droop)).normalized;
                    var side = Vector3.Cross(Vector3.up, dir).normalized;
                    var up2 = Vector3.Cross(along, side).normalized;
                    float l = len * (0.85f + (float)rnd.NextDouble() * 0.3f);
                    float wdt = l * 0.85f;
                    var basePt = Vector3.up * y;
                    var tw = Twigs[rnd.Next(Twigs.Length)];
                    Card(v, nrm, uv, leafT, basePt, along, side, l, wdt, tw, y, s.height);
                    if (!far) Card(v, nrm, uv, leafT, basePt, along, (side * 0.35f + up2).normalized, l, wdt * 0.8f, tw, y, s.height);
                }
            }
            // leader at the very top
            Card(v, nrm, uv, leafT, Vector3.up * s.height * 0.9f, Vector3.up, Vector3.right, s.height * 0.12f, s.maxBranch * 0.35f, Twigs[0], s.height, s.height);
            Card(v, nrm, uv, leafT, Vector3.up * s.height * 0.9f, Vector3.up, Vector3.forward, s.height * 0.12f, s.maxBranch * 0.35f, Twigs[0], s.height, s.height);

            var mesh = new Mesh { name = s.name + (far ? "_LOD1" : "_LOD0") };
            mesh.SetVertices(v); mesh.SetNormals(nrm); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(trunkT, 0);
            mesh.SetTriangles(leafT, 1);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        static void Card(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 basePt, Vector3 along, Vector3 side, float len, float width, Rect r, float y, float h)
        {
            int i = v.Count;
            Vector3 hw = side * width * 0.5f, tip = basePt + along * len;
            v.Add(basePt - hw); v.Add(basePt + hw); v.Add(tip + hw); v.Add(tip - hw);
            uv.Add(new Vector2(r.xMin, r.yMin)); uv.Add(new Vector2(r.xMax, r.yMin)); uv.Add(new Vector2(r.xMax, r.yMax)); uv.Add(new Vector2(r.xMin, r.yMax));
            // soft "canopy" normals: outward from the crown axis and a bit up, so the tree shades like a volume
            Vector3 centre = Vector3.up * Mathf.Lerp(y, h * 0.55f, 0.5f);
            for (int q = i; q < i + 4; q++) n.Add(((v[q] - centre).normalized + Vector3.up * 0.35f).normalized);
            tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        struct TreeRec { public float x, z, rot, scale; public int proto; }

        static void PlantTrees(Terrain t, GameObject[] prefabs, bool[,] keepOut, float spacing, int seed, List<TreeRec> output, Terrain excludeOver = null)
        {
            var td = t.terrainData;
            td.treePrototypes = new TreePrototype[0];   // drawn by ForestRenderer, not by the terrain
            var rnd = new System.Random(seed);
            Vector3 tp = t.transform.position, size = td.size;
            float minE = MinElevation();
            Rect mainRect = excludeOver ? new Rect(excludeOver.transform.position.x, excludeOver.transform.position.z, excludeOver.terrainData.size.x, excludeOver.terrainData.size.z) : default;
            int planted = 0;
            for (float z = spacing * 0.5f; z < size.z; z += spacing)
                for (float x = spacing * 0.5f; x < size.x; x += spacing)
                {
                    float px = x + ((float)rnd.NextDouble() - 0.5f) * spacing * 0.9f;
                    float pz = z + ((float)rnd.NextDouble() - 0.5f) * spacing * 0.9f;
                    float nx = px / size.x, nz = pz / size.z;
                    if (nx <= 0 || nz <= 0 || nx >= 1 || nz >= 1) continue;
                    float wx = tp.x + px, wz = tp.z + pz;
                    if (excludeOver)
                    {
                        if (mainRect.Contains(new Vector2(wx, wz))) continue;
                        // scenery trees only matter within tree draw distance of the drivable area
                        float dx = Mathf.Max(mainRect.xMin - wx, 0, wx - mainRect.xMax), dz = Mathf.Max(mainRect.yMin - wz, 0, wz - mainRect.yMax);
                        if (dx * dx + dz * dz > 2500f * 2500f) continue;
                    }
                    if (keepOut != null)
                    {
                        int gx = (int)(px / 4f), gz = (int)(pz / 4f);
                        if (gz < keepOut.GetLength(0) && gx < keepOut.GetLength(1) && keepOut[gz, gx]) continue;
                    }
                    float slope = td.GetSteepness(nx, nz);
                    if (slope > 42f) continue;
                    float elev = td.GetInterpolatedHeight(nx, nz) + minE;
                    if (elev > 3300f) continue;
                    float forest = ForestMask(wx, wz, elev, slope);
                    float p = forest * 0.9f + 0.025f;              // a few lone trees in fields too
                    if (rnd.NextDouble() > p) continue;

                    // chir pine low down, deodar higher up, young firs everywhere
                    int kind;
                    double r = rnd.NextDouble();
                    if (r < 0.22) kind = 2;
                    else kind = elev < 1100f ? (rnd.NextDouble() < 0.75 ? 1 : 0) : (rnd.NextDouble() < 0.8 ? 0 : 1);
                    float sc = 0.7f + (float)rnd.NextDouble() * 0.55f;
                    output.Add(new TreeRec { x = wx, z = wz, proto = kind, scale = sc, rot = (float)(rnd.NextDouble() * 360.0) });
                    planted++;
                }
            td.SetTreeInstances(new TreeInstance[0], false);
            Debug.Log($"[KangraWorld] {t.name}: {planted:N0} trees (ForestRenderer)");
        }

        /// <summary>
        /// Writes the planted trees as chunked binary data and adds a ForestRenderer (GPU instancing,
        /// distance LOD/density). Format: "TSRF", version, chunkSize, originX, originZ, cols, rows,
        /// then per chunk [ushort count, short minY, short maxY], then 7-byte records
        /// [ushort x, ushort z (0..65535 over the chunk), byte rot, byte scale, byte proto], shuffled per chunk.
        /// </summary>
        static void SetupForest(List<TreeRec> trees, GameObject[] prefabs, Terrain main, Terrain back)
        {
            const float chunk = 250f;
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var t in trees) { minX = Mathf.Min(minX, t.x); minZ = Mathf.Min(minZ, t.z); maxX = Mathf.Max(maxX, t.x); maxZ = Mathf.Max(maxZ, t.z); }
            minX = Mathf.Floor(minX / chunk) * chunk; minZ = Mathf.Floor(minZ / chunk) * chunk;
            int cols = Mathf.FloorToInt((maxX - minX) / chunk) + 1, rows = Mathf.FloorToInt((maxZ - minZ) / chunk) + 1;
            var buckets = new List<TreeRec>[cols * rows];
            foreach (var t in trees)
            {
                int c = Mathf.Clamp(Mathf.FloorToInt((t.x - minX) / chunk), 0, cols - 1), r = Mathf.Clamp(Mathf.FloorToInt((t.z - minZ) / chunk), 0, rows - 1);
                (buckets[r * cols + c] ??= new List<TreeRec>()).Add(t);
            }
            var rnd = new System.Random(42);
            string path = Gen + "/forest.bytes";
            using (var bw = new BinaryWriter(File.Create(path)))
            {
                bw.Write(0x46525354); bw.Write(1); bw.Write(chunk); bw.Write(minX); bw.Write(minZ); bw.Write(cols); bw.Write(rows);
                for (int i = 0; i < buckets.Length; i++)
                {
                    var b = buckets[i];
                    int n = b == null ? 0 : Mathf.Min(b.Count, 65535);
                    float lo = 0f, hi = 0f;
                    if (n > 0)
                    {
                        lo = float.MaxValue; hi = float.MinValue;
                        for (int k = 0; k < n; k++)
                        {
                            var t = b[k]; var tt = (main.terrainData.size.x > 0 && Inside(main, t.x, t.z)) ? main : back;
                            float y = tt.SampleHeight(new Vector3(t.x, 0, t.z)) + tt.transform.position.y;
                            lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                        }
                        // shuffle so that drawing the first N trees thins the chunk evenly
                        for (int k = n - 1; k > 0; k--) { int j = rnd.Next(k + 1); (b[k], b[j]) = (b[j], b[k]); }
                    }
                    bw.Write((ushort)n); bw.Write((short)Mathf.FloorToInt(lo)); bw.Write((short)Mathf.CeilToInt(hi));
                }
                for (int i = 0; i < buckets.Length; i++)
                {
                    var b = buckets[i]; if (b == null) continue;
                    int c = i % cols, r = i / cols;
                    for (int k = 0; k < Mathf.Min(b.Count, 65535); k++)
                    {
                        var t = b[k];
                        bw.Write((ushort)Mathf.Clamp(Mathf.RoundToInt((t.x - (minX + c * chunk)) / chunk * 65535f), 0, 65535));
                        bw.Write((ushort)Mathf.Clamp(Mathf.RoundToInt((t.z - (minZ + r * chunk)) / chunk * 65535f), 0, 65535));
                        bw.Write((byte)Mathf.Clamp(Mathf.RoundToInt(t.rot / 360f * 255f), 0, 255));
                        bw.Write((byte)Mathf.Clamp(Mathf.RoundToInt((t.scale - 0.6f) / 0.8f * 255f), 0, 255));
                        bw.Write((byte)t.proto);
                    }
                }
            }
            AssetDatabase.ImportAsset(path);

            var go = new GameObject("Forest");
            var fr = go.AddComponent<ForestRenderer>();
            fr.data = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            fr.terrains = new[] { main, back };
            fr.prototypes = new ForestRenderer.Proto[prefabs.Length];
            for (int i = 0; i < prefabs.Length; i++)
            {
                var lod0 = prefabs[i].transform.Find("LOD0").GetComponent<MeshRenderer>();
                var lod1 = prefabs[i].transform.Find("LOD1").GetComponent<MeshRenderer>();
                foreach (var m in lod0.sharedMaterials) { m.enableInstancing = true; EditorUtility.SetDirty(m); }
                foreach (var m in lod1.sharedMaterials) { m.enableInstancing = true; EditorUtility.SetDirty(m); }
                fr.prototypes[i] = new ForestRenderer.Proto
                {
                    name = prefabs[i].name,
                    lod0 = lod0.GetComponent<MeshFilter>().sharedMesh, mats0 = lod0.sharedMaterials,
                    lod1 = lod1.GetComponent<MeshFilter>().sharedMesh, mats1 = lod1.sharedMaterials,
                };
            }
            var ds = go.AddComponent<DataSource>();
            ds.dataClass = DataClass.Approximation;
            ds.note = "Procedural conifer forest. Placement follows real elevation and slope (Copernicus DEM) but individual trees are not real data.";
            Debug.Log($"[KangraWorld] Forest: {trees.Count:N0} trees in {cols}×{rows} chunks of {chunk} m, {new FileInfo(path).Length / (1024 * 1024f):0.0} MB");
        }

        static bool Inside(Terrain t, float x, float z)
        {
            var p = t.transform.position; var s = t.terrainData.size;
            return x >= p.x && z >= p.z && x <= p.x + s.x && z <= p.z + s.z;
        }

        // ------------------------------------------------------------------ lighting
        static void SetupLighting(Mats m)
        {
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2.2f;
            sun.color = new Color(1f, 0.95f, 0.87f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sunGo.transform.rotation = Quaternion.Euler(38f, 150f, 0f);
            RenderSettings.sun = sun;

            var hdri = AssetDatabase.LoadAssetAtPath<Texture>(Art + "/Sky/kloofendal_48d_partly_cloudy_puresky_2k.hdr");
            var sky = new Material(Shader.Find("Skybox/Panoramic"));
            sky.SetTexture("_MainTex", hdri);
            sky.SetFloat("_Exposure", 1.0f);
            sky.SetFloat("_Rotation", 40f);
            AssetDatabase.CreateAsset(sky, Gen + "/M_Sky.mat");
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;

            // Himalayan valley haze
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.00011f;
            RenderSettings.fogColor = new Color(0.68f, 0.76f, 0.86f);

            // post-processing
            string ppPath = Gen + "/PP_Kangra.asset";
            AssetDatabase.DeleteAsset(ppPath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ppPath);
            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(0.25f); bloom.threshold.Override(1.1f); bloom.scatter.Override(0.6f);
            var col = profile.Add<ColorAdjustments>(true); col.postExposure.Override(0.25f); col.contrast.Override(12f); col.saturation.Override(8f);
            var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(4f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.18f); vig.smoothness.Override(0.5f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            var vol = new GameObject("PostProcessing").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        static void BakeEnvironment()
        {
            var ls = new LightingSettings { bakedGI = false, realtimeGI = false };
            string path = Gen + "/Lighting_Kangra.lighting";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(ls, path);
            Lightmapping.lightingSettings = ls;
            if (!Lightmapping.Bake()) Debug.LogWarning("[KangraWorld] Environment lighting bake did not complete.");
        }

        // ------------------------------------------------------------------ bus
        static void PlaceBusAndCamera()
        {
            var gm = new GameObject("GameManager");
            gm.AddComponent<GameManager>().locationId = "hp_kangra";
            gm.AddComponent<BusInput>();

            Vector3 pos; Quaternion rot;
            var route = Object.FindFirstObjectByType<RoutePath>();
            if (route)
            {
                route.Build();
                // inside the start station, on its real access road (DERIVED spawn: OSM has no bay detail)
                route.Sample(Mathf.Min(16f, route.Length * 0.5f), 0f, out pos, out var fwd);
                fwd.y = 0;
                rot = Quaternion.LookRotation(fwd.normalized);
                pos += Vector3.up * 1.3f;
            }
            else
            {
                Debug.LogWarning("[KangraWorld] No route; placing bus at Dharamshala.");
                var t = Terrain.activeTerrain;
                pos = new Vector3(X(76.3234), 0, Z(32.2190));
                pos.y = t.SampleHeight(pos) + t.transform.position.y + 2f;
                rot = Quaternion.identity;
            }
            var bus = TestSceneBuilder.CreateBus(pos, rot, out var cabin);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 15000f;
            cam.nearClipPlane = 0.3f;
            camGo.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            camGo.transform.position = pos - rot * Vector3.forward * 15f + Vector3.up * 5f;
            var bc = camGo.AddComponent<BusCamera>();
            bc.bus = bus.transform;
            bc.cabinAnchor = cabin;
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
    }
}
