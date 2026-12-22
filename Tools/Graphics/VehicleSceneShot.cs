// Review captures of traffic prefabs in the open game scene (Edit mode, nothing is saved): the vehicles are placed on the
// ground ahead of the player bus, photographed, and removed again.
//   unity command script run --file Tools/Graphics/VehicleSceneShot.cs --entry VehicleSceneShot.Run --args '["HatchSmallA,Hatchback2","production/qa/evidence/x"]'
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class VehicleSceneShot
{
    const string Dir = "Assets/BharatBus/Art/Traffic/Living";
    public static string Run(string names, string outDir) => RunPaint(names, outDir, "");

    /// <summary>As Run, with every vehicle in one of the shared traffic paints (for example "Blue").</summary>
    public static string RunPaint(string names, string outDir, string paint)
    {
        var pm = string.IsNullOrEmpty(paint) ? null : AssetDatabase.LoadAssetAtPath<Material>($"Assets/BharatBus/Art/Traffic/Materials/M_TrafficPaint_{paint}.mat");
        Directory.CreateDirectory(outDir);
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene(); bool wasDirty = scene.isDirty;
        var bus = GameObject.FindGameObjectWithTag("Player"); if (!bus) return "FAIL no object tagged Player in " + scene.name;
        var made = new List<GameObject>(); var log = $"scene {scene.name}, bus at {bus.transform.position}\n";
        RenderTexture rt = null; Texture2D tex = null;
        try
        {
            var fwd = Vector3.ProjectOnPlane(bus.transform.forward, Vector3.up).normalized; var right = Vector3.Cross(Vector3.up, fwd);
            var list = names.Split(','); var centre = bus.transform.position + fwd * 14f;
            for (int i = 0; i < list.Length; i++)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/Traffic_{list[i].Trim()}.prefab"); if (!pf) { log += $"missing {list[i]}\n"; continue; }
                var p = centre + right * ((i - (list.Length - 1) * 0.5f) * 2.6f);
                bool hit = Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var h, 30f, ~LayerMask.GetMask("Vehicles"), QueryTriggerInteraction.Ignore); if (hit) p = h.point;
                var go = Object.Instantiate(pf, p, Quaternion.LookRotation(Vector3.ProjectOnPlane(-fwd, hit ? h.normal : Vector3.up), hit ? h.normal : Vector3.up));
                go.hideFlags = HideFlags.DontSave; made.Add(go);
                go.GetComponent<LODGroup>().ForceLOD(0);
                if (pm) foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { var ms = r.sharedMaterials; for (int k = 0; k < ms.Length; k++) if (ms[k] && ms[k].name.StartsWith("M_TrafficPaint_")) ms[k] = pm; r.sharedMaterials = ms; }
                log += $"{list[i]} at {p} on {(hit ? h.collider.name : "nothing")}\n";
            }
            var cg = new GameObject("ShotCam") { hideFlags = HideFlags.DontSave }; made.Add(cg);
            var cam = cg.AddComponent<Camera>(); if (Camera.main) cam.CopyFrom(Camera.main); cam.fieldOfView = 32; cam.nearClipPlane = 0.1f;
            rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; cam.targetTexture = rt; tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            var look = made[0].transform.position + Vector3.up * 0.65f; if (made.Count > 2) look = (look + made[1].transform.position + Vector3.up * 0.65f) * 0.5f;
            var views = new Dictionary<string, Vector3> { { "front34", -fwd * 7f + right * 5f + Vector3.up * 1.3f }, { "side", right * 9f + Vector3.up * 0.7f }, { "rear34", fwd * 7f - right * 5f + Vector3.up * 1.4f },
                { "headlamp", -fwd * 3.4f + right * 1.5f + Vector3.up * 0.35f }, { "taillamp", fwd * 3.4f - right * 1.9f + Vector3.up * 0.45f } };
            foreach (var v in views)
            {
                bool alone = v.Key != "front34" && v.Key != "rear34"; var at = alone ? made[0].transform.position + Vector3.up * 0.65f : look;
                for (int k = 1; k < made.Count - 1; k++) made[k].SetActive(!alone);      // the others would hide the first one
                cam.transform.position = at + v.Value; cam.transform.LookAt(at); cam.Render();
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes($"{outDir}/unity_{v.Key}.png", tex.EncodeToPNG());
            }
            cam.targetTexture = null;
        }
        finally { foreach (var g in made) Object.DestroyImmediate(g); if (rt) Object.DestroyImmediate(rt); if (tex) Object.DestroyImmediate(tex); }
        return log + $"scene dirty before/after: {wasDirty}/{scene.isDirty}";
    }
}
