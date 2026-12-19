using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Pause menu inside the gameplay scene (P6-01, design/gdd/menus.md §3.4). Opens with Esc / P (BusInput.OnPause) or
    /// the HUD II button: Resume, Restart duty (reloads the current shift), Settings (the existing panel), Menu (back to
    /// the title; reloads the scene). Leaving a career trip this way earns nothing (career GDD §3.2); money already earned
    /// stays. Ignored while the title, tips or another panel already pauses the game. Builds its own UI like the other
    /// panels (code-built uGUI, legacy font); strings are English and hard-coded like the rest of the project's UI.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public bool IsOpen => panel && panel.activeSelf;

        GameObject panel; Font font; GameSettingsPanel settings; BusInput hooked;
        static readonly Color Dark = new Color(0.035f, 0.055f, 0.05f, 1f), Gold = new Color(0.84f, 0.64f, 0.18f),
                              Btn = new Color(0.16f, 0.2f, 0.19f), Go = new Color(0.17f, 0.45f, 0.37f);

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
            // the settings panel opened from here closes back to this menu
            if (IsOpen && settings && settings.IsOpen == panel.transform.GetChild(0).gameObject.activeSelf) panel.transform.GetChild(0).gameObject.SetActive(!settings.IsOpen);
        }

        void OnDestroy() { if (hooked) hooked.OnPause -= Toggle; }

        /// <summary>Opens or closes the pause menu (Esc / P / II).</summary>
        public void Toggle()
        {
            if (!GameManager.I) return;
            if (IsOpen) { Resume(); return; }
            if (GameManager.I.Paused) return;   // the title, tips or another panel already pauses the game
            GameManager.I.SetPaused(true);
            panel.SetActive(true);
            panel.transform.GetChild(0).gameObject.SetActive(true);
        }

        public void Resume()
        {
            if (!IsOpen) return;
            if (settings && settings.IsOpen) settings.Close();
            panel.SetActive(false);
            GameManager.I?.SetPaused(false);
        }

        public void OpenSettings() { settings?.Open(); }

        public void RestartDuty()
        {
            panel.SetActive(false);
            TitleMenu.ShowOnNextLoad = false;
            GameManager.I?.SetPaused(false);
            SceneLoader.Load(SceneManager.GetActiveScene().name, "Restarting duty");
        }

        public void MainMenuButton()
        {
            panel.SetActive(false);
            TitleMenu.ShowOnNextLoad = true;
            GameManager.I?.SetPaused(false);
            SceneLoader.Load(SceneManager.GetActiveScene().name, "Main menu");
        }

        void OnApplicationPause(bool paused)
        {
            // Android: going to the background pauses the drive (and saves, via GameManager)
            if (paused && GameManager.I && !GameManager.I.Paused && (!TitleMenu.I || !TitleMenu.I.IsShowing)) Toggle();
        }

        // ---------------- UI
        void BuildUi()
        {
            var cgo = new GameObject("PauseCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 505;   // above the garage (500), below settings (510)
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;

            var open = MakeButton(cgo.transform, "II", Toggle, new Color(0.06f, 0.09f, 0.08f, 0.8f), 30);
            var or = open.GetComponent<RectTransform>(); or.anchorMin = or.anchorMax = new Vector2(1f, 1f); or.pivot = new Vector2(1f, 1f);
            or.anchoredPosition = new Vector2(-412, -16); or.sizeDelta = new Vector2(80, 52);   // left of SHIFTS (-226, 170 wide)
            UiScale.KeepSize(or);   // P6-05: the top-right HUD row stays at 100 % beside the navigation banner

            panel = new GameObject("PauseShade", typeof(Image)); panel.transform.SetParent(cgo.transform, false);
            panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            Stretch(panel.GetComponent<RectTransform>(), 0, 0, 1, 1, 0, 0, 0, 0);
            var box = new GameObject("PausePanel", typeof(Image)); box.transform.SetParent(panel.transform, false);
            box.GetComponent<Image>().color = Dark;
            Stretch(box.GetComponent<RectTransform>(), 0.36f, 0.2f, 0.64f, 0.8f, 0, 0, 0, 0);

            var title = MakeText(box.transform, "PAUSED", 44, Gold, TextAnchor.UpperCenter);
            Stretch(title.rectTransform, 0, 0.82f, 1, 1, 0, 0, 0, -24);
            var items = new (string, UnityEngine.Events.UnityAction, Color)[]
            { ("Resume", Resume, Go), ("Restart duty", RestartDuty, Btn), ("Settings", OpenSettings, Btn), ("Menu", MainMenuButton, Btn) };
            float y = 0.8f, h = 0.15f, gap = 0.03f;
            foreach (var (label, act, bg) in items)
            {
                var b = MakeButton(box.transform, label, act, bg, 32);
                Stretch(b.GetComponent<RectTransform>(), 0, y - h, 1, y, 48, 0, -48, 0);
                y -= h + gap;
            }
            var note = MakeText(box.transform, "Restart or Menu ends this trip without XP.", 20, new Color(1f, 1f, 1f, 0.5f), TextAnchor.LowerCenter);
            Stretch(note.rectTransform, 0, 0, 1, 0.08f, 24, 12, -24, 0);
            note.resizeTextForBestFit = true; note.resizeTextMinSize = 12; note.resizeTextMaxSize = 20;   // P6-05
        }

        Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction act, Color bg, int size)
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
