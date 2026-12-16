using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using BharatBus;
/// <summary>P4-02: adds the RouteDirector to the Kangra scene (refs to the route, bus and arrival zone) and saves it.</summary>
public static class P402Wire
{
    public static string Run()
    {
        var existing = Object.FindFirstObjectByType<RouteDirector>();
        var go = existing ? existing.gameObject : new GameObject("RouteDirector");
        var d = existing ? existing : go.AddComponent<RouteDirector>();
        d.route = Object.FindFirstObjectByType<RoutePath>();
        d.bus = Object.FindFirstObjectByType<BusController>();
        d.arrival = Object.FindFirstObjectByType<RouteArrival>();
        d.reverseDestination = "Dharamshala ISBT (approach)";
        EditorUtility.SetDirty(d);
        EditorSceneManager.MarkSceneDirty(go.scene); EditorSceneManager.SaveScene(go.scene);
        return $"RouteDirector route={d.route?.name} bus={d.bus?.name} arrival={d.arrival?.name}";
    }
}
