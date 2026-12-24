namespace AkersSeptics.Core.Outbox;

/// <summary>
/// Staff-facing alerting for outbox backlog growth and manual-review items.
/// A logging-only implementation ships by default; swap for email/SMS/Slack
/// once an on-call channel is chosen.
/// </summary>
public interface IAlertNotifier
{
    Task AlertOutboxBacklogAsync(int backlogCount, int threshold, CancellationToken cancellationToken = default);

    Task AlertManualReviewItemAsync(ManualReviewItem item, CancellationToken cancellationToken = default);
}
