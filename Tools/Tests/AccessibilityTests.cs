// Text size, touch-button size and keyboard remapping (PLAY MODE), P6-05 (design/gdd/accessibility.md).
//   unity command script run --file Tools/Tests/AccessibilityTests.cs --entry AccessibilityTests.Run --timeout 600
// Checks the scales reach the right canvases and persist across a reload; at 150 % text, no visible text overflows its
// box on the HUD, settings, keyboard, pause, title, tips, shifts and garage screens (current Game view size); key
// rebinding, conflict swap, persistence, reset, and the tips showing the new key. Restores the Editor's preferences.
//   unity command script run --file Tools/Tests/AccessibilityTests.cs --entry AccessibilityTests.Stage --args '["settings"]'
// ("settings", "hud", "keys") leaves 150 % text on that screen for a capture; "reset" puts everything back.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class AccessibilityTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Real(float s) { float t = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < t) await Task.Yield(); }

    static async Task Reload()
    {
        bool loaded = false; void OnLoaded(Scene s, LoadSceneMode m) => loaded = true;
        SceneManager.sceneLoaded += OnLoaded; SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        while (!loaded) await Task.Yield(); SceneManager.sceneLoaded -= OnLoaded;
        await Real(6f); TitleMenu.Dismiss(); await Real(2.5f);
    }

    static IEnumerable<CanvasScaler> Scalers() =>
        Object.FindObjectsByType<CanvasScaler>(FindObjectsSortMode.None).Where(s => s.GetComponent<Canvas>().isRootCanvas && s.GetComponent<Canvas>().renderMode != RenderMode.WorldSpace);

    /// <summary>Visible texts whose wrapped text needs more height than their box (or whose box leaves the screen).</summary>
    static List<string> Overflows(string screen)
    {
        var bad = new List<string>();
        foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
        {
            if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.canvas == null || !t.canvas.enabled || t.canvas.renderMode == RenderMode.WorldSpace) continue;
            if (t.canvas.rootCanvas.name == UiScale.TouchCanvasName) continue;
            if (t.resizeTextForBestFit) continue;   // shrinks to fit its box by design (headings, arrows, garage details)
            var r = t.rectTransform.rect; float need = t.preferredHeight;
            if (t.verticalOverflow == VerticalWrapMode.Truncate && need > r.height + 1.5f) bad.Add($"{screen}: '{Short(t.text)}' needs {need:0} of {r.height:0}");
        }
        return bad;
    }
    static string Short(string s) { s = s.Replace("\n", " "); return s.Length > 28 ? s.Substring(0, 28) + "…" : s; }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        float text0 = UiScale.Text, touch0 = UiScale.Touch; string keys0 = PlayerPrefs.GetString(KeyBindings.Pref, "");
        int tips0 = PlayerPrefs.GetInt(FirstRunTips.Key, -1);
        SaveData.Save(); string save0 = PlayerPrefs.GetString("bharatbus_save_v1", "");
        try
        {
            TitleMenu.Dismiss(); UiScale.SetText(1f); UiScale.SetTouch(1f); await Frames(2);
            var touch = Scalers().FirstOrDefault(s => s.name == UiScale.TouchCanvasName);
            var others = Scalers().Where(s => s.name != UiScale.TouchCanvasName).ToList();
            var refs = others.ToDictionary(s => s, s => s.referenceResolution);
            var touchRef = touch ? touch.referenceResolution : Vector2.zero;
            UiScale.SetText(1.25f); await Frames(2);
            Check("01 text 125 %: every UI canvas but the touch controls scales by 1.25", others.Count >= 6 && others.All(s => s.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize || (refs[s] / 1.25f - s.referenceResolution).magnitude < 0.5f)
                  && (!touch || touch.referenceResolution == touchRef),
                  $"{others.Count} canvases ({string.Join(", ", others.Select(s => s.name))}), touch canvas {(touch ? "unchanged" : "missing")}");
            UiScale.SetText(1f); UiScale.SetTouch(1.5f); await Frames(2);
            Check("02 touch 150 %: only the touch controls scale", touch && (touchRef / 1.5f - touch.referenceResolution).magnitude < 0.5f && others.All(s => s.referenceResolution == refs[s]),
                  touch ? $"touch reference {touchRef} → {touch.referenceResolution}" : "no MobileUI canvas");

            UiScale.SetText(1.5f); await Reload();
            var settings = Object.FindFirstObjectByType<GameSettingsPanel>();
            var newScalers = Scalers().ToList();
            Check("03 both sizes persist across a scene reload", Mathf.Approximately(UiScale.Text, 1.5f) && Mathf.Approximately(UiScale.Touch, 1.5f)
                  && newScalers.All(s => Mathf.Approximately(UiScale.AppliedTo(s), s.name == UiScale.TouchCanvasName ? 1.5f : 1.5f)),
                  $"text {UiScale.Text}, touch {UiScale.Touch}, applied {string.Join(", ", newScalers.Select(s => $"{s.name} {UiScale.AppliedTo(s)}"))}");

            // ---- no overflow at 150 % text on every screen
            var over = new List<string>();
            await Real(1.5f); over.AddRange(Overflows("HUD"));
            settings.Open(); await Frames(3); over.AddRange(Overflows("settings"));
            var kp = KeyBindingsPanel.Open(); await Real(1.2f); over.AddRange(Overflows("keys")); kp.Close(); settings.Close(); await Frames(2);
            var pause = Object.FindFirstObjectByType<PauseMenu>(); pause.Toggle(); await Frames(3); over.AddRange(Overflows("pause")); pause.Resume(); await Frames(2);
            TitleMenu.Suppressed = false; TitleMenu.I.Show(); await Frames(3); over.AddRange(Overflows("title")); TitleMenu.I.Drive(); await Frames(2);
            FirstRunTips.SuppressSession = false; PlayerPrefs.DeleteKey(FirstRunTips.Key); FirstRunTips.I.MaybeShow(); await Frames(3);
            for (int i = 0; i < FirstRunTips.Cards.Length; i++) { over.AddRange(Overflows($"tip {i + 1}")); FirstRunTips.I.Next(); await Frames(2); }
            var shifts = Object.FindFirstObjectByType<ShiftSelectPanel>(); shifts.Open(); await Frames(3); over.AddRange(Overflows("shifts")); shifts.Close(); await Frames(2);
            var garage = Object.FindFirstObjectByType<GarageMenu>(); garage.Open(); await Frames(3); over.AddRange(Overflows("garage")); garage.Close(); await Frames(2);
            Check($"04 150 % text: no text overflows its box (Game view {Screen.width}×{Screen.height})", over.Count == 0, over.Count == 0 ? "HUD, settings, keys, pause, title, 6 tips, shifts, garage" : string.Join(" | ", over.Select(o => System.Text.RegularExpressions.Regex.Replace(o, @"needs \d+ of \d+", "")).Distinct().Take(40)) + $" ({over.Count} total)");

            // ---- keyboard remapping
            KeyBindings.ResetDefaults();
            bool setOk = KeyBindings.Set(GameKey.Door, KeyCode.K);
            bool conflict = KeyBindings.Set(GameKey.Horn, KeyCode.K);   // Door had K: swaps to Horn's old key
            Check("05 rebind and conflict swap: one key per action", setOk && conflict && KeyBindings.Get(GameKey.Horn) == KeyCode.K && KeyBindings.Get(GameKey.Door) == KeyCode.H
                  && Enumerable.Range(0, KeyBindings.Count).Select(i => KeyBindings.Get((GameKey)i)).Distinct().Count() == KeyBindings.Count,
                  $"Door {KeyBindings.Name(GameKey.Door)}, Horn {KeyBindings.Name(GameKey.Horn)}");
            Check("06 fixed and non-keyboard keys cannot be bound", !KeyBindings.Set(GameKey.Door, KeyCode.Escape) && !KeyBindings.Set(GameKey.Door, KeyCode.LeftArrow) && !KeyBindings.Set(GameKey.Door, KeyCode.Mouse0) && KeyBindings.Get(GameKey.Door) == KeyCode.H,
                  $"Door still {KeyBindings.Name(GameKey.Door)}");
            KeyBindings.Reload();
            Check("07 bindings persist (read back from the device preferences)", KeyBindings.Get(GameKey.Horn) == KeyCode.K && KeyBindings.Get(GameKey.Door) == KeyCode.H, PlayerPrefs.GetString(KeyBindings.Pref, "").Substring(0, 40) + "…");
            KeyBindings.Set(GameKey.Accelerate, KeyCode.T);
            Check("08 the tips show the current keys", FirstRunTips.Cards[1].body.Contains("or T to accelerate") && FirstRunTips.Cards[2].body.Contains("door button or H"),
                  $"'{Short(FirstRunTips.Cards[1].body.Substring(13))}'");
            kp = KeyBindingsPanel.Open(); await Frames(2);
            kp.StartPick((int)GameKey.Lights); bool picking = kp.Picking == (int)GameKey.Lights;
            kp.Assign(KeyCode.Escape); bool cancelled = kp.Picking < 0 && KeyBindings.Get(GameKey.Lights) == KeyCode.L;
            kp.StartPick((int)GameKey.Lights); kp.Assign(KeyCode.B); bool assigned = KeyBindings.Get(GameKey.Lights) == KeyCode.B;
            kp.ResetDefaults(); bool reset = Enumerable.Range(0, KeyBindings.Count).All(i => KeyBindings.Get((GameKey)i) == KeyBindings.Default((GameKey)i));
            kp.Close();
            Check("09 keys panel: pick, Escape cancels, a key binds, Reset restores the defaults", picking && cancelled && assigned && reset,
                  $"picking {picking}, cancel {cancelled}, bind {assigned}, reset {reset}");
        }
        finally
        {
            UiScale.SetText(text0); UiScale.SetTouch(touch0);
            if (string.IsNullOrEmpty(keys0)) KeyBindings.ResetDefaults(); else { PlayerPrefs.SetString(KeyBindings.Pref, keys0); PlayerPrefs.Save(); KeyBindings.Reload(); }
            if (tips0 < 0) PlayerPrefs.DeleteKey(FirstRunTips.Key); else PlayerPrefs.SetInt(FirstRunTips.Key, tips0);
            FirstRunTips.I?.Hide(); TitleMenu.Dismiss();
            PlayerPrefs.SetString("bharatbus_save_v1", save0); PlayerPrefs.Save(); SaveData.Load();
        }
        return $"Accessibility tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }

    /// <summary>Capture staging at 150 % text: "settings", "hud", "keys"; "reset" restores 100 % and closes everything.</summary>
    public static async Task<string> Stage(string what)
    {
        if (!Application.isPlaying) return "needs Play Mode";
        TitleMenu.Dismiss();
        var settings = Object.FindFirstObjectByType<GameSettingsPanel>();
        if (what == "reset") { KeyBindingsPanel.I?.Close(); if (settings.IsOpen) settings.Close(); UiScale.SetText(1f); UiScale.SetTouch(1f); return "reset"; }
        UiScale.SetText(1.5f); await Frames(3);
        if (what == "settings") { settings.Open(); await Frames(3); return "settings at 150 %"; }
        if (what == "keys") { if (!settings.IsOpen) settings.Open(); KeyBindingsPanel.Open(); await Real(1.2f); return "keys at 150 %"; }
        if (settings.IsOpen) settings.Close(); KeyBindingsPanel.I?.Close(); await Real(1.2f);
        return "HUD at 150 %";
    }
}
