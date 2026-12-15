// Line-up capture of the traffic prefabs on the route (EDIT MODE). Evidence for P2-01.
//   unity command script run --file Tools/Graphics/TrafficLineup.cs --entry TrafficLineup.Run --args '["<out png>", 12400]'
using System.IO;
using System.Linq;
using BharatBus;
using UnityEditor;
using UnityEngine;

public static class TrafficLineup
{
    public static string Run(string outPng, float routeS)
    {
        var route = Object.FindFirstObjectByType<RoutePath>();
        typeof(RoutePath).GetMethod("Build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)?.Invoke(route, null);
        var names = new[] { "Motorbike", "Hatchback", "Sedan", "Utility", "Tempo", "Truck", "Bus" };
        var spawned = new System.Collections.Generic.List<GameObject>();
        float s = routeS;
        foreach (var n in names)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/BharatBus/Art/Traffic/Traffic_{n}.prefab");
            var tv = pf.GetComponent<TrafficVehicle>();
            route.Sample(s, -1.75f, out var p, out var f); f.y = 0;
            if (Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out var hit, 30f, 1)) p.y = hit.point.y;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf); go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f.normalized));
            go.hideFlags = HideFlags.DontSave; spawned.Add(go);
            var tp = go.GetComponent<TrafficPaint>();                       // show a varied paint (Awake only runs in Play Mode)
            if (tp && tp.paints.Length > 0) { var m = tp.paints[(spawned.Count * 3 + 1) % tp.paints.Length]; foreach (var b in tp.bodies) { var ms = b.sharedMaterials; ms[0] = m; b.sharedMaterials = ms; } }
            s += tv.length + 3f;
        }
        var camGo = new GameObject("LineupCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camGo.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 50f;
        // two framings: the small vehicles (first 5) and the big ones (truck, bus)
        float sSmall = routeS + 10f, sBig = s - 14f;
        int k = 0;
        foreach (var (centre, dist, h) in new[] { (sSmall, 15f, 5f), (sBig, 19f, 6f) })
        {
            route.Sample(centre - 6f, 2.0f + dist, out var cpos, out _);
            route.Sample(centre, -1.75f, out var look, out _);
            camGo.transform.position = cpos + Vector3.up * h; camGo.transform.LookAt(look + Vector3.up * 1.2f);
            var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var t = new Texture2D(1600, 900, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); t.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(outPng));
            File.WriteAllBytes(outPng.Replace(".png", k == 0 ? "_small.png" : "_large.png"), t.EncodeToPNG());
            cam.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(t); k++;
        }
        Object.DestroyImmediate(camGo);
        foreach (var g in spawned) Object.DestroyImmediate(g);
        return "line-up captured";
    }
}
