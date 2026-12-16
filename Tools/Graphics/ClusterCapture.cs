// Close-up of the driver's instrument cluster (PLAY MODE), for gauge work (P3-04).
//   unity command script run --file Tools/Graphics/ClusterCapture.cs --entry ClusterCapture.Run --args '["<png>"]'
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class ClusterCapture
{
    public static async Task<string> Run(string png)
    {
        var bus = Object.FindFirstObjectByType<BusController>();
        var ci = bus.GetComponentInChildren<CockpitInstruments>();
        var dial = ci.dialPrint.transform; var b = ci.dialPrint.bounds;
        var go = new GameObject("ClusterCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false;
        cam.nearClipPlane = 0.02f; cam.fieldOfView = 40f;
        // over the steering wheel (driver's right-hand seat), looking down at the dial centre
        var bt = bus.transform; var c = bt.InverseTransformPoint(b.center);
        go.transform.position = bt.TransformPoint(c + new Vector3(0f, 0.30f, -0.62f));
        go.transform.LookAt(b.center, bt.up);
        for (int i = 0; i < 5; i++) await Task.Yield();
        var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var t = new Texture2D(1600, 900, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); t.Apply();
        File.WriteAllBytes(png, t.EncodeToPNG()); RenderTexture.active = null; cam.targetTexture = null; Object.Destroy(go);
        var tells = string.Join(", ", bus.GetComponentsInChildren<Transform>(true).Where(x => x.name.StartsWith("Tell_")).Select(x => $"{x.name}@{dial.InverseTransformPoint(x.position):F3}"));
        return $"dial bounds {b.size:F3}; tells (dial space): {tells}";
    }
}
