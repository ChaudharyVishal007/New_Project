// Full-route autopilot regression (PLAY MODE): drives the built-in bus over the real ISBT -> Kangra route.
//   unity command script run --file Tools/Tests/RouteDrive.cs --entry RouteDrive.Run --args '[60, 18150, 60]' --timeout 2700
// args: start metre, end metre, target km/h. The target is capped for bends ahead (CurveKmh), as a driver would.
// Replaces the session-only Drive.cs used for B3-B5 validation (lost with a cleared scratchpad), now tracked.
// PASS needs: reached the end, 0 off-route, 0 launches, 0 impacts, 0 all-wheels-airborne frames, 0 stuck events.
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class RouteDrive
{
    /// <summary>Target lateral offset (- = left). Left lane on normal roads; on hairpins (R < 30 m) the line blends to the
    /// OUTSIDE of the bend: a 6 m wheelbase off-tracks ~2.5 m inwards at R 8 m, so bus drivers swing wide.</summary>
    static float Lane(RoutePath r, float s)
    {
        if (s > r.Length - 60f) return -0.6f;   // terminal yard: pull alongside the bay platform
        var info = r.RoadAt(s);
        float w = info != null && info.widthM > 1f ? info.widthM : 6.4f;
        float lane = w < 5.5f ? 0f : -Mathf.Min(1.2f, w * 0.5f - 2.0f);   // ~0.7 m from the edge: pursuit steering cuts bends
        r.Sample(s - 5f, 0f, out _, out var a); r.Sample(s + 5f, 0f, out _, out var b); a.y = 0; b.y = 0;
        float turn = Vector3.SignedAngle(a, b, Vector3.up);                 // + = right-hand bend
        float radius = Mathf.Abs(turn) > 0.1f ? 10f / (Mathf.Abs(turn) * Mathf.Deg2Rad) : 999f;
        float k = Mathf.Clamp01((40f - radius) / 20f);
        return Mathf.Lerp(lane, -Mathf.Sign(turn) * Mathf.Min(1.6f, Mathf.Max(0f, w * 0.5f - 1.6f)), k);
    }

    /// <summary>Safe speed for the road ahead, the lowest of: the tightest bend within braking distance at 2 m/s² lateral,
    /// and the speed at which the bus's speed-dependent steering lock still reaches that bend (tight hairpins: a crawl).</summary>
    static float CurveKmh(RoutePath r, float s, float kmh, BusController bus, float wheelbase)
    {
        float v = kmh / 3.6f, look = 25f + v * v / (2f * 1.5f), best = kmh;
        for (float d = 0f; d <= look; d += 2.5f)
        {
            r.Sample(s + d - 5f, 0f, out _, out var a); r.Sample(s + d + 5f, 0f, out _, out var b); a.y = 0; b.y = 0;
            float ang = Vector3.Angle(a, b) * Mathf.Deg2Rad;
            if (ang < 1e-3f) continue;
            float radius = 10f / ang;
            float vb = Mathf.Max(12f, Mathf.Sqrt(2f * radius) * 3.6f);
            // steering lock needed for this radius (+15 % margin), against BusController.SteerMax
            float need = Mathf.Atan(wheelbase / radius) * Mathf.Rad2Deg * 1.15f;
            float lo = bus.lowSpeedSteerAngle, hi = bus.highSpeedSteerAngle;
            float vSteer = need >= lo ? 6f : Mathf.Max(4f, 15f + 55f * (lo - need) / (lo - hi));
            vb = Mathf.Min(vb, vSteer);
            float vNow = Mathf.Sqrt(vb / 3.6f * (vb / 3.6f) + 2f * 1.5f * Mathf.Max(0f, d - 8f)) * 3.6f;   // still able to brake to vb
            best = Mathf.Min(best, vNow);
        }
        return best;
    }

    /// <summary>Signed curvature (1/m, positive = right) of the road centre at s.</summary>
    static float Curvature(RoutePath r, float s) { r.Sample(s - 5f, 0f, out _, out var a); r.Sample(s + 5f, 0f, out _, out var b); a.y = 0; b.y = 0; return Vector3.SignedAngle(a, b, Vector3.up) * Mathf.Deg2Rad / 10f; }
    static float MinRadius(RoutePath r, float s) { float k = 0f; for (float d = -6f; d <= 14f; d += 4f) k = Mathf.Max(k, Mathf.Abs(Curvature(r, s + d))); return 1f / Mathf.Max(k, 1e-4f); }

    // outline of the bus from the middle of the rear axle (right, forward), m
    static readonly Vector2[] Outline = { new Vector2(1.3f, 8.8f), new Vector2(-1.3f, 8.8f), new Vector2(1.3f, 4.4f), new Vector2(1.3f, 0f), new Vector2(-1.3f, 0f), new Vector2(1.3f, -3.3f), new Vector2(-1.3f, -3.3f) };
    /// <summary>
    /// Hairpins: looks 12 m ahead like a driver who knows the bus. Tries 81 ways to steer (one lock for 4 m, another for 8 m), follows the outline
    /// of the bus along each and takes the one that keeps it nearest the middle of the road. Returns a share of the lock available at this speed.
    /// </summary>
    static float HairpinSteer(RoutePath r, float s, BusController bus, float wheelbase)
    {
        const int N = 32; const float H1 = 4f, H2 = 8f, step = 1.5f, slip = 0.95f; var road = new Vector2[N + 1];
        for (int i = 0; i <= N; i++) { r.Sample(s - 8f + i, 0f, out var q, out _); road[i] = new Vector2(q.x, q.z); }
        float Off2(float x, float z)
        {
            float best = 1e9f;
            for (int i = 0; i < N; i++) { float dx = road[i + 1].x - road[i].x, dz = road[i + 1].y - road[i].y, ex = x - road[i].x, ez = z - road[i].y, t = Mathf.Clamp01((ex * dx + ez * dz) / Mathf.Max(1e-6f, dx * dx + dz * dz)); ex -= t * dx; ez -= t * dz; best = Mathf.Min(best, ex * ex + ez * ez); }
            return best;
        }
        var ax = bus.axles[bus.axles.Length - 1]; Vector3 rear = (ax.left.transform.position + ax.right.transform.position) * 0.5f, f = bus.transform.forward; var fw = bus.axles[0];
        float yaw0 = Mathf.Atan2(f.x, f.z), st0 = (fw.left.steerAngle + fw.right.steerAngle) * 0.5f, lockDeg = bus.SteerMax(bus.SpeedKmh), bestCost = float.MaxValue, pick = 0f;
        for (int a = -4; a <= 4; a++) for (int b = -4; b <= 4; b++)
        {
            float x = rear.x, z = rear.z, yaw = yaw0, st = st0, cost = 0.02f * Mathf.Abs(a - st0 * 4f / lockDeg);
            for (float d = 0f; d < H1 + H2 && cost < bestCost; d += step)
            {
                st = Mathf.MoveTowards(st, lockDeg * (d < H1 ? a : b) / 4f, 15f * step); yaw += slip * step / wheelbase * Mathf.Tan(st * Mathf.Deg2Rad);
                float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw); x += step * fx; z += step * fz;
                foreach (var c in Outline) { float o = Off2(x + fz * c.x + fx * c.y, z - fx * c.x + fz * c.y) / (3.2f * 3.2f); o *= o; cost += o * o; }     // (offset / half width) to the 8th power
            }
            if (cost < bestCost) { bestCost = cost; pick = a / 4f; }
        }
        return pick;
    }

    public static async Task<string> Run(float s0, float s1, float kmh)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode (the editor is in Edit Mode)";
        Application.runInBackground = true;
        var route = RoutePath.Main; var bus = Object.FindFirstObjectByType<BusController>(); var inp = BusInput.I; var rb = bus.GetComponent<Rigidbody>();
        float wheelbase = Vector3.Distance(bus.axles[0].left.transform.position, bus.axles[bus.axles.Length - 1].left.transform.position);
        int savedSteer = SaveData.Current.steeringMode;
        SaveData.Current.steeringMode = 2; inp.sliderActive = true;
        s1 = Mathf.Min(s1, route.Length - 5f);
        route.Sample(s0, Lane(route, s0), out var p, out var f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.4f, Quaternion.LookRotation(f.normalized));
        if (bus.Engine != BusController.EngineState.Running) bus.StartEngine();
        for (int i = 0; i < 60; i++) await Frame();

        bool braking = false; float minAir = 99f; var sys = bus.GetComponent<BusSystems>();
        int hint = -1, airborne = 0, launches = 0, impacts = 0, stuck = 0, frames = 0;
        float s = s0, maxK = 0, maxRoll = 0, sumK = 0, t0 = Time.time, slowSince = -1f; bool off = false; string firstEvent = null;
        Vector3 lastV = rb.linearVelocity; float rollAt = 0;
        while (s < s1)
        {
            if (frames % 3000 == 0) Debug.Log($"[RouteDrive] s={s:0} t={Time.time - t0:0} kmh={bus.SpeedKmh:0}");
            if (Time.time - t0 > 3600f) { firstEvent ??= $"TIMEOUT at s={s:0}"; break; }
            s = route.Project(bus.transform.position, ref hint, out float lat, out float dist);
            // Pursuit steering cuts bends by ~L²/2R: keep the look-ahead L short at hairpin speeds.
            float ahead = s + 5f + bus.SpeedKmh * 0.2f; route.Sample(ahead, Lane(route, ahead), out var tgt, out _);
            var local = bus.transform.InverseTransformPoint(tgt);
            float steer = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * 2.2f, -1f, 1f);
            float tight = Mathf.InverseLerp(30f, 18f, MinRadius(route, s)); if (tight > 0f) steer = Mathf.Lerp(steer, HairpinSteer(route, s, bus, wheelbase), tight);
            float want = CurveKmh(route, s, kmh, bus, wheelbase);
            inp.mSteerSlider = steer; // one steady, graduated press per slow-down, like a driver: stabbing the pedal every frame emptied the air tanks and locked the spring brakes
            float over = bus.SpeedKmh - want; braking = braking ? over > 0.5f : over > 3f;
            inp.mAccel = over < -1f && !braking; inp.mBrake = braking; inp.mBrakeAmount = Mathf.Clamp(over / 8f, 0.2f, 1f); inp.mHandbrake = false;
            if (sys != null && sys.Model != null) minAir = Mathf.Min(minAir, sys.Model.AirBar);
            await Frame(); frames++;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f); var a = (rb.linearVelocity - lastV) / dt; lastV = rb.linearVelocity;
            if (frames < 10) continue;
            maxK = Mathf.Max(maxK, bus.SpeedKmh); sumK += bus.SpeedKmh;
            float roll = Vector3.Angle(bus.transform.up, Vector3.up); if (roll > maxRoll) { maxRoll = roll; rollAt = s; }
            if (!bus.axles.Any(x => x.left.isGrounded || x.right.isGrounded)) { airborne++; firstEvent ??= $"ALL WHEELS AIRBORNE at s={s:0}"; }
            if (rb.linearVelocity.y > 2.5f) { launches++; firstEvent ??= $"LAUNCH vy {rb.linearVelocity.y:0.0} at s={s:0}"; }
            if (new Vector3(a.x, 0, a.z).magnitude > 25f) { impacts++; firstEvent ??= $"IMPACT at s={s:0} lat {lat:0.0}"; }
            if (bus.SpeedKmh < 1f) { if (slowSince < 0) slowSince = Time.time; else if (Time.time - slowSince > 12f) { stuck++; firstEvent ??= $"STUCK at s={s:0} lat {lat:0.0} pos {bus.transform.position}"; break; } } else slowSince = -1f;
            if (dist > 12f) { off = true; firstEvent ??= $"OFF ROUTE at s={s:0} lat {lat:0.0} pos {bus.transform.position}"; break; }
        }
        inp.mAccel = false; inp.mBrake = true; inp.mBrakeAmount = 1f;
        for (int i = 0; i < 600 && bus.SpeedKmh > 0.5f; i++) await Frame();
        inp.mBrake = false; inp.mSteerSlider = 0f; inp.sliderActive = false;
        SaveData.Current.steeringMode = savedSteer;
        bool reached = s >= s1 - 1f;
        bool pass = reached && !off && launches == 0 && impacts == 0 && airborne == 0 && stuck == 0;
        float sim = Time.time - t0;
        return $"{(pass ? "PASS" : "FAIL")} route {s0:0}->{s:0} m (target {s1:0}): sim {sim:0} s, avg {(frames > 10 ? sumK / (frames - 10) : 0):0} km/h, max {maxK:0} km/h, " +
               $"max roll {maxRoll:0.0}° at s={rollAt:0}, impacts {impacts}, launches {launches}, airborne frames {airborne}, stuck {stuck}, off-route {(off ? 1 : 0)}, lowest air {minAir:0.0} bar" + (firstEvent != null ? " | first event: " + firstEvent : "");
    }

    static async Task Frame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); }
}
