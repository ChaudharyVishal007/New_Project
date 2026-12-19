// Road audit evidence (EDIT MODE, read-only): renders an oblique view of each given point (lat, lon, label) with a
// temporary camera, plus a marker sphere at the point, then removes both. The scene file is not changed.
//   unity command script run --file Tools/Audit/RoadAuditShots.cs --entry RoadAuditShots.Run --args '["<dir>", "[[lat,lon,\"label\"],...]"]'
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class RoadAuditShots
{
    const double S = 32.08, W = 76.24, N = 32.23, E = 76.36;
    static readonly double Lat0 = (S + N) * 0.5, Lon0 = (W + E) * 0.5;

    public static string Run(string dir, string json)
    {
        if (Application.isPlaying) return "needs Edit Mode";
        Directory.CreateDirectory(dir);
        var list = new List<(double lat, double lon, string label)>();
        foreach (var item in json.Trim().TrimStart('[').TrimEnd(']').Split(new[] { "],", "] ," }, StringSplitOptions.RemoveEmptyEntries))
        {
            var p = item.Trim().TrimStart('[').TrimEnd(']').Split(',');
            list.Add((double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), p[2].Trim().Trim('"')));
        }
        var camGo = new GameObject("Audit_cam"); var cam = camGo.AddComponent<Camera>();
        if (Camera.main) cam.CopyFrom(Camera.main);
        var rt = new RenderTexture(1280, 720, 24); var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere); UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
        marker.transform.localScale = Vector3.one * 1.2f;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); mat.color = Color.magenta; marker.GetComponent<Renderer>().sharedMaterial = mat;
        var outp = new List<string>();
        try
        {
            cam.targetTexture = rt; cam.fieldOfView = 55f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 3000f;
            int i = 0;
            foreach (var (lat, lon, label) in list)
            {
                float x = (float)((lon - Lon0) * 111320.0 * Math.Cos(Lat0 * Math.PI / 180.0)), z = (float)((lat - Lat0) * 110574.0);
                float y = 0f;
                if (Physics.Raycast(new Vector3(x, 3500f, z), Vector3.down, out var h, 4000f, ~0, QueryTriggerInteraction.Ignore)) y = h.point.y;
                marker.transform.position = new Vector3(x, y + 0.6f, z);
                cam.transform.position = new Vector3(x - 18f, y + 14f, z - 18f);
                cam.transform.rotation = Quaternion.LookRotation(new Vector3(x, y, z) - cam.transform.position);
                cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
                string f = Path.Combine(dir, $"hotspot_{++i:00}_{label}.png"); File.WriteAllBytes(f, tex.EncodeToPNG()); outp.Add(f);
            }
        }
        finally
        {
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(camGo); UnityEngine.Object.DestroyImmediate(marker);
            UnityEngine.Object.DestroyImmediate(mat); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
        }
        return string.Join("\n", outp);
    }
}
