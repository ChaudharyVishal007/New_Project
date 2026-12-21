// Title menu, pause menu and first-run tips (PLAY MODE), P6-01 (design/gdd/menus.md).
//   unity command script run --file Tools/Tests/MenuTests.cs --entry MenuTests.Run --timeout 600
// Reloads the scene as an app start (title on), then checks: title paused with the orbit camera and HUD hidden; Career /
// Free drive / Garage / Settings open their panels and return to the title; Drive starts the drive; tips once, Next /
// finish; pause menu by the pause event and the II button, Settings from pause; Restart reloads without the title; Menu
// reloads with it; Settings → Show tips again. The tips key and the Editor save are restored. Editor only.
//   unity command script run --file Tools/Tests/MenuTests.cs --entry MenuTests.Stage --args '["title"]'   (or "tips", "pause")
// leaves the game on that screen for a capture.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MenuTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Real(float s) { float t = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < t) await Task.Yield(); }

    static async Task ReloadAsAppStart()
    {
        TitleMenu.Suppressed = false; FirstRunTips.SuppressSession = false; TitleMenu.ShowOnNextLoad = true;
        await Reload();
    }
    static async Task Reload()
    {
        bool loaded = false; void OnLoaded(Scene s, LoadSceneMode m) => loaded = true;
        SceneManager.sceneLoaded += OnLoaded;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        while (!loaded) await Task.Yield();
        SceneManager.sceneLoaded -= OnLoaded;
        await Real(6f); await Frames(5);
    }
    static async Task WaitReload(float timeout = 60f)
    {
        bool loaded = false; void OnLoaded(Scene s, LoadSceneMode m) => loaded = true;
        SceneManager.sceneLoaded += OnLoaded;
        float t = Time.realtimeSinceStartup + timeout; while (!loaded && Time.realtimeSinceStartup < t) await Task.Yield();
        SceneManager.sceneLoaded -= OnLoaded;
        await Real(6f); await Frames(5);
    }
    static Button ButtonIn(Component root, string label) =>
        root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => (b.GetComponentInChildren<Text>(true)?.text ?? "") == label || b.name == label);   // by label, or by name (the pause button is an icon since UI stage 7)

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        SaveData.Save(); string saveMain = PlayerPrefs.GetString("bharatbus_save_v1", "");
        int tips0 = PlayerPrefs.GetInt(FirstRunTips.Key, -1);
        var plan0 = ShiftPlan.Current; bool career0 = ShiftPlan.CareerMode;
        try
        {
            PlayerPrefs.DeleteKey(FirstRunTips.Key);
            await ReloadAsAppStart();
            var title = TitleMenu.I; var cam = Object.FindFirstObjectByType<BusCamera>(); var mainCam = Camera.main;
            Check("01 app start shows the title, paused, orbit camera, HUD hidden",
                  title && title.IsShowing && GameManager.I.Paused && cam && !cam.enabled
                  && Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < 500).All(c => !c.enabled),
                  $"showing {title?.IsShowing}, paused {GameManager.I.Paused}, bus camera enabled {cam?.enabled}, buttons {string.Join(" / ", title?.Buttons ?? new string[0])}");
            Vector3 c0 = mainCam.transform.position; await Real(1.5f);
            Check("02 the title camera orbits in unscaled time while paused", Vector3.Distance(c0, mainCam.transform.position) > 0.5f && Time.timeScale == 0f,
                  $"moved {Vector3.Distance(c0, mainCam.transform.position):0.0} m in 1.5 s, timeScale {Time.timeScale}");

            var shifts = Object.FindFirstObjectByType<ShiftSelectPanel>(); var garage = Object.FindFirstObjectByType<GarageMenu>(); var settings = Object.FindFirstObjectByType<GameSettingsPanel>();
            var tpanel = title.transform.Find("TitleCanvas/TitlePanel").gameObject;
            title.Career(); await Frames(3);
            bool careerOk = shifts.IsOpen && shifts.CareerTab && !tpanel.activeSelf;
            shifts.Close(); await Frames(3);
            title.FreeDrive(); await Frames(3);
            bool freeOk = shifts.IsOpen && !shifts.CareerTab;
            shifts.Close(); await Frames(3);
            Check("03 Career / Free drive open the SHIFTS panel on that tab; closing returns to the title",
                  careerOk && freeOk && tpanel.activeSelf && GameManager.I.Paused, $"career {careerOk}, free {freeOk}, title back {tpanel.activeSelf}, paused {GameManager.I.Paused}");
            title.Garage(); await Frames(3); bool g = garage.IsOpen && !tpanel.activeSelf; garage.Close(); await Frames(3);
            title.Settings(); await Frames(3); bool st = settings.IsOpen && !tpanel.activeSelf; settings.Close(); await Frames(3);
            Check("04 Garage and Settings open from the title and return to it, still paused", g && st && tpanel.activeSelf && GameManager.I.Paused,
                  $"garage {g}, settings {st}, title back {tpanel.activeSelf}, paused {GameManager.I.Paused}");

            title.Drive(); await Frames(3);
            var tips = FirstRunTips.I;
            Check("05 Drive closes the title, restores camera and HUD; the tips start (paused)",
                  !title.IsShowing && cam.enabled && tips && tips.IsShowing && tips.Card == 0 && GameManager.I.Paused
                  && Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Any(c => c.isRootCanvas && c.sortingOrder < 500 && c.enabled),
                  $"title {title.IsShowing}, camera {cam.enabled}, tips {tips?.IsShowing} card {tips?.Card}, paused {GameManager.I.Paused}");
            for (int i = 0; i < FirstRunTips.Cards.Length; i++) { tips.Next(); await Frames(1); }
            Check("06 six cards, the last one finishes: tips seen, game resumes", !tips.IsShowing && FirstRunTips.Seen && !GameManager.I.Paused,
                  $"showing {tips.IsShowing}, seen {FirstRunTips.Seen}, paused {GameManager.I.Paused}");
            tips.MaybeShow(); await Frames(2);
            Check("07 tips do not come back once seen", !tips.IsShowing, $"showing {tips.IsShowing}");

            var pause = Object.FindFirstObjectByType<PauseMenu>();
            BusInput.I.Pause(); await Frames(3);
            bool opened = pause.IsOpen && GameManager.I.Paused;
            BusInput.I.Pause(); await Frames(3);
            bool resumed = !pause.IsOpen && !GameManager.I.Paused;
            var ii = ButtonIn(pause, "II"); ii?.onClick.Invoke(); await Frames(3);
            bool byButton = pause.IsOpen;
            Check("08 Esc / P (pause event) and the II button open and close the pause menu", opened && resumed && byButton,
                  $"event opens {opened}, again resumes {resumed}, II opens {byButton}");
            pause.OpenSettings(); await Frames(3);
            bool setOpen = settings.IsOpen; settings.Close(); await Frames(3);
            Check("09 Settings from the pause menu, closing returns to the pause menu (still paused)", setOpen && pause.IsOpen && GameManager.I.Paused,
                  $"settings {setOpen}, pause open {pause.IsOpen}, paused {GameManager.I.Paused}");
            pause.Resume(); await Frames(2);
            title.Show(); await Frames(2); BusInput.I.Pause(); await Frames(2);
            bool pauseWhileTitle = pause.IsOpen; title.Drive(); await Frames(2);
            Check("10 pause is ignored while the title shows", !pauseWhileTitle && !GameManager.I.Paused, $"pause opened over the title: {pauseWhileTitle}, paused after Drive {GameManager.I.Paused}");

            BusInput.I.Pause(); await Frames(2);
            pause.RestartDuty(); await WaitReload();
            Check("11 Restart duty reloads straight into the drive (no title, not paused)", TitleMenu.I && !TitleMenu.I.IsShowing && !GameManager.I.Paused,
                  $"title {TitleMenu.I?.IsShowing}, paused {GameManager.I?.Paused}");
            var pause2 = Object.FindFirstObjectByType<PauseMenu>();
            BusInput.I.Pause(); await Frames(3);
            pause2.MainMenuButton(); await WaitReload();
            Check("12 Menu reloads to the title", TitleMenu.I && TitleMenu.I.IsShowing && GameManager.I.Paused, $"title {TitleMenu.I?.IsShowing}, paused {GameManager.I?.Paused}");

            var settings2 = Object.FindFirstObjectByType<GameSettingsPanel>();
            var again = ButtonIn(settings2, "Show tips again"); again?.onClick.Invoke(); await Frames(2);
            Check("13 Settings → Show tips again clears the seen flag", again && !FirstRunTips.Seen, $"button {(bool)again}, seen {FirstRunTips.Seen}");
            TitleMenu.Dismiss(); await Frames(2);
            // regression (P6-05 gate: 336 console errors): paused (frame time 0) with the map heading settled exactly on the bus
            // heading, Mathf.SmoothDampAngle returns a NaN velocity (0 / 0) and the map heading stayed NaN for good
            float rawVel = 0f; Mathf.SmoothDampAngle(152.963f, 152.963f, ref rawVel, 0.25f, Mathf.Infinity, 0f);
            float v1 = 0f, h1 = NavigationMapView.SmoothHeading(152.963f, 152.963f, ref v1, 0f), h2 = NavigationMapView.SmoothHeading(h1, 152.963f, ref v1, 0f);
            Check("15 map heading stays valid while paused with the heading settled", float.IsNaN(rawVel) && !float.IsNaN(h1) && !float.IsNaN(h2) && !float.IsNaN(v1),
                  $"raw SmoothDampAngle velocity {rawVel} (the bug), map heading {h1} → {h2}, velocity {v1}");
            Check("14 automation dismiss: title closed, no tips, game running", !TitleMenu.I.IsShowing && !FirstRunTips.I.IsShowing && !GameManager.I.Paused,
                  $"title {TitleMenu.I.IsShowing}, tips {FirstRunTips.I.IsShowing}, paused {GameManager.I.Paused}");
        }
        finally
        {
            if (tips0 < 0) PlayerPrefs.DeleteKey(FirstRunTips.Key); else PlayerPrefs.SetInt(FirstRunTips.Key, tips0);
            PlayerPrefs.SetString("bharatbus_save_v1", saveMain); PlayerPrefs.Save(); SaveData.Load();
            ShiftPlan.Current = plan0; ShiftPlan.CareerMode = career0;
            TitleMenu.Dismiss();
        }
        return $"Menu tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }

    /// <summary>Leaves the game on one screen for a capture: "title", "tips" (first card) or "pause".</summary>
    public static async Task<string> Stage(string what)
    {
        if (!Application.isPlaying) return "needs Play Mode";
        int tips0 = PlayerPrefs.GetInt(FirstRunTips.Key, -1);
        if (what == "title") { await ReloadAsAppStart(); await Real(2f); return $"title showing {TitleMenu.I?.IsShowing}"; }
        if (what == "tips")
        {
            PlayerPrefs.DeleteKey(FirstRunTips.Key);
            await ReloadAsAppStart(); TitleMenu.I.Drive(); await Frames(5);
            if (tips0 < 0) PlayerPrefs.DeleteKey(FirstRunTips.Key); else PlayerPrefs.SetInt(FirstRunTips.Key, tips0);
            return $"tips showing {FirstRunTips.I?.IsShowing} card {FirstRunTips.I?.Card}";
        }
        if (what == "pause")
        {
            TitleMenu.Dismiss(); await Frames(2);
            BusInput.I.Pause(); await Frames(5);
            return $"pause open {Object.FindFirstObjectByType<PauseMenu>()?.IsOpen}";
        }
        return "unknown stage";
    }
}
