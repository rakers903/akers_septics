namespace AkersSeptics.Core.Integrations.Crm;

/// <summary>Result of a write to the CRM. <see cref="Success"/> false means the caller should enqueue a retry (outbox).</summary>
public sealed record CrmWriteResult(bool Success, string? RemoteId, string? Error = null)
{
    public static CrmWriteResult Ok(string remoteId) => new(true, remoteId);

    public static CrmWriteResult Failed(string error) => new(false, null, error);
}

public sealed record CrmCustomer(
    string? MarkateCustomerId,
    string Name,
    string Phone,
    string? Email,
    string ServiceAddress);

public sealed record CrmLead(
    string Name,
    string Phone,
    string? Email,
    string Source,
    string? ConsentId,
    string? Notes);

/// <summary>
/// Request to create/update a job in the CRM. <see cref="Name"/>/<see cref="Phone"/>/
/// <see cref="Email"/>/<see cref="Address"/>/<see cref="ServiceAreaZip"/> were added
/// per zoho-credential-retrofit-roadmap.md Step 2's "option 1" decision: Zoho FSM's
/// real API has no concept of booking a Service Appointment without first creating a
/// Contact + Work Order (see <c>ZohoCrmClient.CreateOrUpdateJobAsync</c>), which needs
/// this customer/address data that <see cref="CustomerId"/> alone does not carry.
/// Optional with defaults so existing positional construction (Markate placeholder
/// path, tests) keeps compiling unchanged.
/// </summary>
public sealed record CrmJob(
    string? MarkateJobId,
    string CustomerId,
    string ServiceType,
    string Description,
    DateTimeOffset? WindowStart,
    DateTimeOffset? WindowEnd,
    string Status,
    string? Name = null,
    string? Phone = null,
    string? Email = null,
    string? Address = null,
    string? ServiceAreaZip = null);

public sealed record CrmContract(
    string? MarkateContractId,
    string CustomerId,
    string PlanCatalogId,
    decimal PriceCents,
    string PaymentReference,
    string Status);

public sealed record CrmAvailabilitySlot(DateTimeOffset WindowStart, DateTimeOffset WindowEnd, string? TechnicianId);
