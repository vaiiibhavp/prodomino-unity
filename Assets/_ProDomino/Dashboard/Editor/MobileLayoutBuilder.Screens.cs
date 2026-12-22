using System.Linq;
using ProDomino.Shared.Responsive;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static ProDomino.Dashboard.Editor.PdUiKit;

namespace ProDomino.Dashboard.Editor
{
    // Portrait layouts for the screens under InnerScreen, one method per Figma section.
    // Content width in portrait is 740 units (402 pt frame - 2 x 16 pt margins, x 2).
    internal static partial class MobileLayoutBuilder
    {
        private const float ContentWidth = 740f;

        static partial void BuildScreensPartial(Transform root)
        {
            BuildGames(root);
            BuildShop(root);
            BuildReview(root);
            BuildLeaderboard(root);
            BuildAchievements(root);
            BuildFriends(root);
            BuildAuth(root);
            BuildClub(root);
            BuildProfile(root);
            BuildCustomization(root);
            BuildPopups(root);
        }

        // ------------------------------------------------------------------ Games (Figma "Games")
        private static void BuildGames(Transform root)
        {
            var panel = Deep(root, "GameModeSelectUI_NavPanel");
            var grid = Deep(panel, "CardsGrid");
            var g = grid.GetComponent<GridLayoutGroup>();
            // One card per row, 350x198 pt; ResponsiveGridColumns stretches the width.
            Portrait(grid).Grid(new Vector2(ContentWidth, 396f), new Vector2(0f, 24f), 1);
            foreach (Transform card in grid)
            {
                var art = card.Find("Illustration") ?? card.Find("Icon");
                if (art) Portrait(art).Rect(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24f, 0f), new Vector2(300f, 300f));
                var aura = card.Find("Aura");
                if (aura) Portrait(aura).Rect(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-170f, 0f), new Vector2(720f, 720f));
                var title = card.Find("Title");
                if (title) TopLeftIn(title, 32f, 40f, 520f, 84f).Font(64f);
                var soon = card.Find("ComingSoonLabel");
                if (soon) TopLeftIn(soon, 32f, 128f, 360f, 40f).Font(28f);
                var play = card.Find("PlayButton");
                if (play)
                {
                    Portrait(play).Rect(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(32f, 48f), new Vector2(184f, 72f));
                    var label = play.Find("Label");
                    if (label) Portrait(label).Font(32f);
                }
            }

