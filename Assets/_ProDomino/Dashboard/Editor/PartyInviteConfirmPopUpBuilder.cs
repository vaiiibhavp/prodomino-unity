using System.Linq;
using ProDomino.FriendSystem;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static ProDomino.Dashboard.Editor.PdUiKit;

namespace ProDomino.Dashboard.Editor
{
    /// <summary>
    /// Builds the "Send invitation to {friend} for join the party!!" confirmation popup inside
    /// Form_party_Screen (PartyUI_NavPanel) and FriendList_PopUp (FriendList_Popup) and assigns it to their PartyController,
    /// so the friend card's "Invite to Party" asks first and only the popup button sends the invitation.
    /// Safe to run again: the previous popup is replaced.
    /// </summary>
    public static class PartyInviteConfirmPopUpBuilder
    {
        // Both screens show FriendCard with "Invite to Party", each with its own PartyController
        private static readonly string[] ScreenPaths =
        {
            "Assets/_ProDomino/FriendSystem/Prefabs/Form_party_Screen.prefab", // PartyUI_NavPanel
            "Assets/_ProDomino/FriendSystem/Prefabs/FriendList_PopUp.prefab",  // FriendList_Popup
        };
        private const string PanelBgPath = "Assets/_ProDomino/_UI/Club/Component 3 (2).png";
        private const string CloseIconPath = "Assets/_ProDomino/_UI/Club/Create your Club/Frame 2121453794.png";
        private const string GoldBtnPath = GeneratedDir + "/FriendList_GoldBtn.png";
        private const string CirclePath = GeneratedDir + "/FriendList_Circle.png";
        private const string AvatarRingPath = GeneratedDir + "/FriendList_AvatarRing.png";
        private const string BadgePath = "Assets/_ProDomino/_UI/Club/chat/1.png";
        private const string DefaultAvatarPath = "Assets/_ProDomino/_Art/Avatars/Man_Avatar_1.png";
        private const string PopUpName = "PartyInviteConfirm_PopUp";

        // Panel size; the layout below is measured on the 440x297 design (top-left origin) and scaled to it
        private const float PanelWidth = 880f;
        private const float PanelHeight = 531f;
        private const float S = PanelHeight / 297f; // vertical positions, element sizes and font sizes
        private const float W = PanelWidth / 440f;  // horizontal spans (text and button widths)

        [MenuItem("ProDomino/Dashboard/Build Party Invite Confirm PopUp")]
        public static void Apply()
        {
            var panelBg = LoadSprite(PanelBgPath);
            var closeIcon = LoadSprite(CloseIconPath);
            var goldBtn = LoadSprite(GoldBtnPath);
            var circle = LoadSprite(CirclePath);
            var avatarRing = LoadSprite(AvatarRingPath);
            var badge = LoadSprite(BadgePath);
            var defaultAvatar = LoadSprite(DefaultAvatarPath);
            Require(panelBg, PanelBgPath);
            Require(closeIcon, CloseIconPath);
            Require(goldBtn, GoldBtnPath);
            Require(circle, CirclePath);
            Require(avatarRing, AvatarRingPath);
            Require(badge, BadgePath);
            Require(defaultAvatar, DefaultAvatarPath);

            foreach (var screenPath in ScreenPaths)
                Build(screenPath, panelBg, closeIcon, goldBtn, circle, avatarRing, badge, defaultAvatar);

            AssetDatabase.SaveAssets();
            Debug.Log("[PartyInviteConfirmPopUpBuilder] Done.");
        }

