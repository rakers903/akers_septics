namespace AkersSeptics.Core.Webhooks;

/// <summary>
/// Stores inbound webhook event IDs (Markate events, SMS delivery receipts,
/// payment events) so a replayed/duplicated delivery is processed at most
/// once (project_start_revised.md Section 3, principle 5: idempotent webhooks).
/// </summary>
public interface IWebhookEventStore
{
    /// <summary>
    /// Attempts to record <paramref name="eventId"/> from <paramref name="source"/> as seen.
    /// Returns true the first time (caller should process the event), false if it was already recorded (caller should ignore it).
    /// </summary>
    Task<bool> TryMarkProcessedAsync(string source, string eventId, CancellationToken cancellationToken = default);
}
