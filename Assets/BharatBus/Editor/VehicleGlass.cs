using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Glass types of the vehicles (shader BharatBus/VehicleGlass, one material per type). Tints are ESTIMATED from reference photos;
    /// Indian rules ask for at least 70 % light through windscreens and 50 % through side windows of cars, coach side glass is darker.
    /// Opacity is per pane in linear light, seen straight on. Docs/VEHICLE_GLASS_MATERIAL_AUDIT.md.
    /// </summary>
    public static class VehicleGlass
    {
        public struct Profile { public string path; public Color tint; public float inside, cabin, smooth, dust, reflect; }

        const string Bus = "Assets/BharatBus/Art/Bus/Materials/", Traffic = "Assets/BharatBus/Art/Traffic/Materials/", Mods = "Assets/BharatBus/Art/Mods/";
        static Profile P(string path, Color tint, float inside, float cabin, float smooth, float dust, float reflect = 1f) => new Profile { path = path, tint = tint, inside = inside, cabin = cabin, smooth = smooth, dust = dust, reflect = reflect };

        public static readonly Profile[] Profiles =
        {
            P(Bus + "HRTC_Glass.mat", new Color(0.018f, 0.026f, 0.028f, 0.80f), 0.38f, 0.30f, 0.96f, 0.012f),           // tinted luxury coach side and rear glass
            P(Bus + "HRTC_Windscreen.mat", new Color(0.03f, 0.05f, 0.05f, 0.34f), 0.04f, 0.60f, 0.97f, 0.008f),         // laminated windscreen: clear for the driver, dark cabin behind it
            P(Traffic + "M_TrafficGlass.mat", new Color(0.03f, 0.045f, 0.045f, 0.58f), 0.30f, 0.45f, 0.95f, 0.02f),     // cars, trucks: all windows share one slot
            P(Traffic + "M_TrafficLens.mat", new Color(0.55f, 0.58f, 0.60f, 0.06f), 0.06f, 0f, 0.97f, 0f),              // clear headlamp cover
            P(Mods + "ModGlass.mat", new Color(0.02f, 0.025f, 0.03f, 0.70f), 0.30f, 0.35f, 0.95f, 0.02f),               // template: package vehicles bring their own tint
        };

        [MenuItem("Bharat Bus/Graphics/Apply Vehicle Glass")]
        public static void Menu() => Debug.Log(Apply());

        /// <summary>Writes one profile's material (creates it when missing).</summary>
        public static Material Write(Profile p)
        {
            var sh = Shader.Find("BharatBus/VehicleGlass");
            var m = AssetDatabase.LoadAssetAtPath<Material>(p.path);
            if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p.path); }
            if (m.shader != sh) { m.shader = sh; m.shaderKeywords = new string[0]; }
            m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = -1; m.enableInstancing = true;
            m.SetColor("_BaseColor", p.tint); m.SetFloat("_InsideOpacity", p.inside); m.SetFloat("_CabinShade", p.cabin); m.SetFloat("_Smoothness", p.smooth); m.SetFloat("_Dust", p.dust); m.SetFloat("_Reflect", p.reflect);
            EditorUtility.SetDirty(m); return m;
        }

        /// <summary>The material of a profile by file name.</summary>
        public static Material Get(string name) { foreach (var p in Profiles) if (p.path.EndsWith("/" + name + ".mat")) return Write(p); return null; }

        /// <summary>Writes every glass material and connects them in the open scene: no inside/outside swap on the camera, glass template for package vehicles.</summary>
        public static string Apply()
        {
            var log = new StringBuilder("Vehicle glass:");
            foreach (var p in Profiles) log.Append(' ').Append(Write(p).name);
            var cam = Object.FindFirstObjectByType<BusCamera>(); if (cam) { cam.glassInside = null; cam.windscreenInside = null; EditorUtility.SetDirty(cam); }
            var host = Object.FindFirstObjectByType<Mods.VehicleHost>(FindObjectsInactive.Include); if (host) { host.glassTemplate = Get("ModGlass"); EditorUtility.SetDirty(host); log.Append("; package template set"); }
            AssetDatabase.SaveAssets(); if (cam) { EditorSceneManager.MarkSceneDirty(cam.gameObject.scene); EditorSceneManager.SaveOpenScenes(); }
            return log.ToString();
        }
    }
}
