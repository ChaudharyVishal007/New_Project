using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BharatBus.Mods
{
    /// <summary>
    /// Swaps what drives under the one scene <c>Bus</c> object: the built-in HRTC Himsuta bus, or an imported
    /// .vehiclemod. Every other system (camera, navigation, HUD, audio, traffic, route triggers) keeps its
    /// reference to the same BusController. The built-in configuration is captured once and restored EXACTLY;
    /// any failure while applying a mod restores it. See Docs/OFFLINE_VEHICLE_MODS.md.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(BusController))]
    public class VehicleHost : MonoBehaviour
    {
        [Header("Built-in parts (wired by the editor builder)")]
        public GameObject builtInBody;          // Body (model, LODs, cockpit, cabin)
        public BoxCollider bodyCollider;
        public Transform centerOfMass, cabinAnchor;
        public Transform[] headlightTransforms;
        public CockpitInstruments cockpit;
        [Header("Templates for imported materials (from shipped materials, so their shader variants are in the build)")]
        public Material opaqueTemplate, transparentTemplate;
        [Tooltip("Automotive glass for the panes of imported vehicles (BharatBus/VehicleGlass).")]
        public Material glassTemplate;
        [Tooltip("Not used directly: referencing these materials keeps their URP Lit keyword variants (normal map, emission, cutout, transparent) in the Android build.")]
        public Material[] variantKeepers;

        public static VehicleHost I { get; private set; }
        public string ActiveId { get; private set; } = Mods.ModSchema.BuiltInId;
        public bool IsBuiltIn => ActiveId == Mods.ModSchema.BuiltInId;
        public event Action<string> OnVehicleChanged;
        public string LastError { get; private set; }
        /// <summary>The working cockpit of the current garage bus; null for the built-in coach (it has its own, CockpitInstruments).</summary>
        public GarageCockpit Cockpit { get; private set; }

        BusController bus; Rigidbody rb; BusLights lights; BusDoor door;

        // ---- captured built-in state
        struct WheelState { public WheelCollider wc; public Vector3 localPos, center; public float radius, suspensionDistance, mass; public JointSpring spring; public Transform mesh; public Vector3 meshScale; }
        class Snapshot
        {
            public BusController.Axle[] axles; public List<WheelState> wheels = new List<WheelState>();
            public float mass, rideF, rideR, damping, arF, arR, lowSteer; public Vector3 inertia, com, comLocal;
            public Vector3 colCenter, colSize, cabinLocal; public Quaternion cabinRot; public Vector3[] headLocal;
            public Renderer[] headGlass, brake, reverse, indL, indR; public BusDoor.Leaf[] leaves; public float doorTime;
            public int capacity;
            public BusController.Powertrain powertrain;   // P5-04
        }
        Snapshot builtIn;
        /// <summary>The HRTC bus's own powertrain, as captured at start (P5-04).</summary>
        public BusController.Powertrain BuiltInPowertrain => builtIn?.powertrain;

        // ---- imported state
        static readonly int DriverViewId = Shader.PropertyToID("_DriverView"); readonly List<Material> panes = new List<Material>(); bool driverView;
        /// <summary>Glass of the imported vehicle, for tests.</summary>
        public IReadOnlyList<Material> Panes => panes;
        /// <summary>Tells an imported vehicle's glass that the driver looks out through it: panes modelled as thick boxes show their "outside" face to the driver too.</summary>
        public void SetDriverView(bool on) { if (on == driverView) return; driverView = on; foreach (var p in panes) if (p) p.SetFloat(DriverViewId, on ? 1f : 0f); }

        GameObject importedRoot; GlbLoader.Result loaded; readonly List<GameObject> extraParts = new List<GameObject>();

        void Awake()
        {
            I = this;
            bus = GetComponent<BusController>(); rb = GetComponent<Rigidbody>();
            lights = GetComponent<BusLights>(); door = GetComponent<BusDoor>(); pax = GetComponent<PassengerManager>();
        }
        PassengerManager pax;
        /// <summary>Seats of the vehicle being driven (the passenger capacity).</summary>
        public int Seats => pax ? pax.capacity : 0;

        void Start()
        {
            Capture();
            if (!GetComponent<BusCondition>()) gameObject.AddComponent<BusCondition>();   // P5-03 wear and damage per vehicle
            if (!GetComponent<WorkshopFitter>()) gameObject.AddComponent<WorkshopFitter>();   // the player's own parts per vehicle
            if (!GetComponent<WorkshopColours>()) gameObject.AddComponent<WorkshopColours>();   // paint and seat covers per vehicle
            if (!GetComponent<WheelEffects>()) gameObject.AddComponent<WheelEffects>();         // dust, spray and exhaust smoke for every bus
            var sw = System.Diagnostics.Stopwatch.StartNew(); string rep = ModRegistry.EnsureBuiltIns();   // P5-02: shipped vehicles
            Debug.Log($"[ModPerf] built-in vehicles: {rep} ({sw.ElapsedMilliseconds} ms)");
            RestoreSavedSelection();
        }

        /// <summary>Start-up: drive the saved vehicle; an unknown, removed or broken id falls back to the built-in bus and is reset in the save.</summary>
        public bool RestoreSavedSelection()
        {
            Capture();
            string want = SaveData.Current.selectedVehicleId;
            if (string.IsNullOrEmpty(want) || want == Mods.ModSchema.BuiltInId) return true;
            if (Select(want, keepPosition: true)) return true;
            GameManager.I?.Message("Saved vehicle could not be loaded; using the HRTC bus", MsgKind.Warn);
            SaveData.Current.selectedVehicleId = Mods.ModSchema.BuiltInId; SaveData.Save();
            return false;
        }

        void OnDestroy() { if (I == this) I = null; UnloadImported(); }

        void Capture()
        {
            if (builtIn != null) return;
            var s = new Snapshot
            {
                axles = bus.axles, mass = bus.mass, rideF = bus.rideFreqFront, rideR = bus.rideFreqRear, damping = bus.dampingRatio,
                arF = bus.antiRollFront, arR = bus.antiRollRear, lowSteer = bus.lowSpeedSteerAngle,
                inertia = rb.inertiaTensor, com = rb.centerOfMass, comLocal = centerOfMass ? centerOfMass.localPosition : Vector3.zero,
                colCenter = bodyCollider ? bodyCollider.center : Vector3.zero, colSize = bodyCollider ? bodyCollider.size : Vector3.zero,
                cabinLocal = cabinAnchor ? cabinAnchor.localPosition : Vector3.zero, cabinRot = cabinAnchor ? cabinAnchor.localRotation : Quaternion.identity,
                headLocal = Array.ConvertAll(headlightTransforms ?? new Transform[0], t => t ? t.localPosition : Vector3.zero),
            };
            foreach (var a in bus.axles)
                foreach (var (wc, m) in new[] { (a.left, a.leftMesh), (a.right, a.rightMesh) })
                    s.wheels.Add(new WheelState { wc = wc, localPos = wc.transform.localPosition, center = wc.center, radius = wc.radius, suspensionDistance = wc.suspensionDistance, mass = wc.mass, spring = wc.suspensionSpring, mesh = m, meshScale = m ? m.localScale : Vector3.one });
            if (lights) { s.headGlass = lights.headlampGlass; s.brake = lights.brakeLamps; s.reverse = lights.reverseLamps; s.indL = lights.leftIndicators; s.indR = lights.rightIndicators; }
            if (door) { s.leaves = door.leaves; s.doorTime = door.openTime; }
            s.capacity = pax ? pax.capacity : 0;
            s.powertrain = bus.GetPowertrain();
            builtIn = s;
        }

        /// <summary>Switch vehicle. Returns false (and restores the built-in bus) if anything fails. Never throws.</summary>
        public bool Select(string vehicleId, bool keepPosition = true)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool ok = SelectInner(vehicleId, keepPosition);
            Debug.Log($"[ModPerf] select {vehicleId} {(ok ? "ok" : "failed")} {sw.ElapsedMilliseconds} ms; mono heap {UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576} MB, " +
                      $"Unity allocated {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB, graphics driver {UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576} MB");
            return ok;
        }

        bool SelectInner(string vehicleId, bool keepPosition)
        {
            Capture();
            Vector3 pos = transform.position; Quaternion rot = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            LastError = null;
            if (string.IsNullOrEmpty(vehicleId) || vehicleId == Mods.ModSchema.BuiltInId)
            {
                RestoreBuiltIn();
                Finish(Mods.ModSchema.BuiltInId, pos, rot, keepPosition);
                return true;
            }
            try
            {
                var mod = ModRegistry.Find(vehicleId) ?? throw new ModImportException("That vehicle is not installed.");
                string dir = ModRegistry.ModFolder(vehicleId);
                var errors = new List<string>(); var warnings = new List<string>();
                var man = ModSchema.ParseManifest(File.ReadAllText(Path.Combine(dir, "manifest.json")), errors, warnings);
                if (errors.Count > 0) throw new ModImportException(errors[0]);
                var cfg = ModSchema.ParseVehicle(File.ReadAllText(Path.Combine(dir, man.vehicleConfig)), errors, warnings);
                if (errors.Count > 0) throw new ModImportException(errors[0]);
                var glbBytes = File.ReadAllBytes(Path.Combine(dir, man.model));
                GlbInspector.Inspect(glbBytes);   // installed files are re-checked: they may have been edited by hand

                RestoreBuiltIn();   // always start from the exact built-in state
                loaded = GlbLoader.Load(glbBytes, new GlbLoader.Templates { opaque = opaqueTemplate, transparent = transparentTemplate, glass = glassTemplate }, "Imported_" + vehicleId);
                ApplyImported(cfg, loaded);
                Cockpit = GarageCockpit.Attach(vehicleId, bus, loaded.root, loaded.nodes);      // this bus's own dials, wheel and pedals
                if (Cockpit && Cockpit.SpeedNeedle && cabinAnchor)
                    cabinAnchor.localRotation = Quaternion.Euler(GarageCockpit.ViewPitch(cfg.driverEye, transform.InverseTransformPoint(Cockpit.SpeedNeedle.position), builtIn.cabinRot.eulerAngles.x), 0f, 0f);
                panes.Clear(); foreach (var o in loaded.owned) if (o is Material pm && pm.HasProperty(DriverViewId)) { pm.SetFloat(DriverViewId, driverView ? 1f : 0f); panes.Add(pm); }
                Finish(vehicleId, pos, rot, keepPosition);
                foreach (var w in loaded.warnings) Debug.LogWarning("[Mods] " + vehicleId + ": " + w);
                return true;
            }
            catch (Exception e)
            {
                LastError = e is ModImportException ? e.Message : e.GetType().Name + ": " + e.Message;
                if (!(e is ModImportException)) Debug.LogException(e);
                Debug.LogWarning("[Mods] could not drive '" + vehicleId + "': " + LastError + " — restoring the built-in bus");
                RestoreBuiltIn();
                Finish(Mods.ModSchema.BuiltInId, pos, rot, keepPosition);
                return false;
            }
        }

        void Finish(string id, Vector3 pos, Quaternion rot, bool keepPosition)
        {
            ActiveId = id;
            SaveData.Current.selectedVehicleId = id; SaveData.Save();
            if (keepPosition) { bus.ResetTo(pos, rot); if (Time.timeScale == 0f) Settle(); }
            OnVehicleChanged?.Invoke(id);
        }

        /// <summary>The garage pauses the game, so a bus put in the bay would hang where ResetTo drops it from (0.5 m up, and higher with every
        /// change). This lets the springs take the weight at once: 1.2 s of physics with the wheels held. Traffic is kinematic and does not move.</summary>
        void Settle()
        {
            var mode = Physics.simulationMode; var held = new List<(WheelCollider w, float brake, float motor)>();
            foreach (var a in bus.axles) foreach (var w in new[] { a.left, a.right }) if (w) { held.Add((w, w.brakeTorque, w.motorTorque)); w.motorTorque = 0f; w.brakeTorque = 20000f; }
            Physics.simulationMode = SimulationMode.Script;
            try { Physics.SyncTransforms(); for (int i = 0; i < 60; i++) Physics.Simulate(0.02f); }
            finally { Physics.simulationMode = mode; }
            foreach (var (w, brake, motor) in held) { w.brakeTorque = brake; w.motorTorque = motor; }
            rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; transform.SetPositionAndRotation(rb.position, rb.rotation);
        }

        void ApplyImported(VehicleConfig c, GlbLoader.Result model)
        {
            // ---- visual: hide the built-in body, place the model in the vehicle frame
            importedRoot = new GameObject("ImportedVehicle");
            importedRoot.transform.SetParent(transform, false);
            var mt = model.root.transform; mt.SetParent(importedRoot.transform, false);
            mt.localPosition = c.modelPosition; mt.localRotation = Quaternion.Euler(c.modelRotation); mt.localScale = Vector3.one * c.modelScale;
            if (builtInBody) builtInBody.SetActive(false);
            model.root.SetActive(true);
            foreach (var r in model.root.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true; }

            // dimensions must match the model (catches wrong scale / orientation); measured in the vehicle frame
            var b = LocalBounds(model.root);
            // height = roof above the ground (not the model's own vertical extent, which starts at the skirt)
            // width: the model may be up to 1 m wider than the body (exterior mirrors, ≤ 0.5 m a side; P5-02), never much narrower
            if (Mathf.Abs(b.size.z - c.length) > c.length * 0.1f || b.size.x < c.width * 0.9f - 0.1f || b.size.x > c.width + 1.0f || Mathf.Abs(b.max.y - c.height) > c.height * 0.1f)
                throw new ModImportException($"The model measures {b.size.z:0.00} × {b.size.x:0.00} m (L×W) and {b.max.y:0.00} m to the roof, but vehicle.json says {c.length:0.00} × {c.width:0.00} × {c.height:0.00} m. Check scale and rotation.");
            if (b.min.y < -0.3f || b.min.y > 0.6f) throw new ModImportException($"The model's lowest point is {b.min.y:0.00} m; the origin must be on the ground (±0.3 m).");

            // ---- LODs: optional LOD0/LOD1/LOD2 children
            BuildLods(model);

            // ---- wheels and axles (reuse the built-in WheelColliders for axles 1-2, clone for a tag axle)
            var newAxles = new BusController.Axle[c.axles.Count];
            for (int i = 0; i < c.axles.Count; i++)
            {
                var ac = c.axles[i];
                BusController.Axle src = builtIn.axles[Mathf.Min(i, builtIn.axles.Length - 1)];
                var ax = new BusController.Axle { steering = ac.steering, motor = ac.drive };
                if (i < builtIn.axles.Length) { ax.left = src.left; ax.right = src.right; ax.leftMesh = src.leftMesh; ax.rightMesh = src.rightMesh; }
                else
                {
                    ax.left = CloneWheel(src.left, "TL"); ax.right = CloneWheel(src.right, "TR");
                    ax.leftMesh = CloneMesh(src.leftMesh, "TL"); ax.rightMesh = CloneMesh(src.rightMesh, "TR");
                }
                float baseRadius = builtIn.wheels[0].radius;
                foreach (var (wc, mesh, side) in new[] { (ax.left, ax.leftMesh, -1f), (ax.right, ax.rightMesh, 1f) })
                {
                    var ws = builtIn.wheels.Find(w => w.wc == wc);
                    float yAboveWheel = ws.wc ? ws.localPos.y - ws.radius : builtIn.wheels[0].localPos.y - baseRadius;   // keep the built-in mount height above the wheel centre
                    wc.transform.localPosition = new Vector3(side * ac.track / 2f, ac.wheelRadius + yAboveWheel, ac.z);
                    wc.radius = ac.wheelRadius; wc.suspensionDistance = c.travel;
                    if (mesh)
                    {
                        if (c.useBuiltInWheels) { mesh.gameObject.SetActive(true); mesh.localScale = (ws.wc ? ws.meshScale : mesh.localScale) * (ac.wheelRadius / baseRadius); }
                        else mesh.gameObject.SetActive(false);
                    }
                }
                if (!c.useBuiltInWheels)
                {
                    string l = i == 0 ? "FL" : i == 1 ? "RL" : "TL", r = i == 0 ? "FR" : i == 1 ? "RR" : "TR";
                    ax.leftMesh = model.nodes[c.wheelNodes[l]]; ax.rightMesh = model.nodes[c.wheelNodes[r]];
                }
                newAxles[i] = ax;
            }
            bus.axles = newAxles;

            // ---- mass, centre of mass, inertia, suspension (the B3 ride-frequency model)
            bus.mass = c.mass; rb.mass = c.mass;
            if (centerOfMass) centerOfMass.localPosition = c.centreOfMass;
            rb.centerOfMass = c.centreOfMass;
            float L = c.length, W = c.width, H = c.height;
            rb.inertiaTensor = new Vector3(c.mass * (H * H + L * L) / 12f, c.mass * (W * W + L * L) / 12f, c.mass * (W * W + H * H) / 12f);
            rb.inertiaTensorRotation = Quaternion.identity;
            bus.rideFreqFront = c.rideFrequencyFront; bus.rideFreqRear = c.rideFrequencyRear; bus.dampingRatio = c.dampingRatio;
            bus.antiRollFront = c.antiRollFront; bus.antiRollRear = c.antiRollRear;
            bus.lowSpeedSteerAngle = c.axles[0].maxSteerDeg;
            bus.ConfigureSuspension();

            // ---- body collider, driver eye
            if (bodyCollider) { bodyCollider.center = c.colliderCenter; bodyCollider.size = c.colliderSize; }
            if (cabinAnchor) cabinAnchor.localPosition = c.driverEye;
            if (cockpit) cockpit.enabled = false;

            // ---- lights: renderers under the named nodes; missing groups are simply dark
            if (lights)
            {
                lights.headlampGlass = Rends(model, c, "headlights"); lights.brakeLamps = Rends(model, c, "brake"); lights.reverseLamps = Rends(model, c, "reverse");
                lights.leftIndicators = Rends(model, c, "indicatorLeft"); lights.rightIndicators = Rends(model, c, "indicatorRight");
                foreach (var r in Concat(lights.headlampGlass, lights.brakeLamps, lights.reverseLamps, lights.leftIndicators, lights.rightIndicators))
                    foreach (var m in r.sharedMaterials) if (m) m.EnableKeyword("_EMISSION");
            }
            for (int i = 0; i < (headlightTransforms?.Length ?? 0); i++)
                if (headlightTransforms[i] && i < c.headlightBeams.Count) headlightTransforms[i].localPosition = c.headlightBeams[i];

            // ---- doors
            if (door)
            {
                var leaves = new List<BusDoor.Leaf>();
                foreach (var d in c.doors)
                {
                    var t = model.nodes[d.node];
                    var off = t.parent ? t.parent.InverseTransformVector(transform.TransformVector(d.openOffset)) : d.openOffset;
                    leaves.Add(new BusDoor.Leaf { t = t, closedPos = t.localPosition, openPos = t.localPosition + off, closedEuler = t.localEulerAngles, openEuler = t.localEulerAngles });
                    door.openTime = d.openSeconds;
                }
                door.leaves = leaves.ToArray();
            }
            importedRoot.SetActive(true);
            if (pax && c.seats > 0) pax.capacity = c.seats;   // P5-02 optional vehicle.json seats
            bus.SetPowertrain((c.powertrain ?? new PowertrainConfig()).Over(PowertrainConfig.FormatDefaults));   // P5-04
        }

        void RestoreBuiltIn()
        {
            if (builtIn == null) return;
            UnloadImported();
            bus.axles = builtIn.axles;
            foreach (var w in builtIn.wheels)
            {
                w.wc.transform.localPosition = w.localPos; w.wc.center = w.center; w.wc.radius = w.radius; w.wc.suspensionDistance = w.suspensionDistance; w.wc.mass = w.mass; w.wc.suspensionSpring = w.spring;
                if (w.mesh) { w.mesh.localScale = w.meshScale; w.mesh.gameObject.SetActive(true); }
            }
            bus.mass = builtIn.mass; rb.mass = builtIn.mass;
            bus.rideFreqFront = builtIn.rideF; bus.rideFreqRear = builtIn.rideR; bus.dampingRatio = builtIn.damping;
            bus.antiRollFront = builtIn.arF; bus.antiRollRear = builtIn.arR; bus.lowSpeedSteerAngle = builtIn.lowSteer;
            if (centerOfMass) centerOfMass.localPosition = builtIn.comLocal;
            rb.centerOfMass = builtIn.com; rb.inertiaTensor = builtIn.inertia; rb.inertiaTensorRotation = Quaternion.identity;
            if (bodyCollider) { bodyCollider.center = builtIn.colCenter; bodyCollider.size = builtIn.colSize; }
            if (cabinAnchor) { cabinAnchor.localPosition = builtIn.cabinLocal; cabinAnchor.localRotation = builtIn.cabinRot; } Cockpit = null;
            for (int i = 0; i < (headlightTransforms?.Length ?? 0); i++) if (headlightTransforms[i]) headlightTransforms[i].localPosition = builtIn.headLocal[i];
            if (lights) { lights.headlampGlass = builtIn.headGlass; lights.brakeLamps = builtIn.brake; lights.reverseLamps = builtIn.reverse; lights.leftIndicators = builtIn.indL; lights.rightIndicators = builtIn.indR; }
            if (door) { door.leaves = builtIn.leaves; door.openTime = builtIn.doorTime; }
            if (cockpit) cockpit.enabled = true;
            if (builtInBody) builtInBody.SetActive(true);
            if (pax) pax.capacity = builtIn.capacity;
            bus.SetPowertrain(builtIn.powertrain);
        }

        void UnloadImported()
        {
            foreach (var g in extraParts) if (g) Destroy(g);
            extraParts.Clear();
            if (importedRoot) { importedRoot.SetActive(false); importedRoot.transform.SetParent(null, false); Destroy(importedRoot); importedRoot = null; }
            if (loaded != null)
            {
                foreach (var o in loaded.owned) if (o) Destroy(o);
                loaded = null; panes.Clear();
            }
        }

        WheelCollider CloneWheel(WheelCollider src, string n)
        {
            var g = Instantiate(src.gameObject, src.transform.parent); g.name = n; extraParts.Add(g);
            return g.GetComponent<WheelCollider>();
        }
        Transform CloneMesh(Transform src, string n)
        {
            if (!src) return null;
            var g = Instantiate(src.gameObject, src.parent); g.name = n; extraParts.Add(g);
            return g.transform;
        }

        void BuildLods(GlbLoader.Result model)
        {
            var levels = new List<LOD>(); float[] h = { 0.35f, 0.12f, 0.02f };
            for (int i = 0; i < 3; i++)
            {
                if (!model.nodes.TryGetValue("LOD" + i, out var t)) break;
                levels.Add(new LOD(h[i], t.GetComponentsInChildren<Renderer>(true)));
            }
            if (levels.Count >= 2) { var g = model.root.AddComponent<LODGroup>(); g.SetLODs(levels.ToArray()); g.RecalculateBounds(); }
        }

        Bounds LocalBounds(GameObject root)
        {
            bool any = false; var b = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                var mb = mf.sharedMesh.bounds; var m = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            if (!any) throw new ModImportException("The model has no visible geometry.");
            return b;
        }

        static Renderer[] Rends(GlbLoader.Result m, VehicleConfig c, string group)
        {
            var list = new List<Renderer>();
            if (c.lightNodes.TryGetValue(group, out var names))
                foreach (var n in names) if (m.nodes.TryGetValue(n, out var t)) list.AddRange(t.GetComponentsInChildren<Renderer>(true));
            return list.ToArray();
        }
        static IEnumerable<Renderer> Concat(params Renderer[][] arrays) { foreach (var a in arrays) if (a != null) foreach (var r in a) if (r) yield return r; }
    }
}
