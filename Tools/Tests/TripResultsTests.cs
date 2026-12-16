// Trip results on the trip summary (PLAY MODE), P4-04.
//   unity command script run --file Tools/Tests/TripResultsTests.cs --entry TripResultsTests.Run --timeout 300
// 01–03 a real career arrival (fresh Play session): stars, score, XP, bonus, reputation, level-up banner, XP bar;
// 04–07 the results column for fixed results (free drive, top level, new best, shift multiplier); 08–09 the buttons;
// 10 the level-progress helpers. The Editor's real save is snapshotted first and restored at the end. Editor only.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;
using UnityEngine.UI;

public static class TripResultsTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    const string Key = "bharatbus_save_v1", BackupKey = "bharatbus_save_v1_backup";
    static string Flat(string s) => s.Replace("\n", " / ");

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        SaveData.Save();
        string realMain = PlayerPrefs.GetString(Key, ""), realBackup = PlayerPrefs.GetString(BackupKey, "");
        var plan0 = ShiftPlan.Current; bool career0 = ShiftPlan.CareerMode;
        var panel = Object.FindFirstObjectByType<PassengerPanel>();
        try
        {
            if (!panel) { Check("01 passenger panel in the scene", false, "missing"); return Summary(); }
            // ---- a real career arrival: 140 XP before, so any finished trip (25 XP minimum) reaches level 2
            SaveData.Current.careerXp = 140; SaveData.Current.reputation = 50; SaveData.Current.bestScores.Clear(); SaveData.Current.achievements.Clear();
            ShiftPlan.Current = ShiftPlan.Find("fwd_day"); ShiftPlan.CareerMode = true;
            var bus = Object.FindFirstObjectByType<BusController>(); var arrival = Object.FindFirstObjectByType<RouteArrival>();
            if (arrival.Completed) Check("01 career arrival shows the results", false, "arrival already completed in this Play session: run in a fresh one");
            else
            {
                var zone = arrival.GetComponent<BoxCollider>();
                bus.ResetTo(zone.bounds.center + Vector3.up * 0.5f, arrival.transform.rotation); await Frames(30);
                float ta = Time.time; while (Time.time < ta + 5f && !(panel.SummaryShown && TripRecorder.I && TripRecorder.I.Scored)) await Frames(3);
                await Frames(2);
                var r = TripRecorder.Last; string rt = panel.ResultText;
                Check("01 career arrival shows stars, score and its parts", panel.SummaryShown && r != null && panel.StarsLit == r.stars && rt.Contains($"{r.score} / 100") && rt.Contains("Comfort") && rt.Contains("Speed limits"),
                      r == null ? "not scored" : $"{panel.StarsLit}★ (result {r.stars}): {Flat(rt)}");
                Check("02 career lines: XP, bonus, reputation before → after, level", r != null && rt.Contains($"+{r.xp} XP") && rt.Contains($"₹ {r.bonus:N0}") &&
                      rt.Contains($"{r.repBefore:0} → {r.repAfter:0}") && rt.Contains("2 · Local route"),
                      r == null ? "-" : $"+{r.xp} XP, ₹{r.bonus}, rep {r.repBefore:0}→{r.repAfter:0}");
                Check("03 level-up banner, first score, achievement and XP bar", r != null && r.LevelUp && rt.Contains("LEVEL UP!") && rt.Contains("First score on this shift") &&
                      rt.Contains("First trip") && Mathf.Approximately(panel.XpBarFill, CareerModel.LevelProgress(r.xpTotal)) && panel.XpBarFill > 0f,
                      $"bar {panel.XpBarFill:0.00}: {Flat(rt)}");
            }

            // ---- fixed results through the same display path
            var free = new TripResult { shiftId = "rev_day", score = 64, stars = 3, comfort = 70, safety = 50, service = 75, lawful = 80, career = false };
            panel.ShowResult(free); string ft = panel.ResultText;
            Check("04 free drive: score only, no XP lines or bar", ft.Contains("64 / 100") && ft.Contains("Free drive") && !ft.Contains("XP earned") && panel.XpBarFill < 0f && panel.StarsLit == 3,
                  Flat(ft));
            var top = new TripResult { shiftId = "fwd_day", career = true, score = 92, stars = 5, xp = 92, bonus = 690, repBefore = 80, repAfter = 88, levelBefore = 5, levelAfter = 5, xpTotal = 1300, bestBefore = 95 };
            panel.ShowResult(top); string tt = panel.ResultText;
            Check("05 top level: full bar, no level-up, no new best below the old best", tt.Contains("top level") && Mathf.Approximately(panel.XpBarFill, 1f) && !tt.Contains("LEVEL UP") &&
                  !tt.Contains("New best") && tt.Contains("5 · Expert") && tt.Contains("Trusted") && panel.StarsLit == 5, Flat(tt));
            var best = new TripResult { shiftId = "fwd_night_rain", career = true, score = 85, stars = 4, xp = 122, bonus = 640, repBefore = 60, repAfter = 66, levelBefore = 5, levelAfter = 5, xpTotal = 1200, bestBefore = 70 };
            best.newAchievements.Add("rain"); best.newAchievements.Add("night");
            panel.ShowResult(best); string bt = panel.ResultText;
            Check("06 new best names the old best; achievements by name", bt.Contains("New best on this shift (was 70)") && bt.Contains("Achievements: Rain trip, Night trip"), Flat(bt));
            Check("07 XP shows the shift multiplier (night + rain ×1.44)", bt.Contains("+122 XP (×1.44)"), bt.Split('\n').FirstOrDefault(l => l.Contains("XP (")) ?? Flat(bt));

            // ---- buttons
            if (!panel.SummaryShown) { await Frames(1); }
            var next = panel.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "NextShift");
            var shifts = Object.FindFirstObjectByType<ShiftSelectPanel>();
            next?.onClick.Invoke(); await Frames(2);
            var shiftCanvas = shifts ? shifts.GetComponentInChildren<Canvas>(true) : null;
            var sumCanvas = panel.GetComponentsInChildren<Canvas>(true).FirstOrDefault(c => c.name == "SummaryCanvas");
            Check("08 NEXT SHIFT opens the SHIFTS panel above the summary", next && shifts && shifts.IsOpen && panel.SummaryShown && shiftCanvas.sortingOrder > sumCanvas.sortingOrder,
                  $"open {shifts?.IsOpen}, summary {panel.SummaryShown}, orders {shiftCanvas?.sortingOrder} > {sumCanvas?.sortingOrder}");
            shifts?.Close(); await Frames(2);
            var cont = panel.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Continue");
            cont?.onClick.Invoke(); await Frames(2);
            Check("09 closing SHIFTS returns to the summary; Continue closes it, unpaused", cont && !panel.SummaryShown && !GameManager.I.Paused, $"summary {panel.SummaryShown}, paused {GameManager.I.Paused}");

            // ---- helpers
            var sv = new SaveData(); var a1 = TripRecorder.Apply(new TripFacts { comfortAvg = 80, stopsServed = 12, stopsTotal = 12 }, ShiftPlan.Find("fwd_day"), true, sv);
            var a2 = TripRecorder.Apply(new TripFacts { comfortAvg = 90, stopsServed = 12, stopsTotal = 12 }, ShiftPlan.Find("fwd_day"), true, sv);
            Check("10 level progress, XP to next, best-before recorded", Mathf.Approximately(CareerModel.LevelProgress(275), 0.5f) && CareerModel.XpToNext(275) == 125 &&
                  CareerModel.XpToNext(1200) == 0 && a1.bestBefore == -1 && a2.bestBefore == a1.score && a2.NewBest,
                  $"progress(275) {CareerModel.LevelProgress(275)}, next {CareerModel.XpToNext(275)}, best before {a1.bestBefore} then {a2.bestBefore}");
        }
        finally
        {
            PlayerPrefs.SetString(Key, realMain);
            if (string.IsNullOrEmpty(realBackup)) PlayerPrefs.DeleteKey(BackupKey); else PlayerPrefs.SetString(BackupKey, realBackup);
            PlayerPrefs.Save(); SaveData.Load();
            ShiftPlan.Current = plan0; ShiftPlan.CareerMode = career0;
        }
        return Summary();
    }

    static string Summary() => $"Trip results tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
