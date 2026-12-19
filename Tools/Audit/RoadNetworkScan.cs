// Road-network audit, part 2 (EDIT MODE, read-only): measures the BUILT roads of HP_Kangra against the OSM ways they
// were made from. Nothing in the scene or the project is changed.
//   unity command script run --file Tools/Audit/RoadNetworkScan.cs --entry RoadNetworkScan.Run --args '["production/qa/evidence/<dir>", 5]' --timeout 900
// For every drivable OSM way inside the world box (same classes and projection as OSMImporter), every <step> metres:
//   - built road present under the OSM line? (a Road_* collider within 1.5 m of the line, laterally)
//   - terrain poking through the road surface (terrain height above the road by > 5 cm)
//   - road floating well above the terrain outside bridges (> 2.5 m)
//   - longitudinal gradient of the built surface (over 10 m), cross slope across the carriageway
//   - horizontal bend radius of the OSM line (three points 10 m apart) and of the built road
//   - surface steps between samples (> 15 cm vertical jump over one step)
// and, at every OSM node shared by two or more drivable ways, the spread of road surface heights (junction steps).
// Writes <dir>/road_scan_samples.csv (issues only), <dir>/road_scan_junctions.csv and returns a summary.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using UnityEngine;

public static class RoadNetworkScan
{
    const double S = 32.08, W = 76.24, N = 32.23, E = 76.36;           // KangraWorldBuilder / OSMImporter box
    static readonly double Lat0 = (S + N) * 0.5, Lon0 = (W + E) * 0.5;
    static float X(double lon) => (float)((lon - Lon0) * 111320.0 * Math.Cos(Lat0 * Math.PI / 180.0));
    static float Z(double lat) => (float)((lat - Lat0) * 110574.0);
    static readonly Dictionary<string, float> ClassWidth = new Dictionary<string, float>
    {
        {"motorway",14f},{"trunk",9f},{"primary",8f},{"secondary",7f},{"tertiary",6f},
        {"unclassified",5f},{"residential",5f},{"living_street",4f},{"service",3.5f},{"track",3f},
        {"motorway_link",6f},{"trunk_link",6f},{"primary_link",6f},{"secondary_link",5.5f},{"tertiary_link",5f},
    };

    class Way { public long id; public List<long> refs = new List<long>(); public Dictionary<string, string> tags = new Dictionary<string, string>(); }

