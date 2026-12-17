// P5-03 evidence: opens the garage SERVICE panel for a worn HRTC bus (PLAY MODE). Two steps around a game_view capture:
//   unity command script run --file Tools/Graphics/ServiceCapture.cs --entry ServiceCapture.Show
//   unity command capture game_view --output-path production/qa/evidence/<dir>/service_panel.png
//   unity command script run --file Tools/Graphics/ServiceCapture.cs --entry ServiceCapture.Restore
// The Editor's real save is kept in Temp/ between the steps and restored. Editor only.
using System.IO;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;

public static class ServiceCapture
{
    const string Key = "bharatbus_save_v1", Snap = "Temp/service_capture_save.txt";

    public static async Task<string> Show()
    {
        if (!Application.isPlaying) return "needs Play Mode";
        SaveData.Save(); if (!File.Exists(Snap)) File.WriteAllText(Snap, PlayerPrefs.GetString(Key, ""));
        var host = VehicleHost.I; var cond = host.GetComponent<BusCondition>(); var c = cond.Current;
        c.brakes = 24f; c.tyres = 58f; c.engine = 81f; c.km = 412.6f; GameManager.I.damage = 18f; c.damage = 18f; cond.Apply();
        var garage = Object.FindFirstObjectByType<GarageMenu>(); garage.Open();
        for (int i = 0; i < 3; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); }
        garage.OpenService();
        for (int i = 0; i < 3; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); }
        return garage.ServiceText;
    }

    public static string Restore()
    {
        var garage = Object.FindFirstObjectByType<GarageMenu>(); if (garage) garage.Close();
        if (!File.Exists(Snap)) return "no snapshot";
        PlayerPrefs.SetString(Key, File.ReadAllText(Snap)); PlayerPrefs.Save(); SaveData.Load(); File.Delete(Snap);
        var c = VehicleHost.I.GetComponent<BusCondition>().Current;
        return $"save restored; HRTC record brakes {c.brakes:0} tyres {c.tyres:0} engine {c.engine:0} damage {c.damage:0}";
    }
}
