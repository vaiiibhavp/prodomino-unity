using System;
using System.IO;
using System.Linq;
using ProDomino.Shared.Responsive;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static ProDomino.Dashboard.Editor.PdUiKit;

namespace ProDomino.Dashboard.Editor
{
    // Mobile (portrait) layout for the main canvas, from the Figma page "Mobile Responsive UI".
    // Nothing here changes the desktop layout: every element gets a ResponsiveElement that holds its
    // portrait values only, and the prefab is saved in its desktop state. Portrait units are canvas
    // units at the 804x1748 portrait reference, i.e. Figma mobile points x 2.
    // Safe to run again: it overwrites its own settings.
    internal static partial class MobileLayoutBuilder
    {
        private const string CanvasPath = "Assets/_ProDomino/Shared/Prefabs/ProDomino_MainCanvas.prefab";
        private const string LogoPath = "Assets/_ProDomino/_UI/Client_Resources/Prodomino_Small_Logo.png";

        // Header row (Figma: 40 pt chips, 16 pt page margin, right below the status bar).
        private const float HeaderTop = 8f, ChipSize = 80f, HeaderHeight = HeaderTop + ChipSize + 8f;
        private const float PageMargin = 32f, SectionGap = 32f;
        private const float DrawerWidth = 460f;

        [MenuItem("ProDomino/Mobile/Build Mobile Layout (Main Canvas)")]
        public static void Build()
        {
            var menuSprite = MakeMenuIcon();
            var markSprite = MakeLogoMark();
            var chip = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_ProDomino/Dashboard/Generated/Rounded_Chip_R10.png");

            resetThisBuild.Clear();
            var root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                GetOrAdd<ResponsiveCanvas>(root.transform);

                var drawer = BuildDrawer(root.transform);
                var menuButton = BuildHeader(root.transform, chip, menuSprite, markSprite);
                var so = new SerializedObject(drawer);
                so.FindProperty("openButton").objectReferenceValue = menuButton;
                so.ApplyModifiedPropertiesWithoutUndo();

                BuildMiddleScreen(root.transform);
                BuildDashboard(root.transform);
                BuildScreens(root.transform);

                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
                Debug.Log("MOBILE_BUILD_DONE");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ------------------------------------------------------------------ header
        private static Button BuildHeader(Transform root, Sprite chip, Sprite menuSprite, Sprite markSprite)
        {
            var ucc = Deep(root, "UserControlCenter");
            Portrait(ucc).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, HeaderHeight))
                .Safe(ResponsiveElement.SafeEdges.Top);

            // Logo: the desktop word mark is replaced by the "M" mark (cropped from the same art).
            var logo = Need(ucc, "NavegationPanel_Logo");
            TopLeft(logo, PageMargin, HeaderTop + 16f, 56f, 48f);
            var logoElement = GetOrAdd<ResponsiveElement>(logo);
            logoElement.DesktopOnlyBehaviours = new Behaviour[] { logo.GetComponent<Image>() };
            var mark = GetOrCreate(logo, "Logo_Mark", () => NewUi("Logo_Mark", logo));
            Stretch((RectTransform)mark);
            var markImage = GetOrAdd<Image>(mark);
            markImage.sprite = markSprite;
            markImage.preserveAspect = true;
            Portrait(mark).Show(ResponsiveElement.Visibility.PortraitOnly);

            // Menu (hamburger) button that opens the navigation drawer.
            var menu = GetOrCreate(ucc, "Mobile_MenuButton", () => NewUi("Mobile_MenuButton", ucc));
            menu.SetSiblingIndex(logo.GetSiblingIndex() + 1);
            var menuRt = (RectTransform)menu;
            menuRt.anchorMin = menuRt.anchorMax = menuRt.pivot = new Vector2(0, 1);
            menuRt.anchoredPosition = new Vector2(104f, -HeaderTop);
            menuRt.sizeDelta = new Vector2(ChipSize, ChipSize);
            var menuBg = GetOrAdd<Image>(menu);
            menuBg.sprite = chip; menuBg.type = Image.Type.Sliced; menuBg.color = Color.white;
            var button = GetOrAdd<Button>(menu);
            button.targetGraphic = menuBg;
            var icon = GetOrCreate(menu, "Icon", () => NewUi("Icon", menu));
            var iconRt = (RectTransform)icon;
            iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = Vector2.zero; iconRt.sizeDelta = new Vector2(44f, 44f);
            var iconImage = GetOrAdd<Image>(icon);
            iconImage.sprite = menuSprite; iconImage.raycastTarget = false;
            Portrait(menu).Show(ResponsiveElement.Visibility.PortraitOnly);

