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
    ///   Switches – lights, parking brake and a tray with hazard, wipers, high beam, fog, air horn and engine; camera (top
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
        const float Size = 100f, Step = 108f, WheelSize = 330f, DoorSpeedKmh = 3f;

        struct Toggle { public string name; public HudSprites.Layers layers; public Color colour; public System.Func<bool> on; public bool lit; }
        readonly List<Toggle> toggles = new List<Toggle>();
        BusController bus; BusLights lights; BusDoor door; BusWipers wipers; BusAudioManager audioMgr; MobileControlsLayout controls; bool blinkOn; float refreshT;
        RectTransform touch, switches, tray, doorButton, column; Text doorLabel; HudSprites.Layers more; int placed = -1;
        static UiTheme Th => UiTheme.Current;
        /// <summary>For tests: the names of the controls that are lit now.</summary>
        public IEnumerable<string> LitNames { get { foreach (var t in toggles) if (t.lit) yield return t.name; } }
        public bool Applied { get; private set; }
        /// <summary>The group that is on screen with and without touch controls.</summary>
        public RectTransform Switches => switches;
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

        void Update()
        {
            refreshT -= Time.unscaledDeltaTime;
            if (refreshT > 0f || !Applied) return;
            refreshT = 0.1f;
            Arrange();
            for (int i = 0; i < toggles.Count; i++)
            {
                var t = toggles[i]; bool on = t.on != null && t.on();
                if (on == t.lit) continue;
                t.lit = on; toggles[i] = t; HudSprites.Paint(t.layers, on, t.colour);
            }
            bool open = door && door.IsOpenCommanded, show = door && !TrayOpen && (open || !bus || bus.SpeedKmh < DoorSpeedKmh);
            if (doorButton.gameObject.activeSelf != show) doorButton.gameObject.SetActive(show);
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
            Place(touch.Find("IndicatorLeft"), Vector2.zero, new Vector2(94, 424), Vector2.one * Size); Place(touch.Find("IndicatorRight"), Vector2.zero, new Vector2(324, 424), Vector2.one * Size);
            Pedal(touch.Find("Accelerator"), "accelerator", new Vector2(-98, 158), new Vector2(131, 252)); Pedal(touch.Find("Brake"), "brake", new Vector2(-263, 142), new Vector2(152, 220));

            // ---- always: a column of three beside the gear lever, bottom right; the tray opens to its left
            column = UiKit.Rect(switches, "Column"); column.anchorMin = column.anchorMax = column.pivot = new Vector2(1, 0); column.sizeDelta = Vector2.zero;
            Move("Handbrake", "park", column, new Vector2(1, 0), new Vector2(-160, 82), () => BusInput.I && BusInput.I.Handbrake, t.danger);
            Move("Lights", "lights", column, new Vector2(1, 0), new Vector2(-160, 82 + Step), () => lights && lights.Mode != BusLights.LightMode.Off, t.accent);
            var mb = Make("More", ToggleTray); more = Round(mb, "more", null, t.accent); mb.SetParent(column, false); Place(mb, new Vector2(1, 0), new Vector2(-160, 82 + Step * 2), Vector2.one * Size);
            var panel = UiKit.Panel(column, PanelStyle.Glass, "Tray"); tray = panel.rectTransform; panel.raycastTarget = true;
            tray.anchorMin = tray.anchorMax = tray.pivot = new Vector2(1, 0); tray.sizeDelta = new Vector2(424, 316); tray.anchoredPosition = new Vector2(-222, 32);
            Make("Wipers", () => BusInput.I?.Wipers()); Make("HighBeam", () => BusInput.I?.HighBeam()); Make("Fog", () => BusInput.I?.FogLights());
            if (!touch.Find("AirHorn")) { var ah = new GameObject("AirHorn", typeof(RectTransform), typeof(Image), typeof(MobileButton)); ah.transform.SetParent(touch, false); ah.GetComponent<MobileButton>().action = MobileButton.Action.AirHorn; }
            InTray(0, "Hazard", "hazard", "Hazard", () => lights && lights.Hazard, t.warning);
            InTray(1, "Wipers", "wiper", "Wiper", () => wipers && wipers.WantSweep, t.accent);      // lit while the wipers are meant to sweep (Auto: only in rain)
            InTray(2, "HighBeam", "high", "High beam", () => lights && lights.HighBeam, t.accent);
            InTray(3, "Fog", "fog", "Fog lamp", () => lights && lights.FogLights, t.accent);
            InTray(4, "AirHorn", "airhorn", "Air horn", () => audioMgr && audioMgr.AirHornActive, t.accent);
            InTray(5, "Engine", "engine", "Engine", () => bus && bus.Engine == BusController.EngineState.Running, t.accent);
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
            int key = (phone ? 1 : 0) + (wheelMode ? 2 : 0); if (key == placed) return; placed = key;
            column.anchoredPosition = new Vector2(phone ? -340 : -16, 0);
            // the horn is the wheel's hub (0.345 of its size; the button's metal rim is 0.88 of its picture); above the arrows otherwise
            Place(touch.Find("Horn"), Vector2.zero, wheelMode ? new Vector2(44, 32) + Vector2.one * WheelSize / 2 : new Vector2(209, 262), Vector2.one * (wheelMode ? WheelSize * 0.345f / 0.88f : Size));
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
            Round(tr, symbol, on, colour); tr.SetParent(parent, false); Place(tr, anchor, centre, Vector2.one * Size);
        }

        void InTray(int i, string name, string symbol, string label, System.Func<bool> on, Color colour)
        {
            var at = new Vector2(76 + i % 3 * 136, -66 - i / 3 * 148);
            Move(name, symbol, tray, new Vector2(0, 1), at, on, colour);
            var l = UiKit.Label(tray, label, TextStyle.Caption, Th.text, TextAnchor.MiddleCenter); l.fontSize = 20; Place(l.transform, new Vector2(0, 1), at + new Vector2(0, -62), new Vector2(134, 26));
        }

        static void Pedal(Transform tr, string picture, Vector2 centre, Vector2 size)
        {
            if (!tr) return;
            Clear(tr); Place(tr, new Vector2(1, 0), centre, size);
            var img = tr.GetComponent<Image>(); img.sprite = HudSprites.Get(picture); img.type = Image.Type.Simple; img.color = new Color(1, 1, 1, 0.92f);
        }
    }
}
