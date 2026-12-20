using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BharatBus
{
    /// <summary>
    /// Graphics profiles (Low / Medium / High / Ultra) and phone-friendly runtime settings.
    /// One place for: render scale, shadow distance/cascades, MSAA, post-processing, SSAO, tree density,
    /// LOD bias, terrain detail and material quality, view distance and per-layer cull distances.
    ///
    /// Profile choice: SaveData.graphicsQuality (0..3), or -1 = automatic (phones: from RAM/GPU; editor/desktop: Ultra).
    /// The automatic phone choice is a heuristic and has NOT been validated on real devices yet.
    /// In the Editor, changes to the shared URP asset are undone when play mode stops.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class MobileQuality : MonoBehaviour
    {
        public enum Profile { Low, Medium, High, Ultra }

        [Serializable]
        public struct Settings
        {
            public float renderScale, shadowDistance; public int cascades, msaa;
            public bool postProcessing, bloom, ssao, terrainMaskMaps;
            public float forestScale, lodBias, terrainPixelError, basemapDistance, farClip, roadDetailCull, roadMinorCull;
        }

        public static readonly string[] ProfileNames = { "Low", "Medium", "High", "Ultra" };

        public static Settings For(Profile p) => p switch
        {
            Profile.Low => new Settings { renderScale = 0.7f, shadowDistance = 60f, cascades = 1, msaa = 1, postProcessing = true, bloom = false, ssao = false, terrainMaskMaps = false,
                                          forestScale = 0.4f, lodBias = 0.5f, terrainPixelError = 12f, basemapDistance = 250f, farClip = 4500f, roadDetailCull = 250f, roadMinorCull = 800f },
            Profile.Medium => new Settings { renderScale = 0.8f, shadowDistance = 120f, cascades = 2, msaa = 1, postProcessing = true, bloom = true, ssao = false, terrainMaskMaps = false,
                                          forestScale = 0.6f, lodBias = 0.7f, terrainPixelError = 8f, basemapDistance = 400f, farClip = 6000f, roadDetailCull = 350f, roadMinorCull = 1200f },
            Profile.High => new Settings { renderScale = 0.9f, shadowDistance = 180f, cascades = 2, msaa = 2, postProcessing = true, bloom = true, ssao = false, terrainMaskMaps = true,
                                          forestScale = 0.8f, lodBias = 1f, terrainPixelError = 5f, basemapDistance = 800f, farClip = 9000f, roadDetailCull = 500f, roadMinorCull = 1800f },
            // Ultra (Graphics M1): 2 cascades / 220 m and LOD bias 1.5 (was 4 / 350 m / 2.0: 3-9x the cost of Low for a small visual gain)
            _ => new Settings { renderScale = 1f, shadowDistance = 220f, cascades = 2, msaa = 4, postProcessing = true, bloom = true, ssao = true, terrainMaskMaps = true,
                                          forestScale = 1f, lodBias = 1.5f, terrainPixelError = 3f, basemapDistance = 1500f, farClip = 15000f, roadDetailCull = 0f, roadMinorCull = 0f },
        };

        [Tooltip("Apply the phone profile in the Editor too (for testing). Otherwise the Editor uses Ultra unless a profile is saved.")]
        public bool forceInEditor = false;

        [Header("Terrain material variants (set by Bharat Bus > Graphics > Apply Graphics Foundation)")]
        public Terrain[] terrains;
        public Material[] terrainFull, terrainLite;

        // legacy fields (kept so existing scenes keep their values)
        [HideInInspector] public float treeDistance = 450f, terrainPixelError = 8f, basemapDistance = 400f, farClip = 6000f, roadDetailCull = 350f, roadMinorCull = 1200f;

        public static MobileQuality I { get; private set; }
        public static Profile Current { get; private set; } = Profile.Ultra;
        public static event Action<Profile> OnProfileChanged;

        // editor restore
        UniversalRenderPipelineAsset urp;
        float origScale, origShadow; int origCascades, origMsaa;
        ScriptableRendererFeature ssaoFeature; bool origSsao;
        bool saved;

        /// <summary>Per-layer cull distances (also used by the editor performance check). 0 = camera far clip.</summary>
        public static float[] MobileCullDistances(float detail, float minor)
        {
            var d = new float[32];
            int a = LayerMask.NameToLayer("RoadDetail"), b = LayerMask.NameToLayer("RoadMinor");
            if (a >= 0) d[a] = detail;
            if (b >= 0) d[b] = minor;
            return d;
        }

        /// <summary>Automatic profile. Heuristic only: memory and GPU memory, not yet calibrated on real phones.</summary>
        /// <summary>A profile's settings with the player's overrides applied (UI stage 4). Pure: no engine state.</summary>
        public static Settings Effective(Profile p, SaveData.GraphicsOverrides o)
        {
            var s = For(p);
            if (o == null) return s;
            if (o.renderScale >= 0) s.renderScale = Mathf.Clamp(o.renderScale, 0.5f, 1f);
            if (o.shadowDistance >= 0) s.shadowDistance = Mathf.Clamp(o.shadowDistance, 20f, 300f);
            if (o.msaa >= 0) s.msaa = o.msaa >= 4 ? 4 : o.msaa >= 2 ? 2 : 1;
            if (o.bloom >= 0) s.bloom = o.bloom > 0;
            if (o.ssao >= 0) s.ssao = o.ssao > 0;
            if (o.vegetation >= 0) s.forestScale = Mathf.Clamp(o.vegetation, 0.2f, 1f);
            return s;
        }

        /// <summary>The frame-rate target on phones: the override, else 60.</summary>
        public static int FrameTarget(SaveData.GraphicsOverrides o) => o != null && (o.fpsLimit == 30 || o.fpsLimit == 60) ? o.fpsLimit : 60;

        public static Profile AutoProfile()
        {
            if (!Application.isMobilePlatform) return Profile.Ultra;
            int ram = SystemInfo.systemMemorySize, vram = SystemInfo.graphicsMemorySize;
            if (ram >= 7500 && vram >= 2000) return Profile.High;
            if (ram >= 3500) return Profile.Medium;
            return Profile.Low;
        }

        void Awake()
        {
            I = this;
            bool phone = Application.isMobilePlatform || forceInEditor;
            if (phone)
            {
                Application.targetFrameRate = 60;
                QualitySettings.vSyncCount = 0;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
                Screen.orientation = ScreenOrientation.AutoRotation;
                Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
            }
            int saved = SaveData.Current.graphicsQuality;
            Profile p = saved >= 0 && saved <= 3 ? (Profile)saved : (forceInEditor ? Profile.Medium : AutoProfile());
            Apply(p);
        }

        public void Cycle()
        {
            var p = (Profile)(((int)Current + 1) % 4);
            SaveData.Current.graphicsQuality = (int)p;
            SaveData.Save();
            Apply(p);
            GameManager.I?.Message("Graphics: " + ProfileNames[(int)p], MsgKind.Info);
        }

        public void Apply(Profile p)
        {
            Current = p;
            var s = Effective(p, SaveData.Current.graphics);
            if (Application.isMobilePlatform || forceInEditor) Application.targetFrameRate = FrameTarget(SaveData.Current.graphics);

            urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp)
            {
                if (!this.saved)
                {
                    this.saved = true;
                    origScale = urp.renderScale; origShadow = urp.shadowDistance; origCascades = urp.shadowCascadeCount; origMsaa = urp.msaaSampleCount;
                    ssaoFeature = FindSsao(urp);
                    if (ssaoFeature) origSsao = ssaoFeature.isActive;
                }
                urp.renderScale = s.renderScale;
                urp.shadowDistance = s.shadowDistance;
                urp.shadowCascadeCount = s.cascades;
                urp.msaaSampleCount = s.msaa;
                if (ssaoFeature) ssaoFeature.SetActive(s.ssao);
            }

            QualitySettings.lodBias = s.lodBias;
            ForestRenderer.QualityScale = s.forestScale;

            for (int i = 0; terrains != null && i < terrains.Length; i++)
            {
                var t = terrains[i];
                if (!t) continue;
                var mat = s.terrainMaskMaps ? Get(terrainFull, i) : Get(terrainLite, i);
                if (mat) t.materialTemplate = mat;
            }
            foreach (var t in Terrain.activeTerrains)
            {
                t.heightmapPixelError = s.terrainPixelError;
                t.basemapDistance = s.basemapDistance;
                t.detailObjectDistance = 0f;
                if (Application.isMobilePlatform || forceInEditor) t.shadowCastingMode = ShadowCastingMode.Off;
            }

            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (cam.targetTexture) continue;   // minimap etc.
                cam.farClipPlane = s.farClip;
                cam.layerCullDistances = MobileCullDistances(s.roadDetailCull, s.roadMinorCull);
                var d = cam.GetUniversalAdditionalCameraData();
                if (d)
                {
                    d.renderPostProcessing = s.postProcessing;
                    d.antialiasing = s.msaa > 1 ? AntialiasingMode.None : AntialiasingMode.FastApproximateAntialiasing;
                    d.antialiasingQuality = AntialiasingQuality.Medium;
                }
            }

            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.isGlobal && v.sharedProfile && v.profile.TryGet(out Bloom b)) b.active = s.bloom;   // v.profile = runtime copy

            OnProfileChanged?.Invoke(p);
        }

        static Material Get(Material[] a, int i) => a != null && i < a.Length ? a[i] : null;

        static ScriptableRendererFeature FindSsao(UniversalRenderPipelineAsset asset)
        {
            var list = asset.rendererDataList;
            if (list == null) return null;
            foreach (var rd in list)
                if (rd) foreach (var f in rd.rendererFeatures)
                        if (f && f.GetType().Name == "ScreenSpaceAmbientOcclusion") return f;
            return null;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
#if UNITY_EDITOR
            // URP assets are project files in the Editor: put them back exactly as they were.
            if (urp && saved)
            {
                urp.renderScale = origScale; urp.shadowDistance = origShadow; urp.shadowCascadeCount = origCascades; urp.msaaSampleCount = origMsaa;
                if (ssaoFeature) ssaoFeature.SetActive(origSsao);
            }
#endif
        }
    }
}
