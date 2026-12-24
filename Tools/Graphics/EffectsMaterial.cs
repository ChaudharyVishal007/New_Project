// Makes the dust/smoke material (EDIT MODE):  unity command script run --file Tools/Graphics/EffectsMaterial.cs --entry EffectsMaterial.Run
using UnityEditor; using UnityEngine; using UnityEngine.Rendering;
public static class EffectsMaterial
{
    public static string Run()
    {
        const string D = "Assets/BharatBus/Resources/Effects/"; AssetDatabase.ImportAsset(D + "smoke_puffs.png"); var ti = (TextureImporter)AssetImporter.GetAtPath(D + "smoke_puffs.png"); ti.maxTextureSize = 512; ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.SaveAndReimport();
        var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit"); if (!sh) return "no shader"; var m = AssetDatabase.LoadAssetAtPath<Material>(D + "M_SmokePuffs.mat"); if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, D + "M_SmokePuffs.mat"); } m.shader = sh;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(D + "smoke_puffs.png")); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0); m.SetFloat("_ColorMode", 0); m.SetFloat("_Cull", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return "ok " + m.shader.name;
    }
}
