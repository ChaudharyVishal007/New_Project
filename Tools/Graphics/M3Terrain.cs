// P1-04 / Graphics M3: repaint the main Kangra terrain's splat map in the open scene (EDIT MODE).
//   unity command script run --file Tools/Graphics/M3Terrain.cs --entry M3Terrain.Paint --args '["<backup .bytes path>"]' --timeout 600
//   unity command script run --file Tools/Graphics/M3Terrain.cs --entry M3Terrain.Restore --args '["<backup .bytes path>"]'
// Paint first writes the current alphamap (float32, ar*ar*layers) and layer list to the backup file, then calls
// TerrainSplatPainter.PaintMain. Heights, trees, roads and colliders are not touched. Restore puts the old map back.
using System.IO;
using System.Linq;
using BharatBus.EditorTools;
using UnityEditor;
using UnityEngine;

public static class M3Terrain
{
    static Terrain Main() => Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None).First(t => t.name == "Terrain_Kangra");

    static float MinElevation()
    {
        var r = File.ReadAllText("MapData/height_range.txt").Split(new[] { ' ', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        return float.Parse(r[0], System.Globalization.CultureInfo.InvariantCulture);
    }

    public static string Paint(string backup)
    {
        var t = Main(); var td = t.terrainData; int ar = td.alphamapResolution, n = td.alphamapLayers;
        if (!File.Exists(backup))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            var a = td.GetAlphamaps(0, 0, ar, ar);
            using var w = new BinaryWriter(File.Create(backup));
            w.Write(ar); w.Write(n);
            foreach (var l in td.terrainLayers) w.Write(AssetDatabase.GetAssetPath(l));
            foreach (var l in td.terrainLayers) w.Write(l.diffuseTexture ? AssetDatabase.GetAssetPath(l.diffuseTexture) : "");
            for (int z = 0; z < ar; z++) for (int x = 0; x < ar; x++) for (int i = 0; i < n; i++) w.Write(a[z, x, i]);
        }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var st = TerrainSplatPainter.PaintMain(t, MinElevation());
        AssetDatabase.SaveAssets();
        return $"painted in {sw.ElapsedMilliseconds} ms; {st}\nbackup: {backup}";
    }

    public static string Restore(string backup)
    {
        var t = Main(); var td = t.terrainData;
        using var r = new BinaryReader(File.OpenRead(backup));
        int ar = r.ReadInt32(), n = r.ReadInt32();
        var layers = new TerrainLayer[n]; for (int i = 0; i < n; i++) layers[i] = AssetDatabase.LoadAssetAtPath<TerrainLayer>(r.ReadString());
        for (int i = 0; i < n; i++)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(r.ReadString());
            if (tex && layers[i].diffuseTexture != tex) { layers[i].diffuseTexture = tex; EditorUtility.SetDirty(layers[i]); }
        }
        td.terrainLayers = layers;
        var a = new float[ar, ar, n];
        for (int z = 0; z < ar; z++) for (int x = 0; x < ar; x++) for (int i = 0; i < n; i++) a[z, x, i] = r.ReadSingle();
        td.SetAlphamaps(0, 0, a); EditorUtility.SetDirty(td); AssetDatabase.SaveAssets();
        return "restored";
    }
}
