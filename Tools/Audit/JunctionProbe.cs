// Road repair R2 diagnosis (EDIT MODE, read-only): for each junction node listed in a CSV (road_scan_junctions.csv),
// probes every OSM way meeting there at 0, 2, 4 and 8 m from the node ALONG that way, and reports which road collider
// is hit and its surface height. Shows whether a mismatch is a height step between ways, a missing approach, or the
// probe landing on another road. Writes <out>.
//   unity command script run --file Tools/Audit/JunctionProbe.cs --entry JunctionProbe.Run --args '["<junctions.csv>", "<out.csv>"]'
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using UnityEngine;

public static class JunctionProbe
{
    const double S = 32.08, W = 76.24, N = 32.23, E = 76.36;
    static readonly double Lat0 = (S + N) * 0.5, Lon0 = (W + E) * 0.5;
    static Vector2 P(double lat, double lon) => new Vector2((float)((lon - Lon0) * 111320.0 * Math.Cos(Lat0 * Math.PI / 180.0)), (float)((lat - Lat0) * 110574.0));

    public static string Run(string junctionsCsv, string outCsv)
    {
        if (Application.isPlaying) return "needs Edit Mode";
        var ci = CultureInfo.InvariantCulture;
        var want = new HashSet<long>(File.ReadAllLines(junctionsCsv).Skip(1).Select(l => long.Parse(l.Split(',')[0])));
        var nodes = new Dictionary<long, Vector2>(1 << 20);
        var ways = new List<(long id, string hw, string bridge, string layer, List<long> refs)>();
        using (var r = XmlReader.Create("MapData/kangra.osm", new XmlReaderSettings { IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore }))
        {
            long wid = 0; List<long> refs = null; Dictionary<string, string> tags = null;
            while (r.Read())
            {
                if (r.NodeType == XmlNodeType.EndElement && r.Name == "way")
                {
                    if (tags != null && tags.TryGetValue("highway", out var hw)) ways.Add((wid, hw, tags.TryGetValue("bridge", out var b) ? b : "", tags.TryGetValue("layer", out var ly) ? ly : "", refs));
                    refs = null; tags = null; continue;
                }
                if (r.NodeType != XmlNodeType.Element) continue;
                if (r.Name == "node") nodes[long.Parse(r.GetAttribute("id"))] = P(double.Parse(r.GetAttribute("lat"), ci), double.Parse(r.GetAttribute("lon"), ci));
                else if (r.Name == "way") { wid = long.Parse(r.GetAttribute("id")); refs = new List<long>(); tags = new Dictionary<string, string>(); if (r.IsEmptyElement) { refs = null; tags = null; } }
                else if (refs != null && r.Name == "nd") refs.Add(long.Parse(r.GetAttribute("ref")));
                else if (tags != null && r.Name == "tag") tags[r.GetAttribute("k")] = r.GetAttribute("v");
            }
        }
        Physics.SyncTransforms();
        string Hit(Vector2 p, out float y)
        {
            y = float.NaN; string name = "none"; float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, 3500f, p.y), Vector3.down, 4000f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider is TerrainCollider) { if (float.IsNaN(y)) { y = h.point.y; name = "TERRAIN"; } continue; }
                if (!h.collider.name.StartsWith("Road_")) continue;
                if (h.distance < best) { best = h.distance; y = h.point.y; name = h.collider.name; }
            }
            return name;
        }
        var sb = new StringBuilder("node_id,way_id,highway,bridge,layer,position,d_m,collider,surface_y,dy_from_node\n");
        int done = 0;
        foreach (long nid in want)
        {
            if (!nodes.TryGetValue(nid, out var np)) continue;
            Hit(np, out float y0);
            foreach (var w in ways.Where(w => w.refs != null && w.refs.Contains(nid)))
            {
                int i = w.refs.IndexOf(nid);
                string pos = i == 0 || i == w.refs.Count - 1 ? "end" : "mid";
                foreach (int dir in new[] { -1, 1 })
                {
                    int j = i + dir; if (j < 0 || j >= w.refs.Count || !nodes.ContainsKey(w.refs[j])) continue;
                    var to = nodes[w.refs[j]]; var d = (to - np); float L = d.magnitude; if (L < 0.1f) continue; d /= L;
                    foreach (float s in new[] { 2f, 4f, 8f })
                    {
                        if (s > L + 0.01f) break;
                        string c = Hit(np + d * s, out float y);
                        sb.Append($"{nid},{w.id},{w.hw},{w.bridge},{w.layer},{pos}{(dir < 0 ? "-" : "+")},{s},{c},{y.ToString("0.00", ci)},{(y - y0).ToString("0.00", ci)}\n");
                    }
                }
            }
            done++;
        }
        File.WriteAllText(outCsv, sb.ToString());
        return $"{done} junctions probed -> {outCsv}";
    }
}
