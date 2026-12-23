// Tyre-to-road gap and drawing cost of every built-in bus (PLAY MODE, Editor numbers), with one low close-up per bus.
//   unity command script run --file Tools/Graphics/BusGroundCheck.cs --entry BusGroundCheck.Run --args '["<out dir>", 12400]' --timeout 200
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using Unity.Profiling;
using UnityEngine;

public static class BusGroundCheck
{
    static async Task Wait(float s) { float t = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < t) await Task.Yield(); }
    public static async Task<string> Run(string dir, float s)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        Application.runInBackground = true; Directory.CreateDirectory(dir); var host = VehicleHost.I; var bus = host.GetComponent<BusController>(); var rb = bus.GetComponent<Rigidbody>(); string v0 = host.ActiveId, r = "";
        using var bat = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 4); using var tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 4);
        var go = new GameObject("GroundCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 40f;
        try
        {
            foreach (var id in new[] { ModSchema.BuiltInId }.Concat(ModRegistry.BuiltInProfiles))
            {
                host.Select(id); RoutePath.Main.Sample(s, -1.5f, out var p, out var f); f.y = 0; bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f.normalized)); await Wait(4f);
                r += $"{id}: speed {rb.linearVelocity.magnitude:0.00}, gap cm";
                foreach (var a in bus.axles) foreach (var w in new[] { a.left, a.right })
                {
                    if (!w) continue; bool g = w.GetGroundHit(out var hit); w.GetWorldPose(out var c, out _);
                    var near = bus.GetComponentsInChildren<MeshRenderer>().Where(m => m.enabled && m.gameObject.activeInHierarchy && Vector3.Distance(m.bounds.center, c) < 0.45f && m.bounds.size.y > w.radius * 1.6f && m.bounds.size.y < w.radius * 2.6f).ToList();
                    float low = near.Count > 0 ? near.Min(m => m.bounds.min.y) : float.NaN; r += $" {(g ? (low - hit.point.y) * 100f : float.NaN):0.0}";
                }
                r += $"; batches {bat.LastValue}, triangles {tri.LastValue}\n";
                var t = bus.transform; go.transform.position = t.TransformPoint(new Vector3(-4.2f, 0.5f, 4.6f)); go.transform.LookAt(t.TransformPoint(new Vector3(-0.9f, 0.5f, 2.2f)));
                var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; RenderTexture.active = rt; var x = new Texture2D(1280, 720, TextureFormat.RGB24, false); x.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); x.Apply(); RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, $"wheel_{id}.png"), x.EncodeToPNG()); Object.Destroy(x); rt.Release(); Object.Destroy(rt);
            }
        }
        finally { Object.Destroy(go); host.Select(v0); }
        return r;
    }
}
