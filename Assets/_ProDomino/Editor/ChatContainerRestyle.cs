using System.Linq;
using ProDomino.RelayMultiplayer;
using ProDomino.Shared;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProDomino.EditorTools
{
    /// <summary>
    /// One-shot restyle of the in-game chat (Chat_Container + Message_Chat_Container prefabs) to the reference design.
    /// Safe to run more than once: every step sets absolute values and reuses objects it created before.
    /// </summary>
    public static class ChatContainerRestyle
    {
        const string ChatPrefab = "Assets/_ProDomino/RelayMultiplayer/Prefabs/Chat_Container.prefab";
        const string MessagePrefab = "Assets/_ProDomino/Prefabs/UI/Message_Chat_Container.prefab";
        const string SemiBoldFont = "Assets/_ProDomino/_UI/Fonts/Poppins-SemiBold SDF.asset";
        const string CircleSprite = "Assets/_ProDomino/_UI/Container/Circle_Base.png";
        const string LineSprite = "Assets/_ProDomino/_UI/Container/Square_Line.png";
        const string ChevronSprite = "Assets/_ProDomino/_UI/Icons/Icons_Base_64/Arrow_Button.png";

        static readonly Color Orange = new Color(1f, 0.776f, 0.318f, 1f);
        static readonly Color MutedText = new Color(0.725f, 0.741f, 0.784f, 1f);
        static readonly Color SlotGrey = new Color(0.33f, 0.35f, 0.40f, 1f);
        static readonly Color PanelDark = new Color(0.043f, 0.055f, 0.102f, 1f);
        static readonly Color TabDark = new Color(0.067f, 0.078f, 0.125f, 1f);
        static readonly Color BorderGrey = new Color(0.165f, 0.184f, 0.235f, 1f);

        public const float TitleFontSize = 22f;
        public const float TitleIconSize = 26f;
        public const float ChatPanelAspect = 0.86f;
        public const float MessageSpacing = 16f;
        public const float MessageFontSize = 16f;

        [MenuItem("Tools/Chat UI/Apply Reference Style")]
        public static void Apply()
        {
            RestyleChatContainer();
            RestyleMessage();
            AssetDatabase.SaveAssets();
            Debug.Log("Chat UI restyled");
        }

        static void RestyleChatContainer()
        {
            var root = PrefabUtility.LoadPrefabContents(ChatPrefab);
            try
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SemiBoldFont);
                var circle = LoadSprite(CircleSprite);

                // Section titles ("Players" / "Chats"): slightly smaller text and icon.
                foreach (var titleName in new[] { "Title", "Chats_Title" })
                {
                    var title = Find(root.transform, titleName);
                    if (!title) { Debug.LogError("Missing " + titleName); continue; }
                    var text = title.Find("Text (TMP)")?.GetComponent<TMP_Text>();
                    if (text) text.fontSize = TitleFontSize;
                    var icon = title.Find("Chat_Icon") as RectTransform;
                    if (icon) icon.sizeDelta = new Vector2(TitleIconSize, TitleIconSize);
                }

                RestyleCollapseTab(root.transform);

                RestyleChatPanel(root.transform);

                // Player rows: show the score next to the rank and the three badge slots.
                foreach (var entry in root.GetComponentsInChildren<LobbyChatEntry>(true))
                {
                    var score = Find(entry.transform, "Text_RankScoreDisplay (TMP)");
                    if (score)
                    {
                        score.gameObject.SetActive(true);
                        var rt = (RectTransform)score;
                        rt.anchorMin = new Vector2(0.36f, 0f);
                        rt.anchorMax = new Vector2(1f, 1f);
                        rt.offsetMin = rt.offsetMax = Vector2.zero;
                        var tmp = score.GetComponent<TMP_Text>();
                        tmp.text = "0";
                        if (font) tmp.font = font;
                        // Auto-size stays on: MainSceneDomDemo overrides m_fontSize with a stale 7.95, which auto-size recomputes.
                        tmp.enableAutoSizing = true;
                        tmp.fontSizeMin = 10f;
                        tmp.fontSizeMax = 14f;
                        tmp.fontSize = 14f;
                        tmp.fontStyle = FontStyles.Normal;
                        tmp.alignment = TextAlignmentOptions.MidlineLeft;
                        tmp.color = Color.white;
                    }

                    var badges = Find(entry.transform, "Achievement_Container");
                    if (badges)
                    {
                        badges.gameObject.SetActive(true);
                        foreach (Transform slot in badges)
                            if (slot.TryGetComponent(out Image slotImage))
                                slotImage.color = SlotGrey;
                    }
                }

                BuildChatAvatarGroup(root, circle);

                PrefabUtility.SaveAsPrefabAsset(root, ChatPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Chat area: taller so it reaches the bottom of the panel, input pinned to the bottom at a fixed height,
        /// messages list above it, and tighter spacing between messages.
        /// </summary>
        static void RestyleChatPanel(Transform root)
        {
            var panel = Find(root, "Chat_Panel");
            if (!panel) { Debug.LogError("Missing Chat_Panel"); return; }

            if (panel.TryGetComponent(out AspectRatioFitter fitter) && fitter.aspectMode == AspectRatioFitter.AspectMode.WidthControlsHeight)
                fitter.aspectRatio = ChatPanelAspect;
            else
                Debug.LogWarning("Chat_Panel aspect fitter is not WidthControlsHeight; height left unchanged.");

            if (Find(panel, "Chat_Input_Area") is RectTransform input)
            {
                input.anchorMin = new Vector2(0.01f, 0f);
                input.anchorMax = new Vector2(0.99f, 0f);
                input.pivot = new Vector2(0.5f, 0f);
                input.anchoredPosition = new Vector2(0f, 6f);
                input.sizeDelta = new Vector2(0f, 43f);
            }

            if (Find(panel, "Chat_Viewport") is RectTransform viewport)
            {
                viewport.anchorMin = new Vector2(0.01f, 0f);
                viewport.anchorMax = new Vector2(0.99f, 1f);
                viewport.offsetMin = new Vector2(0f, 58f);
                viewport.offsetMax = Vector2.zero;
            }

            if (Find(panel, "EmojisPanel") is RectTransform emojis)
            {
                emojis.anchorMin = new Vector2(0.01f, 0f);
                emojis.anchorMax = new Vector2(0.99f, 0f);
                emojis.pivot = new Vector2(0.5f, 0f);
                emojis.anchoredPosition = new Vector2(0f, 58f);
                emojis.sizeDelta = new Vector2(0f, 86f);
            }

            if (Find(panel, "Content") is Transform content && content.TryGetComponent(out VerticalLayoutGroup messagesLayout))
                messagesLayout.spacing = MessageSpacing;
        }

        /// <summary>Turns the close (X) button into the reference's "»" tab on the panel's left edge. Its click still hides the chat.</summary>
        static void RestyleCollapseTab(Transform root)
        {
            var tab = Find(root, "CloseButton") as RectTransform;
            if (!tab) { Debug.LogError("Missing CloseButton"); return; }

            tab.SetParent(root, false);
            tab.SetAsLastSibling();
            tab.anchorMin = tab.anchorMax = new Vector2(0f, 1f);
            tab.pivot = new Vector2(0.5f, 1f);
            tab.anchoredPosition = new Vector2(0f, -36f);
            tab.sizeDelta = new Vector2(30f, 44f);
            if (tab.TryGetComponent(out Image tabImage)) tabImage.color = TabDark;

            var border = Child(tab, "Tab_Border");
            border.SetAsFirstSibling();
            Stretch(border, 0f);
            var borderImage = GetOrAdd<Image>(border);
            borderImage.sprite = LoadSprite(LineSprite);
            borderImage.type = Image.Type.Sliced;
            borderImage.color = BorderGrey;
            borderImage.raycastTarget = false;

            var chevron = LoadSprite(ChevronSprite);
            var first = tab.Find("Icon") as RectTransform;
            var second = Child(tab, "Icon_2");
            foreach (var (icon, xMin) in new[] { (first, 0.16f), (second, 0.40f) })
            {
                if (!icon) continue;
                icon.anchorMin = new Vector2(xMin, 0.36f);
                icon.anchorMax = new Vector2(xMin + 0.42f, 0.64f);
                icon.offsetMin = icon.offsetMax = Vector2.zero;
                icon.localScale = new Vector3(-1f, 1f, 1f); // Arrow_Button points left; mirror it to point right.
                var image = GetOrAdd<Image>(icon);
                image.sprite = chevron;
                image.color = new Color(0.85f, 0.87f, 0.9f, 1f);
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
        }

        /// <summary>Three overlapping avatars at the right of the "Chats" title, filled at runtime by LobbyChatManager.</summary>
        static void BuildChatAvatarGroup(GameObject root, Sprite circle)
        {
            var chatsTitle = Find(root.transform, "Chats_Title");
            if (!chatsTitle) return;

            var group = Child(chatsTitle, "Avatar_Group");
            group.anchorMin = group.anchorMax = new Vector2(1f, 0.5f);
            group.pivot = new Vector2(1f, 0.5f);
            group.anchoredPosition = Vector2.zero;
            group.sizeDelta = new Vector2(80f, 30f);
            var layout = GetOrAdd<HorizontalLayoutGroup>(group);
            layout.spacing = -10f;
            layout.childAlignment = TextAnchor.MiddleRight;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            var placeholder = root.GetComponentsInChildren<LobbyChatEntry>(true)
                .Select(e => Find(e.transform, "Avatar")?.GetComponent<Image>()?.sprite)
                .FirstOrDefault(s => s);

            var faces = new Image[3];
            for (int i = 0; i < faces.Length; i++)
            {
                var slot = Child(group, "Avatar_" + (i + 1));
                slot.sizeDelta = new Vector2(30f, 30f);
                var ring = GetOrAdd<Image>(slot);
                ring.sprite = circle;
                ring.color = PanelDark;
                ring.raycastTarget = false;

                var mask = Child(slot, "Image_Mask");
                Stretch(mask, 2f);
                var maskImage = GetOrAdd<Image>(mask);
                maskImage.sprite = circle;
                maskImage.raycastTarget = false;
                GetOrAdd<Mask>(mask).showMaskGraphic = true;

                var face = Child(mask, "Avatar");
                Stretch(face, 0f);
                faces[i] = GetOrAdd<Image>(face);
                if (placeholder) faces[i].sprite = placeholder;
                faces[i].raycastTarget = false;
            }

            var manager = root.GetComponentInChildren<LobbyChatManager>(true);
            var so = new SerializedObject(manager);
            var prop = so.FindProperty("chatHeaderAvatars");
            if (prop == null) { Debug.LogError("LobbyChatManager.chatHeaderAvatars not found (scripts not recompiled?)"); return; }
            prop.arraySize = faces.Length;
            for (int i = 0; i < faces.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = faces[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void RestyleMessage()
        {
            var root = PrefabUtility.LoadPrefabContents(MessagePrefab);
            try
            {
                var message = root.GetComponent<MessageChatContainer>();
                var so = new SerializedObject(message);
                so.FindProperty("otherUserNameColor").colorValue = MutedText;
                so.ApplyModifiedPropertiesWithoutUndo();

                var header = Find(root.transform, "Header") as RectTransform;
                if (header && header.TryGetComponent(out HorizontalLayoutGroup headerLayout))
                    headerLayout.childAlignment = TextAnchor.MiddleLeft;

                var avatar = Find(root.transform, "Avatar_Container_Circle") as RectTransform;
                if (avatar)
                {
                    avatar.sizeDelta = new Vector2(24f, 24f);
                    if (avatar.TryGetComponent(out LayoutElement avatarLayout))
                        avatarLayout.preferredWidth = avatarLayout.preferredHeight = 24f;
                }

                var userName = Find(root.transform, "Username_Text (TMP)")?.GetComponent<TMP_Text>();
                if (userName) userName.fontSize = 16f;

                var messageText = Find(root.transform, "Message_Text (TMP)")?.GetComponent<TMP_Text>();
                if (messageText) messageText.fontSize = MessageFontSize;

                var timestamp = root.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name.StartsWith("Timestamp_Text"));
                if (timestamp)
                {
                    timestamp.color = Orange;
                    timestamp.fontStyle = FontStyles.Normal;
                }

                // "•••" options marker at the right end of other players' header row (the header is hidden for own messages).
                if (header)
                {
                    var more = Child(header, "More_Dots");
                    more.SetAsLastSibling();
                    more.sizeDelta = new Vector2(24f, 30f);
                    var moreLayout = GetOrAdd<LayoutElement>(more);
                    moreLayout.minWidth = moreLayout.preferredWidth = 24f;
                    moreLayout.flexibleWidth = 0f;
                    var dotsLayout = GetOrAdd<HorizontalLayoutGroup>(more);
                    dotsLayout.spacing = 3f;
                    dotsLayout.childAlignment = TextAnchor.MiddleRight;
                    dotsLayout.childControlWidth = dotsLayout.childControlHeight = false;
                    dotsLayout.childForceExpandWidth = dotsLayout.childForceExpandHeight = false;
                    var circle = LoadSprite(CircleSprite);
                    for (int i = 0; i < 3; i++)
                    {
                        var dot = Child(more, "Dot_" + (i + 1));
                        dot.sizeDelta = new Vector2(4f, 4f);
                        var dotImage = GetOrAdd<Image>(dot);
                        dotImage.sprite = circle;
                        dotImage.color = Orange;
                        dotImage.raycastTarget = false;
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, MessagePrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Sprite LoadSprite(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = Find(c, name);
                if (r) return r;
            }
            return null;
        }

        static RectTransform Child(Transform parent, string name)
        {
            var existing = parent.Find(name) as RectTransform;
            if (existing) return existing;
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            rt.localScale = Vector3.one;
        }

        static T GetOrAdd<T>(Component c) where T : Component =>
            c.TryGetComponent(out T existing) ? existing : c.gameObject.AddComponent<T>();
    }
}
