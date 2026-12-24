namespace AkersSeptics.Core.Outbox;

public enum OutboxStatus
{
    Pending = 0,
    Processing = 1,
    Succeeded = 2,
    Failed = 3,
    ManualReview = 4,
}

/// <summary>
/// A queued write destined for an external system (Markate, SMS provider,
/// payment provider). Every CRM/SMS/payment write that matters to the
/// business goes through the outbox so an outage never silently loses a
/// lead, booking, or contract order (project_start_revised.md Section 5).
/// </summary>
public class OutboxMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Discriminates the handler that should process this message, e.g. "crm.upsert-customer".</summary>
    public required string MessageType { get; set; }

    /// <summary>Serialized payload (JSON) for the handler to deserialize.</summary>
    public required string Payload { get; set; }

    public OutboxStatus Status { get; set; } = OutboxStatus.Pending;

    public int AttemptCount { get; set; }

    public int MaxAttempts { get; set; } = 5;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? NextAttemptAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? LastAttemptAt { get; set; }

    public string? LastError { get; set; }

    /// <summary>Idempotency key so the same business event is never enqueued/applied twice.</summary>
    public string? IdempotencyKey { get; set; }
}
