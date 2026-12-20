// UI stage 3 evidence (PLAY MODE): opens the garage showroom on a view for a Game view capture.
//   unity command script run --file Tools/Graphics/ShowroomCapture.cs --entry ShowroomCapture.Open --args '[0]'   (0 front ¾, 1 side, 2 rear, 3 cockpit)
//   … capture …; then --entry ShowroomCapture.Close
using System.Threading.Tasks;
using BharatBus.Mods;
using BharatBus.UI;
using UnityEngine;

public static class ShowroomCapture
{
    public static async Task<string> Open(int view)
    {
        var g = Object.FindFirstObjectByType<GarageMenu>(); if (!g) return "no garage";
        if (!g.IsOpen) g.Open();
        ShowroomCamera.I?.SetView((ShowroomCamera.View)view, true);
        foreach (var tb in Object.FindObjectsByType<UiTabs>(FindObjectsSortMode.None)) if (tb.transform.IsChildOf(g.transform)) tb.Select(view, false);
        float t = Time.unscaledTime + 1.2f; while (Time.unscaledTime < t) await Task.Yield();
        return $"garage open, view {(ShowroomCamera.View)view}";
    }
    public static string Close() { var g = Object.FindFirstObjectByType<GarageMenu>(); g?.Close(); return "closed"; }
}
