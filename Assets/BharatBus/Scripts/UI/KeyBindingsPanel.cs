using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Keyboard keys panel (P6-05, design/gdd/accessibility.md §3.3), opened from Settings. Lists every
    /// <see cref="GameKey"/> with its key; pick one, press a key (Escape cancels); a conflict swaps the two actions'
    /// keys (<see cref="KeyBindings.Set"/>). Reset to defaults restores all. Created on first use; code-built uGUI like the
    /// other panels; strings are English and hard-coded like the rest of the project's UI.
    /// </summary>
    public class KeyBindingsPanel : MonoBehaviour
    {
        public static KeyBindingsPanel I { get; private set; }
        public bool IsOpen => panel && panel.activeSelf;
        /// <summary>The action waiting for a key, or -1.</summary>
        public int Picking { get; private set; } = -1;

        GameObject panel; Font font; Text status;
        readonly List<Text> keyTexts = new List<Text>();
        static readonly KeyCode[] AllKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
        static readonly Color Dark = new Color(0.035f, 0.055f, 0.05f, 1f), Gold = new Color(0.84f, 0.64f, 0.18f), Mint = new Color(0.39f, 0.75f, 0.64f),
                              Btn = new Color(0.16f, 0.2f, 0.19f), Pick = new Color(0.55f, 0.42f, 0.1f);

        /// <summary>Opens the panel, creating it in the scene if needed.</summary>
        public static KeyBindingsPanel Open()
        {
            if (!I) I = new GameObject("KeyBindingsPanel").AddComponent<KeyBindingsPanel>();
            I.Build(); I.panel.SetActive(true); I.Picking = -1; I.Refresh();
            return I;
        }

        public void Close() { Picking = -1; if (panel) panel.SetActive(false); }

        /// <summary>Waits for the next key for action <paramref name="i"/>.</summary>
        public void StartPick(int i) { Picking = i; Refresh(); }

        /// <summary>Binds a key to the action being picked (also used by tests).</summary>
        public bool Assign(KeyCode c)
        {
            if (Picking < 0) return false;
            var k = (GameKey)Picking;
            if (c == KeyCode.Escape) { Picking = -1; Refresh(); return false; }
            if (!KeyBindings.Bindable(c)) { status.text = $"{KeyBindings.Name(c)} cannot be bound (fixed or not a keyboard key)."; return false; }
            var before = new KeyCode[KeyBindings.Count]; for (int j = 0; j < before.Length; j++) before[j] = KeyBindings.Get((GameKey)j);
            KeyBindings.Set(k, c); Picking = -1;
            string swapped = "";
            for (int j = 0; j < before.Length; j++) if (j != (int)k && before[j] != KeyBindings.Get((GameKey)j)) swapped = $"  ({KeyBindings.Label((GameKey)j)} moved to {KeyBindings.Name((GameKey)j)})";
            Refresh(); status.text = $"{KeyBindings.Label(k)}: {KeyBindings.Name(c)}{swapped}";
            return true;
        }

        public void ResetDefaults() { KeyBindings.ResetDefaults(); Picking = -1; Refresh(); status.text = "Default keys restored."; }

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        void Update()
        {
            if (!IsOpen || Picking < 0 || !Input.anyKeyDown) return;
            foreach (var c in AllKeys)
                if (c < KeyCode.Mouse0 && Input.GetKeyDown(c)) { Assign(c); break; }
        }

        void Refresh()
        {
            for (int i = 0; i < keyTexts.Count; i++)
            {
                bool p = i == Picking;
                keyTexts[i].text = p ? "press a key…" : KeyBindings.Name((GameKey)i);
                keyTexts[i].transform.parent.GetComponent<Image>().color = p ? Pick : Btn;
            }
            if (status) status.text = Picking >= 0 ? $"Press a key for {KeyBindings.Label((GameKey)Picking)} (Escape cancels)" : "Arrow keys, Escape and F2 / F3 always work as well.";
        }

        void Build()
        {
            if (panel) return;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cgo = new GameObject("KeysCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 515;   // above Settings (510)
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            panel = new GameObject("KeysPanel", typeof(Image)); panel.transform.SetParent(cgo.transform, false);
            panel.GetComponent<Image>().color = Dark;
            Stretch(panel.GetComponent<RectTransform>(), 0.12f, 0.06f, 0.88f, 0.94f, 0, 0, 0, 0);
            var title = MakeText(panel.transform, "KEYBOARD KEYS", 40, Gold, TextAnchor.UpperLeft);
            Stretch(title.rectTransform, 0, 0.9f, 0.6f, 1f, 32, 0, 0, -16);
            int n = KeyBindings.Count, perCol = (n + 1) / 2; float top = 0.88f, h = 0.72f / perCol;
            for (int i = 0; i < n; i++)
            {
                int idx = i, col = i / perCol, row = i % perCol; float x0 = col == 0 ? 0.03f : 0.52f, y1 = top - row * h, y0 = y1 - h + 0.01f;
                var label = MakeText(panel.transform, KeyBindings.Label((GameKey)i), 26, Color.white, TextAnchor.MiddleLeft);
                Stretch(label.rectTransform, x0, y0, x0 + 0.26f, y1, 8, 0, 0, 0);
                var b = MakeButton(panel.transform, "", () => StartPick(idx), Btn, 26);
                Stretch(b.GetComponent<RectTransform>(), x0 + 0.27f, y0, x0 + 0.45f, y1, 0, 0, 0, 0);
                keyTexts.Add(b.GetComponentInChildren<Text>());
            }
            status = MakeText(panel.transform, "", 22, Mint, TextAnchor.MiddleLeft);
            Stretch(status.rectTransform, 0, 0.02f, 0.5f, 0.12f, 32, 0, 0, 0);
            var reset = MakeButton(panel.transform, "Reset to defaults", ResetDefaults, Btn, 24);
            Stretch(reset.GetComponent<RectTransform>(), 0.52f, 0.025f, 0.75f, 0.11f, 0, 0, 0, 0);
            var close = MakeButton(panel.transform, "Close", Close, Btn, 28);
            Stretch(close.GetComponent<RectTransform>(), 0.77f, 0.025f, 0.97f, 0.11f, 0, 0, 0, 0);
            UiScale.Apply();
        }

        Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction act, Color bg, int size)
        {
            var g = new GameObject(string.IsNullOrEmpty(label) ? "Key" : label, typeof(Image), typeof(Button)); g.transform.SetParent(parent, false);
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
