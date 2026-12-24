namespace AkersSeptics.Data;

/// <summary>Persisted record of a processed inbound webhook event, used to enforce idempotency.</summary>
public class WebhookEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string Source { get; set; }

    public required string EventId { get; set; }

    public DateTimeOffset ProcessedAt { get; set; } = DateTimeOffset.UtcNow;
}
