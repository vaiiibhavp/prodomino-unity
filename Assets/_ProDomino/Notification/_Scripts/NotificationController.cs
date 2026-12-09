using Cysharp.Threading.Tasks;
using HelperSharedLibrary;
using Newtonsoft.Json;
using ProDomino.AnalyticsSystem;
using ProDomino.Authentication;
using ProDomino.FriendSystem;
using ProDomino.GameSystem;
using ProDomino.NavigationSystem;
using ProDomino.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using Timba.Patterns;
using Timba.Utils;
using Unity.Services.Friends.Models;
using Unity.Services.Friends.Notifications;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static HelperSharedLibrary.Enums;
using static ProDomino.FriendSystem.FriendManager;
using static ProDomino.NotificationSystem.FirebaseWebGLReceiver;

namespace ProDomino.NotificationSystem
{
    /// <summary>
    /// Controls the user interface for push notifications, including popup display,
    /// event listening, filtering, and Cloud Save integration.
    /// </summary>
    public class NotificationController : MonoBehaviour
    {
        [Header("Alarm / UI References")]
        [SerializeField] private CanvasGroup alarmNewNotificationCanvasGroup;
        [SerializeField] private FirebaseWebGLReceiver firebaseWebGLReceiver;
        [SerializeField] private Button openPopUpButton;
        [SerializeField] private UnityEvent onOpenNotificationPopUp;

        [Header("PopUp")]
        [SerializeField] private CanvasGroup popUpCanvasGroup;
        [SerializeField] private CanvasGroup noNotificationsCanvasGroup;
        [SerializeField] private NotificationEntry notificationEntryPrefab;
        [SerializeField] private Transform notificationEntriesParent;
        [SerializeField] private Button closePopUpButton;
        [SerializeField] private CustomButtonToggleGroupUI notificationFiltersToggleGroupUI;
        [Header("Sections")]
        [SerializeField] private GameObject todaySectionHeader;
        [SerializeField] private GameObject olderSectionHeader;

        private AuthManager authManager;
        private GameManager gameManager;
        private FriendManager friendManager;
        private DictionaryService dictionaryService;
        private AnalyticsManager analyticsManager;
        private PromptFadeController promptFadeController;
        private List<NotificationEntry> notificationEntries;

        // Party invitations accepted/declined (or in flight) this session; guards against double handling
        // and hides them while the cloud copy of the notification list catches up
        private readonly HashSet<string> handledPartyInvitations = new();
        private readonly HashSet<NotificationEntry> olderEntries = new();
        private readonly List<RaycastResult> raycastResults = new();

        private NavigationPanelController navigationController;
        private NavigationPanelType trackedNavigationPanelType;

        private bool IsPopUpOpen => popUpCanvasGroup && popUpCanvasGroup.alpha > 0f;

        public bool IsViewingLatestNews { get; private set; }
        internal FriendsEntryData[] RequestsEntryDatas => friendManager.RequestsEntryDatas?.ToArray();

        internal const string LatestNotifications = "LatestNotifications";
        internal const string NewsNotifications = "GameNotifications";

        /// <summary>
        /// Indicates whether the user is currently authenticated.
        /// </summary>
        public bool IsAuthenticated => gameManager is { IsAuthenticated: true };

        private void Awake()
        {
            authManager = ServiceLocator.Instance.GetService<AuthManager>();
            gameManager = ServiceLocator.Instance.GetService<GameManager>();
            friendManager = ServiceLocator.Instance.GetService<FriendManager>();
            dictionaryService = ServiceLocator.Instance.GetService<DictionaryService>();
            analyticsManager = ServiceLocator.Instance.GetService<AnalyticsManager>();
            promptFadeController = ServiceLocator.Instance.GetService<PromptFadeController>();

            // Validate required services
            if (!gameManager || !authManager || !dictionaryService || !analyticsManager)
                Debug.LogError("Could not initialize the controller due to missing services");

            notificationEntries = notificationEntriesParent?.GetComponentsInChildren<NotificationEntry>(true)?.ToList() ?? new();

            // Subscribe to Firebase message reception
            if (firebaseWebGLReceiver)
                firebaseWebGLReceiver.RegisterOnMessageReceived(OnReceiveMessage);
            else
                Debug.LogWarning("Couldn't subscribe handler on receive new message because receiver reference is null");

            // Register own methods when ugs friend api is called
            friendManager.RegisterMessageReceived(OnFriendMessageReceived);
            friendManager.RegisterRelationshipAdded(OnFriendRelationshipAdded);
            friendManager.RegisterRelationshipDeleted(OnFriendRelationshipDeleted);

            // UI bindings
            openPopUpButton?.onClick.AddListener(TogglePopUp);
            closePopUpButton?.onClick.AddListener(ClosePopUp);

            if (notificationFiltersToggleGroupUI)
            {
                notificationFiltersToggleGroupUI.SetOnCustomButtonSelectedCallback(FilterEntries);
                // Tabs behave like radio buttons: clicking the active tab keeps it selected
                notificationFiltersToggleGroupUI.SetOneMandatorySelectionLimit(true);
            }

            // MainReferenceInitialize existing entries
            foreach (var notificationEntry in notificationEntries)
                notificationEntry.Initialize(() => authManager.UUID, _iconID => dictionaryService.GetSpriteNoCollection(_iconID));
        }

