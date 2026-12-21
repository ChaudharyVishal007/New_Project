// UI stage 6 (PLAY MODE): the pause menu on the UiKit design system.
//   unity command script run --file Tools/Tests/PauseScreenTests.cs --entry PauseScreenTests.Run --timeout 300
// Checks: opening pauses and hides the HUD and openers; the trip panel shows the live game numbers; Restart and End duty
// ask first (nothing reloads, Cancel / Esc back out); Settings covers the menu and returns to it; touch sizes; Resume
// restores everything. Nothing is confirmed, so the scene is never reloaded (MenuTests 11/12 cover the reloads).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.UI;
using UnityEngine;
using UnityEngine.UI;

public static class PauseScreenTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static readonly string[] Openers = { "GARAGE", "SHIFTS", "SETTINGS", "II", "CleanView" };
    static int OpenersActive() => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Count(b => Openers.Contains(b.name) && b.gameObject.activeInHierarchy);
    static int HudOn() => Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Count(c => c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < 500);
    static List<string> Texts(Component root) => root.GetComponentsInChildren<Text>(true).Where(t => t.isActiveAndEnabled).Select(t => t.text).ToList();
    static Button Btn(Component root, string name) => root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);
    static GameObject Modal() => Object.FindObjectsByType<Image>(FindObjectsSortMode.None).Select(i => i.gameObject).FirstOrDefault(g => g.name == "Modal");

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        TitleMenu.Dismiss(); await Frames(3);
        var pm = Object.FindFirstObjectByType<PauseMenu>(); var settings = Object.FindFirstObjectByType<GameSettingsPanel>();
        if (!pm || !settings) return "NOT RUN: pause menu or settings missing";
        int hud0 = HudOn(), op0 = OpenersActive();
        try
        {
            pm.Toggle(); await Frames(3);
            Check("01 opening pauses the game and hides the HUD and every opener", pm.IsOpen && GameManager.I.Paused && hud0 > 0 && HudOn() == 0 && OpenersActive() == 0,
                  $"open {pm.IsOpen}, paused {GameManager.I.Paused}, HUD {hud0} → {HudOn()}, openers {op0} → {OpenersActive()}");

            var texts = Texts(pm); var nav = NavigationManager.I; var pas = PassengerManager.Player;
            string prog = nav && nav.Ready ? $"{nav.Remaining / 1000f:0.0} km to go" : "not available";
            Check("02 the duty and trip panel show the live game numbers", texts.Contains(ShiftPlan.Current.title) && texts.Any(t => t.Contains(prog))
                  && (!pas || (texts.Contains(pas.TripBoarded.ToString()) && texts.Contains($"₹{pas.TripFares + pas.TripTips:N0}") && texts.Contains($"{pas.TripComfortAvg:0} %")))
                  && (!nav || !nav.NextStop || texts.Any(t => t.Contains(nav.NextStop.stopName))),
                  $"title '{ShiftPlan.Current.title}', '{texts.FirstOrDefault(t => t.Contains("km to go"))}', '{texts.FirstOrDefault(t => t.StartsWith("Next stop"))}'");

            Btn(pm, "End duty").onClick.Invoke(); await Frames(3);
            var modal = Modal(); var mt = modal ? Texts(modal.transform) : new List<string>();
            bool asked = pm.Confirming && modal && mt.Contains("End duty?") && mt.Contains("Cancel") && pm.IsOpen && GameManager.I.Paused;
            var cancel = modal ? modal.GetComponentsInChildren<Button>(true).FirstOrDefault(b => UiKit.LabelOf(b).text == "Cancel") : null;
            bool cancelFirst = cancel && UnityEngine.EventSystems.EventSystem.current && UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject == cancel.gameObject;
            cancel?.onClick.Invoke(); await Frames(3);
            Check("03 End duty asks first (Cancel selected by default); Cancel keeps the menu open and paused", asked && cancelFirst && !pm.Confirming && !Modal() && pm.IsOpen && GameManager.I.Paused,
                  $"asked {asked}, cancel first {cancelFirst}, after cancel: confirming {pm.Confirming}, open {pm.IsOpen}, paused {GameManager.I.Paused}");

            Btn(pm, "Restart duty").onClick.Invoke(); await Frames(3);
            bool askedR = pm.Confirming && Modal() && Texts(Modal().transform).Contains("Restart this duty?");
            pm.Toggle(); await Frames(3);   // Esc / P with the dialog up
            Check("04 Restart duty asks first; Esc closes only the dialog", askedR && !pm.Confirming && !Modal() && pm.IsOpen && GameManager.I.Paused,
                  $"asked {askedR}, after Esc: confirming {pm.Confirming}, open {pm.IsOpen}");

            Btn(pm, "Settings").onClick.Invoke(); await Frames(3);
            bool covered = settings.IsOpen && !pm.transform.Find("PauseCanvas/PauseShade/PausePanel").gameObject.activeSelf;
            settings.Close(); await Frames(3);
            Check("05 Settings covers the pause menu and closes back to it (still paused)", covered && pm.IsOpen && pm.transform.Find("PauseCanvas/PauseShade/PausePanel").gameObject.activeSelf && GameManager.I.Paused,
                  $"covered {covered}, back {pm.IsOpen}, paused {GameManager.I.Paused}");

            var t = UiTheme.Current; var sizes = new[] { "Resume", "Settings", "Restart duty", "End duty" }.Select(n => (n, h: ((RectTransform)Btn(pm, n).transform).rect.height)).ToList();
            Check("06 touch sizes: RESUME ≥ the touch size, the others ≥ the control height", sizes[0].h >= t.touch && sizes.Skip(1).All(s => s.h >= t.controlHeight),
                  string.Join(", ", sizes.Select(s => $"{s.n} {s.h:0}")));

            pm.Resume(); await Frames(3);
            Check("07 Resume unpauses and restores the HUD and openers exactly", !pm.IsOpen && !GameManager.I.Paused && HudOn() == hud0 && OpenersActive() == op0,
                  $"open {pm.IsOpen}, paused {GameManager.I.Paused}, HUD {HudOn()}/{hud0}, openers {OpenersActive()}/{op0}");
        }
        finally
        {
            if (Modal()) Object.Destroy(Modal());
            if (pm.IsOpen) pm.Resume();
        }
        return $"Pause screen tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
