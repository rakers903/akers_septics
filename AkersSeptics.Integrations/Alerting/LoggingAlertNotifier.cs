using AkersSeptics.Core.Outbox;
using Microsoft.Extensions.Logging;

namespace AkersSeptics.Integrations.Alerting;

/// <summary>
/// Default <see cref="IAlertNotifier"/>: logs at Critical/Error so the alert
/// is visible in whatever observability pipeline (Application Insights /
/// Sentry / OpenTelemetry, per project_start.md Section 3) is wired up.
/// Swap for an email/SMS/Slack adapter once an on-call channel is chosen.
/// </summary>
public class LoggingAlertNotifier : IAlertNotifier
{
    private readonly ILogger<LoggingAlertNotifier> _logger;

    public LoggingAlertNotifier(ILogger<LoggingAlertNotifier> logger)
    {
        _logger = logger;
    }

    public Task AlertOutboxBacklogAsync(int backlogCount, int threshold, CancellationToken cancellationToken = default)
    {
        _logger.LogCritical(
            "Outbox backlog alert: {BacklogCount} pending/failed messages exceeds threshold {Threshold}",
            backlogCount,
            threshold);
        return Task.CompletedTask;
    }

    public Task AlertManualReviewItemAsync(ManualReviewItem item, CancellationToken cancellationToken = default)
    {
        _logger.LogError(
            "Manual review required: outbox message {OutboxMessageId} ({MessageType}) exhausted retries: {FailureReason}",
            item.OutboxMessageId,
            item.MessageType,
            item.FailureReason);
        return Task.CompletedTask;
    }
}
