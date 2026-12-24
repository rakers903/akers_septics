namespace AkersSeptics.Core.Integrations.Crm;

/// <summary>
/// System-of-record client for Markate (or a future replacement CRM).
/// Per project_start_revised.md Section 3 principle 1: the UI never calls
/// Markate directly, and every write goes through this interface so an
/// adapter swap (webhooks, automation platform, manual-review queue) never
/// forces a UI rewrite.
/// </summary>
public interface ICrmClient
{
    Task<CrmWriteResult> UpsertCustomerAsync(CrmCustomer customer, CancellationToken cancellationToken = default);

    Task<CrmWriteResult> CreateLeadAsync(CrmLead lead, CancellationToken cancellationToken = default);

    Task<CrmWriteResult> CreateOrUpdateJobAsync(CrmJob job, CancellationToken cancellationToken = default);

    Task<CrmWriteResult> CreateOrUpdateContractAsync(CrmContract contract, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CrmAvailabilitySlot>> GetAvailabilityAsync(
        string serviceAreaZip,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Logs a two-way text message as a note/activity on the customer's CRM
    /// record (history/reporting copy — Features/06.02's secondary logging
    /// requirement, not the live working thread, which is the staff Blazor
    /// inbox).
    /// </summary>
    Task<CrmWriteResult> LogTextMessageAsync(CrmTextMessageLog log, CancellationToken cancellationToken = default);
}
