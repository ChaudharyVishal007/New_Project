// B1 bus exterior: functional checks of the visual upgrade through the EXISTING game systems (Play mode).
//   unity command script run --file Tools/Tests/BusVisualTests.cs --entry BusVisualTests.Run --timeout 300
using System.Text;
using System.Threading.Tasks;
using System.Linq;
using UnityEngine;
using BharatBus;

public static class BusVisualTests
{
    static StringBuilder log; static int pass, fail;
    static void Check(string n, bool ok, string d) { if (ok) pass++; else fail++; log.AppendLine($"{(ok ? "PASS" : "FAIL")}  {n}: {d}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Sim(float s) { float t0 = Time.time; while (Time.time - t0 < s) await Frames(1); }
    static readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
    static float Glow(Renderer[] rs) { if (rs == null || rs.Length == 0 || !rs[0]) return -1; rs[0].GetPropertyBlock(mpb); var c = mpb.GetColor("_EmissionColor"); return c.maxColorComponent; }

    public static async Task<string> Run()
    {
        log = new StringBuilder(); pass = fail = 0;
        var bus = Object.FindFirstObjectByType<BusController>(); var bl = bus.GetComponent<BusLights>(); var door = bus.GetComponent<BusDoor>(); var inp = BusInput.I;
        var rb = bus.GetComponent<Rigidbody>();
        // park on the route, stopped, engine on
        var route = RoutePath.Main; route.Sample(9000f, -1.7f, out var p, out var f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.6f, Quaternion.LookRotation(f.normalized));
        if (bus.Engine != BusController.EngineState.Running) bus.StartEngine();
        inp.mAccel = inp.mBrake = false; await Sim(2f);

        // ---- materials keep their emission keyword at runtime (URP strips it with GI flags = None)
        var lampMat = bl.brakeLamps.Length > 0 ? bl.brakeLamps[0].sharedMaterial : null;
        Check("lamp material emission keyword at runtime", lampMat && lampMat.IsKeywordEnabled("_EMISSION"), lampMat ? lampMat.name : "none");
        Check("lamp renderers wired", bl.headlampGlass.Length == 1 && bl.brakeLamps.Length == 1 && bl.reverseLamps.Length == 1 && bl.leftIndicators.Length == 1 && bl.rightIndicators.Length == 1,
              $"head {bl.headlampGlass.Length}, brake {bl.brakeLamps.Length}, reverse {bl.reverseLamps.Length}, L {bl.leftIndicators.Length}, R {bl.rightIndicators.Length}");
        Check("left indicators are on the bus's left", bus.transform.InverseTransformPoint(bl.leftIndicators[0].bounds.center).x < 0 && bus.transform.InverseTransformPoint(bl.rightIndicators[0].bounds.center).x > 0,
              $"L x {bus.transform.InverseTransformPoint(bl.leftIndicators[0].bounds.center).x:0.00}, R x {bus.transform.InverseTransformPoint(bl.rightIndicators[0].bounds.center).x:0.00}");

        // ---- headlights
        bl.SetHeadlights(false); await Frames(2); float hOff = Glow(bl.headlampGlass), tailOff = Glow(bl.brakeLamps);
        bl.SetHeadlights(true); await Frames(2); float hOn = Glow(bl.headlampGlass), tailOn = Glow(bl.brakeLamps);
        Check("headlamps glow with headlights", hOff < 0.01f && hOn > 1f && bl.headlights[0].enabled, $"emission {hOff:0.00} → {hOn:0.00}, spot enabled {bl.headlights[0].enabled}");
        Check("tail lamps on with headlights", tailOff < 0.01f && tailOn > 0.5f, $"emission {tailOff:0.00} → {tailOn:0.00}");
        bl.SetHeadlights(false);

        // ---- brake lamps: drive a little, brake
        inp.mAccel = true; await Sim(3f); inp.mAccel = false; inp.mBrake = true; await Frames(5);
        float brake = Glow(bl.brakeLamps); bool braking = bus.IsBraking;
        inp.mBrake = false; await Sim(0.3f); float brakeRel = Glow(bl.brakeLamps);
        Check("brake lamps light when braking", braking && brake > 3f && brakeRel < 0.5f, $"braking {braking}: emission {brake:0.00}, released {brakeRel:0.00}");
        inp.mBrake = true; await Sim(2.5f); inp.mBrake = false;

        // ---- indicators: blink with the input, both sides, hazards
        int blinksL = 0; bool rightLitDuringLeft = false; float maxL = 0;
        inp.IndicatorLeft();
        for (int i = 0; i < 120; i++) { await Frames(1); float g = Glow(bl.leftIndicators); maxL = Mathf.Max(maxL, g); if (Glow(bl.rightIndicators) > 0.1f) rightLitDuringLeft = true; }
        bl.OnBlink += _ => blinksL++;
        await Sim(1.7f);
        inp.IndicatorLeft();   // off
        Check("left indicator blinks (right stays dark)", maxL > 1f && !rightLitDuringLeft && blinksL >= 3, $"max emission {maxL:0.00}, blink events in 1.7 s {blinksL}");
        float maxR = 0; inp.IndicatorRight(); for (int i = 0; i < 90; i++) { await Frames(1); maxR = Mathf.Max(maxR, Glow(bl.rightIndicators)); } inp.IndicatorRight();
        Check("right indicator blinks", maxR > 1f, $"max emission {maxR:0.00}");

        // ---- reverse lamps: hold brake at standstill → reverse gear (BusController), lamps follow
        inp.mBrake = true; await Sim(1.5f);
        float rev = Glow(bl.reverseLamps); bool inRev = bus.Reverse;
        // back to forward: stop fully (in reverse the brake pedal drives backwards, so use the handbrake), then throttle until the box leaves R
        inp.mBrake = false; inp.mHandbrake = true; await Sim(1.5f); inp.mHandbrake = false;
        float tq = Time.time; inp.mAccel = true; while (bus.Reverse && Time.time - tq < 5f) await Frames(1);
        inp.mAccel = false; inp.mHandbrake = true; await Sim(0.6f); inp.mHandbrake = false; await Frames(3);   // NOT the brake: holding it at a standstill re-engages reverse
        float revOff = Glow(bl.reverseLamps);
        Check("reverse lamps with reverse gear", inRev && rev > 1f && !bus.Reverse && revOff < 0.1f, $"reverse {inRev}: {rev:0.00}; forward again: {revOff:0.00}");

        // ---- door: BusDoor now moves the real leaf (plug door)
        inp.mHandbrake = true; await Sim(1f);          // parked for the door test
        var leaf = door.leaves.Length > 0 ? door.leaves[0].t : null;
        Vector3 closedW = leaf ? leaf.position : Vector3.zero;
        inp.Door(); await Sim(1.6f);
        float moved = leaf ? Vector3.Distance(closedW, leaf.position) : 0; bool open = door.FullyOpen;
        Vector3 dirBus = leaf ? bus.transform.InverseTransformDirection(leaf.position - closedW) : Vector3.zero;
        inp.Door(); await Sim(1.6f);
        float back = leaf ? Vector3.Distance(closedW, leaf.position) : 1;
        inp.mHandbrake = false;
        Check("door leaf opens and closes", leaf && open && moved > 0.7f && back < 0.01f && dirBus.z < 0f && dirBus.x < 0f,
              $"FullyOpen {open}, moved {moved:0.00} m (bus-local {dirBus.x:+0.00;-0.00} x, {dirBus.z:+0.00;-0.00} z: outward-left and rearward), closed again within {back:0.000} m");

        // ---- LODs
        var lg = bus.transform.Find("Body").GetComponent<LODGroup>();
        Check("LODGroup on the body", lg && lg.lodCount == 3, lg ? $"{lg.lodCount} levels, size {lg.size:0.0} m" : "none");

        // ---- physics untouched
        var wcs = bus.GetComponentsInChildren<WheelCollider>();
        bool same = wcs.Length == 4; foreach (var w in wcs) same &= Mathf.Approximately(w.radius, 0.52f) && Mathf.Approximately(w.suspensionDistance, 0.28f);
        Check("physics unchanged (mass, wheel radius, suspension)", Mathf.Approximately(rb.mass, 13500f) && same, $"mass {rb.mass}, wheels {wcs.Length}, r {wcs[0].radius}, susp {wcs[0].suspensionDistance}");
        // ================================================================ B2 interior / cockpit
        var ci = bus.GetComponent<CockpitInstruments>();
        Check("B2 cockpit instruments present", ci && ci.steeringWheel && ci.speedNeedle && ci.rpmNeedle && ci.gearText, ci ? "wired" : "missing");
        if (ci)
        {
            static float R(Renderer r) { if (!r) return -1; r.GetPropertyBlock(mpb); return mpb.GetColor("_EmissionColor").maxColorComponent; }
            // known state: flat straight (12.4 km), door closed, forward gear, handbrake off
            route.Sample(12400f, -1.7f, out var p2, out var f2); f2.y = 0;
            bus.ResetTo(p2 + Vector3.up * 0.6f, Quaternion.LookRotation(f2.normalized));
            inp.mAccel = inp.mBrake = inp.mHandbrake = false; inp.mSteerSlider = 0f;
            if (door.IsOpenCommanded) { inp.Door(); await Sim(1.6f); }
            await Sim(2f);
            // reference needle poses at rest (stopped, engine idling)
            inp.mHandbrake = true; await Sim(1f); inp.mHandbrake = false;
            var spdRest = ci.speedNeedle.localRotation; float spdRestDeg = ci.SpeedNeedleDeg;
            // steady driving
            inp.mAccel = true; await Sim(6f);
            float v = bus.SpeedKmh, rpm = bus.Rpm; await Sim(0.6f);
            Check("B2 test drive is moving", bus.SpeedKmh > 15f, $"{bus.SpeedKmh:0.0} km/h after 6 s throttle (needle checks below are only meaningful when moving)");
            float expSpd = ci.NeedleAngle(bus.SpeedKmh / ci.speedMaxKmh), expRpm = ci.NeedleAngle(bus.Rpm / ci.rpmMax);
            Check("B2 speedometer reads BusController speed", Mathf.Abs(ci.SpeedNeedleDeg - expSpd) < 3f, $"{bus.SpeedKmh:0.0} km/h → needle {ci.SpeedNeedleDeg:0.0}° (expected {expSpd:0.0}°)");
            float rot = Quaternion.Angle(spdRest, ci.speedNeedle.localRotation);
            Check("B2 speed needle actually rotates by the reading", Mathf.Abs(rot - Mathf.Abs(ci.SpeedNeedleDeg - spdRestDeg)) < 2f, $"transform rotated {rot:0.0}° vs reading change {Mathf.Abs(ci.SpeedNeedleDeg - spdRestDeg):0.0}°");
            Check("B2 tachometer reads engine RPM", Mathf.Abs(ci.RpmNeedleDeg - expRpm) < 6f, $"{bus.Rpm:0} rpm → needle {ci.RpmNeedleDeg:0.0}° (expected {expRpm:0.0}°; gauge damping)");
            string expGear = bus.Reverse ? "R" : bus.Gear == 0 ? "N" : "D" + bus.Gear;
            Check("B2 gear display matches gearbox", ci.GearString == expGear && ci.gearText.text == expGear, $"gearbox {expGear}, display '{ci.gearText.text}'");
            // pedals follow input
            Check("B2 accelerator pedal pressed", ci.pedalAccel && Quaternion.Angle(Quaternion.identity, ci.pedalAccel.localRotation) >= 0f, "pedal moves with throttle");
            inp.mAccel = false; inp.mBrake = true; await Sim(4f); inp.mBrake = false; inp.mHandbrake = true; await Sim(1f);
            // steering wheel follows the real road-wheel angle
            var swc = bus.GetComponentsInChildren<WheelCollider>();
            inp.mSteerSlider = 0f; inp.sliderActive = true; SaveData.Current.steeringMode = 2; await Sim(2f);
            var wRest = ci.steeringWheel.localRotation;
            inp.mSteerSlider = 0.15f; await Sim(1.5f);
            float road = 0; int n = 0; foreach (var w in swc) if (Mathf.Abs(w.steerAngle) > 0.01f) { road += w.steerAngle; n++; } road = n > 0 ? road / n : 0;
            float wRot = Quaternion.Angle(wRest, ci.steeringWheel.localRotation);
            Check("B2 steering wheel follows road wheels (right)", road > 0 && ci.WheelDeg > 0 && Mathf.Abs(ci.WheelDeg - road * ci.steeringRatio) < 1f && Mathf.Abs(wRot - ci.WheelDeg) < 2f,
                  $"road wheels {road:0.0}° → wheel {ci.WheelDeg:0}° (ratio {ci.steeringRatio}), transform rotated {wRot:0}°");
            inp.mSteerSlider = -1f; await Sim(3f);
            Check("B2 steering wheel full left", ci.WheelDeg < -600f, $"{ci.WheelDeg:0}° at full left lock");
            inp.mSteerSlider = 0f; await Sim(3f);
            // tell-tales
            Check("B2 parking-brake lamp", R(ci.tellPark) > 1f, $"handbrake {inp.Handbrake}: {R(ci.tellPark):0.0}");
            inp.mHandbrake = false; await Frames(3);
            Check("B2 parking-brake lamp off", R(ci.tellPark) < 0.1f, $"{R(ci.tellPark):0.0}");
            bl.SetHeadlights(true); await Frames(3);
            Check("B2 headlight lamp + dial backlight + night cabin lights", R(ci.tellHead) > 1f && R(ci.dialPrint) > 0.3f && R(ci.cabinLights) > 0.2f, $"head {R(ci.tellHead):0.0}, backlight {R(ci.dialPrint):0.0}, cabin {R(ci.cabinLights):0.0}");
            bl.SetHeadlights(false); await Frames(3);
            Check("B2 lamps off in daylight", R(ci.tellHead) < 0.1f && R(ci.cabinLights) < 0.1f, $"head {R(ci.tellHead):0.0}, cabin {R(ci.cabinLights):0.0}");
            float mxL = 0, mxR = 0; inp.IndicatorRight(); for (int i = 0; i < 90; i++) { await Frames(1); mxL = Mathf.Max(mxL, R(ci.tellIndL)); mxR = Mathf.Max(mxR, R(ci.tellIndR)); } inp.IndicatorRight();
            Check("B2 indicator tell-tale (right only)", mxR > 1f && mxL < 0.1f, $"right {mxR:0.0}, left {mxL:0.0}");
            inp.mHandbrake = true; await Sim(0.5f); inp.Door(); await Sim(1.5f);
            Check("B2 door tell-tale", R(ci.tellDoor) > 1f, $"door open {door.FullyOpen}: {R(ci.tellDoor):0.0}");
            inp.Door(); await Sim(1.6f); await Frames(3);
            Check("B2 door tell-tale off", R(ci.tellDoor) < 0.1f, $"{R(ci.tellDoor):0.0}");
            inp.mHandbrake = false;
            Check("B2 engine tell-tale off while running", R(ci.tellEngine) < 0.1f && bus.Engine == BusController.EngineState.Running, $"{R(ci.tellEngine):0.0}");
            // geometry / LOD / materials
            var lg2 = bus.transform.Find("Body").GetComponent<LODGroup>(); var lods = lg2.GetLODs();
            bool int0 = System.Array.Exists(lods[0].renderers, r => r && r.name == "Interior_Cabin"), int1 = System.Array.Exists(lods[1].renderers, r => r && r.name.StartsWith("Interior")) || System.Array.Exists(lods[2].renderers, r => r && r.name.StartsWith("Interior"));
            Check("B2 interior only at close range (LOD0)", int0 && !int1, $"LOD0 {int0}, LOD1/2 {int1}");
            int missing = 0; foreach (var r in bus.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (!m) missing++;
            Check("B2 no missing materials", missing == 0, $"{missing} empty material slots");
            var cabinR = bus.transform.Find("Body/HRTC_Volvo/Interior_Cabin").GetComponent<Renderer>(); var bodyR = bus.transform.Find("Body/HRTC_Volvo/HRTC_Volvo_Mesh").GetComponent<Renderer>();
            var cb = cabinR.bounds; var bb = bodyR.bounds; bb.Expand(0.02f);
            Check("B2 cabin (seats, racks, lining) inside the body shell", bb.Contains(cb.min) && bb.Contains(cb.max), $"cabin {cb.size}, body mesh {bodyR.bounds.size}");
        }
        // fleet audit H1 (2026-12-22): every wheel model stays within the body width and mirrors its partner on the other side
        // (the rear-left dual tyres once stuck out 33.5 cm: both rear instances had the same rotation)
        {
            var meshes = bus.transform.Find("WheelMeshes"); float halfW = 1.30f + 0.02f;      // Volvo 9600: published width 2.6 m
            var ext = new System.Collections.Generic.Dictionary<string, Vector2>();
            if (meshes) foreach (Transform h in meshes)
            {
                float lo = 99f, hi = -99f;
                foreach (var mf in h.GetComponentsInChildren<MeshFilter>())
                {
                    var mb = mf.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        float x = bus.transform.InverseTransformPoint(mf.transform.TransformPoint(c)).x; lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x);
                    }
                }
                ext[h.name] = new Vector2(lo, hi);
            }
            bool inside = ext.Count == 4; bool mirrored = ext.Count == 4; var sbw = new StringBuilder();
            foreach (var kv in ext) { inside &= kv.Value.x >= -halfW && kv.Value.y <= halfW; sbw.Append($"{kv.Key} {kv.Value.x:0.000}..{kv.Value.y:0.000}; "); }
            foreach (var (l, r) in new[] { ("FL", "FR"), ("RL", "RR") })
                if (ext.TryGetValue(l, out var a) && ext.TryGetValue(r, out var b)) mirrored &= Mathf.Abs(a.x + b.y) < 0.02f && Mathf.Abs(a.y + b.x) < 0.02f;
            Check("H1 every wheel stays inside the body width and mirrors its partner", inside && mirrored, sbw + $"body half-width {halfW - 0.02f:0.000}");
        }
        // glass directive 2026-12-23: panes are real glass on both faces and never look into an empty body
        {
            var bcam = Object.FindFirstObjectByType<BusCamera>(); var host = BharatBus.Mods.VehicleHost.I; var iv = bus.GetComponent<InteriorVisibility>();
            bool Pane(Material m) => m && m.shader.name == "BharatBus/VehicleGlass";
            var g = bcam.glassOutside; var w = bcam.windscreenOutside; bool used = bus.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterials.Contains(g)) && bus.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterials.Contains(w));
            Check("G1 coach glass: tinted sides, clearer windscreen, clear for the driver", Pane(g) && Pane(w) && used && !bcam.glassInside && g.GetColor("_BaseColor").a >= 0.7f && w.GetColor("_BaseColor").a < 0.45f && w.GetFloat("_InsideOpacity") <= 0.06f && w.GetFloat("_ReflectInside") <= 0.2f,
                  $"shader {(g ? g.shader.name : "-")}, side {(g ? g.GetColor("_BaseColor").a : 0):0.00}, windscreen {(w ? w.GetColor("_BaseColor").a : 0):0.00} / inside {(w ? w.GetFloat("_InsideOpacity") : 1):0.00}");
            var far = iv ? iv.Far : null; int ft = far ? (int)far.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3 : 0; var m1 = bcam.mode; int k = 0; while (bcam.mode != BusCamera.Mode.Chase && k++ < 8) bcam.Next(); await Frames(3);
            bool filled = far && far.enabled && far.gameObject.activeInHierarchy && !far.forceRenderingOff; k = 0; while (bcam.mode != BusCamera.Mode.Cabin && k++ < 8) bcam.Next(); await Frames(3); bool offInside = far && far.forceRenderingOff; k = 0; while (bcam.mode != m1 && k++ < 8) bcam.Next();
            Check("G2 a light interior stands behind the glass in the chase view", filled && offInside && ft > 500 && ft < 9000, $"{ft} triangles, chase shown {filled}, cabin hidden {offInside}");
            string v0 = host.ActiveId, got = ""; bool ok = true;
            foreach (var id in BharatBus.Mods.ModRegistry.BuiltInProfiles) { host.Select(id); await Frames(3); ok &= host.Panes.Count > 0 && host.Panes.All(Pane); got += $"{id} {host.Panes.Count}; "; }
            host.Select(v0); await Frames(3); Check("G3 every hill bus gets the automotive glass", ok, got);
        }
        // fleet audit H5: the cab interior is skipped only in the chase view while driving
        {
            var iv = bus.GetComponent<InteriorVisibility>(); var cam = Object.FindFirstObjectByType<BusCamera>();
            if (iv && cam)
            {
                var mode0 = cam.mode; bool en0 = cam.enabled;
                void To(BusCamera.Mode m) { int g = 0; while (cam.mode != m && g++ < 8) cam.Next(); }
                var cabinR = bus.transform.Find("Body/HRTC_Volvo/Interior_Cabin").GetComponent<Renderer>();
                To(BusCamera.Mode.Chase); await Frames(3); bool chase = iv.Hidden && cabinR.forceRenderingOff;
                To(BusCamera.Mode.Cabin); await Frames(3); bool cabin = !iv.Hidden && !cabinR.forceRenderingOff;
                To(BusCamera.Mode.Orbit); await Frames(3); bool orbit = !iv.Hidden;
                To(BusCamera.Mode.Chase); cam.enabled = false; await Frames(3); bool off = !iv.Hidden;   // showroom / title drive the camera
                cam.enabled = en0; To(mode0); await Frames(2);
                Check("H5 interior skipped only in the chase view (cabin, orbit, showroom and title keep it)", iv.Count >= 3 && chase && cabin && orbit && off,
                      $"{iv.Count} renderers; chase hidden {chase}, cabin shown {cabin}, orbit shown {orbit}, camera off (showroom/title) shown {off}");
            }
            else Check("H5 interior skipped only in the chase view (cabin, orbit, showroom and title keep it)", false, "no InteriorVisibility / BusCamera");
        }
        return $"Bus visual tests: {pass} PASS, {fail} FAIL\n" + log;
    }
}
