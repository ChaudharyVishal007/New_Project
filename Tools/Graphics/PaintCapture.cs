// Bus paint captures (PLAY MODE), P5-01: each built-in paint from the same two fixed exterior poses by day.
//   unity command script run --file Tools/Graphics/PaintCapture.cs --entry PaintCapture.Run --args '["<out dir>", 12400]' --timeout 300
// Restores the paint, hour and weather it found.
using System.IO;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class PaintCapture
{
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    public static async Task<string> Run(string outDir, float routeS)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        Application.runInBackground = true; Directory.CreateDirectory(outDir);
        var bus = Object.FindFirstObjectByType<BusController>(); var rb = bus.GetComponent<Rigidbody>();
        var paint = bus.GetComponent<LiveryLoader>(); if (!paint) return "no LiveryLoader on the bus (GarageMenu adds it)";
        var dnw = DayNightWeather.I; float hour0 = dnw.hour; var w0 = dnw.weather; int paint0 = paint.Current;
        RoutePath.Main.Sample(routeS, -1.5f, out var p, out var f); f.y = 0; f.Normalize();
        bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f)); await Frames(30); rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
        dnw.SetWeather(DayNightWeather.Weather.Clear, true); dnw.SetHour(10.5f); await Frames(20);
        var go = new GameObject("PaintCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 50f;
        var t = bus.transform; int n = 0;
        for (int i = 0; i <= PaintSchemes.BuiltIn.Length; i++)
        {
            paint.Apply(i); await Frames(5);
            string id = i == 0 ? "factory" : PaintSchemes.BuiltIn[i - 1].id;
            go.transform.position = t.TransformPoint(new Vector3(-6f, 2.6f, 11f)); go.transform.LookAt(t.TransformPoint(new Vector3(0, 1.6f, 2f)));
            Cap(cam, Path.Combine(outDir, $"paint_{i}_{id}_front.png"));
            go.transform.position = t.TransformPoint(new Vector3(-13f, 2.2f, -1f)); go.transform.LookAt(t.TransformPoint(new Vector3(0, 1.5f, -1f)));
            Cap(cam, Path.Combine(outDir, $"paint_{i}_{id}_side.png")); n += 2;
        }
        Object.Destroy(go);
        paint.Apply(paint0); dnw.SetHour(hour0); dnw.SetWeather(w0, true);
        return $"{n} paint captures";
    }

    static void Cap(Camera c, string path)
    {
        var rt = new RenderTexture(1600, 900, 24); var prev = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = prev;
        RenderTexture.active = rt; var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
        RenderTexture.active = null; File.WriteAllBytes(path, tex.EncodeToPNG()); Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
    }
}
