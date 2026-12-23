using UnityEngine;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// The start of a drive (user request 2026-12-23): while the engine is off and the bus stands, the screen shows one
    /// large engine start button and nothing else to drive with; the controls and panels appear once the engine runs.
    /// Before the first start even the pause button is hidden; later (engine switched off, out of fuel) it stays, so the
    /// garage and menus can be reached. A bus that rolls with its engine off keeps every control on screen: the brake is
    /// never hidden from a moving bus. Display only; starting goes through <see cref="BusInput"/> like the key.
    /// </summary>
    public class EngineStartHud : MonoBehaviour
    {
        const float SleepKmh = 0.5f, WakeKmh = 2.5f, Size = 320f;
        BusController bus; RectTransform root; CanvasGroup[] controls; Image ring; Text label; GameObject pill; bool ranOnce, applied; float applyT; int shown = -1;
        CanvasGroup pause, cleanView;

        /// <summary>True while only the start button is on screen.</summary>
        public bool Asleep { get; private set; }
        /// <summary>The start button, for tests.</summary>
        public Button StartButton { get; private set; }

        /// <summary>Builds the button inside the safe area; <paramref name="groups"/> are the driving controls to hide.</summary>
        public void Init(BusController b, RectTransform safe, params RectTransform[] groups)
        {
            bus = b; var t = UiTheme.Current; controls = System.Array.ConvertAll(groups, Group);
            root = UiKit.Rect(safe, "EngineStart"); root.anchorMin = root.anchorMax = root.pivot = new Vector2(1f, 0f); root.anchoredPosition = new Vector2(-8, 4); root.sizeDelta = new Vector2(Size, Size + 34);      // bottom right: under the thumb that then finds the accelerator, clear of the bus
            var body = UiKit.Shape(root, "StartEngine", Color.white); var r = body.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f); r.pivot = new Vector2(0.5f, 1f); r.anchoredPosition = Vector2.zero; r.sizeDelta = Vector2.one * Size;
            body.sprite = Resources.Load<Sprite>("UI/start_button"); body.type = Image.Type.Simple; body.raycastTarget = true;      // Tools/Blender/build_start_button.py
            ring = UiKit.Shape(body.transform, "Ring", Color.white); ring.sprite = Resources.Load<Sprite>("UI/start_ring"); UiKit.Fill(ring.rectTransform);
            StartButton = body.gameObject.AddComponent<Button>(); StartButton.transition = Selectable.Transition.None; StartButton.navigation = new Navigation { mode = Navigation.Mode.None };
            StartButton.onClick.AddListener(() => { if (bus && bus.Engine == BusController.EngineState.Off) BusInput.I?.Engine(); if (UnityEngine.EventSystems.EventSystem.current) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null); });
            body.gameObject.AddComponent<UiPress>();
            var plate = UiKit.Shape(root, "Label", new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.78f), 22); pill = plate.gameObject; UiKit.Place(plate.rectTransform, new Vector2(0.5f, 0f), new Vector2(150, 40), new Vector2(0, 6));
            label = UiKit.Label(plate.transform, "", TextStyle.H3, null, TextAnchor.MiddleCenter); label.font = t.DisplayBoldFont; label.fontSize = 28; UiKit.Fill(label.rectTransform);
            Update();
        }

        static CanvasGroup Group(Component c) => c.TryGetComponent(out CanvasGroup g) ? g : c.gameObject.AddComponent<CanvasGroup>();
        static void Show(CanvasGroup g, bool on) { if (!g) return; g.alpha = on ? 1f : 0f; g.blocksRaycasts = g.interactable = on; }

        void Update()
        {
            if (!bus || !root) return;
            var e = bus.Engine; bool running = e == BusController.EngineState.Running;
            bool sleep = !running && (Asleep ? bus.SpeedKmh < WakeKmh : e == BusController.EngineState.Off && bus.SpeedKmh < SleepKmh);
            if (running) ranOnce = true;
            // panels of other canvases are built during the first seconds: apply again until they are all there
            applyT -= Time.unscaledDeltaTime;
            if (!applied || sleep != Asleep || (sleep && Time.timeSinceLevelLoad < 6f && applyT <= 0f)) { Asleep = sleep; applied = true; applyT = 0.5f; Apply(); }
            if (!Asleep) return;
            bool cranking = e == BusController.EngineState.Starting; int s = cranking ? 1 : 0;
            if (s != shown) { shown = s; label.text = cranking ? "Starting…" : $"Key  {KeyBindings.Name(GameKey.Engine)}"; pill.SetActive(cranking || !Application.isMobilePlatform); }      // the button itself says ENGINE START
            // ready: breathing green ring; cranking: amber
            float glow = cranking || UiTheme.ReducedMotion ? 1f : 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 3f);
            var c = cranking ? UiTheme.Current.warning : UiTheme.Current.accent; c.a = glow; ring.color = c;
        }

        void Apply()
        {
            root.gameObject.SetActive(Asleep); shown = -1;
            foreach (var g in controls) Show(g, !Asleep);
            HudPanels.SetAsleep(Asleep);
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (b.name == "II") pause = Group(b); else if (b.name == "CleanView") cleanView = Group(b); }
            Show(pause, !Asleep || ranOnce); Show(cleanView, !Asleep);
        }

        void OnDestroy() => HudPanels.SetAsleep(false);
    }
}
