namespace AkersSeptics.Core.Texting;

/// <summary>
/// Direction of a logged SMS relative to the business.
/// </summary>
public enum TextMessageDirection
{
    Inbound,
    Outbound,
}

/// <summary>
/// Open/assign/resolve lifecycle of a <see cref="TextThread"/>, per
/// Features/06-two-way-texting-compliance/02-inbox-logging.md's "assign/
/// resolve" acceptance criterion.
/// </summary>
public enum TextThreadStatus
{
    Open,
    Assigned,
    Resolved,
}

/// <summary>
/// One two-way texting conversation with a single phone number. Acts as the
/// unit of assignment/resolution for the staff inbox; individual
/// <see cref="TextMessage"/> rows carry the actual message content.
/// </summary>
public class TextThread
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string CustomerPhone { get; set; }

    /// <summary>Best-effort display name, populated from whichever lead/appointment/lookup first matched this phone number. Null until a match is found.</summary>
    public string? CustomerName { get; set; }

    public TextThreadStatus Status { get; set; } = TextThreadStatus.Open;

    public Guid? AssignedToStaffUserId { get; set; }

    public string? AssignedToDisplayName { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? ResolvedAt { get; set; }

    /// <summary>
    /// Timestamp of the first staff reply after the most recent inbound
    /// message that had no reply yet — drives the "median first-reply-to-text
    /// time" guardrail metric (project_start_revised.md Section 4), computed
    /// by `05-reply-time-metrics.md` from <see cref="TextMessage"/> rows
    /// directly rather than stored redundantly here.
    /// </summary>
    public DateTimeOffset LastMessageAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// A single inbound/outbound SMS, logged against its <see cref="TextThread"/>
/// (Features/06.02 acceptance criterion: "Inbound/outbound texts are logged
/// to the customer's Zoho CRM record" — <see cref="ZohoSyncedAt"/> tracks the
/// secondary Zoho CRM note/activity copy described there).
/// </summary>
public class TextMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required Guid ThreadId { get; set; }

    public required TextMessageDirection Direction { get; set; }

    public required string Body { get; set; }

    /// <summary>Twilio's message SID for outbound sends, or the provider's inbound message id for inbound webhook deliveries. Null for messages still enqueued via the outbox.</summary>
    public string? ProviderMessageId { get; set; }

    /// <summary>Display name of the canned reply used, if any (audit trail only — the stored <see cref="Body"/> is always the final literal text sent).</summary>
    public string? CannedReplyName { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Set once this message has been mirrored to the customer's Zoho CRM record as a note/activity (history/reporting copy only — see class summary).</summary>
    public DateTimeOffset? ZohoSyncedAt { get; set; }
}

/// <summary>A staff-authored canned reply template, owner-editable (no deploy required), per the "canned replies" acceptance criterion.</summary>
public class CannedReply
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string Name { get; set; }

    public required string Body { get; set; }

    public bool IsActive { get; set; } = true;
}
