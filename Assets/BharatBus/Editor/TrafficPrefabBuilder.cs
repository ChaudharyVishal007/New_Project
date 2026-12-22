// P2-01: traffic vehicle prefabs from the procedural FBXs (Tools/Blender/build_traffic_vehicles.py) (EDIT MODE).
//   unity command script run --file Tools/Graphics/P201Wire.cs --entry P201Wire.Run
// Per vehicle: model oriented by its Front marker (+Z forward), BoxCollider from the Size marker, kinematic Rigidbody,
// TrafficVehicle (kind, length, cruise, wheels, wheel radius), TrafficPaint (shared paint variants), LODGroup
// (LOD0 body + wheels, LOD1 decimated body + wheels, culled below 1.2 % of screen height), layer "Vehicles", tag
// "TrafficVehicle". Materials: M_TrafficDetail (64 px palette, point filter, no mips) and 9 shared paint colours.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    public static class TrafficPrefabBuilder
    {
        public const string Dir = "Assets/BharatBus/Art/Traffic";

        struct Spec { public string name; public TrafficVehicle.Kind kind; public float cruise, caution; public (string colour, float w)[] paints; }

        static readonly (string name, Color c)[] Colours =
        {
            ("White", new Color(0.80f, 0.80f, 0.78f)), ("Silver", new Color(0.62f, 0.63f, 0.64f)), ("Grey", new Color(0.32f, 0.33f, 0.34f)),
            ("Black", new Color(0.05f, 0.05f, 0.06f)), ("Red", new Color(0.55f, 0.07f, 0.06f)), ("Blue", new Color(0.10f, 0.24f, 0.56f)),
            ("Yellow", new Color(0.85f, 0.62f, 0.08f)), ("Orange", new Color(0.80f, 0.35f, 0.08f)), ("Green", new Color(0.12f, 0.35f, 0.20f)),
        };

        static readonly Spec[] Specs =
        {
            new Spec { name = "Hatchback", kind = TrafficVehicle.Kind.Car, cruise = 42f, caution = 1f, paints = new[] { ("White", 4f), ("Silver", 3f), ("Grey", 2f), ("Red", 2f), ("Blue", 1.5f), ("Black", 1f) } },
            new Spec { name = "Sedan", kind = TrafficVehicle.Kind.Taxi, cruise = 45f, caution = 1f, paints = new[] { ("White", 6f), ("Silver", 2f), ("Grey", 1f), ("Black", 1f) } },   // hill taxis: mostly white
            new Spec { name = "Utility", kind = TrafficVehicle.Kind.Car, cruise = 40f, caution = 0.9f, paints = new[] { ("White", 4f), ("Silver", 2f), ("Black", 1.5f), ("Grey", 1f) } },
            new Spec { name = "Tempo", kind = TrafficVehicle.Kind.Tempo, cruise = 32f, caution = 1.2f, paints = new[] { ("White", 2f), ("Yellow", 2f), ("Blue", 2f), ("Green", 1f) } },
            new Spec { name = "Truck", kind = TrafficVehicle.Kind.Truck, cruise = 30f, caution = 1.4f, paints = new[] { ("Orange", 3f), ("Yellow", 2f), ("Blue", 2f), ("Red", 1.5f), ("Green", 1f) } },
            new Spec { name = "Bus", kind = TrafficVehicle.Kind.Bus, cruise = 36f, caution = 1.3f, paints = new[] { ("Red", 2f), ("Blue", 2f), ("White", 2f), ("Green", 1f), ("Orange", 1f) } },
            new Spec { name = "Motorbike", kind = TrafficVehicle.Kind.Bike, cruise = 38f, caution = 0.8f, paints = new[] { ("Black", 3f), ("Red", 2f), ("Blue", 2f), ("Silver", 1f) } },
        };

        public static string Build()
        {
            var log = new System.Text.StringBuilder();
            // palette + materials
            var palPath = Dir + "/traffic_palette.png";
            var ti = (TextureImporter)AssetImporter.GetAtPath(palPath);
            ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport();
            if (!AssetDatabase.IsValidFolder(Dir + "/Materials")) AssetDatabase.CreateFolder(Dir, "Materials");
            var detail = Mat("M_TrafficDetail", Color.white, 0.35f, AssetDatabase.LoadAssetAtPath<Texture2D>(palPath));
            var paints = Colours.ToDictionary(c => c.name, c => Mat("M_TrafficPaint_" + c.name, c.c, 0.62f, null));
            ApplyLook();

            var layer = LayerMask.NameToLayer("Vehicles");
            foreach (var spec in Specs)
            {
                string fbx = $"{Dir}/Traffic_{spec.name}.fbx";
                var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
                mi.isReadable = false; mi.importAnimation = false; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);

                var root = new GameObject(spec.name);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model); inst.name = "Model"; inst.transform.SetParent(root.transform, false);
                // orient: Front marker -> +Z, ground at y = 0
                var front = inst.transform.Find("Front"); var size = inst.transform.Find("Size");
                var dirToFront = front.position - inst.transform.position; dirToFront.y = 0f;
                inst.transform.rotation = Quaternion.FromToRotation(dirToFront.normalized, Vector3.forward) * inst.transform.rotation;
                Vector3 sz = size.localPosition;                                           // (length, width, height) in metres
                float L = Mathf.Abs(sz.x), W = Mathf.Abs(sz.y), H = Mathf.Abs(sz.z);   // the FBX axis conversion flips signs

                var body = inst.transform.Find("Body").GetComponent<MeshRenderer>();
                var lod1 = inst.transform.Find("Body_LOD1").GetComponent<MeshRenderer>();
                var wheels = inst.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("Wheel")).ToArray();
                foreach (var r in new[] { body, lod1 }) r.sharedMaterials = new[] { paints[spec.paints[0].colour], detail };
                foreach (var r in wheels) r.sharedMaterials = r.sharedMaterials.Select(_ => detail).ToArray();
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>()) { r.shadowCastingMode = ShadowCastingMode.On; r.reflectionProbeUsage = ReflectionProbeUsage.Off; }
                lod1.shadowCastingMode = ShadowCastingMode.Off;

                var lg = root.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.08f, new Renderer[] { body }.Concat(wheels).ToArray()), new LOD(0.012f, new Renderer[] { lod1 }.Concat(wheels).ToArray()) });
                lg.RecalculateBounds();

                var bc = root.AddComponent<BoxCollider>(); bc.center = new Vector3(0, H * 0.5f, 0); bc.size = new Vector3(W, H, L);
                var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
                var tv = root.AddComponent<TrafficVehicle>();
                tv.kind = spec.kind; tv.length = L; tv.cruiseKmh = spec.cruise; tv.curveCaution = spec.caution;
                tv.wheels = wheels.Select(w => w.transform).ToArray();
                tv.wheelRadius = wheels.Length > 0 ? wheels[0].GetComponent<MeshFilter>().sharedMesh.bounds.extents.z : 0.3f;
                tv.groundMask = 1;                                                        // Default (roads, terrain); traffic sits on "Vehicles"
                var tp = root.AddComponent<TrafficPaint>();
                tp.paints = spec.paints.Select(p => paints[p.colour]).ToArray(); tp.weights = spec.paints.Select(p => p.w).ToArray(); tp.bodies = new Renderer[] { body, lod1 };
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                root.tag = "TrafficVehicle";

                string path = $"{Dir}/Traffic_{spec.name}.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root);
                log.AppendLine($"{spec.name}: {L:0.0} x {W:0.00} x {H:0.00} m, {wheels.Length} wheels r {tv.wheelRadius:0.00}, cruise {spec.cruise} km/h, {spec.paints.Length} paints");
            }
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        // glossy car paint: solid colours are non-metals under clear coat, flake colours are partly metallic (APPROXIMATION)
        static readonly Dictionary<string, (float metallic, float smooth)> PaintLook = new Dictionary<string, (float, float)>
        {
            { "Silver", (0.65f, 0.80f) }, { "Grey", (0.55f, 0.82f) }, { "Blue", (0.45f, 0.86f) }, { "Green", (0.35f, 0.86f) }, { "Black", (0.25f, 0.90f) },
        };

        /// <summary>Car-paint gloss on the shared paints, and the palette mask (metallic R, smoothness A per cell) on the
        /// shared detail material, so chrome, rubber, plastic and lamps differ. Changes materials only, no prefabs.</summary>
        public static string ApplyLook()
        {
            foreach (var g in AssetDatabase.FindAssets("M_TrafficPaint_ t:Material", new[] { Dir + "/Materials" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                var look = PaintLook.TryGetValue(m.name.Replace("M_TrafficPaint_", ""), out var l) ? l : (0f, 0.86f);
                m.SetFloat("_Metallic", look.Item1); m.SetFloat("_Smoothness", look.Item2);
                foreach (var c in Colours) if (m.name == "M_TrafficPaint_" + c.name) m.SetColor("_BaseColor", c.c); EditorUtility.SetDirty(m);
            }
            string mask = Dir + "/traffic_palette_mask.png"; AssetDatabase.ImportAsset(mask);
            var ti = (TextureImporter)AssetImporter.GetAtPath(mask); if (ti == null) return "palette mask missing";
            ti.sRGBTexture = false; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false; ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport();
            var d = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Materials/M_TrafficDetail.mat");
            d.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(mask)); d.EnableKeyword("_METALLICSPECGLOSSMAP"); d.SetFloat("_Smoothness", 1f);
            EditorUtility.SetDirty(d); AssetDatabase.SaveAssets(); return "look applied";
        }

        static Material Mat(string name, Color c, float smooth, Texture2D tex)
        {
            string p = $"{Dir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            if (tex) m.SetTexture("_BaseMap", tex);
            m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
        }
    }
}
