// Graphics inventory of the build scene (Edit Mode, read-only). Phase 1 of Docs/GRAPHICS_ROADMAP.md.
//   unity command script run --file Tools/Audit/GraphicsAudit.cs --entry GraphicsAudit.Run --args '["<out.txt>"]' --timeout 600
// Reports what is configured and what ships; changes nothing. Numbers are observations, not verdicts.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class GraphicsAudit
{
    static StringBuilder sb;
    static void L(string s = "") => sb.AppendLine(s);
    static string MB(long b) => (b / 1048576.0).ToString("0.0") + " MB";

    public static string Run(string outPath)
    {
        sb = new StringBuilder();
        L($"# Graphics audit {DateTime.Now:yyyy-MM-dd HH:mm}  Unity {Application.unityVersion}");
        Pipeline(); Player(); Scene(); BuildAssets();
        File.WriteAllText(outPath, sb.ToString());
        return $"wrote {outPath} ({sb.Length / 1024} KB)";
    }

    // ---------------- render pipeline per quality level
    static void Pipeline()
    {
        L("\n## Render pipeline");
        L($"default RP: {Name(GraphicsSettings.defaultRenderPipeline)}  colour space {PlayerSettings.colorSpace}");
        var names = QualitySettings.names;
        int cur = QualitySettings.GetQualityLevel();
        for (int i = 0; i < names.Length; i++)
        {
            var rp = QualitySettings.GetRenderPipelineAssetAt(i) ?? GraphicsSettings.defaultRenderPipeline;
            L($"quality[{i}] '{names[i]}'{(i == cur ? " (current)" : "")}: RP {Name(rp)}");
        }
        var seen = new HashSet<UnityEngine.Object>();
        foreach (var rpa in Enumerable.Range(0, names.Length).Select(i => QualitySettings.GetRenderPipelineAssetAt(i)).Append(GraphicsSettings.defaultRenderPipeline))
        {
            if (!(rpa is UniversalRenderPipelineAsset u) || !seen.Add(u)) continue;
            L($"\n### URP asset {u.name} ({AssetDatabase.GetAssetPath(u)})");
            L($"renderScale {u.renderScale}  upscaling {u.upscalingFilter}  MSAA {u.msaaSampleCount}  HDR {u.supportsHDR}  SRP Batcher {u.useSRPBatcher}  dynamicBatching {u.supportsDynamicBatching}");
            L($"depthTexture {u.supportsCameraDepthTexture}  opaqueTexture {u.supportsCameraOpaqueTexture}  colorGrading {u.colorGradingMode} LUT {u.colorGradingLutSize}");
            L($"main light shadows {u.supportsMainLightShadows} res {u.mainLightShadowmapResolution}  distance {u.shadowDistance} m  cascades {u.shadowCascadeCount}  soft {u.supportsSoftShadows}");
            L($"additional lights {u.additionalLightsRenderingMode} max {u.maxAdditionalLightsCount} shadows {u.supportsAdditionalLightShadows}");
            var so = new SerializedObject(u);
            var list = so.FindProperty("m_RendererDataList");
            for (int k = 0; list != null && k < list.arraySize; k++)
            {
                var rd = list.GetArrayElementAtIndex(k).objectReferenceValue as ScriptableRendererData;
                if (!rd) continue;
                string mode = rd is UniversalRendererData urd ? urd.renderingMode.ToString() + $" depthPriming {urd.depthPrimingMode}" : rd.GetType().Name;
                L($"renderer[{k}] {rd.name}: {mode}; features: {string.Join(", ", rd.rendererFeatures.Where(f => f).Select(f => f.name + (f.isActive ? "" : " (off)")))}");
            }
        }
        L($"\nQuality: lodBias {QualitySettings.lodBias}  maxLOD {QualitySettings.maximumLODLevel}  aniso {QualitySettings.anisotropicFiltering}  mipLimit {QualitySettings.globalTextureMipmapLimit}  vSync {QualitySettings.vSyncCount}  streamingMips {QualitySettings.streamingMipmapsActive}");
        var vols = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var v in vols)
            L($"Volume '{v.name}' global {v.isGlobal} weight {v.weight}: {(v.sharedProfile ? string.Join(", ", v.sharedProfile.components.Select(c => c.GetType().Name + (c.active ? "" : "(off)"))) : "no profile")}");
    }

    // ---------------- Android player settings
    static void Player()
    {
        L("\n## Android player");
        L($"graphics APIs {string.Join(", ", PlayerSettings.GetGraphicsAPIs(BuildTarget.Android))}  MT rendering {PlayerSettings.GetMobileMTRendering(UnityEditor.Build.NamedBuildTarget.Android)}  GPU skinning {PlayerSettings.gpuSkinning}");
        L($"backend {PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android)}  arch {PlayerSettings.Android.targetArchitectures}  minSdk {PlayerSettings.Android.minSdkVersion}  targetSdk {PlayerSettings.Android.targetSdkVersion}");
        L($"texture compression (build subtarget) {EditorUserBuildSettings.androidBuildSubtarget}  stripping {PlayerSettings.GetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Android)}  splash {PlayerSettings.SplashScreen.show}");
        L($"static batching / dynamic batching: see PlayerSettings (internal); SRP Batcher per URP asset above");
    }

    // ---------------- scene inventory
    static void Scene()
    {
        L("\n## Scene inventory (build scene, Edit Mode)");
        var rends = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var cats = new Dictionary<string, (int n, long tris, int casters, int stat)>();
        var mats = new HashSet<Material>(); var shaderUse = new Dictionary<string, int>(); int instancing = 0;
        foreach (var r in rends)
        {
            string cat = Category(r.transform);
            long tris = 0;
            if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh) for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) tris += mf.sharedMesh.GetIndexCount(s) / 3;
            else if (r is SkinnedMeshRenderer sk && sk.sharedMesh) tris = sk.sharedMesh.triangles.Length / 3;
            cats.TryGetValue(cat, out var c);
            bool st = GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic);
            cats[cat] = (c.n + 1, c.tris + tris, c.casters + (r.shadowCastingMode != ShadowCastingMode.Off ? 1 : 0), c.stat + (st ? 1 : 0));
            foreach (var m in r.sharedMaterials) if (m && mats.Add(m)) { var sn = m.shader ? m.shader.name : "null"; shaderUse[sn] = shaderUse.TryGetValue(sn, out var k) ? k + 1 : 1; if (m.enableInstancing) instancing++; }
        }
        L("| category | renderers | triangles (all LODs) | shadow casters | batching-static |");
        L("|---|---|---|---|---|");
        foreach (var kv in cats.OrderByDescending(k => k.Value.tris)) L($"| {kv.Key} | {kv.Value.n} | {kv.Value.tris:N0} | {kv.Value.casters} | {kv.Value.stat} |");
        L($"\nunique materials {mats.Count} (GPU instancing on {instancing}); shaders: {string.Join(", ", shaderUse.OrderByDescending(k => k.Value).Select(k => k.Key + " ×" + k.Value))}");
        L($"LODGroups {UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length}  MeshColliders {UnityEngine.Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length}");

        foreach (var lt in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).GroupBy(l => l.type + "/" + l.lightmapBakeType + "/shadows " + l.shadows))
            L($"lights {lt.Key}: {lt.Count()}");
        var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        L($"reflection probes {probes.Length}: {string.Join("; ", probes.Select(p => $"{p.name} {p.mode} res {p.resolution} size {p.size}"))}");
        L($"lightmaps {LightmapSettings.lightmaps.Length}  GI realtime {Lightmapping.realtimeGI}  baked {Lightmapping.bakedGI}  ambient {RenderSettings.ambientMode}  skybox {Name(RenderSettings.skybox)}");
        L($"fog {RenderSettings.fog} {RenderSettings.fogMode} density {RenderSettings.fogDensity} colour {RenderSettings.fogColor}");
        var cam = Camera.main;
        if (cam) L($"main camera far {cam.farClipPlane} near {cam.nearClipPlane} layerCull {string.Join(",", cam.layerCullDistances.Select((d, i) => d > 0 ? LayerMask.LayerToName(i) + "=" + d : null).Where(s => s != null))}");

        foreach (var t in UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var d = t.terrainData;
            L($"\nTerrain '{t.name}': size {d.size}  heightmap {d.heightmapResolution}  alphamap {d.alphamapResolution} ×{d.alphamapTextureCount}  basemap {d.baseMapResolution}  holes {d.enableHolesTextureCompression}");
            L($"  pixelError {t.heightmapPixelError}  basemapDistance {t.basemapDistance}  drawInstanced {t.drawInstanced}  shadows {t.shadowCastingMode}  material {Name(t.materialTemplate)} ({(t.materialTemplate && t.materialTemplate.shader ? t.materialTemplate.shader.name : "-")})");
            L($"  trees {d.treeInstanceCount} protos {d.treePrototypes.Length}  detail protos {d.detailPrototypes.Length} res {d.detailResolution}  drawTrees {t.drawTreesAndFoliage}");
            foreach (var tl in d.terrainLayers) if (tl) L($"  layer {tl.name}: diffuse {Tex(tl.diffuseTexture)}  normal {Tex(tl.normalMapTexture)}  mask {Tex(tl.maskMapTexture)}  tile {tl.tileSize}");
        }
    }

    static string Category(Transform t)
    {
        var root = t.root.name;
        if (root == "Kangra_OSM")
        {
            var p = t; while (p.parent && p.parent.name != "Kangra_OSM") p = p.parent;
            string n = p.name;
            if (t.name.StartsWith("RoadProps")) return "OSM/" + n + "/RoadProps";
            if (t.name.StartsWith("Road_")) return "OSM/" + n + "/Road";
            return "OSM/" + n;
        }
        return root;
    }

    // ---------------- what the build actually ships (dependencies of the build scenes)
    static void BuildAssets()
    {
        L("\n## Build assets (dependencies of enabled build scenes)");
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var deps = AssetDatabase.GetDependencies(scenes, true);
        long texDisk = 0; int texN = 0; var texByFmt = new Dictionary<string, (int n, long bytes)>(); var bigTex = new List<(string, int, string, long)>();
        int noMips = 0, readable = 0, npot = 0;
        foreach (var p in deps)
        {
            if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
            var tex = AssetDatabase.LoadAssetAtPath<Texture>(p); if (!tex) continue;
            var ps = ti.GetPlatformTextureSettings("Android");
            string fmt = ps.overridden ? ps.format.ToString() : "auto(" + ti.textureCompression + ")";
            int max = ps.overridden ? ps.maxTextureSize : ti.maxTextureSize;
            int w = Mathf.Min(tex.width, max), h = Mathf.Min(tex.height, max);
            long est = EstimateBytes(w, h, fmt, ti.mipmapEnabled);
            texN++; texDisk += est;
            texByFmt.TryGetValue(fmt, out var c); texByFmt[fmt] = (c.n + 1, c.bytes + est);
            bigTex.Add((p, Mathf.Max(w, h), fmt, est));
            if (!ti.mipmapEnabled && ti.textureType != TextureImporterType.Sprite) noMips++;
            if (ti.isReadable) readable++;
            if (!Mathf.IsPowerOfTwo(tex.width) || !Mathf.IsPowerOfTwo(tex.height)) npot++;
        }
        L($"textures {texN}, estimated Android GPU memory {MB(texDisk)} (from imported size and Android format; estimate)");
        foreach (var kv in texByFmt.OrderByDescending(k => k.Value.bytes)) L($"  {kv.Key}: {kv.Value.n} textures, {MB(kv.Value.bytes)}");
        L($"  without mipmaps {noMips}, CPU-readable {readable}, non-power-of-two {npot}");
        L("  largest:"); foreach (var t in bigTex.OrderByDescending(t => t.Item4).Take(15)) L($"    {MB(t.Item4)}  {t.Item2}px  {t.Item3}  {t.Item1}");

        long meshBytes = 0; int meshN = 0; long meshTris = 0; int readableMesh = 0; var byFolder = new Dictionary<string, (int n, long b)>();
        foreach (var p in deps.Where(d => d.EndsWith(".asset") || d.EndsWith(".fbx") || d.EndsWith(".obj")))
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(p).OfType<Mesh>())
            {
                long b = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(m);
                meshN++; meshBytes += b; for (int s = 0; s < m.subMeshCount; s++) meshTris += m.GetIndexCount(s) / 3; if (m.isReadable) readableMesh++;
                string key = p.Contains("_col") ? Path.GetDirectoryName(p) + " (collision *_col)" : Path.GetDirectoryName(p);
                byFolder.TryGetValue(key, out var c); byFolder[key] = (c.n + 1, c.b + b);
            }
        L($"\nmeshes {meshN}, {meshTris:N0} triangles, {MB(meshBytes)} in Editor memory (CPU+GPU copy when readable); readable (Read/Write on) {readableMesh}");
        foreach (var kv in byFolder.OrderByDescending(k => k.Value.b).Take(12)) L($"  {MB(kv.Value.b)}  {kv.Value.n} meshes  {kv.Key}");

        var matShaders = deps.Where(d => d.EndsWith(".mat")).Select(AssetDatabase.LoadAssetAtPath<Material>).Where(m => m).ToList();
        L($"\nmaterials {matShaders.Count}; custom shaders/graphs: {string.Join(", ", deps.Where(d => d.EndsWith(".shader") || d.EndsWith(".shadergraph")).Select(Path.GetFileName))}");
    }

    static long EstimateBytes(int w, int h, string fmt, bool mips)
    {
        double bpp = fmt.Contains("ASTC_4x4") ? 8 : fmt.Contains("ASTC_5x5") ? 5.12 : fmt.Contains("ASTC_6x6") ? 3.56 : fmt.Contains("ASTC_8x8") ? 2 : fmt.Contains("ASTC_10x10") ? 1.28 : fmt.Contains("ASTC_12x12") ? 0.89
                   : fmt.Contains("ETC2_RGBA8") ? 8 : fmt.Contains("ETC") ? 4 : fmt.Contains("RGBA32") || fmt.Contains("ARGB32") ? 32 : fmt.Contains("RGB24") ? 24 : fmt.Contains("R16") || fmt.Contains("RHalf") ? 16 : fmt.Contains("R8") || fmt.Contains("Alpha8") ? 8
                   : fmt.StartsWith("auto") ? 8 /* Unity default for Android: ASTC 6x6..ETC2; assume ~8 bpp worst case */ : 8;
        return (long)(w * (long)h * bpp / 8 * (mips ? 1.333 : 1));
    }

    static string Tex(Texture t) => t ? $"{t.name} {t.width}px" : "-";
    static string Name(UnityEngine.Object o) => o ? o.name : "none";
}
