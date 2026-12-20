// UI stage 1: creates (or refreshes) Assets/BharatBus/Resources/UI/UiTheme.asset with the OFL fonts (EDIT MODE).
//   unity command script run --file Tools/Graphics/CreateUiTheme.cs --entry CreateUiTheme.Run
using BharatBus.UI;
using UnityEditor;
using UnityEngine;

public static class CreateUiTheme
{
    public static string Run()
    {
        const string path = "Assets/BharatBus/Resources/UI/UiTheme.asset";
        var t = AssetDatabase.LoadAssetAtPath<UiTheme>(path);
        bool made = !t;
        if (made) { t = ScriptableObject.CreateInstance<UiTheme>(); AssetDatabase.CreateAsset(t, path); }
        t.display = AssetDatabase.LoadAssetAtPath<Font>("Assets/BharatBus/Fonts/BarlowCondensed-SemiBold.ttf");
        t.displayBold = AssetDatabase.LoadAssetAtPath<Font>("Assets/BharatBus/Fonts/BarlowCondensed-Bold.ttf");
        t.body = AssetDatabase.LoadAssetAtPath<Font>("Assets/BharatBus/Fonts/Inter-Variable.ttf");
        EditorUtility.SetDirty(t); AssetDatabase.SaveAssets();
        return $"{(made ? "created" : "updated")} {path}: display {t.display?.name}, bold {t.displayBold?.name}, body {t.body?.name}";
    }
}
