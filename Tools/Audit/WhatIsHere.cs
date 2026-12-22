// What solid roadside geometry is near a point? Lists connected pieces of the RoadProps/road colliders within r metres.
//   unity command script run --file Tools/Audit/WhatIsHere.cs --entry WhatIsHere.At --args '[1855.8,748.2,4487.3,7]'
using System.Collections.Generic; using System.Linq; using System.Text; using BharatBus; using UnityEngine;
public static class WhatIsHere
{
    public static string At(float x, float y, float z, float r)
    {
        var c = new Vector3(x, y, z); var sb = new StringBuilder(); var route = Object.FindFirstObjectByType<RoutePath>(); route.Build(); int h = -1;
        float s0 = route.Project(c, ref h, out float lat0, out _); sb.Append($"point s={s0:0} lat={lat0:0.0}\n");
        foreach (var col in Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).Where(k => k.name.StartsWith("RoadProps") && k.bounds.SqrDistance(c) < r * r))
        {
            var m = col.sharedMesh; var v = m.vertices; var t = m.triangles; var clr = m.colors32; var tr = col.transform; var par = Enumerable.Range(0, v.Length).ToArray();
            int F(int i) { while (par[i] != i) i = par[i] = par[par[i]]; return i; }
            var key = new Dictionary<Vector3Int, int>(); for (int i = 0; i < v.Length; i++) { var q = Vector3Int.RoundToInt(v[i] * 200f); if (key.TryGetValue(q, out int j)) par[F(i)] = F(j); else key[q] = i; }
            for (int i = 0; i < t.Length; i += 3) { par[F(t[i])] = F(t[i + 1]); par[F(t[i + 1])] = F(t[i + 2]); }
            foreach (var g in Enumerable.Range(0, v.Length).GroupBy(F))
            {
                var w = g.Select(i => tr.TransformPoint(v[i])).ToList(); float d = w.Min(p => new Vector2(p.x - x, p.z - z).magnitude); if (d > r) continue;
                var b = new Bounds(w[0], Vector3.zero); foreach (var p in w) b.Encapsulate(p);
                var ls = w.Select(p => { int hh = -1; float s = route.Project(p, ref hh, out float l, out _); return (s, l); }).ToList();
                sb.Append($"{col.name} v{w.Count} near {d:0.0} m  s {ls.Min(a => a.s):0.0}..{ls.Max(a => a.s):0.0}  lat {ls.Min(a => a.l):0.00}..{ls.Max(a => a.l):0.00}  y {b.min.y - y:0.00}..{b.max.y - y:0.00}  size {b.size.x:0.0}x{b.size.y:0.0}x{b.size.z:0.0} added {(clr.Length > 0 && clr[g.First()].r == 0)} \n");
            }
        }
        return sb.ToString();
    }
}
