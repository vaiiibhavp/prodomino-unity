using System.IO;
using System.Text;
using ProDomino.Shared.Responsive;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static ProDomino.Dashboard.Editor.PdUiKit;

namespace ProDomino.Dashboard.Editor
{
    // Portrait layout for the Games grid's mode-select pop-up (GamesModal_Root under
    // GameModeSelectUI_NavPanel). Own menu item on purpose: it only touches GamesModal_Root, so it
    // never resets the hand-tuned portrait values on other screens. Units: Figma mobile points x 2.
    internal static partial class MobileLayoutBuilder
    {
        // Panel: the 740-unit content width plus 16 on each side, sized to the tallest option set
        // (title bar 140 + three 142 sections + Play 96 + gaps 3 x 28 + 32 bottom = 778, rounded up).
        // Concentrate swaps in the tile-count row instead of a hidden one, so it fits as well; the
        // scroll view still scrolls if a mode ever shows more rows.
        private const float GmPanelW = 772f, GmPanelH = 800f, GmInset = 32f, GmTitleBar = 140f;
        // Option buttons: desktop 227x56 is a 28 pt touch target; Figma mobile buttons are 44 pt.
        // Three per row in the 708-unit list with 20-unit gaps. Content inside scales 1.4x, which
        // keeps the hand-placed icon/label offsets from overlapping ("Single vs AI" is the widest).
        private const float GmOptionH = 88f, GmOptionGap = 20f, GmContentK = 1.4f;
        private const float GmLabelH = 40f, GmLabelGap = 14f, GmSectionGap = 28f, GmPlayH = 96f;

        [MenuItem("ProDomino/Mobile/Build Games Modal Portrait Layout")]
        public static void BuildGamesModalMenu()
        {
            resetThisBuild.Clear();
            var root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                BuildGamesModal(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
                Debug.Log("GAMES_MODAL_PORTRAIT_DONE");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void BuildGamesModal(Transform root)
        {
            var modal = Deep(Deep(root, "GameModeSelectUI_NavPanel"), "GamesModal_Root");
            var mid = new Vector2(0.5f, 0.5f);

            var panel = Need(modal, "ModalPanel");
            Portrait(panel).Rect(mid, mid, mid, Vector2.zero, new Vector2(GmPanelW, GmPanelH));

            // Title centred in the bar, clear of the close button on both sides.
            Portrait(Need(panel, "Title")).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -36f), new Vector2(-2f * 112f, 72f)).Font(44f);
            var close = Need(panel, "CloseButton");
            TopRight(close, 24f, 24f, 72f, 72f);
            Portrait(Need(close, "Icon")).Rect(mid, mid, mid, Vector2.zero, new Vector2(30f, 30f));

            var scroll = Need(panel, "Scroll View_SelectionUI");
            StretchIn(scroll, GmInset, GmInset, GmTitleBar, GmInset);

            var listW = GmPanelW - 2f * GmInset;
            var optionW = Mathf.Floor((listW - 2f * GmOptionGap) / 3f);
            var selection = Deep(scroll, "SelectionUI");
            Portrait(selection).Spacing(GmSectionGap);
            foreach (Transform section in selection)
            {
                if (section.name == "UIContainer_PlayGameBtn") GamesModalPlay(section);
                else if (section.name != "UIContainer_GameMode") GamesModalSection(section, optionW);
            }
        }