            // Class chip (best rank) next to the menu button.
            var rank = Need(ucc, "PlayerBestRank_Scalable");
            TopLeft(rank, 222f, HeaderTop, 222f, ChipSize);
            CenterLeft(Need(rank, "PlayerBestRank_IconImage"), 14f, 40f, 40f);
            TopLeftIn(Need(rank, "PlayerBestRank_RankText (TMP)"), 64f, 14f, 140f, 28f).Font(24f);
            TopLeftIn(Need(rank, "PlayerBestRank_ModeText"), 64f, 44f, 140f, 22f).Font(16f);

            // Right group: tokens, bell, profile (Figma right margin 16 pt, 4-8 pt gaps).
            var tokens = Need(ucc, "Tokens_Chip");
            Portrait(tokens).Rect(Vector2.one, Vector2.one, Vector2.one, new Vector2(-216f, -HeaderTop), new Vector2(((RectTransform)tokens).sizeDelta.x, ChipSize));
            TopRight(Need(ucc, "Bell_Chip"), 128f, HeaderTop, ChipSize, ChipSize);
            TopRight(Need(ucc, "Notifications_Scalable"), 160f, HeaderTop + 32f, 32f, 32f);

            var options = Need(ucc, "Options_Scalable");
            TopRight(options, PageMargin, HeaderTop, ChipSize, ChipSize);
            var logged = Deep(options, "Logged_Interface");
            var avatar = Need(logged, "OpenProfile_ScalableButton");
            Portrait(avatar).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            Portrait(Need(logged, "AlertIcon")).Rect(new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-10f, -10f), new Vector2(20f, 20f));
            Portrait(Need(logged, "Scalabe_Player_Label")).Show(ResponsiveElement.Visibility.DesktopOnly, true);
            Portrait(Need(logged, "Profile_Arrow")).Show(ResponsiveElement.Visibility.DesktopOnly, true);
            // Logged out: the "Log In" button sits where the right group is (Figma 89x40 pt).
            var notLogged = Deep(options, "NotLogged_Interface");
            Portrait(notLogged).Rect(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(178f, ChipSize));
            // The profile menu drops down under the avatar, aligned to the screen edge.
            var optionsMenu = Deep(options, "Options_Container");
            var om = (RectTransform)optionsMenu;
            Portrait(optionsMenu).Rect(om.anchorMin, om.anchorMax, om.pivot, new Vector2(0f, -8f), new Vector2(460f, om.sizeDelta.y));

            // Not in the Figma mobile header.
            Portrait(Need(ucc, "Nationality_Scalable")).Show(ResponsiveElement.Visibility.DesktopOnly, true);
            Portrait(Need(ucc, "MonthlySubscription_Button")).Show(ResponsiveElement.Visibility.DesktopOnly, true);

