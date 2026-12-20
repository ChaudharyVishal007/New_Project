using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Road repair R1 (Docs/ROAD_NETWORK_AUDIT.md, finding F1): removes buildings that stand on a BUILT road anywhere in
    /// HP_Kangra, not only on the bus routes. A footprint overlapping a mapped road is a data conflict (DERIVED building
    /// placement against REAL_DATA road), so the building is the one removed — the importer's own rule for the main road.
    /// The road surfaces themselves are the probe: every upward-facing triangle of every Road_* collider (asphalt;
    /// shoulders and station yards excluded: carriageway submesh only) is sampled on a ~1 m interior grid; vertical rays from
    /// 30 m above down to 0.4 m above the surface find building chunk colliders standing on the asphalt.
    /// Whole buildings are deleted in place with <see cref="RouteVariantValidator.RemoveHitBuildings"/>; roads, terrain and
    /// other buildings are not touched. Modifies building chunk meshes and saves the scene: commit first.
    /// </summary>
    public static class RoadBuildingClearance
    {
        [MenuItem("Bharat Bus/Roads/Remove Buildings On Roads")]
        public static void Menu() => Debug.Log(Run(false));

        /// <param name="dryRun">count only: report the buildings that would be removed, change nothing</param>
        public static string Run(bool dryRun)
        {
            if (EditorApplication.isPlaying) return "stop Play Mode first";
            var stations = Object.FindObjectsByType<BusStationInfo>(FindObjectsSortMode.None);
            if (!Object.FindFirstObjectByType<RoutePath>()) return "open HP_Kangra first";
            Physics.SyncTransforms();
            var hitTris = new Dictionary<MeshCollider, HashSet<int>>();
            int probes = 0, roadsSeen = 0;
            void Hits(RaycastHit[] hs)
            {
                foreach (var h in hs)
                {
                    if (!(h.collider is MeshCollider mc) || !mc.name.StartsWith("Bld_") || h.triangleIndex < 0) continue;
                    if (!hitTris.TryGetValue(mc, out var set)) hitTris[mc] = set = new HashSet<int>();
                    set.Add(h.triangleIndex);
                }
            }
            bool InStation(Vector3 p)
            {
                foreach (var st in stations)
                {
                    if (st.footprint == null || st.footprint.Length < 3) continue;
                    bool inside = false; var r = st.footprint;
                    for (int i = 0, j = r.Length - 1; i < r.Length; j = i++)
                        if ((r[i].z > p.z) != (r[j].z > p.z) && p.x < (r[j].x - r[i].x) * (p.z - r[i].z) / (r[j].z - r[i].z) + r[i].x) inside = !inside;
                    if (inside) return true;
                }
                return false;
            }
            foreach (var rc in Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None))
            {
                if (!rc.name.StartsWith("Road_") || rc.name.StartsWith("Road_Station") || !rc.sharedMesh) continue;
                roadsSeen++;
                // submesh 0 is the carriageway (asphalt / concrete); submesh 1 the shoulders, where buildings may stand at the edge
                var m = rc.sharedMesh; var v = m.vertices; var t = m.GetTriangles(0); var tr = rc.transform;
                var uv = m.uv; bool hasUv = uv != null && uv.Length == v.Length;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = tr.TransformPoint(v[t[i]]), b = tr.TransformPoint(v[t[i + 1]]), c = tr.TransformPoint(v[t[i + 2]]);
                    var n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude < 1e-8f) continue;
                    if (Mathf.Abs(n.normalized.y) < 0.85f) continue;           // skirts and kerb faces: not the surface
                    // interior points only (barycentric margin), ~1 m apart: a building merely touching the asphalt edge stays
                    int k = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((b - a).magnitude, (c - a).magnitude, (c - b).magnitude) / 1f), 2, 40);
                    for (int u = 1; u < k; u++)
                        for (int w = 1; w < k - u; w++)
                        {
                            float fu = u / (float)k, fw = w / (float)k;
                            var p = a + (b - a) * fu + (c - a) * fw;
                            // across-road UV (0 = left edge, 1 = right edge): only the middle 60 % of the carriageway, so
                            // an estimated (DERIVED) width that is wider than the real lane does not remove edge buildings
                            if (hasUv) { float x = uv[t[i]].x + (uv[t[i + 1]].x - uv[t[i]].x) * fu + (uv[t[i + 2]].x - uv[t[i]].x) * fw; if (Mathf.Abs(x - 0.5f) > 0.3f) continue; }
                            if (InStation(p)) continue;
                            probes++;
                            Hits(Physics.RaycastAll(p + Vector3.up * 30f, Vector3.down, 29.6f));
                        }
                }
            }
            int pieces = hitTris.Sum(kv => kv.Value.Count);
            if (dryRun) { var (nb, _, ch) = RouteVariantValidator.RemoveHitBuildings(hitTris, true); return $"dry run: {roadsSeen} road colliders, {probes:N0} probes, {nb} buildings in {ch.Count} chunks would be removed ({pieces} collider triangles hit)"; }
            var (buildings, tris, chunks) = RouteVariantValidator.RemoveHitBuildings(hitTris);
            int emptied = RemoveEmptyColliders();
            AssetDatabase.SaveAssets();
            var scene = Object.FindFirstObjectByType<RoutePath>().gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"Buildings on built roads removed: {buildings} in {chunks.Count} chunks ({tris:N0} triangles), {emptied} emptied chunk colliders removed; {roadsSeen} road colliders, {probes:N0} probes";
        }

        /// <summary>A building chunk whose every building was removed keeps an empty LOD1 mesh; PhysX rejects an empty
        /// collision mesh with a console error, so the MeshCollider is removed (the empty renderers stay harmless).</summary>
        public static int RemoveEmptyColliders()
        {
            int n = 0;
            foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (mc.name.StartsWith("Bld_") && (!mc.sharedMesh || mc.sharedMesh.triangles.Length == 0)) { Object.DestroyImmediate(mc); n++; }
            if (n > 0) { var scene = Object.FindFirstObjectByType<RoutePath>().gameObject.scene; EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
            return n;
        }
    }
}
