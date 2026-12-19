// Living traffic demonstration captures (PLAY MODE): the HRTC bus stopped in its lane at a route point, Normal traffic
// passing in both directions; the game camera (chase) is captured every few seconds, by day and at night.
//   unity command script run --file Tools/Graphics/LivingTrafficDemo.cs --entry LivingTrafficDemo.Place --args '[2000, 11]'
// then capture game_view; the bus stays where it is placed (handbrake), traffic keeps moving.
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class LivingTrafficDemo
{
    public static async Task<string> Place(float s, float hour)
    {
        if (!Application.isPlaying) return "needs Play Mode";
        TitleMenu.Dismiss();
        var route = RoutePath.Main; var bus = Object.FindFirstObjectByType<BusController>();
        route.Sample(s, route.laneOffsets[0], out var p, out var f);
        if (Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out var hit, 30f, 1, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
        bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(Vector3.ProjectOnPlane(f, Vector3.up)));
        if (BusInput.I) BusInput.I.mHandbrake = true;
        var dnw = DayNightWeather.I; if (dnw) { dnw.SetWeather(DayNightWeather.Weather.Clear, true); dnw.SetHour(hour); }
        TrafficSpawner.SetDensity(TrafficSpawner.Density.Normal);
        float t = Time.time + 6f; while (Time.time < t) await Task.Yield();
        var near = TrafficVehicle.All.Where(v => v.isActiveAndEnabled).OrderBy(v => Vector3.Distance(v.transform.position, bus.transform.position)).Take(5)
            .Select(v => $"{v.name.Replace("Traffic_", "").Replace("(Clone)", "")} {Vector3.Distance(v.transform.position, bus.transform.position):0} m");
        return $"bus at {s:0} m, hour {hour}; nearest: {string.Join(", ", near)}";
    }

    /// <summary>Waits until a traffic vehicle is within <paramref name="dist"/> m of the bus (traffic far ahead takes a
    /// minute or more to arrive after the bus is moved), up to <paramref name="timeout"/> s.</summary>
    public static async Task<string> WaitNear(float dist, float timeout)
    {
        var bus = Object.FindFirstObjectByType<BusController>(); float t0 = Time.time;
        while (Time.time - t0 < timeout)
        {
            var v = TrafficVehicle.All.Where(x => x.isActiveAndEnabled).OrderBy(x => Vector3.Distance(x.transform.position, bus.transform.position)).FirstOrDefault();
            if (v && Vector3.Distance(v.transform.position, bus.transform.position) < dist)
                return $"{v.name.Replace("Traffic_", "").Replace("(Clone)", "")} at {Vector3.Distance(v.transform.position, bus.transform.position):0} m after {Time.time - t0:0} s";
            await Task.Yield();
        }
        return $"none within {dist} m after {timeout} s";
    }

    public static string Release() { if (BusInput.I) BusInput.I.mHandbrake = false; TrafficSpawner.SetDensity(TrafficSpawner.Density.Off); return "released"; }
}
