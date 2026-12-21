// UI design system (PLAY MODE): UiTheme tokens and UiKit components (Docs/UI_UX_AUDIT.md §4).
//   unity command script run --file Tools/Tests/UiKitTests.cs --entry UiKitTests.Run --timeout 300
// Builds components on a temporary canvas, checks them, and removes everything (time scale, reduced motion and the
// simulated safe area are restored).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus.UI;
using UnityEngine;
using UnityEngine.UI;

public static class UiKitTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Real(float s) { float t = Time.unscaledTime + s; while (Time.unscaledTime < t) await Task.Yield(); }

    static double Lum(Color c) { double F(double x) => x <= 0.03928 ? x / 12.92 : System.Math.Pow((x + 0.055) / 1.055, 2.4); return 0.2126 * F(c.r) + 0.7152 * F(c.g) + 0.0722 * F(c.b); }
    static double Contrast(Color a, Color b) { double x = Lum(a), y = Lum(b); return (System.Math.Max(x, y) + 0.05) / (System.Math.Min(x, y) + 0.05); }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        float ts0 = Time.timeScale; bool rm0 = UiTheme.ReducedMotion; var sim0 = SafeAreaFitter.Simulated;
        GameObject root = null;
        try
        {
            var t = UiTheme.Current;
            Check("01 theme loads from Resources with the OFL fonts", t.display && t.display.name.StartsWith("BarlowCondensed") && t.body && t.body.name.StartsWith("Inter"),
                  $"{t.name}: display {t.display?.name}, bold {t.displayBold?.name}, body {t.body?.name}");
            double c1 = Contrast(t.text, t.graphite), c2 = Contrast(t.text2, t.graphite), c3 = Contrast(t.text3, t.graphite), c4 = Contrast(t.charcoal, t.accent);
            Check("02 text tokens meet 4.5:1 on panels; charcoal on mint for primary buttons", c1 >= 4.5 && c2 >= 4.5 && c3 >= 4.5 && c4 >= 4.5,
                  $"text {c1:0.0}, text2 {c2:0.0}, text3 {c3:0.0}, charcoal on mint {c4:0.0}");

            var canvas = UiKit.Canvas(null, "UiKitTestCanvas", 990, out var safe); root = canvas.gameObject;
            var col = UiKit.Rect(safe, "Col"); UiKit.Fill(col, 100, 100, 100, 100); UiKit.Column(col, 12);
            int clicks = 0;
            var primary = UiKit.Button(col, "Drive", ButtonVariant.Primary, () => clicks++); UiKit.Size(primary, -1, t.touch);
            var secondary = UiKit.Button(col, "Settings", ButtonVariant.Secondary, null); UiKit.Size(secondary, -1, t.controlHeight);
            await Frames(2);
            var pr = (RectTransform)primary.transform; var pl = UiKit.LabelOf(primary);
            Check("03 primary button: touch height, mint fill, uppercase action text, press feedback",
                  pr.rect.height >= t.touch - 0.5f && ((Image)primary.targetGraphic).color == t.accent && pl.text == "DRIVE" && pl.font == t.DisplayBoldFont && primary.GetComponent<UiPress>(),
                  $"h {pr.rect.height:0}, colour {((Image)primary.targetGraphic).color}, text '{pl.text}' {pl.font?.name}");
            primary.onClick.Invoke();
            Check("04 a button performs its action", clicks == 1, $"clicks {clicks}");

            var sp = UiKit.Rounded(t.radiusCard); var sp2 = UiKit.Rounded(t.radiusCard);
            Check("05 rounded sprites: 9-slice border = radius + 1, cached", sp == sp2 && Mathf.Approximately(sp.border.x, t.radiusCard + 1), $"border {sp.border}, same {sp == sp2}");

            int stepped = 0; string val = "High";
            var vt = UiKit.Stepper(col, "Graphics quality", () => val, d => { stepped += d; val = d > 0 ? "Ultra" : "Medium"; }, out var prev, out var next);
            next.onClick.Invoke();
            Check("06 stepper: › steps the real value and shows it", stepped == 1 && vt.text == "Ultra", $"stepped {stepped}, shows '{vt.text}'");

            bool on = false; var sw = UiKit.Switch(col, "Navigation voice", () => on, v => on = v); sw.Toggle();
            var knob = sw.transform.Find("Track/Knob").GetComponent<RectTransform>();
            Check("07 switch: toggles the setting and moves the knob", on && knob.anchorMin.x == 1f, $"on {on}, knob anchor {knob.anchorMin.x}");

            int picked = -1; var tabs = UiKit.Tabs(col, new[] { "Graphics", "Audio", "Controls" }, 0, i => picked = i);
            tabs.Select(2);
            Check("08 tabs: selection calls back and highlights", picked == 2 && tabs.Selected == 2, $"picked {picked}");

            float vol = 0.8f; var sl = UiKit.Slider(col, "Master volume", () => vol, v => vol = v, v => $"{v * 100:0} %");
            sl.value = 0.5f;
            Check("09 slider writes the setting", Mathf.Abs(vol - 0.5f) < 1e-4f, $"volume {vol:0.00}");

            // safe area: a 96 px cut-out on the left and a 48 px gesture bar
            var a = SafeAreaFitter.Anchors(new Rect(96, 48, Screen.width - 96, Screen.height - 48), new Vector2Int(Screen.width, Screen.height));
            var bad = SafeAreaFitter.Anchors(new Rect(0, 0, 0, 0), new Vector2Int(Screen.width, Screen.height));
            SafeAreaFitter.Simulated = new Rect(96, 48, Screen.width - 96, Screen.height - 48); await Frames(2);
            Check("10 safe area: anchors follow the cut-out; an invalid area falls back to full screen",
                  Mathf.Abs(a.min.x - 96f / Screen.width) < 1e-4f && Mathf.Abs(a.min.y - 48f / Screen.height) < 1e-4f && bad.min == Vector2.zero && bad.max == Vector2.one && Mathf.Abs(safe.anchorMin.x - a.min.x) < 1e-4f,
                  $"min {a.min.x:0.000},{a.min.y:0.000}; applied {safe.anchorMin.x:0.000}");
            SafeAreaFitter.Simulated = sim0;

            // modal while the game is paused (unscaled time): scrim blocks, cancel selected first, confirm runs once
            Time.timeScale = 0f; int confirmed = 0, cancelled = 0;
            var modal = UiKit.Confirm("Restart this duty?", "You go back to the start.", "Restart", true, () => confirmed++, () => cancelled++);
            await Frames(3);
            var scrim = modal.GetComponent<Image>();
            var sel = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            var buttons = modal.GetComponentsInChildren<Button>();
            Check("11 confirmation: scrim blocks input, Cancel is the default, the danger button confirms",
                  scrim.raycastTarget && sel && UiKit.LabelOf(sel.GetComponent<Button>())?.text == "Cancel" && buttons.Length == 2,
                  $"scrim {scrim.raycastTarget}, selected '{(sel ? UiKit.LabelOf(sel.GetComponent<Button>())?.text : "none")}', buttons {buttons.Length}");
            buttons.First(b => UiKit.LabelOf(b).text == "Restart").onClick.Invoke(); await Frames(2);
            Check("12 confirming runs the action once and closes the dialog (while paused)", confirmed == 1 && cancelled == 0 && !modal, $"confirmed {confirmed}, cancelled {cancelled}, open {(bool)modal}");

            var toast = UiKit.Toast("Settings saved", 0.4f); await Real(0.15f);
            float alphaMid = toast ? toast.GetComponent<CanvasGroup>().alpha : -1f;
            await Real(1.0f);
            Check("13 toast appears and removes itself (unscaled time, paused)", alphaMid > 0.3f && !toast, $"alpha {alphaMid:0.00}, gone {!toast}");
            Time.timeScale = ts0;

            UiTheme.ReducedMotion = true;
            var press = primary.GetComponent<UiPress>(); press.OnPointerDown(null);
            float s = primary.transform.localScale.x; press.OnPointerUp(null);
            Check("14 reduced motion: press feedback is instant", Mathf.Abs(s - 0.97f) < 1e-4f && Mathf.Approximately(primary.transform.localScale.x, 1f), $"scale while held {s:0.000}");

            var texts = root.GetComponentsInChildren<Text>(true);
            int small = texts.Count(x => x.fontSize < t.sizeCaption);
            Check("15 no text below the caption size", small == 0, $"{texts.Length} texts, {small} below {t.sizeCaption}");

            // 16 (UI stage 8): screens fade in on open (paused, unscaled time); instant with reduced motion
            var scr = UiKit.Rect(safe, "FadeScreen").gameObject; scr.SetActive(false);
            UiTheme.ReducedMotion = false; Time.timeScale = 0f;
            scr.SetActive(true); UiFade.Open(scr); await Frames(1);
            float a0 = scr.GetComponent<CanvasGroup>().alpha;
            float tw = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - tw < t.screenTime + 0.15f) await Frames(1);
            float a1 = scr.GetComponent<CanvasGroup>().alpha;
            UiTheme.ReducedMotion = true; scr.SetActive(false); scr.SetActive(true); UiFade.Open(scr);
            float a2 = scr.GetComponent<CanvasGroup>().alpha; Time.timeScale = ts0;
            Check("16 a screen fades in on open while paused (and is fully shown after), instantly with reduced motion", a0 < 0.9f && Mathf.Approximately(a1, 1f) && Mathf.Approximately(a2, 1f),
                  $"alpha after 1 frame {a0:0.00}, after {t.screenTime + 0.15f:0.00} s {a1:0.00}, reduced motion {a2:0.00}");
        }
        finally
        {
            Time.timeScale = ts0; UiTheme.ReducedMotion = rm0; SafeAreaFitter.Simulated = sim0;
            if (root) Object.Destroy(root);
        }
        return $"UiKit tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
