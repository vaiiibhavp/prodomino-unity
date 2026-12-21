using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace ProDomino.Dashboard.Editor
{
    // Debug helper: switches the Game view to a fixed resolution (adds it to the current platform's
    // size list once), so portrait phone layouts can be checked in Play mode. Uses Unity's internal
    // GameView API through reflection; logs a warning instead of failing if that API changes.
    internal static class GameViewSizeTool
    {
        [MenuItem("ProDomino/Mobile/Debug/Game View 804x1748 (Figma phone)")]
        private static void Phone() => SetSize(804, 1748, "PD Phone 402x874@2x");

        [MenuItem("ProDomino/Mobile/Debug/Game View 750x1334 (iPhone SE)")]
        private static void PhoneSe() => SetSize(750, 1334, "PD iPhone SE");

        [MenuItem("ProDomino/Mobile/Debug/Game View 1920x1080 (desktop)")]
        private static void Desktop() => SetSize(1920, 1080, "PD Desktop 1080p");

        internal static void SetSize(int w, int h, string label)
        {
            try
            {
                var asm = typeof(EditorWindow).Assembly;
                var sizesType = asm.GetType("UnityEditor.GameViewSizes");
                var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                var sizes = single.GetProperty("instance").GetValue(null);
                var groupType = sizesType.GetProperty("currentGroupType").GetValue(sizes);
                var group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { groupType });
                var groupT = group.GetType();
                var total = (int)groupT.GetMethod("GetTotalCount").Invoke(group, null);
                var getSize = groupT.GetMethod("GetGameViewSize");
                int index = -1;
                for (int i = 0; i < total; i++)
                {
                    var s = getSize.Invoke(group, new object[] { i });
                    if ((string)s.GetType().GetProperty("baseText").GetValue(s) == label) { index = i; break; }
                }
                if (index < 0)
                {
                    var sizeType = asm.GetType("UnityEditor.GameViewSize");
                    var kindType = asm.GetType("UnityEditor.GameViewSizeType");
                    var ctor = sizeType.GetConstructor(new[] { kindType, typeof(int), typeof(int), typeof(string) });
                    var size = ctor.Invoke(new[] { Enum.Parse(kindType, "FixedResolution"), w, h, (object)label });
                    groupT.GetMethod("AddCustomSize").Invoke(group, new[] { size });
                    index = (int)groupT.GetMethod("GetTotalCount").Invoke(group, null) - 1;
                }
                var gvType = asm.GetType("UnityEditor.GameView");
                var gv = EditorWindow.GetWindow(gvType);
                var select = gvType.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                select.Invoke(gv, new object[] { index, null });
                Debug.Log($"GAMEVIEW_SIZE {w}x{h}");
            }
            catch (Exception e)
            {
                Debug.LogWarning("GameViewSizeTool: could not set the Game view size: " + (e.InnerException ?? e).Message);
            }
        }
    }
}
