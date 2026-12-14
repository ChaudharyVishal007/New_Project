using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Unity.Profiling;
#endif

namespace BharatBus
{
    /// <summary>
    /// Development performance overlay: FPS, frame/CPU/GPU time, batches, SetPass calls, triangles,
    /// memory, forest instances/chunks, traffic, graphics profile, weather and time of day.
    /// Editor and development builds only (release builds disable it). Toggle: F2, or a three-finger tap.
    /// GPU time needs Player Settings > Frame Timing Stats (the development APK build turns it on).
    /// </summary>
    public class PerfOverlay : MonoBehaviour
    {
        public bool visible = false;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        ProfilerRecorder batches, setpass, tris, verts, sysMem, gfxMem, mainThread;
        readonly FrameTiming[] timings = new FrameTiming[1];
        float fpsAcc, cpuMs, gpuMs; int fpsFrames; float fps, frameMs, worstMs, worstWindow;
        float sample;
        ForestRenderer forest;
        DayNightWeather weather;
        GUIStyle style;
        string text = "";

        void OnEnable()
        {
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setpass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            verts = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            sysMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            gfxMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            forest = FindFirstObjectByType<ForestRenderer>();
            weather = FindFirstObjectByType<DayNightWeather>();
        }

        void OnDisable()
        {
            batches.Dispose(); setpass.Dispose(); tris.Dispose(); verts.Dispose(); sysMem.Dispose(); gfxMem.Dispose(); mainThread.Dispose();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F2)) visible = !visible;
            if (Input.touchCount == 3 && Input.GetTouch(2).phase == TouchPhase.Began) visible = !visible;

            float dt = Time.unscaledDeltaTime;
            fpsAcc += dt; fpsFrames++;
            worstWindow = Mathf.Max(worstWindow, dt);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
            {
                cpuMs = (float)timings[0].cpuFrameTime;
                gpuMs = (float)timings[0].gpuFrameTime;
            }
            if (fpsAcc >= 0.5f)
            {
                fps = fpsFrames / fpsAcc; frameMs = fpsAcc / fpsFrames * 1000f; worstMs = worstWindow * 1000f;
                fpsAcc = 0; fpsFrames = 0; worstWindow = 0;
            }
            if (!visible) return;
            sample -= dt;
            if (sample > 0) return;
            sample = 0.25f;
            text =
                $"<b>{fps:0} FPS</b>  frame {frameMs:0.0} ms (worst {worstMs:0.0})\n" +
                $"CPU {(cpuMs > 0 ? cpuMs.ToString("0.0") + " ms" : "n/a")}   GPU {(gpuMs > 0 ? gpuMs.ToString("0.0") + " ms" : "n/a")}   main {Avg(mainThread):0.0} ms\n" +
                $"batches {batches.LastValue}  setpass {setpass.LastValue}\n" +
                $"tris {tris.LastValue / 1000}k  verts {verts.LastValue / 1000}k\n" +
                $"mem {sysMem.LastValue / 1048576} MB  gfx {gfxMem.LastValue / 1048576} MB\n" +
                $"trees {(forest ? forest.LastVisibleInstances : 0)} in {(forest ? forest.LastVisibleChunks : 0)} chunks\n" +
                $"traffic {TrafficVehicle.All.Count}   pedestrians n/a\n" +
                $"profile {MobileQuality.ProfileNames[(int)MobileQuality.Current]}  scale {QualitySettings.lodBias:0.0} lod\n" +
                (weather ? $"weather {weather.weather}  time {weather.hour:00.0} h" : "weather/time: not in scene");
        }

        static double Avg(ProfilerRecorder r)
        {
            int n = r.Count; if (n == 0) return 0;
            double s = 0;
            for (int i = 0; i < n; i++) s += r.GetSample(i).Value;
            return s / n * 1e-6;
        }

        void OnGUI()
        {
            if (!visible) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, richText = true, fontSize = Mathf.Max(14, Screen.height / 45) };
                style.normal.textColor = Color.white;
            }
            var size = style.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(Screen.width - size.x - 20, 90, size.x + 10, size.y + 6), text, style);
        }
#else
        void Awake() { enabled = false; }
#endif
    }
}
