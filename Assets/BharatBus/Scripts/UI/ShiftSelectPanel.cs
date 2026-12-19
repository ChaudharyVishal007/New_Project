using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Shift selection (P4-02b): a SHIFTS button (top right, left of SETTINGS) opens a list of the career shifts
    /// (<see cref="ShiftPlan.Catalog"/>). Career tab: shifts above the driver's level are locked and show the level
    /// that opens them. Free drive tab: everything is open (design/gdd/career.md §3.1).
    /// Choosing a shift requests a reload of the scene with that plan; the panel itself changes no game state.
    /// UI strings are English and hard-coded like the rest of the project's UI (no localization system yet).
    /// </summary>
    public class ShiftSelectPanel : MonoBehaviour
    {
        /// <summary>The driver's career level, from the saved XP (P4-03). Replaceable for tests.</summary>
        public static Func<int> LevelSource = () => CareerModel.LevelFor(SaveData.Current.careerXp);

        public bool IsOpen => panel && panel.activeSelf;
        public bool CareerTab { get; private set; } = true;
        /// <summary>For tests: one line per row, "title | state".</summary>
        public IReadOnlyList<string> RowStates => rowStates;
        /// <summary>Called instead of the scene reload when set (tests).</summary>
        public Action<ShiftPlan, bool> OnChosen;

        Canvas canvas; GameObject panel; Font font; bool wasPaused; Text header; Button careerBtn, freeBtn;
        readonly List<(Text title, Text state, Button drive, Image bg)> rows = new List<(Text, Text, Button, Image)>();
        readonly List<string> rowStates = new List<string>();
        static readonly Color Dark = new Color(0.06f, 0.09f, 0.08f, 1f), Mint = new Color(0.39f, 0.75f, 0.64f), Gold = new Color(0.84f, 0.64f, 0.18f),
                              Btn = new Color(0.2f, 0.24f, 0.23f), Row = new Color(0.1f, 0.13f, 0.12f), Locked = new Color(1f, 1f, 1f, 0.4f);

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUi();
            panel.SetActive(false);
        }

        void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            if ((!KeyBindingsPanel.I || !KeyBindingsPanel.I.IsOpen) && KeyBindings.Down(GameKey.Shifts)) { if (IsOpen) Close(); else Open(); }
