// Editor cost (PLAY MODE) of the roadside guard collision shapes: main-thread and physics time with the bus driving past
// barriers, guards on and off in turn, three rounds, medians. EDITOR numbers, not a phone.
//   unity command script run --file Tools/Graphics/RoadGuardCost.cs --entry RoadGuardCost.Run --timeout 200
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using Unity.Profiling;
using UnityEngine;

public static class RoadGuardCost
{
    static float Med(List<double> l) { l.Sort(); return l.Count > 0 ? (float)l[l.Count / 2] : 0f; }
    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        Application.runInBackground = true;
        var guards = Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).Where(c => c.name.StartsWith("RoadProps_")).ToArray();
        var bus = Object.FindFirstObjectByType<BusController>(); var route = RoutePath.Main; var body = bus.GetComponent<Rigidbody>(); string r = $"{guards.Length} guard colliders\n";
        using var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 4); using var phys = ProfilerRecorder.StartNew(ProfilerCategory.Physics, "Physics.Simulate", 4);
        using var bat = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 4); using var tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 4);
        try
        {
            foreach (float s in new[] { 3465f, 7565f, 12600f })
            {
                var m = new[] { new List<double>(), new List<double>() }; var p = new[] { new List<double>(), new List<double>() }; double b = 0, t = 0;
                for (int round = 0; round < 3; round++) for (int on = 0; on < 2; on++)
                {
                    foreach (var g in guards) g.enabled = on == 1;
                    route.Sample(s, -1.7f, out var q, out var f); f.y = 0; f.Normalize(); bus.ResetTo(q + Vector3.up * 0.4f, Quaternion.LookRotation(f));
                    float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 1.5f) await Task.Yield();
                    body.linearVelocity = f * 6f;
                    for (int i = 0; i < 60; i++) { int fr = Time.frameCount; while (Time.frameCount == fr) await Task.Yield(); m[on].Add(main.LastValue / 1e6); if (phys.Valid && phys.LastValue > 0) p[on].Add(phys.LastValue / 1e6); }
                    b = bat.LastValue; t = tri.LastValue;
                }
                r += $"s {s:0}: main thread off {Med(m[0]):0.00} on {Med(m[1]):0.00} ms; physics off {Med(p[0]):0.000} on {Med(p[1]):0.000} ms ({p[1].Count} samples); batches {b:0}, triangles {t:0}\n";
            }
        }
        finally { foreach (var g in guards) g.enabled = true; }
        return r;
    }
}
