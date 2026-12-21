using System.IO;
using System.Reflection;
using UnityEngine;

namespace ProDomino.Dashboard.Editor
{
    // Renders the gameplay boards at the logical canvas sizes a landscape phone gets from the
    // 1920x1080 / match 0.5 canvas (e.g. 2400x1080 px -> 2147x966), next to desktop.
    // Output: pd_renders/mobile/gameplay_*.png
    internal static class MobileGameplayProbe
    {
        private static readonly (string name, string path)[] Boards =
        {
            ("block", "Assets/DominoTemplate_v2/Prefabs/BlockExtendedGameController.prefab"),
            ("concentrate", "Assets/DominoTemplate_v2/Prefabs/ConcentrateExtendedGameController.prefab"),
        };

        private static readonly (string name, int w, int h)[] Sizes =
        {
            ("desktop_1920x1080", 1920, 1080),
            ("phone_20x9", 2147, 966),
            ("phone_874x402", 2124, 977),
        };

        public static void RenderAll()
        {
            var render = typeof(GameplayBoardRestyler).GetMethod("RenderBoard", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (var (name, path) in Boards)
            foreach (var (size, w, h) in Sizes)
                render.Invoke(null, new object[] { path, Path.Combine(MobileLayoutProbe.OutDir, $"gameplay_{name}_{size}.png"), w, h });
            Debug.Log("MOBILE_PROBE_GAMEPLAY_DONE");
        }
    }
}
