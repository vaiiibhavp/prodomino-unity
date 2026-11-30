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

            if (profileImage)
                profileImage.sprite = this.profileIcon;
            else
                Debug.LogWarning("Profile image is not assigned in MessageChatContainer.");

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
        /// Visual only: own messages use an outlined frame, other players' messages use a filled bubble sized to the text.
        /// </summary>
        private void ApplyStyle(bool isOwnMessage)
        {
            if (ownMessageFrame)
                ownMessageFrame.SetActive(isOwnMessage);

            if (bubbleImage)
                bubbleImage.enabled = !isOwnMessage;

            if (userNameText)
                userNameText.color = isOwnMessage ? ownUserNameColor : otherUserNameColor;

            if (bubbleLayout && MessageText)
            {
                float maxTextWidth = Mathf.Max(0f, bubbleMaxWidth - bubbleHorizontalPadding);
                float textWidth = MessageText.GetPreferredValues(message, maxTextWidth, 0f).x;
                bubbleLayout.preferredWidth = isOwnMessage
                    ? bubbleMaxWidth
                    : Mathf.Min(textWidth + bubbleHorizontalPadding, bubbleMaxWidth);
            }
        }

        public void SendBanToPlayerInChat()
        {
            onSendBanToPlayer?.Invoke(FromClientID);
        }
    }
}