            // Game set-up pop-up (mode, players, difficulty): full content width.
            var modal = Deep(panel, "ModalPanel");
            var m = (RectTransform)modal;
            Portrait(modal).Rect(m.anchorMin, m.anchorMax, m.pivot, Vector2.zero, new Vector2(ContentWidth + 32f, 1240f));
            Portrait(Need(modal, "Title")).Font(48f);
            TopRight(Need(modal, "CloseButton"), 24f, 24f, 72f, 72f);
            var scroll = Need(modal, "Scroll View_SelectionUI");
            StretchIn(scroll, 32f, 32f, 180f, 40f);
            ScaleFonts(scroll, 1.5f);
        }

        // ------------------------------------------------------------------ Shop (Figma "Shop/ Tiles")
        private static void BuildShop(Transform root)
        {
            var panel = Deep(root, "ShopUI_NavPanel");
            var main = Need(panel, "MainContent");
            StretchIn(main, 24f, 24f, 24f, 16f);

            var header = Need(main, "Header_Section");
            Portrait(header).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, new Vector2(0f, 56f));
            CenterLeft(Need(header, "ShopIcon"), 0f, 40f, 40f);
            CenterLeft(Need(header, "TitleText"), 52f, 300f, 48f).Font(34f);
            // Tokens are already in the mobile header.
            Portrait(Need(header, "Currency_Badge")).Show(ResponsiveElement.Visibility.DesktopOnly, true);

            // Category tabs: one row that scrolls sideways.
            var tabRow = Need(main, "Tab_Row");
            Row(tabRow, 80f, 88f);
            var tabs = Need(tabRow, "Category_Buttons_Container");
            Portrait(tabs).Rect(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(900f, 0f)).Spacing(12f);
            foreach (var t in tabs.GetComponentsInChildren<TMP_Text>(true)) Portrait(t.transform).Font(28f);
            HorizontalScroller(tabRow, (RectTransform)tabs);

            var items = Need(main, "Scroll_View_Items");
            StretchIn(items, 0f, 0f, 192f, 0f);
            var content = Deep(items, "Content");
            // Two cards per row (Figma ~165x200 pt cards).
            Portrait(content).Grid(new Vector2(330f, 400f), new Vector2(24f, 24f), 2);
            foreach (Transform item in content) ShopItem(item);

            // Purchase confirmation.
            var confirm = Deep(panel, "ConfirmPurchase_Container");
            Popup(confirm, 720f, 640f);
        }

        private static void ShopItem(Transform item)
        {
            var badge = item.Find("Rarity_Badge");
            if (badge)
            {
                TopRight(badge, 10f, 10f, 128f, 40f);
                var t = badge.Find("BadgeText");
                if (t) Portrait(t).Font(20f);
            }
            var container = item.Find("ItemContainer");
            if (container) Portrait(container).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(250f, 250f));
            var bar = item.Find("Bottom_Bar");
            if (bar)
            {
                Portrait(bar).Rect(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0f, 72f));
                var coin = Deep(bar, "CoinIcon");
                Portrait(coin).Rect(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
                var price = Deep(bar, "PriceGroup");
                Portrait(price).Spacing(10f);
                var cost = Deep(bar, "Cost_Label");
                Portrait(cost).Font(32f);
            }
        }

        // ------------------------------------------------------------------ Review (Figma "Review")
        private static void BuildReview(Transform root)
        {
            var panel = Deep(root, "ReviewUI_NavPanel");
            var latest = Deep(panel, "Latest_Saved_Games");
            Portrait(Need(latest, "Title_Icon")).Rect(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24f, -24f), new Vector2(40f, 40f));
            var scroll = Need(latest, "Saved_Games_ScrollView");
            StretchIn(scroll, 16f, 16f, 96f, 16f);
            var content = Need(scroll, "Content");
            // One saved game per row: 343 pt thumbnail card.
            Portrait(content).Grid(new Vector2(ContentWidth - 32f, 540f), new Vector2(0f, 24f), 1);
            foreach (Transform card in content) ScaleFonts(card, 1.7f);

            foreach (var name in new[] { "RenameReplayPanel_Scaler", "ConfirmDeletePanel_Scaler" })
            {
                var scaler = Deep(panel, name);
                Portrait(scaler).Rect(new Vector2(0.04f, 0.32f), new Vector2(0.96f, 0.68f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                ScaleFonts(scaler, 1.6f);
            }
        }

        // ------------------------------------------------------------------ Leaderboard (Figma "Leaderboard")
        private static void BuildLeaderboard(Transform root)
        {
            var panel = Deep(root, "LeaderboardUI_NavPanel_New");

            // Header: title and "your rank" on the first row, the filters on a row of their own.
            var header = Need(panel, "Header");
            Portrait(header).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -24f), new Vector2(-48f, 236f));
            var titleBox = Need(header, "TitleContainer");
            Portrait(titleBox).Rect(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(400f, 56f));
            CenterLeft(Need(titleBox, "CrownIcon"), 0f, 40f, 40f);
            CenterLeft(Need(titleBox, "TitleText"), 52f, 340f, 48f).Font(34f);
            var rank = Need(header, "YourRankBadge");
            Portrait(rank).Rect(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0f, -156f), new Vector2(220f, 72f));
            CenterLeft(Need(rank, "BadgeIcon"), 12f, 40f, 40f);
            Portrait(Need(rank, "BadgeText")).Rect(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(60f, 0f), new Vector2(-66f, 64f)).Font(22f);
            var filters = Need(header, "Filters");
            Portrait(filters).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -68f), new Vector2(0f, 64f)).Spacing(12f);
            foreach (Transform dd in filters)
                if (dd.GetComponent<LayoutElement>()) Portrait(dd).LayoutElement(new Vector2(160f, 64f), new Vector2(120f, 64f)).Flexible(new Vector2(1f, 0f));
            foreach (var t in filters.GetComponentsInChildren<TMP_Text>(true)) Portrait(t.transform).Font(22f);

            // Podium below the header, scaled for the narrow screen.
            var podium = Need(panel, "PodiumContainer");
            Portrait(podium).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -284f), new Vector2(-48f, 420f));
            Portrait(Need(podium, "SunburstRays")).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 420f));
            Podium(Need(podium, "Podium_2nd"), -236f, 210f, 370f, 160f);
            Podium(Need(podium, "Podium_1st"), 0f, 230f, 410f, 200f);
            Podium(Need(podium, "Podium_3rd"), 236f, 210f, 340f, 130f);

            // Table: # / Username / Elo across the full width; the other stats are desktop only.
            var table = Need(panel, "TableContainer");
            Portrait(table).Rect(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0), new Vector2(0f, 16f), new Vector2(-48f, -(720f + 16f)));
            var head = Need(table, "Rankings_Header");
            Row(head, 0f, 64f);
            TableColumns(head, "RankCol", "UserCol", "EloCol", new[] { "WCol", "LCol", "Col2nd", "Col3rd", "WLCol" }, 26f);
            var scroll = Need(table, "ScrollView");
            Portrait(scroll).Rect(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -36f), new Vector2(0f, -72f));
            var content = Deep(scroll, "Content");
            Portrait(content).Spacing(12f);
            foreach (Transform entry in content)
            {
                if (!entry.GetComponent<LayoutElement>() && !entry.name.StartsWith("LeaderboardEntry")) continue;
                var er = (RectTransform)entry;
                Portrait(entry).Rect(er.anchorMin, er.anchorMax, er.pivot, er.anchoredPosition, new Vector2(er.sizeDelta.x, 112f));
                TableColumns(entry, "Ranking_Text", "Player_Name", "Elo_Text", new[] { "Wins_Text", "Loses_Text", "SecondPlace_Text", "ThirdPlace_Text", "WinLossRatio_Text" }, 30f);
                var trophy = entry.Find("Ranking_Trophy");
                if (trophy) Portrait(trophy).Rect(new Vector2(0.06f, 0.5f), new Vector2(0.06f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 56f));
                var avatar = entry.Find("Player_Avatar");
                if (avatar) Portrait(avatar).Rect(new Vector2(0.14f, 0.5f), new Vector2(0.14f, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(72f, 72f));
                var name = entry.Find("Player_Name");
                if (name) Portrait(name).Rect(new Vector2(0.14f, 0), new Vector2(0.72f, 1), new Vector2(0, 0.5f), new Vector2(88f, 0f), new Vector2(-88f, 0f));
            }

            var empty = Need(panel, "Leaderboard_EmptyState");
            Portrait(empty).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(ContentWidth - 40f, 360f));
            TopIn(Need(empty, "EmptyStateIcon"), 0f, 128f, 128f);
            TopIn(Need(empty, "EmptyStateTitle"), 150f, 640f, 48f).Font(36f);
            TopIn(Need(empty, "EmptyStateSubtitle"), 208f, 640f, 120f).Font(24f);
        }

        // Rank / name / value columns at 0-12 %, 12-72 %, 72-100 %; the rest hidden in portrait.
        private static void TableColumns(Transform row, string rankCol, string nameCol, string valueCol, string[] hidden, float font)
        {
            void Col(string n, float a0, float a1)
            {
                var c = row.Find(n);
                if (!c) return;
                var p = Portrait(c).Rect(new Vector2(a0, 0), new Vector2(a1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                if (c.GetComponent<TMP_Text>()) p.Font(font);
            }
            Col(rankCol, 0.02f, 0.1f);
            Col(nameCol, 0.12f, 0.72f);
            Col(valueCol, 0.72f, 0.98f);
            foreach (var h in hidden)
            {
                var c = row.Find(h);
                if (c) Portrait(c).Show(ResponsiveElement.Visibility.DesktopOnly, true);
            }
        }

        private static void Podium(Transform p, float x, float width, float height, float pedestal)
        {
            Portrait(p).Rect(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x, 0f), new Vector2(width, height));
            var block = Need(p, "PedestalBlock");
            Portrait(block).Rect(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0f, pedestal));
            var rank = block.Find("PedestalRankText");
            if (rank) Portrait(rank).Font(pedestal > 180f ? 64f : 52f);
            var elo = block.Find("EloText");
            if (elo) Portrait(elo).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -10f), new Vector2(0f, 48f)).Font(28f);
            Portrait(Need(p, "TrophyIcon")).Rect(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, pedestal + 6f), new Vector2(32f, 32f));
            Portrait(Need(p, "PlayerNameText")).Rect(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, pedestal + 42f), new Vector2(0f, 40f)).Font(28f);
            var glow = Need(p, "AvatarGlow");
            var size = pedestal > 180f ? 132f : 116f;
            Portrait(glow).Rect(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, pedestal + 86f), new Vector2(size, size));
            Portrait(Need(glow, "AvatarImage")).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size - 16f, size - 16f));
        }

        // ------------------------------------------------------------------ Achievements (Figma "Achievements")
        private const string AchievementRowPrefab = "Assets/_ProDomino/Prefabs/UI/Achiev_List_Container.prefab";

        private static void BuildAchievements(Transform root)
        {
            var panel = Deep(root, "AchievementsUI_NavPanel");
            var main = Need(panel, "MainContent");
            StretchIn(main, 24f, 24f, 24f, 16f);

            var header = Need(main, "Header_Section");
            Row(header, 0f, 56f);
            CenterLeft(Need(header, "TrophyIcon"), 0f, 40f, 40f);
            CenterLeft(Need(header, "TitleText"), 52f, 400f, 48f).Font(34f);

            // Summary cards: three side by side, icon above the value.
            foreach (var name in new[] { "Cards_Section_Achievements", "Cards_Section_Challenges" })
            {
                var section = Need(main, name);
                Row(section, 72f, 200f).Spacing(12f);
                foreach (Transform card in section)
                {
                    var icon = card.Find("Icon");
                    if (icon) TopLeftIn(icon, 16f, 16f, 56f, 56f);
                    var value = card.Find("ValueText");
                    if (value) Portrait(value).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(16f, -84f), new Vector2(-24f, 44f)).Font(32f);
                    var sub = card.Find("Subtext");
                    if (sub) Portrait(sub).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(16f, -130f), new Vector2(-24f, 60f)).Font(19f);
                    if (!icon && !value) ScaleFonts(card, 1.4f);
                }
            }

            // Tabs on one row, search and filters on the next.
            var tabRow = Need(main, "TabBar_Row");
            Row(tabRow, 288f, 160f);
            var seg = Need(tabRow, "TabSegment");
            TopLeftIn(seg, 0f, 0f, 440f, 72f);
            ScaleFonts(seg, 1.5f);
            var filters = Need(tabRow, "FiltersContainer");
            Portrait(filters).Rect(Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(ContentWidth - 64f, 72f)).Spacing(12f);
            foreach (Transform f in filters)
            {
                var search = f.name == "SearchBar";
                Portrait(f).Rect(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(search ? 240f : 132f, 72f))
                    .LayoutElement(new Vector2(search ? 240f : 132f, 72f), new Vector2(search ? 200f : 120f, 72f));
                if (search) ScaleFonts(f, 1.7f);
                else { var label = f.Find("Label"); if (label) ScaleFonts(label, 1.7f); }
            }

            // List: one achievement per row, name and progress stacked, claim button on the right.
            var table = Need(main, "Table_Section");
            StretchIn(table, 0f, 0f, 464f, 0f);
            var head = Need(table, "Table_Header");
            Row(head, 0f, 64f);
            void Col(Transform row, string n, float a0, float a1, bool hide = false)
            {
                var c = row.Find(n);
                if (!c) return;
                if (hide) { Portrait(c).Show(ResponsiveElement.Visibility.DesktopOnly, true); return; }
                Portrait(c).Rect(new Vector2(a0, 0), new Vector2(a1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            }
            Col(head, "TH_Info", 0.02f, 0.72f);
            Col(head, "TH_Game", 0, 0, true);
            Col(head, "TH_Progress", 0, 0, true);
            Col(head, "TH_Action", 0.72f, 0.99f);
            ScaleFonts(head, 1.7f);
            var scroll = Need(table, "ScrollView");
            Portrait(scroll).Rect(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -32f), new Vector2(-12f, -64f));
            var content = Deep(scroll, "Content_Achievements");
            Portrait(content).Spacing(8f);
            foreach (Transform row in content)
                if (row.name.StartsWith("Row_")) AchievementRow(row);

            // Rows are created at runtime from their own prefab.
            var asset = PrefabUtility.LoadPrefabContents(AchievementRowPrefab);
            try
            {
                AchievementRow(asset.transform);
                PrefabUtility.SaveAsPrefabAsset(asset, AchievementRowPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(asset); }
        }

        private static void AchievementRow(Transform row)
        {
            var r = (RectTransform)row;
            Portrait(row).Rect(r.anchorMin, r.anchorMax, r.pivot, r.anchoredPosition, new Vector2(r.sizeDelta.x, 150f));
            var info = Need(row, "Col_Info");
            Portrait(info).Rect(new Vector2(0.02f, 0.3f), new Vector2(0.72f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Portrait(Need(info, "AchievementIcon")).Rect(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4f, -10f), new Vector2(56f, 70f));
            Portrait(Need(info, "NameLabel")).Rect(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(76f, 14f), new Vector2(-80f, 38f)).Font(28f);
            Portrait(Need(info, "DescLabel")).Rect(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(76f, -22f), new Vector2(-80f, 32f)).Font(21f);
            foreach (var n in new[] { "Col_Game", "Col_Points" })
            {
                var c = row.Find(n);
                if (c) Portrait(c).Show(ResponsiveElement.Visibility.DesktopOnly, true);
            }
            var progress = Need(row, "Col_Progress");
            Portrait(progress).Rect(new Vector2(0.02f, 0f), new Vector2(0.72f, 0.3f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Portrait(Need(progress, "ProgressTrack")).Rect(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(80f, 4f), new Vector2(240f, 12f));
            Portrait(Need(progress, "RequirementLabel")).Rect(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(336f, 4f), new Vector2(-340f, 36f)).Font(22f);
            var action = Need(row, "Col_Action");
            Portrait(action).Rect(new Vector2(0.72f, 0f), new Vector2(0.99f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            foreach (Transform b in action)
            {
                Portrait(b).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(164f, 60f));
                ScaleFonts(b, 1.7f);
            }
            var divider = row.Find("RowDivider");
            if (divider) Portrait(divider).Rect(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 2f));
        }

        // ------------------------------------------------------------------ Friends (Figma "Friends List")
        private static void BuildFriends(Transform root)
        {
            var panel = Deep(root, "FriendsList_Screen");
            var header = Need(panel, "Header");
            TopLeftIn(header, 24f, 24f, 500f, 56f);
            CenterLeft(Need(header, "Icon"), 0f, 40f, 40f);
            Portrait(Need(header, "TitleText")).Rect(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(52f, 0f), new Vector2(-52f, 48f)).Font(34f);

            var empty = Need(panel, "EmptyStateContainer");
            TopIn(empty, 160f, ContentWidth - 48f, 620f);
            TopIn(Need(empty, "EmptyIllustration"), 0f, 160f, 160f);
            TopIn(Need(empty, "HeadlineText"), 184f, 680f, 56f).Font(40f);
            TopIn(Need(empty, "SubtitleText"), 252f, 640f, 84f).Font(24f);
            var search = Need(empty, "SearchBarRow");
            TopIn(search, 360f, 680f, 80f);
            Portrait(Need(search, "SearchInputField")).Rect(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(496f, 0f));
            Portrait(Need(search, "SearchButton")).Rect(new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(168f, 0f));
            ScaleFonts(search, 1.7f);
            TopIn(Need(empty, "HintText"), 468f, 680f, 72f).Font(22f);
        }

        // ------------------------------------------------------------------ Login / Create account / Forgot password
        // The cards keep their 720-wide content; in portrait the side padding shrinks and FitInArea may grow them
        // to fill the screen width (Figma: 370 pt card on a 402 pt screen).
        private static void BuildAuth(Transform root)
        {
            var auth = Deep(root, "Auth_Container");
            // Login and Create Account follow the Figma mobile frames field by field (MobileLayoutBuilder.Auth.cs).
            BuildAuthCards(root, AssetDatabase.LoadAssetAtPath<Sprite>(AuthPrimarySprite));
            foreach (var name in new[] { "Recovery_Container", "SignUpSuccess_Card", "SignUpError_Card" })
            {
                var card = name.StartsWith("SignUp") && name.EndsWith("_Card") ? Deep(root, name) : Need(auth, name);
                var r = (RectTransform)card;
                Portrait(card).Rect(r.anchorMin, r.anchorMax, r.pivot, r.anchoredPosition, new Vector2(768f, r.sizeDelta.y))
                    .Spacing(0f, new RectOffset(24, 24, 80, 72));
                var fit = card.GetComponent<ProDomino.Shared.FitInArea>();
                if (fit) { fit.PortraitMaxScale = 1.6f; EditorUtility.SetDirty(fit); }
            }
        }

        // ------------------------------------------------------------------ Club (Figma "Club")
        private const string ClubMemberRowPrefab = "Assets/_ProDomino/Prefabs/UI/Player_info_Club_0.prefab";

        private static void BuildClub(Transform root)
        {
            var panel = Deep(root, "ClubUI_NavPanel");

            // Search screen: search field and button on one row, "Create club" under them.
            var search = Deep(panel, "Search_Container");
            Portrait(Need(search, "InputField (TMP)")).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-108f, -147f), new Vector2(476f, 80f));
            Portrait(Need(search, "Search button")).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(246f, -147f), new Vector2(200f, 88f));
            Portrait(Need(search, "Create ")).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -256f), new Vector2(340f, 88f));
            foreach (var n in new[] { "InputField (TMP)", "Search button", "Create " }) ScaleFonts(Need(search, n), 1.4f);

            // Home screen: bigger tabs; member list shows avatar, name, rank and action only.
            var home = Deep(panel, "Club_Home_Screen");
            ScaleFonts(Need(home, "HomeScreen_Tabs"), 1.4f);
            var members = Deep(home, "Members_SubScreen");
            var title = Need(members, "Container_Title");
            void Col(Transform row, string n, float a0, float a1)
            {
                var c = row.Find(n);
                if (!c) return;
                var cr = (RectTransform)c;
                Portrait(c).Rect(new Vector2(a0, cr.anchorMin.y), new Vector2(a1, cr.anchorMax.y), cr.pivot, cr.anchoredPosition, cr.sizeDelta);
            }
            void Hide(Transform row, params string[] names)
            {
                foreach (var n in names) { var c = row.Find(n); if (c) Portrait(c).Show(ResponsiveElement.Visibility.DesktopOnly, true); }
            }
            Col(title, "Member_Name_Text (TMP)", 0.04f, 0.5f);
            Col(title, "Rank_Text (TMP)", 0.5f, 0.84f);
            Col(title, "Exclude_Text (TMP)", 0.84f, 1f);
            Hide(title, "ID_Text (TMP)", "Achievements_Text (TMP)", "Member_Since_Text (TMP)", "Status_Text (TMP)", "First_Text (TMP)", "Second_Text (TMP)", "Third_Text (TMP)", "Fourth_Text (TMP)");
            ScaleFonts(title, 1.3f);
            Portrait(title).Spacing(0f);
            var content = Deep(members, "Content");
            foreach (Transform row in content) if (row.GetComponent<MonoBehaviour>()) ClubMemberRow(row);

            var asset = PrefabUtility.LoadPrefabContents(ClubMemberRowPrefab);
            try
            {
                ClubMemberRow(asset.transform);
                PrefabUtility.SaveAsPrefabAsset(asset, ClubMemberRowPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(asset); }
        }

        private static void ClubMemberRow(Transform row)
        {
            var r = (RectTransform)row;
            Portrait(row).Rect(r.anchorMin, r.anchorMax, r.pivot, r.anchoredPosition, new Vector2(r.sizeDelta.x, 104f));
            var avatar = row.Find("Avatar_Container_Circle");
            if (avatar) Portrait(avatar).Rect(new Vector2(0.02f, 0.5f), new Vector2(0.02f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(76f, 72f));
            var name = row.Find("User_Name_Text (TMP) (1)");
            if (name) Portrait(name).Rect(new Vector2(0.15f, 0.5f), new Vector2(0.52f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 64f)).Font(26f);
            var t = name ? name.GetComponent<TMP_Text>() : null;
            if (t) { var e = name.GetComponent<ResponsiveElement>(); var s = e.Portrait; s.fontSizeMax = 26f; s.fontSizeMin = 16f; e.Portrait = s; }
            var rank = row.Find("Container_Rank");
            if (rank) Portrait(rank).Rect(new Vector2(0.68f, 0.5f), new Vector2(0.68f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 60f));
            var remove = row.Find("Club_RemoveMember_Button");
            if (remove) Portrait(remove).Rect(new Vector2(0.93f, 0.5f), new Vector2(0.93f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            foreach (var n in new[] { "User_ID_Text (TMP) (2)", "Achievement_Container", "Completed_Achie_Text (TMP)", "Date_Text (TMP)", "Status_Container", "Elo_Text (TMP)", "GamesPlayed_Text (TMP)", "First_Text (TMP)", "Second_Text (TMP)", "Third_Text (TMP)", "Fourth_Text (TMP)" })
            {
                var c = row.Find(n);
                if (c) Portrait(c).Show(ResponsiveElement.Visibility.DesktopOnly, true);
            }
        }

        // Stretches t between anchor fractions with pixel insets (left, right, top, bottom).
        internal static P Area(Transform t, Vector2 aMin, Vector2 aMax, float l, float r, float top, float bottom) =>
            Portrait(t).Rect(aMin, aMax, new Vector2(0.5f, 0.5f), new Vector2((l - r) / 2f, (bottom - top) / 2f), new Vector2(-(l + r), -(top + bottom)));

        // ------------------------------------------------------------------ Profile (Figma "Profile")
        private static void BuildProfile(Transform root)
        {
            var p = Deep(root, "ProfileInfo_Scalable");
            var header = Need(p, "Header");
            Portrait(header).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -24f), new Vector2(-48f, 64f));
            CenterLeft(Need(header, "Icon"), 0f, 40f, 40f);
            Portrait(Need(header, "TitleText")).Rect(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(26f, 0f), new Vector2(-52f, 0f)).Font(34f);
            var back = Need(p, "BackButton");
            TopRight(back, 24f, 24f, 64f, 64f);
            ScaleFonts(back, 1.6f);

            // Avatar card on top, the four stats in a row under it.
            var top = Need(p, "TopRow");
            Portrait(top).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -104f), new Vector2(-48f, 320f));
            Portrait(Need(top, "AvatarInfoCard")).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0f, 176f));
            Portrait(Need(top, "Separator")).Show(ResponsiveElement.Visibility.DesktopOnly, true);
            var stats = Need(top, "StatsRow");
            Portrait(stats).Rect(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0f, 128f)).Spacing(12f);
            foreach (Transform e in stats)
            {
                var icon = e.Find("Icon");
                if (icon) TopLeftIn(icon, 12f, 12f, 40f, 40f);
                var value = e.Find("ValueText");
                if (value) Portrait(value).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(60f, -10f), new Vector2(-68f, 44f));
                var label = e.Find("LabelText");
                if (label) Portrait(label).Rect(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 8f), new Vector2(-20f, 60f)).Font(18f);
            }

            // Tabs, then the Elo chart above the stats and achievements.
            var section = Need(p, "ProfileSection");
            StretchIn(section, 24f, 24f, 440f, 16f);
            var tabs = Need(section, "TabBar");
            Portrait(tabs).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -16f), new Vector2(-24f, 72f));
            ScaleFonts(tabs, 1.15f);
            Area(Need(section, "EloRatingCard"), new Vector2(0, 0.5f), new Vector2(1, 1), 12f, 12f, 104f, 8f);
            Area(Need(section, "RightColumn"), new Vector2(0, 0), new Vector2(1, 0.5f), 12f, 12f, 8f, 12f);
        }

        // ------------------------------------------------------------------ Customization pop-up
        private static void BuildCustomization(Transform root)
        {
            var c = Deep(root, "Customization_Container");
            var perfil = Need(c, "Base_Perfil");
            Area(perfil, new Vector2(0, 0.76f), new Vector2(1, 1), 24f, 24f, 24f, 8f);
            Portrait(Need(perfil, "Preview")).Rect(new Vector2(0.04f, 0.5f), new Vector2(0.04f, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(240f, 240f));
            Area(Need(perfil, "Text (TMP)"), new Vector2(0.42f, 0.7f), new Vector2(0.96f, 0.86f), 0f, 0f, 0f, 0f).Font(26f);
            Area(Need(perfil, "CustomButton Variant Small"), new Vector2(0.42f, 0.4f), new Vector2(0.96f, 0.6f), 0f, 0f, 0f, 0f);
            Area(Need(perfil, "CustomButton Variant Small_1"), new Vector2(0.42f, 0.12f), new Vector2(0.96f, 0.32f), 0f, 0f, 0f, 0f);

            var items = Need(c, "Base_Items");
            Area(items, new Vector2(0, 0), new Vector2(1, 0.76f), 24f, 24f, 8f, 24f);
            Portrait(Need(items, "Title_Text")).Font(34f);
            var buttons = Need(items, "Buttons_Container");
            TopLeftIn(buttons, 24f, 72f, ContentWidth - 96f, 72f);
            ScaleFonts(buttons, 1.4f);
            StretchIn(Need(items, "Scroll_View_Items"), 24f, 24f, 164f, 24f);
        }

        // ------------------------------------------------------------------ pop-ups
        private static void BuildPopups(Transform root)
        {
            // Pop-ups laid out in fractions of the screen: full width in portrait.
            void Wide(string name, float y0, float y1, float font)
            {
                var t = Deep(root, name);
                Portrait(t).Rect(new Vector2(0.04f, y0), new Vector2(0.96f, y1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                ScaleFonts(t, font);
            }
            Wide("Session_Scaler", 0.32f, 0.68f, 1.3f);
            Wide("DailyBonus_Container", 0.3f, 0.7f, 1.3f);

            // Cards designed 880 wide around 720-wide content.
            foreach (var name in new[] { "EmailVerification_Scalable" })
            {
                var t = Deep(root, name);
                var r = (RectTransform)t;
                Portrait(t).Rect(r.anchorMin, r.anchorMax, r.pivot, r.anchoredPosition, new Vector2(768f, r.sizeDelta.y));
            }
            var party = Deep(Deep(root, "PartyInviteConfirm_PopUp"), "Panel");
            var pr = (RectTransform)party;
            Portrait(party).Rect(pr.anchorMin, pr.anchorMax, pr.pivot, pr.anchoredPosition, new Vector2(768f, pr.sizeDelta.y));
            var desc = Deep(root, "EmailVerification_Card").Find("Description_Text");
            if (desc) Portrait(desc).Rect(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0f, -322f), new Vector2(680f, 64f)).Font(22f);

            // Delete account: same proportions, bigger.
            Popup(Deep(root, "DeleteAccountPopUp_Scaler"), 740f, 462f, 1.25f);
        }

        // ------------------------------------------------------------------ shared helpers
        internal static P TopIn(Transform t, float y, float w, float h) =>
            Portrait(t).Rect(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -y), new Vector2(w, h));

        // Scales every text under root (font size and auto-size bounds) in portrait.
        internal static void ScaleFonts(Transform root, float factor)
        {
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                var p = Portrait(t.transform);
                var e = t.GetComponent<ResponsiveElement>();
                var s = e.Portrait;
                s.fontSize = t.fontSize * factor;
                s.fontSizeMax = t.fontSizeMax * factor;
                s.fontSizeMin = t.fontSizeMin * factor;
                e.Portrait = s;
                e.OverriddenParts |= ResponsiveElement.Parts.FontSize;
            }
        }

        // Centred pop-up card with a portrait size; its texts get bigger.
        internal static void Popup(Transform card, float width, float height, float fontFactor = 1.6f)
        {
            var r = (RectTransform)card;
            Portrait(card).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));
            ScaleFonts(card, fontFactor);
        }

        // Lets a row wider than the screen scroll sideways in portrait (off in landscape).
        internal static void HorizontalScroller(Transform viewport, RectTransform content)
        {
            var mask = GetOrAdd<RectMask2D>(viewport);
            var scroll = viewport.GetComponent<NestedScrollRect>();
            if (!scroll) scroll = viewport.gameObject.AddComponent<NestedScrollRect>();
            scroll.content = content;
            scroll.viewport = (RectTransform)viewport;
            scroll.horizontal = true; scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.enabled = false;
            mask.enabled = false;
            GetOrAdd<ResponsiveElement>(viewport).PortraitOnlyBehaviours = new Behaviour[] { scroll, mask };
        }
    }
}
