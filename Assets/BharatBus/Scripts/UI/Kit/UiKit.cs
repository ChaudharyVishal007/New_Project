using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BharatBus.UI
{
    public enum ButtonVariant { Primary, Secondary, Ghost, Danger }
    public enum TextStyle { Hero, Display, H1, H2, H3, Body, Label, Caption, Action }
    public enum PanelStyle { Ground, Surface, Raised, Scrim, Glass }

    /// <summary>
    /// Code-built uGUI components on <see cref="UiTheme"/> tokens (Docs/UI_UX_AUDIT.md §4): every new or redesigned screen
    /// is made from these, so the game has one look. Rounded panels use generated 9-slice sprites (no texture assets);
    /// buttons get press feedback (<see cref="UiPress"/>); text uses the theme fonts. Nothing here touches game state:
    /// callers pass the actions.
    /// </summary>
    public static class UiKit
    {
        public const float RefWidth = 1920f, RefHeight = 1080f;
        static UiTheme T => UiTheme.Current;

        // ---------------------------------------------------------------- canvas and layout
        /// <summary>A screen-space canvas (1920 × 1080 reference, matching height like the existing screens) and its
        /// safe-area root. Backgrounds go on the canvas; controls and text under <paramref name="safe"/>.</summary>
        public static Canvas Canvas(Transform parent, string name, int order, out RectTransform safe)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (parent) go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(RefWidth, RefHeight); sc.matchWidthOrHeight = 1f; sc.referencePixelsPerUnit = 100f;
            safe = Rect(go.transform, "Safe"); Fill(safe); safe.gameObject.AddComponent<SafeAreaFitter>();
            EnsureEventSystem();
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current || UnityEngine.Object.FindFirstObjectByType<EventSystem>()) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Fill(RectTransform r, float l = 0, float b = 0, float rt = 0, float t = 0)
        { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rt, -t); }

        /// <summary>Anchors a rect to a corner/edge point (anchor = pivot) at a size and offset.</summary>
        public static void Place(RectTransform r, Vector2 anchor, Vector2 size, Vector2 offset)
        { r.anchorMin = r.anchorMax = r.pivot = anchor; r.sizeDelta = size; r.anchoredPosition = offset; }

        public static VerticalLayoutGroup Column(RectTransform r, float gap, RectOffset pad = null, TextAnchor align = TextAnchor.UpperLeft, bool expandWidth = true)
        {
            var v = r.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = gap; v.padding = pad ?? new RectOffset(); v.childAlignment = align;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = expandWidth; v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup Row(RectTransform r, float gap, RectOffset pad = null, TextAnchor align = TextAnchor.MiddleLeft, bool expandWidth = false)
        {
            var h = r.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = gap; h.padding = pad ?? new RectOffset(); h.childAlignment = align;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = expandWidth; h.childForceExpandHeight = false;
            return h;
        }

        /// <summary>Fixed or flexible size inside a layout group.</summary>
        public static LayoutElement Size(Component c, float width = -1, float height = -1, float flexW = -1, float flexH = -1)
        {
            var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            if (width >= 0) { le.preferredWidth = width; le.minWidth = width; }
            if (height >= 0) { le.preferredHeight = height; le.minHeight = height; }
            if (flexW >= 0) le.flexibleWidth = flexW; if (flexH >= 0) le.flexibleHeight = flexH;
            return le;
        }

        // ---------------------------------------------------------------- shapes
        static readonly Dictionary<(int r, int stroke), Sprite> sprites = new Dictionary<(int, int), Sprite>();

        /// <summary>A white 9-slice rounded rectangle (filled when stroke is 0, else an outline of that width), cached.</summary>
        public static Sprite Rounded(int radius, int stroke = 0)
        {
            radius = Mathf.Clamp(radius, 1, 64);
            if (sprites.TryGetValue((radius, stroke), out var s) && s) return s;
            int n = radius * 2 + 4; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n]; float c = n * 0.5f, inner = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // signed distance to a rounded square filling the texture, half-size inner, corner radius
                    float qx = Mathf.Abs(x + 0.5f - c) - (inner - radius), qy = Mathf.Abs(y + 0.5f - c) - (inner - radius);
                    float d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    float a = Mathf.Clamp01(0.5f - d);
                    if (stroke > 0) a *= Mathf.Clamp01(d + stroke + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            int b = radius + 1;
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            s.hideFlags = HideFlags.DontSave; sprites[(radius, stroke)] = s;
            return s;
        }

        public static Image Shape(Transform parent, string name, Color color, int radius = 0, int stroke = 0)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>(); img.transform.SetParent(parent, false);
            img.color = color; img.raycastTarget = false;
            if (radius > 0) { img.sprite = Rounded(radius, stroke); img.type = Image.Type.Sliced; }
            return img;
        }

        /// <summary>A themed panel. Scrim blocks clicks to what is behind (modals); the others are opaque surfaces
        /// (in linear colour even a little alpha lets HUD text show through, see TitleMenu).</summary>
        public static Image Panel(Transform parent, PanelStyle style, string name = "Panel")
        {
            var t = T;
            switch (style)
            {
                case PanelStyle.Ground: return Shape(parent, name, t.charcoal);
                case PanelStyle.Surface: { var i = Shape(parent, name, t.graphite, t.radiusSheet); return i; }
                case PanelStyle.Raised: return Shape(parent, name, t.slate, t.radiusCard);
                case PanelStyle.Glass: return Shape(parent, name, new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.82f), t.radiusSheet);
                default: { var i = Shape(parent, name, new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.72f)); i.raycastTarget = true; return i; }
            }
        }

        // ---------------------------------------------------------------- text
        public static Text Label(Transform parent, string text, TextStyle style, Color? color = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = T;
            var g = new GameObject("Text", typeof(RectTransform), typeof(Text)); g.transform.SetParent(parent, false);
            var x = g.GetComponent<Text>(); x.text = text; x.alignment = align; x.raycastTarget = false;
            x.horizontalOverflow = HorizontalWrapMode.Wrap; x.verticalOverflow = VerticalWrapMode.Overflow; x.supportRichText = false;
            (Font f, int size, Color c) = style switch
            {
                TextStyle.Hero => (t.DisplayBoldFont, t.sizeHero, t.text),
                TextStyle.Display => (t.DisplayBoldFont, t.sizeDisplay, t.text),
                TextStyle.H1 => (t.DisplayFont, t.sizeH1, t.text),
                TextStyle.H2 => (t.DisplayFont, t.sizeH2, t.text),
                TextStyle.H3 => (t.BodyFont, t.sizeH3, t.text),
                TextStyle.Action => (t.DisplayBoldFont, t.sizeH2, t.text),
                TextStyle.Label => (t.BodyFont, t.sizeLabel, t.text2),
                TextStyle.Caption => (t.BodyFont, t.sizeCaption, t.text3),
                _ => (t.BodyFont, t.sizeBody, t.text),
            };
            x.font = f; x.fontSize = size; x.color = color ?? c; x.lineSpacing = style <= TextStyle.H2 ? 0.95f : 1.1f;
            if (style == TextStyle.H3) x.fontStyle = FontStyle.Bold;
            return x;
        }

        // ---------------------------------------------------------------- buttons
        /// <summary>A themed button (≥ the theme's touch height when placed in a layout with <see cref="Size"/>).</summary>
        public static Button Button(Transform parent, string label, ButtonVariant variant, UnityAction onClick, string name = null)
        {
            var t = T;
            Color bg, fg, border = Color.clear; TextStyle ts = TextStyle.Body;
            switch (variant)
            {
                case ButtonVariant.Primary: bg = t.accent; fg = t.charcoal; ts = TextStyle.Action; break;
                case ButtonVariant.Danger: bg = new Color(t.danger.r, t.danger.g, t.danger.b, 0.07f); fg = t.danger; border = t.danger; break;
                case ButtonVariant.Ghost: bg = new Color(0, 0, 0, 0); fg = t.text2; break;
                default: bg = t.slate; fg = t.text; border = t.lineStrong; break;
            }
            var img = Shape(parent, name ?? label, bg, t.radiusControl); img.raycastTarget = true;
            if (variant == ButtonVariant.Ghost) img.color = new Color(1, 1, 1, 0.001f);   // invisible but clickable
            if (border.a > 0) { var o = Shape(img.transform, "Border", border, t.radiusControl, 1); Fill(o.rectTransform); }
            var b = img.gameObject.AddComponent<UnityEngine.UI.Button>(); b.targetGraphic = img;
            var cb = b.colors; cb.normalColor = Color.white; cb.highlightedColor = new Color(1.06f, 1.06f, 1.06f); cb.pressedColor = new Color(0.86f, 0.86f, 0.86f);
            cb.selectedColor = cb.highlightedColor; cb.disabledColor = new Color(0.42f, 0.42f, 0.42f, 0.55f);   // grey and faded: alpha alone still reads as active in linear colour cb.fadeDuration = t.pressTime * 0.5f; b.colors = cb;
            if (onClick != null) b.onClick.AddListener(onClick);
            var txt = Label(img.transform, label, ts, fg, TextAnchor.MiddleCenter); Fill(txt.rectTransform, 16, 0, 16, 0);
            if (variant == ButtonVariant.Primary) { txt.text = label.ToUpperInvariant(); }
            img.gameObject.AddComponent<UiPress>();
            return b;
        }

        public static Text LabelOf(UnityEngine.UI.Button b) => b ? b.GetComponentInChildren<Text>(true) : null;

        // ---------------------------------------------------------------- composite controls
        /// <summary>Label + ‹ value › stepper row (replaces dropdowns on touch). Returns the value text.</summary>
        public static Text Stepper(Transform parent, string label, Func<string> value, Action<int> step, out UnityEngine.UI.Button prev, out UnityEngine.UI.Button next)
        {
            var t = T;
            var row = Shape(parent, "Stepper " + label, t.slate, t.radiusControl); Size(row, -1, t.touch);
            var r = row.rectTransform; var h = Row(r, 4, new RectOffset(22, 8, 0, 0), TextAnchor.MiddleLeft);
            var l = Label(r, label, TextStyle.Body); Size(l, -1, t.touch, 1);
            var vt = default(Text);
            prev = Button(r, "‹", ButtonVariant.Ghost, () => { step(-1); vt.text = value(); }, "Prev"); Size(prev, 72, 72);
            LabelOf(prev).fontSize = 34; LabelOf(prev).color = t.text;
            vt = Label(r, value(), TextStyle.Body, t.accent, TextAnchor.MiddleCenter); vt.fontStyle = FontStyle.Bold; Size(vt, 200, t.touch);
            next = Button(r, "›", ButtonVariant.Ghost, () => { step(1); vt.text = value(); }, "Next"); Size(next, 72, 72);
            LabelOf(next).fontSize = 34; LabelOf(next).color = t.text;
            return vt;
        }

        /// <summary>A switch. <paramref name="get"/> reads the real setting; <paramref name="set"/> applies it.</summary>
        public static UiSwitch Switch(Transform parent, string label, Func<bool> get, Action<bool> set)
        {
            var t = T;
            var row = Shape(parent, "Switch " + label, t.slate, t.radiusControl); row.raycastTarget = true; Size(row, -1, t.touch);
            Row(row.rectTransform, 12, new RectOffset(22, 22, 0, 0), TextAnchor.MiddleLeft);
            var l = Label(row.transform, label, TextStyle.Body); Size(l, -1, t.touch, 1);
            var track = Shape(row.transform, "Track", t.lineStrong, 20); Size(track, 76, 40);
            var knob = Shape(track.transform, "Knob", t.charcoal, 16); Place(knob.rectTransform, new Vector2(0, 0.5f), new Vector2(32, 32), new Vector2(4, 0));
            var sw = row.gameObject.AddComponent<UiSwitch>(); sw.Init(track, knob, get, set);
            return sw;
        }

        /// <summary>A labelled slider 0..1 with a value text; reads and writes through the given functions.</summary>
        public static Slider Slider(Transform parent, string label, Func<float> get, Action<float> set, Func<float, string> format)
        {
            var t = T;
            var col = Rect(parent, "Slider " + label); Column(col, 6); Size(col, -1, 92);
            var head = Rect(col, "Head"); Row(head, 8, null, TextAnchor.MiddleLeft); Size(head, -1, 32);
            var l = Label(head, label, TextStyle.Body); Size(l, -1, 32, 1);
            var v = Label(head, format(get()), TextStyle.Body, t.accent, TextAnchor.MiddleRight); v.fontStyle = FontStyle.Bold; Size(v, 140, 32);
            var area = Rect(col, "Area"); Size(area, -1, 48);
            var bgImg = Shape(area, "Track", t.lineStrong, 3); Place(bgImg.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            bgImg.rectTransform.anchorMin = new Vector2(0, 0.5f); bgImg.rectTransform.anchorMax = new Vector2(1, 0.5f); bgImg.rectTransform.sizeDelta = new Vector2(0, 6);
            var fillArea = Rect(area, "Fill Area"); fillArea.anchorMin = new Vector2(0, 0.5f); fillArea.anchorMax = new Vector2(1, 0.5f); fillArea.sizeDelta = new Vector2(0, 6);
            var fill = Shape(fillArea, "Fill", t.accent, 3); fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0, 1); fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Rect(area, "Handle Area"); Fill(handleArea, 18, 0, 18, 0);
            handleArea.anchorMin = new Vector2(0, 0.5f); handleArea.anchorMax = new Vector2(1, 0.5f); handleArea.sizeDelta = new Vector2(-36, 0);   // a round knob, not stretched to the row height
            var handle = Shape(handleArea, "Handle", t.text, 18); handle.raycastTarget = true; handle.rectTransform.sizeDelta = new Vector2(36, 36);
            var s = area.gameObject.AddComponent<UnityEngine.UI.Slider>(); s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight; s.minValue = 0; s.maxValue = 1; s.SetValueWithoutNotify(get());
            s.onValueChanged.AddListener(x => { set(x); v.text = format(get()); });
            return s;
        }

        /// <summary>Segmented tabs; calls <paramref name="pick"/> with the index and marks the selected one.</summary>
        public static UiTabs Tabs(Transform parent, string[] labels, int selected, Action<int> pick, float height = 72f)
        {
            var t = T;
            var bar = Shape(parent, "Tabs", t.charcoal, t.radiusCard); Size(bar, -1, height + 12);
            Row(bar.rectTransform, 6, new RectOffset(6, 6, 6, 6), TextAnchor.MiddleCenter, true);
            var tabs = bar.gameObject.AddComponent<UiTabs>(); var buttons = new List<UnityEngine.UI.Button>();
            for (int i = 0; i < labels.Length; i++)
            {
                int k = i; var b = Button(bar.transform, labels[i], ButtonVariant.Ghost, () => tabs.Select(k), "Tab " + labels[i]);
                Size(b, -1, height, 1); buttons.Add(b);
            }
            tabs.Init(buttons, pick); tabs.Select(selected, false);
            return tabs;
        }

        public static Image Progress(Transform parent, float value01, Color? color = null, float height = 8f)
        {
            var t = T;
            var track = Shape(parent, "Progress", t.lineStrong, 4); Size(track, -1, height);
            var fill = Shape(track.transform, "Fill", color ?? t.accent, 4);
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value01), 1); fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            return fill;
        }

        /// <summary>A card (raised panel) with a title and a line; selected cards get a mint border.</summary>
        public static Image Card(Transform parent, string kicker, string title, string line, bool selected, UnityAction onClick = null)
        {
            var t = T;
            var card = Shape(parent, "Card " + title, t.slate, t.radiusCard); card.raycastTarget = onClick != null;
            if (selected) { var o = Shape(card.transform, "Selected", t.accent, t.radiusCard, 2); Fill(o.rectTransform); }
            var col = Rect(card.transform, "Content"); Fill(col, 20, 16, 20, 16); Column(col, 6);
            if (!string.IsNullOrEmpty(kicker)) Label(col, kicker.ToUpperInvariant(), TextStyle.Caption, selected ? t.accent : t.text3).fontStyle = FontStyle.Bold;
            Label(col, title, TextStyle.H2);
            if (!string.IsNullOrEmpty(line)) Label(col, line, TextStyle.Label);
            if (onClick != null) { var b = card.gameObject.AddComponent<UnityEngine.UI.Button>(); b.targetGraphic = card; b.onClick.AddListener(onClick); card.gameObject.AddComponent<UiPress>(); }
            return card;
        }

        // ---------------------------------------------------------------- overlays
        const int OverlayOrder = 2000;   // above every screen (menus 500–990)
        static Canvas overlay; static RectTransform overlaySafe;
        static RectTransform Overlay()
        {
            if (!overlay) { overlay = Canvas(null, "UiKitOverlay", OverlayOrder, out overlaySafe); UnityEngine.Object.DontDestroyOnLoad(overlay.gameObject); }
            return overlaySafe;
        }

        /// <summary>A confirmation dialog over everything (scrim blocks the screen). Destructive confirms use the danger
        /// style. Works while the game is paused (unscaled time).</summary>
        public static GameObject Confirm(string title, string body, string confirmLabel, bool destructive, Action onConfirm, Action onCancel = null, string cancelLabel = "Cancel")
        {
            var t = T; var root = Overlay();
            var scrim = Panel(root.parent, PanelStyle.Scrim, "Modal"); Fill(scrim.rectTransform);
            var box = Panel(scrim.transform, PanelStyle.Surface, "Dialog"); Place(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(760, 0), Vector2.zero);
            var fit = box.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Column(box.rectTransform, 22, new RectOffset(44, 44, 40, 40));
            Label(box.transform, title, TextStyle.H1);
            var b = Label(box.transform, body, TextStyle.Body, t.text2);
            var row = Rect(box.transform, "Actions"); Row(row, 14, null, TextAnchor.MiddleCenter, true); Size(row, -1, t.touch);
            var go = scrim.gameObject;
            var cancel = Button(row, cancelLabel, ButtonVariant.Secondary, () => { UnityEngine.Object.Destroy(go); onCancel?.Invoke(); }); Size(cancel, -1, t.touch, 1);
            var ok = Button(row, confirmLabel, destructive ? ButtonVariant.Danger : ButtonVariant.Primary, () => { UnityEngine.Object.Destroy(go); onConfirm?.Invoke(); }); Size(ok, -1, t.touch, 1);
            EventSystem.current?.SetSelectedGameObject(cancel.gameObject);   // keyboard / gamepad: the safe choice first
            UiFade.In(go.AddComponent<CanvasGroup>(), t.selectTime);
            return go;
        }

        static GameObject toast;
        /// <summary>A short notification at the top of the screen that fades out after <paramref name="seconds"/>.</summary>
        public static GameObject Toast(string text, float seconds = 2.5f, Color? dot = null)
        {
            var t = T; var root = Overlay();
            if (toast) UnityEngine.Object.Destroy(toast);
            var box = Panel(root, PanelStyle.Glass, "Toast"); Place(box.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, 72), new Vector2(0, -40));
            var edge = Shape(box.transform, "Border", t.lineStrong, t.radiusSheet, 1); Fill(edge.rectTransform); edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var fit = box.gameObject.AddComponent<ContentSizeFitter>(); fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            Row(box.rectTransform, 14, new RectOffset(22, 26, 0, 0), TextAnchor.MiddleCenter);
            var d = Shape(box.transform, "Dot", dot ?? t.accent, 5); Size(d, 10, 10);
            var l = Label(box.transform, text, TextStyle.Body); l.horizontalOverflow = HorizontalWrapMode.Overflow; Size(l, -1, 72);
            toast = box.gameObject;
            var cg = toast.AddComponent<CanvasGroup>(); UiFade.In(cg, t.selectTime); UiFade.OutAfter(cg, seconds, t.screenTime, true);
            return toast;
        }
    }

    /// <summary>Press feedback: scales to 97 % while held (unscaled time; instant with reduced motion).</summary>
    public class UiPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        Coroutine run;
        public void OnPointerDown(PointerEventData e) => To(0.97f);
        public void OnPointerUp(PointerEventData e) => To(1f);
        public void OnPointerExit(PointerEventData e) => To(1f);
        void OnDisable() { transform.localScale = Vector3.one; }
        void To(float s)
        {
            if (!isActiveAndEnabled) return;
            if (run != null) StopCoroutine(run);
            if (UiTheme.ReducedMotion) { transform.localScale = Vector3.one * s; return; }
            run = StartCoroutine(Go(s));
        }
        IEnumerator Go(float s)
        {
            float d = UiTheme.Current.pressTime, t0 = Time.unscaledTime; Vector3 a = transform.localScale, b = Vector3.one * s;
            while (Time.unscaledTime - t0 < d) { transform.localScale = Vector3.Lerp(a, b, UiFade.Ease((Time.unscaledTime - t0) / d)); yield return null; }
            transform.localScale = b; run = null;
        }
    }

    /// <summary>A switch control bound to a real setting.</summary>
    public class UiSwitch : MonoBehaviour, IPointerClickHandler, ISubmitHandler
    {
        Image track, knob; Func<bool> get; Action<bool> set;
        public bool On => get != null && get();
        public void Init(Image track, Image knob, Func<bool> get, Action<bool> set) { this.track = track; this.knob = knob; this.get = get; this.set = set; Refresh(); }
        public void Toggle() { set?.Invoke(!On); Refresh(); }
        public void OnPointerClick(PointerEventData e) => Toggle();
        public void OnSubmit(BaseEventData e) => Toggle();
        public void Refresh()
        {
            var t = UiTheme.Current; bool on = On;
            track.color = on ? t.accent : t.lineStrong; knob.color = on ? t.charcoal : t.text2;
            var r = knob.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(on ? 1 : 0, 0.5f); r.anchoredPosition = new Vector2(on ? -4 : 4, 0);
        }
    }

    /// <summary>Segmented tab bar state.</summary>
    public class UiTabs : MonoBehaviour
    {
        List<UnityEngine.UI.Button> buttons; Action<int> pick;
        public int Selected { get; private set; } = -1;
        public void Init(List<UnityEngine.UI.Button> b, Action<int> p) { buttons = b; pick = p; }
        public void Select(int i, bool notify = true)
        {
            var t = UiTheme.Current; Selected = i;
            for (int k = 0; k < buttons.Count; k++)
            {
                bool on = k == i; var img = buttons[k].targetGraphic as Image;
                img.color = on ? t.slate : new Color(1, 1, 1, 0.001f);
                var l = UiKit.LabelOf(buttons[k]); l.color = on ? t.accent : t.text2; l.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
            }
            if (notify) pick?.Invoke(i);
        }
    }

    /// <summary>Fades on unscaled time (works while paused); instant with reduced motion.</summary>
    public class UiFade : MonoBehaviour
    {
        public static float Ease(float x) { x = Mathf.Clamp01(x); return 1f - Mathf.Pow(1f - x, 3f); }   // ease-out cubic ≈ (0.2, 0, 0, 1)

        public static void In(CanvasGroup g, float d) { if (!g) return; if (UiTheme.ReducedMotion || d <= 0) { g.alpha = 1; return; } g.alpha = 0; Runner(g).StartCoroutine(Run(g, 0, 1, d, 0, false)); }
        public static void OutAfter(CanvasGroup g, float wait, float d, bool destroy) { if (!g) return; Runner(g).StartCoroutine(Run(g, 1, 0, UiTheme.ReducedMotion ? 0 : d, wait, destroy)); }

        /// <summary>UI stage 8: a screen fades in when it opens (screen time, ease-out; instant with reduced motion). Closing stays
        /// instant so the next screen and the HUD come back at once. Adds a CanvasGroup to the panel if it has none.</summary>
        public static void Open(GameObject panel)
        {
            if (!panel) return;
            if (!panel.TryGetComponent(out CanvasGroup g)) g = panel.AddComponent<CanvasGroup>();
            In(g, UiTheme.Current.screenTime);
        }

        static MonoBehaviour Runner(CanvasGroup g) => g.TryGetComponent(out UiFade f) ? f : g.gameObject.AddComponent<UiFade>();
        static IEnumerator Run(CanvasGroup g, float a, float b, float d, float wait, bool destroy)
        {
            float t0 = Time.unscaledTime; while (Time.unscaledTime - t0 < wait) yield return null;
            t0 = Time.unscaledTime;
            while (g && d > 0 && Time.unscaledTime - t0 < d) { g.alpha = Mathf.Lerp(a, b, Ease((Time.unscaledTime - t0) / d)); yield return null; }
            if (!g) yield break;
            g.alpha = b; if (destroy) Destroy(g.gameObject);
        }
    }
}
