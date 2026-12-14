// Graphics performance baseline + reference captures (PLAY MODE). Phase 1 of Docs/GRAPHICS_ROADMAP.md.
//   unity command editor.playmode start
//   unity command script run --file Tools/Audit/GraphicsBaseline.cs --entry GraphicsBaseline.Run --args '["<out dir>"]' --timeout 1200
// For every point on the real ISBT -> Kangra route and every MobileQuality profile: park the bus, put the camera
// at a FIXED chase pose (same pose every run, so later before/after captures match), let the frame settle, then
// average Unity's own counters over 90 frames. EDITOR numbers (Mac, Metal): not Android measurements.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BharatBus;
using Unity.Profiling;
using UnityEngine;

public static class GraphicsBaseline
{
    public static readonly float[] Points = { 150f, 2000f, 5000f, 8000f, 11000f, 12400f, 15000f, 17900f };
    static readonly string[] Counters = { "CPU Main Thread Frame Time", "CPU Render Thread Frame Time", "Batches Count", "SetPass Calls Count", "Draw Calls Count",
                                          "Triangles Count", "Vertices Count", "Shadow Casters Count", "Total Used Memory", "Texture Memory", "Mesh Memory", "GC Reserved Memory" };

    public static async Task<string> Run(string outDir)
    {
        Application.runInBackground = true;
        Directory.CreateDirectory(outDir);
        var route = RoutePath.Main; var bus = UnityEngine.Object.FindFirstObjectByType<BusController>(); var rb = bus.GetComponent<Rigidbody>();
        var cam = Camera.main; var bc = cam.GetComponent<BusCamera>();
        var csv = new StringBuilder("point_m,profile,frame_ms_avg,frame_ms_p95,cpu_main_ms,cpu_render_ms,batches,setpass,draw_calls,triangles,vertices,shadow_casters,total_used_mb,texture_mb,mesh_mb,gc_reserved_mb\n");
        var recs = Counters.ToDictionary(n => n, n => ProfilerRecorder.StartNew(n.Contains("Memory") ? ProfilerCategory.Memory : n.Contains("Thread") ? ProfilerCategory.Internal : ProfilerCategory.Render, n, 120));
        var profiles = (MobileQuality.Profile[])Enum.GetValues(typeof(MobileQuality.Profile));
        var startProfile = MobileQuality.Current;
        try
        {
            if (bc) bc.enabled = false;
            foreach (float s in Points)
            {
                route.Sample(s, -1.5f, out var p, out var f); f.y = 0; f.Normalize();
                bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f));
                await Frames(30); rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                foreach (var prof in profiles)
                {
                    MobileQuality.I.Apply(prof);
                    Pose(cam, bus.transform);
                    await Frames(45);                                   // settle: LODs, streaming, shadow maps
                    var dts = new List<float>(); var sums = Counters.ToDictionary(n => n, n => 0.0);
                    for (int i = 0; i < 90; i++)
                    {
                        Pose(cam, bus.transform);
                        await Frames(1);
                        dts.Add(Time.unscaledDeltaTime * 1000f);
                        foreach (var n in Counters) sums[n] += recs[n].LastValue;
                    }
                    double Avg(string n) => sums[n] / 90.0;
                    dts.Sort();
                    csv.AppendLine(string.Join(",", s.ToString("0"), prof, dts.Average().ToString("0.0"), dts[(int)(dts.Count * 0.95f)].ToString("0.0"),
                        (Avg(Counters[0]) / 1e6).ToString("0.00"), (Avg(Counters[1]) / 1e6).ToString("0.00"),
                        Avg("Batches Count").ToString("0"), Avg("SetPass Calls Count").ToString("0"), Avg("Draw Calls Count").ToString("0"),
                        Avg("Triangles Count").ToString("0"), Avg("Vertices Count").ToString("0"), Avg("Shadow Casters Count").ToString("0"),
                        (Avg("Total Used Memory") / 1048576).ToString("0"), (Avg("Texture Memory") / 1048576).ToString("0"), (Avg("Mesh Memory") / 1048576).ToString("0"), (Avg("GC Reserved Memory") / 1048576).ToString("0")));
                    if (prof == MobileQuality.Profile.Low || prof == MobileQuality.Profile.Ultra) Capture(cam, Path.Combine(outDir, $"route_{s:00000}m_{prof}.png"));
                }
            }
        }
        finally
        {
            foreach (var r in recs.Values) r.Dispose();
            MobileQuality.I.Apply(startProfile);
            if (bc) bc.enabled = true;
        }
        File.WriteAllText(Path.Combine(outDir, "baseline_editor.csv"), csv.ToString());
        return csv.ToString();
    }

    // ---------------- Milestone 1+: time-of-day and weather sweep
    static readonly (string name, float hour, int weather)[] Conditions_ =
        { ("morning", 8f, 0), ("midday", 12.5f, 0), ("golden", 17.4f, 0), ("sunset", 18.3f, 0), ("night", 21.5f, 0), ("rain", 11f, 1), ("mist", 9f, 2) };
    public static readonly float[] ConditionPoints = { 150f, 2000f, 12400f };

    /// <summary>3 views x 7 conditions x Low/High: captures + counters incl. GC allocation per frame. Needs DayNightWeather in the scene.</summary>
    public static async Task<string> Conditions(string outDir)
    {
        Application.runInBackground = true; Directory.CreateDirectory(outDir);
        var dnw = UnityEngine.Object.FindFirstObjectByType<DayNightWeather>();
        if (!dnw) return "NOT RUN: no DayNightWeather in the scene";
        var route = RoutePath.Main; var bus = UnityEngine.Object.FindFirstObjectByType<BusController>(); var rb = bus.GetComponent<Rigidbody>();
        var cam = Camera.main; var bc = cam.GetComponent<BusCamera>();
        var names = new[] { "CPU Main Thread Frame Time", "CPU Render Thread Frame Time", "Batches Count", "SetPass Calls Count", "Triangles Count", "Shadow Casters Count", "GC Allocated In Frame" };
        var recs = names.ToDictionary(n => n, n => ProfilerRecorder.StartNew(n.Contains("GC") ? ProfilerCategory.Memory : n.Contains("Thread") ? ProfilerCategory.Internal : ProfilerCategory.Render, n, 120));
        var csv = new StringBuilder("point_m,condition,profile,frame_ms_avg,cpu_main_ms,cpu_render_ms,batches,setpass,triangles,shadow_casters,gc_bytes_per_frame_avg,gc_bytes_per_frame_max\n");
        var startProfile = MobileQuality.Current; float startHour = dnw.hour; var startWeather = dnw.weather;
        try
        {
            if (bc) bc.enabled = false;
            foreach (float s in ConditionPoints)
            {
                route.Sample(s, -1.5f, out var p, out var f); f.y = 0; f.Normalize();
                bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f));
                await Frames(30); rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                foreach (var c in Conditions_)
                {
                    dnw.SetWeather((DayNightWeather.Weather)c.weather, instantWetness: true);
                    dnw.SetHour(c.hour);
                    foreach (var prof in new[] { MobileQuality.Profile.Low, MobileQuality.Profile.High })
                    {
                        MobileQuality.I.Apply(prof);
                        Pose(cam, bus.transform); await Frames(40);
                        var dts = new List<float>(); var sums = names.ToDictionary(n => n, n => 0.0); double gcMax = 0;
                        for (int i = 0; i < 60; i++)
                        {
                            Pose(cam, bus.transform); await Frames(1);
                            dts.Add(Time.unscaledDeltaTime * 1000f);
                            foreach (var n in names) sums[n] += recs[n].LastValue;
                            gcMax = Math.Max(gcMax, recs["GC Allocated In Frame"].LastValue);
                        }
                        double A(string n) => sums[n] / 60.0;
                        csv.AppendLine(string.Join(",", s.ToString("0"), c.name, prof, dts.Average().ToString("0.0"), (A(names[0]) / 1e6).ToString("0.00"), (A(names[1]) / 1e6).ToString("0.00"),
                            A("Batches Count").ToString("0"), A("SetPass Calls Count").ToString("0"), A("Triangles Count").ToString("0"), A("Shadow Casters Count").ToString("0"),
                            A("GC Allocated In Frame").ToString("0"), gcMax.ToString("0")));
                        Capture(cam, Path.Combine(outDir, $"cond_{s:00000}m_{c.name}_{prof}.png"));
                    }
                }
            }
        }
        finally
        {
            foreach (var r in recs.Values) r.Dispose();
            MobileQuality.I.Apply(startProfile); dnw.SetWeather(startWeather, true); dnw.SetHour(startHour);
            if (bc) bc.enabled = true;
        }
        File.WriteAllText(Path.Combine(outDir, "conditions_editor.csv"), csv.ToString());
        return csv.ToString();
    }

    /// <summary>The fixed reference camera: 16 m behind, 6 m above the bus, looking 25 m ahead of it.</summary>
    public static void Pose(Camera cam, Transform bus)
    {
        var fwd = Vector3.ProjectOnPlane(bus.forward, Vector3.up).normalized;
        cam.transform.position = bus.position - fwd * 16f + Vector3.up * 6f;
        cam.transform.LookAt(bus.position + fwd * 25f + Vector3.up * 1.5f);
    }

    public static void Capture(Camera cam, string path, int w = 1600, int h = 900)
    {
        var rt = new RenderTexture(w, h, 24); var prev = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = prev; RenderTexture.active = null; UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(tex);
    }

    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
}
