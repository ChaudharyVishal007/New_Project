// Drive-off reproduction (PLAY MODE): the real bus leaves the asphalt at given route points and tries to come back.
//   unity command script run --file Tools/Tests/RoadEdgeDrive.cs --entry RoadEdgeDrive.Run --args '["<dir>/drive.csv", "1200L,5400R", 15, 1.0]' --timeout 900
// sites = route metre + side; kmh = approach speed; over = how far (m) the outer wheels go beyond the end of the shoulder.
// Result per site: BACK (in lane again), STUCK (< 1 km/h for 6 s at full throttle; then reverse is tried for 6 s), FELL (rolled > 35 deg), OFF.
// Records wheel contact, chassis contacts (what the body touches) and height, so the cause is measured, not guessed.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BharatBus;
using Unity.Collections;
using UnityEngine;

public static class RoadEdgeDrive
{
    static readonly Dictionary<string, int> touch = new Dictionary<string, int>();
    static int busBody; static readonly Queue<string> pts = new Queue<string>(); static Transform busT;
    static void OnContacts(PhysicsScene ps, NativeArray<ContactPairHeader>.ReadOnly hs)
    {
        for (int i = 0; i < hs.Length; i++)
        {
            var h = hs[i];
            if (h.bodyInstanceID != busBody && h.otherBodyInstanceID != busBody) continue;
            for (int j = 0; j < h.pairCount; j++)
            {
                ref readonly var p = ref h.GetContactPair(j);
                var c = h.bodyInstanceID == busBody ? p.otherCollider : p.collider;
                if (!c) continue;
                if (p.contactCount > 0 && busT) { var q = p.GetContactPoint(0); var lp = busT.InverseTransformPoint(q.position); var ln = busT.InverseTransformDirection(q.normal); pts.Enqueue($"{c.name}@({lp.x:0.00},{lp.y:0.00},{lp.z:0.00}) n({ln.x:0.00},{ln.y:0.00},{ln.z:0.00})"); if (pts.Count > 6) pts.Dequeue(); }
                string n = c is TerrainCollider ? "Terrain" : c.name; touch[n] = touch.TryGetValue(n, out int k) ? k + 1 : 1;
            }
        }
    }

