using System;
using System.IO;
using System.Text;
using ProDomino.Shared.Responsive;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ProDomino.Dashboard.Editor
{
    // Renders the main canvas at phone resolutions (portrait and landscape) next to the desktop
    // reference, with the responsive profile applied as on a device (including a simulated notch /
    // status bar safe area), and dumps the canvas hierarchy. Output: PD_RENDER_DIR, or
    // <project>/pd_renders/mobile.
    internal static class MobileLayoutProbe
    {
        // name, pixel size, safe-area insets in pixels (top, bottom)
        private static readonly (string name, int w, int h, int top, int bottom)[] Sizes =
        {
            ("desktop_1920x1080", 1920, 1080, 0, 0),
            ("portrait_402x874_2x", 804, 1748, 118, 68),   // Figma frame, iPhone 16 Pro Max class
            ("portrait_360x780_2x", 720, 1560, 48, 0),     // Android 19.5:9
            ("portrait_375x667_2x", 750, 1334, 40, 0),     // iPhone SE, 16:9
            ("landscape_874x402_2x", 1748, 804, 0, 42),    // Figma gameplay frame
            ("landscape_667x375_2x", 1334, 750, 0, 0),
        };

        internal static string OutDir
        {
            get
            {
                var d = Environment.GetEnvironmentVariable("PD_RENDER_DIR");
                if (string.IsNullOrEmpty(d)) d = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "pd_renders", "mobile"));
                Directory.CreateDirectory(d);
                return d;
            }
        }

        [MenuItem("ProDomino/Mobile/Render Main Canvas At Phone Sizes")]
        public static void RenderAll()
        {
            foreach (var s in Sizes)
                Render(s.name, s.w, s.h, s.top, s.bottom, null);
            Render("portrait_402x874_2x_drawer", 804, 1748, 118, 68, inst =>
            {
                var drawer = inst.GetComponentInChildren<MobileNavDrawer>(true);
                if (drawer) drawer.SetOpenImmediate(true);
            });
            Debug.Log("MOBILE_PROBE_RENDER_DONE " + OutDir);
        }

        // Renders each screen listed in render_screens.txt (one InnerScreen child per line, optionally
        // "Name|ChildPath=on|ChildPath=off" to toggle sub-panels) in portrait and desktop.
        [MenuItem("ProDomino/Mobile/Render Listed Screens")]
        public static void RenderScreens()
        {
            var list = Path.Combine(OutDir, "render_screens.txt");
            if (!File.Exists(list)) { Debug.LogWarning("PROBE: render_screens.txt missing"); return; }
            foreach (var line in File.ReadAllLines(list))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                var parts = line.Trim().Split('|');
                var screen = parts[0];
                Action<GameObject> show = inst => ShowOnly(inst, screen, parts);
                var tag = line.Trim().Replace('|', '_').Replace('/', '-').Replace('=', '-').Replace(' ', '_');
                // Optional render_sizes.txt: lines "label w h safeTop safeBottom"; default is the Figma frame plus desktop.
                foreach (var (label, w, h, top, bottom) in ScreenSizes())
                    Render($"screen_{tag}_{label}", w, h, top, bottom, show);
            }
            Debug.Log("MOBILE_PROBE_SCREENS_DONE " + OutDir);
        }

        // Tiles every screen_*_portrait.png (or the pattern in PD_SHEET) into contact_sheet.png at 1/3 size.
        [MenuItem("ProDomino/Mobile/Make Contact Sheet")]
        public static void ContactSheet()
        {
            var pattern = Environment.GetEnvironmentVariable("PD_SHEET");
            var sheetPattern = File.Exists(Path.Combine(OutDir, "sheet_pattern.txt"))
                ? File.ReadAllText(Path.Combine(OutDir, "sheet_pattern.txt")).Trim()
                : string.IsNullOrEmpty(pattern) ? "screen_*_portrait.png" : pattern;
            var files = Directory.GetFiles(OutDir, sheetPattern);
            Array.Sort(files);
            if (files.Length == 0) return;
            const int cols = 6, scale = 3;
            var first = new Texture2D(2, 2);
            first.LoadImage(File.ReadAllBytes(files[0]));
            int tw = first.width / scale, th = first.height / scale;
            int rows = (files.Length + cols - 1) / cols;
            var sheet = new Texture2D(cols * tw, rows * th, TextureFormat.RGB24, false);
            var fill = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(255, 0, 255, 255);
            sheet.SetPixels32(fill);
            for (int i = 0; i < files.Length; i++)
            {
                var src = new Texture2D(2, 2);
                src.LoadImage(File.ReadAllBytes(files[i]));
                int ox = (i % cols) * tw, oy = (rows - 1 - i / cols) * th;
                for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                    sheet.SetPixel(ox + x, oy + y, src.GetPixelBilinear((x + 0.5f) / tw, (y + 0.5f) / th));
                UnityEngine.Object.DestroyImmediate(src);
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, "contact_sheet.png"), sheet.EncodeToPNG());
            Debug.Log("CONTACT_SHEET: " + string.Join(", ", Array.ConvertAll(files, Path.GetFileName)));
        }

        private static System.Collections.Generic.IEnumerable<(string, int, int, int, int)> ScreenSizes()
        {
            var file = Path.Combine(OutDir, "render_sizes.txt");
            if (!File.Exists(file))
            {
                yield return ("portrait", 804, 1748, 118, 68);
                yield return ("desktop", 1920, 1080, 0, 0);
                yield break;
            }
            foreach (var line in File.ReadAllLines(file))
            {
                var p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 5) yield return (p[0], int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]), int.Parse(p[4]));
            }
        }

        private static void ShowOnly(GameObject inst, string screen, string[] toggles)
        {
            var inner = PdUiKit.FindDeep(inst.transform, "InnerScreen");
            var target = PdUiKit.FindDeep(inst.transform, screen);
            if (!target) { Debug.LogWarning("PROBE: screen not found " + screen); return; }
            if (inner)
                foreach (Transform c in inner)
                    c.gameObject.SetActive(c == target || target.IsChildOf(c));
            for (var t = target; t && t != inst.transform; t = t.parent)
            {
                t.gameObject.SetActive(true);
                if (t.TryGetComponent<CanvasGroup>(out var g)) { g.alpha = 1f; g.interactable = g.blocksRaycasts = true; }
            }
            for (int i = 1; i < toggles.Length; i++)
            {
                if (toggles[i] == "solo")
                {
                    // Only the target among its siblings (pop-ups that share a parent).
                    foreach (Transform s in target.parent) if (s != target) s.gameObject.SetActive(false);
                    continue;
                }
                var kv = toggles[i].Split('=');
                var child = kv[0].Contains("/") ? target.Find(kv[0]) : PdUiKit.FindDeep(target, kv[0]);
                if (!child) { Debug.LogWarning("PROBE: toggle not found " + kv[0]); continue; }
                var on = kv.Length < 2 || kv[1] == "on";
                child.gameObject.SetActive(on);
                if (on && child.TryGetComponent<CanvasGroup>(out var g)) { g.alpha = 1f; }
            }
        }

        internal static void Render(string name, int w, int h, int safeTop, int safeBottom, Action<GameObject> extra)
        {
            SidebarRestyler.RenderCanvas(Path.Combine(OutDir, name + ".png"), w, h, true, inst =>
            {
                ApplyProfile(inst, w, h, safeTop, safeBottom);
                extra?.Invoke(inst);
            });
        }

        // What ResponsiveCanvas does on a device, for an edit-mode instance.
        internal static void ApplyProfile(GameObject inst, int w, int h, int safeTop, int safeBottom)
        {
            var canvas = inst.GetComponent<ResponsiveCanvas>();
            if (!canvas) { Debug.LogWarning("PROBE: no ResponsiveCanvas on the canvas."); return; }
            var portrait = w < h;
            // Edit mode refuses to reparent inside a prefab instance (the drawer does that at
            // runtime), so the throwaway preview instance is unpacked first.
            if (PrefabUtility.IsPartOfPrefabInstance(inst))
                PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(inst), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var drawer = inst.GetComponentInChildren<MobileNavDrawer>(true);
            if (drawer) drawer.SetPortrait(portrait);
            canvas.Apply(new Vector2Int(w, h), new Rect(0, safeBottom, w, h - safeTop - safeBottom), true);
        }

        [MenuItem("ProDomino/Mobile/Dump Main Canvas Hierarchy")]
        public static void DumpHierarchy()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ProDomino/Shared/Prefabs/ProDomino_MainCanvas.prefab");
            var sb = new StringBuilder();
            // Optional dump_targets.txt in the output folder: one GameObject name per line, dumped deep.
            var targets = Path.Combine(OutDir, "dump_targets.txt");
            if (File.Exists(targets))
                foreach (var n in File.ReadAllLines(targets))
                {
                    if (string.IsNullOrWhiteSpace(n)) continue;
                    var t = PdUiKit.FindDeep(prefab.transform, n.Trim());
                    if (t) Walk(t, 0, 14, sb); else sb.AppendLine("NOT FOUND " + n);
                }
            else
                Walk(prefab.transform, 0, 6, sb);
            File.WriteAllText(Path.Combine(OutDir, "hierarchy.txt"), sb.ToString());
            Debug.Log("MOBILE_PROBE_HIERARCHY_DONE " + OutDir);
        }

        private static void Walk(Transform t, int depth, int maxDepth, StringBuilder sb)
        {
            var rt = t as RectTransform;
            sb.Append(new string(' ', depth * 2)).Append(t.name);
            if (!t.gameObject.activeSelf) sb.Append(" [off]");
            if (rt) sb.Append($"  a=({rt.anchorMin.x:0.##},{rt.anchorMin.y:0.##})-({rt.anchorMax.x:0.##},{rt.anchorMax.y:0.##}) pv=({rt.pivot.x:0.##},{rt.pivot.y:0.##}) pos={rt.anchoredPosition} size={rt.sizeDelta}");
            if (t.TryGetComponent<TMP_Text>(out var text)) sb.Append($" font={text.fontSize}{(text.enableAutoSizing ? "(auto " + text.fontSizeMin + "-" + text.fontSizeMax + ")" : "")} \"{Trim(text.text)}\"");
            if (t.TryGetComponent<UnityEngine.UI.GridLayoutGroup>(out var g))
                sb.Append($" [grid cell={g.cellSize} sp={g.spacing} {g.constraint}:{g.constraintCount} pad={g.padding.left},{g.padding.right},{g.padding.top},{g.padding.bottom}]");
            if (t.TryGetComponent<UnityEngine.UI.HorizontalOrVerticalLayoutGroup>(out var lg))
                sb.Append($" [{(lg is UnityEngine.UI.HorizontalLayoutGroup ? "H" : "V")} sp={lg.spacing} ctrl={(lg.childControlWidth ? "W" : "")}{(lg.childControlHeight ? "H" : "")} exp={(lg.childForceExpandWidth ? "W" : "")}{(lg.childForceExpandHeight ? "H" : "")} pad={lg.padding.left},{lg.padding.right},{lg.padding.top},{lg.padding.bottom}]");
            if (t.TryGetComponent<UnityEngine.UI.LayoutElement>(out var le))
                sb.Append($" [le min={le.minWidth},{le.minHeight} pref={le.preferredWidth},{le.preferredHeight} flex={le.flexibleWidth},{le.flexibleHeight}]");
            var comps = t.GetComponents<MonoBehaviour>();
            foreach (var c in comps) if (c) sb.Append(' ').Append(c.GetType().Name);
            sb.AppendLine();
            if (depth >= maxDepth) return;
            foreach (Transform c in t) Walk(c, depth + 1, maxDepth, sb);
        }

        private static string Trim(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\n", " ");
            return s.Length > 30 ? s.Substring(0, 30) + "…" : s;
        }
    }
}
