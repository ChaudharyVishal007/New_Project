// Mac standalone player of HP_Kangra for MEMORY MEASUREMENTS in a real player (not the Editor, not Android).
//   unity command script run --file Tools/Build/MacPlayer.cs --entry MacPlayer.Build --args '["<out .app path>"]' --timeout 7200
// Switches the active build target to macOS (first switch re-imports assets); switch back with MacPlayer.BackToAndroid.
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class MacPlayer
{
    public static string Build(string outApp)
    {
        if (Application.isPlaying) return "NOT RUN: needs Edit Mode";
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);
        var t0 = System.DateTime.Now;
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/HP_Kangra.unity" }, locationPathName = outApp,
            target = BuildTarget.StandaloneOSX, options = BuildOptions.None,
        });
        return $"{r.summary.result} {outApp} {r.summary.totalSize / 1048576} MB in {(System.DateTime.Now - t0).TotalMinutes:0.0} min, errors {r.summary.totalErrors}";
    }

    public static string BackToAndroid()
    {
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        return "active target: " + EditorUserBuildSettings.activeBuildTarget;
    }
}
