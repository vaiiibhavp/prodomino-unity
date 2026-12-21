using Cysharp.Threading.Tasks;
using HelperSharedLibrary;
using ProDomino.Authentication;
using ProDomino.Shared;
using System;
using System.Runtime.InteropServices;
using Timba.Patterns;
using TMPro;
using Unity.Services.CloudCode;
using Unity.Services.CloudCode.GeneratedBindings;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static HelperSharedLibrary.AccountDeletionResponse;

namespace ProDomino.GameSystem
{
    /// <summary>
    /// Frontend controller responsible for orchestrating the user-facing
    /// account deletion flow.
    ///
    /// Responsibilities:
    /// - Collect explicit user confirmation (email input)
    /// - Trigger Cloud Code deletion request
    /// - Handle encrypted backend responses
    /// - Provide user feedback (success or failure)
    /// - Clean up local state and force a hard reload
    ///
    /// This controller intentionally contains NO business logic.
    /// All validation and irreversible decisions are delegated to the backend.
    /// </summary>
    public class DeleteAccountController : MonoBehaviour
    {
        [SerializeField] private float timerToDeleteAccount = 10;
        [SerializeField] private bool isValidatingEmail;

        // UI references
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TMP_InputField confirmationInputfield;
        [SerializeField] private Button confirmButton, cancelButton;
        [SerializeField] private TMP_Text confirmButtonLabel;

        // Service dependencies
        private GameManager gameManager;
        private AuthManager authManager;
        private PromptFadeController promptFadeController;
        private double timeElapse;
        private string defaultConfirmButtonText;
        private bool isDeleting;

        // Seconds the success message stays on screen before the app reloads
        private const float successMessageSeconds = 2.5f;

        private const string localize_tablet = "DeleteAccountTable";

        // Lazy-loaded Cloud Code bindings
        private BackendBindings _module;
        private BackendBindings module =>
            _module ??= CloudCodeService.Instance is not null
                ? new BackendBindings(CloudCodeService.Instance)
                : null;

        // JS interop for WebGL hard reload
        // This bypasses Unity scene state entirely
        [DllImport("__Internal")]
        private static extern void ReloadPage();

        /// <summary>
        /// Unity lifecycle method.
        /// Resolves service dependencies and binds UI events.
        /// </summary>
        private async void Awake()
        {
            // Resolve global services using service locator
            authManager = ServiceLocator.Instance.GetService<AuthManager>();
            gameManager = ServiceLocator.Instance.GetService<GameManager>();
            promptFadeController = ServiceLocator.Instance.GetService<PromptFadeController>();

            // Bind delete action to confirm button
            if (confirmButton)
                confirmButton.onClick.AddListener(() => DeleteAccount().Forget());
            else
                Debug.LogError("DeleteAccountController: Confirm button reference is missing");

            // Bind hide action to cancel button
            if (cancelButton)
                cancelButton.onClick.AddListener(HideDeleteAccountPopUp);
            else
                Debug.LogError("DeleteAccountController: Cancel button reference is missing");

            // Validate required services
            if (!gameManager || !authManager || !promptFadeController)
                Debug.LogError("DeleteAccountController: services references are missing");

            // Store default confirm button text to later
            if (confirmButtonLabel)
            {
                // Authored label first, so the button is never blank while the localized text loads
                defaultConfirmButtonText = confirmButtonLabel.text;

                var localizedText = await LocalizationHelper.Get("confirm_delete_button", localize_tablet);
                if (!string.IsNullOrEmpty(localizedText))
                    defaultConfirmButtonText = localizedText;
            }
            else
                Debug.LogError("DeleteAccountController: confirmButtonLabel reference are missing");
        }

        /// <summary>
        /// Unity update loop.
        /// Enables or disables the confirm button depending on user input.
        /// </summary>
        private void Update()
        {
            if (!confirmationInputfield || !confirmButton)
                return;

            // Each frame the popUp is not closed, decrease the timer elapse value
            if (canvasGroup is not null and { alpha: not 0 } && timeElapse is not 0)
                timeElapse = Math.Clamp(timeElapse - Time.deltaTime, 0, double.MaxValue);

            // Modify the timer label
            if (confirmButtonLabel)
            {
                var isTimerVisible = timeElapse is not 0;
                confirmButtonLabel.text = $"{defaultConfirmButtonText}{(!isTimerVisible ? string.Empty : $" ({Mathf.RoundToInt((float)timeElapse)})")}";
            }

            // Prevent empty confirmation submissions, and keep the button locked while a request is in flight
            // (this loop used to re-enable it on the next frame, allowing duplicate deletion requests)
            confirmButton.interactable =
                !isDeleting
                && (!isValidatingEmail || !string.IsNullOrEmpty(confirmationInputfield.text))
                && timeElapse <= 0;
        }

