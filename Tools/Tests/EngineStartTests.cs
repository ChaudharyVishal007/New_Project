using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using BharatBus;
using BharatBus.UI;

/// <summary>The engine start screen: only the start button after loading, everything after the start, engine off brings it
/// back, never while the bus rolls. Play Mode. script run --file Tools/Tests/EngineStartTests.cs --entry EngineStartTests.Run</summary>
public static class EngineStartTests
{
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Until(System.Func<bool> ok, float s) { float t = Time.realtimeSinceStartup; while (!ok() && Time.realtimeSinceStartup - t < s) await Task.Yield(); }

    /// <summary>Names of the buttons and panels a player could see or press now.</summary>
    static List<string> OnScreen()
    {
        bool Seen(Component c) { float a = 1f; for (var t = c.transform; t; t = t.parent) if (t.TryGetComponent(out CanvasGroup g)) a *= g.alpha; return a > 0.05f && c.gameObject.activeInHierarchy && c.GetComponentInParent<Canvas>() is Canvas cv && cv.rootCanvas.enabled && cv.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay; }
        var names = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(Seen).Select(b => b.name).ToList();
        names.AddRange(Object.FindObjectsByType<MobileButton>(FindObjectsSortMode.None).Where(Seen).Select(b => b.name));
        names.AddRange(Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Where(r => HudPanels.Names.Contains(r.name) && Seen(r)).Select(r => r.name));
        return names.Distinct().ToList();
    }

    static bool Click(Button b)
    {
        var c = new Vector3[4]; ((RectTransform)b.transform).GetWorldCorners(c); var e = new PointerEventData(EventSystem.current) { position = (c[0] + c[2]) / 2f, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(e, hits); if (hits.Count == 0) return false;
        var h = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject); if (h != b.gameObject) return false;
        return ExecuteEvents.Execute(h, e, ExecuteEvents.pointerClickHandler);
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "FAIL: Play Mode needed";
        var log = new List<string>(); int pass = 0, fail = 0;
        void Check(string n, bool ok, string d) { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {n}: {d}"); }
        Rigidbody rb = null; Vector3 p0 = default; Quaternion q0 = default; BusController bus = null;
        try
        {
            BusController.StartEngineOnLoad(false); bool loaded = false; void L(Scene s, LoadSceneMode m) => loaded = true;
            SceneManager.sceneLoaded += L; SceneManager.LoadScene(SceneManager.GetActiveScene().name); await Until(() => loaded, 60f); SceneManager.sceneLoaded -= L;
            await Frames(5); TitleMenu.Dismiss(); await Task.Delay(4000); await Frames(5);
            bus = Object.FindFirstObjectByType<BusController>(); var layout = Object.FindFirstObjectByType<HudTouchLayout>(FindObjectsInactive.Include); var mobile = layout.GetComponent<MobileControlsLayout>(); mobile.forceOnPC = true; mobile.Refresh(); await Frames(5);
            var hud = layout.Starter; rb = bus.GetComponent<Rigidbody>(); p0 = rb.position; q0 = rb.rotation;

            var on = OnScreen(); Check("01 after loading the engine is off and only the start button is on screen", bus.Engine == BusController.EngineState.Off && on.Count == 1 && on[0] == "StartEngine", $"{bus.Engine}; on screen: {string.Join(", ", on)}");
            bool hit = Click(hud.StartButton); await Frames(3); var cranking = bus.Engine; await Until(() => bus.Engine == BusController.EngineState.Running, 10f); await Task.Delay(400); await Frames(5);
            on = OnScreen(); var want = new[] { "Accelerator", "Brake", "Horn", "GearD", "Handbrake", "Lights", "More", "Engine", "Camera", "Cluster", "NavMap", "PassengerCard", "II", "CleanView" }; var missing = want.Except(on).ToList();
            Check("02 pressing it starts the engine and every control and panel appears", hit && cranking == BusController.EngineState.Starting && bus.Engine == BusController.EngineState.Running && missing.Count == 0 && !on.Contains("StartEngine"), $"hit {hit}, {cranking} → {bus.Engine}; missing: {(missing.Count == 0 ? "none" : string.Join(", ", missing))}");

            var off = layout.Switches.GetComponentsInChildren<Button>().First(b => b.name == "Engine");
            rb.linearVelocity = bus.transform.forward * 6f; await Frames(6); float v = bus.SpeedKmh; bool hitMoving = Click(off); await Frames(3); var kept = bus.Engine;
            Check("03 the engine button is refused while the bus moves", hitMoving && v > 5f && kept == BusController.EngineState.Running, $"at {v:0} km/h: {kept}");
            rb.linearVelocity = rb.angularVelocity = Vector3.zero; rb.position = p0; rb.rotation = q0; await Task.Delay(600);

            bool hitOff = Click(off); await Until(() => bus.Engine == BusController.EngineState.Off, 10f); await Task.Delay(400); await Frames(5); on = OnScreen();
            Check("04 at a standstill it stops the engine; the start button comes back, with the pause button for the menus", hitOff && bus.Engine == BusController.EngineState.Off && on.Count == 2 && on.Contains("StartEngine") && on.Contains("II"), $"{bus.Engine}; on screen: {string.Join(", ", on)}");

            rb.linearVelocity = bus.transform.forward * 4f; await Frames(8); on = OnScreen(); v = bus.SpeedKmh;
            Check("05 a bus rolling with its engine off keeps the brake on screen", v > 3f && on.Contains("Brake") && on.Contains("Handbrake"), $"at {v:0} km/h, asleep {hud.Asleep}");
            mobile.forceOnPC = false; mobile.Refresh();
        }
        finally
        {
            BusController.StartEngineOnLoad(true);
            if (rb) { rb.linearVelocity = rb.angularVelocity = Vector3.zero; rb.position = p0; rb.rotation = q0; }
            if (bus) { await Task.Delay(300); bus.StartEngine(); await Until(() => bus.Engine == BusController.EngineState.Running, 10f); }
        }
        return $"Engine start tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", log);
    }
}
