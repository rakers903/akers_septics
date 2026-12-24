namespace AkersSeptics.Core.Outbox;

/// <summary>Persistence abstraction for the outbox so the worker (AkersSeptics.Jobs) does not depend on EF Core directly.</summary>
public interface IOutboxStore
{
    Task EnqueueAsync(OutboxMessage message, CancellationToken cancellationToken = default);

    /// <summary>Returns pending/failed messages whose NextAttemptAt has elapsed, oldest first, up to <paramref name="batchSize"/>.</summary>
    Task<IReadOnlyList<OutboxMessage>> GetDueMessagesAsync(int batchSize, CancellationToken cancellationToken = default);

    Task<int> CountBacklogAsync(CancellationToken cancellationToken = default);

    Task MarkSucceededAsync(Guid messageId, CancellationToken cancellationToken = default);

    Task MarkFailedAndRescheduleAsync(Guid messageId, string error, DateTimeOffset nextAttemptAt, CancellationToken cancellationToken = default);

    Task MarkManualReviewAsync(Guid messageId, string error, CancellationToken cancellationToken = default);
}
