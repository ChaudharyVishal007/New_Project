using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// P1-05: windscreen wipers and rain on the windscreen for the built-in HRTC coach.
    ///   - Two wipers (arm + blade), built at start in the body mesh's space at the positions the Blender model parked
    ///     them (Tools/Blender/build_hrtc_volvo.py); the baked static copies are removed at import (HRTCWiperStrip).
    ///     They sweep in the plane of the raked windscreen (22° from vertical) about their spindles, in tandem.
    ///   - Modes: Auto (sweep while it rains), On, Off. Session setting (not saved). Key V cycles; the settings panel too.
    ///     Turning them off mid-sweep finishes the stroke and parks.
    ///   - A rain film just outside the windscreen, drawn only in the cabin view while it rains. Its shader
    ///     (BharatBus/WindscreenRain) computes, per pixel, how long ago a blade last passed and fades the drops back in.
    /// Everything is a child of the built-in body, so a vehicle mod (VehicleHost hides the body) hides it too.
    /// Visual only: no effect on physics.
    /// </summary>
    public class BusWipers : MonoBehaviour
    {
        /// <summary>Brief 4: stalk positions Off, Intermittent, Low, High, plus Auto (Low while it rains: the weather has no
        /// rain intensity to scale with). <c>On</c> is the old name for Low.</summary>
        public enum Mode { Off, Intermittent, Low, High, Auto, On = Low }
        public static readonly string[] ModeNames = { "Off", "Intermittent", "Low", "High", "Auto" };
        [Tooltip("Seconds per wipe at High, and the pause between wipes in Intermittent (real coaches: ~0.8 s high, 2-6 s pause).")]
        public float highPeriod = 0.8f, intermittentPause = 4f;
        float pauseUntil;
        /// <summary>Seconds per full wipe in the current mode (0 = parked).</summary>
        public float CurrentPeriod => CurrentMode == Mode.High ? highPeriod : WantSweep ? period : 0f;
        /// <summary>Session-wide mode (Auto at start).</summary>
        public static Mode CurrentMode = Mode.Auto;

        [Tooltip("The body LOD0 mesh transform (HRTC_Volvo_Mesh): wiper geometry is authored in its space.")]
        public Transform bodyMesh;
        public Material wiperMaterial;
        public Material rainFilmMaterial;
        public BusCamera busCamera;
        [Tooltip("Seconds per full wipe (up and back). Real coach wipers: ~1.1–1.4 s on normal speed.")]
        public float period = 1.25f;
        [Range(40f, 100f)] public float sweepDegrees = 82f;
        [Tooltip("Seconds for the drops to cover the glass again after a blade passes.")]
        public float regrowSeconds = 1.6f;

        // ---- geometry in mesh space (x = Blender x, y = Blender y, z = -Blender height), from the parked model
        // windscreen centre line of the 9600 body, from the traced side profile (Tools/Blender/build_volvo_9600.py)
        public const float GlassY0 = -5.970f, GlassH0 = 1.45f, Rake = 0.283f;      // Volvo 9600: straight to 1 cm between 1.5 and 3.2 m
        static readonly Vector2[] Spindles = { new Vector2(-0.94f, 1.52f), new Vector2(0.06f, 1.52f) };   // (x, height)
        const float ArmLength = 0.71f, BladeInner = 0.08f, BladeOuter = 0.92f;      // radii from the spindle (m)
        const float Standoff = 0.018f;                                              // blade in front of the glass

        public float Phase { get; private set; }               // 0..1 within a wipe; 0 = parked
        public bool Sweeping { get; private set; }
        public float AngleDegrees => sweepDegrees * (1f - Mathf.Cos(Phase * 2f * Mathf.PI)) * 0.5f;
        public Transform[] Wipers { get; private set; }
        public Renderer RainFilm { get; private set; }

        Vector3 up, right, normal; Material filmInstance; float stoppedAt = -999f;
        static readonly int idWet = Shader.PropertyToID("_Wet"), idPhase = Shader.PropertyToID("_WiperPhase"),
                            idActive = Shader.PropertyToID("_WiperActive"), idSinceStop = Shader.PropertyToID("_SinceStop");

        void Start()
        {
            if (!bodyMesh) { enabled = false; return; }
            if (BusInput.I) { BusInput.I.OnWipers += CycleFromInput; subscribed = true; }   // after every Awake (BusInput.I is set)
            if (!busCamera) busCamera = FindFirstObjectByType<BusCamera>();
            right = Vector3.right;
            up = new Vector3(0f, Rake, -1f).normalized;                 // along the glass, upward
            normal = Vector3.Cross(up, right).normalized;               // out of the glass: (0, -0.93, -0.38), forward and up
            if (normal.y > 0f) normal = -normal;

            Wipers = new Transform[Spindles.Length];
            for (int i = 0; i < Spindles.Length; i++) Wipers[i] = BuildWiper(i);
            if (rainFilmMaterial) RainFilm = BuildFilm();
            Pose();
        }

        static void CycleFromInput() => CycleMode();
        void OnDestroy() { if (filmInstance) Destroy(filmInstance); if (subscribed && BusInput.I) BusInput.I.OnWipers -= CycleFromInput; }
        bool subscribed;

        /// <summary>Point on the glass plane (mesh space) at x and height h, pushed out by the standoff.</summary>
        Vector3 OnGlass(float x, float h) => new Vector3(x, GlassY0 + Rake * (h - GlassH0), -h) + normal * Standoff;

        Transform BuildWiper(int i)
        {
            var pivot = new GameObject(i == 0 ? "Wiper_Driver" : "Wiper_Door").transform;
            pivot.SetParent(bodyMesh, false);
            pivot.localPosition = OnGlass(Spindles[i].x, Spindles[i].y);
            pivot.localRotation = Quaternion.LookRotation(-normal, up);   // local x = mesh +x, y = up the glass, z = into the glass
            var go = new GameObject("Mesh"); go.transform.SetParent(pivot, false);
            go.AddComponent<MeshFilter>().sharedMesh = WiperMesh();
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = wiperMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return pivot;
        }

        static Mesh shared;
        /// <summary>Arm (12 mm) from the spindle to the blade, blade (24 mm, with a spine) along it; pivot at the spindle,
        /// parked along local +x. 72 triangles; shared by both wipers.</summary>
        static Mesh WiperMesh()
        {
            if (shared) return shared;
            var mb = new System.Collections.Generic.List<Vector3>(); var tri = new System.Collections.Generic.List<int>();
            void Box(Vector3 a, Vector3 b)
            {
                int o = mb.Count;
                for (int k = 0; k < 8; k++) mb.Add(new Vector3((k & 1) == 0 ? a.x : b.x, (k & 2) == 0 ? a.y : b.y, (k & 4) == 0 ? a.z : b.z));
                int[] f = { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5 };
                foreach (var x in f) tri.Add(o + x);
            }
            // local -z is out of the glass
            Box(new Vector3(-0.025f, -0.025f, -0.045f), new Vector3(0.025f, 0.025f, 0.00f));                 // spindle cap
            Box(new Vector3(0.00f, -0.006f, -0.034f), new Vector3(ArmLength, 0.006f, -0.022f));              // arm
            Box(new Vector3(BladeInner, -0.012f, -0.010f), new Vector3(BladeOuter, 0.012f, 0.004f));         // rubber blade
            Box(new Vector3(BladeInner + 0.05f, -0.007f, -0.022f), new Vector3(BladeOuter - 0.05f, 0.007f, -0.010f)); // blade spine
            var m = new Mesh { name = "Wiper" };
            m.SetVertices(mb); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); m.UploadMeshData(true);
            return shared = m;
        }

        Renderer BuildFilm()
        {
            // quad over the whole windscreen, 6 mm outside the glass centre line (the glass curves back at the sides)
            const float x0 = -1.12f, x1 = 1.12f, h0 = 1.50f, h1 = 3.24f;
            var go = new GameObject("WindscreenRain"); go.transform.SetParent(bodyMesh, false);
            var m = new Mesh { name = "WindscreenRain" };
            Vector3 P(float x, float h) => new Vector3(x, GlassY0 + Rake * (h - GlassH0), -h) + normal * 0.006f;
            float len = (h1 - h0) * Mathf.Sqrt(1f + Rake * Rake);
            m.vertices = new[] { P(x0, h0), P(x1, h0), P(x0, h1), P(x1, h1) };
            // uv in metres on the glass: x across, y up the glass from the bottom edge (spindle maths in the shader)
            m.uv = new[] { new Vector2(x0, 0f), new Vector2(x1, 0f), new Vector2(x0, len), new Vector2(x1, len) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3, 0, 1, 2, 1, 3, 2 };   // both sides (seen from the cabin)
            m.RecalculateNormals(); m.RecalculateBounds(); m.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            filmInstance = new Material(rainFilmMaterial) { name = rainFilmMaterial.name + " (runtime)" };
            // spindles in film uv: x, distance up the glass from h0
            float s = Mathf.Sqrt(1f + Rake * Rake);
            filmInstance.SetVector("_Spindle0", new Vector4(Spindles[0].x, (Spindles[0].y - h0) * s, 0, 0));
            filmInstance.SetVector("_Spindle1", new Vector4(Spindles[1].x, (Spindles[1].y - h0) * s, 0, 0));
            filmInstance.SetVector("_Reach", new Vector4(BladeInner, BladeOuter, sweepDegrees * Mathf.Deg2Rad, period));
            filmInstance.SetFloat("_Regrow", regrowSeconds);
            r.sharedMaterial = filmInstance;
            r.enabled = false;
            return r;
        }

        /// <summary>Cycle Auto → On → Off (key V, settings panel).</summary>
        public static void CycleMode(int dir = 1)
        {
            CurrentMode = (Mode)((((int)CurrentMode + dir) % 5 + 5) % 5);
            GameManager.I?.Message("Wipers: " + ModeNames[(int)CurrentMode], MsgKind.Info);
        }

        static bool Raining => DayNightWeather.I && DayNightWeather.I.weather == DayNightWeather.Weather.Rain;
        public bool WantSweep => CurrentMode == Mode.Low || CurrentMode == Mode.High || CurrentMode == Mode.Intermittent || (CurrentMode == Mode.Auto && Raining);

        void Update()
        {
            if ((!KeyBindingsPanel.I || !KeyBindingsPanel.I.IsOpen) && KeyBindings.Down(GameKey.Wipers)) CycleMode();
            float dt = Time.deltaTime;
            bool want = WantSweep && (CurrentMode != Mode.Intermittent || Time.time >= pauseUntil || Phase > 0f);
            float per = CurrentMode == Mode.High ? highPeriod : period;
            if (want || Phase > 0f)
            {
                float next = Phase + dt / Mathf.Max(0.3f, per);
                bool parkNow = next >= 1f && (!want || CurrentMode == Mode.Intermittent);
                if (parkNow) { Phase = 0f; Sweeping = false; stoppedAt = Time.time; if (CurrentMode == Mode.Intermittent) pauseUntil = Time.time + intermittentPause; }   // finish the stroke, park (intermittent: pause)
                else { Phase = Mathf.Repeat(next, 1f); Sweeping = true; }
            }
            else Sweeping = false;      // rain that came and went while paused leaves Phase at 0 with nothing to finish
            Pose();
            UpdateFilm();
        }

        void Pose()
        {
            if (Wipers == null) return;
            var q = Quaternion.Euler(0f, 0f, AngleDegrees);       // about the glass normal (local z), +x toward up
            foreach (var w in Wipers) if (w) w.GetChild(0).localRotation = q;
        }

        void UpdateFilm()
        {
            if (!RainFilm) return;
            float wet = Raining ? 1f : 0f;
            bool show = wet > 0f && busCamera && busCamera.mode == BusCamera.Mode.Cabin;
            if (RainFilm.enabled != show) RainFilm.enabled = show;
            if (!show) return;
            filmInstance.SetFloat(idWet, wet);
            filmInstance.SetFloat(idPhase, Phase);
            filmInstance.SetFloat(idActive, Sweeping ? 1f : 0f);
            filmInstance.SetFloat(idSinceStop, Time.time - stoppedAt);
        }
    }
}
