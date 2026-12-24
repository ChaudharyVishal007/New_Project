// The ground is drawn where it really is (EDIT MODE). Unity's own terrain shader reads heights at half precision on mobile targets, which drew the
// ground in 0.55 m to 1.1 m steps, up to 0.35 m above the solid ground at the bus stops: feet, posts and grass were buried.
//   unity command script run --file Tools/Tests/GroundDrawTests.cs --entry GroundDrawTests.Run --timeout 100
using System.Collections.Generic; using System.Linq; using BharatBus; using UnityEngine;
public static class GroundDrawTests
{
    /// <summary>Drawn height minus real height at each point: a look-down camera that sees only this terrain.</summary>
    static float[] Error(Terrain K, List<Vector3> pts)
    {
        var go = new GameObject("GroundDrawCam"); var c = go.AddComponent<Camera>(); int layer = K.gameObject.layer; bool fol = K.drawTreesAndFoliage; var r = new float[pts.Count];
        var rt = new RenderTexture(16, 16, 32, RenderTextureFormat.Depth); var col = new RenderTexture(16, 16, 0, RenderTextureFormat.RFloat); var t = new Texture2D(16, 16, TextureFormat.RFloat, false);
        try
        {
            K.gameObject.layer = 30; K.drawTreesAndFoliage = false; c.orthographic = true; c.orthographicSize = 0.5f; c.nearClipPlane = 0.1f; c.farClipPlane = 60f; c.cullingMask = 1 << 30; c.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            for (int k = 0; k < pts.Count; k++)
            {
                c.transform.position = pts[k] + Vector3.up * 30f; c.targetTexture = rt; c.Render(); c.Render(); Graphics.Blit(rt, col); RenderTexture.active = col; t.ReadPixels(new Rect(0, 0, 16, 16), 0, 0); t.Apply();
                float z = t.GetPixel(8, 8).r; if (SystemInfo.usesReversedZBuffer) z = 1f - z; r[k] = 30f - (0.1f + z * 59.9f);
            }
        }
        finally { RenderTexture.active = null; c.targetTexture = null; K.gameObject.layer = layer; K.drawTreesAndFoliage = fol; Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(col); Object.DestroyImmediate(t); }
        return r;
    }

    public static string Run()
    {
        int pass = 0, fail = 0; var o = new System.Text.StringBuilder(); void Check(string n, bool ok, string d) { if (ok) pass++; else fail++; o.AppendLine($"{(ok ? "PASS" : "FAIL")} {n}: {d}"); }
        var K = Terrain.activeTerrains.FirstOrDefault(t => t.name == "Terrain_Kangra"); if (!K) return "Ground draw tests: 0 PASS, 1 FAIL\nFAIL no Terrain_Kangra"; var td = K.terrainData; var O = K.transform.position; var sc = td.heightmapScale;
        // exact height samples (grid corners), so the way a cell is split into triangles does not matter
        Vector3 Corner(Vector3 p) { int x = Mathf.RoundToInt((p.x - O.x) / sc.x), z = Mathf.RoundToInt((p.z - O.z) / sc.z); return new Vector3(O.x + x * sc.x, td.GetHeight(x, z) + O.y, O.z + z * sc.z); }
        bool Solid(Vector3 p) { int x = Mathf.RoundToInt((p.x - O.x) / td.size.x * td.holesResolution), z = Mathf.RoundToInt((p.z - O.z) / td.size.z * td.holesResolution); if (x < 1 || z < 1 || x >= td.holesResolution - 1 || z >= td.holesResolution - 1) return false; var h = td.GetHoles(x - 1, z - 1, 2, 2); return h[0, 0] && h[0, 1] && h[1, 0] && h[1, 1]; }
        var rnd = new System.Random(7); var stops = new List<Vector3>(); foreach (var s in Object.FindObjectsByType<BusStop>(FindObjectsSortMode.None).OrderBy(b => b.sequence)) if (s.waitingArea) for (int k = 0; k < 6; k++) { var p = Corner(s.waitingArea.position + new Vector3((float)rnd.NextDouble() * 30f - 15f, 0f, (float)rnd.NextDouble() * 30f - 15f)); if (Solid(p)) stops.Add(p); }
        var high = new List<Vector3>(); for (int k = 0; k < 4000 && high.Count < 40; k++) { var p = Corner(O + new Vector3((float)rnd.NextDouble() * td.size.x * 0.98f + 20f, 0f, (float)rnd.NextDouble() * td.size.z * 0.98f + 20f)); if (p.y > 1150f && Solid(p)) high.Add(p); }
        foreach (var (n, l) in new[] { ("01 ground at the bus stops", stops), ("02 ground above 1,150 m", high) })
        {
            if (l.Count < 10) { Check(n, false, $"only {l.Count} points"); continue; }
            var e = Error(K, l).Select(Mathf.Abs).OrderBy(x => x).ToArray(); int off = e.Count(x => x > 0.03f); Check(n + " is drawn where it is", off == 0, $"{off} of {e.Length} points more than 3 cm off, median {e[e.Length / 2]:0.000} m, worst {e[^1]:0.000} m");
        }
        Check("03 fast (instanced) drawing is on", K.drawInstanced, $"{K.materialTemplate.shader.name}");
        return $"Ground draw tests: {pass} PASS, {fail} FAIL\n" + o;
    }
}
