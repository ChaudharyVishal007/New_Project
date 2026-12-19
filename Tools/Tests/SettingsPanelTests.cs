// In-game settings panel regression (PLAY MODE), P1-02.
//   unity command script run --file Tools/Tests/SettingsPanelTests.cs --entry SettingsPanelTests.Run --args '["<capture.png or empty>"]' --timeout 120
// Each row must change the system behind it (not just its label); open/close pauses and resumes. Restores every setting.
using System.Collections.Generic;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class SettingsPanelTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static int RowIndex(GameSettingsPanel p, string label) { for (int i = 0; i < p.Rows.Count; i++) if (p.Rows[i].label == label) return i; return -1; }

    public static async Task<string> Run(string capturePath)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode (the editor is in Edit Mode)";
        lines.Clear(); pass = fail = 0;
        var p = Object.FindFirstObjectByType<GameSettingsPanel>(); var dnw = DayNightWeather.I; var s = SaveData.Current;
        Check("01 settings panel in the scene", p, p ? "ok" : "missing");
        if (!p) return Summary();
        await Frames(5);
        var saved = (q: s.graphicsQuality, v: s.navVoice, vol: s.masterVolume, st: s.steeringMode, prof: MobileQuality.Current, hour: dnw ? dnw.hour : 9f, w: dnw ? dnw.weather : DayNightWeather.Weather.Clear);

        bool paused0 = GameManager.I && GameManager.I.Paused;
        p.Open(); await Frames(2);
        Check("02 open shows the panel and pauses", p.IsOpen && GameManager.I.Paused, $"open {p.IsOpen}, paused {GameManager.I.Paused}");
        Check("03 ten rows (P1-05 Wipers, P2-02 Traffic, P6-05 Text size, Touch buttons)", p.Rows.Count == 10, string.Join(", ", System.Linq.Enumerable.Select(p.Rows, r => r.label + "=" + r.value())));

        int gq = RowIndex(p, "Graphics quality");
        s.graphicsQuality = 0; MobileQuality.I.Apply(MobileQuality.Profile.Low);
        p.Step(gq, +1);
        Check("04 graphics row applies the profile", s.graphicsQuality == 1 && MobileQuality.Current == MobileQuality.Profile.Medium, $"saved {s.graphicsQuality}, current {MobileQuality.Current}");
        s.graphicsQuality = 3; p.Step(gq, +1);
        Check("05 graphics wraps Ultra → Auto", s.graphicsQuality == -1 && MobileQuality.Current == MobileQuality.AutoProfile(), $"saved {s.graphicsQuality}, current {MobileQuality.Current}");

        if (dnw)
        {
            int t = RowIndex(p, "Time of day"); string before = p.Rows[t].value();
            p.Step(t, +1);
            var tt = GameSettingsPanel.Times[System.Array.FindIndex(GameSettingsPanel.Times, x => x.name == p.Rows[t].value())];
            Check("06 time row sets DayNightWeather.hour", Mathf.Abs(dnw.hour - tt.hour) < 0.01f && p.Rows[t].value() != before, $"{before} → {p.Rows[t].value()}, hour {dnw.hour:0.0}");
            int w = RowIndex(p, "Weather"); var w0 = dnw.weather; p.Step(w, +1);
            Check("07 weather row changes weather", dnw.weather != w0, $"{w0} → {dnw.weather}");
        }
        else Check("06/07 time and weather", false, "no DayNightWeather in the scene");

        int nv = RowIndex(p, "Navigation voice"); bool v0 = s.navVoice; p.Step(nv, +1);
        Check("08 navigation voice toggles the saved setting", s.navVoice == !v0, $"{v0} → {s.navVoice}");
        int vol = RowIndex(p, "Master volume"); s.masterVolume = 0.8f; p.Step(vol, -1);
        Check("09 volume steps 10 % and sets the listener", Mathf.Abs(s.masterVolume - 0.7f) < 1e-3f && Mathf.Abs(AudioListener.volume - 0.7f) < 1e-3f, $"saved {s.masterVolume:0.00}, listener {AudioListener.volume:0.00}");
        int st = RowIndex(p, "Steering"); int st0 = s.steeringMode; p.Step(st, +1);
        Check("10 steering row changes the mode", s.steeringMode == (st0 + 1) % 3, $"{st0} → {s.steeringMode}");

        // restore, then capture the panel with the restored values
        s.graphicsQuality = saved.q; MobileQuality.I.Apply(saved.prof); s.navVoice = saved.v; s.masterVolume = saved.vol; AudioListener.volume = saved.vol;
        s.steeringMode = saved.st; MobileControlsLayout.RefreshAll();
        if (dnw) { dnw.SetWeather(saved.w, instantWetness: true); dnw.SetHour(saved.hour); }
        p.Close(); p.Open(); await Frames(3);
        if (!string.IsNullOrEmpty(capturePath)) ScreenCapture.CaptureScreenshot(capturePath);
        await Frames(3);
        p.Close(); await Frames(2);
        Check("11 close hides the panel and resumes", !p.IsOpen && GameManager.I.Paused == paused0, $"open {p.IsOpen}, paused {GameManager.I.Paused}");
        SaveData.Save();
        return Summary();
    }

    static string Summary() => $"Settings panel tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
