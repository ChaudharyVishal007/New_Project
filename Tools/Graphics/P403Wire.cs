using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using BharatBus;
/// <summary>P4-03: adds the TripRecorder (scores trips, saves career progress) to the Kangra scene and saves it.</summary>
public static class P403Wire
{
    public static string Run()
    {
        var r = Object.FindFirstObjectByType<TripRecorder>();
        if (!r) r = new GameObject("TripRecorder").AddComponent<TripRecorder>();
        EditorSceneManager.MarkSceneDirty(r.gameObject.scene); EditorSceneManager.SaveScene(r.gameObject.scene);
        return "TripRecorder in scene";
    }
}
