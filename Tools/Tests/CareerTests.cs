// Career progress: formulas, save compatibility and recovery, a real arrival (PLAY MODE), P4-03.
//   unity command script run --file Tools/Tests/CareerTests.cs --entry CareerTests.Run --timeout 300
// 01–07 check design/gdd/career.md §4 with fixed inputs; 08–13 the save (old saves, damaged save → backup, ranges);
// 14–15 live: a career arrival adds XP, bonus and reputation; the SHIFTS panel unlocks by saved level.
// The Editor's real save is snapshotted first and restored at the end. Editor only.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class CareerTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }
    const string Key = "bharatbus_save_v1", BackupKey = "bharatbus_save_v1_backup";

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        SaveData.Save();   // make the real save current before snapshotting it
        string realMain = PlayerPrefs.GetString(Key, ""), realBackup = PlayerPrefs.GetString(BackupKey, "");
        var plan0 = ShiftPlan.Current; bool career0 = ShiftPlan.CareerMode;
        var day = ShiftPlan.Find("fwd_day");
        try
        {
            // ---- formulas (fixed inputs)
            var f = new TripFacts { comfortAvg = 80f, collisions = 1, stopsServed = 9, stopsTotal = 12, speedingSeconds = 5f };
            int s = CareerModel.Score(f);   // 0.35·80 + 0.30·75 + 0.25·75 + 0.10·90 = 78.25
            Check("01 trip score follows the formula", s == 78 && CareerModel.Stars(s) == 4, $"score {s} (expected 78), stars {CareerModel.Stars(s)}");
            Check("02 star thresholds", CareerModel.Stars(39) == 1 && CareerModel.Stars(40) == 2 && CareerModel.Stars(89) == 4 && CareerModel.Stars(90) == 5,
                  $"39→{CareerModel.Stars(39)} 40→{CareerModel.Stars(40)} 89→{CareerModel.Stars(89)} 90→{CareerModel.Stars(90)}");
            int xDay = CareerModel.Xp(85, day), xRainNight = CareerModel.Xp(85, ShiftPlan.Find("fwd_night_rain")),
                xCap = CareerModel.Xp(85, new ShiftPlan { weather = DayNightWeather.Weather.Mist, hour = 22f, peakCrowds = true }), xMin = CareerModel.Xp(10, day);
            Check("03 XP: multipliers, cap 1.6, minimum 25", xDay == 85 && xRainNight == 122 && xCap == 136 && xMin == 25,
                  $"day {xDay}, night rain {xRainNight}, capped {xCap}, poor {xMin}");
            Check("04 level thresholds 150 / 400 / 750 / 1150", CareerModel.LevelFor(0) == 1 && CareerModel.LevelFor(149) == 1 && CareerModel.LevelFor(150) == 2 &&
                  CareerModel.LevelFor(1149) == 4 && CareerModel.LevelFor(1150) == 5 && CareerModel.LevelFor(9999) == 5, "0,149→1 · 150→2 · 1149→4 · 1150,9999→5");
            Check("05 completion bonus", CareerModel.Bonus(85, 1) == 425 && CareerModel.Bonus(85, 5) == 640, $"L1 ₹{CareerModel.Bonus(85, 1)}, L5 ₹{CareerModel.Bonus(85, 5)}");
            Check("06 reputation moves around 60 and stays in 0..100", CareerModel.Reputation(50, 100) == 60 && CareerModel.Reputation(50, 20) == 40 && CareerModel.Reputation(95, 100) == 100,
                  $"{CareerModel.Reputation(50, 100)}, {CareerModel.Reputation(50, 20)}, {CareerModel.Reputation(95, 100)}");
            // pacing: score 85 every trip, driving the unlocked shifts in turn
            var sim = new SaveData(); int trips = 0, minXp = int.MaxValue;
            while (CareerModel.LevelFor(sim.careerXp) < 5 && trips < 40)
            {
                var open = ShiftPlan.Catalog.Where(p => p.requiredLevel <= CareerModel.LevelFor(sim.careerXp)).ToList();
                var r = TripRecorder.Apply(new TripFacts { comfortAvg = 57.2f, stopsServed = 12, stopsTotal = 12, speedingSeconds = 0, collisions = 0 }   /* score 85 */, open[trips % open.Count], true, sim);
                minXp = Mathf.Min(minXp, r.xp); trips++;
            }
            int poor = TripRecorder.Apply(new TripFacts { comfortAvg = 0, collisions = 9, stopsServed = 0, stopsTotal = 12, speedingSeconds = 999 }, day, true, new SaveData()).xp;
            Check("07 pacing: level 5 in about 12 good trips, a bad trip still earns 25 XP", trips >= 10 && trips <= 14 && poor == 25, $"{trips} trips at score 85 (all unlocked shifts in turn), bad trip {poor} XP");

            // ---- applying a trip to the save
            var sv = new SaveData();
            var t1 = TripRecorder.Apply(f, day, true, sv);
            var t2 = TripRecorder.Apply(new TripFacts { comfortAvg = 50, collisions = 2, stopsServed = 3, stopsTotal = 12, speedingSeconds = 20 }, day, true, sv);
            Check("08 career trip updates XP, reputation, trips, best score, achievements", sv.careerXp == t1.xp + t2.xp && sv.tripsCompleted == 2 &&
                  sv.bestScores.Count == 1 && sv.bestScores[0].score == 78 && sv.achievements.Contains("first_trip") && t2.newAchievements.Count == 0 &&
                  Mathf.Approximately(sv.reputation, CareerModel.Reputation(CareerModel.Reputation(50, t1.score), t2.score)),
                  $"xp {sv.careerXp}, rep {sv.reputation:0.0}, trips {sv.tripsCompleted}, best {sv.bestScores[0].score}, achievements [{string.Join(",", sv.achievements)}]");
            var fd = new SaveData(); var tf = TripRecorder.Apply(f, day, false, fd);
            Check("09 free drive scores but changes no career value", tf.score == 78 && fd.careerXp == 0 && fd.reputation == 50 && fd.tripsCompleted == 0 && fd.achievements.Count == 0 && tf.bonus == 0,
                  $"score {tf.score}, xp {fd.careerXp}, rep {fd.reputation}, bonus {tf.bonus}");

            // ---- the real save path (PlayerPrefs); restored in finally
            PlayerPrefs.SetString(Key, "{\"money\":1234,\"selectedVehicleId\":\"hrtc_himsuta\",\"graphicsQuality\":2,\"kmhUnits\":true}");
            PlayerPrefs.DeleteKey(BackupKey);
            SaveData.Load(); var old = SaveData.Current;
            Check("10 a save from before the career loads with career defaults and keeps its data", !SaveData.LoadedFromBackup && old.money == 1234 && old.graphicsQuality == 2 &&
                  old.careerXp == 0 && old.reputation == 50f && old.bestScores != null && old.achievements != null,
                  $"money {old.money}, quality {old.graphicsQuality}, xp {old.careerXp}, rep {old.reputation}");
            SaveData.Save();   // writes the new format; the old one becomes the backup
            string firstSave = PlayerPrefs.GetString(Key, "");
            SaveData.Current.money = 999; SaveData.Save();
            Check("11 saving keeps the previous save as a backup", PlayerPrefs.GetString(BackupKey, "") == firstSave && PlayerPrefs.GetString(Key, "").Contains("\"money\":999"),
                  $"backup has money 1234: {PlayerPrefs.GetString(BackupKey, "").Contains("\"money\":1234")}");
            PlayerPrefs.SetString(Key, "{\"money\":99,\"careerXp\":");   // damaged (cut off)
            SaveData.Load();
            Check("12 a damaged save falls back to the backup", SaveData.LoadedFromBackup && SaveData.Current.money == 1234, $"from backup {SaveData.LoadedFromBackup}, money {SaveData.Current.money}");
            PlayerPrefs.SetString(Key, "{\"careerXp\":-50,\"reputation\":500,\"bestScores\":null}");
            SaveData.Load();
            Check("13 out-of-range values are clamped on load", SaveData.Current.careerXp == 0 && SaveData.Current.reputation == 100f && SaveData.Current.bestScores != null,
                  $"xp {SaveData.Current.careerXp}, rep {SaveData.Current.reputation}");

            // ---- live: a career arrival (fresh career on the real save object)
            SaveData.Current.careerXp = 0; SaveData.Current.reputation = 50; SaveData.Current.tripsCompleted = 0; SaveData.Current.money = 1000;
            SaveData.Current.bestScores.Clear(); SaveData.Current.achievements.Clear();
            ShiftPlan.Current = day; ShiftPlan.CareerMode = true;
            var rec = TripRecorder.I; var bus = Object.FindFirstObjectByType<BusController>(); var arrival = Object.FindFirstObjectByType<RouteArrival>();
            if (!rec || !arrival) Check("14 career arrival is scored", false, rec ? "no arrival zone" : "no TripRecorder in the scene");
            else
            {
                TripResult got = null; System.Action<TripResult> h = r => got = r; TripRecorder.OnTripScored += h;
                var zone = arrival.GetComponent<BoxCollider>();
                bus.ResetTo(zone.bounds.center + Vector3.up * 0.5f, arrival.transform.rotation); await Frames(30);
                float ta = Time.time; while (Time.time < ta + 5f && got == null) await Frames(3);
                TripRecorder.OnTripScored -= h;
                Check("14 career arrival is scored: XP, bonus and reputation saved", got != null && got.career && SaveData.Current.careerXp == got.xp && got.xp >= 25 &&
                      SaveData.Current.money == 1000 + got.bonus && SaveData.Current.tripsCompleted == 1 && PlayerPrefs.GetString(Key, "").Contains($"\"careerXp\":{got.xp}"),
                      got == null ? "not scored" : $"score {got.score} ({got.stars}★: comfort {got.comfort:0} safety {got.safety:0} service {got.service:0} lawful {got.lawful:0}), +{got.xp} XP, bonus ₹{got.bonus}, rep {got.repBefore:0}→{got.repAfter:0}, money {SaveData.Current.money}");
            }
            var panel = Object.FindFirstObjectByType<ShiftSelectPanel>();
            SaveData.Current.careerXp = 400; panel.Open(); panel.SetTab(true); await Frames(2);
            var rs = panel.RowStates; panel.Close();
            Check("15 SHIFTS panel unlocks by the saved level (400 XP = level 3)", rs.Take(5).All(x => !x.Contains("locked")) && rs.Skip(5).All(x => x.Contains("locked")),
                  string.Join(" / ", rs.Select(x => x.Split('|')[1].Trim())));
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

    static string Summary() => $"Career tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
