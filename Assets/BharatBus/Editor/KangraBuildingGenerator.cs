using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Kangra-style buildings from real footprints.
    ///   REAL_DATA     footprint outline + position (OSM building=*, else Microsoft ML footprints, ODbL);
    ///                 height when OSM has height / building:levels
    ///   DERIVED       base follows the DEM (downhill sides show a plinth), shop fronts on walls that face a mapped road
    ///   APPROXIMATION floor count when untagged, plaster colour, window/door layout, roof type, water tanks
    /// Two LODs per 250 m chunk: LOD0 (bays with windows/shutters, parapets, tanks) only near the route corridor,
    /// LOD1 (plain prisms) everywhere and as the collision mesh. Two shared materials (facade atlas, roof atlas).
    /// </summary>
    public static class KangraBuildingGenerator
    {
        public const string ArtDir = "Assets/BharatBus/Art/Buildings";
        public class Footprint
        {
            public long id; public string source;            // "OSM" or "MSFT"
            public List<Vector2> poly;                       // world XZ, counter-clockwise, not closed
            public float heightM; public bool heightReal;    // from OSM tags when heightReal
            public bool detailed;                            // build LOD0 (within the route corridor)
            public bool isTerminal;                          // main bus-station building (handled by StationDressing extras)
        }
        public class Mats { public Material facade, roof; }

        const float FloorH = 3.1f, Bay = 3.0f, Chunk = 250f;

        public static Mats EnsureMaterials()
        {
            foreach (var f in new[] { "facade_atlas.png", "roof_atlas.png" })
            {
                var ti = AssetImporter.GetAtPath($"{ArtDir}/{f}") as TextureImporter;
                if (ti && (ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize != 2048))
                { ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 2048; ti.mipmapEnabled = true; ti.anisoLevel = 2; ti.SaveAndReimport(); }
            }
            if (!AssetDatabase.IsValidFolder(ArtDir + "/Materials")) AssetDatabase.CreateFolder(ArtDir, "Materials");
            return new Mats
            {
                facade = Mat("M_BuildingFacade", "facade_atlas.png", 0.08f),
                roof = Mat("M_BuildingRoof", "roof_atlas.png", 0.18f),
            };
        }

        static Material Mat(string name, string tex, float smooth)
        {
            string p = $"{ArtDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArtDir}/{tex}"));
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        // atlas cells (inset so mipmaps don't bleed across cells)
        // facade atlas: 4 plaster colours × 6 rows; roof atlas: 3 × 3 parts
        public static Rect FacadeCell(int col, int row) { const float w = 0.25f, h = 1f / 6f, px = 0.006f, py = 0.008f; return new Rect(col * w + px, 1f - (row + 1) * h + py, w - 2 * px, h - 2 * py); }
        public static Rect RoofCell(int col, int row) { const float s = 1f / 3f, pad = 0.01f; return new Rect(col * s + pad, 1f - (row + 1) * s + pad, s - 2 * pad, s - 2 * pad); }
        public const int RowWindow = 0, RowBalconyDoor = 1, RowDoor = 2, RowShopOpen = 3, RowShopClosed = 4, RowPlain = 5;
        public static readonly Rect Concrete = RoofCell(0, 0), Teal = RoofCell(1, 0), Blue = RoofCell(2, 0), Tank = RoofCell(0, 1), Railing = RoofCell(1, 1),
                                    Maroon = RoofCell(2, 1), Green = RoofCell(0, 2), Pipe = RoofCell(1, 2), BlueGrey = RoofCell(2, 2);
        static readonly Rect[] Sheets = { Teal, Blue, Maroon, Green };

        public struct Stats { public int buildings, detailed, shopFronts, tanks, chunks, balconies, awnings, pitched; public long trisLod0, trisLod1, trisLod2; }

        /// <param name="ground">terrain height at a world point</param>
        /// <param name="nearRoad">true if a world point is on a mapped road (used to put shop fronts on road-facing walls)</param>
        public static Stats Build(List<Footprint> fps, Transform parent, Mats m, string folder, Func<Vector3, float> ground, Func<Vector3, bool> nearRoad)
        {
            var st = new Stats();
            var lod0 = new Dictionary<(int, int), RoadDressing.MB>();
            var lod1 = new Dictionary<(int, int), RoadDressing.MB>();
            var lod2 = new Dictionary<(int, int), RoadDressing.MB>();
            foreach (var f in fps)
            {
                if (f.isTerminal) continue;
                var poly = f.poly;
                if (poly.Count < 3 || Mathf.Abs(Area(poly)) < 10f) continue;
                if (Area(poly) < 0) poly.Reverse();
                var c = Centroid(poly);
                var key = (Mathf.FloorToInt(c.x / Chunk), Mathf.FloorToInt(c.y / Chunk));
                if (!lod1.TryGetValue(key, out var l1)) lod1[key] = l1 = new RoadDressing.MB(2);
                if (!lod2.TryGetValue(key, out var l2)) lod2[key] = l2 = new RoadDressing.MB(2);
                var rnd = new System.Random((int)(f.id ^ (f.id >> 32)) * 31 + 7);
                float gMin = float.MaxValue, gMax = float.MinValue;
                foreach (var p in poly) { float g = ground(new Vector3(p.x, 0, p.y)); gMin = Mathf.Min(gMin, g); gMax = Mathf.Max(gMax, g); }
                float area = Mathf.Abs(Area(poly));
                int floors = f.heightReal ? Mathf.Max(1, Mathf.RoundToInt(f.heightM / FloorH))
                           : area < 40f ? 1 + rnd.Next(2) : area < 250f ? 2 + rnd.Next(2) : 2 + rnd.Next(3);
                float y0 = gMin - 0.3f, gf = Mathf.Min(gMax + 0.15f, gMin + 4f), top = gf + floors * FloorH;
                int colour = rnd.Next(4);
                // roof: hill towns (Dharamshala, ~1250 m) show mostly pitched sheet roofs in imagery, the valley (Kangra, ~730 m)
                // mostly flat concrete roofs — use elevation from the DEM to pick the likelihood (DERIVED rule, APPROXIMATE result)
                bool pitched = rnd.NextDouble() < (gMin > 1000f ? 0.55 : 0.12);
                Rect sheet = Sheets[rnd.Next(Sheets.Length)];
                bool sheetFlat = !pitched && rnd.NextDouble() < 0.2;
                if (pitched) st.pitched++;
                st.buildings++;

                var obb = Obb(poly);
                // ---- LOD2: a single box (oriented bounding box) — far away
                BoxPrism(l2, obb, y0, top, FacadeCell(colour, RowPlain), pitched || sheetFlat ? sheet : Concrete);
                // ---- LOD1: prism + roof (also the collider)
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                    l1.Quad(0, V(a, y0), V(b, y0), V(b, top), V(a, top), FacadeCell(colour, RowWindow), Outward(a, b));
                }
                if (pitched) Gable(l1, obb, top, sheet, FacadeCell(colour, RowPlain));
                else Roof(l1, poly, top, sheetFlat ? sheet : Concrete);

                if (!f.detailed) continue;
                st.detailed++;
                if (!lod0.TryGetValue(key, out var l0)) lod0[key] = l0 = new RoadDressing.MB(2);
                int pipeWall = rnd.Next(poly.Count);
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                    var n = Outward(a, b); var n2 = new Vector2(n.x, n.z);
                    float len = Vector2.Distance(a, b);
                    if (len < 0.3f) continue;
                    var mid = (a + b) * 0.5f;
                    bool facesRoad = len >= 2.5f && (nearRoad(V(mid + n2 * 4f, 0)) || nearRoad(V(mid + n2 * 8f, 0)));
                    bool shop = facesRoad && rnd.NextDouble() < 0.75;      // not every road-facing building is a shop
                    if (shop) st.shopFronts++;
                    if (gf - y0 > 0.05f) l0.Quad(0, V(a, y0), V(b, y0), V(b, gf), V(a, gf), FacadeCell(colour, RowPlain), n);
                    int bays = Mathf.Max(1, Mathf.RoundToInt(len / Bay));
                    bool narrow = len / bays < 1.6f;
                    for (int fl = 0; fl < floors; fl++)
                    {
                        float ya = gf + fl * FloorH, yb = ya + FloorH;
                        for (int k = 0; k < bays; k++)
                        {
                            Vector2 p0 = Vector2.Lerp(a, b, k / (float)bays), p1 = Vector2.Lerp(a, b, (k + 1) / (float)bays);
                            int h = (int)((f.id * 7 + i * 13 + k * 5 + fl * 3) & 0x7fffffff);
                            int row;
                            if (fl == 0) row = shop ? (h % 5 < 3 ? RowShopOpen : RowShopClosed) : (k == bays / 2 ? RowDoor : narrow ? RowPlain : RowWindow);
                            else if (narrow || h % 4 == 3) row = RowPlain;
                            else row = facesRoad && h % 3 == 0 ? RowBalconyDoor : RowWindow;
                            l0.Quad(0, V(p0, ya), V(p1, ya), V(p1, yb), V(p0, yb), FacadeCell(colour, row), n);
                            if (row == RowBalconyDoor) { Balcony(l0, p0, p1, n2, ya); st.balconies++; }
                            if (fl == 0 && shop) { Awning(l0, p0, p1, n2, ya + 2.95f, sheet); st.awnings++; }
                        }
                    }
                    if (i == pipeWall && !shop && len > 2f)   // rain-water downpipe on one side wall
                    {
                        var pp = Vector2.Lerp(a, b, 0.92f) + n2 * 0.08f; var along = new Vector3(b.x - a.x, 0, b.y - a.y).normalized;
                        l0.Box(1, V(pp, (y0 + top) * 0.5f), n, Vector3.up, along, new Vector3(0.05f, (top - y0) * 0.5f, 0.05f), Pipe);
                    }
                }
                if (pitched) Gable(l0, obb, top, sheet, FacadeCell(colour, RowPlain));
                else if (sheetFlat)
                {
                    var big = Offset(poly, 0.35f);
                    Roof(l0, big, top + 0.15f, sheet);
                    for (int i = 0; i < big.Count; i++) { Vector2 a = big[i], b = big[(i + 1) % big.Count]; l0.Quad(1, V(a, top), V(b, top), V(b, top + 0.15f), V(a, top + 0.15f), sheet, Outward(a, b)); }
                }
                else
                {
                    // flat concrete roof with a 0.8 m parapet and (often) a black water tank — very typical in Kangra
                    Roof(l0, poly, top, Concrete);
                    for (int i = 0; i < poly.Count; i++)
                    {
                        Vector2 a = poly[i], b = poly[(i + 1) % poly.Count]; var n = Outward(a, b);
                        l0.Quad(0, V(a, top), V(b, top), V(b, top + 0.8f), V(a, top + 0.8f), FacadeCell(colour, RowPlain), n);
                        l0.Quad(0, V(b, top), V(a, top), V(a, top + 0.8f), V(b, top + 0.8f), FacadeCell(colour, RowPlain), -n);
                    }
                    if (area > 25f && rnd.NextDouble() < 0.7)
                    {
                        var tp = Vector2.Lerp(c, poly[rnd.Next(poly.Count)], 0.45f);
                        TankMesh(l0, V(tp, top), 0.55f + (float)rnd.NextDouble() * 0.25f, 1.1f);
                        st.tanks++;
                    }
                }
            }

            // ---- emit chunks: LODGroup(LOD0 detailed → LOD1 prisms), collider = LOD1
            foreach (var kv in lod1)
            {
                string name = $"Bld_{kv.Key.Item1}_{kv.Key.Item2}";
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var m1 = kv.Value.ToMesh(name + "_LOD1");
                AssetDatabase.CreateAsset(m1, $"{folder}/{name}_LOD1.asset");
                st.trisLod1 += Tris(m1);
                var r1 = Part(go, "LOD1", m1, m);
                go.AddComponent<MeshCollider>().sharedMesh = m1;
                var m2 = lod2[kv.Key].ToMesh(name + "_LOD2");
                AssetDatabase.CreateAsset(m2, $"{folder}/{name}_LOD2.asset");
                st.trisLod2 += Tris(m2);
                var r2 = Part(go, "LOD2", m2, m); r2.shadowCastingMode = ShadowCastingMode.Off;
                var lg = go.AddComponent<LODGroup>();
                if (lod0.TryGetValue(kv.Key, out var l0) && !l0.Empty)
                {
                    var m0 = l0.ToMesh(name + "_LOD0");
                    AssetDatabase.CreateAsset(m0, $"{folder}/{name}_LOD0.asset");
                    st.trisLod0 += Tris(m0);
                    var r0 = Part(go, "LOD0", m0, m);
                    lg.SetLODs(new[] { new LOD(0.2f, new Renderer[] { r0 }), new LOD(0.05f, new Renderer[] { r1 }), new LOD(0.025f, new Renderer[] { r2 }) });
                }
                else lg.SetLODs(new[] { new LOD(0.05f, new Renderer[] { r1 }), new LOD(0.025f, new Renderer[] { r2 }) });
                lg.RecalculateBounds();
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                st.chunks++;
            }
            return st;
        }

        static long Tris(Mesh m) { long t = 0; for (int i = 0; i < m.subMeshCount; i++) t += m.GetIndexCount(i) / 3; return t; }

        static MeshRenderer Part(GameObject parent, string n, Mesh mesh, Mats m)
        {
            var go = new GameObject(n); go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = new[] { m.facade, m.roof };
            r.shadowCastingMode = ShadowCastingMode.On;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return r;
        }

        // ---------- geometry helpers
        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);
        public static float Area(List<Vector2> p) { float a = 0; for (int i = 0; i < p.Count; i++) { var q = p[i]; var r = p[(i + 1) % p.Count]; a += q.x * r.y - r.x * q.y; } return a * 0.5f; }
        public static Vector2 Centroid(List<Vector2> p) { var c = Vector2.zero; foreach (var q in p) c += q; return c / p.Count; }
        /// <summary>Outward normal of edge a→b for a counter-clockwise polygon (XZ plane, y up).</summary>
        static Vector3 Outward(Vector2 a, Vector2 b) { var d = (b - a).normalized; return new Vector3(d.y, 0, -d.x); }

        static List<Vector2> Offset(List<Vector2> poly, float d)
        {
            var o = new List<Vector2>(poly.Count);
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 prev = poly[(i + poly.Count - 1) % poly.Count], cur = poly[i], next = poly[(i + 1) % poly.Count];
                var n0 = Outward(prev, cur); var n1 = Outward(cur, next);
                var n = new Vector2(n0.x + n1.x, n0.z + n1.z); if (n.sqrMagnitude < 1e-4f) n = new Vector2(n1.x, n1.z);
                o.Add(cur + n.normalized * d);
            }
            return o;
        }

        static void Roof(RoadDressing.MB mb, List<Vector2> poly, float y, Rect cell)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            foreach (var p in poly) { x0 = Mathf.Min(x0, p.x); z0 = Mathf.Min(z0, p.y); x1 = Mathf.Max(x1, p.x); z1 = Mathf.Max(z1, p.y); }
            var idx = new List<int>();
            foreach (var p in poly)
                idx.Add(mb.V(V(p, y), new Vector2(cell.xMin + cell.width * (p.x - x0) / Mathf.Max(0.1f, x1 - x0), cell.yMin + cell.height * (p.y - z0) / Mathf.Max(0.1f, z1 - z0))));
            foreach (var t in EarClip(poly)) mb.Tri(1, idx[t.Item1], idx[t.Item2], idx[t.Item3], Vector3.up);
        }

        /// <summary>Oriented bounding rectangle from the footprint's principal axis (corners counter-clockwise).</summary>
        public static Vector2[] Obb(List<Vector2> poly)
        {
            var c = Centroid(poly); float sxx = 0, szz = 0, sxz = 0;
            foreach (var p in poly) { var d = p - c; sxx += d.x * d.x; szz += d.y * d.y; sxz += d.x * d.y; }
            float ang = 0.5f * Mathf.Atan2(2 * sxz, sxx - szz);
            var u = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)); var v = new Vector2(-u.y, u.x);
            float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            foreach (var p in poly) { var d = p - c; float a = Vector2.Dot(d, u), b = Vector2.Dot(d, v); u0 = Mathf.Min(u0, a); u1 = Mathf.Max(u1, a); v0 = Mathf.Min(v0, b); v1 = Mathf.Max(v1, b); }
            if (u1 - u0 < v1 - v0) { (u, v) = (v, -u); (u0, u1, v0, v1) = (v0, v1, -u1, -u0); }   // u = long axis
            return new[] { c + u * u0 + v * v0, c + u * u1 + v * v0, c + u * u1 + v * v1, c + u * u0 + v * v1 };
        }

        static void BoxPrism(RoadDressing.MB mb, Vector2[] r, float y0, float y1, Rect wall, Rect roof)
        {
            for (int i = 0; i < 4; i++) { Vector2 a = r[i], b = r[(i + 1) % 4]; mb.Quad(0, V(a, y0), V(b, y0), V(b, y1), V(a, y1), wall, Outward(a, b)); }
            mb.Quad(1, V(r[0], y1), V(r[1], y1), V(r[2], y1), V(r[3], y1), roof, Vector3.up);
        }

        /// <summary>Pitched (gable) sheet roof over the oriented rectangle, ridge along the long axis, 0.3 m overhang.</summary>
        public static void Gable(RoadDressing.MB mb, Vector2[] r, float eaves, Rect sheet, Rect gableWall)
        {
            Vector2 u = (r[1] - r[0]).normalized, v = (r[3] - r[0]).normalized;
            float w = Vector2.Distance(r[0], r[3]);
            var o = new[] { r[0] - u * 0.3f - v * 0.3f, r[1] + u * 0.3f - v * 0.3f, r[2] + u * 0.3f + v * 0.3f, r[3] - u * 0.3f + v * 0.3f };
            float rise = Mathf.Clamp(w * 0.3f, 0.8f, 2.6f);
            Vector2 m0 = (o[0] + o[3]) * 0.5f, m1 = (o[1] + o[2]) * 0.5f;
            Vector3 R0 = V(m0, eaves + rise), R1 = V(m1, eaves + rise);
            mb.Quad(1, V(o[0], eaves - 0.1f), V(o[1], eaves - 0.1f), R1, R0, sheet, Vector3.up - V(v, 0));
            mb.Quad(1, V(o[2], eaves - 0.1f), V(o[3], eaves - 0.1f), R0, R1, sheet, Vector3.up + V(v, 0));
            Vector2 e0 = (r[0] + r[3]) * 0.5f, e1 = (r[1] + r[2]) * 0.5f;     // gable ends (walls)
            int a0 = mb.V(V(r[0], eaves), new Vector2(gableWall.xMin, gableWall.yMin)), a1 = mb.V(V(r[3], eaves), new Vector2(gableWall.xMax, gableWall.yMin)), a2 = mb.V(V(e0, eaves + rise), new Vector2(gableWall.center.x, gableWall.yMax));
            mb.Tri(0, a0, a1, a2, -V(u, 0));
            int b0 = mb.V(V(r[1], eaves), new Vector2(gableWall.xMin, gableWall.yMin)), b1 = mb.V(V(r[2], eaves), new Vector2(gableWall.xMax, gableWall.yMin)), b2 = mb.V(V(e1, eaves + rise), new Vector2(gableWall.center.x, gableWall.yMax));
            mb.Tri(0, b0, b1, b2, V(u, 0));
        }

        static void Balcony(RoadDressing.MB mb, Vector2 p0, Vector2 p1, Vector2 n, float floorY)
        {
            Vector2 q0 = p0 + (p1 - p0) * 0.08f, q1 = p1 - (p1 - p0) * 0.08f, o0 = q0 + n * 1.0f, o1 = q1 + n * 1.0f;
            mb.Quad(1, V(q0, floorY), V(q1, floorY), V(o1, floorY), V(o0, floorY), Concrete, Vector3.up);
            mb.Quad(1, V(o0, floorY - 0.15f), V(o1, floorY - 0.15f), V(o1, floorY), V(o0, floorY), Concrete, V(n, 0));
            mb.Quad(1, V(o0, floorY), V(o1, floorY), V(o1, floorY + 1f), V(o0, floorY + 1f), Railing, V(n, 0));
            mb.Quad(1, V(o1, floorY), V(o0, floorY), V(o0, floorY + 1f), V(o1, floorY + 1f), Railing, -V(n, 0));
            mb.Quad(1, V(q0, floorY), V(o0, floorY), V(o0, floorY + 1f), V(q0, floorY + 1f), Railing, -V((p1 - p0).normalized, 0));
            mb.Quad(1, V(o1, floorY), V(q1, floorY), V(q1, floorY + 1f), V(o1, floorY + 1f), Railing, V((p1 - p0).normalized, 0));
        }

        static void Awning(RoadDressing.MB mb, Vector2 p0, Vector2 p1, Vector2 n, float y, Rect sheet)
        {
            Vector2 o0 = p0 + n * 1.2f, o1 = p1 + n * 1.2f;
            mb.Quad(1, V(p0, y), V(p1, y), V(o1, y - 0.35f), V(o0, y - 0.35f), sheet, Vector3.up + V(n, 0));
            mb.Quad(1, V(o0, y - 0.35f), V(o1, y - 0.35f), V(p1, y), V(p0, y), sheet, -Vector3.up);
        }

        public static void TankMesh(RoadDressing.MB mb, Vector3 basePos, float r, float h)
        {
            const int seg = 8; var cell = Tank;
            var top = new List<int>();
            int centre = mb.V(basePos + Vector3.up * h, cell.center);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r, d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r;
                mb.Quad(1, basePos + d0, basePos + d1, basePos + d1 + Vector3.up * h, basePos + d0 + Vector3.up * h, cell, (d0 + d1).normalized);
                int i0 = mb.V(basePos + d0 + Vector3.up * h, cell.center), i1 = mb.V(basePos + d1 + Vector3.up * h, cell.center);
                mb.Tri(1, centre, i0, i1, Vector3.up);
            }
        }

        public static List<(int, int, int)> EarClip(List<Vector2> p)
        {
            var res = new List<(int, int, int)>();
            var idx = new List<int>(); for (int i = 0; i < p.Count; i++) idx.Add(i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 5000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    Vector2 A = p[a], B = p[b], C = p[c];
                    if ((B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x) <= 0) continue;
                    bool inside = false;
                    foreach (int k in idx) { if (k == a || k == b || k == c) continue; if (InTri(p[k], A, B, C)) { inside = true; break; } }
                    if (inside) continue;
                    res.Add((a, b, c)); idx.RemoveAt(i); clipped = true; break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) res.Add((idx[0], idx[1], idx[2]));
            else if (idx.Count > 3) for (int i = 1; i < idx.Count - 1; i++) res.Add((idx[0], idx[i], idx[i + 1]));
            return res;
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y), d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y), d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
        }
    }
}
