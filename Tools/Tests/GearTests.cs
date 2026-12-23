// Brief 4 (PLAY MODE): the D / N / R gear selector (BusController.Select, gear assist, keys, touch buttons, cluster).
//   unity command script run --file Tools/Tests/GearTests.cs --entry GearTests.Run --timeout 600
// Manual selector with interlocks is the default (user decision 2026-12-23); gear assist (auto D, hold brake for R) is a setting.
// Short drives from the bus stand only (3 s). State is restored: assist setting, D selected, engine running.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;
using UnityEngine.UI;

public static class GearTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t0 = Time.time; while (Time.time - t0 < s) await Frames(1); }
    static async Task Until(System.Func<bool> c, float s) { float t0 = Time.time; while (!c() && Time.time - t0 < s) await Frames(1); }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        TitleMenu.Dismiss(); await Frames(3);
        var bus = Object.FindFirstObjectByType<BusController>(); var inp = BusInput.I; var ci = bus ? bus.GetComponent<CockpitInstruments>() : null;
        if (!bus || !inp) return "NOT RUN: no bus";
        bool assist0 = BusController.GearAssist; var pos0 = bus.transform.position; var rot0 = bus.transform.rotation; var body = bus.GetComponent<Rigidbody>();
        async Task Stop() { inp.mAccel = false; inp.mBrake = true; await Until(() => bus.SpeedKmh < 0.3f, 10f); inp.mBrake = false; await Frames(3); }
        try
        {
            // 01 assist: engine off → N; start → D
            BusController.GearAssist = true;
            if (bus.Engine != BusController.EngineState.Running) { bus.StartEngine(); await Until(() => bus.Engine == BusController.EngineState.Running, 8f); }
            await Stop();
            bus.StopEngine(); await Until(() => bus.Engine == BusController.EngineState.Off, 8f); var offSel = bus.Selected;
            bus.StartEngine(); await Until(() => bus.Engine == BusController.EngineState.Running, 8f); await Frames(3);
            Check("01 gear assist: the selector drops to N with the engine off and picks D once it runs", offSel == BusController.Selector.N && bus.Selected == BusController.Selector.D,
                  $"off {offSel}, running {bus.Selected}");

            // 02 manual: start in N, stays in N; full throttle revs the engine but does not move the bus
            BusController.GearAssist = false;
            bus.StopEngine(); await Until(() => bus.Engine == BusController.EngineState.Off, 8f);
            bool refusedOff = !bus.Select(BusController.Selector.D);
            bus.StartEngine(); await Until(() => bus.Engine == BusController.EngineState.Running, 8f); await Frames(3);
            inp.mAccel = true; await Seconds(2f); float vN = bus.SpeedKmh, rpmN = bus.Rpm; inp.mAccel = false; await Seconds(1f);
            Check("02 manual: D is refused with the engine off; it starts in N, and throttle in N revs the engine without moving the bus",
                  refusedOff && bus.Selected == BusController.Selector.N && vN < 0.5f && rpmN > 1200f, $"refused {refusedOff}, selected {bus.Selected}, {vN:0.0} km/h at {rpmN:0} rpm");

            // 03 manual: D drives forward; R refused while moving; R at a standstill drives backward with the accelerator
            bool d = bus.Select(BusController.Selector.D); inp.mAccel = true; await Seconds(3f); float vD = bus.ForwardSpeed * 3.6f;
            bool rRefused = !bus.Select(BusController.Selector.R) && bus.Selected == BusController.Selector.D; inp.mAccel = false;
            await Stop();
            bool r = bus.Select(BusController.Selector.R); inp.mAccel = true; await Seconds(2.5f); float vR = bus.ForwardSpeed * 3.6f; inp.mAccel = false;
            await Stop();
            Check("03 manual: D drives forward; R is refused while moving; at a standstill R drives backward on the accelerator",
                  d && vD > 3f && rRefused && r && vR < -1f, $"D {d} → {vD:0.0} km/h; R while moving refused {rRefused}; R {r} → {vR:0.0} km/h");

            // 04 manual: N while moving cuts the drive (no further acceleration)
            bus.Select(BusController.Selector.D); inp.mAccel = true; await Seconds(3f);
            bool n = bus.Select(BusController.Selector.N); float v1 = bus.SpeedKmh; await Seconds(1.5f); float v2 = bus.SpeedKmh; inp.mAccel = false;
            Check("04 N is allowed while moving and cuts the drive: the bus does not accelerate with the pedal held", n && v2 <= v1 + 0.3f, $"N {n}: {v1:0.0} → {v2:0.0} km/h with full throttle");
            await Stop();

            // 05 keys step the selector R ← N → D (via BusInput, as the F / B keys do)
            bus.Select(BusController.Selector.N); inp.SelectorStep(1); var a = bus.Selected; inp.SelectorStep(-1); var b = bus.Selected; inp.SelectorStep(-1); var c = bus.Selected; inp.SelectorStep(1);
            Check("05 the selector keys step D ← N → R in order", a == BusController.Selector.D && b == BusController.Selector.N && c == BusController.Selector.R && bus.Selected == BusController.Selector.N,
                  $"N +1 {a}, -1 {b}, -1 {c}, +1 {bus.Selected}");

            // 06 with the touch controls the same lever stands clear of every visible touch control, and tapping D selects D
            var layout = Object.FindFirstObjectByType<MobileControlsLayout>(); bool force0 = layout && layout.forceOnPC;
            if (layout) { layout.forceOnPC = true; layout.Refresh(); } await Frames(4);
            var lev = Object.FindFirstObjectByType<GearSelectorHud>();
            Rect R(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y); }
            var hitBy = lev && layout ? layout.touchRoot.GetComponentsInChildren<Image>().Where(i => i.raycastTarget && i.enabled && i.rectTransform.rect.width < 600 && R(i.rectTransform).Overlaps(R(lev.Gate))).Select(i => i.name).ToList() : new List<string> { "missing" };
            if (lev) lev.ButtonFor(BusController.Selector.D).onClick.Invoke(); await Seconds(0.5f);
            string gs = ci ? ci.GearString : "?";
            Check("06 touch controls: the lever is on screen, covers no other control, D selects D and the cluster shows a D gear", lev && lev.Visible && hitBy.Count == 0 && bus.Selected == BusController.Selector.D && lev.Shown == BusController.Selector.D && gs.StartsWith("D"),
                  $"visible {lev && lev.Visible}, overlaps [{string.Join(",", hitBy)}], selected {bus.Selected}, cluster '{gs}'");
            // 13 a stray tap on N at speed is refused; the lever stays in D
            var rb = bus.GetComponent<Rigidbody>(); var p0 = rb.position; var q0 = rb.rotation; rb.linearVelocity = bus.transform.forward * 6f; await Frames(6); float vn = bus.SpeedKmh;
            if (lev) lev.ButtonFor(BusController.Selector.N).onClick.Invoke(); await Frames(3); var stayed = bus.Selected; rb.linearVelocity = rb.angularVelocity = Vector3.zero; rb.position = p0; rb.rotation = q0; await Seconds(0.5f);
            Check("13 a stray tap on N at speed does not take the bus out of gear", vn > 10f && stayed == BusController.Selector.D, $"at {vn:0} km/h: {stayed}");

            bus.Select(BusController.Selector.N); await Frames(3);
            Check("07 in N the cluster shows N", ci && ci.GearString == "N", $"cluster '{(ci ? ci.GearString : "?")}'");
            if (layout) { layout.forceOnPC = force0; layout.Refresh(); }

            // 08 assist: hold the brake at a standstill → R, accelerator → D (the old behaviour)
            BusController.GearAssist = true; bus.Select(BusController.Selector.D);
            inp.mBrake = true; await Until(() => bus.Selected == BusController.Selector.R, 3f); var held = bus.Selected; inp.mBrake = false;
            // in R (assist) the pedals swap, so the accelerator first stops any roll-back, then D engages at a standstill
            inp.mAccel = true; await Until(() => bus.Selected == BusController.Selector.D, 4f); var back = bus.Selected; inp.mAccel = false;
            await Stop();
            Check("08 gear assist keeps hold-brake-for-reverse and accelerator-for-drive", held == BusController.Selector.R && back == BusController.Selector.D, $"held {held}, then {back}");

            // 09 manual: the foot brake only holds the bus, however long it is held
            BusController.GearAssist = false; bus.Select(BusController.Selector.D); await Stop();
            inp.mBrake = true; await Seconds(2.5f); var kept = bus.Selected; float vHeld = bus.SpeedKmh; inp.mBrake = false;
            Check("09 manual: holding the brake at a standstill keeps D and the bus stands", kept == BusController.Selector.D && vHeld < 0.5f, $"{kept}, {vHeld:0.0} km/h after 2.5 s");

            // 10 the D / N / R switch on the screen (no touch controls): real pointer hits, highlight follows, refused R does not light
            var sw = Object.FindFirstObjectByType<GearSelectorHud>(); var es = UnityEngine.EventSystems.EventSystem.current;
            bool Click(BusController.Selector s)
            {
                var b = sw.ButtonFor(s); var rt = (RectTransform)b.transform; var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                var pe = new UnityEngine.EventSystems.PointerEventData(es) { position = rt.TransformPoint(rt.rect.center) }; es.RaycastAll(pe, hits);
                if (hits.Count == 0 || hits[0].gameObject != b.gameObject) return false;
                UnityEngine.EventSystems.ExecuteEvents.Execute(b.gameObject, pe, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler); return true;
            }
            var seen = new List<string>(); bool all = sw && sw.Visible;
            foreach (var s in new[] { BusController.Selector.N, BusController.Selector.R, BusController.Selector.N, BusController.Selector.D })
            { if (!sw) break; bool hit = Click(s); await Seconds(0.5f); all &= hit && bus.Selected == s && sw.Shown == s; seen.Add($"{s}: hit {hit}, bus {bus.Selected}, lit {sw.Shown}"); }
            Check("10 the D / N / R switch on the screen selects each position and shows it", all, sw ? string.Join("; ", seen) : "no switch");
            // 12 dragging the lever from D to R selects R; it follows the finger
            if (sw)
            {
                Vector2 At(BusController.Selector s) { var rt = (RectTransform)sw.ButtonFor(s).transform; return rt.TransformPoint(rt.rect.center); }
                var pe = new UnityEngine.EventSystems.PointerEventData(es) { position = At(BusController.Selector.D) }; var go = sw.ButtonFor(BusController.Selector.D).gameObject;
                UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(go, pe, UnityEngine.EventSystems.ExecuteEvents.beginDragHandler);
                pe.position = At(BusController.Selector.R); UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(go, pe, UnityEngine.EventSystems.ExecuteEvents.dragHandler); await Frames(2);
                var mid = sw.Shown; var busMid = bus.Selected; UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(go, pe, UnityEngine.EventSystems.ExecuteEvents.endDragHandler); await Seconds(0.3f);
                Check("12 dragging the lever to R selects R when it is let go", mid == BusController.Selector.R && busMid == BusController.Selector.D && bus.Selected == BusController.Selector.R, $"lever {mid} while bus {busMid}, then {bus.Selected}");
                bus.Select(BusController.Selector.D);
            }
            inp.mAccel = true; await Seconds(3f); float vs = bus.SpeedKmh; bool hitR = sw && Click(BusController.Selector.R); await Seconds(0.3f); inp.mAccel = false;
            Check("11 R clicked while moving is refused and does not light", hitR && vs > 3f && bus.Selected == BusController.Selector.D && sw.Shown == BusController.Selector.D, $"at {vs:0.0} km/h: bus {bus.Selected}");
            await Stop();
        }
        finally
        {
            inp.mAccel = false; inp.mBrake = false; BusController.GearAssist = assist0;
            // back to the start: the tests drive forward without steering, so repeated runs would end against the hillside
            body.linearVelocity = body.angularVelocity = Vector3.zero; body.position = pos0; body.rotation = rot0; bus.transform.SetPositionAndRotation(pos0, rot0);
            if (bus.Engine != BusController.EngineState.Running) bus.StartEngine();
            await Until(() => bus.Engine == BusController.EngineState.Running, 8f);
            bus.Select(BusController.Selector.D);
        }
        return $"Gear tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
