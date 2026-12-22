// UI stage 7 (PLAY MODE): the driving HUD and touch controls on the UiKit design system.
//   unity command script run --file Tools/Tests/HudTests.cs --entry HudTests.Run --timeout 300
// With the touch controls forced on (as on a phone) and a simulated 20:9 safe area (camera cut-out 96 px on the left,
// gesture bar 48 px), checks: the cluster shows the live bus state and replaces the old dash; only the pause button is
// left in the top row and the pause menu reaches the moved screens; every HUD panel and control sits inside the safe
// area with no overlaps; touch targets are at least 88 units; lamps and switch buttons follow the real state; the HUD
// hides under the pause menu and comes back. State is restored afterwards (headlights, safe area, touch mode).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.UI;
using UnityEngine;
using UnityEngine.UI;

public static class HudTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static int HudOn() => Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Count(c => c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < 500);

    /// <summary>Screen-pixel rect of a UI element (overlay canvases: world corners are screen pixels).</summary>
    static Rect ScreenRect(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y); }
    static RectTransform Named(string name) => Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == name && r.gameObject.activeInHierarchy);

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        TitleMenu.Dismiss(); await Frames(3);
        var layout = Object.FindFirstObjectByType<MobileControlsLayout>(); var gauges = Object.FindFirstObjectByType<SystemsGauges>();
        var bus = Object.FindFirstObjectByType<BusController>(); var lights = bus ? bus.GetComponent<BusLights>() : null;
        var pm = Object.FindFirstObjectByType<PauseMenu>(); var touchLayout = layout ? layout.GetComponent<HudTouchLayout>() : null;
        if (!layout || !gauges || !bus || !pm || !touchLayout) return "NOT RUN: HUD parts missing";
        bool force0 = layout.forceOnPC, beam0 = lights && lights.HeadlightsOn;
        var sa0 = SafeAreaFitter.Simulated;
        try
        {
            layout.forceOnPC = true; layout.Refresh();
            // 20:9 phone: camera cut-out on the left, gesture bar at the bottom, a little on the right and top
            SafeAreaFitter.Simulated = Rect.MinMaxRect(Screen.width * 0.04f, Screen.height * 0.044f, Screen.width * 0.99f, Screen.height * 0.978f);
            await Frames(6);

            // 01 cluster
            var dash = Object.FindFirstObjectByType<MobileDash>();
            bool oldDashHidden = dash && dash.speedText && !dash.speedText.gameObject.activeInHierarchy;
            string ct = gauges.ClusterText; string want = $"{Mathf.RoundToInt(bus.SpeedKmh)} | {(bus.Reverse ? "R" : (bus.Neutral || bus.Gear == 0) ? "N" : "D" + bus.Gear)}";   // N: selector in neutral (brief 4) or shifting
            Check("01 the cluster shows the live speed and gear and replaces the old dash card", ct.StartsWith(want) && oldDashHidden && gauges.Readout.Contains("AIR"),
                  $"cluster '{ct}', expected '{want}…', old dash hidden {oldDashHidden}, gauges '{gauges.Readout}'");

            // 02 top row: pause only; the moved screens open from the pause menu
            string[] moved = { "GARAGE", "SHIFTS", "SETTINGS" };
            int movedVisible = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Count(b => moved.Contains(b.name) && b.gameObject.activeInHierarchy);
            var ii = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "II" && b.gameObject.activeInHierarchy);
            pm.Toggle(); await Frames(3);
            var labels = pm.GetComponentsInChildren<Button>(true).Select(b => b.name).ToList();
            bool menuHas = new[] { "Vehicles & garage", "Routes & shifts", "Reset to road", "Settings" }.All(labels.Contains);
            var garage = Object.FindFirstObjectByType<BharatBus.Mods.GarageMenu>();
            var pauseCanvas = pm.GetComponentsInChildren<Canvas>(true).First(c => c.name == "PauseCanvas");
            pm.OpenGarage(); await Frames(4);
            bool covered = garage.IsOpen && !pauseCanvas.enabled;
            garage.Close(); await Frames(4);
            bool back = pm.IsOpen && pauseCanvas.enabled && GameManager.I.Paused;
            Check("02 only the pause button stays in the top row; the pause menu opens the garage, routes, settings and reset, and the garage returns to it",
                  movedVisible == 0 && ii && menuHas && covered && back, $"old openers visible {movedVisible}, pause button {(bool)ii}, menu {menuHas}, garage covers {covered}, back {back}");

            pm.RequestReset(); await Frames(3);
            bool asked = pm.Confirming; pm.Toggle(); await Frames(3);   // Esc: closes the dialog only
            Check("03 Reset to road asks first (it counts as a collision); Esc backs out", asked && !pm.Confirming && pm.IsOpen, $"asked {asked}, confirming after Esc {pm.Confirming}");

            pm.Resume(); await Frames(4);
            Check("04 the HUD hides under the pause menu and comes back", HudOn() >= 4 && !GameManager.I.Paused, $"HUD canvases {HudOn()}");

            // 05 safe area and overlaps (screen pixels)
            var sa = SafeAreaFitter.Simulated.Value;
            var panels = new[] { "Cluster", "ManeuverCard", "PassengerCard", "NavMap", "RouteInfo" }.Select(n => (n, r: Named(n))).Where(p => p.r).ToList();
            var touch = Named("Touch");
            var controls = touch ? touch.GetComponentsInChildren<RectTransform>(false).Where(r => r.parent && (r.parent == touch || r.parent.name == "Arrows") && (r.GetComponent<Selectable>() || r.GetComponent<MobileButton>() || r.GetComponent<SteeringWheelUI>())).Select(r => (n: r.name, r: r)).ToList() : new List<(string n, RectTransform r)>();
            var face = ii ? ii.transform.Find("Face") as RectTransform : null;
            var cvb = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "CleanView" && b.gameObject.activeInHierarchy);
            var cface = cvb ? cvb.transform.Find("Face") as RectTransform : null;
            var all = panels.Select(p => (n: p.n, r: p.r)).Concat(controls).ToList(); if (face) all.Add((n: "Pause", r: face)); if (cface) all.Add((n: "CleanView", r: cface));
            var outside = all.Where(p => { var s = ScreenRect(p.r); return s.xMin < sa.xMin - 1 || s.yMin < sa.yMin - 1 || s.xMax > sa.xMax + 1 || s.yMax > sa.yMax + 1; }).Select(p => p.n).ToList();
            var overlaps = new List<string>();
            for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++)
                if (ScreenRect(all[i].r).Overlaps(ScreenRect(all[j].r))) overlaps.Add($"{all[i].n}×{all[j].n}");
            Check("05 every HUD panel and control is inside the safe area, with no overlaps (touch on, 20:9 cut-out)", outside.Count == 0 && overlaps.Count == 0 && controls.Count >= 11,
                  $"{all.Count} items ({controls.Count} controls); outside: {(outside.Count == 0 ? "none" : string.Join(", ", outside))}; overlaps: {(overlaps.Count == 0 ? "none" : string.Join(", ", overlaps))}");

            // 06 touch targets, in reference units (the canvas scaler's 1080-high space)
            var small = all.Where(p => p.r == face || p.r == cface || controls.Contains(p)).Where(p => Mathf.Min(p.r.rect.width, p.r.rect.height) < UiTheme.Current.touch - 0.5f).Select(p => $"{p.n} {p.r.rect.width:0}×{p.r.rect.height:0}").ToList();
            Check("06 every touch target is at least 88 units", small.Count == 0, small.Count == 0 ? $"{controls.Count + 1} targets" : string.Join(", ", small));
            var gone = HudTouchLayout.Removed.Where(n => touch && touch.Find(n) && touch.Find(n).gameObject.activeSelf).ToList();
            Check("07 reset, graphics and steering mode left the HUD (pause menu / settings have them)", gone.Count == 0, gone.Count == 0 ? "hidden" : string.Join(", ", gone));

            // 08 state lamps
            if (lights)
            {
                lights.SetHeadlights(true); await Frames(2); await Task.Delay(250); await Frames(2);
                bool on = gauges.ClusterText.Contains("LIGHTS") && touchLayout.LitNames.Contains("Lights");
                lights.SetHeadlights(false); await Frames(2); await Task.Delay(250); await Frames(2);
                bool off = !gauges.ClusterText.Contains("LIGHTS") && !touchLayout.LitNames.Contains("Lights");
                Check("08 the headlight lamp and the LIGHTS button follow the real headlights", on && off, $"on {on}, off {off}");
            }
            else Check("08 the headlight lamp and the LIGHTS button follow the real headlights", false, "no BusLights");

            // 09 (brief 4) clean view: the HUD button hides the information panels; pause and touch controls stay; again restores
            var cv = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "CleanView" && b.gameObject.activeInHierarchy);
            float Alpha(string n) { var rt = Named(n); var g = rt ? rt.GetComponent<CanvasGroup>() : null; return rt ? (g ? g.alpha : 1f) : -1f; }
            cv?.onClick.Invoke(); await Frames(2);
            bool hidden = BharatBus.UI.HudPanels.Hidden && Alpha("Cluster") == 0f && Alpha("PassengerCard") == 0f && Alpha("NavMap") <= 0f;
            bool kept = ii && ii.gameObject.activeInHierarchy && touch && touch.gameObject.activeInHierarchy;
            cv?.onClick.Invoke(); await Frames(2);
            bool restored = !BharatBus.UI.HudPanels.Hidden && Alpha("Cluster") == 1f && Alpha("PassengerCard") == 1f;
            Check("09 the clean-view button hides the information panels (pause and touch controls stay) and brings them back", cv && hidden && kept && restored,
                  $"button {(bool)cv}, hidden {hidden}, controls kept {kept}, restored {restored}");
        }
        finally
        {
            BharatBus.UI.HudPanels.Set(false);
            if (pm.Confirming) pm.Toggle();
            if (pm.IsOpen) pm.Resume();
            if (lights) lights.SetHeadlights(beam0);
            SafeAreaFitter.Simulated = sa0; layout.forceOnPC = force0; layout.Refresh();
        }
        return $"HUD tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
