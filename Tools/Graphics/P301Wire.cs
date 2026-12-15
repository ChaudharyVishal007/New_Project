// P3-01 wiring (EDIT MODE), idempotent:
//   unity command script run --file Tools/Graphics/P301Wire.cs --entry P301Wire.Run
// Passenger prefab variants of the P2-03 figures (Passenger + PersonFigure), assigned to every BusStop; decorative
// crowds at plain stops off (real waiting passengers replace them; stations keep theirs); PassengerManager on the bus
// with a DoorPoint just outside the front door (left side).
using System.Linq;
using BharatBus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P301Wire
{
    public static string Run()
    {
        var names = new[] { "Man", "Woman", "Elder", "Child" };
        var prefabs = names.Select(n =>
        {
            var basePath = $"Assets/BharatBus/Art/People/Person_{n}.prefab"; var path = $"Assets/BharatBus/Art/People/Passenger_{n}.prefab";
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(basePath));
            var p = inst.GetComponent<Passenger>() ?? inst.AddComponent<Passenger>();
            p.figure = inst.GetComponent<PersonFigure>(); p.walkSpeed = n == "Elder" ? 1.0f : n == "Child" ? 1.5f : 1.3f;
            var saved = PrefabUtility.SaveAsPrefabAsset(inst, path); Object.DestroyImmediate(inst);
            return saved.GetComponent<Passenger>();
        }).ToArray();
        int stops = 0;
        foreach (var st in Object.FindObjectsByType<BusStop>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { st.passengerPrefabs = prefabs; EditorUtility.SetDirty(st); stops++; }
        var crowd = Object.FindFirstObjectByType<StandCrowd>(); if (crowd) { crowd.perStop = 0; EditorUtility.SetDirty(crowd); }

        var bus = Object.FindFirstObjectByType<BusController>();
        var pm = bus.GetComponent<PassengerManager>() ?? bus.gameObject.AddComponent<PassengerManager>();
        var dp = bus.transform.Find("DoorPoint") ?? new GameObject("DoorPoint").transform;
        dp.SetParent(bus.transform, false); dp.localPosition = new Vector3(-1.95f, 0.1f, 4.7f); dp.localRotation = Quaternion.identity;   // outside the front door (DoorLeaf at -1.24, 2.09, 4.77)
        pm.doorPoint = dp; EditorUtility.SetDirty(pm);
        EditorSceneManager.MarkSceneDirty(bus.gameObject.scene); EditorSceneManager.SaveScene(bus.gameObject.scene);
        AssetDatabase.SaveAssets();
        return $"{prefabs.Length} passenger prefabs on {stops} stops; PassengerManager on {bus.name} (capacity {pm.capacity}, fare {pm.baseFare} + {pm.farePerKm}/km); crowds at plain stops off";
    }
}
