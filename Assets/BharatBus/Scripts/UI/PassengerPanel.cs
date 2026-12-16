using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Passenger card, driving hint and trip summary (P3-03). Built at runtime (uGUI, same style as GameSettingsPanel):
    ///   Card (top-right, under SETTINGS): passengers aboard / capacity, money (with "+₹45 ticket" popups), comfort bar,
    ///   next stop's waiting and getting-off counts.
    ///   Hint (centre, above the navigation card): what to do now at a stop ("Press E to open the doors", "Keep LEFT!").
    ///   Trip summary when the bus reaches the destination (RouteArrival.OnArrived): passengers carried, fares, tips,
    ///   stops served, comfort, time and distance; "Continue" closes it (the drive goes on).
    ///   Trip results (P4-04, right half of the summary, from TripRecorder.OnTripScored): stars, score and its four parts,
    ///   then for a career drive XP earned (with the shift multiplier), the completion bonus, reputation before → after,
    ///   level with progress to the next, a level-up banner, a new best and new achievements; free drives show the score
    ///   only. "Next shift" opens the SHIFTS panel (which sits above the summary).
    /// Display only: reads PassengerManager / GameManager / BusDoor, never changes game state. Refreshes 5 times a second.
    /// </summary>
    public class PassengerPanel : MonoBehaviour
    {
        public PassengerManager passengers;
        public BusController bus;
        public BusDoor door;

        Font font; Text paxText, moneyText, comfortText, nextText, hintText; Image comfortFill; RectTransform popupRoot;
        GameObject summary; Text summaryBody, summaryValues; float refreshT;
        Text resultScore, resultParts, resultBody, resultValues, resultBanner; Image[] stars; Image xpFill; GameObject xpBar;
        static Sprite starSprite;
        static readonly Color Dark = new Color(0.06f, 0.09f, 0.08f, 0.82f), Mint = new Color(0.39f, 0.75f, 0.64f), Gold = new Color(0.95f, 0.75f, 0.25f);

        public bool SummaryShown => summary && summary.activeSelf;
        public string SummaryText => summaryBody ? summaryBody.text + "\n" + summaryValues.text : "";
        public string CardText => paxText ? $"{paxText.text} | {moneyText.text} | {comfortText.text} | {nextText.text}" : "";
        public string HintText => hintText ? hintText.text : "";
        /// <summary>For tests: the results column as text (score, parts, career lines, banner).</summary>
        public string ResultText => resultScore ? $"{resultScore.text}\n{resultParts.text}\n{resultBody.text}\n{resultValues.text}\n{resultBanner.text}" : "";
        /// <summary>For tests: how many of the five stars are lit.</summary>
        public int StarsLit { get; private set; }
        /// <summary>For tests: the XP bar fill (0..1), or -1 when hidden (free drive).</summary>
        public float XpBarFill => xpBar && xpBar.activeSelf ? xpFill.fillAmount : -1f;

        void Start()
        {
            if (!bus) bus = FindFirstObjectByType<BusController>();
            if (!passengers && bus) passengers = bus.GetComponent<PassengerManager>();
            if (!door && bus) door = bus.GetComponent<BusDoor>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
            if (GameManager.I) GameManager.I.OnMoneyChanged += Popup;
            RouteArrival.OnArrived += ShowSummary;
            TripRecorder.OnTripScored += ShowResult;
        }

        void OnDestroy()
        {
            if (GameManager.I) GameManager.I.OnMoneyChanged -= Popup;
            RouteArrival.OnArrived -= ShowSummary;
            TripRecorder.OnTripScored -= ShowResult;
        }

        void Update()
        {
            refreshT -= Time.unscaledDeltaTime;
            if (refreshT > 0f) return;
            refreshT = 0.2f;
            var gm = GameManager.I;
            if (passengers)
            {
                paxText.text = $"PASSENGERS  {passengers.onboardDest.Count} / {passengers.capacity}";
                var st = passengers.NextStop;
                nextText.text = st ? $"{Short(st.stopName)}:  {st.waiting.Count} waiting · {passengers.AlightingAt(st)} getting off" : "End of route";
            }
            if (gm)
            {
                moneyText.text = "₹ " + gm.Money.ToString("N0");
                moneyText.color = gm.Money < 0 ? new Color(1f, 0.45f, 0.4f) : Gold;
                comfortText.text = $"Comfort {Mathf.RoundToInt(gm.comfort)} %";
                comfortFill.fillAmount = gm.comfort / 100f;
                comfortFill.color = gm.comfort > 70f ? Mint : gm.comfort > 40f ? Gold : new Color(0.85f, 0.3f, 0.25f);
            }
            hintText.text = Hint();
            hintText.transform.parent.gameObject.SetActive(hintText.text.Length > 0);
        }

        static string Short(string n) => n.Length > 26 ? n.Substring(0, 24) + "…" : n;

        /// <summary>What the driver should do now: only what the navigation card and the toasts do not already say
        /// (the key or tap to press, doors left open, keep left). Display only.</summary>
        string Hint()
        {
            if (!passengers || !door || !bus) return "";
            var st = passengers.NextStop;
            bool inZone = st && st.Contains(bus.transform.position);
            bool touch = Application.isMobilePlatform;
            if (passengers.Exchanging) return "Passengers boarding / getting off…";
            if (door.IsOpenCommanded && !inZone) return touch ? "Doors open — tap DOOR to close" : "Doors open — press E to close";
            if (inZone && !st.served && !door.IsOpenCommanded) return bus.SpeedKmh > 1 ? "Stop the bus at the stop" : touch ? "Tap DOOR to open the doors" : "Press E to open the doors";
            if (passengers.RouteLateral > 0.8f && bus.ForwardSpeed > 5f && passengers.DistanceFromRoute < 8f) return "Keep LEFT!";
            return "";
        }

        void Popup(int delta, string reason)
        {
            if (delta == 0 || !popupRoot) return;
            var t = MakeText(popupRoot, (delta > 0 ? "+₹" : "−₹") + Mathf.Abs(delta) + "  " + reason, 30, delta > 0 ? Gold : new Color(1f, 0.45f, 0.4f), TextAnchor.MiddleRight);
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(1f, 1f); rt.sizeDelta = new Vector2(360, 40);
            rt.anchoredPosition = new Vector2(0, -popupRoot.childCount % 4 * 34f);
            StartCoroutine(Float(t));
        }

        System.Collections.IEnumerator Float(Text t)
        {
            float a = 1.6f; var rt = t.rectTransform; var p0 = rt.anchoredPosition;
            while (a > 0f && t) { a -= Time.unscaledDeltaTime; rt.anchoredPosition = p0 + new Vector2(0, (1.6f - a) * 40f); t.color = new Color(t.color.r, t.color.g, t.color.b, Mathf.Clamp01(a)); yield return null; }
            if (t) Destroy(t.gameObject);
        }

        void ShowSummary(RouteArrival a)
        {
            if (!summary) return;
            var pm = passengers;
            int min = Mathf.FloorToInt(a.ElapsedSeconds / 60f), sec = Mathf.RoundToInt(a.ElapsedSeconds % 60f);
            string route = a.routeName;
            summaryBody.text = $"{route}\n\nDistance\nTime\nStops served\nPassengers carried\nReached their stop\nFares\nTips\nComfort (average / lowest)";
            summaryValues.text = $"\n\n{a.routeLengthM / 1000f:0.0} km\n{min} min {sec:00} s\n{(pm ? pm.TripStopsServed : a.StopsServed)} of {a.StopsTotal}\n" +
                                 $"{(pm ? pm.TripBoarded : 0)}\n{(pm ? pm.TripAlighted : 0)}\n₹ {(pm ? pm.TripFares : 0):N0}\n₹ {(pm ? pm.TripTips : 0):N0}\n" +
                                 $"{(pm ? pm.TripComfortAvg : 100f):0} % / {(pm ? pm.TripComfortMin : 100f):0} %";
            summary.SetActive(true);
        }

        /// <summary>Fills the results column from a scored trip (display only; the save was already updated by TripRecorder).</summary>
        public void ShowResult(TripResult r)
        {
            if (!resultScore || r == null) return;
            StarsLit = r.stars;
            for (int i = 0; i < stars.Length; i++) stars[i].color = i < r.stars ? Gold : new Color(1f, 1f, 1f, 0.15f);
            resultScore.text = $"{r.score} / 100";
            resultParts.text = $"Comfort {r.comfort:0}   Safety {r.safety:0}   Stops {r.service:0}   Speed limits {r.lawful:0}";
            if (!r.career)
            {
                resultBody.text = "Free drive: scored only.\nCareer XP, bonus and reputation\nare not changed.";
                resultValues.text = ""; resultBanner.text = ""; xpBar.SetActive(false);
                return;
            }
            var plan = ShiftPlan.Find(r.shiftId); float mul = plan != null ? CareerModel.Multiplier(plan) : 1f;
            int next = CareerModel.XpToNext(r.xpTotal);
            resultBody.text = "XP earned\nCompletion bonus\nReputation\nLevel";
            resultValues.text = $"+{r.xp} XP{(mul > 1.001f ? $" (×{mul:0.##})" : "")}\n₹ {r.bonus:N0}\n" +
                                $"{r.repBefore:0} → {r.repAfter:0}  {CareerModel.ReputationWord(r.repAfter)}\n" +
                                $"{r.levelAfter} · {CareerModel.Title(r.levelAfter)}";
            xpBar.SetActive(true); xpFill.fillAmount = CareerModel.LevelProgress(r.xpTotal);
            var banner = new System.Collections.Generic.List<string>();
            banner.Add(next > 0 ? $"{r.xpTotal} XP · {next} to level {r.levelAfter + 1}" : $"{r.xpTotal} XP · top level");
            if (r.LevelUp) banner.Add($"LEVEL UP! {CareerModel.Title(r.levelAfter)}: new shifts unlocked");
            if (r.NewBest) banner.Add(r.bestBefore < 0 ? "First score on this shift" : $"New best on this shift (was {r.bestBefore})");
            if (r.newAchievements.Count > 0)
                banner.Add("Achievement" + (r.newAchievements.Count > 1 ? "s" : "") + ": " + string.Join(", ", r.newAchievements.ConvertAll(CareerModel.AchievementName)));
            resultBanner.text = string.Join("\n", banner);
        }

        static Sprite StarSprite()
        {
            if (starSprite) return starSprite;
            const int n = 64; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2f + i * Mathf.PI / 5f, rad = (i % 2 == 0 ? 0.48f : 0.2f) * n; pts[i] = new Vector2(n / 2f + Mathf.Cos(a) * rad, n / 2f + Mathf.Sin(a) * rad - 1.5f); }
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                int inside = 0;   // 4× supersampling for a soft edge
                for (int sy = 0; sy < 2; sy++) for (int sx = 0; sx < 2; sx++) if (InPoly(pts, new Vector2(x + 0.25f + 0.5f * sx, y + 0.25f + 0.5f * sy))) inside++;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(inside * 255 / 4));
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            starSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            return starSprite;
        }

        static bool InPoly(Vector2[] poly, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
            return c;
        }

        // ---------------- UI
        void Build()
        {
            var cgo = new GameObject("PassengerCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 120;
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;

            // card, top-right under the SETTINGS button
            var card = Panel(cgo.transform, "PassengerCard", new Vector2(1f, 1f), new Vector2(-24, -84), new Vector2(440, 190), Dark);
            paxText = Line(card, 0, 40, 34, Color.white, FontStyle.Bold);
            moneyText = Line(card, 1, 46, 32, Gold, FontStyle.Bold);
            comfortText = Line(card, 2, 86, 26, Mint, FontStyle.Normal);
            var barBg = Panel(card, "ComfortBar", new Vector2(0f, 1f), new Vector2(230, -94), new Vector2(190, 18), new Color(1f, 1f, 1f, 0.15f), new Vector2(0f, 1f));
            comfortFill = Panel(barBg, "Fill", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(190, 18), Mint, new Vector2(0f, 0.5f)).GetComponent<Image>();
            comfortFill.type = Image.Type.Filled; comfortFill.fillMethod = Image.FillMethod.Horizontal;
            comfortFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
            nextText = Line(card, 3, 160, 24, new Color(1f, 1f, 1f, 0.8f), FontStyle.Normal);   // below the comfort bar
            var pr = new GameObject("Popups", typeof(RectTransform)).GetComponent<RectTransform>(); pr.SetParent(cgo.transform, false);
            pr.anchorMin = pr.anchorMax = new Vector2(1f, 1f); pr.pivot = new Vector2(1f, 1f); pr.anchoredPosition = new Vector2(-30, -284); pr.sizeDelta = new Vector2(380, 200);
            popupRoot = pr;

            // hint, centre, above the navigation card
            var hint = Panel(cgo.transform, "Hint", new Vector2(0.5f, 0f), new Vector2(0, 330), new Vector2(900, 60), new Color(0.06f, 0.09f, 0.08f, 0.7f), new Vector2(0.5f, 0f));
            hintText = MakeText(hint, "", 32, Color.white, TextAnchor.MiddleCenter); Stretch(hintText.rectTransform);
            hint.gameObject.SetActive(false);

            // trip summary
            var scgo = new GameObject("SummaryCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); scgo.transform.SetParent(transform, false);
            var scv = scgo.GetComponent<Canvas>(); scv.renderMode = RenderMode.ScreenSpaceOverlay; scv.sortingOrder = 520;   // own root: above toasts (10), garage (500), settings (510)
            var ssc = scgo.GetComponent<CanvasScaler>(); ssc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; ssc.referenceResolution = new Vector2(1920, 1080); ssc.matchWidthOrHeight = 1f;
            var s = Panel(scgo.transform, "TripSummary", new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1640, 680), new Color(0.05f, 0.07f, 0.07f, 1f), new Vector2(0.5f, 0.5f));   // opaque (linear blending shows the scene through 0.96); below the arrival toast
            var title = MakeText(s, "TRIP COMPLETE", 46, Gold, TextAnchor.UpperCenter); title.fontStyle = FontStyle.Bold;
            var tr = title.rectTransform; tr.anchorMin = new Vector2(0, 1); tr.anchorMax = new Vector2(1, 1); tr.pivot = new Vector2(0.5f, 1); tr.anchoredPosition = new Vector2(0, -30); tr.sizeDelta = new Vector2(0, 60);
            summaryBody = MakeText(s, "", 30, Color.white, TextAnchor.UpperLeft);
            var br = summaryBody.rectTransform; br.anchorMin = new Vector2(0, 0); br.anchorMax = new Vector2(0.5f, 1); br.offsetMin = new Vector2(60, 120); br.offsetMax = new Vector2(-20, -110);
            summaryValues = MakeText(s, "", 30, Gold, TextAnchor.UpperRight);            // right column, aligned values
            var vr = summaryValues.rectTransform; vr.anchorMin = new Vector2(0, 0); vr.anchorMax = new Vector2(0.5f, 1); vr.offsetMin = new Vector2(60, 120); vr.offsetMax = new Vector2(-40, -110);
            BuildResults(s);
            var btn = new GameObject("Continue", typeof(Image), typeof(Button)); btn.transform.SetParent(s, false);
            btn.GetComponent<Image>().color = new Color(0.2f, 0.24f, 0.23f);
            var bt = btn.GetComponent<RectTransform>(); bt.anchorMin = bt.anchorMax = new Vector2(0.5f, 0f); bt.pivot = new Vector2(0.5f, 0f); bt.anchoredPosition = new Vector2(-170, 36); bt.sizeDelta = new Vector2(300, 70);
            var bl = MakeText(bt, "CONTINUE", 32, Color.white, TextAnchor.MiddleCenter); Stretch(bl.rectTransform);
            btn.GetComponent<Button>().onClick.AddListener(() => summary.SetActive(false));
            var nb = new GameObject("NextShift", typeof(Image), typeof(Button)); nb.transform.SetParent(s, false);
            nb.GetComponent<Image>().color = new Color(0.25f, 0.45f, 0.38f);
            var nr = nb.GetComponent<RectTransform>(); nr.anchorMin = nr.anchorMax = new Vector2(0.5f, 0f); nr.pivot = new Vector2(0.5f, 0f); nr.anchoredPosition = new Vector2(170, 36); nr.sizeDelta = new Vector2(300, 70);
            var nl = MakeText(nr, "NEXT SHIFT", 32, Color.white, TextAnchor.MiddleCenter); Stretch(nl.rectTransform);
            nb.GetComponent<Button>().onClick.AddListener(() => FindFirstObjectByType<ShiftSelectPanel>()?.Open());   // the SHIFTS panel (order 530) opens above the summary
            summary = scgo; summary.SetActive(false);
        }

        void BuildResults(RectTransform s)
        {
            var col = new GameObject("Results", typeof(RectTransform)).GetComponent<RectTransform>(); col.SetParent(s, false);
            col.anchorMin = new Vector2(0.5f, 0f); col.anchorMax = new Vector2(1f, 1f); col.offsetMin = new Vector2(30, 120); col.offsetMax = new Vector2(-60, -110);
            var div = Panel(s, "Divider", new Vector2(0.5f, 0.5f), new Vector2(0, 5), new Vector2(2, 400), new Color(1f, 1f, 1f, 0.12f));
            stars = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var st = Panel(col, "Star", new Vector2(0f, 1f), new Vector2(i * 62f, 0), new Vector2(56, 56), Color.white, new Vector2(0f, 1f)).GetComponent<Image>();
                st.sprite = StarSprite(); stars[i] = st;
            }
            resultScore = MakeText(col, "", 46, Color.white, TextAnchor.UpperRight); resultScore.fontStyle = FontStyle.Bold;
            Place(resultScore.rectTransform, 0, 60);
            resultParts = MakeText(col, "", 22, Mint, TextAnchor.UpperLeft);
            Place(resultParts.rectTransform, 72, 30);
            resultBody = MakeText(col, "", 30, Color.white, TextAnchor.UpperLeft);
            Place(resultBody.rectTransform, 118, 160);
            resultValues = MakeText(col, "", 30, Gold, TextAnchor.UpperRight);
            Place(resultValues.rectTransform, 118, 160);
            xpBar = Panel(col, "XpBar", new Vector2(0f, 1f), new Vector2(0, -282), new Vector2(0, 12), new Color(1f, 1f, 1f, 0.15f), new Vector2(0f, 1f)).gameObject;
            var xr = xpBar.GetComponent<RectTransform>(); xr.anchorMax = new Vector2(1f, 1f); xr.sizeDelta = new Vector2(0, 12);
            xpFill = Panel(xr, "Fill", new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, Mint, new Vector2(0f, 0.5f)).GetComponent<Image>();
            var fr = xpFill.rectTransform; fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
            xpFill.type = Image.Type.Filled; xpFill.fillMethod = Image.FillMethod.Horizontal;
            xpFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
            resultBanner = MakeText(col, "", 25, Gold, TextAnchor.UpperLeft);
            Place(resultBanner.rectTransform, 304, 120);
            xpBar.SetActive(false);
            for (int i = 0; i < 5; i++) stars[i].color = new Color(1f, 1f, 1f, 0.15f);
        }

        static void Place(RectTransform r, float top, float height)
        { r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(0.5f, 1); r.anchoredPosition = new Vector2(0, -top); r.sizeDelta = new Vector2(0, height); }

        RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color c, Vector2? pivot = null)
        {
            var g = new GameObject(name, typeof(Image)); g.transform.SetParent(parent, false);
            g.GetComponent<Image>().color = c; g.GetComponent<Image>().raycastTarget = false;
            var r = g.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = anchor; r.pivot = pivot ?? anchor; r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        Text Line(RectTransform card, int row, float y, int size, Color c, FontStyle style)
        {
            var t = MakeText(card, "", size, c, TextAnchor.MiddleLeft); t.fontStyle = style;
            var r = t.rectTransform; r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(22, -y + 26); r.sizeDelta = new Vector2(-30, 40);
            if (row == 1) { r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(0, 1); r.sizeDelta = new Vector2(200, 40); r.anchoredPosition = new Vector2(22, -66); }
            if (row == 2) { r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(0, 1); r.sizeDelta = new Vector2(200, 34); r.anchoredPosition = new Vector2(230, -62); }
            return t;
        }

        Text MakeText(Transform parent, string s, int size, Color c, TextAnchor a)
        {
            var g = new GameObject("Text", typeof(Text)); g.transform.SetParent(parent, false);
            var t = g.GetComponent<Text>(); t.font = font; t.fontSize = size; t.color = c; t.alignment = a; t.text = s;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; }
    }
}
