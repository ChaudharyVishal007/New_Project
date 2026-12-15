// P1-07 part 2 wiring (EDIT MODE): ground cover beside the route.
//   unity command script run --file Tools/Graphics/P107bWire.cs --entry P107bWire.Run --timeout 900
using BharatBus.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P107bWire
{
    public static string Run()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        string log = GroundCoverBuilder.Build();
        var scene = Object.FindFirstObjectByType<BharatBus.RoutePath>().gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return log + $"done in {sw.ElapsedMilliseconds} ms";
    }
}
