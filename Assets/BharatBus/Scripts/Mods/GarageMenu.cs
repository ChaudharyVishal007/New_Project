using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus.Mods
{
    /// <summary>
    /// In-game garage (the shipping build has no menu scene): built-in HRTC bus + imported vehicles with preview,
    /// author, dimensions, axles and status; Drive / Built-in bus / Remove / Import file / Rescan. Builds its own
    /// uGUI overlay at runtime. Opened from the GARAGE button (or G in the Editor). Pauses the game while open.
    /// </summary>
    public class GarageMenu : MonoBehaviour
    {
        public VehicleHost host;
        public const string PickerCallbackObject = "GarageMenu";

        Canvas canvas; GameObject panel; RectTransform listContent; Text status; RawImage preview; Button driveBtn, removeBtn;
        Font font; Texture2D previewTex; string selectedId = ModSchema.BuiltInId; bool wasPaused;
        // UI stage 3 (showroom): structured details on the UiKit design system
        Text kindText, nameText, descText, previewNote, condText; RectTransform specGrid; UiTabs viewTabs; ShowroomCamera showroom;
        string details = "";
        /// <summary>The selected vehicle's details as one rich-text summary (name, origin, size, seats, powertrain) (tests).</summary>
        public string Details => details;
        LiveryLoader paint; GameObject paintRow; Text paintName;   // P5-01: paint for the built-in bus
        GameObject servicePanel; Text serviceText, serviceTitle; readonly Dictionary<ConditionModel.Part, (Text label, Button btn)> serviceRows = new Dictionary<ConditionModel.Part, (Text, Button)>();
        Button serviceAllBtn;   // P5-03
        static UiTheme Th => UiTheme.Current;
        static readonly Color Dark = new Color(0.06f, 0.09f, 0.08f, 0.94f);

        public bool IsOpen => panel && panel.activeSelf;
        /// <summary>The built-in bus's paint (tests).</summary>
        public LiveryLoader Paint => paint;
        /// <summary>The paint row as shown: visible, and its label (tests).</summary>
        public bool PaintRowShown => paintRow && paintRow.activeInHierarchy;
        public string PaintLabel => paintName ? paintName.text : "";
        public string StatusText => status ? status.text : "";
        /// <summary>The SERVICE panel's part lines as shown (tests).</summary>
        public string ServiceText { get { var s = ""; foreach (var kv in serviceRows) s += kv.Value.label.text + "\n"; return s + (serviceText ? serviceText.text : ""); } }
        public bool ServiceOpen => servicePanel && servicePanel.activeSelf;

        void Start()
        {
            gameObject.name = PickerCallbackObject;   // the Android file picker reports back by object name
            if (!host) host = FindFirstObjectByType<VehicleHost>();
            if (host) { paint = host.GetComponent<LiveryLoader>(); if (!paint) paint = host.gameObject.AddComponent<LiveryLoader>(); }   // applies the saved paint
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUi();
            panel.SetActive(false);
        }

        void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            if ((!KeyBindingsPanel.I || !KeyBindingsPanel.I.IsOpen) && KeyBindings.Down(GameKey.Garage)) { if (IsOpen) Close(); else Open(); }
#endif
        }

        public void Open()
        {
            if (!host) return;
            wasPaused = GameManager.I && GameManager.I.Paused;
            GameManager.I?.SetPaused(true);
            selectedId = host.ActiveId;
            paint?.Reload();   // player paint files added since
            var sw = System.Diagnostics.Stopwatch.StartNew();
            panel.SetActive(true); BharatBus.UI.UiFade.Open(panel);
            HideHud(true);
            Refresh();
            if (showroom) { showroom.Begin(); viewTabs?.Select((int)showroom.Current, false); }
            Debug.Log($"[ModPerf] garage open {sw.ElapsedMilliseconds} ms ({ModRegistry.Installed.Count} imported)");
        }

        public void Close()
        {
            CloseService(); if (workshop && workshop.IsOpen) workshop.Close();
            if (showroom) showroom.End();
            panel.SetActive(false);
            HideHud(false);
            if (!wasPaused) GameManager.I?.SetPaused(false);
        }

        // ---------------- actions
        void Drive()
        {
            var bc = host.GetComponent<BusController>();
            if (bc && bc.SpeedKmh > 3f) { SetStatus("Stop the bus before changing vehicle.", true); return; }
            bool ok = host.Select(selectedId);
            SetStatus(ok ? $"Now driving: {NameOf(selectedId)}" : $"Could not load: {host.LastError}. The HRTC bus is back.", !ok);
            Refresh();
        }

        /// <summary>The workshop of the selected bus. Another bus is put in the bay first; a running workshop is unaffected.</summary>
        public void OpenWorkshop()
        {
            if (host.ActiveId != selectedId) { Drive(); if (host.ActiveId != selectedId) return; }
            if (!workshop) workshop = gameObject.AddComponent<WorkshopMenu>();
            workshop.Open(host, showroom, NameOf(selectedId), () => { canvas.enabled = true; if (showroom) { showroom.SetView(ShowroomCamera.View.FrontQuarter); viewTabs?.Select(0, false); } Refresh(); });
            if (workshop.IsOpen) canvas.enabled = false; else SetStatus("The workshop works on the built-in buses only.", true);
        }
        WorkshopMenu workshop;
        /// <summary>The workshop screen once opened (tests).</summary>
        public WorkshopMenu Workshop => workshop;

        void BuiltIn() { selectedId = ModSchema.BuiltInId; Drive(); }

        void Remove()
        {
            if (selectedId == ModSchema.BuiltInId || (ModRegistry.Find(selectedId)?.builtIn ?? false)) return;
            if (host.ActiveId == selectedId) host.Select(ModSchema.BuiltInId);
            bool ok = ModRegistry.Remove(selectedId, out var msg);
            SetStatus(msg, !ok);
            selectedId = host.ActiveId; Refresh();
        }

        /// <summary>Steps the paint by <paramref name="dir"/> (±1), wrapping; reports a player file that could not be used.</summary>
        public void StepPaint(int dir)
        {
            if (!paint) return;
            int target = ((paint.Current + dir) % paint.Count + paint.Count) % paint.Count; string n = paint.NameOf(target);
            SaveData.Current.PartsOf(ModSchema.BuiltInId).paint = "";      // this row replaces a workshop colour
            bool ok = paint.Apply(target);
            SetStatus(ok ? $"Paint: {paint.CurrentName}" : $"Paint '{n}' not used: {paint.LastError}. Factory paint is on.", !ok);
            ShowPaint();
        }

        /// <summary>Writes the painting template into the paint folder and says where.</summary>
        public void ExportTemplate()
        {
            string p = paint ? paint.ExportTemplate() : null;
            SetStatus(p != null ? $"Template written: {p}. Paint a 2048×2048 PNG on it, put it in that folder, then reopen the garage."
                                : "Template not written: " + (paint ? paint.LastError : "no bus"), p == null);
        }

        void ShowPaint()
        {
            if (!paintRow) return;
            paintRow.SetActive(paint && selectedId == ModSchema.BuiltInId);
            if (paint) paintName.text = $"{paint.CurrentName}  ({paint.Current + 1}/{paint.Count})";
        }

        // ---------------- SERVICE (P5-03): condition and repairs of the selected vehicle
        BusCondition Cond => host ? host.GetComponent<BusCondition>() : null;
        SaveData.VehicleCondition SelectedRecord => SaveData.Current.ConditionOf(selectedId);

        /// <summary>Opens the SERVICE panel for the vehicle selected in the list.</summary>
        public void OpenService() { if (!servicePanel) return; servicePanel.transform.SetAsLastSibling(); servicePanel.SetActive(true); ShowService(); }
        public void CloseService() { if (servicePanel) servicePanel.SetActive(false); }

        void ShowService()
        {
            var c = SelectedRecord;
            serviceTitle.text = $"SERVICE · {NameOf(selectedId)}   ({c.km:0.0} km)";
            foreach (var p in ConditionModel.Parts)
            {
                var (label, btn) = serviceRows[p];
                float h = ConditionModel.Health(c, p); int cost = ConditionModel.RepairCost(c, p);
                string state = h < ConditionModel.WarnWorn ? "  WORN OUT" : h < ConditionModel.WarnSoon ? "  service soon" : "";
                label.text = $"{ConditionModel.NameOf(p),-7} {h:0} %{state}";
                label.color = h < ConditionModel.WarnWorn ? Th.danger : h < ConditionModel.WarnSoon ? Th.warning : Th.text;
                btn.interactable = cost > 0;
                UiKit.LabelOf(btn).text = cost > 0 ? $"Repair  {Compat.INR(cost)}" : "As new";
            }
            int all = ConditionModel.ServiceCost(c);
            serviceAllBtn.interactable = all > 0;
            UiKit.LabelOf(serviceAllBtn).text = all > 0 ? $"Service all  {Compat.INR(all)}" : "Nothing to service";
            serviceText.text = $"Worn brakes stop longer, worn tyres grip less, a worn engine pulls less. Money: {Compat.INR(SaveData.Current.money)}";
        }

        bool CanRepair()
        {
            var bc = host.GetComponent<BusController>();
            if (bc && bc.SpeedKmh > 1f && host.ActiveId == selectedId) { SetStatus("Stop the bus before servicing it.", true); return false; }
            return Cond != null;
        }

        void RepairPart(ConditionModel.Part p)
        {
            if (!CanRepair()) return;
            int paid = Cond.Repair(SelectedRecord, p);
            SetStatus(paid > 0 ? $"{ConditionModel.NameOf(p)} repaired: {Compat.INR(paid)}" : "Nothing to repair.", false);
            SaveData.Save(); ShowService();
        }

        void ServiceAll()
        {
            if (!CanRepair()) return;
            int paid = 0; foreach (var p in ConditionModel.Parts) paid += Cond.Repair(SelectedRecord, p);
            SetStatus(paid > 0 ? $"Full service: {Compat.INR(paid)}" : "Nothing to service.", false);
            SaveData.Save(); ShowService();
        }

        void BuildService(Transform parent)
        {
            var t = Th;
            var sheet = UiKit.Panel(parent, PanelStyle.Surface, "ServicePanel"); sheet.raycastTarget = true; servicePanel = sheet.gameObject;
            UiKit.Fill(sheet.rectTransform);   // covers the details column
            var col = UiKit.Rect(sheet.transform, "Content"); UiKit.Fill(col, 36, 32, 36, 36); UiKit.Column(col, 14);
            serviceTitle = UiKit.Label(col, "SERVICE", TextStyle.H1); serviceTitle.resizeTextForBestFit = true; serviceTitle.resizeTextMinSize = 24; serviceTitle.resizeTextMaxSize = t.sizeH1; UiKit.Size(serviceTitle, -1, 52);
            foreach (var p in ConditionModel.Parts)
            {
                var row = UiKit.Rect(col, "Row_" + p); UiKit.Row(row, 14, null, TextAnchor.MiddleLeft); UiKit.Size(row, -1, t.touch);
                var l = UiKit.Label(row, "", TextStyle.Body); UiKit.Size(l, -1, t.touch, 1);
                var part = p; var b = UiKit.Button(row, "Repair", ButtonVariant.Secondary, () => RepairPart(part), "Repair_" + p); UiKit.Size(b, 260, 72);
                serviceRows[p] = (l, b);
            }
            var actions = UiKit.Rect(col, "Actions"); UiKit.Row(actions, 12, null, TextAnchor.MiddleLeft, true); UiKit.Size(actions, -1, t.touch);
            serviceAllBtn = UiKit.Button(actions, "Service all", ButtonVariant.Primary, ServiceAll, "ServiceAll"); UiKit.Size(serviceAllBtn, -1, t.touch, 2);
            UiKit.LabelOf(serviceAllBtn).fontSize = 26;
            var back = UiKit.Button(actions, "Back", ButtonVariant.Secondary, CloseService, "ServiceBack"); UiKit.Size(back, -1, t.touch, 1);
            serviceText = UiKit.Label(col, "", TextStyle.Label);
            servicePanel.SetActive(false);
        }

        void Rescan()
        {
            var results = ModRegistry.ScanIncoming();
            if (results.Count == 0) SetStatus("No new .vehiclemod files in " + ModRegistry.Root, false);
            else
            {
                int ok = results.FindAll(r => r.ok).Count;
                var fails = results.FindAll(r => !r.ok);
                SetStatus($"Imported {ok} of {results.Count}." + (fails.Count > 0 ? " Failed: " + fails[0].errors[0] : ""), fails.Count > 0);
            }
            Refresh();
        }

        void PickFile()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Directory.CreateDirectory(ModRegistry.IncomingFolder);
            string dest = Path.Combine(ModRegistry.IncomingFolder, "picked_" + System.DateTime.UtcNow.Ticks + ".vehiclemod");
            try
            {
                using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var act = unity.GetStatic<AndroidJavaObject>("currentActivity");
                using var picker = new AndroidJavaClass("com.bharatbus.modpicker.ModPicker");
                picker.CallStatic("pick", act, dest, PickerCallbackObject, nameof(OnFilePicked));
                SetStatus("Choose a .vehiclemod file…", false);
            }
            catch (System.Exception e) { SetStatus("File picker unavailable: " + e.Message + ". Copy files to " + ModRegistry.Root, true); }
#else
            SetStatus("In the Editor/PC, copy .vehiclemod files to:\n" + ModRegistry.Root + "\nthen press Rescan.", false);
#endif
        }

        /// <summary>Called by the Android picker (UnitySendMessage): "ok:&lt;path&gt;", "cancel" or "error:&lt;message&gt;".</summary>
        public void OnFilePicked(string result)
        {
            if (result == null || result == "cancel") { SetStatus("No file chosen.", false); return; }
            if (result.StartsWith("error:")) { SetStatus("Could not copy the file: " + result.Substring(6), true); return; }
            if (!result.StartsWith("ok:")) return;
            string path = result.Substring(3);
            var r = ModRegistry.Import(path);
            try { File.Delete(path); } catch { }
            SetStatus(r.ok ? r.message : "Import failed: " + r.errors[0], !r.ok);
            if (r.ok) selectedId = r.vehicleId;
            Refresh();
        }

        // the driving HUD and the panels' opener buttons would show through the showroom
        readonly HudHider hud = new HudHider();
        void HideHud(bool hide) { if (hide) hud.Hide(canvas); else hud.Restore(); }

        // ---------------- UI (UI stage 3: vehicles showroom on the UiKit design system, Docs/UI_UX_AUDIT.md)
        void Refresh()
        {
            foreach (Transform c in listContent) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            AddEntry(ModSchema.BuiltInId, "HRTC Himsuta", "BUILT-IN", "12.0 m · HRTC livery");
            foreach (var m in ModRegistry.Installed) if (m.builtIn) AddEntry(m.vehicleId, m.displayName, "BUILT-IN", Line(m));
            foreach (var m in ModRegistry.Installed) if (!m.builtIn) AddEntry(m.vehicleId, m.displayName, "IMPORTED", Line(m));
            if (selectedId != ModSchema.BuiltInId && ModRegistry.Find(selectedId) == null) selectedId = ModSchema.BuiltInId;
            ShowDetails();
        }

        static string Line(InstalledMod m) => $"{m.length:0.0} m{(m.seats > 0 ? $" · {m.seats} seats" : "")}";

        void AddEntry(string id, string name, string kind, string line)
        {
            var t = Th; bool active = host.ActiveId == id, sel = selectedId == id;
            var card = UiKit.Shape(listContent, name, t.slate, t.radiusCard); card.raycastTarget = true; UiKit.Size(card, 330, 156);
            var b = card.gameObject.AddComponent<Button>(); b.targetGraphic = card; b.onClick.AddListener(() => { selectedId = id; Refresh(); });
            card.gameObject.AddComponent<UiPress>();
            if (sel) { var o = UiKit.Shape(card.transform, "Selected", t.accent, t.radiusCard, 2); UiKit.Fill(o.rectTransform); }
            // the name is the card's first text (tests and screen readers read it first); the kicker sits above it
            var n = UiKit.Label(card.transform, name, TextStyle.H2); n.resizeTextForBestFit = true; n.resizeTextMinSize = 20; n.resizeTextMaxSize = t.sizeH2;
            UiKit.Fill(n.rectTransform, 20, 50, 16, 46);
            var k = UiKit.Label(card.transform, (active ? "DRIVING · " : sel ? "SELECTED · " : "") + kind, TextStyle.Caption, active || sel ? t.accent : t.text3, TextAnchor.UpperLeft);
            k.fontStyle = FontStyle.Bold; UiKit.Fill(k.rectTransform, 20, 110, 16, 16);
            var l = UiKit.Label(card.transform, line, TextStyle.Label, null, TextAnchor.LowerLeft); UiKit.Fill(l.rectTransform, 20, 16, 16, 100);
        }

        void ShowDetails()
        {
            var t = Th;
            if (previewTex) { Destroy(previewTex); previewTex = null; }
            preview.texture = null; preview.gameObject.SetActive(false);
            foreach (Transform c in specGrid) Destroy(c.gameObject);
            var specs = new List<(string k, string v)>();
            var hp = host.BuiltInPowertrain;
            if (selectedId == ModSchema.BuiltInId)
            {
                string eng = hp != null ? PowertrainConfig.Summary(hp) : "";
                details = $"<b>HRTC Himsuta</b>\nBuilt-in · Bharat Bus Simulator\n12.2 × 2.6 × 3.8 m · 2 axles · 6.2 m wheelbase{(eng != "" ? "\n" + eng : "")}\nAlways available. Paint: built-in schemes or your own PNG.";
                kindText.text = "BUS · BUILT-IN · HRTC LIVERY"; nameText.text = "HRTC Himsuta";
                descText.text = "Always available. Paint: built-in schemes or your own PNG.";
                specs.Add(("Size", "12.2 × 2.6 × 3.8 m")); specs.Add(("Axles", "2 · 6.2 m wheelbase"));
                if (eng != "") specs.Add(("Powertrain", eng));
                removeBtn.interactable = false;
            }
            else
            {
                var m = ModRegistry.Find(selectedId);
                string seats = m.seats > 0 ? $" · {m.seats} seats" : "";
                string eng = !string.IsNullOrEmpty(m.powertrain) ? m.powertrain : PowertrainConfig.Summary(PowertrainConfig.FormatDefaults) + " (standard drivetrain)";
                details = m.builtIn
                    ? $"<b>{Esc(m.displayName)}</b>\nBuilt-in · Bharat Bus Simulator\n{m.length:0.0} × {m.width:0.00} × {m.height:0.0} m · {m.axles} axles{seats}{(eng != "" ? "\n" + eng : "")}\nAlways available."
                    : $"<b>{Esc(m.displayName)}</b>  {Esc(m.version)}\nImported · by {Esc(string.IsNullOrEmpty(m.author) ? "unknown" : m.author)}\n" +
                      $"{m.length:0.0} × {m.width:0.00} × {m.height:0.0} m · {m.axles} axles{seats}{(eng != "" ? "\n" + eng : "")}\nLicence: {Esc(string.IsNullOrEmpty(m.licence) ? "not stated" : m.licence)}";
                kindText.text = m.builtIn ? "BUS · BUILT-IN" : $"BUS · IMPORTED · BY {(string.IsNullOrEmpty(m.author) ? "UNKNOWN" : m.author.ToUpperInvariant())}";
                nameText.text = m.displayName;
                descText.text = m.builtIn ? "Always available." : $"Version {m.version} · licence: {(string.IsNullOrEmpty(m.licence) ? "not stated" : m.licence)}";
                specs.Add(("Size", $"{m.length:0.0} × {m.width:0.00} × {m.height:0.0} m")); specs.Add(("Axles", $"{m.axles}"));
                if (m.seats > 0) specs.Add(("Seats", $"{m.seats}"));
                if (eng != "") specs.Add(("Powertrain", eng));
                removeBtn.interactable = !m.builtIn;
                var pp = ModRegistry.PreviewPath(m);
                if (pp != null && host.ActiveId != selectedId)
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (tex.LoadImage(File.ReadAllBytes(pp)) && tex.width <= 1024 && tex.height <= 1024) { previewTex = tex; preview.texture = tex; preview.gameObject.SetActive(true); }
                    else Destroy(tex);
                }
            }
            foreach (var (k, v) in specs)
            {
                var cell = UiKit.Shape(specGrid, "Spec " + k, t.graphite, t.radiusCard);
                var kl = UiKit.Label(cell.transform, k, TextStyle.Caption, null, TextAnchor.UpperLeft); UiKit.Fill(kl.rectTransform, 18, 0, 14, 12);
                var vl = UiKit.Label(cell.transform, v, TextStyle.Body, null, TextAnchor.LowerLeft); vl.fontStyle = FontStyle.Bold;
                vl.resizeTextForBestFit = true; vl.resizeTextMinSize = t.sizeCaption; vl.resizeTextMaxSize = t.sizeBody; UiKit.Fill(vl.rectTransform, 18, 12, 14, 40);
            }
            var rec = SaveData.Current.ConditionOf(selectedId);
            condText.text = "Condition   " + string.Join("   ", System.Array.ConvertAll(ConditionModel.Parts, p => $"{ConditionModel.NameOf(p)} {ConditionModel.Health(rec, p):0} %"));
            bool active = host.ActiveId == selectedId;
            previewNote.text = active ? "" : preview.gameObject.activeSelf ? "Preview picture from the vehicle file" : "Shown live once loaded: tap DRIVE THIS BUS";
            previewNote.gameObject.SetActive(!active);
            ShowPaint();
            if (ServiceOpen) ShowService();
            UiKit.LabelOf(driveBtn).text = active ? "DRIVING NOW" : "DRIVE THIS BUS";
            driveBtn.interactable = !active;
        }

        static string Esc(string s) => (s ?? "").Replace("<", "‹").Replace(">", "›");
        string NameOf(string id) => id == ModSchema.BuiltInId ? "HRTC Himsuta" : ModRegistry.Find(id)?.displayName ?? id;
        void SetStatus(string s, bool bad) { status.text = s; status.color = bad ? Th.danger : Th.accent; }

        void BuildUi()
        {
            var t = Th;
            canvas = UiKit.Canvas(transform, "GarageCanvas", 500, out var safe);

            // HUD opener (restyled with the HUD stage); top-right row, left of II
            var open = MakeButton(canvas.transform, "GARAGE", Open, new Color(0.06f, 0.09f, 0.08f, 0.8f));
            Place(open.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-508, -16), new Vector2(150, 52));
            open.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);
            UiScale.KeepSize(open.GetComponent<RectTransform>());
            open.gameObject.SetActive(false);   // UI stage 7: the driving HUD keeps only the pause button; this screen opens from the pause menu, the title and its key

            panel = new GameObject("GaragePanel", typeof(RectTransform)); panel.transform.SetParent(canvas.transform, false);
            UiKit.Fill((RectTransform)panel.transform);
            safe.SetParent(panel.transform, false); UiKit.Fill(safe);
            showroom = GetComponent<ShowroomCamera>() ?? gameObject.AddComponent<ShowroomCamera>();

            // the live view: a touch surface for orbit/zoom over the left part; darkened right edge under the details
            var surface = UiKit.Shape(panel.transform, "ShowroomSurface", new Color(0, 0, 0, 0.001f)); surface.raycastTarget = true;
            UiKit.Fill(surface.rectTransform); surface.transform.SetAsFirstSibling(); surface.gameObject.AddComponent<ShowroomInput>();
            var shade = UiKit.Shape(panel.transform, "Shade", t.charcoal); shade.sprite = Ramp(); shade.transform.SetSiblingIndex(1);
            shade.rectTransform.anchorMin = new Vector2(0.45f, 0); shade.rectTransform.anchorMax = Vector2.one; shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            var top = UiKit.Shape(panel.transform, "ShadeTop", new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.35f)); top.transform.SetSiblingIndex(2);
            top.rectTransform.anchorMin = new Vector2(0, 1); top.rectTransform.anchorMax = Vector2.one; top.rectTransform.offsetMin = new Vector2(0, -190); top.rectTransform.offsetMax = Vector2.zero;
            var pgo = new GameObject("Preview", typeof(RawImage)); pgo.transform.SetParent(safe, false);
            preview = pgo.GetComponent<RawImage>(); UiKit.Place(preview.rectTransform, new Vector2(0, 0.5f), new Vector2(900, 506), new Vector2(72, 40));
            pgo.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            previewNote = UiKit.Label(safe, "", TextStyle.Body, t.text2); UiKit.Place(previewNote.rectTransform, new Vector2(0, 0.5f), new Vector2(900, 40), new Vector2(72, -260));

            // header
            var head = UiKit.Rect(safe, "Header"); UiKit.Place(head, new Vector2(0, 1), new Vector2(900, 100), new Vector2(72, -48));
            UiKit.Row(head, 22, null, TextAnchor.MiddleLeft);
            var back = UiKit.Button(head, "‹", ButtonVariant.Secondary, Close, "Close"); UiKit.Size(back, t.touch, t.touch); UiKit.LabelOf(back).fontSize = 44;
            var titles = UiKit.Rect(head, "Titles"); UiKit.Column(titles, 2); UiKit.Size(titles, 600, t.touch);
            var kk = UiKit.Label(titles, "VEHICLES", TextStyle.Label, t.accent); kk.font = t.DisplayFont; kk.fontSize = 22;
            UiKit.Label(titles, "Choose your bus", TextStyle.H1);

            // view buttons over the live picture
            viewTabs = UiKit.Tabs(safe, new[] { "Front ¾", "Side", "Rear", "Cockpit" }, 0, i => showroom?.SetView((ShowroomCamera.View)i), 64);
            var vr = (RectTransform)viewTabs.transform; UiKit.Place(vr, new Vector2(0, 0), new Vector2(640, 76), new Vector2(72, 236));
            var hint = UiKit.Label(safe, "Drag to orbit · pinch or scroll to zoom", TextStyle.Label); UiKit.Place(hint.rectTransform, new Vector2(0, 0), new Vector2(460, 76), new Vector2(736, 236));

            // vehicle cards (horizontal scroll)
            var sv = new GameObject("List", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D)); sv.transform.SetParent(safe, false);
            var svr = (RectTransform)sv.transform; svr.anchorMin = new Vector2(0, 0); svr.anchorMax = new Vector2(1, 0); svr.pivot = new Vector2(0, 0);
            svr.offsetMin = new Vector2(72, 48); svr.offsetMax = new Vector2(-692, 48 + 160);
            var content = UiKit.Rect(sv.transform, "Content"); content.anchorMin = new Vector2(0, 0); content.anchorMax = new Vector2(0, 1); content.pivot = new Vector2(0, 0.5f); content.offsetMin = content.offsetMax = Vector2.zero;
            UiKit.Row(content, 16, null, TextAnchor.MiddleLeft); content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            listContent = content;
            var srect = sv.GetComponent<ScrollRect>(); srect.content = listContent; srect.vertical = false; srect.horizontal = true; srect.movementType = ScrollRect.MovementType.Clamped;

            // details column (right)
            var aside = UiKit.Rect(safe, "Details"); aside.anchorMin = new Vector2(1, 0); aside.anchorMax = Vector2.one; aside.pivot = new Vector2(1, 0.5f);
            aside.offsetMin = new Vector2(-640, 40); aside.offsetMax = new Vector2(-56, -48);
            var col = UiKit.Rect(aside, "Column"); UiKit.Fill(col); UiKit.Column(col, 18);
            kindText = UiKit.Label(col, "", TextStyle.Caption); kindText.fontStyle = FontStyle.Bold;
            nameText = UiKit.Label(col, "", TextStyle.Display); nameText.resizeTextForBestFit = true; nameText.resizeTextMinSize = 36; nameText.resizeTextMaxSize = t.sizeDisplay; UiKit.Size(nameText, -1, 76);
            descText = UiKit.Label(col, "", TextStyle.Label);
            var grid = UiKit.Rect(col, "Specs"); var g = grid.gameObject.AddComponent<GridLayoutGroup>(); g.cellSize = new Vector2(286, 92); g.spacing = new Vector2(12, 12); g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 2;
            UiKit.Size(grid, -1, 92 * 2 + 12); specGrid = grid;
            condText = UiKit.Label(col, "", TextStyle.Label);

            // paint (built-in bus only)
            var pr = UiKit.Shape(col, "PaintRow", t.slate, t.radiusControl); paintRow = pr.gameObject; UiKit.Size(pr, -1, t.touch);
            UiKit.Row(pr.rectTransform, 6, new RectOffset(20, 8, 0, 0), TextAnchor.MiddleLeft);
            var pl = UiKit.Label(pr.transform, "Paint", TextStyle.Body); UiKit.Size(pl, 70, t.touch);
            var prev = UiKit.Button(pr.transform, "‹", ButtonVariant.Ghost, () => StepPaint(-1), "PaintPrev"); UiKit.Size(prev, 60, 72); UiKit.LabelOf(prev).fontSize = 34; UiKit.LabelOf(prev).color = t.text;
            paintName = UiKit.Label(pr.transform, "", TextStyle.Body, t.accent, TextAnchor.MiddleCenter); paintName.fontStyle = FontStyle.Bold;
            paintName.resizeTextForBestFit = true; paintName.resizeTextMinSize = t.sizeCaption; paintName.resizeTextMaxSize = t.sizeBody; UiKit.Size(paintName, -1, t.touch, 1);
            var next = UiKit.Button(pr.transform, "›", ButtonVariant.Ghost, () => StepPaint(1), "PaintNext"); UiKit.Size(next, 60, 72); UiKit.LabelOf(next).fontSize = 34; UiKit.LabelOf(next).color = t.text;
            var tpl = UiKit.Button(pr.transform, "Template", ButtonVariant.Secondary, ExportTemplate, "PaintTemplate"); UiKit.Size(tpl, 130, 64);

            var spacer = UiKit.Rect(col, "Spacer"); UiKit.Size(spacer, -1, 0, -1, 1);
            status = UiKit.Label(col, "", TextStyle.Label, t.accent);
            var row1 = UiKit.Rect(col, "Actions"); UiKit.Row(row1, 10, null, TextAnchor.MiddleLeft, true); UiKit.Size(row1, -1, 72);
            var row0 = UiKit.Rect(col, "Workshop row"); UiKit.Row(row0, 10, null, TextAnchor.MiddleLeft, true); UiKit.Size(row0, -1, t.touch); row0.SetSiblingIndex(row1.GetSiblingIndex());
            var ws = UiKit.Button(row0, "Workshop: change this bus", ButtonVariant.Primary, OpenWorkshop, "Workshop"); UiKit.Size(ws, -1, t.touch, 1);
            var svc = UiKit.Button(row1, "Service…", ButtonVariant.Secondary, OpenService, "Service"); UiKit.Size(svc, -1, 72, 1);
            var imp = UiKit.Button(row1, "Import file…", ButtonVariant.Secondary, PickFile, "Import file…"); UiKit.Size(imp, -1, 72, 1);
            var res = UiKit.Button(row1, "Rescan", ButtonVariant.Secondary, Rescan, "Rescan folder"); UiKit.Size(res, -1, 72, 1);
            removeBtn = UiKit.Button(row1, "Remove", ButtonVariant.Danger, Remove, "Remove"); UiKit.Size(removeBtn, -1, 72, 1);
            var row2 = UiKit.Rect(col, "Drive"); UiKit.Row(row2, 10, null, TextAnchor.MiddleLeft, true); UiKit.Size(row2, -1, 96);
            var bi = UiKit.Button(row2, "HRTC bus", ButtonVariant.Secondary, BuiltIn, "Built-in HRTC bus"); UiKit.Size(bi, 170, 96);
            driveBtn = UiKit.Button(row2, "Drive this bus", ButtonVariant.Primary, Drive, "Drive"); UiKit.Size(driveBtn, -1, 96, 1);

            BuildService(aside);
            SetStatus("Offline mods: " + System.IO.Path.GetFileName(ModRegistry.Root.TrimEnd('/', '\\')) + " folder (Import file… or Rescan)", false);
        }

        /// <summary>Horizontal alpha ramp: transparent on the left, dark under the details column.</summary>
        static Sprite Ramp()
        {
            int n = 256; var tex = new Texture2D(n, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int i = 0; i < n; i++) { float x = i / (n - 1f), k = Mathf.Clamp01(x / 0.45f); k = k * k * (3f - 2f * k); tex.SetPixel(i, 0, new Color(1, 1, 1, 0.94f * k)); }
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, n, 1), new Vector2(0.5f, 0.5f), 100f); sp.hideFlags = HideFlags.DontSave; return sp;
        }

        Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction act, Color bg)
        {
            var g = new GameObject(label, typeof(Image), typeof(Button)); g.transform.SetParent(parent, false);
            g.GetComponent<Image>().color = bg;
            var b = g.GetComponent<Button>(); b.onClick.AddListener(act);
            var t = MakeText(g.transform, label, 26, Color.white, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform, 0, 0, 1, 1, 10, 0, -10, 0);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = 26;
            return b;
        }

        Text MakeText(Transform parent, string s, int size, Color c, TextAnchor a)
        {
            var g = new GameObject("Text", typeof(Text)); g.transform.SetParent(parent, false);
            var t = g.GetComponent<Text>(); t.font = font; t.fontSize = size; t.color = c; t.alignment = a; t.text = s;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform r, float x0, float y0, float x1, float y1, float l, float b, float rgt, float top)
        { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(rgt, top); }
        static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
        { r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(0.5f, 1f); r.anchoredPosition = pos; r.sizeDelta = size; }

        void OnDestroy() { if (previewTex) Destroy(previewTex); }
    }
}
