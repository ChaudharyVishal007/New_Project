// Applies the road-edge repair to the open scene (EDIT). corridor: m either side of the main route for the verges, 0 = every road.
//   unity command script run --file Tools/Audit/RunRoadEdgeRepair.cs --entry RunRoadEdgeRepair.Verges --args '[20]' ; … --entry RunRoadEdgeRepair.Guards ; … --entry RunRoadEdgeRepair.Save
using BharatBus; using UnityEngine;
public static class RunRoadEdgeRepair
{
    public static string Verges(double corridor) => BharatBus.EditorTools.RoadEdgeRepair.Verges((float)corridor);
    public static string Guards() => BharatBus.EditorTools.RoadEdgeRepair.Guards();
    public static string Save() => UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes() ? "saved" : "NOT saved";
    /// <summary>Same-camera photos of the edge at route distances such as "2485L,1455L".</summary>
    public static string Shots(string sites, string dir, string tag)
    {
        System.IO.Directory.CreateDirectory(dir); var rt = RoutePath.Main; if (!rt) rt = Object.FindFirstObjectByType<RoutePath>(); rt.Build(); var go = new GameObject("EdgeCam") { hideFlags = HideFlags.DontSave }; var cam = go.AddComponent<Camera>(); if (Camera.main) cam.CopyFrom(Camera.main); cam.fieldOfView = 50; cam.nearClipPlane = 0.1f;
        var t = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; var x = new Texture2D(1280, 720, TextureFormat.RGB24, false); cam.targetTexture = t;
        foreach (var s in sites.Split(',')) { float at = float.Parse(s.Substring(0, s.Length - 1)); int sg = s.EndsWith("R") ? 1 : -1; rt.Sample(at, sg * 4.8f, out var p, out var f); rt.Sample(at - 7f, sg * 1.2f, out var c, out _); cam.transform.position = c + Vector3.up * 1.7f; cam.transform.LookAt(p + Vector3.down * 0.3f); cam.Render(); RenderTexture.active = t; x.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); x.Apply(); RenderTexture.active = null; System.IO.File.WriteAllBytes($"{dir}/{tag}_{s}.png", x.EncodeToPNG()); }
        cam.targetTexture = null; Object.DestroyImmediate(go); Object.DestroyImmediate(t); Object.DestroyImmediate(x); return "ok";
    }
}
