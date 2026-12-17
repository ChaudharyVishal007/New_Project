using System.IO;
using UnityEditor;
using UnityEngine;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Bakes the built-in paint schemes (P5-01): reads the bus body atlas PNG, recolours its teal paint band with
    /// <see cref="PaintSchemes.Recolour"/> and writes one PNG per scheme to Resources/Liveries, imported with the source
    /// atlas's settings (sRGB, mipmaps, 2048, ASTC 6×6 on Android). Project-owned derived textures; rerun after the atlas changes.
    /// </summary>
    public static class LiveryBaker
    {
        public const string Source = "Assets/BharatBus/Art/Bus/Textures/HRTC_Body_Albedo.png";
        public const string OutDir = "Assets/BharatBus/Resources/Liveries";

        [MenuItem("Bharat Bus/Bake Paint Schemes")]
        public static void BakeMenu() => Debug.Log("[Livery] " + Bake());

        /// <summary>Bakes every scheme; returns a one-line report.</summary>
        public static string Bake()
        {
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!src.LoadImage(File.ReadAllBytes(Source))) return "FAILED: cannot read " + Source;
            var px = src.GetPixels32(); int w = src.width, h = src.height; Object.DestroyImmediate(src);
            Directory.CreateDirectory(OutDir);
            var srcImp = (TextureImporter)AssetImporter.GetAtPath(Source);
            string report = $"{w}×{h}:";
            foreach (var sc in PaintSchemes.BuiltIn)
            {
                var o = new Color32[px.Length]; int changed = 0;
                for (int i = 0; i < px.Length; i++) { o[i] = PaintSchemes.Recolour(px[i], sc); if (!o[i].Equals(px[i])) changed++; }
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.SetPixels32(o); t.Apply(false);
                string path = $"{OutDir}/HRTC_Body_{sc.id}.png";
                File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                CopySettings(srcImp, (TextureImporter)AssetImporter.GetAtPath(path));
                report += $" {sc.id} {100f * changed / px.Length:0.0}% px";
            }
            return report;
        }

        static void CopySettings(TextureImporter s, TextureImporter d)
        {
            d.textureType = s.textureType; d.sRGBTexture = s.sRGBTexture; d.mipmapEnabled = s.mipmapEnabled; d.alphaSource = s.alphaSource;
            d.alphaIsTransparency = s.alphaIsTransparency; d.wrapMode = s.wrapMode; d.filterMode = s.filterMode; d.anisoLevel = s.anisoLevel;
            d.maxTextureSize = s.maxTextureSize; d.textureCompression = s.textureCompression; d.isReadable = false; d.streamingMipmaps = s.streamingMipmaps;
            foreach (var p in new[] { "Android", "Standalone" })
            {
                var ps = s.GetPlatformTextureSettings(p);
                if (ps.overridden) { ps.name = p; d.SetPlatformTextureSettings(ps); } else d.ClearPlatformTextureSettings(p);
            }
            d.SaveAndReimport();
        }
    }
}
