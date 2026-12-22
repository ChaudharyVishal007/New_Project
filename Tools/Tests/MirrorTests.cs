// Brief 4 step 6 (PLAY MODE): live side mirrors (MirrorViews) and their cost.
//   unity command script run --file Tools/Tests/MirrorTests.cs --entry MirrorTests.Run --timeout 600
// Checks they render only in the cabin view, alternate, sit on the glass and face the driver, that the Graphics setting
// switches them off, and their cost in the cabin view against the change budget (Docs/GRAPHICS_PERFORMANCE_BUDGETS.md §4:
// +5 % batches, +5 % triangles, +0.3 ms main thread) on the Low and High profiles. Editor numbers, not a phone.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using Unity.Profiling;
using UnityEngine;

public static class MirrorTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        TitleMenu.Dismiss(); await Frames(3);
        var bus = Object.FindFirstObjectByType<BusController>(); var mv = bus ? bus.GetComponent<MirrorViews>() : null; var bc = Object.FindFirstObjectByType<BusCamera>();
        if (!mv || !bc) return "NOT RUN: no mirrors / camera";
        await Frames(5);
        bool on0 = MirrorViews.Enabled; var mode0 = bc.mode; var prof0 = MobileQuality.Current;
        void To(BusCamera.Mode m) { int guard = 0; while (bc.mode != m && guard++ < 8) bc.Next(); }
        try
        {
            MirrorViews.Enabled = true;
            // 01 built on the glass, facing the driver's eye
            var eye = bus.transform.TransformPoint(new Vector3(0.72f, 2.12f, 4.2f));
            bool facing = mv.Built && mv.Screens.All(s => Vector3.Dot(-s.transform.forward, (eye - s.transform.position).normalized) > 0.5f);
            bool sides = mv.Built && bus.transform.InverseTransformPoint(mv.Screens[0].transform.position).x < -1f && bus.transform.InverseTransformPoint(mv.Screens[1].transform.position).x > 1f;
            Check("01 two mirror screens on the side-mirror glass (left and right), facing the driver; the cab interior is skipped by the mirror cameras", mv.Built && facing && sides && mv.HiddenFromMirrors > 3 && mv.HiddenFromMirrors < 80, $"built {mv.Built}, facing {facing}, sides {sides}, interior renderers skipped {mv.HiddenFromMirrors}");

            // 02 render only in the cabin view, taking turns
            To(BusCamera.Mode.Chase); await Frames(5); int c0 = mv.Renders.Sum(); await Frames(40); int chase = mv.Renders.Sum() - c0;
            To(BusCamera.Mode.Cabin); await Frames(5); int l0 = mv.Renders[0], r0 = mv.Renders[1]; await Frames(80);
            int l = mv.Renders[0] - l0, r = mv.Renders[1] - r0;
            Check("02 no mirror renders in the chase view; in the cabin view both mirrors render, taking turns (one every 4th frame)",
                  chase == 0 && l > 5 && r > 5 && Mathf.Abs(l - r) <= 1 && l + r <= 80 / 4 + 2, $"chase {chase}; cabin 80 frames: left {l}, right {r}");

            // 03 the setting turns them off (no renders, plain glass)
            MirrorViews.Enabled = false; await Frames(3); int s0 = mv.Renders.Sum(); await Frames(40); int offRenders = mv.Renders.Sum() - s0;
            var mpb = new MaterialPropertyBlock(); mv.Screens[0].GetPropertyBlock(mpb); bool plain = mpb.GetTexture("_BaseMap") == Texture2D.grayTexture;
            MirrorViews.Enabled = true; await Frames(3);
            Check("03 the Graphics setting switches the mirrors off: no renders, plain glass", offRenders == 0 && plain, $"renders while off {offRenders}, plain glass {plain}");

            // 04 cost in the cabin view against the change budget, Low and High
            string[] names = { "CPU Main Thread Frame Time", "Batches Count", "Triangles Count" };
            var recs = names.ToDictionary(n => n, n => ProfilerRecorder.StartNew(n.Contains("Thread") ? ProfilerCategory.Internal : ProfilerCategory.Render, n, 120));
            async Task<double[]> Measure()
            {
                var sum = new double[3]; const int frames = 240; await Frames(20);
                for (int f = 0; f < frames; f++) { await Frames(1); for (int k = 0; k < 3; k++) sum[k] += recs[names[k]].LastValue; }
                return sum.Select(v => v / frames).ToArray();
            }
            var detail = new List<string>(); bool within = true;
            foreach (var prof in new[] { MobileQuality.Profile.Low, MobileQuality.Profile.High })
            {
                MobileQuality.I.Apply(prof); To(BusCamera.Mode.Cabin);
                // three alternating off/on pairs, median of each difference: one pass is at the mercy of Editor noise (a gate run
                // once measured the mirrors-off baseline 1.2 ms higher than a quiet run)
                var dMsL = new List<double>(); var dBL = new List<double>(); var dTL = new List<double>(); double[] off = null, on = null;
                for (int rep = 0; rep < 3; rep++)
                {
                    MirrorViews.Enabled = false; off = await Measure();
                    MirrorViews.Enabled = true; on = await Measure();
                    dMsL.Add((on[0] - off[0]) / 1e6); dBL.Add((on[1] - off[1]) / off[1] * 100); dTL.Add((on[2] - off[2]) / off[2] * 100);
                }
                double Med(List<double> l) { var s = l.OrderBy(x => x).ToList(); return s[s.Count / 2]; }
                double dMs = Med(dMsL), dB = Med(dBL), dT = Med(dTL);
                within &= dB <= 5.0 && dT <= 5.0 && dMs <= 0.3;
                detail.Add($"{prof} (median of 3 pairs): main {off[0] / 1e6:0.00}→{on[0] / 1e6:0.00} ms ({dMs:+0.00;-0.00}; pairs {string.Join(" ", dMsL.Select(x => x.ToString("+0.00;-0.00")))}), batches {off[1]:0}→{on[1]:0} ({dB:+0.0;-0.0} %), triangles {off[2] / 1e3:0}→{on[2] / 1e3:0} k ({dT:+0.0;-0.0} %)");
            }
            foreach (var rec in recs.Values) rec.Dispose();
            Check("04 cost in the cabin view within the change budget (+5 % batches, +5 % triangles, +0.3 ms main thread), Low and High (Editor)", within, string.Join("; ", detail));
        }
        finally
        {
            MirrorViews.Enabled = on0; MobileQuality.I.Apply(prof0); To(mode0);
        }
        return $"Mirror tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
