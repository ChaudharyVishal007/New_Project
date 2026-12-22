// Living traffic, step 1: prefabs for the vehicles converted from third-party CC0 tevy models
// (Tools/Blender/convert_tevy_traffic.py -> Assets/BharatBus/Art/Traffic/Living). Same conventions as TrafficPrefabBuilder
// (P2-01): model oriented by its Front marker, BoxCollider from the Size marker, kinematic Rigidbody, TrafficVehicle,
// TrafficPaint (shared paints), layer "Vehicles", tag "TrafficVehicle". Added here: three LODs, lamps (TrafficLights),
// front-wheel steer pivots, steering wheel, two-wheeler fork and lean, and class behaviour (acceleration, braking,
// cruise, bend caution, overtaking). Values are APPROXIMATIONS per vehicle class (Docs/INDIAN_TRAFFIC_RULES.md).
//   unity command script eval "return BharatBus.EditorTools.LivingTrafficPrefabBuilder.Build();"
// Vehicle pipeline (Docs/VEHICLE_PIPELINE.md): vehicles built by Tools/Blender/build_vehicle.py also come with a
// Traffic_<Name>.traffic.json sidecar (class behaviour and paints from the vehicle's spec), read here; their transparent
// glass slot "TrafficGlass" gets the shared M_TrafficGlass. Build("A,B") rebuilds only the named prefabs.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    public static class LivingTrafficPrefabBuilder
    {
        public const string Dir = "Assets/BharatBus/Art/Traffic/Living";

        public struct Spec
        {
            public string name; public TrafficVehicle.Kind kind;
            public float cruise, caution, accel, brake, comfort; public bool overtake;
            public (string colour, float w)[] paints;
        }

        // cruise km/h, bend caution, accel m/s², hardest brake m/s², planning brake m/s², may overtake
        public static readonly Spec[] Specs =
        {
            S("Hatchback2", TrafficVehicle.Kind.Car, 44, 1.0f, 2.2f, 7.5f, 5f, true, ("White", 4), ("Silver", 3), ("Red", 2), ("Grey", 2), ("Blue", 1.5f)),
            S("Estate", TrafficVehicle.Kind.Car, 46, 1.0f, 2.0f, 7.5f, 5f, true, ("White", 4), ("Silver", 3), ("Grey", 2), ("Black", 1.5f), ("Blue", 1)),
            S("SUV", TrafficVehicle.Kind.Suv, 45, 1.1f, 1.9f, 7f, 4.8f, true, ("White", 5), ("Black", 3), ("Silver", 2), ("Grey", 1.5f), ("Red", 0.5f)),
            S("Offroad", TrafficVehicle.Kind.Suv, 40, 1.2f, 1.7f, 6.5f, 4.5f, true, ("White", 2), ("Green", 2), ("Black", 2), ("Silver", 1), ("Red", 1)),
            S("Pickup", TrafficVehicle.Kind.Pickup, 40, 1.2f, 1.6f, 6.5f, 4.5f, false, ("White", 4), ("Silver", 2), ("Grey", 1)),
            S("MiniVan", TrafficVehicle.Kind.Van, 38, 1.2f, 1.5f, 6.5f, 4.5f, false, ("White", 5), ("Silver", 2), ("Blue", 1)),
            S("DeliveryVan", TrafficVehicle.Kind.Van, 38, 1.3f, 1.3f, 6f, 4.2f, false, ("White", 5), ("Yellow", 1), ("Silver", 1)),
            S("Taxi", TrafficVehicle.Kind.Taxi, 45, 1.0f, 2.0f, 7.5f, 5f, true, ("White", 8), ("Silver", 1)),              // hill taxis: white
            S("SportBike", TrafficVehicle.Kind.Bike, 46, 0.8f, 2.8f, 7f, 5.5f, true, ("Black", 3), ("Red", 2), ("Blue", 2), ("White", 1)),
            S("Cruiser", TrafficVehicle.Kind.Bike, 42, 0.9f, 2.3f, 6.5f, 5f, true, ("Black", 4), ("Green", 1), ("Red", 1), ("Silver", 1)),
            S("Scooter", TrafficVehicle.Kind.Scooter, 36, 0.9f, 2.0f, 6f, 4.5f, false, ("White", 2), ("Red", 2), ("Blue", 2), ("Grey", 2), ("Yellow", 1)),
            S("DumpTruck", TrafficVehicle.Kind.HeavyTruck, 30, 1.5f, 0.8f, 5f, 3.2f, false, ("Orange", 3), ("Yellow", 3), ("Red", 1), ("Blue", 1)),
            S("Mixer", TrafficVehicle.Kind.HeavyTruck, 28, 1.5f, 0.75f, 5f, 3.2f, false, ("White", 3), ("Orange", 2), ("Yellow", 1)),
            S("Tanker", TrafficVehicle.Kind.HeavyTruck, 30, 1.5f, 0.8f, 5f, 3.2f, false, ("White", 3), ("Red", 2), ("Orange", 2)),
            S("CityBus", TrafficVehicle.Kind.Bus, 36, 1.3f, 1.0f, 5.5f, 3.8f, false, ("Red", 2), ("Blue", 2), ("White", 2), ("Green", 1)),
            S("Ambulance", TrafficVehicle.Kind.Emergency, 45, 1.1f, 1.5f, 6.5f, 4.5f, false, ("White", 1)),
        };

        static Spec S(string n, TrafficVehicle.Kind k, float cruise, float caution, float accel, float brake, float comfort, bool overtake, params (string, float)[] paints) =>
            new Spec { name = n, kind = k, cruise = cruise, caution = caution, accel = accel, brake = brake, comfort = comfort, overtake = overtake, paints = paints };

        [System.Serializable] class Sidecar
        {
            public string name, kind; public float cruiseKmh, curveCaution, accel, brake, comfortBrake; public bool canOvertake;
            public string[] paintNames; public float[] paintWeights;
        }

        /// <summary>Specs of the pipeline vehicles, from their traffic sidecars.</summary>
        public static Spec[] PipelineSpecs()
        {
            var list = new List<Spec>();
            foreach (var f in System.IO.Directory.GetFiles(Dir, "Traffic_*.traffic.json"))
            {
                var c = JsonUtility.FromJson<Sidecar>(System.IO.File.ReadAllText(f));
                list.Add(new Spec { name = c.name, kind = (TrafficVehicle.Kind)System.Enum.Parse(typeof(TrafficVehicle.Kind), c.kind),
                    cruise = c.cruiseKmh, caution = c.curveCaution, accel = c.accel, brake = c.brake, comfort = c.comfortBrake, overtake = c.canOvertake,
                    paints = c.paintNames.Select((n, i) => (n, i < c.paintWeights.Length ? c.paintWeights[i] : 1f)).ToArray() });
            }
            return list.ToArray();
        }

        public static string Build() => Build(null);

        /// <summary>Builds the living-traffic prefabs; `only` = comma-separated names, or null for all.</summary>
        public static string Build(string only)
        {
            var onlySet = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(',').Select(x => x.Trim()));
            var log = new System.Text.StringBuilder();
            var detail = AssetDatabase.LoadAssetAtPath<Material>(TrafficPrefabBuilder.Dir + "/Materials/M_TrafficDetail.mat");
            var paints = new Dictionary<string, Material>();
            foreach (var g in AssetDatabase.FindAssets("M_TrafficPaint_", new[] { TrafficPrefabBuilder.Dir + "/Materials" }))
            { var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); paints[m.name.Replace("M_TrafficPaint_", "")] = m; }
            var lampHead = LampMat("M_TrafficLamp_Head", new Color(0.92f, 0.92f, 0.86f));
            var lampTail = LampMat("M_TrafficLamp_Tail", new Color(0.45f, 0.04f, 0.03f));
            var lampInd = LampMat("M_TrafficLamp_Indicator", new Color(0.75f, 0.42f, 0.06f));
            var layer = LayerMask.NameToLayer("Vehicles");

            var glass = GlassMat("M_TrafficGlass", new Color(0.07f, 0.09f, 0.11f, 0.62f), 0.92f);
            var lens = GlassMat("M_TrafficLens", new Color(0.85f, 0.9f, 0.95f, 0.10f), 0.96f);     // clear headlamp cover
            foreach (var spec in Specs.Concat(PipelineSpecs()))
            {
                if (onlySet != null && !onlySet.Contains(spec.name)) continue;
                string fbx = $"{Dir}/Traffic_{spec.name}.fbx";
                var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
                if (mi == null) { log.AppendLine($"{spec.name}: FBX missing"); continue; }
                // materials are imported only for their slot NAMES (an unused slot is dropped from the FBX, so submesh order
                // varies); every renderer is then given the project materials by name below
                mi.isReadable = false; mi.importAnimation = false; mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                mi.importNormals = ModelImporterNormals.Import; mi.SaveAndReimport();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);

                var root = new GameObject(spec.name);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model); inst.name = "Model"; inst.transform.SetParent(root.transform, false);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);   // steer pivots are added inside
                var front = inst.transform.Find("Front"); var size = inst.transform.Find("Size");
                var dirToFront = front.position - inst.transform.position; dirToFront.y = 0f;
                inst.transform.rotation = Quaternion.FromToRotation(dirToFront.normalized, Vector3.forward) * inst.transform.rotation;
                Vector3 sz = size.localPosition; float L = Mathf.Abs(sz.x), W = Mathf.Abs(sz.y), H = Mathf.Abs(sz.z);

                MeshRenderer R(string n) { var t = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n); return t ? t.GetComponent<MeshRenderer>() : null; }
                var body = R("Body"); var lod1 = R("Body_LOD1"); var lod2 = R("Body_LOD2"); var lamps = R("Lamps"); var rider = R("Rider"); var fork = R("Fork");
                var wheels = inst.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("Wheel_")).ToArray();
                var steer = R("SteeringWheel"); var axisT = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "SteeringAxis");
                var paint0 = paints[spec.paints[0].colour];
                var texMat = TexMat(spec.name);
                Material ByName(Material imported)
                {
                    string n = imported ? imported.name : "";
                    return n.StartsWith("TrafficPaint") ? paint0 : n.StartsWith("TrafficTex") ? (texMat ? texMat : detail) : n.StartsWith("TrafficGlass") ? glass : n.StartsWith("TrafficLens") ? lens : detail;
                }
                foreach (var r in new[] { body, lod1, lod2, rider, fork }) if (r) r.sharedMaterials = r.sharedMaterials.Select(ByName).ToArray();
                foreach (var r in wheels) r.sharedMaterials = new[] { detail };
                if (steer) steer.sharedMaterials = new[] { detail };
                if (lamps) lamps.sharedMaterials = new[] { lampHead, lampTail, lampInd, lampInd };
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.lightProbeUsage = LightProbeUsage.Off; }
                body.shadowCastingMode = ShadowCastingMode.On;                                  // one shadow caster per vehicle (LOD0 body)
                if (lamps) lamps.shadowCastingMode = ShadowCastingMode.Off;

                // steering: front wheels (towards +Z after orienting) get a pivot at the hub; the fork carries a bike's front wheel
                var steerPivots = new List<Transform>();
                bool two = spec.kind == TrafficVehicle.Kind.Bike || spec.kind == TrafficVehicle.Kind.Scooter;
                if (two && fork) steerPivots.Add(fork.transform);
                else
                {
                    float zMax = wheels.Length > 0 ? wheels.Max(w => root.transform.InverseTransformPoint(w.transform.position).z) : 0f;
                    foreach (var w in wheels.Where(w => root.transform.InverseTransformPoint(w.transform.position).z > zMax - 0.3f))
                    {
                        var piv = new GameObject("Steer_" + w.name).transform;
                        piv.SetParent(w.transform.parent, false); piv.position = w.transform.position; piv.rotation = root.transform.rotation;
                        w.transform.SetParent(piv, true); steerPivots.Add(piv);
                    }
                }
                float wheelbase = wheels.Length > 1 ? wheels.Max(w => root.transform.InverseTransformPoint(w.transform.position).z) - wheels.Min(w => root.transform.InverseTransformPoint(w.transform.position).z) : L * 0.6f;

                // LODs: LOD0 body + wheels + lamps (+ rider, fork, steering wheel), LOD1 decimated body + wheels + lamps, LOD2 one merged mesh
                var extras = new List<Renderer>(); if (rider) extras.Add(rider); if (fork) extras.Add(fork);
                var lod0R = new List<Renderer> { body }; lod0R.AddRange(wheels); lod0R.AddRange(extras); if (lamps) lod0R.Add(lamps); if (steer) lod0R.Add(steer);
                var lod1R = new List<Renderer> { lod1 }; lod1R.AddRange(wheels); lod1R.AddRange(extras);   // lamps (4 batches) only up close: batch budget
                var lg = root.AddComponent<LODGroup>();
                float big = Mathf.Clamp01(L / 12f);
                lg.SetLODs(new[] { new LOD(Mathf.Lerp(0.16f, 0.22f, big), lod0R.ToArray()), new LOD(Mathf.Lerp(0.045f, 0.06f, big), lod1R.ToArray()), new LOD(0.01f, new Renderer[] { lod2 }) });
                lg.RecalculateBounds();

                var bc = root.AddComponent<BoxCollider>(); bc.center = new Vector3(0, H * 0.5f, 0); bc.size = new Vector3(two ? 0.8f : W * 0.92f, H, L);
                var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
                var tv = root.AddComponent<TrafficVehicle>();
                tv.kind = spec.kind; tv.length = L; tv.cruiseKmh = spec.cruise; tv.curveCaution = spec.caution;
                tv.accel = spec.accel; tv.brakeDecel = spec.brake; tv.comfortBrake = spec.comfort; tv.canOvertake = spec.overtake;
                tv.twoWheeler = two; tv.wheelbase = Mathf.Max(1f, wheelbase);
                tv.wheels = wheels.Select(w => w.transform).ToArray();
                { var e = wheels.Length > 0 ? wheels[0].GetComponent<MeshFilter>().sharedMesh.bounds.extents : new Vector3(0.3f, 0.3f, 0.3f); tv.wheelRadius = Mathf.Max(e.y, e.z); }
                tv.steerPivots = steerPivots.ToArray();
                if (steer && axisT) { tv.steeringWheel = steer.transform; tv.steeringAxis = steer.transform.parent.InverseTransformDirection(axisT.position - steer.transform.position).normalized; }
                if (two) tv.leanRoot = inst.transform;
                tv.groundMask = 1;
                var tl = root.AddComponent<TrafficLights>();
                tl.lamps = lamps ? new Renderer[] { lamps } : new Renderer[0]; tl.head = lampHead; tl.tail = lampTail; tl.indicator = lampInd;
                var tp = root.AddComponent<TrafficPaint>();
                tp.paints = spec.paints.Select(p => paints[p.colour]).ToArray(); tp.weights = spec.paints.Select(p => p.w).ToArray();
                // TrafficPaint swaps slot 0: only renderers whose slot 0 is the paint (textured-only bodies keep their atlas)
                tp.bodies = new Renderer[] { body, lod1, lod2, fork }.Where(r => r && r.sharedMaterials.Length > 0 && r.sharedMaterials[0] == paint0).ToArray();
                if (tp.bodies.Length == 0) Object.DestroyImmediate(tp);
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                root.tag = "TrafficVehicle";

                string path = $"{Dir}/Traffic_{spec.name}.prefab";
                int tris = Tris(body) + wheels.Sum(Tris) + (lamps ? Tris(lamps) : 0) + extras.Sum(Tris);
                log.AppendLine($"{spec.name}: {L:0.0} x {W:0.00} x {H:0.00} m, wheelbase {wheelbase:0.00}, {wheels.Length} wheels r {tv.wheelRadius:0.00}, {steerPivots.Count} steer pivots, " +
                               $"LOD0 {tris} tris, LOD1 {Tris(lod1) + wheels.Sum(Tris)}, LOD2 {Tris(lod2)}, lamps {(lamps ? "yes" : "no")}, body materials [{string.Join(", ", body.sharedMaterials.Select(m => m ? m.name : "-"))}], {spec.kind}");
                PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        /// <summary>Per-vehicle material for a baked colour atlas (Traffic_&lt;name&gt;_Tex.png), or null.</summary>
        static Material TexMat(string name)
        {
            string png = $"{Dir}/Traffic_{name}_Tex.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            if (!tex) return null;
            var ti = (TextureImporter)AssetImporter.GetAtPath(png);
            ti.maxTextureSize = 512; ti.mipmapEnabled = true; ti.sRGBTexture = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
            string p = $"{Dir}/M_Traffic_{name}_Tex.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.4f); m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
        }

        /// <summary>Shared transparent glazing for the pipeline vehicles (URP Lit, transparent, alpha blend).</summary>
        static Material GlassMat(string name, Color c, float smooth)
        {
            string p = $"{TrafficPrefabBuilder.Dir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_AlphaClip", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetFloat("_BlendModePreserveSpecular", 1f); m.SetFloat("_SrcBlend", (float)BlendMode.One); m.EnableKeyword("_ALPHAPREMULTIPLY_ON");   // reflections keep full strength
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
        }

        static int Tris(Renderer r) { if (!r) return 0; var m = r.GetComponent<MeshFilter>().sharedMesh; int t = 0; for (int i = 0; i < m.subMeshCount; i++) t += (int)m.GetIndexCount(i) / 3; return t; }

        static Material LampMat(string name, Color c)
        {
            string p = $"{TrafficPrefabBuilder.Dir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.8f); m.SetFloat("_Metallic", 0f);
            m.SetColor("_EmissionColor", Color.black); m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
        }
    }
}
