using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// Lays out the driving controls that the Android builder puts in the scene (canvas <c>MobileUI</c>) as 3D dashboard
    /// buttons (compact layout, user request 2026-12-23; UI stage 7 before that). Two groups inside the safe area:
    ///   Touch    – steering wheel with the horn in its hub (or arrows / tilt), indicators, brake and accelerator: phones only
    ///   Switches – lights, parking brake and engine off, and a tray with hazard, wipers, high beam, fog and air horn; camera (top
    ///              right); the doors button, which shows only when the bus is (nearly) standing or the doors are open; the gear
    ///              lever: always there, so they can be clicked on a computer too
    /// The controls keep their own components and wiring (MobileButton, SteeringWheelUI, Button events). A button lights
    /// while its function is on, from the real state. Display only: never changes game state. Strings are English and
    /// hard-coded (no localisation system yet).
    /// </summary>
    public class HudTouchLayout : MonoBehaviour
    {
        /// <summary>Controls moved off the HUD (pause menu / settings have them).</summary>
        public static readonly string[] Removed = { "Reset", "Graphics", "SteerMode" };
        const float Size = 100f, Step = 108f, WheelSize = 330f, WideWheel = 370f, DoorSpeedKmh = 3f;

        struct Toggle { public string name; public HudSprites.Layers layers; public Color colour; public System.Func<bool> on; public bool lit; }
        readonly List<Toggle> toggles = new List<Toggle>();
        BusController bus; BusLights lights; BusDoor door; BusWipers wipers; BusAudioManager audioMgr; MobileControlsLayout controls; bool blinkOn; float refreshT;
        RectTransform touch, switches, tray, doorButton, column; GameObject engineLabel;
        readonly Dictionary<string, Transform> items = new Dictionary<string, Transform>(); readonly Dictionary<string, RectTransform> trayLabels = new Dictionary<string, RectTransform>(); Text doorLabel; HudSprites.Layers more; int placed = -1;
        static UiTheme Th => UiTheme.Current;
        /// <summary>For tests: the names of the controls that are lit now.</summary>
        public IEnumerable<string> LitNames { get { foreach (var t in toggles) if (t.lit) yield return t.name; } }
        public bool Applied { get; private set; }
        /// <summary>The group that is on screen with and without touch controls.</summary>
        public RectTransform Switches => switches;
        /// <summary>Height of the lower edge of the gear lever and switches above the screen's bottom while the pedals are on screen; 0 without them.</summary>
        public float SwitchBase { get; private set; }
        /// <summary>True with large buttons on a phone: pedals and gear lever shrink a little and the engine switch moves into the tray.</summary>
        public bool Tight { get; private set; }
        public const float TightScale = 0.85f;
        /// <summary>The engine start screen (only the start button while the engine is off).</summary>
        public EngineStartHud Starter { get; private set; }
        public bool TrayOpen => tray && tray.gameObject.activeSelf;
        /// <summary>Opens or closes the tray with the rarely used switches.</summary>
        public void ToggleTray() { if (!tray) return; tray.gameObject.SetActive(!TrayOpen); more.symbol.sprite = HudSprites.Get(TrayOpen ? "close" : "more"); refreshT = 0f; }

        void Start()
        {
            bus = FindFirstObjectByType<BusController>(); controls = GetComponent<MobileControlsLayout>();
            lights = bus ? bus.GetComponent<BusLights>() : FindFirstObjectByType<BusLights>();
            door = bus ? bus.GetComponent<BusDoor>() : FindFirstObjectByType<BusDoor>();
            wipers = FindFirstObjectByType<BusWipers>(); audioMgr = bus ? bus.GetComponent<BusAudioManager>() : null;
            if (lights) lights.OnBlink += Blink;
            Apply();
        }

        void OnDestroy() { if (lights) lights.OnBlink -= Blink; }
        void Blink(bool on) => blinkOn = on;

        bool touchShown;
        void Update()
        {
            refreshT -= Time.unscaledDeltaTime;
            if (!Applied) return;
            bool shown = touch.gameObject.activeInHierarchy; if (shown != touchShown) { touchShown = shown; refreshT = 0f; }      // touch controls just appeared: arrange now, not up to 0.1 s later
            if (refreshT > 0f) return;
            refreshT = 0.1f;
            Arrange();
            for (int i = 0; i < toggles.Count; i++)
            {
                var t = toggles[i]; bool on = t.on != null && t.on();
                if (on == t.lit) continue;
                t.lit = on; toggles[i] = t; HudSprites.Paint(t.layers, on, t.colour);
            }
            bool open = door && door.IsOpenCommanded, show = door && (open || !bus || bus.SpeedKmh < DoorSpeedKmh);
            if (doorButton.gameObject.activeSelf != show) doorButton.gameObject.SetActive(show);
            bool standing = !Tight && bus && bus.Engine == BusController.EngineState.Running && bus.SpeedKmh < DoorSpeedKmh; if (engineLabel.activeSelf != standing) engineLabel.SetActive(standing);
            string want = open ? "Close doors" : "Open doors"; if (doorLabel.text != want) doorLabel.text = want;
        }

        void Apply()
        {
            if (Applied) return;
            touch = transform.Find("Touch") as RectTransform; if (!touch) return;
            Applied = true; var t = Th;
            // safe area: everything but the canvas itself moves under it
            var safe = UiKit.Rect(transform, "Safe"); UiKit.Fill(safe); safe.gameObject.AddComponent<SafeAreaFitter>();
            switches = UiKit.Rect(safe, "Switches"); UiKit.Fill(switches);
            foreach (var n in new[] { "Touch", "Toast", "MapAttribution" }) { var c = transform.Find(n); if (c) c.SetParent(safe, false); }
            foreach (var n in Removed) { var c = touch.Find(n); if (c) c.gameObject.SetActive(false); }

            // ---- phone: steering (one of three modes) with the horn, indicators above it, pedals
            var wheel = touch.Find("SteeringWheel"); if (wheel) { var i = wheel.GetComponent<Image>(); i.sprite = HudSprites.Get("wheel"); i.color = Color.white; Place(wheel, Vector2.zero, new Vector2(44, 32) + Vector2.one * WheelSize / 2, Vector2.one * WheelSize); }
            var arrows = touch.Find("Arrows");
            if (arrows) { Round(arrows.Find("SteerLeft"), "left", null, t.accent); Round(arrows.Find("SteerRight"), "right", null, t.accent); Place(arrows.Find("SteerLeft"), Vector2.zero, new Vector2(124, 112), Vector2.one * 160); Place(arrows.Find("SteerRight"), Vector2.zero, new Vector2(294, 112), Vector2.one * 160); }
            foreach (Transform c in touch)
                if (c.GetComponent<Text>() && !c.GetComponent<Button>()) { var tx = c.GetComponent<Text>(); tx.font = t.BodyFont; tx.color = t.text; Place(c, Vector2.zero, new Vector2(209, 92), new Vector2(360, 60)); }
            Round(touch.Find("Horn"), "horn", null, t.accent);
            Round(touch.Find("IndicatorLeft"), "left", () => Ind(-1), t.accent); Round(touch.Find("IndicatorRight"), "right", () => Ind(1), t.accent);
            Place(touch.Find("IndicatorLeft"), Vector2.zero, new Vector2(94, 452), Vector2.one * Size); Place(touch.Find("IndicatorRight"), Vector2.zero, new Vector2(324, 452), Vector2.one * Size);
            Pedal(touch.Find("Accelerator"), "accelerator", new Vector2(-98, 158), new Vector2(131, 252), new Vector4(-12, -32, -32, -24)); Pedal(touch.Find("Brake"), "brake", new Vector2(-280, 142), new Vector2(152, 220), new Vector4(-36, -32, -12, -24));

            // ---- always: a column of three beside the gear lever; the tray opens to its left. Lights lowest: a slip from the brake does no harm there
            column = UiKit.Rect(switches, "Column"); column.anchorMin = column.anchorMax = column.pivot = new Vector2(1, 0); column.sizeDelta = Vector2.zero;
            Move("Handbrake", "park", column, new Vector2(1, 0), new Vector2(-160, 82 + Step), () => BusInput.I && BusInput.I.Handbrake, t.danger);
            Move("Lights", "lights", column, new Vector2(1, 0), new Vector2(-160, 82), () => lights && lights.Mode != BusLights.LightMode.Off, t.accent);
            var mb = Make("More", ToggleTray); more = Round(mb, "more", null, t.accent); items["More"] = mb;
            var panel = UiKit.Panel(column, PanelStyle.Glass, "Tray"); tray = panel.rectTransform; panel.raycastTarget = true;
            tray.anchorMin = tray.anchorMax = tray.pivot = new Vector2(1, 0); tray.sizeDelta = new Vector2(424, 316); tray.anchoredPosition = new Vector2(-222, 32);
            Make("Wipers", () => BusInput.I?.Wipers()); Make("HighBeam", () => BusInput.I?.HighBeam()); Make("Fog", () => BusInput.I?.FogLights());
            if (!touch.Find("AirHorn")) { var ah = new GameObject("AirHorn", typeof(RectTransform), typeof(Image), typeof(MobileButton)); ah.transform.SetParent(touch, false); ah.GetComponent<MobileButton>().action = MobileButton.Action.AirHorn; }
            InTray("Hazard", "hazard", "Hazard", () => lights && lights.Hazard, t.warning);
            InTray("Wipers", "wiper", "Wiper", () => wipers && wipers.WantSweep, t.accent);      // lit while the wipers are meant to sweep (Auto: only in rain)
            InTray("HighBeam", "high", "High beam", () => lights && lights.HighBeam, t.accent);
            InTray("Fog", "fog", "Fog lamp", () => lights && lights.FogLights, t.accent);
            InTray("AirHorn", "airhorn", "Air horn", () => audioMgr && audioMgr.AirHornActive, t.accent);
            // engine: on screen above the other switches (its name shows while the bus stands); refused while driving
            Move("Engine", "engine", column, new Vector2(1, 0), new Vector2(-160, 82 + Step * 3), () => bus && bus.Engine == BusController.EngineState.Running, t.accent);
            if (items.TryGetValue("Engine", out var engineButton) && engineButton.TryGetComponent(out Button eb)) { eb.onClick = new Button.ButtonClickedEvent(); eb.onClick.AddListener(EngineTap); }
            var ep = UiKit.Shape(column, "EngineLabel", new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.78f), 24); engineLabel = ep.gameObject; Place(ep.transform, new Vector2(1, 0), new Vector2(-292, 82 + Step * 3), new Vector2(148, 48)); ep.raycastTarget = false;
            var el = UiKit.Label(ep.transform, "Engine off", TextStyle.Label, null, TextAnchor.MiddleCenter); el.font = t.DisplayBoldFont; el.fontSize = 28; UiKit.Fill(el.rectTransform);
            TrayLabel("Engine", "Engine");
            tray.gameObject.SetActive(false);
            Move("Camera", "camera", switches, new Vector2(1, 1), new Vector2(-286, -78), null, t.accent);      // left of the hide-panels and pause buttons (PauseMenu)

            // ---- doors: a wide button, bottom centre; the whole pill is the target
            doorButton = touch.Find("Door") as RectTransform;
            if (doorButton)
            {
                doorButton.SetParent(switches, false); Place(doorButton, new Vector2(0.5f, 0), new Vector2(0, 84), new Vector2(300, Size)); Clear(doorButton);
                var bg = doorButton.GetComponent<Image>(); bg.sprite = UiKit.Rounded(50); bg.type = Image.Type.Sliced; bg.color = new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.78f); bg.raycastTarget = true;
                var knob = UiKit.Shape(doorButton, "Knob", Color.white); Place(knob.transform, new Vector2(0, 0.5f), new Vector2(50, 0), Vector2.one * Size);
                Add("Door", HudSprites.Button(knob, "door"), () => door && door.IsOpenCommanded, t.accent); knob.raycastTarget = false;
                doorLabel = UiKit.Label(doorButton, "Open doors", TextStyle.H3); doorLabel.font = t.DisplayBoldFont; doorLabel.fontSize = 34; UiKit.Fill(doorLabel.rectTransform, 108, 0, 12, 0); doorLabel.alignment = TextAnchor.MiddleLeft;
                if (!doorButton.GetComponent<UiPress>()) doorButton.gameObject.AddComponent<UiPress>();
            }
            var gear = UiKit.Rect(switches, "GearLever"); UiKit.Fill(gear); gear.gameObject.AddComponent<GearSelectorHud>();

            Starter = gameObject.AddComponent<EngineStartHud>(); if (bus) Starter.Init(bus, safe, touch, switches);

            // ---- the message banner: centre band, briefly over the driver's view (MobileDash fades it)
            var toast = safe.Find("Toast") as RectTransform;
            if (toast)
            {
                var img = toast.GetComponent<Image>(); img.sprite = UiKit.Rounded(t.radiusSheet); img.type = Image.Type.Sliced; img.color = new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.86f);
                UiKit.Place(toast, new Vector2(0.5f, 1f), new Vector2(760, 84), new Vector2(0, -232));
                var tx = toast.GetComponentInChildren<Text>(true); if (tx) { tx.font = t.BodyFont; tx.fontSize = 26; tx.fontStyle = FontStyle.Bold; UiKit.Fill(tx.rectTransform, 28, 8, 28, 8); }
            }
            var attr = safe.Find("MapAttribution") as RectTransform;
            if (attr) { var tx = attr.GetComponent<Text>(); tx.font = t.BodyFont; tx.fontSize = t.sizeCaption - 2; tx.color = new Color(t.text.r, t.text.g, t.text.b, 0.7f); attr.anchoredPosition = new Vector2(0, 6); }
            Update();
        }

        /// <summary>Moves what depends on the pedals (phone or computer) and on the steering mode; works only when that changes.</summary>
        void Arrange()
        {
            bool phone = touch.gameObject.activeInHierarchy, wheelMode = controls && controls.steeringWheel && controls.steeringWheel.activeSelf;
            bool wide = HudZones.Wide;
            // phone: gear lever and switches stand above the pedals with a clear gap, so a thumb on the brake never meets them
            float room = switches.rect.height - 140f - 316f; bool tight = Tight = phone && room < 296f; SwitchBase = phone ? Mathf.Clamp(Mathf.Floor(room), 296f, 350f) : 0f;      // tight: large buttons, the third switch goes to the top row
            int key = (phone ? 1 : 0) + (wheelMode ? 2 : 0) + (tight ? 4 : 0) + (wide ? 8 : 0) + 16 * (int)SwitchBase; if (key == placed) return; placed = key;
            column.anchoredPosition = phone ? new Vector2(-30, SwitchBase - 32) : new Vector2(-16, 0);
            // wide: two columns of three beside the lever (lights lowest: a slip from the brake does no harm there); compact: one column, the rest in the tray and the top row
            Put("Lights", column, new Vector2(1, 0), new Vector2(-160, 82)); Put("Handbrake", column, new Vector2(1, 0), new Vector2(-160, 82 + Step));
            if (tight) Put("Engine", tray, new Vector2(0, 1), TraySlot(5, 3)); else Put("Engine", column, new Vector2(1, 0), new Vector2(-160, 82 + Step * (wide ? 2 : 3)));
            if (wide) { Put("Hazard", column, new Vector2(1, 0), new Vector2(-268, 82)); Put("More", column, new Vector2(1, 0), new Vector2(-268, 82 + Step)); Put("Camera", column, new Vector2(1, 0), new Vector2(-268, 82 + Step * 2)); }
            else { Put("Hazard", tray, new Vector2(0, 1), TraySlot(0, 3)); Put("More", tight ? switches : column, tight ? Vector2.one : new Vector2(1, 0), tight ? new Vector2(-394, -78) : new Vector2(-160, 82 + Step * 2)); Put("Camera", switches, Vector2.one, new Vector2(-286, -78)); }
            int col = wide ? 2 : 3, s = wide ? 0 : 1; foreach (var n in new[] { "Wipers", "HighBeam", "Fog", "AirHorn" }) Put(n, tray, new Vector2(0, 1), TraySlot(s++, col));
            foreach (var l in trayLabels) { bool here = items.TryGetValue(l.Key, out var b) && b.parent == tray; l.Value.gameObject.SetActive(here); if (here) l.Value.anchoredPosition = ((RectTransform)b).anchoredPosition + new Vector2(0, -62); }
            tray.sizeDelta = new Vector2(16 + 136 * col, 316);
            Place(engineLabel.transform, new Vector2(1, 0), wide ? new Vector2(-176, 82 + Step * 2 + 80) : new Vector2(-292, 82 + Step * 3), new Vector2(148, 48));
            // doors: right of the middle, clear of the brake and, in the driver's view, of the dials
            if (doorButton) Place(doorButton, tight ? new Vector2(0.5f, 0) : new Vector2(1, 0), tight ? new Vector2(0, 84) : new Vector2(-570, 84), new Vector2(300, Size));
            float ws = wide ? WideWheel : WheelSize; Place(touch.Find("SteeringWheel"), Vector2.zero, new Vector2(44, 32) + Vector2.one * ws / 2, Vector2.one * ws);
            float k = tight ? TightScale : 1f; foreach (var n in new[] { "Accelerator", "Brake" }) { var p = touch.Find(n); if (p) { ((RectTransform)p).sizeDelta = (n == "Brake" ? new Vector2(152, 220) : new Vector2(131, 252)) * k; ((RectTransform)p).anchoredPosition = n == "Brake" ? new Vector2(-280, 32 + 110 * k) : new Vector2(-98, 32 + 126 * k); } }
            Place(touch.Find("IndicatorLeft"), Vector2.zero, new Vector2(94, wide ? 492 : tight ? 434 : 452), Vector2.one * Size); Place(touch.Find("IndicatorRight"), Vector2.zero, new Vector2(wide ? 364 : 324, wide ? 492 : tight ? 434 : 452), Vector2.one * Size);
            tray.anchoredPosition = new Vector2(wide ? -330 : -222, tight ? -4 : 32);
            // the horn is the wheel's hub (0.345 of its size; the button's metal rim is 0.88 of its picture); above the arrows otherwise
            Place(touch.Find("Horn"), Vector2.zero, wheelMode ? new Vector2(44, 32) + Vector2.one * ws / 2 : new Vector2(209, 262), Vector2.one * (wheelMode ? ws * 0.345f / 0.88f : Size));
        }

        void EngineTap()
        {
            if (bus && bus.Engine == BusController.EngineState.Running && bus.SpeedKmh > DoorSpeedKmh) { GameManager.I?.Message("Stop the bus to switch the engine off", MsgKind.Warn); return; }
            BusInput.I?.Engine();
        }

        bool Ind(int side) => lights && ((lights.Indicator == side || lights.Hazard) && blinkOn);

        /// <summary>A button the Android builder did not put in the scene, created if it is missing.</summary>
        Transform Make(string name, UnityEngine.Events.UnityAction onClick)
        {
            var old = touch.Find(name); if (old) return old;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(touch, false);
            go.GetComponent<Button>().onClick.AddListener(onClick); return go.transform;
        }

        static void Place(Transform tr, Vector2 anchor, Vector2 centre, Vector2 size)
        {
            var c = tr as RectTransform; if (!c) return;
            c.anchorMin = c.anchorMax = anchor; c.pivot = new Vector2(0.5f, 0.5f); c.anchoredPosition = centre; c.sizeDelta = size;
        }

        static void Clear(Transform tr) { foreach (Transform c in tr) c.gameObject.SetActive(false); }

        void Add(string name, HudSprites.Layers l, System.Func<bool> on, Color colour) { if (on != null) toggles.Add(new Toggle { name = name, layers = l, colour = colour, on = on }); }

        HudSprites.Layers Round(Transform tr, string symbol, System.Func<bool> on, Color colour)
        {
            if (!tr) return default;
            Clear(tr); var l = HudSprites.Button(tr.GetComponent<Image>(), symbol); Add(tr.name, l, on, colour);
            if (tr.TryGetComponent(out Button b)) { b.transition = Selectable.Transition.None; b.navigation = new Navigation { mode = Navigation.Mode.None }; if (!tr.GetComponent<UiPress>()) tr.gameObject.AddComponent<UiPress>(); }
            return l;
        }

        void Move(string name, string symbol, Transform parent, Vector2 anchor, Vector2 centre, System.Func<bool> on, Color colour)
        {
            var tr = touch.Find(name); if (!tr) return;
            Round(tr, symbol, on, colour); tr.SetParent(parent, false); Place(tr, anchor, centre, Vector2.one * Size); items[name] = tr;
        }

        void InTray(string name, string symbol, string label, System.Func<bool> on, Color colour)
        { Move(name, symbol, tray, new Vector2(0, 1), Vector2.zero, on, colour); TrayLabel(name, label); }

        void TrayLabel(string name, string label)
        {
            var l = UiKit.Label(tray, label, TextStyle.Caption, Th.text, TextAnchor.MiddleCenter); l.fontSize = 20; Place(l.transform, new Vector2(0, 1), Vector2.zero, new Vector2(134, 26)); trayLabels[name] = l.rectTransform;
        }

        static Vector2 TraySlot(int i, int cols) => new Vector2(76 + i % cols * 136, -66 - i / cols * 148);

        /// <summary>Puts a switch where the current arrangement wants it.</summary>
        void Put(string name, Transform parent, Vector2 anchor, Vector2 centre)
        { if (!items.TryGetValue(name, out var tr) || !tr) return; if (tr.parent != parent) tr.SetParent(parent, false); Place(tr, anchor, centre, Vector2.one * Size); }

        /// <param name="pad">Touch area beyond the picture (negative = larger; left, bottom, right, top): a thumb that misses a little still presses.</param>
        static void Pedal(Transform tr, string picture, Vector2 centre, Vector2 size, Vector4 pad)
        {
            if (!tr) return;
            Clear(tr); Place(tr, new Vector2(1, 0), centre, size);
            var img = tr.GetComponent<Image>(); img.sprite = HudSprites.Get(picture); img.type = Image.Type.Simple; img.color = new Color(1, 1, 1, 0.92f); img.raycastPadding = pad;
        }
    }
}
