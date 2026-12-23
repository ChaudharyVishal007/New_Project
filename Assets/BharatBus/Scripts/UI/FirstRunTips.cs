using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// First-run tips (P6-01, design/gdd/menus.md §3.5): six short cards on the first drive after the title closes, shown
    /// once (PlayerPrefs <see cref="Key"/>, not SaveData) and again after Settings → Show tips again. The game is paused
    /// while a card shows. Strings are English and hard-coded like the rest of the project's UI.
    /// </summary>
    public class FirstRunTips : MonoBehaviour
    {
        public const string Key = "bharatbus_tips_seen_v1";
        /// <summary>Tests and automation: no tips this session.</summary>
        public static bool SuppressSession;
        public static FirstRunTips I { get; private set; }

        public bool IsShowing => panel && panel.activeSelf;
        public int Card { get; private set; }

        /// <summary>(title, body), with the current keyboard bindings (KeyBindings); touch controls are on screen.</summary>
        public static (string title, string body)[] Cards
        {
            get
            {
                string K(GameKey k) => KeyBindings.Name(k);
                return new[]
                {
                    ("Steering", $"Steer with the on-screen wheel, tilt or arrow buttons (choose in Settings), or {K(GameKey.SteerLeft)} / {K(GameKey.SteerRight)} on a keyboard. Hill roads are narrow: slow down before the bends."),
                    ("Accelerate, brake, reverse", $"Right pedal or {K(GameKey.Accelerate)} to accelerate, left pedal or {K(GameKey.Brake)} to brake. Pick D to drive, N for neutral or R to reverse with the gear switch ({K(GameKey.SelectorUp)} / {K(GameKey.SelectorDown)}); stop the bus before changing direction. {K(GameKey.Handbrake)} is the handbrake."),
                    ("Doors and stops", $"Stop beside a bus stop and open the doors (door button or {K(GameKey.Door)}). Passengers board and leave only while the bus is stopped with the doors open. Close them before you drive off."),
                    ("Indicators, horn, lights", $"Indicate before turns and stops ({K(GameKey.IndicatorLeft)} / {K(GameKey.IndicatorRight)}, {K(GameKey.Hazard)} for hazards). Horn: {K(GameKey.Horn)}. Lights: {K(GameKey.Lights)}. Engine on / off: {K(GameKey.Engine)}."),
                    ("Navigation", "The map shows the route, the next stop and the next turn; a chime sounds before every junction and hairpin. Arrive at the destination stand to finish the trip."),
                    ("Garage and shifts", $"GARAGE: choose a bus, paint it and service it. SHIFTS: pick a career shift or free drive. Pause with the II button, Esc or {K(GameKey.Pause)}. Keys and text size: Settings."),
                };
            }
        }

        GameObject panel; Text title, body, page; Button next; Font font; bool pausedByTips;

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUi();
            panel.SetActive(false);
        }

        public static bool Seen => PlayerPrefs.GetInt(Key, 0) == 1;
        /// <summary>Settings → Show tips again: the cards come back on the next drive start (or now, during a drive).</summary>
        public static void ResetSeen() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); SuppressSession = false; }

        /// <summary>Shows the cards if they have not been seen (and not suppressed).</summary>
        public void MaybeShow()
        {
            if (SuppressSession || Seen || IsShowing || !panel) return;
            Card = 0; panel.SetActive(true);
            pausedByTips = GameManager.I && !GameManager.I.Paused;
            if (pausedByTips) GameManager.I.SetPaused(true);
            Show();
        }

        public void Next() { if (Card < Cards.Length - 1) { Card++; Show(); } else Finish(); }
        public void Finish() { PlayerPrefs.SetInt(Key, 1); PlayerPrefs.Save(); Hide(); }

        public void Hide()
        {
            if (!IsShowing) return;
            panel.SetActive(false);
            if (pausedByTips) GameManager.I?.SetPaused(false);
            pausedByTips = false;
        }

        void Show()
        {
            title.text = Cards[Card].title; body.text = Cards[Card].body; page.text = $"{Card + 1} / {Cards.Length}";
            next.GetComponentInChildren<Text>().text = Card < Cards.Length - 1 ? "Next" : "Start driving";
        }

        void BuildUi()
        {
            var cgo = new GameObject("TipsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 535;
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            panel = new GameObject("TipCard", typeof(Image)); panel.transform.SetParent(cgo.transform, false);
            panel.GetComponent<Image>().color = new Color(0.035f, 0.055f, 0.05f, 1f);
            Stretch(panel.GetComponent<RectTransform>(), 0.2f, 0.2f, 0.8f, 0.78f, 0, 0, 0, 0);   // P6-05: room for 150 % text at 16:9
            title = MakeText(panel.transform, "", 40, new Color(0.84f, 0.64f, 0.18f), TextAnchor.UpperLeft);
            Stretch(title.rectTransform, 0, 0.78f, 0.8f, 1f, 36, 0, 0, -24);
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 24; title.resizeTextMaxSize = 40;   // P6-05: fits at large text sizes
            page = MakeText(panel.transform, "", 24, new Color(1f, 1f, 1f, 0.5f), TextAnchor.UpperRight);
            Stretch(page.rectTransform, 0.75f, 0.8f, 1f, 1f, 0, 0, -36, -30);
            body = MakeText(panel.transform, "", 30, Color.white, TextAnchor.UpperLeft);
            Stretch(body.rectTransform, 0, 0.24f, 1f, 0.8f, 36, 0, -36, 0);
            body.resizeTextForBestFit = true; body.resizeTextMinSize = 22; body.resizeTextMaxSize = 30;   // last resort: the longest card on a narrow screen
            var skip = MakeButton(panel.transform, "Skip tips", Finish, new Color(0.16f, 0.2f, 0.19f), 28);
            Stretch(skip.GetComponent<RectTransform>(), 0.04f, 0.04f, 0.4f, 0.2f, 0, 0, 0, 0);
            next = MakeButton(panel.transform, "Next", Next, new Color(0.17f, 0.45f, 0.37f), 30);
            Stretch(next.GetComponent<RectTransform>(), 0.56f, 0.04f, 0.96f, 0.2f, 0, 0, 0, 0);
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