        private void Start()
        {
            if (!gameManager || !friendManager)
            {
                Debug.LogErrorFormat("Could not initialize the controller due {GameManager} or {FriendManager} is null", nameof(GameManager), nameof(FriendManager));
                return;
            }

            gameManager.HandleOnSignIn(UpdateInstacesSync);
            gameManager.HandleOnSignOut(OnSignOut);

            // Not registered in the ServiceLocator; null in scenes without the sidebar
            navigationController = FindFirstObjectByType<NavigationPanelController>();

            // By default, hide all notification entries
            notificationEntries.ForEach(x => x?.gameObject.SetActive(false));
            notificationFiltersToggleGroupUI?.SelectedButtons?.FirstOrDefault()?.Select();
        }

        private void Update()
        {
            // Ensure the button is only interactable if the user is authenticated
            if (openPopUpButton != null)
                openPopUpButton.interactable = IsAuthenticated;

            if (!IsPopUpOpen)
            {
                trackedNavigationPanelType = navigationController ? navigationController.NavigationPanelType : NavigationPanelType.None;
                return;
            }

            // Session ended through a path that raised no sign-out event (e.g. expiry)
            if (!IsAuthenticated)
            {
                HidePopUp(isUpdatingInstances: false);
                return;
            }

            // Screen changed while open (sidebar, shortcut or code-driven navigation)
            if (navigationController && navigationController.NavigationPanelType != trackedNavigationPanelType)
            {
                trackedNavigationPanelType = navigationController.NavigationPanelType;
                ClosePopUp();
                return;
            }

            if (IsPressOutsidePopUp())
                ClosePopUp();
        }

