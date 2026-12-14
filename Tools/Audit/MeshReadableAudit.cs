// P1-03 mesh memory audit (EDIT MODE). Which mesh assets are Read/Write enabled, how much CPU-side memory that costs,
// and which of them the ENGINE needs readable at runtime in a player (the Editor always keeps mesh data, so Play Mode
// tests cannot catch a non-readable failure):
//   - MeshCollider whose transform has non-uniform / negative / skewed scale (re-cooked at runtime);
//   - ParticleSystem shape or renderer meshes;
//   - meshes referenced by scripts' serialized Mesh fields (unknown use: kept readable);
//   - anything outside Assets/BharatBus/Generated and Art (left untouched).
//   unity command script run --file Tools/Audit/MeshReadableAudit.cs --entry MeshReadableAudit.Run --args '["<report path>", false]'
// Second argument true = APPLY: turn Read/Write off on every readable model whose meshes need none of the above, and
// enable PlayerSettings "Prebake Collision Meshes". Prints exactly what it changed.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class MeshReadableAudit
{
    public static string Run(string reportPath, bool apply)
    {
        var sb = new StringBuilder();
        // ---- every mesh asset in the project area we own, grouped by its source file
        var meshPaths = new Dictionary<Mesh, string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/BharatBus" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p)) if (o is Mesh m) meshPaths[m] = p;
        }

        // ---- engine-side readers in the open scene(s)
        var mustStay = new Dictionary<Mesh, string>();
        void Keep(Mesh m, string why) { if (m && !mustStay.ContainsKey(m)) mustStay[m] = why; }
        foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!mc.sharedMesh) continue;
            var s = mc.transform.lossyScale;
            bool uniform = Mathf.Abs(s.x - s.y) < 1e-4f && Mathf.Abs(s.y - s.z) < 1e-4f && s.x > 0f;
            bool skew = HasSkew(mc.transform);
            if (!uniform || skew) Keep(mc.sharedMesh, $"MeshCollider '{mc.name}' scale {s} {(skew ? "skewed" : "")}");
        }
        foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Keep(ps.shape.mesh, $"ParticleSystem shape '{ps.name}'");
            var r = ps.GetComponent<ParticleSystemRenderer>(); if (r) Keep(r.mesh, $"ParticleSystem renderer '{ps.name}'");
        }
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!mb) continue;
            var so = new SerializedObject(mb); var it = so.GetIterator();
            while (it.NextVisible(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is Mesh m)
                    Keep(m, $"script field {mb.GetType().Name}.{it.propertyPath}");
        }

        // ---- per source file
        var files = meshPaths.GroupBy(kv => kv.Value).Select(g => new
        {
            path = g.Key, meshes = g.Select(kv => kv.Key).ToList(),
            importer = AssetImporter.GetAtPath(g.Key) as ModelImporter,
        }).ToList();

        long readableBytes = 0, freeableBytes = 0; int readable = 0, freeable = 0, keep = 0, assetMeshes = 0;
        var changed = new List<string>(); var kept = new List<string>();
        foreach (var f in files)
        {
            bool isModel = f.importer != null;
            bool isReadable = isModel ? f.importer.isReadable : f.meshes.Any(m => m.isReadable);
            long bytes = f.meshes.Sum(m => (long)UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(m));
            if (!isReadable) continue;
            readable += f.meshes.Count; readableBytes += bytes;
            var reasons = f.meshes.Where(mustStay.ContainsKey).Select(m => mustStay[m]).Distinct().ToList();
            bool owned = f.path.StartsWith("Assets/BharatBus/Generated/") || f.path.StartsWith("Assets/BharatBus/Art/");
            if (!owned) reasons.Add("outside Generated/ and Art/");
            if (reasons.Count > 0) { keep += f.meshes.Count; kept.Add($"{f.path}: {string.Join("; ", reasons.Take(3))}"); continue; }
            freeable += f.meshes.Count; freeableBytes += bytes;
            if (!isModel) assetMeshes += f.meshes.Count;
            if (apply)
            {
                if (isModel) { f.importer.isReadable = false; f.importer.SaveAndReimport(); }
                else foreach (var m in f.meshes) { var so = new SerializedObject(m); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(m); }
                changed.Add(f.path);
            }
        }
        if (apply)
        {
            AssetDatabase.SaveAssets();
            if (!PlayerSettings.bakeCollisionMeshes) { PlayerSettings.bakeCollisionMeshes = true; sb.AppendLine("PlayerSettings.bakeCollisionMeshes: false -> true"); }
        }

        sb.Insert(0, $"mesh assets under Assets/BharatBus: {meshPaths.Count} in {files.Count} files\n" +
                     $"readable: {readable} meshes, {readableBytes / 1048576.0:0.0} MB (Editor runtime size, CPU + GPU copies)\n" +
                     $"engine needs readable at runtime (kept): {keep} meshes\n" +
                     $"can be made non-readable: {freeable} meshes ({assetMeshes} .asset meshes), {freeableBytes / 1048576.0:0.0} MB\n" +
                     $"PlayerSettings.bakeCollisionMeshes: {PlayerSettings.bakeCollisionMeshes}\n" +
                     (apply ? $"APPLIED to {changed.Count} files\n" : "audit only (nothing changed)\n"));
        sb.AppendLine("\nkept readable:"); foreach (var k in kept.Take(40)) sb.AppendLine("  " + k);
        if (reportPath != "")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllText(reportPath, sb + "\nchanged files:\n" + string.Join("\n", changed));
        }
        return sb.ToString();
    }

    static bool HasSkew(Transform t)
    {
        // a rotated child under a non-uniformly scaled parent is skewed
        for (var p = t.parent; p; p = p.parent)
        {
            var s = p.localScale;
            if (!(Mathf.Abs(s.x - s.y) < 1e-4f && Mathf.Abs(s.y - s.z) < 1e-4f)) return true;
        }
        return false;
    }
}
