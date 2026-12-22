using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Fleet brief phase 1/5/7/9 (Edit Mode, read-only): measures every vehicle prefab and the built-in HRTC bus in the open scene.
//   unity command script run --file Tools/Audit/FleetAudit.cs --entry FleetAudit.Run --timeout 300
// Per vehicle: bounds (L × W × H, m), triangles per LOD, renderers, materials, textures (and their memory), colliders,
// lights, wheel colliders / wheel transforms, LODGroup. Per mesh: open (boundary) edges = holes or unwelded seams,
// degenerate triangles, normals pointing inward (share of faces whose normal points toward the mesh centre).
// Observations only; nothing is saved.
public static class FleetAudit
{
    struct MeshStats { public int tris, open, degenerate; public float inward; }

    static MeshStats Inspect(Mesh m)
    {
        var s = new MeshStats();
        if (!m) { s.open = -1; return s; }   // Editor: vertices/triangles readable even when the import flag is off
        var v = m.vertices; var t = m.triangles; s.tris = t.Length / 3;
        // weld by position (1 mm) so UV/normal seams are not counted as holes
        var key = new Dictionary<Vector3Int, int>(); var id = new int[v.Length];
        for (int i = 0; i < v.Length; i++) { var k = Vector3Int.RoundToInt(v[i] * 1000f); if (!key.TryGetValue(k, out int j)) { j = key.Count; key[k] = j; } id[i] = j; }
        var edges = new Dictionary<long, int>(); var centre = m.bounds.center; int inward = 0;
        for (int i = 0; i < t.Length; i += 3)
        {
            int a = id[t[i]], b = id[t[i + 1]], c = id[t[i + 2]];
            if (a == b || b == c || a == c) { s.degenerate++; continue; }
            var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            if (n.sqrMagnitude < 1e-12f) { s.degenerate++; continue; }
            var fc = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
            if (Vector3.Dot(n, fc - centre) < 0) inward++;
            foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) }) { long e = p < q ? ((long)p << 32) | (uint)q : ((long)q << 32) | (uint)p; edges[e] = edges.TryGetValue(e, out int x) ? x + 1 : 1; }
        }
        s.open = edges.Values.Count(x => x == 1);
        s.inward = s.tris > 0 ? inward / (float)s.tris : 0;
        return s;
    }

    static string Describe(string name, GameObject root, Transform space)
    {
        var sb = new StringBuilder();
        var rends = root.GetComponentsInChildren<Renderer>(true);
        var b = new Bounds(); bool first = true;
        var lod = root.GetComponentInChildren<LODGroup>(true);
        var lod0 = lod ? new HashSet<Renderer>(lod.GetLODs()[0].renderers.Where(r => r)) : null;
        foreach (var r in rends)
        {
            if (lod0 != null && !lod0.Contains(r) && lod.GetLODs().Any(l => l.renderers.Contains(r))) continue;   // bounds from LOD0
            var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
            var mb = mf.sharedMesh.bounds;
            foreach (var c in new[] { -1, 1 }) foreach (var d in new[] { -1, 1 }) foreach (var e in new[] { -1, 1 })
            {
                var p = space.InverseTransformPoint(r.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3(c, d, e))));
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
            }
        }
        var mats = rends.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToList();
        var texs = mats.SelectMany(m => m.GetTexturePropertyNames().Select(n => m.GetTexture(n))).Where(t => t).Distinct().ToList();
        long texBytes = texs.Sum(t => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t));
        string lodTris = lod ? string.Join(" / ", lod.GetLODs().Select(l => l.renderers.Where(r => r && r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3))) : rends.Where(r => r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3).ToString();
        var cols = root.GetComponentsInChildren<Collider>(true).Where(c => !(c is WheelCollider)).GroupBy(c => c.GetType().Name).Select(g => $"{g.Count()} {g.Key}");
        int wheelCols = root.GetComponentsInChildren<WheelCollider>(true).Length;
        int wheels = root.GetComponentsInChildren<Transform>(true).Count(t => t.name.ToLower().Contains("wheel") && t.GetComponent<MeshFilter>());
        int lights = root.GetComponentsInChildren<Light>(true).Length;
        sb.AppendLine($"## {name}");
        sb.AppendLine($"  size L×W×H {b.size.z:0.00} × {b.size.x:0.00} × {b.size.y:0.00} m; LOD tris {lodTris} ({(lod ? lod.GetLODs().Length + " LODs" : "no LODGroup")}); renderers {rends.Length}; materials {mats.Count}; textures {texs.Count} ({texBytes / 1048576f:0.0} MB in Editor)");
        sb.AppendLine($"  colliders: {string.Join(", ", cols)}; wheel colliders {wheelCols}; wheel meshes {wheels}; lights {lights}; shadow casters {rends.Count(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)}");
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh && f.sharedMesh.triangles.Length / 3 > 1500).GroupBy(f => f.sharedMesh).Select(g => g.First()))
        {
            var s = Inspect(mf.sharedMesh);
            sb.AppendLine($"    mesh {mf.name} ({mf.sharedMesh.name}): {s.tris} tris, open edges {(s.open < 0 ? "n/a (not readable)" : s.open.ToString())}, degenerate {s.degenerate}, inward-facing {s.inward * 100f:0} %, submeshes {mf.sharedMesh.subMeshCount}");
        }
        return sb.ToString();
    }

    public static string Run()
    {
        var sb = new StringBuilder();
        var bus = Object.FindFirstObjectByType<BharatBus.BusController>();
        if (bus)
        {
            sb.Append(Describe("HRTC Himsuta (built-in, scene)", bus.gameObject, bus.transform));
            var body = bus.transform.Find("Body/HRTC_Volvo/HRTC_Volvo_Mesh");
            if (body) { var mb = body.GetComponent<MeshFilter>().sharedMesh.bounds; var a = bus.transform.InverseTransformVector(body.TransformVector(mb.size));
                sb.AppendLine($"  body shell only (HRTC_Volvo_Mesh bounds in bus space): {Mathf.Abs(a.z):0.00} × {Mathf.Abs(a.x):0.00} × {Mathf.Abs(a.y):0.00} m (includes mirror arms if part of the shell)"); }
            foreach (var w in bus.GetComponentsInChildren<WheelCollider>()) sb.AppendLine($"  wheel collider {w.name}: local {bus.transform.InverseTransformPoint(w.transform.position):F2}, radius {w.radius:0.00}, suspension {w.suspensionDistance:0.00}");
            foreach (var c in bus.GetComponentsInChildren<BoxCollider>()) sb.AppendLine($"  box collider {c.name}: size {c.size:F2} centre {c.center:F2}");
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/BharatBus/Art/Traffic/Living" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid); var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go) sb.Append(Describe(System.IO.Path.GetFileNameWithoutExtension(p) + "  (" + p + ")", go, go.transform));
        }
        return sb.ToString();
    }
}
