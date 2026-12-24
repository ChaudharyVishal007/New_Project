// Frame cost of the worn-road layer (PLAY MODE, title dismissed): layer off/on in off-on-on-off order, and the same with nothing changed (control).
//   unity command script run --file Tools/Graphics/RoadWearCost.cs --entry RoadWearCost.Run --args '[13000]' --timeout 120
using System.Collections.Generic; using System.Threading.Tasks; using BharatBus; using UnityEngine;
public static class RoadWearCost
{
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    public static async Task<string> Run(double at)
    {
        var layers = Object.FindObjectsByType<RoadWearLayer>(FindObjectsSortMode.None); if (layers.Length != 1) return "expected one layer, found " + layers.Length;
        var root = layers[0].gameObject; var bus = Object.FindFirstObjectByType<BusController>(); RoutePath.Main.Sample((float)at, 0, out var p, out var f); bus.ResetTo(p - Vector3.Cross(Vector3.up, f) * 1.6f, Quaternion.LookRotation(f));
        float t = Time.time + 3f; while (Time.time < t) await Task.Yield();
        // work = main thread without waiting for the screen; the limit in GRAPHICS_PERFORMANCE_BUDGETS.md section 4 is about work
        string[] names = { "main work", "render thread", "gpu", "wait" }; var diff = new List<double>[2, 4]; for (int i = 0; i < 8; i++) diff[i / 4, i % 4] = new List<double>(); var ft = new FrameTiming[1];
        async Task<double[]> M(bool on)
        {
            root.SetActive(on); await Frames(5); var l = new List<double>[4]; for (int i = 0; i < 4; i++) l[i] = new List<double>();
            for (int i = 0; i < 16; i++) { await Frames(1); FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) == 0) continue; l[0].Add(ft[0].cpuMainThreadFrameTime - ft[0].cpuMainThreadPresentWaitTime); l[1].Add(ft[0].cpuRenderThreadFrameTime); l[2].Add(ft[0].gpuFrameTime); l[3].Add(ft[0].cpuMainThreadPresentWaitTime); }
            var r = new double[4]; for (int i = 0; i < 4; i++) { l[i].Sort(); r[i] = l[i].Count > 0 ? l[i][l[i].Count / 2] : double.NaN; } return r;
        }
        double[] level = new double[4]; const int N = 28;
        for (int k = 0; k < N; k++) { bool real = k % 2 == 0; var a = await M(!real); var b = await M(true); var c = await M(true); var d = await M(!real); for (int i = 0; i < 4; i++) { diff[real ? 0 : 1, i].Add((b[i] + c[i] - a[i] - d[i]) / 2); level[i] += b[i] / N; } }
        root.SetActive(true); string Q(List<double> d) { d.Sort(); return $"{d[d.Count / 2]:+0.00;-0.00} ({d[d.Count / 4]:+0.00;-0.00}..{d[d.Count * 3 / 4]:+0.00;-0.00})"; }
        string o = $"{at:0} m, {layers[0].Shown} pieces, ms:"; for (int i = 0; i < 4; i++) o += $" | {names[i]} {level[i]:0.0}: layer {Q(diff[0, i])}, control {Q(diff[1, i])}"; return o;
    }
}
