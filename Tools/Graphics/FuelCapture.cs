// Captures each built fuel station from the road side (EDIT MODE). Evidence for P1-08.
//   unity command script run --file Tools/Graphics/FuelCapture.cs --entry FuelCapture.Run --args '["<out dir>"]'
using System.IO;
using UnityEngine;

public static class FuelCapture
{
    public static string Run(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var root = GameObject.Find("FuelStations"); if (!root) return "no FuelStations";
        var go = new GameObject("FuelCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 55f;
        int n = 0;
        foreach (Transform st in root.transform)
        {
            var t = st.transform;
            go.transform.position = t.TransformPoint(new Vector3(9f, 3.2f, -14f));
            go.transform.LookAt(t.TransformPoint(new Vector3(0f, 2.2f, 5f)));
            var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, st.name.Replace(' ', '_') + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            n++;
        }
        Object.DestroyImmediate(go);
        return $"{n} stations captured";
    }
}
