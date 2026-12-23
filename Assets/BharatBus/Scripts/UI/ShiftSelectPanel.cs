using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// Shift selection (P4-02b): a SHIFTS button (top right, left of SETTINGS) opens a list of the career shifts
    /// (<see cref="ShiftPlan.Catalog"/>). Career tab: shifts above the driver's level are locked and show the level
    /// that opens them. Free drive tab: everything is open (design/gdd/career.md §3.1).
    /// Choosing a shift requests a reload of the scene with that plan; the panel itself changes no game state.
    /// UI strings are English and hard-coded like the rest of the project's UI (no localization system yet).
    /// </summary>
    public class ShiftSelectPanel : MonoBehaviour
    {
        /// <summary>The driver's career level, from the saved XP (P4-03). Replaceable for tests.</summary>
        public static Func<int> LevelSource = () => CareerModel.LevelFor(SaveData.Current.careerXp);

        public bool IsOpen => panel && panel.activeSelf;
        public bool CareerTab { get; private set; } = true;
        /// <summary>For tests: one line per row, "title | state".</summary>
        public IReadOnlyList<string> RowStates => rowStates;
        /// <summary>Called instead of the scene reload when set (tests).</summary>
        public Action<ShiftPlan, bool> OnChosen;

        Canvas canvas; GameObject panel; Font font; bool wasPaused; Text header;
        readonly List<string> rowStates = new List<string>();
        // UI stage 5 (routes & conditions on the UiKit design system)
        int selected; UiTabs modeTabs; RectTransform list; UiLine mapLine, profileLine; RectTransform mapStops; Text startLabel, endLabel, factsText, elevText,
            weatherText, timeText, crowdText, levelText, rewardText; Button startBtn; readonly HudHider hud = new HudHider();
        static UiTheme Th => UiTheme.Current;
        /// <summary>The catalog index shown on the right (tests).</summary>
        public int Selected => selected;

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUi();
            panel.SetActive(false);
        }

        void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            if ((!KeyBindingsPanel.I || !KeyBindingsPanel.I.IsOpen) && KeyBindings.Down(GameKey.Shifts)) { if (IsOpen) Close(); else Open(); }
