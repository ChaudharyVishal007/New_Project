// Boarding capture (PLAY MODE): waiting passengers at a mid-route stop, then boarding through the open door.
//   unity command script run --file Tools/Graphics/BoardingCapture.cs --entry BoardingCapture.Run --args '["<out dir>"]' --timeout 300
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class BoardingCapture
{
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }
    static void Shot(Camera cam, string path)
    {
        var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; RenderTexture.active = rt;
        var t = new Texture2D(1600, 900, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG()); RenderTexture.active = null; Object.Destroy(rt); Object.Destroy(t);
    }

    public static async Task<string> Run(string outDir)
    {
        Application.runInBackground = true; Directory.CreateDirectory(outDir);
        var bus = Object.FindFirstObjectByType<BusController>(); var door = bus.GetComponent<BusDoor>();
        var st = BusStop.All.First(s => s.stopName == "Gaggal");
        foreach (var w in st.waiting.ToList()) if (w) Object.Destroy(w.gameObject); st.waiting.Clear(); st.served = false;
        for (int i = 0; i < 5; i++) st.SpawnWaiting();
        var r = RoutePath.Main; r.Sample(st.RouteS, -1.6f, out var p, out var f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f.normalized)); await Frames(30);
        var rb = bus.GetComponent<Rigidbody>(); rb.linearVelocity = Vector3.zero; await Frames(10);
        var go = new GameObject("BoardCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 55f;
        var bt = bus.transform; go.transform.position = bt.TransformPoint(new Vector3(-9f, 3.2f, 11f)); go.transform.LookAt(bt.TransformPoint(new Vector3(-2f, 1f, 4f)));
        Shot(cam, Path.Combine(outDir, "boarding_0_waiting.png"));
        door.Toggle(); await Seconds(2.2f); Shot(cam, Path.Combine(outDir, "boarding_1_walking.png"));
        await Seconds(2.0f); Shot(cam, Path.Combine(outDir, "boarding_2_boarding.png"));
        await Seconds(5f); door.Toggle(); Object.Destroy(go);
        return "3 boarding captures";
    }
}
