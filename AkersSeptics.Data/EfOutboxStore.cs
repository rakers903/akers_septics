using AkersSeptics.Core.Outbox;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

public class EfOutboxStore : IOutboxStore
{
    private readonly AppDbContext _db;

    public EfOutboxStore(AppDbContext db)
    {
        _db = db;
    }

    public async Task EnqueueAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        if (message.IdempotencyKey is not null)
        {
            var exists = await _db.OutboxMessages
                .AnyAsync(m => m.IdempotencyKey == message.IdempotencyKey, cancellationToken);
            if (exists)
            {
                return;
            }
        }

        _db.OutboxMessages.Add(message);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OutboxMessage>> GetDueMessagesAsync(int batchSize, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        return await _db.OutboxMessages
            .Where(m => (m.Status == OutboxStatus.Pending || m.Status == OutboxStatus.Failed)
                        && (m.NextAttemptAt == null || m.NextAttemptAt <= now))
            .OrderBy(m => m.CreatedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountBacklogAsync(CancellationToken cancellationToken = default) =>
        _db.OutboxMessages
            .CountAsync(m => m.Status == OutboxStatus.Pending || m.Status == OutboxStatus.Failed, cancellationToken);

    public async Task MarkSucceededAsync(Guid messageId, CancellationToken cancellationToken = default)
    {
        var message = await _db.OutboxMessages.FirstAsync(m => m.Id == messageId, cancellationToken);
        message.Status = OutboxStatus.Succeeded;
        message.AttemptCount += 1;
        message.LastAttemptAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkFailedAndRescheduleAsync(Guid messageId, string error, DateTimeOffset nextAttemptAt, CancellationToken cancellationToken = default)
    {
        var message = await _db.OutboxMessages.FirstAsync(m => m.Id == messageId, cancellationToken);
        message.Status = OutboxStatus.Failed;
        message.AttemptCount += 1;
        message.LastAttemptAt = DateTimeOffset.UtcNow;
        message.NextAttemptAt = nextAttemptAt;
        message.LastError = error;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkManualReviewAsync(Guid messageId, string error, CancellationToken cancellationToken = default)
    {
        var message = await _db.OutboxMessages.FirstAsync(m => m.Id == messageId, cancellationToken);
        message.Status = OutboxStatus.ManualReview;
        message.AttemptCount += 1;
        message.LastAttemptAt = DateTimeOffset.UtcNow;
        message.NextAttemptAt = null;
        message.LastError = error;
        await _db.SaveChangesAsync(cancellationToken);
    }
}
