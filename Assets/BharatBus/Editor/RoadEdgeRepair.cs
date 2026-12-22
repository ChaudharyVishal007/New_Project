using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Road-edge repair (Docs/BUS_STUCK_ROOT_CAUSE_REPORT.md). Runs LAST, on the built world, and can be repeated.
    /// Verges: the vertical skirt at the end of the shoulder leans outward into a slope that meets the ground, so a wheel that
    /// leaves the shoulder rolls down and back up instead of dropping off a step. No triangle, carriageway vertex or terrain
    /// height changes; edges with a genuine fall, or with another road or building in the way, are left alone.
    /// Guards: the invisible collision shapes of barriers, parapets and walls become smooth rows with ends that flare away
    /// from the road; thin sign posts stop being solid (a 13 t bus would flatten them).
    /// </summary>
    public static class RoadEdgeRepair
    {
        /// <summary>Slopes tried for a verge, gentlest first (horizontal metres per metre of drop).</summary>
        public static readonly float[] Slopes = { 4f, 3f, 2f };
        /// <summary>Longest verge, and the smallest drop worth sloping (m).</summary>
        public const float MaxReach = 4.5f, MinDrop = 0.08f;
        /// <summary>Flared collision end of a barrier: length along the road and offset away from it (m).</summary>
        public const float FlareLength = 5f, FlareOut = 1.6f;
        const string GuardMaterialPath = "Assets/BharatBus/Art/Road/RoadsideGuard.physicMaterial";

        /// <summary>Slopes the verges of every road mesh within <paramref name="corridor"/> m of the main route (0 = all roads).</summary>
        public static string Verges(float corridor)
        {
            var near = corridor > 0 ? RouteCells(corridor) : null; var sb = new StringBuilder(); int sloped = 0, fall = 0, blocked = 0, flat = 0, meshes = 0;
            var reach = new List<float>(); Kinds.Clear(); Physics.SyncTransforms(); var pending = new List<(MeshCollider mc, Mesh m, Vector3[] v)>();
            foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None))
            {
                if (!mc.name.StartsWith("Road_") || !mc.sharedMesh || mc.sharedMesh.subMeshCount < 2) continue;
                var m = mc.sharedMesh; var v = m.vertices; var uv = m.uv; var T = mc.transform; bool changed = false;
                for (int i = 2; i < v.Length; i++)
                {
                    // builder order: shoulder inner, shoulder outer, skirt; the skirt's u is the outer u + 0.6 with the same v
                    if (Mathf.Abs(uv[i].x - uv[i - 1].x - 0.6f) > 0.002f || Mathf.Abs(uv[i].y - uv[i - 1].y) > 0.001f || Mathf.Abs(uv[i - 2].x) > 0.001f) continue;
                    Vector3 lip = T.TransformPoint(v[i - 1]), inner = T.TransformPoint(v[i - 2]); if (near != null && !near.Contains(Key(lip))) continue;
                    var o = lip - inner; o.y = 0; if (o.sqrMagnitude < 0.01f) continue; o.Normalize();
                    var old = T.TransformPoint(v[i]); var skirt = new Vector2(old.x - lip.x, old.z - lip.z).sqrMagnitude < 0.01f ? old : lip + Vector3.down * 1.6f; int r = Meet(lip, o, mc, out var foot);
                    if (r == 1) { skirt = foot; sloped++; reach.Add(Vector3.Distance(new Vector3(foot.x, 0, foot.z), new Vector3(lip.x, 0, lip.z))); } else if (r == 0) flat++; else if (r == -1) fall++; else blocked++;
                    var nv = T.InverseTransformPoint(skirt); if ((nv - v[i]).sqrMagnitude > 1e-6f) { v[i] = nv; changed = true; }
                }
                if (changed) { pending.Add((mc, m, v)); meshes++; }
            }
            foreach (var (mc, m, v) in pending) { m.vertices = v; m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); EditorUtility.SetDirty(m); mc.sharedMesh = null; mc.sharedMesh = m; }
            AssetDatabase.SaveAssets(); Physics.SyncTransforms(); reach.Sort();
            sb.Append($"Verges: {sloped} edge points sloped in {meshes} meshes (median reach {(reach.Count > 0 ? reach[reach.Count / 2] : 0):0.0} m); left alone: {flat} already level, {fall} genuine falls, {blocked} with a road or building beside them");
            return sb.ToString();
        }

        /// <summary>1 = slope meets the ground at foot; 0 = no step worth sloping; -1 = the ground falls away; -2 = something is in the way.</summary>
        static int Meet(Vector3 lip, Vector3 o, Collider self, out Vector3 foot)
        {
            foot = lip; int n = Mathf.RoundToInt(MaxReach / 0.25f); var g = new float[n + 1]; int clear = n;
            for (int k = 1; k <= n; k++)
            {
                var p = lip + o * (0.25f * k); float y = float.NaN; bool stop = false;
                int hits = Physics.RaycastNonAlloc(p + Vector3.up * 6f, Vector3.down, Hits, 16f, ~0, QueryTriggerInteraction.Ignore);
                for (int q = 0; q < hits; q++)
                {
                    ref readonly var h = ref Hits[q]; int kind = Kind(h.collider);
                    if (kind == 1) y = h.point.y;
                    else if (kind == 2 ? Mathf.Abs(h.normal.y) > 0.5f && h.point.y > lip.y - 2.5f && !(h.collider == self && k <= 2) : kind == 3) stop = true;
                }
                if (float.IsNaN(y) || stop) { clear = k - 1; break; } g[k] = y;
            }
            if (clear < 2) return -2; if (lip.y - g[1] < MinDrop) return 0;
            foreach (var s in Slopes) for (int k = 1; k <= clear; k++) if (lip.y - 0.25f * k / s <= g[k]) { foot = lip + o * (0.25f * k); foot.y = Mathf.Min(g[k], lip.y) - 0.12f; return 1; }
            return clear < n ? -2 : -1;
        }

        static readonly RaycastHit[] Hits = new RaycastHit[32];
        static readonly Dictionary<Collider, int> Kinds = new Dictionary<Collider, int>();
        /// <summary>1 terrain, 2 road, 3 building, 0 anything else (names are looked up once per collider).</summary>
        static int Kind(Collider c)
        {
            if (Kinds.TryGetValue(c, out int k)) return k; string n = c.name;
            return Kinds[c] = c is TerrainCollider ? 1 : n.StartsWith("Road_") ? 2 : n.StartsWith("Bld_") || n.StartsWith("Walls_") || n.StartsWith("Station") || n.StartsWith("Terminal") ? 3 : 0;
        }

        static long Key(Vector3 p) => ((long)Mathf.FloorToInt(p.x / 5f) << 32) ^ (uint)Mathf.FloorToInt(p.z / 5f);
        static HashSet<long> RouteCells(float corridor)
        {
            var set = new HashSet<long>(); var rt = Object.FindFirstObjectByType<RoutePath>(); rt.Build(); int r = Mathf.CeilToInt(corridor / 5f);
            for (float s = 0; s <= rt.Length; s += 4f) { rt.Sample(s, 0, out var p, out _); for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++) set.Add(Key(p + new Vector3(a * 5f, 0, b * 5f))); }
            return set;
        }

        struct Piece
        {
            public Vector3 c, x, y, z; public float Half => z.magnitude;
            /// <summary>End section at +z or -z: (-x,-y), (+x,-y), (+x,+y), (-x,+y).</summary>
            public Vector3[] Corners(int e) { var o = c + z * e; return new[] { o - x - y, o + x - y, o + x + y, o - x + y }; }
        }

        /// <summary>Rebuilds the collision shapes of the roadside props (visible meshes unchanged).</summary>
        public static string Guards()
        {
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(GuardMaterialPath);
            if (!pm) { pm = new PhysicsMaterial("RoadsideGuard") { dynamicFriction = 0.1f, staticFriction = 0.1f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum }; AssetDatabase.CreateAsset(pm, GuardMaterialPath); }
            int posts = 0, joins = 0, flares = 0, kept = 0, odd = 0, done = 0; Physics.SyncTransforms();
            foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None))
            {
                if (!mc.name.StartsWith("RoadProps_") || !mc.sharedMesh) continue; mc.sharedMaterial = pm;
                var m = mc.sharedMesh; var v = m.vertices; var col = m.colors32; var rows = new List<Piece>(); var solid = new List<Piece>();
                if (col.Length > 0 && col[0].r == Skinned) { done++; continue; } if (v.Length % 20 != 0) { odd++; continue; }
                for (int k = 0; k < v.Length; k += 20)
                {
                    if (col.Length == v.Length && col[k].r == 0) continue;                       // added by an earlier run
                    var q = new Piece { x = (v[k + 1] - v[k]) * 0.5f, y = (v[k + 2] - v[k + 1]) * 0.5f, z = (v[k + 8] - v[k + 9]) * 0.5f }; q.c = v[k] + q.x + q.y - q.z;
                    float hx = q.x.magnitude, hy = q.y.magnitude, hz = q.Half;
                    if (hx < 0.065f && hz < 0.065f && hy < 1.2f) { posts++; continue; }           // sign and chevron posts
                    if (hx <= 0.26f && hz > 0.3f && hy > 0.25f) rows.Add(q); else solid.Add(q);
                }
                // One continuous skin per wall: neighbours share their corners and the faces between them are left out. Separate boxes
                // left a small exposed end at every joint of a curve, and the corner of the bus caught on it (3465L, 7565L).
                var ends = rows.Select(q => new[] { q.Corners(1), q.Corners(-1) }).ToArray(); var link = new int[rows.Count, 2]; var gap = new float[rows.Count, 2];
                for (int i = 0; i < rows.Count; i++) for (int e = 0; e < 2; e++)
                {
                    var q = rows[i]; var dir = q.z * (e == 0 ? 1 : -1); var end = q.c + dir; link[i, e] = -1; float bd = 2.2f;
                    for (int j = 0; j < rows.Count; j++)
                    {
                        if (j == i || (rows[j].c - q.c).sqrMagnitude > 150f || Vector3.Dot(rows[j].c - q.c, dir) <= 0) continue;
                        for (int f = 0; f < 2; f++) { var d = rows[j].c + rows[j].z * (f == 0 ? 1 : -1) - end; float dist = new Vector2(d.x, d.z).magnitude; if (dist < bd) { bd = dist; link[i, e] = j * 2 + f; gap[i, e] = dist; } }
                    }
                }
                var add = new List<Vector3[][]>(); var closed = new bool[rows.Count, 2];
                for (int i = 0; i < rows.Count; i++) for (int e = 0; e < 2; e++)
                {
                    var q = rows[i]; var mine = ends[i][e]; int l = link[i, e];
                    if (l >= 0)
                    {
                        int j = l / 2, f = l % 2; if (link[j, f] != i * 2 + e) continue;           // not each other's neighbour: leave the end as it is
                        closed[i, e] = true; if (j < i) continue;
                        var theirs = ends[j][f]; var to = (Vector3[])theirs.Clone();                // the same side of the wall on both pieces
                        bool swap = Vector3.Dot(mine[1] - mine[0], theirs[1] - theirs[0]) < 0; if (swap) to = new[] { theirs[1], theirs[0], theirs[3], theirs[2] };
                        if (gap[i, e] > 0.35f) { add.Add(new[] { mine, to }); joins++; }
                        else for (int k = 0; k < 4; k++) { var mid = (mine[k] + to[k]) * 0.5f; mine[k] = mid; theirs[swap ? k ^ 1 : k] = mid; }
                        continue;
                    }
                    var end = q.c + q.z * (e == 0 ? 1 : -1); var side = Outward(mc.transform.TransformPoint(end), mc.transform.TransformVector(q.x)); if (side == Vector3.zero) continue;
                    var move = q.z.normalized * (e == 0 ? 1 : -1) * FlareLength + mc.transform.InverseTransformVector(side) * FlareOut;
                    add.Add(new[] { mine, mine.Select(c => c + move).ToArray(), null }); closed[i, e] = true; flares++;
                }
                kept += rows.Count + solid.Count; var V = new List<Vector3>(); var C = new List<Color32>(); var I = new List<int>();
                for (int i = 0; i < rows.Count; i++) Skin(V, C, I, ends[i][0], ends[i][1], !closed[i, 0], !closed[i, 1], Skinned);
                foreach (var q in solid) Skin(V, C, I, q.Corners(1), q.Corners(-1), true, true, Skinned);
                foreach (var q in add) Skin(V, C, I, q[0], q[1], false, q.Length == 3, 0);
                m.Clear(); m.indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                m.SetVertices(V); m.SetColors(C); m.SetTriangles(I, 0); m.RecalculateBounds(); EditorUtility.SetDirty(m); mc.sharedMesh = null; mc.sharedMesh = m; EditorUtility.SetDirty(mc);
            }
            AssetDatabase.SaveAssets(); Physics.SyncTransforms(); EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"Guards: {kept} solid pieces kept, {joins} gaps closed, {flares} ends flared, {posts} thin posts no longer solid, {odd} meshes skipped, {done} already done";
        }

        /// <summary>Unit direction away from the road at a barrier end, or zero when both sides or neither are road.</summary>
        static Vector3 Outward(Vector3 p, Vector3 x)
        {
            x.y = 0; x.Normalize(); bool r = Road(p + x * 1.8f), l = Road(p - x * 1.8f); return r == l ? Vector3.zero : r ? -x : x;
        }
        static bool Road(Vector3 p)
        {
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore)) if (h.collider.name.StartsWith("Road_") && h.normal.y > 0.7f) return true; return false;
        }
        /// <summary>Vertex colour of a mesh already turned into continuous skins; such a mesh is left alone.</summary>
        const byte Skinned = 254;
        /// <summary>A wall piece between two end sections (corners: left low, right low, right high, left high); end faces only where the wall really ends.</summary>
        static void Skin(List<Vector3> V, List<Color32> C, List<int> I, Vector3[] a, Vector3[] b, bool capA, bool capB, byte mark)
        {
            var mid = Vector3.zero; for (int i = 0; i < 4; i++) mid += (a[i] + b[i]) * 0.125f;
            void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 s)
            {
                int n = V.Count; if (Vector3.Dot(Vector3.Cross(q - p, r - p), (p + q + r + s) * 0.25f - mid) < 0) (q, s) = (s, q);     // faces point outward
                V.Add(p); V.Add(q); V.Add(r); V.Add(s); for (int i = 0; i < 4; i++) C.Add(new Color32(mark, mark, mark, 255)); I.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            Quad(a[0], a[3], b[3], b[0]); Quad(a[1], a[2], b[2], b[1]); Quad(a[3], a[2], b[2], b[3]);
            if (capA) Quad(a[0], a[1], a[2], a[3]); if (capB) Quad(b[0], b[1], b[2], b[3]);
        }
    }
}
