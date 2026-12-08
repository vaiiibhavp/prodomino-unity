using UnityEngine;
using TMPro;
using System;
using UnityEngine.UI;

namespace ProDomino.Shared
{
    public class MessageChatContainer : MonoBehaviour
    {
        [SerializeField] private Image profileImage;
        [SerializeField] private TMP_Text userNameText;
        [SerializeField] private TMP_Text timeStampText;
        [SerializeField] private TMP_Text MessageText;

        [Header("Style")]
        [SerializeField] private Image bubbleImage;
        [SerializeField] private LayoutElement bubbleLayout;
        [SerializeField] private GameObject ownMessageFrame;
        [SerializeField] private Color otherUserNameColor = Color.white;
        [SerializeField] private Color ownUserNameColor = new Color(0.98f, 0.73f, 0.16f, 1f);
        [SerializeField] private float bubbleHorizontalPadding = 28f;
        [SerializeField] private float bubbleMaxWidth = 272f;

        [Header("Layout")]
        [Tooltip("Top row: avatar + name (other players' messages).")]
        [SerializeField] private RectTransform headerRow;
        [Tooltip("Bottom row: timestamp, spacer, then avatar + name for own messages.")]
        [SerializeField] private RectTransform footerRow;
        [SerializeField] private RectTransform avatarRoot;
        [SerializeField] private LayoutElement userNameLayout;

        private Sprite profileIcon;
        private string fromPlayerName;
        private string timeStamp;
        private string message;

        private Action<int> onSendBanToPlayer = null;

        public int FromClientID { get; private set; } = -1;
        public int ToClientID { get; private set; } = -1;
        public string FromPlayerID { get; private set; }

        public void SetMessageData
            (int fromClientID, 
            int toClientID,
            string fromPlayerID,
            string fromPlayerName,
            string timeStamp, 
            string message, 
            Sprite profileIcon,
            Action<int> SendBanToPlayerAction)
        {
            FromClientID = fromClientID;
            ToClientID = toClientID;
            FromPlayerID = fromPlayerID;

            this.profileIcon = profileIcon;
            this.fromPlayerName = fromPlayerName;
            this.timeStamp = timeStamp;
            this.message = message;

            if (fromClientID != toClientID)
                onSendBanToPlayer = SendBanToPlayerAction;

            SetProfileIcon(profileIcon);

            if (userNameText)
                userNameText.text = this.fromPlayerName;
            else
                Debug.LogWarning("User name text is not assigned in MessageChatContainer.");

            if (timeStampText)
                timeStampText.text = this.timeStamp;
            else
                Debug.LogWarning("Time stamp text is not assigned in MessageChatContainer.");

            if (MessageText)
                MessageText.text = this.message;
            else
                Debug.LogWarning("Message text is not assigned in MessageChatContainer.");

            ApplyStyle(fromClientID == toClientID);
        }

        /// <summary>
        /// Visual only: all messages (own and other players') use the frame; the bubble image stays off.
        /// </summary>
        private void ApplyStyle(bool isOwnMessage)
        {
            if (ownMessageFrame)
                ownMessageFrame.SetActive(true);

            if (bubbleImage)
                bubbleImage.enabled = false;

            if (userNameText)
                userNameText.color = isOwnMessage ? ownUserNameColor : otherUserNameColor;

            ApplyLayout(isOwnMessage);

            if (bubbleLayout && MessageText)
            {
                float maxTextWidth = Mathf.Max(0f, bubbleMaxWidth - bubbleHorizontalPadding);
                float textWidth = MessageText.GetPreferredValues(message, maxTextWidth, 0f).x;
                bubbleLayout.preferredWidth = isOwnMessage
                    ? bubbleMaxWidth
                    : Mathf.Min(textWidth + bubbleHorizontalPadding, bubbleMaxWidth);
            }
        }

        /// <summary>
        /// Other players: avatar + name in the header above the message.
        /// Own messages: header hidden; avatar + name sit at the right end of the footer, after the timestamp.
        /// </summary>
        private void ApplyLayout(bool isOwnMessage)
        {
            if (!headerRow || !footerRow || !avatarRoot || !userNameText)
                return;

            RectTransform nameRoot = userNameText.rectTransform;

            if (isOwnMessage)
            {
                avatarRoot.SetParent(footerRow, false);
                nameRoot.SetParent(footerRow, false);
                avatarRoot.SetAsLastSibling();
                nameRoot.SetAsLastSibling();
                headerRow.gameObject.SetActive(false);
            }
            else
            {
                avatarRoot.SetParent(headerRow, false);
                nameRoot.SetParent(headerRow, false);
                avatarRoot.SetSiblingIndex(0);
                nameRoot.SetSiblingIndex(1);
                headerRow.gameObject.SetActive(true);
            }

            // In the footer the name hugs its text so the avatar stays next to it on the right.
            if (userNameLayout)
                userNameLayout.flexibleWidth = isOwnMessage ? 0f : 1f;
        }

        /// <summary>
        /// Shows the sender's profile photo. A null sprite keeps the avatar's current image instead of blanking it.
        /// </summary>
        public void SetProfileIcon(Sprite icon)
        {
            if (!profileImage)
            {
                Debug.LogWarning("Profile image is not assigned in MessageChatContainer.");
                return;
            }

            if (!icon)
                return;

            profileIcon = icon;
            profileImage.sprite = icon;
        }

        public void SendBanToPlayerInChat()
        {
            onSendBanToPlayer?.Invoke(FromClientID);
        }
    }
}
