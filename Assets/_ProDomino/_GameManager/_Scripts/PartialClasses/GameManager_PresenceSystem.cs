using Cysharp.Threading.Tasks;
using FirebaseWebGL.Scripts.FirebaseBridge;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.Networking;
#endif

namespace ProDomino.GameSystem
{
    /// <summary>
    /// This partial class reads other players' online state from the session heartbeat in RTDB (users/{id}/status + lastHeartbeat).
    /// WebGL only: the heartbeat is only written by WebGL builds (see GameManager_SessionSystem).
    /// </summary>
    public partial class GameManager
    {
        /// <summary>
        /// A heartbeat older than this means the player is offline. Matches the session TIMEOUT in firebasedatabase.jslib.
        /// </summary>
        public const int PresenceTimeoutSeconds = 60;

        private readonly Dictionary<string, UniTaskCompletionSource<Dictionary<string, bool>>> pendingPresenceRequests = new();

        /// <summary>
        /// Whether online status can be shown on this platform. WebGL builds only; the Editor reads it through
        /// the RTDB REST API so the UI can be checked without a build.
        /// </summary>
        public static bool IsPresenceSupported => IsValidPlatformToUseJSlib() || Application.isEditor;

        /// <summary>
        /// Fetches the online state of all the given players in a single batch.
        /// Returns playerId → isOnline; players that could not be read are missing from the result.
        /// </summary>
        public async UniTask<Dictionary<string, bool>> TryToGetPlayersOnlineStatus(IEnumerable<string> playerIds, CancellationToken cancellationToken = default)
        {
            var ids = playerIds?
                .Where(id => !string.IsNullOrEmpty(id))
                .Distinct()
                .ToArray() ?? Array.Empty<string>();

            if (ids.Length == 0 || !IsPresenceSupported)
                return new();

#if UNITY_EDITOR
            if (!IsValidPlatformToUseJSlib())
                return await GetPlayersOnlineStatusRest(ids, cancellationToken);
#endif

            var requestId = Guid.NewGuid().ToString("N");
            var completionSource = new UniTaskCompletionSource<Dictionary<string, bool>>();
            pendingPresenceRequests[requestId] = completionSource;

            try
            {
                FirebaseDatabase.GetUsersPresence(
                    requestId,
                    JsonConvert.SerializeObject(ids),
                    gameObject.name,
                    nameof(OnUsersPresenceReceived),
                    nameof(OnUsersPresenceFailed));

                var (isTimeout, result) = await completionSource.Task
                    .AttachExternalCancellation(cancellationToken)
                    .TimeoutWithoutException(TimeSpan.FromSeconds(10), DelayType.Realtime);

                if (isTimeout)
                    Debug.LogWarning("[Presence] Request timed out.");

                return isTimeout ? new() : result ?? new();
            }
            finally
            {
                pendingPresenceRequests.Remove(requestId);
            }
        }

        /// <summary>
        /// Online means status == 1 and a heartbeat less than <see cref="PresenceTimeoutSeconds"/> old.
        /// </summary>
        private static bool IsOnline(int status, long lastHeartbeat) =>
            status == 1
            && lastHeartbeat > 0
            && DateTimeOffset.UtcNow.ToUnixTimeSeconds() - lastHeartbeat < PresenceTimeoutSeconds;

        /// <summary>
        /// jslib callback of GetUsersPresence
        /// </summary>
        public void OnUsersPresenceReceived(string json)
        {
            try
            {
                var response = JObject.Parse(json);
                var requestId = response["requestId"]?.ToString();

                if (string.IsNullOrEmpty(requestId) || !pendingPresenceRequests.TryGetValue(requestId, out var completionSource))
                    return;

                var result = new Dictionary<string, bool>();
                if (response["users"] is JObject users)
                    foreach (var user in users.Properties())
                        result[user.Name] = IsOnline(user.Value.Value<int?>("status") ?? 0, user.Value.Value<long?>("lastHeartbeat") ?? 0);

                completionSource.TrySetResult(result);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Presence] Could not parse presence response: {ex.Message}");
            }
        }

        /// <summary>
        /// jslib fallback of GetUsersPresence. The error carries no request id, so every pending request ends empty.
        /// </summary>
        public void OnUsersPresenceFailed(string error)
        {
            Debug.LogWarning($"[Presence] Request failed: {error}");

            foreach (var completionSource in pendingPresenceRequests.Values.ToArray())
                completionSource.TrySetResult(new());
        }

#if UNITY_EDITOR
        /// <summary>
        /// Editor-only stand-in for the jslib call (the Firebase JS SDK only exists in the WebGL page).
        /// Reads the same two fields per player through the RTDB REST API.
        /// </summary>
        private async UniTask<Dictionary<string, bool>> GetPlayersOnlineStatusRest(string[] ids, CancellationToken cancellationToken)
        {
            async UniTask<string> Get(string id, string field)
            {
                using var request = UnityWebRequest.Get($"{RtdbRestUrl}/users/{Uri.EscapeDataString(id)}/{field}.json");
                request.timeout = 10;

                try
                {
                    await request.SendWebRequest().WithCancellation(cancellationToken);
                    return request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text : null;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    return null;
                }
            }

            var reads = ids.Select(async id =>
            {
                var (status, lastHeartbeat) = await UniTask.WhenAll(Get(id, "status"), Get(id, "lastHeartbeat"));
                return (id,
                    isOnline: IsOnline(int.TryParse(status, out var s) ? s : 0, long.TryParse(lastHeartbeat, out var h) ? h : 0));
            });

            var results = await UniTask.WhenAll(reads);
            return results.ToDictionary(r => r.id, r => r.isOnline);
        }
#endif
    }
}
