// Frame cost of all the people (PLAY MODE, title dismissed): people hidden/shown in off-on-on-off order, at the start stand and at a mid-route stop; and pictures from fixed cameras.
//   unity command script run --file Tools/Graphics/PeopleCost.cs --entry PeopleCost.Cost  --timeout 170
//   unity command script run --file Tools/Graphics/PeopleCost.cs --entry PeopleCost.Shots --args '["<dir>","before"]' --timeout 170
using System.Collections.Generic; using System.IO; using System.Linq; using System.Threading.Tasks; using BharatBus; using UnityEngine;
public static class PeopleCost
{
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }
    static BusStop Mid() => BusStop.All.Where(s => s.stopType == StopType.BusStop && s.Index > 1 && s.Index < BusStop.All.Count - 2).OrderBy(s => Mathf.Abs(s.Index - BusStop.All.Count / 2)).First();
    static void Put(BusController bus, float s) { RoutePath.Main.Sample(s, -1.6f, out var p, out var f); f.y = 0f; bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f.normalized)); }

    static async Task<string> At(BusController bus, string name, float s)
    {
        Put(bus, s); await Seconds(4f);
        var ft = new FrameTiming[1]; var d = new List<double>[4]; for (int i = 0; i < 4; i++) d[i] = new List<double>();
        async Task<double[]> M(bool on)
        {
            var figs = Object.FindObjectsByType<PersonFigure>(FindObjectsSortMode.None); foreach (var p in figs) { p.enabled = on; foreach (var r in p.GetComponentsInChildren<Renderer>(true)) r.enabled = on; }
            await Frames(5); var l = new List<double>[4]; for (int i = 0; i < 4; i++) l[i] = new List<double>();
            for (int i = 0; i < 14; i++) { await Frames(1); FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) == 0) continue; l[0].Add(ft[0].cpuMainThreadFrameTime - ft[0].cpuMainThreadPresentWaitTime); l[1].Add(ft[0].cpuRenderThreadFrameTime); l[2].Add(UnityEditor.UnityStats.batches); l[3].Add(UnityEditor.UnityStats.triangles); }
            return l.Select(x => { x.Sort(); return x.Count > 0 ? x[x.Count / 2] : double.NaN; }).ToArray();
        }
        double bat = 0, tri = 0; const int N = 14;
        for (int k = 0; k < N; k++) { var a = await M(false); var b = await M(true); var c = await M(true); var e = await M(false); for (int i = 0; i < 4; i++) d[i].Add((b[i] + c[i] - a[i] - e[i]) / 2); bat += b[2] / N; tri += b[3] / N; }
        await M(true); string Q(List<double> x, string f) { x.Sort(); return $"{x[x.Count / 2].ToString(f)} ({x[x.Count / 4].ToString(f)}..{x[x.Count * 3 / 4].ToString(f)})"; }
        int n = Object.FindObjectsByType<PersonFigure>(FindObjectsSortMode.None).Length;
        return $"{name}: {n} people active; frame {bat:0} batches, {tri:0} triangles; people cost: main {Q(d[0], "0.00")} ms, render thread {Q(d[1], "0.00")} ms, batches {Q(d[2], "0")}, triangles {Q(d[3], "0")}";
    }

    public static async Task<string> Cost()
    {
        var bus = Object.FindFirstObjectByType<BusController>(); Application.runInBackground = true; float home = RouteTracker.Player.RouteS;
        string a = await At(bus, "start stand", home); var st = Mid(); return a + "\n" + await At(bus, st.stopName + $" ({st.RouteS:0} m)", st.RouteS - 40f);
    }

    // a live camera for a few frames, so terrain and detail levels are drawn for this spot and not for the driver's
    static async Task Save(Vector3 eye, Vector3 look, float fov, string path)
    {
        var go = new GameObject("PeopleCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.fieldOfView = fov; cam.nearClipPlane = 0.1f; go.transform.position = eye; go.transform.LookAt(look);
        var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.enabled = true; await Frames(4); RenderTexture.active = rt; var t = new Texture2D(1600, 900, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG()); RenderTexture.active = null; cam.targetTexture = null; Object.Destroy(go); Object.Destroy(rt); Object.Destroy(t);
    }

    public static async Task<string> Shots(string dir, string tag)
    {
        Directory.CreateDirectory(dir); Application.runInBackground = true; var bus = Object.FindFirstObjectByType<BusController>(); var st = Mid(); var log = "";
        if (tag.Contains("clear")) { Object.FindFirstObjectByType<DayNightWeather>().SetWeather(DayNightWeather.Weather.Clear, true); await Seconds(1f); }
        for (int i = 0; i < 12 && st.waiting.Count < 6; i++) st.SpawnWaiting();
        foreach (float before in new[] { 45f, 25f, 6f })
        {
            Put(bus, st.RouteS - before); var rb = bus.GetComponent<Rigidbody>(); float end = Time.time + 3f;
            RoutePath.Main.Sample(st.RouteS - before, -1.6f, out var hp, out var hf); hf.y = 0f; hf.Normalize();
            while (Time.time < end) { if (before > 10f) { if (Vector3.Distance(rb.position, hp) > 4f) bus.ResetTo(hp + Vector3.up * 0.3f, Quaternion.LookRotation(hf)); rb.linearVelocity = hf * 5.5f; } await Frames(1); }
            var ps = st.waiting.Where(w => w).ToList(); if (ps.Count == 0) return "nobody waiting at " + st.stopName; var c = ps.Aggregate(Vector3.zero, (q, w) => q + w.transform.position) / ps.Count;
            RoutePath.Main.Sample(st.RouteS, 0f, out var rp, out var rf); var road = rp - c; road.y = 0f; road.Normalize(); rf.y = 0f; rf.Normalize();
            await Save(c + road * (before > 10f ? 5.5f : 3.4f) + rf * (before > 10f ? -2.5f : 3.0f) + Vector3.up * 1.65f, c + Vector3.up * 1.0f, 50f, $"{dir}/{tag}_stop_{before:0}m.png");
            if (before > 40f) await Save(bus.transform.position + hf * 5f + Vector3.up * 2.4f, c + Vector3.up, 35f, $"{dir}/{tag}_driver.png");
            log += $"{before:0} m: {ps.Count} waiting; ";
        }
        return st.stopName + ": " + log;
    }

    /// <summary>All twelve side by side on the road: standing, mid-step and waving; and how far each shoe sole is from the ground.</summary>
    public static async Task<string> Lineup(string dir, string tag)
    {
        Directory.CreateDirectory(dir); Application.runInBackground = true; await Seconds(2f); Object.FindFirstObjectByType<DayNightWeather>().SetWeather(DayNightWeather.Weather.Clear, true);
        var bus = Object.FindFirstObjectByType<BusController>(); var st = Mid(); Put(bus, st.RouteS - 30f); await Seconds(2f); var log = new System.Text.StringBuilder();
        float Sole(PersonFigure f) { var r = f.GetComponentsInChildren<SkinnedMeshRenderer>().First(x => x.name.EndsWith("LOD0")); var m = new Mesh(); r.BakeMesh(m, true); float lo = r.bounds.max.y; if (m.isReadable) foreach (var v in m.vertices) lo = Mathf.Min(lo, r.transform.TransformPoint(v).y); Object.Destroy(m); return lo; }
        foreach (var w in st.waiting.Where(w => w))
        {
            var p = w.transform.position; string col = Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var h, 5f, ~0, QueryTriggerInteraction.Ignore) ? $"{h.collider.name} {h.point.y - p.y:+0.00;-0.00}" : "none"; float terr = float.NaN;
            foreach (var t in Terrain.activeTerrains) { var q = p - t.transform.position; var sz = t.terrainData.size; if (q.x >= 0 && q.z >= 0 && q.x <= sz.x && q.z <= sz.z) terr = t.SampleHeight(p) + t.transform.position.y; }
            log.AppendLine($"{w.name}: sole {Sole(w.figure) - p.y:+0.00;-0.00}, collider under {col}, terrain {terr - p.y:+0.00;-0.00}");
        }
        var pf = Object.FindFirstObjectByType<StandCrowd>().prefabs; RoutePath.Main.Sample(st.RouteS + 25f, 0f, out var c, out var f); f.y = 0f; f.Normalize(); var side = Vector3.Cross(Vector3.up, f); var fs = new List<PersonFigure>();
        for (int i = 0; i < pf.Length; i++) { var p = c + f * ((i % 6 - 2.5f) * 0.95f); if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var h, 6f, ~0, QueryTriggerInteraction.Ignore)) p = h.point; fs.Add(Object.Instantiate(pf[i], p, Quaternion.LookRotation(Quaternion.Euler(0f, 25f, 0f) * side))); }
        for (int set = 0; set < 2; set++) foreach (string pose in new[] { "stand", "walk", "hail" })
        {
            for (int i = 0; i < fs.Count; i++) { fs[i].gameObject.SetActive(i / 6 == set); fs[i].Hail(pose == "hail", i % 2); }
            for (int k = 0; k < 40; k++) { foreach (var x in fs) if (x.gameObject.activeSelf) x.Tick(pose == "walk" ? 1.3f : 0f, 0.026f + 0.0011f * fs.IndexOf(x)); await Frames(1); }
            await Save(c + side * 5.6f + Vector3.up * 1.35f, c + Vector3.up * 0.95f, 32f, $"{dir}/{tag}_{(set == 0 ? "men" : "women")}_{pose}.png");
        }
        foreach (var x in fs) Object.Destroy(x.gameObject); return log.ToString();
    }
}
