// Which roadside prop did the bus hit? (EDIT or PLAY, read-only) For each "x,z,headingless radius" site it lists the connected
// pieces of the RoadProps / Road collider meshes near the point: size, base and top height, distance and submesh material.
//   unity command script run --file Tools/Audit/PropProbe.cs --entry PropProbe.Run --args '["1660.7,949.4,6525.5;-876,429.7,629", 6.5]'
using System.Collections.Generic; using System.Globalization; using System.Linq; using System.Text; using UnityEngine;
public static class PropProbe
{
    public static string Run(string sites, double radius)
    {
        var sb = new StringBuilder(); float R = (float)radius; var ci = CultureInfo.InvariantCulture;
        foreach (var s in sites.Split(';'))
        {
            var q = s.Split(',').Select(v => float.Parse(v, ci)).ToArray(); var c = new Vector3(q[0], q[1], q[2]); sb.AppendLine($"SITE {s}");
            foreach (var mf in Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None))
            {
                if (!mf.name.StartsWith("RoadProps") || !mf.sharedMesh) continue;
                var b = mf.bounds; b.Expand(R * 2); if (!b.Contains(new Vector3(c.x, Mathf.Clamp(c.y, b.min.y, b.max.y), c.z))) continue;
                var m = mf.sharedMesh; var vs = m.vertices; var W = mf.transform.localToWorldMatrix; var mats = mf.GetComponent<Renderer>().sharedMaterials;
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    var t = m.GetTriangles(sm); var boxes = new List<Bounds>();
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 p0 = W.MultiplyPoint3x4(vs[t[i]]), p1 = W.MultiplyPoint3x4(vs[t[i + 1]]), p2 = W.MultiplyPoint3x4(vs[t[i + 2]]);
                        if (Mathf.Min(Flat(p0 - c), Mathf.Min(Flat(p1 - c), Flat(p2 - c))) > R) continue;
                        var tb = new Bounds(p0, Vector3.zero); tb.Encapsulate(p1); tb.Encapsulate(p2);
                        for (int k = boxes.Count - 1; k >= 0; k--) { var e = boxes[k]; e.Expand(0.01f); if (e.Intersects(tb)) { tb.Encapsulate(boxes[k]); boxes.RemoveAt(k); } }
                        boxes.Add(tb);
                    }
                    foreach (var x in boxes.OrderBy(x => Flat(x.center - c)).Take(6))
                        sb.AppendLine(string.Format(ci, "  {0} [{1}] size {2:0.00} x {3:0.00} high x {4:0.00}, {5:0.0} m away, base {6:0.00} m vs bus origin, at {7:0.0},{8:0.0}", mf.name, sm < mats.Length && mats[sm] ? mats[sm].name : "?", x.size.x, x.size.y, x.size.z, Flat(x.center - c), x.min.y - c.y, x.center.x, x.center.z));
                }
            }
        }
        return sb.ToString();
    }
    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
}
