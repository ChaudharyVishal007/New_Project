using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using BharatBus;
/// <summary>P4-02b: adds the ShiftSelectPanel (SHIFTS button + list) to the Kangra scene and saves it.</summary>
public static class P402bWire
{
    public static string Run()
    {
        var p = Object.FindFirstObjectByType<ShiftSelectPanel>();
        if (!p) p = new GameObject("ShiftSelectUI").AddComponent<ShiftSelectPanel>();
        EditorSceneManager.MarkSceneDirty(p.gameObject.scene); EditorSceneManager.SaveScene(p.gameObject.scene);
        return "ShiftSelectUI in scene";
    }
}
