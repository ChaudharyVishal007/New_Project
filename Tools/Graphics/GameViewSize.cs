// Sets the Editor Game view to a fixed resolution (Editor internals, by reflection) for layout captures, e.g. 1280×720 (16:9)
// or 1680×720 (21:9). "free" restores Free Aspect.
//   unity command script run --file Tools/Graphics/GameViewSize.cs --entry GameViewSize.Set --args '[1280, 720]'
using System;
using System.Reflection;
using UnityEditor;

public static class GameViewSize
{
    public static string Set(int w, int h)
    {
        var asm = typeof(Editor).Assembly;
        var sizesType = asm.GetType("UnityEditor.GameViewSizes");
        var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
        var inst = single.GetProperty("instance").GetValue(null);
        // the group of the active build target (Android here), which is the one the Game view shows
        var cur = sizesType.GetProperty("currentGroupType", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance).GetValue(inst);
        var group = sizesType.GetMethod("GetGroup").Invoke(inst, new object[] { (int)cur });
        var groupType = group.GetType();
        int count = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
        int index = -1;
        for (int i = 0; i < count; i++)
        {
            var sz = groupType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
            var t = sz.GetType();
            if ((int)t.GetProperty("width").GetValue(sz) == w && (int)t.GetProperty("height").GetValue(sz) == h && w > 0) { index = i; break; }
        }
        if (index < 0 && w > 0)
        {
            var sizeType = asm.GetType("UnityEditor.GameViewSize"); var typeEnum = asm.GetType("UnityEditor.GameViewSizeType");
            var ctor = sizeType.GetConstructor(new[] { typeEnum, typeof(int), typeof(int), typeof(string) });
            var size = ctor.Invoke(new object[] { Enum.Parse(typeEnum, "FixedResolution"), w, h, $"QA {w}x{h}" });
            groupType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
            index = count;
        }
        if (w <= 0) index = 0;   // Free Aspect
        var gvType = asm.GetType("UnityEditor.GameView");
        var gv = EditorWindow.GetWindow(gvType);
        var sel = gvType.GetMethod("SizeSelectionCallback", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        sel.Invoke(gv, new object[] { index, null });
        return $"Game view size index {index} ({w}×{h}) in group {cur}";
    }
}
