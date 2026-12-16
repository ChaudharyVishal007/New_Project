// Screenshot helper for the trip results (P4-04), PLAY MODE. Snapshot the save first, restore it after the captures:
//   script run --file Tools/Graphics/ResultsCapture.cs --entry ResultsCapture.Snapshot
//   script run --file Tools/Graphics/ResultsCapture.cs --entry ResultsCapture.Arrive --args '[140]'   (career XP before the trip)
//   script run --file Tools/Graphics/ResultsCapture.cs --entry ResultsCapture.Restore
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class ResultsCapture
{
    const string Key = "bharatbus_save_v1", BackupKey = "bharatbus_save_v1_backup";
    const string SnapMain = "bharatbus_capture_snapshot", SnapBackup = "bharatbus_capture_snapshot_backup";   // each script run is a new assembly: keep the snapshot in PlayerPrefs

    public static string Snapshot()
    {
        SaveData.Save();
        PlayerPrefs.SetString(SnapMain, PlayerPrefs.GetString(Key, "")); PlayerPrefs.SetString(SnapBackup, PlayerPrefs.GetString(BackupKey, "")); PlayerPrefs.Save();
        return $"snapshot {PlayerPrefs.GetString(SnapMain).Length} chars";
    }

    public static async Task<string> Arrive(int xpBefore)
    {
        if (!PlayerPrefs.HasKey(SnapMain)) return "REFUSED: run Snapshot first (the scored arrival is saved)";
        SaveData.Current.careerXp = xpBefore; SaveData.Current.reputation = 50;
        SaveData.Current.bestScores.Clear(); SaveData.Current.achievements.Clear();
        var bus = Object.FindFirstObjectByType<BusController>(); var arrival = Object.FindFirstObjectByType<RouteArrival>();
        var zone = arrival.GetComponent<BoxCollider>();
        bus.ResetTo(zone.bounds.center + Vector3.up * 0.5f, arrival.transform.rotation);
        float t = Time.time + 6f; while (Time.time < t && TripRecorder.Last == null) await Task.Yield();
        t = Time.time + 2.5f; while (Time.time < t) await Task.Yield();   // the arrival toast fades
        var r = TripRecorder.Last;
        return r == null ? "not scored" : $"score {r.score}, {r.stars} stars, +{r.xp} XP, level {r.levelBefore}->{r.levelAfter}";
    }

    public static string Restore()
    {
        if (!PlayerPrefs.HasKey(SnapMain)) return "no snapshot";
        string main = PlayerPrefs.GetString(SnapMain), backup = PlayerPrefs.GetString(SnapBackup, "");
        PlayerPrefs.SetString(Key, main);
        if (string.IsNullOrEmpty(backup)) PlayerPrefs.DeleteKey(BackupKey); else PlayerPrefs.SetString(BackupKey, backup);
        PlayerPrefs.DeleteKey(SnapMain); PlayerPrefs.DeleteKey(SnapBackup);
        PlayerPrefs.Save(); SaveData.Load();
        return $"restored, career XP {SaveData.Current.careerXp}";
    }
}
