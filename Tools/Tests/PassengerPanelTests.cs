// Passenger card, hint and trip summary (PLAY MODE), P3-03.
//   unity command script run --file Tools/Tests/PassengerPanelTests.cs --entry PassengerPanelTests.Run --timeout 400
// Boards passengers at Gaggal, then drives the bus into the real Kangra arrival zone. Restores money. Editor only.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;
using UnityEngine.UI;

public static class PassengerPanelTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    const string SaveKey = "bharatbus_save_v1";
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        var panel = Object.FindFirstObjectByType<PassengerPanel>(); var bus = Object.FindFirstObjectByType<BusController>();
        var pm = bus.GetComponent<PassengerManager>(); var door = bus.GetComponent<BusDoor>(); var rb = bus.GetComponent<Rigidbody>();
        Check("01 passenger card on screen", panel && panel.CardText.StartsWith("PASSENGERS  0 / 42"), panel ? panel.CardText : "panel missing");
        if (!panel) return Summary();
        int money0 = SaveData.Current.money;
        // the arrival below is scored by TripRecorder (P4-03) and saved: keep the Editor's real save untouched
        SaveData.Save(); string realMain = PlayerPrefs.GetString(SaveKey, ""), realBackup = PlayerPrefs.GetString(SaveKey + "_backup", "");

        var st = BusStop.All.First(s => s.stopName == "Gaggal");
        foreach (var w in st.waiting.ToList()) if (w) Object.Destroy(w.gameObject); st.waiting.Clear(); st.served = false;
        for (int i = 0; i < 2; i++) st.SpawnWaiting();
        var r = RoutePath.Main; r.Sample(st.RouteS, -1.6f, out var p, out var f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f.normalized)); await Frames(30); rb.linearVelocity = Vector3.zero; await Seconds(0.6f);
        if (door.IsOpenCommanded) door.Toggle();
        await Seconds(0.6f);
        Check("02 hint at the stop tells the driver what to do", panel.HintText.Contains("open the doors"), $"'{panel.HintText}'");

        door.Toggle(); float t0 = Time.time;
        while (Time.time < t0 + 15f && (st.waiting.Count > 0 || pm.Exchanging)) await Frames(5);
        await Seconds(0.4f);
        var popups = panel.GetComponentsInChildren<Text>().Count(t => t.text.Contains("ticket"));
        Check("03 card counts the passengers aboard; fare popups appear", panel.CardText.StartsWith($"PASSENGERS  {pm.onboardDest.Count} / 42") && pm.onboardDest.Count == 2 && popups >= 1,
              $"{panel.CardText.Split('|')[0].Trim()}, {popups} ticket popups");
        door.Toggle(); await Seconds(1.5f);

        // real arrival: into the Kangra arrival zone
        var arrival = Object.FindFirstObjectByType<RouteArrival>();
        var zone = arrival.GetComponent<BoxCollider>();
        bus.ResetTo(zone.bounds.center + Vector3.up * 0.5f, arrival.transform.rotation); await Frames(30); rb.linearVelocity = Vector3.zero;
        float ta = Time.time; while (Time.time < ta + 5f && !panel.SummaryShown) await Frames(3);
        string sum = panel.SummaryText;
        Check("04 arriving at Kangra shows the trip summary", panel.SummaryShown && sum.Contains("Passengers carried") && sum.Contains(arrival.stationName),
              panel.SummaryShown ? sum.Replace("\n", " / ").Substring(0, Mathf.Min(220, sum.Length)) : $"not shown (arrival completed {arrival.Completed})");
        Check("05 summary reports this trip's passengers and fares", sum.Contains($"\n{pm.TripBoarded}\n") && pm.TripBoarded == 2 && pm.TripFares > 0,
              $"boarded {pm.TripBoarded}, fares ₹{pm.TripFares}");
        var btn = panel.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Continue");
        btn?.onClick.Invoke(); await Frames(2);
        Check("06 Continue closes the summary (driving goes on)", btn && !panel.SummaryShown, btn ? $"shown {panel.SummaryShown}" : "no button");

        SaveData.Current.money = money0;
        PlayerPrefs.SetString(SaveKey, realMain);
        if (string.IsNullOrEmpty(realBackup)) PlayerPrefs.DeleteKey(SaveKey + "_backup"); else PlayerPrefs.SetString(SaveKey + "_backup", realBackup);
        PlayerPrefs.Save(); SaveData.Load();
        return Summary();
    }

    static string Summary() => $"Passenger panel tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
