// Road-edge audit (EDIT MODE, read-only): cross-section of the BUILT road edge, both sides, along the main route or every OSM way.
//   unity command script run --file Tools/Audit/RoadEdgeScan.cs --entry RoadEdgeScan.Route   --args '["<dir>", 5]'
//   unity command script run --file Tools/Audit/RoadEdgeScan.cs --entry RoadEdgeScan.Network --args '["<dir>", 20, 0, 4]'   (part 0 of 4)
// Marches outwards from the centre line in 0.2 m steps with a downward ray and records, per side: asphalt edge, shoulder
// width, the largest up/down step near the edge, the drop where the road mesh ends, the ground slope over the next 3 m, and
// any solid object 0.35-2 m above the lane or shoulder. Classes:
//   lip_down   road mesh ends > 0.15 m above ground that is otherwise level enough to drive on (ARTIFICIAL edge)
//   lip_up     ground stands > 0.15 m above the road mesh edge (ARTIFICIAL edge)
//   gap        no surface under a ray
//   dropoff    ground falls > 1.2 m within 3 m (genuine slope or cut)
//   bank       ground rises > 1.2 m within 3 m
//   ok         continuous
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using BharatBus;
using UnityEngine;

public static class RoadEdgeScan
{
    const double S = 32.08, W = 76.24, N = 32.23, E = 76.36;           // same box and projection as RoadNetworkScan
    static readonly double Lat0 = (S + N) * 0.5, Lon0 = (W + E) * 0.5;
    static readonly double KX = 111320.0 * Math.Cos(Lat0 * Math.PI / 180.0);
    const float Step = 0.2f, Reach = 9f, Lip = 0.15f;
    static readonly HashSet<string> Classes = new HashSet<string> { "motorway","trunk","primary","secondary","tertiary","unclassified","residential","living_street","service","track","motorway_link","trunk_link","primary_link","secondary_link","tertiary_link" };
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    static readonly RaycastHit[] hits = new RaycastHit[32];
    static readonly Collider[] boxes = new Collider[16];
    static readonly Dictionary<Collider, int> asphaltIdx = new Dictionary<Collider, int>();

