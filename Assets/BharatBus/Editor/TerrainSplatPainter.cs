// P1-04 / Graphics M3: splat painting for the main Kangra terrain.
// Replaces the old rule ("forest floor wherever a tree MIGHT grow, dark gravel ±1 texel around every road vertex"), which
// covered 54 % of the terrain in flat brown and drew dark bands along every road. The new rule follows the art bible:
//   - forest floor (needle litter / earth) only under the trees that were actually planted (decoded from forest.bytes);
//   - earth on mid slopes and dry south-facing slopes, rock on steep cuts (grass -> earth -> rock by slope);
//   - lusher grass on the valley floor, more earth on higher ridges (altitude);
//   - grey gravel shoulders from the road meshes themselves (coverage + distance), not from vertex splats.
// Only the alphamap and the gravel layer's albedo change: heights, trees, roads and colliders are untouched.
// Used by KangraWorldBuilder (full rebuild) and by Tools/Graphics/M3Terrain.cs (repaint of the existing scene).
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BharatBus.EditorTools
{
    public static class TerrainSplatPainter
    {
        public const string Gen = "Assets/BharatBus/Generated/World";
        const string Art = "Assets/BharatBus/Art";

        /// <summary>Statistics of one paint, for the QA report.</summary>
        public class Stats
        {
            public double grass, forest, rock, gravel; public int trees, roadTexels; public string note = "";
            public override string ToString() =>
                $"coverage: grass {grass:0.0} %, forest floor/earth {forest:0.0} %, rock {rock:0.0} %, gravel {gravel:0.0} %; trees used {trees}; road texels {roadTexels}. {note}";
        }

        /// <summary>Repaints <paramref name="t"/>'s four layers (grass, forest floor, rock, gravel). Returns coverage stats.</summary>
        public static Stats PaintMain(Terrain t, float minElevation)
        {
            var td = t.terrainData;
            var layers = new[]
            {
                Load("TL_Grass"), Load("TL_ForestFloor"), Load("TL_Rock"), Load("TL_Gravel"),
            };
            // greener grass on the shared grass layer (both terrains, so their seam stays invisible)
            var grassTex = GreenGrass();
            if (grassTex && layers[0].diffuseTexture != grassTex) { layers[0].diffuseTexture = grassTex; EditorUtility.SetDirty(layers[0]); }
            var gravelTex = GreyGravel();
            if (gravelTex && layers[3].diffuseTexture != gravelTex) { layers[3].diffuseTexture = gravelTex; EditorUtility.SetDirty(layers[3]); }
            ShoulderGrey();
            td.terrainLayers = layers;

            int ar = td.alphamapResolution;
            Vector3 tp = t.transform.position, size = td.size;
            float tx = size.x / (ar - 1), tz = size.z / (ar - 1);    // metres per texel (x, z)

            var st = new Stats();
            float[,] road = RoadCoverage(t, ar, out st.roadTexels);
            float[,] roadDist = Distance(road, tx, tz);
            float[,] trees = TreeDensity(t, ar, out st.trees);

            // valley-floor reference: low ground is lusher. Use the terrain's own height range.
            float lo = float.MaxValue, hi = float.MinValue;
            for (int z = 0; z < ar; z += 8) for (int x = 0; x < ar; x += 8)
            { float h = td.GetInterpolatedHeight((float)x / (ar - 1), (float)z / (ar - 1)); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); }

            var a = new float[ar, ar, 4];
            double sg = 0, sf = 0, sr = 0, sv = 0;
            for (int z = 0; z < ar; z++)
                for (int x = 0; x < ar; x++)
                {
                    float nx = (float)x / (ar - 1), nz = (float)z / (ar - 1);
                    float slope = td.GetSteepness(nx, nz);
                    float h = td.GetInterpolatedHeight(nx, nz);
                    float elev = h + minElevation;
                    float wx = tp.x + nx * size.x, wz = tp.z + nz * size.z;
                    Vector3 n = td.GetInterpolatedNormal(nx, nz);

                    // slope: grass -> earth (mid slopes) -> rock (cuttings, cliffs)
                    float rock = Smooth(30f, 40f, slope);
                    float earthSlope = Smooth(18f, 30f, slope) * (1f - rock);
                    // dry south faces (+z is north here, so a south-facing normal has n.z < 0)
                    float south = Mathf.Clamp01(-n.z * 2.5f) * Smooth(8f, 20f, slope);
                    // altitude: lusher valley floor, drier/thinner soil higher up (relative to this terrain's range)
                    float alt = Smooth(lo + (hi - lo) * 0.25f, lo + (hi - lo) * 0.7f, h);
                    float patch = Mathf.PerlinNoise(wx / 160f + 7.1f, wz / 160f + 2.3f);
                    float earth = Mathf.Clamp01(earthSlope + south * 0.55f + alt * 0.3f + (patch - 0.55f) * 1.1f);
                    // forest floor under real trees
                    float forest = Smooth(0.25f, 0.85f, trees[z, x]);
                    float litter = Mathf.Max(forest, earth) * (1f - rock);

                    // gravel shoulder: texels the road mesh touches, fading out over ~6 m from its edge
                    float shoulder = Mathf.Max(road[z, x], 1f - Smooth(1.5f, 7f, roadDist[z, x]));
                    float gravel = shoulder * 0.85f * (1f - rock * 0.6f);

                    litter *= 1f - gravel; rock *= 1f - gravel * 0.7f;
                    float grass = Mathf.Max(0f, 1f - rock - litter - gravel);
                    float sum = grass + litter + rock + gravel;
                    a[z, x, 0] = grass / sum; a[z, x, 1] = litter / sum; a[z, x, 2] = rock / sum; a[z, x, 3] = gravel / sum;
                    sg += a[z, x, 0]; sf += a[z, x, 1]; sr += a[z, x, 2]; sv += a[z, x, 3];
                }
            td.SetAlphamaps(0, 0, a);
            EditorUtility.SetDirty(td);
            double tot = (double)ar * ar;
            st.grass = 100 * sg / tot; st.forest = 100 * sf / tot; st.rock = 100 * sr / tot; st.gravel = 100 * sv / tot;
            return st;
        }

        static TerrainLayer Load(string name)
        {
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>($"{Gen}/{name}.terrainlayer");
            if (!l) throw new Exception($"terrain layer {name} missing");
            return l;
        }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        // ------------------------------------------------------------------ gravel albedo
        /// <summary>Grey crushed-stone gravel, derived from the CC0 Poly Haven gravel texture already in the project
        /// (30 % of the colour kept, lifted: the art bible asks for grey shoulders, the source reads dark red-brown).</summary>
        public static Texture2D GreyGravel() => Derived("T_GravelGrey", "Textures/gravel_diff_2k.jpg", (r, g, b) =>
        {
            float l = 0.3f * r + 0.59f * g + 0.11f * b;
            return new Vector3((l + (r - l) * 0.3f) * 1.42f, (l + (g - l) * 0.3f) * 1.45f, (l + (b - l) * 0.3f) * 1.50f);
        });

        /// <summary>Valley-floor grass, derived from the CC0 Poly Haven leafy grass texture (greener than the old dry tint;
        /// dry slopes get their ochre from the earth layer instead).</summary>
        public static Texture2D GreenGrass() => Derived("T_GrassGreen", "Textures/leafy_grass_diff_2k.jpg", (r, g, b) => new Vector3(r * 0.72f, g * 0.93f, b * 0.55f));

        static Texture2D Derived(string name, string src, Func<float, float, float, Vector3> f)
        {
            string path = $"{Gen}/{name}.png";
            if (!File.Exists(path))
            {
                var s = new Texture2D(2, 2);
                s.LoadImage(File.ReadAllBytes(Art + "/" + src));
                var px = s.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    var c = f(px[i].r, px[i].g, px[i].b);
                    px[i].r = (byte)Mathf.Clamp(c.x, 0, 255); px[i].g = (byte)Mathf.Clamp(c.y, 0, 255); px[i].b = (byte)Mathf.Clamp(c.z, 0, 255);
                }
                var o = new Texture2D(s.width, s.height, TextureFormat.RGB24, true);
                o.SetPixels32(px); o.Apply();
                File.WriteAllBytes(path, o.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(s); UnityEngine.Object.DestroyImmediate(o);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.maxTextureSize = 2048;
                var android = imp.GetPlatformTextureSettings("Android");
                android.overridden = true; android.maxTextureSize = 1024; android.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Points the road shoulder material (shoulders, skirts, unpaved tops) at the grey gravel.</summary>
        public static bool ShoulderGrey()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/BharatBus/Art/Road/Materials/M_RoadShoulder.mat");
            var g = GreyGravel();
            if (!m || !g || m.GetTexture("_BaseMap") == g) return false;
            m.SetTexture("_BaseMap", g); m.SetTexture("_MainTex", g); EditorUtility.SetDirty(m);
            return true;
        }

        // ------------------------------------------------------------------ road coverage (0..1 per texel)
        static float[,] RoadCoverage(Terrain t, int ar, out int touched)
        {
            var tp = t.transform.position; var size = t.terrainData.size;
            const int ss = 3;                       // 3x3 subsamples per texel
            int fr = (ar - 1) * ss + 1;
            float fx = size.x / (fr - 1), fz = size.z / (fr - 1);
            var hit = new System.Collections.BitArray(fr * fr);
            var osm = GameObject.Find("Kangra_OSM");
            if (!osm) throw new Exception("Kangra_OSM not in the open scene");
            foreach (var mf in osm.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!(mf.transform.parent && mf.transform.parent.name == "Roads") || !mf.sharedMesh) continue;
                var verts = mf.sharedMesh.vertices; var tris = mf.sharedMesh.triangles; var tr = mf.transform;
                var w = new Vector2[verts.Length];
                for (int i = 0; i < verts.Length; i++) { var v = tr.TransformPoint(verts[i]) - tp; w[i] = new Vector2(v.x / fx, v.z / fz); }
                for (int ti = 0; ti < tris.Length; ti += 3)
                {
                    Vector2 A = w[tris[ti]], B = w[tris[ti + 1]], C = w[tris[ti + 2]];
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x)))), x1 = Mathf.Min(fr - 1, Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x))));
                    int z0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y)))), z1 = Mathf.Min(fr - 1, Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y))));
                    if ((long)(x1 - x0) * (z1 - z0) > 200000) continue;
                    for (int z = z0; z <= z1; z++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float d1 = (x - B.x) * (A.y - B.y) - (A.x - B.x) * (z - B.y);
                            float d2 = (x - C.x) * (B.y - C.y) - (B.x - C.x) * (z - C.y);
                            float d3 = (x - A.x) * (C.y - A.y) - (C.x - A.x) * (z - A.y);
                            if (!((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0))) hit[z * fr + x] = true;
                        }
                }
            }
            var cov = new float[ar, ar]; touched = 0;
            for (int z = 0; z < ar; z++)
                for (int x = 0; x < ar; x++)
                {
                    int c = 0, n = 0;
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int sx = x * ss + dx, sz = z * ss + dz;
                            if (sx < 0 || sz < 0 || sx >= fr || sz >= fr) continue;
                            n++; if (hit[sz * fr + sx]) c++;
                        }
                    cov[z, x] = n > 0 ? (float)c / n : 0f;
                    if (c > 0) touched++;
                }
            return cov;
        }

        // ------------------------------------------------------------------ distance (m) to the nearest road texel
        static float[,] Distance(float[,] road, float tx, float tz)
        {
            int h = road.GetLength(0), w = road.GetLength(1);
            var d = new float[h, w];
            float diag = Mathf.Sqrt(tx * tx + tz * tz);
            for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) d[z, x] = road[z, x] > 0.2f ? 0f : 1e6f;
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    float v = d[z, x];
                    if (x > 0) v = Mathf.Min(v, d[z, x - 1] + tx);
                    if (z > 0) { v = Mathf.Min(v, d[z - 1, x] + tz); if (x > 0) v = Mathf.Min(v, d[z - 1, x - 1] + diag); if (x < w - 1) v = Mathf.Min(v, d[z - 1, x + 1] + diag); }
                    d[z, x] = v;
                }
            for (int z = h - 1; z >= 0; z--)
                for (int x = w - 1; x >= 0; x--)
                {
                    float v = d[z, x];
                    if (x < w - 1) v = Mathf.Min(v, d[z, x + 1] + tx);
                    if (z < h - 1) { v = Mathf.Min(v, d[z + 1, x] + tz); if (x < w - 1) v = Mathf.Min(v, d[z + 1, x + 1] + diag); if (x > 0) v = Mathf.Min(v, d[z + 1, x - 1] + diag); }
                    d[z, x] = v;
                }
            return d;
        }

        // ------------------------------------------------------------------ tree density from forest.bytes (0..~1)
        // Planted trees per texel, box-blurred over ~±2 texels and normalised so a fully planted area reads ~1.
        static float[,] TreeDensity(Terrain t, int ar, out int used)
        {
            var dens = new float[ar, ar]; used = 0;
            var fr = UnityEngine.Object.FindFirstObjectByType<ForestRenderer>(FindObjectsInactive.Include);
            if (!fr || !fr.data) return dens;
            byte[] raw = fr.data.bytes;
            if (BitConverter.ToInt32(raw, 0) != 0x46525354) return dens;
            int o = 8;
            float chunk = BitConverter.ToSingle(raw, o); o += 4;
            float ox = BitConverter.ToSingle(raw, o); o += 4;
            float oz = BitConverter.ToSingle(raw, o); o += 4;
            int cols = BitConverter.ToInt32(raw, o); o += 4;
            int rows = BitConverter.ToInt32(raw, o); o += 4;
            int n = cols * rows; var count = new int[n];
            for (int i = 0; i < n; i++) { count[i] = BitConverter.ToUInt16(raw, o); o += 6; }
            var tp = t.transform.position; var size = t.terrainData.size;
            var cnt = new float[ar, ar];
            int rec = o;
            for (int c = 0; c < n; c++)
            {
                float cx = ox + (c % cols) * chunk, cz = oz + (c / cols) * chunk;
                for (int i = 0; i < count[c]; i++, rec += 7)
                {
                    float x = cx + BitConverter.ToUInt16(raw, rec) / 65535f * chunk;
                    float z = cz + BitConverter.ToUInt16(raw, rec + 2) / 65535f * chunk;
                    int ax = Mathf.RoundToInt((x - tp.x) / size.x * (ar - 1)), az = Mathf.RoundToInt((z - tp.z) / size.z * (ar - 1));
                    if (ax < 0 || az < 0 || ax >= ar || az >= ar) continue;
                    cnt[az, ax] += 1f; used++;
                }
            }
            // box blur radius 2 (separable), then normalise by the densest planting (9 m spacing -> ~1 tree / 81 m²)
            const int R = 2;
            var tmp = new float[ar, ar];
            for (int z = 0; z < ar; z++) { float s = 0; for (int x = -R; x < ar + R; x++) { if (x + R < ar && x + R >= 0) s += cnt[z, x + R]; if (x - R - 1 >= 0 && x - R - 1 < ar) s -= cnt[z, x - R - 1]; if (x >= 0 && x < ar) tmp[z, x] = s; } }
            for (int x = 0; x < ar; x++) { float s = 0; for (int z = -R; z < ar + R; z++) { if (z + R < ar && z + R >= 0) s += tmp[z + R, x]; if (z - R - 1 >= 0 && z - R - 1 < ar) s -= tmp[z - R - 1, x]; if (z >= 0 && z < ar) dens[z, x] = s; } }
            float window = (2 * R + 1) * (2 * R + 1) * (size.x / (ar - 1)) * (size.z / (ar - 1));   // m²
            float full = window / 81f;
            for (int z = 0; z < ar; z++) for (int x = 0; x < ar; x++) dens[z, x] = Mathf.Clamp01(dens[z, x] / full);
            return dens;
        }
    }
}
