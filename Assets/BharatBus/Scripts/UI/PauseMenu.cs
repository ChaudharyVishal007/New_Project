using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// Pause menu inside the gameplay scene (P6-01, design/gdd/menus.md §3.4; rebuilt on the UiKit design system in UI
    /// stage 6). Opens with Esc / P (BusInput.OnPause) or the HUD II button and pauses the simulation; the driving HUD is
    /// hidden while it is open and put back exactly on resume. Left: the duty and its actions (Resume; Settings, Vehicles &
    /// garage, Routes & shifts, Reset to road, Restart duty, End duty: the driving HUD keeps only the pause button, UI stage 7). Right: the trip so far, read live from the game (route progress, passengers, fares, comfort,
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
        /// <summary>True while a screen opened from the pause menu (settings, garage, routes) covers it.</summary>
        public bool SubScreenOpen => (settings && settings.IsOpen) || (garage && garage.IsOpen) || (shifts && shifts.IsOpen);

        Canvas canvas; GameObject panel, content, confirm; GameSettingsPanel settings; BusInput hooked;
        BharatBus.Mods.GarageMenu garage; ShiftSelectPanel shifts; MobileDash dash;
        readonly HudHider hud = new HudHider();
        Text dutyTitle, dutyMode, note, progressText, nextStopText; Image progressFill;
        Text boardedV, onboardV, faresV, stopsV, comfortV, incidentsV;
        float refreshT;
        static UiTheme Th => UiTheme.Current;

        void Start()
        {
            settings = FindFirstObjectByType<GameSettingsPanel>();
            garage = FindFirstObjectByType<BharatBus.Mods.GarageMenu>(); shifts = FindFirstObjectByType<ShiftSelectPanel>(); dash = FindFirstObjectByType<MobileDash>();
            BuildUi();
            panel.SetActive(false);
        }

        void Update()
        {
            // BusInput may start after this component: hook its pause event once it exists
            if (!hooked && BusInput.I) { hooked = BusInput.I; hooked.OnPause += Toggle; }
            if (!IsOpen) return;
            // a screen opened from here (settings, garage, routes) covers this menu and closes back to it; the garage
            // canvas sits below this one, so the whole menu (scrim too) steps aside
            bool sub = SubScreenOpen;
            if (content.activeSelf == sub) content.SetActive(!sub);
            if (canvas.enabled == sub) canvas.enabled = !sub;
            // live numbers (the game is paused, but a resumed-then-paused trip or a late arrival event can change them)
            if ((refreshT -= Time.unscaledDeltaTime) <= 0f) { refreshT = 0.5f; RefreshTrip(); }
        }

        void OnDestroy()
        {
            if (cleanPaint != null) HudPanels.OnChanged -= cleanPaint;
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
            if (garage && garage.IsOpen) garage.Close();
            if (shifts && shifts.IsOpen) shifts.Close();
            panel.SetActive(false); canvas.enabled = true;
            hud.Restore();
            GameManager.I?.SetPaused(false);
        }

        public void OpenSettings() { settings?.Open(); }
        /// <summary>The vehicles showroom over the paused drive; closing it comes back here.</summary>
        public void OpenGarage() { garage?.Open(); }
        /// <summary>Routes and shifts over the paused drive; choosing one reloads into it, closing comes back here.</summary>
        public void OpenRoutes() { shifts?.Open(); }

        /// <summary>The Reset to road button: asks first (it counts as a collision in the trip score), then puts the bus
        /// back upright on the road nearby and resumes.</summary>
        public void RequestReset()
        {
            if (confirm || !dash) return;
            confirm = UiKit.Confirm("Reset to the road?", "The bus is put back upright on the road nearby, in the left lane when the route is close. It counts as a collision in the trip score.",
                "Reset", false, () => { confirm = null; Resume(); dash.ResetBus(); }, () => confirm = null);
        }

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

            // the HUD's pause button (UI stage 7): 88 px, top right inside the safe area. "II" stays a direct child of the canvas
            // (HudHider and the title find it by name) and fills the safe area; only its 88 px face takes touches
            var ii = new GameObject("II", typeof(RectTransform), typeof(SafeAreaFitter), typeof(Button)); ii.transform.SetParent(canvas.transform, false);
            UiKit.Fill((RectTransform)ii.transform);
            var face = UiKit.Panel(ii.transform, PanelStyle.Glass, "Face"); face.raycastTarget = true;
            UiKit.Place(face.rectTransform, new Vector2(1, 1), new Vector2(t.touch, t.touch), new Vector2(-36, -28));
            var fe = UiKit.Shape(face.transform, "Border", t.lineStrong, t.radiusSheet, 1); UiKit.Fill(fe.rectTransform);
            for (int i = 0; i < 2; i++) { var bar = UiKit.Shape(face.transform, "Bar", t.text, 2); UiKit.Place(bar.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(9, 32), new Vector2(i == 0 ? -9 : 9, 0)); }
            var open = ii.GetComponent<Button>(); open.targetGraphic = face; open.onClick.AddListener(Toggle); face.gameObject.AddComponent<UiPress>();

            // brief 4: clean-view button left of the pause button (same pattern: full safe area, only the 88 px face takes touches)
            var cv = new GameObject("CleanView", typeof(RectTransform), typeof(SafeAreaFitter), typeof(Button)); cv.transform.SetParent(canvas.transform, false);
            UiKit.Fill((RectTransform)cv.transform);
            var cface = UiKit.Panel(cv.transform, PanelStyle.Glass, "Face"); cface.raycastTarget = true;
            UiKit.Place(cface.rectTransform, new Vector2(1, 1), new Vector2(t.touch, t.touch), new Vector2(-36 - t.touch - 12, -28));
            var ce = UiKit.Shape(cface.transform, "Border", t.lineStrong, t.radiusSheet, 1); UiKit.Fill(ce.rectTransform);
            var cl = UiKit.Label(cface.transform, "HUD", TextStyle.Label, t.text, TextAnchor.MiddleCenter); cl.fontStyle = FontStyle.Bold; UiKit.Fill(cl.rectTransform);
            var cvb = cv.GetComponent<Button>(); cvb.targetGraphic = cface; cvb.onClick.AddListener(HudPanels.Toggle); cface.gameObject.AddComponent<UiPress>();
            cleanPaint = h => { if (cface) { cface.color = h ? t.accent : new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.82f); cl.color = h ? t.charcoal : t.text; } };
            HudPanels.OnChanged += cleanPaint;
            HudPanels.Set(false);   // a new scene starts with the panels shown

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
            void Pair(string a, ButtonVariant va, UnityEngine.Events.UnityAction fa, string b, ButtonVariant vb, UnityEngine.Events.UnityAction fb)
            {
                var row = UiKit.Rect(left, a + " row"); UiKit.Row(row, 12, null, TextAnchor.MiddleLeft, true); UiKit.Size(row, -1, t.controlHeight);
                UiKit.Size(UiKit.Button(row, a, va, fa, a), -1, t.controlHeight, 1);
                UiKit.Size(UiKit.Button(row, b, vb, fb, b), -1, t.controlHeight, 1);
            }
            Pair("Settings", ButtonVariant.Secondary, OpenSettings, "Vehicles & garage", ButtonVariant.Secondary, OpenGarage);
            Pair("Routes & shifts", ButtonVariant.Secondary, OpenRoutes, "Reset to road", ButtonVariant.Secondary, RequestReset);
            Pair("Restart duty", ButtonVariant.Secondary, RequestRestart, "End duty", ButtonVariant.Danger, RequestEndDuty);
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
        System.Action<bool> cleanPaint;
    }
}
