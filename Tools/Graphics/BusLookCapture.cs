// Bus look captures (PLAY MODE): exterior 3/4 front and rear by day, cabin by day and night, exterior at night.
//   unity command script run --file Tools/Graphics/BusLookCapture.cs --entry BusLookCapture.Run --args '["<out dir>", 12400]' --timeout 300
// Fixed poses relative to the bus at a route point (same every run). Restores hour, weather and camera mode.
using System.IO;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class BusLookCapture
{
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    public static async Task<string> Run(string outDir, float routeS)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        Application.runInBackground = true; Directory.CreateDirectory(outDir);
        var route = RoutePath.Main; var bus = Object.FindFirstObjectByType<BusController>(); var rb = bus.GetComponent<Rigidbody>();
        var dnw = DayNightWeather.I; var bc = Object.FindFirstObjectByType<BusCamera>();
        float hour0 = dnw.hour; var w0 = dnw.weather; var m0 = bc.mode;
        route.Sample(routeS, -1.5f, out var p, out var f); f.y = 0; f.Normalize();
        bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f)); await Frames(30); rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
        var go = new GameObject("LookCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 50f;
        var t = bus.transform;
        void Shot(string name, Vector3 local, Vector3 lookLocal)
        {
            go.transform.position = t.TransformPoint(local); go.transform.LookAt(t.TransformPoint(lookLocal));
            Cap(cam, Path.Combine(outDir, name + ".png"));
        }
        foreach (var (label, hour) in new[] { ("day", 10.5f), ("night", 21.5f) })
        {
            dnw.SetWeather(DayNightWeather.Weather.Clear, true); dnw.SetHour(hour); await Frames(20);
            Shot($"ext_front_{label}", new Vector3(-6f, 2.6f, 11f), new Vector3(0, 1.6f, 2f));
            Shot($"ext_rear_{label}", new Vector3(5f, 2.4f, -12f), new Vector3(0, 1.6f, -2f));
            for (int i = 0; i < 4 && bc.mode != BusCamera.Mode.Cabin; i++) bc.Next();
            await Frames(10); Cap(Camera.main, Path.Combine(outDir, $"cabin_{label}.png"));
            for (int i = 0; i < 4 && bc.mode != BusCamera.Mode.Chase; i++) bc.Next();
            await Frames(5);
        }
        Object.Destroy(go);
        dnw.SetHour(hour0); dnw.SetWeather(w0, true); for (int i = 0; i < 4 && bc.mode != m0; i++) bc.Next();
        return "6 bus look captures";
    }

    static void Cap(Camera c, string path)
    {
        var rt = new RenderTexture(1600, 900, 24); var prev = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = prev;
        RenderTexture.active = rt; var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
        RenderTexture.active = null; File.WriteAllBytes(path, tex.EncodeToPNG()); Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
    }
}
