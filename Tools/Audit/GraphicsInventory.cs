// Read-only inventory (EDIT MODE) for the graphics origin audit: triangles per vehicle prefab and LOD, scene triangles by object family, texture and material totals.
using System.Collections.Generic; using System.Linq; using System.Text; using UnityEditor; using UnityEngine;
public static class GraphicsInventory
{
    static long Tri(Mesh m) { long n = 0; if (m) for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return n; }
    static long Tri(Renderer r) => r is SkinnedMeshRenderer s ? Tri(s.sharedMesh) : Tri(r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null);
    public static string Run()
    {
        var b = new StringBuilder();
        foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/BharatBus/Art" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g); var go = AssetDatabase.LoadAssetAtPath<GameObject>(p); var lg = go.GetComponentInChildren<LODGroup>(true);
            string l = lg ? string.Join("/", lg.GetLODs().Select(x => x.renderers.Where(r => r).Sum(r => Tri(r)))) : go.GetComponentsInChildren<Renderer>(true).Sum(r => Tri(r)).ToString();
            b.Append(System.IO.Path.GetFileNameWithoutExtension(p) + " " + l + "; ");
        }
        b.Append("\nBUS: "); var bus = Object.FindFirstObjectByType<BharatBus.BusController>();
        foreach (var x in bus.GetComponentsInChildren<Renderer>(true).GroupBy(r => r.enabled && r.gameObject.activeInHierarchy)) b.Append($"active={x.Key} renderers {x.Count()} tris {x.Sum(r => Tri(r))}; ");
        var fam = new Dictionary<string, (int n, long t)>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        { if (r.GetComponentInParent<BharatBus.BusController>()) continue; string k = r.name.Split('_', ' ', '(')[0]; if (k.StartsWith("LOD") && r.transform.parent) k = r.transform.parent.name.Split('_')[0] + ":" + k; fam.TryGetValue(k, out var v); fam[k] = (v.n + 1, v.t + Tri(r)); }
        b.Append("\nSCENE (mesh renderer families, all LODs): " + string.Join("; ", fam.OrderByDescending(x => x.Value.t).Take(26).Select(x => $"{x.Key} n{x.Value.n} {x.Value.t}")));
        int tex = 0, nrm = 0, mats = 0, met = 0, lit = 0; long mem = 0; var sh = new Dictionary<string, int>();
        foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/BharatBus" })) { var p = AssetDatabase.GUIDToAssetPath(g); tex++; if (AssetImporter.GetAtPath(p) is TextureImporter ti && ti.textureType == TextureImporterType.NormalMap) nrm++; }
        foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/BharatBus" }))
        { var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); if (!m) continue; mats++; string s = m.shader ? m.shader.name : "none"; sh[s] = sh.TryGetValue(s, out int q) ? q + 1 : 1; if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap")) nrm += 0; if (m.HasProperty("_Metallic") && m.GetFloat("_Metallic") > 0.05f) met++; }
        b.Append($"\nTEXTURES {tex} (normal maps {nrm}); MATERIALS {mats} (metallic > 0.05: {met}); SHADERS " + string.Join(", ", sh.Select(x => x.Key + " " + x.Value)));
        b.Append($"\nLIGHTMAPS {LightmapSettings.lightmaps.Length}; probes {(LightmapSettings.lightProbes ? LightmapSettings.lightProbes.count : 0)}; ambient {RenderSettings.ambientMode}; fog {RenderSettings.fogMode}");
        foreach (var t in Terrain.activeTerrains) b.Append($"\nTERRAIN {t.name} {t.terrainData.size} height {t.terrainData.heightmapResolution} splat {t.terrainData.alphamapResolution} layers {t.terrainData.alphamapLayers} mat {(t.materialTemplate ? t.materialTemplate.shader.name : "")}");
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)) b.Append($"\nLIGHT {l.name} {l.type} shadows {l.shadows} bake {l.lightmapBakeType}");
        foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (v.sharedProfile) b.Append($"\nVOLUME {v.name}: " + string.Join(", ", v.sharedProfile.components.Where(c => c.active).Select(c => c.GetType().Name)));
        return b.ToString();
    }
}
