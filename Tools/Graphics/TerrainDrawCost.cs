// Cost of exact terrain drawing against Unity's instanced drawing, which draws the ground up to 35 cm too high (PLAY MODE, title dismissed). A-B-B-A order.
//   unity command script run --file Tools/Graphics/TerrainDrawCost.cs --entry TerrainDrawCost.Run --timeout 170
using System.Collections.Generic; using System.Linq; using System.Threading.Tasks; using BharatBus; using UnityEngine;
public static class TerrainDrawCost
{
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }
    public static async Task<string> Run()
    {
        Application.runInBackground = true; var K = Terrain.activeTerrains.First(t => t.name == "Terrain_Kangra"); bool was = K.drawInstanced; var bus = Object.FindFirstObjectByType<BusController>(); var ft = new FrameTiming[1]; var o = new System.Text.StringBuilder(); var R = RoutePath.Main;
        foreach (float s in new[] { 1740f, 7000f, 13000f })
        {
            R.Sample(s, -1.6f, out var p, out var f); f.y = 0f; bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f.normalized)); await Seconds(4f);
            var d = new List<double>[5]; for (int i = 0; i < 5; i++) d[i] = new List<double>(); double lvl = 0, bat = 0, tri = 0;
            async Task<double[]> M(bool fast)
            {
                K.drawInstanced = fast; await Frames(6); var l = new List<double>[5]; for (int i = 0; i < 5; i++) l[i] = new List<double>();
                for (int i = 0; i < 12; i++) { await Frames(1); FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) == 0) continue; l[0].Add(ft[0].cpuMainThreadFrameTime - ft[0].cpuMainThreadPresentWaitTime); l[1].Add(ft[0].cpuRenderThreadFrameTime); l[2].Add(ft[0].gpuFrameTime); l[3].Add(UnityEditor.UnityStats.batches); l[4].Add(UnityEditor.UnityStats.triangles); }
                return l.Select(x => { x.Sort(); return x.Count > 0 ? x[x.Count / 2] : double.NaN; }).ToArray();
            }
            const int N = 12; for (int k = 0; k < N; k++) { var a = await M(true); var b = await M(false); var c = await M(false); var e = await M(true); for (int i = 0; i < 5; i++) d[i].Add((b[i] + c[i] - a[i] - e[i]) / 2); lvl += a[0] / N; bat += a[3] / N; tri += a[4] / N; }
            string Q(List<double> x, string q) { x.Sort(); return $"{x[x.Count / 2].ToString(q)} ({x[x.Count / 4].ToString(q)}..{x[x.Count * 3 / 4].ToString(q)})"; }
            o.AppendLine($"{s:0} m: main {lvl:0.0} ms, {bat:0} batches, {tri:0} tris; exact drawing adds: main {Q(d[0], "0.00")} ms, render thread {Q(d[1], "0.00")} ms, gpu {Q(d[2], "0.00")} ms, batches {Q(d[3], "0")}, triangles {Q(d[4], "0")}");
        }
        K.drawInstanced = was;
        var st = BusStop.All.First(b => b.osmId == 13810133633); foreach (var w in st.waiting) if (w) { var hits = Physics.OverlapCapsule(w.transform.position + Vector3.up * 0.45f, w.transform.position + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore); o.AppendLine($"  {w.name}: touching {(hits.Length == 0 ? "nothing" : string.Join(", ", hits.Select(h => h.name)))}"); }
        return o.ToString();
    }
}
