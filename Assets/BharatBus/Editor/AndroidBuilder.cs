using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// "Bharat Bus/Build Android APK": one click from editor to an installable, fully offline APK.
    ///  1. Opens HP_Kangra, puts the HRTC Volvo on it, adds touch controls + mobile quality settings.
    ///  2. Creates a lighter URP asset (no SSAO/MSAA, 0.8 render scale, 120 m shadows) used only for the build.
    ///  3. Sets Android player settings (IL2CPP ARM64, Vulkan/GLES3, landscape, no INTERNET permission)
    ///     and builds ~/Downloads/BharatBusSimulator.apk.
    /// </summary>
    public static class AndroidBuilder
    {
        const string ScenePath = "Assets/Scenes/HP_Kangra.unity";
        const string UiDir = "Assets/BharatBus/Art/UI";
        const string Gen = "Assets/BharatBus/Generated/World";
        static readonly string ApkPath = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "Downloads", "BharatBusSimulator.apk");

        [MenuItem("Bharat Bus/Build Android APK", priority = 100)]
        public static void BuildMenu()
        {
            if (!PrepareMenuInternal()) return;
            Build();
        }

        static readonly string DevApkPath = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "Downloads", "BharatBusSimulator_dev.apk");

        /// <summary>Development build for measuring on a phone: performance overlay (three-finger tap),
        /// GPU frame timing and profiler connection. Not for distribution.</summary>
        [MenuItem("Bharat Bus/Build Android APK (Development, profiling)", priority = 102)]
        public static void BuildDevMenu()
        {
            if (!PrepareMenuInternal()) return;
            Build(true);
        }

        [MenuItem("Bharat Bus/Prepare Kangra Scene For Mobile (no build)", priority = 101)]
        public static void PrepareMenu() => PrepareMenuInternal();

        static bool PrepareMenuInternal()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Bharat Bus", "Stop Play mode first (press ▶ again), then run this.", "OK");
                return false;
            }
            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("Bharat Bus", "Build the world first: Bharat Bus → Build Kangra World.", "OK");
                return false;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            try
            {
                EditorUtility.DisplayProgressBar("Bharat Bus", "Preparing Kangra scene for mobile…", 0.1f);
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (HRTCBusBuilder.Available && !HRTCBusBuilder.SceneHasHRTC()) HRTCBusBuilder.ReplaceBus();
                else HRTCBusBuilder.ApplyPhysicsSettings();
                var busCtrl = Object.FindFirstObjectByType<BusController>();
                if (busCtrl) HRTCBusBuilder.EnsureBusComponents(busCtrl.gameObject);   // door, lights, audio
                ConfigureSprites();
                EnsureMobileUI();
                var mq = Object.FindFirstObjectByType<MobileQuality>();
                if (!mq) mq = new GameObject("MobileQuality").AddComponent<MobileQuality>();
                if (!mq.GetComponent<PerfOverlay>()) mq.gameObject.AddComponent<PerfOverlay>();   // dev builds only
                GraphicsFoundation.Apply(false);   // materials, glass, grade (probes are baked from the Graphics menu)
                Debug.Log(NavigationDataBuilder.EnsureScene());   // offline navigation (data from Bharat Bus/Navigation/Build Navigation Data)
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[Android] Scene prepared: HRTC bus, touch controls, mobile quality.");
                return true;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        // ------------------------------------------------------------------ build
        static void Build(bool development = false)
        {
            var nbt = NamedBuildTarget.Android;
            PlayerSettings.companyName = "BharatBus";
            PlayerSettings.productName = "Bharat Bus Simulator";
            PlayerSettings.SetApplicationIdentifier(nbt, "com.bharatbus.simulator");
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.SetScriptingBackend(nbt, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(nbt, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetManagedStrippingLevel(nbt, ManagedStrippingLevel.Low);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.forceInternetPermission = false;   // offline game
            PlayerSettings.Android.useCustomKeystore = false;         // debug-signed, fine for sideloading
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/app_icon.png");
            if (icon) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.bakeCollisionMeshes = true;   // cook mesh colliders at build time (faster scene load on phones)
            ApplyAndroidTextureSettings();

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUtility.DisplayProgressBar("Bharat Bus", "Switching to Android (re-compressing textures, first time is slow)…", 0.2f);
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                EditorUtility.ClearProgressBar();
            }

            var desktop = GraphicsSettings.defaultRenderPipeline;
            if (!desktop) desktop = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Gen + "/URP_Kangra.asset");
            var mobile = MobilePipeline();
            string apk = development ? DevApkPath : ApkPath;
            bool frameStats = PlayerSettings.enableFrameTimingStats;
            Directory.CreateDirectory(Path.GetDirectoryName(apk));
            BuildReport report;
            try
            {
                GraphicsSettings.defaultRenderPipeline = mobile;
                if (development) PlayerSettings.enableFrameTimingStats = true;   // GPU time in the overlay
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = apk,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = development ? BuildOptions.Development | BuildOptions.ConnectWithProfiler : BuildOptions.None,
                });
            }
            finally
            {
                PlayerSettings.enableFrameTimingStats = frameStats;
                // Always hand the editor back its desktop URP asset (a null here turns the editor's world magenta).
                if (!desktop) desktop = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Gen + "/URP_Kangra.asset");
                GraphicsSettings.defaultRenderPipeline = desktop;
                if (!GraphicsSettings.defaultRenderPipeline) Debug.LogError("[Android] Desktop URP asset could not be restored — assign URP_Kangra in Project Settings > Graphics.");
                EditorUtility.SetDirty(GraphicsSettings.GetGraphicsSettings());
                AssetDatabase.SaveAssets();
            }

            var s = report.summary;
            if (s.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Android] BUILD SUCCEEDED{(development ? " (development)" : "")}: {Path.GetFullPath(apk)} ({s.totalSize / (1024f * 1024f):0} MB) in {s.totalTime.TotalMinutes:0.0} min");
                EditorUtility.RevealInFinder(apk);
            }
            else
            {
                Debug.LogError($"[Android] BUILD {s.result}: {s.totalErrors} errors. See the Console.");
                foreach (var step in report.steps)
                    foreach (var m in step.messages)
                        if (m.type == LogType.Error || m.type == LogType.Exception) Debug.LogError("[Android] " + m.content);
            }
        }

        /// <summary>
        /// Android-only texture overrides (desktop/editor quality unchanged): ASTC 6×6; ground/rock/asphalt/terrain-layer
        /// textures capped at 1024 px (seen at grazing angles or far away), signs 1024, UI 512, atlases/bus/sky stay 2048.
        /// </summary>
        public static void ApplyAndroidTextureSettings()
        {
            int changed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/BharatBus" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                int max = p.Contains("/Art/Textures/") || p.Contains("/Generated/World/T_") ? 1024
                        : p.Contains("/Art/UI/") ? 512 : p.Contains("/Art/Signs/") ? 1024 : 2048;
                max = Mathf.Min(max, ti.maxTextureSize);
                var ps = ti.GetPlatformTextureSettings("Android");
                if (ps.overridden) max = Mathf.Min(max, ps.maxTextureSize);   // keep a smaller Android cap set on purpose (e.g. road_wear_v2 at 1024, P1-06)
                bool hdr = p.EndsWith(".hdr") || p.EndsWith(".exr");
                var fmt = hdr ? TextureImporterFormat.Automatic : TextureImporterFormat.ASTC_6x6;
                if (ps.overridden && ps.maxTextureSize == max && ps.format == fmt) continue;
                ps.overridden = true; ps.maxTextureSize = max; ps.format = fmt; ps.compressionQuality = 50;
                ti.SetPlatformTextureSettings(ps);
                ti.SaveAndReimport();
                changed++;
            }
            Debug.Log($"[Android] texture overrides updated on {changed} textures (ASTC 6x6, size caps)");
        }

        static UniversalRenderPipelineAsset MobilePipeline()
        {
            string assetPath = Gen + "/URP_Kangra_Mobile.asset", rendPath = Gen + "/URP_Kangra_Mobile_Renderer.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (!asset)
            {
                var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, rendPath);
                // reuse the desktop renderer's post-process data (shaders/LUTs)
                var desk = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Gen + "/URP_Kangra_Renderer.asset");
                var ppd = desk ? new SerializedObject(desk).FindProperty("postProcessData").objectReferenceValue : null;
                if (!ppd) ppd = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                var rso = new SerializedObject(rd);
                var pp = rso.FindProperty("postProcessData");
                if (pp != null && ppd) { pp.objectReferenceValue = ppd; rso.ApplyModifiedPropertiesWithoutUndo(); }
                asset = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            asset.supportsHDR = true;
            asset.msaaSampleCount = 1;
            asset.renderScale = 0.8f;
            asset.shadowDistance = 120f;
            asset.shadowCascadeCount = 2;
            asset.supportsCameraDepthTexture = false;
            asset.supportsCameraOpaqueTexture = false;
            var so = new SerializedObject(asset);
            void Set(string n, System.Action<SerializedProperty> f) { var p = so.FindProperty(n); if (p != null) f(p); }
            Set("m_MainLightShadowmapResolution", p => p.intValue = 2048);
            Set("m_SoftShadowsSupported", p => p.boolValue = false);
            Set("m_AdditionalLightShadowsSupported", p => p.boolValue = false);
            Set("m_AdditionalLightsRenderingMode", p => p.intValue = 0);   // disabled: only the sun
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        // ------------------------------------------------------------------ touch UI
        static void ConfigureSprites()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { UiDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                bool isIcon = p.EndsWith("app_icon.png");
                bool changed = false;
                if (!isIcon && ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (ti.mipmapEnabled && !isIcon) { ti.mipmapEnabled = false; changed = true; }
                if (p.EndsWith("ui_panel.png") && ti.spriteBorder != new Vector4(30, 30, 30, 30)) { ti.spriteBorder = new Vector4(30, 30, 30, 30); changed = true; }
                if (changed) ti.SaveAndReimport();
            }
        }

        static Sprite Spr(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "/" + n + ".png");
        static Font font;

        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static Image Img(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Sprite s, Color? c = null)
        {
            var img = Rect(name, parent, anchor, pos, size).gameObject.AddComponent<Image>();
            img.sprite = s;
            img.color = c ?? Color.white;
            if (s && s.border != Vector4.zero) img.type = Image.Type.Sliced;
            return img;
        }

        static Text Label(Transform parent, string text, int size, Vector2 anchor, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.MiddleCenter, Color? c = null)
        {
            var t = Rect("Text", parent, anchor, pos, box).gameObject.AddComponent<Text>();
            t.font = font; t.text = text; t.fontSize = size; t.alignment = align;
            t.color = c ?? Color.white; t.raycastTarget = false; t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        static void HoldButton(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Sprite s, MobileButton.Action a, string label = null)
        {
            var img = Img(name, parent, anchor, pos, size, s);
            img.gameObject.AddComponent<MobileButton>().action = a;
            if (label != null) Label(img.transform, label, 34, new Vector2(0.5f, 0.5f), Vector2.zero, size);
        }

        static void TapButton(string name, Transform parent, Vector2 anchor, Vector2 pos, string label, UnityAction call, int fontSize = 30)
        {
            var img = Img(name, parent, anchor, pos, new Vector2(140, 140), Spr("ui_round"));
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            UnityEventTools.AddPersistentListener(b.onClick, call);
            Label(img.transform, label, fontSize, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140, 140));
        }

        static void EnsureMobileUI()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var old = GameObject.Find("MobileUI");
            if (old) Object.DestroyImmediate(old);

            if (!Object.FindFirstObjectByType<EventSystem>())
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var input = Object.FindFirstObjectByType<BusInput>();
            var bus = Object.FindFirstObjectByType<BusController>();

            var root = new GameObject("MobileUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            // ---- dashboard (always visible) ----
            var dash = root.AddComponent<MobileDash>();
            dash.bus = bus;
            var tl = new Vector2(0f, 1f);
            var panel = Img("Dash", root.transform, tl, new Vector2(250, -105), new Vector2(430, 170), Spr("ui_panel"));
            var pt = panel.transform;
            var c = new Vector2(0.5f, 0.5f);
            dash.speedText = Label(pt, "0", 84, c, new Vector2(-95, 18), new Vector2(200, 100), TextAnchor.MiddleRight);
            Label(pt, "km/h", 26, c, new Vector2(45, 0), new Vector2(80, 40), TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.7f));
            dash.gearText = Label(pt, "D1", 60, c, new Vector2(150, 18), new Vector2(110, 90), TextAnchor.MiddleCenter, new Color(1f, 0.75f, 0.2f));
            Img("RpmBack", pt, c, new Vector2(-10, -45), new Vector2(380, 14), Spr("ui_white"), new Color(1, 1, 1, 0.12f));
            var rpm = Img("RpmFill", pt, c, new Vector2(-10, -45), new Vector2(380, 14), Spr("ui_white"), new Color(0.3f, 0.85f, 1f));
            rpm.type = Image.Type.Filled; rpm.fillMethod = Image.FillMethod.Horizontal; rpm.fillAmount = 0f;
            dash.rpmFill = rpm;
            dash.infoText = Label(pt, "", 22, c, new Vector2(-40, -68), new Vector2(300, 30), TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.75f));
            dash.retarderLamp = Img("Retarder", pt, c, new Vector2(165, -68), new Vector2(70, 26), Spr("ui_white"), new Color(1, 1, 1, 0.15f));
            Label(dash.retarderLamp.transform, "RET", 18, c, Vector2.zero, new Vector2(70, 26), TextAnchor.MiddleCenter, Color.black);

            // ---- map data attribution (ODbL: shown whenever the map is visible) ----
            var attr = Label(root.transform, DataCredits.MapAttribution, 17, new Vector2(0.5f, 0f), new Vector2(0, 16), new Vector2(1400, 26), TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.75f));
            attr.fontStyle = FontStyle.Normal;
            attr.gameObject.name = "MapAttribution";

            // ---- message banner (arrival, warnings) ----
            var toast = Img("Toast", root.transform, new Vector2(0.5f, 1f), new Vector2(0, -230), new Vector2(900, 150), Spr("ui_panel"));
            toast.raycastTarget = false;
            dash.toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            dash.toastGroup.blocksRaycasts = false;
            dash.toastText = Label(toast.transform, "", 36, c, Vector2.zero, new Vector2(860, 140));

            // ---- touch controls (hidden on PC by MobileControlsLayout) ----
            var layout = root.AddComponent<MobileControlsLayout>();
            var touch = Rect("Touch", root.transform, Vector2.zero, Vector2.zero, Vector2.zero);
            touch.anchorMin = Vector2.zero; touch.anchorMax = Vector2.one; touch.sizeDelta = Vector2.zero;
            layout.touchRoot = touch.gameObject;
            var bl = Vector2.zero; var br = new Vector2(1f, 0f); var tr = Vector2.one;

            var arrows = Rect("Arrows", touch, bl, Vector2.zero, Vector2.zero);
            arrows.anchorMin = Vector2.zero; arrows.anchorMax = Vector2.one; arrows.sizeDelta = Vector2.zero;
            HoldButton("SteerLeft", arrows, bl, new Vector2(160, 170), new Vector2(220, 220), Spr("ui_arrow_left"), MobileButton.Action.SteerLeft);
            var right = Img("SteerRight", arrows, bl, new Vector2(410, 170), new Vector2(220, 220), Spr("ui_arrow_left"));
            right.rectTransform.localScale = new Vector3(-1, 1, 1);
            right.gameObject.AddComponent<MobileButton>().action = MobileButton.Action.SteerRight;
            layout.arrowButtons = arrows.gameObject;

            var wheel = Img("SteeringWheel", touch, bl, new Vector2(300, 280), new Vector2(460, 460), Spr("ui_steering_wheel"));
            wheel.gameObject.AddComponent<SteeringWheelUI>();
            layout.steeringWheel = wheel.gameObject;

            var tilt = Label(touch, "Tilt the phone to steer", 32, bl, new Vector2(300, 120), new Vector2(500, 60), TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.8f));
            layout.tiltHint = tilt.gameObject;

            HoldButton("Accelerator", touch, br, new Vector2(-150, 215), new Vector2(190, 320), Spr("ui_pedal_accel"), MobileButton.Action.Accelerate);
            HoldButton("Brake", touch, br, new Vector2(-400, 175), new Vector2(240, 240), Spr("ui_pedal_brake"), MobileButton.Action.Brake);
            HoldButton("Handbrake", touch, br, new Vector2(-400, 420), new Vector2(140, 140), Spr("ui_round"), MobileButton.Action.Handbrake, "P");
            HoldButton("Horn", touch, br, new Vector2(-150, 475), new Vector2(140, 140), Spr("ui_round"), MobileButton.Action.Horn, "HORN");

            if (input)
            {
                TapButton("Camera", touch, tr, new Vector2(-100, -100), "CAM", input.Camera);
                TapButton("Door", touch, tr, new Vector2(-260, -100), "DOOR", input.Door);
            }
            TapButton("SteerMode", touch, tr, new Vector2(-420, -100), "", dash.CycleSteerMode, 22);
            dash.steerModeText = GameObject.Find("MobileUI/Touch/SteerMode/Text").GetComponent<Text>();
            TapButton("Reset", touch, tr, new Vector2(-580, -100), "RESET", dash.ResetBus, 24);
            if (input)
            {
                // second row: engine, lights, hazard; indicators under the dashboard
                TapButton("Engine", touch, tr, new Vector2(-100, -260), "ENGINE", input.Engine, 22);
                TapButton("Lights", touch, tr, new Vector2(-260, -260), "LIGHTS", input.Lights, 22);
                TapButton("Hazard", touch, tr, new Vector2(-420, -260), "HAZARD", input.Hazard, 20);
                var mq = Object.FindFirstObjectByType<MobileQuality>();
                if (mq) TapButton("Graphics", touch, tr, new Vector2(-580, -260), "GFX", mq.Cycle, 22);
                TapButton("IndicatorLeft", touch, tl, new Vector2(110, -270), "◄", input.IndicatorLeft, 40);
                TapButton("IndicatorRight", touch, tl, new Vector2(270, -270), "►", input.IndicatorRight, 40);
            }
        }
    }
}
