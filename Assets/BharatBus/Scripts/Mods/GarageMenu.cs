using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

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

        Canvas canvas; GameObject panel; RectTransform listContent; Text info, status; RawImage preview; Button driveBtn, removeBtn;
        Font font; Texture2D previewTex; string selectedId = ModSchema.BuiltInId; bool wasPaused;
        LiveryLoader paint; GameObject paintRow; Text paintName;   // P5-01: paint for the built-in bus
        GameObject servicePanel; Text serviceText, serviceTitle; readonly Dictionary<ConditionModel.Part, (Text label, Button btn)> serviceRows = new Dictionary<ConditionModel.Part, (Text, Button)>();
        Button serviceAllBtn;   // P5-03
        static readonly Color Dark = new Color(0.06f, 0.09f, 0.08f, 0.94f), Mint = new Color(0.39f, 0.75f, 0.64f), Gold = new Color(0.84f, 0.64f, 0.18f);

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
            panel.SetActive(true);
            Refresh();
            Debug.Log($"[ModPerf] garage open {sw.ElapsedMilliseconds} ms ({ModRegistry.Installed.Count} imported)");
        }

        public void Close()
        {
            CloseService();
            panel.SetActive(false);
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
                label.color = h < ConditionModel.WarnWorn ? new Color(1f, 0.45f, 0.4f) : h < ConditionModel.WarnSoon ? Gold : Color.white;
                btn.interactable = cost > 0;
                btn.GetComponentInChildren<Text>().text = cost > 0 ? $"Repair  {Compat.INR(cost)}" : "As new";
            }
            int all = ConditionModel.ServiceCost(c);
            serviceAllBtn.interactable = all > 0;
            serviceAllBtn.GetComponentInChildren<Text>().text = all > 0 ? $"Service all  {Compat.INR(all)}" : "Nothing to service";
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
            servicePanel = new GameObject("ServicePanel", typeof(Image)); servicePanel.transform.SetParent(parent, false);
            servicePanel.GetComponent<Image>().color = new Color(0.04f, 0.06f, 0.055f, 1f);   // opaque: in linear colour even 2 % of the white details text shows through
            Stretch(servicePanel.GetComponent<RectTransform>(), 0.44f, 0.22f, 0.98f, 0.98f, 0, 0, -24, -16);
            serviceTitle = MakeText(servicePanel.transform, "SERVICE", 30, Gold, TextAnchor.MiddleLeft);
            Stretch(serviceTitle.rectTransform, 0, 0.86f, 1, 1, 20, 0, -20, 0);
            float y = 0.86f;
            foreach (var p in ConditionModel.Parts)
            {
                y -= 0.14f;
                var l = MakeText(servicePanel.transform, "", 28, Color.white, TextAnchor.MiddleLeft); Stretch(l.rectTransform, 0, y, 0.6f, y + 0.13f, 20, 0, 0, 0);
                var part = p; var b = MakeButton(servicePanel.transform, "Repair", () => RepairPart(part), new Color(0.13f, 0.42f, 0.33f)); b.name = "Repair_" + p;
                Stretch(b.GetComponent<RectTransform>(), 0.6f, y + 0.01f, 1f, y + 0.12f, 0, 0, -20, 0);
                serviceRows[p] = (l, b);
            }
            serviceAllBtn = MakeButton(servicePanel.transform, "Service all", ServiceAll, new Color(0.13f, 0.42f, 0.33f)); serviceAllBtn.name = "ServiceAll";
            Stretch(serviceAllBtn.GetComponent<RectTransform>(), 0.0f, 0.12f, 0.6f, 0.24f, 20, 0, -10, 0);
            var back = MakeButton(servicePanel.transform, "Back", CloseService, new Color(0.2f, 0.24f, 0.23f)); back.name = "ServiceBack";
            Stretch(back.GetComponent<RectTransform>(), 0.6f, 0.12f, 1f, 0.24f, 0, 0, -20, 0);
            serviceText = MakeText(servicePanel.transform, "", 22, Mint, TextAnchor.UpperLeft); Stretch(serviceText.rectTransform, 0, 0, 1, 0.11f, 20, 0, -20, 0);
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

        // ---------------- UI
        void Refresh()
        {
            foreach (Transform c in listContent) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            AddEntry(ModSchema.BuiltInId, "HRTC Himsuta (built-in)");
            foreach (var m in ModRegistry.Installed) if (m.builtIn) AddEntry(m.vehicleId, m.displayName + " (built-in)");
            foreach (var m in ModRegistry.Installed) if (!m.builtIn) AddEntry(m.vehicleId, m.displayName);
            if (selectedId != ModSchema.BuiltInId && ModRegistry.Find(selectedId) == null) selectedId = ModSchema.BuiltInId;
            ShowDetails();
        }

        void AddEntry(string id, string label)
        {
            bool active = host.ActiveId == id, sel = selectedId == id;
            var b = MakeButton(listContent, (active ? "▶ " : "") + label, () => { selectedId = id; Refresh(); }, sel ? Mint : new Color(0.16f, 0.2f, 0.19f, 1f));
            var le = b.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 64; le.flexibleWidth = 1;
        }

        void ShowDetails()
        {
            if (previewTex) { Destroy(previewTex); previewTex = null; }
            preview.texture = null; preview.color = new Color(0.12f, 0.15f, 0.14f);
            if (selectedId == ModSchema.BuiltInId)
            {
                var hp = host.BuiltInPowertrain; string eng = hp != null ? "\n" + PowertrainConfig.Summary(hp) : "";
                info.text = $"<b>HRTC Himsuta</b>\nBuilt-in · Bharat Bus Simulator\n12.0 × 2.55 × 3.6 m · 2 axles · 6.0 m wheelbase{eng}\nAlways available. Paint: built-in schemes or your own PNG.";
                removeBtn.interactable = false;
            }
            else
            {
                var m = ModRegistry.Find(selectedId);
                string seats = m.seats > 0 ? $" · {m.seats} seats" : "";
                var hp = host.BuiltInPowertrain;
                string eng = !string.IsNullOrEmpty(m.powertrain) ? "\n" + m.powertrain : hp != null ? "\n" + PowertrainConfig.Summary(hp) + " (HRTC drivetrain)" : "";
                info.text = m.builtIn
                    ? $"<b>{Esc(m.displayName)}</b>\nBuilt-in · Bharat Bus Simulator\n{m.length:0.0} × {m.width:0.00} × {m.height:0.0} m · {m.axles} axles{seats}{eng}\nAlways available."
                    : $"<b>{Esc(m.displayName)}</b>  {Esc(m.version)}\nImported · by {Esc(string.IsNullOrEmpty(m.author) ? "unknown" : m.author)}\n" +
                      $"{m.length:0.0} × {m.width:0.00} × {m.height:0.0} m · {m.axles} axles{seats}{eng}\nLicence: {Esc(string.IsNullOrEmpty(m.licence) ? "not stated" : m.licence)}";
                removeBtn.interactable = !m.builtIn;
                var pp = ModRegistry.PreviewPath(m);
                if (pp != null)
                {
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (t.LoadImage(File.ReadAllBytes(pp)) && t.width <= 1024 && t.height <= 1024) { previewTex = t; preview.texture = t; preview.color = Color.white; }
                    else Destroy(t);
                }
            }
            ShowPaint();
            if (ServiceOpen) ShowService();
            driveBtn.GetComponentInChildren<Text>().text = host.ActiveId == selectedId ? "Driving" : "Drive this vehicle";
            driveBtn.interactable = host.ActiveId != selectedId;
        }

        static string Esc(string s) => (s ?? "").Replace("<", "‹").Replace(">", "›");
        string NameOf(string id) => id == ModSchema.BuiltInId ? "HRTC Himsuta" : ModRegistry.Find(id)?.displayName ?? id;
        void SetStatus(string s, bool bad) { status.text = s; status.color = bad ? new Color(1f, 0.55f, 0.45f) : Mint; }

        void BuildUi()
        {
            var cgo = new GameObject("GarageCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;

            var open = MakeButton(cgo.transform, "GARAGE", Open, new Color(0.06f, 0.09f, 0.08f, 0.8f));
            // P6-05: top-right HUD row, left of II (it sat at the top centre, over the navigation banner)
            Place(open.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-508, -16), new Vector2(150, 52));
            open.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);   // right edge at -508, like the rest of the row
            UiScale.KeepSize(open.GetComponent<RectTransform>());

            panel = new GameObject("GaragePanel", typeof(Image)); panel.transform.SetParent(cgo.transform, false);
            panel.GetComponent<Image>().color = Dark;
            var pr = panel.GetComponent<RectTransform>(); pr.anchorMin = new Vector2(0.08f, 0.08f); pr.anchorMax = new Vector2(0.92f, 0.92f); pr.offsetMin = pr.offsetMax = Vector2.zero;

            var title = MakeText(panel.transform, "GARAGE · VEHICLES", 40, Gold, TextAnchor.UpperLeft);
            Stretch(title.rectTransform, 0, 0.88f, 0.7f, 1f, 32, 0, 0, -16);

            // list (scrollable)
            var sv = new GameObject("List", typeof(Image), typeof(ScrollRect), typeof(Mask)); sv.transform.SetParent(panel.transform, false);
            sv.GetComponent<Image>().color = new Color(0, 0, 0, 0.25f); sv.GetComponent<Mask>().showMaskGraphic = true;
            Stretch(sv.GetComponent<RectTransform>(), 0, 0.14f, 0.42f, 0.86f, 32, 0, -12, 0);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)); content.transform.SetParent(sv.transform, false);
            listContent = content.GetComponent<RectTransform>(); listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = new Vector2(1, 1); listContent.pivot = new Vector2(0.5f, 1); listContent.offsetMin = listContent.offsetMax = Vector2.zero;
            var vl = content.GetComponent<VerticalLayoutGroup>(); vl.spacing = 8; vl.padding = new RectOffset(10, 10, 10, 10); vl.childForceExpandHeight = false; vl.childControlHeight = true; vl.childControlWidth = true;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var srect = sv.GetComponent<ScrollRect>(); srect.content = listContent; srect.horizontal = false;

            // details
            var frame = new GameObject("PreviewFrame", typeof(RectTransform)); frame.transform.SetParent(panel.transform, false);
            Stretch(frame.GetComponent<RectTransform>(), 0.45f, 0.52f, 0.72f, 0.86f, 0, 0, 0, 0);
            var pgo = new GameObject("Preview", typeof(RawImage)); pgo.transform.SetParent(frame.transform, false);   // the fitter sizes it inside the frame only
            preview = pgo.GetComponent<RawImage>(); Stretch(preview.rectTransform, 0, 0, 1, 1, 0, 0, 0, 0);
            var aspect = pgo.AddComponent<AspectRatioFitter>(); aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent; aspect.aspectRatio = 16f / 9f;
            info = MakeText(panel.transform, "", 28, Color.white, TextAnchor.UpperLeft); info.supportRichText = true;
            info.resizeTextForBestFit = true; info.resizeTextMinSize = 18; info.resizeTextMaxSize = 28;   // P6-05: the details fit their box at large text sizes
            Stretch(info.rectTransform, 0.45f, 0.30f, 0.98f, 0.5f, 0, 0, -24, 0);

            // paint (built-in bus only)
            paintRow = new GameObject("PaintRow", typeof(RectTransform)); paintRow.transform.SetParent(panel.transform, false);
            Stretch(paintRow.GetComponent<RectTransform>(), 0.45f, 0.21f, 0.98f, 0.29f, 0, 0, -24, 0);
            var pl = MakeText(paintRow.transform, "PAINT", 26, Gold, TextAnchor.MiddleLeft); Stretch(pl.rectTransform, 0, 0, 0.14f, 1, 0, 0, 0, 0);
            var prev = MakeButton(paintRow.transform, "<", () => StepPaint(-1), new Color(0.2f, 0.24f, 0.23f)); prev.name = "PaintPrev";
            Stretch(prev.GetComponent<RectTransform>(), 0.14f, 0, 0.24f, 1, 0, 0, 0, 0);
            paintName = MakeText(paintRow.transform, "", 26, Color.white, TextAnchor.MiddleCenter); paintName.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(paintName.rectTransform, 0.24f, 0, 0.66f, 1, 6, 0, -6, 0);
            var next = MakeButton(paintRow.transform, ">", () => StepPaint(1), new Color(0.2f, 0.24f, 0.23f)); next.name = "PaintNext";
            Stretch(next.GetComponent<RectTransform>(), 0.66f, 0, 0.76f, 1, 0, 0, 0, 0);
            var tpl = MakeButton(paintRow.transform, "Template", ExportTemplate, new Color(0.2f, 0.24f, 0.23f)); tpl.name = "PaintTemplate";
            Stretch(tpl.GetComponent<RectTransform>(), 0.78f, 0, 1f, 1, 0, 0, 0, 0);

            driveBtn = MakeButton(panel.transform, "Drive this vehicle", Drive, new Color(0.13f, 0.42f, 0.33f));
            Stretch(driveBtn.GetComponent<RectTransform>(), 0.74f, 0.76f, 0.98f, 0.86f, 0, 0, -24, 0);
            var biBtn = MakeButton(panel.transform, "Built-in HRTC bus", BuiltIn, new Color(0.2f, 0.24f, 0.23f));
            Stretch(biBtn.GetComponent<RectTransform>(), 0.74f, 0.64f, 0.98f, 0.74f, 0, 0, -24, 0);
            removeBtn = MakeButton(panel.transform, "Remove", Remove, new Color(0.45f, 0.16f, 0.13f));
            Stretch(removeBtn.GetComponent<RectTransform>(), 0.74f, 0.52f, 0.855f, 0.62f, 0, 0, -6, 0);
            var svc = MakeButton(panel.transform, "Service…", OpenService, new Color(0.2f, 0.24f, 0.23f)); svc.name = "Service";
            Stretch(svc.GetComponent<RectTransform>(), 0.865f, 0.52f, 0.98f, 0.62f, 0, 0, -24, 0);

            var imp = MakeButton(panel.transform, "Import file…", PickFile, new Color(0.2f, 0.24f, 0.23f));
            Stretch(imp.GetComponent<RectTransform>(), 0, 0.02f, 0.2f, 0.12f, 32, 0, 0, 0);
            var res = MakeButton(panel.transform, "Rescan folder", Rescan, new Color(0.2f, 0.24f, 0.23f));
            Stretch(res.GetComponent<RectTransform>(), 0.21f, 0.02f, 0.42f, 0.12f, 0, 0, -12, 0);
            var close = MakeButton(panel.transform, "Close", Close, new Color(0.2f, 0.24f, 0.23f));
            Stretch(close.GetComponent<RectTransform>(), 0.84f, 0.02f, 0.98f, 0.12f, 0, 0, -24, 0);
            status = MakeText(panel.transform, "Offline mods: " + ModRegistry.Root, 22, Mint, TextAnchor.MiddleLeft);
            Stretch(status.rectTransform, 0.44f, 0.02f, 0.83f, 0.2f, 12, 0, -12, 0);
            BuildService(panel.transform);
        }

        Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction act, Color bg)
        {
            var g = new GameObject(label, typeof(Image), typeof(Button)); g.transform.SetParent(parent, false);
            g.GetComponent<Image>().color = bg;
            var b = g.GetComponent<Button>(); b.onClick.AddListener(act);
            var t = MakeText(g.transform, label, 26, Color.white, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform, 0, 0, 1, 1, 10, 0, -10, 0);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = 26;   // P6-05: labels fit narrow buttons at large text sizes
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
