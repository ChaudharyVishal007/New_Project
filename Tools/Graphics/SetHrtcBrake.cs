// P5-04: sets the HRTC bus service-brake torque in HP_Kangra through SerializedObject and saves the scene (Edit Mode only).
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
public static class SetHrtcBrake
{
    public static string Run(float torque)
    {
        if (EditorApplication.isPlaying) return "stop Play Mode first";
        var bus = Object.FindFirstObjectByType<BharatBus.BusController>();
        var so = new SerializedObject(bus); var p = so.FindProperty("brakeTorque");
        float old = p.floatValue; p.floatValue = torque; so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(bus.gameObject.scene); EditorSceneManager.SaveScene(bus.gameObject.scene);
        return $"brakeTorque {old} -> {torque} on {bus.name}";
    }
}
