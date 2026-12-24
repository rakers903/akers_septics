using Microsoft.Extensions.Logging;

namespace AkersSeptics.Core.Outbox;

/// <summary>
/// Core retry/backoff/manual-review/backlog-alert loop, independent of EF
/// Core or hosting so it can be unit tested directly (AkersSeptics.Jobs
/// wraps this in a BackgroundService / recurring Hangfire job).
/// </summary>
public class OutboxProcessor
{
    private readonly IOutboxStore _store;
    private readonly IEnumerable<IOutboxMessageHandler> _handlers;
    private readonly IOutboxBackoffPolicy _backoffPolicy;
    private readonly IManualReviewQueue _manualReviewQueue;
    private readonly IAlertNotifier _alertNotifier;
    private readonly ILogger<OutboxProcessor> _logger;

    public int BacklogAlertThreshold { get; init; } = 25;

    public OutboxProcessor(
        IOutboxStore store,
        IEnumerable<IOutboxMessageHandler> handlers,
        IOutboxBackoffPolicy backoffPolicy,
        IManualReviewQueue manualReviewQueue,
        IAlertNotifier alertNotifier,
        ILogger<OutboxProcessor> logger)
    {
        _store = store;
        _handlers = handlers;
        _backoffPolicy = backoffPolicy;
        _manualReviewQueue = manualReviewQueue;
        _alertNotifier = alertNotifier;
        _logger = logger;
    }

    /// <summary>Processes one batch of due messages. Returns the number of messages processed.</summary>
    public async Task<int> ProcessBatchAsync(int batchSize = 50, CancellationToken cancellationToken = default)
    {
        var due = await _store.GetDueMessagesAsync(batchSize, cancellationToken);

        foreach (var message in due)
        {
            await ProcessOneAsync(message, cancellationToken);
        }

        var backlog = await _store.CountBacklogAsync(cancellationToken);
        if (backlog > BacklogAlertThreshold)
        {
            await _alertNotifier.AlertOutboxBacklogAsync(backlog, BacklogAlertThreshold, cancellationToken);
        }

        return due.Count;
    }

    private async Task ProcessOneAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        var handler = _handlers.FirstOrDefault(h => h.MessageType == message.MessageType);
        if (handler is null)
        {
            _logger.LogError("No outbox handler registered for message type {MessageType}", message.MessageType);
            await _store.MarkFailedAndRescheduleAsync(
                message.Id,
                $"No handler registered for message type '{message.MessageType}'",
                _backoffPolicy.NextAttemptAt(message.AttemptCount + 1, DateTimeOffset.UtcNow),
                cancellationToken);
            return;
        }

        try
        {
            await handler.HandleAsync(message, cancellationToken);
            await _store.MarkSucceededAsync(message.Id, cancellationToken);
        }
        catch (Exception ex)
        {
            var attemptCount = message.AttemptCount + 1;
            _logger.LogWarning(
                ex,
                "Outbox message {MessageId} ({MessageType}) failed on attempt {AttemptCount}/{MaxAttempts}",
                message.Id,
                message.MessageType,
                attemptCount,
                message.MaxAttempts);

            if (attemptCount >= message.MaxAttempts)
            {
                await _store.MarkManualReviewAsync(message.Id, ex.Message, cancellationToken);

                var reviewItem = new ManualReviewItem
                {
                    OutboxMessageId = message.Id,
                    MessageType = message.MessageType,
                    Payload = message.Payload,
                    FailureReason = ex.Message,
                };
                await _manualReviewQueue.EnqueueAsync(reviewItem, cancellationToken);
                await _alertNotifier.AlertManualReviewItemAsync(reviewItem, cancellationToken);
            }
            else
            {
                var nextAttemptAt = _backoffPolicy.NextAttemptAt(attemptCount, DateTimeOffset.UtcNow);
                await _store.MarkFailedAndRescheduleAsync(message.Id, ex.Message, nextAttemptAt, cancellationToken);
            }
        }
    }
}
