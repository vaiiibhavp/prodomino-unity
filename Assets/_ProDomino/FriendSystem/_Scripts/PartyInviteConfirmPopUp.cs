using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProDomino.FriendSystem
{
    /// <summary>
    /// Asks the player to confirm a party invitation before it is sent to a friend.
    /// The invitation itself stays in <see cref="PartyController"/>; this popup only runs the confirm callback.
    /// </summary>
    public class PartyInviteConfirmPopUp : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private Image avatarImage;
        [SerializeField] private Sprite defaultAvatarSprite;
        [SerializeField] private Button sendInvitationButton;
        [SerializeField] private Button closeButton;
        [Tooltip("Optional: clicking the dimmed area around the panel closes the popup.")]
        [SerializeField] private Button backdropButton;
        [SerializeField] private string titleFormat = "Send invitation to {0}\nfor join the party!!";

        private Action onConfirm;

        internal bool IsVisible => canvasGroup && canvasGroup.alpha > 0f;

        private void Awake()
        {
            if (sendInvitationButton)
                sendInvitationButton.onClick.AddListener(OnPressSendInvitation);
            if (closeButton)
                closeButton.onClick.AddListener(Hide);
            if (backdropButton)
                backdropButton.onClick.AddListener(Hide);

            SetVisible(false);
        }

        /// <summary>
        /// Shows the popup for a friend; <paramref name="onConfirm"/> runs only when the send button is pressed.
        /// </summary>
        internal void Show(string friendName, Sprite avatar, Action onConfirm)
        {
            this.onConfirm = onConfirm;

            if (titleLabel)
                titleLabel.text = string.Format(titleFormat, friendName);

            if (avatarImage)
                avatarImage.sprite = avatar ? avatar : defaultAvatarSprite;

            transform.SetAsLastSibling();
            SetVisible(true);
        }

        /// <summary>
        /// Closes the popup without sending the invitation.
        /// </summary>
        internal void Hide()
        {
            onConfirm = null;
            SetVisible(false);
        }

        private void OnPressSendInvitation()
        {
            // Close first so a second press cannot send the invitation twice
            var confirm = onConfirm;
            Hide();
            confirm?.Invoke();
        }

        private void SetVisible(bool isVisible)
        {
            if (!canvasGroup)
            {
                gameObject.SetActive(isVisible);
                return;
            }

            canvasGroup.alpha = isVisible ? 1f : 0f;
            canvasGroup.interactable = isVisible;
            canvasGroup.blocksRaycasts = isVisible;
        }
    }
}
