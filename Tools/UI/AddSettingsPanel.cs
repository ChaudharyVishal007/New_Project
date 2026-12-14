// P1-02: adds the GameSettingsPanel object to HP_Kangra (Edit Mode). Idempotent.
//   unity command script run --file Tools/UI/AddSettingsPanel.cs --entry AddSettingsPanel.Run
using System.Linq; using BharatBus; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
public static class AddSettingsPanel
{
    public static string Run()
    {
        if (Application.isPlaying) return "NOT RUN: needs Edit Mode";
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var go = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "GameSettings") ?? new GameObject("GameSettings");
        if (!go.GetComponent<GameSettingsPanel>()) go.AddComponent<GameSettingsPanel>();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return $"GameSettings object in {scene.name}; scene saved";
    }
}
