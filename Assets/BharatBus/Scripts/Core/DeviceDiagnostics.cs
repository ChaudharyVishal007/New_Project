using System.Text;
using UnityEngine;
using UnityEngine.Profiling;

namespace BharatBus
{
    /// <summary>
    /// B5M5 device validation: writes measurable facts to the device log (adb logcat -s Unity), nothing else.
    ///   [DevInfo]  once: device, OS, graphics API, GPU, RAM, resolution
    ///   [DevPerf]  scene ready time since process start
    ///   [DevPerf]  every 10 s: average FPS, 1 % low FPS, worst frame, Unity / Mono / graphics memory
    /// No network, no files, no UI. Cost: one array write per frame and one log line per 10 s.
    /// </summary>
    public class DeviceDiagnostics : MonoBehaviour
    {
        const float Window = 10f;
        readonly float[] frames = new float[4096];
        int n; float windowStart; bool warm;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Debug.Log($"[DevInfo] device '{SystemInfo.deviceModel}' os '{SystemInfo.operatingSystem}' api {SystemInfo.graphicsDeviceType} gpu '{SystemInfo.graphicsDeviceName}' " +
                      $"'{SystemInfo.graphicsDeviceVersion}' ram {SystemInfo.systemMemorySize} MB vram {SystemInfo.graphicsMemorySize} MB cpu '{SystemInfo.processorType}' x{SystemInfo.processorCount} " +
                      $"screen {Screen.width}x{Screen.height} @{Screen.currentResolution.refreshRateRatio.value:0} Hz quality '{QualitySettings.names[QualitySettings.GetQualityLevel()]}' targetFps {Application.targetFrameRate}");
            Debug.Log($"[DevPerf] scene '{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}' ready {Time.realtimeSinceStartup:0.00} s after start");
            var go = new GameObject("DeviceDiagnostics"); go.hideFlags = HideFlags.HideInHierarchy; DontDestroyOnLoad(go);
            go.AddComponent<DeviceDiagnostics>();
        }

        void Start() { windowStart = Time.unscaledTime; }

        void Update()
        {
            if (n < frames.Length) frames[n++] = Time.unscaledDeltaTime;
            float t = Time.unscaledTime - windowStart;
            if (t < Window) return;
            System.Array.Sort(frames, 0, n);
            float worst = n > 0 ? frames[n - 1] : 0, p99 = n > 0 ? frames[Mathf.Clamp(Mathf.CeilToInt(n * 0.99f) - 1, 0, n - 1)] : 0;
            var sb = new StringBuilder();
            sb.Append($"[DevPerf] t {Time.realtimeSinceStartup:0} s{(warm ? "" : " (warm-up, includes loading)")} fps avg {n / t:0.0} 1%low {(p99 > 0 ? 1f / p99 : 0):0.0} worst {worst * 1000f:0} ms; ");
            sb.Append($"mem unity {Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB reserved {Profiler.GetTotalReservedMemoryLong() / 1048576} MB mono {Profiler.GetMonoUsedSizeLong() / 1048576} MB gfx {Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576} MB");
            var host = Mods.VehicleHost.I; if (host) sb.Append($"; vehicle {host.ActiveId}");
            var bus = host ? host.GetComponent<BusController>() : null; if (bus) sb.Append($" {bus.SpeedKmh:0} km/h");
            Debug.Log(sb.ToString());
            n = 0; windowStart = Time.unscaledTime; warm = true;
        }
    }
}
