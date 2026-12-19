// Living traffic evidence (EDIT MODE): places every Living traffic prefab in a row on the real main route (left lane,
// flat stretch), renders views with a temporary camera, then removes everything. The scene file is not changed.
//   unity command script run --file Tools/Graphics/LivingTrafficLineup.cs --entry LivingTrafficLineup.Run --args '["production/qa/evidence/<dir>", 16900]'
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BharatBus;
using UnityEditor;
using UnityEngine;

public static class LivingTrafficLineup
{
    public static string Run(string dir, float s0)
    {
        if (EditorApplication.isPlaying) return "needs Edit Mode";
        var route = Object.FindFirstObjectByType<RoutePath>(); route.Build();
        Directory.CreateDirectory(dir);
        var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/BharatBus/Art/Traffic/Living" })
            .Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g))).OrderBy(p => p.GetComponent<TrafficVehicle>().length).ToList();
        var made = new List<GameObject>(); var outFiles = new List<string>();
        var camGo = new GameObject("Lineup_cam"); var cam = camGo.AddComponent<Camera>();
        var rt = new RenderTexture(1600, 900, 24); var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        try
        {
            float s = s0;
            foreach (var p in prefabs)
            {
                float L = p.GetComponent<TrafficVehicle>().length;
                s += L * 0.5f + 1.5f;
                route.Sample(s, route.laneOffsets[0], out var pos, out var f);
                if (Physics.Raycast(pos + Vector3.up * 8f, Vector3.down, out var hit, 30f, 1, QueryTriggerInteraction.Ignore)) pos.y = hit.point.y;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(p); go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Vector3.ProjectOnPlane(f, Vector3.up)));
                made.Add(go); s += L * 0.5f + 1.5f;
            }
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.targetTexture = rt; cam.fieldOfView = 40f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 2000f;
            // views: three overlapping side views along the row, and one close front-quarter of the first vehicles
            float total = s - s0; int views = 4;
            for (int v = 0; v < views; v++)
            {
                float sc = s0 + total * (v + 0.5f) / views;
                route.Sample(sc, route.laneOffsets[0], out var c, out var f);
                var right = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(f, Vector3.up).normalized);
                cam.transform.position = c - right * 13f + Vector3.up * 3.2f;
                cam.transform.rotation = Quaternion.LookRotation(c + Vector3.up * 1.2f - cam.transform.position);
                Shot(cam, rt, tex, Path.Combine(dir, $"lineup_{v + 1}.png"), outFiles);
            }
            return string.Join("\n", outFiles) + $"\n{prefabs.Count} vehicles over {total:0} m";
        }
        finally
        {
            foreach (var g in made) Object.DestroyImmediate(g);
            cam.targetTexture = null; Object.DestroyImmediate(camGo); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }
    }

    static void Shot(Camera cam, RenderTexture rt, Texture2D tex, string path, List<string> files)
    {
        cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG()); files.Add(path);
    }
}
