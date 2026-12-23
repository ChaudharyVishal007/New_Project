using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Makes the light interior ("Saloon_Far") that is seen through the windows from outside, out of the bus's own detailed interior: vertices are
    /// merged in a grid, each triangle keeps the average colour of its texture as one of 32 palette colours. One mesh, one material, no shadows cast.
    /// InteriorVisibility shows it wherever the detailed interior is skipped, so the windows never look into an empty body.
    /// </summary>
    public static class InteriorShellBuilder
    {
        const string Dir = "Assets/BharatBus/Art/Bus/";
        public const string ObjectName = "Saloon_Far";

        [MenuItem("Bharat Bus/Graphics/Build Far Interior")]
        public static void Menu() => Debug.Log(Build(0.15f));

        /// <summary>Builds the shell for the built-in bus and wires it into its LODs. Edit Mode; saves the scene.</summary>
        public static string Build(float cell)
        {
            var bus = Object.FindFirstObjectByType<BusController>(); if (!bus) return "no bus in the scene";
            var src = bus.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "Interior_Cabin" || r.name == "Interior_Cockpit" || r.name == "SteeringWheel").ToArray();
            var cabin = src.FirstOrDefault(r => r.name == "Interior_Cabin"); if (!cabin) return "Interior_Cabin missing";
            var tex = new Dictionary<Texture, Texture2D>(); var tris = new List<(Vector3 a, Vector3 b, Vector3 c, Color col)>(); int before = 0;
            foreach (var r in src)
            {
                var me = r.GetComponent<MeshFilter>().sharedMesh; var v = me.vertices; var uv = me.uv; var m = cabin.transform.worldToLocalMatrix * r.transform.localToWorldMatrix; bool flip = m.determinant < 0f; var mats = r.sharedMaterials;
                for (int s = 0; s < me.subMeshCount; s++)
                {
                    var mat = mats[Mathf.Min(s, mats.Length - 1)]; if (!mat || mat.renderQueue >= 3000) continue;
                    var baseCol = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white; var t2 = Readable(mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null, tex);
                    var idx = me.GetTriangles(s); before += idx.Length / 3;
                    for (int i = 0; i < idx.Length; i += 3)
                    {
                        int a = idx[i], b = idx[i + (flip ? 2 : 1)], c = idx[i + (flip ? 1 : 2)]; var col = baseCol;
                        if (t2 && uv.Length > 0) { var u = (uv[a] + uv[b] + uv[c]) / 3f; col *= t2.GetPixelBilinear(u.x, u.y); }
                        tris.Add((m.MultiplyPoint3x4(v[a]), m.MultiplyPoint3x4(v[b]), m.MultiplyPoint3x4(v[c]), col));
                    }
                }
            }
            foreach (var t in tex.Values) if (t) Object.DestroyImmediate(t);

            // vertex clustering: the cell's mean position stands for all its vertices
            Vector3Int K(Vector3 p) => Vector3Int.FloorToInt(p / cell);
            var sum = new Dictionary<Vector3Int, (Vector3 s, int n)>();
            foreach (var t in tris) foreach (var p in new[] { t.a, t.b, t.c }) { var k = K(p); sum.TryGetValue(k, out var x); sum[k] = (x.s + p, x.n + 1); }
            var pal = Palette(tris.Select(t => t.col).ToList(), 32);
            // merged triangles that fall together are kept once; their colour is the largest original's
            var kept = new Dictionary<(Vector3Int, Vector3Int, Vector3Int), (Vector3Int a, Vector3Int b, Vector3Int c, int col, float area)>();
            foreach (var t in tris)
            {
                Vector3Int a = K(t.a), b = K(t.b), c = K(t.c); if (a == b || b == c || a == c) continue;
                var o = new[] { a, b, c }.OrderBy(q => q.x).ThenBy(q => q.y).ThenBy(q => q.z).ToArray(); var key = (o[0], o[1], o[2]); float area = Vector3.Cross(t.b - t.a, t.c - t.a).magnitude;
                if (!kept.TryGetValue(key, out var old) || area > old.area) kept[key] = (a, b, c, Near(pal, t.col), area);
            }
            var vs = new List<Vector3>(); var us = new List<Vector2>(); var ix = new List<int>(); var map = new Dictionary<(Vector3Int, int, Vector3Int), int>();
            foreach (var t in kept.Values)
            {
                Vector3 P(Vector3Int k) => sum[k].s / sum[k].n; Vector3 pa = P(t.a), pb = P(t.b), pc = P(t.c), n = Vector3.Cross(pb - pa, pc - pa); if (n.magnitude < 1e-5f) continue; n.Normalize();
                var nk = Vector3Int.RoundToInt(n * 1.4f);                                             // hard edges: vertices are shared between faces that look the same way
                foreach (var (k, p) in new[] { (t.a, pa), (t.b, pb), (t.c, pc) })
                {
                    if (!map.TryGetValue((k, t.col, nk), out int id)) { id = vs.Count; map[(k, t.col, nk)] = id; vs.Add(p); us.Add(new Vector2((t.col + 0.5f) / 32f, 0.5f)); }
                    ix.Add(id);
                }
            }
            var mesh = new Mesh { name = "HRTC_Saloon_Far", indexFormat = vs.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vs); mesh.SetUVs(0, us); mesh.SetTriangles(ix, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); MeshUtility.Optimize(mesh); mesh.UploadMeshData(false);
            string mp = Dir + "HRTC_Saloon_Far.asset"; var exist = AssetDatabase.LoadAssetAtPath<Mesh>(mp); if (exist) { EditorUtility.CopySerialized(mesh, exist); mesh = exist; } else AssetDatabase.CreateAsset(mesh, mp);

            string tp = Dir + "Textures/HRTC_Saloon_Far.png"; var pt = new Texture2D(32, 1, TextureFormat.RGB24, false); for (int i = 0; i < 32; i++) pt.SetPixel(i, 0, pal[Mathf.Min(i, pal.Length - 1)]);
            File.WriteAllBytes(tp, pt.EncodeToPNG()); Object.DestroyImmediate(pt); AssetDatabase.ImportAsset(tp);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp); ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp; ti.npotScale = TextureImporterNPOTScale.None; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport();
            string ap = Dir + "Materials/HRTC_Saloon_Far.mat"; var am = AssetDatabase.LoadAssetAtPath<Material>(ap); if (!am) { am = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")); AssetDatabase.CreateAsset(am, ap); }
            am.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); am.SetColor("_BaseColor", Color.white); am.SetColor("_SpecColor", Color.black); am.SetFloat("_Cull", 0f); am.doubleSidedGI = true; EditorUtility.SetDirty(am);

            var go = cabin.transform.parent.Find(ObjectName)?.gameObject; if (!go) { go = new GameObject(ObjectName, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(cabin.transform.parent, false); }
            go.transform.SetLocalPositionAndRotation(cabin.transform.localPosition, cabin.transform.localRotation); go.transform.localScale = cabin.transform.localScale; go.layer = cabin.gameObject.layer;
            go.GetComponent<MeshFilter>().sharedMesh = mesh; var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = am; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = true;
            string lodInfo = "no LODGroup"; var lg = bus.GetComponentsInChildren<LODGroup>(true).FirstOrDefault(g => g.GetLODs().Any(l => l.renderers.Contains(cabin)));
            if (lg)
            {
                var lods = lg.GetLODs(); for (int i = 0; i < lods.Length - 1; i++) lods[i].renderers = lods[i].renderers.Where(x => x && x != mr).Append(mr).ToArray();
                lg.SetLODs(lods); EditorUtility.SetDirty(lg); lodInfo = $"in {lods.Length - 1} of {lods.Length} LODs";
            }
            EditorUtility.SetDirty(go); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(go.scene); EditorSceneManager.SaveOpenScenes();
            return $"{ObjectName}: {before} -> {ix.Count / 3} triangles, {vs.Count} vertices, {lodInfo}";
        }

        static Texture2D Readable(Texture t, Dictionary<Texture, Texture2D> cache)
        {
            if (!t) return null; if (cache.TryGetValue(t, out var c)) return c;
            var rt = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(t, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
            var o = new Texture2D(256, 256, TextureFormat.RGBA32, false); o.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); o.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); cache[t] = o; return o;
        }

        static int Near(Color[] pal, Color c) { int b = 0; float d = 9f; for (int i = 0; i < pal.Length; i++) { float x = Mathf.Abs(pal[i].r - c.r) + Mathf.Abs(pal[i].g - c.g) + Mathf.Abs(pal[i].b - c.b); if (x < d) { d = x; b = i; } } return b; }

        /// <summary>k-means over the triangle colours, started from evenly spaced brightness (no random numbers).</summary>
        static Color[] Palette(List<Color> cols, int k)
        {
            var s = cols.Where((_, i) => i % Mathf.Max(1, cols.Count / 6000) == 0).OrderBy(c => c.grayscale).ToList(); var p = Enumerable.Range(0, k).Select(i => s[Mathf.Min(s.Count - 1, (int)((i + 0.5f) * s.Count / k))]).ToArray();
            for (int it = 0; it < 8; it++) { var a = new Vector4[k]; foreach (var c in s) { int n = Near(p, c); a[n] += new Vector4(c.r, c.g, c.b, 1f); } for (int i = 0; i < k; i++) if (a[i].w > 0) p[i] = new Color(a[i].x / a[i].w, a[i].y / a[i].w, a[i].z / a[i].w); }
            return p;
        }
    }
}