        /// <summary>
        /// Entry point triggered by the user when confirming account deletion.
        /// This method:
        /// - Encrypts confirmation data
        /// - Calls Cloud Code backend
        /// - Handles success or failure responses
        /// - Performs local cleanup and reload on success
        ///
        /// Uses UniTaskVoid because this is a UI-triggered fire-and-forget action.
        /// </summary>
        private async UniTaskVoid DeleteAccount()
        {
            if (!confirmationInputfield)
            {
                Debug.LogError("DeleteAccountController: confirm inputfield missing");
                return;
            }

            // Only one deletion request at a time
            if (isDeleting)
                return;

            if (!authManager || !gameManager || module is null)
            {
                Debug.LogError("DeleteAccountController: auth/game manager or Cloud Code module is missing");
                ShowFeedbackToClient("Failed to delete account. Try again later");
                return;
            }

            isDeleting = true;

            // Disable UI interaction to avoid double submission
            DetermineBlockInteractivity(false);

            try
            {
                // Encrypt confirmation data before sending to backend.
                // leaderboardIds is required by the backend to remove the player's UGS leaderboard scores;
                // it was never sent, so the backend threw halfway through the deletion.
                var dataEncrypted = authManager.SerializeAndEncryptData(new()
                {
                    ["confirmationEmail"] = confirmationInputfield.text,
                    ["leaderboardIds"] = GameModeLeaderboards.GetAllLeaderboardIds()
                });

                // Call Cloud Code delete account function. All retries live in the backend, so here it runs exactly once:
                // - no client timeout: the 10s default fired before a full deletion could finish and reported a false failure
                // - no automatic retries / background auto-recovery: re-sending a destructive request against a
                //   half-deleted account only made it fail differently
                // - exceptions come back to us so the user gets a message instead of an endless loading screen
                string encryptedResponse;
                try
                {
                    encryptedResponse = await gameManager.HandleProcess_GameManagerProxy(
                        uniTask: () => module.DeleteAccount(dataEncrypted).AsUniTask(),
                        taskId: nameof(module.DeleteAccount),
                        showLoading: true,
                        shouldIgnoreTryAgainProcess: true,
                        returnExceptionOnError: true,
                        shouldRetrySomeTimes: false,
                        isUsingTimeOut: false);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"DeleteAccountController: DeleteAccount Cloud Code call failed.\n{ex}");
                    ShowFeedbackToClient("Failed to delete account. Try again later");
                    return;
                }

                // Transport-level failure
                if (string.IsNullOrEmpty(encryptedResponse))
                {
                    Debug.LogError("DeleteAccountController: Empty response from backend");
                    ShowFeedbackToClient("Failed to delete account. Try again later");
                    return;
                }

                // Decrypt and deserialize backend response
                var accountDeletionResponse =
                    authManager.DeserializeAndDecryptData<AccountDeletionResponse>(encryptedResponse);

                if (accountDeletionResponse is null)
                {
                    Debug.LogError("DeleteAccountController: Failed to deserialize response");
                    ShowFeedbackToClient("A problem occurred. Try again later");
                    return;
                }

                // Backend explicitly denied deletion
                if (accountDeletionResponse.reason is not DenyDeletionReason.None ||
                    !string.IsNullOrEmpty(accountDeletionResponse.message))
                {
                    Debug.LogWarning(
                        $"DeleteAccountController: Backend denied deletion. " +
                        $"Reason={accountDeletionResponse.reason}, " +
                        $"Message={accountDeletionResponse.message}");

                    ShowFeedbackToClient(string.IsNullOrEmpty(accountDeletionResponse.message)
                        ? "Failed to delete account. Try again later"
                        : accountDeletionResponse.message);
                    return;
                }

                Debug.Log("DeleteAccountController: Account deleted by backend. Signing out...");

                // At this point deletion is confirmed successful. Sign out before clearing local data.
                // The UGS account no longer exists server-side, so don't ask SignOut to delete it again
                // (isForcingDeleteAccount: false), and never let a sign-out hiccup block the logout below.
                try
                {
                    await gameManager.HandleProcess_GameManagerProxy(
                        uniTask: () => authManager.SignOut(true, true, true, false),
                        taskId: $"{nameof(authManager.SignOut)}_DeletingAccount",
                        showLoading: true,
                        shouldIgnoreTryAgainProcess: true,
                        returnExceptionOnError: true,
                        shouldRetrySomeTimes: false);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"DeleteAccountController: Sign out after deletion failed, reloading anyway.\n{ex.Message}");
                }

