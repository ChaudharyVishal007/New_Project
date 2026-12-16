// P4-02 evidence: load a shift (Play Mode) and put the bus at its start or at a stop, then `capture game_view` from the shell.
//   script run --file Tools/Graphics/ShiftCapture.cs --entry ShiftCapture.Load --args '["rev_day"]' --timeout 120
//   script run --file Tools/Graphics/ShiftCapture.cs --entry ShiftCapture.AtStop --args '["Gaggal", 28]' --timeout 120
using System.Linq; using System.Threading.Tasks; using BharatBus; using UnityEngine; using UnityEngine.SceneManagement;
public static class ShiftCapture
{
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }
    public static async Task<string> Load(string id)
    {
        ShiftPlan.Current = id == "default" ? new ShiftPlan() : ShiftPlan.Find(id);
        bool loaded = false; void L(Scene s, LoadSceneMode m) => loaded = true;
        SceneManager.sceneLoaded += L; SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        while (!loaded) await Task.Yield(); SceneManager.sceneLoaded -= L;
        await Seconds(8f); TrafficSpawner.SetDensity(TrafficSpawner.Density.Off);
        var bus = Object.FindFirstObjectByType<BusController>();
        return $"{ShiftPlan.Current.title}: route {RoutePath.Main.Length:0} m, bus {bus.transform.position}";
    }
    public static async Task<string> AtStop(string stopName, float dist)
    {
        var st = BusStop.All.First(s => s.stopName == stopName); var bus = Object.FindFirstObjectByType<BusController>();
        var r = RoutePath.Main; r.Sample(st.RouteS - dist, -1.75f, out var p, out var f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f.normalized)); await Seconds(3f);
        return $"{st.name} at s {st.RouteS:0}, waiting {st.waiting.Count}";
    }
}
