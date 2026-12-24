using AkersSeptics.Core.Outbox;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

public class EfManualReviewQueue : IManualReviewQueue
{
    private readonly AppDbContext _db;

    public EfManualReviewQueue(AppDbContext db)
    {
        _db = db;
    }

    public async Task EnqueueAsync(ManualReviewItem item, CancellationToken cancellationToken = default)
    {
        _db.ManualReviewItems.Add(item);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ManualReviewItem>> GetOpenItemsAsync(CancellationToken cancellationToken = default) =>
        await _db.ManualReviewItems
            .Where(m => !m.Resolved)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task ResolveAsync(Guid itemId, string resolvedBy, string resolutionNotes, CancellationToken cancellationToken = default)
    {
        var item = await _db.ManualReviewItems.FirstAsync(m => m.Id == itemId, cancellationToken);
        item.Resolved = true;
        item.ResolvedBy = resolvedBy;
        item.ResolutionNotes = resolutionNotes;
        item.ResolvedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }
}
