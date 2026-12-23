using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BharatBus.UI;
using BharatBus.Mods;

namespace BharatBus
{
    /// <summary>
    /// Title menu drawn over the Kangra scene (P6-01, design/gdd/menus.md): shown on the first load of the scene in an
    /// app session and after Menu in the pause menu. While it shows, the game is paused, the HUD canvases are hidden and
    /// the camera circles the bus (unscaled time). Drive starts the current shift; Career / Free drive / Garage /
    /// Settings open the existing panels (the title hides while one is open and returns when it closes); Quit saves and
    /// quits. The menu requests actions only; it owns no game state. UI strings are English and hard-coded like the rest
    /// of the project's UI (no localization system yet).
    /// </summary>
    [DefaultExecutionOrder(200)]   // after the panels and the camera have started
    public class TitleMenu : MonoBehaviour
    {
        /// <summary>Show the title on the next scene load (true at app start; set by the pause menu's Menu).</summary>
        public static bool ShowOnNextLoad = true;
        /// <summary>Tests and automation: never show the title in this session (see <see cref="Dismiss"/>).</summary>
        public static bool Suppressed;
        public static TitleMenu I { get; private set; }

        [Tooltip("Title camera: degrees per second around the bus, distance and height (m)")]
        public float orbitDegPerSec = 6f, orbitRadius = 18f, orbitHeight = 6f;

        public bool IsShowing => inMenu;
        /// <summary>For tests: the visible button labels, top to bottom.</summary>
        public IReadOnlyList<string> Buttons => labels;

        bool inMenu; float angle, orbitScale = 1f;
        /// <summary>For tests: the last frame's clearance check (true when something stood between the bus and the full orbit).</summary>
        public bool OrbitBlocked { get; private set; }
        GameObject panel; Canvas canvas;
        BusCamera busCam; Camera cam; Transform bus;
        ShiftSelectPanel shifts; GarageMenu garage; GameSettingsPanel settings;
        readonly List<Canvas> hidden = new List<Canvas>();
        readonly List<GameObject> hiddenOpeners = new List<GameObject>();
        static readonly string[] Openers = { "GARAGE", "SHIFTS", "SETTINGS", "II", "CleanView" };
        readonly List<string> labels = new List<string>();

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        void Start()
        {
            shifts = FindFirstObjectByType<ShiftSelectPanel>(); garage = FindFirstObjectByType<GarageMenu>(); settings = FindFirstObjectByType<GameSettingsPanel>();
            BuildUi();
            panel.SetActive(false);
            bool show = ShowOnNextLoad && !Suppressed;
            ShowOnNextLoad = false;
            if (show) Show(); else FirstRunTips.I?.MaybeShow();
        }

        /// <summary>Shows the title: pause, hide the HUD, orbit camera.</summary>
        public void Show()
        {
            if (inMenu) return;
            inMenu = true;
            GameManager.I?.SetPaused(true);
            var bc = FindFirstObjectByType<BusController>(); bus = bc ? bc.transform : null;
            busCam = FindFirstObjectByType<BusCamera>(); cam = Camera.main;
            if (busCam) busCam.enabled = false;
            angle = bus ? bus.eulerAngles.y + 150f : 0f;
            hidden.Clear();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c != canvas && c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < 500) { c.enabled = false; hidden.Add(c); }
            // the panels' own in-game opener buttons (top bar) would sit over the title: hide them until Drive
            hiddenOpeners.Clear();
            foreach (var name in Openers)
                foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                {
                    if (c == canvas || !c.isRootCanvas) continue;
                    var o = c.transform.Find(name); if (o && o.gameObject.activeSelf && o.GetComponent<Button>()) { o.gameObject.SetActive(false); hiddenOpeners.Add(o.gameObject); }
                }
            panel.SetActive(true); UiFade.Open(panel);
            Refresh();
        }

        /// <summary>Drive: close the title and start the current shift.</summary>
        public void Drive()
        {
            if (!inMenu) return;
            inMenu = false;
            panel.SetActive(false);
            foreach (var c in hidden) if (c) c.enabled = true;
            hidden.Clear();
            foreach (var o in hiddenOpeners) if (o) o.SetActive(true);
            hiddenOpeners.Clear();
            if (busCam) busCam.enabled = true;
            GameManager.I?.SetPaused(false);
            FirstRunTips.I?.MaybeShow();
        }

