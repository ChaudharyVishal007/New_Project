// P5-04 evidence: opens the garage on one vehicle so its details (engine and gearbox line) can be captured (PLAY MODE).
//   unity command script run --file Tools/Graphics/PowertrainCapture.cs --entry PowertrainCapture.Show --args '["Hill Midi"]'
//   unity command capture game_view --output-path production/qa/evidence/<dir>/garage_midi.png
//   unity command script run --file Tools/Graphics/PowertrainCapture.cs --entry PowertrainCapture.Restore
// Picking a row can switch the vehicle, so the Editor's real save is kept in Temp/ between the steps and restored. Editor only.
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;
using UnityEngine.UI;

public static class PowertrainCapture
{
    const string Key = "bharatbus_save_v1", Snap = "Temp/powertrain_capture_save.txt";

    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    public static async Task<string> Show(string label)
    {
        if (!Application.isPlaying) return "needs Play Mode";
        SaveData.Save(); if (!File.Exists(Snap)) File.WriteAllText(Snap, PlayerPrefs.GetString(Key, ""));
        var garage = Object.FindFirstObjectByType<GarageMenu>(); garage.Open(); await Frames(3);
        var row = garage.GetComponentsInChildren<Button>(true).FirstOrDefault(b => (b.GetComponentInChildren<Text>()?.text ?? "").Contains(label));
        if (!row) return $"no garage row '{label}'";
        row.onClick.Invoke(); await Frames(3);
        return garage.GetComponentsInChildren<Text>(true).Select(t => t.text).FirstOrDefault(t => t.StartsWith("<b>")) ?? "";
    }

    public static async Task<string> Restore()
    {
        var garage = Object.FindFirstObjectByType<GarageMenu>(); if (garage) garage.Close();
        if (!File.Exists(Snap)) return "no snapshot";
        PlayerPrefs.SetString(Key, File.ReadAllText(Snap)); PlayerPrefs.Save(); SaveData.Load(); File.Delete(Snap);
        if (VehicleHost.I && VehicleHost.I.ActiveId != SaveData.Current.selectedVehicleId) VehicleHost.I.Select(SaveData.Current.selectedVehicleId);
        await Frames(2);
        return $"save restored; vehicle {VehicleHost.I?.ActiveId}";
    }
}
