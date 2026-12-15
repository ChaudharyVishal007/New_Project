// Traffic captures (PLAY MODE): lets traffic run, then frames the busiest stretch near the player from three angles.
//   unity command script run --file Tools/Graphics/TrafficCapture.cs --entry TrafficCapture.Run --args '["<out dir>"]' --timeout 300
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class TrafficCapture
{
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    public static async Task<string> Run(string outDir)
    {
        Application.runInBackground = true; Directory.CreateDirectory(outDir);
        TrafficSpawner.SetDensity(TrafficSpawner.Density.Normal);
        float t0 = Time.time; while (Time.time < t0 + 8f) await Frames(1);
        var route = RoutePath.Main; var all = TrafficVehicle.All.Where(v => v && v.isActiveAndEnabled).ToList();
        // busiest 120 m window
        float best = all[0].s; int bestN = 0;
        foreach (var v in all) { int n = all.Count(o => Mathf.Abs(o.s - v.s) < 60f); if (n > bestN) { bestN = n; best = v.s; } }
        var go = new GameObject("TrafficCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 55f;
        int k = 0;
        foreach (var (ds, lat, h) in new[] { (-35f, 9f, 6f), (30f, -8f, 5f), (-10f, 2.5f, 14f) })
        {
            route.Sample(best + ds, lat, out var p, out _); route.Sample(best, 0f, out var look, out _);
            go.transform.position = p + Vector3.up * h; go.transform.LookAt(look + Vector3.up * 1f);
            var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; RenderTexture.active = rt;
            var t = new Texture2D(1600, 900, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); t.Apply();
            File.WriteAllBytes(Path.Combine(outDir, $"traffic_{k++}.png"), t.EncodeToPNG()); RenderTexture.active = null; Object.Destroy(rt); Object.Destroy(t);
        }
        Object.Destroy(go);
        return $"{bestN} vehicles within 60 m of s={best:0}";
    }
}
