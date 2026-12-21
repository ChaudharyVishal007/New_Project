// UI stage 8 (PLAY MODE): the loading screen (SceneLoader, built in code on the UiKit design system).
//   unity command script run --file Tools/Tests/LoadingScreenTests.cs --entry LoadingScreenTests.Run --timeout 300
// Checks the loader exists without any scene setup, sits above every screen, is hidden and lets input through while idle,
// then does a REAL reload of the active scene through it: the screen covers the game during the load and is gone after,
// with the bus back and the game unpaused. Runs last in run_all.sh because it reloads the scene.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class LoadingScreenTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        TitleMenu.Dismiss(); await Frames(2);
        var l = SceneLoader.I;
        int maxOther = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.name != "LoadingCanvas").Select(c => c.sortingOrder).DefaultIfEmpty(0).Max();
        Check("01 the loader exists with no scene setup, hidden, above every other canvas", l && !l.Showing && l.SortOrder > maxOther, $"loader {(bool)l}, showing {l?.Showing}, order {l?.SortOrder} > {maxOther}");
        if (!l) return $"Loading screen tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);

        l.Preview("Restarting duty", 0.4f); await Frames(2);
        bool shown = l.Showing; l.Hide(); await Frames(2);
        Check("02 preview shows and hides", shown && !l.Showing, $"shown {shown}, after hide {l.Showing}");

        // a real reload of the active scene
        string scene = SceneManager.GetActiveScene().name; var oldBus = Object.FindFirstObjectByType<BusController>();
        var errors = new List<string>();
        void OnLog(string msg, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception) errors.Add(msg.Split('\n')[0]); }
        Application.logMessageReceived += OnLog;
        SceneLoader.Load(scene, "Restarting duty");
        bool coveredDuringLoad = false; float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 180f)
        {
            await Frames(1);
            if (l.Showing && (!oldBus)) coveredDuringLoad = true;   // the old scene is gone and the screen is up
            if (!l.Loading) break;
        }
        await Frames(10);
        var bus = Object.FindFirstObjectByType<BusController>();
        Check("03 a real reload: covered while the old scene unloads, gone afterwards, bus back, not paused",
              coveredDuringLoad && !l.Loading && !l.Showing && bus && bus != oldBus && GameManager.I && !GameManager.I.Paused && SceneLoader.I == l,
              $"covered {coveredDuringLoad}, loading {l.Loading}, showing {l.Showing}, new bus {(bool)bus && bus != oldBus}, paused {GameManager.I?.Paused}, {Time.realtimeSinceStartup - t0:0.0} s");
        Application.logMessageReceived -= OnLog;
        // regression (brief 4): the cluster display's quads once came with MeshColliders inside the bus Rigidbody → PhysX errors on reload
        Check("04 the reload logs no errors (cluster quads carry no colliders)", errors.Count == 0,
              errors.Count == 0 ? "none" : $"{errors.Count}: {string.Join(" | ", errors.Distinct().Take(2))}");
        return $"Loading screen tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
