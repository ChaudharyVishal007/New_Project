using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// UI stage 7: lays out and restyles the touch controls that the Android builder puts in the scene (canvas
    /// <c>MobileUI</c>) on the UiKit design system, inside the safe area, following the approved HUD proposal:
    /// steering bottom left with the indicators, horn and doors beside it, and the D / N / R selector (brief 4); brake and accelerator bottom right with a
    /// grid of lights, hazard, camera, engine and parking brake. The controls keep their own components and wiring
    /// (MobileButton, SteeringWheelUI, Button events): only their place, size and look change, so the scene is untouched.
    /// Reset, graphics and steering mode leave the HUD (pause menu and settings have them). Buttons that switch
    /// something light up while it is on, from the real state (lights, hazard, indicators, engine, doors, parking brake).
    /// Display only: never changes game state. Strings are English and hard-coded (no localisation system yet).
    /// </summary>
    public class HudTouchLayout : MonoBehaviour
    {
        /// <summary>Controls moved off the HUD (pause menu / settings have them).</summary>
        public static readonly string[] Removed = { "Reset", "Graphics", "SteerMode" };

        struct Toggle { public Image bg, border; public Graphic[] fg; public System.Func<bool> on; public bool lit; }
        readonly List<Toggle> toggles = new List<Toggle>();
        BusController bus; BusLights lights; BusDoor door; BusWipers wipers; BusAudioManager audioMgr; bool blinkOn; float refreshT;
        static UiTheme Th => UiTheme.Current;
        /// <summary>For tests: the names of the controls that are lit now.</summary>
        public IEnumerable<string> LitNames { get { foreach (var t in toggles) if (t.lit) yield return t.bg.name; } }
        public bool Applied { get; private set; }

        void Start()
        {
            bus = FindFirstObjectByType<BusController>();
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
            if (refreshT > 0f) return;
            refreshT = 0.1f;
            for (int i = 0; i < toggles.Count; i++)
            {
                var t = toggles[i]; bool on = t.on != null && t.on();
                if (on == t.lit) continue;
                t.lit = on; toggles[i] = t; Paint(t);
            }
        }

        static void Paint(Toggle t)
        {
            var th = Th; var c = t.lit ? th.charcoal : th.text;   // lit: solid mint with dark text (9:1), like the primary buttons
            t.bg.color = t.lit ? th.accent : Glass;
            t.border.color = t.lit ? th.accent : th.lineStrong;
            foreach (var g in t.fg) g.color = c;
        }

        static Color Glass => new Color(Th.charcoal.r, Th.charcoal.g, Th.charcoal.b, 0.72f);

        void Apply()
        {
            if (Applied) return;
            var touch = transform.Find("Touch"); if (!touch) return;
            Applied = true;
            var t = Th;
            // safe area: everything but the canvas itself moves under it
            var safe = UiKit.Rect(transform, "Safe"); UiKit.Fill(safe); safe.gameObject.AddComponent<SafeAreaFitter>();
            foreach (var n in new[] { "Touch", "Toast", "MapAttribution" }) { var c = transform.Find(n); if (c) c.SetParent(safe, false); }

            foreach (var n in Removed) { var c = touch.Find(n); if (c) c.gameObject.SetActive(false); }

            // ---- bottom left: steering (one of three modes), then indicators / horn / doors
            Place(touch, "SteeringWheel", new Vector2(0, 0), new Vector2(44 + 180, 32 + 180), new Vector2(360, 360));
            var wheel = Find(touch, "SteeringWheel"); if (wheel) wheel.GetComponent<Image>().color = new Color(t.text.r, t.text.g, t.text.b, 0.9f);
            var arrows = touch.Find("Arrows");
            if (arrows)
            {
                Style(arrows, "SteerLeft", null, new Vector2(0, 0), new Vector2(44 + 80, 32 + 80), new Vector2(160, 160), Chevron.Left);
                Style(arrows, "SteerRight", null, new Vector2(0, 0), new Vector2(44 + 80 + 180, 32 + 80), new Vector2(160, 160), Chevron.Right);
            }
            foreach (Transform c in touch)
                if (c.GetComponent<Text>() && !c.GetComponent<Button>()) { c.GetComponent<Text>().font = t.BodyFont; c.GetComponent<Text>().color = t.text; Place(touch, c.name, new Vector2(0, 0), new Vector2(44 + 180, 32 + 60), new Vector2(360, 60)); }   // "Tilt the phone to steer"

            float gx = 444, cell = 88, gap = 12;
            Vector2 Cell(float x0, int col, int row) => new Vector2(x0 + col * (cell + gap) + cell / 2, 32 + row * (cell + gap) + cell / 2);
            Style(touch, "IndicatorLeft", null, new Vector2(0, 0), Cell(gx, 0, 1), Vector2.one * cell, Chevron.Left, () => Ind(-1));
            Style(touch, "IndicatorRight", null, new Vector2(0, 0), Cell(gx, 1, 1), Vector2.one * cell, Chevron.Right, () => Ind(1));
            Style(touch, "Horn", "HORN", new Vector2(0, 0), Cell(gx, 0, 0), Vector2.one * cell);
            Style(touch, "Door", "DOORS", new Vector2(0, 0), Cell(gx, 1, 0), Vector2.one * cell, Chevron.None, () => door && door.IsOpenCommanded);

            Make(touch, "Wipers", () => BusInput.I?.Wipers());
            Style(touch, "Wipers", "WIPER", new Vector2(0, 0), Cell(gx, 0, 2), Vector2.one * cell, Chevron.None, () => wipers && wipers.WantSweep);   // lit while the wipers are meant to sweep (Auto: only in rain)
            Make(touch, "HighBeam", () => BusInput.I?.HighBeam());
            Style(touch, "HighBeam", "HIGH", new Vector2(0, 0), Cell(gx, 1, 2), Vector2.one * cell, Chevron.None, () => lights && lights.HighBeam);

            // brief 4 step 5: the separate air horn (hold), above the wiper button
            if (!touch.Find("AirHorn"))
            {
                var ah = new GameObject("AirHorn", typeof(RectTransform), typeof(Image), typeof(MobileButton)); ah.transform.SetParent(touch, false);
                ah.GetComponent<MobileButton>().action = MobileButton.Action.AirHorn;
            }
            Style(touch, "AirHorn", "AIR", new Vector2(0, 0), Cell(gx, 0, 3), Vector2.one * cell, Chevron.None, () => audioMgr && audioMgr.AirHornActive);

            // brief 4: the push-button gear selector, D over N over R, beside the grid (left of the driver in a right-hand-drive coach)
            foreach (var (sel, row) in new[] { (BusController.Selector.D, 2), (BusController.Selector.N, 1), (BusController.Selector.R, 0) })
            {
                string n = "Select" + sel;
                var s = sel; Make(touch, n, () => { if (BusInput.I) BusInput.I.SelectorPick(s); });
                Style(touch, n, sel.ToString(), new Vector2(0, 0), Cell(gx, 2, row), Vector2.one * cell, Chevron.None, () => bus && bus.Selected == sel);
            }

            // ---- bottom right: accelerator, brake, then the switch grid
            Pedal(touch, "Accelerator", "ACCEL", new Vector2(-(32 + 74), 32 + 150), new Vector2(148, 300), true);
            Pedal(touch, "Brake", "BRAKE", new Vector2(-(200 + 88), 32 + 110), new Vector2(176, 220), false);
            float rx = 416;
            Vector2 RCell(int col, int row) => new Vector2(-(rx + (2 - col) * (cell + gap) + cell / 2), 32 + row * (cell + gap) + cell / 2);
            Style(touch, "Lights", "LIGHTS", new Vector2(1, 0), RCell(0, 1), Vector2.one * cell, Chevron.None, () => lights && lights.Mode != BusLights.LightMode.Off);
            // brief 4 step 4: fog lamps in the free right-grid cell; wipers and high beam in the free left-grid row (below)
            Make(touch, "Fog", () => BusInput.I?.FogLights());
            Style(touch, "Fog", "FOG", new Vector2(1, 0), RCell(2, 0), Vector2.one * cell, Chevron.None, () => lights && lights.FogLights);
            Style(touch, "Hazard", "HAZARD", new Vector2(1, 0), RCell(1, 1), Vector2.one * cell, Chevron.None, () => lights && lights.Hazard);
            Style(touch, "Camera", "CAMERA", new Vector2(1, 0), RCell(2, 1), Vector2.one * cell);
            Style(touch, "Engine", "ENGINE", new Vector2(1, 0), RCell(0, 0), Vector2.one * cell, Chevron.None, () => bus && bus.Engine == BusController.EngineState.Running);
            Style(touch, "Handbrake", "P BRAKE", new Vector2(1, 0), RCell(1, 0), Vector2.one * cell, Chevron.None, () => BusInput.I && BusInput.I.Handbrake);

            // ---- the message banner: centre band, briefly over the driver's view (MobileDash fades it)
            var toast = safe.Find("Toast") as RectTransform;
            if (toast)
            {
                var img = toast.GetComponent<Image>(); img.sprite = UiKit.Rounded(t.radiusSheet); img.type = Image.Type.Sliced; img.color = new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.86f);
                UiKit.Place(toast, new Vector2(0.5f, 1f), new Vector2(900, 120), new Vector2(0, -290));
                var tx = toast.GetComponentInChildren<Text>(true); if (tx) { tx.font = t.BodyFont; tx.fontSize = t.sizeH3; tx.fontStyle = FontStyle.Bold; UiKit.Fill(tx.rectTransform, 28, 8, 28, 8); }
            }
            var attr = safe.Find("MapAttribution") as RectTransform;
            if (attr) { var tx = attr.GetComponent<Text>(); tx.font = t.BodyFont; tx.fontSize = t.sizeCaption - 2; tx.color = new Color(t.text.r, t.text.g, t.text.b, 0.7f); attr.anchoredPosition = new Vector2(0, 6); }
            Update();
        }

        bool Ind(int side) => lights && ((lights.Indicator == side || lights.Hazard) && blinkOn);

        enum Chevron { None, Left, Right }

        /// <summary>Creates a touch button the Android builder did not put in the scene (brief 4), if it is missing.</summary>
        static void Make(Transform touch, string name, UnityEngine.Events.UnityAction onClick)
        {
            if (touch.Find(name)) return;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(touch, false);
            go.GetComponent<Button>().onClick.AddListener(onClick);
        }

        static Transform Find(Transform parent, string name) => parent.Find(name);

        static void Place(Transform parent, string name, Vector2 anchor, Vector2 centre, Vector2 size)
        {
            var c = parent.Find(name) as RectTransform; if (!c) return;
            c.anchorMin = c.anchorMax = anchor; c.pivot = new Vector2(0.5f, 0.5f); c.anchoredPosition = centre; c.sizeDelta = size;
        }

        void Style(Transform parent, string name, string label, Vector2 anchor, Vector2 centre, Vector2 size, Chevron chevron = Chevron.None, System.Func<bool> on = null)
        {
            var c = parent.Find(name) as RectTransform; if (!c) return;
            var t = Th;
            Place(parent, name, anchor, centre, size);
            var img = c.GetComponent<Image>(); img.sprite = UiKit.Rounded(t.radiusCard); img.type = Image.Type.Sliced; img.color = Glass;
            var border = UiKit.Shape(c, "Border", t.lineStrong, t.radiusCard, 1); UiKit.Fill(border.rectTransform); border.raycastTarget = false;
            var fg = new List<Graphic>();
            var old = c.GetComponentInChildren<Text>(true);
            if (chevron != Chevron.None)
            {
                if (old) old.gameObject.SetActive(false);
                var a = new GameObject("Chevron", typeof(RectTransform), typeof(UiLine)).GetComponent<UiLine>(); a.transform.SetParent(c, false);
                float m = size.x * 0.32f; UiKit.Fill(a.rectTransform, m, m * 0.9f, m, m * 0.9f); a.thickness = 6f; a.raycastTarget = false; a.color = t.text;
                a.SetPoints(chevron == Chevron.Left ? new[] { new Vector2(0.8f, 1f), new Vector2(0.2f, 0.5f), new Vector2(0.8f, 0f) } : new[] { new Vector2(0.2f, 1f), new Vector2(0.8f, 0.5f), new Vector2(0.2f, 0f) });
                fg.Add(a);
            }
            else if (label != null)
            {
                var tx = old ? old : UiKit.Label(c, "", TextStyle.Label);
                tx.text = label; tx.font = t.BodyFont; tx.fontSize = label.Length == 1 ? 34 : label.Length > 6 ? 15 : 17; tx.fontStyle = FontStyle.Bold; tx.color = t.text; tx.alignment = TextAnchor.MiddleCenter;
                tx.horizontalOverflow = HorizontalWrapMode.Overflow; tx.raycastTarget = false; UiKit.Fill(tx.rectTransform, 4, 0, 4, 0);
                fg.Add(tx);
            }
            border.transform.SetAsFirstSibling();
            var tg = new Toggle { bg = img, border = border, fg = fg.ToArray(), on = on, lit = true };
            if (on != null) toggles.Add(tg);
            tg.lit = false; Paint(tg);
        }

        static void Pedal(Transform parent, string name, string label, Vector2 centre, Vector2 size, bool primary)
        {
            var c = parent.Find(name) as RectTransform; if (!c) return;
            var t = Th;
            Place(parent, name, new Vector2(1, 0), centre, size);
            var img = c.GetComponent<Image>(); img.sprite = UiKit.Rounded(t.radiusSheet); img.type = Image.Type.Sliced;
            img.color = primary ? new Color(t.accent.r, t.accent.g, t.accent.b, 0.88f) : Glass;
            if (!primary) { var b = UiKit.Shape(c, "Border", t.lineStrong, t.radiusSheet, 1); UiKit.Fill(b.rectTransform); b.raycastTarget = false; }
            var tx = UiKit.Label(c, label, TextStyle.Action, primary ? t.charcoal : t.text, TextAnchor.MiddleCenter); tx.fontSize = 28; UiKit.Fill(tx.rectTransform);
        }
    }
}