#endif
        }

        public void Open()
        {
            wasPaused = GameManager.I && GameManager.I.Paused;
            GameManager.I?.SetPaused(true);
            CareerTab = ShiftPlan.CareerMode;
            panel.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            panel.SetActive(false);
            if (!wasPaused) GameManager.I?.SetPaused(false);
        }

        public void SetTab(bool career) { CareerTab = career; Refresh(); }

        /// <summary>Choose the shift at catalog index i (ignored when locked in the career tab).</summary>
        public void Choose(int i)
        {
            var plan = ShiftPlan.Catalog[i];
            if (CareerTab && plan.requiredLevel > LevelSource()) return;
            if (OnChosen != null) { OnChosen(plan, CareerTab); return; }
            ShiftPlan.Current = plan; ShiftPlan.CareerMode = CareerTab;
            GameManager.I?.SetPaused(false);
            SaveData.Save();
            SceneLoader.Load(SceneManager.GetActiveScene().name, plan.title);
        }

        void Refresh()
        {
            int level = LevelSource();
            header.text = CareerTab ? $"Career · level {level}" : "Free drive · everything open, no XP";
            careerBtn.GetComponent<Image>().color = CareerTab ? Mint * 0.7f : Btn;
            freeBtn.GetComponent<Image>().color = CareerTab ? Btn : Mint * 0.7f;
            rowStates.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                var p = ShiftPlan.Catalog[i]; var r = rows[i];
                bool locked = CareerTab && p.requiredLevel > level;
                bool current = p.id == ShiftPlan.Current.id && CareerTab == ShiftPlan.CareerMode;
                r.title.color = locked ? Locked : Color.white;
                r.state.text = locked ? $"Level {p.requiredLevel}" : current ? "Driving now" : "";
                r.state.color = locked ? Locked : Mint;
                r.drive.gameObject.SetActive(!locked);
                rowStates.Add($"{p.title} | {(locked ? "locked " + p.requiredLevel : current ? "current" : "open")}");
            }
        }

        // ---------------- UI
        void BuildUi()
        {
            var cgo = new GameObject("ShiftCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 530;   // above the trip summary (520): choosing the next shift after arriving
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;

            var open = MakeButton(cgo.transform, "SHIFTS", Open, new Color(0.06f, 0.09f, 0.08f, 0.8f));
            var or = open.GetComponent<RectTransform>(); or.anchorMin = or.anchorMax = new Vector2(1f, 1f); or.pivot = new Vector2(1f, 1f);
            or.anchoredPosition = new Vector2(-226, -16); or.sizeDelta = new Vector2(170, 52);   // left of SETTINGS (-24, 190 wide)
            UiScale.KeepSize(or);

            panel = new GameObject("ShiftPanel", typeof(Image)); panel.transform.SetParent(cgo.transform, false);
            panel.GetComponent<Image>().color = Dark;
            Stretch(panel.GetComponent<RectTransform>(), 0.18f, 0.06f, 0.82f, 0.94f, 0, 0, 0, 0);

            var title = MakeText(panel.transform, "SHIFTS", 40, Gold, TextAnchor.UpperLeft);
            Stretch(title.rectTransform, 0, 0.9f, 0.4f, 1f, 32, 0, 0, -16);
            careerBtn = MakeButton(panel.transform, "Career", () => SetTab(true), Btn, 28);
            Stretch(careerBtn.GetComponent<RectTransform>(), 0.5f, 0.905f, 0.72f, 0.975f, 0, 0, 0, 0);
            freeBtn = MakeButton(panel.transform, "Free drive", () => SetTab(false), Btn, 28);
            Stretch(freeBtn.GetComponent<RectTransform>(), 0.74f, 0.905f, 0.96f, 0.975f, 0, 0, 0, 0);
            header = MakeText(panel.transform, "", 24, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft);
            Stretch(header.rectTransform, 0, 0.84f, 1f, 0.9f, 32, 0, -32, 0);

            int n = ShiftPlan.Catalog.Count; float top = 0.835f, h = 0.70f / n;
            for (int i = 0; i < n; i++)
            {
                int idx = i; float y1 = top - i * h, y0 = y1 - h + 0.008f;
                var bg = new GameObject("Row", typeof(Image)).GetComponent<Image>(); bg.transform.SetParent(panel.transform, false); bg.color = Row; bg.raycastTarget = false;
                Stretch(bg.rectTransform, 0.03f, y0, 0.97f, y1, 0, 0, 0, 0);
                var t = MakeText(panel.transform, ShiftPlan.Catalog[i].title, 28, Color.white, TextAnchor.MiddleLeft);
                Stretch(t.rectTransform, 0.03f, y0, 0.62f, y1, 20, 0, 0, 0);
                var st = MakeText(panel.transform, "", 24, Mint, TextAnchor.MiddleRight);
                Stretch(st.rectTransform, 0.6f, y0, 0.8f, y1, 0, 0, -10, 0);
                var drive = MakeButton(panel.transform, "DRIVE", () => Choose(idx), Btn, 26);
                Stretch(drive.GetComponent<RectTransform>(), 0.81f, y0 + 0.006f, 0.96f, y1 - 0.006f, 0, 0, 0, 0);
                rows.Add((t, st, drive, bg));
            }

            var note = MakeText(panel.transform, "Same real road, new conditions. Choosing a shift restarts the drive.", 22, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleLeft);
            Stretch(note.rectTransform, 0, 0.02f, 0.72f, 0.11f, 32, 0, 0, 0);
            var close = MakeButton(panel.transform, "Close", Close, Btn);
            Stretch(close.GetComponent<RectTransform>(), 0.76f, 0.025f, 0.96f, 0.105f, 0, 0, 0, 0);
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
