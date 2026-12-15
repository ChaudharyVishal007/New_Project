// P1-07 wiring (EDIT MODE): broadleaf species, species by altitude, far-tree impostors on the open scene.
//   unity command script run --file Tools/Graphics/P107Wire.cs --entry P107Wire.Run --timeout 900
// Re-runnable: it always starts from the 3 conifer prototypes and rewrites only the species nibble in forest.bytes.
using BharatBus.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P107Wire
{
    public static string Run()
    {
        var r = System.IO.File.ReadAllText("MapData/height_range.txt").Split(new[] { ' ', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        float minE = float.Parse(r[0], System.Globalization.CultureInfo.InvariantCulture);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        string log = ForestSpecies.Apply(minE);
        var scene = Object.FindFirstObjectByType<BharatBus.ForestRenderer>().gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return log + $"done in {sw.ElapsedMilliseconds} ms";
    }
}
