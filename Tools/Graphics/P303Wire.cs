// P3-03: put the PassengerPanel (passenger card, hint, trip summary) in the scene (EDIT MODE).
//   unity command script run --file Tools/Graphics/P303Wire.cs --entry P303Wire.Run
using BharatBus;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P303Wire
{
    public static string Run()
    {
        var go = GameObject.Find("PassengerUI") ?? new GameObject("PassengerUI");
        if (!go.GetComponent<PassengerPanel>()) go.AddComponent<PassengerPanel>();
        EditorSceneManager.MarkSceneDirty(go.scene); EditorSceneManager.SaveScene(go.scene);
        return "PassengerPanel in the scene";
    }
}
