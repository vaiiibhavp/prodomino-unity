using HelperSharedLibrary;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using static Backend.UGSBackend;
using static HelperSharedLibrary.ConfigData;
using static HelperSharedLibrary.Enums;
using static HelperSharedLibrary.ExceptionHelper;

namespace Backend.LeaderboardSystem;

public class UpdateLeaderboardScoreByMatchResultModule(ILogger<UpdateLeaderboardScoreByMatchResultModule> logger, IGameApiClient gameApiClient)
{
    private readonly ILogger<UpdateLeaderboardScoreByMatchResultModule> _logger = logger;
    private readonly IGameApiClient _gameApiClient = gameApiClient;

    [CloudCodeFunction(nameof(UpdateLeaderboardScoreByMatchResult))]
    public async Task<string> UpdateLeaderboardScoreByMatchResult(IExecutionContext executionContext, string parametersEncryptedJson)
    {
        // Validate the execution context
        if (executionContext is null)
            throw new ArgumentNullException(nameof(executionContext), "Execution context cannot be null.");

        // Check if the execution context is null
        BackendHelper.ContextValidation(executionContext);

        // Get the player ID from the execution context and validate it
        var playerId = executionContext.PlayerId;
        if (string.IsNullOrEmpty(playerId))
            throw new Exception("Player ID is invalid or null.");

        // Decrypt and parse parameters
        var data = BackendHelper.ValidateEncriptedParameters(
            parametersEncryptedJson,
            executionContext.PlayerId,
            executionContext.AccessToken);

        // Validate required parameters
        if (!data.TryGetValue("leaderboardId", out var leaderboardIdToken) || leaderboardIdToken is not string leaderboardId)
            throw new ArgumentException("Missing or invalid 'leaderboardId'");

        var resultPosition = 0;
        if (!data.TryGetValue("resultPosition", out var resultPositionObj) || !int.TryParse(resultPositionObj.ToString(), out resultPosition) || resultPosition is < 1 or > 4)
            throw new ArgumentException("Missing or invalid 'resultPosition'");

        float matchEMC = 0f;
        if (!data.TryGetValue("matchEMC", out var matchEMCObj) || !float.TryParse(matchEMCObj.ToString(), out matchEMC))
            _logger.LogWarning("matchEMC missing or invalid. Defaulting to 0.");

        // Load Game Data
        var gameDataResponse = await UGSApiHelper.ProtectedLoadData
            (_gameApiClient, executionContext,
            customID: customID,
            alternativePlayerID: null,
            isThrowingException: false,
            CloudSaveProperties.Config.ToString());

        // Validate and parse Game Data configuration
        var configData = gameDataResponse?.FirstOrDefault(x => x?.key == CloudSaveProperties.Config.ToString())?.value?.ToObject<ConfigData>();
        if (configData is null or { leaderboardConfig: null or { maxPlayers: 0 } })
            throw new UGSException("Game Data configuration invalid.");

        // Define keys for player data retrieval
        var matchIDKey = CloudSaveProperties.Match.ToString();
        var analyticsIDKey = CloudSaveProperties.Analytics.ToString();
        var clubIDKey = CloudSaveProperties.Club.ToString();
        var nationalityKey = CloudSaveProperties.Nationality.ToString();
        var firebaseIDKey = CloudSaveProperties.FirebaseID.ToString();
        var firebaseIDTokenKey = CloudSaveProperties.FirebaseIDToken.ToString();
        var firebaseRefreshTokenKey = CloudSaveProperties.FirebaseRefreshToken.ToString();

        // Load current player data
        var playerDataResponse = await UGSApiHelper.ProtectedLoadData
            (_gameApiClient, executionContext,
            customID: null,
            alternativePlayerID: null,
            isThrowingException: false,
            matchIDKey, analyticsIDKey, clubIDKey, nationalityKey,
            firebaseIDKey, firebaseIDTokenKey, firebaseRefreshTokenKey);

        // Parse player data with safe defaults
        var playerMatchData = playerDataResponse?.FirstOrDefault(x => x?.key == matchIDKey)?.value?.ToObject<PlayerMatchData>() ?? new();
        var playerAnalyticsData = playerDataResponse?.FirstOrDefault(x => x?.key == analyticsIDKey)?.value?.ToObject<AnalyticsData>() ?? new AnalyticsData();
        var playerNationalityData = playerDataResponse?.FirstOrDefault(x => x?.key == nationalityKey)?.value?.ToObject<NationalityData>() ?? new NationalityData();

        // Derived key/iv for encrypting response
        var accessToken = executionContext.AccessToken ?? string.Empty;
        var derivedKey = SecurityHelper.DeriveKey(playerId, accessToken);
        var derivedIv = SecurityHelper.DeriveIV(playerId, accessToken);

        // Get current player score from leaderboard
        var leaderboardData = await UGSApiHelper.GetPlayerScore(executionContext, leaderboardId);
        var tier = leaderboardData is not null && Enum.TryParse<LeaderboardTier>(leaderboardData.tier, out var _tier) ? _tier : LeaderboardTier.ClassC;

        // Update ELO
        var kFactor = configData.leaderboardConfig.kFactorByTier
            ?.FirstOrDefault(k => k.leaderboardTier == tier)
            ?.kFactor
            ?? 10;

        // If the result prosition is 1st it measn they win the match (also consider 2v2)
        var isVictory = resultPosition is 1;

        UpdateELO(ref playerMatchData, matchEMC, isVictory, configData.leaderboardConfig.maxEMCImpact, kFactor);

        // Update leaderboard score first: it is the main purpose of this function, so a failure in the
        // optional Firebase updates below (club, nationality) must never stop the score from being posted.
        var (leaderboardResult, newLeaderboardData) = await ModifyPlayerScore(executionContext, playerMatchData, leaderboardId, isVictory, configData, leaderboardData);

        // Refresh the leaderboardData with the new one (score updated)
        leaderboardData = newLeaderboardData ?? leaderboardData ?? new();

        // Update analytics (before the club update, which copies these stats into the club member entry)
        UpdateAnalytics(ref playerMatchData, ref playerAnalyticsData, leaderboardId, leaderboardData, resultPosition);

        // Update the player's club entry: stats always, club score on a victory (non-fatal)
        try
        {
            await UpdateClubMemberData(executionContext, _gameApiClient,
                isVictory, playerMatchData, playerAnalyticsData, configData, playerDataResponse, clubIDKey, firebaseIDKey, firebaseIDTokenKey, firebaseRefreshTokenKey);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to update club data for player {PlayerId}. The leaderboard score was still posted.", playerId);
        }

        // Update nationality leaderboard score based on the match result (non-fatal)
        try
        {
            await UpdateNationalityLeaderboardScore(executionContext, _gameApiClient,
                playerNationalityData.nationalityType, leaderboardId, leaderboardData?.score ?? 0,
                _logger);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to update nationality leaderboard for player {PlayerId}. The leaderboard score was still posted.", playerId);
        }

        // Save updated player match data
        await UGSApiHelper.ProtectedSaveData(_gameApiClient, executionContext, 
            new() 
            { 
                [matchIDKey] = playerMatchData,
                [analyticsIDKey] = playerAnalyticsData
            });

        // Build response
        var responseObj = new UpdateLeaderboardScoreByMatchResultResponse(leaderboardId, leaderboardResult);
        var responseJson = JsonConvert.SerializeObject(responseObj);
        var encryptedResponse = SecurityHelper.EncryptData(responseJson, derivedKey, derivedIv);
        return JsonConvert.SerializeObject(encryptedResponse);
    }