        /// <summary>
        /// True when this frame's press landed outside the popup. The open button is excluded: its click toggles the popup itself.
        /// </summary>
        private bool IsPressOutsidePopUp()
        {
            var pointer = Pointer.current;
            if (pointer is null || !pointer.press.wasPressedThisFrame || !EventSystem.current)
                return false;

            var position = pointer.position.ReadValue();

            // Rect test instead of raycast: the popup stops blocking raycasts while it refreshes
            var canvas = popUpCanvasGroup.GetComponentInParent<Canvas>()?.rootCanvas;
            var eventCamera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)popUpCanvasGroup.transform, position, eventCamera))
                return false;

            raycastResults.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, raycastResults);

            // Nothing under the pointer: empty space counts as outside
            if (raycastResults.Count is 0 || !raycastResults[0].gameObject)
                return true;

            return !(openPopUpButton && raycastResults[0].gameObject.transform.IsChildOf(openPopUpButton.transform));
        }

        private void OnDestroy()
        {
            if (firebaseWebGLReceiver)
                firebaseWebGLReceiver.UnregisterOnMessageReceived(OnReceiveMessage);

            if (gameManager)
            {
                gameManager.UnHandleOnSignIn(UpdateInstacesSync);
                gameManager.UnHandleOnSignOut(OnSignOut);
            }

            if (friendManager)
            {
                friendManager.UnregisterMessageReceived(OnFriendMessageReceived);
                friendManager.UnregisterRelationshipAdded(OnFriendRelationshipAdded);
                friendManager.UnregisterRelationshipDeleted(OnFriendRelationshipDeleted);
            }

            openPopUpButton?.onClick.RemoveListener(TogglePopUp);
            closePopUpButton?.onClick.RemoveListener(ClosePopUp);
        }


        private async void OnFriendMessageReceived(IMessageReceivedEvent messageReceivedEvent)
        {
            if (!friendManager)
            {
                Debug.LogWarning("Couldn't call receive message callback because friend manager reference is null");
                return;
            }

            var friends = await friendManager.GetFriends();
            if (friends is null or { Count: 0 })
            {
                Debug.LogWarning("Couldn't determine message sender because friends collection is null or empty");
                return;
            }

            var friend = friends.FirstOrDefault(x => x.Id == messageReceivedEvent.UserId);
            if (friend is null)
            {
                Debug.LogWarning("Couldn't determine message sender");
                return;
            }

            var payload = messageReceivedEvent.GetAs<FriendMessagePayload>();
            if (payload is null or { content: null or "" })
            {
                Debug.LogWarning("Friend Notification is null or its content is null or empty");
                return;
            }

            var header = $"{friend.Profile.Name} ({friend.Id}):";

            var newPlayerNotificationData = new PlayerNotificationData
                (title: header,
                body: payload.content,
                image: null, // TODO: ask if this could show a specific image
                senderID: friend.Id,
                targetID: authManager.UUID,
                notificationType: payload.type,
                timestamp: payload.timestamp,
                isGameNotification: true,
                dataCollection: payload.dataCollection,
                read: false);

            AddNewNotification(newPlayerNotificationData);
        }

        private void OnFriendRelationshipAdded(IRelationshipAddedEvent relationshipAddedEvent)
        {
            var relationShip = relationshipAddedEvent.Relationship;
            //var relationshipJson = JsonConvert.SerializeObject(relationShip, settings: new() { Converters = { new MemberRoleConverter(), new RelationshipTypeConverter() } });
            
            if (relationShip is null or { Member: null })
            {
                Debug.LogWarning("Couldn't process relationship adding because it is null or its member is null");
                return;
            }

            var header = string.Empty;
            var body = string.Empty;
            var newPlayerNotificationData = default(PlayerNotificationData);

            if (relationShip.Type is RelationshipType.Friend)
            {
                header = $"¡{relationShip.Member.Profile.Name} accepted your friend request!";
                body = $"You are now friends with {relationShip.Member.Profile.Name} ({relationShip.Member.Id})";

                newPlayerNotificationData = new PlayerNotificationData
                    (title: header,
                    body: body,
                    image: null, // TODO: ask if this could show a specific image
                    senderID: authManager.UUID,
                    targetID: relationShip.Member.Id,
                    notificationType: NotificationType.Simple,
                    timestamp: ((DateTimeOffset)DateTime.UtcNow).ToUnixTimeSeconds(),
                    isGameNotification: true,
                    dataCollection: null/*new() { [Consts.CollectionKeys.Relationship] = relationshipJson }*/,
                    read: false);

                analyticsManager.SendAnalytic(AnalyticType.AddFriends, 1);
            } 
            else if (relationShip.Type is RelationshipType.FriendRequest)
            {
                // Member is always the other player; its role tells who sent the request
                var isIncoming = relationShip.Member.Role is MemberRole.Source;
                newPlayerNotificationData = GenerateRequestNotification
                    (isIncoming ? relationShip.Member.Id : authManager.UUID,
                    isIncoming ? authManager.UUID : relationShip.Member.Id,
                    relationShip.Member.Profile.Name);
            }
            else
            { 
                Debug.LogWarning($"Relationship type {relationShip.Type} is not a friend, skipping notification creation.");
                return;
            }


            AddNewNotification(newPlayerNotificationData);
        }
        
        private void OnFriendRelationshipDeleted(IRelationshipDeletedEvent relationshipDeletedEvent)
        {
            var relationShip = relationshipDeletedEvent.Relationship;
            //var relationshipJson = JsonConvert.SerializeObject(relationShip, settings: new() { Converters = { new MemberRoleConverter(), new RelationshipTypeConverter() } });

            if (relationShip is null or { Member: null })
            {
                Debug.LogWarning("Couldn't process relationship deletion because it is null or its member is null");
                return;
            }

            if (relationShip.Type is not RelationshipType.Friend)
            {
                Debug.LogWarning($"Relationship type {relationShip.Type} is not a friend, skipping notification creation.");
                return;
            }

            var header = $"User is no longer your friend";
            var body = $"The user identified with id ({relationShip.Member.Id}) is no longer your friend";

            var newPlayerNotificationData = new PlayerNotificationData
                (title: header,
                body: body,
                image: null, // TODO: ask if this could show a specific image
                senderID: authManager.UUID,
                targetID: relationShip.Member.Id,
                notificationType: NotificationType.Simple,
                timestamp: ((DateTimeOffset)DateTime.UtcNow).ToUnixTimeSeconds(),
                isGameNotification: true,
                dataCollection: null/*new() { [Consts.CollectionKeys.Relationship] = relationshipJson }*/,
                read: false);

            AddNewNotification(newPlayerNotificationData);
        }

        /// <summary>
        /// Filters the list of displayed notifications based on the selected category.
        /// </summary>
        private void FilterEntries(string toggleId)
        {
            // Null id comes from a deselect; keep the current tab
            if (toggleId is null)
                return;

            IsViewingLatestNews = toggleId is LatestNotifications;

            if (notificationEntries is null or { Count: 0 })
            {
                Debug.Log("No possible filter notification because there aren't");
                return;
            }

            notificationEntries.ForEach(instance => instance.SetActive(false));

            var filteredEntries = notificationEntries
                .Where(x => x != null && 
                    (IsViewingLatestNews && (!x.PlayerNotificationData?.isGameNotification ?? false) ||
                    (!IsViewingLatestNews && (x.PlayerNotificationData?.isGameNotification ?? false))))
                .ToList();

            // Sibling order is already Today/Older sorted by UpdateInstances; only toggle visibility
            if (todaySectionHeader)
                todaySectionHeader.SetActive(filteredEntries.Any(x => !olderEntries.Contains(x)));
            if (olderSectionHeader)
                olderSectionHeader.SetActive(filteredEntries.Any(olderEntries.Contains));

            if (filteredEntries is null or { Count: 0 })
            {
                noNotificationsCanvasGroup?.SetActive(true, isSettingInteractable: false, isSettingBlocksRaycasts: false);
                transform.RefreshLayoutGroupsImmediateAndRecursive();
                return;
            }
            noNotificationsCanvasGroup?.SetActive(false, isSettingInteractable: false, isSettingBlocksRaycasts: false);

            foreach (var notificationEntry in filteredEntries)
                notificationEntry.SetActive(true);

            transform.RefreshLayoutGroupsImmediateAndRecursive();
            RefreshLayoutNextFrame().Forget();
        }

        /// <summary>
        /// TMP reports wrapped preferred height only after its mesh updates, so freshly configured cards
        /// measure as one line on the first pass. Rebuild once more after the text has been generated.
        /// </summary>
        private async UniTaskVoid RefreshLayoutNextFrame()
        {
            await UniTask.Yield(PlayerLoopTiming.PostLateUpdate);
            if (!this || notificationEntriesParent is not RectTransform content)
                return;

            Canvas.ForceUpdateCanvases();
            foreach (var entry in notificationEntries)
                if (entry && entry.gameObject.activeSelf)
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)entry.transform);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        /// <summary>
        /// Updates the visibility of the new notification alert icon.
        /// </summary>
        private void UpdateAlarmNotificationVisibility(bool wasRead)
        {
            if (!alarmNewNotificationCanvasGroup)
            {
                Debug.LogWarning("Couldn't update alarm icon visibility because canvas group is null");
                return;
            }

            alarmNewNotificationCanvasGroup.SetActive(!wasRead, isSettingInteractable: false, isSettingBlocksRaycasts: false);
        }

        /// <summary>
        /// Triggers an asynchronous update of notification instances.
        /// </summary>
        private void UpdateInstacesSync() => UpdateInstances().Forget();

        /// <summary>
        /// Refreshes the UI entries for current notifications in memory.
        /// </summary>
        private async UniTask UpdateInstances()
        {
            if (!gameManager || !dictionaryService)
            {
                Debug.LogWarning("Could not update instances due to null services");
                return;
            }

            // Refresh friend requests to ensure the latest data
            // This could be optimized to avoid multiple calls if UpdateInstances is called frequently
            await friendManager.RefreshAll();

            SetInteractivity(false);
            try
            {
                await gameManager.RefreshPublicPlayerData();
            }
            catch (Exception e)
            {
                Debug.LogError(e);
            }
            SetInteractivity(true);

            var playerNotificationDatas = gameManager.PlayerNotificationDatas
               ?.Where(x => !IsHandledPartyInvitation(x))
               ?.OrderByDescending(x => x.timestamp)
               ?.Distinct()
               ?.ToList();

            // Check if there are any requests to show
            if (RequestsEntryDatas.Length > 0)
            {
                // Filter out requests that are already assigned to player notifications
                var noAssignedRequestsNotification = RequestsEntryDatas
                    ?.Where(x => !playerNotificationDatas.Any(y => x.TargetID == y.id)) // TODO: use a UUID that doesn't change in every run
                    ?.ToArray();

                // If there are no assigned requests, create notifications for them
                var hasNewRequests = false;
                if (noAssignedRequestsNotification is not null and { Length: > 0 })
                    foreach (var requestEntryData in noAssignedRequestsNotification)
                    {
                        var newPlayerNotificationData = GenerateRequestNotification
                            (requestEntryData.SenderID, 
                            requestEntryData.TargetID,
                            requestEntryData.Name);

                        if (!playerNotificationDatas.Contains(newPlayerNotificationData))
                        { 
                            playerNotificationDatas.Add(newPlayerNotificationData);
                            AddNewNotification(newPlayerNotificationData, false, false);
                            if (!hasNewRequests)
                                hasNewRequests = true;
                        }
                    }

                // If new requests were added, update the game manager and show the alarm icon 
                if (hasNewRequests)
                {
                    // Show the alarm icon since there are new notifications
                    UpdateAlarmNotificationVisibility(false);

                    // Sort and remove duplicates again
                    playerNotificationDatas = playerNotificationDatas
                       ?.OrderByDescending(x => x.timestamp)
                       ?.Distinct()
                       ?.ToList();

                    // Save the updated notifications to the game manager
                    gameManager.SavePublicGameData();
                }
            }

            // Club owners get a notification for every pending join request of their club
            if (playerNotificationDatas is not null && await SyncClubJoinRequestNotifications(playerNotificationDatas))
            {
                playerNotificationDatas = playerNotificationDatas
                   .OrderByDescending(x => x.timestamp)
                   .Distinct()
                   .ToList();

                gameManager.SavePublicGameData();
            }

            // Instantiate additional entries if needed
            if (playerNotificationDatas is not null and { Count: > 0 })
                for (var i = 0; i < playerNotificationDatas.Count; i++)
                { 
                    if (i >= notificationEntries.Count)
                    {
                        var newInstance = Instantiate(notificationEntryPrefab, notificationEntriesParent);
                        newInstance.Initialize(() => authManager.UUID, _iconID => dictionaryService.GetSpriteNoCollection(_iconID));
                        notificationEntries.Add(newInstance);
                    }
                }
            else
                Debug.LogWarning("Player notification data collection is null or empty, no new instances will be created.");

            // Hide all current entries
            olderEntries.Clear();
            notificationEntries.ForEach(instance =>
            {
                instance.Reset();
                instance.SetActive(false);
            });

            if (playerNotificationDatas is not null and { Count: > 0 })
            {
                var now = DateTimeOffset.UtcNow;
                var todayDatas = new List<PlayerNotificationData>();
                var olderDatas = new List<PlayerNotificationData>();

                foreach (var data in playerNotificationDatas)
                {
                    if (data.timestamp > 0)
                    {
                        var diff = now - DateTimeOffset.FromUnixTimeSeconds(data.timestamp.Value);
                        if (diff.TotalHours < 24)
                            todayDatas.Add(data);
                        else
                            olderDatas.Add(data);
                    }
                    else
                    {
                        todayDatas.Add(data);
                    }
                }

                if (todaySectionHeader)
                    todaySectionHeader.SetActive(todayDatas.Count > 0);
                if (olderSectionHeader)
                    olderSectionHeader.SetActive(olderDatas.Count > 0);

                int order = 0;
                if (todaySectionHeader && todayDatas.Count > 0)
                    todaySectionHeader.transform.SetSiblingIndex(order++);

                foreach (var notificationEntryData in todayDatas)
                {
                    var instance = ConfigureEntry(notificationEntryData);
                    if (instance != null)
                        instance.transform.SetSiblingIndex(order++);
                }

                if (olderSectionHeader && olderDatas.Count > 0)
                    olderSectionHeader.transform.SetSiblingIndex(order++);

                foreach (var notificationEntryData in olderDatas)
                {
                    var instance = ConfigureEntry(notificationEntryData);
                    if (instance != null)
                    {
                        instance.transform.SetSiblingIndex(order++);
                        olderEntries.Add(instance);
                    }
                }
            }
            else
            {
                if (todaySectionHeader) todaySectionHeader.SetActive(false);
                if (olderSectionHeader) olderSectionHeader.SetActive(false);
                Debug.LogWarning("Notification entry data collection is null or empty.");
            }

            // Filter the notifications based on the current view if toggle group is active
            if (notificationFiltersToggleGroupUI != null)
            {
                // Select() on an already-selected tab fires no callback, so reapply the filter directly
                var tabID = IsViewingLatestNews ? LatestNotifications : NewsNotifications;
                var tab = notificationFiltersToggleGroupUI.GetButtonUI(tabID);
                if (tab && !tab.IsSelected)
                    tab.Select();
                else
                    FilterEntries(tabID);
            }
            else
            {
                if (playerNotificationDatas is not null and { Count: > 0 })
                    noNotificationsCanvasGroup?.SetActive(false, isSettingInteractable: false, isSettingBlocksRaycasts: false);
                else
                    noNotificationsCanvasGroup?.SetActive(true, isSettingInteractable: false, isSettingBlocksRaycasts: false);
                transform.RefreshLayoutGroupsImmediateAndRecursive();
            }
        }

        /// <summary>
        /// Picks a free entry for the notification, binds its confirm/decline actions and shows it.
        /// </summary>
        private NotificationEntry ConfigureEntry(PlayerNotificationData notificationEntryData)
        {
            var onConfirm = notificationEntryData.notificationType switch
            {
                NotificationType.Reward => OnConfirmReward,
                NotificationType.FriendRequest => OnConfirmFriendRequest,
                NotificationType.PartyInvite => OnConfirmPartyRequest,
                _ => default(AsyncActionHandler<PlayerNotificationData>),
            };

            var onDecline = notificationEntryData.notificationType switch
            {
                NotificationType.FriendRequest => OnDeclineFriendRequest,
                NotificationType.PartyInvite => OnDeclinePartyRequest,
                _ => default(AsyncActionHandler<PlayerNotificationData>),
            };

            // Incoming friend requests and party invitations show Accept/Decline: they need the card layout with the
            // actions row (the entry prefab's design), not whichever pooled card happens to be free
            var hasActions = notificationEntryData.notificationType is NotificationType.FriendRequest or NotificationType.PartyInvite
                && notificationEntryData.senderID != authManager.UUID;

            var instance = hasActions
                ? notificationEntries?.FirstOrDefault(i => !i.gameObject.activeSelf && i.HasActionsRow) ?? CreateEntry()
                : notificationEntries?.FirstOrDefault(i => !i.gameObject.activeSelf);

            if (instance == null)
                return null;

            instance.Configure(notificationEntryData, onConfirm, onDecline);
            instance.SetActive(true);
            return instance;
        }

        private NotificationEntry CreateEntry()
        {
            if (!notificationEntryPrefab || !notificationEntriesParent)
            {
                Debug.LogWarning("Couldn't create a notification entry because its prefab or parent reference is null");
                return null;
            }

            var newInstance = Instantiate(notificationEntryPrefab, notificationEntriesParent);
            newInstance.Initialize(() => authManager.UUID, _iconID => dictionaryService.GetSpriteNoCollection(_iconID));
            newInstance.Reset();
            newInstance.SetActive(false);
            notificationEntries.Add(newInstance);
            return newInstance;
        }

        /// <summary>
        /// Join requests are only stored in the club document (applicants list), so the owner's client builds
        /// the notification itself: one per pending applicant, keyed by club + applicant so it is never duplicated.
        /// Notifications of requests that were already accepted/declined are removed.
        /// </summary>
        /// <param name="playerNotificationDatas">The working list shown in the panel; kept in sync with the game manager's list.</param>
        /// <returns>True when notifications were added or removed and need to be saved.</returns>
        private async UniTask<bool> SyncClubJoinRequestNotifications(List<PlayerNotificationData> playerNotificationDatas)
        {
            if (string.IsNullOrEmpty(gameManager.UGSPlayerClubName))
                return false;

            // Fetch the latest applicants without blocking the screen
            try
            {
                await gameManager.RefreshFirestoreClubData(showLoading: false);
            }
            catch (Exception e)
            {
                Debug.LogError(e);
                return false;
            }

            var myUUID = authManager.UUID;
            var clubData = gameManager.PlayerClubData;
            var isClubOwner = clubData?.members?.Any(x => x.unityMemberId == myUUID && x.rank is ClubRanksTypes.GuildMaster) ?? false;
            if (!isClubOwner || string.IsNullOrEmpty(clubData.clubName))
                return false;

            var clubName = clubData.clubName;
            var applicants = clubData.applicants ?? new();

            bool IsClubJoinRequestOf(PlayerNotificationData x) =>
                x.targetID == myUUID
                && x.dataCollection is not null
                && x.dataCollection.TryGetValue(Consts.CollectionKeys.ClubJoinRequest, out var requestClubName)
                && requestClubName == clubName;

            var hasChanges = false;

            // Drop notifications of requests that are no longer pending (accepted, declined or withdrawn)
            bool IsResolvedRequest(PlayerNotificationData x) => IsClubJoinRequestOf(x) && !applicants.Any(a => a.unityID == x.senderID);
            if (playerNotificationDatas.RemoveAll(IsResolvedRequest) > 0)
            {
                gameManager.PlayerNotificationDatas.RemoveAll(IsResolvedRequest);
                hasChanges = true;
            }

            // Notify once per pending applicant
            foreach (var applicant in applicants)
            {
                if (applicant is null || string.IsNullOrEmpty(applicant.unityID))
                    continue;

                if (playerNotificationDatas.Any(x => IsClubJoinRequestOf(x) && x.senderID == applicant.unityID)
                    || gameManager.PlayerNotificationDatas.Any(x => IsClubJoinRequestOf(x) && x.senderID == applicant.unityID))
                    continue;

                var newPlayerNotificationData = new PlayerNotificationData
                    (title: "New club join request",
                    body: $"<b>{applicant.applicantName}</b> has requested to join your club <b>{clubName}</b>",
                    image: null, // profileIconId can be a provider URL, not a sprite id
                    senderID: applicant.unityID,
                    targetID: myUUID,
                    notificationType: NotificationType.Simple,
                    timestamp: DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    isGameNotification: true,
                    dataCollection: new() { [Consts.CollectionKeys.ClubJoinRequest] = clubName },
                    read: false);

                playerNotificationDatas.Add(newPlayerNotificationData);
                AddNewNotification(newPlayerNotificationData, isSaving: false, isUpdatingInstances: false);
                hasChanges = true;
            }

            return hasChanges;
        }

        private PlayerNotificationData GenerateRequestNotification(string senderID, string targetID, string name)
        {
            var imSender = senderID == authManager.UUID;
            var header = imSender ? "Friend request sent — waiting for response." : "You have a pending friend request.";
            var body = imSender
                ? $"Your friend request to <b>{name}</b> is still pending"
                : $"<b>{name}</b> has sent you a friend request";

            var newPlayerNotificationData = new PlayerNotificationData
                (title: header,
                body: body,
                image: null, // TODO: ask if this could show a specific image
                senderID: senderID,
                targetID: targetID,
                notificationType: NotificationType.FriendRequest,
                timestamp: DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                isGameNotification: true,
                dataCollection: null,
                read: false);

            return newPlayerNotificationData;
        }

        /// <summary>
        /// Displays the notification popup panel.
        /// </summary>
        private void OpenPopUp()
        {
            if (!popUpCanvasGroup)
            {
                Debug.LogWarning("Couldn't open popup because its canvas group reference is null");
                return;
            }

            // Tab selection persists across opens; UpdateInstances reapplies the active filter
            UpdateInstances().Forget();

            popUpCanvasGroup.SetActive(true);
            UpdateAlarmNotificationVisibility(true);
        }

        /// <summary>
        /// Notification button handler: opens the popup, or closes it when already open.
        /// </summary>
        private void TogglePopUp()
        {
            if (IsPopUpOpen)
                ClosePopUp();
            else
                OpenPopUp();
        }

        /// <summary>
        /// Hides the notification popup panel.
        /// </summary>
        private void ClosePopUp() => HidePopUp(isUpdatingInstances: true);

        /// <param name="isUpdatingInstances">False when signed out: there is no session to refresh the entries from.</param>
        private void HidePopUp(bool isUpdatingInstances)
        {
            if (!popUpCanvasGroup)
            {
                Debug.LogWarning("Couldn't close popup because its canvas group reference is null");
                return;
            }

            popUpCanvasGroup.SetActive(false);

            if (isUpdatingInstances)
                UpdateInstances().Forget();
        }

        private void OnSignOut()
        {
            if (IsPopUpOpen)
                HidePopUp(isUpdatingInstances: false);
        }

        /// <summary>
        /// Sets the block state of the popup canvas group, enabling or disabling user interaction.
        /// </summary>
        /// <param name="isInteractable"></param>
        private void SetInteractivity(bool isInteractable)
        {
            if (!popUpCanvasGroup)
            {
                Debug.LogWarning("Couldn't block popup because its canvas group reference is null");
                return;
            }

            // Only change interactivity if the popup is visible
            popUpCanvasGroup.SetActive(isInteractable, isSettingAlpha: false);
        }

        /// <summary>
        /// Adds a new notification to the game manager's notification list,
        /// </summary>
        /// <param name="newPlayerNotification"></param>
        /// <param name="isSaving"></param>
        /// <param name="isUpdatingInstances"></param>
        private void AddNewNotification(PlayerNotificationData newPlayerNotification, bool isSaving = true, bool isUpdatingInstances = true)
        {
            if (newPlayerNotification is null)
            {
                Debug.LogWarning("The notification tried to add is null");
                return;
            }

            if (!gameManager.PlayerNotificationDatas.Contains(newPlayerNotification))
            { 
                gameManager.PlayerNotificationDatas.Add(newPlayerNotification);
                gameManager.TrimNotificationExcess();

                if (isSaving)
                    gameManager.SavePublicGameData();

                UpdateAlarmNotificationVisibility(false);
            }

            if (isUpdatingInstances)
                UpdateInstances().Forget();
        }

        /// <summary>
        /// Called when a new Firebase notification is received.
        /// Converts the payload into a PlayerNotificationData instance,
        /// adds it to GameManager, and updates the UI.
        /// </summary>
        private void OnReceiveMessage(FirebaseNotificationPayload firebaseNotificationPayload)
        {
            if (!IsAuthenticated || !gameManager)
            {
                Debug.LogWarning("Couldn't process the notification due to auth or gameManager issue");
                return;
            }

            if (firebaseNotificationPayload is null or { notification: null })
            {
                Debug.LogWarning("Couldn't process the notification because it is null");
                return;
            }

            UpdateAlarmNotificationVisibility(false);

            var isGameNotification = (firebaseNotificationPayload.data?.TryGetValue(Consts.CollectionKeys.IsGameNotification, out var isGameNotificationString) ?? false)
                && bool.TryParse(isGameNotificationString, out var isGameNotificationBool)
                ? isGameNotificationBool
                : false;

            var newPlayerNotificationData = new PlayerNotificationData(
                title: firebaseNotificationPayload.notification?.title ?? "No Title",
                body: firebaseNotificationPayload.notification?.body ?? "No Body",
                image: firebaseNotificationPayload.notification?.image ?? null,
                senderID: firebaseNotificationPayload.from ?? "No sender",
                targetID: authManager.UUID,
                notificationType: NotificationType.Simple,
                timestamp: DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                read: false,
                dataCollection: firebaseNotificationPayload.data,
                isGameNotification: isGameNotification
            );

            AddNewNotification(newPlayerNotificationData);
        }

        private async UniTask OnConfirmFriendRequest(PlayerNotificationData playerNotificationData)
        {
            if (!friendManager)
            {
                Debug.LogWarning("Couldn't confirm friend request because friend manager reference is null");
                return;
            }

            SetInteractivity(false);
            try
            {
                await friendManager.MakeFriendAction(FriendAction.AcceptRequest, playerNotificationData.senderID);
                analyticsManager.SendAnalytic(AnalyticType.AddFriends, 1);
            }
            catch (Exception e)
            {
                Debug.LogError(e);
            }
            finally
            {
                SetInteractivity(true);

                gameManager.RemoveNotification(playerNotificationData.GetHashCode());
                ClosePopUp();
            }
        }

        private async UniTask OnDeclineFriendRequest(PlayerNotificationData playerNotificationData)
        {
            if (!friendManager)
            {
                Debug.LogWarning("Couldn't confirm friend request because friend manager reference is null");
                return;
            }

            SetInteractivity(false);
            try
            {
                await friendManager.MakeFriendAction(FriendAction.DeclineRequest, playerNotificationData.senderID);
            }
            catch (Exception e)
            {
                Debug.LogError(e);
            }
            finally
            {
                SetInteractivity(true);

                gameManager.RemoveNotification(playerNotificationData.GetHashCode());
                ClosePopUp();
            }
        }

        /// <summary>
        /// Accepts a party invitation: joins the invited party through its join code and removes the invitation.
        /// An expired or invalid invitation is removed too; one that can't be used right now (e.g. in a match) is kept.
        /// </summary>
        private async UniTask OnConfirmPartyRequest(PlayerNotificationData playerNotificationData)
        {
            if (!friendManager)
            {
                Debug.LogWarning("Couldn't confirm party request because friend manager reference is null");
                return;
            }

            if (playerNotificationData is null)
            {
                Debug.LogWarning("Couldn't confirm party request because player notification data is null");
                return;
            }

            var invitationKey = GetPartyInvitationKey(playerNotificationData);
            if (!handledPartyInvitations.Add(invitationKey))
            {
                Debug.LogWarning("Party invitation was already accepted or declined");
                return;
            }

            var joinCode = GetPartyInvitationJoinCode(playerNotificationData);
            var isKeepingInvitation = false;

            SetInteractivity(false);
            try
            {
                if (string.IsNullOrEmpty(joinCode))
                {
                    Debug.LogWarning("Couldn't confirm party request because join code is null or empty");
                    promptFadeController?.Fade("This party invitation is no longer valid");
                }
                else
                {
                    switch (await friendManager.JoinToParty(joinCode))
                    {
                        case PartyJoinResult.Joined:
                            // PartyController already shows the "joined" prompt
                            break;
                        case PartyJoinResult.AlreadyJoined:
                            promptFadeController?.Fade("You are already in this party");
                            break;
                        case PartyJoinResult.Blocked:
                            isKeepingInvitation = true;
                            promptFadeController?.Fade("You can't join this party right now");
                            break;
                        default:
                            promptFadeController?.Fade("This party invitation has expired or is no longer valid");
                            break;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError(e);
                isKeepingInvitation = true;
            }
            finally
            {
                if (isKeepingInvitation)
                    handledPartyInvitations.Remove(invitationKey);
                else
                    await RemovePartyInvitation(playerNotificationData);

                await RefreshAfterPartyInvitationAction();
            }
        }

        /// <summary>
        /// Declines a party invitation. The friends service has no decline endpoint for messages,
        /// so declining removes the invitation from the pending notifications.
        /// </summary>
        private async UniTask OnDeclinePartyRequest(PlayerNotificationData playerNotificationData)
        {
            if (playerNotificationData is null)
            {
                Debug.LogWarning("Couldn't decline party request because player notification data is null");
                return;
            }

            if (!handledPartyInvitations.Add(GetPartyInvitationKey(playerNotificationData)))
            {
                Debug.LogWarning("Party invitation was already accepted or declined");
                return;
            }

            SetInteractivity(false);
            try
            {
                await RemovePartyInvitation(playerNotificationData);
            }
            finally
            {
                await RefreshAfterPartyInvitationAction();
            }
        }

        private static string GetPartyInvitationJoinCode(PlayerNotificationData playerNotificationData) =>
            playerNotificationData?.dataCollection is not null
            && playerNotificationData.dataCollection.TryGetValue(Consts.CollectionKeys.JoinCode, out var joinCode)
                ? joinCode
                : null;

        private static string GetPartyInvitationKey(PlayerNotificationData playerNotificationData) =>
            $"{playerNotificationData.senderID}|{GetPartyInvitationJoinCode(playerNotificationData)}|{playerNotificationData.timestamp}";

        private bool IsHandledPartyInvitation(PlayerNotificationData playerNotificationData) =>
            playerNotificationData is { notificationType: NotificationType.PartyInvite }
            && handledPartyInvitations.Contains(GetPartyInvitationKey(playerNotificationData));

        /// <summary>
        /// Removes the invitation (and any duplicate of it) from the notification list and waits for the cloud save,
        /// so the refresh that follows doesn't load it back.
        /// </summary>
        private async UniTask RemovePartyInvitation(PlayerNotificationData playerNotificationData)
        {
            var deletedQuantity = gameManager.PlayerNotificationDatas?.RemoveAll(x => x == playerNotificationData) ?? 0;
            if (deletedQuantity is 0)
                return;

            Debug.Log($"Deleted {deletedQuantity} party invitation notification(s) (hashcode: {playerNotificationData.GetHashCode()})");
            try
            {
                await gameManager.SavePublicGameDataAsync();
            }
            catch (Exception e)
            {
                Debug.LogError(e);
            }
        }

        private async UniTask RefreshAfterPartyInvitationAction()
        {
            // The popup may have been closed meanwhile (e.g. by OnPlayerJoined); don't leave a hidden popup blocking input
            if (IsPopUpOpen)
                SetInteractivity(true);
            else
                HidePopUp(isUpdatingInstances: false);

            await UpdateInstances();
        }

        private async UniTask OnConfirmReward(PlayerNotificationData playerNotificationData)
        {
            // TODO: valdiate with Game Desing if this functionality will be integrated
            await UniTask.CompletedTask;
        }


        /// <summary>
        /// Event called when a player is added to the part<br></br>
        /// If the player joined is the client, close the poppUp<br></br>
        /// Called from MatchManager inspector event
        /// </summary>
        /// <param name="playerID"></param>
        public void OnPlayerJoined(string playerID)
        {
            if (playerID != authManager.UUID)
                return;

            ClosePopUp();
        }
    }
}
