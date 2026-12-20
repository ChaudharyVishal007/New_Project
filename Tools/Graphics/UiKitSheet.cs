// UI stage 1 evidence (PLAY MODE): shows every UiKit component on one sheet over the running game, for a Game view
// capture; Hide() removes it. Values are placeholders only on this sheet (it is not a game screen).
//   unity command script run --file Tools/Graphics/UiKitSheet.cs --entry UiKitSheet.Show
//   unity command capture game_view --output-path <png>;  then --entry UiKitSheet.Hide
using BharatBus.UI;
using UnityEngine;
using UnityEngine.UI;

public static class UiKitSheet
{
    static GameObject root;

    public static string Show()
    {
        if (!Application.isPlaying) return "needs Play Mode";
        Hide();
        var t = UiTheme.Current;
        var c = UiKit.Canvas(null, "UiKitSheet", 980, out var safe); root = c.gameObject;
        var bg = UiKit.Panel(c.transform, PanelStyle.Ground, "Ground"); UiKit.Fill(bg.rectTransform); bg.transform.SetAsFirstSibling();
        var page = UiKit.Rect(safe, "Page"); UiKit.Fill(page, 80, 56, 80, 56); UiKit.Column(page, 28);

        var head = UiKit.Rect(page, "Head"); UiKit.Column(head, 4);
        var k = UiKit.Label(head, "HIMALAYAN AUTOMOTIVE · DESIGN SYSTEM (rendered in Unity)", TextStyle.Label, t.accent); k.font = t.DisplayFont; k.fontSize = 22;
        UiKit.Label(head, "Bharat Bus Simulator interface", TextStyle.Display);

        var cols = UiKit.Rect(page, "Columns"); UiKit.Row(cols, 40, null, TextAnchor.UpperLeft, true); UiKit.Size(cols, -1, 760);

        var a = UiKit.Rect(cols, "Buttons"); UiKit.Column(a, 14); UiKit.Size(a, -1, -1, 1);
        UiKit.Label(a, "Buttons", TextStyle.H2);
        UiKit.Size(UiKit.Button(a, "Drive", ButtonVariant.Primary, () => UiKit.Toast("Primary action")), -1, t.touch);
        UiKit.Size(UiKit.Button(a, "Secondary", ButtonVariant.Secondary, () => UiKit.Toast("Settings saved")), -1, t.controlHeight);
        UiKit.Size(UiKit.Button(a, "End duty", ButtonVariant.Danger, () => UiKit.Confirm("Restart this duty?", "You go back to Dharamshala ISBT with an empty bus. This trip ends without XP or fares.", "Restart", true, null)), -1, t.touch);
        UiKit.Size(UiKit.Button(a, "Restore defaults", ButtonVariant.Ghost, null), -1, 64);
        UiKit.Card(a, "Selected · built-in", "HRTC Himsuta", "12.0 m · 42 seats", true, () => { });
        UiKit.Size(a.GetChild(a.childCount - 1).GetComponent<Image>(), -1, 150);

        var b = UiKit.Rect(cols, "Controls"); UiKit.Column(b, 16); UiKit.Size(b, -1, -1, 1);
        UiKit.Label(b, "Tabs, stepper, switch", TextStyle.H2);
        UiKit.Tabs(b, new[] { "Graphics", "Audio", "Controls" }, 0, _ => { });
        string q = "High"; UiKit.Stepper(b, "Quality", () => q, d => q = d > 0 ? "Ultra" : "Medium", out _, out _);
        bool v = true; UiKit.Switch(b, "Navigation voice", () => v, x => v = x);
        bool m = false; UiKit.Switch(b, "Reduced motion", () => m, x => m = x);

        var d2 = UiKit.Rect(cols, "Values"); UiKit.Column(d2, 16); UiKit.Size(d2, -1, -1, 1);
        UiKit.Label(d2, "Slider, progress, type", TextStyle.H2);
        float vol = 0.8f; UiKit.Slider(d2, "Master volume", () => vol, x => vol = x, x => $"{x * 100:0} %");
        UiKit.Label(d2, "Level 3 → 4   1,260 / 1,800 XP", TextStyle.Label, t.gold);
        UiKit.Progress(d2, 0.7f, t.gold);
        UiKit.Label(d2, "HRTC Himsuta", TextStyle.Display);
        UiKit.Label(d2, "Graphics quality", TextStyle.H2);
        UiKit.Label(d2, "Wet roads double braking distance.", TextStyle.Body);
        UiKit.Label(d2, "Map data © OpenStreetMap contributors", TextStyle.Caption);
        return "sheet shown";
    }

    public static string Hide() { if (root) Object.Destroy(root); root = null; return "hidden"; }
}
