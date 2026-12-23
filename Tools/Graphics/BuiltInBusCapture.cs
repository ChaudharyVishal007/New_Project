// Built-in vehicle captures (PLAY MODE), P5-02: the HRTC bus, Hill Midi and Hill Ordinary from the same fixed poses by day,
// plus the cabin view of each new bus.
//   unity command script run --file Tools/Graphics/BuiltInBusCapture.cs --entry BuiltInBusCapture.Run --args '["<out dir>", 12400]' --timeout 600
// Restores the vehicle, hour, weather and camera mode it found.
using System.IO;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;

public static class BuiltInBusCapture
{
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    public static async Task<string> Run(string outDir, float routeS)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        Application.runInBackground = true; Directory.CreateDirectory(outDir);
        var host = VehicleHost.I; var bus = host.GetComponent<BusController>(); var rb = bus.GetComponent<Rigidbody>();
        var dnw = DayNightWeather.I; var bc = Object.FindFirstObjectByType<BusCamera>();
        float hour0 = dnw.hour; var w0 = dnw.weather; var m0 = bc.mode; string v0 = host.ActiveId;
        dnw.SetWeather(DayNightWeather.Weather.Clear, true); dnw.SetHour(10.5f);
        var go = new GameObject("BusCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 50f;
        int n = 0;
        foreach (var id in new[] { ModSchema.BuiltInId, "hill_midi", "hill_ordinary", "shimla_ordinary" })
        {
            host.Select(id);
            RoutePath.Main.Sample(routeS, -1.5f, out var p, out var f); f.y = 0; f.Normalize();
            bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f)); await Frames(40); rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
            var t = bus.transform;
            go.transform.position = t.TransformPoint(new Vector3(-6f, 2.6f, 11f)); go.transform.LookAt(t.TransformPoint(new Vector3(0, 1.6f, 2f)));
            Cap(cam, Path.Combine(outDir, $"bus_{id}_front.png"));
            go.transform.position = t.TransformPoint(new Vector3(6.5f, 2.4f, -11f)); go.transform.LookAt(t.TransformPoint(new Vector3(0, 1.6f, -2f)));
            Cap(cam, Path.Combine(outDir, $"bus_{id}_rear.png")); n += 2;
            if (id != ModSchema.BuiltInId)
            {
                for (int i = 0; i < 4 && bc.mode != BusCamera.Mode.Cabin; i++) bc.Next();
                await Frames(10); Cap(Camera.main, Path.Combine(outDir, $"bus_{id}_cabin.png")); n++;
                for (int i = 0; i < 4 && bc.mode != BusCamera.Mode.Chase; i++) bc.Next();
                await Frames(5);
            }
        }
        Object.Destroy(go);
        host.Select(v0); dnw.SetHour(hour0); dnw.SetWeather(w0, true); for (int i = 0; i < 4 && bc.mode != m0; i++) bc.Next();
        return $"{n} bus captures";
    }

    static void Cap(Camera c, string path)
    {
        var rt = new RenderTexture(1600, 900, 24); var prev = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = prev;
        RenderTexture.active = rt; var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
        RenderTexture.active = null; File.WriteAllBytes(path, tex.EncodeToPNG()); Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
    }
}