        public void Career() { if (!shifts) return; shifts.Open(); shifts.SetTab(true); }
        public void FreeDrive() { if (!shifts) return; shifts.Open(); shifts.SetTab(false); }
        public void Garage() { garage?.Open(); }
        public void Settings() { settings?.Open(); }
        public void Quit() { SaveData.Save(); Application.Quit(); }

        /// <summary>Tests and automation: close the title if it shows and never show it (or the tips) again this session.</summary>
        public static void Dismiss()
        {
            Suppressed = true; FirstRunTips.SuppressSession = true;
            if (I && I.inMenu) I.Drive();
            FirstRunTips.I?.Hide();
        }

        void Update()
        {
            if (!inMenu) return;
            bool sub = (shifts && shifts.IsOpen) || (garage && garage.IsOpen) || (settings && settings.IsOpen);
            if (panel.activeSelf == sub) { panel.SetActive(!sub); if (!sub) { Refresh(); UiFade.Open(panel); } }
            if (GameManager.I && !GameManager.I.Paused) GameManager.I.SetPaused(true);   // a panel closed with its own unpause
            if (cam && bus && !sub)
            {
                // UI stage 8: the orbit pulls in front of poles, roofs and trees (cast from above the bus like the showroom
                // camera) and eases back out; with reduced motion the camera holds still and jumps instead of easing.
                float dt = Time.unscaledDeltaTime;
                if (!UiTheme.ReducedMotion) angle += orbitDegPerSec * dt;
                Vector3 target = bus.position + Vector3.up * 1.5f, pivot = bus.position + Vector3.up * 2.2f;
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.back * orbitRadius + Vector3.up * (orbitHeight - 2.2f);
                float full = offset.magnitude, want = 1f;
                OrbitBlocked = Physics.SphereCast(pivot, 0.6f, offset / full, out var hit, full, ~0, QueryTriggerInteraction.Ignore);
                if (OrbitBlocked) want = Mathf.Clamp(hit.distance - 0.5f, full * 0.35f, full) / full;
                // pull in fast (never show the inside of a pole), ease out slowly
                orbitScale = UiTheme.ReducedMotion || want < orbitScale ? want : Mathf.MoveTowards(orbitScale, want, dt * 0.25f);
                var pos = pivot + offset * orbitScale;
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target - pos, Vector3.up));
            }
        }

        void Refresh()
        {
            if (!levelText) return;
            var s = SaveData.Current; int lv = CareerModel.LevelFor(s.careerXp);
            levelText.text = $"Level {lv} · {CareerModel.Title(lv)}";
            xpText.text = $"{s.careerXp:N0} XP · {Compat.INR(s.money)}";
            xpText.color = s.money < 0 ? Theme.danger : Theme.text2;
            var plan = ShiftPlan.Current;
            continueSub.text = $"{plan.title}{(ShiftPlan.CareerMode ? $" · career level {lv}" : " · free drive")}";
            dutyKicker.text = ShiftPlan.CareerMode ? "NEXT DUTY" : "NEXT DRIVE · FREE";
            string id = s.selectedVehicleId;
            var mod = id == Mods.ModSchema.BuiltInId ? null : Mods.ModRegistry.Find(id);
            dutyVehicle.text = mod != null ? mod.displayName : "HRTC Himsuta";
            dutyVehicleLine.text = mod != null ? $"{mod.length:0.0} m{(mod.seats > 0 ? $" · {mod.seats} seats" : "")}" : "12.2 m · 6-speed manual";
            var route = RoutePath.Main; int stops = FindObjectsByType<BusStop>(FindObjectsSortMode.None).Length;
            dutyRoute.text = route ? $"{route.Length / 1000f:0.0} km · {stops} stops" : "—";
            dutyWeather.text = $"{(plan.ChangingWeather ? "Changing weather" : WeatherName(plan.weather))} · {TimeName(plan.hour)}";
            dutyTitle.text = plan.title;
        }

        static string WeatherName(DayNightWeather.Weather w) => w switch { DayNightWeather.Weather.Rain => "Rain", DayNightWeather.Weather.Mist => "Mist", _ => "Clear" };
        static string TimeName(float hour)
        {
            string best = ""; float d = 99f;
            foreach (var (name, h) in GameSettingsPanel.Times) if (Mathf.Abs(h - hour) < d) { d = Mathf.Abs(h - hour); best = name; }
            return best.ToLowerInvariant();
        }

        // ---------------- UI (UI stage 2: built from the UiKit design system, Docs/UI_UX_AUDIT.md)
        static UiTheme Theme => UiTheme.Current;
        Text levelText, xpText, continueSub, dutyKicker, dutyTitle, dutyVehicle, dutyVehicleLine, dutyRoute, dutyWeather;

        void BuildUi()
        {
            var t = Theme;
            canvas = UiKit.Canvas(transform, "TitleCanvas", 540, out var safe);   // above every panel; hides while one is open
            panel = new GameObject("TitlePanel", typeof(RectTransform)); panel.transform.SetParent(canvas.transform, false);
            UiKit.Fill((RectTransform)panel.transform);
            // blocks clicks on the HUD behind; darkens the left for the menu and the bottom for the credits (scene stays visible)
            var block = UiKit.Shape(panel.transform, "Block", new Color(0, 0, 0, 0.001f)); block.raycastTarget = true; UiKit.Fill(block.rectTransform);
            var left = UiKit.Shape(panel.transform, "ShadeLeft", t.charcoal); left.sprite = Gradient(true); UiKit.Fill(left.rectTransform);
            left.rectTransform.anchorMax = new Vector2(0.46f, 1f);
            var bottom = UiKit.Shape(panel.transform, "ShadeBottom", t.charcoal); bottom.sprite = Gradient(false);
            bottom.rectTransform.anchorMin = Vector2.zero; bottom.rectTransform.anchorMax = new Vector2(1f, 0f); bottom.rectTransform.offsetMin = Vector2.zero; bottom.rectTransform.offsetMax = new Vector2(0, 200);
            safe.SetParent(panel.transform, false); UiKit.Fill(safe);

            // brand and navigation
            var col = UiKit.Rect(safe, "Column"); UiKit.Place(col, new Vector2(0, 1), new Vector2(600, 940), new Vector2(96, -72));
            UiKit.Column(col, 14);
            var kicker = UiKit.Label(col, "KANGRA · HIMACHAL PRADESH", TextStyle.Label, t.accent); kicker.font = t.DisplayFont; kicker.fontSize = 24;
            var title = UiKit.Label(col, "BHARAT BUS\nSIMULATOR", TextStyle.Hero); title.lineSpacing = 0.85f; UiKit.Size(title, -1, 170);
            UiKit.Size(UiKit.Rect(col, "Gap"), -1, 26);
            labels.Clear();
            var cont = UiKit.Button(col, "Continue", ButtonVariant.Primary, Drive, "CONTINUE"); UiKit.Size(cont, -1, 112);
            var cl = UiKit.LabelOf(cont); cl.alignment = TextAnchor.UpperLeft; cl.fontSize = 42; cl.rectTransform.offsetMin = new Vector2(32, 0); cl.rectTransform.offsetMax = new Vector2(-32, -16);
            continueSub = UiKit.Label(cont.transform, "", TextStyle.Label, t.charcoal, TextAnchor.LowerLeft); UiKit.Fill(continueSub.rectTransform, 32, 16, 32, 0);
            continueSub.fontStyle = FontStyle.Bold;
            labels.Add("CONTINUE");
            foreach (var (label, act) in new (string, UnityEngine.Events.UnityAction)[] { ("Routes & shifts", Career), ("Free drive", FreeDrive), ("Vehicles & garage", Garage), ("Settings", Settings) })
            {
                var b = UiKit.Button(col, label, ButtonVariant.Secondary, act); UiKit.Size(b, -1, t.controlHeight);
                var l = UiKit.LabelOf(b); l.font = t.DisplayFont; l.fontSize = 32; l.alignment = TextAnchor.MiddleLeft; l.rectTransform.offsetMin = new Vector2(28, 0);
                labels.Add(label);
            }
            var quit = UiKit.Button(col, "Quit", ButtonVariant.Ghost, Quit); UiKit.Size(quit, -1, 64);
            UiKit.LabelOf(quit).alignment = TextAnchor.MiddleLeft; UiKit.LabelOf(quit).rectTransform.offsetMin = new Vector2(28, 0);
            labels.Add("Quit");

            // driver chip (top right): level, XP, money (real save data)
            var chip = UiKit.Panel(safe, PanelStyle.Glass, "DriverChip"); UiKit.Place(chip.rectTransform, new Vector2(1, 1), new Vector2(460, 84), new Vector2(-88, -72));
            var chipEdge = UiKit.Shape(chip.transform, "Border", t.lineStrong, t.radiusSheet, 1); UiKit.Fill(chipEdge.rectTransform);
            var dot = UiKit.Shape(chip.transform, "Gold", t.gold, 7); UiKit.Place(dot.rectTransform, new Vector2(0, 0.5f), new Vector2(14, 14), new Vector2(26, 0));
            levelText = UiKit.Label(chip.transform, "", TextStyle.Body); levelText.fontStyle = FontStyle.Bold; UiKit.Fill(levelText.rectTransform, 54, 40, 16, 8);
            xpText = UiKit.Label(chip.transform, "", TextStyle.Label); UiKit.Fill(xpText.rectTransform, 54, 8, 16, 42);

            // next duty card (bottom right): the plan the CONTINUE button starts
            var card = UiKit.Panel(safe, PanelStyle.Glass, "NextDuty"); UiKit.Place(card.rectTransform, new Vector2(1, 0), new Vector2(680, 236), new Vector2(-88, 72));
            var cardEdge = UiKit.Shape(card.transform, "Border", t.lineStrong, t.radiusSheet, 1); UiKit.Fill(cardEdge.rectTransform);
            var cc = UiKit.Rect(card.transform, "Content"); UiKit.Fill(cc, 30, 24, 30, 24); UiKit.Column(cc, 8);
            dutyKicker = UiKit.Label(cc, "NEXT DUTY", TextStyle.Caption); dutyKicker.fontStyle = FontStyle.Bold;
            dutyTitle = UiKit.Label(cc, "", TextStyle.H1);
            var vrow = UiKit.Rect(cc, "Vehicle"); UiKit.Row(vrow, 16, null, TextAnchor.LowerLeft); UiKit.Size(vrow, -1, 34);
            dutyVehicle = UiKit.Label(vrow, "", TextStyle.H3); dutyVehicle.horizontalOverflow = HorizontalWrapMode.Overflow;
            dutyVehicleLine = UiKit.Label(vrow, "", TextStyle.Label); dutyVehicleLine.horizontalOverflow = HorizontalWrapMode.Overflow;
            var facts = UiKit.Rect(cc, "Facts"); UiKit.Row(facts, 40, null, TextAnchor.MiddleLeft); UiKit.Size(facts, -1, 32);
            dutyRoute = UiKit.Label(facts, "", TextStyle.Body); dutyRoute.horizontalOverflow = HorizontalWrapMode.Overflow;
            dutyWeather = UiKit.Label(facts, "", TextStyle.Body); dutyWeather.horizontalOverflow = HorizontalWrapMode.Overflow;

            var credits = UiKit.Label(safe, $"Map data © OpenStreetMap contributors (ODbL) · Buildings © Microsoft (ODbL) · Elevation © DLR/Airbus, Copernicus · version {Application.version} · offline", TextStyle.Caption, Theme.text2);
            UiKit.Place(credits.rectTransform, new Vector2(0, 0), new Vector2(1100, 28), new Vector2(96, 28));
        }

        /// <summary>A 256 × 1 alpha ramp (opaque at the menu side) used as a sliced-free stretched sprite.</summary>
        static Sprite Gradient(bool horizontal)
        {
            int n = 256; var tex = new Texture2D(horizontal ? n : 1, horizontal ? 1 : n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int i = 0; i < n; i++)
            {
                float x = i / (n - 1f);
                // smoothstep(0.5, 1, x) (Mathf.SmoothStep interpolates between its first two arguments: not this)
                float k = Mathf.Clamp01((x - 0.5f) / 0.5f); k = k * k * (3f - 2f * k);
                float a = horizontal ? 0.94f * (1f - k) : 0.92f * (1f - x);
                if (horizontal) tex.SetPixel(i, 0, new Color(1, 1, 1, a)); else tex.SetPixel(0, i, new Color(1, 1, 1, a));
            }
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f); sp.hideFlags = HideFlags.DontSave;
            return sp;
        }
    }
}
