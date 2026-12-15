// P1-07 part 2: ground cover beside the driven route (EDIT MODE). Art bible: "Ground cover (low grass, shrubs, stones)
// only near the road and only in the profiles that can afford it."
//   - Candidates on a jittered 1.1 m grid in a band 0.5-8 m beyond each side of the route's shoulder, in noise clumps.
//   - Each candidate is raycast from above: kept only when the first hit is the TERRAIN (not road, shoulder, building,
//     prop or wall collider) and the ground is not steeper than ~40°. Steeper and cut-side ground gets more stones.
//   - Written as groundcover.bytes in ForestRenderer's chunked format (64 m chunks) and drawn by a second ForestRenderer
//     ("GroundCover"): GPU instancing, no shadows, off on Low (minQualityScale), 36/48/60 m on Medium/High/Ultra.
// Placement is procedural decoration (APPROXIMATION), not surveyed vegetation.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    public static class GroundCoverBuilder
    {
        const string Dir = "Assets/BharatBus/Generated/World/GroundCover";
        const string TuftTex = "Assets/BharatBus/Art/Vegetation/grass_tuft.png";
        const string LeafTex = "Assets/BharatBus/Art/Trees/broadleaf_cluster.png";
        public const float Chunk = 64f, Band0 = 0.5f, Band1 = 8f, Grid = 0.8f, ViewDistance = 60f;

        struct Rec { public float x, z, rot, scale; public int proto; }

        public static string Build()
        {
            var log = new StringBuilder();
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/BharatBus/Generated/World", "GroundCover");
            var route = UnityEngine.Object.FindFirstObjectByType<RoutePath>();
            typeof(RoutePath).GetMethod("Build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)?.Invoke(route, null);
            var forest = UnityEngine.Object.FindObjectsByType<ForestRenderer>(FindObjectsSortMode.None).First(f => f.name == "Forest");
            var terrains = forest.terrains;
            Physics.SyncTransforms();

            // ---- placement
            var recs = new List<Rec>();
            var rnd = new System.Random(1708);
            float R() => (float)rnd.NextDouble();
            int tried = 0, rejectedSurface = 0, rejectedSlope = 0, rejectedClump = 0;
            var hits = new RaycastHit[8];
            for (float s = 40f; s < route.Length - 40f; s += Grid)
            {
                var info = route.RoadAt(s);
                float half = (info != null && info.widthM > 1f ? info.widthM : 6.4f) * 0.5f + 1.6f;   // carriageway + widest shoulder
                for (int side = -1; side <= 1; side += 2)
                    for (float off = Band0; off < Band1; off += Grid)
                    {
                        tried++;
                        float o = side * (half + off + (R() - 0.5f) * Grid), ss = s + (R() - 0.5f) * Grid;
                        route.Sample(ss, o, out var p, out _);
                        // clumps: two noise octaves, thinner farther from the road
                        float clump = Mathf.PerlinNoise(p.x / 9f + 3.1f, p.z / 9f + 7.7f) * 0.7f + Mathf.PerlinNoise(p.x / 2.5f, p.z / 2.5f) * 0.3f;
                        if (clump < 0.50f + off / Band1 * 0.12f) { rejectedClump++; continue; }
                        int n = Physics.RaycastNonAlloc(p + Vector3.up * 60f, Vector3.down, hits, 140f, ~0, QueryTriggerInteraction.Ignore);
                        if (n == 0) { rejectedSurface++; continue; }
                        var first = hits.Take(n).OrderBy(h => h.distance).First();
                        if (!(first.collider is TerrainCollider)) { rejectedSurface++; continue; }
                        float slope = Vector3.Angle(first.normal, Vector3.up);
                        if (slope > 40f) { rejectedSlope++; continue; }
                        float stoneP = 0.08f + Mathf.InverseLerp(15f, 35f, slope) * 0.45f;
                        float shrubP = off > 2f ? 0.14f : 0f;   // no shrubs within 2 m of the shoulder (they read as crowding the lane)
                        float pick = R();
                        int proto = pick < stoneP ? 2 : pick < stoneP + shrubP ? 1 : 0;
                        recs.Add(new Rec { x = first.point.x, z = first.point.z, rot = R() * 360f, scale = 0.7f + R() * 0.6f, proto = proto });
                    }
            }
            log.AppendLine($"candidates {tried:N0}: kept {recs.Count:N0} (grass {recs.Count(r => r.proto == 0):N0}, shrubs {recs.Count(r => r.proto == 1):N0}, stones {recs.Count(r => r.proto == 2):N0}); " +
                           $"rejected: clump gaps {rejectedClump:N0}, not terrain (road/building/prop) {rejectedSurface:N0}, steep {rejectedSlope:N0}");

            // ---- data (ForestRenderer format, version 1)
            string path = Dir + "/groundcover.bytes";
            WriteData(path, recs, terrains);
            AssetDatabase.ImportAsset(path);

            // ---- prototypes
            var tuftMat = CardMaterial("M_GrassTuft", TuftTex, new Color(0.66f, 0.74f, 0.55f), 0.5f);   // matches the lit terrain grass
            var shrubMat = CardMaterial("M_Shrub", LeafTex, new Color(0.62f, 0.68f, 0.56f), 0.45f);
            var stoneMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/BharatBus/Art/Road/Materials/M_StoneWall.mat");
            var protos = new[]
            {
                new ForestRenderer.Proto { name = "GrassTuft", lod0 = SaveMesh(Cards(0.55f, 0.6f, 3, 0.15f), "GrassTuft"), mats0 = new[] { tuftMat } },
                new ForestRenderer.Proto { name = "Shrub", lod0 = SaveMesh(Cards(1.1f, 1.3f, 3, 0.25f), "Shrub"), mats0 = new[] { shrubMat } },
                new ForestRenderer.Proto { name = "Stone", lod0 = SaveMesh(Stone(), "Stone"), mats0 = new[] { stoneMat } },
            };
            foreach (var p in protos) { p.lod1 = p.lod0; p.mats1 = p.mats0; }

            var go = GameObject.Find("GroundCover") ?? new GameObject("GroundCover");
            var gc = go.GetComponent<ForestRenderer>() ?? go.AddComponent<ForestRenderer>();
            gc.data = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            gc.prototypes = protos; gc.terrains = terrains;
            gc.lod0Distance = ViewDistance; gc.lod1Distance = ViewDistance * 0.7f; gc.maxDistance = ViewDistance;
            gc.shadowDistance = 0f; gc.farDensity = 0.35f; gc.minQualityScale = 0.55f; gc.instanceHeight = 2f;
            gc.ResetCache();
            EditorUtility.SetDirty(gc);
            AssetDatabase.SaveAssets();
            log.AppendLine($"GroundCover renderer: {protos.Length} prototypes ({string.Join(", ", protos.Select(p => p.name + " " + p.lod0.GetIndexCount(0) / 3 + " tris"))}), data {new FileInfo(path).Length / 1024f:0} KB");
            return log.ToString();
        }

        static void WriteData(string path, List<Rec> recs, Terrain[] terrains)
        {
            float minX = recs.Min(r => r.x), minZ = recs.Min(r => r.z), maxX = recs.Max(r => r.x), maxZ = recs.Max(r => r.z);
            minX = Mathf.Floor(minX / Chunk) * Chunk; minZ = Mathf.Floor(minZ / Chunk) * Chunk;
            int cols = Mathf.FloorToInt((maxX - minX) / Chunk) + 1, rows = Mathf.FloorToInt((maxZ - minZ) / Chunk) + 1;
            var buckets = new List<Rec>[cols * rows];
            foreach (var r in recs)
            {
                int c = Mathf.Clamp(Mathf.FloorToInt((r.x - minX) / Chunk), 0, cols - 1), w = Mathf.Clamp(Mathf.FloorToInt((r.z - minZ) / Chunk), 0, rows - 1);
                (buckets[w * cols + c] ??= new List<Rec>()).Add(r);
            }
            var rnd = new System.Random(42);
            using var bw = new BinaryWriter(File.Create(path));
            bw.Write(0x46525354); bw.Write(1); bw.Write(Chunk); bw.Write(minX); bw.Write(minZ); bw.Write(cols); bw.Write(rows);
            for (int i = 0; i < buckets.Length; i++)
            {
                var b = buckets[i]; int n = b == null ? 0 : Mathf.Min(b.Count, 65535); float lo = 0, hi = 0;
                if (n > 0)
                {
                    lo = float.MaxValue; hi = float.MinValue;
                    foreach (var r in b) { float y = Height(terrains, r.x, r.z); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                    for (int k = n - 1; k > 0; k--) { int j = rnd.Next(k + 1); (b[k], b[j]) = (b[j], b[k]); }   // even thinning
                }
                bw.Write((ushort)n); bw.Write((short)Mathf.FloorToInt(lo)); bw.Write((short)Mathf.CeilToInt(hi));
            }
            for (int i = 0; i < buckets.Length; i++)
            {
                var b = buckets[i]; if (b == null) continue;
                int c = i % cols, w = i / cols;
                for (int k = 0; k < Mathf.Min(b.Count, 65535); k++)
                {
                    var r = b[k];
                    bw.Write((ushort)Mathf.Clamp(Mathf.RoundToInt((r.x - (minX + c * Chunk)) / Chunk * 65535f), 0, 65535));
                    bw.Write((ushort)Mathf.Clamp(Mathf.RoundToInt((r.z - (minZ + w * Chunk)) / Chunk * 65535f), 0, 65535));
                    bw.Write((byte)Mathf.Clamp(Mathf.RoundToInt(r.rot / 360f * 255f), 0, 255));
                    bw.Write((byte)Mathf.Clamp(Mathf.RoundToInt((r.scale - 0.6f) / 0.8f * 255f), 0, 255));   // ForestRenderer: 0.6 + b/255 x 0.8
                    bw.Write((byte)r.proto);
                }
            }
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

        // ------------------------------------------------------------------ meshes and materials
        static Mesh SaveMesh(Mesh m, string name)
        {
            string path = $"{Dir}/{name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path); m.name = name;
            if (old) { EditorUtility.CopySerialized(m, old); UnityEngine.Object.DestroyImmediate(m); return old; }
            AssetDatabase.CreateAsset(m, path); return m;
        }

        static Material CardMaterial(string name, string tex, Color tint, float cutoff)
        {
            string path = $"{Dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            var ti = (TextureImporter)AssetImporter.GetAtPath(tex);
            if (ti && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp))
            {
                ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp;
                var an = ti.GetPlatformTextureSettings("Android"); an.overridden = true; an.maxTextureSize = 512; an.format = TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(an); ti.SaveAndReimport();
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", tint);
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", cutoff); m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetFloat("_Cull", 0f); m.SetFloat("_Smoothness", 0.05f); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>n vertical cards crossed around the origin, slightly leaning; normals point up so the cover shades
        /// like the ground it stands on.</summary>
        static Mesh Cards(float height, float width, int n, float lean)
        {
            var v = new List<Vector3>(); var nn = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int q = 0; q < n; q++)
            {
                float a = q * Mathf.PI / n;
                var side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var fwd = new Vector3(-side.z, 0, side.x);
                var top = Vector3.up * height + fwd * lean * (q % 2 == 0 ? 1 : -1);
                int o = v.Count;
                v.Add(-side * width * 0.5f); v.Add(side * width * 0.5f); v.Add(side * width * 0.5f + top); v.Add(-side * width * 0.5f + top);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                for (int k = 0; k < 4; k++) nn.Add((Vector3.up + (k < 2 ? Vector3.zero : fwd * 0.2f)).normalized);
                t.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(nn); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds(); m.RecalculateTangents(); return m;
        }

        /// <summary>Low-poly stone: a squashed, jittered octahedron subdivided once (32 triangles), half buried.</summary>
        static Mesh Stone()
        {
            var rnd = new System.Random(77);
            var dirs = new List<Vector3> { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[] f = { 0, 2, 4, 4, 2, 1, 1, 2, 5, 5, 2, 0, 0, 4, 3, 4, 1, 3, 1, 5, 3, 5, 0, 3 };
            var v = new List<Vector3>(); var t = new List<int>();
            var mid = new Dictionary<long, int>();
            foreach (var d in dirs) v.Add(d);
            int Mid(int a, int b)
            {
                long k = Math.Min(a, b) * 1000L + Math.Max(a, b);
                if (mid.TryGetValue(k, out int i)) return i;
                v.Add(((v[a] + v[b]) * 0.5f).normalized); return mid[k] = v.Count - 1;
            }
            for (int i = 0; i < f.Length; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                t.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
            }
            for (int i = 0; i < v.Count; i++)
            {
                var p = v[i] * (0.85f + (float)rnd.NextDouble() * 0.3f);
                v[i] = new Vector3(p.x * 0.32f, p.y * 0.18f - 0.06f, p.z * 0.26f);
            }
            var uv = v.Select(p => new Vector2(p.x * 2f + 0.5f, p.z * 2f + p.y)).ToList();
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents(); return m;
        }
    }
}
