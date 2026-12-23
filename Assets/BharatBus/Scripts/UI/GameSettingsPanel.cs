using System;
using System.Collections.Generic;
using BharatBus.UI;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// In-game settings (P1-02; redesigned in UI stage 4 on the UiKit design system, Docs/UI_UX_AUDIT.md). Builds its own
    /// uGUI overlay at runtime: the SETTINGS button (top right) opens a panel that pauses the game. Five categories
    /// (Graphics, Audio, Controls, Gameplay & navigation, Accessibility) of touch-friendly rows; every row drives the real
    /// system behind it, and only settings the game can apply are shown.
    /// Graphics: the profile plus individual overrides (SaveData.graphics) that preview live; Apply saves, Revert goes back
    /// to the values the panel opened with, Close keeps and saves them. Restore defaults asks first.
    /// Time of day, weather, wipers and traffic apply to the current drive only.
    /// </summary>
    public class GameSettingsPanel : MonoBehaviour
    {
        public enum Category { Graphics, Audio, Controls, Gameplay, Accessibility }
        public static readonly string[] CategoryNames = { "Graphics", "Audio", "Controls", "Gameplay & navigation", "Accessibility" };

        /// <summary>One row: its label, its current value text, and the step action (-1 / +1).</summary>
        public sealed class Row { public string label; public Func<string> value; public Action<int> step; public Text valueText; public Category category; public bool toggle; public Func<bool> on; public UiSwitch sw; }

        public static readonly (string name, float hour)[] Times =
            { ("Dawn", 6.4f), ("Morning", 9f), ("Midday", 12.5f), ("Golden hour", 17.4f), ("Sunset", 18.3f), ("Night", 21.5f) };
        static readonly string[] Steering = { "Buttons", "Tilt phone", "Steering wheel" };
        static readonly float[] RenderScales = { 0.5f, 0.6f, 0.7f, 0.75f, 0.8f, 0.85f, 0.9f, 1f };
        static readonly float[] Shadows = { 40f, 60f, 90f, 120f, 150f, 180f, 220f, 260f };
        static readonly int[] Msaa = { 1, 2, 4 };
        static readonly float[] Vegetation = { 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1f };

        public bool IsOpen => panel && panel.activeSelf;
        public IReadOnlyList<Row> Rows => rows;
        public Category Shown { get; private set; } = Category.Graphics;
        /// <summary>True when graphics differ from the values the panel opened with (Apply/Revert enabled).</summary>
        public bool GraphicsChanged => snapQuality != SaveData.Current.graphicsQuality || !Same(snapGfx, SaveData.Current.graphics);

        Canvas canvas; GameObject panel; Font font; bool wasPaused; int timeIndex = 1;
        readonly List<Row> rows = new List<Row>();
        int snapQuality; SaveData.GraphicsOverrides snapGfx = new SaveData.GraphicsOverrides();
        RectTransform list; UiTabs tabs; Text customNote, tipsLabel; Button applyBtn, revertBtn; GameObject keysBtn;
        static UiTheme Th => UiTheme.Current;
        readonly HudHider hud = new HudHider();   // the driving HUD would show through the backdrop

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var dnw = DayNightWeather.I;
            if (dnw) timeIndex = Nearest(dnw.hour);
            BuildRows();
            BuildUi();
            panel.SetActive(false);
        }

        void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            if ((!KeyBindingsPanel.I || !KeyBindingsPanel.I.IsOpen) && KeyBindings.Down(GameKey.Settings)) { if (IsOpen) Close(); else Open(); }
