using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Puts the HRTC Volvo model (made by Tools/Blender/build_hrtc_volvo.py) on the bus.
    ///  - Creates URP materials and remaps the FBX's material names onto them.
    ///  - Orients/scales the model from marker empties, so FBX axis conversion never matters.
    ///  - "Bharat Bus/Replace Bus With HRTC Volvo" swaps the bus in the open scene.
    /// </summary>
    public static class HRTCBusBuilder
    {
        const string Dir = "Assets/BharatBus/Art/Bus";
        const string BodyPath = Dir + "/HRTC_Volvo.fbx";
        const string WheelPath = Dir + "/HRTC_Wheel.fbx";
        const string WheelRearPath = Dir + "/HRTC_WheelRear.fbx";       // B1: dual rear tyres (visual only)
        const string TexDir = Dir + "/Textures";
        const string MatDir = Dir + "/Materials";
        /// <summary>Model ground (z = 0 in Blender) sits this far below the bus root, matching the wheel colliders.</summary>
        public const float GroundOffset = -0.12f;

        public static bool Available => File.Exists(BodyPath) && File.Exists(WheelPath);
        static bool HasRear => File.Exists(WheelRearPath);

        // ------------------------------------------------------------------ assets
        public static void PrepareAssets()
        {
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Dir, "Materials");
            ConfigureTextures();
            // B1 materials: one baked atlas for the opaque exterior (+ lamps), glass, an interior palette, a wheel atlas.
            var mats = new (string name, Material m)[]
            {
                ("Body",       Atlas("Body", "HRTC_Body", false)),
                ("Lamp",       Atlas("Lamp", "HRTC_Body", true)),
                ("Wheel",      Atlas("Wheel", "HRTC_Wheel", false)),
                ("Interior",   Palette("InteriorPalette")),
                ("Cockpit",    Atlas("Cockpit", "HRTC_Cockpit", false)),      // B2 interior atlases
                ("Cabin",      Atlas("Cabin", "HRTC_Cabin", false)),
                ("Tell",       Atlas("Tell", "HRTC_Cockpit", true)),          // tell-tales, dial print, cabin lights (emissive)
                ("Decal",      Decal()),                                         // 9600: cluster, switches and radio artwork (backlit)
                ("Glass",      Glass("Glass",      new Color(0.02f, 0.025f, 0.03f, 0.82f))),   // B4: deep smoked band (9600 look); the cabin view uses the separate inner glass
                ("Windscreen", Glass("Windscreen", new Color(0.04f, 0.055f, 0.065f, 0.45f))),   // B4.1: reads as glass from outside; the cabin view uses the inner windscreen
            };
            foreach (var path in new[] { BodyPath, WheelPath, WheelRearPath })
            {
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                imp.bakeAxisConversion = true;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importAnimation = false;
                imp.animationType = ModelImporterAnimationType.None;
                imp.importBlendShapes = false;
                imp.isReadable = false;
                imp.meshCompression = ModelImporterMeshCompression.Low;
                imp.importNormals = ModelImporterNormals.Import;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
                foreach (var (name, m) in mats)
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), m);
                imp.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }

        static Material Load(string name, out bool created)
        {
            string p = MatDir + "/HRTC_" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            created = m == null;
            if (created) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            return m;
        }

        static Material Lit(string name, Color c, float smooth, float metal, Color? emit = null)
        {
            var m = Load(name, out _);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emit.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");

        /// <summary>URP Lit on a baked atlas: albedo (colour × AO × light road grime) + mask (R metallic, A smoothness).
        /// Lamp variant: same atlas with emission enabled (black by default; BusLights drives it per renderer).</summary>
        static Material Atlas(string name, string tex, bool lamp)
        {
            var m = Load(name, out _);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", Tex(tex + "_Albedo"));
            m.SetTexture("_MetallicGlossMap", Tex(tex + "_Mask"));
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", 1f);            // scale of the mask's alpha
            m.SetFloat("_Metallic", 1f);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            if (lamp)
            {
                // near-black but NOT black: URP strips _EMISSION from materials whose emission colour is black,
                // and then BusLights' per-renderer colour has nothing to drive (the lamps never lit)
                m.SetColor("_EmissionColor", new Color(0.001f, 0.001f, 0.001f));
                m.EnableKeyword("_EMISSION");
                // URP (BaseShaderGUI.SetMaterialKeywords) keeps _EMISSION only when the GI flags contain an emissive flag;
                // with None it silently removes the keyword on the next validation (entering Play mode) and lamps never glow
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else m.DisableKeyword("_EMISSION");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Cockpit artwork sheet (Tools/Blender/volvo_9600_decals.py): the emission map lets the backlight and the tell-tales glow.</summary>
        static Material Decal()
        {
            var m = Load("Decal", out _); var t = Tex("HRTC_Decals");
            m.SetColor("_BaseColor", Color.white); m.SetTexture("_BaseMap", t); m.SetTexture("_EmissionMap", t); m.SetFloat("_Smoothness", 0.35f); m.SetFloat("_Metallic", 0f);
            m.SetColor("_EmissionColor", new Color(0.12f, 0.12f, 0.12f)); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
        }

        static Material Palette(string name)
        {
            var m = Load(name, out _);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", Tex("HRTC_Interior_Palette"));
            m.SetFloat("_Smoothness", 0.15f); m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void ConfigureTextures()
        {
            if (!AssetDatabase.IsValidFolder(TexDir)) return;
            foreach (var (name, srgb, size) in new[] { ("HRTC_Body_Albedo", true, 2048), ("HRTC_Body_Mask", false, 2048), ("HRTC_Wheel_Albedo", true, 1024),
                                                       ("HRTC_Wheel_Mask", false, 1024), ("HRTC_Interior_Palette", true, 64),
                                                       ("HRTC_Cockpit_Albedo", true, 2048), ("HRTC_Cockpit_Mask", false, 1024),
                                                       ("HRTC_Decals", true, 2048), ("HRTC_Cabin_Albedo", true, 2048), ("HRTC_Cabin_Mask", false, 1024) })
            {
                var imp = AssetImporter.GetAtPath($"{TexDir}/{name}.png") as TextureImporter;
                if (!imp) continue;
                bool palette = name.Contains("Palette");
                imp.sRGBTexture = srgb; imp.mipmapEnabled = !palette; imp.maxTextureSize = size;
                imp.filterMode = palette ? FilterMode.Point : FilterMode.Trilinear; imp.anisoLevel = palette ? 0 : 4;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                var a = imp.GetPlatformTextureSettings("Android");
                a.overridden = true; a.maxTextureSize = palette ? 64 : Mathf.Min(size, 2048);
                a.format = palette ? TextureImporterFormat.RGBA32 : TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(a);
                imp.SaveAndReimport();
            }
        }

        static Material Glass(string name, Color c)
        {
            var m = Load(name, out _);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.96f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 2f);   // single-sided (cabin view uses separate inner glass, see GraphicsFoundation)
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);   // let sunlight into the cabin
            m.SetShaderPassEnabled("DepthOnly", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ model placement
        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r) return r; }
            return null;
        }

        /// <summary>Rotate + scale + move `inst` (child of `space`) so that marker directions land on the wanted axes.</summary>
        static void Fit(Transform space, Transform inst, Transform origin, Transform a, Transform b,
                        Vector3 wantA, Vector3 wantB, float realLenA, Vector3 wantOrigin)
        {
            Vector3 o = space.InverseTransformPoint(origin.position);
            Vector3 da = space.InverseTransformPoint(a.position) - o;
            Vector3 db = space.InverseTransformPoint(b.position) - o;
            float scale = realLenA / da.magnitude;
            Quaternion r = Quaternion.LookRotation(wantA, wantB) * Quaternion.Inverse(Quaternion.LookRotation(da, db));
            inst.localRotation = r * inst.localRotation;
            inst.localScale *= scale;
            inst.localPosition += wantOrigin - space.InverseTransformPoint(origin.position);
        }

        /// <summary>Adds the coach body under `bus`. Returns the driver's-eye position in bus space.</summary>
        public static Vector3 AddBody(Transform bus)
        {
            var wrap = new GameObject("Body").transform;
            wrap.SetParent(bus, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BodyPath), wrap);
            inst.name = "HRTC_Volvo";
            var t = inst.transform;
            Transform O = FindDeep(t, "Origin"), F = FindDeep(t, "FrontMarker"), U = FindDeep(t, "UpMarker");
            // FrontMarker is 6 m ahead of Origin, UpMarker 3 m above it
            Fit(wrap, t, O, F, U, Vector3.forward, Vector3.up, 6f, new Vector3(0f, GroundOffset, 0f));
            // door must be on the LEFT (India). If the import mirrored the model, flip the wrapper.
            if (wrap.InverseTransformPoint(FindDeep(t, "DoorMarker").position).x > 0f)
                wrap.localScale = new Vector3(-1f, 1f, 1f);
            Vector3 eye = bus.InverseTransformPoint(FindDeep(t, "CabinEye").position);

            var col = new GameObject("BodyCollider");
            col.transform.SetParent(bus, false);
            var bc = col.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, GroundOffset + BodyColliderCenterY, 0f);
            bc.size = BodyColliderSize;
            foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.gameObject.isStatic = false;
            return eye;
        }

        // Volvo 9600 12.2 m (published 12.2 x 2.6 x 3.8 m): the box covers the shell without mirrors, 0.39-3.72 m above the ground
        const float BodyColliderCenterY = 2.055f;
        static readonly Vector3 BodyColliderSize = new Vector3(2.58f, 3.33f, 12.1f);

        /// <summary>Adds a wheel model under a wheel-mesh holder. left = wheel on the bus's left side.</summary>
        public static void AddWheel(Transform holder, bool left, bool rear = false)
        {
            string path = rear && HasRear ? WheelRearPath : WheelPath;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), holder);
            inst.name = rear && HasRear ? "HRTC_WheelRear" : "HRTC_Wheel";
            var t = inst.transform;
            Fit(holder, t, FindDeep(t, "WOrigin"), FindDeep(t, "Outer"), FindDeep(t, "Top"),
                left ? Vector3.left : Vector3.right, Vector3.up, 0.2f, Vector3.zero);
        }

        // ------------------------------------------------------------------ B1: lamps, door, LODs, rear wheels
        /// <summary>
        /// Connects the model's separate lamp and door objects to the EXISTING BusLights / BusDoor components, adds LODs,
        /// and gives the rear axle the dual-tyre wheel. Visual only: Rigidbody, WheelColliders, controller untouched.
        /// Idempotent; safe on a bus built before B1.
        /// </summary>
        public static string WireVisuals(GameObject bus)
        {
            var model = bus.transform.Find("Body/HRTC_Volvo");
            if (!model) return "no HRTC model";
            var sb = new System.Text.StringBuilder();
            Renderer R(string n) { var t = FindDeep(model, n); return t ? t.GetComponent<Renderer>() : null; }
            Renderer[] Arr(params string[] n) => System.Array.FindAll(System.Array.ConvertAll(n, R), r => r);

            // lights (existing BusLights arrays were empty: brake lamps and indicators never lit)
            var lights = bus.GetComponent<BusLights>();
            if (lights)
            {
                // headlight beams: 4 was too weak to see on the road at night; low beam ≈ 10, 60 m, 50°
                foreach (var h in lights.headlights) if (h) { h.intensity = 150f; h.range = 85f; h.spotAngle = 60f; h.innerSpotAngle = 32f; EditorUtility.SetDirty(h); }   // P1-09: a visible low-beam pool (10 was invisible)
                lights.headlampGlass = Arr("Lamp_Head");
                lights.brakeLamps = Arr("Lamp_Brake");
                lights.reverseLamps = Arr("Lamp_Reverse");
                lights.leftIndicators = Arr("Lamp_IndicatorL");
                lights.rightIndicators = Arr("Lamp_IndicatorR");
                // the model's +X (door side) is the bus's LEFT; Fit may mirror, so check where the renderer actually is
                if (lights.leftIndicators.Length > 0 && bus.transform.InverseTransformPoint(lights.leftIndicators[0].bounds.center).x > 0f)
                    (lights.leftIndicators, lights.rightIndicators) = (lights.rightIndicators, lights.leftIndicators);
                EditorUtility.SetDirty(lights);
                sb.Append($"lamps: head {lights.headlampGlass.Length}, brake {lights.brakeLamps.Length}, reverse {lights.reverseLamps.Length}, indicators {lights.leftIndicators.Length}+{lights.rightIndicators.Length}; ");
            }
            // door leaf: plug door, out 7 cm and back 0.86 m along the body (DoorOpenOffset marker)
            var door = bus.GetComponent<BusDoor>();
            var leaf = FindDeep(model, "DoorLeaf");
            if (door && leaf)
            {
                var o = FindDeep(model, "Origin"); var off = FindDeep(model, "DoorOpenOffset");
                Vector3 openLocal = leaf.localPosition + (off && o ? leaf.parent.InverseTransformVector(off.position - o.position) : Vector3.zero);
                door.leaves = new[] { new BusDoor.Leaf { t = leaf, closedPos = leaf.localPosition, openPos = openLocal, closedEuler = leaf.localEulerAngles, openEuler = leaf.localEulerAngles } };
                EditorUtility.SetDirty(door);
                sb.Append($"door leaf wired (open offset {(openLocal - leaf.localPosition).magnitude:0.00} local units); ");
            }
            // rear wheels: dual tyres
            var meshes = bus.transform.Find("WheelMeshes");
            if (meshes && HasRear)
                foreach (Transform h in meshes)
                {
                    bool rear = bus.transform.InverseTransformPoint(h.position).z < 0f;
                    if (!rear || h.Find("HRTC_WheelRear")) continue;
                    var old = h.Find("HRTC_Wheel"); if (old) Object.DestroyImmediate(old.gameObject);
                    // fleet audit H1: decide the side from the holder's name too (FL/RL = left); a holder still at the origin
                    // when this ran made both rear wheels "right", and the left dual tyres stuck out 33.5 cm
                    bool left = h.name.EndsWith("L") || bus.transform.InverseTransformPoint(h.position).x < 0f;
                    AddWheel(h, left, true);
                    sb.Append($"{h.name} dual; ");
                }
            // LODs: LOD0 full (+ interior), LOD1 35 %, LOD2 10 %; lamps, door and wheels on LOD0–1
            var body = bus.transform.Find("Body");
            var lod0 = R("HRTC_Volvo_Mesh"); var lod1 = R("HRTC_Volvo_LOD1"); var lod2 = R("HRTC_Volvo_LOD2");
            if (body && lod0 && lod1 && lod2)
            {
                var lg = body.GetComponent<LODGroup>(); if (!lg) lg = body.gameObject.AddComponent<LODGroup>();
                var extra = new System.Collections.Generic.List<Renderer>(Arr("Lamp_Head", "Lamp_Brake", "Lamp_Reverse", "Lamp_IndicatorL", "Lamp_IndicatorR", "DoorLeaf"));
                if (meshes) extra.AddRange(meshes.GetComponentsInChildren<Renderer>(true));
                var l0 = new System.Collections.Generic.List<Renderer>(extra) { lod0 };
                // B2 interior: only at close range (LOD0); it is behind tinted glass at LOD1 distance
                var interiorR = Arr("Interior_Cockpit", "Interior_Cabin", "SteeringWheel", "RpmNeedle", "SpeedNeedle", "Pedal_Accel", "Pedal_Brake",
                                    "DialPrint", "CabinLights", "Interior_Decals", "Pedal_Clutch", "GearLever", "ParkLever", "OilNeedle", "TempNeedle", "FuelNeedle", "AirNeedle", "Tell_IndL", "Tell_IndR", "Tell_Head", "Tell_Retarder", "Tell_Park", "Tell_Door", "Tell_Engine");
                l0.AddRange(interiorR);
                // the body already blocks the sun: interior shadow casters only re-draw ~80k triangles per cascade
                foreach (var r in interiorR) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true; }
                var l1 = new System.Collections.Generic.List<Renderer>(extra) { lod1 };
                lg.SetLODs(new[] { new LOD(0.25f, l0.ToArray()), new LOD(0.08f, l1.ToArray()), new LOD(0.012f, new Renderer[] { lod2 }) });
                lg.RecalculateBounds();
                sb.Append("LODGroup 3 levels; ");
            }
            // B2 cockpit instruments: read-only view of BusController / BusLights / BusDoor / BusInput
            Transform T(string n) => FindDeep(model, n);
            if (T("SteeringWheel"))
            {
                var ci = bus.GetComponent<CockpitInstruments>(); if (!ci) ci = bus.AddComponent<CockpitInstruments>();
                ci.bus = bus.GetComponent<BusController>(); ci.lights = lights; ci.door = door;
                ci.steeringWheel = T("SteeringWheel"); ci.steeringAxisTip = T("SteeringAxis");
                ci.speedNeedle = T("SpeedNeedle"); ci.speedAxisTip = T("SpeedAxis");
                ci.rpmNeedle = T("RpmNeedle"); ci.rpmAxisTip = T("RpmAxis");
                ci.oilNeedle = T("OilNeedle"); ci.oilAxisTip = T("OilAxis"); ci.tempNeedle = T("TempNeedle"); ci.tempAxisTip = T("TempAxis");
                ci.fuelNeedle = T("FuelNeedle"); ci.fuelAxisTip = T("FuelAxis"); ci.airNeedle = T("AirNeedle"); ci.airAxisTip = T("AirAxis");
                ci.sweepDeg = 224f; ci.rpmSweepDeg = 210f; ci.speedMaxKmh = 140f;      // the dial artwork (volvo_9600_decals.py)
                ci.pedalAccel = T("Pedal_Accel"); ci.pedalAccelAxisTip = T("Pedal_AccelAxis");
                ci.pedalBrake = T("Pedal_Brake"); ci.pedalBrakeAxisTip = T("Pedal_BrakeAxis");
                ci.tellIndL = R("Tell_IndL"); ci.tellIndR = R("Tell_IndR"); ci.tellHead = R("Tell_Head"); ci.tellRetarder = R("Tell_Retarder");
                ci.tellPark = R("Tell_Park"); ci.tellDoor = R("Tell_Door"); ci.tellEngine = R("Tell_Engine");
                ci.dialPrint = R("DialPrint"); ci.cabinLights = R("CabinLights");
                // gear / status text on the centre display (TextMesh: no canvas, one draw call)
                var gd = T("GearDisplay");
                if (gd)
                {
                    var tm = gd.GetComponentInChildren<TextMesh>(true);
                    if (!tm)
                    {
                        var go = new GameObject("GearText", typeof(MeshRenderer), typeof(TextMesh));
                        go.transform.SetParent(gd, false);
                        tm = go.GetComponent<TextMesh>();
                    }
                    var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/BharatBus/Fonts/NotoSans.ttf");
                    if (font) { tm.font = font; tm.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
                    tm.fontSize = 64; tm.characterSize = 0.0045f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
                    tm.color = new Color(0.55f, 0.85f, 1f); tm.text = "D1";
                    // face the driver: a TextMesh reads correctly when its +Z points away from the viewer.
                    // up = the bus's up (world up at build time): the FBX root is rotated ~90° about X, so model.up is
                    // not up, and the old LookRotation(panel - eye, model.up) left the gear text mirrored (P1-09 fix)
                    var eyeT = T("CabinEye");
                    if (eyeT) tm.transform.rotation = Quaternion.LookRotation(gd.position - eyeT.position, Vector3.up);
                    // the model may be mirrored (door on the left) — un-mirror the text so it reads correctly
                    tm.transform.localScale = Vector3.one;
                    if (tm.transform.lossyScale.x < 0f) tm.transform.localScale = new Vector3(-1f, 1f, 1f);
                    ci.gearText = tm;
                }
                EditorUtility.SetDirty(ci);
                sb.Append("cockpit instruments wired; ");
            }
            // driver's camera: eye marker (B2 seat / wheel geometry) and an 8° downward look so the cluster is in view
            var anchor = bus.transform.Find("CabinCamAnchor"); var eye = T("CabinEye");
            if (anchor && eye)
            {
                anchor.position = eye.position;
                anchor.localRotation = Quaternion.Euler(8f, 0f, 0f);
                EditorUtility.SetDirty(anchor);
                sb.Append($"cabin eye {anchor.localPosition}; ");
            }
            // B4: body collider follows the taller shell (contact only; mass, centre of mass and inertia are set by BusController)
            var bcol = bus.transform.Find("BodyCollider") ? bus.transform.Find("BodyCollider").GetComponent<BoxCollider>() : null;
            if (bcol)
            {
                bcol.center = new Vector3(0f, GroundOffset + BodyColliderCenterY, 0f); bcol.size = BodyColliderSize;
                EditorUtility.SetDirty(bcol); sb.Append($"body collider {bcol.size.y:0.00} m tall; ");
            }
            foreach (var r in bus.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
            return sb.ToString();
        }

        /// <summary>Puts wheels, wheel models and headlamp lights where the model's markers say (wheelbase 6.2 m, published for the 12.2 m 9600).</summary>
        public static string FitToMarkers(GameObject bus)
        {
            var model = bus.transform.Find("Body/HRTC_Volvo"); var sb = new System.Text.StringBuilder(); if (!model) return "no model";
            foreach (var n in new[] { "FL", "FR", "RL", "RR" })
            {
                var mk = FindDeep(model, "Wheel" + n); if (!mk) return "no wheel markers"; var p = bus.transform.InverseTransformPoint(mk.position);
                foreach (var root in new[] { "WheelColliders", "WheelMeshes" }) { var w = bus.transform.Find(root + "/" + n); if (!w) continue; var l = w.localPosition; w.localPosition = new Vector3(p.x, l.y, p.z); EditorUtility.SetDirty(w); }
                sb.Append($"{n} ({p.x:0.000}, {p.z:0.000}) ");
            }
            var lights = bus.GetComponent<BusLights>();
            if (lights && lights.headlights != null) foreach (var h in lights.headlights) if (h) { float x = Mathf.Sign(h.transform.localPosition.x); h.transform.localPosition = new Vector3(x * 1.0f, 0.74f, 6.0f); EditorUtility.SetDirty(h.transform); }
            return sb.ToString();
        }

        [MenuItem("Bharat Bus/Bus/Upgrade Bus Visuals (B1)")]
        public static void UpgradeMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog("HRTC", "Stop Play mode first.", "OK"); return; }
            var bc = Object.FindFirstObjectByType<BusController>();
            if (!bc) return;
            PrepareAssets();
            Debug.Log("[HRTC] " + FitToMarkers(bc.gameObject) + WireVisuals(bc.gameObject));
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        // ------------------------------------------------------------------ menu
        [MenuItem("Bharat Bus/Replace Bus With HRTC Volvo")]
        public static void ReplaceInScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog("HRTC Volvo", "Stop Play mode first (press the ▶ button again), then run this.", "OK"); return; }
            if (!Available) { EditorUtility.DisplayDialog("HRTC Volvo", "Model not found in " + Dir + ". Run Tools/Blender/build_hrtc_volvo.py first.", "OK"); return; }
            var bus = ReplaceBus();
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = bus;
            Debug.Log("[HRTC] Bus replaced with HRTC Volvo in " + scene.path + ". Press Play: W/S throttle/brake, A/D steer, Space handbrake, C camera.");
        }

        /// <summary>True if the scene's bus already uses the HRTC model.</summary>
        public static bool SceneHasHRTC()
        {
            var bc = Object.FindFirstObjectByType<BusController>();
            return bc && bc.transform.Find("Body/HRTC_Volvo") != null;
        }

        public static GameObject ReplaceBus()
        {
            PrepareAssets();
            ApplyPhysicsSettings();

            var old = Object.FindFirstObjectByType<BusController>();
            Vector3 pos; Quaternion rot;
            if (old) { pos = old.transform.position; rot = old.transform.rotation; Object.DestroyImmediate(old.gameObject); }
            else
            {
                var sv = SceneView.lastActiveSceneView;
                pos = sv ? sv.pivot + Vector3.up * 2f : Vector3.up * 2f;
                rot = Quaternion.identity;
            }
            var e = rot.eulerAngles; rot = Quaternion.Euler(0f, e.y, 0f);   // spawn upright
            var bus = TestSceneBuilder.CreateBus(pos + Vector3.up * 0.4f, rot, out var cabin);

            foreach (var bc in Object.FindObjectsByType<BusCamera>(FindObjectsSortMode.None))
            {
                bc.bus = bus.transform; bc.cabinAnchor = cabin;
                var cam = bc.GetComponent<Camera>(); if (cam) cam.nearClipPlane = 0.12f;
                EditorUtility.SetDirty(bc);
            }
            foreach (var hud in Object.FindObjectsByType<HUD>(FindObjectsSortMode.None)) { hud.bus = bus.GetComponent<BusController>(); EditorUtility.SetDirty(hud); }
            foreach (var dash in Object.FindObjectsByType<MobileDash>(FindObjectsSortMode.None)) { dash.bus = bus.GetComponent<BusController>(); EditorUtility.SetDirty(dash); }
            return bus;
        }

        // ------------------------------------------------------------------ door, lights, audio
        const string AudioDir = "Assets/BharatBus/Audio";

        /// <summary>Door state, lights and the audio system on a bus (idempotent). The model's door is static
        /// geometry, so BusDoor runs without animated leaves (state, passengers, throttle lock, sound).</summary>
        public static void EnsureBusComponents(GameObject bus)
        {
            var door = bus.GetComponent<BusDoor>() ?? bus.AddComponent<BusDoor>();
            if (door.leaves == null) door.leaves = new BusDoor.Leaf[0];
            var lights = bus.GetComponent<BusLights>() ?? bus.AddComponent<BusLights>();
            if (lights.headlights == null || lights.headlights.Length == 0)
            {
                var l = new System.Collections.Generic.List<Light>();
                foreach (var x in new[] { -0.9f, 0.9f })
                {
                    var go = new GameObject(x < 0 ? "Headlight_R" : "Headlight_L");
                    go.transform.SetParent(bus.transform, false);
                    go.transform.localPosition = new Vector3(x, 0.85f, 6.1f);
                    go.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                    var li = go.AddComponent<Light>();
                    li.type = LightType.Spot; li.range = 70f; li.spotAngle = 55f; li.intensity = 4f; li.shadows = LightShadows.None;
                    li.color = new Color(1f, 0.95f, 0.85f); li.enabled = false;
                    l.Add(li);
                }
                lights.headlights = l.ToArray();
            }
            var am = bus.GetComponent<BusAudioManager>() ?? bus.AddComponent<BusAudioManager>();
            am.config = EnsureAudioConfig();
            if (bus.transform.Find("Body/HRTC_Volvo")) Debug.Log("[HRTC] " + WireVisuals(bus));
            EditorUtility.SetDirty(bus);
        }

        /// <summary>Mobile import settings for the bus clips and the config asset that references them.</summary>
        public static BusAudioConfig EnsureAudioConfig()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir + "/Bus" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ai = (AudioImporter)AssetImporter.GetAtPath(p);
                var ss = ai.defaultSampleSettings;
                bool changed = !ai.forceToMono || ss.loadType != AudioClipLoadType.DecompressOnLoad || ss.compressionFormat != AudioCompressionFormat.Vorbis;
                if (!changed) continue;
                ai.forceToMono = true; ai.loadInBackground = false;
                ss.loadType = AudioClipLoadType.DecompressOnLoad;       // all clips are short; no streaming/decode cost while driving
                ss.compressionFormat = AudioCompressionFormat.Vorbis; ss.quality = 0.6f;
                ss.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                ss.preloadAudioData = true;
                ai.defaultSampleSettings = ss;
                ai.SaveAndReimport();
            }
            string cp = AudioDir + "/BusAudioConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<BusAudioConfig>(cp);
            if (!cfg) { cfg = ScriptableObject.CreateInstance<BusAudioConfig>(); AssetDatabase.CreateAsset(cfg, cp); }
            AudioClip C(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/Bus/{n}.wav");
            cfg.engineStart = C("Engine_Start"); cfg.engineIdle = C("Engine_Idle"); cfg.engineLow = C("Engine_Low");
            cfg.engineMid = C("Engine_Mid"); cfg.engineHigh = C("Engine_High"); cfg.engineBrake = C("Engine_Brake");
            cfg.retarder = C("Retarder"); cfg.gearShift = C("Gear_Shift"); cfg.horn = C("Horn"); cfg.brakeAir = C("Brake_Air");
            cfg.doorOpen = C("Door_Open"); cfg.doorClose = C("Door_Close"); cfg.indicatorTick = C("Indicator_Tick");
            cfg.switchClick = C("Switch_Click"); cfg.reverseBeep = C("Reverse_Beep"); cfg.tyreRoll = C("Tyre_Roll");
            cfg.tyreGravel = C("Tyre_Gravel"); cfg.wind = C("Wind"); cfg.cabinAmbience = C("Cabin_Ambience");
            cfg.hornElectric = C("Horn_Electric"); cfg.hornAir = C("Horn_Air");   // brief 4 horn profiles (Tools/Audio/synth_horns.py placeholders)
            EditorUtility.SetDirty(cfg); AssetDatabase.SaveAssets();
            return cfg;
        }

        /// <summary>100 Hz physics: WheelColliders on a 13.5 t vehicle need a short step to stay stable.</summary>
        public static void ApplyPhysicsSettings()
        {
            Time.fixedDeltaTime = 0.01f;
            Time.maximumDeltaTime = 0.1f;
            var tm = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset");
            if (tm.Length > 0) EditorUtility.SetDirty(tm[0]);
            AssetDatabase.SaveAssets();
        }
    }
}
