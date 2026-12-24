using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Worn road look (road realism, 2026-12-24): lays a thin see-through layer on the finished roads along every bus route — broken asphalt edges
    /// with spilled gravel, grass creeping onto the shoulder, patches, cracks, oil and shallow potholes — and puts worn paint on the lines.
    /// Looks only: no road, terrain or collision mesh changes, so the bus drives exactly as before. Where a patch lies is an APPROXIMATION
    /// (no survey exists); the edges follow the real road edges. Runs after RoadEdgeRepair.Verges and can be repeated.
    /// Textures: Tools/Blender/build_road_decals.py, Tools/Art/make_road_decals.py, Tools/Art/make_clean_asphalt.py.
    /// </summary>
    public static class RoadWear
    {
        const string Art = "Assets/BharatBus/Art/Road/", Tex = "Assets/BharatBus/Art/Textures/", RootName = "RoadWear", MeshPath = "Assets/BharatBus/Generated/World/RoadWear.asset";
        /// <summary>Roads this close to a route get the layer (m); its pieces are this long, and disappear beyond this distance (m).</summary>
        public const float Corridor = 30f, PieceSize = 120f, ShowWithin = 260f;
        const float Lift = 0.016f, Tile = 3.6f;

        struct Pt { public Vector3 l, c, r, lo, ro; public float s; public bool okL, okR, on; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct Corner { public Vector3 p; public uint n, t; public Vector2 uv; }
        static uint Pack(Vector4 v) { uint B(float f) => (uint)(byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(f, -1, 1) * 127f); return B(v.x) | B(v.y) << 8 | B(v.z) << 16 | B(v.w) << 24; }
        class Buf { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector4> t = new List<Vector4>(); public List<Vector2> uv = new List<Vector2>(); public List<int> i = new List<int>(); }

        /// <summary>Atlas cells (column, row from the bottom) of the single decals, their real size in metres (0 = road width) and how often they turn up.</summary>
        static readonly (string name, int cx, int cy, float w, float len, float share)[] Kinds =
        {
            ("patch", 0, 3, 2.3f, 2.8f, .14f), ("round patch", 1, 3, 1.6f, 1.9f, .15f), ("long patch", 0, 2, 2.4f, 5.5f, .11f), ("trench", 1, 2, 0f, 5f, .06f),
            ("crazing", 0, 1, 2.2f, 3.4f, .18f), ("cracks", 1, 1, 2.6f, 5.2f, .20f), ("oil", 0, 0, 1.5f, 2.3f, .10f), ("pothole", 1, 0, 1.0f, 1.1f, .06f),
        };

        /// <summary>Builds everything: materials, worn paint, the layer, wet look. Saves the scene.</summary>
        public static string Build()
        {
            if (EditorApplication.isPlaying) return "needs Edit Mode";
            var mat = Materials(); var near = Corridors(); Physics.SyncTransforms();
            foreach (var old in Object.FindObjectsByType<RoadWearLayer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);      // every earlier layer, not just the first
            var cells = new Dictionary<(int, int), Buf>(); int points = 0, runs = 0; var counts = new int[Kinds.Length]; float metres = 0f;
            foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).Where(c => c.name.StartsWith("Road_") && c.sharedMesh && c.sharedMesh.subMeshCount > 1).OrderBy(c => c.name, System.StringComparer.Ordinal))
            {
                var mr = mc.GetComponent<MeshRenderer>(); if (!mr || !mr.sharedMaterials[0] || mr.sharedMaterials[0].name != "M_Road") continue;      // asphalt only
                foreach (var run in Runs(mc, near)) { runs++; points += run.Count; metres += run[run.Count - 1].s - run[0].s; Lay(run, cells, counts); }
            }
            var root = new GameObject(RootName); var parent = GameObject.Find("Roads"); if (parent) root.transform.SetParent(parent.transform.parent, false);
            AssetDatabase.DeleteAsset(MeshPath); long tris = 0, corners = 0; bool first = true;
            foreach (var kv in cells.OrderBy(k => k.Key.Item1).ThenBy(k => k.Key.Item2))
            {
                var b = kv.Value; if (b.i.Count == 0) continue; tris += b.i.Count / 3; var centre = new Vector3((kv.Key.Item1 + .5f) * PieceSize, b.v[0].y, (kv.Key.Item2 + .5f) * PieceSize);
                var m = new Mesh { name = $"RoadWear_{kv.Key.Item1}_{kv.Key.Item2}", indexFormat = b.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                // 28 bytes a corner: directions need only 8 bits
                m.SetVertexBufferParams(b.v.Count, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
                m.SetVertexBufferData(b.v.Select((p, i) => new Corner { p = p - centre, n = Pack(b.n[i]), t = Pack(b.t[i]), uv = b.uv[i] }).ToArray(), 0, 0, b.v.Count); m.SetTriangles(b.i, 0); m.RecalculateBounds(); corners += b.v.Count;
                using (var so = new SerializedObject(m)) { so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }      // no second copy in memory
                if (first) { AssetDatabase.CreateAsset(m, MeshPath); first = false; } else AssetDatabase.AddObjectToAsset(m, MeshPath);
                var g = new GameObject(m.name); g.transform.SetParent(root.transform, false); g.transform.position = centre; g.isStatic = false;
                g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.lightProbeUsage = LightProbeUsage.Off;
            }
            var show = root.AddComponent<RoadWearLayer>(); show.showWithin = ShowWithin;
            var gloss = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "road_wear_gloss.png");
            foreach (var w in Object.FindObjectsByType<DayNightWeather>(FindObjectsSortMode.None))
            {
                if (!w.wetSurfaces.Contains(mat)) { int k = w.wetSurfaces.Length; w.wetSurfaces = w.wetSurfaces.Append(mat).ToArray(); if (w.wetGlossMaps != null && w.wetGlossMaps.Length > 0) { var gm = w.wetGlossMaps; System.Array.Resize(ref gm, k + 1); w.wetGlossMaps = gm; } }
                int at = System.Array.IndexOf(w.wetSurfaces, mat); if (w.wetGlossMaps != null && at < w.wetGlossMaps.Length) w.wetGlossMaps[at] = gloss; EditorUtility.SetDirty(w);
            }
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(root.scene); EditorSceneManager.SaveScene(root.scene);
            return $"[RoadWear] {metres / 1000f:0.0} km in {runs} stretches, {points} points, {root.transform.childCount} pieces, {tris} triangles, {corners} corners ({corners * 28 / 1048576f:0.0} MB); " + string.Join(", ", Kinds.Select((k, i) => $"{k.name} {counts[i]}"));
        }

        static HashSet<long> Corridors()
        {
            var set = new HashSet<long>(); var rt = Object.FindFirstObjectByType<RoutePath>(); if (rt.Length <= 0f) rt.Build(); int r = Mathf.CeilToInt(Corridor / 5f);
            void Near(Vector3 p) { for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++) set.Add(Key(p + new Vector3(a * 5f, 0, b * 5f))); }
            for (float s = 0; s <= rt.Length; s += 4f) { rt.Sample(s, 0, out var p, out _); Near(p); }
            foreach (var v in Resources.LoadAll<RouteVariant>("Routes")) foreach (var p in v.points) Near(rt.transform.TransformPoint(p));
            return set;
        }
        static long Key(Vector3 p) => ((long)Mathf.FloorToInt(p.x / 5f) << 32) ^ (uint)Mathf.FloorToInt(p.z / 5f);

        /// <summary>Reads the cross-sections back out of a road mesh (vertex order of RoadDressing.AddRoadSurface) as unbroken stretches near a route.</summary>
        static IEnumerable<List<Pt>> Runs(MeshCollider mc, HashSet<long> near)
        {
            var m = mc.sharedMesh; var v = m.vertices; var uv = m.uv; var T = mc.transform; int asphalt = (int)m.GetIndexCount(0) / 3; var run = new List<Pt>(); float lastV = 0;
            for (int i = 0; i + 8 < v.Length; i++)
            {
                bool section = Mathf.Abs(uv[i].x) < .001f && Mathf.Abs(uv[i + 1].x - .5f) < .001f && Mathf.Abs(uv[i + 2].x - 1f) < .001f && Mathf.Abs(uv[i + 3].x) < .001f && Mathf.Abs(uv[i + 6].x) < .001f
                    && Mathf.Abs(uv[i].y - uv[i + 1].y) < .001f && Mathf.Abs(uv[i].y - uv[i + 2].y) < .001f && (v[i] - v[i + 3]).sqrMagnitude < 1e-4f && (v[i + 2] - v[i + 6]).sqrMagnitude < 1e-4f;
                if (!section) continue;
                var p = new Pt { l = T.TransformPoint(v[i]), c = T.TransformPoint(v[i + 1]), r = T.TransformPoint(v[i + 2]), lo = T.TransformPoint(v[i + 4]), ro = T.TransformPoint(v[i + 7]) };
                p.on = near.Contains(Key(p.c)); float vv = uv[i].y; bool joins = run.Count > 0 && vv > lastV && (p.c - run[run.Count - 1].c).sqrMagnitude < 900f;
                if (p.on) { p.okL = Free(p.l, p.lo, asphalt); p.okR = Free(p.r, p.ro, asphalt); }
                if (run.Count > 0 && (!joins || !p.on)) { if (run.Count > 2) yield return run; run = new List<Pt>(); }
                if (p.on) { p.s = run.Count > 0 ? run[run.Count - 1].s + Vector3.Distance(p.c, run[run.Count - 1].c) : 0f; run.Add(p); }
                lastV = vv; i += 8;
            }
            if (run.Count > 2) yield return run;
        }

        static bool TopHit(Vector3 p, out RaycastHit h) => Physics.Raycast(p + Vector3.up * 1.4f, Vector3.down, out h, 3f, ~0, QueryTriggerInteraction.Ignore);
        /// <summary>True when the shoulder beside this edge is open: no other road, yard or prop lies over it.</summary>
        static bool Free(Vector3 edge, Vector3 outer, int _)
        {
            var o = outer - edge; o.y = 0; float w = o.magnitude; if (w < .2f) return false; var p = Vector3.Lerp(edge, outer, Mathf.Min(.5f, .35f / w));
            if (!TopHit(p, out var h) || !(h.collider is MeshCollider mc) || !mc.name.StartsWith("Road_") || Mathf.Abs(h.point.y - p.y) > .05f) return false;
            return mc.sharedMesh.subMeshCount > 1 && h.triangleIndex >= (int)mc.sharedMesh.GetIndexCount(0) / 3;      // gravel, not asphalt
        }

        static float Rand(Vector3 p, int k) { float f = Mathf.Sin(Mathf.Round(p.x) * 12.9898f + Mathf.Round(p.z) * 78.233f + k * 37.719f) * 43758.5453f; return f - Mathf.Floor(f); }

        static void Lay(List<Pt> run, Dictionary<(int, int), Buf> cells, int[] counts)
        {
            for (int side = 0; side < 2; side++)
                for (int i = 0, j; i + 1 < run.Count; i = j)
                {
                    j = Next(run, i, side); var a = run[i]; var b = run[j]; if (!(side == 0 ? a.okL && b.okL : a.okR && b.okR)) continue;
                    // the edge wanders in and out, so the asphalt never ends in a ruled line
                    var ea = Edge(a, side); var eb = Edge(b, side); var cell = Cell(cells, a.c);
                    Strip(cell, ea.At(-.35f + ea.wander), ea.At(ea.wander), ea.At(Mathf.Min(ea.width * .97f, .55f + ea.wander)), eb.At(-.35f + eb.wander), eb.At(eb.wander), eb.At(Mathf.Min(eb.width * .97f, .55f + eb.wander)), 0f, .0972f, .25f, a.s / Tile, b.s / Tile);
                    if (ea.width > .75f && eb.width > .75f)
                        Strip(cell, ea.At(ea.width - ea.grass), ea.At(ea.width - ea.grass * .5f), ea.At(ea.width * .995f), eb.At(eb.width - eb.grass), eb.At(eb.width - eb.grass * .5f), eb.At(eb.width * .995f), .254f, .375f, .496f, a.s / Tile + .37f, b.s / Tile + .37f);
                }
            // single marks: worse and better stretches of road, 7-26 m apart
            float s = 4f + 9f * Rand(run[0].c, 1); float end = run[run.Count - 1].s; int at = 0;
            while (s < end - 7f)
            {
                while (at + 2 < run.Count && run[at + 1].s < s) at++;
                var p = run[at]; float bad = Mathf.PerlinNoise(p.c.x * .004f + 31f, p.c.z * .004f + 7f), q = Rand(p.c, 2), acc = 0; int k = 0; for (; k < Kinds.Length - 1; k++) { acc += Kinds[k].share; if (q < acc) break; }
                var K = Kinds[k]; float width = Vector3.Distance(p.l, p.r), w = (K.w > 0 ? K.w * (.8f + .45f * Rand(p.c, 3)) : width / .93f), len = K.len * (.8f + .5f * Rand(p.c, 4));
                if (width > 4.2f && w <= width / .9f)
                {
                    float room = Mathf.Max(0, width * .5f - w * .42f - .1f), x = K.w <= 0 ? 0 : k >= 6 ? (Rand(p.c, 5) < .5f ? -1 : 1) * Mathf.Min(room, width * .25f) : Mathf.Lerp(-room, room, Rand(p.c, 5));
                    if (Decal(run, at, s, len, x, w, K.cx, K.cy, Rand(p.c, 6) < .5f, Rand(p.c, 7) < .5f, cells)) counts[k]++;
                }
                s += Mathf.Lerp(26f, 7f, bad) * (.7f + .6f * Rand(p.c, 8)) + len * .5f;
            }
        }

        /// <summary>The next cross-section worth a corner: points on a straight, even piece (within 4 mm in height, 2 cm sideways) are left out, up to 8 m.</summary>
        static int Next(List<Pt> run, int i, int side)
        {
            int j = i + 1; bool ok = side == 0 ? run[i].okL && run[j].okL : run[i].okR && run[j].okR;
            while (j + 1 < run.Count && run[j + 1].s - run[i].s < 8f && (side == 0 ? run[j + 1].okL : run[j + 1].okR) == ok)
            {
                for (int k = i + 1; k <= j; k++)
                {
                    float t = Mathf.InverseLerp(run[i].s, run[j + 1].s, run[k].s); var A = run[i]; var B = run[j + 1]; var P = run[k];
                    bool Off(Vector3 a, Vector3 b, Vector3 p) { var d = Vector3.Lerp(a, b, t) - p; float y = Mathf.Abs(d.y); var along = (b - a).normalized; d -= along * Vector3.Dot(d, along); d.y = 0; return y > .004f || d.magnitude > .02f; }
                    if (side == 0 ? Off(A.l, B.l, P.l) || Off(A.lo, B.lo, P.lo) || Off(A.c, B.c, P.c) : Off(A.r, B.r, P.r) || Off(A.ro, B.ro, P.ro) || Off(A.c, B.c, P.c)) return j;
                }
                j++;
            }
            return j;
        }

        struct Side { public Vector3 edge, inward, outward; public float width, wander, grass; public Vector3 At(float d) => (d < 0 ? edge - inward * d : edge + outward * d) + Vector3.up * Lift; }
        static Side Edge(Pt p, int side)
        {
            var e = side == 0 ? p.l : p.r; var o = (side == 0 ? p.lo : p.ro) - e; var c = p.c - e; float w = new Vector2(o.x, o.z).magnitude, h = new Vector2(c.x, c.z).magnitude;
            float n = Mathf.PerlinNoise(e.x * .19f + side * 50f, e.z * .19f), g = Mathf.PerlinNoise(e.x * .03f + 80f + side * 20f, e.z * .03f);
            return new Side { edge = e, outward = o / Mathf.Max(.01f, w), inward = c / Mathf.Max(.01f, h), width = w, wander = (n - .5f) * .42f, grass = Mathf.Min(w * .8f, Mathf.Lerp(.25f, 1.1f, g)) };
        }

        static Buf Cell(Dictionary<(int, int), Buf> cells, Vector3 p) { var k = (Mathf.FloorToInt(p.x / PieceSize), Mathf.FloorToInt(p.z / PieceSize)); if (!cells.TryGetValue(k, out var b)) cells[k] = b = new Buf(); return b; }

        static void Strip(Buf b, Vector3 a0, Vector3 a1, Vector3 a2, Vector3 b0, Vector3 b1, Vector3 b2, float u0, float u1, float u2, float va, float vb)
        {
            // rows are shared with the piece before when it ends exactly here
            int Row(Vector3 p0, Vector3 p1, Vector3 p2, float v)
            {
                for (int k = b.v.Count - 3; k >= 0 && k >= b.v.Count - 9; k--) if (b.v[k] == p0 && b.v[k + 1] == p1 && b.v[k + 2] == p2 && Mathf.Abs(b.uv[k].x - u0) < 1e-4f && Mathf.Abs(b.uv[k].y - v) < 1e-3f) return k;
                var n = Vector3.Cross(b1 - a1, p2 - p0).normalized; if (n.y < 0) n = -n; var t = (p2 - p0).normalized; float w = Vector3.Dot(Vector3.Cross(n, t), b1 - a1) < 0 ? -1 : 1;
                b.v.Add(p0); b.v.Add(p1); b.v.Add(p2); b.uv.Add(new Vector2(u0, v)); b.uv.Add(new Vector2(u1, v)); b.uv.Add(new Vector2(u2, v)); for (int i = 0; i < 3; i++) { b.n.Add(n); b.t.Add(new Vector4(t.x, t.y, t.z, w)); }
                return b.v.Count - 3;
            }
            int A = Row(a0, a1, a2, va), B = Row(b0, b1, b2, vb); bool up = Vector3.Cross(b0 - a0, a1 - a0).y > 0;
            for (int i = 0; i < 2; i++) foreach (int x in up ? new[] { A, B, A + 1, A + 1, B, B + 1 } : new[] { A, A + 1, B, A + 1, B + 1, B }) b.i.Add(x + i);
        }

        /// <summary>a0-a1 across the road at the near end, b0-b1 at the far end.</summary>
        static void Quad(Buf b, Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, float u0, float u1, float va, float vb)
        {
            int k = b.v.Count; var n = Vector3.Cross(b0 - a0, a1 - a0).normalized; bool flip = n.y < 0; if (flip) n = -n;
            var t = (a1 - a0).normalized * Mathf.Sign(u1 - u0); float w = Vector3.Dot(Vector3.Cross(n, t), (b0 - a0) * Mathf.Sign(vb - va)) < 0 ? -1 : 1; var tan = new Vector4(t.x, t.y, t.z, w);
            b.v.Add(a0); b.v.Add(a1); b.v.Add(b0); b.v.Add(b1); b.uv.Add(new Vector2(u0, va)); b.uv.Add(new Vector2(u1, va)); b.uv.Add(new Vector2(u0, vb)); b.uv.Add(new Vector2(u1, vb));
            for (int i = 0; i < 4; i++) { b.n.Add(n); b.t.Add(tan); }
            if (!flip) { b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k + 1); b.i.Add(k + 2); b.i.Add(k + 3); } else { b.i.Add(k); b.i.Add(k + 1); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k + 3); b.i.Add(k + 2); }
        }

        static Vector3 On(Pt a, Pt b, float s, float x)
        {
            float t = Mathf.InverseLerp(a.s, b.s, s); Vector3 l = Vector3.Lerp(a.l, b.l, t), c = Vector3.Lerp(a.c, b.c, t), r = Vector3.Lerp(a.r, b.r, t); float h = Vector3.Distance(l, r) * .5f;
            return (x < 0 ? Vector3.LerpUnclamped(c, l, -x / h) : Vector3.LerpUnclamped(c, r, x / h)) + Vector3.up * (Lift + .003f);
        }

        /// <summary>One mark that follows bends, slope and camber: split at every road cross-section and at the crown.</summary>
        static bool Decal(List<Pt> run, int at, float s0, float len, float x, float w, int cx, int cy, bool mirror, bool turn, Dictionary<(int, int), Buf> cells)
        {
            float s1 = s0 + len, x0 = x - w * .5f, x1 = x + w * .5f; int last = at; while (last + 1 < run.Count && run[last].s < s1) last++; if (run[last].s < s1) return false;
            for (int k = 0; k < 3; k++)      // the road itself must be on top here (junctions, bridges, yards)
            {
                float ss = Mathf.Lerp(s0, s1, k * .5f); int j = at; while (j + 2 < run.Count && run[j + 1].s < ss) j++;
                foreach (float xx in new[] { x0 * .8f + x1 * .2f, x0 * .2f + x1 * .8f }) { var p = On(run[j], run[j + 1], ss, xx); if (!TopHit(p, out var h) || !h.collider.name.StartsWith("Road_") || Mathf.Abs(h.point.y - p.y) > .045f) return false; }
            }
            var cuts = new List<float> { s0 }; for (int j = at + 1; j < last; j++) if (run[j].s > s0 + .05f && run[j].s < s1 - .05f) cuts.Add(run[j].s); cuts.Add(s1);
            var xs = x0 < -.05f && x1 > .05f ? new[] { x0, 0f, x1 } : new[] { x0, x1 }; var cell = Cell(cells, run[at].c); const float pad = .002f;
            float U(float q) { float f = Mathf.InverseLerp(x0, x1, q); return .5f + .25f * (cx + Mathf.Lerp(pad, 1 - pad, mirror ? 1 - f : f)); } float V(float q) { float f = Mathf.InverseLerp(s0, s1, q); return .25f * (cy + Mathf.Lerp(pad, 1 - pad, turn ? 1 - f : f)); }
            for (int c = 0; c + 1 < cuts.Count; c++)
            {
                float mid = (cuts[c] + cuts[c + 1]) * .5f; int j = at; while (j + 2 < run.Count && run[j + 1].s < mid) j++;
                for (int e = 0; e + 1 < xs.Length; e++) Quad(cell, On(run[j], run[j + 1], cuts[c], xs[e]), On(run[j], run[j + 1], cuts[c], xs[e + 1]), On(run[j], run[j + 1], cuts[c + 1], xs[e]), On(run[j], run[j + 1], cuts[c + 1], xs[e + 1]), U(xs[e]), U(xs[e + 1]), V(cuts[c]), V(cuts[c + 1]));
            }
            return true;
        }

        // ------------------------------------------------------------------ materials
        static Texture2D Import(string path, bool srgb, int max, bool normal = false, bool alpha = false, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            AssetDatabase.ImportAsset(path); var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.sRGBTexture = srgb && !normal;
            ti.wrapMode = wrap; ti.maxTextureSize = max; ti.mipmapEnabled = true; ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 8; ti.alphaIsTransparency = false; ti.mipMapsPreserveCoverage = false; ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : ti.alphaSource; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void SeeThrough(Material m, int order)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_BlendModePreserveSpecular", 0f); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_QueueOffset", order); m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON"); m.renderQueue = (int)RenderQueue.Transparent + order; m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
        }

        static Material Materials()
        {
            string p = Art + "Materials/M_RoadWear.mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(p); if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, p); }
            mat.SetTexture("_BaseMap", Import(Art + "road_decals.png", true, 2048, false, true)); mat.SetTexture("_BumpMap", Import(Art + "road_decals_nor.png", false, 1024, true)); mat.EnableKeyword("_NORMALMAP"); mat.SetTexture("_MetallicGlossMap", Import(Art + "road_wear_gloss.png", false, 32, false, true)); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Smoothness", .45f); SeeThrough(mat, -49);
            var paint = AssetDatabase.LoadAssetAtPath<Material>(Art + "Materials/M_RoadMarkings.mat"); paint.SetTexture("_BaseMap", Import(Art + "road_paint_worn.png", true, 1024, false, true)); paint.SetTextureScale("_BaseMap", new Vector2(1f, .25f)); SeeThrough(paint, -50); EditorUtility.SetDirty(paint);
            Texture2D d = Import(Tex + "asphalt_clean_diff.jpg", true, 1024), n = Import(Tex + "asphalt_clean_nor_gl.jpg", false, 1024, true), k = Import(Tex + "asphalt_clean_mask.png", false, 1024, false, true), kw = Import(Tex + "asphalt_clean_mask_wet.png", false, 1024, false, true);
            foreach (var f in new[] { "Assets/BharatBus/Generated/World/M_Road.mat", Art + "Materials/M_RoadConcrete.mat" }) { var m = AssetDatabase.LoadAssetAtPath<Material>(f); m.SetTexture("_BaseMap", d); m.SetTexture("_BumpMap", n); m.SetTexture("_MetallicGlossMap", k); m.SetTexture("_OcclusionMap", k); EditorUtility.SetDirty(m); }
            foreach (var w in Object.FindObjectsByType<DayNightWeather>(FindObjectsSortMode.None)) for (int i = 0; w.wetGlossMaps != null && i < w.wetGlossMaps.Length; i++) if (w.wetGlossMaps[i] && w.wetGlossMaps[i].name == "asphalt_02_mask_wet_2k") { w.wetGlossMaps[i] = kw; EditorUtility.SetDirty(w); }
            EditorUtility.SetDirty(mat); AssetDatabase.SaveAssets(); return mat;
        }
    }
}
