// UI stage 5 (PLAY MODE): the routes & shifts screen (ShiftSelectPanel on the UiKit design system).
//   unity command script run --file Tools/Tests/RoutesScreenTests.cs --entry RoutesScreenTests.Run --timeout 300
// Checks the map and profile come from the real route, selection shows the shift's own conditions, reverse shifts read
// in driving order, locked shifts cannot start, START requests the selected shift, and the HUD hides and comes back.
// Choosing is intercepted (OnChosen): nothing is reloaded.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.UI;
using UnityEngine;
using UnityEngine.UI;

public static class RoutesScreenTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static int HudOn() => Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Count(c => c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < 500);

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        TitleMenu.Dismiss(); await Frames(2);
        var p = Object.FindFirstObjectByType<ShiftSelectPanel>(); if (!p) return "NOT RUN: no ShiftSelectPanel";
        var lvl0 = ShiftSelectPanel.LevelSource; int hud0 = HudOn();
        try
        {
            ShiftSelectPanel.LevelSource = () => 1;
            p.Open(); p.SetTab(true); await Frames(3);
            Check("01 opening hides the driving HUD", hud0 > 0 && HudOn() == 0, $"HUD canvases {hud0} → {HudOn()}");

            var lines2 = p.GetComponentsInChildren<UiLine>(true);
            var route = lines2.First(l => l.name == "RouteLine"); var prof = lines2.First(l => l.name == "ProfileLine");
            int dots = p.GetComponentsInChildren<Image>(true).Count(i => i.name == "Stop");
            Check("02 the map is the real route with every stop; the profile is the real elevation", route.Points.Count > 100 && dots == BusStop.All.Count && prof.Points.Count > 50,
                  $"route points {route.Points.Count}, stop dots {dots}/{BusStop.All.Count}, profile points {prof.Points.Count}");
            float firstF = prof.Points.First().y, lastF = prof.Points.Last().y;

            int rain = ShiftPlan.Catalog.FindIndex(x => x.id == "fwd_rain"); p.SetTab(false); p.Select(rain); await Frames(2);
            var texts = p.GetComponentsInChildren<Text>(true).Where(t => t.isActiveAndEnabled).Select(t => t.text).ToList();
            Check("03 selecting shows that shift's own conditions (not starting it)", p.Selected == rain && texts.Contains("Rain") && texts.Contains("Morning") && texts.Contains("Open in free drive"),
                  $"selected {p.Selected}, {string.Join(" / ", texts.Where(t => t == "Rain" || t == "Morning" || t.StartsWith("Open")))}");

            int rev = ShiftPlan.Catalog.FindIndex(x => x.id == "rev_night"); p.Select(rev); await Frames(2);
            float firstR = prof.Points.First().y, lastR = prof.Points.Last().y;
            texts = p.GetComponentsInChildren<Text>(true).Where(t => t.isActiveAndEnabled).Select(t => t.text).ToList();
            Check("04 a reverse shift reads in driving order: climb, profile rising, start marked at Kangra",
                  firstF > lastF && firstR < lastR && texts.Any(t => t.StartsWith("Climb")) && texts.Any(t => t.StartsWith("Start · Kangra")),
                  $"forward {firstF:0.00}→{lastF:0.00}, reverse {firstR:0.00}→{lastR:0.00}, '{texts.FirstOrDefault(t => t.StartsWith("Climb") || t.StartsWith("Descent"))}'");

            p.SetTab(true); p.Select(rev); await Frames(2);
            var start = p.GetComponentsInChildren<Button>(true).First(b => b.name == "Start");
            ShiftPlan got = null; bool gotCareer = false; p.OnChosen = (pl, c) => { got = pl; gotCareer = c; };
            start.onClick.Invoke();
            Check("05 a locked career shift: START is disabled and says the level; pressing does nothing", !start.interactable && UiKit.LabelOf(start).text.Contains("LEVEL 3") && got == null,
                  $"interactable {start.interactable}, '{UiKit.LabelOf(start).text}', chosen {got?.id ?? "none"}");

            p.SetTab(false); p.Select(rev); await Frames(2); start.onClick.Invoke();
            Check("06 START requests the selected shift in the selected mode", got != null && got.id == "rev_night" && !gotCareer, $"chosen {got?.id}, career {gotCareer}");
            Check("07 the list still reports every shift's state (RowStates)", p.RowStates.Count == ShiftPlan.Catalog.Count && p.RowStates.All(r => !r.Contains("locked")), $"{p.RowStates.Count} rows");

            p.Close(); await Frames(2);
            Check("08 closing restores the HUD", HudOn() == hud0, $"HUD {HudOn()}/{hud0}");
        }
        finally
        {
            p.OnChosen = null; ShiftSelectPanel.LevelSource = lvl0;
            if (p.IsOpen) p.Close();
        }
        return $"Routes screen tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