    static bool RoadHit(Vector3 p, out RaycastHit road, out float terrainY)
    {
        road = default; terrainY = float.NaN; bool found = false;
        var hits = Physics.RaycastAll(p + Vector3.up * 3500f, Vector3.down, 4000f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        foreach (var h in hits)
        {
            if (h.collider is TerrainCollider) { terrainY = Mathf.Max(float.IsNaN(terrainY) ? float.MinValue : terrainY, h.point.y); continue; }
            if (!h.collider.name.StartsWith("Road_")) continue;
            // nearest road surface to the expected height (the highest one is a bridge deck above another road)
            if (h.distance < best) { best = h.distance; road = h; found = true; }
        }
        return found;
    }

    static float TerrainY(Vector3 p)
    {
        // the drivable terrain (Terrain_Kangra) first: the low-resolution scenery terrain underlies the whole map
        foreach (var t in Terrain.activeTerrains.OrderBy(t => t.name == "Terrain_Kangra" ? 0 : 1))
        {
            var tp = t.transform.position; var sz = t.terrainData.size;
            if (p.x >= tp.x && p.x <= tp.x + sz.x && p.z >= tp.z && p.z <= tp.z + sz.z) return t.SampleHeight(p) + tp.y;
        }
        return float.NaN;
    }

    static float Radius(Vector2 a, Vector2 b, Vector2 c)
    {
        float ab = (b - a).magnitude, bc = (c - b).magnitude, ca = (a - c).magnitude;
        float cross = Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
        return cross < 1e-4f ? 9999f : ab * bc * ca / (2f * cross);
    }

    public static string Run(string dir, float step)
    {
        if (Application.isPlaying) return "needs Edit Mode";
        Directory.CreateDirectory(dir);
        Physics.SyncTransforms();
        var ci = CultureInfo.InvariantCulture;
        var nodes = new Dictionary<long, Vector2>(1 << 20);
        var ways = new List<Way>();
        using (var r = XmlReader.Create("MapData/kangra.osm", new XmlReaderSettings { IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore }))
        {
            Way cur = null;
            while (r.Read())
            {
                if (r.NodeType == XmlNodeType.EndElement && r.Name == "way") { if (cur != null && cur.tags.TryGetValue("highway", out var h) && ClassWidth.ContainsKey(h)) ways.Add(cur); cur = null; continue; }
                if (r.NodeType != XmlNodeType.Element) continue;
                if (r.Name == "node") nodes[long.Parse(r.GetAttribute("id"))] = new Vector2(X(double.Parse(r.GetAttribute("lon"), ci)), Z(double.Parse(r.GetAttribute("lat"), ci)));
                else if (r.Name == "way") { cur = new Way { id = long.Parse(r.GetAttribute("id")) }; if (r.IsEmptyElement) cur = null; }
                else if (cur != null && r.Name == "nd") cur.refs.Add(long.Parse(r.GetAttribute("ref")));
                else if (cur != null && r.Name == "tag") cur.tags[r.GetAttribute("k")] = r.GetAttribute("v");
            }
        }
        ways.RemoveAll(w => (w.tags.TryGetValue("area", out var a) && a == "yes") || w.refs.Any(id => !nodes.ContainsKey(id)));
        var inside = new Rect(X(W) + 10f, Z(S) + 10f, X(E) - X(W) - 20f, Z(N) - Z(S) - 20f);
        Func<Vector2, double[]> LL = v => new[] { Lat0 + v.y / 110574.0, Lon0 + v.x / (111320.0 * Math.Cos(Lat0 * Math.PI / 180.0)) };

        var issues = new StringBuilder("way_id,highway,name,lat,lon,issue,value\n");
        var perClass = new Dictionary<string, double[]>();   // km: total, built, missing, intrusion, floating, grade>12, grade>16, cross>8, step, tight bend
        int nIssue = 0; double totalM = 0;
        var gradeHist = new int[6]; var bendHist = new int[5]; // grade 0-4,4-8,8-12,12-16,16-20,>20 %; bends <10,10-15,15-25,25-50,>50 m
        var lastIssue = new Dictionary<string, Vector2>();
        void Issue(Way w, Vector2 at, string kind, string val)
        {
            // one row per issue kind per 25 m stretch of a way
            string key = w.id + kind;
            if (lastIssue.TryGetValue(key, out var p) && (p - at).magnitude < 25f) return;
            lastIssue[key] = at; nIssue++;
            var ll = LL(at); string nm = w.tags.TryGetValue("name", out var n) ? n.Replace(",", " ") : "";
            issues.Append($"{w.id},{w.tags["highway"]},{nm},{ll[0].ToString("0.000000", ci)},{ll[1].ToString("0.000000", ci)},{kind},{val}\n");
        }

        foreach (var w in ways)
        {
            string hw = w.tags["highway"]; bool bridge = w.tags.TryGetValue("bridge", out var b) && b != "no";
            bool tunnel = w.tags.TryGetValue("tunnel", out var tn) && tn != "no";
            if (!perClass.TryGetValue(hw, out var pc)) perClass[hw] = pc = new double[11];
            // resample the OSM line
            var pts = new List<Vector2>();
            for (int i = 0; i + 1 < w.refs.Count; i++)
            {
                Vector2 a = nodes[w.refs[i]], c = nodes[w.refs[i + 1]]; float L = (c - a).magnitude;
                for (float d = 0; d < L; d += step) pts.Add(Vector2.Lerp(a, c, d / L));
            }
            pts.Add(nodes[w.refs[w.refs.Count - 1]]);
            float width = ClassWidth[hw];
            if (w.tags.TryGetValue("width", out var ws) && float.TryParse(ws.Replace("m", "").Trim(), NumberStyles.Float, ci, out var wv) && wv > 1.5f) width = wv;
            Vector3? prev = null; int k10 = Mathf.Max(1, Mathf.RoundToInt(10f / step));
            var surf = new List<Vector3?>();
            for (int i = 0; i < pts.Count; i++)
            {
                var p2 = pts[i];
                if (!inside.Contains(p2)) { surf.Add(null); continue; }
                totalM += step; pc[0] += step / 1000.0;
                if (tunnel) { surf.Add(null); continue; }
                var probe = new Vector3(p2.x, 0f, p2.y);
                bool ok = RoadHit(probe, out var rh, out _);
                if (!ok)
                {
                    // allow 1.5 m lateral offset (resampling and bend relaxing move the built line slightly)
                    Vector2 fw = (i + 1 < pts.Count ? pts[i + 1] - p2 : p2 - pts[i - 1]).normalized; var rt = new Vector2(fw.y, -fw.x);
                    foreach (float o in new[] { 0.75f, -0.75f, 1.5f, -1.5f })
                        if (RoadHit(new Vector3(p2.x + rt.x * o, 0, p2.y + rt.y * o), out rh, out _)) { ok = true; break; }
                }
                if (!ok) { pc[2] += step / 1000.0; Issue(w, p2, "no_built_road", ""); surf.Add(null); continue; }
                pc[1] += step / 1000.0;
                var sp = rh.point; surf.Add(sp);
                float ty = TerrainY(sp);
                if (!float.IsNaN(ty) && ty - sp.y > 0.05f && !bridge) { pc[3] += step / 1000.0; Issue(w, p2, "terrain_above_road", (ty - sp.y).ToString("0.00", ci)); }
                if (!float.IsNaN(ty) && sp.y - ty > 2.5f && !bridge) { pc[4] += step / 1000.0; Issue(w, p2, "road_floating", (sp.y - ty).ToString("0.0", ci)); }
                if (prev.HasValue && Mathf.Abs(sp.y - prev.Value.y) > 0.15f + step * 0.2f) { pc[8] += step / 1000.0; Issue(w, p2, "surface_step", Mathf.Abs(sp.y - prev.Value.y).ToString("0.00", ci)); }
                prev = sp;
                // a building standing on the carriageway (box over the middle 60 % of the width, 0.5–3 m above the surface)
                {
                    Vector2 fd = (i + 1 < pts.Count ? pts[i + 1] - p2 : p2 - pts[i - 1]).normalized;
                    var rot = Quaternion.LookRotation(new Vector3(fd.x, 0, fd.y));
                    foreach (var c in Physics.OverlapBox(sp + Vector3.up * 1.75f, new Vector3(width * 0.3f, 1.25f, step * 0.5f), rot, ~0, QueryTriggerInteraction.Ignore))
                        if (c.name.StartsWith("Bld")) { pc[10] += step / 1000.0; Issue(w, p2, "building_on_road", c.name); break; }
                }
                // cross slope at the carriageway edges (0.3 m in)
                Vector2 d2 = (i + 1 < pts.Count ? pts[i + 1] - p2 : p2 - pts[i - 1]).normalized; var r2 = new Vector2(d2.y, -d2.x);
                float half = Mathf.Max(0.5f, width * 0.5f - 0.3f);
                if (RoadHit(new Vector3(p2.x + r2.x * half, 0, p2.y + r2.y * half), out var hr, out _) && RoadHit(new Vector3(p2.x - r2.x * half, 0, p2.y - r2.y * half), out var hl, out _))
                {
                    float cross = Mathf.Abs(hr.point.y - hl.point.y) / (2f * half) * 100f;
                    if (cross > 8f && Mathf.Abs(hr.point.y - hl.point.y) < 3f) { pc[7] += step / 1000.0; Issue(w, p2, "cross_slope_pct", cross.ToString("0.0", ci)); }
                }
            }
            // gradients over 10 m and bend radii over 10 m arms
            for (int i = k10; i < surf.Count; i++)
            {
                if (!surf[i].HasValue || !surf[i - k10].HasValue) continue;
                var a = surf[i - k10].Value; var c = surf[i].Value; float run = new Vector2(c.x - a.x, c.z - a.z).magnitude;
                if (run < 5f) continue;
                float g = Mathf.Abs(c.y - a.y) / run * 100f;
                gradeHist[Mathf.Min(5, (int)(g / 4f))]++;
                if (g > 12f) { pc[5] += step / 1000.0; if (g > 16f) { pc[6] += step / 1000.0; Issue(w, pts[i], "grade_pct_over_16", g.ToString("0.0", ci)); } }
            }
            for (int i = k10; i + k10 < pts.Count; i++)
            {
                if (!inside.Contains(pts[i])) continue;
                float R = Radius(pts[i - k10], pts[i], pts[i + k10]);
                bendHist[R < 10 ? 0 : R < 15 ? 1 : R < 25 ? 2 : R < 50 ? 3 : 4]++;
                if (R < 12f) { pc[9] += step / 1000.0; Issue(w, pts[i], "bend_radius_m_under_12", R.ToString("0.0", ci)); }
            }
        }
        File.WriteAllText(Path.Combine(dir, "road_scan_samples.csv"), issues.ToString());

        // junctions: nodes shared by 2+ drivable ways inside the box
        var use = new Dictionary<long, int>();
        foreach (var w in ways) foreach (var id in w.refs.Distinct()) use[id] = use.TryGetValue(id, out var u) ? u + 1 : 1;
        var jc = new StringBuilder("node_id,lat,lon,ways,road_heights,spread_m\n"); int jn = 0, jStep = 0, jMissing = 0;
        foreach (var kv in use)
        {
            if (kv.Value < 2) continue; var p2 = nodes[kv.Key]; if (!inside.Contains(p2)) continue; jn++;
            var hs = new List<float>();
            foreach (var o in new[] { Vector2.zero, new Vector2(1.5f, 0), new Vector2(-1.5f, 0), new Vector2(0, 1.5f), new Vector2(0, -1.5f) })
                if (RoadHit(new Vector3(p2.x + o.x, 0, p2.y + o.y), out var h, out _)) hs.Add(h.point.y);
            if (hs.Count == 0) { jMissing++; continue; }
            // expected spread over 3 m at up to 12 % grade is 0.36 m
            float spread = hs.Max() - hs.Min();
            if (spread > 0.45f) { jStep++; var ll = LL(p2); jc.Append($"{kv.Key},{ll[0].ToString("0.000000", ci)},{ll[1].ToString("0.000000", ci)},{kv.Value},{hs.Count},{spread.ToString("0.00", ci)}\n"); }
        }
        File.WriteAllText(Path.Combine(dir, "road_scan_junctions.csv"), jc.ToString());

        var sb = new StringBuilder($"road network scan, step {step} m: {ways.Count} OSM ways, {totalM / 1000:0.0} km inside the box, {nIssue} issue rows\n");
        sb.Append("class: km total | built | NO built road | terrain above road | floating >2.5 m | grade>12% | grade>16% | cross>8% | steps | bend R<12 m | building on road\n");
        foreach (var kv in perClass.OrderByDescending(k => k.Value[0]))
            sb.Append($"{kv.Key}: {string.Join(" | ", kv.Value.Select(v => v.ToString("0.00", ci)))}\n");
        sb.Append($"grade histogram (10 m windows) 0-4/4-8/8-12/12-16/16-20/>20 %: {string.Join(" / ", gradeHist)}\n");
        sb.Append($"bend radius histogram <10/10-15/15-25/25-50/>50 m: {string.Join(" / ", bendHist)}\n");
        sb.Append($"junctions: {jn} shared nodes, {jMissing} without a built road, {jStep} with a surface spread > 0.45 m over 3 m");
        File.WriteAllText(Path.Combine(dir, "road_scan_summary.txt"), sb.ToString());
        return sb.ToString();
    }
}
