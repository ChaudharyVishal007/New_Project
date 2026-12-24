// A thin solid floor on every bus shelter's drawn concrete plinth, so waiting people stand on it and not through it (EDIT MODE; run again after a world rebuild).
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BharatBus.EditorTools
{
    public static class ShelterFloors
    {
        const string Name = "ShelterFloor";

        /// <summary>Finds each plinth by probing the drawn road-props mesh round the stop, and fits a box collider to it.</summary>
        public static string Build()
        {
            var log = new System.Text.StringBuilder(); int made = 0; var stops = Object.FindObjectsByType<BusStop>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var st in stops) { foreach (var n in new[] { Name, "ShelterBench" }) { var old = st.transform.Find(n); if (old) Object.DestroyImmediate(old.gameObject); } }
            Physics.SyncTransforms();
            foreach (var st in stops.OrderBy(s => s.sequence))
            {
                var tr = st.transform; Vector3 c = st.waitingArea.position;
                var props = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(m => m.name.StartsWith("RoadProps_") && m.sharedMesh && m.GetComponent<Renderer>() && m.GetComponent<Renderer>().bounds.Contains(c)).ToList();
                float xl = 1e9f, xh = -1e9f, zl = 1e9f, zh = -1e9f, top = float.NaN; int hits = 0;
                foreach (var mf in props)
                {
                    var go = new GameObject("probe") { layer = 31 }; go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); go.transform.localScale = mf.transform.lossyScale; var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; Physics.SyncTransforms();
                    for (float x = -8f; x <= 1f; x += 0.1f)
                        for (float z = -5f; z <= 5f; z += 0.1f)
                        {
                            var p = tr.TransformPoint(new Vector3(x, 0f, z)); if (!Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var g, 12f, 1, QueryTriggerInteraction.Ignore)) continue;
                            foreach (var h in Physics.RaycastAll(g.point + Vector3.up * 0.9f, Vector3.down, 1.2f, 1 << 31, QueryTriggerInteraction.Ignore))      // below the bench is empty, below the roof is out of reach
                            {
                                if (h.normal.y < 0.99f || h.point.y > g.point.y + 0.8f) continue; if (float.IsNaN(top) && !Wide(h.point, tr)) continue; if (float.IsNaN(top)) top = h.point.y; if (Mathf.Abs(h.point.y - top) > 0.02f) continue;
                                var l = tr.InverseTransformPoint(h.point); xl = Mathf.Min(xl, l.x); xh = Mathf.Max(xh, l.x); zl = Mathf.Min(zl, l.z); zh = Mathf.Max(zh, l.z); hits++;
                            }
                        }
                    Object.DestroyImmediate(go);
                }
                if (hits < 200) continue;                                                              // a 2.0 x 4.4 m plinth gives about 900
                var f = new GameObject(Name) { layer = props[0].gameObject.layer }; f.transform.SetParent(tr, false); f.transform.position = tr.TransformPoint(new Vector3((xl + xh) / 2f, 0f, (zl + zh) / 2f)); f.transform.position = new Vector3(f.transform.position.x, top - 0.05f, f.transform.position.z); f.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(tr.forward, Vector3.up));
                f.AddComponent<BoxCollider>().size = new Vector3(xh - xl + 0.1f, 0.1f, zh - zl + 0.1f); 
                // the bench: 0.45 m in front of the back wall, on the side away from the road (RoadDressing.BusStopFurniture)
                var bn = new GameObject("ShelterBench") { layer = f.layer }; bn.transform.SetParent(tr, false); bn.transform.SetPositionAndRotation(f.transform.position - f.transform.right * 0.45f + Vector3.up * 0.27f, f.transform.rotation); bn.AddComponent<BoxCollider>().size = new Vector3(0.4f, 0.44f, Mathf.Min(3.2f, zh - zl));
                // a slab under a station's paved yard is buried: people stand on the yard there, so it gets no floor
                int buried = 0; for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (Physics.RaycastAll(f.transform.TransformPoint(new Vector3(i * (xh - xl) * 0.4f, 3f, j * (zh - zl) * 0.4f)), Vector3.down, 3f, 1, QueryTriggerInteraction.Ignore).Any(h => h.point.y > top + 0.03f)) buried++;
                if (buried >= 5) { Object.DestroyImmediate(f); log.Append($"{st.sequence} {st.stopName}: slab buried under the paving, no floor; "); EditorUtility.SetDirty(st); continue; }
                made++; EditorUtility.SetDirty(st); log.Append($"{st.sequence} {st.stopName}: {xh - xl:0.0} x {zh - zl:0.0} m; ");
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return $"{made} shelter floors: {log}";
        }

        /// <summary>The surface goes on at the same height 0.5 m along the road on one side: a floor, not a bench edge or a post top.</summary>
        static bool Wide(Vector3 p, Transform tr)
        {
            foreach (var d in new[] { tr.right * 0.8f, -tr.right * 0.8f }) if (Physics.Raycast(p + d + Vector3.up * 0.1f, Vector3.down, out var h, 0.2f, 1 << 31, QueryTriggerInteraction.Ignore) && Mathf.Abs(h.point.y - p.y) < 0.02f) return true;
            return false;
        }
    }
}
