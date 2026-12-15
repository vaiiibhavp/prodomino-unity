using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Threading.Tasks;

namespace HelperSharedLibrary
{
    /// <summary>Outcome of a write that only succeeds if the document was not changed since it was read.</summary>
    public enum ConditionalWriteResult
    {
        /// <summary>The write was applied.</summary>
        Written,
        /// <summary>The document changed since it was read, so the write was rejected and nothing was applied.</summary>
        Conflict,
        /// <summary>Any other error. Whether the write was applied is unknown, so it must not be retried.</summary>
        Failed
    }

    public enum ClubUpdateStatus
    {
        Updated,
        /// <summary>The change decided there was nothing to write (for example the member already left).</summary>
        NoChange,
        NotFound,
        /// <summary>Other updates kept changing the document; gave up after the maximum attempts.</summary>
        Conflict,
        Failed
    }

    /// <summary>A change to a club document: the Firestore fields to write and their update mask.</summary>
    public sealed class ClubDocumentChange
    {
        public object Fields { get; }
        public string[] FieldPaths { get; }

        public ClubDocumentChange(object fields, params string[] fieldPaths)
        {
            Fields = fields ?? throw new ArgumentNullException(nameof(fields));
            FieldPaths = fieldPaths is { Length: > 0 } ? fieldPaths : throw new ArgumentException("At least one field path is required.", nameof(fieldPaths));
        }
    }

    /// <summary>
    /// Read-modify-write of a club document without lost updates (optimistic concurrency).<br></br>
    /// Each attempt reads the document, applies the change to that fresh copy and writes it only if the document's
    /// updateTime is still the one that was read (Firestore precondition). If another update got in first the write is
    /// rejected, nothing is applied, and the change is re-applied to the newer document. A change is therefore applied
    /// exactly once, on top of every other update, so increments are never lost or counted twice.
    /// </summary>
    public static class ClubDocumentConcurrency
    {
        public const int DefaultMaxAttempts = 10;

        private static readonly Random random = new Random();

        /// <summary>
        /// Reads the document's updateTime exactly as Firestore returned it. It must not be converted to a DateTime:
        /// that drops the microseconds and the precondition would never match.
        /// </summary>
        public static string ReadUpdateTime(string firestoreJson)
        {
            if (string.IsNullOrEmpty(firestoreJson))
                return null;

            using var reader = new JsonTextReader(new StringReader(firestoreJson)) { DateParseHandling = DateParseHandling.None };
            return JObject.Load(reader)["updateTime"]?.Value<string>();
        }

        /// <param name="readDocument">Reads the club document (raw Firestore REST JSON), or null if it doesn't exist.</param>
        /// <param name="writeIfUnchanged">Writes the change only if the document's updateTime still equals the given one.</param>
        /// <param name="applyChange">
        /// Applies the change to a freshly read club and returns what to write, or null to write nothing.
        /// It can run several times, each time on a new copy, so it must only depend on the club it receives.
        /// </param>
        public static async Task<(ClubUpdateStatus Status, FirestoreClubData Club)> UpdateAsync(
            Func<Task<string>> readDocument,
            Func<ClubDocumentChange, string, Task<ConditionalWriteResult>> writeIfUnchanged,
            Func<FirestoreClubData, ClubDocumentChange> applyChange,
            Action<string> log = null,
            int maxAttempts = DefaultMaxAttempts,
            Func<int, Task> waitBeforeRetry = null)
        {
            if (readDocument is null || writeIfUnchanged is null || applyChange is null)
                throw new ArgumentNullException(readDocument is null ? nameof(readDocument) : writeIfUnchanged is null ? nameof(writeIfUnchanged) : nameof(applyChange));

            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                var json = await readDocument().ConfigureAwait(false);
                var club = !string.IsNullOrEmpty(json) ? FirestoreClubData.ParseClubData(json) : null;
                if (club is null)
                    return (ClubUpdateStatus.NotFound, null);

                var updateTime = ReadUpdateTime(json);
                if (string.IsNullOrEmpty(updateTime))
                {
                    log?.Invoke("Club document has no updateTime, so it can't be updated safely.");
                    return (ClubUpdateStatus.Failed, club);
                }

                var change = applyChange(club);
                if (change is null)
                    return (ClubUpdateStatus.NoChange, club);

                switch (await writeIfUnchanged(change, updateTime).ConfigureAwait(false))
                {
                    case ConditionalWriteResult.Written:
                        return (ClubUpdateStatus.Updated, club);

                    case ConditionalWriteResult.Conflict:
                        log?.Invoke($"Club document changed by another update (attempt {attempt}/{maxAttempts}). Retrying on the newer version.");
                        await (waitBeforeRetry ?? WaitWithJitter)(attempt).ConfigureAwait(false);
                        break;

                    default:
                        // Not retried: the write may have been applied, and applying the change again would count it twice
                        return (ClubUpdateStatus.Failed, club);
                }
            }

            log?.Invoke($"Club document kept changing; gave up after {maxAttempts} attempts.");
            return (ClubUpdateStatus.Conflict, null);
        }

        // Exponential backoff with full jitter (about 25ms, 50ms, 100ms... up to 1.6s), so competing retries spread apart
        private static Task WaitWithJitter(int attempt)
        {
            int milliseconds;
            lock (random)
                milliseconds = random.Next(10, 25 * (1 << Math.Min(attempt - 1, 6)) + 10);
            return Task.Delay(milliseconds);
        }
    }
}
