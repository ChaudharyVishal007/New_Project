using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BharatBus.Mods;

namespace BharatBus
{
    /// <summary>
    /// Title menu drawn over the Kangra scene (P6-01, design/gdd/menus.md): shown on the first load of the scene in an
    /// app session and after Menu in the pause menu. While it shows, the game is paused, the HUD canvases are hidden and
    /// the camera circles the bus (unscaled time). Drive starts the current shift; Career / Free drive / Garage /
    /// Settings open the existing panels (the title hides while one is open and returns when it closes); Quit saves and
    /// quits. The menu requests actions only; it owns no game state. UI strings are English and hard-coded like the rest
    /// of the project's UI (no localization system yet).
    /// </summary>
    [DefaultExecutionOrder(200)]   // after the panels and the camera have started
    public class TitleMenu : MonoBehaviour
    {
        /// <summary>Show the title on the next scene load (true at app start; set by the pause menu's Menu).</summary>
        public static bool ShowOnNextLoad = true;
        /// <summary>Tests and automation: never show the title in this session (see <see cref="Dismiss"/>).</summary>
        public static bool Suppressed;
        public static TitleMenu I { get; private set; }

        [Tooltip("Title camera: degrees per second around the bus, distance and height (m)")]
        public float orbitDegPerSec = 6f, orbitRadius = 18f, orbitHeight = 6f;

        public bool IsShowing => inMenu;
        /// <summary>For tests: the visible button labels, top to bottom.</summary>
        public IReadOnlyList<string> Buttons => labels;

        bool inMenu; float angle;
        GameObject panel; Text info; Font font; Canvas canvas;
        BusCamera busCam; Camera cam; Transform bus;
        ShiftSelectPanel shifts; GarageMenu garage; GameSettingsPanel settings;
        readonly List<Canvas> hidden = new List<Canvas>();
        readonly List<string> labels = new List<string>();
        static readonly Color Dark = new Color(0.035f, 0.055f, 0.05f, 1f), Mint = new Color(0.39f, 0.75f, 0.64f), Gold = new Color(0.84f, 0.64f, 0.18f),
                              Btn = new Color(0.16f, 0.2f, 0.19f), Go = new Color(0.17f, 0.45f, 0.37f);

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            shifts = FindFirstObjectByType<ShiftSelectPanel>(); garage = FindFirstObjectByType<GarageMenu>(); settings = FindFirstObjectByType<GameSettingsPanel>();
            BuildUi();
            panel.SetActive(false);
            bool show = ShowOnNextLoad && !Suppressed;
            ShowOnNextLoad = false;
            if (show) Show(); else FirstRunTips.I?.MaybeShow();
        }