    /// <summary>
    /// Updates the player's entry in their club after a competitive match.<br></br>
    /// Always copies their Elo, games played and placements (shown in the club Members list);
    /// on a victory it also counts the win toward the club score and refreshes the club rank.
    /// </summary>
    private async Task UpdateClubMemberData(IExecutionContext executionContext, IGameApiClient gameApiClient,
        bool isVictory, PlayerMatchData playerMatchData, AnalyticsData playerAnalyticsData,
        ConfigData configData, ResponseData?[]? playerDataResponse,
        string clubIDKey, string firebaseIDKey, string firebaseIDTokenKey, string firebaseRefreshTokenKey)
    {
        // The club key holds the club name (document id) as a plain string, empty when not in a club
        var clubName = playerDataResponse?.FirstOrDefault(x => x?.key == clubIDKey)?.value?.ToObject<string>();
        if (string.IsNullOrEmpty(clubName))
            return;

        var firebaseId = playerDataResponse?.FirstOrDefault(x => x?.key == firebaseIDKey)?.value?.ToObject<string>();
        var firebaseIdToken = playerDataResponse?.FirstOrDefault(x => x?.key == firebaseIDTokenKey)?.value?.ToObject<string>();
        var firebaseRefreshToken = playerDataResponse?.FirstOrDefault(x => x?.key == firebaseRefreshTokenKey)?.value?.ToObject<string>();
        if (string.IsNullOrEmpty(firebaseId) || string.IsNullOrEmpty(firebaseIdToken) || string.IsNullOrEmpty(firebaseRefreshToken))
        {
            _logger.LogWarning("Missing Firebase credentials. Club {ClubName} will not be updated.", clubName);
            return;
        }

        // Apply the change on the latest club document; it is re-applied if another update lands first, so the
        // victory is counted exactly once and other members' changes are kept
        var (status, _) = await FirebaseApiHelper.UpdateClubDocumentAsync(
            executionContext, gameApiClient, firebaseIdToken, firebaseRefreshToken, clubName,
            applyChange: clubData => BuildClubMatchChange(clubData, firebaseId, isVictory, playerMatchData, playerAnalyticsData, configData.clubsConfig),
            logger: _logger);

        switch (status)
        {
            case ClubUpdateStatus.Updated:
                _logger.LogInformation("Club {ClubName} member data updated successfully.", clubName);
                break;
            case ClubUpdateStatus.NoChange:
            case ClubUpdateStatus.NotFound:
                _logger.LogWarning("The club {ClubName} was not found or has no member with id {PlayerId}", clubName, firebaseId);
                return;
            default:
                _logger.LogWarning("Failed to update club {ClubName} member data ({Status}).", clubName, status);
                return;
        }

        if (!isVictory)
            return;

        // The rank is derived from every club's stored score, so it is refreshed after the new score is saved.
        // It is a single value recalculated from scratch, so it is written on its own (no members array involved).
        var clubRank = await FirebaseApiHelper.GetClubRankAsync(
            firebaseIdToken,
            firebaseRefreshToken,
            collection: FirebaseApiHelper.clubsCollectionIdKey,
            targetClubId: clubName,
            _logger);

        if (!clubRank.HasValue)
        {
            _logger.LogWarning($"Club '{clubName}' not found in ranking.");
            return;
        }

        _logger.LogInformation($"Club '{clubName}' rank: {clubRank.Value}");
        await FirebaseApiHelper.PatchDocumentAsync(
            executionContext,
            gameApiClient,
            collection: FirebaseApiHelper.clubsCollectionIdKey,
            documentId: clubName,
            documentFields: new
            {
                clubRank = new { integerValue = clubRank.Value },
                updatedAt = new { timestampValue = DateTime.UtcNow.ToString("o") }
            },
            updateFieldPaths: ["clubRank", "updatedAt"]);
    }

