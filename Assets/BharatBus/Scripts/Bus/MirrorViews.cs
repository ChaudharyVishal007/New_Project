using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BharatBus
{
    /// <summary>
    /// Brief 4 (cockpit), step 6: live side mirrors for the built-in coach, seen from the driver's seat.
    /// Each mirror glass of the body (Tools/Blender/build_hrtc_volvo.py "MirrorGlass", 0.23 × 0.51 m) gets a screen showing
    /// a low-resolution render from a camera at the glass looking back along the bus side, flipped like a mirror.
    /// Cost control (Docs/GRAPHICS_PERFORMANCE_BUDGETS.md §4, measured in the Editor before this was built):
    ///   only in the cabin view; the two mirrors take turns, one render every <see cref="interval"/> frames;
    ///   192 × 384 pixels; 60 m view (75 m measured +5.3 % triangles on Low, over budget); no shadows, post-processing, anti-aliasing; small road details, minimap, UI and water
    ///   layers skipped. A Graphics setting turns them off (per device). Not an optical mirror: the view does not follow the
    ///   driver's head (APPROXIMATION). No interior mirror (cost).
    /// Children of the built-in body, so a vehicle mod (VehicleHost hides the body) hides them too.
    /// </summary>
    public class MirrorViews : MonoBehaviour
    {
        public Vector2Int resolution = new Vector2Int(192, 384);
        public float farClip = 60f, fieldOfView = 26f, outwardYaw = 5f, downPitch = 3f;   // 5°: the inner edge shows a strip of the bus side, as a set mirror does
        [Tooltip("Frames between mirror renders; the two mirrors alternate, so each refreshes every 2 × interval frames.")]
        public int interval = 4;

        /// <summary>Per-device setting (Graphics): live mirrors on or off.</summary>
        public static bool Enabled
        {
            get => PlayerPrefs.GetInt("bharatbus_mirrors", 1) == 1;
            set { PlayerPrefs.SetInt("bharatbus_mirrors", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>For tests: how many interior renderers the mirror cameras skip.</summary>
        public int HiddenFromMirrors => interior != null ? interior.Length : 0;
        /// <summary>For tests: renders done so far per mirror (0 = left, 1 = right as the driver sees them).</summary>
        public readonly int[] Renders = new int[2];
        public Camera[] Cameras { get; private set; }
        public Renderer[] Screens { get; private set; }
        public bool Built { get; private set; }

        BusCamera busCam; RenderTexture[] rts; int frame, next;
        Renderer[] interior;   // hidden from the mirror cameras: the cab and cabin are behind the body walls (~84 k triangles the
                               // cameras would otherwise draw: frustum culling does not know they are occluded)
        MaterialPropertyBlock mpb; static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColor = Shader.PropertyToID("_BaseColor");

        void Start()
        {
            var body = transform.Find("Body/HRTC_Volvo");
            var mat = Resources.Load<Material>("Cockpit/ClusterUnlit");
            if (!body || !mat) { enabled = false; return; }
            busCam = FindFirstObjectByType<BusCamera>();
            mpb = new MaterialPropertyBlock();
            Cameras = new Camera[2]; Screens = new Renderer[2]; rts = new RenderTexture[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;   // bus space: -x = left (door side), +x = right (driver side, Indian right-hand drive)
                // glass centre in bus space (from the Blender model: x ±1.42, z 2.44-2.95, rear face at y -6.37; body offset -0.12 m)
                var glass = new Vector3(side * 1.42f, 2.575f, 6.364f); var glassSize = new Vector3(0.23f, 0.51f, 1f);
                var mkL = body.Find("MirrorGlass_L"); var mkR = body.Find("MirrorGlass_R");      // the 9600 model says where its glass is (0.19 x 0.35 m)
                if (mkL && mkR) { var a = transform.InverseTransformPoint(mkL.position); var b = transform.InverseTransformPoint(mkR.position); glass = (a.x < 0f) == (side < 0f) ? a : b; glass.z -= 0.004f; glassSize = new Vector3(0.19f, 0.35f, 1f); }

                var scr = new GameObject(i == 0 ? "MirrorScreen_L" : "MirrorScreen_R", typeof(MeshFilter), typeof(MeshRenderer));
                scr.transform.SetParent(transform, false); scr.transform.localPosition = glass; scr.transform.localRotation = Quaternion.identity;
                scr.transform.localScale = glassSize;
                scr.GetComponent<MeshFilter>().sharedMesh = MirroredQuad;
                var r = scr.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                scr.transform.SetParent(body, true);   // hidden with the built-in body when a mod vehicle is shown
                Screens[i] = r;

                var go = new GameObject(i == 0 ? "MirrorCam_L" : "MirrorCam_R");
                go.transform.SetParent(scr.transform, false); go.transform.localPosition = new Vector3(0f, 0f, 0.05f);
                go.transform.rotation = transform.rotation * Quaternion.Euler(downPitch, 180f - side * outwardYaw, 0f);
                var c = go.AddComponent<Camera>(); c.enabled = false;
                c.fieldOfView = fieldOfView; c.nearClipPlane = 0.2f; c.farClipPlane = farClip; c.useOcclusionCulling = true;
                c.cullingMask = ~LayerMask.GetMask("RoadDetail", "RoadMinor", "Minimap", "UI", "Water", "TransparentFX");
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderShadows = false; data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None; data.requiresDepthTexture = false; data.requiresColorTexture = false;
                rts[i] = new RenderTexture(resolution.x, resolution.y, 16) { name = go.name + "_RT" };
                c.targetTexture = rts[i]; Cameras[i] = c;
            }
            var hide = new System.Collections.Generic.List<Renderer>();
            var gearDisplay = transform.Find("Body/HRTC_Volvo/GearDisplay");   // the cluster's centre display lives under it
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                bool cab = n.StartsWith("Interior_") || n == "SteeringWheel" || n == "DialPrint" || n.StartsWith("Pedal_") || n.EndsWith("Needle") || n == "CabinLights" || n == "GearLever" || n == "ParkLever" || n.StartsWith("Tell_");
                bool cluster = gearDisplay && r.transform.IsChildOf(gearDisplay);
                if (cab || cluster) hide.Add(r);
            }
            interior = hide.ToArray();
            Built = true;
            Apply();
        }

        void Apply()
        {
            bool on = Enabled;
            for (int i = 0; i < 2; i++)
            {
                Screens[i].GetPropertyBlock(mpb);
                if (on) { mpb.SetTexture(BaseMap, rts[i]); mpb.SetColor(BaseColor, new Color(0.92f, 0.92f, 0.92f)); }   // a mirror loses a little light
                else { mpb.SetTexture(BaseMap, Texture2D.grayTexture); mpb.SetColor(BaseColor, new Color(0.55f, 0.58f, 0.6f)); }
                Screens[i].SetPropertyBlock(mpb);
            }
            lastOn = on;
        }
        bool lastOn;

        void LateUpdate()
        {
            if (!Built) return;
            if (Enabled != lastOn) Apply();
            if (!lastOn || !busCam || busCam.mode != BusCamera.Mode.Cabin) return;   // only the driver's view needs them
            if (++frame < Mathf.Max(1, interval)) return;
            frame = 0;
            foreach (var r in interior) if (r) r.forceRenderingOff = true;
            Cameras[next].Render(); Renders[next]++;
            foreach (var r in interior) if (r) r.forceRenderingOff = false;
            next = 1 - next;
        }

        void OnDestroy() { if (rts != null) foreach (var r in rts) if (r) r.Release(); }

        static Mesh mirrored;
        /// <summary>A 1×1 quad facing -Z (toward the driver) with U flipped: a mirror shows the camera image left-right reversed.</summary>
        static Mesh MirroredQuad
        {
            get
            {
                if (mirrored) return mirrored;
                mirrored = new Mesh { name = "MirrorQuad" };
                mirrored.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
                mirrored.uv = new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 1) };
                mirrored.triangles = new[] { 0, 3, 1, 3, 0, 2 };
                mirrored.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                mirrored.RecalculateBounds(); return mirrored;
            }
        }
    }
}
