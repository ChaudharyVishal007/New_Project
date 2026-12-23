// Brief 4 (PLAY MODE): the navigation map on the dashboard screen in the cabin view (DashMap).
//   unity command script run --file Tools/Tests/DashMapTests.cs --entry DashMapTests.Run --timeout 300
// One map at a time: cabin view = dash map on, HUD minimap and its pills off; other views = the reverse. The dash map
// draws the bus where the bus is. The "Show minimap" setting keeps working. State is restored (camera mode, setting).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class DashMapTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static bool Active(string n) => Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Any(r => r.name == n && r.gameObject.activeInHierarchy);

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        TitleMenu.Dismiss(); await Frames(3);
        var dm = Object.FindFirstObjectByType<DashMap>(); var bc = Object.FindFirstObjectByType<BusCamera>(); var bus = Object.FindFirstObjectByType<BusController>();
        if (!dm || !bc || !bus) return "NOT RUN: no dash map / camera / bus";
        await Frames(5);
        var mode0 = bc.mode; bool mini0 = SaveData.Current.showMinimap;
        void To(BusCamera.Mode m) { int g = 0; while (bc.mode != m && g++ < 8) bc.Next(); }
        try
        {
            // 01 on the dash, facing the driver's eye
            To(BusCamera.Mode.Cabin); await Frames(4);
            var root = dm.Map ? dm.Map.transform.parent as RectTransform : null;
            var eye = bus.transform.TransformPoint(new Vector3(0.72f, 2.12f, 4.2f));
            float facing = root ? Vector3.Dot(root.forward, (root.position - eye).normalized) : 0f;
            var local = root ? bus.transform.InverseTransformPoint(root.position) : Vector3.zero;
            Check("01 the dash map is built on the dash left of the wheel, facing the driver", dm.Built && facing > 0.9f && local.x < 0.47f && local.z > 4.6f && local.y > 1.2f && local.y < 1.9f,
                  $"built {dm.Built}, facing {facing:0.00}, bus-space position {local:F2}");

            // 02 one map at a time
            // the screen must be where the driver can see it: all four corners in view, above the lower edge
            var seat = Camera.main; var cs = new Vector3[4]; ((RectTransform)dm.Map.transform).GetWorldCorners(cs); var vps = cs.Select(c => seat.WorldToViewportPoint(c)).ToList();
            Check("00 the dashboard map is inside the driver's view", vps.All(v => v.z > 0 && v.x > 0.02f && v.x < 0.98f && v.y > 0.02f && v.y < 0.98f), string.Join(" ", vps.Select(v => $"({v.x:0.00},{v.y:0.00})")));
            bool cabinOk = dm.Showing && !Active("NavMap") && !Active("ElevationPill") && !Active("RoadPill");
            To(BusCamera.Mode.Chase); await Frames(4);
            bool chaseOk = !dm.Showing && Active("NavMap") && Active("ElevationPill");
            Check("02 one map at a time: cabin view = dash map, HUD minimap and pills hidden; chase view = the reverse", cabinOk && chaseOk, $"cabin {cabinOk}, chase {chaseOk}");

            // 03 the dash map draws the bus where it is
            To(BusCamera.Mode.Cabin); await Frames(10);
            var m = dm.Map; var bp = bus.transform.position;
            float err = m && m.WorldNode && m.BusMarker ? Vector3.Distance(m.WorldNode.TransformPoint(new Vector3(bp.x, bp.z, 0f)), m.BusMarker.position) : 99f;
            float px = err * 2000f;   // DashMap.pixelsPerMetre
            Check("03 the dash map's bus marker sits where the map draws the bus", px < 2f, $"{px:0.00} canvas px");

            // 04 the existing "Show minimap" setting still hides the HUD minimap outside the cabin view
            SaveData.Current.showMinimap = false; To(BusCamera.Mode.Chase); await Frames(3);
            var hud = Object.FindFirstObjectByType<NavigationHUD>(); hud.SetFull(false); await Frames(2);
            bool settingOff = !Active("NavMap");
            SaveData.Current.showMinimap = true; hud.SetFull(false); await Frames(2);
            Check("04 the Show minimap setting keeps working with the dash map", settingOff && Active("NavMap"), $"off hides {settingOff}, on shows {Active("NavMap")}");
        }
        finally
        {
            SaveData.Current.showMinimap = mini0; To(mode0);
            var hud = Object.FindFirstObjectByType<NavigationHUD>(); if (hud) hud.SetFull(false);
        }
        return $"Dash map tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
