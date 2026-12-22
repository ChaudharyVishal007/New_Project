// Fleet audit T2 (Edit or Play mode): traffic indicator and added tail lamps sit on the bodywork, not in the air.
//   unity command script run --file Tools/Tests/TrafficLampTests.cs --entry TrafficLampTests.Run --timeout 300
// For every separate lamp piece of the indicator slots (materials 2 and 3 of the Lamps mesh) of each traffic prefab, the
// distance from the piece's nearest corner to the nearest triangle of the vehicle's own parts (body, fork, wheels; not lamps or LODs) (exact point-triangle distance; Collider.
// ClosestPoint does not work on non-convex mesh colliders and returned 0 for every lamp) must be at most 3 cm.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class TrafficLampTests
{
    /// <summary>Distance from p to triangle abc: the face when p projects inside it, otherwise the nearest edge.</summary>
    static float PointTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 n = Vector3.Cross(b - a, c - a); float nn = n.sqrMagnitude;
        if (nn > 1e-12f)
        {
            Vector3 q = p - n * (Vector3.Dot(p - a, n) / nn);   // projection on the plane
            // inside when q is on the same side of all three edges
            if (Vector3.Dot(Vector3.Cross(b - a, q - a), n) >= 0 && Vector3.Dot(Vector3.Cross(c - b, q - b), n) >= 0 && Vector3.Dot(Vector3.Cross(a - c, q - c), n) >= 0)
                return (p - q).magnitude;
        }
        return Mathf.Min(Segment(p, a, b), Mathf.Min(Segment(p, b, c), Segment(p, c, a)));
    }
    static float Segment(Vector3 p, Vector3 a, Vector3 b) { Vector3 ab = b - a; float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0; return (p - (a + ab * t)).magnitude; }

    public static string Run()
    {
        int pass = 0, fail = 0; var lines = new List<string>(); float worstAll = 0f;
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/BharatBus/Art/Traffic/Living" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid); var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = Object.Instantiate(prefab); go.hideFlags = HideFlags.HideAndDontSave; go.transform.position = new Vector3(5000f, 4000f, 5000f);
            try
            {
                var body = go.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == "Body");
                var lamps = go.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == "Lamps");
                if (!body || !lamps) { lines.Add($"SKIP {prefab.name}: no Body / Lamps"); continue; }
                // the vehicle's own parts (body, fork, steering, LOD0 pieces), not the lamps or lower LODs: two-wheeler indicators sit on the fork
                var parts = go.GetComponentsInChildren<MeshFilter>(true).Where(f => f != lamps && f.sharedMesh && !f.name.Contains("_LOD")).ToList();
                var bvL = new List<Vector3>(); var btL = new List<int>();
                foreach (var f in parts) { int o = bvL.Count; bvL.AddRange(f.sharedMesh.vertices.Select(q => f.transform.TransformPoint(q))); btL.AddRange(f.sharedMesh.triangles.Select(i => i + o)); }
                var bv = bvL.ToArray(); var bt = btL.ToArray();
                var m = lamps.sharedMesh; var v = m.vertices; float worst = 0f; int pieces = 0;
                for (int sm = 2; sm < Mathf.Min(4, m.subMeshCount); sm++)
                {
                    // separate pieces: group triangle vertices by connectivity (shared positions)
                    var tris = m.GetTriangles(sm); var parent = new Dictionary<int, int>();
                    int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
                    var byPos = new Dictionary<Vector3Int, int>();
                    int Key(int i) { var k = Vector3Int.RoundToInt(v[i] * 1000f); if (!byPos.TryGetValue(k, out int r)) { byPos[k] = i; parent[i] = i; r = i; } return r; }
                    for (int i = 0; i < tris.Length; i += 3) { int a = Key(tris[i]), b = Key(tris[i + 1]), c = Key(tris[i + 2]); parent[Find(b)] = Find(a); parent[Find(c)] = Find(a); }
                    foreach (var g in byPos.Values.GroupBy(Find))
                    {
                        // a lamp touches the bodywork when its nearest corner is close to it (a lamp's centre can sit several cm
                        // off a rounded corner while the lamp is mounted on it, as on the city bus's wrap-around rear lamps)
                        // ... and a box pressed into a curved panel has its centre on the surface while its corners are not: so the
                        // closest of the centre and the corners counts (a lamp floating in the air has all of them far away)
                        float d = float.MaxValue;
                        var pts = g.Select(vi => lamps.transform.TransformPoint(v[vi])).ToList();
                        pts.Add(pts.Aggregate(Vector3.zero, (acc, q) => acc + q) / pts.Count);
                        foreach (var q in pts) for (int t = 0; t < bt.Length; t += 3) d = Mathf.Min(d, PointTriangle(q, bv[bt[t]], bv[bt[t + 1]], bv[bt[t + 2]]));
                        worst = Mathf.Max(worst, d); pieces++;
                    }
                }
                worstAll = Mathf.Max(worstAll, worst);
                bool ok = worst <= 0.03f; if (ok) pass++; else fail++;
                lines.Add($"{(ok ? "PASS" : "FAIL")} {prefab.name}: {pieces} indicator pieces, worst {worst * 100f:0.0} cm from the vehicle (closest of centre and corners)");
            }
            finally { Object.DestroyImmediate(go); }
        }
        return $"Traffic lamp tests: {pass} PASS, {fail} FAIL (worst {worstAll * 100f:0.0} cm)\n" + string.Join("\n", lines);
    }
}
