// UI stage 2 (PLAY MODE): the redesigned title screen shows real data and keeps the HUD's opener buttons out of the way.
//   unity command script run --file Tools/Tests/TitleScreenTests.cs --entry TitleScreenTests.Run --timeout 300
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.UI;
using UnityEngine;
using UnityEngine.UI;

public static class TitleScreenTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static readonly string[] Openers = { "GARAGE", "SHIFTS", "SETTINGS", "II", "CleanView" };
    static bool AnyOpenerActive() => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Any(b => Openers.Contains(b.name) && b.gameObject.activeInHierarchy);
    static string TextOf(Transform root, string path) { var t = root.Find(path); return t ? t.GetComponent<Text>()?.text : null; }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        var title = TitleMenu.I; if (!title) return "NOT RUN: no TitleMenu";
        bool sup0 = TitleMenu.Suppressed; int money0 = SaveData.Current.money;
        try
        {
            if (title.IsShowing) title.Drive();
            await Frames(2);
            bool openersBefore = AnyOpenerActive();
            TitleMenu.Suppressed = false; title.Show(); await Frames(3);
            Check("01 the in-game opener buttons hide while the title shows", openersBefore && !AnyOpenerActive(), $"before {openersBefore}, during {AnyOpenerActive()}");

            var panel = title.transform.Find("TitleCanvas/TitlePanel");
            var texts = panel.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();
            var plan = ShiftPlan.Current; var route = RoutePath.Main;
            string km = route ? $"{route.Length / 1000f:0.0} km" : "?";
            Check("02 the next-duty card shows the real plan and route", texts.Contains(plan.title) && texts.Any(t => t.StartsWith(km)),
                  $"plan '{plan.title}', route '{texts.FirstOrDefault(t => t.Contains(" km"))}' (expected {km})");
            int lv = CareerModel.LevelFor(SaveData.Current.careerXp);
            Check("03 the driver chip shows the real level", texts.Contains($"Level {lv} · {CareerModel.Title(lv)}"), $"level {lv}");

            var b = panel.GetComponentsInChildren<Button>(true).ToList();
            var primary = b.FirstOrDefault(x => x.name == "CONTINUE");
            Check("04 CONTINUE is the one primary (mint) action and is ≥ 88 tall",
                  primary && ((Image)primary.targetGraphic).color == UiTheme.Current.accent && ((RectTransform)primary.transform).rect.height >= UiTheme.Current.touch
                  && b.Count(x => x.targetGraphic is Image i && i.color == UiTheme.Current.accent) == 1,
                  $"buttons: {string.Join(", ", b.Select(x => x.name))}");

            SaveData.Current.money = -500; title.Drive(); TitleMenu.Suppressed = false; title.Show(); await Frames(2);
            var money = panel.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.text.Contains("XP ·"));
            Check("05 a negative balance shows in the warning colour", money && money.color == UiTheme.Current.danger, $"'{money?.text}'");

            // 07/08 (UI stage 8): the orbit camera keeps the bus in view and holds still with reduced motion
            var cam = Camera.main; var bus = Object.FindFirstObjectByType<BusController>().transform;
            float speed0 = title.orbitDegPerSec; bool rm0 = UiTheme.ReducedMotion;
            int frames = 0, hidden = 0, inside = 0, blocked = 0; float minDist = 99f;
            try
            {
                UiTheme.ReducedMotion = false; title.orbitDegPerSec = 90f;   // one full turn in 4 s
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 4.2f)
                {
                    await Frames(1); frames++;
                    var p = cam.transform.position; var target = bus.position + Vector3.up * 1.5f;
                    if (title.OrbitBlocked) blocked++;
                    if (Physics.CheckSphere(p, 0.2f, ~0, QueryTriggerInteraction.Ignore)) inside++;
                    if (Physics.Linecast(p, target, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(bus)) hidden++;
                    minDist = Mathf.Min(minDist, Vector3.Distance(p, target));
                }
                Check("07 the title orbit keeps the bus in view: the camera pulls in front of poles, roofs and trees", frames > 20 && hidden == 0 && inside == 0,
                      $"{frames} frames over one turn: blocked (pulled in) {blocked}, bus hidden {hidden}, camera inside an object {inside}, closest {minDist:0.0} m");
                UiTheme.ReducedMotion = true; await Frames(2);
                var camA = cam.transform.position; await Frames(20); var camB = cam.transform.position;
                Check("08 with reduced motion the title camera holds still", Vector3.Distance(camA, camB) < 0.01f, $"moved {Vector3.Distance(camA, camB):0.000} m in 20 frames");
            }
            finally { title.orbitDegPerSec = speed0; UiTheme.ReducedMotion = rm0; }

            title.Drive(); await Frames(2);
            Check("06 Drive restores the opener buttons", AnyOpenerActive() && !title.IsShowing, $"openers {AnyOpenerActive()}, title {title.IsShowing}");
        }
        finally
        {
            SaveData.Current.money = money0; TitleMenu.Suppressed = sup0;
            if (title.IsShowing) title.Drive();
        }
        return $"Title screen tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
