// Road realism evidence (EDIT MODE): renders fixed driver-height and close views along the main ISBT -> Kangra route with a temporary
// camera, so the same views can be captured before and after a road change. The scene is not changed. Editor only.
//   unity command script run --file Tools/Graphics/RoadLookCapture.cs --entry RoadLookCapture.Run --args '["production/qa/evidence/<dir>", "before"]'
using System.IO;
using BharatBus;
using UnityEditor;
using UnityEngine;

public static class RoadLookCapture
{
    // distance along the route (m), sideways offset (m, + = right), height (m), look-ahead (m)
    static readonly (float s, float side, float up, float ahead)[] Views =
    {
        (400f, -1.6f, 2.4f, 25f), (2850f, -1.6f, 2.4f, 25f), (6000f, -1.6f, 2.4f, 25f),
        (9500f, -1.6f, 2.4f, 25f), (13000f, -3.2f, 1.2f, 9f), (16500f, -3.2f, 1.2f, 9f),
    };

    public static string Run(string dir, string tag)
    {
        if (EditorApplication.isPlaying) return "needs Edit Mode";
        var route = Object.FindFirstObjectByType<RoutePath>(); if (!route) return "open HP_Kangra";
        Directory.CreateDirectory(dir); if (route.Length <= 0f) route.Build();
        var go = new GameObject("RoadLookCapture_tmp") { hideFlags = HideFlags.HideAndDontSave }; var cam = go.AddComponent<Camera>();
        var rt = new RenderTexture(1280, 720, 24); var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); string log = "";
        try
        {
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.fieldOfView = 60f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 3000f; cam.targetTexture = rt;
            foreach (var (s, side, up, ahead) in Views)
            {
                route.Sample(s, 0f, out var a, out var f); route.Sample(s + ahead, 0f, out var b, out _);
                var right = Vector3.Cross(Vector3.up, f).normalized; var p = a + right * side;
                if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var h, 12f, ~0, QueryTriggerInteraction.Ignore)) p = h.point;
                cam.transform.position = p + Vector3.up * up; cam.transform.rotation = Quaternion.LookRotation(b + Vector3.up * 0.3f - cam.transform.position, Vector3.up);
                cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
                string path = Path.Combine(dir, $"road_{s:0}m_{tag}.png"); File.WriteAllBytes(path, tex.EncodeToPNG()); log += path + "\n";
            }
        }
        finally { cam.targetTexture = null; Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); }
        return log;
    }
}
