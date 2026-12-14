// Scans the main route carriageway for non-road colliders standing on the driving surface (guardrails, posts, signs).
//   unity command script run --file Tools/Audit/RoadIntrusionScan.cs --entry RoadIntrusionScan.Run --args '[0.35]'
// arg: margin (m) kept clear of the road edge. Reports clusters of hits: route metre, lateral offset, collider.
using System.Collections.Generic; using System.Linq; using System.Text; using BharatBus; using UnityEngine;
public static class RoadIntrusionScan
{
    public static string Run(float margin)
    {
        var r = RoutePath.Main; var bus = Object.FindFirstObjectByType<BusController>();
        var hits = new List<(float s, float lat, string name)>();
        for (float s = 0f; s < r.Length; s += 1f)
        {
            var info = r.RoadAt(s); float w = info != null && info.widthM > 1f ? info.widthM : 6.4f;
            r.Sample(s, 0f, out var p, out var f); f.y = 0; f.Normalize(); var right = Vector3.Cross(Vector3.up, f);
            for (float lat = -(w * 0.5f - margin); lat <= w * 0.5f - margin + 1e-3f; lat += 0.5f)
            {
                var o = p + right * lat;
                if (!Physics.Raycast(o + Vector3.up * 3f, Vector3.down, out var g, 6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                foreach (var c in Physics.OverlapBox(g.point + Vector3.up * 1.2f, new Vector3(0.2f, 0.9f, 0.45f), Quaternion.LookRotation(f), ~0, QueryTriggerInteraction.Ignore))
                {
                    if (bus && c.transform.IsChildOf(bus.transform)) continue;
                    if (c is TerrainCollider || c.name.StartsWith("Road_")) continue;
                    hits.Add((s, lat, c.name));
                }
            }
        }
        var sb = new StringBuilder(); int clusters = 0; float last = -99f;
        foreach (var h in hits.OrderBy(h => h.s))
        {
            if (h.s - last > 5f) { clusters++; sb.Append($"\n s={h.s:0} lat={h.lat:0.0} {h.name}"); } else sb.Append($" | {h.s:0}/{h.lat:0.0}");
            last = h.s;
        }
        return $"{clusters} intrusion sites, {hits.Count} cell hits, margin {margin} m:" + sb;
    }
}
