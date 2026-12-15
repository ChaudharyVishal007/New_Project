// P2-02 wiring (EDIT MODE), idempotent: RouteTracker on the bus, a "Traffic" object with TrafficSpawner and the P2-01
// prefabs (per direction: hatchback 2, sedan/taxi 2, utility 1, tempo 1, truck 2, bus 1, motorbike 2).
//   unity command script run --file Tools/Graphics/P202Wire.cs --entry P202Wire.Run
using System.Linq;
using BharatBus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P202Wire
{
    public static string Run()
    {
        var bus = Object.FindFirstObjectByType<BusController>();
        if (!bus.GetComponent<RouteTracker>()) bus.gameObject.AddComponent<RouteTracker>();
        var go = GameObject.Find("Traffic") ?? new GameObject("Traffic");
        var sp = go.GetComponent<TrafficSpawner>() ?? go.AddComponent<TrafficSpawner>();
        sp.vehicles = new[] { ("Hatchback", 2), ("Sedan", 2), ("Utility", 1), ("Tempo", 1), ("Truck", 2), ("Bus", 1), ("Motorbike", 2) }
            .Select(e => new TrafficSpawner.Entry { prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/BharatBus/Art/Traffic/Traffic_{e.Item1}.prefab").GetComponent<TrafficVehicle>(), perDirection = e.Item2 }).ToList();
        EditorUtility.SetDirty(sp);
        EditorSceneManager.MarkSceneDirty(go.scene); EditorSceneManager.SaveScene(go.scene);
        return $"RouteTracker on {bus.name}; TrafficSpawner with {sp.vehicles.Sum(e => e.perDirection) * 2} vehicles";
    }
}
