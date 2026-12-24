using AkersSeptics.Core.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

public class EfSlotHoldStore : ISlotHoldStore
{
    private readonly AppDbContext _db;

    public EfSlotHoldStore(AppDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(SlotHold hold, CancellationToken cancellationToken = default)
    {
        _db.SlotHolds.Add(hold);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> HasConflictingHoldAsync(
        string serviceAreaZip,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        string excludingSessionId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        return await _db.SlotHolds.AnyAsync(
            h => h.ServiceAreaZip == serviceAreaZip
                 && !h.Released
                 && h.ExpiresAt > now
                 && h.HolderSessionId != excludingSessionId
                 && h.WindowStart < windowEnd
                 && h.WindowEnd > windowStart,
            cancellationToken);
    }

    public async Task ReleaseAsync(Guid holdId, CancellationToken cancellationToken = default)
    {
        var hold = await _db.SlotHolds.FirstOrDefaultAsync(h => h.Id == holdId, cancellationToken);
        if (hold is null)
        {
            return;
        }

        hold.Released = true;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<SlotHold?> GetAsync(Guid holdId, CancellationToken cancellationToken = default) =>
        _db.SlotHolds.FirstOrDefaultAsync(h => h.Id == holdId, cancellationToken);
}
