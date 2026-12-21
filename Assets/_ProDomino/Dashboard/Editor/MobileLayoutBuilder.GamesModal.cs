using System.IO;
using System.Linq;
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
        // Figma "Game Type Selection Popup" (Mobile Responsive UI, 402x874 pt frame). Units: pt x 2.
        // Panel 370x758 pt centred on the screen, dim over everything (header included). Inside, 16 pt
        // side padding: title centred 54 pt from the top, then one block per choice -- an 18 pt label
        // centred over full-width 338x40 pt option buttons stacked 8 pt apart -- and a 48 pt Play Now
        // button. Label 1 starts 88 pt from the top, Play Now ends 40 pt above the bottom.
        private const float GmPanelW = 740f, GmPanelH = 1516f, GmInset = 32f;
        private const float GmListTop = 176f, GmListBottom = 72f;
        private const float GmOptionH = 80f, GmOptionGap = 16f, GmLabelGap = 34f, GmBlockGap = 36f, GmPlayH = 96f;
        // Option labels 15 pt (desktop 20 px) and their hand-placed icons scale together.
        private const float GmContentK = 1.5f;
        private const string GmMainButton = "Assets/_ProDomino/_UI/Buttons/Main_Button_1.png";
        private const string GmHoverButton = "Assets/_ProDomino/_UI/Buttons/Main_Button_1_Hover.png";

        [MenuItem("ProDomino/Mobile/Build Games Modal Portrait Layout")]
        public static void BuildGamesModalMenu()
        {
            resetThisBuild.Clear();
            // Figma option buttons: flat rounded 8 pt, the selected one with a 1.5 pt gold outline. The
            // scene already uses those sprites (Frame 2121453697 + a gold overlay shown when selected);
            // the prefab still has the slanted desktop art, which is mapped to the same look here.
            var option = MakePanelSprite("PD_Mobile_GameOption", 64, 64, 16, Hex("#2C2C36"), Hex("#2C2C36"), Color.clear, 0f);
            // Selection / hover overlays sit above Bg_Image: outline only, so the gold edge shows on top.
            var optionOutline = MakePanelSprite("PD_Mobile_GameOption_Outline", 64, 64, 16, Color.clear, Color.clear, Hex("#FFC72C"), 3f);
            var pairs = new[]
            {
                new PortraitSpriteSwap.Pair { desktop = AssetDatabase.LoadAssetAtPath<Sprite>(GmMainButton), portrait = option },
                new PortraitSpriteSwap.Pair { desktop = AssetDatabase.LoadAssetAtPath<Sprite>(GmHoverButton), portrait = optionOutline },
            };
            foreach (var p in pairs)
                if (!p.desktop) throw new System.Exception("MOBILE: option button sprites not found.");

            var root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                BuildGamesModal(root.transform, pairs);
                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
                Debug.Log("GAMES_MODAL_PORTRAIT_DONE");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void BuildGamesModal(Transform root, PortraitSpriteSwap.Pair[] pairs)
        {
            var modal = Deep(Deep(root, "GameModeSelectUI_NavPanel"), "GamesModal_Root");
            var mid = new Vector2(0.5f, 0.5f);
            var panel = Need(modal, "ModalPanel");

            // Root: stretched over the whole canvas in portrait (the dim covers the header), panel fitted
            // into the safe area. KeepRect so landscape gets the authored rect back.
            KeepRect(modal);
            var cover = GetOrAdd<PortraitModalCover>(modal);
            cover.Setup((RectTransform)panel, new Vector2(GmPanelW, GmPanelH), 24f);
            cover.enabled = false;
            modal.GetComponent<ResponsiveElement>().PortraitOnlyBehaviours = new Behaviour[] { cover };

            Portrait(panel).Rect(mid, mid, mid, Vector2.zero, new Vector2(GmPanelW, GmPanelH));
            Portrait(Need(panel, "Title")).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -80f), new Vector2(-2f * 104f, 56f)).Font(48f);
            var close = Need(panel, "CloseButton");
            TopRight(close, 20f, 20f, 64f, 64f);
            Portrait(Need(close, "Icon")).Rect(mid, mid, mid, Vector2.zero, new Vector2(28f, 28f));

            // Option list: no box behind it in Figma (desktop keeps its translucent panel).
            var scroll = Need(panel, "Scroll View_SelectionUI");
            StretchIn(scroll, GmInset, GmInset, GmListTop, GmListBottom);
            var scrollBg = scroll.GetComponent<Image>();
            if (scrollBg) scroll.GetComponent<ResponsiveElement>().DesktopOnlyBehaviours = new Behaviour[] { scrollBg };

            // Blocks stacked top to bottom; each block is label + stacked buttons. Stacks size every
            // block to what is active, so the rows the game hides per mode (Competitive in Concentrate,
            // Solo outside it, Difficulty / Tiles) leave no holes.
            var selection = Deep(scroll, "SelectionUI");
            Stack(selection, GmBlockGap, selection.GetComponent<VerticalLayoutGroup>());
            foreach (Transform block in selection)
            {
                if (block.name == "UIContainer_PlayGameBtn") GamesModalPlay(block);
                else if (block.name != "UIContainer_GameMode") GamesModalBlock(block, pairs);
            }
        }

        private static void GamesModalBlock(Transform block, PortraitSpriteSwap.Pair[] pairs)
        {
            Transform label = null, row = null;
            foreach (Transform c in block)
            {
                if (c.name.EndsWith("_TitleText")) label = c;
                else if (c.name.EndsWith("_ContainerBtns")) row = c;
            }
            if (!label || !row) return;

            Stack(block, GmLabelGap, null);
            FillWidth(block);
            KeepRect(label).Font(36f);
            Stack(row, GmOptionGap, row.GetComponent<HorizontalLayoutGroup>());
            FillWidth(row);

            foreach (Transform button in row)
            {
                KeepRect(button);
                GetOrAdd<LayoutElement>(button);
                Portrait(button).LayoutElement(new Vector2(-1f, GmOptionH), new Vector2(-1f, GmOptionH)).Flexible(new Vector2(1f, -1f));

                // The button's own Image plus Bg_Image and the selection / hover overlay images.
                var images = button.GetComponentsInChildren<Image>(true)
                    .Where(i => !i.name.StartsWith("Icon_Image") && i.sprite && pairs.Any(p => p.desktop == i.sprite)).ToArray();
                if (images.Length > 0)
                {
                    var swap = GetOrAdd<PortraitSpriteSwap>(button);
                    swap.Setup(images, pairs, Image.Type.Sliced);
                    swap.enabled = false;
                    button.GetComponent<ResponsiveElement>().PortraitOnlyBehaviours = new Behaviour[] { swap };
                }
                else
                {
                    // Nothing to swap (already the mobile art): drop a swap left by an earlier build.
                    var stale = button.GetComponent<PortraitSpriteSwap>();
                    if (stale) Object.DestroyImmediate(stale, true);
                    button.GetComponent<ResponsiveElement>().PortraitOnlyBehaviours = System.Array.Empty<Behaviour>();
                }

                foreach (Transform c in button)
                {
                    var rt = (RectTransform)c;
                    if (c.name == "Title_Text (TMP)" && c.TryGetComponent<TMP_Text>(out var text))
                    {
                        var p = Portrait(c).Font(Mathf.Round(text.fontSize * GmContentK));
                        // Label stretched over the button and nudged right of the icon: the nudge scales too.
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

        private static void GamesModalPlay(Transform block)
        {
            KeepRect(block);
            GetOrAdd<LayoutElement>(block);
            Portrait(block).LayoutElement(new Vector2(-1f, GmPlayH), new Vector2(-1f, GmPlayH)).Flexible(new Vector2(1f, -1f));
            var button = Deep(block, "PlayGameMode_CustomButton");
            Portrait(Need(button, "Title_Text (TMP)")).Font(32f);
        }

        // Portrait-only PortraitVerticalStack in place of the desktop layout group (if any).
        private static void Stack(Transform t, float spacing, Behaviour desktopGroup)
        {
            var stack = GetOrAdd<PortraitVerticalStack>(t);
            var so = new SerializedObject(stack);
            so.FindProperty("spacing").floatValue = spacing;
            so.ApplyModifiedPropertiesWithoutUndo();
            stack.enabled = false;
            KeepRect(t);
            var re = t.GetComponent<ResponsiveElement>();
            re.PortraitOnlyBehaviours = new Behaviour[] { stack };
            re.DesktopOnlyBehaviours = desktopGroup ? new Behaviour[] { desktopGroup } : System.Array.Empty<Behaviour>();
        }

        // Full width inside a parent stack (stacks give other children their preferred width).
        private static void FillWidth(Transform t)
        {
            GetOrAdd<LayoutElement>(t);
            Portrait(t).Flexible(new Vector2(1f, -1f));
        }

        // Portrait rect = the authored one. Stacks move these elements in portrait; listing the rect
        // makes the ResponsiveElement put the desktop values back in landscape.
        private static P KeepRect(Transform t)
        {
            var rt = (RectTransform)t;
            return Portrait(t).Rect(rt.anchorMin, rt.anchorMax, rt.pivot, rt.anchoredPosition, rt.sizeDelta);
        }

        [MenuItem("ProDomino/Mobile/Debug/Dump Games Modal Portrait Data")]
        public static void DumpGamesModal()
        {
            DumpGamesModalFrom(AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPath), "games_modal_dump.txt");
        }

        // Same dump for the open scene's canvas instance (scene overrides included; works in Play mode).
        [MenuItem("ProDomino/Mobile/Debug/Dump Games Modal (Open Scene)")]
        public static void DumpGamesModalScene()
        {
            GameObject canvas = null;
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name == "ProDomino_MainCanvas") canvas = go;
            if (!canvas) { Debug.LogWarning("GAMES_MODAL_DUMP: no ProDomino_MainCanvas in the open scene"); return; }
            DumpGamesModalFrom(canvas, "games_modal_dump_scene.txt");
        }

        private static void DumpGamesModalFrom(GameObject prefab, string file)
        {
            var modal = Deep(Deep(prefab.transform, "GameModeSelectUI_NavPanel"), "GamesModal_Root");
            var sb = new StringBuilder();
            for (var a = modal; a; a = a.parent)
            {
                var rt = (RectTransform)a;
                sb.Append($"ANCESTOR {a.name} sib={a.GetSiblingIndex()}/{(a.parent ? a.parent.childCount : 0)} a=({rt.anchorMin})-({rt.anchorMax}) size={rt.sizeDelta} pos={rt.anchoredPosition}");
                if (a.TryGetComponent<Canvas>(out var cv)) sb.Append($" CANVAS override={cv.overrideSorting} order={cv.sortingOrder}");
                sb.AppendLine();
            }
            foreach (Transform c in prefab.transform)
            {
                sb.Append($"ROOTCHILD {c.GetSiblingIndex()} {c.name}{(c.gameObject.activeSelf ? "" : " [off]")}");
                foreach (var cv in c.GetComponentsInChildren<Canvas>(true)) sb.Append($" [{cv.name} override={cv.overrideSorting} order={cv.sortingOrder}]");
                sb.AppendLine();
            }
            DumpRe(modal, 0, sb);
            File.WriteAllText(Path.Combine(MobileLayoutProbe.OutDir, file), sb.ToString());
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
            if (t.TryGetComponent<CustomButtonUI>(out var cb))
                foreach (var st in cb.imageStates)
                    if (st != null) sb.Append($" STATE[{(st.image ? st.image.name : "null")} sel={(st.selectedStateAsset ? st.selectedStateAsset.name : "-")} des={(st.deselectedStateAsset ? st.deselectedStateAsset.name : "-")} hov={(st.hoverStateAsset ? st.hoverStateAsset.name : "-")}]");
            if (t.TryGetComponent<PortraitSpriteSwap>(out var sw)) sb.Append($" SWAP en={sw.enabled}");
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
            if (t.name.EndsWith("_CustomButton") && depth > 6) { foreach (Transform c in t) DumpRe(c, depth + 1, sb); return; }
            foreach (Transform c in t) DumpRe(c, depth + 1, sb);
        }
    }
}
