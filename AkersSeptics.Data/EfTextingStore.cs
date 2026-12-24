using AkersSeptics.Core.Texting;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

public class EfTextingStore : ITextingStore
{
    private readonly AppDbContext _db;

    public EfTextingStore(AppDbContext db)
    {
        _db = db;
    }

    public Task<TextThread?> FindThreadByPhoneAsync(string customerPhone, CancellationToken cancellationToken = default) =>
        _db.TextThreads.FirstOrDefaultAsync(t => t.CustomerPhone == customerPhone, cancellationToken);

    public Task<TextThread?> FindThreadByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.TextThreads.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task AddThreadAsync(TextThread thread, CancellationToken cancellationToken = default)
    {
        _db.TextThreads.Add(thread);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateThreadAsync(TextThread thread, CancellationToken cancellationToken = default)
    {
        _db.TextThreads.Update(thread);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddMessageAsync(TextMessage message, CancellationToken cancellationToken = default)
    {
        _db.TextMessages.Add(message);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TextThread>> GetThreadsAsync(CancellationToken cancellationToken = default) =>
        await _db.TextThreads.OrderByDescending(t => t.LastMessageAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TextMessage>> GetMessagesAsync(Guid threadId, CancellationToken cancellationToken = default) =>
        await _db.TextMessages
            .Where(m => m.ThreadId == threadId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task MarkZohoSyncedAsync(Guid messageId, CancellationToken cancellationToken = default)
    {
        var message = await _db.TextMessages.FirstOrDefaultAsync(m => m.Id == messageId, cancellationToken);
        if (message is null)
        {
            return;
        }

        message.ZohoSyncedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }
}

public class EfCannedReplyStore : ICannedReplyStore
{
    private readonly AppDbContext _db;

    public EfCannedReplyStore(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<CannedReply>> GetActiveAsync(CancellationToken cancellationToken = default) =>
        await _db.CannedReplies.Where(r => r.IsActive).OrderBy(r => r.Name).ToListAsync(cancellationToken);
}
