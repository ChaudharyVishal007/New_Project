using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// The D / N / R switch on the driving screen, bottom right (user request 2026-12-23: the driver picks the direction).
    /// Click a letter or use the selector keys; the highlight slides to the position the bus really is in, so a refused
    /// request (R while moving) never lights. Hidden while the touch controls show, which have their own D / N / R buttons.
    /// Requests go through <see cref="BusInput.SelectorPick"/>; BusController applies them with its interlocks.
    /// </summary>
    public class GearSelectorHud : MonoBehaviour
    {
        const float Cell = 92f, Pad = 10f;
        static readonly BusController.Selector[] Order = { BusController.Selector.D, BusController.Selector.N, BusController.Selector.R };
        BusController bus; MobileControlsLayout touch; GameObject root; RectTransform thumb; Image thumbImage; readonly Text[] letters = new Text[3];

        /// <summary>True while the switch is on screen.</summary>
        public bool Visible => root && root.activeInHierarchy;
        /// <summary>For tests: the button of one position.</summary>
        public Button ButtonFor(BusController.Selector s) => root.transform.Find("Track/Gear" + s).GetComponent<Button>();
        /// <summary>The position under the highlight (nearest while it slides).</summary>
        public BusController.Selector Shown => Order[Mathf.Clamp(Mathf.RoundToInt((thumb.anchoredPosition.x - Pad) / Cell), 0, 2)];

        void Start()
        {
            bus = FindFirstObjectByType<BusController>(); touch = FindFirstObjectByType<MobileControlsLayout>();
            Build(); thumb.anchoredPosition = new Vector2(TargetX, 0); Refresh();
        }

        float TargetX => Pad + Cell * System.Array.IndexOf(Order, bus ? bus.Selected : BusController.Selector.N);

        void Update()
        {
            if (!root) return;
            bool show = !(touch && touch.touchRoot && touch.touchRoot.activeInHierarchy);
            if (root.activeSelf != show) root.SetActive(show);
            if (!show || !bus) return;
            float x = thumb.anchoredPosition.x, to = TargetX;
            if (x != to) thumb.anchoredPosition = new Vector2(UiTheme.ReducedMotion ? to : Mathf.MoveTowards(x, to, Cell * 9f * Time.unscaledDeltaTime), 0);
            Refresh();
        }

        void Refresh()
        {
            var t = UiTheme.Current; bool ready = bus && bus.Engine == BusController.EngineState.Running; var sel = bus ? bus.Selected : BusController.Selector.N;
            thumbImage.color = !ready ? t.slate : sel == BusController.Selector.R ? t.warning : sel == BusController.Selector.N ? t.text : t.accent;
            for (int i = 0; i < 3; i++) letters[i].color = Order[i] == sel ? (ready ? t.charcoal : t.text) : ready ? t.text : t.text3;
        }

        void Build()
        {
            var t = UiTheme.Current; UiKit.Canvas(transform, "GearSelectorCanvas", 12, out var safe);
            var card = UiKit.Panel(safe, PanelStyle.Glass, "GearSelector"); root = card.gameObject; card.raycastTarget = true;
            UiKit.Place(card.rectTransform, new Vector2(1, 0), new Vector2(Cell * 3 + Pad * 2, Cell + Pad * 2 + 34), new Vector2(-36, 44));
            var edge = UiKit.Shape(card.transform, "Border", t.lineStrong, t.radiusSheet, 1); UiKit.Fill(edge.rectTransform);
            var track = UiKit.Rect(card.transform, "Track"); UiKit.Place(track, new Vector2(0, 0), new Vector2(Cell * 3 + Pad * 2, Cell), new Vector2(0, Pad));
            thumbImage = UiKit.Shape(track, "Thumb", t.accent, t.radiusCard); thumb = thumbImage.rectTransform;
            thumb.anchorMin = thumb.anchorMax = thumb.pivot = new Vector2(0, 0); thumb.sizeDelta = new Vector2(Cell, Cell);
            for (int i = 0; i < 3; i++)
            {
                var s = Order[i]; var hit = UiKit.Shape(track, "Gear" + s, Color.clear); hit.raycastTarget = true; var r = hit.rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 0); r.sizeDelta = new Vector2(Cell, Cell); r.anchoredPosition = new Vector2(Pad + Cell * i, 0);
                var b = hit.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() =>
                {
                    if (BusInput.I) BusInput.I.SelectorPick(s);
                    if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);      // otherwise Space (handbrake) would press the button again
                });
                letters[i] = UiKit.Label(hit.transform, s.ToString(), TextStyle.Display, null, TextAnchor.MiddleCenter); letters[i].font = t.DisplayBoldFont; letters[i].fontSize = 52; UiKit.Fill(letters[i].rectTransform);
            }
            var cap = UiKit.Label(card.transform, $"GEAR   {KeyBindings.Name(GameKey.SelectorUp)} / {KeyBindings.Name(GameKey.SelectorDown)}", TextStyle.Caption, t.text2, TextAnchor.MiddleCenter);
            UiKit.Place(cap.rectTransform, new Vector2(0.5f, 1), new Vector2(Cell * 3, 28), new Vector2(0, -8));
        }
    }
}
