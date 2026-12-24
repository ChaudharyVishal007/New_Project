// People prefabs from Tools/Blender/build_himachali_people.py + bake_people_game.py, put in the crowd and at every bus stop (EDIT MODE).
//   unity command script run --file Tools/Graphics/P203Wire.cs --entry P203Wire.Run
// Each person: one skinned mesh and one material per detail level (3 levels), +Z forward by the Front marker, PersonFigure on
// the bones, no colliders. Bodies and faces: MakeHuman core assets (CC0); clothes, hair cuts, jewellery and shoes: our own.
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    public static class PeoplePrefabBuilder
    {
        const string Dir = "Assets/BharatBus/Art/People/Himachal";
        public static readonly string[] Names = { "Man", "GaddiElder", "OldMan", "YoungMan", "YoungMan2", "Boy", "Woman", "GaddiWoman", "OldWoman", "YoungWoman", "YoungWoman2", "Girl" };
        static readonly string[] LongDress = { "GaddiWoman" };

        static void Picture(string path, int size, bool normal, TextureImporterFormat f)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.sRGBTexture = !normal; ti.maxTextureSize = size; ti.mipmapEnabled = true; ti.isReadable = false;
            ti.alphaIsTransparency = !normal; ti.mipMapsPreserveCoverage = !normal; ti.alphaTestReferenceValue = 0.4f; ti.streamingMipmaps = false;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = size, format = f }); ti.SaveAndReimport();
        }

        static Material Mat(string path, string color, string normal)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(color)); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.18f); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; m.renderQueue = (int)RenderQueue.AlphaTest;
            if (normal != null) { m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal)); m.EnableKeyword("_NORMALMAP"); }
            m.enableInstancing = false; EditorUtility.SetDirty(m); return m;
        }

        public static string Build()
        {
            AssetDatabase.Refresh(); var log = new System.Text.StringBuilder(); var prefabs = new PersonFigure[Names.Length]; var passengers = new Passenger[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                string n = Names[i], b = $"{Dir}/{n}", fbx = b + ".fbx"; var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
                mi.isReadable = false; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.Generic; mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar; mi.optimizeGameObjects = false; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importNormals = ModelImporterNormals.Import;
                mi.importTangents = ModelImporterTangents.CalculateMikk; mi.meshCompression = ModelImporterMeshCompression.Medium; mi.maxBonesPerVertex = 2; mi.skinWeights = ModelImporterSkinWeights.Custom; mi.minBoneWeight = 0.01f; mi.SaveAndReimport();
                Picture(b + "_color.png", 1024, false, TextureImporterFormat.ASTC_8x8); Picture(b + "_normal.png", 512, true, TextureImporterFormat.ASTC_6x6);
                Picture(b + "_color1.png", 256, false, TextureImporterFormat.ASTC_6x6); Picture(b + "_color2.png", 128, false, TextureImporterFormat.ASTC_6x6);
                var mats = new[] { Mat($"{Dir}/M_{n}_0.mat", b + "_color.png", b + "_normal.png"), Mat($"{Dir}/M_{n}_1.mat", b + "_color1.png", null), Mat($"{Dir}/M_{n}_2.mat", b + "_color2.png", null) };
                var root = new GameObject(n); var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)); inst.name = "Model"; inst.transform.SetParent(root.transform, false); foreach (var an in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(an); foreach (var lg0 in inst.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lg0);   // Unity adds one for _LOD names
                Transform F(string k) => inst.GetComponentsInChildren<Transform>(true).First(t => t.name == k);
                var d = F("Front").position - inst.transform.position; d.y = 0f; inst.transform.rotation = Quaternion.FromToRotation(d.normalized, Vector3.forward) * inst.transform.rotation;
                var lods = new LOD[3]; float[] at = { 0.20f, 0.07f, 0.012f };
                for (int k = 0; k < 3; k++)
                {
                    var r = F($"{n}_LOD{k}").GetComponent<SkinnedMeshRenderer>(); r.sharedMaterial = mats[k]; r.quality = SkinQuality.Bone2; r.updateWhenOffscreen = false; r.skinnedMotionVectors = false;
                    r.shadowCastingMode = k < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; lods[k] = new LOD(at[k], new Renderer[] { r });
                }
                var lg = root.AddComponent<LODGroup>(); lg.SetLODs(lods); lg.RecalculateBounds();
                var pf = root.AddComponent<PersonFigure>(); pf.legL = F("thigh_l"); pf.legR = F("thigh_r"); pf.kneeL = F("calf_l"); pf.kneeR = F("calf_r"); pf.armL = F("upperarm_l"); pf.armR = F("upperarm_r"); pf.elbowL = F("lowerarm_l"); pf.elbowR = F("lowerarm_r"); pf.body = F("spine_01"); pf.head = F("head"); pf.model = inst.transform;
                bool child = n == "Boy" || n == "Girl", old = n.StartsWith("Old") || n == "GaddiElder"; pf.strideLength = child ? 1.0f : 1.25f; pf.legSwing = LongDress.Contains(n) ? 15f : old ? 20f : 26f; pf.armSwing = old ? 14f : 20f;
                var saved = PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/Person_{n}.prefab"); prefabs[i] = saved.GetComponent<PersonFigure>();
                var ps = root.AddComponent<Passenger>(); ps.figure = pf; ps.walkSpeed = old ? 1.0f : child ? 1.4f : 1.3f; passengers[i] = PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/Passenger_{n}.prefab").GetComponent<Passenger>(); Object.DestroyImmediate(root);
                log.AppendLine($"{n}: bones {(prefabs[i].legL && prefabs[i].kneeR && prefabs[i].elbowL && prefabs[i].head ? "ok" : "MISSING")}");
            }
            var go = GameObject.Find("Crowds") ?? new GameObject("Crowds"); var sc = go.GetComponent<StandCrowd>() ?? go.AddComponent<StandCrowd>();
            sc.prefabs = prefabs; sc.perStop = 0; sc.perStation = 16; sc.walkersPerStation = 4; EditorUtility.SetDirty(sc);
            var rw = go.GetComponent<RoadsideWalkers>() ?? go.AddComponent<RoadsideWalkers>(); rw.prefabs = prefabs; rw.verge = 1.5f; EditorUtility.SetDirty(rw); int stops = 0;
            foreach (var st in Object.FindObjectsByType<BusStop>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { st.passengerPrefabs = passengers; EditorUtility.SetDirty(st); stops++; }
            EditorSceneManager.MarkSceneDirty(go.scene); EditorSceneManager.SaveScene(go.scene); AssetDatabase.SaveAssets();
            return log + $"StandCrowd: {prefabs.Length} people; {stops} bus stops use them";
        }
    }
}
