using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using BharatBus;

/// <summary>
/// B3 heavy-coach physics tests (Play mode, run with `unity command script run --file Tools/Tests/CoachPhysicsTests.cs
/// --entry CoachPhysicsTests.Run --timeout 900`). Manoeuvres run on a temporary flat collider pad 1.5 km above the
/// map so road slope/camber cannot hide or fake body motion; the route itself is covered by the autopilot drive.
/// Thresholds are design targets (APPROXIMATION — no validated Volvo coach data), stated in each check.
/// Optional argument: a directory to write roll/pitch traces (CSV) for the B3 report.
/// </summary>
public static class CoachPhysicsTests
{
    static BusController bus; static Rigidbody rb; static BusInput inp; static GameObject pad;
    static int pass, fail; static StringBuilder log;
    static string traceDir;

    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; log.AppendLine($"{(ok ? "PASS" : "FAIL")}  {name}: {detail}"); }
    static async Task Sim(float s) { float t0 = Time.time; while (Time.time - t0 < s) await Task.Yield(); }
    static float Roll => Mathf.Asin(Mathf.Clamp(bus.transform.right.y, -1, 1)) * Mathf.Rad2Deg;      // + = leaning left
    static float Pitch => -Mathf.Asin(Mathf.Clamp(bus.transform.forward.y, -1, 1)) * Mathf.Rad2Deg;  // + = nose down
    static float Comp(WheelCollider w) => w.GetGroundHit(out var h) ? 1f - (w.center.y - w.transform.InverseTransformPoint(h.point).y - w.radius) / w.suspensionDistance : -1f;
    static float MaxComp() { float m = 0; foreach (var a in bus.axles) { m = Mathf.Max(m, Comp(a.left)); m = Mathf.Max(m, Comp(a.right)); } return m; }
    static bool AllGrounded() { foreach (var a in bus.axles) if (!a.left.isGrounded || !a.right.isGrounded) return false; return true; }
    static bool AnyGrounded() { foreach (var a in bus.axles) if (a.left.isGrounded || a.right.isGrounded) return true; return false; }

    static async Task Place()
    {
        if (!pad)
        {
            pad = new GameObject("B3TestPad");
            pad.transform.position = new Vector3(0, 1500, 0);
            pad.AddComponent<BoxCollider>().size = new Vector3(1500, 2, 1500);
            Physics.SyncTransforms();
        }
        bus.ResetTo(new Vector3(0, 1501.6f, -600), Quaternion.identity);
        inp.mAccel = inp.mBrake = inp.mHandbrake = false; inp.sliderActive = true; inp.mSteerSlider = 0; SaveData.Current.steeringMode = 2;
        if (bus.Engine != BusController.EngineState.Running) bus.StartEngine();
        await Sim(2.5f);
    }
    static async Task Speed(float kmh, float timeout = 40) { float t0 = Time.time; while (bus.SpeedKmh < kmh && Time.time - t0 < timeout) { inp.mAccel = true; await Task.Yield(); } inp.mAccel = false; }
    static async Task Hold(float kmh, float secs) { float t0 = Time.time; while (Time.time - t0 < secs) { inp.mAccel = bus.SpeedKmh < kmh; await Task.Yield(); } inp.mAccel = false; }

    static void Trace(string name, List<string> rows) { if (traceDir == null) return; System.IO.File.WriteAllText(System.IO.Path.Combine(traceDir, name + ".csv"), "t,speed,roll,pitch,lat,lon\n" + string.Join("\n", rows)); }
    static string Row(float t) => $"{t:0.000},{bus.SpeedKmh:0.00},{Roll:0.000},{Pitch:0.000},{bus.LocalAccel.x:0.000},{bus.LocalAccel.z:0.000}";

    struct BrakeResult { public float dist, time, decel, dive, maxComp; public bool settled; }
    static async Task<BrakeResult> BrakeFrom50(string trace = null)
    {
        await Place(); await Speed(50); await Hold(50, 2f);
        float pitch0 = 0; var r = new BrakeResult(); Vector3 p0 = bus.transform.position; float t0 = Time.time; var rows = new List<string>();
        inp.mBrake = true; float tStop = -1;
        while (Time.time - t0 < 6f)
        {
            r.dive = Mathf.Max(r.dive, Pitch - pitch0); r.decel = Mathf.Max(r.decel, -bus.LocalAccel.z); r.maxComp = Mathf.Max(r.maxComp, MaxComp());
            if (tStop < 0 && bus.SpeedKmh < 0.5f) { tStop = Time.time - t0; r.dist = Vector3.Distance(p0, bus.transform.position); }
            rows.Add(Row(Time.time - t0)); await Task.Yield();
        }
        inp.mBrake = false; r.time = tStop; r.settled = Mathf.Abs(Pitch - pitch0) < 0.1f;
        if (trace != null) Trace(trace, rows);
        return r;
    }

    struct TurnResult { public float roll, lat, maxRoll, overshoot, settle, maxComp; public bool allGround; }
    static async Task<TurnResult> Turn(float kmh, float steer, string trace = null)
    {
        await Place(); await Speed(kmh); await Hold(kmh, 1f);
        var r = new TurnResult { allGround = true }; float t0 = Time.time; var rows = new List<string>();
        inp.mSteerSlider = steer;
        while (Time.time - t0 < 6f) { inp.mAccel = bus.SpeedKmh < kmh; r.maxRoll = Mathf.Max(r.maxRoll, Mathf.Abs(Roll)); r.allGround &= AllGrounded(); r.maxComp = Mathf.Max(r.maxComp, MaxComp()); rows.Add(Row(Time.time - t0)); await Task.Yield(); }
        r.roll = Roll; r.lat = bus.LocalAccel.x;
        inp.mSteerSlider = 0; float tr = Time.time; r.settle = -1;
        while (Time.time - tr < 4f)
        {
            inp.mAccel = bus.SpeedKmh < kmh; float x = Roll;
            if (Mathf.Sign(x) != Mathf.Sign(r.roll)) r.overshoot = Mathf.Max(r.overshoot, Mathf.Abs(x));
            if (Mathf.Abs(x) < 0.3f) { if (r.settle < 0) r.settle = Time.time - tr; } else r.settle = -1;     // settled = stays inside ±0.3°
            rows.Add(Row(Time.time - t0)); await Task.Yield();
        }
        inp.mAccel = false;
        if (trace != null) Trace(trace, rows);
        return r;
    }

    public static async Task<string> Run(string traces = null)
    {
        Application.runInBackground = true; Time.timeScale = 1f;
        traceDir = string.IsNullOrEmpty(traces) ? null : traces; if (traceDir != null) System.IO.Directory.CreateDirectory(traceDir);
        pass = fail = 0; log = new StringBuilder();
        bus = Object.FindFirstObjectByType<BusController>(); rb = bus.GetComponent<Rigidbody>(); inp = BusInput.I;
        bool legacyMode = bus.coachSuspension;
        try
        {
            // ---------------------------------------------------------------- configuration
            var fl = bus.axles[0].left.suspensionSpring; var rl = bus.axles[1].left.suspensionSpring;
            Check("coach suspension active", bus.coachSuspension && fl.spring < 300000f && rl.spring < 378000f,
                  $"front k {fl.spring:0} c {fl.damper:0}, rear k {rl.spring:0} c {rl.damper:0} (pre-B3: 378386 / 30271 on every wheel)");
            await Place();
            float rest = 0; foreach (var a in bus.axles) rest += Comp(a.left) + Comp(a.right); rest /= 4f;
            Check("ride height unchanged", Mathf.Abs(rest - 0.4f) < 0.03f && Mathf.Abs(Roll) < 0.1f && Mathf.Abs(Pitch) < 0.1f, $"rest compression {rest:0.000} (target 0.40), roll {Roll:0.00}°, pitch {Pitch:0.00}°");

            // 1. straight line
            await Speed(60); float mxRoll = 0, mxYaw = 0; float t0 = Time.time; Vector3 dir0 = bus.transform.forward;
            while (Time.time - t0 < 8f) { inp.mAccel = bus.SpeedKmh < 60; mxRoll = Mathf.Max(mxRoll, Mathf.Abs(Roll)); mxYaw = Mathf.Max(mxYaw, Mathf.Abs(rb.angularVelocity.y) * Mathf.Rad2Deg); await Task.Yield(); }
            inp.mAccel = false;
            Check("1 straight line stable at 60 km/h", mxRoll < 0.3f && mxYaw < 0.5f && Vector3.Angle(dir0, bus.transform.forward) < 1f, $"max roll {mxRoll:0.00}°, max yaw rate {mxYaw:0.00}°/s, heading drift {Vector3.Angle(dir0, bus.transform.forward):0.00}° over 8 s");

            // 2 / 3. roll grows with lateral acceleration and returns
            var slow = await Turn(20, 0.6f, "turn_20kmh"); var mid = await Turn(40, 0.35f); var fast = await Turn(55, 0.5f, "turn_55kmh");
            float grad = Mathf.Abs(fast.roll) / Mathf.Max(0.01f, Mathf.Abs(fast.lat) / 9.81f);
            Check("2 body roll grows with lateral acceleration", Mathf.Abs(slow.roll) < Mathf.Abs(mid.roll) && Mathf.Abs(mid.roll) < Mathf.Abs(fast.roll),
                  $"20 km/h {slow.lat:0.0} m/s² → {slow.roll:0.00}°, 40 km/h {mid.lat:0.0} → {mid.roll:0.00}°, 55 km/h {fast.lat:0.0} → {fast.roll:0.00}°");
            Check("2 roll gradient in coach range (4–8 °/g)", grad >= 4f && grad <= 8f, $"{grad:0.0} °/g (pre-B3 3.0 °/g)");
            Check("2 slow turns: limited roll (< 1.5°)", Mathf.Abs(slow.roll) < 1.5f, $"{slow.roll:0.00}° at {slow.lat:0.0} m/s²");
            Check("2 fast turns: noticeable but controlled (1.5–4°)", Mathf.Abs(fast.roll) >= 1.5f && Mathf.Abs(fast.roll) <= 4f, $"{fast.roll:0.00}° at {fast.lat:0.0} m/s² (max {fast.maxRoll:0.00}°)");
            Check("2 roll direction: leans to the outside of the turn", Mathf.Sign(fast.roll) == Mathf.Sign(fast.lat) || Mathf.Abs(fast.lat) < 0.1f, $"steer right, lat {fast.lat:0.00} m/s², roll {fast.roll:0.00}° (both + = body leans left, i.e. outside of a right turn)");
            Check("3 roll returns smoothly after release", fast.settle >= 0 && fast.settle < 2f && mid.settle >= 0 && mid.settle < 2f && slow.settle >= 0 && slow.settle < 2f && Mathf.Max(slow.overshoot, Mathf.Max(mid.overshoot, fast.overshoot)) < 1f,
                  $"settled within ±0.3° in {slow.settle:0.00} / {mid.settle:0.00} / {fast.settle:0.00} s, overshoot {slow.overshoot:0.00} / {mid.overshoot:0.00} / {fast.overshoot:0.00}°");
            Check("8 all wheels keep contact in ordinary turns", slow.allGround && mid.allGround && fast.allGround, $"{slow.allGround} / {mid.allGround} / {fast.allGround}");

            // 4. braking dive (and 14. braking preserved)
            var br = await BrakeFrom50("brake_50kmh");
            Check("4 braking: controlled nose dive (0.8–2.5°)", br.dive >= 0.8f && br.dive <= 2.5f, $"peak dive {br.dive:0.00}° at {br.decel:0.0} m/s² (pre-B3 0.78°)");
            Check("4 body settles after the stop", br.settled, $"pitch within 0.1° of rest 6 s after brake application");
            Check("9 no bump-stop contact while braking", br.maxComp < 0.95f, $"max compression {br.maxComp:0.00} (1 = bump stop)");
            // reference: pre-B3 springs on the same pad, same input
            var kf = bus.axles[0].left.suspensionSpring; var kr = bus.axles[1].left.suspensionSpring;
            foreach (var a in bus.axles) foreach (var w in new[] { a.left, a.right }) { var sp = w.suspensionSpring; sp.spring = 378385.8f; sp.damper = 30270.86f; w.suspensionSpring = sp; }
            bus.coachSuspension = false;
            var brOld = await BrakeFrom50();
            bus.coachSuspension = true; bus.ConfigureSuspension();
            Check("14 stopping distance preserved (±10% of pre-B3 springs)", br.dist > 0 && Mathf.Abs(br.dist - brOld.dist) / brOld.dist < 0.10f, $"50→0: {br.dist:0.0} m in {br.time:0.0} s vs pre-B3 springs {brOld.dist:0.0} m in {brOld.time:0.0} s");

            // 5. acceleration squat
            await Place(); float squat = 0; float rearMinusFront = 0; t0 = Time.time; var rowsA = new List<string>();
            while (Time.time - t0 < 4f) { inp.mAccel = true; squat = Mathf.Max(squat, -Pitch); rearMinusFront = Mathf.Max(rearMinusFront, (Comp(bus.axles[1].left) + Comp(bus.axles[1].right) - Comp(bus.axles[0].left) - Comp(bus.axles[0].right)) * 0.5f); rowsA.Add(Row(Time.time - t0)); await Task.Yield(); }
            inp.mAccel = false; Trace("accel_0_40", rowsA);
            Check("5 acceleration: rear squat (nose up 0.2–1.5°)", squat >= 0.2f && squat <= 1.5f && rearMinusFront > 0.03f, $"nose up {squat:0.00}°, rear compressed {rearMinusFront:0.00} more than front (travel fraction)");

            // 6 / 7 / 10. bump at 40 km/h
            await Place();
            await Speed(40); await Hold(40, 0.5f);
            inp.mAccel = false; await Sim(1.5f);               // coast: throttle steps would squat the body and mask the bump response
            float bumpZ = bus.transform.position.z + 20f;      // 20 m ahead of the bus (≈ 2 s at ~37 km/h)
            var bump = new GameObject("B3Bump"); bump.transform.position = new Vector3(bus.transform.position.x, 1501f, bumpZ); bump.AddComponent<BoxCollider>().size = new Vector3(8, 0.12f, 0.6f); Physics.SyncTransforms();
            float pitch0 = Pitch; float mxP = 0, mxVy = 0, air = 0, mxC = 0; int cross = 0, sign = 0; float hitT = -1, lastBig = 0; t0 = Time.time; var rowsB = new List<string>();
            while (Time.time - t0 < 6f)
            {
                inp.mAccel = false; float p = Pitch - pitch0;
                if (hitT < 0 && bus.transform.position.z > bumpZ - 3.3f) hitT = Time.time - t0;
                mxP = Mathf.Max(mxP, Mathf.Abs(p)); mxVy = Mathf.Max(mxVy, Mathf.Abs(rb.linearVelocity.y)); mxC = Mathf.Max(mxC, MaxComp());
                int sg = p > 0.05f ? 1 : p < -0.05f ? -1 : 0; if (sg != 0 && sg != sign) { if (sign != 0) cross++; sign = sg; }
                if (Mathf.Abs(p) > 0.05f) lastBig = Time.time - t0;
                if (!AnyGrounded()) air += Time.deltaTime;
                rowsB.Add(Row(Time.time - t0)); await Task.Yield();
            }
            inp.mAccel = false; Object.Destroy(bump); Trace("bump_40kmh", rowsB);
            Check("6 suspension responds to a 6 cm bump", mxP > 0.08f, $"max pitch response {mxP:0.00}°, max vertical speed {mxVy:0.00} m/s");
            Check("7 no excessive bouncing", hitT > 0 && cross <= 4 && (lastBig - hitT) < 1.5f, $"{cross} pitch reversals > 0.05°, motion > 0.05° ends {lastBig - hitT:0.00} s after the front axle reaches the bump");
            Check("9 no bump-stop contact on the bump", mxC < 0.98f, $"max compression {mxC:0.00}");
            Check("10 no launch over the bump", air == 0f && mxVy < 1.0f, $"airborne {air:0.00} s, max vertical speed {mxVy:0.00} m/s");

            // 11. no flip at full lock (not an ordinary manoeuvre: wheels may unload, the bus must stay upright)
            foreach (var v in new[] { 30f, 50f, 70f })
            {
                await Place(); await Speed(v); await Hold(v, 1f); float mr = 0; t0 = Time.time;
                while (Time.time - t0 < 4f) { inp.mSteerSlider = 1f; mr = Mathf.Max(mr, Mathf.Abs(Roll)); await Task.Yield(); }
                inp.mSteerSlider = 0; await Sim(2f);
                Check($"11 full lock at {v} km/h: no flip", Vector3.Dot(bus.transform.up, Vector3.up) > 0.99f && mr < 8f, $"max roll {mr:0.0}°, upright after {Vector3.Dot(bus.transform.up, Vector3.up) > 0.99f}");
            }

            // 12. low-speed manoeuvring
            await Place(); await Speed(8); inp.mSteerSlider = 1f; float minR = 999; t0 = Time.time;
            while (Time.time - t0 < 8f) { inp.mAccel = bus.SpeedKmh < 8; float w = Mathf.Abs(rb.angularVelocity.y); if (w > 0.05f && bus.SpeedKmh > 3) minR = Mathf.Min(minR, bus.SpeedKmh / 3.6f / w); await Task.Yield(); }
            inp.mSteerSlider = 0; inp.mAccel = false;
            Check("12 low-speed full lock turning radius (7–11 m)", minR >= 7f && minR <= 11f, $"{minR:0.0} m at the reference point (pre-B3 8.6 m)");

            // 13. highway lane change
            await Place(); await Speed(70); await Hold(70, 1f); float lr = 0; bool lg = true; t0 = Time.time; var rowsL = new List<string>();
            while (Time.time - t0 < 6f) { float t = Time.time - t0; inp.mSteerSlider = t < 1f ? 0.5f : t < 2f ? -0.5f : 0f; inp.mAccel = bus.SpeedKmh < 70; lr = Mathf.Max(lr, Mathf.Abs(Roll)); lg &= AllGrounded(); rowsL.Add(Row(t)); await Task.Yield(); }
            inp.mAccel = false; Trace("lane_change_70kmh", rowsL);
            Check("13 lane change at 70 km/h stable", lr < 4f && lg && Mathf.Abs(rb.angularVelocity.y) * Mathf.Rad2Deg < 0.5f && Mathf.Abs(Roll) < 0.3f, $"max roll {lr:0.00}°, wheels grounded {lg}, yaw rate after {rb.angularVelocity.y * Mathf.Rad2Deg:0.00}°/s, roll after {Roll:0.00}°");

            // 15. gearbox (incl. the B3 full-throttle 1→2 fix) and retarder
            await Place(); int maxGear = 1; t0 = Time.time;
            while (Time.time - t0 < 20f) { inp.mAccel = true; maxGear = Mathf.Max(maxGear, bus.Gear); await Task.Yield(); }
            float v20 = bus.SpeedKmh;
            inp.mAccel = false; bool ret = false; inp.mBrake = true; t0 = Time.time;
            while (Time.time - t0 < 0.5f) { ret |= bus.RetarderOn; await Task.Yield(); }
            inp.mBrake = false;
            Check("15 gearbox upshifts with the pedal held (pre-B3: stuck in 1st at 25 km/h)", maxGear >= 3 && v20 > 40f, $"highest gear {maxGear}, {v20:0} km/h after 20 s full throttle");
            Check("15 retarder engages with the brake pedal at speed", ret, $"RetarderOn {ret}");

            // camera head motion (visual only)
            var cam = Object.FindFirstObjectByType<BusCamera>();
            while (cam.mode != BusCamera.Mode.Cabin) cam.Next();
            await Place(); await Speed(40); await Hold(40, 1f);
            float maxOff = 0, fwd = 0; inp.mBrake = true; t0 = Time.time;
            while (Time.time - t0 < 3f) { await Task.Yield(); Vector3 off = cam.HeadOffset; maxOff = Mathf.Max(maxOff, off.magnitude); fwd = Mathf.Max(fwd, off.z); }
            inp.mBrake = false; inp.mHandbrake = true; await Sim(3f);
            float restOff = cam.HeadOffset.magnitude;
            // stationary: the rendered camera must sit at anchor + offset (no stray displacement)
            float applied = (cam.transform.position - (cam.cabinAnchor.position + bus.transform.TransformDirection(cam.HeadOffset))).magnitude;
            Check("cabin camera stays on the B2 eye (+ head offset) when stopped", applied < 0.002f, $"{applied * 1000:0.0} mm from anchor + offset");
            Check("cabin head moves forward under braking, bounded", fwd > 0.01f && maxOff <= cam.headMaxOffset + 1e-3f && restOff < 0.004f, $"forward {fwd * 100:0.0} cm, max {maxOff * 100:0.0} cm (limit {cam.headMaxOffset * 100:0.0}), back to {restOff * 100:0.00} cm at rest");
            float hm = cam.cabinHeadMotion; cam.cabinHeadMotion = 0f; await Sim(0.2f);
            Check("cabin head motion can be disabled", cam.HeadOffset == Vector3.zero && (cam.transform.position - cam.cabinAnchor.position).magnitude < 0.002f, "cabinHeadMotion = 0 → camera exactly on the B2 eye anchor");
            cam.cabinHeadMotion = hm; inp.mHandbrake = false;
            while (cam.mode != BusCamera.Mode.Chase) cam.Next();
        }
        finally
        {
            inp.mAccel = inp.mBrake = inp.mHandbrake = false; inp.mSteerSlider = 0;
            bus.coachSuspension = legacyMode; if (legacyMode) bus.ConfigureSuspension();
            if (pad) Object.Destroy(pad); pad = null;
        }
        return $"Coach physics tests: {pass} PASS, {fail} FAIL\n" + log;
    }
}