        /// <summary>Shows the title: pause, hide the HUD, orbit camera.</summary>
        public void Show()
        {
            if (inMenu) return;
            inMenu = true;
            GameManager.I?.SetPaused(true);
            var bc = FindFirstObjectByType<BusController>(); bus = bc ? bc.transform : null;
            busCam = FindFirstObjectByType<BusCamera>(); cam = Camera.main;
            if (busCam) busCam.enabled = false;
            angle = bus ? bus.eulerAngles.y + 150f : 0f;
            hidden.Clear();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c != canvas && c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < 500) { c.enabled = false; hidden.Add(c); }
            panel.SetActive(true);
            Refresh();
        }

        /// <summary>Drive: close the title and start the current shift.</summary>
        public void Drive()
        {
            if (!inMenu) return;
            inMenu = false;
            panel.SetActive(false);
            foreach (var c in hidden) if (c) c.enabled = true;
            hidden.Clear();
            if (busCam) busCam.enabled = true;
            GameManager.I?.SetPaused(false);
            FirstRunTips.I?.MaybeShow();
        }

        public void Career() { if (!shifts) return; shifts.Open(); shifts.SetTab(true); }
        public void FreeDrive() { if (!shifts) return; shifts.Open(); shifts.SetTab(false); }
        public void Garage() { garage?.Open(); }
        public void Settings() { settings?.Open(); }
        public void Quit() { SaveData.Save(); Application.Quit(); }

        /// <summary>Tests and automation: close the title if it shows and never show it (or the tips) again this session.</summary>
        public static void Dismiss()
        {
            Suppressed = true; FirstRunTips.SuppressSession = true;
            if (I && I.inMenu) I.Drive();
            FirstRunTips.I?.Hide();
        }

        void Update()
        {
            if (!inMenu) return;
            bool sub = (shifts && shifts.IsOpen) || (garage && garage.IsOpen) || (settings && settings.IsOpen);
            if (panel.activeSelf == sub) { panel.SetActive(!sub); if (!sub) Refresh(); }
            if (GameManager.I && !GameManager.I.Paused) GameManager.I.SetPaused(true);   // a panel closed with its own unpause
            if (cam && bus && !sub)
            {
                angle += orbitDegPerSec * Time.unscaledDeltaTime;
                var pos = bus.position + Quaternion.Euler(0f, angle, 0f) * Vector3.back * orbitRadius + Vector3.up * orbitHeight;
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(bus.position + Vector3.up * 1.5f - pos, Vector3.up));
            }
        }

        void Refresh()
        {
            if (!info) return;
            var s = SaveData.Current; int lv = CareerModel.LevelFor(s.careerXp);
            info.text = $"Level {lv} · {CareerModel.Title(lv)}   ·   {Compat.INR(s.money)}\nNext duty: {ShiftPlan.Current.title}{(ShiftPlan.CareerMode ? "" : " (free drive)")}";
        }

        // ---------------- UI
        void BuildUi()
        {
            var cgo = new GameObject("TitleCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 540;   // above every panel; hides while one is open
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;

            panel = new GameObject("TitlePanel", typeof(RectTransform)); panel.transform.SetParent(cgo.transform, false);
            Stretch((RectTransform)panel.transform, 0, 0, 1, 1, 0, 0, 0, 0);
            var shade = new GameObject("Shade", typeof(Image)).GetComponent<Image>(); shade.transform.SetParent(panel.transform, false);
            shade.color = new Color(0f, 0f, 0f, 0.25f); shade.raycastTarget = true;   // blocks clicks on the HUD buttons behind
            Stretch(shade.rectTransform, 0, 0, 1, 1, 0, 0, 0, 0);
            var col = new GameObject("Column", typeof(Image)).GetComponent<Image>(); col.transform.SetParent(panel.transform, false);
            col.color = Dark;   // opaque: in linear colour even a little alpha lets the HUD text behind show through
            Stretch(col.rectTransform, 0, 0, 0.36f, 1, 0, 0, 0, 0);

            var title = MakeText(col.transform, "BHARAT BUS\nSIMULATOR", 64, Gold, TextAnchor.UpperLeft);
            Stretch(title.rectTransform, 0, 0.76f, 1, 0.95f, 56, 0, -24, 0);
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 36; title.resizeTextMaxSize = 64;   // P6-05: headings shrink to fit at large text sizes
            var sub = MakeText(col.transform, "Dharamshala · Kangra · Himachal Pradesh", 26, new Color(1f, 1f, 1f, 0.7f), TextAnchor.UpperLeft);
            Stretch(sub.rectTransform, 0, 0.71f, 1, 0.76f, 56, 0, -24, 0);
            sub.resizeTextForBestFit = true; sub.resizeTextMinSize = 16; sub.resizeTextMaxSize = 26;
            info = MakeText(col.transform, "", 24, Mint, TextAnchor.UpperLeft);
            Stretch(info.rectTransform, 0, 0.62f, 1, 0.705f, 56, 0, -24, 0);

            var items = new (string label, UnityEngine.Events.UnityAction act, Color bg)[]
            {
                ("DRIVE", Drive, Go), ("Career shifts", Career, Btn), ("Free drive", FreeDrive, Btn),
                ("Garage", Garage, Btn), ("Settings", Settings, Btn), ("Quit", Quit, Btn),
            };
            float y = 0.595f, h = 0.075f, gap = 0.012f;
            labels.Clear();
            foreach (var (label, act, bg) in items)
            {
                var b = MakeButton(col.transform, label, act, bg, label == "DRIVE" ? 36 : 30);
                Stretch(b.GetComponent<RectTransform>(), 0, y - h, 1, y, 56, 0, -56, 0);
                labels.Add(label); y -= h + gap;
            }
            var credits = MakeText(col.transform, "Map data © OpenStreetMap contributors (ODbL) · Buildings © Microsoft (ODbL) · Elevation © DLR/Airbus, Copernicus", 16, new Color(1f, 1f, 1f, 0.45f), TextAnchor.LowerLeft);
            Stretch(credits.rectTransform, 0, 0.015f, 1, 0.08f, 56, 0, -24, 0);
            credits.resizeTextForBestFit = true; credits.resizeTextMinSize = 10; credits.resizeTextMaxSize = 16;   // P6-05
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
