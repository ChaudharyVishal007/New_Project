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
        Check("01 crowd in the scene", crowd && crowd.prefabs.Length == 4 && crowd.prefabs.All(p => p && p.legL && p.armR), crowd ? $"{crowd.prefabs.Length} prefabs" : "missing");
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

    static string Summary() => $"People tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