    /// <summary>
    /// Builds the club document change for a finished match on a freshly read club: copies the player's stats and,
    /// on a victory, counts it toward the club score. Returns null if the player is no longer a member.
    /// </summary>
    private ClubDocumentChange? BuildClubMatchChange(FirestoreClubData clubData, string firebaseId, bool isVictory,
        PlayerMatchData playerMatchData, AnalyticsData playerAnalyticsData, ClubsConfig clubsConfig)
    {
        var currentMember = clubData.members?.FirstOrDefault(x => x.firebaseMemberId == firebaseId);
        if (currentMember is null)
            return null;

        // Copy the stats other members see in the club Members list and recalculate the member's club victories.
        // Everything is derived from the player's saved totals (nothing is incremented), so re-applying this change
        // can't count anything twice, and an earlier update that never landed is corrected here.
        currentMember.SetStats(playerMatchData.elo, playerAnalyticsData, winsNotYetCounted: isVictory ? 1 : 0);

        // Recalculate the score before serializing the members, so both are written together
        var scoreUpdated = TryToRecalculateClubScore(clubData, clubsConfig);

        var members = FirebaseApiHelper.BuildFirestoreMembersArray(clubData.members!);
        var updatedAt = new { timestampValue = DateTime.UtcNow.ToString("o") };

        return scoreUpdated
            ? new ClubDocumentChange(new { score = new { integerValue = clubData.score }, members, updatedAt }, "score", "members", "updatedAt")
            : new ClubDocumentChange(new { members, updatedAt }, "members", "updatedAt");
    }

