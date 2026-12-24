using AkersSeptics.Core.Leads;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

public class EfConsentStore : IConsentStore
{
    private readonly AppDbContext _db;

    public EfConsentStore(AppDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(Consent consent, CancellationToken cancellationToken = default)
    {
        _db.Consents.Add(consent);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAsync(string phone, string revokedSource, CancellationToken cancellationToken = default)
    {
        var consent = await _db.Consents
            .Where(c => c.Phone == phone && c.RevokedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (consent is null)
        {
            return;
        }

        consent.RevokedAt = DateTimeOffset.UtcNow;
        consent.RevokedSource = revokedSource;
        await _db.SaveChangesAsync(cancellationToken);
    }
}
