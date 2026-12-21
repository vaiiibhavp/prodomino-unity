using ProDomino.LearningTool;
using ProDomino.Shared;
using ProDomino.Shared.Responsive;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static ProDomino.Dashboard.Editor.PdUiKit;

namespace ProDomino.Dashboard.Editor
{
    // Portrait layouts for the Figma "Mobile Responsive UI" sections the first pass did not cover
    // (Help, Rules, Settings, Notification, ...). Separate menu item on purpose: it only touches the
    // elements listed here, so it never resets the hand-tuned portrait values that later commits put
    // on the screens built by Build(). Units: Figma mobile points x 2. Safe to run again.
    internal static partial class MobileLayoutBuilder
    {
        private const string HelpItemPath = "Assets/_ProDomino/Prefabs/UI/HelpAccordionItem.prefab";
        private const string PartyCardPath = "Assets/_ProDomino/FriendSystem/Prefabs/PartyCard.prefab";
        private const string PlayerCardPath = "Assets/_ProDomino/FriendSystem/Prefabs/PlayerCard.prefab";
        private const string FriendCardPath = "Assets/_ProDomino/FriendSystem/Prefabs/FriendCard.prefab";
        // Notification rows are spawned at runtime: 340 wide on desktop, 692 (346 pt) in portrait.
        private const string NotifEntryPath = "Assets/_ProDomino/Prefabs/UI/Notif_Container.prefab";
        private const float NotifEntryScale = 2f;
        // Figma party / friend cards: two per row in the 346 pt list, 167x199 pt (desktop 165x209 px), so the card art scales 1.9x.
        private const float CardScale = 1.9f, CardCellWidth = 334f, CardGap = 24f;

        // Figma accordion rows: 370x62 pt, 16 pt title, 32 pt +/- button, 14 pt gap, 12 pt text.
        private const float AccordionRow = 124f, AccordionGap = 28f, ToggleSize = 64f;
        // Figma page hero card ("Help Center", "Game Rules"): 370x120 pt.
        private const float HeroHeight = 240f;

        [MenuItem("ProDomino/Mobile/Build Mobile Layout (Additions)")]
        public static void BuildAdditions()
        {
            resetThisBuild.Clear();
            BuildHelpItemPrefab();
            EditPrefab(PartyCardPath, t => ScaleTree(t, CardScale));
            EditPrefab(FriendCardPath, t => ScaleTree(t, CardScale));
            EditPrefab(PlayerCardPath, t => ScaleTree(t, CardScale));
            EditPrefab(NotifEntryPath, t => ScaleTree(t, NotifEntryScale, includeRoot: true));
            EditPrefab(ClubCardPath, t => ScaleTree(t, ClubCardScale, includeRoot: true));
            EditPrefab(ClubMemberRowPrefab, ResetPortraitTree);
            EditPrefab(ClubNavPanelPath, BuildClubTablesPrefab);
            EditPrefab(ClubApplicantRowPrefab, ResetPortraitTree);

            var root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                BuildHelp(root.transform);
                BuildRules(root.transform);
                BuildSettings(root.transform);
                BuildNotifications(root.transform);
                BuildParty(root.transform);
                BuildFriendListPopup(root.transform);
                BuildDrawerLayering(root.transform);
                BuildClubSearch(root.transform);
                BuildClubConfig(root.transform);
                BuildClubHome(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
                Debug.Log("MOBILE_ADDITIONS_DONE");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // The build scene replaces some canvas children with scene-only copies (it removes the
        // prefab's Drawer_Header, Drawer_Divider, Scroll_View and NoNotifications under
        // Pressed_NotifUI and adds its own), so the prefab's portrait data never reaches them.
        // This applies the same notification layout to the scene instance. Prefab-linked objects
        // get identical values, which produce no scene overrides.
        private const string MainScenePath = "Assets/_tests/TemporalTestDemoMultiplayer/Scene/MainSceneDomDemo.unity";

        [MenuItem("ProDomino/Mobile/Apply Mobile Layout To Main Scene Copies")]
        public static void ApplyToMainScene()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(MainScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            Transform canvas = null;
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "ProDomino_MainCanvas") canvas = go.transform;
            if (!canvas) throw new System.Exception("MOBILE: ProDomino_MainCanvas not found in the main scene.");
            resetThisBuild.Clear();
            BuildNotifications(canvas);
            // The scene also keeps old runtime clones (not linked to their prefabs) that the
            // controllers reuse before spawning new rows; give them the prefab's portrait values.
            foreach (var t in canvas.GetComponentsInChildren<RectTransform>(true))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) continue;
                switch (t.name)
                {
                    case "Notif_Container(Clone)": ScaleTree(t, NotifEntryScale, includeRoot: true); break;
                    case "FriendCard(Clone)":
                    case "PartyCard(Clone)":
                    case "PlayerCard(Clone)": ScaleTree(t, CardScale); break;
                }
            }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log("MOBILE_SCENE_DONE");
        }

        // Static_PopUps (Party, Friends List and the popups) has an override-sorting canvas at 1010,
        // so the portrait nav drawer, a later sibling without its own canvas, opened behind those
        // pages. Its own canvas puts it above them and below the 10000 overlay. The drawer is
        // closed and off-screen on desktop, so this changes nothing there.
        private static void BuildDrawerLayering(Transform root)
        {
            var drawer = Need(root, "Mobile_NavDrawer");
            var canvas = GetOrAdd<Canvas>(drawer);
            canvas.overrideSorting = true;
            canvas.sortingOrder = 1020;
            GetOrAdd<GraphicRaycaster>(drawer);
        }