    /// <summary>
    /// Updates the ELO rating based on the match result.<br></br>
    /// </summary>
    /// <param name="playerMatchData"></param>
    /// <param name="matchEMC"></param>
    /// <param name="isVictory"></param>
    /// <param name="maxImpact"></param>
    /// <param name="KFactor"></param>
    private void UpdateELO(ref PlayerMatchData playerMatchData, float matchEMC, bool isVictory, int maxImpact, int KFactor)
    {
        var currentElo = playerMatchData.elo;

        // Scale EMC by K
        var scaledEMC = matchEMC * (KFactor / 10f);

        // Apply Max Impact
        if (Math.Abs(scaledEMC) > maxImpact)
            scaledEMC = Math.Sign(scaledEMC) * maxImpact;

        var baf = isVictory ? 10 : -5; // Best Answer Factor based on win/loss

        var newElo = Math.Max(0, currentElo + baf + (int)Math.Round(scaledEMC));

        _logger.LogInformation($"Updating ELO: OldELO={currentElo}, BAF={baf}, EMC={scaledEMC:F2}, NewELO={newElo}");
        playerMatchData.elo = newElo;
    }

    /// <summary>
    /// Updates the analytics data based on the match result.<br></br>
    /// </summary>
    /// <param name="matchData"></param>
    /// <param name="analyticsData"></param>
    /// <param name="isVictory"></param>
    private void UpdateAnalytics(ref PlayerMatchData matchData, ref AnalyticsData analyticsData, string leaderboardId, LeaderboardData leaderboardData, int resultPosition)
    {
        ref int activeStreak = ref matchData.winStreak;
        ref int resetStreak = ref matchData.loseStreak;
        var isVictory = resultPosition is 1;

        if (!isVictory)
        {
            activeStreak = ref matchData.loseStreak;
            resetStreak = ref matchData.winStreak;
        }

        // Update win/lose streaks
        activeStreak++;
        resetStreak = 0;

        // Check if the player won the match
        if (isVictory)
        {
            // Increase the victory count
            analyticsData.competitiveVictoriesCount += 1;
            
            // Update the longest streaks in analytics
            analyticsData.competitiveVictoryLongestStreak = Math.Max(analyticsData.competitiveVictoryLongestStreak, matchData.winStreak);
        }
        else
        { 
            // Increase the defeat count
            analyticsData.competitiveDefeatsCount += 1;

            // Also, register the exact position of the player in the match
            switch (resultPosition)
            {
                case 2: analyticsData.competitive2ndPositionCount += 1; break;
                case 3: analyticsData.competitive3rdPositionCount += 1; break;
                case 4: analyticsData.competitive4thPositionCount += 1; break;
            }

            // Update the longest streaks in analytics
            analyticsData.competitiveDefeatLongestStreak = Math.Max(analyticsData.competitiveDefeatLongestStreak, matchData.loseStreak);
        }

        // Try to update the mas record of the player
        if (leaderboardData is not null && !string.IsNullOrEmpty(leaderboardId))
        {
            analyticsData.leaderboardRecords ??= new();
            var leaderboardRecord = analyticsData.leaderboardRecords.FirstOrDefault(x => x.leaderboardId == leaderboardId);
            if (leaderboardRecord == null)
            {
                // Register the new record so the best score/tier is actually saved
                leaderboardRecord = new() { leaderboardId = leaderboardId };
                analyticsData.leaderboardRecords.Add(leaderboardRecord);
            }

            if (leaderboardData.score > leaderboardRecord.higherScore)
                leaderboardRecord.higherScore = leaderboardData.score;

            if (Enum.TryParse<LeaderboardTier>(leaderboardData.tier, out var leaderboardTier) && leaderboardTier > leaderboardRecord.higherTier)
                leaderboardRecord.higherTier = leaderboardTier;
        }
    }

