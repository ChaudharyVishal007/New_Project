// P1-06 wiring (EDIT MODE), idempotent:
//   unity command script run --file Tools/Graphics/P106Wire.cs --entry P106Wire.Run
// Imports road_wear_v2.png (linear, repeat; Android 1024 ASTC 6x6) and points M_Road's detail albedo at it.
// The parapet cells are already patched inside road_props_atlas.png (Tools/Art/patch_parapet_cells.py): no wiring needed.
using UnityEditor;
using UnityEngine;

public static class P106Wire
{
    public static string Run()
    {
        const string tex = "Assets/BharatBus/Art/Road/road_wear_v2.png";
        AssetDatabase.ImportAsset(tex);
        var imp = (TextureImporter)AssetImporter.GetAtPath(tex);
        imp.sRGBTexture = false; imp.wrapMode = TextureWrapMode.Repeat; imp.maxTextureSize = 2048; imp.mipmapEnabled = true;
        imp.anisoLevel = 4; imp.filterMode = FilterMode.Trilinear;   // as RoadDressing.ImportTex
        var a = imp.GetPlatformTextureSettings("Android"); a.overridden = true; a.maxTextureSize = 1024; a.format = TextureImporterFormat.ASTC_6x6;
        imp.SetPlatformTextureSettings(a); imp.SaveAndReimport();
        var road = AssetDatabase.LoadAssetAtPath<Material>("Assets/BharatBus/Generated/World/M_Road.mat");
        var before = road.GetTexture("_DetailAlbedoMap");
        road.SetTexture("_DetailAlbedoMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
        EditorUtility.SetDirty(road); AssetDatabase.SaveAssets();
        return $"M_Road detail: {(before ? before.name : "none")} -> {road.GetTexture("_DetailAlbedoMap").name}, scale {road.GetTextureScale("_DetailAlbedoMap")}";
    }
}
