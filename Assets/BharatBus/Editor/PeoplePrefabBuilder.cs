// P2-03: person prefabs from Tools/Blender/build_people.py and the StandCrowd in the scene (EDIT MODE).
//   unity command script run --file Tools/Graphics/P203Wire.cs --entry P203Wire.Run
// Prefab: model oriented by its Front marker (+Z forward), PersonFigure with the limbs, shared M_TrafficDetail palette
// material, no colliders, shadows only from LOD0 (one LOD: 0.6 k tris, culled below 1.5 % of screen height).
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    public static class PeoplePrefabBuilder
    {
        const string Dir = "Assets/BharatBus/Art/People";
        static readonly string[] Names = { "Man", "Woman", "Elder", "Child" };

        public static string Build()
        {
            var log = new System.Text.StringBuilder();
            var detail = AssetDatabase.LoadAssetAtPath<Material>("Assets/BharatBus/Art/Traffic/Materials/M_TrafficDetail.mat");
            var prefabs = new PersonFigure[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                string fbx = $"{Dir}/Person_{Names[i]}.fbx";
                var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
                mi.isReadable = false; mi.importAnimation = false; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport();
                var root = new GameObject(Names[i]);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)); inst.name = "Model"; inst.transform.SetParent(root.transform, false);
                Transform F(string n) => inst.GetComponentsInChildren<Transform>(true).First(t => t.name == n);   // nested under the FBX root
                var front = F("Front"); var d = front.position - inst.transform.position; d.y = 0f;
                inst.transform.rotation = Quaternion.FromToRotation(d.normalized, Vector3.forward) * inst.transform.rotation;
                var rends = inst.GetComponentsInChildren<MeshRenderer>();
                foreach (var r in rends) { r.sharedMaterials = r.sharedMaterials.Select(_ => detail).ToArray(); r.shadowCastingMode = ShadowCastingMode.On; r.reflectionProbeUsage = ReflectionProbeUsage.Off; }
                var lg = root.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(0.015f, rends) }); lg.RecalculateBounds();
                var pf = root.AddComponent<PersonFigure>();
                pf.legL = F("Leg_L"); pf.legR = F("Leg_R"); pf.armL = F("Arm_L"); pf.armR = F("Arm_R"); pf.body = F("Body");
                pf.strideLength = Names[i] == "Child" ? 1.0f : 1.3f;
                var saved = PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/Person_{Names[i]}.prefab"); Object.DestroyImmediate(root);
                prefabs[i] = saved.GetComponent<PersonFigure>();
                var sp = prefabs[i];   // check the SAVED prefab (the scene copy is destroyed above)
                log.AppendLine($"{Names[i]}: limbs {(sp.legL && sp.legR && sp.armL && sp.armR && sp.body ? "ok" : "MISSING")}");
            }
            var go = GameObject.Find("Crowds") ?? new GameObject("Crowds");
            var sc = go.GetComponent<StandCrowd>() ?? go.AddComponent<StandCrowd>();
            // P3-01: plain stops show real waiting passengers (BusStop), not decorative ones; Low profile: half
            sc.prefabs = prefabs; sc.perStop = 0; sc.perStation = 16; sc.walkersPerStation = 4; EditorUtility.SetDirty(sc);
            EditorSceneManager.MarkSceneDirty(go.scene); EditorSceneManager.SaveScene(go.scene);
            AssetDatabase.SaveAssets();
            return log + $"StandCrowd: {prefabs.Length} prefabs, {sc.perStop}/stop, {sc.perStation}+{sc.walkersPerStation} walkers/station, radius {sc.activeRadius} m";
        }
    }
}