    /// <summary>
    /// Modifies the player's score in the leaderboard based on the match result.<br></br>
    /// </summary>
    /// <param name="contextData"></param>
    /// <param name="playerMatchData"></param>
    /// <param name="leaderboardId"></param>
    /// <param name="isVictory"></param>
    /// <param name="configData"></param>
    /// <param name="leaderboardData"></param>
    /// <returns></returns>
    private async Task<(UpdateLeaderboardScoreByMatchResultResponseEntry updateLeaderboardScoreByMatchResultResponseEntry, LeaderboardData? leaderboardData)> ModifyPlayerScore(IExecutionContext contextData, PlayerMatchData playerMatchData, string leaderboardId, bool isVictory, ConfigData configData, LeaderboardData? leaderboardData)
    {
        ref int activeStreak = ref playerMatchData.winStreak;
        if (!isVictory)
            activeStreak = ref playerMatchData.loseStreak;

        // Get the streaks configuration based on victory or defeat
        var streaks = isVictory ? configData.leaderboardConfig.victoryStreaks : configData.leaderboardConfig.defeatStreaks;
        var referenceStreak = activeStreak;

        // Find the score delta based on the current streak
        int scoreDelta = streaks?
            .Where(s => s.startStreak <= referenceStreak && (s.targetStreak == null || referenceStreak < s.targetStreak))
            .OrderByDescending(s => s.startStreak)
            .FirstOrDefault()?.streakScore ?? 0;

        try
        {
            // If the leaderboard data is not null, add the registered score to the score delta
            if (leaderboardData is not null and { score: double registeredScore })
                scoreDelta += (int)registeredScore;

            // Ensure score does not go below 0
            scoreDelta = Math.Max(0, scoreDelta);
            
            // Add the score to the player's leaderboard score
            leaderboardData = await UGSApiHelper.AddPlayerScore(contextData, scoreDelta, leaderboardId);

            _logger.LogInformation($"Player {contextData.PlayerId} score updated. ScoreDelta={scoreDelta}, Victory={isVictory}");
            return (new UpdateLeaderboardScoreByMatchResultResponseEntry(isVictory, scoreDelta, playerMatchData.winStreak, playerMatchData.loseStreak), leaderboardData);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to update score for player {PlayerId}", contextData.PlayerId);
            throw;
        }
    }

    /// <summary>
    /// Recalculates the club score from its members' victories and the win factor defined in the clubs config.<br></br>
    /// </summary>
    /// <returns>Returns true if the club score was updated successfully, otherwise false.</returns>
    private bool TryToRecalculateClubScore(FirestoreClubData firestoreClubData, ClubsConfig clubsConfig)
    {
        if (clubsConfig is null or { winFactor: <= 0 })
        {
            _logger.LogWarning("Clubs config is missing or its win factor is invalid. Club score will not be updated.");
            return false;
        }

        // Update club score according to its members contributions and the win factor defined in the clubs config
        var totalVictories = firestoreClubData.members.Sum(x => x.victories);
        firestoreClubData.score = totalVictories / clubsConfig.winFactor;

        return true;
    }

    /// <summary>
    /// Updates the leaderboard score for a player based on their nationality.
    /// </summary>
    /// <param name="executionContext">The execution context containing player information.</param>
    /// <param name="gameApiClient">The game API client used to interact with the leaderboard service.</param>
    /// <param name="playerNationality">The nationality of the player.</param>
    /// <param name="leaderboardId">The identifier of the leaderboard to update.</param>
    /// <param name="score">The score to be recorded for the player.</param>
    /// <param name="_logger">Optional logger for logging information and warnings.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private static async Task UpdateNationalityLeaderboardScore(IExecutionContext executionContext, IGameApiClient gameApiClient,
        NationalityType playerNationality, string leaderboardId, double score, 
        ILogger? _logger = null)
    {
        try
        {
            _logger?.LogInformation("Trying to update nationality leaderboard score for player {PlayerId}", 
                executionContext.PlayerId);

            // Get the player's username to be used in the leaderboard entry
            var playerUsername = await UGSApiHelper.GetUsername(executionContext, _logger: _logger).ConfigureAwait(false);

            // Call firebase real-time database to update the player's score in the nationality leaderboard
            await FirebaseApiHelper.UpsertLeaderboardScoreAsync
                (executionContext, gameApiClient,
                playerNationality, leaderboardId, executionContext!.PlayerId!, playerUsername, score,
                _logger);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, $"Failed to update nationality leaderboard score for player {executionContext.PlayerId}");
            throw;
        }
    }
}
