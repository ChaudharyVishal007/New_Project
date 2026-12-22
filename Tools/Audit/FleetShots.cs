using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Fleet brief phase 10 (Edit Mode): front, rear, left, right and top orthographic views, front and rear three-quarter
// perspective views and a wireframe view of each vehicle, rendered off-screen to PNG files. Traffic prefabs are placed
// one at a time at a temporary spot high above the map and removed again; the HRTC bus is rendered where it stands.
//   unity command script run --file Tools/Audit/FleetShots.cs --entry FleetShots.Run --args '["<out dir>", "<name filter or empty>"]' --timeout 900
// Nothing in the scene is saved (temporary objects are destroyed; the scene is not marked dirty by camera renders).
public static class FleetShots
{
    static readonly (string name, Vector3 dir, bool ortho)[] Views =
    {
        ("front", Vector3.forward, true), ("rear", Vector3.back, true), ("left", Vector3.left, true), ("right", Vector3.right, true),
        ("top", Vector3.up, true), ("front34", new Vector3(-0.8f, 0.35f, 1f), false), ("rear34", new Vector3(0.8f, 0.35f, -1f), false),
    };

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.GetComponent<MeshFilter>()).ToArray();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.one);
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static void Shoot(GameObject go, Transform frame, string dir, string id, int w, int h)
    {
        var b = BoundsOf(go);
        var camGo = new GameObject("FleetShotCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camGo.AddComponent<Camera>(); cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.82f, 0.84f, 0.86f);
        var data = camGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.renderShadows = true;
        var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt;
        float r = b.extents.magnitude;
        foreach (var v in Views.Concat(new[] { ("wire", new Vector3(-0.8f, 0.35f, 1f), false) }))
        {
            var d = frame.TransformDirection(v.Item2.normalized);
            cam.orthographic = v.Item3; cam.orthographicSize = r * 0.62f; cam.fieldOfView = 30f;
            float dist = v.Item3 ? r * 3f : r / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            cam.transform.position = b.center + d * dist;
            cam.transform.rotation = Quaternion.LookRotation(-d, v.Item1 == "top" ? frame.forward : frame.up);
            cam.nearClipPlane = 0.05f; cam.farClipPlane = dist + r * 3f;
            bool wire = v.Item1 == "wire";
            if (wire) GL.wireframe = true;
            cam.Render();
            if (wire) GL.wireframe = false;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, $"{id}_{v.Item1}.png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(camGo);
    }

    public static string Run(string outDir, string filter)
    {
        Directory.CreateDirectory(outDir); int n = 0;
        var bus = Object.FindFirstObjectByType<BharatBus.BusController>();
        if (bus && (string.IsNullOrEmpty(filter) || "HRTC".Contains(filter)))
        {
            // a temporary copy high above the map (the scene bus stands under the bus-stand canopy); not saved, destroyed after
            var copy = Object.Instantiate(bus.gameObject); copy.hideFlags = HideFlags.HideAndDontSave;
            copy.transform.SetPositionAndRotation(new Vector3(0f, 3000f, 0f), Quaternion.identity);
            foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            Shoot(copy, copy.transform, outDir, "HRTC_Himsuta", 1600, 900); n++;
            Object.DestroyImmediate(copy);
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/BharatBus/Art/Traffic/Living" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid); var id = Path.GetFileNameWithoutExtension(p);
            if (!string.IsNullOrEmpty(filter) && !id.Contains(filter)) continue;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            var go = (GameObject)Object.Instantiate(prefab); go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.position = new Vector3(0f, 3000f, 0f);
            Shoot(go, go.transform, outDir, id, 1200, 800); n++;
            Object.DestroyImmediate(go);
        }
        return $"{n} vehicles × 8 views → {outDir}";
    }
}
