using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// The D / N / R gear lever on the driving screen (user request 2026-12-23: the driver picks the direction by hand).
    /// The gate and lever pictures are our own Blender model (Tools/Blender/build_gear_selector_icon.py). One slim strip: the knob rides over the letters
    /// and shows the selected one in a lit ring; up is forward (D), down is backward (R). Tap a letter, drag the knob, or use
    /// the selector keys; a word (DRIVE, NEUTRAL, REVERSE) shows for a moment after each change. The lever rests where the bus really is, so a refused request (R while moving)
    /// slides back and never lights. Bottom right, or above the pedals with the touch controls. Built by HudTouchLayout.
    /// Requests go through <see cref="BusInput.SelectorPick"/>; BusController applies them with its interlocks.
    /// </summary>
    public class GearSelectorHud : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        const float PicW = 168f, PicH = 488f, PicStep = 128.56f, Scale = 82f / 140f;      // measured in the pictures; the strip is 82 units wide on screen
        static readonly string[] Words = { "DRIVE", "NEUTRAL", "REVERSE" };
        static readonly BusController.Selector[] Order = { BusController.Selector.D, BusController.Selector.N, BusController.Selector.R };
        BusController bus; MobileControlsLayout touch; HudTouchLayout layout; RectTransform root, lever; GameObject caption; Image light; Text knobLetter, word; CanvasGroup wordGroup; float wordT; int lastSel = -1;
        readonly Text[] letters = new Text[3];
        float at = 1f; bool dragging; int layoutKey = -1;      // at: lever position, 0 = D, 1 = N, 2 = R

        /// <summary>True while the lever is on screen.</summary>
        public bool Visible => root && root.gameObject.activeInHierarchy;
        /// <summary>For tests: the button of one position.</summary>
        public Button ButtonFor(BusController.Selector s) => root.Find("Gear" + s).GetComponent<Button>();
        /// <summary>The position the lever is at (nearest while it slides).</summary>
        public BusController.Selector Shown => Order[Mathf.Clamp(Mathf.RoundToInt(at), 0, 2)];
        /// <summary>The gate's rectangle, for layout tests.</summary>
        public RectTransform Gate => root;

        int Target => System.Array.IndexOf(Order, bus ? bus.Selected : BusController.Selector.N);
        bool TouchOn => touch && touch.touchRoot && touch.touchRoot.activeInHierarchy;

        void Start()
        {
            bus = FindFirstObjectByType<BusController>(); touch = FindFirstObjectByType<MobileControlsLayout>();
            Build(); at = Target; Place(); Refresh();
        }

        void Update()
        {
            if (!root) return;
            Place();
            if (!dragging && at != Target) at = UiTheme.ReducedMotion ? Target : Mathf.MoveTowards(at, Target, 9f * Time.unscaledDeltaTime);
            lever.anchoredPosition = new Vector2(0, (1f - at) * PicStep);
            Refresh();
        }

        /// <summary>Puts the gate where the current controls leave room; does work only when that changes.</summary>
        void Place()
        {
            if (!layout) layout = touch ? touch.GetComponent<HudTouchLayout>() : null;
            float b = TouchOn && layout ? layout.SwitchBase : 0f; int key = (int)b; bool tight = layout && layout.Tight; if (key == layoutKey) return; layoutKey = key; bool t = key > 0;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(1, 0);
            root.anchoredPosition = t ? new Vector2(-24, tight ? b : b + 27) : new Vector2(-24, 52);      // touch: right edge, above the pedals with a clear gap
            root.localScale = Vector3.one * (Scale * (tight ? HudTouchLayout.TightScale : 1f)); caption.SetActive(!t);
        }

        void Refresh()
        {
            var t = UiTheme.Current; bool ready = bus && bus.Engine == BusController.EngineState.Running; int sel = Target, near = Mathf.Clamp(Mathf.RoundToInt(at), 0, 2);
            var c = !ready ? t.text3 : near == 2 ? t.warning : near == 1 ? t.text : t.accent;
            light.color = knobLetter.color = c; knobLetter.text = Order[near].ToString();
            for (int i = 0; i < 3; i++) { letters[i].enabled = Mathf.Abs(at - i) > 0.45f; letters[i].color = ready ? t.text2 : t.text3; }
            if (sel != lastSel) { if (lastSel >= 0) wordT = 1.8f; lastSel = sel; word.text = Words[sel]; word.color = sel == 2 ? t.warning : sel == 1 ? t.text : t.accent; }
            wordT -= Time.unscaledDeltaTime; wordGroup.alpha = Mathf.Clamp01(wordT / 0.3f);
        }

        public void OnBeginDrag(PointerEventData e) => dragging = true;
        public void OnDrag(PointerEventData e)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, e.position, null, out var p)) at = Mathf.Clamp(1f - (p.y - root.rect.center.y) / PicStep, 0f, 2f);
        }
        public void OnEndDrag(PointerEventData e) { dragging = false; Tap(Shown); }

        const float NeutralMaxKmh = 10f;

        /// <summary>A press on the screen lever: N by a stray thumb at speed would let the bus roll free downhill, so it is
        /// refused there (the keys still allow it; R is refused by the bus itself).</summary>
        void Tap(BusController.Selector s)
        {
            if (s == BusController.Selector.N && bus && bus.Selected != s && bus.SpeedKmh > NeutralMaxKmh) { GameManager.I?.Message("Slow down to select N", MsgKind.Warn); return; }
            Pick(s);
        }

        static void Pick(BusController.Selector s)
        {
            if (BusInput.I) BusInput.I.SelectorPick(s);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);      // otherwise Space (handbrake) would press the button again
        }

        void Build()
        {
            var t = UiTheme.Current; 
            var gate = Picture(transform, "GearSelector", "UI/gear_gate"); gate.raycastTarget = true; root = gate.rectTransform; root.localScale = Vector3.one * Scale;
            for (int i = 0; i < 3; i++) letters[i] = Letter(root, Order[i].ToString(), new Vector2(0, (1 - i) * PicStep), 62);
            lever = Picture(root, "Lever", "UI/gear_lever").rectTransform; Centre(lever, Vector2.zero, new Vector2(PicW, PicH));
            light = Picture(lever, "Light", "UI/gear_light"); Centre(light.rectTransform, Vector2.zero, new Vector2(PicW, PicH));
            knobLetter = Letter(lever, "N", Vector2.zero, 62);
            for (int i = 0; i < 3; i++)      // on top: thirds of the strip, the arrows belong to D and R
            {
                var s = Order[i]; float h = i == 1 ? PicStep : (PicH - PicStep) / 2, y = i == 1 ? 0 : (1 - i) * (PicStep + h) / 2;
                var hit = UiKit.Shape(root, "Gear" + s, Color.clear); hit.raycastTarget = true; Centre(hit.rectTransform, new Vector2(0, y), new Vector2(PicW, h));
                var b = hit.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => Tap(s));
            }
            var pill = UiKit.Shape(root, "Word", new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.82f), 16); Centre(pill.rectTransform, new Vector2(0, PicH / 2 + 26), new Vector2(180, 52));
            wordGroup = pill.gameObject.AddComponent<CanvasGroup>(); wordGroup.alpha = 0; wordGroup.blocksRaycasts = false;
            word = UiKit.Label(pill.transform, "", TextStyle.Label, null, TextAnchor.MiddleCenter); word.font = t.DisplayBoldFont; word.fontSize = 38; UiKit.Fill(word.rectTransform);
            var cap = UiKit.Label(root, $"{KeyBindings.Name(GameKey.SelectorUp)} / {KeyBindings.Name(GameKey.SelectorDown)}", TextStyle.Caption, t.text, TextAnchor.MiddleCenter);
            cap.fontSize = 30; Centre(cap.rectTransform, new Vector2(0, -PicH / 2 - 14), new Vector2(PicW, 40)); caption = cap.gameObject;
        }

        static Text Letter(Transform parent, string s, Vector2 at, int size)
        {
            var l = UiKit.Label(parent, s, TextStyle.Display, null, TextAnchor.MiddleCenter); l.font = UiTheme.Current.DisplayBoldFont; l.fontSize = size; l.raycastTarget = false;
            l.horizontalOverflow = HorizontalWrapMode.Overflow; l.verticalOverflow = VerticalWrapMode.Overflow; Centre(l.rectTransform, at, new Vector2(90, 90)); return l;
        }

        static Image Picture(Transform parent, string name, string resource)
        {
            var img = UiKit.Shape(parent, name, Color.white); img.sprite = Resources.Load<Sprite>(resource); img.rectTransform.sizeDelta = new Vector2(PicW, PicH); return img;
        }
        static void Centre(RectTransform r, Vector2 at, Vector2 size) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = at; r.sizeDelta = size; }
    }
}
