// Steady-state GC allocation hunt (PLAY MODE). Performance standard: 0 B/frame in steady driving.
//   unity command script run --file Tools/Audit/GcHunt.cs --entry GcHunt.Run --timeout 600
// Measures "GC Allocated In Frame" (bytes, averaged over 120 frames) with everything running, then with each
// MonoBehaviour type in the scene disabled in turn, and with ALL project behaviours disabled (the Editor's own floor:
// Editor-side allocations are counted in Play Mode and do not exist in a player build). EDITOR numbers only.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;

public static class GcHunt
{
    static async Task<double> Measure(ProfilerRecorder rec, int frames = 120)
    {
        for (int i = 0; i < 20; i++) await Frame();   // settle after a change
        double sum = 0;
        for (int i = 0; i < frames; i++) { await Frame(); sum += rec.LastValue; }
        return sum / frames;
    }

    static async Task Frame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        Application.runInBackground = true;
        using var rec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        var sb = new StringBuilder();
        double all = await Measure(rec);
        sb.AppendLine($"all running: {all:0} B/frame");

        var byType = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(b => b.enabled && b.GetType().Namespace != null && b.GetType().Namespace.StartsWith("BharatBus"))
            .GroupBy(b => b.GetType()).ToList();

        var rows = new List<(string, double)>();
        foreach (var g in byType)
        {
            foreach (var b in g) b.enabled = false;
            double v = await Measure(rec, 60);
            foreach (var b in g) if (b) b.enabled = true;
            rows.Add(($"{g.Key.Name} (x{g.Count()})", all - v));
        }
        foreach (var r in rows.OrderByDescending(r => r.Item2)) sb.AppendLine($"  disabling {r.Item1,-32} saves {r.Item2,8:0} B/frame");

        foreach (var g in byType) foreach (var b in g) b.enabled = false;
        double floor = await Measure(rec);
        foreach (var g in byType) foreach (var b in g) if (b) b.enabled = true;
        sb.AppendLine($"all BharatBus behaviours disabled (Editor + engine floor): {floor:0} B/frame");
        return sb.ToString();
    }
}
