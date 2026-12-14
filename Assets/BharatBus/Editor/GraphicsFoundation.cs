using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Milestone 1 of the photorealism roadmap: upgrades the EXISTING Kangra world's materials, glass and
    /// atmosphere in place (no map regeneration, no new geometry). Safe to run repeatedly.
    ///   - terrain layers: constant smoothness (fixes the "frosted/snow" glossy ground) + PBR mask maps
    ///   - world Lit materials: metallic/smoothness + occlusion from the CC0 ARM textures already in the project
    ///   - building facades: normal map + gloss mask (glass reflects the sky, plaster stays matte)
    ///   - bus glass: single-sided outside, separate no-reflection inner glass for the cabin view
    ///   - post-processing re-grade toward neutral (less contrast/saturation, no exposure push)
    ///   - baked reflection probes at the two real bus stations
    /// Masks come from Tools/Art/make_pbr_masks.py.
    /// </summary>
    public static class GraphicsFoundation
    {
        const string Tex = "Assets/BharatBus/Art/Textures/";
        const string Bld = "Assets/BharatBus/Art/Buildings/";
        const string Gen = "Assets/BharatBus/Generated/World/";
        const string BusMats = "Assets/BharatBus/Art/Bus/Materials/";

        [MenuItem("Bharat Bus/Graphics/Apply Graphics Foundation", priority = 60)]
        public static void Menu()
        {
            string log = Apply(true);
            EditorUtility.DisplayDialog("Graphics Foundation", log, "OK");
        }

        public static string Apply(bool bakeProbes)
        {
            var log = new StringBuilder();
            ImportMasks(log);
            TerrainLayers(log);
            TerrainMaterials(log);
            WorldMaterials(log);
            Facade(log);
            BusGlass(log);
            Atmosphere(log);
            if (bakeProbes) ReflectionProbes(log);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[Graphics] " + log);
            return log.ToString();
        }

        // ------------------------------------------------------------------ textures
        static void ImportMasks(StringBuilder log)
        {
            int n = 0;
            foreach (var p in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/BharatBus/Art" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                bool mask = p.Contains("_mask"), normal = p.EndsWith("facade_atlas_normal.png");
                if (!mask && !normal) continue;
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType == type && !ti.sRGBTexture && ti.maxTextureSize == 2048 && ti.mipmapEnabled) continue;
                ti.textureType = type; ti.sRGBTexture = false; ti.mipmapEnabled = true;
                ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false;
                ti.maxTextureSize = 2048; ti.anisoLevel = 4; ti.wrapMode = TextureWrapMode.Repeat;
                ti.SaveAndReimport(); n++;
            }
            log.AppendLine($"Mask/normal textures imported as linear data: {n} updated");
        }

        static Texture2D T(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        // ------------------------------------------------------------------ terrain
        // smoothness: constant fallback (Low/Medium phones) and the mask-map scale (High/Ultra)
        static readonly Dictionary<string, (string mask, float smooth, float maskScale)> Layers = new()
        {
            { "TL_Grass",       ("leafy_grass_mask_2k.png",      0.10f, 0.45f) },
            { "TL_ForestFloor", ("forest_ground_04_mask_2k.png", 0.07f, 0.8f) },
            { "TL_FarForest",   ("forest_ground_04_mask_2k.png", 0.05f, 0.6f) },
            { "TL_Rock",        ("aerial_rocks_02_mask_2k.png",  0.14f, 0.9f) },
            { "TL_Gravel",      ("gravel_mask_2k.png",           0.07f, 1f) },
            { "TL_Snow",        (null,                           0.32f, 1f) },
        };

        static void TerrainLayers(StringBuilder log)
        {
            int n = 0;
            foreach (var p in AssetDatabase.FindAssets("t:TerrainLayer").Select(AssetDatabase.GUIDToAssetPath))
            {
                var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(p);
                if (!Layers.TryGetValue(l.name, out var cfg)) continue;
                // Unity 6 default reads smoothness from the albedo alpha. These albedos have no alpha (1.0 once
                // compressed), which made every hillside mirror-glossy.
                l.smoothnessSource = TerrainLayerSmoothnessSource.Constant;
                l.smoothness = cfg.smooth;
                l.metallic = 0f;
                if (cfg.mask != null)
                {
                    l.maskMapTexture = T(Tex + cfg.mask);
                    l.maskMapRemapMin = new Vector4(0, 0, 0, 0);
                    l.maskMapRemapMax = new Vector4(0, 1, 1, cfg.maskScale);   // no metal; AO; height; scaled smoothness
                }
                EditorUtility.SetDirty(l); n++;
            }
            log.AppendLine($"Terrain layers: {n} switched to constant smoothness (was albedo alpha = 1.0, i.e. mirror-glossy) + mask maps");
        }

        /// <summary>Two terrain materials per terrain: full (mask maps, High/Ultra) and lite (constant smoothness,
        /// Low/Medium). Both are referenced by the scene so both shader variants ship in the APK.</summary>
        static void TerrainMaterials(StringBuilder log)
        {
            var mq = Object.FindFirstObjectByType<MobileQuality>();
            var lite = new List<Material>();
            var full = new List<Terrain>();
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
            {
                var m = t.materialTemplate;
                if (!m) continue;
                m.EnableKeyword("_MASKMAP");
                m.SetFloat("_EnableHeightBlend", 0f);
                m.DisableKeyword("_TERRAIN_BLEND_HEIGHT");
                EditorUtility.SetDirty(m);
                string litePath = Gen + m.name + "_Lite.mat";
                var l = AssetDatabase.LoadAssetAtPath<Material>(litePath);
                if (!l) { l = new Material(m); AssetDatabase.CreateAsset(l, litePath); }
                else l.CopyPropertiesFromMaterial(m);
                l.DisableKeyword("_MASKMAP");
                EditorUtility.SetDirty(l);
                full.Add(t); lite.Add(l);
            }
            if (mq)
            {
                mq.terrains = full.ToArray();
                mq.terrainFull = full.Select(t => t.materialTemplate).ToArray();
                mq.terrainLite = lite.ToArray();
                EditorUtility.SetDirty(mq);
            }
            log.AppendLine($"Terrain materials: {full.Count} full (mask maps) + {lite.Count} lite variants wired to MobileQuality");
        }

        // ------------------------------------------------------------------ Lit materials
        static void Pbr(Material m, Texture2D mask, float smoothScale, float aoStrength)
        {
            if (!m || !mask) return;
            m.SetTexture("_MetallicGlossMap", mask);
            m.SetTexture("_OcclusionMap", mask);              // URP reads occlusion from G
            m.SetFloat("_Smoothness", smoothScale);           // multiplies the map's alpha
            m.SetFloat("_SmoothnessTextureChannel", 0f);      // metallic map alpha
            m.SetFloat("_OcclusionStrength", aoStrength);
            m.SetFloat("_Metallic", 1f);                      // ignored when a metallic map is set
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.EnableKeyword("_OCCLUSIONMAP");
            m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(m);
        }

        static Material M(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

        static void WorldMaterials(StringBuilder log)
        {
            var asphalt = T(Tex + "asphalt_02_mask_2k.png");
            Pbr(M(Gen + "M_Road.mat"), asphalt, 0.9f, 0.7f);
            Pbr(M("Assets/BharatBus/Art/Road/Materials/M_RoadConcrete.mat"), asphalt, 0.6f, 0.5f);
            Pbr(M("Assets/BharatBus/Art/Road/Materials/M_RoadShoulder.mat"), T(Tex + "gravel_mask_2k.png"), 1f, 0.8f);
            Pbr(M(Gen + "M_Wall.mat"), T(Tex + "painted_plaster_wall_mask_2k.png"), 1f, 0.6f);
            Pbr(M(Gen + "M_Roof.mat"), T(Tex + "worn_corrugated_iron_mask_2k.png"), 0.9f, 0.7f);
            log.AppendLine("World materials: road, concrete, shoulder, wall, roof now use PBR smoothness + AO from ARM maps");
        }

        static void Facade(StringBuilder log)
        {
            var m = M(Bld + "Materials/M_BuildingFacade.mat");
            if (!m) { log.AppendLine("Facade material missing"); return; }
            Pbr(m, T(Bld + "facade_atlas_mask.png"), 1f, 0.8f);
            m.SetTexture("_BumpMap", T(Bld + "facade_atlas_normal.png"));
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            log.AppendLine("Building facades: normal map + gloss mask (glass reflective, plaster matte, shutters semi-metallic)");
        }

        // ------------------------------------------------------------------ bus glass
        static Material InnerGlass(Material outer, string name, float alpha)
        {
            string p = BusMats + name + ".mat";
            var m = M(p);
            if (!m) { m = new Material(outer); AssetDatabase.CreateAsset(m, p); }
            else m.CopyPropertiesFromMaterial(outer);
            var c = outer.GetColor("_BaseColor"); c.a = alpha;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Cull", (float)CullMode.Front);              // faces seen from inside the cabin
            m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            // Plain alpha blending. URP's default "Preserve Specular" (premultiplied, SrcBlend One) does not scale the
            // lit colour by alpha, so a 6 % pane lit from behind still washed the whole cabin view out.
            m.SetFloat("_BlendModePreserveSpecular", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = outer.renderQueue;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void BusGlass(StringBuilder log)
        {
            var glass = M(BusMats + "HRTC_Glass.mat");
            var wind = M(BusMats + "HRTC_Windscreen.mat");
            if (!glass || !wind) { log.AppendLine("Bus glass materials missing"); return; }
            foreach (var m in new[] { glass, wind })
            {
                // Was double-sided: from inside the cabin the back faces kept outward normals, got full grazing
                // Fresnel and mirrored the sky over the whole windscreen (the milky cabin view).
                m.SetFloat("_Cull", (float)CullMode.Back);
                m.SetFloat("_Smoothness", 0.94f);
                EditorUtility.SetDirty(m);
            }
            glass.SetColor("_BaseColor", new Color(0.02f, 0.025f, 0.03f, 0.82f));   // B4: deep smoked coach side glass (outside view only)
            wind.SetColor("_BaseColor", new Color(0.04f, 0.055f, 0.065f, 0.45f));   // B4.1: outside view only (inner windscreen keeps the cabin view clear)
            var gIn = InnerGlass(glass, "HRTC_Glass_Inner", 0.42f);
            var wIn = InnerGlass(wind, "HRTC_Windscreen_Inner", 0.06f);
            var cam = Object.FindFirstObjectByType<BusCamera>();
            if (cam)
            {
                cam.glassOutside = glass; cam.glassInside = gIn;
                cam.windscreenOutside = wind; cam.windscreenInside = wIn;
                EditorUtility.SetDirty(cam);
            }
            log.AppendLine("Bus glass: single-sided reflective outside; no-reflection inner glass swapped in for the cabin camera");
        }

        // ------------------------------------------------------------------ atmosphere
        static void Atmosphere(StringBuilder log)
        {
            var vol = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.isGlobal);
            var p = vol ? vol.sharedProfile : null;
            if (p)
            {
                if (p.TryGet(out ColorAdjustments ca)) { ca.postExposure.Override(0f); ca.contrast.Override(6f); ca.saturation.Override(-4f); }
                if (p.TryGet(out WhiteBalance wb)) { wb.temperature.Override(2f); }
                if (p.TryGet(out Vignette vg)) { vg.intensity.Override(0.12f); }
                if (p.TryGet(out Bloom bl)) { bl.intensity.Override(0.15f); bl.threshold.Override(1.2f); }
                EditorUtility.SetDirty(p);
            }
            // valley haze: slightly warmer/greyer than pure sky blue (dust + humidity in the Kangra valley)
            RenderSettings.fogColor = new Color(0.70f, 0.75f, 0.80f);
            RenderSettings.fogDensity = 0.00012f;
            log.AppendLine("Post-processing: exposure +0.25→0, contrast 12→6, saturation +8→-4, bloom 0.25→0.15, vignette 0.18→0.12; valley haze colour neutralised");
        }

        static void ReflectionProbes(StringBuilder log)
        {
            var root = GameObject.Find("ReflectionProbes"); if (!root) root = new GameObject("ReflectionProbes");
            int n = 0;
            foreach (var st in Object.FindObjectsByType<BusStationInfo>(FindObjectsSortMode.None))
            {
                string name = "RP_" + st.name.Replace(" ", "_");
                var t = root.transform.Find(name);
                var go = t ? t.gameObject : new GameObject(name);
                go.transform.SetParent(root.transform, true);
                Vector3 pos = st.transform.position;
                if (Physics.Raycast(pos + Vector3.up * 200f, Vector3.down, out var hit, 400f, 1, QueryTriggerInteraction.Ignore)) pos = hit.point;
                go.transform.position = pos + Vector3.up * 6f;
                var rp = go.GetComponent<ReflectionProbe>();
                if (!rp) rp = go.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Baked;          // bake first, then reference the .exr as a Custom probe
                rp.resolution = 128;
                rp.hdr = true;
                rp.size = new Vector3(160f, 60f, 160f);
                rp.blendDistance = 20f;
                rp.boxProjection = false;
                rp.importance = 1;
                rp.farClipPlane = 1500f;
                rp.shadowDistance = 0f;
                string path = Gen + name + ".exr";
                if (Lightmapping.BakeReflectionProbe(rp, path)) n++;
                // Custom mode keeps the cubemap reference in the scene itself (Baked mode stores it in lighting
                // data, which this project does not bake).
                rp.mode = ReflectionProbeMode.Custom;
                rp.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            }
            log.AppendLine($"Reflection probes: {n} baked at the real bus stations (128 px HDR, outside them the sky is used)");
        }
    }
}
