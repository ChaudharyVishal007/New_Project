// Forest species, impostors and ground cover (PLAY MODE), P1-07.
//   unity command script run --file Tools/Tests/VegetationTests.cs --entry VegetationTests.Run --timeout 300
// Restores the graphics profile at the end. Editor checks only.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class VegetationTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        var all = UnityEngine.Object.FindObjectsByType<ForestRenderer>(FindObjectsSortMode.None);
        var forest = all.FirstOrDefault(f => f.name == "Forest"); var gc = all.FirstOrDefault(f => f.name == "GroundCover");
        Check("01 forest has 4 species incl. broadleaf", forest && forest.prototypes.Length == 4 && forest.prototypes.Any(p => p.name == "Broadleaf"),
              forest ? string.Join(", ", forest.prototypes.Select(p => p.name)) : "missing");
        if (forest)
        {
            bool imp = forest.prototypes.All(p => p.lod1 && p.lod1.GetIndexCount(0) / 3 == 6 && p.mats1.Length == 1 && p.mats1[0] == forest.prototypes[0].mats1[0]);
            Check("02 far trees are 6-triangle impostors sharing one material", imp, string.Join(", ", forest.prototypes.Select(p => $"{p.name} {p.lod1.GetIndexCount(0) / 3} tris")));
        }
        Check("03 ground cover renderer present", gc && gc.data && gc.prototypes.Length == 3, gc ? $"{gc.prototypes.Length} prototypes, {gc.TotalTrees:N0} instances" : "missing");
        if (!gc) return Summary();

        // every instance must stand on terrain (not road, building or prop): raycast a deterministic sample
        var raw = gc.data.bytes; int o = 8;
        float chunk = BitConverter.ToSingle(raw, o); o += 4; float ox = BitConverter.ToSingle(raw, o); o += 4; float oz = BitConverter.ToSingle(raw, o); o += 4;
        int cols = BitConverter.ToInt32(raw, o); o += 4; int rows = BitConverter.ToInt32(raw, o); o += 4;
        int nC = cols * rows; var cnt = new int[nC]; for (int i = 0; i < nC; i++) { cnt[i] = BitConverter.ToUInt16(raw, o); o += 6; }
        int rec = o, sampled = 0, onTerrain = 0; string bad = "";
        var shift = FloatingOrigin.TotalOffset;   // zero today: no FloatingOrigin in the scene
        for (int c = 0; c < nC; c++)
        {
            float cx = ox + (c % cols) * chunk, cz = oz + (c / cols) * chunk;
            for (int i = 0; i < cnt[c]; i++, rec += 7)
            {
                if ((rec / 7) % 40 != 0) continue;
                float x = cx + BitConverter.ToUInt16(raw, rec) / 65535f * chunk, z = cz + BitConverter.ToUInt16(raw, rec + 2) / 65535f * chunk;
                sampled++;
                var hits = Physics.RaycastAll(new Vector3(x, 3000f, z) - shift, Vector3.down, 6000f, ~0, QueryTriggerInteraction.Ignore);
                var first = hits.OrderBy(h => h.distance).FirstOrDefault();
                if (first.collider is TerrainCollider) onTerrain++; else if (bad.Length < 120) bad += $"({x:0},{z:0}:{(first.collider ? first.collider.name : "none")}) ";
            }
        }
        Check("04 ground cover stands on terrain only (sample of 1/40)", sampled > 1000 && onTerrain == sampled, $"{onTerrain}/{sampled} on terrain {bad}");

        var startProfile = MobileQuality.Current;
        MobileQuality.I.Apply(MobileQuality.Profile.Low); await Frames(5);
        int lowCalls = gc.LastDrawCalls;
        MobileQuality.I.Apply(MobileQuality.Profile.Medium); await Frames(5);
        int medCalls = gc.LastDrawCalls, medInst = gc.LastVisibleInstances;
        MobileQuality.I.Apply(startProfile); await Frames(3);
        Check("05 ground cover off on Low, drawn on Medium", lowCalls == 0 && medCalls > 0, $"Low {lowCalls} calls; Medium {medCalls} calls, {medInst} instances");
        return Summary();
    }

    static string Summary() => $"Vegetation tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
