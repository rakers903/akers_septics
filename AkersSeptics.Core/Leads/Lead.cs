namespace AkersSeptics.Core.Leads;

/// <summary>
/// Local record of a lead, written immediately on submit so the form never
/// blocks or fails due to a Markate outage (Features/03). The Markate write
/// itself happens asynchronously via the outbox; <see cref="MarkateLeadId"/>
/// is populated once that write succeeds.
/// </summary>
public class Lead
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string Name { get; set; }

    public required string Phone { get; set; }

    public string? Email { get; set; }

    public string? Message { get; set; }

    public required LeadServiceType ServiceType { get; set; }

    public required string Source { get; set; }

    public Guid? ConsentId { get; set; }

    public string? MarkateLeadId { get; set; }

    public LeadStatus Status { get; set; } = LeadStatus.New;

    /// <summary>
    /// Last time this lead was updated as a result of an inbound Zoho
    /// webhook delivery (e.g. the CRM record was edited after creation),
    /// as opposed to <see cref="CreatedAt"/> (local submission time) or the
    /// initial outbox-driven CRM write that populates <see cref="MarkateLeadId"/>.
    /// </summary>
    public DateTimeOffset? LastCrmSyncAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Lifecycle status of a <see cref="Lead"/> as observed from the site's own
/// data, used to give the <c>/webhooks/zoho</c> handler a real, visible
/// effect (Features/docs/zoho-credential-retrofit-roadmap.md Step 1) instead
/// of only logging that an event was accepted.
/// </summary>
public enum LeadStatus
{
    /// <summary>Submitted locally; not yet confirmed written to Zoho CRM.</summary>
    New,

    /// <summary>The outbox successfully created this lead in Zoho CRM (<see cref="Lead.MarkateLeadId"/> is populated).</summary>
    SyncedToCrm,

    /// <summary>Zoho CRM sent a webhook indicating this record was edited after creation.</summary>
    UpdatedViaWebhook,
}

/// <summary>
/// Consent record for SMS texting, captured alongside a lead. A STOP reply
/// (handled in Feature 06) sets <see cref="RevokedAt"/> rather than deleting
/// the row, per project_start.md's "store consent records with timestamp and
/// source" / "revocation updates the record" requirements.
/// </summary>
public class Consent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string Phone { get; set; }

    public required string ConsentText { get; set; }

    public required string Source { get; set; }

    public required string IpAddress { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? RevokedAt { get; set; }

    public string? RevokedSource { get; set; }
}
