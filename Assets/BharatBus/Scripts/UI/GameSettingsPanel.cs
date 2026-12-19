using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// In-game settings (P1-02). The shipping build has no menu scene, so like the garage this builds its own uGUI overlay
    /// at runtime: a SETTINGS button (top right) opens a panel that pauses the game. Touch-friendly "< value >" rows.
    /// Graphics, navigation voice, volume and steering are saved (existing SaveData fields); time of day and weather apply
    /// to the current session only (persisting them would change the save schema).
    /// </summary>
    public class GameSettingsPanel : MonoBehaviour
    {
        /// <summary>One "< value >" row: its label, its current value text, and the step action (-1 / +1).</summary>
        public sealed class Row { public string label; public Func<string> value; public Action<int> step; public Text valueText; }

        public static readonly (string name, float hour)[] Times =
            { ("Dawn", 6.4f), ("Morning", 9f), ("Midday", 12.5f), ("Golden hour", 17.4f), ("Sunset", 18.3f), ("Night", 21.5f) };
        static readonly string[] Steering = { "Buttons", "Tilt phone", "Steering wheel" };

        public bool IsOpen => panel && panel.activeSelf;
        public IReadOnlyList<Row> Rows => rows;

        Canvas canvas; GameObject panel; Font font; bool wasPaused; int timeIndex = 1;
        readonly List<Row> rows = new List<Row>();
        // Dark is opaque: a translucent panel lets the HUD show through over the HDR scene.
        static readonly Color Dark = new Color(0.06f, 0.09f, 0.08f, 1f), Mint = new Color(0.39f, 0.75f, 0.64f), Gold = new Color(0.84f, 0.64f, 0.18f),
                              Btn = new Color(0.2f, 0.24f, 0.23f);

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
            panel.SetActive(true);
            RefreshValues();
        }

        Text tipsLabel;
        void SetStatusTips() { if (tipsLabel) tipsLabel.text = "Tips on next drive"; }

        public void Close()
        {
            if (KeyBindingsPanel.I && KeyBindingsPanel.I.IsOpen) KeyBindingsPanel.I.Close();
            panel.SetActive(false);
            SaveData.Save();
            if (!wasPaused) GameManager.I?.SetPaused(false);
        }

        // ---------------- settings
        void BuildRows()
        {
            var s = SaveData.Current;
            Add("Graphics quality",
                () => s.graphicsQuality < 0 ? $"Auto ({MobileQuality.ProfileNames[(int)MobileQuality.Current]})" : MobileQuality.ProfileNames[Mathf.Clamp(s.graphicsQuality, 0, 3)],
                d =>
                {
                    s.graphicsQuality = Wrap(s.graphicsQuality + 1 + d, 5) - 1;   // -1 Auto, 0 Low … 3 Ultra
                    var p = s.graphicsQuality < 0 ? MobileQuality.AutoProfile() : (MobileQuality.Profile)s.graphicsQuality;
                    if (MobileQuality.I) MobileQuality.I.Apply(p);
                });
            Add("Time of day", () => Times[timeIndex].name, d =>
            {
                timeIndex = Wrap(timeIndex + d, Times.Length);
                DayNightWeather.I?.SetHour(Times[timeIndex].hour);
            });
            Add("Weather", () => DayNightWeather.I ? Weather(DayNightWeather.I.weather) : "—", d =>
            {
                var w = DayNightWeather.I; if (!w) return;
                w.SetWeather((DayNightWeather.Weather)Wrap((int)w.weather + d, 3));
            });
            Add("Wipers", () => BusWipers.ModeNames[(int)BusWipers.CurrentMode], d => BusWipers.CycleMode(d));   // session only (not saved)
            Add("Traffic", () => TrafficSpawner.DensityNames[(int)TrafficSpawner.Current],
                d => TrafficSpawner.SetDensity((TrafficSpawner.Density)Wrap((int)TrafficSpawner.Current + d, 3)));      // session only (not saved)
            Add("Navigation voice", () => s.navVoice ? "On" : "Off", d => s.navVoice = !s.navVoice);
            Add("Master volume", () => Mathf.RoundToInt(s.masterVolume * 100f) + " %", d =>
            {
                s.masterVolume = Mathf.Clamp01(Mathf.Round(s.masterVolume * 10f + d) / 10f);
                AudioListener.volume = s.masterVolume;
            });
            Add("Steering", () => Steering[Mathf.Clamp(s.steeringMode, 0, 2)], d =>
            {
                s.steeringMode = Wrap(s.steeringMode + d, 3);
                MobileControlsLayout.RefreshAll();
            });
            // P6-05 (design/gdd/accessibility.md): per-device display sizes (PlayerPrefs)
            Add("Text size", () => Mathf.RoundToInt(UiScale.Text * 100f) + " %", d => UiScale.SetText(UiScale.Steps[Wrap(StepIndex(UiScale.Text) + d, UiScale.Steps.Length)]));
            Add("Touch buttons", () => Mathf.RoundToInt(UiScale.Touch * 100f) + " %", d => UiScale.SetTouch(UiScale.Steps[Wrap(StepIndex(UiScale.Touch) + d, UiScale.Steps.Length)]));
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

        void Add(string label, Func<string> value, Action<int> step) => rows.Add(new Row { label = label, value = value, step = step });

        /// <summary>Steps one row (-1 or +1) as the < > buttons do; used by the buttons and by tests.</summary>
        public void Step(int row, int dir) { rows[row].step(dir); RefreshValues(); }

        void RefreshValues() { foreach (var r in rows) if (r.valueText) r.valueText.text = r.value(); }

        // ---------------- UI
        void BuildUi()
        {
            var cgo = new GameObject("SettingsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 510;
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;

            var open = MakeButton(cgo.transform, "SETTINGS", Open, new Color(0.06f, 0.09f, 0.08f, 0.8f));
            var or = open.GetComponent<RectTransform>(); or.anchorMin = or.anchorMax = new Vector2(1f, 1f); or.pivot = new Vector2(1f, 1f);
            or.anchoredPosition = new Vector2(-24, -16); or.sizeDelta = new Vector2(190, 52);
            UiScale.KeepSize(or);

            panel = new GameObject("SettingsPanel", typeof(Image)); panel.transform.SetParent(cgo.transform, false);
            panel.GetComponent<Image>().color = Dark;
            Stretch(panel.GetComponent<RectTransform>(), 0.22f, 0.1f, 0.78f, 0.9f, 0, 0, 0, 0);

            var title = MakeText(panel.transform, "SETTINGS", 40, Gold, TextAnchor.UpperLeft);
            Stretch(title.rectTransform, 0, 0.88f, 1f, 1f, 32, 0, -32, -16);

            float top = 0.86f, h = Mathf.Min(0.105f, 0.73f / Mathf.Max(1, rows.Count));   // rows end above the note
            for (int i = 0; i < rows.Count; i++)
            {
                int idx = i; float y1 = top - i * h, y0 = y1 - h + 0.012f;
                var label = MakeText(panel.transform, rows[i].label, 30, Color.white, TextAnchor.MiddleLeft);
                Stretch(label.rectTransform, 0, y0, 0.42f, y1, 32, 0, 0, 0);
                var prev = MakeButton(panel.transform, "<", () => Step(idx, -1), Btn, 44);
                { var pt = prev.GetComponentInChildren<Text>(); pt.resizeTextForBestFit = true; pt.resizeTextMinSize = 20; pt.resizeTextMaxSize = 44; }   // P6-05: fits its row at large text sizes
                Stretch(prev.GetComponent<RectTransform>(), 0.43f, y0, 0.53f, y1, 0, 0, 0, 0);
                var val = MakeText(panel.transform, "", 30, Mint, TextAnchor.MiddleCenter);
                Stretch(val.rectTransform, 0.53f, y0, 0.86f, y1, 6, 0, -6, 0);
                rows[i].valueText = val;
                var next = MakeButton(panel.transform, ">", () => Step(idx, +1), Btn, 44);
                { var nt = next.GetComponentInChildren<Text>(); nt.resizeTextForBestFit = true; nt.resizeTextMinSize = 20; nt.resizeTextMaxSize = 44; }
                Stretch(next.GetComponent<RectTransform>(), 0.86f, y0, 0.96f, y1, 0, 0, 0, 0);
            }

            var note = MakeText(panel.transform, "Time of day, weather, wipers and traffic apply to this drive only.", 20, new Color(1f, 1f, 1f, 0.55f), TextAnchor.UpperRight);
            Stretch(note.rectTransform, 0.42f, 0.88f, 1f, 1f, 0, 0, -32, -20);
            // P6-05: keyboard remapping
            var keys = MakeButton(panel.transform, "Keyboard keys", () => KeyBindingsPanel.Open(), Btn, 24);
            Stretch(keys.GetComponent<RectTransform>(), 0.04f, 0.02f, 0.3f, 0.12f, 0, 0, 0, 0);
            // P6-01: the first-run tips come back on the next drive start
            var tips = MakeButton(panel.transform, "Show tips again", () => { FirstRunTips.ResetSeen(); SetStatusTips(); }, Btn, 24);
            Stretch(tips.GetComponent<RectTransform>(), 0.32f, 0.02f, 0.62f, 0.12f, 0, 0, 0, 0);
            tipsLabel = tips.GetComponentInChildren<Text>();
            var close = MakeButton(panel.transform, "Close", Close, Btn);
            Stretch(close.GetComponent<RectTransform>(), 0.64f, 0.02f, 0.96f, 0.12f, 0, 0, 0, 0);
        }

        Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction act, Color bg, int size = 30)
        {
            var g = new GameObject(label, typeof(Image), typeof(Button)); g.transform.SetParent(parent, false);
            g.GetComponent<Image>().color = bg;
            var b = g.GetComponent<Button>(); b.onClick.AddListener(act);
            var t = MakeText(g.transform, label, size, Color.white, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform, 0, 0, 1, 1, 6, 0, -6, 0);
            return b;
        }

        Text MakeText(Transform parent, string s, int size, Color c, TextAnchor a)
        {
            var g = new GameObject("Text", typeof(Text)); g.transform.SetParent(parent, false);
            var t = g.GetComponent<Text>(); t.font = font; t.fontSize = size; t.color = c; t.alignment = a; t.text = s;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform r, float x0, float y0, float x1, float y1, float l, float b, float rgt, float top)
        { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(rgt, top); }
    }
}
