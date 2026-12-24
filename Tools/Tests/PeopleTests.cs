// People at bus stops and stations (PLAY MODE), P2-03.
//   unity command script run --file Tools/Tests/PeopleTests.cs --entry PeopleTests.Run --args '["<capture dir or empty>"]' --timeout 300
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class PeopleTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }

    public static async Task<string> Run(string captureDir)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        var crowd = Object.FindFirstObjectByType<StandCrowd>();
        Check("01 crowd in the scene", crowd && crowd.prefabs.Length == 12 && crowd.prefabs.All(p => p && p.legL && p.armR && p.kneeL && p.elbowR && p.head), crowd ? $"{crowd.prefabs.Length} prefabs" : "missing");
        if (!crowd) return Summary();
        await Seconds(1.5f);
        var people = crowd.GetComponentsInChildren<PersonFigure>(false);
        var bus = Object.FindFirstObjectByType<BusController>();
        Check("02 people wait at the stand the bus starts in", people.Length >= 5, $"{people.Length} people active near the bus at {RouteTracker.Player?.RouteS:0} m");
        Check("03 people have no colliders (cannot affect driving)", crowd.GetComponentsInChildren<Collider>(true).Length == 0, $"{crowd.GetComponentsInChildren<Collider>(true).Length} colliders");

        // nobody on the carriageway: lateral distance from the route centre line beyond half the road width
        var route = RoutePath.Main; int onRoad = 0; string where = "";
        foreach (var p in people)
        {
            int hint = -1; float s = route.Project(p.transform.position, ref hint, out float lat, out float dist);
            var info = route.RoadAt(s); float half = (info != null && info.widthM > 1f ? info.widthM : 6.4f) * 0.5f;
            if (dist < half + 0.9f) { onRoad++; if (where.Length < 80) where += $"{p.name}@{s:0}/{dist:0.0} "; }
        }
        Check("04 nobody stands within 1 m of the carriageway (incl. station yards)", onRoad == 0, $"{onRoad} {where}");

        // walkers move
        var walkers = people.Select(p => (p, p.transform.position)).ToList();
        await Seconds(4f);
        int moved = walkers.Count(w => w.p && Vector3.Distance(w.p.transform.position, w.Item2) > 0.5f);
        Check("05 station walkers pace", moved >= 1, $"{moved} of {walkers.Count} moved > 0.5 m in 4 s");

        // far away: the start stand empties, the destination stays unbuilt
        var rb = bus.GetComponent<Rigidbody>();
        route.Sample(route.Length * 0.5f, -1.5f, out var mid, out var f); f.y = 0;
        bus.ResetTo(mid + Vector3.up * 0.3f, Quaternion.LookRotation(f.normalized)); await Frames(20); rb.linearVelocity = Vector3.zero;
        await Seconds(1.2f);
        var startStand = BusStop.All.FirstOrDefault(b => b.stopType == StopType.BusStation && (b.transform.position - mid).magnitude > 3000f);
        int nearStart = crowd.GetComponentsInChildren<PersonFigure>(false).Count(p => startStand && (p.transform.position - startStand.transform.position).magnitude < 30f);
        Check("06 far stands are emptied (pooled)", nearStart == 0, $"{nearStart} active at a stand {(startStand ? (startStand.transform.position - mid).magnitude : 0):0} m away");

        await Reactions(bus, route);

        if (!string.IsNullOrEmpty(captureDir))
        {
            Directory.CreateDirectory(captureDir);
            foreach (var st in BusStop.All.Where(b => b.stopType == StopType.BusStation || b.stopName == "Gaggal").Take(3))
            {
                bus.ResetTo(st.transform.position + st.transform.right * 25f + Vector3.up * 0.5f, Quaternion.identity); await Frames(10); rb.linearVelocity = Vector3.zero;
                await Seconds(1.2f);
                var go = new GameObject("PeopleCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 50f;
                // aim at the people actually standing there (stations put them on the open yard)
                var near = crowd.GetComponentsInChildren<PersonFigure>(false).Where(p => (p.transform.position - st.transform.position).magnitude < 90f).ToList();
                var focus = near.Count > 0 ? near.Aggregate(Vector3.zero, (acc, p) => acc + p.transform.position) / near.Count : st.waitingArea.position;
                var away = (focus - st.waitingArea.position); away.y = 0; if (away.sqrMagnitude < 1f) away = -st.waitingArea.right;
                Vector3 camPos = focus + Vector3.up * 6f;
                for (int k = 0; k < 8; k++)   // first angle around the group whose camera spot is not inside a building
                {
                    camPos = focus - Quaternion.Euler(0, 35f + k * 45f, 0) * away.normalized * 13f + Vector3.up * 6f;
                    if (!Physics.CheckSphere(camPos, 1f) && !Physics.Linecast(camPos, focus + Vector3.up * 1f)) break;
                }
                go.transform.position = camPos; go.transform.LookAt(focus + Vector3.up * 0.9f);
                var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; RenderTexture.active = rt;
                var t = new Texture2D(1600, 900, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); t.Apply();
                File.WriteAllBytes(Path.Combine(captureDir, $"people_{st.stopName.Split(' ')[0]}.png"), t.EncodeToPNG()); RenderTexture.active = null; Object.Destroy(rt); Object.Destroy(t); Object.Destroy(go);
            }
        }
        return Summary();
    }

    /// <summary>Waiting people notice the bus, look at it, hold out an arm, and lower it when it stops; roadside walkers keep off the road.</summary>
    static async Task Reactions(BusController bus, RoutePath route)
    {
        var pm = bus.GetComponent<PassengerManager>(); var rb = bus.GetComponent<Rigidbody>();
        var st = BusStop.All.Where(s => s.stopType == StopType.BusStop && s.Index > 1 && s.Index < BusStop.All.Count - 2).OrderBy(s => Mathf.Abs(s.Index - BusStop.All.Count / 2)).First();
        foreach (var w in st.waiting.ToList()) if (w) Object.Destroy(w.gameObject); st.waiting.Clear(); st.served = false;
        for (int i = 0; i < 4; i++) st.SpawnWaiting();
        // hold the bus on the road 50 m before the stop, "moving" at about 20 km/h: replaced each frame so only the approach is tested
        async Task Hold(float before, float kmh, float seconds, System.Action each)
        {
            float t = Time.time + seconds, s0 = st.RouteS - before;
            while (Time.time < t)
            {
                route.Sample(s0, -1.6f, out var p, out var f); f.y = 0; f.Normalize();
                if (kmh <= 0f || Vector3.Distance(rb.position, p) > 6f) bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f));
                rb.linearVelocity = f * (kmh / 3.6f); await Frames(1); each?.Invoke();
            }
        }
        await Hold(200f, 0f, 1f, null);
        Check("07 nobody waves while the bus is far away", st.waiting.All(w => w.figure.HailAmount < 0.01f), $"{st.waiting.Count} waiting, bus 200 m before the stop");
        int maxHail = 0; float bestErr = 180f;
        await Hold(48f, 20f, 5f, () =>
        {
            maxHail = Mathf.Max(maxHail, st.waiting.Count(w => w && w.figure.HailAmount > 0.8f));
            foreach (var w in st.waiting) { var d = w.transform.InverseTransformPoint(bus.transform.position + Vector3.up * 2f + bus.transform.forward * 4f); float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; bestErr = Mathf.Min(bestErr, Mathf.Abs(Mathf.DeltaAngle(want, w.figure.HeadYaw))); }
        });
        Check("08 one to three people wave the coming bus down", maxHail >= 1 && maxHail <= 3, $"{maxHail} arms out");
        Check("09 waiting people turn to look at the bus", bestErr < 12f, $"closest head {bestErr:0}° off the bus");
        await Hold(12f, 0f, 2.5f, null);
        Check("10 arms go down when the bus has stopped", st.waiting.All(w => !w || w.figure.HailAmount < 0.05f), $"highest {st.waiting.Where(w => w).Select(w => w.figure.HailAmount).DefaultIfEmpty(0f).Max():0.00}");

        int stuck = 0, all = 0; string who = "";
        foreach (var s in BusStop.All) foreach (var w in s.waiting) if (w && !w.Walking) { all++; if (Physics.OverlapCapsule(w.transform.position + Vector3.up * 0.6f, w.transform.position + Vector3.up * 1.5f, 0.28f, ~0, QueryTriggerInteraction.Ignore).Any(c => !c.attachedRigidbody)) { stuck++; if (who.Length < 80) who += $"{w.name}@{s.RouteS:0} "; } }
        Check("12 nobody stands inside a shelter wall, post or building", all > 20 && stuck == 0, $"{stuck} of {all} {who}");

        int twins = BusStop.All.Sum(s => s.waiting.Count(w => w) <= 12 ? s.waiting.Where(w => w).GroupBy(w => w.source).Sum(g => g.Count() - 1) : 0);
        Check("13 no twins at a stop", twins == 0, $"{twins} repeated");
        var floors = Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(b => b.name == "ShelterFloor").ToList(); int through = 0, onFloor = 0;
        foreach (var s in BusStop.All) foreach (var w in s.waiting) if (w && !w.Walking) foreach (var b in floors) { var l = b.transform.InverseTransformPoint(w.transform.position); if (Mathf.Abs(l.x) < b.size.x / 2f && Mathf.Abs(l.z) < b.size.z / 2f && Mathf.Abs(l.y) < 1f) { onFloor++; if (Mathf.Abs(l.y - 0.05f) > 0.03f) through++; } }
        Check("14 people in a shelter stand on its floor", floors.Count > 0 && through == 0, $"{floors.Count} shelters, {onFloor} people on them, {through} sunk in");

        int spots = 0, off = 0;
        foreach (var b in floors) for (int i = -10; i <= 10; i++) for (int j = -20; j <= 20; j++)
        {
            if (!BusStop.Footing(b.transform.TransformPoint(new Vector3(b.size.x * 0.048f * i, 0f, b.size.z * 0.024f * j)), out var spot) || !BusStop.FreeSpace(spot)) continue;
            spots++; if (Mathf.Abs(b.transform.InverseTransformPoint(spot).y - 0.05f) > 0.03f) off++;
        }
        Check("15 every standing spot in a shelter is on its floor, not on the bench", spots > 100 && off == 0, $"{off} of {spots} spots off the floor");

        var rw = Object.FindFirstObjectByType<RoadsideWalkers>(); float end = Time.time + 25f;
        while (rw && Time.time < end && rw.Active < 2) await Frames(10);
        var walkers = rw ? rw.GetComponentsInChildren<PersonFigure>(false).Where(p => !p.GetComponentInParent<StandCrowd>() || p.transform.parent == rw.transform).ToList() : new List<PersonFigure>();
        await Seconds(2f); int bad = 0;
        foreach (var p in walkers.Where(p => p.gameObject.activeInHierarchy)) { int h = -1; float s = route.Project(p.transform.position, ref h, out _, out float dist); var info = route.RoadAt(s); if (dist < (info != null && info.widthM > 1f ? info.widthM : 6.4f) * 0.5f + 0.5f) bad++; }
        Check("11 people walk along the roadside, off the carriageway", rw && rw.Active >= 1 && bad == 0, rw ? $"{rw.Active} walking, {bad} on the road" : "RoadsideWalkers missing");
    }

    static string Summary() => $"People tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
