// P6-01: adds the title menu, pause menu and first-run tips to HP_Kangra (EDIT MODE), once, and saves the scene.
//   unity command script run --file Tools/Graphics/AddMenus.cs --entry AddMenus.Run
using BharatBus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AddMenus
{
    public static string Run()
    {
        if (EditorApplication.isPlaying) return "stop Play Mode first";
        if (Object.FindFirstObjectByType<TitleMenu>()) return "already in the scene";
        var go = new GameObject("Menus");
        go.AddComponent<TitleMenu>(); go.AddComponent<PauseMenu>(); go.AddComponent<FirstRunTips>();
        var scene = go.scene; EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return "Menus added (TitleMenu, PauseMenu, FirstRunTips) and scene saved";
    }
}