#endif
        }

        public void Open()
        {
            wasPaused = GameManager.I && GameManager.I.Paused;
            GameManager.I?.SetPaused(true);
            CareerTab = ShiftPlan.CareerMode;
            selected = Mathf.Max(0, ShiftPlan.Catalog.FindIndex(p => p.id == ShiftPlan.Current.id));
            panel.SetActive(true); UiFade.Open(panel);
            hud.Hide(canvas);
            BuildRoute();
            Refresh();
        }

        public void Close()
        {
            panel.SetActive(false);
            hud.Restore();
            if (!wasPaused) GameManager.I?.SetPaused(false);
        }

        public void SetTab(bool career) { CareerTab = career; Refresh(); }

        /// <summary>Shows the shift at catalog index i on the right (does not start it).</summary>
        public void Select(int i) { selected = Mathf.Clamp(i, 0, ShiftPlan.Catalog.Count - 1); Refresh(); }

        /// <summary>Choose the shift at catalog index i (ignored when locked in the career tab).</summary>
        public void Choose(int i)
        {
            var plan = ShiftPlan.Catalog[i];
            if (CareerTab && plan.requiredLevel > LevelSource()) return;
            if (OnChosen != null) { OnChosen(plan, CareerTab); return; }
            ShiftPlan.Current = plan; ShiftPlan.CareerMode = CareerTab;
            GameManager.I?.SetPaused(false);
            SaveData.Save();
            SceneLoader.Load(SceneManager.GetActiveScene().name, plan.title);
        }

        void Refresh()
        {
            var t = Th; int level = LevelSource();
            header.text = CareerTab ? $"Career · level {level}" : "Free drive · everything open, no XP";
            if (modeTabs && modeTabs.Selected != (CareerTab ? 0 : 1)) modeTabs.Select(CareerTab ? 0 : 1, false);
            rowStates.Clear();
            foreach (Transform c in list) Destroy(c.gameObject);
            for (int i = 0; i < ShiftPlan.Catalog.Count; i++)
            {
                var p = ShiftPlan.Catalog[i]; int idx = i;
                bool locked = CareerTab && p.requiredLevel > level;
                bool current = p.id == ShiftPlan.Current.id && CareerTab == ShiftPlan.CareerMode;
                string kick = locked ? $"LOCKED · LEVEL {p.requiredLevel}" : current ? "DRIVING NOW" : idx == selected ? "SELECTED" : "";
                var card = UiKit.Shape(list, p.id, t.slate, t.radiusCard); card.raycastTarget = true; UiKit.Size(card, -1, 104);
                var b = card.gameObject.AddComponent<Button>(); b.targetGraphic = card; b.onClick.AddListener(() => Select(idx)); card.gameObject.AddComponent<UiPress>();
                if (idx == selected) { var o = UiKit.Shape(card.transform, "Selected", t.accent, t.radiusCard, 2); UiKit.Fill(o.rectTransform); }
                var title = UiKit.Label(card.transform, p.title, TextStyle.H3, locked ? t.text3 : t.text); UiKit.Fill(title.rectTransform, 22, 48, 16, 12);   // upper half
                title.resizeTextForBestFit = true; title.resizeTextMinSize = t.sizeLabel; title.resizeTextMaxSize = t.sizeH3;
                var line = UiKit.Label(card.transform, Conditions(p), TextStyle.Label, null, TextAnchor.LowerLeft); UiKit.Fill(line.rectTransform, 22, 14, 16, 60);   // lower line
                if (kick != "") { var k = UiKit.Label(card.transform, kick, TextStyle.Caption, locked ? t.text3 : t.accent, TextAnchor.LowerRight); k.fontStyle = FontStyle.Bold; UiKit.Fill(k.rectTransform, 22, 14, 18, 60); }
                rowStates.Add($"{p.title} | {(locked ? "locked " + p.requiredLevel : current ? "current" : "open")}");
            }
            ShowSelected(level);
        }

        static string TimeName(float hour)
        {
            string best = ""; float d = 99f;
            foreach (var (name, h) in GameSettingsPanel.Times) { float dd = Mathf.Abs(Mathf.DeltaAngle(hour * 15f, h * 15f)); if (dd < d) { d = dd; best = name; } }
            return best;
        }
        static string WeatherName(DayNightWeather.Weather w) => w == DayNightWeather.Weather.Rain ? "Rain" : w == DayNightWeather.Weather.Mist ? "Mist" : "Clear";
        static string Conditions(ShiftPlan p) => $"{(p.ChangingWeather ? "Changing weather" : WeatherName(p.weather))} · {TimeName(p.hour)}{(p.peakCrowds ? " · peak crowds" : "")}";

        void ShowSelected(int level)
        {
            var t = Th; var p = ShiftPlan.Catalog[selected];
            bool locked = CareerTab && p.requiredLevel > level, rev = p.direction == RouteDirection.Reverse;
            // labels stay where the places are on the north-up map; they say which end the duty starts from
            startLabel.text = $"{(rev ? "End" : "Start")} · {routeStart}  ·  {elevStart}";
            endLabel.text = $"{(rev ? "Start" : "End")} · {routeEnd}  ·  {elevEnd}";
            float climb = rev ? hEnd - hStart : hStart - hEnd;
            elevText.text = float.IsNaN(climb) ? "Elevation: —" : rev ? $"Climb {Mathf.Abs(climb):N0} m" : $"Descent {Mathf.Abs(climb):N0} m";
            weatherText.text = p.ChangingWeather ? "Changes by itself" : WeatherName(p.weather); timeText.text = TimeName(p.hour); crowdText.text = p.peakCrowds ? "Peak crowds (×1.5)" : "Normal crowds";
            levelText.text = CareerTab ? $"Level {p.requiredLevel}" : "Open in free drive"; levelText.color = locked ? t.danger : t.text;
            // direction: the profile reads in the order it is driven; the green dot is where the duty starts
            if (profile.Count > 1)
            {
                int n = profile.Count - 1; var pp = new List<Vector2>(n + 1);
                for (int i = 0; i <= n; i++) pp.Add(new Vector2(i / (float)n, profile[rev ? n - i : i]));
                profileLine.SetPoints(pp);
            }
            if (startDot && endDot) { startDot.color = rev ? t.gold : t.accent; endDot.color = rev ? t.accent : t.gold; }
            rewardText.text = CareerTab ? "Scored: XP, bonus and reputation" : "Free drive: not scored";
            startBtn.interactable = !locked;
            UiKit.LabelOf(startBtn).text = locked ? $"LOCKED · LEVEL {p.requiredLevel}" : p.id == ShiftPlan.Current.id && CareerTab == ShiftPlan.CareerMode ? "RESTART THIS DUTY" : "START DUTY";
        }

        // ---------------- route geometry (from the scene: RoutePath, BusStop; elevation datum from the navigation data)
        readonly List<float> profile = new List<float>(); Image startDot, endDot;
        string routeStart = "Dharamshala ISBT", routeEnd = "Kangra", elevStart = "—", elevEnd = "—"; float hStart = float.NaN, hEnd = float.NaN; bool routeBuilt;

        void BuildRoute()
        {
            if (routeBuilt) return;
            var r = RoutePath.Main; if (!r || r.Count < 2) return;
            routeBuilt = true;
            Canvas.ForceUpdateCanvases();   // the map rect must be laid out before its aspect is read
            float datum = NavigationManager.I && NavigationManager.I.data ? NavigationManager.I.data.elevationDatum : float.NaN;
            var pts = new List<Vector2>(); var tr = r.transform;
            for (int i = 0; i < r.Count; i += Mathf.Max(1, r.Count / 300)) { var w = tr.TransformPoint(r.points[i]); pts.Add(new Vector2(w.x, w.z)); }
            var last = tr.TransformPoint(r.points[r.Count - 1]); pts.Add(new Vector2(last.x, last.z));
            var mr = mapLine.rectTransform.rect; float aspect = mr.height > 1 ? mr.width / mr.height : 1.2f;
            // stops and route share one fit: add them to the same bounds
            var all = new List<Vector2>(pts); var stops = BusStop.All; foreach (var st in stops) if (st) all.Add(new Vector2(st.transform.position.x, st.transform.position.z));
            var fitted = UiLine.Fit(all, aspect);
            mapLine.SetPoints(fitted.GetRange(0, pts.Count));
            foreach (Transform c in mapStops) Destroy(c.gameObject);
            for (int i = pts.Count; i < fitted.Count; i++)
            {
                var d = UiKit.Shape(mapStops, "Stop", Th.text, 7); var dr = d.rectTransform; dr.anchorMin = dr.anchorMax = fitted[i]; dr.sizeDelta = new Vector2(14, 14);
            }
            Image Dot(Vector2 pos, Color col) { var e = UiKit.Shape(mapStops, "End", col, 11); var er = e.rectTransform; er.anchorMin = er.anchorMax = pos; er.sizeDelta = new Vector2(22, 22); return e; }
            startDot = Dot(fitted[0], Th.accent); endDot = Dot(fitted[pts.Count - 1], Th.gold);
            // elevation profile along the route
            var prof = new List<float>(); int n = 80;
            for (int i = 0; i <= n; i++) { r.Sample(r.Length * i / n, 0f, out var q, out _); prof.Add(q.y); }
            float lo = Mathf.Min(prof.ToArray()), hi = Mathf.Max(prof.ToArray()), span = Mathf.Max(1f, hi - lo);
            profile.Clear(); for (int i = 0; i <= n; i++) profile.Add(0.08f + 0.84f * (prof[i] - lo) / span);
            if (!float.IsNaN(datum)) { hStart = prof[0] + datum; hEnd = prof[n] + datum; elevStart = $"{hStart:N0} m"; elevEnd = $"{hEnd:N0} m"; }
            var first = stops.Count > 0 ? stops[0] : null; var lastStop = stops.Count > 0 ? stops[stops.Count - 1] : null;
            factsText.text = $"{r.Length / 1000f:0.0} km · {stops.Count} stops · real OSM route";
        }

        // ---------------- UI
        void BuildUi()
        {
            var t = Th;
            canvas = UiKit.Canvas(transform, "ShiftCanvas", 530, out var safe);   // above the trip summary (520): choosing the next shift after arriving

            var open = MakeButton(canvas.transform, "SHIFTS", Open, new Color(0.06f, 0.09f, 0.08f, 0.8f));
            var or = open.GetComponent<RectTransform>(); or.anchorMin = or.anchorMax = new Vector2(1f, 1f); or.pivot = new Vector2(1f, 1f);
            or.anchoredPosition = new Vector2(-226, -16); or.sizeDelta = new Vector2(170, 52);   // left of SETTINGS (-24, 190 wide)
            UiScale.KeepSize(or);
            open.gameObject.SetActive(false);   // UI stage 7: the driving HUD keeps only the pause button; this screen opens from the pause menu, the title and its key

            panel = new GameObject("ShiftPanel", typeof(RectTransform)); panel.transform.SetParent(canvas.transform, false);
            UiKit.Fill((RectTransform)panel.transform);
            var ground = UiKit.Panel(panel.transform, PanelStyle.Ground, "Backdrop"); UiKit.Fill(ground.rectTransform); ground.raycastTarget = true;
            safe.SetParent(panel.transform, false); UiKit.Fill(safe);
            var body = UiKit.Rect(safe, "Body"); UiKit.Fill(body, 72, 48, 72, 48);

            // left: header, mode tabs, shift list
            var left = UiKit.Rect(body, "Shifts"); left.anchorMin = Vector2.zero; left.anchorMax = new Vector2(0, 1); left.pivot = new Vector2(0, 0.5f); left.sizeDelta = new Vector2(560, 0);
            UiKit.Column(left, 12);
            var head = UiKit.Rect(left, "Head"); UiKit.Row(head, 18, null, TextAnchor.MiddleLeft); UiKit.Size(head, -1, t.touch);
            var back = UiKit.Button(head, "‹", ButtonVariant.Secondary, Close, "Close"); UiKit.Size(back, t.touch, t.touch); UiKit.LabelOf(back).fontSize = 44;
            var titles = UiKit.Rect(head, "Titles"); UiKit.Column(titles, 0); UiKit.Size(titles, 420, t.touch);
            var kk = UiKit.Label(titles, "ROUTES & SHIFTS", TextStyle.Label, t.accent); kk.font = t.DisplayFont; kk.fontSize = 22;
            UiKit.Label(titles, "Where to today?", TextStyle.H1);
            modeTabs = UiKit.Tabs(left, new[] { "Career", "Free drive" }, 0, i => SetTab(i == 0), 64);
            header = UiKit.Label(left, "", TextStyle.Label);
            var sv = new GameObject("List", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D)); sv.transform.SetParent(left, false);
            UiKit.Size(sv.GetComponent<RectTransform>(), -1, -1, -1, 1);
            list = UiKit.Rect(sv.transform, "Cards"); list.anchorMin = new Vector2(0, 1); list.anchorMax = new Vector2(1, 1); list.pivot = new Vector2(0.5f, 1); list.offsetMin = list.offsetMax = Vector2.zero;
            UiKit.Column(list, 10); list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = sv.GetComponent<ScrollRect>(); sr.content = list; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped;

            // right: conditions and start
            var right = UiKit.Rect(body, "Conditions"); right.anchorMin = new Vector2(1, 0); right.anchorMax = Vector2.one; right.pivot = new Vector2(1, 0.5f); right.sizeDelta = new Vector2(440, 0);
            UiKit.Column(right, 14);
            UiKit.Label(right, "CONDITIONS", TextStyle.Caption).fontStyle = FontStyle.Bold;
            Text Fact(string k) { var cell = UiKit.Shape(right, k, t.graphite, t.radiusCard); UiKit.Size(cell, -1, 84);
                var kl = UiKit.Label(cell.transform, k, TextStyle.Caption, null, TextAnchor.UpperLeft); UiKit.Fill(kl.rectTransform, 20, 0, 16, 12);
                var vl = UiKit.Label(cell.transform, "", TextStyle.H3, null, TextAnchor.LowerLeft); UiKit.Fill(vl.rectTransform, 20, 12, 16, 36); return vl; }
            weatherText = Fact("Weather"); timeText = Fact("Time of day"); crowdText = Fact("Passengers"); levelText = Fact("Required level");
            rewardText = UiKit.Label(right, "", TextStyle.Label);
            UiKit.Label(right, "Conditions belong to the shift; free drive offers every combination.", TextStyle.Caption);
            UiKit.Size(UiKit.Rect(right, "Spacer"), -1, 0, -1, 1);
            startBtn = UiKit.Button(right, "Start duty", ButtonVariant.Primary, () => Choose(selected), "Start"); UiKit.Size(startBtn, -1, 112);
            UiKit.LabelOf(startBtn).fontSize = 38;

            // middle: map of the real route and its elevation profile
            var mid = UiKit.Rect(body, "Route"); mid.anchorMin = Vector2.zero; mid.anchorMax = Vector2.one; mid.offsetMin = new Vector2(600, 0); mid.offsetMax = new Vector2(-480, 0);
            UiKit.Column(mid, 16);
            var map = UiKit.Panel(mid, PanelStyle.Surface, "Map"); UiKit.Size(map, -1, -1, -1, 1);
            var mapArea = UiKit.Rect(map.transform, "MapArea"); UiKit.Fill(mapArea, 24, 56, 24, 56);
            var casing = new GameObject("Casing", typeof(RectTransform), typeof(UiLine)).GetComponent<UiLine>(); casing.transform.SetParent(mapArea, false);
            UiKit.Fill(casing.rectTransform); casing.color = t.lineStrong; casing.thickness = 14f; casing.raycastTarget = false;
            mapLine = new GameObject("RouteLine", typeof(RectTransform), typeof(UiLine)).GetComponent<UiLine>(); mapLine.transform.SetParent(mapArea, false);
            UiKit.Fill(mapLine.rectTransform); mapLine.color = t.accent; mapLine.thickness = 6f; mapLine.raycastTarget = false;
            mapStops = UiKit.Rect(mapArea, "Stops"); UiKit.Fill(mapStops);
            startLabel = UiKit.Label(map.transform, "", TextStyle.Body); startLabel.fontStyle = FontStyle.Bold; UiKit.Place(startLabel.rectTransform, new Vector2(0, 1), new Vector2(700, 40), new Vector2(24, -14));
            endLabel = UiKit.Label(map.transform, "", TextStyle.Body); endLabel.fontStyle = FontStyle.Bold; UiKit.Place(endLabel.rectTransform, new Vector2(0, 0), new Vector2(700, 40), new Vector2(24, 14));
            var north = UiKit.Label(map.transform, "North up", TextStyle.Caption, null, TextAnchor.UpperRight); UiKit.Place(north.rectTransform, new Vector2(1, 1), new Vector2(200, 32), new Vector2(-20, -18));
            var profile = UiKit.Panel(mid, PanelStyle.Surface, "Profile"); UiKit.Size(profile, -1, 190);
            var pcol = UiKit.Rect(profile.transform, "Text"); UiKit.Place(pcol, new Vector2(0, 0.5f), new Vector2(260, 150), new Vector2(24, 0)); UiKit.Column(pcol, 6, null, TextAnchor.MiddleLeft);
            UiKit.Label(pcol, "Elevation", TextStyle.Caption);
            elevText = UiKit.Label(pcol, "", TextStyle.H3);
            factsText = UiKit.Label(pcol, "", TextStyle.Label);
            var parea = UiKit.Rect(profile.transform, "Line"); parea.anchorMin = Vector2.zero; parea.anchorMax = Vector2.one; parea.offsetMin = new Vector2(300, 24); parea.offsetMax = new Vector2(-24, -24);
            profileLine = new GameObject("ProfileLine", typeof(RectTransform), typeof(UiLine)).GetComponent<UiLine>(); profileLine.transform.SetParent(parea, false);
            UiKit.Fill(profileLine.rectTransform); profileLine.color = t.accent; profileLine.thickness = 4f; profileLine.raycastTarget = false;

            // the casing follows the route line
            mapLine.RegisterDirtyVerticesCallback(() => casing.SetPoints(mapLine.Points));
        }

        Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction act, Color bg, int size = 30)
        {
            var g = new GameObject(label, typeof(Image), typeof(Button)); g.transform.SetParent(parent, false);
            g.GetComponent<Image>().color = bg;
            var b = g.GetComponent<Button>(); b.onClick.AddListener(act);
            var tg = new GameObject("Text", typeof(Text)); tg.transform.SetParent(g.transform, false);
            var x = tg.GetComponent<Text>(); x.font = font; x.fontSize = size; x.color = Color.white; x.alignment = TextAnchor.MiddleCenter; x.text = label; x.raycastTarget = false;
            var r = x.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(6, 0); r.offsetMax = new Vector2(-6, 0);
            return b;
        }
    }
}