#endif
        }

        public void Open()
        {
            wasPaused = GameManager.I && GameManager.I.Paused;
            GameManager.I?.SetPaused(true);
            if (DayNightWeather.I) timeIndex = Nearest(DayNightWeather.I.hour);   // the hour may have changed elsewhere (N key, tests)
            snapQuality = SaveData.Current.graphicsQuality; snapGfx = SaveData.Current.graphics.Copy();
            panel.SetActive(true); UiFade.Open(panel);
            hud.Hide(canvas);
            ShowCategory(Shown);
        }

        void SetStatusTips() { if (tipsLabel) tipsLabel.text = "Tips on next drive"; }

        /// <summary>Closes the panel, keeping (and saving) every change.</summary>
        public void Close()
        {
            if (KeyBindingsPanel.I && KeyBindingsPanel.I.IsOpen) KeyBindingsPanel.I.Close();
            panel.SetActive(false);
            hud.Restore();
            SaveData.Save();
            if (!wasPaused) GameManager.I?.SetPaused(false);
        }

        /// <summary>Saves the current graphics as the new starting point for Revert.</summary>
        public void ApplyGraphics()
        {
            SaveData.Save(); snapQuality = SaveData.Current.graphicsQuality; snapGfx = SaveData.Current.graphics.Copy();
            RefreshValues(); UiKit.Toast("Graphics settings saved");
        }

        /// <summary>Puts graphics back to the values the panel opened with (or were last applied).</summary>
        public void RevertGraphics()
        {
            SaveData.Current.graphicsQuality = snapQuality; SaveData.Current.graphics = snapGfx.Copy();
            ApplyProfile(); RefreshValues();
        }

        /// <summary>Every setting on this panel back to its default (graphics Auto with no overrides, volumes, steering,
        /// navigation, text and touch size, reduced motion). Session-only rows (time, weather, wipers, traffic) stay.</summary>
        public void RestoreDefaults()
        {
            var s = SaveData.Current; var d = new SaveData();
            s.graphicsQuality = -1; s.graphics.Clear(); ApplyProfile();
            s.masterVolume = d.masterVolume; s.busVolume = d.busVolume; s.environmentVolume = d.environmentVolume; s.uiVolume = d.uiVolume;
            AudioListener.volume = s.masterVolume;
            s.navVoice = d.navVoice; s.steeringMode = d.steeringMode; s.showMinimap = d.showMinimap; SetNorthUp(d.navNorthUp);
            MobileControlsLayout.RefreshAll();
            UiScale.SetText(1f); UiScale.SetTouch(1f); UiTheme.ReducedMotion = false;
            SaveData.Save(); snapQuality = s.graphicsQuality; snapGfx = s.graphics.Copy();
            RefreshValues(); UiKit.Toast("Settings restored to defaults");
        }

        // ---------------- settings
        void BuildRows()
        {
            var s = SaveData.Current;
            // ---- Graphics (the profile, then overrides on top of it)
            Add(Category.Graphics, "Graphics quality",
                () => s.graphicsQuality < 0 ? $"Auto ({MobileQuality.ProfileNames[(int)MobileQuality.Current]})" : MobileQuality.ProfileNames[Mathf.Clamp(s.graphicsQuality, 0, 3)],
                d =>
                {
                    s.graphicsQuality = Wrap(s.graphicsQuality + 1 + d, 5) - 1;   // -1 Auto, 0 Low … 3 Ultra
                    s.graphics.Clear();                                           // a new profile starts clean
                    ApplyProfile();
                });
            Add(Category.Graphics, "Render scale", () => Pct(Eff.renderScale) + Tag(s.graphics.renderScale >= 0),
                d => { s.graphics.renderScale = StepIn(RenderScales, Eff.renderScale, d); ApplyProfile(); });
            Add(Category.Graphics, "Shadow distance", () => $"{Eff.shadowDistance:0} m" + Tag(s.graphics.shadowDistance >= 0),
                d => { s.graphics.shadowDistance = StepIn(Shadows, Eff.shadowDistance, d); ApplyProfile(); });
            Add(Category.Graphics, "Anti-aliasing", () => (Eff.msaa > 1 ? $"MSAA {Eff.msaa}×" : "FXAA") + Tag(s.graphics.msaa >= 0),
                d => { int i = Array.IndexOf(Msaa, Eff.msaa); s.graphics.msaa = Msaa[Wrap((i < 0 ? 0 : i) + d, Msaa.Length)]; ApplyProfile(); });
            AddToggle(Category.Graphics, "Side mirrors (driver's view)", () => MirrorViews.Enabled, v => MirrorViews.Enabled = v);   // brief 4; per device, applies at once
            AddToggle(Category.Graphics, "Bloom", () => Eff.bloom, v => { s.graphics.bloom = v ? 1 : 0; ApplyProfile(); });
            AddToggle(Category.Graphics, "Ambient occlusion (SSAO)", () => Eff.ssao, v => { s.graphics.ssao = v ? 1 : 0; ApplyProfile(); });
            Add(Category.Graphics, "Vegetation density", () => Pct(Eff.forestScale) + Tag(s.graphics.vegetation >= 0),
                d => { s.graphics.vegetation = StepIn(Vegetation, Eff.forestScale, d); ApplyProfile(); });
            Add(Category.Graphics, "Frame-rate limit (phones)", () => $"{MobileQuality.FrameTarget(s.graphics)} fps",
                d => { s.graphics.fpsLimit = MobileQuality.FrameTarget(s.graphics) == 60 ? 30 : 60; ApplyProfile(); });

            // ---- Audio (all wired: master to the listener, the others read live by BusAudioManager)
            Add(Category.Audio, "Master volume", () => Mathf.RoundToInt(s.masterVolume * 100f) + " %", d =>
            {
                s.masterVolume = Mathf.Clamp01(Mathf.Round(s.masterVolume * 10f + d) / 10f);
                AudioListener.volume = s.masterVolume;
            });
            Add(Category.Audio, "Bus and engine", () => Mathf.RoundToInt(s.busVolume * 100f) + " %", d => s.busVolume = Mathf.Clamp01(Mathf.Round(s.busVolume * 10f + d) / 10f));
            Add(Category.Audio, "Environment", () => Mathf.RoundToInt(s.environmentVolume * 100f) + " %", d => s.environmentVolume = Mathf.Clamp01(Mathf.Round(s.environmentVolume * 10f + d) / 10f));
            Add(Category.Audio, "Interface sounds", () => Mathf.RoundToInt(s.uiVolume * 100f) + " %", d => s.uiVolume = Mathf.Clamp01(Mathf.Round(s.uiVolume * 10f + d) / 10f));

            // ---- Controls
            Add(Category.Controls, "Steering", () => Steering[Mathf.Clamp(s.steeringMode, 0, 2)], d =>
            {
                s.steeringMode = Wrap(s.steeringMode + d, 3);
                MobileControlsLayout.RefreshAll();
            });
            AddToggle(Category.Controls, "Automatic gear selection (hold brake for R)", () => BusController.GearAssist, v => BusController.GearAssist = v);   // brief 4; off = manual D/N/R with interlocks
            Add(Category.Controls, "Steering-wheel horn", () => BusAudioManager.WheelHorn == BusAudioManager.HornProfile.Electric ? "Electric" : "Dual tone",
                d => BusAudioManager.WheelHorn = BusAudioManager.WheelHorn == BusAudioManager.HornProfile.Electric ? BusAudioManager.HornProfile.DualTone : BusAudioManager.HornProfile.Electric);   // brief 4; the air horn is separate (T / AIR)
            Add(Category.Controls, "Touch buttons", () => Mathf.RoundToInt(UiScale.Touch * 100f) + " %", d => UiScale.SetTouch(UiScale.Steps[Wrap(StepIndex(UiScale.Touch) + d, UiScale.Steps.Length)]));

            // ---- Gameplay & navigation
            Add(Category.Gameplay, "Time of day", () => Times[timeIndex].name, d =>
            {
                timeIndex = Wrap(timeIndex + d, Times.Length);
                DayNightWeather.I?.SetHour(Times[timeIndex].hour);
            });
            Add(Category.Gameplay, "Weather", () => DayNightWeather.I ? Weather(DayNightWeather.I.weather) : "—", d =>
            {
                var w = DayNightWeather.I; if (!w) return;
                w.SetWeather((DayNightWeather.Weather)Wrap((int)w.weather + d, 3));
            });
            Add(Category.Gameplay, "Wipers", () => BusWipers.ModeNames[(int)BusWipers.CurrentMode], d => BusWipers.CycleMode(d));   // session only (not saved)
            Add(Category.Gameplay, "Traffic", () => TrafficSpawner.DensityNames[(int)TrafficSpawner.Current],
                d => TrafficSpawner.SetDensity((TrafficSpawner.Density)Wrap((int)TrafficSpawner.Current + d, 3)));      // session only (not saved)
            AddToggle(Category.Gameplay, "Navigation voice", () => s.navVoice, v => s.navVoice = v);
            AddToggle(Category.Gameplay, "Minimap", () => s.showMinimap, v => s.showMinimap = v);
            Add(Category.Gameplay, "Map orientation", () => s.navNorthUp ? "North up" : "Heading up", d => SetNorthUp(!s.navNorthUp));

            // ---- Accessibility (P6-05 sizes are per device)
            Add(Category.Accessibility, "Text size", () => Mathf.RoundToInt(UiScale.Text * 100f) + " %", d => UiScale.SetText(UiScale.Steps[Wrap(StepIndex(UiScale.Text) + d, UiScale.Steps.Length)]));
            AddToggle(Category.Accessibility, "Reduced motion", () => UiTheme.ReducedMotion, v => UiTheme.ReducedMotion = v);
        }

        MobileQuality.Settings Eff => MobileQuality.Effective(MobileQuality.Current, SaveData.Current.graphics);
        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + " %";
        static string Tag(bool custom) => custom ? "  ·  custom" : "";
        static float StepIn(float[] steps, float cur, int d)
        {
            int best = 0; for (int i = 1; i < steps.Length; i++) if (Mathf.Abs(steps[i] - cur) < Mathf.Abs(steps[best] - cur)) best = i;
            return steps[Mathf.Clamp(best + d, 0, steps.Length - 1)];
        }
        static bool Same(SaveData.GraphicsOverrides a, SaveData.GraphicsOverrides b) =>
            a.renderScale == b.renderScale && a.shadowDistance == b.shadowDistance && a.msaa == b.msaa && a.bloom == b.bloom && a.ssao == b.ssao && a.vegetation == b.vegetation && a.fpsLimit == b.fpsLimit;

        static void ApplyProfile()
        {
            var s = SaveData.Current;
            var p = s.graphicsQuality < 0 ? MobileQuality.AutoProfile() : (MobileQuality.Profile)Mathf.Clamp(s.graphicsQuality, 0, 3);
            if (MobileQuality.I) MobileQuality.I.Apply(p);
        }

        static void SetNorthUp(bool northUp)
        {
            SaveData.Current.navNorthUp = northUp;
            foreach (var m in FindObjectsByType<NavigationMapView>(FindObjectsSortMode.None)) if (!m.full) m.headingUp = !northUp;
        }

        static int StepIndex(float v) { int best = 0; for (int i = 1; i < UiScale.Steps.Length; i++) if (Mathf.Abs(UiScale.Steps[i] - v) < Mathf.Abs(UiScale.Steps[best] - v)) best = i; return best; }

        static string Weather(DayNightWeather.Weather w) => w == DayNightWeather.Weather.Rain ? "Monsoon rain" : w == DayNightWeather.Weather.Mist ? "Valley mist" : "Clear";
        static int Wrap(int v, int n) => ((v % n) + n) % n;
        static int Nearest(float hour)
        {
            int best = 0; float bd = 99f;
            for (int i = 0; i < Times.Length; i++) { float dd = Mathf.Abs(Mathf.DeltaAngle(hour * 15f, Times[i].hour * 15f)); if (dd < bd) { bd = dd; best = i; } }
            return best;
        }

        void Add(Category c, string label, Func<string> value, Action<int> step) => rows.Add(new Row { category = c, label = label, value = value, step = step });
        void AddToggle(Category c, string label, Func<bool> on, Action<bool> set) =>
            rows.Add(new Row { category = c, label = label, toggle = true, on = on, value = () => on() ? "On" : "Off", step = _ => set(!on()) });

        /// <summary>Steps one row (-1 or +1) as its controls do; used by the buttons and by tests.</summary>
        public void Step(int row, int dir) { rows[row].step(dir); RefreshValues(); }

        void RefreshValues()
        {
            foreach (var r in rows) { if (r.valueText) r.valueText.text = r.value(); if (r.sw) r.sw.Refresh(); }
            if (customNote) customNote.text = SaveData.Current.graphics.Any ? $"Custom: changed from the {MobileQuality.ProfileNames[(int)MobileQuality.Current]} profile" : "Values of the selected profile";
            bool changed = GraphicsChanged;
            if (applyBtn) applyBtn.interactable = changed;
            if (revertBtn) revertBtn.interactable = changed;
        }

        // ---------------- UI
        public void ShowCategory(Category c)
        {
            Shown = c;
            foreach (Transform ch in list) Destroy(ch.gameObject);
            var t = Th;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i]; r.valueText = null; r.sw = null;
                if (r.category != c) continue;
                int idx = i;
                if (r.toggle) { r.sw = UiKit.Switch(list, r.label, r.on, _ => Step(idx, +1)); continue; }
                r.valueText = UiKit.Stepper(list, r.label, r.value, d => Step(idx, d), out var prev, out var next);
                prev.name = "Prev " + r.label; next.name = "Next " + r.label;
            }
            bool gfx = c == Category.Graphics;
            customNote.transform.parent.gameObject.SetActive(gfx); applyBtn.gameObject.SetActive(gfx); revertBtn.gameObject.SetActive(gfx);
            keysBtn.SetActive(c == Category.Controls && !Application.isMobilePlatform);   // keyboard remapping: desktop only
            tipsLabel.transform.parent.gameObject.SetActive(c == Category.Accessibility);
            if (tabs && tabs.Selected != (int)c) tabs.Select((int)c, false);
            RefreshValues();
        }

        void BuildUi()
        {
            var t = Th;
            canvas = UiKit.Canvas(transform, "SettingsCanvas", 510, out var safe);

            var open = MakeButton(canvas.transform, "SETTINGS", Open, new Color(0.06f, 0.09f, 0.08f, 0.8f));
            var or = open.GetComponent<RectTransform>(); or.anchorMin = or.anchorMax = new Vector2(1f, 1f); or.pivot = new Vector2(1f, 1f);
            or.anchoredPosition = new Vector2(-24, -16); or.sizeDelta = new Vector2(190, 52);
            UiScale.KeepSize(or);
            open.gameObject.SetActive(false);   // UI stage 7: the driving HUD keeps only the pause button; this screen opens from the pause menu, the title and its key

            panel = new GameObject("SettingsPanel", typeof(RectTransform)); panel.transform.SetParent(canvas.transform, false);
            UiKit.Fill((RectTransform)panel.transform);
            var scrim = UiKit.Panel(panel.transform, PanelStyle.Ground, "Backdrop"); UiKit.Fill(scrim.rectTransform);
            scrim.color = new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.86f); scrim.raycastTarget = true;
            safe.SetParent(panel.transform, false); UiKit.Fill(safe);

            var body = UiKit.Rect(safe, "Body"); UiKit.Fill(body, 96, 56, 96, 56);
            // left: title and categories
            var nav = UiKit.Rect(body, "Nav"); nav.anchorMin = Vector2.zero; nav.anchorMax = new Vector2(0, 1); nav.pivot = new Vector2(0, 0.5f); nav.sizeDelta = new Vector2(380, 0); nav.anchoredPosition = Vector2.zero;
            UiKit.Column(nav, 10);
            var head = UiKit.Rect(nav, "Head"); UiKit.Row(head, 18, null, TextAnchor.MiddleLeft); UiKit.Size(head, -1, t.touch);
            var back = UiKit.Button(head, "‹", ButtonVariant.Secondary, Close, "Close"); UiKit.Size(back, t.touch, t.touch); UiKit.LabelOf(back).fontSize = 44;
            UiKit.Label(head, "Settings", TextStyle.Display);
            UiKit.Size(UiKit.Rect(nav, "Gap"), -1, 18);
            var tabCol = UiKit.Rect(nav, "Categories"); UiKit.Column(tabCol, 8); UiKit.Size(tabCol, -1, 5 * 80 + 4 * 8);
            var catButtons = new List<Button>();
            for (int i = 0; i < CategoryNames.Length; i++)
            {
                int k = i; var b = UiKit.Button(tabCol, CategoryNames[i], ButtonVariant.Ghost, () => tabs.Select(k), "Tab " + CategoryNames[i]);
                UiKit.Size(b, -1, 80); var l = UiKit.LabelOf(b); l.alignment = TextAnchor.MiddleLeft; l.rectTransform.offsetMin = new Vector2(24, 0); l.fontSize = 22;
                catButtons.Add(b);
            }
            tabs = tabCol.gameObject.AddComponent<UiTabs>(); tabs.Init(catButtons, i => ShowCategory((Category)i));
            UiKit.Size(UiKit.Rect(nav, "Spacer"), -1, 0, -1, 1);
            UiKit.Label(nav, "Only settings the game can apply are shown. Saved on this device. Time, weather, wipers and traffic apply to this drive only.", TextStyle.Caption);

            // right: the section
            var sec = UiKit.Panel(body, PanelStyle.Surface, "Section"); sec.raycastTarget = true;
            sec.rectTransform.anchorMin = Vector2.zero; sec.rectTransform.anchorMax = Vector2.one; sec.rectTransform.offsetMin = new Vector2(420, 0); sec.rectTransform.offsetMax = Vector2.zero;
            var edge = UiKit.Shape(sec.transform, "Border", t.line, t.radiusSheet, 1); UiKit.Fill(edge.rectTransform);
            var col = UiKit.Rect(sec.transform, "Content"); UiKit.Fill(col, 48, 36, 48, 40); UiKit.Column(col, 12);
            var noteRow = UiKit.Rect(col, "Note"); UiKit.Size(noteRow, -1, 40);
            customNote = UiKit.Label(noteRow, "", TextStyle.Label, t.warning); UiKit.Fill(customNote.rectTransform);
            var sv = new GameObject("Rows", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D)); sv.transform.SetParent(col, false);
            UiKit.Size(sv.GetComponent<RectTransform>(), -1, -1, -1, 1);
            list = UiKit.Rect(sv.transform, "List"); list.anchorMin = new Vector2(0, 1); list.anchorMax = new Vector2(1, 1); list.pivot = new Vector2(0.5f, 1); list.offsetMin = list.offsetMax = Vector2.zero;
            UiKit.Column(list, 10); list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = sv.GetComponent<ScrollRect>(); sr.content = list; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped;

            var foot = UiKit.Rect(col, "Footer"); UiKit.Row(foot, 12, null, TextAnchor.MiddleLeft); UiKit.Size(foot, -1, t.touch);
            var defaults = UiKit.Button(foot, "Restore defaults", ButtonVariant.Ghost, () => UiKit.Confirm("Restore default settings?",
                "Graphics go back to Auto, volumes, steering, navigation, text and touch size to their defaults. Your career, money and vehicles are not touched.",
                "Restore", true, RestoreDefaults), "Restore defaults");
            UiKit.Size(defaults, 260, t.touch);
            var keys = UiKit.Button(foot, "Keyboard keys", ButtonVariant.Secondary, () => KeyBindingsPanel.Open(), "Keyboard keys"); UiKit.Size(keys, 260, t.touch); keysBtn = keys.gameObject;
            var tips = UiKit.Button(foot, "Show tips again", ButtonVariant.Secondary, () => { FirstRunTips.ResetSeen(); SetStatusTips(); }, "Show tips again"); UiKit.Size(tips, 280, t.touch);
            tipsLabel = UiKit.LabelOf(tips);
            UiKit.Size(UiKit.Rect(foot, "Spacer"), 0, 0, 1);
            revertBtn = UiKit.Button(foot, "Revert", ButtonVariant.Secondary, RevertGraphics, "Revert"); UiKit.Size(revertBtn, 200, t.touch);
            applyBtn = UiKit.Button(foot, "Apply", ButtonVariant.Primary, ApplyGraphics, "Apply"); UiKit.Size(applyBtn, 240, t.touch);
            ShowCategory(Category.Graphics);
        }

        // HUD opener: restyled with the HUD stage
        Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction act, Color bg, int size = 30)
        {
            var g = new GameObject(label, typeof(Image), typeof(Button)); g.transform.SetParent(parent, false);
            g.GetComponent<Image>().color = bg;
            var b = g.GetComponent<Button>(); b.onClick.AddListener(act);
            var tg = new GameObject("Text", typeof(Text)); tg.transform.SetParent(g.transform, false);
            var t = tg.GetComponent<Text>(); t.font = font; t.fontSize = size; t.color = Color.white; t.alignment = TextAnchor.MiddleCenter; t.text = label; t.raycastTarget = false;
            var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(6, 0); r.offsetMax = new Vector2(-6, 0);
            return b;
        }
    }
}
