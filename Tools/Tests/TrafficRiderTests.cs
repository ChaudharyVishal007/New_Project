// Fleet audit T3 (Edit or Play mode): two-wheeler riders are coloured from the people cells of the traffic palette, not
// black blocks.
//   unity command script run --file Tools/Tests/TrafficRiderTests.cs --entry TrafficRiderTests.Run --timeout 120
// The rider is merged into the Body mesh's palette submesh (material 1, traffic_palette). For each two-wheeler prefab:
//   R1 the helmet, shirt, trousers and skin cells are all used (the old riders had none of them),
//   R2 no palette vertex sits on UV (0, 0) (the old riders' faces lost their UVs in the join and all sampled that corner),
//   R3 the rider is a figure, not boxes: the palette submesh has at least 300 more triangles than the bike alone needs.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class TrafficRiderTests
{
    static readonly (string name, int cx, int cy)[] RiderCells = { ("helmet", 7, 1), ("shirt", 5, 1), ("trousers", 6, 1), ("skin", 4, 1) };
    // palette-submesh triangles of each bike without its rider (counted from the conversion, 2026-12-22)
    static readonly Dictionary<string, int> BikeOnly = new Dictionary<string, int> { { "Scooter", 378 }, { "SportBike", 296 }, { "Cruiser", 1071 } };

    public static string Run()
    {
        int pass = 0, fail = 0; var lines = new List<string>();
        void Check(bool ok, string what) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {what}"); }
        foreach (var n in BikeOnly.Keys)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/BharatBus/Art/Traffic/Living/Traffic_{n}.prefab");
            if (!go) { Check(false, $"{n}: prefab missing"); continue; }
            var body = go.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == "Body");
            var mr = body ? body.GetComponent<MeshRenderer>() : null;
            if (!body || !mr || body.sharedMesh.subMeshCount < 2) { Check(false, $"{n}: no Body palette submesh"); continue; }
            var m = body.sharedMesh; var uv = m.uv; var tris = m.GetTriangles(1); var idx = tris.Distinct().ToArray();
            var tex = mr.sharedMaterials[1] ? mr.sharedMaterials[1].mainTexture : null;
            Vector2Int Cell(Vector2 u) => new Vector2Int(Mathf.FloorToInt(u.x * 8f), Mathf.FloorToInt((1f - u.y) * 8f));
            var used = new HashSet<Vector2Int>(idx.Select(i => Cell(uv[i])));
            var missing = RiderCells.Where(c => !used.Contains(new Vector2Int(c.cx, c.cy))).Select(c => c.name).ToList();
            Check(tex && tex.name == "traffic_palette" && missing.Count == 0, $"R1 {n}: rider colours used (missing: {(missing.Count == 0 ? "none" : string.Join(", ", missing))}; texture {(tex ? tex.name : "none")})");
            int corner = idx.Count(i => uv[i].sqrMagnitude < 1e-8f);
            Check(corner == 0, $"R2 {n}: palette vertices on UV (0,0): {corner}");
            int extra = tris.Length / 3 - BikeOnly[n];
            Check(extra >= 300, $"R3 {n}: rider triangles {extra} (need >= 300)");
        }
        return $"Traffic rider tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
