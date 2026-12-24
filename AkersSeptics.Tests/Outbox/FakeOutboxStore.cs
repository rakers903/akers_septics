using AkersSeptics.Core.Outbox;

namespace AkersSeptics.Tests.Outbox;

/// <summary>In-memory IOutboxStore test double so OutboxProcessor retry/backoff/manual-review logic can be unit tested without EF Core.</summary>
public class FakeOutboxStore : IOutboxStore
{
    public List<OutboxMessage> Messages { get; } = [];

    public Task EnqueueAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        Messages.Add(message);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<OutboxMessage>> GetDueMessagesAsync(int batchSize, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        IReadOnlyList<OutboxMessage> due = Messages
            .Where(m => (m.Status == OutboxStatus.Pending || m.Status == OutboxStatus.Failed)
                        && (m.NextAttemptAt == null || m.NextAttemptAt <= now))
            .OrderBy(m => m.CreatedAt)
            .Take(batchSize)
            .ToList();
        return Task.FromResult(due);
    }

    public Task<int> CountBacklogAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Messages.Count(m => m.Status == OutboxStatus.Pending || m.Status == OutboxStatus.Failed));

    public Task MarkSucceededAsync(Guid messageId, CancellationToken cancellationToken = default)
    {
        var message = Messages.First(m => m.Id == messageId);
        message.Status = OutboxStatus.Succeeded;
        message.AttemptCount += 1;
        return Task.CompletedTask;
    }

    public Task MarkFailedAndRescheduleAsync(Guid messageId, string error, DateTimeOffset nextAttemptAt, CancellationToken cancellationToken = default)
    {
        var message = Messages.First(m => m.Id == messageId);
        message.Status = OutboxStatus.Failed;
        message.AttemptCount += 1;
        message.NextAttemptAt = nextAttemptAt;
        message.LastError = error;
        return Task.CompletedTask;
    }

    public Task MarkManualReviewAsync(Guid messageId, string error, CancellationToken cancellationToken = default)
    {
        var message = Messages.First(m => m.Id == messageId);
        message.Status = OutboxStatus.ManualReview;
        message.AttemptCount += 1;
        message.LastError = error;
        return Task.CompletedTask;
    }
}