        // One "Choose ..." block: label on top, a row of option buttons along the bottom.
        private static void GamesModalSection(Transform section, float optionW)
        {
            Transform label = null, row = null;
            foreach (Transform c in section)
            {
                if (c.name.EndsWith("_TitleText")) label = c;
                else if (c.name.EndsWith("_ContainerBtns")) row = c;
            }
            if (!label || !row) return;

            KeepRectHeight(section, GmLabelH + GmLabelGap + GmOptionH);
            Portrait(label).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0f, GmLabelH)).Font(30f);
            Portrait(row).Rect(Vector2.zero, new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0f, GmOptionH)).Spacing(GmOptionGap);

            foreach (Transform button in row)
            {
                var brt = (RectTransform)button;
                Portrait(button).Rect(brt.anchorMin, brt.anchorMax, brt.pivot, brt.anchoredPosition, new Vector2(optionW, GmOptionH));
                foreach (Transform c in button)
                {
                    var rt = (RectTransform)c;
                    if (c.name == "Title_Text (TMP)" && c.TryGetComponent<TMP_Text>(out var text))
                    {
                        var p = Portrait(c).Font(Mathf.Round(text.fontSize * GmContentK));
                        // Labels stretched over the button and nudged right of the icon: move the nudge with the scale.
                        if (rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one)
                            p.Rect(rt.anchorMin, rt.anchorMax, rt.pivot, rt.anchoredPosition * GmContentK, rt.sizeDelta);
                    }
                    else if (c.name.StartsWith("Icon_Image") && rt.anchorMin == new Vector2(0.5f, 0.5f) && rt.anchorMax == rt.anchorMin)
                    {
                        Portrait(c).Rect(rt.anchorMin, rt.anchorMax, rt.pivot, rt.anchoredPosition * GmContentK, rt.sizeDelta * GmContentK);
                    }
                }
            }
        }

        private static void GamesModalPlay(Transform section)
        {
            KeepRectHeight(section, GmPlayH);
            var button = Deep(section, "PlayGameMode_CustomButton");
            Portrait(Need(button, "Title_Text (TMP)")).Font(36f);
        }

        // Children of SelectionUI are placed by its VerticalLayoutGroup (width and position), which
        // only reads their height: keep the rest of the rect as it is.
        private static void KeepRectHeight(Transform t, float h)
        {
            var rt = (RectTransform)t;
            Portrait(t).Rect(rt.anchorMin, rt.anchorMax, rt.pivot, rt.anchoredPosition, new Vector2(rt.sizeDelta.x, h));
        }

        [MenuItem("ProDomino/Mobile/Debug/Dump Games Modal Portrait Data")]
        public static void DumpGamesModal()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPath);
            var modal = Deep(Deep(prefab.transform, "GameModeSelectUI_NavPanel"), "GamesModal_Root");
            var sb = new StringBuilder();
            DumpRe(modal, 0, sb);
            File.WriteAllText(Path.Combine(MobileLayoutProbe.OutDir, "games_modal_dump.txt"), sb.ToString());
            Debug.Log("GAMES_MODAL_DUMP_DONE");
        }

        private static void DumpRe(Transform t, int depth, StringBuilder sb)
        {
            var rt = (RectTransform)t;
            sb.Append(new string(' ', depth * 2)).Append(t.name).Append(t.gameObject.activeSelf ? "" : " [off]");
            sb.Append($" a=({rt.anchorMin.x:0.##},{rt.anchorMin.y:0.##})-({rt.anchorMax.x:0.##},{rt.anchorMax.y:0.##}) pv=({rt.pivot.x:0.##},{rt.pivot.y:0.##}) pos={rt.anchoredPosition} size={rt.sizeDelta} scale={rt.localScale.x}");
            if (t.TryGetComponent<Image>(out var img)) sb.Append($" img={(img.sprite ? img.sprite.name : "none")} col={ColorUtility.ToHtmlStringRGBA(img.color)} en={img.enabled}");
            if (t.TryGetComponent<TMP_Text>(out var tx)) sb.Append($" font={tx.fontSize} auto={tx.enableAutoSizing} wrap={tx.textWrappingMode} ovf={tx.overflowMode} align={tx.alignment}");
            if (t.TryGetComponent<HorizontalOrVerticalLayoutGroup>(out var lg)) sb.Append($" LG sp={lg.spacing} pad={lg.padding.left},{lg.padding.right},{lg.padding.top},{lg.padding.bottom} ctrl={lg.childControlWidth}/{lg.childControlHeight} exp={lg.childForceExpandWidth}/{lg.childForceExpandHeight} al={lg.childAlignment}");
            if (t.TryGetComponent<LayoutElement>(out var le)) sb.Append($" LE pref={le.preferredWidth},{le.preferredHeight} min={le.minWidth},{le.minHeight} flex={le.flexibleWidth},{le.flexibleHeight} ign={le.ignoreLayout}");
            if (t.TryGetComponent<ContentSizeFitter>(out var csf)) sb.Append($" CSF {csf.horizontalFit}/{csf.verticalFit}");
            if (t.TryGetComponent<CanvasGroup>(out var cg)) sb.Append($" CG a={cg.alpha}");
            if (t.TryGetComponent<ResponsiveElement>(out var e))
            {
                var p = e.Portrait;
                sb.Append($"\n{new string(' ', depth * 2)}  >> RE parts={e.OverriddenParts} vis={e.Show} safe={e.SafeAreaEdges}");
                if ((e.OverriddenParts & ResponsiveElement.Parts.Rect) != 0) sb.Append($" P.rect a=({p.anchorMin.x:0.##},{p.anchorMin.y:0.##})-({p.anchorMax.x:0.##},{p.anchorMax.y:0.##}) pv=({p.pivot.x:0.##},{p.pivot.y:0.##}) pos={p.anchoredPosition} size={p.sizeDelta}");
                if ((e.OverriddenParts & ResponsiveElement.Parts.FontSize) != 0) sb.Append($" P.font={p.fontSize} ({p.fontSizeMin}-{p.fontSizeMax})");
                if ((e.OverriddenParts & ResponsiveElement.Parts.LayoutGroup) != 0) sb.Append($" P.sp={p.spacing}");
                if ((e.OverriddenParts & ResponsiveElement.Parts.LayoutElement) != 0) sb.Append($" P.le pref={p.preferredSize} min={p.minSize}");
                if ((e.OverriddenParts & ResponsiveElement.Parts.Scale) != 0) sb.Append($" P.scale={p.localScale.x}");
            }
            sb.AppendLine();
            if (t.name.EndsWith("_CustomButton") && depth > 6) { foreach (Transform c in t) if (c.name.Contains("Text") || c.name.StartsWith("Icon")) DumpRe(c, depth + 1, sb); return; }
            foreach (Transform c in t) DumpRe(c, depth + 1, sb);
        }
    }
}
