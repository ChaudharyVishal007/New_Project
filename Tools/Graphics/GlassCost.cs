// Editor cost of the light interior and the automotive glass in the chase view (PLAY MODE; Editor numbers, not a phone). Cases alternate over five rounds; medians.
//   unity command script run --file Tools/Graphics/GlassCost.cs --entry GlassCost.Run --args '["<out.txt>"]'
using System.Collections.Generic; using System.Linq; using System.Threading.Tasks; using BharatBus; using Unity.Profiling; using UnityEngine;
public static class GlassCost
{
    public static async Task<string> Run(string outFile)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode"; Application.runInBackground = true;
        var bus = Object.FindFirstObjectByType<BusController>(); var bc = Object.FindFirstObjectByType<BusCamera>(); var iv = bus.GetComponent<InteriorVisibility>(); var m0 = bc.mode; int g = 0; while (bc.mode != BusCamera.Mode.Chase && g++ < 8) bc.Next();
        var rs = bus.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterials.Contains(bc.glassOutside) || r.sharedMaterials.Contains(bc.windscreenOutside)).ToArray(); var mats = rs.Select(r => r.sharedMaterials).ToArray();
        var lit = new Material(Shader.Find("Universal Render Pipeline/Lit")); lit.CopyPropertiesFromMaterial(Mods()); lit.SetColor("_BaseColor", new Color(0.02f, 0.025f, 0.03f, 0.82f)); lit.SetFloat("_Smoothness", 0.94f);
        using var tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"); using var bat = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count"); using var cpu = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread");
        var res = new Dictionary<string, List<double[]>> { ["old glass, empty body"] = new List<double[]>(), ["new glass, empty body"] = new List<double[]>(), ["new glass, light interior"] = new List<double[]>() };
        for (int round = 0; round < 5; round++) foreach (var k in res.Keys.ToArray())
        {
            for (int i = 0; i < rs.Length; i++) rs[i].sharedMaterials = k.StartsWith("old") ? mats[i].Select(m => m == bc.glassOutside || m == bc.windscreenOutside ? lit : m).ToArray() : mats[i];
            iv.Far.forceRenderingOff = !k.EndsWith("interior"); for (int f = 0; f < 15; f++) await Next();
            var a = new List<double[]>(); for (int f = 0; f < 50; f++) { await Next(); a.Add(new[] { tri.LastValue, bat.LastValue, cpu.LastValue / 1e6 }); }
            res[k].Add(Enumerable.Range(0, 3).Select(c => a.Select(x => x[c]).OrderBy(x => x).ElementAt(25)).ToArray());
        }
        for (int i = 0; i < rs.Length; i++) rs[i].sharedMaterials = mats[i]; iv.Far.forceRenderingOff = false; g = 0; while (bc.mode != m0 && g++ < 8) bc.Next(); Object.Destroy(lit);
        var o = res.Select(r => { double M(int c) => r.Value.Select(x => x[c]).OrderBy(x => x).ElementAt(2); return $"{r.Key}: {M(0):N0} triangles, {M(1):0} batches, main thread {M(2):0.00} ms"; }).ToArray();
        System.IO.File.WriteAllLines(outFile, o); return "PASS " + string.Join(" | ", o);
    }
    static Material Mods() => BharatBus.Mods.VehicleHost.I.transparentTemplate;
    static async Task Next() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); }
}
