using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// "Bharat Bus > Build Test Drive Scene" creates Assets/Scenes/TestDrive.unity: a flat ground
    /// with ramps and obstacles, a placeholder box bus driven by BusController, and a chase camera.
    /// Use it to try the driving model before the real Kangra map and bus model exist.
    /// Also creates the tags/layers from the README and the LocationDatabase if missing.
    /// Batch mode: -executeMethod BharatBus.EditorTools.TestSceneBuilder.Build
    /// </summary>
    public static class TestSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/TestDrive.unity";

        [MenuItem("Bharat Bus/Build Test Drive Scene")]
        public static void Build()
        {
            EnsureTagsAndLayers();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var gm = new GameObject("GameManager");
            gm.AddComponent<GameManager>().locationId = "test_drive";
            gm.AddComponent<BusInput>();

            // ---- ground and obstacles ----
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(100f, 1f, 100f);   // 1 km x 1 km
            Paint(ground, new Color(0.35f, 0.45f, 0.3f));
            ground.isStatic = true;

            var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            road.name = "Road";
            road.transform.position = new Vector3(0f, 0.01f, 200f);
            road.transform.localScale = new Vector3(9f, 0.02f, 800f);
            Paint(road, new Color(0.22f, 0.22f, 0.24f));
            road.isStatic = true;

            for (int i = 0; i < 4; i++)
            {
                var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ramp.name = "Slope_" + (6 + i * 3) + "pct";
                float ang = Mathf.Atan((6 + i * 3) / 100f) * Mathf.Rad2Deg;
                ramp.transform.position = new Vector3(-40f - i * 20f, 0f, 120f);
                ramp.transform.rotation = Quaternion.Euler(-ang, 0f, 0f);
                ramp.transform.localScale = new Vector3(12f, 1f, 80f);
                Paint(ramp, new Color(0.5f, 0.45f, 0.38f));
                ramp.isStatic = true;
            }
            for (int i = 0; i < 12; i++)
            {
                var cone = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cone.name = "Block_" + i;
                cone.transform.position = new Vector3(i % 2 == 0 ? 3f : -3f, 0.5f, 60f + i * 25f);
                Paint(cone, new Color(1f, 0.5f, 0.1f));
                cone.AddComponent<Rigidbody>().mass = 30f;
            }

            var bus = CreateBus(new Vector3(0f, 1.2f, 0f), Quaternion.identity, out var cabin);

            // ---- camera ----
            var camGo = Camera.main.gameObject;
            camGo.transform.position = new Vector3(0f, 6f, -15f);
            var busCam = camGo.AddComponent<BusCamera>();
            busCam.bus = bus.transform;
            busCam.cabinAnchor = cabin;

            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("Test drive scene built at " + ScenePath + ". Press Play: W/S drive, A/D steer, Space handbrake, C camera.");
        }

        public static void AddToBuildSettings(string path)
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == path)) list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        /// <summary>Placeholder 10 m hill bus driven by BusController. Swap the Body for a real model later.</summary>
        public static GameObject CreateBus(Vector3 position, Quaternion rotation, out Transform cabin)
        {
            var bus = new GameObject("Bus");
            bus.tag = "Player";
            bus.transform.SetPositionAndRotation(position, rotation);
            var rb = bus.AddComponent<Rigidbody>();

            bool hrtc = HRTCBusBuilder.Available;
            if (hrtc) HRTCBusBuilder.PrepareAssets();
            Vector3 eye = new Vector3(0.7f, 2.3f, 4.3f);
            if (hrtc) eye = HRTCBusBuilder.AddBody(bus.transform);
            else
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.name = "Body";
                body.transform.SetParent(bus.transform, false);
                body.transform.localPosition = new Vector3(0f, 1.5f, 0f);
                body.transform.localScale = new Vector3(2.5f, 2.6f, 10f);
                Paint(body, new Color(0.85f, 0.2f, 0.15f));

                var cab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cab.name = "Windscreen";
                Object.DestroyImmediate(cab.GetComponent<Collider>());
                cab.transform.SetParent(bus.transform, false);
                cab.transform.localPosition = new Vector3(0f, 2.1f, 5.01f);
                cab.transform.localScale = new Vector3(2.3f, 1.1f, 0.05f);
                Paint(cab, new Color(0.2f, 0.3f, 0.4f));
            }

            var com = new GameObject("CenterOfMass").transform;
            com.SetParent(bus.transform, false);
            com.localPosition = new Vector3(0f, 0.95f, -0.5f);   // rear engine, loaded luggage bays

            cabin = new GameObject("CabinCamAnchor").transform;
            cabin.SetParent(bus.transform, false);
            cabin.localPosition = eye;   // driver on the right in India

            var wcRoot = new GameObject("WheelColliders").transform;
            wcRoot.SetParent(bus.transform, false);
            var meshRoot = new GameObject("WheelMeshes").transform;
            meshRoot.SetParent(bus.transform, false);

            var front = new BusController.Axle { steering = true };
            var rear = new BusController.Axle { motor = true };
            // Volvo 9600 12.2 m: 6.2 m wheelbase; axle positions estimated from the side photo (Docs/VEHICLE_MODEL_ACCURACY_REPORT.md)
            float fz = hrtc ? 3.455f : 3.3f, rz = hrtc ? -2.745f : -2.8f;
            front.left = Wheel(wcRoot, meshRoot, "FL", new Vector3(-(hrtc ? 1.027f : 1.1f), 0.4f, fz), hrtc, out front.leftMesh);
            front.right = Wheel(wcRoot, meshRoot, "FR", new Vector3((hrtc ? 1.027f : 1.1f), 0.4f, fz), hrtc, out front.rightMesh);
            rear.left = Wheel(wcRoot, meshRoot, "RL", new Vector3(-(hrtc ? 1.086f : 1.1f), 0.4f, rz), hrtc, out rear.leftMesh);
            rear.right = Wheel(wcRoot, meshRoot, "RR", new Vector3((hrtc ? 1.086f : 1.1f), 0.4f, rz), hrtc, out rear.rightMesh);

            var ctrl = bus.AddComponent<BusController>();
            HRTCBusBuilder.EnsureBusComponents(bus);
            ctrl.axles = new[] { front, rear };
            ctrl.centerOfMass = com;
            TuneWheels(ctrl, rb);
            return bus;
        }

        static WheelCollider Wheel(Transform wcRoot, Transform meshRoot, string name, Vector3 pos, bool hrtc, out Transform mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(wcRoot, false);
            go.transform.localPosition = pos;
            var wc = go.AddComponent<WheelCollider>();
            wc.radius = 0.52f;
            if (hrtc)
            {
                var h = new GameObject(name).transform;
                h.SetParent(meshRoot, false);
                h.localPosition = pos;
                HRTCBusBuilder.AddWheel(h, pos.x < 0f, pos.z < 0f);
                mesh = h;
                return wc;
            }

            var m = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            m.name = name;
            Object.DestroyImmediate(m.GetComponent<Collider>());
            m.transform.SetParent(meshRoot, false);
            m.transform.localPosition = pos;
            var vis = m.transform;
            // cylinder axis is Y; rotate a child so the wheel spins correctly when posed
            var holder = new GameObject(name).transform;
            holder.SetParent(meshRoot, false);
            holder.localPosition = pos;
            vis.SetParent(holder, false);
            vis.localPosition = Vector3.zero;
            vis.localRotation = Quaternion.Euler(0f, 0f, 90f);
            vis.localScale = new Vector3(1.04f, 0.15f, 1.04f);
            Paint(m, new Color(0.08f, 0.08f, 0.08f));
            mesh = holder;
            return wc;
        }

        // Same values as BusSetupWizard's "Tune Bus Wheels".
        static void TuneWheels(BusController bus, Rigidbody rb)
        {
            float perWheel = bus.mass / 4f;
            foreach (var a in bus.axles)
                foreach (var wc in new[] { a.left, a.right })
                {
                    wc.mass = 120f;
                    wc.suspensionDistance = 0.28f;
                    wc.forceAppPointDistance = 0.1f;
                    var spring = wc.suspensionSpring;
                    spring.spring = perWheel * 9.81f * 3.2f / wc.suspensionDistance;
                    spring.damper = spring.spring * 0.08f;
                    spring.targetPosition = 0.4f;
                    wc.suspensionSpring = spring;
                    var fwd = wc.forwardFriction;
                    fwd.extremumSlip = 0.4f; fwd.extremumValue = 1.1f; fwd.asymptoteSlip = 0.8f; fwd.asymptoteValue = 0.6f; fwd.stiffness = 1.6f;
                    wc.forwardFriction = fwd;
                    var side = wc.sidewaysFriction;
                    // heavy-tyre grip on dry road (ESTIMATED): it slides before the bus can tip; the slope at small slip, and so normal steering, is the same as before
                    side.extremumSlip = a.steering ? 0.09f : 0.085f; side.extremumValue = 1.0f; side.asymptoteSlip = 0.4f; side.asymptoteValue = 0.88f; side.stiffness = a.steering ? 0.65f : 0.75f;
                    wc.sidewaysFriction = side;
                }
            rb.mass = bus.mass;
            rb.linearDamping = 0f;   // air and rolling resistance are modelled in BusController
            rb.angularDamping = 0.6f;
        }

        public static void Paint(GameObject go, Color c)
        {
            var r = go.GetComponent<Renderer>();
            var shader = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null
                ? Shader.Find("Universal Render Pipeline/Lit")
                : Shader.Find("Standard");
            var mat = new Material(shader) { color = c };
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder("Assets/Scenes/TestDriveMaterials")) AssetDatabase.CreateFolder("Assets/Scenes", "TestDriveMaterials");
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/TestDriveMaterials/" + go.name + ".mat");
            AssetDatabase.CreateAsset(mat, path);
            r.sharedMaterial = mat;
        }

        public static void EnsureTagsAndLayers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var tags = tm.FindProperty("tags");
            foreach (var t in new[] { "Animal", "TrafficVehicle" })
            {
                bool found = false;
                for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == t) found = true;
                if (!found) { tags.InsertArrayElementAtIndex(tags.arraySize); tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = t; }
            }
            var layers = tm.FindProperty("layers");
            foreach (var l in new[] { "Vehicles", "Minimap", "RoadMinor", "RoadDetail" })
            {
                bool found = false; int free = -1;
                for (int i = 8; i < layers.arraySize; i++)
                {
                    var s = layers.GetArrayElementAtIndex(i).stringValue;
                    if (s == l) found = true;
                    if (free < 0 && string.IsNullOrEmpty(s)) free = i;
                }
                if (!found && free >= 0) layers.GetArrayElementAtIndex(free).stringValue = l;
            }
            tm.ApplyModifiedProperties();
        }
    }
}
