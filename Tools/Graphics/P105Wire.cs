// P1-05 wiring (EDIT MODE), idempotent:
//   unity command script run --file Tools/Graphics/P105Wire.cs --entry P105Wire.Run
// 1. texture imports: wet masks (linear, like the dry masks; Android 1024 ASTC), windscreen drops (repeat, alpha);
// 2. materials: HRTC_Wiper (URP Lit, dark rubber/steel), M_WindscreenRain (BharatBus/WindscreenRain);
// 3. DayNightWeather.wetGlossMaps: the wet mask for each wet surface whose gloss map has one;
// 4. BusWipers on the bus, pointed at HRTC_Volvo_Mesh; 5. reimport HRTC_Volvo.fbx (HRTCWiperStrip removes the baked wipers).
using System.Linq;
using System.Text;
using BharatBus;
using BharatBus.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P105Wire
{
    const string Tex = "Assets/BharatBus/Art/Textures/", Weather = "Assets/BharatBus/Art/Weather/", BusMats = "Assets/BharatBus/Art/Bus/Materials/";

    public static string Run()
    {
        var log = new StringBuilder();
        foreach (var n in new[] { "asphalt_02_mask_wet_2k.png", "gravel_mask_wet_2k.png" })
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(Tex + n);
            imp.sRGBTexture = false; imp.alphaSource = TextureImporterAlphaSource.FromInput; imp.maxTextureSize = 2048;
            var a = imp.GetPlatformTextureSettings("Android"); a.overridden = true; a.maxTextureSize = 1024; a.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(a); imp.SaveAndReimport(); log.AppendLine("import " + n);
        }
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(Weather + "windscreen_drops.png");
            imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Repeat; imp.maxTextureSize = 512; imp.mipmapEnabled = true;
            var a = imp.GetPlatformTextureSettings("Android"); a.overridden = true; a.maxTextureSize = 512; a.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(a); imp.SaveAndReimport(); log.AppendLine("import windscreen_drops.png");
        }

        var wiper = AssetDatabase.LoadAssetAtPath<Material>(BusMats + "HRTC_Wiper.mat");
        if (!wiper) { wiper = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(wiper, BusMats + "HRTC_Wiper.mat"); }
        wiper.SetColor("_BaseColor", new Color(0.035f, 0.035f, 0.038f)); wiper.SetFloat("_Smoothness", 0.35f); wiper.SetFloat("_Metallic", 0.3f);
        wiper.SetFloat("_Cull", 0f); wiper.enableInstancing = true; EditorUtility.SetDirty(wiper);

        var film = AssetDatabase.LoadAssetAtPath<Material>(Weather + "M_WindscreenRain.mat");
        if (!film) { film = new Material(Shader.Find("BharatBus/WindscreenRain")); AssetDatabase.CreateAsset(film, Weather + "M_WindscreenRain.mat"); }
        film.SetTexture("_DropTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Weather + "windscreen_drops.png"));
        film.SetTextureScale("_DropTex", new Vector2(2.5f, 2.5f));
        film.SetFloat("_Opacity", 0.40f); film.SetColor("_Tint", new Color(0.62f, 0.66f, 0.7f, 1f));
        film.renderQueue = 3000; EditorUtility.SetDirty(film);

        var dnw = Object.FindFirstObjectByType<DayNightWeather>();
        var wet = new Texture2D[dnw.wetSurfaces.Length];
        for (int i = 0; i < wet.Length; i++)
        {
            var g = dnw.wetSurfaces[i] ? dnw.wetSurfaces[i].GetTexture("_MetallicGlossMap") : null;
            if (g) wet[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + g.name.Replace("_mask_", "_mask_wet_") + ".png");
            log.AppendLine($"wet {dnw.wetSurfaces[i]?.name}: {(g ? g.name : "no gloss map")} -> {(wet[i] ? wet[i].name : "smoothness only")}");
        }
        dnw.wetGlossMaps = wet; EditorUtility.SetDirty(dnw);

        var bus = Object.FindFirstObjectByType<BusController>();
        var w = bus.GetComponent<BusWipers>() ?? bus.gameObject.AddComponent<BusWipers>();
        w.bodyMesh = bus.transform.Find("Body/HRTC_Volvo/HRTC_Volvo_Mesh");
        w.wiperMaterial = wiper; w.rainFilmMaterial = film; w.busCamera = Object.FindFirstObjectByType<BusCamera>();
        EditorUtility.SetDirty(w);
        log.AppendLine("BusWipers on " + bus.name + ", body mesh " + (w.bodyMesh ? "found" : "MISSING"));

        AssetDatabase.ImportAsset("Assets/BharatBus/Art/Bus/HRTC_Volvo.fbx", ImportAssetOptions.ForceUpdate);
        log.AppendLine("reimported HRTC_Volvo.fbx, wiper triangles removed: " + string.Join(", ", HRTCWiperStrip.LastRemoved.Select(kv => kv.Key + " " + kv.Value)));
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(bus.gameObject.scene); EditorSceneManager.SaveScene(bus.gameObject.scene);
        return log.ToString();
    }
}