    public static async Task<string> Run(string csvPath, string sites, float kmh, float over)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        Application.runInBackground = true; TrafficSpawner.SetDensity(TrafficSpawner.Density.Off);
        var ci = CultureInfo.InvariantCulture; var route = RoutePath.Main; var bus = Object.FindFirstObjectByType<BusController>(); var inp = BusInput.I; var rb = bus.GetComponent<Rigidbody>();
        int savedSteer = SaveData.Current.steeringMode; SaveData.Current.steeringMode = 2; inp.sliderActive = true;
        busBody = rb.GetInstanceID(); busT = bus.transform; foreach (var c in bus.GetComponentsInChildren<Collider>()) if (!(c is WheelCollider)) c.providesContacts = true;
        Physics.ContactEvent += OnContacts;
        var csv = new StringBuilder("site,kmh,over_m,result,x,y,z,lateral_m,roll_deg,wheels_grounded,chassis_touched,reverse_frees\n"); var res = new List<string>();
        try
        {
            foreach (var raw in sites.Split(','))
            {
                string site = raw.Trim(); int sg = site.EndsWith("R") ? 1 : -1; float s0 = float.Parse(site.Substring(0, site.Length - 1), ci);
                var info = route.RoadAt(s0); float w = info != null && info.widthM > 1f ? info.widthM : 6.4f;
                float sw = info != null && (info.highway == "trunk" || info.highway == "primary") ? 1.4f : 0.9f;
                float lane = sg * 1.6f, outLat = sg * (w * 0.5f + sw + over - 1.25f);     // 1.25 m = half the bus width
                float s = s0 - 25f; route.Sample(s, lane, out var p, out var f); f.y = 0;
                bus.ResetTo(p + Vector3.up * 0.4f, Quaternion.LookRotation(f.normalized));
                if (bus.Engine != BusController.EngineState.Running) bus.StartEngine();
                for (int i = 0; i < 45; i++) await Frame();
                touch.Clear(); int hint = -1, minWheels = 4; float t0 = Time.time, slow = -1, lat = lane, maxRoll = 0; string result = "OFF"; bool rev = false;
                while (Time.time - t0 < 45f)
                {
                    s = route.Project(bus.transform.position, ref hint, out lat, out _);
                    float want = s < s0 ? Mathf.Lerp(lane, outLat, (s - s0 + 20f) / 20f) : s < s0 + 15f ? outLat : lane;
                    route.Sample(s + 7f, want, out var tgt, out _); var l = bus.transform.InverseTransformPoint(tgt);
                    inp.mSteerSlider = Mathf.Clamp(Mathf.Atan2(l.x, l.z) * 2.2f, -1f, 1f);
                    inp.mAccel = bus.SpeedKmh < kmh; inp.mBrake = bus.SpeedKmh > kmh + 4f; inp.mHandbrake = false;
                    await Frame();
                    minWheels = Mathf.Min(minWheels, bus.axles.Sum(a => (a.left.isGrounded ? 1 : 0) + (a.right.isGrounded ? 1 : 0)));
                    float roll = Vector3.Angle(bus.transform.up, Vector3.up); maxRoll = Mathf.Max(maxRoll, roll);
                    if (roll > 35f) { result = "FELL"; break; }
                    if (s > s0 + 45f) { result = Mathf.Abs(lat - lane) < 1.2f ? "BACK" : "OFF"; break; }
                    if (Time.time - t0 > 4f && bus.SpeedKmh < 1f) { if (slow < 0) slow = Time.time; else if (Time.time - slow > 6f) { result = "STUCK"; break; } } else slow = -1;
                }
                string touched = string.Join(" ", touch.OrderByDescending(x => x.Value).Take(4).Select(x => x.Key + ":" + x.Value)); var at = bus.transform.position;
                if (result == "STUCK")
                {
                    Debug.Log($"[EdgeStuck] {site} s {s:0.0} lat {lat:0.00} steer {inp.mSteerSlider:0.00} rpm {bus.Rpm:0} gear {bus.Gear} | " + string.Join(" | ", pts));
                    inp.mAccel = false; inp.mSteerSlider = 0; bus.Select(BusController.Selector.R); for (int i = 0; i < 20; i++) await Frame();
                    var a = bus.transform.position; float t1 = Time.time; bool swap = BusController.GearAssist; inp.mBrake = swap; inp.mAccel = !swap; while (Time.time - t1 < 6f) await Frame();   // gear assist swaps the pedals in reverse
                    rev = Vector3.Distance(a, bus.transform.position) > 2f; inp.mBrake = false; inp.mAccel = false;
                }
                inp.mAccel = false; inp.mBrake = false;
                csv.Append(string.Format(ci, "{0},{1:0},{2:0.0},{3},{4:0.0},{5:0.0},{6:0.0},{7:0.0},{8:0.0},{9},{10},{11}\n", site, kmh, over, result, at.x, at.y, at.z, lat, maxRoll, minWheels, touched, result == "STUCK" ? rev.ToString() : ""));
                res.Add($"{site}:{result}"); File.WriteAllText(csvPath, csv.ToString());
            }
        }
        finally { Physics.ContactEvent -= OnContacts; inp.mAccel = false; inp.mBrake = false; inp.mSteerSlider = 0f; inp.sliderActive = false; SaveData.Current.steeringMode = savedSteer; }
        return (res.All(x => x.EndsWith(":BACK")) ? "PASS " : "FAIL ") + string.Join("  ", res.GroupBy(x => x.Split(':')[1]).Select(g => $"{g.Key} {g.Count()}")) + " | " + string.Join(" ", res);
    }
    static async Task Frame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); }
}
