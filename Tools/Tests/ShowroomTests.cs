// UI stage 3 (PLAY MODE): the vehicles showroom (GarageMenu on the UiKit design system + ShowroomCamera).
//   unity command script run --file Tools/Tests/ShowroomTests.cs --entry ShowroomTests.Run --timeout 300
// Opens the garage over the driving game and checks: the HUD and the opener buttons hide and come back, the live
// camera takes over and gives the bus camera back exactly as it was, the views and orbit/zoom work, the details are
// real, and the drive button states are right. Nothing is bought, removed or loaded.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using BharatBus.UI;
using UnityEngine;
using UnityEngine.UI;

public static class ShowroomTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Real(float s) { float t = Time.unscaledTime + s; while (Time.unscaledTime < t) await Task.Yield(); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static readonly string[] Openers = { "GARAGE", "SHIFTS", "SETTINGS", "II", "CleanView" };
    static int OpenersActive() => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Count(b => Openers.Contains(b.name) && b.gameObject.activeInHierarchy);
    static int HudOn() => Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Count(c => c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < 500);

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        TitleMenu.Dismiss(); await Frames(2);
        var g = Object.FindFirstObjectByType<GarageMenu>(); var bc = Object.FindFirstObjectByType<BusCamera>(); var cam = Camera.main;
        var bus = Object.FindFirstObjectByType<BusController>().transform;
        if (!g || !bc || !cam) return "NOT RUN: garage, bus camera or camera missing";
        var mode0 = bc.mode; bool en0 = bc.enabled; int hud0 = HudOn(), op0 = OpenersActive();
        try
        {
            g.Open(); await Real(0.8f);
            var sr = ShowroomCamera.I;
            Check("01 opening hides the driving HUD and the pause button (the HUD buttons left: pause and clean view, UI stage 7 + brief 4)", hud0 > 0 && op0 == 2 && HudOn() == 0 && OpenersActive() == 0, $"HUD canvases {hud0} → {HudOn()}, openers {op0} → {OpenersActive()}");
            Check("02 the showroom camera takes over (bus camera off) and frames the bus", sr && sr.Active && !bc.enabled
                  && Vector3.Distance(cam.transform.position, bus.position) is float d && d > 4f && d < 40f,
                  $"active {sr?.Active}, bus camera {bc.enabled}, distance {Vector3.Distance(cam.transform.position, bus.position):0.0} m");
            var vp = cam.WorldToViewportPoint(bus.position + Vector3.up * 1.5f);
            Check("03 the bus sits in the free left part of the screen, in front of the camera", vp.z > 0 && vp.x > 0.05f && vp.x < 0.6f && vp.y > 0.1f && vp.y < 0.9f, $"viewport {vp.x:0.00}, {vp.y:0.00}, z {vp.z:0.0}");

            Vector3 p0 = cam.transform.position; sr.Drag(new Vector2(300, 0)); await Real(0.8f);
            float moved = Vector3.Distance(p0, cam.transform.position);
            float d0 = Vector3.Distance(cam.transform.position, bus.position); sr.Zoom(0.3f); await Real(0.8f);
            float d1 = Vector3.Distance(cam.transform.position, bus.position);
            Check("04 drag orbits and zoom moves closer (unscaled time, game paused)", moved > 1f && d1 < d0 - 0.5f && GameManager.I.Paused, $"moved {moved:0.0} m, distance {d0:0.0} → {d1:0.0} m, paused {GameManager.I.Paused}");

            sr.SetView(ShowroomCamera.View.Cockpit); await Real(0.4f);
            bool cockpit = bc.enabled && bc.mode == BusCamera.Mode.Cabin;
            sr.SetView(ShowroomCamera.View.Rear); await Real(0.6f);
            Check("05 the cockpit view uses the bus camera's cabin; leaving it hands the camera back to the showroom", cockpit && !bc.enabled && bc.mode != BusCamera.Mode.Cabin,
                  $"cockpit {cockpit}, after: enabled {bc.enabled}, mode {bc.mode}");

            var details = g.Details; var texts = g.GetComponentsInChildren<Text>(true).Where(t => t.isActiveAndEnabled).Select(t => t.text).ToList();
            var specs = g.GetComponentsInChildren<Image>(true).Count(i => i.name.StartsWith("Spec ") && i.isActiveAndEnabled);
            Check("06 details are the real vehicle data: name, size and powertrain as spec cards, condition line",
                  details.StartsWith("<b>") && g.GetComponentsInChildren<Text>(true).Any(x => x.isActiveAndEnabled && x.fontSize >= UiTheme.Current.sizeDisplay && details.StartsWith($"<b>{x.text}")) && specs >= 2 && texts.Any(t => t.StartsWith("Condition")),
                  $"specs {specs}, details '{details.Split('\n')[0]}'");

            var drive = g.GetComponentsInChildren<Button>(true).First(b => b.name == "Drive");
            bool activeState = !drive.interactable && UiKit.LabelOf(drive).text == "DRIVING NOW";
            var other = g.GetComponentsInChildren<Button>(true).First(b => b.GetComponentsInChildren<Text>(true).Any(t => t.text == "Hill Midi"));
            other.onClick.Invoke(); await Frames(2);
            drive = g.GetComponentsInChildren<Button>(true).First(b => b.name == "Drive");
            Check("07 the drive button: DRIVING NOW (off) for the loaded bus, DRIVE THIS BUS for another; selecting does not load it",
                  activeState && drive.interactable && UiKit.LabelOf(drive).text == "DRIVE THIS BUS" && g.Details.StartsWith("<b>Hill Midi") && Object.FindFirstObjectByType<VehicleHost>().ActiveId != "hill_midi",
                  $"loaded state {activeState}, other '{UiKit.LabelOf(drive).text}', active id {Object.FindFirstObjectByType<VehicleHost>().ActiveId}");

            g.Close(); await Frames(3);
            Check("08 closing restores the HUD, the opener buttons and the bus camera exactly", HudOn() == hud0 && OpenersActive() == op0 && bc.enabled == en0 && bc.mode == mode0 && !sr.Active,
                  $"HUD {HudOn()}/{hud0}, openers {OpenersActive()}/{op0}, bus camera {bc.enabled}/{en0}, mode {bc.mode}/{mode0}");
        }
        finally
        {
            if (g.IsOpen) g.Close();
            bc.mode = mode0; bc.enabled = en0;
        }
        return $"Showroom tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
