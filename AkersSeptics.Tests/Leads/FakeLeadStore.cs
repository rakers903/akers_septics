using AkersSeptics.Core.Leads;

namespace AkersSeptics.Tests.Leads;

public class FakeLeadStore : ILeadStore
{
    public List<Lead> Leads { get; } = [];

    public Task AddAsync(Lead lead, CancellationToken cancellationToken = default)
    {
        Leads.Add(lead);
        return Task.CompletedTask;
    }

    public Task<Lead?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Leads.FirstOrDefault(l => l.Id == id));

    public Task<Lead?> FindByMarkateLeadIdAsync(string markateLeadId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Leads.FirstOrDefault(l => l.MarkateLeadId == markateLeadId));

    public Task MarkSyncedToCrmAsync(Guid id, string markateLeadId, CancellationToken cancellationToken = default)
    {
        var lead = Leads.FirstOrDefault(l => l.Id == id);
        if (lead is not null)
        {
            lead.MarkateLeadId = markateLeadId;
            lead.Status = LeadStatus.SyncedToCrm;
        }

        return Task.CompletedTask;
    }

    public Task MarkUpdatedViaWebhookAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var lead = Leads.FirstOrDefault(l => l.Id == id);
        if (lead is not null)
        {
            lead.Status = LeadStatus.UpdatedViaWebhook;
            lead.LastCrmSyncAt = DateTimeOffset.UtcNow;
        }

        return Task.CompletedTask;
    }
}

public class FakeConsentStore : IConsentStore
{
    public List<Consent> Consents { get; } = [];

    public Task AddAsync(Consent consent, CancellationToken cancellationToken = default)
    {
        Consents.Add(consent);
        return Task.CompletedTask;
    }

    public Task RevokeAsync(string phone, string revokedSource, CancellationToken cancellationToken = default)
    {
        var consent = Consents
            .Where(c => c.Phone == phone && c.RevokedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefault();

        if (consent is not null)
        {
            consent.RevokedAt = DateTimeOffset.UtcNow;
            consent.RevokedSource = revokedSource;
        }

        return Task.CompletedTask;
    }
}
