using UnityEngine;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// Passenger card, driving hint and trip summary (P3-03). Built at runtime (uGUI, same style as GameSettingsPanel):
    ///   Card (top right, left of the pause button; UI stage 7): passengers aboard / capacity, comfort and its bar, the next
    ///   stop with its distance, waiting and getting-off counts, and the balance (with "+₹45 ticket" popups).
    ///   Hint (top centre, under the navigation card): what to do now at a stop ("Press E to open the doors", "Keep LEFT!").
    ///   Trip summary when the bus reaches the destination (RouteArrival.OnArrived): passengers carried, fares, tips,
    ///   stops served, comfort, time and distance; "Continue" closes it (the drive goes on). UI stage 8: a UiKit sheet over a
    ///   scrim, fitted to the safe area (narrower on 4:3), fading in (instant with reduced motion).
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

        Font font; string cardText = ""; Text paxText, moneyText, comfortText, nextText, hintText; Image comfortFill; RectTransform popupRoot;
        GameObject summary; Text summaryBody, summaryValues; float refreshT;
        Text resultScore, resultParts, resultBody, resultValues, resultBanner; Image[] stars; Image xpFill; GameObject xpBar;
        static Sprite starSprite;
        static readonly Color Gold = new Color(0.95f, 0.75f, 0.25f);

        public bool SummaryShown => summary && summary.activeSelf;
        public string SummaryText => summaryBody ? summaryTitle.text + "\n" + summaryBody.text + "\n" + summaryValues.text : "";
        public string CardText => paxText ? cardText : "";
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
            font = UiTheme.Current.BodyFont;   // money popups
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
            PlaceCard();
            var gm = GameManager.I;
            if (passengers)
            {
                paxText.text = $"{passengers.onboardDest.Count} / {passengers.capacity}";
                var st = passengers.NextStop; float d = passengers.NextStopDistance;
                string far = d >= 1000f ? $"{d / 1000f:0.0} km" : $"{d:0} m";
                nextText.text = !st ? "End of route" : d < 300f ? $"{st.waiting.Count} waiting · {passengers.AlightingAt(st)} getting off" : $"{Short(st.stopName)} · {far}";      // near the stop: who is there
            }
            if (gm)
            {
                var th = BharatBus.UI.UiTheme.Current;
                moneyText.text = gm.Money < 0 ? $"Balance −₹{-gm.Money:N0}" : $"Balance ₹{gm.Money:N0}";
                moneyText.color = gm.Money < 0 ? th.danger : th.text3;
                comfortText.text = $"Comfort {Mathf.RoundToInt(gm.comfort)} %";
                var cc = gm.comfort > 70f ? th.accent : gm.comfort > 40f ? th.warning : th.danger;
                comfortFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(gm.comfort / 100f), 1f); comfortFill.color = cc; comfortText.color = cc;
                if (gm.Money != lastMoney) { if (lastMoney != int.MinValue) moneyT = 6f; lastMoney = gm.Money; }      // the balance shows for a moment when it changes
                moneyT -= 0.2f; bool money = moneyT > 0f; if (moneyText.gameObject.activeSelf != money) { moneyText.gameObject.SetActive(money); nextText.gameObject.SetActive(!money); }
            }
            cardText = $"Passengers {paxText.text} | {moneyText.text} | {comfortText.text} | {nextText.text}";
            hintText.text = Hint();
            hintText.transform.parent.gameObject.SetActive(hintText.text.Length > 0);
        }

        HudTouchLayout switches;
        const float NarrowWidth = 1900f;      // canvas units: below this the cluster, turn card, this card and the buttons do not fit in one row

        /// <summary>Beside the top-right buttons, or under them on a narrow (tablet-shaped) screen.</summary>
        void PlaceCard()
        {
            var card = (RectTransform)paxText.transform.parent.parent; bool narrow = ((RectTransform)card.parent).rect.width < NarrowWidth;
            bool wide = HudZones.Wide; var corner = new Vector2(wide ? 0f : 1f, 1f); if (card.pivot != corner) card.anchorMin = card.anchorMax = card.pivot = popupRoot.anchorMin = popupRoot.anchorMax = popupRoot.pivot = corner;
            if (wide) { card.localScale = Vector3.one; card.anchoredPosition = new Vector2(28, -140); popupRoot.anchoredPosition = new Vector2(28, -236); return; }      // top left, under pause and hide
            // with large buttons the gear lever reaches up to the top row: the card then stands left of the switches, and makes way for the open tray
            if (!switches) switches = FindFirstObjectByType<HudTouchLayout>();
            bool large = narrow && switches && switches.SwitchBase > 0f && UiScale.Touch > 1.3f; card.localScale = large && switches.TrayOpen ? Vector3.zero : Vector3.one;
            card.anchoredPosition = large ? new Vector2(-260f * UiScale.Touch / UiScale.Text, -140) : narrow ? new Vector2(-28, -140) : new Vector2(-348, -28);
            popupRoot.anchoredPosition = narrow ? new Vector2(-28, -236) : new Vector2(-348, -140);
        }

        int lastMoney = int.MinValue; float moneyT;
        static string Short(string n) => n.Length > 20 ? n.Substring(0, 18) + "…" : n;

        /// <summary>What the driver should do now: only what the navigation card and the toasts do not already say
        /// (the key or tap to press, doors left open, keep left). Display only.</summary>
        string Hint()
        {
            if (!passengers || !door || !bus || HudPanels.Asleep) return "";
            var st = passengers.NextStop;
            bool inZone = st && st.Contains(bus.transform.position);
            bool touch = Application.isMobilePlatform;
            if (passengers.Exchanging) return "Passengers boarding / getting off…";
            if (door.IsOpenCommanded && !inZone) return touch ? "Doors open: tap Close doors" : "Doors open: press E to close";
            if (inZone && !st.served && !door.IsOpenCommanded) return bus.SpeedKmh > 1 ? "Stop the bus at the stop" : touch ? "Tap Open doors" : "Press E to open the doors";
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
            summaryTitle.text = route; summarySub.text = $"{a.routeLengthM / 1000f:0.0} km · {min} min {sec:00} s";
            summaryBody.text = "Distance\nTime\nStops served\nPassengers carried\nReached their stop\nFares\nTips\nComfort (average / lowest)";
            summaryValues.text = $"{a.routeLengthM / 1000f:0.0} km\n{min} min {sec:00} s\n{(pm ? pm.TripStopsServed : a.StopsServed)} of {a.StopsTotal}\n" +
                                 $"{(pm ? pm.TripBoarded : 0)}\n{(pm ? pm.TripAlighted : 0)}\n₹ {(pm ? pm.TripFares : 0):N0}\n₹ {(pm ? pm.TripTips : 0):N0}\n" +
                                 $"{(pm ? pm.TripComfortAvg : 100f):0} % / {(pm ? pm.TripComfortMin : 100f):0} %";
            OpenSummary();
        }

        /// <summary>Fills the results column from a scored trip (display only; the save was already updated by TripRecorder).</summary>
        public void ShowResult(TripResult r)
        {
            if (!resultScore || r == null) return;
            StarsLit = r.stars;
            for (int i = 0; i < stars.Length; i++) stars[i].color = i < r.stars ? UiTheme.Current.gold : StarOff;
            resultScore.text = $"{r.score} / 100";
            resultParts.text = $"Comfort {r.comfort:0}   Safety {r.safety:0}   Stops {r.service:0}   Speed limits {r.lawful:0}";
            if (!r.career)
            {
                resultBody.text = "Free drive: scored only.\nCareer XP, bonus and reputation are not changed.";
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
            // UI stage 7: the card and the hint on the UiKit design system, inside the safe area
            var th = BharatBus.UI.UiTheme.Current;
            var cv = BharatBus.UI.UiKit.Canvas(transform, "PassengerCanvas", 120, out var safe); var cgo = cv.gameObject;
            // card, top right, left of the pause button (88 + 12)
            var cardImg = BharatBus.UI.UiKit.Panel(safe, BharatBus.UI.PanelStyle.Glass, "PassengerCard"); var card = cardImg.rectTransform;
            BharatBus.UI.UiKit.Place(card, new Vector2(1f, 1f), new Vector2(330, 0), new Vector2(-348, -28));   // left of the camera, hide-panels and pause buttons
            cardImg.color = new Color(th.charcoal.r, th.charcoal.g, th.charcoal.b, 0.62f);
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            BharatBus.UI.UiKit.Column(card, 5, new RectOffset(16, 18, 8, 10));
            var top = BharatBus.UI.UiKit.Rect(card, "Top"); BharatBus.UI.UiKit.Size(top, -1, 30);
            paxText = BharatBus.UI.UiKit.Label(top, "", BharatBus.UI.TextStyle.H3); BharatBus.UI.UiKit.Fill(paxText.rectTransform, 38);
            var pic = BharatBus.UI.HudSprites.Symbol(top, "People", "people", 48, th.text); BharatBus.UI.UiKit.Place(pic.rectTransform, new Vector2(0, 0.5f), new Vector2(48, 48), new Vector2(-8, 0));
            comfortText = BharatBus.UI.UiKit.Label(top, "", BharatBus.UI.TextStyle.Label, th.accent, TextAnchor.MiddleRight); comfortText.fontStyle = FontStyle.Bold; BharatBus.UI.UiKit.Fill(comfortText.rectTransform);
            var track = BharatBus.UI.UiKit.Shape(card, "ComfortBar", th.lineStrong, 3); BharatBus.UI.UiKit.Size(track, -1, 4);
            comfortFill = BharatBus.UI.UiKit.Shape(track.transform, "Fill", th.accent, 3); var cfr = comfortFill.rectTransform; cfr.anchorMin = Vector2.zero; cfr.anchorMax = Vector2.one; cfr.offsetMin = cfr.offsetMax = Vector2.zero;
            nextText = BharatBus.UI.UiKit.Label(card, "", BharatBus.UI.TextStyle.Label);
            moneyText = BharatBus.UI.UiKit.Label(card, "", BharatBus.UI.TextStyle.Caption);
            var pr = new GameObject("Popups", typeof(RectTransform)).GetComponent<RectTransform>(); pr.SetParent(safe, false);
            pr.anchorMin = pr.anchorMax = new Vector2(1f, 1f); pr.pivot = new Vector2(1f, 1f); pr.anchoredPosition = new Vector2(-348, -140); pr.sizeDelta = new Vector2(380, 200);
            popupRoot = pr;

            // hint: centre, under the navigation card, in the driver's view only while there is something to do
            var hintImg = BharatBus.UI.UiKit.Panel(safe, BharatBus.UI.PanelStyle.Glass, "Hint"); var hint = hintImg.rectTransform;
            BharatBus.UI.UiKit.Place(hint, new Vector2(0.5f, 1f), new Vector2(0, 56), new Vector2(0, -150));
            hint.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            BharatBus.UI.UiKit.Row(hint, 0, new RectOffset(30, 30, 0, 0), TextAnchor.MiddleCenter);
            hintText = BharatBus.UI.UiKit.Label(hint, "", BharatBus.UI.TextStyle.H3, null, TextAnchor.MiddleCenter); hintText.horizontalOverflow = HorizontalWrapMode.Overflow; BharatBus.UI.UiKit.Size(hintText, -1, 64);
            hint.gameObject.SetActive(false);

            BuildSummary();
        }

        // ---------------- trip summary and results (UI stage 8: UiKit sheet, safe area, fade in)
        RectTransform sheet, summarySafe; CanvasGroup sheetGroup; Text summaryTitle, summarySub;

        void BuildSummary()
        {
            var th = UiTheme.Current;
            var scv = UiKit.Canvas(transform, "SummaryCanvas", 520, out var safe);   // own root: above toasts (10), garage (500), settings (510); SHIFTS (530) opens above it
            summarySafe = safe;
            var scrim = UiKit.Panel(scv.transform, PanelStyle.Scrim, "Scrim"); UiKit.Fill(scrim.rectTransform); scrim.transform.SetAsFirstSibling();
            var sh = UiKit.Panel(safe, PanelStyle.Surface, "TripSummary"); sheet = sh.rectTransform;
            UiKit.Place(sheet, new Vector2(0.5f, 0.5f), new Vector2(1640, 780), Vector2.zero);
            var edge = UiKit.Shape(sheet, "Border", th.lineStrong, th.radiusSheet, 1); UiKit.Fill(edge.rectTransform);
            sheetGroup = sheet.gameObject.AddComponent<CanvasGroup>();

            // header: kicker, the route, distance and time
            var kick = UiKit.Label(sheet, "TRIP COMPLETE", TextStyle.Label, th.accent); kick.fontStyle = FontStyle.Bold; Top(kick.rectTransform, 56, 40, 26);
            summaryTitle = UiKit.Label(sheet, "", TextStyle.H1); Top(summaryTitle.rectTransform, 56, 72, 50);
            summarySub = UiKit.Label(sheet, "", TextStyle.Body, th.text2); Top(summarySub.rectTransform, 56, 128, 30);
            var rule = UiKit.Shape(sheet, "Rule", th.line); Top(rule.rectTransform, 56, 178, 1);

            // left: the trip in label / value rows (one Text per column keeps the rows aligned)
            var left = UiKit.Rect(sheet, "Trip"); left.anchorMin = new Vector2(0, 0); left.anchorMax = new Vector2(0.5f, 1); left.offsetMin = new Vector2(56, 140); left.offsetMax = new Vector2(-40, -206);
            var lk = UiKit.Label(left, "YOUR TRIP", TextStyle.Caption); lk.fontStyle = FontStyle.Bold; Top(lk.rectTransform, 0, 0, 24);
            summaryBody = UiKit.Label(left, "", TextStyle.Body, th.text2, TextAnchor.UpperLeft); Top(summaryBody.rectTransform, 0, 40, 340); summaryBody.lineSpacing = 1.45f;
            summaryValues = UiKit.Label(left, "", TextStyle.Body, th.text, TextAnchor.UpperRight); Top(summaryValues.rectTransform, 0, 40, 340); summaryValues.lineSpacing = 1.45f; summaryValues.fontStyle = FontStyle.Bold;
            var div = UiKit.Shape(sheet, "Divider", th.line); var dr = div.rectTransform; dr.anchorMin = new Vector2(0.5f, 0); dr.anchorMax = new Vector2(0.5f, 1); dr.offsetMin = new Vector2(0, 150); dr.offsetMax = new Vector2(1, -206);

            BuildResults(sheet);

            // actions: Continue (secondary), Next shift (primary), bottom right; ≥ 88 tall
            var row = UiKit.Rect(sheet, "Actions"); row.anchorMin = new Vector2(1, 0); row.anchorMax = new Vector2(1, 0); row.pivot = new Vector2(1, 0); row.anchoredPosition = new Vector2(-56, 40); row.sizeDelta = new Vector2(700, th.touch);
            UiKit.Row(row, 16, null, TextAnchor.MiddleRight);
            var cont = UiKit.Button(row, "Continue driving", ButtonVariant.Secondary, () => summary.SetActive(false), "Continue"); UiKit.Size(cont, 300, th.touch);
            var next = UiKit.Button(row, "Next shift", ButtonVariant.Primary, () => FindFirstObjectByType<ShiftSelectPanel>()?.Open(), "NextShift"); UiKit.Size(next, 300, th.touch);   // the SHIFTS panel (order 530) opens above the summary
            summary = scv.gameObject; summary.SetActive(false);
        }

        /// <summary>Anchors a child to the top of its parent: left inset, distance from the top, height.</summary>
        static void Top(RectTransform r, float left, float top, float height)
        { r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(0.5f, 1); r.offsetMin = new Vector2(left, -top - height); r.offsetMax = new Vector2(left > 0 ? -left : 0, -top); }

        void OpenSummary()
        {
            // fit the sheet to the safe area (4:3 tablets are narrower than the 1640 design width)
            float w = summarySafe.rect.width > 1f ? Mathf.Min(1640f, summarySafe.rect.width - 64f) : 1640f;
            float h = summarySafe.rect.height > 1f ? Mathf.Min(780f, summarySafe.rect.height - 48f) : 780f;
            sheet.sizeDelta = new Vector2(w, h);
            summary.SetActive(true);
            UiFade.In(sheetGroup, UiTheme.Current.screenTime);
        }

        void BuildResults(RectTransform s)
        {
            var th = UiTheme.Current;
            var col = UiKit.Rect(s, "Results"); col.anchorMin = new Vector2(0.5f, 0f); col.anchorMax = new Vector2(1f, 1f); col.offsetMin = new Vector2(40, 140); col.offsetMax = new Vector2(-56, -206);
            var rk = UiKit.Label(col, "SCORE", TextStyle.Caption); rk.fontStyle = FontStyle.Bold; Top(rk.rectTransform, 0, 0, 24);
            stars = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var st = UiKit.Shape(col, "Star", Color.white); var sr = st.rectTransform;
                sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(0f, 1f); sr.anchoredPosition = new Vector2(i * 54f, -40); sr.sizeDelta = new Vector2(48, 48);
                st.sprite = StarSprite(); stars[i] = st;
            }
            resultScore = UiKit.Label(col, "", TextStyle.Display, th.text, TextAnchor.UpperRight); Top(resultScore.rectTransform, 0, 28, 70);
            resultParts = UiKit.Label(col, "", TextStyle.Label, th.text2); Top(resultParts.rectTransform, 0, 104, 28);
            resultBody = UiKit.Label(col, "", TextStyle.Body, th.text2, TextAnchor.UpperLeft); Top(resultBody.rectTransform, 0, 148, 150); resultBody.lineSpacing = 1.45f;
            resultValues = UiKit.Label(col, "", TextStyle.Body, th.text, TextAnchor.UpperRight); Top(resultValues.rectTransform, 0, 148, 150); resultValues.lineSpacing = 1.45f; resultValues.fontStyle = FontStyle.Bold;
            var track = UiKit.Shape(col, "XpBar", th.lineStrong, 3); Top(track.rectTransform, 0, 300, 8); xpBar = track.gameObject;
            xpFill = UiKit.Shape(track.transform, "Fill", th.gold); UiKit.Fill(xpFill.rectTransform);
            xpFill.type = Image.Type.Filled; xpFill.fillMethod = Image.FillMethod.Horizontal;
            xpFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
            resultBanner = UiKit.Label(col, "", TextStyle.Label, th.gold, TextAnchor.UpperLeft); Top(resultBanner.rectTransform, 0, 320, 110); resultBanner.lineSpacing = 1.3f;
            xpBar.SetActive(false);
            for (int i = 0; i < 5; i++) stars[i].color = StarOff;
        }

        static Color StarOff => new Color(1f, 1f, 1f, 0.12f);

        Text MakeText(Transform parent, string s, int size, Color c, TextAnchor a)
        {
            var g = new GameObject("Text", typeof(Text)); g.transform.SetParent(parent, false);
            var t = g.GetComponent<Text>(); t.font = font; t.fontSize = size; t.color = c; t.alignment = a; t.text = s;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }

    }
}
