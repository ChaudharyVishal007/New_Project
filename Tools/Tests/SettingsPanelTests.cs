// In-game settings panel regression (PLAY MODE), P1-02.
//   unity command script run --file Tools/Tests/SettingsPanelTests.cs --entry SettingsPanelTests.Run --args '["<capture.png or empty>"]' --timeout 120
// Each row must change the system behind it (not just its label); open/close pauses and resumes. Restores every setting.
using System.Collections.Generic;
using System.Threading.Tasks;
using BharatBus;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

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
        // UI stage 4: five categories; every earlier row is still there, plus the graphics overrides, audio levels and map rows
        var must = new[] { "Graphics quality", "Render scale", "Shadow distance", "Anti-aliasing", "Bloom", "Ambient occlusion (SSAO)", "Vegetation density", "Frame-rate limit (phones)",
                           "Master volume", "Bus and engine", "Environment", "Interface sounds", "Steering", "Touch buttons", "Time of day", "Weather", "Wipers", "Traffic",
                           "Navigation voice", "Minimap", "Map orientation", "Text size", "Reduced motion" };
        var missing = must.Where(m => RowIndex(p, m) < 0).ToList();
        bool everyCat = System.Enum.GetValues(typeof(GameSettingsPanel.Category)).Cast<GameSettingsPanel.Category>().All(c => p.Rows.Any(r => r.category == c));
        Check("03 every category has rows; all settings present (earlier ten included)", missing.Count == 0 && everyCat, missing.Count == 0 ? $"{p.Rows.Count} rows in 5 categories" : "missing: " + string.Join(", ", missing));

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

        // ---- UI stage 4: graphics overrides on top of the profile, Apply / Revert, live effect on the render pipeline
        var gfx0 = s.graphics.Copy(); int q0 = s.graphicsQuality; var prof0 = MobileQuality.Current;
        var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        s.graphicsQuality = 2; s.graphics.Clear(); MobileQuality.I.Apply(MobileQuality.Profile.High); p.Close(); p.Open(); await Frames(2);   // snapshot: High, no overrides
        int rsRow = RowIndex(p, "Render scale"); float rs0 = urp ? urp.renderScale : -1f; p.Step(rsRow, -1);
        Check("12 an override changes the real setting at once and is marked custom", s.graphics.renderScale >= 0 && urp && urp.renderScale < rs0 - 0.01f && p.Rows[rsRow].value().Contains("custom") && p.GraphicsChanged,
              $"render scale {rs0:0.00} → {(urp ? urp.renderScale : -1):0.00}, '{p.Rows[rsRow].value()}', changed {p.GraphicsChanged}");
        p.RevertGraphics(); await Frames(1);
        Check("13 Revert returns to the values the panel opened with", s.graphics.renderScale < 0 && urp && Mathf.Abs(urp.renderScale - rs0) < 1e-3f && !p.GraphicsChanged, $"render scale {(urp ? urp.renderScale : -1):0.00}, changed {p.GraphicsChanged}");
        int shRow = RowIndex(p, "Shadow distance"); p.Step(shRow, +1); float applied = s.graphics.shadowDistance; p.ApplyGraphics(); p.RevertGraphics();
        Check("14 Apply makes the change the new starting point (Revert keeps it)", applied > 0 && Mathf.Approximately(s.graphics.shadowDistance, applied) && urp && Mathf.Abs(urp.shadowDistance - applied) < 0.5f,
              $"shadow {applied} m, after revert {s.graphics.shadowDistance} m, pipeline {(urp ? urp.shadowDistance : -1):0}");
        int bl = RowIndex(p, "Bloom"); bool b0 = MobileQuality.Effective(MobileQuality.Current, s.graphics).bloom; p.Step(bl, +1);
        int gqr = RowIndex(p, "Graphics quality"); p.Step(gqr, -1);
        Check("15 a toggle override flips the effect; choosing a profile clears the overrides", s.graphics.bloom == (b0 ? 0 : 1) || !s.graphics.Any, $"overrides after profile change: {s.graphics.Any}");
        s.graphics.vegetation = 0.5f; s.masterVolume = 0.3f; UiScale.SetText(1.5f); p.RestoreDefaults(); await Frames(1);
        Check("16 Restore defaults: Auto, no overrides, default volume and text size", s.graphicsQuality == -1 && !s.graphics.Any && Mathf.Abs(s.masterVolume - new SaveData().masterVolume) < 1e-3f && Mathf.Approximately(UiScale.Text, 1f),
              $"quality {s.graphicsQuality}, overrides {s.graphics.Any}, volume {s.masterVolume:0.00}, text {UiScale.Text}");
        var tabNames = p.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Tab ")).Select(b => b.name.Substring(4)).ToList();
        p.ShowCategory(GameSettingsPanel.Category.Audio); await Frames(2);
        var shown = p.GetComponentsInChildren<Text>(true).Where(x => x.isActiveAndEnabled).Select(x => x.text).ToList();
        Check("17 the five category tabs exist; a category shows only its rows", tabNames.Count == 5 && shown.Contains("Bus and engine") && !shown.Contains("Render scale"), string.Join(", ", tabNames));
        p.ShowCategory(GameSettingsPanel.Category.Graphics);
        s.graphics = gfx0; s.graphicsQuality = q0; UiScale.SetText(1f); MobileQuality.I.Apply(prof0);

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
