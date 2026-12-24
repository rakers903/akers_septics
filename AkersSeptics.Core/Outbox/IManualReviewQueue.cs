namespace AkersSeptics.Core.Outbox;

/// <summary>
/// Writes that exhaust outbox retries (e.g. a maintenance-contract payment
/// succeeded but the Markate write failed) land here for staff to resolve
/// by hand, with an alert fired at enqueue time (project_start_revised.md
/// Section 5, "Partial integration failure").
/// </summary>
public interface IManualReviewQueue
{
    Task EnqueueAsync(ManualReviewItem item, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ManualReviewItem>> GetOpenItemsAsync(CancellationToken cancellationToken = default);

    Task ResolveAsync(Guid itemId, string resolvedBy, string resolutionNotes, CancellationToken cancellationToken = default);
}

public class ManualReviewItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required Guid OutboxMessageId { get; set; }

    public required string MessageType { get; set; }

    public required string Payload { get; set; }

    public required string FailureReason { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public bool Resolved { get; set; }

    public string? ResolvedBy { get; set; }

    public string? ResolutionNotes { get; set; }

    public DateTimeOffset? ResolvedAt { get; set; }
}
