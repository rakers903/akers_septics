namespace AkersSeptics.Core.Leads;

/// <summary>Persistence abstraction for leads, kept separate from EF Core so <see cref="LeadSubmissionService"/> is unit-testable without a database.</summary>
public interface ILeadStore
{
    Task AddAsync(Lead lead, CancellationToken cancellationToken = default);

    Task<Lead?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Finds a lead by the remote Zoho CRM record ID stored in <see cref="Lead.MarkateLeadId"/>, used to route inbound webhook deliveries back to the local record that triggered them.</summary>
    Task<Lead?> FindByMarkateLeadIdAsync(string markateLeadId, CancellationToken cancellationToken = default);

    /// <summary>Records that the outbox successfully created this lead in Zoho CRM, populating the remote ID and moving <see cref="Lead.Status"/> to <see cref="LeadStatus.SyncedToCrm"/>.</summary>
    Task MarkSyncedToCrmAsync(Guid id, string markateLeadId, CancellationToken cancellationToken = default);

    /// <summary>Records that an inbound Zoho webhook reported this lead's CRM record was edited, moving <see cref="Lead.Status"/> to <see cref="LeadStatus.UpdatedViaWebhook"/> and stamping <see cref="Lead.LastCrmSyncAt"/>.</summary>
    Task MarkUpdatedViaWebhookAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>Persistence abstraction for consent records.</summary>
public interface IConsentStore
{
    Task AddAsync(Consent consent, CancellationToken cancellationToken = default);

    /// <summary>Marks the most recent, not-yet-revoked consent for <paramref name="phone"/> as revoked (e.g. on a STOP reply). No-op if none exists.</summary>
    Task RevokeAsync(string phone, string revokedSource, CancellationToken cancellationToken = default);
}
