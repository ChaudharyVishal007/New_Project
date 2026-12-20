using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// Pause menu inside the gameplay scene (P6-01, design/gdd/menus.md §3.4; rebuilt on the UiKit design system in UI
    /// stage 6). Opens with Esc / P (BusInput.OnPause) or the HUD II button and pauses the simulation; the driving HUD is
    /// hidden while it is open and put back exactly on resume. Left: the duty and its actions (Resume, Settings, Restart
    /// duty, End duty). Right: the trip so far, read live from the game (route progress, passengers, fares, comfort,
    /// incidents); nothing is invented. Restart and End duty ask for confirmation first (Cancel is the default choice),
    /// because leaving a career trip earns nothing (career GDD §3.2); money already earned stays.
    /// <see cref="RestartDuty"/> and <see cref="MainMenuButton"/> act immediately (tests, automation); the on-screen
    /// buttons go through <see cref="RequestRestart"/> / <see cref="RequestEndDuty"/>.
    /// Ignored while the title, tips or another panel already pauses the game.
    /// Strings are English and hard-coded like the rest of the project's UI (no localisation system yet).
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public bool IsOpen => panel && panel.activeSelf;
        /// <summary>True while a Restart / End duty confirmation is showing.</summary>
        public bool Confirming => confirm;

        Canvas canvas; GameObject panel, content, confirm; GameSettingsPanel settings; BusInput hooked; Font font;
        readonly HudHider hud = new HudHider();
        Text dutyTitle, dutyMode, note, progressText, nextStopText; Image progressFill;
        Text boardedV, onboardV, faresV, stopsV, comfortV, incidentsV;
        float refreshT;
        static UiTheme Th => UiTheme.Current;

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            settings = FindFirstObjectByType<GameSettingsPanel>();
            BuildUi();
            panel.SetActive(false);
        }

        void Update()
        {
            // BusInput may start after this component: hook its pause event once it exists
            if (!hooked && BusInput.I) { hooked = BusInput.I; hooked.OnPause += Toggle; }
            if (!IsOpen) return;
            // the settings panel opened from here covers this menu and closes back to it
            bool showContent = !(settings && settings.IsOpen);
            if (content.activeSelf != showContent) content.SetActive(showContent);
            // live numbers (the game is paused, but a resumed-then-paused trip or a late arrival event can change them)
            if ((refreshT -= Time.unscaledDeltaTime) <= 0f) { refreshT = 0.5f; RefreshTrip(); }
        }

        void OnDestroy()
        {
            if (hooked) hooked.OnPause -= Toggle;
            if (confirm) Destroy(confirm);
        }

        /// <summary>Opens or closes the pause menu (Esc / P / II). With a confirmation showing it cancels that first.</summary>
        public void Toggle()
        {
            if (!GameManager.I) return;
            if (confirm) { Destroy(confirm); confirm = null; return; }
            if (IsOpen) { Resume(); return; }
            if (GameManager.I.Paused) return;   // the title, tips or another panel already pauses the game
            GameManager.I.SetPaused(true);
            panel.SetActive(true); content.SetActive(true);
            hud.Hide(canvas);
            refreshT = 0f; RefreshDuty(); RefreshTrip();
            var cg = panel.GetComponent<CanvasGroup>(); if (cg) UiFade.In(cg, Th.selectTime);
        }

        public void Resume()
        {
            if (!IsOpen) return;
            if (confirm) { Destroy(confirm); confirm = null; }
            if (settings && settings.IsOpen) settings.Close();
            panel.SetActive(false);
            hud.Restore();
            GameManager.I?.SetPaused(false);
        }

        public void OpenSettings() { settings?.Open(); }

        /// <summary>The Restart duty button: asks first, then <see cref="RestartDuty"/>.</summary>
        public void RequestRestart()
        {
            if (confirm) return;
            confirm = UiKit.Confirm("Restart this duty?", ScoredNote("You go back to the first stop with an empty bus."), "Restart", true,
                () => { confirm = null; RestartDuty(); }, () => confirm = null);
        }

        /// <summary>The End duty button: asks first, then <see cref="MainMenuButton"/>.</summary>
        public void RequestEndDuty()
        {
            if (confirm) return;
            confirm = UiKit.Confirm("End duty?", ScoredNote("You return to the main menu."), "End duty", true,
                () => { confirm = null; MainMenuButton(); }, () => confirm = null);
        }

        static string ScoredNote(string what) => ShiftPlan.CareerMode
            ? what + " This trip ends without XP or a bonus; money already earned stays."
            : what + " Free drive is not scored; money already earned stays.";

        public void RestartDuty()
        {
            if (confirm) { Destroy(confirm); confirm = null; }
            panel.SetActive(false); hud.Restore();
            TitleMenu.ShowOnNextLoad = false;
            GameManager.I?.SetPaused(false);
            SceneLoader.Load(SceneManager.GetActiveScene().name, "Restarting duty");
        }

        public void MainMenuButton()
        {
            if (confirm) { Destroy(confirm); confirm = null; }
            panel.SetActive(false); hud.Restore();
            TitleMenu.ShowOnNextLoad = true;
            GameManager.I?.SetPaused(false);
            SceneLoader.Load(SceneManager.GetActiveScene().name, "Main menu");
        }

        void OnApplicationPause(bool paused)
        {
            // Android: going to the background pauses the drive (and saves, via GameManager)
            if (paused && GameManager.I && !GameManager.I.Paused && (!TitleMenu.I || !TitleMenu.I.IsShowing)) Toggle();
        }

        // ---------------- live data
        void RefreshDuty()
        {
            var p = ShiftPlan.Current;
            dutyTitle.text = p != null ? p.title : "Free drive";
            dutyMode.text = ShiftPlan.CareerMode ? "Career duty · scored on arrival" : "Free drive · not scored";
            note.text = ShiftPlan.CareerMode ? "Restarting or ending the duty earns no XP for this trip." : "Restarting or ending the duty keeps your money.";
        }

        void RefreshTrip()
        {
            var nav = NavigationManager.I;
            if (nav && nav.Ready)
            {
                float p = nav.Progress01; progressFill.rectTransform.anchorMax = new Vector2(p, 1f);
                progressText.text = $"{p * 100f:0} % of the route · {nav.Remaining / 1000f:0.0} km to go";
                nextStopText.text = nav.NextStop ? $"Next stop · {nav.NextStop.stopName} · {Dist(nav.DistanceToStop)}" : "No more stops";
            }
            else { progressFill.rectTransform.anchorMax = new Vector2(0f, 1f); progressText.text = "Route progress not available"; nextStopText.text = ""; }

            var pm = PassengerManager.Player;
            boardedV.text = pm ? pm.TripBoarded.ToString() : "—";
            onboardV.text = pm ? pm.onboardDest.Count.ToString() : "—";
            faresV.text = pm ? $"₹{pm.TripFares + pm.TripTips:N0}" : "—";
            stopsV.text = pm ? pm.TripStopsServed.ToString() : "—";
            comfortV.text = pm ? $"{pm.TripComfortAvg:0} %" : "—";
            var tr = TripRecorder.I;
            incidentsV.text = tr ? $"{tr.Collisions} · {tr.SpeedingSeconds:0} s" : "—";
        }

        static string Dist(float m) => m >= 1000f ? $"{m / 1000f:0.0} km" : $"{m:0} m";

        // ---------------- UI
        void BuildUi()
        {
            var t = Th;
            canvas = UiKit.Canvas(transform, "PauseCanvas", 505, out var safe);   // above the garage (500), below settings (510)

            // the in-game opener stays in the HUD row (restyled with the HUD in stage 7)
            var open = MakeOpener(canvas.transform, "II", Toggle);
            var or = open.GetComponent<RectTransform>(); or.anchorMin = or.anchorMax = new Vector2(1f, 1f); or.pivot = new Vector2(1f, 1f);
            or.anchoredPosition = new Vector2(-412, -16); or.sizeDelta = new Vector2(80, 52);   // left of SHIFTS (-226, 170 wide)
            UiScale.KeepSize(or);   // P6-05: the top-right HUD row stays at 100 % beside the navigation banner

            // the frozen scene shows behind a dark scrim (the HUD is hidden, so no text bleeds through)
            panel = new GameObject("PauseShade", typeof(RectTransform), typeof(CanvasGroup)); panel.transform.SetParent(canvas.transform, false);
            UiKit.Fill((RectTransform)panel.transform);
            var scrim = UiKit.Panel(panel.transform, PanelStyle.Scrim, "Scrim"); UiKit.Fill(scrim.rectTransform);
            content = new GameObject("PausePanel", typeof(RectTransform)); content.transform.SetParent(panel.transform, false);
            UiKit.Fill((RectTransform)content.transform);
            safe.SetParent(content.transform, false); UiKit.Fill(safe);
            var body = UiKit.Rect(safe, "Body"); UiKit.Fill(body, 96, 64, 96, 64);

            // left: the duty and the actions
            var left = UiKit.Rect(body, "Actions"); left.anchorMin = Vector2.zero; left.anchorMax = new Vector2(0, 1); left.pivot = new Vector2(0, 0.5f); left.sizeDelta = new Vector2(600, 0);
            UiKit.Column(left, 16, null, TextAnchor.MiddleLeft);
            var kick = UiKit.Label(left, "DUTY PAUSED", TextStyle.Label, t.accent); kick.font = t.DisplayFont; kick.fontSize = 24;
            dutyTitle = UiKit.Label(left, "", TextStyle.Display); UiKit.Size(dutyTitle, -1, 120);
            dutyTitle.resizeTextForBestFit = true; dutyTitle.resizeTextMinSize = t.sizeH1; dutyTitle.resizeTextMaxSize = t.sizeDisplay;
            dutyMode = UiKit.Label(left, "", TextStyle.Body, t.text2);
            UiKit.Size(UiKit.Rect(left, "Gap"), -1, 20);
            var resume = UiKit.Button(left, "Resume", ButtonVariant.Primary, Resume, "Resume"); UiKit.Size(resume, -1, 112); UiKit.LabelOf(resume).fontSize = 40;
            UiKit.Size(UiKit.Button(left, "Settings", ButtonVariant.Secondary, OpenSettings, "Settings"), -1, t.controlHeight);
            UiKit.Size(UiKit.Button(left, "Restart duty", ButtonVariant.Secondary, RequestRestart, "Restart duty"), -1, t.controlHeight);
            UiKit.Size(UiKit.Button(left, "End duty", ButtonVariant.Danger, RequestEndDuty, "End duty"), -1, t.controlHeight);
            note = UiKit.Label(left, "", TextStyle.Caption);

            // right: the trip so far
            var right = UiKit.Panel(body, PanelStyle.Surface, "TripSoFar"); var rr = right.rectTransform;
            rr.anchorMin = new Vector2(1, 0.5f); rr.anchorMax = new Vector2(1, 0.5f); rr.pivot = new Vector2(1, 0.5f); rr.sizeDelta = new Vector2(660, 580);
            var col = UiKit.Rect(right.transform, "Content"); UiKit.Fill(col, 40, 36, 40, 36); UiKit.Column(col, 14);
            UiKit.Label(col, "TRIP SO FAR", TextStyle.Caption).fontStyle = FontStyle.Bold;
            progressText = UiKit.Label(col, "", TextStyle.H3);
            progressFill = UiKit.Progress(col, 0f, t.accent, 10f);
            nextStopText = UiKit.Label(col, "", TextStyle.Label);
            UiKit.Size(UiKit.Rect(col, "Gap"), -1, 6);
            var grid = UiKit.Rect(col, "Facts"); UiKit.Size(grid, -1, 330);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(283, 102); gl.spacing = new Vector2(14, 12);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 2;
            Text Fact(string k)
            {
                var cell = UiKit.Shape(grid, k, t.slate, t.radiusCard);
                var kl = UiKit.Label(cell.transform, k, TextStyle.Caption, null, TextAnchor.UpperLeft); UiKit.Fill(kl.rectTransform, 20, 0, 14, 14);
                var vl = UiKit.Label(cell.transform, "", TextStyle.H2, null, TextAnchor.LowerLeft); UiKit.Fill(vl.rectTransform, 20, 10, 14, 40); return vl;
            }
            boardedV = Fact("Passengers boarded"); onboardV = Fact("On board now"); faresV = Fact("Fares and tips");
            stopsV = Fact("Stops served"); comfortV = Fact("Ride comfort (avg)"); incidentsV = Fact("Collisions · speeding");
        }

        Button MakeOpener(Transform parent, string label, UnityEngine.Events.UnityAction act)
        {
            var g = new GameObject(label, typeof(Image), typeof(Button)); g.transform.SetParent(parent, false);
            g.GetComponent<Image>().color = new Color(0.06f, 0.09f, 0.08f, 0.8f);
            var b = g.GetComponent<Button>(); b.onClick.AddListener(act);
            var tg = new GameObject("Text", typeof(Text)); tg.transform.SetParent(g.transform, false);
            var x = tg.GetComponent<Text>(); x.font = font; x.fontSize = 30; x.color = Color.white; x.alignment = TextAnchor.MiddleCenter; x.text = label; x.raycastTarget = false;
            var r = x.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(6, 0); r.offsetMax = new Vector2(-6, 0);
            return b;
        }
    }
}
