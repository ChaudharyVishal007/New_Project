using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus.Mods
{
    /// <summary>
    /// The garage workshop screen: picture tabs on top, the parts of the open tab on the left, round pins on the bus that jump to a
    /// place, and for LED lights the colour, movement and brightness at the bottom. Every tap changes the real bus at once. Everything
    /// is free. Built when opened and removed when closed.
    /// </summary>
    public class WorkshopMenu : MonoBehaviour
    {
        public bool IsOpen => root;
        public WorkshopCatalogue.Category Tab { get; private set; }
        Canvas root; RectTransform list, ledRow; Text title, count; ShowroomCamera view; Action closed; float shiftBefore;
        readonly List<Image> tabs = new List<Image>(); readonly List<(RectTransform r, Vector3 at, Vector3 facing)> pins = new List<(RectTransform, Vector3, Vector3)>(); RectTransform pinLayer;
        static UiTheme Th => UiTheme.Current;
        WorkshopFitter Fit => WorkshopFitter.I;
        const float PanelW = 520f;
        static readonly string[] TabPicture = { "Wheel_AlloyTen", "Lamp_FogYellow", "Led_Side", "St_Trishul", "Decor_Garland", null, null, null };

        public void Open(VehicleHost host, ShowroomCamera camera, string busName, Action onClosed)
        {
            if (IsOpen || !Fit || !Fit.Supported) return;
            view = camera; closed = onClosed; Fit.Preview = true;
            if (view) { shiftBefore = view.frameShift; view.frameShift = -0.14f; }
            HidePeople(host.transform.position); Build(busName); Show(Tab);
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (Fit) Fit.Preview = false; foreach (var r in people) if (r) r.forceRenderingOff = false; people.Clear(); if (view) view.frameShift = shiftBefore;
            var g = root.gameObject; root = null; g.SetActive(false); Destroy(g); tabs.Clear(); pins.Clear(); pinTabs.Clear(); SaveData.Save(); closed?.Invoke();
        }

        /// <summary>People near the bay step out of the picture while the workshop is open (their renderers only).</summary>
        void HidePeople(Vector3 bay) { foreach (var p in FindObjectsByType<PersonFigure>(FindObjectsSortMode.None)) if ((p.transform.position - bay).sqrMagnitude < 25f * 25f) foreach (var r in p.GetComponentsInChildren<Renderer>()) if (!r.forceRenderingOff) { r.forceRenderingOff = true; people.Add(r); } }
        readonly List<Renderer> people = new List<Renderer>();

        static Sprite Pic(string id) => Resources.Load<Sprite>("Workshop/Thumbs/" + id);
        static Image Picture(Transform p, string id) { var i = UiKit.Shape(p, "Picture", Color.white); i.sprite = Pic(id); i.type = Image.Type.Simple; i.preserveAspect = true; i.raycastTarget = false; return i; }

        void Build(string busName)
        {
            var t = Th; root = UiKit.Canvas(transform, "WorkshopCanvas", 510, out var safe);
            var surface = UiKit.Shape(root.transform, "WorkshopSurface", new Color(0, 0, 0, 0.001f)); surface.raycastTarget = true; UiKit.Fill(surface.rectTransform); surface.transform.SetAsFirstSibling(); surface.gameObject.AddComponent<ShowroomInput>();
            pinLayer = UiKit.Rect(root.transform, "Pins"); UiKit.Fill(pinLayer); pinLayer.SetSiblingIndex(1);

            // left: bus name and the parts of the open tab
            var side = UiKit.Shape(safe, "Parts", new Color(t.graphite.r, t.graphite.g, t.graphite.b, 0.94f), t.radiusSheet); side.raycastTarget = true;
            var sr = side.rectTransform; sr.anchorMin = Vector2.zero; sr.anchorMax = new Vector2(0, 1); sr.pivot = new Vector2(0, 0.5f); sr.offsetMin = new Vector2(32, 32); sr.offsetMax = new Vector2(32 + PanelW, -32);
            var head = UiKit.Rect(side.transform, "Head"); head.anchorMin = new Vector2(0, 1); head.anchorMax = Vector2.one; head.pivot = new Vector2(0.5f, 1); head.offsetMin = new Vector2(16, -120); head.offsetMax = new Vector2(-16, -16);
            UiKit.Row(head, 16);
            var back = UiKit.Button(head, "‹", ButtonVariant.Secondary, Close, "WorkshopBack"); UiKit.Size(back, t.touch, t.touch); UiKit.LabelOf(back).fontSize = 44;
            var names = UiKit.Rect(head, "Names"); UiKit.Column(names, 2); UiKit.Size(names, 360, t.touch);
            title = UiKit.Label(names, "", TextStyle.H2); count = UiKit.Label(names, "", TextStyle.Label, t.text2); subtitle = busName;
            var sv = new GameObject("List", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D), typeof(Image)); sv.transform.SetParent(side.transform, false); sv.GetComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            UiKit.Fill((RectTransform)sv.transform, 16, 16, 16, 136);
            list = UiKit.Rect(sv.transform, "Content"); list.anchorMin = new Vector2(0, 1); list.anchorMax = Vector2.one; list.pivot = new Vector2(0.5f, 1); list.offsetMin = list.offsetMax = Vector2.zero;
            UiKit.Column(list, 12); list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var s = sv.GetComponent<ScrollRect>(); s.content = list; s.horizontal = false; s.movementType = ScrollRect.MovementType.Clamped; s.scrollSensitivity = 30;

            // top: picture tabs
            var top = UiKit.Shape(safe, "Tabs", new Color(t.graphite.r, t.graphite.g, t.graphite.b, 0.90f), t.radiusSheet); top.raycastTarget = true; var tr = top.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(1, 1); tr.pivot = new Vector2(1, 1); tr.anchoredPosition = new Vector2(-32, -32); int n = WorkshopCatalogue.CategoryNames.Length;
            Canvas.ForceUpdateCanvases(); float tabW = Mathf.Clamp((((RectTransform)safe).rect.width - PanelW - 32 * 3 - 24 - (n - 1) * 8) / n, t.touch, 148); tr.sizeDelta = new Vector2(n * tabW + (n - 1) * 8 + 24, 144);
            UiKit.Row(tr, 8, new RectOffset(12, 12, 12, 12));
            for (int i = 0; i < n; i++)
            {
                int k = i; var b = UiKit.Shape(top.transform, "Tab_" + WorkshopCatalogue.CategoryNames[i], t.slate, t.radiusCard); b.raycastTarget = true; UiKit.Size(b, tabW, 120); tabs.Add(b);
                b.gameObject.AddComponent<Button>().onClick.AddListener(() => Show((WorkshopCatalogue.Category)k)); b.gameObject.AddComponent<UiPress>();
                if (TabPicture[i] != null) UiKit.Fill(Picture(b.transform, TabPicture[i]).rectTransform, 12, 36, 12, 8); else TabSwatches(b.transform, (WorkshopCatalogue.Category)i);
                var l = UiKit.Label(b.transform, WorkshopCatalogue.CategoryNames[i], TextStyle.Label, t.text, TextAnchor.LowerCenter); UiKit.Fill(l.rectTransform, 4, 8, 4, 84);
            }

            // bottom right: LED controls (LED tab only), take everything off, done
            var foot = UiKit.Rect(safe, "Foot"); foot.anchorMin = foot.anchorMax = new Vector2(1, 0); foot.pivot = new Vector2(1, 0); foot.anchoredPosition = new Vector2(-32, 32); foot.sizeDelta = new Vector2(480, t.touch); UiKit.Row(foot, 12);
            var off = UiKit.Button(foot, "Take all off", ButtonVariant.Secondary, () => { Fit.RemoveAll(); BusSound?.HearHorn("", 0f); Show(Tab, false); }, "WorkshopClear"); UiKit.Size(off, 220, t.touch);
            var done = UiKit.Button(foot, "Done", ButtonVariant.Primary, Close, "WorkshopDone"); UiKit.Size(done, 248, t.touch);
            var led = UiKit.Shape(safe, "Led", new Color(t.graphite.r, t.graphite.g, t.graphite.b, 0.94f), t.radiusSheet); led.raycastTarget = true; ledRow = led.rectTransform;
            ledRow.anchorMin = ledRow.anchorMax = new Vector2(1, 0); ledRow.pivot = new Vector2(1, 0); ledRow.anchoredPosition = new Vector2(-32, 32 + t.touch + 16); ledRow.sizeDelta = new Vector2(1000, 224);
            var col = UiKit.Rect(led.transform, "Column"); UiKit.Fill(col, 16, 12, 16, 12); UiKit.Column(col, 12);
            var sw = UiKit.Rect(col, "Colours"); UiKit.Row(sw, 8); UiKit.Size(sw, -1, t.touch); swatches.Clear();
            for (int i = 0; i < WorkshopCatalogue.LedColours.Length; i++)
            {
                int k = i; var (nm, c) = WorkshopCatalogue.LedColours[i]; var b = UiKit.Shape(sw, "Colour_" + nm, t.slate, t.radiusControl); b.raycastTarget = true; UiKit.Size(b, 114, t.touch); swatches.Add(b);
                b.gameObject.AddComponent<Button>().onClick.AddListener(() => { Fit.Record.ledColour = k; MarkLed(); }); b.gameObject.AddComponent<UiPress>();
                if (i < WorkshopCatalogue.LedColours.Length - 1) { var d = UiKit.Shape(b.transform, "Dot", c, 16); Dot(d.rectTransform, 0, 34); }
                else for (int j = 0; j < 4; j++) { var d = UiKit.Shape(b.transform, "Dot", Color.HSVToRGB(j / 4f, 0.9f, 1f), 10); Dot(d.rectTransform, (j - 1.5f) * 23, 20); }
                var l = UiKit.Label(b.transform, nm, TextStyle.Caption, t.text, TextAnchor.LowerCenter); UiKit.Fill(l.rectTransform, 0, 6, 0, 56);
            }
            var row = UiKit.Rect(col, "Movement"); UiKit.Row(row, 20); UiKit.Size(row, -1, t.touch);
            var mode = UiKit.Tabs(row, WorkshopCatalogue.LedModes, Fit.Record.ledMode, i => Fit.Record.ledMode = i, t.touch - 12); UiKit.Size(mode, 420, t.touch);
            var br = UiKit.Rect(row, "Brightness"); UiKit.Size(br, 510, t.touch); UiKit.Column(br, 0); UiKit.Slider(br, "Brightness", () => Fit.Record.ledBrightness, v => Fit.Record.ledBrightness = v, v => $"{v * 100:0} %");

            // pins on the bus
            var m = WorkshopCatalogue.Buses[VehicleHost.I.ActiveId]; var sf = WorkshopSurface.Of(VehicleHost.I.ActiveId); var bc = VehicleHost.I.GetComponent<BusController>();
            Vector3 w = VehicleHost.I.transform.InverseTransformPoint(bc.axles[0].rightMesh.position);
            Pin(WorkshopCatalogue.Category.Wheels, new Vector3(m.half + 0.05f, w.y, w.z), Vector3.right, () => View(new Vector3(0.9f, 0.7f, w.z - 0.4f), -100, 6, 5.2f));
            Pin(WorkshopCatalogue.Category.Lamps, new Vector3(0, m.fog.y + 0.1f, sf.FrontZ(0, m.fog.y + 0.1f)), Vector3.forward, () => ViewFor(WorkshopCatalogue.Category.Lamps));
            Pin(WorkshopCatalogue.Category.Lamps, new Vector3(0, sf.RoofY(0, m.markerZ) + 0.1f, m.markerZ), new Vector3(0, 0.5f, 1), () => View(new Vector3(0, 2.6f, m.length / 2 - 1.5f), 160, 14, 6f));
            Pin(WorkshopCatalogue.Category.Led, new Vector3(m.half, m.ledSideY, 0.2f), Vector3.right, () => ViewFor(WorkshopCatalogue.Category.Led));
            Pin(WorkshopCatalogue.Category.Stickers, new Vector3(-0.85f, m.bandY - 0.32f, sf.FrontZ(-0.85f, m.bandY - 0.32f)), Vector3.forward, () => View(new Vector3(0, 2.0f, m.length / 2 - 1f), 172, 4, 5.5f));
            Pin(WorkshopCatalogue.Category.Stickers, new Vector3(m.half, m.sideZYH.y, m.sideZYH.x + m.sideZYH.z * 0.62f), Vector3.right, () => ViewFor(WorkshopCatalogue.Category.Stickers));
            Pin(WorkshopCatalogue.Category.Stickers, new Vector3(m.omXYS.x - 0.42f, m.omXYS.y, sf.RearZ(m.omXYS.x - 0.42f, m.omXYS.y)), Vector3.back, () => View(new Vector3(0, 1.8f, -m.length / 2 + 1f), 0, 5, 6.5f));
            Pin(WorkshopCatalogue.Category.Decoration, new Vector3(0.62f, m.garlandY - 0.28f, sf.FrontZ(0.62f, m.garlandY - 0.28f)), Vector3.forward, () => ViewFor(WorkshopCatalogue.Category.Decoration));
        }
        readonly List<WorkshopCatalogue.Category> pinTabs = new List<WorkshopCatalogue.Category>(); string subtitle; readonly List<Image> swatches = new List<Image>();
        static void Dot(RectTransform r, float x, float size) { r.anchorMin = r.anchorMax = new Vector2(0.5f, 1); r.pivot = new Vector2(0.5f, 1); r.sizeDelta = new Vector2(size, size); r.anchoredPosition = new Vector2(x, -12 - (34 - size) / 2); }

        void Pin(WorkshopCatalogue.Category c, Vector3 at, Vector3 facing, Action look)
        {
            var t = Th; var hit = UiKit.Shape(pinLayer, "Pin_" + c, new Color(0, 0, 0, 0.001f)); hit.raycastTarget = true; var r = hit.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(t.touch, t.touch);
            var ring = UiKit.Shape(r, "Ring", new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.72f), 26); Mid(ring.rectTransform, 52); var line = UiKit.Shape(r, "Line", Color.white, 26, 3); Mid(line.rectTransform, 52); var dot = UiKit.Shape(r, "Dot", t.accent, 9); Mid(dot.rectTransform, 18);
            hit.gameObject.AddComponent<Button>().onClick.AddListener(() => { Show(c, false); look(); }); hit.gameObject.AddComponent<UiPress>(); r.gameObject.AddComponent<CanvasGroup>(); pinTabs.Add(c); pins.Add((r, at, facing));
        }
        static void Mid(RectTransform r, float s) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(s, s); }

        void View(Vector3 at, float yaw, float pitch, float dist) { if (view) view.Focus(at, yaw, pitch, dist); }
        void ViewFor(WorkshopCatalogue.Category c)
        {
            var m = WorkshopCatalogue.Buses[VehicleHost.I.ActiveId]; float f = m.length / 2;
            switch (c)
            {
                case WorkshopCatalogue.Category.Wheels: View(new Vector3(0.6f, 0.9f, 0.6f), -104, 6, m.length * 1.0f); break;
                case WorkshopCatalogue.Category.Lamps: View(new Vector3(0, 1.8f, f - 1.2f), 200, 8, 7.5f); break;
                case WorkshopCatalogue.Category.Led: View(new Vector3(0, 0.2f, 0.9f), 220, 10, m.length * 1.15f); break;
                case WorkshopCatalogue.Category.Paint: case WorkshopCatalogue.Category.Horn: View(new Vector3(0, 1.3f, 0.6f), 218, 8, m.length * 1.12f); break;
                case WorkshopCatalogue.Category.Seats: View(new Vector3(0, VehicleHost.I.IsBuiltIn ? 2.35f : 2.05f, -m.length * 0.12f), 180, 7, m.length * 0.24f); break;      // standing in the aisle, looking back
                case WorkshopCatalogue.Category.Stickers: View(new Vector3(0, 1.6f, 0), 232, 6, m.length * 1.05f); break;
                default: View(new Vector3(0, 1.3f, f - 0.8f), 186, 4, 5.5f); break;
            }
        }

        /// <summary>Opens a tab: its parts on the left and a camera view that shows them.</summary>
        public void Show(WorkshopCatalogue.Category c, bool look = true)
        {
            Tab = c; if (!IsOpen) return; if (look) ViewFor(c); var t = Th;
            for (int i = 0; i < tabs.Count; i++) tabs[i].color = i == (int)c ? Color.Lerp(t.slate, t.accent, 0.45f) : t.slate;
            for (int i = 0; i < pins.Count; i++) { bool mine = pinTabs[i] == c; pins[i].r.GetComponent<CanvasGroup>().alpha = mine ? 1f : 0.45f; }
            title.text = WorkshopCatalogue.CategoryNames[(int)c]; count.text = $"{subtitle} · {Fit.Record.fitted.Count} fitted · all free"; ledRow.gameObject.SetActive(c == WorkshopCatalogue.Category.Led); MarkLed();
            foreach (Transform o in list) { o.gameObject.SetActive(false); Destroy(o.gameObject); }
            var cl = WorkshopColours.I; string busId = VehicleHost.I.ActiveId;
            if (c == WorkshopCatalogue.Category.Paint && cl) foreach (var s in cl.PaintsHere()) Choice(s.name, s.swatch, null, cl.PaintNow == s.id, "On the bus", () => cl.SetPaint(s.id));
            if (c == WorkshopCatalogue.Category.Seats && cl) foreach (var s in WorkshopColours.Seats) Choice(s.name, s.id == "" && busId == ModSchema.BuiltInId ? new Color(.20f, .20f, .22f) : s.swatch, null, Fit.Record.seat == s.id, "On the seats", () => cl.SetSeat(s.id));
            if (c == WorkshopCatalogue.Category.Horn) foreach (var h in WorkshopCatalogue.Horns) Choice(h.name, null, h.note, Fit.Record.horn == h.id, "Fitted", () => { Fit.Record.horn = h.id; SaveData.Save(); BusSound?.HearHorn(h.id); }, () => BusSound?.HearHorn(h.id));
            foreach (var it in WorkshopCatalogue.Items)
            {
                if (it.category != c) continue; bool on = Fit.IsFitted(it.id); string id = it.id;
                var card = UiKit.Shape(list, "Part_" + id, on ? Color.Lerp(t.slate, t.accent, 0.22f) : t.slate, t.radiusCard); card.raycastTarget = true; UiKit.Size(card, -1, 124);
                card.gameObject.AddComponent<Button>().onClick.AddListener(() => { Fit.Toggle(id); Show(Tab, false); }); card.gameObject.AddComponent<UiPress>();
                if (on) UiKit.Fill(UiKit.Shape(card.transform, "Fitted", t.accent, t.radiusCard, 2).rectTransform);
                var p = Picture(card.transform, it.thumb).rectTransform; p.anchorMin = Vector2.zero; p.anchorMax = new Vector2(0, 1); p.pivot = new Vector2(0, 0.5f); p.offsetMin = new Vector2(10, 8); p.offsetMax = new Vector2(126, -8);
                var n = UiKit.Label(card.transform, it.name, TextStyle.H3, t.text, TextAnchor.LowerLeft); UiKit.Fill(n.rectTransform, 140, 60, 12, 12);
                var d = UiKit.Label(card.transform, on ? "Fitted · tap to take off" : it.note, TextStyle.Label, on ? t.accent : t.text2, TextAnchor.UpperLeft); UiKit.Fill(d.rectTransform, 140, 12, 12, 68);
            }
        }
        BusAudioManager BusSound => VehicleHost.I ? VehicleHost.I.GetComponent<BusAudioManager>() : null;

        /// <summary>A card for one of several choices: a colour, or a horn with its own "Hear" button.</summary>
        void Choice(string name, Color? swatch, string note, bool on, string onText, Action pick, Action hear = null)
        {
            var t = Th; var card = UiKit.Shape(list, "Choice_" + name, on ? Color.Lerp(t.slate, t.accent, 0.22f) : t.slate, t.radiusCard); card.raycastTarget = true; UiKit.Size(card, -1, 112);
            card.gameObject.AddComponent<Button>().onClick.AddListener(() => { pick(); Show(Tab, false); }); card.gameObject.AddComponent<UiPress>();
            if (on) UiKit.Fill(UiKit.Shape(card.transform, "Chosen", t.accent, t.radiusCard, 2).rectTransform);
            float left = 24;
            if (swatch.HasValue) { var d = UiKit.Shape(card.transform, "Swatch", swatch.Value, t.radiusControl).rectTransform; d.anchorMin = d.anchorMax = d.pivot = new Vector2(0, 0.5f); d.anchoredPosition = new Vector2(16, 0); d.sizeDelta = new Vector2(100, 80); left = 136; }
            float right = hear != null ? t.touch + 40 : 12; bool two = on || note != null;
            var n = UiKit.Label(card.transform, name, TextStyle.H3, t.text, two ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft); UiKit.Fill(n.rectTransform, left, two ? 54 : 12, right, 12);
            if (two) { var l = UiKit.Label(card.transform, on ? onText : note, TextStyle.Label, on ? t.accent : t.text2, TextAnchor.UpperLeft); UiKit.Fill(l.rectTransform, left, 10, right, 62); }
            if (hear != null) { var b = UiKit.Button(card.transform, "Hear", ButtonVariant.Secondary, () => hear(), "Hear_" + name); var r = (RectTransform)b.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0.5f); r.anchoredPosition = new Vector2(-12, 0); r.sizeDelta = new Vector2(t.touch + 20, t.touch); }
        }

        static void TabSwatches(Transform tab, WorkshopCatalogue.Category c)
        {
            if (c == WorkshopCatalogue.Category.Horn) { for (int i = 0; i < 4; i++) Bar(i, 12, 16 + i * 14, Th.accent, 4); return; }      // sound getting louder
            var l = c == WorkshopCatalogue.Category.Paint ? WorkshopColours.Paints : WorkshopColours.Seats; for (int i = 0; i < 4; i++) Bar(i, 18, 56, l[i + 1].swatch, 7);
            void Bar(int i, float w, float h, Color col, int rad) { var r = UiKit.Shape(tab, "Bar", col, rad).rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2((i - 1.5f) * 22, 14); r.sizeDelta = new Vector2(w, h); }
        }
        void MarkLed() { for (int i = 0; i < swatches.Count; i++) if (swatches[i]) swatches[i].color = i == Fit.Record.ledColour ? Color.Lerp(Th.slate, Th.accent, 0.45f) : Th.slate; }

        void LateUpdate()
        {
            if (!IsOpen) return; var cam = Camera.main; if (!cam || !VehicleHost.I) return; var bt = VehicleHost.I.transform;
            foreach (var (r, at, facing) in pins)
            {
                Vector3 p = bt.TransformPoint(at), s = cam.WorldToScreenPoint(p); bool on = s.z > 0 && Vector3.Dot(bt.TransformDirection(facing).normalized, (cam.transform.position - p).normalized) > 0.15f && s.x > 0 && s.x < Screen.width && s.y > 0 && s.y < Screen.height;
                if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on); if (!on) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(pinLayer, s, null, out var q); r.anchoredPosition = q;
            }
        }
        void OnDestroy() { if (root) Destroy(root.gameObject); }
    }
}
