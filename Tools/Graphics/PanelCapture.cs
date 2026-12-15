// P3-03 captures (PLAY MODE): the passenger card + hint at a stop with passengers waiting, and the trip summary.
//   unity command script run --file Tools/Graphics/PanelCapture.cs --entry PanelCapture.Run --args '["<out dir>"]' --timeout 300
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class PanelCapture
{
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }

    public static async Task<string> Run(string outDir)
    {
        Application.runInBackground = true; Directory.CreateDirectory(outDir);
        var bus = Object.FindFirstObjectByType<BusController>(); var door = bus.GetComponent<BusDoor>(); var pm = bus.GetComponent<PassengerManager>();
        var st = BusStop.All.First(s => s.stopName == "Gaggal");
        foreach (var w in st.waiting.ToList()) if (w) Object.Destroy(w.gameObject); st.waiting.Clear(); st.served = false;
        for (int i = 0; i < 4; i++) st.SpawnWaiting();
        var r = RoutePath.Main; r.Sample(st.RouteS - 120f, -1.6f, out var p, out var f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f.normalized)); await Frames(30);
        bus.GetComponent<Rigidbody>().linearVelocity = Vector3.zero; await Seconds(1f);
        UnityEditor.EditorApplication.ExecuteMenuItem("Window/General/Game");
        await Seconds(0.5f);
        File.WriteAllBytes(Path.Combine(outDir, "panel_approach.png"), ScreenCapture.CaptureScreenshotAsTexture().EncodeToPNG());
        r.Sample(st.RouteS, -1.6f, out p, out f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f.normalized)); await Frames(30); bus.GetComponent<Rigidbody>().linearVelocity = Vector3.zero;
        door.Toggle(); await Seconds(5f);
        File.WriteAllBytes(Path.Combine(outDir, "panel_boarded.png"), ScreenCapture.CaptureScreenshotAsTexture().EncodeToPNG());
        door.Toggle();
        await Seconds(1.5f);
        var arrival = Object.FindFirstObjectByType<RouteArrival>(); var panel = Object.FindFirstObjectByType<PassengerPanel>();
        bus.ResetTo(arrival.GetComponent<BoxCollider>().bounds.center + Vector3.up * 0.5f, arrival.transform.rotation);   // real arrival trigger
        float ta = Time.time; while (Time.time < ta + 5f && !panel.SummaryShown) await Frames(3);
        await Seconds(0.5f);   // the summary stays open: capture it with `unity command capture game_view` afterwards
        return $"card: {panel.CardText} | hint: {panel.HintText}";
    }
}