        // ------------------------------------------------------------------ Club search screen (Figma "Club - empty state")
        // Figma (pt, x2 = units): search field 236x48 and Search button 98x48 with a 12 pt gap, the
        // "or" divider 55 pt below the row, "+ Create Club" 152x48 111 pt below it, and the
        // "Available Clubs" cards (260x234) along the bottom of the panel.
        private const string ClubCardPath = "Assets/_ProDomino/Prefabs/UI/Top_Club_Name_List_Container.prefab";
        private const float ClubCardScale = 2f;

        // The two button sprites carry a transparent glow: the visible button is 75% x 59% of the
        // sprite (Search, 168x98) and 83% x 59% (Create, 250x98), and sits 11.6% of the height
        // above the sprite's centre. Rects are sized so the visible part matches Figma.
        private static void GlowButton(Transform t, float centreX, float centreY, float visibleW, float spriteW, float spriteH, float visibleFracW)
        {
            var w = visibleW / visibleFracW;
            var h = w * spriteH / spriteW;
            Portrait(t).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(centreX, centreY + h * 0.0765f), new Vector2(w, h));
        }

        private static void BuildClubSearch(Transform root)
        {
            var screen = Deep(Deep(root, "ClubUI_NavPanel"), "Club_Search_Screen");
            var search = Need(Need(screen, "Search_Club_Container"), "Search_Container");
            // Row centre: 201 units under the centre of the "You're Not in a Club Yet" title (Figma 100.5 pt).
            const float rowY = -185f;
            var field = Need(search, "InputField (TMP)");
            Portrait(field).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-110f, rowY), new Vector2(472f, 96f));
            var area = Need(field, "Text Area");
            foreach (var n in new[] { "Placeholder", "Text" }) Portrait(Need(area, n)).Font(32f);
            GlowButton(Need(search, "Search button"), 248f, rowY, 196f, 168f, 98f, 0.75f);

            // "or" divider: its lines span 432 of the sprite's 1110 px; sized so they span the 692 content width.
            var or = Need(search, "Or line");
            or.gameObject.SetActive(true);
            var orGroup = GetOrAdd<CanvasGroup>(or);
            orGroup.alpha = 0f; orGroup.interactable = false; orGroup.blocksRaycasts = false;
            or.GetComponent<Image>().raycastTarget = false;
            Portrait(or).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, rowY - 111f), new Vector2(1778f, 32f))
                .Show(ResponsiveElement.Visibility.PortraitOnly, true);

            GlowButton(Need(search, "Create "), 0f, rowY - 222f, 304f, 250f, 98f, 0.83f);

            // Cards: 24 side padding, 8 pt gaps, 12 pt under the cards.
            var top = Need(screen, "Top_Club_Container");
            var cardH = 234f * ClubCardScale;
            Portrait(top).Rect(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0f, cardH + 48f));
            var list = Need(top, "Top_Club_List_Container");
            Portrait(list).Spacing(16f, new RectOffset(24, 24, 0, 24));
            // Short phones: keep the cards below "+ Create Club" by scaling them down instead of overlapping it.
            GetOrAdd<ProDomino.Shared.Responsive.PortraitFitBelow>(top).Setup((RectTransform)Need(search, "Create "), (RectTransform)list, cardH + 48f, 24f);
            // Cards saved in the panel that are not linked to the card prefab need the same values.
            foreach (Transform card in list)
                if (!PrefabUtility.IsPartOfPrefabInstance(card.gameObject)) ScaleTree(card, ClubCardScale, includeRoot: true);

            // "Join Club?" confirmation: the 1100-wide card is wider than the 804 portrait canvas.
            ConfirmCardPortrait(Deep(screen, "SendRequest_Scalable"), "SendRequest_Card");
        }

        // ------------------------------------------------------------------ Club: create / edit form (Figma "Create club popup")
        // Figma popup 370 pt wide; content column 338 pt (676 units) with title, subtitle, 140 pt club
        // image, "Edit Club Image", then Club Name and Club Slogan blocks (label, 48 pt field, rules
        // header, rules list) and a full-width 48 pt button. The whole form is laid out at its design
        // size and scaled down by PortraitScaleToFit when the screen is shorter than that.
        private const float CfgW = 740f, CfgH = 1534f, CfgCol = 676f;

        private static void BuildClubConfig(Transform root)
        {
            var screen = Deep(Deep(root, "ClubUI_NavPanel"), "Club_DataConfiguration_Screen");
            var center = new Vector2(0.5f, 0.5f);

            // Card background and form share the same design size and scale.
            var bg = Need(screen, "UI_Base_General");
            Portrait(bg).Rect(center, center, center, Vector2.zero, new Vector2(CfgW, CfgH));
            GetOrAdd<PortraitScaleToFit>(bg).Setup(new Vector2(CfgW, CfgH), 0f);

            var form = Need(screen, "Edit_Container");
            Portrait(form).Rect(center, center, center, Vector2.zero, new Vector2(CfgW, CfgH));
            GetOrAdd<PortraitScaleToFit>(form).Setup(new Vector2(CfgW, CfgH), 0f);

            // Close (X), 32 pt, top right
            var close = Need(form, "Back_CustomButton Variant Small");
            TopRight(close, 20f, 20f, 64f, 64f);
            foreach (var n in new[] { "Bg_Image", "SelectionStatusContainer_Cg/Image", "HoverStatusContainer_Cg/Image" })
            {
                var img = close.Find(n);
                if (img) StretchIn(img, 0f, 0f, 0f, 0f);
            }
            foreach (var n in new[] { "SelectionStatusContainer_Cg", "HoverStatusContainer_Cg" })
                StretchIn(Need(close, n), 0f, 0f, 0f, 0f);

            // Header: title, subtitle, club image, "Edit Club Image"
            var head = Need(form, "Club_ImageContainer");
            Row(head, 0f, 560f);
            TopIn(Need(head, "Text (TMP)"), 56f, CfgCol, 58f).Font(44f);
            TopIn(Need(head, "Text (TMP)_1"), 126f, 580f, 64f).Font(26f);
            TopIn(Need(head, "Club_Image"), 206f, 280f, 280f);
            var edit = Need(head, "Club_EdidIcon_CustomButton Variant Small (1)");
            TopIn(edit, 498f, 340f, 52f);
            Portrait(Need(edit, "Title_Text (TMP)")).Font(28f);

            // Name and slogan blocks: the desktop vertical layout (negative spacing, aspect fitters,
            // 0.8 scale) is switched off in portrait and each block is placed explicitly.
            var info = Need(form, "Club_Info");
            StretchIn(info, 0f, 0f, 0f, 0f).Scale(1f);
            GetOrAdd<ResponsiveElement>(info).DesktopOnlyBehaviours = new Behaviour[] { info.GetComponent<VerticalLayoutGroup>() };

            ClubConfigBlock(Need(info, "ClubName_Container"), 578f,
                "Title_Club_Name_Text (TMP)", "Write_Name_InputField", "Body_Text (TMP)", "Feedback_Text (TMP)", 8f);
            ClubConfigBlock(Need(info, "ClubSlogan_Container"), 948f,
                "Subtitle_Text (TMP)", "Write_Slogan_InputField", "Body_Text (TMP) (1)", "Feedback_Text (TMP) (1)", 28f);

            // Full-width primary button at the bottom (the sprite is sliced so its corners keep their shape).
            var create = Need(info, "Create_Club_CustomButton Variant Small");
            Portrait(create).Rect(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 48f), new Vector2(CfgCol, 96f)).Scale(1f);
            foreach (var n in new[] { "Bg_Image", "SelectionStatusContainer_Cg/Image", "HoverStatusContainer_Cg/Image" })
            {
                var img = create.Find(n);
                if (!img) continue;
                StretchIn(img, 0f, 0f, 0f, 0f);
                var image = img.GetComponent<Image>();
                if (image && image.sprite && image.sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
            }
            Portrait(Need(create, "Title_Text (TMP)")).Font(32f);
        }

        // One form block, top at `top` inside the form: label, 48 pt field, rules header, rules list.
        // textTop: inset of the field text from the top of the field.
        private static void ClubConfigBlock(Transform block, float top, string label, string field, string rulesHeader, string rules, float textTop)
        {
            var re = GetOrAdd<ResponsiveElement>(block);
            var fitter = block.GetComponent<AspectRatioFitter>();
            if (fitter) re.DesktopOnlyBehaviours = new Behaviour[] { fitter };
            TopIn(block, top, CfgCol, 360f);

            Row(Need(block, label), 0f, 38f).Font(30f);
            var input = Need(block, field);
            Row(input, 50f, 96f);
            var area = Need(input, "Text Area");
            // The slogan field is multi-line and top-aligned: its first line starts near the middle, as in Figma.
            StretchIn(area, 24f, 24f, textTop, 8f);
            foreach (var n in new[] { "Placeholder", "Text" })
            {
                var t = Need(area, n);
                StretchIn(t, 0f, 0f, 0f, 0f).Font(28f);
            }
            Row(Need(block, rulesHeader), 166f, 32f).Font(24f);
            Row(Need(block, rules), 206f, 140f).Font(24f);
        }

        // ------------------------------------------------------------------ Club: home screen (Figma "Club detail screen")
        // Figma: club card at the top (50 pt icon, name, slogan, Edit Club / Roles & Permissions links),
        // the Members / Club Chat / Applications pill under it, then the tab content. The desktop header
        // puts the three stats on the right of the same row, which runs off a phone: in portrait they
        // get a row of their own at the bottom of the card, so no club information is lost.
        private const float HomeCardH = 252f, HomeTabsH = 88f, HomeMargin = 16f;

        private static void BuildClubHome(Transform root)
        {
            var home = Deep(Deep(root, "ClubUI_NavPanel"), "Club_Home_Screen");

            // Header card
            var card = Need(home, "Club_HomeScreen_DataUI");
            Portrait(card).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
                new Vector2(0f, -HomeMargin), new Vector2(-2f * HomeMargin, HomeCardH));
            var body = Need(card, "Header_Body");
            GetOrAdd<ResponsiveElement>(body).DesktopOnlyBehaviours = new Behaviour[] { body.GetComponent<HorizontalLayoutGroup>() };

            TopLeftIn(Need(body, "Club_Image"), 24f, 24f, 100f, 100f);

            var column = Need(body, "Header_TextColumn");
            Portrait(column).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(58f, -22f), new Vector2(-164f, 108f));
            var nameRow = Need(column, "Club_Name_Container");
            Portrait(nameRow).LayoutElement(new Vector2(-1f, 42f), new Vector2(-1f, 42f));
            ScaleTree(nameRow, 1.25f);
            var slogan = Need(column, "Body_Text (TMP) (1)");
            Portrait(slogan).LayoutElement(new Vector2(-1f, 28f), new Vector2(-1f, 28f)).Font(22f);
            var links = Need(column, "Header_Links");
            Portrait(links).LayoutElement(new Vector2(-1f, 32f), new Vector2(-1f, 32f));
            ScaleTree(links, 1.45f);

            // Stats: one row along the bottom of the card, spread across its width.
            var stats = Need(body, "Header_Stats");
            ScaleTree(stats, 1.35f);
            var statsWidth = 0f;
            foreach (Transform s in stats) if (s.gameObject.activeSelf) statsWidth += ((RectTransform)s).sizeDelta.x * 1.35f;
            var inner = 739f - 2f * HomeMargin - 48f;
            Portrait(stats).Rect(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 14f), new Vector2(-48f, 84f))
                .Spacing(Mathf.Max(8f, (inner - statsWidth) / 2f));

            // Tabs pill and the tab content under it
            var tabsTop = HomeMargin + HomeCardH + HomeMargin;
            var tabs = Need(home, "HomeScreen_Tabs");
            Portrait(tabs).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
                new Vector2(0f, -tabsTop), new Vector2(-2f * HomeMargin, HomeTabsH));
            StretchIn(Need(home, "SubScreen"), 0f, 0f, tabsTop + HomeTabsH + HomeMargin, 0f);

            BuildClubTables(home);

            BuildClubChat(home);
            BuildClubRoles(home, tabsTop + HomeTabsH + HomeMargin);
            BuildClubLeavePopup(home);
            ConfirmCardPortrait(Deep(home, "DetermineRequest_Applicant_Scalable"), "DetermineRequest_Card");
        }

        private const string ClubApplicantRowPrefab = "Assets/_ProDomino/Prefabs/UI/Player_info_Applicant 1.prefab";

        // Club Chat tab: message bar 48 pt high (Figma), with readable text and bigger emoji / send icons.
        private static void BuildClubChat(Transform home)
        {
            var chat = Deep(home, "ClubChat_SubScreen");
            StretchIn(Need(chat, "ClubChat_MessageContainer"), 0f, 0f, 0f, 128f);
            var bar = Need(chat, "Chat_Input_Area");
            Portrait(bar).Rect(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0f, 16f), new Vector2(-32f, 96f));
            var box = Need(bar, "Input_Container");
            Portrait(box).Spacing(16f, new RectOffset(24, 20, 12, 12));
            foreach (var n in new[] { "Emoji_Button", "Send_Button" })
                Portrait(Need(box, n)).LayoutElement(new Vector2(44f, 44f), new Vector2(44f, 44f));
            var area = Deep(box, "Text Area");
            foreach (var n in new[] { "Placeholder", "Text" }) Portrait(Need(area, n)).Font(28f);
        }

        // Confirmation card (1100 x 691 on desktop: avatar/icon, title, description, two buttons, close)
        // scaled to the 740-wide portrait screen with readable text. Used by "Join Club?" and the
        // applicant "Accept Request?" popups.
        private static void ConfirmCardPortrait(Transform scalable, string cardName)
        {
            const float k = 740f / 1100f;
            ScaleTree(scalable, k, includeRoot: true);
            Portrait(scalable).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 520f));
            var card = Need(scalable, cardName);
            TopIn(Need(card, "Title_Text"), 216f, 660f, 60f).Font(44f);
            TopIn(Need(card, "Description_Text"), 284f, 640f, 104f).Font(26f);
            foreach (var (n, x) in new[] { ("Confirm_Button", -164f), ("Cancel_Button", 164f) })
            {
                var b = Need(card, n);
                Portrait(b).Rect(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, -404f), new Vector2(304f, 88f));
                Portrait(Need(b, "Label")).Font(30f);
            }
            TopRight(Need(card, "Close_Button"), 24f, 24f, 64f, 64f);
        }

        // Roles & Permissions editor: on desktop it is 849 wide (wider than the phone) with 30-high
        // rank rows. Portrait: fills the tab content area, rows and permission toggles 1.6x.
        private static void BuildClubRoles(Transform home, float contentTop)
        {
            var roles = Need(home, "Ranks_based_permission_editor");
            StretchIn(roles, HomeMargin, HomeMargin, contentTop, HomeMargin);
            ScaleTree(Need(roles, "Container_Ranks_Item"), 1.6f);
        }

        // "Leave Club?" / "Remove member?" confirmation: 881 wide on desktop with a 14 pt description.
        private static void BuildClubLeavePopup(Transform home)
        {
            var scalable = Deep(home, "Expel_Member_Scalable");
            var popup = Need(scalable, "Expel_Member_Popup");
            Portrait(scalable).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 720f));
            var bg = Need(popup, "Recovery_Background");
            Portrait(bg).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 640f));
            var titles = Need(popup, "Title_Container");
            var tr = (RectTransform)titles;
            Portrait(titles).Rect(tr.anchorMin, tr.anchorMax, tr.pivot, tr.anchoredPosition, new Vector2(tr.sizeDelta.x, 230f));
            var title = Need(titles, "Title");
            var t = (RectTransform)title;
            Portrait(title).Rect(t.anchorMin, t.anchorMax, t.pivot, new Vector2(0f, 72f), t.sizeDelta);
            Portrait(Need(titles, "Title_Text")).Rect(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, 40f), new Vector2(-24f, 40f)).Font(24f);
            foreach (Transform b in Need(popup, "Buttons_Container"))
            {
                var r = (RectTransform)b;
                Portrait(b).Rect(r.anchorMin, r.anchorMax, r.pivot, r.anchoredPosition, new Vector2(300f, 88f));
                var label = b.Find("Title_Text (TMP)");
                if (label)
                {
                    Portrait(label).Font(28f);
                    var e = label.GetComponent<ResponsiveElement>(); var s = e.Portrait; s.fontSizeMin = 20f; e.Portrait = s;
                }
            }
        }

        // ------------------------------------------------------------------ Club: members / applicants tables
        // The members and applicants tables keep their full desktop design in portrait (every column,
        // same sizes and spacing) and scroll sideways. The sub-screen becomes the viewport of a
        // horizontal ScrollRect whose content (Members_Table / Applicant_Table) holds the header,
        // divider and list; the list keeps its own vertical ScrollRect and hands sideways drags to the
        // table. On desktop the ScrollRect, mask and forwarder are off and the table fills the screen,
        // so nothing changes there.
        private const string ClubNavPanelPath = "Assets/_ProDomino/Prefabs/UI/ClubUI_NavPanel.prefab";
        private static readonly (string screen, string table, string list)[] ClubTables =
        {
            ("Members_SubScreen", "Members_Table", "Club_Name_List"),
            ("Applicant_SubScreen", "Applicant_Table", "Club_Applicant_List"),
        };

        private static void BuildClubTablesPrefab(Transform panel)
        {
            foreach (var (screenName, tableName, listName) in ClubTables)
            {
                var screen = Deep(panel, screenName);
                var table = screen.Find(tableName);
                if (!table)
                {
                    var go = new GameObject(tableName, typeof(RectTransform));
                    go.layer = screen.gameObject.layer;
                    table = go.transform;
                    table.SetParent(screen, false);
                    table.SetAsFirstSibling();
                    var r = (RectTransform)table;
                    r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f);
                    r.anchoredPosition = Vector2.zero; r.sizeDelta = Vector2.zero;
                    foreach (var n in new[] { "Container_Title", "Dividing_Line", listName })
                        Need(screen, n).SetParent(table, false);
                }

                // Columns that were set to DesktopOnly for phones are shown again.
                ResetPortraitTree(screen);
                var mask = GetOrAdd<RectMask2D>(screen);
                var scroll = GetOrAdd<ScrollRect>(screen);
                scroll.content = (RectTransform)table;
                scroll.viewport = (RectTransform)screen;
                scroll.horizontal = true; scroll.vertical = false;
                scroll.movementType = ScrollRect.MovementType.Elastic;
                scroll.inertia = true;
                scroll.scrollSensitivity = 30f;
                var forwarder = GetOrAdd<HorizontalDragForwarder>(Deep(table, "Club_Viewport"));
                scroll.enabled = false; mask.enabled = false; forwarder.enabled = false;
                GetOrAdd<ResponsiveElement>(screen).PortraitOnlyBehaviours = new Behaviour[] { scroll, mask, forwarder };
            }
        }

        private static void BuildClubTables(Transform home)
        {
            // Width the tables have on a 1920x1080 desktop canvas (rects are not laid out in a loaded
            // prefab). InnerScreen is sized at runtime to fill MiddleScreen_Scalable, so use the nearest
            // ancestor with a size.
            var subScreen = Need(home, "SubScreen");
            var canvasRoot = (RectTransform)home.root;
            var savedSize = canvasRoot.sizeDelta;
            canvasRoot.sizeDelta = new Vector2(1920f, 1080f);
            var width = 0f;
            for (var p = subScreen; p && width <= 0f; p = p.parent) width = ((RectTransform)p).rect.width;
            canvasRoot.sizeDelta = savedSize;
            var tableWidth = Mathf.Clamp(width, 1100f, 1800f);
            Debug.Log($"MOBILE_INFO club tables desktop width {width} -> portrait {tableWidth}");

            foreach (var (screenName, tableName, _) in ClubTables)
            {
                var screen = Need(subScreen, screenName);
                // Undo the earlier portrait column changes (hidden columns, moved / resized cells).
                ResetPortraitTree(screen);
                Portrait(Need(screen, tableName)).Rect(new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(tableWidth, 0f));
            }

            // The "Club Rank" members header label is not part of the desktop table (it sits on top of
            // "Joined On" and is hidden there), so keep it hidden on desktop as before and in portrait too.
            var rankLabel = Deep(Need(subScreen, "Members_SubScreen"), "Rank_Text (TMP)");
            Portrait(rankLabel).Show(ResponsiveElement.Visibility.PortraitOnly, true);
            rankLabel.GetComponent<ResponsiveElement>().DesktopOnlyBehaviours = new Behaviour[] { rankLabel.GetComponent<TMPro.TMP_Text>() };
        }

        // Every ResponsiveElement under root back to "no portrait override, always shown".
        private static void ResetPortraitTree(Transform root)
        {
            foreach (var e in root.GetComponentsInChildren<ResponsiveElement>(true)) Portrait(e.transform);
        }

        // ------------------------------------------------------------------ Help (Figma "Help")
        private static void BuildHelp(Transform root)
        {
            var main = Need(Deep(root, "Help_Screen"), "MainContent");
            Hero(Need(main, "Header_Card"));
            ScrollUnderHero(Need(main, "Scroll_View_Help"));
            // Rows are spawned at runtime from HelpAccordionItem.prefab (see BuildHelpItemPrefab);
            // the ones saved in the canvas are previews and get the same values.
            foreach (Transform item in Deep(main, "Content"))
                if (item.GetComponent<HelpAccordionItem>()) AccordionItem(item, "Answer_Container");
        }

        private static void BuildHelpItemPrefab()
        {
            var item = PrefabUtility.LoadPrefabContents(HelpItemPath);
            try
            {
                AccordionItem(item.transform, "Answer_Container");
                PrefabUtility.SaveAsPrefabAsset(item, HelpItemPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(item); }
        }

        // ------------------------------------------------------------------ Rules (Figma "Rules", "Rules/ block")
        private static void BuildRules(Transform root)
        {
            var main = Need(Deep(root, "LearnToolUI_NavPanel"), "MainContent");
            // Desktop insets the content 28 pt; on mobile the page margin already does that.
            StretchIn(main, 0f, 0f, 0f, 0f);
            Hero(Need(main, "Header_Card"));
            ScrollUnderHero(Need(main, "Scroll_View_Rules"));

            foreach (Transform item in Deep(main, "Content"))
            {
                if (!item.GetComponent<RulesAccordionItem>()) continue;
                AccordionItem(item, "Content_Container");
                var content = Need(item, "Content_Container");
                Portrait(content).Spacing(24f, new RectOffset(24, 24, 0, 32));

                // Expanded card: banner centred on top, description under it (side by side on desktop).
                var row = Need(content, "Banner_Description_Row");
                var stack = GetOrAdd<PortraitVerticalStack>(row);
                stack.enabled = false;
                Portrait(row);
                var re = row.GetComponent<ResponsiveElement>();
                re.PortraitOnlyBehaviours = new Behaviour[] { stack };
                re.DesktopOnlyBehaviours = new Behaviour[] { row.GetComponent<HorizontalLayoutGroup>() };

                var banner = Need(row, "Banner_Container");
                Portrait(banner).LayoutElement(new Vector2(332f, 166f), new Vector2(332f, 166f));
                var art = Need(banner, "Banner_Illustration");
                Portrait(art).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));
                // Height from the text itself (desktop pins it to the 120 px banner).
                Portrait(Need(row, "Description_Text")).LayoutElement(new Vector2(-1f, -1f), new Vector2(-1f, -1f)).Font(24f);
                Portrait(Need(content, "Rules_Text")).Font(24f);
            }
        }

        // ------------------------------------------------------------------ Settings (Figma "Settings")
        private static void BuildSettings(Transform root)
        {
            // 370x354 pt card, centred.
            var card = Deep(root, "SettingsController_Container");
            Portrait(card).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 708f));

            var close = Need(card, "CloseButton");
            TopRight(close, 24f, 24f, ToggleSize, ToggleSize);
            Portrait(Need(close, "Icon")).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f));

            Portrait(Need(card, "TitleText")).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -80f), new Vector2(-160f, 56f)).Font(48f);
            Portrait(Need(card, "SubtitleText")).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -150f), new Vector2(-220f, 68f)).Font(24f);

            // Volume card: 338x68 pt.
            var audio = Need(card, "AudioCard");
            TopIn(audio, 254f, 676f, 136f);
            var speaker = Need(audio, "SpeakerButton");
            CenterLeft(speaker, 36f, 64f, 64f);
            Portrait(Need(speaker, "Icon")).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            Portrait(Need(audio, "PercentageText")).Rect(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-32f, 0f), new Vector2(104f, 48f)).Font(32f);
            // Track from 60 to 272 pt inside the card. The fill and handle anchors belong to the Slider.
            var slider = Need(audio, "MasterSlider");
            Portrait(slider).Rect(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-6f, 0f), new Vector2(-252f, 48f));
            foreach (var bar in new[] { "Background", "Fill Area" })
                Portrait(Need(slider, bar)).Rect(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 40f));

            // "Learning to Play" and "EULA Agreement": full-width 48 pt buttons stacked, 12 pt apart.
            var actions = Need(card, "ActionsRow");
            TopIn(actions, 414f, 676f, 216f);
            Portrait(Need(actions, "LearningButton")).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0f, 96f));
            Portrait(Need(actions, "EulaButton")).Rect(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0f, 96f));
            foreach (var label in actions.GetComponentsInChildren<TMPro.TMP_Text>(true)) Portrait(label.transform).Font(32f);

            Portrait(Need(card, "VersionText")).Rect(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0f, 24f), new Vector2(400f, 32f)).Font(22f);
        }

        // ------------------------------------------------------------------ Notification (Figma "Notification")
        private static void BuildNotifications(Transform root)
        {
            // Desktop: a 440x760 drawer hanging from the bell. Mobile: a 370 pt panel under the
            // header with the page margins, down to the bottom of the screen. The panel hangs from the
            // bell's bottom-left corner (Build() puts the bell 160 from the right, 40..72 from the top
            // of the header), so the offset below lines its top-right corner up with the content area.
            var panel = Deep(root, "Pressed_NotifUI");
            const float bellLeft = 804f - 160f - 32f, bellBottom = HeaderTop + 32f + 32f;
            const float panelRight = 804f - PageMargin, panelTop = HeaderHeight + 24f;
            Portrait(panel).Rect(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 1),
                new Vector2(panelRight - bellLeft, -(panelTop - bellBottom)), new Vector2(804f - 2f * PageMargin, 1200f));
            GetOrAdd<PortraitFillToBottom>(panel);

            var header = Need(panel, "Drawer_Header");
            Row(header, 0f, 96f);
            CenterLeft(Need(header, "Bell_Icon"), 32f, 40f, 40f);
            Portrait(Need(header, "Title_Text")).Rect(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(14f, 0f), new Vector2(-196f, 0f)).Font(32f);
            var close = Need(header, "Close_Button");
            Portrait(close).Rect(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-28f, 0f), new Vector2(48f, 48f));
            Portrait(Need(close, "Icon")).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 20f));
            Portrait(Need(panel, "Drawer_Divider")).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -96f), new Vector2(-56f, 2f));

            var tabs = Need(panel, "Filter_Tabs");
            Portrait(tabs).Rect(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -116f), new Vector2(-56f, 64f)).Spacing(16f);
            foreach (var label in tabs.GetComponentsInChildren<TMPro.TMP_Text>(true)) Portrait(label.transform).Font(24f);

            // List: 12 pt side padding, cards 346 pt wide.
            StretchIn(Need(panel, "Scroll_View"), 24f, 24f, 196f, 24f);
            var content = Deep(Need(panel, "Scroll_View"), "Content");
            Portrait(content).Spacing(16f, new RectOffset(0, 0, 12, 12));
            foreach (var name in new[] { "Today_Section_Header", "Older_Section_Header" })
                Portrait(Need(content, name)).LayoutElement(new Vector2(-1f, 64f), new Vector2(-1f, 64f)).Font(32f);
            Portrait(Deep(panel, "Empty_Text")).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 64f)).Font(28f);
        }

        // ------------------------------------------------------------------ Party (Figma "Party Flow")
        private static void BuildParty(Transform root)
        {
            var panel = Deep(root, "PartyUI_NavPanel");
            // 12 pt padding inside the panel border.
            StretchIn(Deep(panel, "Scroll View"), 24f, 24f, 24f, 0f);
            var content = Deep(Deep(panel, "Scroll View"), "Content");
            Portrait(content).Spacing(40f, new RectOffset(0, 0, 0, 40));
            foreach (var (section, grid, height) in new[] { ("PartySection", "PartyCards", 209f), ("FriendsSection", "FriendCards", 186f) })
            {
                var s = Need(content, section);
                Portrait(s).Spacing(24f);
                var header = Need(s, "Header");
                Portrait(header).LayoutElement(new Vector2(-1f, 48f), new Vector2(-1f, 48f));
                TopLeftIn(Need(header, "Icon"), 0f, 4f, 40f, 40f);
                TopLeftIn(Need(header, "Text_Title"), 56f, 0f, 600f, 48f).Font(32f);
                Portrait(Need(s, grid)).Grid(new Vector2(CardCellWidth, Mathf.Round(height * CardScale)), new Vector2(CardGap, CardGap), 2);
            }
            var empty = Deep(panel, "Text_EmptyFriends");
            Portrait(empty).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 100f)).Font(28f);

            // PartyInviteConfirm_PopUp is sized by Build() (BuildPopups); not touched here.
        }

        // ------------------------------------------------------------------ Friends list (Figma "Friends List")
        private static void BuildFriendListPopup(Transform root)
        {
            var screen = Need(Deep(root, "FriendList_Popup"), "Screen");
            var header = Need(screen, "Header");
            TopLeftIn(header, 24f, 24f, 600f, 48f);
            TopLeftIn(Need(header, "Icon"), 0f, 4f, 40f, 40f);
            TopLeftIn(Need(header, "Text_Title"), 56f, 0f, 540f, 48f).Font(32f);
            StretchIn(Need(screen, "Scroll View"), 24f, 24f, 104f, 0f);

            var content = Deep(Need(screen, "Scroll View"), "Content");
            Portrait(content).Spacing(40f, new RectOffset(0, 0, 0, 40));
            // Empty state (Figma: 90 pt illustration, 22 pt title, 12 pt text).
            foreach (var name in new[] { "EmptyState", "PlayerNotFound" })
            {
                var block = Need(content, name);
                Portrait(block).Spacing(24f);
                Portrait(Need(block, "Illustration")).LayoutElement(new Vector2(184f, 184f), new Vector2(-1f, -1f));
                var texts = Need(block, "Texts");
                Portrait(texts).LayoutElement(new Vector2(692f, -1f), new Vector2(-1f, -1f)).Spacing(16f);
                Portrait(Need(texts, "Text_Title")).Font(44f);
                Portrait(Need(texts, "Text_Subtitle")).Font(24f);
            }
            // Search row: full width, 48 pt tall, 98 pt button.
            var search = Need(content, "SearchRow");
            Portrait(search).LayoutElement(new Vector2(692f, 96f), new Vector2(-1f, -1f)).Spacing(24f);
            Portrait(Need(search, "Button_Search")).LayoutElement(new Vector2(196f, -1f), new Vector2(196f, -1f));
            ScaleFonts(search, 1.6f);
            Portrait(Need(content, "Text_FirstMatchHint")).Font(24f);

            var players = Need(content, "PlayersSection");
            Portrait(Need(players, "Text_SectionTitle")).Font(32f);
            Portrait(Need(players, "PlayerCards")).Grid(new Vector2(CardCellWidth, Mathf.Round(234f * CardScale)), new Vector2(CardGap, CardGap), 2);
            Portrait(Need(Need(content, "FriendsSection"), "FriendCards")).Grid(new Vector2(CardCellWidth, Mathf.Round(186f * CardScale)), new Vector2(CardGap, CardGap), 2);
        }

        // ------------------------------------------------------------------ shared pieces
        private static void EditPrefab(string path, System.Action<Transform> edit)
        {
            var go = PrefabUtility.LoadPrefabContents(path);
            try { edit(go.transform); PrefabUtility.SaveAsPrefabAsset(go, path); }
            finally { PrefabUtility.UnloadPrefabContents(go); }
        }

        // Portrait: everything under root scaled by k (positions, sizes, fonts, layout sizes and
        // spacing), for fixed-offset card layouts drawn at desktop size. Children placed by a layout
        // group that sizes both axes keep their rects and only get their layout sizes scaled.
        private static void ScaleTree(Transform root, float k, bool includeRoot = false)
        {
            foreach (var t in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (t == root && !includeRoot) continue;
                var p = Portrait(t);
                // A parent layout group sets the position and the axes it controls; the rest stays ours.
                if (!(t.parent && t.parent.TryGetComponent<LayoutGroup>(out var group) && ControlsBothAxes(group) &&
                      !(t.TryGetComponent<LayoutElement>(out var ign) && ign.ignoreLayout)))
                    p.Rect(t.anchorMin, t.anchorMax, t.pivot, t.anchoredPosition * k, t.sizeDelta * k);
                if (t.TryGetComponent<TMPro.TMP_Text>(out var text))
                {
                    var e = t.GetComponent<ResponsiveElement>();
                    var s = e.Portrait;
                    s.fontSize = text.fontSize * k; s.fontSizeMax = text.fontSizeMax * k; s.fontSizeMin = text.fontSizeMin * k;
                    e.Portrait = s;
                    e.OverriddenParts |= ResponsiveElement.Parts.FontSize;
                }
                if (t.TryGetComponent<LayoutElement>(out var le))
                    p.LayoutElement(Scale(new Vector2(le.preferredWidth, le.preferredHeight), k), Scale(new Vector2(le.minWidth, le.minHeight), k));
                if (t.TryGetComponent<HorizontalOrVerticalLayoutGroup>(out var lg))
                    p.Spacing(lg.spacing * k, new RectOffset(Mathf.RoundToInt(lg.padding.left * k), Mathf.RoundToInt(lg.padding.right * k),
                        Mathf.RoundToInt(lg.padding.top * k), Mathf.RoundToInt(lg.padding.bottom * k)));
            }
        }

        private static bool ControlsBothAxes(LayoutGroup g) =>
            g is GridLayoutGroup || (g is HorizontalOrVerticalLayoutGroup h && h.childControlWidth && h.childControlHeight);

        // -1 means "not set" on a LayoutElement and stays -1.
        private static Vector2 Scale(Vector2 v, float k) => new(v.x < 0f ? v.x : v.x * k, v.y < 0f ? v.y : v.y * k);

        // ------------------------------------------------------------------ shared pieces (screens)
        // Page hero card (title + subtitle over the domino watermark).
        private static void Hero(Transform card)
        {
            Row(card, 0f, HeroHeight);
            // Figma: a small, faint domino cluster in the top-left corner.
            Portrait(Need(card, "Watermark")).Rect(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(150f, 150f));
            Portrait(Need(card, "TitleText")).Rect(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(-48f, 60f)).Font(48f);
            Portrait(Need(card, "SubtitleText")).Rect(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(540f, 64f)).Font(24f);
        }

        private static void ScrollUnderHero(Transform scroll)
        {
            StretchIn(scroll, 0f, 0f, HeroHeight + AccordionGap, 0f);
            Portrait(Deep(scroll, "Content")).Spacing(AccordionGap, new RectOffset(0, 0, 0, 40));
        }

        // Help / Rules accordion row: 62 pt header, 16 pt title, 32 pt +/- button with 12 pt insets.
        private static void AccordionItem(Transform item, string bodyName)
        {
            var header = Need(item, "Header_Row");
            Portrait(header).LayoutElement(new Vector2(-1f, AccordionRow), new Vector2(-1f, AccordionRow));
            StretchIn(Need(header, "Title_Text"), 24f, ToggleSize + 48f, 0f, 0f).Font(32f);
            var toggle = Need(header, "Toggle_Button");
            Portrait(toggle).Rect(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24f, 0f), new Vector2(ToggleSize, ToggleSize));
            Portrait(Need(toggle, "Icon_Text")).Font(40f);

            var body = Need(item, bodyName);
            if (bodyName != "Answer_Container") return;
            Portrait(body).Spacing(0f, new RectOffset(24, (int)ToggleSize + 48, 0, 28));
            Portrait(Need(body, "Answer_Text")).Font(24f);
        }
    }
}
