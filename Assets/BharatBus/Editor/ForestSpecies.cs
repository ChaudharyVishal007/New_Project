// P1-07: forest species mix and far-tree impostors (EDIT MODE). Used by Tools/Graphics/P107Wire.cs on the existing scene
// and by KangraWorldBuilder after it plants the forest. Tree positions never change; only each tree's species index
// (low nibble of the 7th record byte in forest.bytes) and the prototypes' meshes/materials.
//
//  1. Broadleaf: a procedural subtropical broadleaf (trunk, 5 limbs, leaf-cluster cards; broadleaf_cluster.png).
//  2. Impostors: each species' LOD0 is rendered once from the side into one atlas (256x512 per species) under flat white
//     light (no sun, no fog), twice (black and white background) to recover exact alpha. Far trees (beyond lod0Distance)
//     become 3 crossed quads, one material for every species: 6 triangles and 1 draw call per chunk instead of ~60 and 2.
//  3. Species by altitude and stand (APPROXIMATION: the forest is procedural, not surveyed): broadleaf + chir pine on the
//     valley floor, chir pine dominant on the slopes, deodar with some chir higher, deodar + fir above ~2,000 m.
//     A 300 m noise field makes single-species stands instead of a per-tree mix.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BharatBus.EditorTools
{
    public static class ForestSpecies
    {
        const string Trees = "Assets/BharatBus/Generated/World/Trees";
        const string LeafTex = "Assets/BharatBus/Art/Trees/broadleaf_cluster.png";
        public const int CellW = 256, CellH = 512;

        /// <summary>Species share (0..1) for (deodar, chir pine, young fir, broadleaf) at an elevation in metres.</summary>
        public static float[] Mix(float elev)
        {
            // keyframes: elevation -> weights (deodar, chir, fir, broadleaf)
            float[][] k =
            {
                new[] { 600f, 0.00f, 0.45f, 0.00f, 0.55f },
                new[] { 1000f, 0.05f, 0.55f, 0.00f, 0.40f },
                new[] { 1500f, 0.15f, 0.65f, 0.05f, 0.15f },
                new[] { 2000f, 0.45f, 0.35f, 0.15f, 0.05f },
                new[] { 2600f, 0.60f, 0.05f, 0.35f, 0.00f },
            };
            if (elev <= k[0][0]) return k[0].Skip(1).ToArray();
            for (int i = 1; i < k.Length; i++)
                if (elev <= k[i][0])
                {
                    float t = (elev - k[i - 1][0]) / (k[i][0] - k[i - 1][0]);
                    return Enumerable.Range(1, 4).Select(j => Mathf.Lerp(k[i - 1][j], k[i][j], t)).ToArray();
                }
            return k[k.Length - 1].Skip(1).ToArray();
        }

        /// <summary>Runs all steps on the scene's ForestRenderer. Returns a report.</summary>
        public static string Apply(float minElevation)
        {
            var log = new StringBuilder();
            var fr = UnityEngine.Object.FindFirstObjectByType<ForestRenderer>();
            if (!fr || fr.prototypes == null || fr.prototypes.Length < 3) throw new Exception("ForestRenderer with the 3 conifer prototypes not found");

            // ---- 1. broadleaf prototype
            var leafMat = LeafMaterial(fr.prototypes[0].mats0[1]);
            var bark = fr.prototypes[0].mats0[0];
            var protos = fr.prototypes.Take(3).ToList();
            var bl0 = Save(BroadleafMesh(), "Broadleaf_LOD0");
            protos.Add(new ForestRenderer.Proto { name = "Broadleaf", lod0 = bl0, mats0 = new[] { bark, leafMat } });
            log.AppendLine($"broadleaf LOD0: {Tris(bl0)} triangles");

            // ---- 2. impostors
            var atlas = CaptureAtlas(protos, out var cells, log);
            var imp = ImpostorMaterial(atlas);
            for (int i = 0; i < protos.Count; i++)
            {
                var p = protos[i];
                p.lod1 = Save(ImpostorMesh(cells[i], i, protos.Count), p.name + "_Impostor");
                p.mats1 = new[] { imp };
                protos[i] = p;
                log.AppendLine($"{p.name}: LOD0 {Tris(p.lod0)} tris, impostor {Tris(p.lod1)} tris (was ~56-64 tris, 2 materials)");
            }
            fr.prototypes = protos.ToArray();
            EditorUtility.SetDirty(fr);
            fr.ResetCache();

            // ---- 3. species by altitude and stand
            log.Append(Reassign(fr, minElevation));
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static int Tris(Mesh m) { int t = 0; for (int s = 0; s < m.subMeshCount; s++) t += (int)m.GetIndexCount(s) / 3; return t; }

        static Mesh Save(Mesh m, string name)
        {
            string path = $"{Trees}/{name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            m.name = name;
            if (old) { EditorUtility.CopySerialized(m, old); UnityEngine.Object.DestroyImmediate(m); EditorUtility.SetDirty(old); return old; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ------------------------------------------------------------------ materials
        static Material LeafMaterial(Material needles)
        {
            string path = $"{Trees}/M_BroadLeaves.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(needles); AssetDatabase.CreateAsset(m, path); }
            var imp = (TextureImporter)AssetImporter.GetAtPath(LeafTex);
            if (imp && !imp.alphaIsTransparency) { imp.alphaIsTransparency = true; imp.mipmapEnabled = true; imp.SaveAndReimport(); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(LeafTex));
            m.SetColor("_BaseColor", new Color(0.74f, 0.78f, 0.70f));   // deep, slightly desaturated green (art bible)
            m.SetFloat("_Cutoff", 0.45f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material ImpostorMaterial(Texture2D atlas)
        {
            string path = $"{Trees}/M_TreeImpostor.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", atlas); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetFloat("_Cull", 0f); m.SetFloat("_Smoothness", 0.05f); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ broadleaf mesh
        static Mesh BroadleafMesh()
        {
            var rnd = new System.Random(1707);
            float R() => (float)rnd.NextDouble();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var wood = new List<int>(); var leaf = new List<int>();
            const float H = 12f, trunkTop = 2.8f, crownR = 4.9f, crownY = 6.4f;

            void Tube(Vector3 a, Vector3 b, float ra, float rb, int sides)
            {
                var ax = (b - a).normalized;
                var s1 = Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var s2 = Vector3.Cross(ax, s1);
                int o = v.Count;
                for (int r = 0; r < 2; r++)
                    for (int i = 0; i <= sides; i++)
                    {
                        float ang = i * Mathf.PI * 2f / sides;
                        var d = s1 * Mathf.Cos(ang) + s2 * Mathf.Sin(ang);
                        v.Add((r == 0 ? a : b) + d * (r == 0 ? ra : rb)); n.Add(d);
                        uv.Add(new Vector2((float)i / sides, r == 0 ? 0f : (b - a).magnitude / 2f));
                    }
                for (int i = 0; i < sides; i++) { int p = o + i, q = p + sides + 1; wood.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 }); }
            }
            Tube(Vector3.zero, Vector3.up * trunkTop, 0.32f, 0.22f, 8);
            var limbTips = new List<Vector3>();
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad + R() * 0.5f;
                var dir = new Vector3(Mathf.Cos(a), 1.1f + R() * 0.5f, Mathf.Sin(a)).normalized;
                var tip = Vector3.up * (trunkTop - 0.3f) + dir * (3.0f + R() * 1.2f);
                Tube(Vector3.up * (trunkTop - 0.4f), tip, 0.16f, 0.06f, 5);
                limbTips.Add(tip);
            }
            // leaf clusters: ellipsoid crown, denser toward the limb tips; two crossed cards each
            var centre = Vector3.up * crownY;
            for (int c = 0; c < 64; c++)
            {
                Vector3 p;
                if (c < 20) p = limbTips[c % limbTips.Count] + new Vector3(R() - 0.5f, R() * 0.8f, R() - 0.5f) * 2.2f;
                else
                {
                    var d = new Vector3((R() - 0.5f) * 2f, (R() - 0.35f) * 1.4f, (R() - 0.5f) * 2f).normalized;
                    p = centre + Vector3.Scale(d, new Vector3(crownR, crownR * 0.8f, crownR)) * (0.35f + 0.65f * R());
                }
                p.y = Mathf.Min(p.y, H - 1.0f);
                float size = 2.0f + R() * 1.0f;
                float yaw = R() * Mathf.PI;
                for (int q = 0; q < 2; q++)
                {
                    float a = yaw + q * Mathf.PI * 0.5f;
                    var side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var up = (Vector3.up + new Vector3(R() - 0.5f, 0, R() - 0.5f) * 0.5f).normalized;
                    int o = v.Count;
                    Vector3 b = p - up * size * 0.5f;
                    v.Add(b - side * size * 0.5f); v.Add(b + side * size * 0.5f); v.Add(b + side * size * 0.5f + up * size); v.Add(b - side * size * 0.5f + up * size);
                    uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                    for (int k = 0; k < 4; k++) n.Add(((v[o + k] - centre).normalized + Vector3.up * 0.4f).normalized);   // crown-volume normals
                    leaf.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
                }
            }
            var m = new Mesh { name = "Broadleaf_LOD0" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            m.subMeshCount = 2; m.SetTriangles(wood, 0); m.SetTriangles(leaf, 1);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        // ------------------------------------------------------------------ impostor capture
        /// <summary>Atlas cell of one species: uv rect, and the world-space rect the cell covers (centre x/y, size).</summary>
        public struct Cell { public Rect uv; public float centreY, halfW, halfH; }

        static Texture2D CaptureAtlas(List<ForestRenderer.Proto> protos, out Cell[] cells, StringBuilder log)
        {
            int n = protos.Count, W = CellW * n, H = CellH;
            var black = new Color32[W * H]; var white = new Color32[W * H];
            cells = new Cell[n];
            const int Layer = 31;
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled).ToList();
            var amb = (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.fog, RenderSettings.ambientIntensity);
            var camGo = new GameObject("ImpostorCam") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                foreach (var l in lights) l.enabled = false;
                RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.white; RenderSettings.fog = false;
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.enabled = false;
                cam.nearClipPlane = 0.1f; cam.farClipPlane = 400f; cam.allowMSAA = false; cam.allowHDR = false;
                var ucd = camGo.AddComponent<UniversalAdditionalCameraData>(); ucd.renderPostProcessing = false; ucd.antialiasing = AntialiasingMode.None; ucd.renderShadows = false;
                var rt = new RenderTexture(CellW, CellH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                cam.targetTexture = rt;
                var read = new Texture2D(CellW, CellH, TextureFormat.RGBA32, false);
                for (int i = 0; i < n; i++)
                {
                    var p = protos[i];
                    var go = new GameObject("ImpostorSubject") { hideFlags = HideFlags.HideAndDontSave, layer = Layer };
                    go.transform.position = new Vector3(0, -5000f, 0);
                    go.AddComponent<MeshFilter>().sharedMesh = p.lod0;
                    var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = p.mats0; mr.shadowCastingMode = ShadowCastingMode.Off;
                    var b = p.lod0.bounds;
                    float halfH = b.size.y * 0.5f * 1.02f, halfW = Mathf.Max(b.size.x, b.size.z) * 0.5f * 1.04f;
                    float size = Mathf.Max(halfH, halfW * 2f);           // ortho half-height; cell aspect 1:2 -> half-width = size/2
                    halfH = size; halfW = size * 0.5f;
                    cam.orthographicSize = size;
                    cam.transform.position = go.transform.position + new Vector3(0, b.center.y, -150f);
                    cam.transform.rotation = Quaternion.identity;
                    foreach (var (bg, dst) in new[] { (Color.black, black), (Color.white, white) })
                    {
                        cam.backgroundColor = new Color(bg.r, bg.g, bg.b, 1f);
                        cam.Render();
                        RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, CellW, CellH), 0, 0); read.Apply(); RenderTexture.active = null;
                        var px = read.GetPixels32();
                        for (int y = 0; y < CellH; y++) Array.Copy(px, y * CellW, dst, y * W + i * CellW, CellW);
                    }
                    cells[i] = new Cell { uv = new Rect((float)i / n, 0f, 1f / n, 1f), centreY = b.center.y, halfW = halfW, halfH = halfH };
                    UnityEngine.Object.DestroyImmediate(go);
                }
                cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(read);
            }
            finally
            {
                foreach (var l in lights) if (l) l.enabled = true;
                (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.fog, RenderSettings.ambientIntensity) = amb;
                UnityEngine.Object.DestroyImmediate(camGo);
            }
            // alpha from the two backgrounds: white - black = (1 - alpha); colour = black / alpha
            var outPx = new Color32[W * H]; int covered = 0;
            for (int k = 0; k < outPx.Length; k++)
            {
                Color bk = black[k], wh = white[k];
                float a = Mathf.Clamp01(1f - ((wh.r - bk.r) + (wh.g - bk.g) + (wh.b - bk.b)) / 3f);
                Color c = a > 0.01f ? new Color(bk.r / a, bk.g / a, bk.b / a, a) : Color.clear;
                outPx[k] = c; if (a > 0.5f) covered++;
            }
            // bleed colour into empty texels so mip-mapped edges keep the foliage colour
            for (int pass = 0; pass < 4; pass++)
            {
                var src = (Color32[])outPx.Clone();
                for (int y = 1; y < H - 1; y++)
                    for (int x = 1; x < W - 1; x++)
                    {
                        int k = y * W + x; if (src[k].a > 8) continue;
                        int r = 0, g = 0, bb = 0, c = 0;
                        foreach (int q in new[] { k - 1, k + 1, k - W, k + W }) if (src[q].a > 8 || (src[q].r | src[q].g | src[q].b) != 0) { r += src[q].r; g += src[q].g; bb += src[q].b; c++; }
                        if (c > 0) outPx[k] = new Color32((byte)(r / c), (byte)(g / c), (byte)(bb / c), src[k].a);
                    }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.SetPixels32(outPx); tex.Apply();
            string path = $"{Trees}/T_TreeImpostors.png";
            File.WriteAllBytes(path, tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 2048;
            var an = ti.GetPlatformTextureSettings("Android"); an.overridden = true; an.maxTextureSize = 1024; an.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(an); ti.SaveAndReimport();
            log.AppendLine($"impostor atlas {W}x{H}, {n} species, {100f * covered / outPx.Length:0.0} % covered");
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Three vertical quads crossed at 60°, sized to the captured cell, pivot at the ground.</summary>
        static Mesh ImpostorMesh(Cell c, int index, int count)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float y0 = c.centreY - c.halfH, y1 = c.centreY + c.halfH;
            for (int q = 0; q < 3; q++)
            {
                float a = q * Mathf.PI / 3f;
                var side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                int o = v.Count;
                v.Add(-side * c.halfW + Vector3.up * y0); v.Add(side * c.halfW + Vector3.up * y0);
                v.Add(side * c.halfW + Vector3.up * y1); v.Add(-side * c.halfW + Vector3.up * y1);
                uv.Add(new Vector2(c.uv.xMin, 0)); uv.Add(new Vector2(c.uv.xMax, 0)); uv.Add(new Vector2(c.uv.xMax, 1)); uv.Add(new Vector2(c.uv.xMin, 1));
                // crown-volume normals: outward along the quad, upward toward the top
                n.Add((-side * 0.7f + Vector3.up * 0.3f).normalized); n.Add((side * 0.7f + Vector3.up * 0.3f).normalized);
                n.Add((side * 0.45f + Vector3.up * 0.9f).normalized); n.Add((-side * 0.45f + Vector3.up * 0.9f).normalized);
                t.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        // ------------------------------------------------------------------ species re-assignment
        static string Reassign(ForestRenderer fr, float minElevation)
        {
            string path = AssetDatabase.GetAssetPath(fr.data);
            var raw = File.ReadAllBytes(path);
            int o = 8;
            float chunk = BitConverter.ToSingle(raw, o); o += 4;
            float ox = BitConverter.ToSingle(raw, o); o += 4;
            float oz = BitConverter.ToSingle(raw, o); o += 4;
            int cols = BitConverter.ToInt32(raw, o); o += 4;
            int rows = BitConverter.ToInt32(raw, o); o += 4;
            int nChunks = cols * rows; var cnt = new int[nChunks];
            for (int i = 0; i < nChunks; i++) { cnt[i] = BitConverter.ToUInt16(raw, o); o += 6; }
            var counts = new int[4]; int rec = o, total = 0;
            var rnd = new System.Random(1707);
            for (int c = 0; c < nChunks; c++)
            {
                float cx = ox + (c % cols) * chunk, cz = oz + (c / cols) * chunk;
                for (int i = 0; i < cnt[c]; i++, rec += 7)
                {
                    float x = cx + BitConverter.ToUInt16(raw, rec) / 65535f * chunk, z = cz + BitConverter.ToUInt16(raw, rec + 2) / 65535f * chunk;
                    float elev = Height(fr.terrains, x, z) + minElevation;
                    var w = Mix(elev);
                    // stands: a 300 m noise field favours one species per patch (weights reshaped, still summing to the mix)
                    for (int s = 0; s < 4; s++) w[s] *= 0.35f + 1.3f * Mathf.PerlinNoise(x / 300f + s * 17.3f, z / 300f + s * 7.1f);
                    float sum = w.Sum(), r = (float)rnd.NextDouble() * sum; int sp = 0;
                    while (sp < 3 && r > w[sp]) { r -= w[sp]; sp++; }
                    raw[rec + 6] = (byte)((raw[rec + 6] & 0xF0) | sp);
                    counts[sp]++; total++;
                }
            }
            File.WriteAllBytes(path, raw);
            AssetDatabase.ImportAsset(path);
            fr.data = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            fr.ResetCache();
            string[] names = { "Deodar", "ChirPine", "YoungFir", "Broadleaf" };
            return $"species re-assigned on {total:N0} trees: " + string.Join(", ", Enumerable.Range(0, 4).Select(s => $"{names[s]} {100f * counts[s] / total:0.0} %")) + "\n";
        }

        static float Height(Terrain[] ts, float x, float z)
        {
            foreach (var t in ts)
            {
                if (!t) continue;
                var p = t.transform.position; var s = t.terrainData.size;
                if (x >= p.x && z >= p.z && x <= p.x + s.x && z <= p.z + s.z) return t.SampleHeight(new Vector3(x, 0, z)) + p.y;
            }
            return 0f;
        }
    }
}
