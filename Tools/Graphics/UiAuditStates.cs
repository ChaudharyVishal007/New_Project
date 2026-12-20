// UI audit (PLAY MODE): puts the game in one UI state so `capture game_view` can record it. Read-only apart from the
// UI state itself (no save change: the trip results screen is shown from a synthetic TripResult, not a scored trip).
//   unity command script run --file Tools/Graphics/UiAuditStates.cs --entry UiAuditStates.Set --args '["pause"]'
// States: title, hud, pause, settings, keys, career, freedrive, garage, service, tips, map, results, clear
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;

public static class UiAuditStates
{
    static T F<T>() where T : Object => Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    static void ClearAll()
    {
        F<GameSettingsPanel>()?.Close(); F<ShiftSelectPanel>()?.Close(); F<GarageMenu>()?.CloseService(); F<GarageMenu>()?.Close();
        var kb = Object.FindObjectsByType<KeyBindingsPanel>(FindObjectsSortMode.None); foreach (var k in kb) Object.Destroy(k.gameObject);
        var tips = F<FirstRunTips>(); if (tips && tips.gameObject.activeInHierarchy) tips.Finish();
        var pm = F<PauseMenu>(); if (pm && Time.timeScale == 0f) pm.Resume();
        var map = F<NavigationMapView>(); if (map && map.full) map.SetFull(false);
        if (TitleMenu.I && TitleMenu.I.gameObject.activeInHierarchy) TitleMenu.Dismiss();
        var pp = F<PassengerPanel>(); if (pp) { var res = pp.transform.Find("Result"); if (res) res.gameObject.SetActive(false); }
    }

    public static async Task<string> Set(string state)
    {
        if (!Application.isPlaying) return "needs Play Mode";
        ClearAll(); await Frames(3);
        switch (state)
        {
            case "title": TitleMenu.I?.Show(); break;
            case "hud": break;
            case "pause": F<PauseMenu>()?.Toggle(); break;
            case "settings": F<PauseMenu>()?.Toggle(); await Frames(2); F<PauseMenu>()?.OpenSettings(); break;
            case "keys": KeyBindingsPanel.Open(); break;
            case "career": F<ShiftSelectPanel>()?.Open(); F<ShiftSelectPanel>()?.SetTab(true); break;
            case "freedrive": F<ShiftSelectPanel>()?.Open(); F<ShiftSelectPanel>()?.SetTab(false); break;
            case "garage": F<GarageMenu>()?.Open(); break;
            case "service": F<GarageMenu>()?.Open(); await Frames(2); F<GarageMenu>()?.OpenService(); break;
            case "tips": { var t = F<FirstRunTips>(); if (t) { FirstRunTips.ResetSeen(); t.MaybeShow(); } break; }
            case "map": F<NavigationMapView>()?.SetFull(true); break;
            case "results":
            {
                var r = new TripResult { shiftId = "audit", shiftTitle = "Dharamshala ISBT → Kangra", career = true, score = 812, stars = 4, xp = 160, comfort = 0.86f, safety = 0.92f, service = 0.78f, lawful = 0.95f, repBefore = 50, repAfter = 53, levelBefore = 2, levelAfter = 3, xpTotal = 1260 };
                F<PassengerPanel>()?.ShowResult(r); break;
            }
            case "clear": break;
            default: return "unknown state " + state;
        }
        await Frames(10);
        return "state " + state;
    }
}
