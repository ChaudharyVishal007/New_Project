// P1-08: retaining walls and edge parapets for the levelled bus-station yards (EDIT MODE).
// StationDressing levels each yard (REAL_DATA OSM outline) at its access-road height. On the Dharamshala hillside that
// leaves the yard edge standing metres above the slope on one side (a floating slab with a dark skirt) and cut into the
// hill on the other. Hill-town yards stand on stone retaining walls, so:
//   DERIVED       where the yard edge is > 0.4 m above the ground just outside: a stone wall face from the yard edge down
//                 into the ground; where the ground is > 0.4 m above the yard: a wall face holding the hill back
//   DERIVED       where the drop exceeds 1.2 m: a 0.9 m parapet with a collider, except within 12 m of the route (the bus's
//                 way in and out) and where a collider (an OSM barrier=wall, a building) is already on the edge
//   APPROXIMATION wall material and parapet size
// Separate objects ("StationRetaining"); the yard, the stations and the route are not modified.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    public static class StationRetaining
    {
        const string Dir = "Assets/BharatBus/Art/Road";
        const float Step = 1f, MinDrop = 0.4f, ParapetDrop = 1.2f, RouteClear = 12f;

        public static string Build()
        {
            var log = new StringBuilder();
            var old = GameObject.Find("StationRetaining"); if (old) Object.DestroyImmediate(old);
            var root = new GameObject("StationRetaining");
            var route = Object.FindFirstObjectByType<RoutePath>();
            typeof(RoutePath).GetMethod("Build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)?.Invoke(route, null);
            var routePts = new List<Vector3>(); for (float s = 0; s < route.Length; s += 2f) { route.Sample(s, 0f, out var p, out _); routePts.Add(p); }
            var stone = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/Materials/M_StoneWall.mat");
            var concrete = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/Materials/M_RoadConcrete.mat");
            Physics.SyncTransforms();

            foreach (var info in Object.FindObjectsByType<BusStationInfo>(FindObjectsSortMode.None))
            {
                var ring = info.footprint.ToList();
                if (Area(ring) < 0) ring.Reverse();                         // counter-clockwise: outward = right of each edge
                var wall = new Builder(); var par = new Builder();
                int wallM = 0, cutM = 0, parM = 0, skippedRoute = 0, skippedExisting = 0;
                for (int i = 0; i < ring.Count; i++)
                {
                    Vector3 a = ring[i], b = ring[(i + 1) % ring.Count];
                    var e = b - a; e.y = 0; float len = e.magnitude; if (len < 0.5f) continue;
                    var dir = e / len; var outN = new Vector3(dir.z, 0, -dir.x);
                    int n = Mathf.Max(1, Mathf.RoundToInt(len / Step));
                    for (int k = 0; k < n; k++)
                    {
                        Vector3 p0 = Vector3.Lerp(a, b, k / (float)n), p1 = Vector3.Lerp(a, b, (k + 1) / (float)n);
                        var mid = (p0 + p1) * 0.5f;
                        if (!Yard(mid - outN * 0.4f, out float yard)) continue;              // no yard surface here
                        float g0 = Ground(p0 + outN * 0.5f), g1 = Ground(p1 + outN * 0.5f);
                        float drop = yard - (g0 + g1) * 0.5f;
                        Vector3 q0 = new Vector3(p0.x, 0, p0.z) + outN * 0.03f, q1 = new Vector3(p1.x, 0, p1.z) + outN * 0.03f;
                        if (drop > MinDrop)
                        {
                            wall.Quad(q0, q1, yard, Mathf.Min(g0, g1) - 0.4f, outN);   // face down to below the ground line
                            wallM++;
                            if (drop > ParapetDrop)
                            {
                                if (routePts.Any(r => Flat(r - mid) < RouteClear)) { skippedRoute++; continue; }
                                var c = new Vector3(mid.x, yard + 0.45f, mid.z) - outN * 0.12f;
                                bool occupied = Physics.OverlapBox(c, new Vector3(0.45f, 0.4f, 0.1f), Quaternion.LookRotation(dir), ~0, QueryTriggerInteraction.Ignore)
                                                       .Any(col => !(col is TerrainCollider) && !col.name.StartsWith("Station") && !col.name.Contains("Apron") && !col.name.Contains("Yard") && !col.name.StartsWith("Road_Station"));
                                if (occupied) { skippedExisting++; continue; }
                                par.Box(q0 - outN * 0.15f, q1 - outN * 0.15f, yard, yard + 0.9f, 0.12f, outN);
                                parM++;
                            }
                        }
                        else if (drop < -MinDrop)
                        {
                            // ground higher than the yard: wall face on the yard side holding the slope
                            wall.Quad(q1 - outN * 0.06f, q0 - outN * 0.06f, Mathf.Max(g0, g1) + 0.3f, yard - 0.2f, -outN);
                            cutM++;
                        }
                    }
                }
                var go = new GameObject("Retaining_" + info.osmName); go.transform.SetParent(root.transform, false);
                if (!wall.Empty) Emit(go, "Walls", wall.Mesh("Retaining_" + Safe(info.osmName)), stone, false);
                if (!par.Empty) Emit(go, "Parapets", par.Mesh("Parapet_" + Safe(info.osmName)), concrete, true);
                var ds = go.AddComponent<DataSource>(); ds.dataClass = DataClass.Derived;
                ds.note = $"Retaining walls where the levelled yard of OSM way {info.osmWayId} stands above (or is cut into) the DEM ground: DERIVED from the yard and terrain heights; material and parapet size APPROXIMATION.";
                log.AppendLine($"{info.osmName}: retaining wall {wallM} m (yard above ground), {cutM} m (cut into the hill); parapet {parM} m; parapet skipped near the route {skippedRoute} m, existing wall/building {skippedExisting} m");
            }
            return log.ToString();
        }

        static string Safe(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
        static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;
        static float Area(List<Vector3> r) { float a = 0; for (int i = 0; i < r.Count; i++) { var p = r[i]; var q = r[(i + 1) % r.Count]; a += p.x * q.z - q.x * p.z; } return a * 0.5f; }

        static float Ground(Vector3 p)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                var tp = t.transform.position; var s = t.terrainData.size;
                if (p.x >= tp.x && p.z >= tp.z && p.x <= tp.x + s.x && p.z <= tp.z + s.z) return t.SampleHeight(p) + tp.y;
            }
            return p.y;
        }

        /// <summary>Height of the paved yard just inside the edge: the first non-terrain hit (station yard or road apron).</summary>
        static bool Yard(Vector3 p, out float y)
        {
            y = 0f;
            var hits = Physics.RaycastAll(new Vector3(p.x, 3000f, p.z), Vector3.down, 6000f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
            foreach (var h in hits)
            {
                if (h.collider is TerrainCollider) return false;
                var n = h.collider.name;
                if (n.Contains("Apron") || n.Contains("Yard") || n.StartsWith("Station") || n.StartsWith("Road")) { y = h.point.y; return true; }
            }
            return false;
        }

        static void Emit(GameObject parent, string name, Mesh m, Material mat, bool collider)
        {
            string path = $"Assets/BharatBus/Generated/World/{m.name}.asset";
            var dst = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (dst)
            {
                dst.Clear(); dst.SetVertices(m.vertices); dst.SetNormals(m.normals); dst.SetUVs(0, m.uv); dst.SetTriangles(m.triangles, 0);
                dst.RecalculateBounds(); dst.RecalculateTangents(); dst.UploadMeshData(false); EditorUtility.SetDirty(dst); Object.DestroyImmediate(m); m = dst;
            }
            else AssetDatabase.CreateAsset(m, path);
            var go = new GameObject(name); go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.On;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = m;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        class Builder
        {
            readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector3> n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> t = new List<int>();
            public bool Empty => t.Count == 0;
            float run;
            /// <summary>Vertical quad between two ground points, from yTop down to yBottom, facing <paramref name="normal"/>.</summary>
            public void Quad(Vector3 a, Vector3 b, float yTop, float yBottom, Vector3 normal)
            {
                int o = v.Count; float w = Flat(b - a);
                v.Add(new Vector3(a.x, yBottom, a.z)); v.Add(new Vector3(b.x, yBottom, b.z)); v.Add(new Vector3(b.x, yTop, b.z)); v.Add(new Vector3(a.x, yTop, a.z));
                uv.Add(new Vector2(run, yBottom / 1.5f)); uv.Add(new Vector2(run + w / 1.5f, yBottom / 1.5f)); uv.Add(new Vector2(run + w / 1.5f, yTop / 1.5f)); uv.Add(new Vector2(run, yTop / 1.5f));
                run += w / 1.5f;
                for (int k = 0; k < 4; k++) n.Add(normal);
                // front face = Cross(b - a, c - a) must point along the normal
                var fn = Vector3.Cross(v[o + 1] - v[o], v[o + 2] - v[o]);
                if (Vector3.Dot(fn, normal) >= 0) t.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); else t.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }
            /// <summary>Parapet block along a-b: outer face, inner face, top.</summary>
            public void Box(Vector3 a, Vector3 b, float y0, float y1, float half, Vector3 outN)
            {
                Quad(a + outN * half, b + outN * half, y1, y0, outN);
                Quad(b - outN * half, a - outN * half, y1, y0, -outN);
                int o = v.Count; var up = Vector3.up;
                v.Add(new Vector3(a.x, y1, a.z) - outN * half); v.Add(new Vector3(b.x, y1, b.z) - outN * half); v.Add(new Vector3(b.x, y1, b.z) + outN * half); v.Add(new Vector3(a.x, y1, a.z) + outN * half);
                for (int k = 0; k < 4; k++) { n.Add(up); uv.Add(new Vector2(k == 0 || k == 3 ? 0 : 1, k < 2 ? 0 : 0.2f)); }
                var fn = Vector3.Cross(v[o + 1] - v[o], v[o + 2] - v[o]);
                if (fn.y >= 0) t.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); else t.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }
            public Mesh Mesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); m.RecalculateTangents(); return m;
            }
        }
    }
}
