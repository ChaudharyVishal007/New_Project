// P5-05 evidence (EDIT MODE): renders fixed views of route-variant problem sites with a temporary camera, so the same
// views can be captured before and after the world fixes along the new routes.
//   unity command script run --file Tools/Graphics/RouteSiteCapture.cs --entry RouteSiteCapture.Run --args '["production/qa/evidence/<dir>", "before"]'
// Each site = (variant id, distance along it in m): the camera stands 14 m behind and 6 m above the route centre,
// looking 20 m ahead. The scene's main camera, lighting and quality are not changed. Editor only.
using System.Collections.Generic;
using System.IO;
using BharatBus;
using UnityEditor;
using UnityEngine;

public static class RouteSiteCapture
{
    static readonly (string id, float s, string label)[] Sites =
    {
        ("isbt_fatehpur", 311f, "fatehpur_311m_ledge"),
        ("isbt_fatehpur", 1484f, "fatehpur_1484m_building"),
        ("isbt_fatehpur", 4941f, "fatehpur_4941m_edge"),
        ("isbt_gharoh", 1820f, "gharoh_1820m_building"),
        ("isbt_gharoh", 2591f, "gharoh_2591m_edge"),
    };

    public static string Run(string dir, string tag)
    {
        if (EditorApplication.isPlaying) return "needs Edit Mode";
        var main = Object.FindFirstObjectByType<RoutePath>(); if (!main) return "open HP_Kangra";
        Directory.CreateDirectory(dir);
        var go = new GameObject("RouteSiteCapture_tmp"); var cam = go.AddComponent<Camera>();
        var rgo = new GameObject("RouteSiteCapture_route"); rgo.transform.SetParent(main.transform.parent, false);
        rgo.transform.localPosition = main.transform.localPosition; rgo.transform.localRotation = main.transform.localRotation;
        var route = rgo.AddComponent<RoutePath>();
        var rt = new RenderTexture(1280, 720, 24); var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var outFiles = new List<string>();
        try
        {
            var mc = Camera.main; if (mc) { cam.CopyFrom(mc); }
            cam.fieldOfView = 60f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 3000f; cam.targetTexture = rt;
            foreach (var (id, s, label) in Sites)
            {
                var v = Resources.Load<RouteVariant>("Routes/" + id); if (!v) continue;
                route.points = new List<Vector3>(v.points); route.pointRoad = new List<int>(v.pointRoad); route.roads = v.roads; route.Build();
                route.Sample(Mathf.Max(0f, s - 14f), 0f, out var back, out var f); route.Sample(s + 20f, 0f, out var ahead, out _);
                cam.transform.position = back + Vector3.up * 6f;
                cam.transform.rotation = Quaternion.LookRotation(ahead - cam.transform.position, Vector3.up);
                cam.Render();
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
                string path = Path.Combine(dir, $"{label}_{tag}.png"); File.WriteAllBytes(path, tex.EncodeToPNG()); outFiles.Add(path);
            }
        }
        finally { cam.targetTexture = null; Object.DestroyImmediate(go); Object.DestroyImmediate(rgo); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); }
        return string.Join("\n", outFiles);
    }
}
