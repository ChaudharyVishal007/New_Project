// Graphics Milestone 1 scene wiring (Edit Mode). Docs/GRAPHICS_UPGRADE_ROADMAP.md, Milestone 1.
//   unity command script run --file Tools/Graphics/M1Wire.cs --entry M1Wire.Run --timeout 600
// Idempotent: re-running updates the same objects. Prints every change it makes.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BharatBus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class M1Wire
{
    const string ArtDir = "Assets/BharatBus/Art/Weather";

    public static string Run()
    {
        var log = new StringBuilder();
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        GameObject Root(string n) => scene.GetRootGameObjects().FirstOrDefault(g => g.name == n);

        // ---- 1. DayNightWeather
        var sunGo = Root("Sun"); var sun = sunGo ? sunGo.GetComponent<Light>() : null;
        var bus = Object.FindFirstObjectByType<BusController>();
        var go = Root("DayNightWeather") ?? new GameObject("DayNightWeather");
        var dnw = go.GetComponent<DayNightWeather>() ?? go.AddComponent<DayNightWeather>();
        dnw.sun = sun; dnw.daySkybox = RenderSettings.skybox; dnw.busLights = bus ? bus.GetComponent<BusLights>() : null;
        dnw.hour = 9f; dnw.dayLengthMinutes = 0f; dnw.weather = DayNightWeather.Weather.Clear;
        dnw.looks = DayNightWeather.DefaultLooks();
        log.AppendLine($"DayNightWeather: sun {(sun ? sun.name + " intensity " + sun.intensity : "MISSING")}, sky {(dnw.daySkybox ? dnw.daySkybox.name : "MISSING")}, busLights {(dnw.busLights ? "ok" : "MISSING")}");

        // wet surfaces: the asphalt materials of the road meshes
        var roadsRoot = Root("Kangra_OSM")?.transform.Find("Roads");
        var wet = new List<Material>();
        if (roadsRoot)
            foreach (var r in roadsRoot.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m && !wet.Contains(m) && m.HasProperty("_Smoothness") && IsAsphalt(m)) wet.Add(m);
        dnw.wetSurfaces = wet.ToArray();
        log.AppendLine($"wet surfaces ({wet.Count}): {string.Join(", ", wet.Select(m => m.name + " (" + (m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "no map") + ")"))}");

        // ---- 2. rain on the camera
        var cam = Camera.main;
        var rain = cam.transform.Find("Rain")?.GetComponent<ParticleSystem>();
        if (!rain) { var rg = new GameObject("Rain"); rg.transform.SetParent(cam.transform, false); rain = rg.AddComponent<ParticleSystem>(); }
        SetupRain(rain, RainMaterial());
        dnw.rainParticles = rain;
        log.AppendLine($"rain: {rain.main.maxParticles} max particles, {rain.emission.rateOverTime.constant}/s (scaled per profile at runtime)");

        // ---- 3. building LOD1+ renderers stop casting shadows
        int before = 0, changed = 0;
        var bld = Root("Kangra_OSM")?.transform.Find("Buildings");
        if (bld)
            foreach (var g in bld.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = g.GetLODs();
                for (int i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers)
                        if (r && r.shadowCastingMode != ShadowCastingMode.Off) { r.shadowCastingMode = ShadowCastingMode.Off; changed++; EditorUtility.SetDirty(r); }
            }
        if (bld) before = bld.GetComponentsInChildren<Renderer>(true).Count(r => r.shadowCastingMode != ShadowCastingMode.Off);
        log.AppendLine($"building shadow casters: {changed} LOD1+ renderers set to Off; {before} casters remain (LOD0)");

        EditorUtility.SetDirty(dnw);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.AppendLine("scene saved");
        return log.ToString();
    }

    static bool IsAsphalt(Material m)
    {
        var t = m.GetTexture("_BaseMap");
        string s = (m.name + " " + (t ? t.name : "")).ToLowerInvariant();
        return s.Contains("asphalt") || s.Contains("road");
    }

    static Material RainMaterial()
    {
        if (!AssetDatabase.IsValidFolder(ArtDir)) AssetDatabase.CreateFolder("Assets/BharatBus/Art", "Weather");
        string texPath = ArtDir + "/T_RainStreak.png", matPath = ArtDir + "/M_RainStreak.mat";
        if (!File.Exists(texPath))
        {
            // procedural streak: 16 x 128, bright core fading to the ends and edges (project-made, CC0)
            var t = new Texture2D(16, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 16; x++)
                {
                    float u = Mathf.Abs(x - 7.5f) / 7.5f, v = Mathf.Abs(y - 63.5f) / 63.5f;
                    float a = Mathf.Clamp01(1f - u * u) * Mathf.Clamp01(1f - v * v * v);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            File.WriteAllBytes(texPath, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp;
            var ps = ti.GetPlatformTextureSettings("Android"); ps.overridden = true; ps.format = TextureImporterFormat.ASTC_6x6; ps.maxTextureSize = 128; ti.SetPlatformTextureSettings(ps);
            ti.SaveAndReimport();
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetColor("_BaseColor", new Color(0.78f, 0.82f, 0.88f, 0.32f));
        mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0);   // transparent, alpha blend
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); mat.SetFloat("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.renderQueue = 3000; mat.SetOverrideTag("RenderType", "Transparent");
        EditorUtility.SetDirty(mat); AssetDatabase.SaveAssets();
        return mat;
    }

    static void SetupRain(ParticleSystem ps, Material mat)
    {
        ps.transform.localPosition = new Vector3(0f, 6f, 16f);   // box spans ~4..28 m ahead: no drop spawns at the lens
        ps.transform.localRotation = Quaternion.identity;
        var main = ps.main;
        main.playOnAwake = false; main.loop = true; main.duration = 5f;
        main.startLifetime = 1.1f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.03f);
        main.maxParticles = 1800; main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0f;
        main.startColor = Color.white;
        var em = ps.emission; em.rateOverTime = 1600f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 1f, 24f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f); vel.y = new ParticleSystem.MinMaxCurve(-14f, -11f); vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.045f; r.lengthScale = 1f;
        r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.sortMode = ParticleSystemSortMode.None;
        r.maxParticleSize = 0.05f;
    }
}