        private static void Build(string screenPath, Sprite panelBg, Sprite closeIcon, Sprite goldBtn, Sprite circle,
            Sprite avatarRing, Sprite badge, Sprite defaultAvatar)
        {
            var root = PrefabUtility.LoadPrefabContents(screenPath);
            try
            {
                var controller = root.GetComponent<PartyController>();
                Require(controller, $"PartyController on {screenPath}");

                var old = root.transform.Find(PopUpName);
                if (old) Object.DestroyImmediate(old.gameObject);

                // Full-screen layer: dims the party screen and closes the popup when clicked
                var popUp = NewRect(PopUpName, root.transform);
                Stretch(popUp);
                popUp.SetAsLastSibling();
                popUp.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                var group = popUp.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
                var dim = popUp.gameObject.AddComponent<Image>();
                dim.color = new Color(0f, 0f, 0f, 0.6f); dim.raycastTarget = true;
                var backdrop = popUp.gameObject.AddComponent<Button>();
                backdrop.transition = Selectable.Transition.None;
                NoNavigation(backdrop);

                // Panel
                var panel = NewRect("Panel", popUp);
                panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
                panel.anchoredPosition = Vector2.zero;
                panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);
                var panelImg = panel.gameObject.AddComponent<Image>();
                panelImg.sprite = panelBg; panelImg.type = Image.Type.Simple; panelImg.raycastTarget = true; // eats clicks so only the backdrop closes

                // Close (X), top right
                var close = MakeImage(panel, "Button_Close", closeIcon, Color.white, Image.Type.Simple).GetComponent<Image>();
                close.raycastTarget = true; close.preserveAspect = true;
                var closeRt = close.rectTransform;
                closeRt.anchorMin = closeRt.anchorMax = closeRt.pivot = new Vector2(1f, 1f);
                closeRt.anchoredPosition = new Vector2(-10f * W, -11f * S);
                closeRt.sizeDelta = new Vector2(25f * S, 25f * S);
                var closeButton = close.gameObject.AddComponent<Button>();
                NeutralTint(close.transform, close);
                NoNavigation(closeButton);

                // Avatar: circular picture with a gold ring
                var avatarHolder = NewRect("Avatar", panel);
                TLCentered(avatarHolder, 55f * S, 70f * S, 70f * S);
                var maskImg = MakeImage(avatarHolder, "Mask", circle, Color.white, Image.Type.Simple).GetComponent<Image>();
                var maskRt = maskImg.rectTransform; Stretch(maskRt);
                maskRt.offsetMin = new Vector2(4f * S, 4f * S); maskRt.offsetMax = new Vector2(-4f * S, -4f * S);
                maskImg.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                var avatar = MakeImage(maskImg.transform, "Image_Avatar", defaultAvatar, Color.white, Image.Type.Simple).GetComponent<Image>();
                avatar.preserveAspect = true;
                Stretch(avatar.rectTransform);
                var ring = MakeImage(avatarHolder, "Avatar_Ring", avatarRing, Color.white, Image.Type.Simple).GetComponent<RectTransform>();
                Stretch(ring);

                // Gold shield badge overlapping the bottom of the avatar
                var badgeImg = MakeImage(panel, "Badge", badge, Color.white, Image.Type.Simple).GetComponent<Image>();
                badgeImg.preserveAspect = true;
                TLCentered(badgeImg.rectTransform, 101f * S, 28f * S, 28f * S);

                // Title and subtitle
                var title = MakeText(panel, "Text_Title", "Send invitation to Robert\nfor join the party!!", Bold, 20f * S, Color.white);
                title.alignment = TextAlignmentOptions.Center;
                title.textWrappingMode = TextWrappingModes.Normal;
                title.lineSpacing = -4f;
                // Long friend names shrink to fit instead of spilling onto the badge or subtitle
                title.enableAutoSizing = true;
                title.fontSizeMax = 20f * S; title.fontSizeMin = 12f * S;
                title.overflowMode = TextOverflowModes.Ellipsis;
                TopStretched(title.rectTransform, 132f * S, 20f * W, 51.5f * S);

                var subtitle = MakeText(panel, "Text_Subtitle", "Once accepted, you'll be able to play game.", Regular, 10f * S, TextMuted);
                subtitle.alignment = TextAlignmentOptions.Center;
                subtitle.enableAutoSizing = true;
                subtitle.fontSizeMax = 10f * S; subtitle.fontSizeMin = 7f * S;
                subtitle.overflowMode = TextOverflowModes.Ellipsis;
                TopStretched(subtitle.rectTransform, 187f * S, 20f * W, 14.5f * S);

                // Send Invitation, the only control that sends the request
                var sendImg = MakeImage(panel, "Button_SendInvitation", goldBtn, Color.white, Image.Type.Sliced).GetComponent<Image>();
                sendImg.raycastTarget = true;
                TLCentered(sendImg.rectTransform, 219f * S, 360f * W, 30f * S);
                var sendButton = sendImg.gameObject.AddComponent<Button>();
                NeutralTint(sendImg.transform, sendImg);
                NoNavigation(sendButton);
                var sendText = MakeText(sendImg.transform, "Text", "Send Invitation", SemiBold, 13f * S, OnAccent);
                sendText.alignment = TextAlignmentOptions.Center;
                Stretch(sendText.rectTransform);

                // Popup component
                var popUpComp = popUp.gameObject.AddComponent<PartyInviteConfirmPopUp>();
                var so = new SerializedObject(popUpComp);
                so.FindProperty("canvasGroup").objectReferenceValue = group;
                so.FindProperty("titleLabel").objectReferenceValue = title;
                so.FindProperty("avatarImage").objectReferenceValue = avatar;
                so.FindProperty("defaultAvatarSprite").objectReferenceValue = defaultAvatar;
                so.FindProperty("sendInvitationButton").objectReferenceValue = sendButton;
                so.FindProperty("closeButton").objectReferenceValue = closeButton;
                so.FindProperty("backdropButton").objectReferenceValue = backdrop;
                so.ApplyModifiedPropertiesWithoutUndo();

                var cso = new SerializedObject(controller);
                cso.FindProperty("partyInviteConfirmPopUp").objectReferenceValue = popUpComp;
                cso.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, screenPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Sprite LoadSprite(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name).FirstOrDefault();

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        // Top-anchored, stretched across the panel with side insets, so text follows the panel width (portrait shrinks it)
        private static void TopStretched(RectTransform rt, float y, float inset, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            rt.sizeDelta = new Vector2(-2f * inset, h);
        }

        private static void NoNavigation(Selectable selectable)
        {
            var nav = selectable.navigation; nav.mode = Navigation.Mode.None; selectable.navigation = nav;
        }
    }
}
