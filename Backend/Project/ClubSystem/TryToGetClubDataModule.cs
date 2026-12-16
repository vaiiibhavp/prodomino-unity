using HelperSharedLibrary;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using static Backend.UGSBackend;

namespace Backend.ClubSystem
{
    public class TryToGetClubDataModule(ILogger<TryToGetClubDataModule> logger, IGameApiClient gameApiClient)
    {
        private readonly ILogger<TryToGetClubDataModule> _logger = logger;
        private readonly IGameApiClient _gameApiClient = gameApiClient;

        [CloudCodeFunction(nameof(TryToGetClubData))]
        public async Task<string> TryToGetClubData(IExecutionContext executionContext, string parametersEncryptedJson)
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

            // Get the data from the encrypted parameters JSON
            var data = BackendHelper.ValidateEncriptedParameters
                (parametersEncryptedJson,
                executionContext.PlayerId,
                executionContext.AccessToken);

            if (!data.TryGetValue("clubName", out var clubNameToken) || clubNameToken is not string clubName)
                throw new ArgumentException("Missing or invalid club");

            // Only the player's own club can be read: the one the backend registered in their cloud save
            var clubKey = CloudSaveProperties.Club.ToString();
            var playerDataResponse = await UGSApiHelper.ProtectedLoadData(
                _gameApiClient, executionContext,
                customID: null,
                alternativePlayerID: null,
                isThrowingException: false,
                clubKey);

            var playerClubName = playerDataResponse?.FirstOrDefault(x => x?.key == clubKey)?.value?.ToObject<string>();
            if (string.IsNullOrEmpty(playerClubName) || !string.Equals(playerClubName, clubName, StringComparison.Ordinal))
                throw new ArgumentException("The player doesn't belong to the requested club.");

            // Read as the backend (the identity that creates and updates clubs) instead of with the player's Firebase token.
            // The player's token can be refused by Firestore for e-mail/password accounts, which made a newly created club
            // disappear from the Club screen while it kept working for Google accounts.
            var clubDataJson = await FirebaseApiHelper.GetDocumentAsBackendAsync
                (executionContext,
                _gameApiClient,
                collection: FirebaseApiHelper.clubsCollectionIdKey,
                documentId: clubName,
                _logger);

            _logger.LogInformation("Club data JSON retrieved for clubName: {ClubName}\nJson: {ClubJson}", clubName, clubDataJson);

            // Create an empty response to be filled later
            var clubResponse = new FirestoreClubDataResponse();

            // Check if the club data exists
            var clubData = !string.IsNullOrEmpty(clubDataJson)
                ? FirestoreClubData.ParseClubData(clubDataJson)
                : null;
            if (clubData is not null)
            {
                // Get club rank and update club data with it
                var clubRank = default(int?);
                try
                {
                    clubRank = await FirebaseApiHelper.GetClubRankAsBackendAsync(
                        executionContext,
                        _gameApiClient,
                        collection: FirebaseApiHelper.clubsCollectionIdKey,
                        targetClubId: clubName);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to get the rank of club {ClubName}", clubName);
                }

                // The club exists, so return it even if its live rank couldn't be calculated (it keeps its stored rank)
                if (clubRank.HasValue)
                {
                    _logger.LogInformation($"Club '{clubName}' rank: {clubRank.Value}");
                    clubData.clubRank = clubRank.Value;
                }
                else
                    _logger.LogWarning($"Club '{clubName}' not found in ranking. Keeping its stored rank.");

                // Fill the response
                clubResponse.playerClubData = clubData;
                clubResponse.clubResponseCodeType = Enums.ClubResponseCodeType.Success;
            }
            else
            { 
                _logger.LogWarning("Club data not found for clubName: {ClubName}", clubName);

                // Fill the response
                clubResponse.playerClubData = null;
                clubResponse.clubResponseCodeType = Enums.ClubResponseCodeType.ClubNotFound;
                clubResponse.message = "Club not found.";
            }

            // Derived key/iv for encrypting response
            var accessToken = executionContext.AccessToken ?? string.Empty;
            var derivedKey = SecurityHelper.DeriveKey(playerId, accessToken);
            var derivedIv = SecurityHelper.DeriveIV(playerId, accessToken);

            // Build response
            var clubDataResponseJson = JsonConvert.SerializeObject(clubResponse);
            _logger.LogInformation("Club data found for clubName: {ClubName}\nJson: {ClubJson}", clubName, clubDataResponseJson);

            var encryptedResponse = SecurityHelper.EncryptData(clubDataResponseJson, derivedKey, derivedIv);
            return JsonConvert.SerializeObject(encryptedResponse);
        }
    }
}
