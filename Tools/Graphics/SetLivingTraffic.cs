// Living traffic step 1: sets the scene's TrafficSpawner to the Living prefabs (EDIT MODE) and saves the scene.
// HatchSmallA (own pipeline, approved 2026-12-22) replaces Hatchback2. The old procedural P2-01 prefabs stay in the project (not spawned). Counts are per direction at Normal density.
//   unity command script run --file Tools/Graphics/SetLivingTraffic.cs --entry SetLivingTraffic.Run
using BharatBus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SetLivingTraffic
{
    static readonly (string name, int perDir)[] Mix =
    {
        // 12 per direction (24 at Normal): measured within the +5 % batch budget on every profile (Docs/TRAFFIC_PERFORMANCE_REPORT.md)
        ("HatchSmallA", 1), ("Estate", 1), ("SUV", 1), ("Offroad", 1), ("Taxi", 1), ("Pickup", 1), ("MiniVan", 1),
        ("SportBike", 1), ("Scooter", 1), ("DumpTruck", 1), ("Tanker", 1), ("CityBus", 1),
    };

    public static string Run()
    {
        if (EditorApplication.isPlaying) return "stop Play Mode first";
        var sp = Object.FindFirstObjectByType<TrafficSpawner>(); if (!sp) return "no TrafficSpawner";
        var so = new SerializedObject(sp); var list = so.FindProperty("vehicles");
        list.ClearArray();
        int total = 0;
        foreach (var (name, n) in Mix)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/BharatBus/Art/Traffic/Living/Traffic_{name}.prefab");
            if (!p) return "missing prefab " + name;
            list.InsertArrayElementAtIndex(list.arraySize); var e = list.GetArrayElementAtIndex(list.arraySize - 1);
            e.FindPropertyRelative("prefab").objectReferenceValue = p.GetComponent<TrafficVehicle>(); e.FindPropertyRelative("perDirection").intValue = n; total += n;
        }
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(sp.gameObject.scene); EditorSceneManager.SaveScene(sp.gameObject.scene);
        return $"TrafficSpawner: {Mix.Length} vehicle types, {total} per direction ({total * 2} at Normal density)";
    }
}