    static bool IsRoad(Collider c) => c.name.StartsWith("Road_");
    static bool IsGround(Collider c) => c is TerrainCollider || IsRoad(c) || c.name.StartsWith("Station") || c.name.StartsWith("Apron");
    static bool Asphalt(RaycastHit h)
    {
        if (!IsRoad(h.collider)) return false;
        if (!asphaltIdx.TryGetValue(h.collider, out int n)) { var m = (h.collider as MeshCollider)?.sharedMesh; asphaltIdx[h.collider] = n = m ? (int)m.GetIndexCount(0) / 3 : 0; }
        return h.triangleIndex < n;
    }
    /// <summary>Highest ground (road or terrain) at p below p.y.</summary>
    static bool Ground(Vector3 p, out RaycastHit g)
    {
        g = default; float best = float.MaxValue;
        int n = Physics.RaycastNonAlloc(p, Vector3.down, hits, 40f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (IsGround(hits[i].collider) && hits[i].distance < best) { best = hits[i].distance; g = hits[i]; }
        return best < float.MaxValue;
    }

    class Tot { public int n; public Dictionary<string, int> c = new Dictionary<string, int>(); public List<float> down = new List<float>(), up = new List<float>(); public int laneObj; public Dictionary<string, int> obj = new Dictionary<string, int>(); }

    static void Side(string id, string cls, float at, Vector3 c, Vector3 right, int sg, StringBuilder csv, Tot t)
    {
        Vector3 dir = right * sg; float prevY = c.y, asphaltEdge = 0, roadEnd = 0, roadEndY = c.y, maxUp = 0, maxDown = 0, firstOut = float.NaN; bool onRoad = true, gap = false; string obj = "";
        var ys = new List<float>();
        for (float d = Step; d <= Reach; d += Step)
        {
            if (!onRoad && d > roadEnd + 3.05f) break;
            var p = c + dir * d; p.y = prevY + 2.5f;
            if (!Ground(p, out var h)) { gap = true; break; }
            float dy = h.point.y - prevY;
            if (onRoad && IsRoad(h.collider) && h.normal.y > 0.5f) { roadEnd = d; roadEndY = h.point.y; if (Asphalt(h)) asphaltEdge = d; if (Mathf.Abs(dy) > Lip) { if (dy > 0) maxUp = Mathf.Max(maxUp, dy); else maxDown = Mathf.Max(maxDown, -dy); } }
            else { if (onRoad) { onRoad = false; firstOut = h.point.y; } ys.Add(h.point.y); }
            prevY = h.point.y;
        }
        // solid objects over the asphalt or shoulder (0.35 - 2 m up)
        float w = Mathf.Max(0.4f, roadEnd);
        int nb = Physics.OverlapBoxNonAlloc(c + dir * (w * 0.5f) + Vector3.up * 1.18f, new Vector3(w * 0.5f, 0.8f, 0.4f), boxes, Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up)), ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < nb; i++) if (!IsGround(boxes[i]) && !boxes[i].attachedRigidbody) { obj = boxes[i].name; break; }
        bool lane = false;
        if (obj != "" && asphaltEdge > 0.4f)
        {
            nb = Physics.OverlapBoxNonAlloc(c + dir * (asphaltEdge * 0.5f) + Vector3.up * 1.18f, new Vector3(asphaltEdge * 0.5f - 0.1f, 0.8f, 0.4f), boxes, Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up)), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nb; i++) if (!IsGround(boxes[i]) && !boxes[i].attachedRigidbody) lane = true;
        }
        float endStep = float.IsNaN(firstOut) ? 0f : firstOut - roadEndY;                    // + ground above the road edge
        float far = ys.Count > 0 ? ys[ys.Count - 1] - roadEndY : 0f;
        float beyond = ys.Count > 0 ? ys[ys.Count - 1] - ys[0] : 0f;                         // ground's own slope past the lip
        string k = gap ? "gap" : beyond < -1.2f ? "dropoff" : beyond > 1.2f ? "bank" : endStep < -Lip ? "lip_down" : endStep > Lip ? "lip_up" : maxUp > 0 || maxDown > 0 ? "step_in_road" : "ok";
        t.n++; t.c[k] = t.c.TryGetValue(k, out int q) ? q + 1 : 1;
        if (endStep < 0) t.down.Add(-endStep); else t.up.Add(endStep);
        if (obj != "") { string on = obj.Split('_')[0]; t.obj[on] = t.obj.TryGetValue(on, out int z) ? z + 1 : 1; }
        if (lane) t.laneObj++;
        csv.Append(string.Format(CI, "{0},{1},{2:0},{3},{4:0.0},{5:0.0},{6:0.0},{7:0.000000},{8:0.000000},{9:0.0},{10:0.0},{11:0.00},{12:0.00},{13:0.00},{14:0.00},{15},{16},{17}\n",
            id, cls, at, sg < 0 ? "L" : "R", c.x, c.y, c.z, Lat0 + c.z / 110574.0, Lon0 + c.x / KX, asphaltEdge, roadEnd - asphaltEdge, endStep, far, maxUp, maxDown, k, obj, lane ? 1 : 0));
    }

    const string Head = "id,class,at_m,side,x,y,z,lat,lon,asphalt_half_m,shoulder_m,end_step_m,ground_3m_m,step_up_m,step_down_m,edge,object,object_in_lane\n";
    static string Sum(string title, Tot t)
    {
        float P(List<float> l, float q) { if (l.Count == 0) return 0; l.Sort(); return l[Mathf.Min(l.Count - 1, (int)(l.Count * q))]; }
        return $"{title}: {t.n} edge sections. " + string.Join(", ", t.c.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value} ({100f * x.Value / Mathf.Max(1, t.n):0.0} %)")) +
            $". Drop where the road ends: median {P(t.down, .5f):0.00}, p90 {P(t.down, .9f):0.00}, max {P(t.down, 1f):0.00} m. Rise: median {P(t.up, .5f):0.00}, p90 {P(t.up, .9f):0.00}, max {P(t.up, 1f):0.00} m. " +
            $"Objects over lane {t.laneObj}; over lane or shoulder: " + string.Join(", ", t.obj.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"));
    }

    public static string Route(string dir, float step)
    {
        if (Application.isPlaying) return "needs Edit Mode";
        Directory.CreateDirectory(dir); Physics.SyncTransforms(); asphaltIdx.Clear();
        var r = UnityEngine.Object.FindFirstObjectByType<RoutePath>(); r.Build();
        var csv = new StringBuilder(Head); var t = new Tot(); int noRoad = 0;
        for (float s = 5; s < r.Length - 5; s += step)
        {
            var info = r.RoadAt(s); if (info != null && info.bridge) continue;
            r.Sample(s, 0, out var p, out var f); f.y = 0; f.Normalize(); var right = Vector3.Cross(Vector3.up, f);
            if (!Ground(p + Vector3.up * 2f, out var h) || !IsRoad(h.collider)) { noRoad++; continue; }
            foreach (int sg in new[] { -1, 1 }) Side("route", info?.highway ?? "", s, h.point, right, sg, csv, t);
        }
        File.WriteAllText(dir + "/edges_route.csv", csv.ToString());
        return Sum("Main route", t) + $". Skipped, not on a road mesh: {noRoad}";
    }

    public static string Network(string dir, float step, int part, int parts)
    {
        if (Application.isPlaying) return "needs Edit Mode";
        Directory.CreateDirectory(dir); Physics.SyncTransforms(); asphaltIdx.Clear();
        var nodes = new Dictionary<long, Vector2>(1 << 20); var ways = new List<(long id, string hw, List<long> refs)>();
        using (var x = XmlReader.Create("MapData/kangra.osm", new XmlReaderSettings { IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore }))
        {
            long id = 0; List<long> refs = null; Dictionary<string, string> tags = null;
            while (x.Read())
            {
                if (x.NodeType == XmlNodeType.EndElement && x.Name == "way")
                {
                    if (tags != null && tags.TryGetValue("highway", out var h) && Classes.Contains(h) && !tags.ContainsKey("bridge") && !tags.ContainsKey("tunnel") && !(tags.TryGetValue("area", out var a) && a == "yes")) ways.Add((id, h, refs));
                    tags = null; continue;
                }
                if (x.NodeType != XmlNodeType.Element) continue;
                if (x.Name == "node") nodes[long.Parse(x.GetAttribute("id"))] = new Vector2((float)((double.Parse(x.GetAttribute("lon"), CI) - Lon0) * KX), (float)((double.Parse(x.GetAttribute("lat"), CI) - Lat0) * 110574.0));
                else if (x.Name == "way") { id = long.Parse(x.GetAttribute("id")); refs = new List<long>(); tags = new Dictionary<string, string>(); if (x.IsEmptyElement) tags = null; }
                else if (tags != null && x.Name == "nd") refs.Add(long.Parse(x.GetAttribute("ref")));
                else if (tags != null && x.Name == "tag") tags[x.GetAttribute("k")] = x.GetAttribute("v");
            }
        }
        var csv = new StringBuilder(Head); var t = new Tot(); int noRoad = 0, done = 0;
        for (int wi = part; wi < ways.Count; wi += parts)
        {
            var w = ways[wi]; if (w.refs.Any(q => !nodes.ContainsKey(q))) continue; done++;
            float carry = step * 0.5f, at = 0;
            for (int i = 0; i + 1 < w.refs.Count; i++)
            {
                Vector2 a = nodes[w.refs[i]], b = nodes[w.refs[i + 1]]; float L = (b - a).magnitude; if (L < 0.1f) continue;
                Vector2 f = (b - a) / L; var right = new Vector3(f.y, 0, -f.x);
                for (; carry < L; carry += step)
                {
                    var p = a + f * carry; bool found = false; RaycastHit best = default;
                    int n = Physics.RaycastNonAlloc(new Vector3(p.x, 3500f, p.y), Vector3.down, hits, 4000f, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++) if (IsRoad(hits[k].collider) && Asphalt(hits[k]) && (!found || hits[k].distance < best.distance)) { best = hits[k]; found = true; }
                    if (!found) { noRoad++; continue; }
                    foreach (int sg in new[] { -1, 1 }) Side(w.id.ToString(), w.hw, at + carry, best.point, right, sg, csv, t);
                }
                carry -= L; at += L;
            }
        }
        File.WriteAllText($"{dir}/edges_network_{part}.csv", csv.ToString());
        return Sum($"Network part {part + 1}/{parts} ({done} ways, every {step} m)", t) + $". OSM line not over asphalt: {noRoad}";
    }
}
