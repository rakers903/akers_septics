using AkersSeptics.Core.Leads;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

public class EfLeadStore : ILeadStore
{
    private readonly AppDbContext _db;

    public EfLeadStore(AppDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(Lead lead, CancellationToken cancellationToken = default)
    {
        _db.Leads.Add(lead);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<Lead?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Leads.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public Task<Lead?> FindByMarkateLeadIdAsync(string markateLeadId, CancellationToken cancellationToken = default) =>
        _db.Leads.FirstOrDefaultAsync(l => l.MarkateLeadId == markateLeadId, cancellationToken);

    public async Task MarkSyncedToCrmAsync(Guid id, string markateLeadId, CancellationToken cancellationToken = default)
    {
        var lead = await _db.Leads.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (lead is null)
        {
            return;
        }

        lead.MarkateLeadId = markateLeadId;
        lead.Status = LeadStatus.SyncedToCrm;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkUpdatedViaWebhookAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var lead = await _db.Leads.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (lead is null)
        {
            return;
        }

        lead.Status = LeadStatus.UpdatedViaWebhook;
        lead.LastCrmSyncAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }
}