            return button;
        }

        // ------------------------------------------------------------------ drawer
        private static MobileNavDrawer BuildDrawer(Transform root)
        {
            var background = Need(root, "Background");
            var middle = Need(root, "MiddleScreen_Scalable");

            var drawerT = GetOrCreate(root, "Mobile_NavDrawer", () => NewUi("Mobile_NavDrawer", root));
            drawerT.SetSiblingIndex(middle.GetSiblingIndex() + 1);
            Stretch((RectTransform)drawerT);

            var scrim = GetOrCreate(drawerT, "Scrim", () => NewUi("Scrim", drawerT));
            scrim.SetSiblingIndex(0);
            Stretch((RectTransform)scrim);
            var scrimImage = GetOrAdd<Image>(scrim);
            scrimImage.color = new Color(0.004f, 0.004f, 0.047f, 0.72f);
            var scrimButton = GetOrAdd<Button>(scrim);
            scrimButton.transition = Selectable.Transition.None;
            GetOrAdd<CanvasGroup>(scrim);
            scrim.gameObject.SetActive(false);

            var panel = GetOrCreate(drawerT, "Panel", () => NewUi("Panel", drawerT));
            panel.SetSiblingIndex(1);
            var prt = (RectTransform)panel;
            prt.anchorMin = new Vector2(0, 0); prt.anchorMax = new Vector2(0, 1); prt.pivot = new Vector2(0, 0.5f);
            prt.sizeDelta = new Vector2(DrawerWidth, 0f); prt.anchoredPosition = new Vector2(-DrawerWidth, 0f);
            var panelImage = GetOrAdd<Image>(panel);
            panelImage.sprite = null;
            panelImage.color = Hex("#010818");
            var edge = GetOrCreate(panel, "Edge", () => NewUi("Edge", panel));
            var ert = (RectTransform)edge;
            ert.anchorMin = new Vector2(1, 0); ert.anchorMax = new Vector2(1, 1); ert.pivot = new Vector2(1, 0.5f);
            ert.sizeDelta = new Vector2(2f, 0f); ert.anchoredPosition = Vector2.zero;
            GetOrAdd<Image>(edge).color = Hex("#1E2538");
            var pg = GetOrAdd<CanvasGroup>(panel);
            pg.blocksRaycasts = false; pg.interactable = false;

            var items = GetOrCreate(panel, "Items", () => NewUi("Items", panel));
            Stretch((RectTransform)items);
            Portrait(items).Rect(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero)
                .Safe(ResponsiveElement.SafeEdges.Top | ResponsiveElement.SafeEdges.Bottom);

            // Moved into Items in portrait; rects below are relative to Items.
            var nav = Need(background, "NavegationPanelController");
            Portrait(nav).Rect(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, 104f), new Vector2(0f, -272f));
            var navGroup = Need(nav, "NavegationPanel_LayoutGroup");
            Portrait(navGroup).Rect(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-80f, 0f));
            // Settings / Help follow the navigation list (it ends ~800 units below the top).
            var lower = Need(background, "LowerScreen");
            Portrait(lower).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -824f), new Vector2(-80f, 176f));
            StretchIn(Need(lower, "Divider_Image"), 0f, 0f, 0f, 175f);
            StretchIn(Need(lower, "Options"), 0f, 0f, 16f, 0f);

            // Desktop-only frame and sidebar decoration; the drawer panel replaces them.
            Portrait(Need(background, "Main_Menu_Base")).Show(ResponsiveElement.Visibility.DesktopOnly, true);
            Portrait(Need(background, "Sidebar_Panel")).Show(ResponsiveElement.Visibility.DesktopOnly, true);
            Portrait(Need(background, "Sidebar_GlowTop")).Show(ResponsiveElement.Visibility.DesktopOnly, true);

            var drawer = GetOrAdd<MobileNavDrawer>(drawerT);
            var so = new SerializedObject(drawer);
            so.FindProperty("panel").objectReferenceValue = prt;
            so.FindProperty("itemsRoot").objectReferenceValue = (RectTransform)items;
            so.FindProperty("scrim").objectReferenceValue = scrimButton;
            var moved = so.FindProperty("movedItems");
            moved.arraySize = 2;
            moved.GetArrayElementAtIndex(0).objectReferenceValue = (RectTransform)nav;
            moved.GetArrayElementAtIndex(1).objectReferenceValue = (RectTransform)lower;
            so.ApplyModifiedPropertiesWithoutUndo();
            return drawer;
        }

        // ------------------------------------------------------------------ content area
        private static void BuildMiddleScreen(Transform root)
        {
            // Full width under the header, 16 pt page margins, above the home indicator.
            var middle = Need(root, "MiddleScreen_Scalable");
            Portrait(middle).Rect(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -(HeaderHeight + 24f) / 2f), new Vector2(-2f * PageMargin, -(HeaderHeight + 24f)))
                .Safe(ResponsiveElement.SafeEdges.Top | ResponsiveElement.SafeEdges.Bottom);
        }

        // ------------------------------------------------------------------ dashboard
        private static void BuildDashboard(Transform root)
        {
            var dash = Deep(root, "Dashboard_Content");
            Portrait(dash).Rect(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var content = Need(Need(dash, "Viewport"), "Content");

            // Challenge banner, 370x180 pt.
            var banner = Need(content, "ChallengeBanner");
            Row(banner, 0f, 360f);
            var icon = Need(banner, "Icon");
            Portrait(icon).Rect(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8f, 24f), new Vector2(300f, 220f));
            var column = Need(banner, "ContentColumn");
            TopLeftIn(column, 24f, 24f, 440f, 320f);
            var textBlock = Need(column, "TextBlock");
            TopLeftIn(textBlock, 0f, 0f, 420f, 160f);
            TopLeftIn(Need(textBlock, "Title"), 0f, 0f, 420f, 96f).Font(36f);
            TopLeftIn(Need(textBlock, "Subtitle"), 0f, 100f, 360f, 56f).Font(22f);
            var progress = Need(column, "ProgressRow");
            TopLeftIn(progress, 0f, 178f, 440f, 44f);
            var progressBlock = Need(progress, "ProgressBlock");
            TopLeftIn(progressBlock, 0f, 0f, 340f, 44f);
            TopLeftIn(Need(progressBlock, "ProgressTrack"), 0f, 26f, 340f, 12f);
            TopLeftIn(Need(progress, "RewardChip"), 352f, 2f, 80f, 40f);
            TopLeftIn(Need(column, "PlayWinButton"), 0f, 252f, 166f, 60f);

            // Stat cards: 170x94 pt, scroll sideways.
            var stats = Need(content, "StatPillsRow");
            const float statsTop = 360f + SectionGap, statsHeight = 188f, pillWidth = 340f, pillGap = 16f;
            Row(stats, statsTop, statsHeight);
            var track = stats.Find("PillsTrack");
            if (!track)
            {
                track = NewUi("PillsTrack", stats);
                Stretch((RectTransform)track);
                foreach (var pill in stats.Cast<Transform>().Where(t => t != track).ToArray())
                    pill.SetParent(track, false);
            }
            var pills = new[] { "StatPill_GamesPlayedToday", "StatPill_UserPlayingNow", "StatPill_ActivePlayer" };
            Portrait(track).Rect(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero,
                new Vector2(pills.Length * pillWidth + (pills.Length - 1) * pillGap, 0f));
            for (int i = 0; i < pills.Length; i++)
            {
                var pill = Need(track, pills[i]);
                Portrait(pill).Rect(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(i * (pillWidth + pillGap), 0f), new Vector2(pillWidth, 0f));
                var title = pill.Cast<Transform>().FirstOrDefault(c => c.name == "Title");
                if (title) Portrait(title).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -28f), new Vector2(-48f, 32f)).Font(24f);
                var avatars = pill.Find("AvatarPill");
                if (avatars)
                {
                    TopLeftIn(avatars, 24f, 92f, 143f, 44f);
                }
            }
            var mask = GetOrAdd<RectMask2D>(stats);
            var scroll = stats.GetComponent<NestedScrollRect>();
            if (!scroll) scroll = stats.gameObject.AddComponent<NestedScrollRect>();
            scroll.content = (RectTransform)track;
            scroll.viewport = (RectTransform)stats;
            scroll.horizontal = true; scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.inertia = true;
            scroll.enabled = false;
            mask.enabled = false;
            var statsElement = GetOrAdd<ResponsiveElement>(stats);
            statsElement.PortraitOnlyBehaviours = new Behaviour[] { scroll, mask };

            // Quick matches: three full-width 370x130 pt cards.
            var quick = Need(content, "QuickMatchSection");
            const float cardH = 260f, cardGap = 16f, headerBlock = 62f;
            float quickTop = statsTop + statsHeight + SectionGap;
            float quickHeight = headerBlock + 3 * cardH + 2 * cardGap;
            Row(quick, quickTop, quickHeight);
            SectionHeader(Need(quick, "SectionHeader"));
            var quickCards = Need(quick, "CardsRow");
            Row(quickCards, headerBlock, quickHeight - headerBlock);
            var left = Need(quickCards, "LeftColumn");
            Portrait(left).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0f, 2 * cardH + cardGap));
            Row(Need(left, "AI_Card"), 0f, cardH);
            Row(Need(left, "RandomPlayers_Card"), cardH + cardGap, cardH);
            QuickCardText(Need(left, "AI_Card"), 72f);
            QuickCardText(Need(left, "RandomPlayers_Card"), 52f);
            var competitive = Need(quickCards, "Competitive_Card");
            Portrait(competitive).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -2 * (cardH + cardGap)), new Vector2(0f, cardH));
            Portrait(Need(competitive, "Trophy")).Rect(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16f, 0f), new Vector2(240f, 216f));
            Portrait(Need(competitive, "Sunburst")).Rect(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-136f, 0f), new Vector2(560f, 560f));
            QuickCardText(competitive, 52f);

            // Play games: one full-width 370x130 pt card per game.
            var games = Need(content, "PlayGamesSection");
            var gameCards = Need(games, "CardsRow");
            var cards = gameCards.Cast<Transform>().Where(t => t.name.EndsWith("_Card")).ToArray();
            float gamesTop = quickTop + quickHeight + SectionGap;
            float gamesHeight = headerBlock + cards.Length * cardH + (cards.Length - 1) * cardGap;
            Row(games, gamesTop, gamesHeight);
            SectionHeader(Need(games, "SectionHeader"));
            Row(gameCards, headerBlock, gamesHeight - headerBlock);
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                Portrait(c).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -i * (cardH + cardGap)), new Vector2(0f, cardH));
                Portrait(Need(c, "Illustration")).Rect(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16f, 0f), new Vector2(240f, 240f));
                Portrait(Need(c, "Aura")).Rect(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-136f, 0f), new Vector2(480f, 480f));
                var title = c.Find("Title");
                if (title) TopLeftIn(title, 32f, 24f, 440f, 72f).Font(56f);
                TopLeftIn(Need(c, "PlayButton"), 32f, cardH - 28f - 64f, 150f, 64f);
            }

            var crt = (RectTransform)content;
            Portrait(content).Rect(crt.anchorMin, crt.anchorMax, crt.pivot, crt.anchoredPosition, new Vector2(crt.sizeDelta.x, gamesTop + gamesHeight + SectionGap));
        }

        private static void SectionHeader(Transform header)
        {
            Portrait(header).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0f, 44f));
            var title = header.Find("Title");
            if (title) Portrait(title).Font(32f);
        }

        private static void QuickCardText(Transform card, float titleSize)
        {
            var title = card.Find("Title");
            var subtitle = card.Find("Subtitle");
            if (title) TopLeftIn(title, 32f, 32f, 480f, titleSize + 12f).Font(titleSize);
            if (subtitle) TopLeftIn(subtitle, 32f, 32f + titleSize + 8f, 440f, 40f).Font(30f);
        }

        internal static Transform Deep(Transform root, string name) =>
            FindDeep(root, name) ?? throw new Exception($"MOBILE: '{name}' not found under '{root.name}'.");

        // Further screens are added in MobileLayoutBuilder.Screens.cs.
        static partial void BuildScreensPartial(Transform root);
        private static void BuildScreens(Transform root) => BuildScreensPartial(root);

        // ------------------------------------------------------------------ portrait helpers
        internal sealed class P
        {
            private readonly ResponsiveElement e;
            public P(ResponsiveElement element) { e = element; }

            private ResponsiveElement.Snapshot Snap => e.Portrait;

            public P Rect(Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
            {
                var s = Snap;
                s.anchorMin = aMin; s.anchorMax = aMax; s.pivot = pivot; s.anchoredPosition = pos; s.sizeDelta = size;
                e.Portrait = s;
                e.OverriddenParts |= ResponsiveElement.Parts.Rect;
                return this;
            }

            public P Font(float size)
            {
                var s = Snap;
                s.fontSize = size; s.fontSizeMax = size;
                if (s.fontSizeMin > size) s.fontSizeMin = size * 0.6f;
                e.Portrait = s;
                e.OverriddenParts |= ResponsiveElement.Parts.FontSize;
                return this;
            }

            public P LayoutElement(Vector2 preferred, Vector2 min)
            {
                var s = Snap;
                s.preferredSize = preferred; s.minSize = min;
                e.Portrait = s;
                e.OverriddenParts |= ResponsiveElement.Parts.LayoutElement;
                return this;
            }

            public P Flexible(Vector2 flexible)
            {
                var s = Snap;
                s.flexibleSize = flexible;
                e.Portrait = s;
                e.OverriddenParts |= ResponsiveElement.Parts.LayoutElement;
                return this;
            }

            public P Scale(float k)
            {
                var s = Snap;
                s.localScale = new Vector3(k, k, 1f);
                e.Portrait = s;
                e.OverriddenParts |= ResponsiveElement.Parts.Scale;
                return this;
            }

            public P Spacing(float spacing, RectOffset padding = null)
            {
                var s = Snap;
                s.spacing = spacing;
                if (padding != null) s.padding = padding;
                e.Portrait = s;
                e.OverriddenParts |= ResponsiveElement.Parts.LayoutGroup;
                return this;
            }

            public P Grid(Vector2 cell, Vector2 spacing, int columns)
            {
                var s = Snap;
                s.cellSize = cell; s.gridSpacing = spacing; s.constraintCount = columns;
                e.Portrait = s;
                e.OverriddenParts |= ResponsiveElement.Parts.Grid;
                return this;
            }

            public P Safe(ResponsiveElement.SafeEdges edges) { e.SafeAreaEdges = edges; return this; }

            public P Show(ResponsiveElement.Visibility v, bool canvasGroup = false)
            {
                e.Show = v;
                e.HideWithCanvasGroup = canvasGroup;
                return this;
            }
        }

        // Fresh settings on every build: the element is reset so earlier runs leave nothing behind.
        private static readonly System.Collections.Generic.HashSet<int> resetThisBuild = new();

        internal static P Portrait(Transform t)
        {
            var e = GetOrAdd<ResponsiveElement>(t);
            if (resetThisBuild.Add(e.GetInstanceID()))
            {
                e.OverriddenParts = ResponsiveElement.Parts.None;
                e.Portrait = e.CaptureCurrent();
                e.SafeAreaEdges = ResponsiveElement.SafeEdges.None;
                e.Show = ResponsiveElement.Visibility.Always;
                e.HideWithCanvasGroup = false;
            }
            return new P(e);
        }

        internal static P Row(Transform t, float top, float height) =>
            Portrait(t).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -top), new Vector2(0f, height));

        internal static P TopLeftIn(Transform t, float x, float y, float w, float h) =>
            Portrait(t).Rect(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));

        internal static P TopLeft(Transform t, float x, float y, float w, float h) => TopLeftIn(t, x, y, w, h);

        internal static P TopRight(Transform t, float fromRight, float y, float w, float h) =>
            Portrait(t).Rect(Vector2.one, Vector2.one, Vector2.one, new Vector2(-fromRight, -y), new Vector2(w, h));

        internal static P CenterLeft(Transform t, float x, float w, float h) =>
            Portrait(t).Rect(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, 0f), new Vector2(w, h));

        internal static P StretchIn(Transform t, float left, float right, float top, float bottom) =>
            Portrait(t).Rect(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2((left - right) / 2f, (bottom - top) / 2f), new Vector2(-(left + right), -(top + bottom)));

        internal static Transform NewUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // ------------------------------------------------------------------ sprites
        private static Sprite MakeMenuIcon()
        {
            const int size = 48;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = 0f;
                foreach (var cy in new[] { 12f, 24f, 36f })
                {
                    // Rounded bar 34x5 centred at (24, cy).
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - 24f) - 14.5f, 0f);
                    float dy = Mathf.Abs(y + 0.5f - cy);
                    a = Mathf.Max(a, Mathf.Clamp01(2.5f - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f));
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            return SaveSprite($"{GeneratedDir}/Mobile_MenuIcon.png", tex);
        }

        // The "M" mark is the left part of the word-mark logo, up to the first empty column.
        private static Sprite MakeLogoMark()
        {
            var src = new Texture2D(2, 2);
            src.LoadImage(File.ReadAllBytes(LogoPath));
            int w = src.width, h = src.height;
            int start = -1, end = w;
            for (int x = 0; x < w; x++)
            {
                bool any = false;
                for (int y = 0; y < h && !any; y++) any = src.GetPixel(x, y).a > 0.05f;
                if (any && start < 0) start = x;
                if (!any && start >= 0) { end = x; break; }
            }
            if (start < 0) start = 0;
            var tex = new Texture2D(end - start, h, TextureFormat.RGBA32, false);
            tex.SetPixels(src.GetPixels(start, 0, end - start, h));
            UnityEngine.Object.DestroyImmediate(src);
            return SaveSprite($"{GeneratedDir}/Mobile_LogoMark.png", tex);
        }
    }
}
