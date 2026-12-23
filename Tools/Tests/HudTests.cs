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
            var switches = touchLayout.Switches; var roots = new[] { touch, switches }.Where(r => r).ToArray();
            var controls = touch ? roots.SelectMany(g => g.GetComponentsInChildren<RectTransform>(false)).Where(r => r.parent && (r.parent == touch || r.parent == switches || r.parent.name == "Column" || r.parent.name == "Arrows") && (r.GetComponent<Selectable>() || r.GetComponent<MobileButton>() || r.GetComponent<SteeringWheelUI>())).Select(r => (n: r.name, r: r)).ToList() : new List<(string n, RectTransform r)>();
            var face = ii ? ii.transform.Find("Face") as RectTransform : null;
            var cvb = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "CleanView" && b.gameObject.activeInHierarchy);
            var cface = cvb ? cvb.transform.Find("Face") as RectTransform : null;
            var all = panels.Select(p => (n: p.n, r: p.r)).Concat(controls).ToList(); if (face) all.Add((n: "Pause", r: face)); if (cface) all.Add((n: "CleanView", r: cface)); var gearHud = Object.FindFirstObjectByType<GearSelectorHud>(); if (gearHud) all.Add((n: "GearLever", r: gearHud.Gate));
            var outside = all.Where(p => { var s = ScreenRect(p.r); return s.xMin < sa.xMin - 1 || s.yMin < sa.yMin - 1 || s.xMax > sa.xMax + 1 || s.yMax > sa.yMax + 1; }).Select(p => p.n).ToList();
            var overlaps = new List<string>();
            for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++)
                if (!(all[i].n == "SteeringWheel" && all[j].n == "Horn") && !(all[j].n == "SteeringWheel" && all[i].n == "Horn") && ScreenRect(all[i].r).Overlaps(ScreenRect(all[j].r))) overlaps.Add($"{all[i].n}×{all[j].n}");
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

            // 10 the tray: its switches with names, all pressable targets inside the safe area, clear of the wheel; it closes again
            bool closed0 = !touchLayout.TrayOpen; touchLayout.ToggleTray(); await Frames(3); var trayRt = Named("Tray");
            var inTray = trayRt ? trayRt.GetComponentsInChildren<Image>().Where(i => i.transform.parent == trayRt && i.raycastTarget && (i.GetComponent<Button>() || i.GetComponent<MobileButton>())).Select(i => i.name).ToList() : new List<string>();
            var wheelRt = Named("SteeringWheel"); bool clear = trayRt && ScreenRect(trayRt).xMin >= sa.xMin && !(wheelRt && ScreenRect(trayRt).Overlaps(ScreenRect(wheelRt)));
            touchLayout.ToggleTray(); await Frames(2);
            Check("10 the four-dot button opens a tray with the rarely used switches and closes it", closed0 && inTray.Count == (HudZones.Wide ? 4 : 5) && clear && !touchLayout.TrayOpen, $"{string.Join(", ", inTray)}; clear {clear}, closed again {!touchLayout.TrayOpen}");

            // 11 doors: the button shows while the bus stands and goes away when it drives
            var doorB = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(b => b.name == "Door"); await Task.Delay(300); await Frames(3); bool standing = doorB.gameObject.activeInHierarchy;
            var body = bus.GetComponent<Rigidbody>(); var p0 = body.position; var q0 = body.rotation; body.linearVelocity = bus.transform.forward * 6f; await Task.Delay(400); await Frames(3); bool driving = doorB.gameObject.activeInHierarchy; float v = bus.SpeedKmh;
            body.linearVelocity = body.angularVelocity = Vector3.zero; body.position = p0; body.rotation = q0; await Task.Delay(400); await Frames(3);
            Check("11 the doors button shows at a standstill and hides while driving", standing && !driving && doorB.gameObject.activeInHierarchy, $"standing {standing}, at {v:0} km/h {driving}, standing again {doorB.gameObject.activeInHierarchy}");

            // 14 no mistaken presses: the pedals stand apart from every other control and from each other; the map is not among the right-hand controls
            float Gap(RectTransform x, RectTransform y) { var p = ScreenRect(x); var q = ScreenRect(y); float dx = Mathf.Max(0, Mathf.Max(p.xMin - q.xMax, q.xMin - p.xMax)), dy = Mathf.Max(0, Mathf.Max(p.yMin - q.yMax, q.yMin - p.yMax)); return Mathf.Sqrt(dx * dx + dy * dy) * 1080f / Screen.height; }
            var brakeRt = Named("Brake"); var accRt = Named("Accelerator"); var near = new List<string>(); float least = 9999f; string who = "";
            foreach (var c in all.Where(p => p.r && p.r != brakeRt && p.r != accRt)) foreach (var ped in new[] { brakeRt, accRt }) { float g = Gap(c.r, ped); if (g < least) { least = g; who = $"{c.n}-{ped.name}"; } if (g < 60f) near.Add($"{c.n}-{ped.name} {g:0}"); }
            float between = Gap(brakeRt, accRt); bool mapLeft = !Named("NavMap") || !gearHud || Gap(Named("NavMap"), gearHud.Gate) >= 60f;
            Check("14 every control is at least 60 units from the pedals, the pedals 36 from each other, the map 60 from the gear lever", near.Count == 0 && between >= 36f && mapLeft, $"nearest {who} {least:0}; between pedals {between:0}; map clear {mapLeft}; too near: {(near.Count == 0 ? "none" : string.Join(", ", near))}");

            // 13 a tablet shape (4:3), 15 the largest text and button size: the same panels and controls, nothing outside, nothing covered
            List<string> Faults(Rect area, out int count)
            {
                var now = all.Where(p => p.r && p.r.gameObject.activeInHierarchy).ToList(); if (doorB.gameObject.activeInHierarchy && !now.Any(p => p.n == "Door")) now.Add((n: "Door", r: (RectTransform)doorB.transform)); count = now.Count;
                var bad = now.Where(p => { var s = ScreenRect(p.r); return s.xMin < area.xMin - 1 || s.xMax > area.xMax + 1 || s.yMin < area.yMin - 1 || s.yMax > area.yMax + 1; }).Select(p => p.n + " outside").ToList();
                for (int i = 0; i < now.Count; i++) for (int j = i + 1; j < now.Count; j++)
                { var hub = new[] { now[i].n, now[j].n }; if (!(hub.Contains("SteeringWheel") && hub.Contains("Horn")) && ScreenRect(now[i].r).Overlaps(ScreenRect(now[j].r))) bad.Add($"{now[i].n}×{now[j].n}"); }
                return bad;
            }
            var wide = SafeAreaFitter.Simulated; float w43 = Screen.height * 4f / 3f; var tab = new Rect((Screen.width - w43) / 2f, 0, w43, Screen.height); SafeAreaFitter.Simulated = tab; await Task.Delay(500); await Frames(4);
            var bad43 = Faults(tab, out int n43); SafeAreaFitter.Simulated = wide; await Task.Delay(300); await Frames(3);
            Check("13 on a tablet shape (4:3) nothing is outside the screen or covered either", n43 >= 17 && bad43.Count == 0, $"{n43} items; {(bad43.Count == 0 ? "none" : string.Join(", ", bad43))}");
            float text0 = UiScale.Text, touch0 = UiScale.Touch; List<string> badBig; int nBig;
            try { UiScale.SetText(1.5f); UiScale.SetTouch(1.5f); await Task.Delay(600); await Frames(4); badBig = Faults(sa, out nBig); } finally { UiScale.SetText(text0); UiScale.SetTouch(touch0); }
            await Task.Delay(500); await Frames(4);
            Check("15 with the largest text and buttons nothing is outside the screen or covered either", nBig >= 17 && badBig.Count == 0, $"{nBig} items; {(badBig.Count == 0 ? "none" : string.Join(", ", badBig))}");

            // 12 every picture of the button set exists, and without touch controls the switches stay while wheel and pedals go
            layout.forceOnPC = false; layout.Refresh(); await Task.Delay(200); await Frames(3);
            var park = Named("Handbrake"); bool pcOk = Application.isMobilePlatform || (park && park.gameObject.activeInHierarchy && !touch.gameObject.activeInHierarchy);
            bool art = new[] { "body", "light", "left", "right", "door", "lights", "high", "fog", "park", "camera", "more", "close", "hazard", "wiper", "engine", "airhorn", "horn", "pause", "eye", "people", "fuel", "temp", "airgauge", "brake", "accelerator", "wheel" }.All(n => HudSprites.Get(n));
            Check("12 the button pictures load; on a computer the switches stay and the wheel and pedals are hidden", pcOk && art, $"switches {pcOk}, pictures {art}");
            layout.forceOnPC = true; layout.Refresh();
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
