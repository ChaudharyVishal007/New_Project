// Passengers: waiting, boarding, alighting, fares (PLAY MODE), P3-01.
//   unity command script run --file Tools/Tests/PassengerTests.cs --entry PassengerTests.Run --timeout 400
// Uses a mid-route stop; teleports the bus. Restores money and closes the door. Editor checks only.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class PassengerTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }

    static async Task ParkAt(BusController bus, BusStop st)
    {
        var r = RoutePath.Main; r.Sample(st.RouteS, -1.6f, out var p, out var f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f.normalized)); await Frames(30);
        var rb = bus.GetComponent<Rigidbody>(); rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; await Frames(10);
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        var bus = Object.FindFirstObjectByType<BusController>(); var pm = bus ? bus.GetComponent<PassengerManager>() : null; var door = bus ? bus.GetComponent<BusDoor>() : null;
        var gm = GameManager.I;
        Check("01 passenger system on the bus", pm && pm.doorPoint && door && gm && BusStop.All.All(s => s.passengerPrefabs != null && s.passengerPrefabs.Length == 12),
              pm ? $"capacity {pm.capacity}, {BusStop.All.Count} stops with prefabs" : "PassengerManager missing");
        if (!pm || !door || !gm) return Summary();
        int money0 = SaveData.Current.money;
        await Frames(5);

        // a mid-route ordinary stop
        var st = BusStop.All.Where(s => s.stopType == StopType.BusStop && s.Index > 1 && s.Index < BusStop.All.Count - 2).OrderBy(s => Mathf.Abs(s.Index - BusStop.All.Count / 2)).First();
        foreach (var w in st.waiting.ToList()) if (w) Object.Destroy(w.gameObject); st.waiting.Clear(); st.served = false;
        for (int i = 0; i < 3; i++) st.SpawnWaiting();
        var waiting = st.waiting.Where(w => w).ToList();
        bool clear = waiting.All(w => StandCrowd.ClearOfRoute(w.transform.position, 0.9f));
        Check("02 waiting passengers spawn clear of the road", waiting.Count == 3 && clear, $"{waiting.Count} waiting at '{st.stopName}' (stop {st.Index}), clear {clear}");

        // door shut: nothing happens
        await ParkAt(bus, st);
        if (door.IsOpenCommanded) door.Toggle();
        await Seconds(2f);
        Check("03 nobody boards with the door shut", pm.onboardDest.Count == 0 && st.waiting.Count == 3, $"onboard {pm.onboardDest.Count}, waiting {st.waiting.Count}, bus in stop box {st.Contains(bus.transform.position)}");

        // door open: board
        int m1 = SaveData.Current.money;
        door.Toggle(); float t0 = Time.time;
        while (Time.time < t0 + 15f && (st.waiting.Count > 0 || pm.Exchanging)) await Frames(5);
        int fares = SaveData.Current.money - m1;
        Check("04 passengers board through the open door and pay", pm.onboardDest.Count == 3 && st.waiting.Count == 0 && fares >= 3 * pm.baseFare,
              $"onboard {pm.onboardDest.Count}, fares ₹{fares} (minimum fare ₹{pm.baseFare})");
        float tw = Time.time; int walkers = 1;
        while (Time.time < tw + 15f && (walkers = st.GetComponentsInChildren<Passenger>().Length) > 0) await Frames(5);   // elders walk 1.0 m/s
        Check("05 boarded passengers walk to the door and disappear", walkers == 0, $"{walkers} still walking after {Time.time - tw:0.0} s");
        door.Toggle(); await Seconds(1.5f);

        // alight at their destination: set the next stop as everybody's destination, drive there (teleport), open
        var next = BusStop.All[st.Index + 1]; next.served = false;
        for (int i = 0; i < pm.onboardDest.Count; i++) pm.onboardDest[i] = next.Index;
        int beforeOff = pm.onboardDest.Count; int m2 = SaveData.Current.money; float comfort = gm.comfort;
        await ParkAt(bus, next);
        door.Toggle(); t0 = Time.time;
        while (Time.time < t0 + 15f && (pm.Exchanging || pm.onboardDest.Count(d => d == next.Index) > 0)) await Frames(5);
        int offs = beforeOff - pm.onboardDest.Count(d => d == next.Index);
        string why = $"in stop box {next.Contains(bus.transform.position)}, door {door.OpenAmount:0.00}, speed {bus.SpeedKmh:0.0} km/h, served {next.served}, exchanging {pm.Exchanging}";
        Check("06 passengers get off at their destination (tips with good comfort)", offs == beforeOff && SaveData.Current.money >= m2,
              $"{offs} of {beforeOff} alighted at '{next.stopName}', comfort {comfort:0}, tips ₹{SaveData.Current.money - m2}; {why}");
        if (door.IsOpenCommanded) door.Toggle();

        // fares: formula, rounded to ₹5, never below the minimum
        var a = BusStop.All[0]; var b = BusStop.All[BusStop.All.Count - 1];
        int fFull = pm.Fare(a, b), fNear = pm.Fare(a, BusStop.All[1]);
        float km = Mathf.Abs(b.RouteS - a.RouteS) / 1000f;
        int expect = Mathf.Max(pm.baseFare, Mathf.RoundToInt(Mathf.RoundToInt(pm.baseFare + km * pm.farePerKm) / 5f) * 5);
        Check("07 fare = ₹10 + ₹2.2/km, rounded to ₹5 (APPROXIMATION, not an official HRTC table)", fFull == expect && fNear >= pm.baseFare && fFull % 5 == 0,
              $"ISBT -> Kangra {km:0.0} km: ₹{fFull}; first hop ₹{fNear}");

        SaveData.Current.money = money0;
        return Summary();
    }

    static string Summary() => $"Passenger tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