                ShowFeedbackToClient("Account was deleted successfully");

                // Clear all local persisted data
                PlayerPrefs.DeleteAll();
                PlayerPrefs.Save();

                // Let the player read the confirmation, then force a full reload to prevent zombie sessions
                await UniTask.Delay(TimeSpan.FromSeconds(successMessageSeconds), DelayType.Realtime);
                HardReload();
            }
            catch (Exception ex)
            {
                // Anything unexpected (encryption, decryption...) must still unlock the popup and tell the player
                Debug.LogError($"DeleteAccountController: Unexpected error while deleting the account.\n{ex}");
                ShowFeedbackToClient("Failed to delete account. Try again later");
            }
            finally
            {
                isDeleting = false;
            }

            #region Nested Helpers

            /// <summary>
            /// Displays feedback to the user and restores UI interaction.
            /// </summary>
            void ShowFeedbackToClient(string message)
            {
                DetermineBlockInteractivity(true);
                HideDeleteAccountPopUp();

                if (!promptFadeController)
                {
                    Debug.LogError(
                        $"DeleteAccountController: Cannot show feedback, prompt reference missing. Message: {message}");
                    return;
                }

                promptFadeController.Fade(message, 4);
            }

            /// <summary>
            /// Enables or disables user interaction for confirmation controls.
            /// Used to prevent multiple submissions.
            /// </summary>
            void DetermineBlockInteractivity(bool isInteractable)
            {
                if (!confirmButton || !cancelButton)
                {
                    Debug.LogError("DeleteAccountController: Buttons references are missing");
                    return;
                }

                confirmButton.interactable = isInteractable;
                cancelButton.interactable = isInteractable;
            }

            #endregion
        }

        /// <summary>
        /// Shows the delete account confirmation popup.
        /// Resets the confirmation input field.
        /// </summary>
        public void ShowDeleteAccountPopUp()
        {
            if (!canvasGroup)
            {
                Debug.LogError("DeleteAccountController: Canvas group reference is missing");
                return;
            }

            if (confirmationInputfield)
                confirmationInputfield.text = string.Empty;
            else
                Debug.LogError("DeleteAccountController: confirm inputfield missing");

            // Reset the timer needed to make available the confirm button
            timeElapse = timerToDeleteAccount;
            canvasGroup.SetActive(true);
        }

        /// <summary>
        /// Hides the delete account confirmation popup.
        /// Clears sensitive input.
        /// </summary>
        public void HideDeleteAccountPopUp()
        {
            if (!canvasGroup)
            {
                Debug.LogError("DeleteAccountController: Canvas group reference is missing");
                return;
            }

            if (confirmationInputfield)
                confirmationInputfield.text = string.Empty;
            else
                Debug.LogError("DeleteAccountController: confirm inputfield missing");

            // Reset the timer needed to make available the confirm button
            timeElapse = timerToDeleteAccount;
            canvasGroup.SetActive(false);
        }

        /// <summary>
        /// Forces a full application reload.
        /// In WebGL, uses a JavaScript reload.
        /// In other platforms, reloads the active scene.
        /// </summary>
        public void HardReload()
        {
            if (!GameManager.IsValidPlatformToUseJSlib())
            {
                Debug.LogWarning(
                    "DeleteAccountController: JS reload not supported on this platform. Reloading scene.");

                var activeScene = SceneManager.GetActiveScene();
                SceneManager.LoadScene(activeScene.buildIndex, LoadSceneMode.Single);
                return;
            }

            ReloadPage();
        }
    }
}
