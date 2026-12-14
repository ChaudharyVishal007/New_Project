using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Real bus stations from OSM amenity=bus_station outlines:
    ///   REAL_DATA     outline, name, position, barrier=wall tag, access road (OSM way touching/inside the outline)
    ///   DERIVED       paved yard levelled at the access road height, wall gaps where the route crosses the outline,
    ///                 arrival zone at the end of the route inside the destination station
    ///   APPROXIMATION bay line layout, sign board design (the sign text is the real OSM name)
    /// </summary>
    public static class StationDressing
    {
        public static void Build(OSMImporter.StationData start, OSMImporter.StationData end, RoutePath route, Transform root,
                                 RoadDressing.Mats m, string folder, Terrain t)
        {
            var parent = new GameObject("Stations").transform; parent.SetParent(root, false);
            var roads = root.Find("Roads");
            var signMat = SignMaterial();
            foreach (var st in new[] { start, end })
            {
                if (st == null) continue;
                bool isEnd = st == end;
                var go = new GameObject("Station_" + st.name);
                go.transform.SetParent(parent, false);
                var info = go.AddComponent<BusStationInfo>();
                info.osmName = st.name; info.osmWayId = st.wayId; info.latitude = st.lat; info.longitude = st.lon;
                info.accessNodeId = st.access; info.isRouteStart = st == start; info.isRouteEnd = isEnd;
                float ground = Ground(t, Centroid(st.ring));
                info.footprint = st.ring.ConvertAll(p => new Vector3(p.x, ground, p.z)).ToArray();
                info.accessPoint = new Vector3(st.accessPos.x, Ground(t, st.accessPos), st.accessPos.z);
                var ds = go.AddComponent<DataSource>(); ds.dataClass = DataClass.RealData;
                ds.note = $"OSM way {st.wayId} '{st.name}': outline, name{(st.wall ? ", barrier=wall" : "")} are REAL_DATA. Yard surface and levelling DERIVED; bay lines and sign design APPROXIMATION.";

                Apron(st, roads ? roads : go.transform, m, folder);
                if (st.terminal != null && st.terminal.Count >= 3)
                {
                    TerminalArea(st, route, go.transform, m, folder);
                    ds.note += $" Terminal footprint from {(st.terminal != null ? "OSM/Microsoft ML footprints" : "-")} (REAL_DATA outline); floors, canopy, bays, furniture APPROXIMATION; facility signs at OSM amenity positions.";
                }
                else
                {
                    Bays(st, route, go.transform, m, folder);
                    Sign(st, route, ground, go.transform, signMat);
                }
                if (st.wall) Wall(st, route, go.transform, m, folder);
                if (isEnd) Arrival(st, route, go.transform);
            }
        }

        static float Ground(Terrain t, Vector3 p) => t ? t.SampleHeight(p) + t.transform.position.y : p.y;
        static Vector3 Centroid(List<Vector3> ring) { var c = Vector3.zero; foreach (var p in ring) c += p; return c / ring.Count; }

        static bool Inside(List<Vector3> ring, Vector3 p)
        {
            bool inside = false;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
                if ((ring[i].z > p.z) != (ring[j].z > p.z) && p.x < (ring[j].x - ring[i].x) * (p.z - ring[i].z) / (ring[j].z - ring[i].z) + ring[i].x) inside = !inside;
            return inside;
        }

        static GameObject Emit(RoadDressing.MB mb, string name, Transform parent, Material[] mats, string folder, bool collider, ShadowCastingMode shadows)
        {
            var mesh = mb.ToMesh(name);
            AssetDatabase.CreateAsset(mesh, $"{folder}/{name}.asset");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats; mr.shadowCastingMode = shadows;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        // ---- paved yard over the real outline (ear clipping), with a skirt down into the levelled ground
        static void Apron(OSMImporter.StationData st, Transform parent, RoadDressing.Mats m, string folder)
        {
            var mb = new RoadDressing.MB(1);
            var ring = st.ring;
            var idx = new List<int>();
            foreach (var p in ring) idx.Add(mb.V(new Vector3(p.x, st.Yard(p) - 0.12f, p.z), new Vector2(p.x / 6f, p.z / 6f)));
            var poly = new List<int>(); for (int i = 0; i < ring.Count; i++) poly.Add(i);
            int guard = 0;
            while (poly.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < poly.Count && !clipped; i++)
                {
                    int a = poly[(i + poly.Count - 1) % poly.Count], b = poly[i], c = poly[(i + 1) % poly.Count];
                    Vector3 A = ring[a], B = ring[b], C = ring[c];
                    var mid = (A + B + C) / 3f;
                    if (!Inside(ring, mid)) continue;
                    bool contains = false;
                    foreach (int k in poly) { if (k == a || k == b || k == c) continue; if (InTri(ring[k], A, B, C)) { contains = true; break; } }
                    if (contains) continue;
                    mb.Tri(0, idx[a], idx[b], idx[c], Vector3.up);
                    poly.RemoveAt(i); clipped = true;
                }
                if (!clipped) break;
            }
            if (poly.Count == 3) mb.Tri(0, idx[poly[0]], idx[poly[1]], idx[poly[2]], Vector3.up);
            var cen = Centroid(ring);
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                Vector3 a = new Vector3(ring[j].x, st.Yard(ring[j]) - 0.12f, ring[j].z), b = new Vector3(ring[i].x, st.Yard(ring[i]) - 0.12f, ring[i].z);
                Vector3 outN = ((a + b) * 0.5f - cen); outN.y = 0; outN.Normalize();
                mb.Quad(0, a, b, b - Vector3.up * 0.8f, a - Vector3.up * 0.8f, new Rect(0, 0, 1, 0.1f), outN);
            }
            Emit(mb, $"Road_Station_{st.wayId}", parent, new[] { m.concrete }, folder, true, ShadowCastingMode.Off);
        }

        static bool InTri(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float d1 = (p.x - b.x) * (a.z - b.z) - (a.x - b.x) * (p.z - b.z);
            float d2 = (p.x - c.x) * (b.z - c.z) - (b.x - c.x) * (p.z - c.z);
            float d3 = (p.x - a.x) * (c.z - a.z) - (c.x - a.x) * (p.z - a.z);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        static List<Vector3> RouteInside(RoutePath route, List<Vector3> ring)
        {
            var l = new List<Vector3>();
            for (float s = 0; s <= route.Length; s += 3f) { route.Sample(s, 0, out var p, out _); if (Inside(ring, p) || DistRing(ring, p) < 6f) l.Add(p); }
            return l;
        }

        static float DistRing(List<Vector3> ring, Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                Vector2 a = new Vector2(ring[j].x, ring[j].z), b = new Vector2(ring[i].x, ring[i].z), q = new Vector2(p.x, p.z), ab = b - a;
                float tt = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * tt));
            }
            return best;
        }

        // ---- yellow bay lines along the longest side of the yard, kept clear of the driving line (APPROXIMATION)
        static void Bays(OSMImporter.StationData st, RoutePath route, Transform parent, RoadDressing.Mats m, string folder)
        {
            var ring = st.ring; var cen = Centroid(ring);
            int best = 0; float bl = 0;
            for (int i = 0; i < ring.Count; i++) { float l = Vector3.Distance(ring[i], ring[(i + 1) % ring.Count]); if (l > bl) { bl = l; best = i; } }
            Vector3 a = ring[best], b = ring[(best + 1) % ring.Count];
            Vector3 along = (b - a); along.y = 0; float len = along.magnitude; along /= len;
            Vector3 inward = Vector3.Cross(Vector3.up, along); if (Vector3.Dot(inward, cen - a) < 0) inward = -inward;
            var drive = RouteInside(route, ring);
            var mb = new RoadDressing.MB(1);
            var uv = new Rect(0.6f, 0.1f, 0.3f, 0.3f);   // yellow half of the marking texture
            int bays = 0;
            for (float d = 4f; d < len - 4f; d += 4.2f)
            {
                Vector3 p0 = a + along * d + inward * 2.5f, p1 = p0 + inward * 11f;
                p0.y = st.Yard(p0) - 0.108f; p1.y = st.Yard(p1) - 0.108f;
                if (!Inside(ring, p0) || !Inside(ring, p1)) continue;
                bool blocked = false;
                foreach (var q in drive) if (SegDist(q, p0, p1) < 5f) { blocked = true; break; }
                if (blocked) continue;
                Vector3 s = along * 0.075f;
                mb.Quad(0, p0 - s, p0 + s, p1 + s, p1 - s, uv, Vector3.up);
                bays++;
            }
            if (!mb.Empty) Emit(mb, $"StationBays_{st.wayId}", parent, new[] { m.markings }, folder, false, ShadowCastingMode.Off);
        }

        static float SegDist(Vector3 q, Vector3 a, Vector3 b)
        {
            Vector2 A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z), Q = new Vector2(q.x, q.z), ab = B - A;
            float t = Mathf.Clamp01(Vector2.Dot(Q - A, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
            return Vector2.Distance(Q, A + ab * t);
        }

        // ---- boundary wall from the OSM barrier=wall tag, open where the route enters/leaves
        static void Wall(OSMImporter.StationData st, RoutePath route, Transform parent, RoadDressing.Mats m, string folder)
        {
            var ring = st.ring;
            var drive = RouteInside(route, ring);
            var mb = new RoadDressing.MB(1); var col = new RoadDressing.MB(1);
            var cen = Centroid(ring);
            for (int i = 0; i < ring.Count; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % ring.Count];
                float len = Vector3.Distance(a, b);
                for (float d = 0; d < len; d += 2f)
                {
                    Vector3 p0 = Vector3.Lerp(a, b, d / len), p1 = Vector3.Lerp(a, b, Mathf.Min(1f, (d + 2f) / len));
                    var mid = (p0 + p1) * 0.5f;
                    bool gap = false;
                    foreach (var q in drive) if (Vector2.Distance(new Vector2(q.x, q.z), new Vector2(mid.x, mid.z)) < 8f) { gap = true; break; }
                    if (gap) continue;
                    Vector3 f = p1 - p0; f.y = 0; float l = f.magnitude; if (l < 0.05f) continue; f /= l;
                    Vector3 rt = Vector3.Cross(Vector3.up, f);
                    var c = new Vector3(mid.x, st.Yard(mid) + 0.5f, mid.z);
                    var hs = new Vector3(0.13f, 1.2f, l * 0.5f);
                    float u0 = (d) / 1.8f, u1 = (d + l) / 1.8f;
                    Vector3 X = rt * hs.x, Y = Vector3.up * hs.y, Z = f * hs.z;
                    mb.Quad(0, c - X - Y - Z, c - X - Y + Z, c - X + Y + Z, c - X + Y - Z, new Rect(u0, 0, u1 - u0, 1.3f), -rt);
                    mb.Quad(0, c + X - Y + Z, c + X - Y - Z, c + X + Y - Z, c + X + Y + Z, new Rect(u1, 0, u0 - u1, 1.3f), rt);
                    mb.Quad(0, c - X + Y - Z, c - X + Y + Z, c + X + Y + Z, c + X + Y - Z, new Rect(u0, 1.3f, u1 - u0, 0.1f), Vector3.up);
                    col.Box(0, c, rt, Vector3.up, f, hs, new Rect(0, 0, 1, 1));
                }
            }
            if (mb.Empty) return;
            var go = Emit(mb, $"StationWall_{st.wayId}", parent, new[] { m.stone }, folder, false, ShadowCastingMode.On);
            var cm = col.ToMesh($"StationWall_{st.wayId}_col");
            AssetDatabase.CreateAsset(cm, $"{folder}/StationWall_{st.wayId}_col.asset");
            go.AddComponent<MeshCollider>().sharedMesh = cm;
        }

        static Material SignMaterial()
        {
            string p = RoadDressing.ArtDir + "/Materials/M_StationSign.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, p); }
            mat.SetColor("_BaseColor", new Color(0.04f, 0.32f, 0.2f)); mat.SetFloat("_Smoothness", 0.3f);
            return mat;
        }

        // ---- name board at the station entrance (real OSM name on an approximated sign)
        static void Sign(OSMImporter.StationData st, RoutePath route, float ground, Transform parent, Material mat)
        {
            var cen = Centroid(st.ring);
            Vector3 entry = st.accessPos;
            // the point where the route crosses the outline is the real entrance
            var drive = RouteInside(route, st.ring);
            float bd = float.MaxValue;
            foreach (var q in drive) { float d = DistRing(st.ring, q); if (d < bd) { bd = d; entry = q; } }
            Vector3 outward = entry - cen; outward.y = 0; outward.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            var basePos = entry - outward * 2f + side * 7f; basePos.y = ground;
            var go = new GameObject("StationSign");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(basePos, Quaternion.LookRotation(-outward));
            foreach (var x in new[] { -2.2f, 2.2f })
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = "Post"; post.transform.SetParent(go.transform, false);
                post.transform.localPosition = new Vector3(x, 1.6f, 0); post.transform.localScale = new Vector3(0.12f, 3.2f, 0.12f);
                post.GetComponent<Renderer>().sharedMaterial = mat;
            }
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Board"; board.transform.SetParent(go.transform, false);
            board.transform.localPosition = new Vector3(0, 3.4f, 0); board.transform.localScale = new Vector3(5.4f, 1.1f, 0.12f);
            board.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(board.GetComponent<Collider>());
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (var face in new[] { -1f, 1f })
            {
                var tgo = new GameObject("Name");
                tgo.transform.SetParent(go.transform, false);
                tgo.transform.localPosition = new Vector3(0, 3.4f, 0.07f * face);
                tgo.transform.localRotation = Quaternion.Euler(0, face > 0 ? 180f : 0f, 0);
                var tm = tgo.AddComponent<TextMesh>();
                tm.text = st.name; tm.font = font; tm.fontSize = 64; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
                tm.characterSize = Mathf.Min(0.075f, 5f / Mathf.Max(8, st.name.Length) * 0.16f);
                tm.color = Color.white;
                tgo.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
        }

        // ================================================================== terminal area
        static Rect FCell(int col, int row) => KangraBuildingGenerator.FacadeCell(col, row);
        const int FWindow = KangraBuildingGenerator.RowWindow, FShop = KangraBuildingGenerator.RowShopOpen, FPlain = KangraBuildingGenerator.RowPlain;

        /// <summary>
        /// Per-station appearance, from the evidence available (satellite imagery; no street-level photos found):
        ///   Kangra:      large irregular flat-roofed block in a dense town; buses park side by side facing it → 2 floors,
        ///                white, flat concrete roof, canopy + perpendicular bays.
        ///   Dharamshala: long narrow hillside yard; blue-grey pitched metal-roofed sheds; buses parked in a diagonal row
        ///                along the yard road → 1 floor, cream, gable blue-grey roof, angled bays along the drive line.
        /// Floor counts and wall colours remain APPROXIMATIONS.
        /// </summary>
        class Style { public int floors = 2; public float floorH = 3.6f; public int wallCol = 1; public bool gable; public Rect roof = KangraBuildingGenerator.Concrete; public bool angledBays; }
        static Style StyleFor(string name) =>
            name.IndexOf("Dharamshala", System.StringComparison.OrdinalIgnoreCase) >= 0
                ? new Style { floors = 1, floorH = 4.2f, wallCol = 0, gable = true, roof = KangraBuildingGenerator.BlueGrey, angledBays = true }
                : new Style();

        static Material Lit(string name, Texture2D tex, Color c, float smooth, Color? emit = null)
        {
            string p = RoadDressing.ArtDir + "/Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, p); }
            if (tex) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", c); mat.SetFloat("_Smoothness", smooth);
            if (emit.HasValue) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", emit.Value); if (tex) mat.SetTexture("_EmissionMap", tex); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            mat.enableInstancing = true; EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D SignTex(string file)
        {
            string p = "Assets/BharatBus/Art/Signs/" + file;
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti && (ti.wrapMode != TextureWrapMode.Clamp || ti.alphaSource != TextureImporterAlphaSource.None))
            { ti.wrapMode = TextureWrapMode.Clamp; ti.alphaSource = TextureImporterAlphaSource.None; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        /// <summary>Main terminal (REAL outline) + canopy, bays, name boards, facility signs, lights and furniture (APPROXIMATIONS).</summary>
        static void TerminalArea(OSMImporter.StationData st, RoutePath route, Transform parent, RoadDressing.Mats m, string folder)
        {
            var bm = KangraBuildingGenerator.EnsureMaterials();
            var poly = new List<Vector2>(st.terminal);
            if (KangraBuildingGenerator.Area(poly) < 0) poly.Reverse();
            var c2 = KangraBuildingGenerator.Centroid(poly);
            float baseY = st.Yard(new Vector3(c2.x, 0, c2.y)) - 0.12f;
            var sty = StyleFor(st.name);
            int floors = sty.floors; float fh = sty.floorH; int wc = sty.wallCol;
            float top = baseY + floors * fh;
            var drive = RouteInside(route, st.ring);
            var mb = new RoadDressing.MB(2);   // 0 facade atlas, 1 roof atlas
            var col = new RoadDressing.MB(1);

            // choose the bay face: longest edge with open yard in front of it (12 m out still inside the station);
            // the canopy may never reach over the bus's driving line (it is lower than the bus)
            int bayEdge = -1; float bestLen = 0, canopyDepth = 0f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                var n = Out(a, b); float len = Vector2.Distance(a, b);
                var probe = (a + b) * 0.5f + new Vector2(n.x, n.z) * 12f;
                if (len <= bestLen || !Inside(st.ring, new Vector3(probe.x, 0, probe.y))) continue;
                float clear = float.MaxValue;
                foreach (var q in drive)
                {
                    var q2 = new Vector2(q.x, q.z);
                    float along2 = Vector2.Dot(q2 - a, (b - a).normalized);
                    if (along2 < -2f || along2 > len + 2f) continue;
                    float off = Vector2.Dot(q2 - a, new Vector2(n.x, n.z));
                    if (off > -1f) clear = Mathf.Min(clear, off);
                }
                float depth = Mathf.Clamp(clear - 2.4f, 0f, 3.5f);
                if (depth < 1.5f) continue;
                bestLen = len; bayEdge = i; canopyDepth = depth;
            }

            // walls: shop/booking fronts on the ground floor, windows above, white plaster
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                var n = Out(a, b); float len = Vector2.Distance(a, b);
                if (len < 0.3f) continue;
                mb.Quad(0, V(a, baseY - 1f), V(b, baseY - 1f), V(b, baseY), V(a, baseY), FCell(wc, FPlain), n);
                int bays = Mathf.Max(1, Mathf.RoundToInt(len / 3f));
                for (int f = 0; f < floors; f++)
                    for (int k = 0; k < bays; k++)
                    {
                        Vector2 p0 = Vector2.Lerp(a, b, k / (float)bays), p1 = Vector2.Lerp(a, b, (k + 1) / (float)bays);
                        int row = f == 0 ? (len / bays < 1.6f ? FPlain : FShop) : (len / bays < 1.6f ? FPlain : FWindow);
                        mb.Quad(0, V(p0, baseY + f * fh), V(p1, baseY + f * fh), V(p1, baseY + (f + 1) * fh), V(p0, baseY + (f + 1) * fh), FCell(wc, row), n);
                    }
                if (!sty.gable)
                {
                    mb.Quad(0, V(a, top), V(b, top), V(b, top + 1f), V(a, top + 1f), FCell(wc, FPlain), n);       // parapet
                    mb.Quad(0, V(b, top), V(a, top), V(a, top + 1f), V(b, top + 1f), FCell(wc, FPlain), -n);
                }
                var f2 = new Vector3(b.x - a.x, 0, b.y - a.y); float l = f2.magnitude; f2 /= l;
                col.Box(0, V((a + b) * 0.5f, baseY + (top - baseY) * 0.5f) - n * 0.15f, n, Vector3.up, f2, new Vector3(0.15f, (top - baseY) * 0.5f + 1f, l * 0.5f), new Rect(0, 0, 1, 1));
            }
            if (sty.gable)
            {
                var idxF = new List<int>();   // flat ceiling under the pitched roof hides the footprint/OBB mismatch
                foreach (var p in poly) idxF.Add(mb.V(V(p, top), KangraBuildingGenerator.Concrete.center));
                foreach (var t in KangraBuildingGenerator.EarClip(poly)) mb.Tri(1, idxF[t.Item1], idxF[t.Item2], idxF[t.Item3], Vector3.up);
                KangraBuildingGenerator.Gable(mb, KangraBuildingGenerator.Obb(poly), top, sty.roof, FCell(wc, FPlain));
            }
            else
            {
                var idx = new List<int>();
                foreach (var p in poly) idx.Add(mb.V(V(p, top), KangraBuildingGenerator.Concrete.center));
                foreach (var t in KangraBuildingGenerator.EarClip(poly)) mb.Tri(1, idx[t.Item1], idx[t.Item2], idx[t.Item3], Vector3.up);
                KangraBuildingGenerator.TankMesh(mb, V(Vector2.Lerp(c2, poly[0], 0.4f), top), 0.8f, 1.3f);
                KangraBuildingGenerator.TankMesh(mb, V(Vector2.Lerp(c2, poly[0], 0.55f), top), 0.8f, 1.3f);
            }

            var marks = new RoadDressing.MB(1);
            var furniture = new RoadDressing.MB(2);
            int bayCount = 0;
            if (bayEdge >= 0)
            {
                Vector2 a = poly[bayEdge], b = poly[(bayEdge + 1) % poly.Count];
                var n = Out(a, b); var n2 = new Vector2(n.x, n.z);
                var along = (b - a).normalized; float len = Vector2.Distance(a, b);
                Vector3 alongV = new Vector3(along.x, 0, along.y);
                // canopy (waiting/boarding area) 3.5 m deep on columns
                float depth = canopyDepth; const float ch = 3.4f;
                Vector2 o0 = a + n2 * depth, o1 = b + n2 * depth;
                mb.Quad(1, V(a, baseY + ch), V(b, baseY + ch), V(o1, baseY + ch + 0.25f), V(o0, baseY + ch + 0.25f), KangraBuildingGenerator.Teal, Vector3.up);
                mb.Quad(1, V(o0, baseY + ch + 0.25f), V(o1, baseY + ch + 0.25f), V(b, baseY + ch), V(a, baseY + ch), KangraBuildingGenerator.Teal, Vector3.down);
                mb.Quad(0, V(o0, baseY + ch - 0.3f), V(o1, baseY + ch - 0.3f), V(o1, baseY + ch + 0.25f), V(o0, baseY + ch + 0.25f), FCell(wc, FPlain), n);
                for (float d = 1f; d < len; d += 4f)
                {
                    var cp = a + along * d + n2 * (depth - 0.2f);
                    mb.Box(0, V(cp, baseY + ch * 0.5f), n, Vector3.up, alongV, new Vector3(0.15f, ch * 0.5f, 0.15f), FCell(wc, FPlain));
                    col.Box(0, V(cp, baseY + ch * 0.5f), n, Vector3.up, alongV, new Vector3(0.18f, ch * 0.5f, 0.18f), new Rect(0, 0, 1, 1));
                    // bench against the wall, dustbin by every other column (APPROXIMATION)
                    var bp = a + along * (d + 2f) + n2 * 0.6f;
                    if (d + 3f < len) furniture.Box(0, V(bp, baseY + 0.45f), n, Vector3.up, alongV, new Vector3(0.25f, 0.05f, 0.9f), KangraBuildingGenerator.Concrete);
                    if (((int)d / 4) % 2 == 0) furniture.Box(1, V(cp + n2 * 0.5f, baseY + 0.4f), n, Vector3.up, alongV, new Vector3(0.2f, 0.4f, 0.2f), KangraBuildingGenerator.Tank);
                }
                // raised boarding platform under the canopy
                mb.Quad(0, V(o0, baseY), V(o1, baseY), V(o1, baseY + 0.18f), V(o0, baseY + 0.18f), FCell(wc, FPlain), n);
                mb.Quad(1, V(a, baseY + 0.18f), V(b, baseY + 0.18f), V(o1, baseY + 0.18f), V(o0, baseY + 0.18f), KangraBuildingGenerator.Concrete, Vector3.up);
                // perpendicular bus bays (yellow), clear of the driving line through the yard
                var uv = new Rect(0.6f, 0.1f, 0.3f, 0.3f);
                for (float d = 2f; d + 4.2f < len && !sty.angledBays; d += 4.2f)
                {
                    Vector2 s0 = a + along * d + n2 * (depth + 0.4f), s1 = s0 + n2 * 12f;
                    if (!Inside(st.ring, new Vector3(s1.x, 0, s1.y))) continue;
                    bool blocked = false;
                    foreach (var q in drive) if (SegDist(q, V(s0, 0), V(s1, 0)) < 2.5f) { blocked = true; break; }
                    if (blocked) continue;
                    Vector3 w = alongV * 0.075f;
                    Vector3 P0 = V(s0, st.Yard(V(s0, 0)) - 0.105f), P1 = V(s1, st.Yard(V(s1, 0)) - 0.105f);
                    marks.Quad(0, P0 - w, P0 + w, P1 + w, P1 - w, uv, Vector3.up);
                    bayCount++;
                }
                // name board on the canopy fascia, facing the bays
                Board(parent, SignTexFor(st.name), (a + b) * 0.5f + n2 * (depth + 0.05f), baseY + ch + 1.2f, new Vector3(n.x, 0, n.z), Mathf.Min(10f, len * 0.8f));
            }
            if (sty.angledBays) bayCount += AngledBays(st, route, marks);

            // gate board where the route enters the station (facing traffic arriving)
            Vector3 entry = st.accessPos; float bd = float.MaxValue;
            foreach (var q in drive) { float dd = DistRing(st.ring, q); if (dd < bd) { bd = dd; entry = q; } }
            Vector3 outward = entry - st.centroid; outward.y = 0; outward.Normalize();
            var gate = new Vector2(entry.x, entry.z) - new Vector2(outward.x, outward.z) * 2f + new Vector2(-outward.z, outward.x) * 7f;
            GateBoard(parent, SignTexFor(st.name), gate, st.Yard(V(gate, 0)) - 0.3f, outward);

            // facility signs at the real OSM amenity positions
            foreach (var (am, pos) in st.facilities)
            {
                string tex = am == "toilets" ? "sign_toilets.png" : am == "public_bath" ? "sign_bath.png" : "sign_water.png";
                var p2 = new Vector2(pos.x, pos.z);
                SmallSign(parent, SignTex(tex), p2, st.Yard(pos) - 0.12f, (V(c2, 0) - V(p2, 0)).normalized * -1f);
            }

            // street lights around the yard edge every ~25 m (APPROXIMATION)
            var lights = new RoadDressing.MB(2);
            for (int i = 0; i < st.ring.Count; i++)
            {
                Vector3 a = st.ring[i], b = st.ring[(i + 1) % st.ring.Count];
                float len = Vector3.Distance(a, b);
                for (float d = 6f; d < len - 4f; d += 25f)
                {
                    var p = Vector3.Lerp(a, b, d / len);
                    var inward = (st.centroid - p); inward.y = 0; inward.Normalize();
                    p += inward * 2.5f;
                    bool onDrive = false; foreach (var q in drive) if (Vector2.Distance(new Vector2(q.x, q.z), new Vector2(p.x, p.z)) < 4f) { onDrive = true; break; }
                    if (onDrive) continue;
                    float y = st.Yard(p) - 0.12f;
                    var f = (b - a); f.y = 0; f.Normalize();
                    var rt = Vector3.Cross(Vector3.up, f);
                    lights.Box(0, new Vector3(p.x, y + 3.6f, p.z), rt, Vector3.up, f, new Vector3(0.08f, 3.6f, 0.08f), KangraBuildingGenerator.Concrete);
                    lights.Box(0, new Vector3(p.x, y + 7.1f, p.z) + inward * 0.9f, rt, Vector3.up, f, new Vector3(0.05f, 0.05f, 0.05f) + inward * 0f + new Vector3(0.9f, 0f, 0f) * 0f, KangraBuildingGenerator.Concrete);
                    lights.Box(1, new Vector3(p.x, y + 7.0f, p.z) + inward * 1.6f, rt, Vector3.up, f, new Vector3(0.25f, 0.08f, 0.4f), new Rect(0, 0, 1, 1));
                    col.Box(0, new Vector3(p.x, y + 3.6f, p.z), rt, Vector3.up, f, new Vector3(0.12f, 3.6f, 0.12f), new Rect(0, 0, 1, 1));
                }
            }

            var go = Emit(mb, $"Terminal_{st.wayId}", parent, new[] { bm.facade, bm.roof }, folder, false, ShadowCastingMode.On);
            var cm = col.ToMesh($"Terminal_{st.wayId}_col"); AssetDatabase.CreateAsset(cm, $"{folder}/Terminal_{st.wayId}_col.asset");
            go.AddComponent<MeshCollider>().sharedMesh = cm;
            if (!marks.Empty) Emit(marks, $"TerminalBays_{st.wayId}", parent, new[] { m.markings }, folder, false, ShadowCastingMode.Off);
            if (!furniture.Empty) Emit(furniture, $"TerminalFurniture_{st.wayId}", parent, new[] { bm.roof, bm.roof }, folder, false, ShadowCastingMode.On);
            var lamp = Lit("M_StreetLamp", null, new Color(1f, 0.95f, 0.85f), 0.5f, new Color(1.6f, 1.45f, 1.1f));
            if (!lights.Empty) Emit(lights, $"TerminalLights_{st.wayId}", parent, new[] { bm.roof, lamp }, folder, false, ShadowCastingMode.On);
            Debug.Log($"[Station] {st.name}: terminal {Mathf.Abs(KangraBuildingGenerator.Area(poly)):0} m² ({floors} floors, APPROX), canopy {bestLen:0} m, {bayCount} bus bays, {st.facilities.Count} OSM facility signs");
        }

        /// <summary>Buses parked in a diagonal row along the yard road (as seen in imagery of Dharamshala ISBT): 45° stalls on the
        /// side of the driving line with more yard, every 4.5 m. Layout is an APPROXIMATION of the observed pattern.</summary>
        static int AngledBays(OSMImporter.StationData st, RoutePath route, RoadDressing.MB marks)
        {
            var uv = new Rect(0.6f, 0.1f, 0.3f, 0.3f);
            var pts = new List<(Vector3 p, Vector3 f)>();
            for (float s = 0; s <= route.Length; s += 4.5f)
            {
                route.Sample(s, 0, out var p, out var f);
                if (Inside(st.ring, p) && DistRing(st.ring, p) > 6f) pts.Add((p, f));
            }
            if (pts.Count < 3) return 0;
            int left = 0, right = 0;
            foreach (var (p, f) in pts) { var r = Vector3.Cross(Vector3.up, f); if (Inside(st.ring, p + r * 12f)) right++; if (Inside(st.ring, p - r * 12f)) left++; }
            float side = right >= left ? 1f : -1f;
            int n = 0;
            foreach (var (p, f) in pts)
            {
                var r = Vector3.Cross(Vector3.up, f) * side;
                var diag = (r + f).normalized;                                    // 45° to the drive line
                Vector3 s0 = p + r * 4.2f, s1 = s0 + diag * 11f;
                if (!Inside(st.ring, s1) || !Inside(st.ring, s0)) continue;
                bool clash = false;
                foreach (var (q, _) in pts) if (SegDist(q, s0, s1) < 3.6f) { clash = true; break; }
                if (clash) continue;
                Vector3 w = Vector3.Cross(Vector3.up, diag) * 0.075f;
                Vector3 P0 = new Vector3(s0.x, st.Yard(s0) - 0.105f, s0.z), P1 = new Vector3(s1.x, st.Yard(s1) - 0.105f, s1.z);
                marks.Quad(0, P0 - w, P0 + w, P1 + w, P1 - w, uv, Vector3.up);
                n++;
            }
            return n;
        }

        static Texture2D SignTexFor(string name) =>
            SignTex(name.IndexOf("Dharamshala", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "sign_dharamshala_isbt.png" : "sign_kangra_bus_stand.png");

        static Vector3 Out(Vector2 a, Vector2 b) { var d = (b - a).normalized; return new Vector3(d.y, 0, -d.x); }
        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        static void TankAt(RoadDressing.MB mb, Vector3 basePos, float r)
        {
            const int seg = 8; var cell = KangraBuildingGenerator.Tank;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r, d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r;
                mb.Quad(1, basePos + d0, basePos + d1, basePos + d1 + Vector3.up * 1.3f, basePos + d0 + Vector3.up * 1.3f, cell, (d0 + d1).normalized);
            }
        }

        /// <summary>Flat sign face (double-sided quad pair) with its own small material.</summary>
        static void Face(Transform parent, string name, Texture2D tex, Vector3 centre, Vector3 facing, float w, float h)
        {
            var mat = Lit("M_Sign_" + (tex ? tex.name : "blank"), tex, Color.white, 0.25f, new Color(0.25f, 0.25f, 0.25f));
            var mesh = new Mesh { name = name };
            Vector3 right = Vector3.Cross(Vector3.up, -facing).normalized * (w * 0.5f), up = Vector3.up * (h * 0.5f);
            mesh.vertices = new[] { centre - right - up, centre + right - up, centre + right + up, centre - right + up };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            // right is the reader's right, so BL→TR→BR is clockwise as seen by the reader (Unity front face)
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            // mesh is small and unique; keep it in the scene (no asset) — it is regenerated with the world
        }

        static void Board(Transform parent, Texture2D tex, Vector2 at, float y, Vector3 facing, float width)
        {
            float h = width / 4f;
            var c = new Vector3(at.x, y + h * 0.5f, at.y);
            Face(parent, "NameBoard", tex, c + facing * 0.03f, facing, width, h);
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube); back.name = "NameBoardBack"; back.transform.SetParent(parent, false);
            back.transform.SetPositionAndRotation(c - facing * 0.05f, Quaternion.LookRotation(facing)); back.transform.localScale = new Vector3(width + 0.2f, h + 0.2f, 0.12f);
            Object.DestroyImmediate(back.GetComponent<Collider>());
            back.GetComponent<Renderer>().sharedMaterial = Lit("M_SignBack", null, new Color(0.2f, 0.2f, 0.22f), 0.3f);
        }

        static void GateBoard(Transform parent, Texture2D tex, Vector2 at, float ground, Vector3 facing)
        {
            const float w = 6f, h = 1.5f;
            var mat = Lit("M_SignBack", null, new Color(0.2f, 0.2f, 0.22f), 0.3f);
            foreach (var x in new[] { -w * 0.45f, w * 0.45f })
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube); post.name = "GatePost"; post.transform.SetParent(parent, false);
                var side = Vector3.Cross(Vector3.up, facing).normalized;
                post.transform.SetPositionAndRotation(new Vector3(at.x, ground + 1.8f, at.y) + side * x, Quaternion.LookRotation(facing));
                post.transform.localScale = new Vector3(0.15f, 3.6f, 0.15f); post.GetComponent<Renderer>().sharedMaterial = mat;
            }
            var c = new Vector3(at.x, ground + 3.6f + h * 0.5f, at.y);
            Face(parent, "GateBoardFront", tex, c + facing * 0.06f, facing, w, h);
            Face(parent, "GateBoardBack", tex, c - facing * 0.06f, -facing, w, h);
        }

        static void SmallSign(Transform parent, Texture2D tex, Vector2 at, float ground, Vector3 facing)
        {
            facing.y = 0; if (facing.sqrMagnitude < 1e-3f) facing = Vector3.forward; facing.Normalize();
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube); post.name = "FacilitySignPost"; post.transform.SetParent(parent, false);
            post.transform.SetPositionAndRotation(new Vector3(at.x, ground + 1.1f, at.y), Quaternion.LookRotation(facing)); post.transform.localScale = new Vector3(0.06f, 2.2f, 0.06f);
            post.GetComponent<Renderer>().sharedMaterial = Lit("M_SignBack", null, new Color(0.2f, 0.2f, 0.22f), 0.3f);
            Object.DestroyImmediate(post.GetComponent<Collider>());
            var c = new Vector3(at.x, ground + 2.45f, at.y);
            Face(parent, "FacilitySign", tex, c + facing * 0.04f, facing, 0.9f, 0.45f);
            Face(parent, "FacilitySignBack", tex, c - facing * 0.04f, -facing, 0.9f, 0.45f);
        }

        // ---- arrival zone at the end of the route inside the destination station
        static void Arrival(OSMImporter.StationData st, RoutePath route, Transform parent)
        {
            float s = Mathf.Max(0f, route.Length - 18f);
            route.Sample(s, 0f, out var p, out var f);
            var go = new GameObject("ArrivalZone");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(p + Vector3.up * 2f, Quaternion.LookRotation(f));
            var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(14f, 6f, 36f);
            var arr = go.AddComponent<RouteArrival>();
            arr.stationName = st.name; arr.routeName = route.routeName; arr.routeLengthM = route.Length;
        }
    }
}
